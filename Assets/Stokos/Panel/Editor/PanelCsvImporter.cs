using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace Stokos.Panel.Editor
{
    /// <summary>
    /// Imports the panel definition CSV (Assets/Stokos/Data/Resources/CONTROLS.csv) as a <see cref="PanelLayout"/>.
    /// .csv is a native Unity extension (TextAsset), so this importer is registered as an
    /// override and assigned to the CSVs in Assets/Stokos/Data by <see cref="PanelAssetRules"/>.
    /// The CSV keeps the columns of the old app plus: module, role, roleIndex, initial
    /// (see scripts/build_controls_csv.py and Docs/control-map.md).
    /// </summary>
    [ScriptedImporter(4, new[] { "stokospanel" }, new[] { "csv" })]
    public sealed class PanelCsvImporter : ScriptedImporter
    {
        [Tooltip("Folder searched (recursively) for the sprites named in the CSV.")]
        public string artFolder = "Assets/Stokos/Art";
        public string backgroundSprite = "hardware";
        public string backgroundCleanSprite = "hardwareclean";
        public string helpSprite = "help";
        [Tooltip("Masks of the bare metal, made by scripts/build_metal_panel.py.")]
        public string sheenSprite = "sheen";
        public string sheenCleanSprite = "sheenclean";
        [Tooltip("Top strip made by scripts/build_ui_art.py, and its top-left corner in panel pixels.")]
        public string topBarSprite = "topBar";
        public Vector2Int topBarPosition = new Vector2Int(596, 0);
        public string rearSprite = "rearPanel";
        public Vector2Int panelSize = new Vector2Int(2670, 1600);

        Dictionary<string, string> _spritePaths;

        public override void OnImportAsset(AssetImportContext ctx)
        {
            var layout = ScriptableObject.CreateInstance<PanelLayout>();
            layout.name = Path.GetFileNameWithoutExtension(ctx.assetPath);
            layout.size = panelSize;

            _spritePaths = IndexSprites(artFolder);
            layout.background = LoadSprite(ctx, backgroundSprite);
            layout.backgroundClean = LoadSprite(ctx, backgroundCleanSprite);
            layout.help = LoadSprite(ctx, helpSprite);
            layout.sheen = LoadSprite(ctx, sheenSprite);
            layout.sheenClean = LoadSprite(ctx, sheenCleanSprite);
            layout.topBar = LoadSprite(ctx, topBarSprite);
            layout.topBarPosition = topBarPosition;
            layout.rear = LoadSprite(ctx, rearSprite);

            var rows = ReadCsv(File.ReadAllText(ctx.assetPath));
            if (rows.Count < 2)
            {
                ctx.LogImportError("Panel CSV is empty.");
            }
            else
            {
                var header = rows[0];
                for (int r = 1; r < rows.Count; r++)
                {
                    var row = new Row(header, rows[r], r + 1);
                    if (string.IsNullOrEmpty(row.Str("name"))) continue;
                    try
                    {
                        layout.controls.Add(BuildControl(ctx, row));
                    }
                    catch (Exception e)
                    {
                        ctx.LogImportError($"CSV line {row.Line}: {e.Message}");
                    }
                }
            }

            ctx.AddObjectToAsset("layout", layout);
            ctx.SetMainObject(layout);
        }

        PanelControlDef BuildControl(AssetImportContext ctx, Row row)
        {
            var c = new PanelControlDef
            {
                csvIndex = row.Int("index"),
                name = row.Str("name"),
                module = row.Int("module"),
                role = row.Enum<ControlRole>("role"),
                roleIndex = row.Has("roleIndex") ? row.Int("roleIndex") : -1,
                position = new Vector2Int(row.Int("xPos"), row.Int("yPos")),
            };
            int x0 = row.Int("xMinZon"), x1 = row.Int("xMaxZon");
            int y0 = row.Int("yMinZon"), y1 = row.Int("yMaxZon");
            c.hitZone = new RectInt(x0, y0, x1 - x0, y1 - y0);
            c.kind = KindOf(c.name, row);

            string spriteName = Strip(row.Str("spriteName"));
            string rootName = row.Str("spriteRootName");
            c.sprite = LoadSprite(ctx, spriteName);

            switch (c.kind)
            {
                case ControlKind.Fader:
                    c.faderTopY = row.Int("yMinLim");
                    c.faderBottomY = row.Int("yMaxLim");
                    c.initialValue = Mathf.Clamp01((float)(c.faderBottomY - c.position.y) / (c.faderBottomY - c.faderTopY));
                    break;

                case ControlKind.Switch2:
                case ControlKind.Switch3:
                    c.switchLeftX = row.Int("xMinPos");
                    c.switchRightX = row.Int("xMaxPos");
                    c.switchCenterX = c.kind == ControlKind.Switch3
                        ? row.Int("xCtrPos")
                        : (c.switchLeftX + c.switchRightX) / 2;
                    c.initialValue = NearestSwitchPosition(c);
                    break;

                case ControlKind.Knob:
                {
                    // CSV angles are degrees clockwise from 12 o'clock (the old Java code wrongly used them as radians).
                    c.angleDegrees = row.Float("angle");
                    float a = row.Float("leftAngleLim"), b = row.Float("rightAngleLim");
                    c.minAngleDegrees = Mathf.Min(a, b);
                    c.maxAngleDegrees = Mathf.Max(a, b);
                    c.initialValue = Mathf.InverseLerp(c.minAngleDegrees, c.maxAngleDegrees, c.angleDegrees);
                    c.specular = LoadSprite(ctx, Strip(row.Str("specSpriteName")));
                    c.line = LoadSprite(ctx, Strip(row.Str("lineSpriteName")));
                    break;
                }

                case ControlKind.Rotary:
                {
                    // 12 frames, frame k = k * 30 degrees clockwise; CSV angle is the initial position in degrees.
                    c.angleDegrees = row.Float("angle");
                    c.minAngleDegrees = 0f;
                    c.maxAngleDegrees = 330f;
                    c.initialValue = Mathf.RoundToInt(c.angleDegrees / 30f) % 12;
                    var frames = new Sprite[12];
                    for (int k = 0; k < 12; k++)
                        frames[k] = LoadSprite(ctx, rootName + k.ToString("000", CultureInfo.InvariantCulture));
                    c.frames = frames;
                    break;
                }

                case ControlKind.Toggle:
                    c.frames = new[] { c.sprite, LoadSprite(ctx, rootName + "_ON") };
                    c.initialValue = row.Has("initial") ? row.Float("initial") : 0f;
                    break;

                case ControlKind.Bang:
                    c.frames = new[] { c.sprite, LoadSprite(ctx, rootName + "On") };
                    break;
            }
            // An explicit "initial" overrides the photo position (V2 defaults: Albert's start-up sound,
            // Docs/ui.md "Estat inicial"). Faders and knobs 0..1, switches and galetas a position.
            if (row.Has("initial"))
            {
                if (c.kind == ControlKind.Fader || c.kind == ControlKind.Knob)
                    c.initialValue = Mathf.Clamp01(row.Float("initial"));
                else if (c.kind == ControlKind.Switch2 || c.kind == ControlKind.Switch3 || c.kind == ControlKind.Rotary)
                    c.initialValue = Mathf.Clamp(Mathf.Round(row.Float("initial")), 0, c.PositionCount - 1);
            }
            return c;
        }

        static ControlKind KindOf(string controlName, Row row)
        {
            if (controlName.StartsWith("BANG", StringComparison.Ordinal)) return ControlKind.Bang;
            if (controlName.StartsWith("FADER_", StringComparison.Ordinal)) return ControlKind.Fader;
            if (controlName.StartsWith("KNOB_", StringComparison.Ordinal)) return ControlKind.Knob;
            if (controlName.StartsWith("R_SWITCH_", StringComparison.Ordinal)) return ControlKind.Rotary;
            if (controlName.StartsWith("TOGGLE_", StringComparison.Ordinal)) return ControlKind.Toggle;
            if (controlName.StartsWith("SWITCH_", StringComparison.Ordinal))
                return row.Has("xCtrPos") ? ControlKind.Switch3 : ControlKind.Switch2;
            throw new FormatException($"unknown control type '{controlName}'");
        }

        static float NearestSwitchPosition(PanelControlDef c)
        {
            int x = c.position.x;
            if (c.kind == ControlKind.Switch2)
                return Mathf.Abs(x - c.switchRightX) < Mathf.Abs(x - c.switchLeftX) ? 1 : 0;
            int dl = Mathf.Abs(x - c.switchLeftX), dc = Mathf.Abs(x - c.switchCenterX), dr = Mathf.Abs(x - c.switchRightX);
            if (dl <= dc && dl <= dr) return 0;
            return dc <= dr ? 1 : 2;
        }

        // ---------- sprites ----------

        static Dictionary<string, string> IndexSprites(string folder)
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (!Directory.Exists(folder)) return map;
            foreach (var file in Directory.GetFiles(folder, "*.png", SearchOption.AllDirectories))
                map[Path.GetFileNameWithoutExtension(file)] = file.Replace('\\', '/');
            return map;
        }

        Sprite LoadSprite(AssetImportContext ctx, string spriteName)
        {
            if (string.IsNullOrEmpty(spriteName)) return null;
            if (!_spritePaths.TryGetValue(spriteName, out var path))
            {
                ctx.LogImportWarning($"Sprite '{spriteName}' not found under {artFolder}.");
                return null;
            }
            // Artifact dependency: reimport when the texture's import result changes, and make
            // sure the texture is imported before LoadAssetAtPath is called.
            ctx.DependsOnArtifact(path);
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
                ctx.LogImportWarning($"'{path}' is not imported as a Sprite.");
            return sprite;
        }

        static string Strip(string fileName) =>
            string.IsNullOrEmpty(fileName) ? fileName : Path.GetFileNameWithoutExtension(fileName);

        // ---------- CSV ----------

        /// <summary>Minimal RFC 4180 reader (quotes, escaped quotes, commas and newlines inside quotes).</summary>
        static List<string[]> ReadCsv(string text)
        {
            var rows = new List<string[]>();
            var row = new List<string>();
            var field = new System.Text.StringBuilder();
            bool quoted = false;
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (quoted)
                {
                    if (ch == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                        else quoted = false;
                    }
                    else field.Append(ch);
                }
                else if (ch == '"') quoted = true;
                else if (ch == ',') { row.Add(field.ToString()); field.Clear(); }
                else if (ch == '\n' || ch == '\r')
                {
                    if (ch == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                    row.Add(field.ToString()); field.Clear();
                    rows.Add(row.ToArray()); row.Clear();
                }
                else field.Append(ch);
            }
            if (field.Length > 0 || row.Count > 0) { row.Add(field.ToString()); rows.Add(row.ToArray()); }
            return rows;
        }

        /// <summary>One CSV row addressed by header name.</summary>
        readonly struct Row
        {
            readonly string[] _header;
            readonly string[] _cells;
            public readonly int Line;

            public Row(string[] header, string[] cells, int line)
            {
                _header = header; _cells = cells; Line = line;
            }

            public string Str(string column)
            {
                int i = Array.IndexOf(_header, column);
                if (i < 0) throw new FormatException($"missing column '{column}'");
                return i < _cells.Length ? _cells[i].Trim() : string.Empty;
            }

            public bool Has(string column) => Array.IndexOf(_header, column) >= 0 && Str(column).Length > 0;

            public float Float(string column)
            {
                var s = Str(column);
                if (!float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v))
                    throw new FormatException($"column '{column}': '{s}' is not a number");
                return v;
            }

            public int Int(string column) => Mathf.RoundToInt(Float(column));

            public T Enum<T>(string column) where T : struct
            {
                var s = Str(column);
                if (!System.Enum.TryParse<T>(s, false, out var v))
                    throw new FormatException($"column '{column}': unknown value '{s}'");
                return v;
            }
        }
    }
}
