using Stokos.Panel;
using UnityEngine;
using UnityEngine.UIElements;

namespace Stokos.UI
{
    /// <summary>
    /// Plate of the vector skins, drawn once with Painter2D in panel pixels (2670x1600).
    /// Vector skin: rack plate, ears, screws and the "STOKOS 4" name tag (the top strip is
    /// <see cref="TopStrip"/>). Line skin: black ground, one rounded frame per module (around its
    /// controls) with the module number, and the name in an outlined tag.
    /// The controls draw themselves on top.
    /// </summary>
    public sealed class VectorBackground : VisualElement
    {
        // Positions taken from the panel photo.
        static readonly Rect PlateRect = new Rect(150, 66, 2370, 1470);
        static readonly Rect LeftEar = new Rect(40, 10, 150, 1580);
        static readonly Rect RightEar = new Rect(2480, 10, 150, 1580);
        static readonly Vector2 TagCentre = new Vector2(1320, 799);

        const float FramePad = 16f;
        /// <summary>Gap between the frames of the modules one above the other.</summary>
        const float FrameGap = 24f;
        /// <summary>Line skin: the name tag goes under the frames, centred.</summary>
        static readonly Vector2 LineTagCentre = new Vector2(1335, 1515);

        readonly Rect[] _modules = new Rect[5];
        readonly Label _tag;
        readonly Label[] _numbers = new Label[5];
        readonly bool[] _moduleOn = { true, true, true, true, true };
        bool _line;

        public VectorBackground(PanelLayout layout)
        {
            var size = layout.size;
            name = "vector-background";
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = 0;
            style.top = 0;
            style.width = size.x;
            style.height = size.y;
            generateVisualContent += Draw;

            // Module frames: the union of each module's control zones (top-strip toggles excluded).
            foreach (var c in layout.controls)
            {
                if (c.kind == ControlKind.Toggle || c.module < 1 || c.module > 4) continue;
                var z = new Rect(c.hitZone.x, c.hitZone.y, c.hitZone.width, c.hitZone.height);
                var m = _modules[c.module];
                _modules[c.module] = m.width <= 0f ? z : Rect.MinMaxRect(Mathf.Min(m.xMin, z.xMin), Mathf.Min(m.yMin, z.yMin),
                                                                        Mathf.Max(m.xMax, z.xMax), Mathf.Max(m.yMax, z.yMax));
            }
            for (int m = 1; m <= 4; m++)
                if (_modules[m].width > 0f)
                    _modules[m] = Rect.MinMaxRect(_modules[m].xMin - FramePad, _modules[m].yMin - FramePad,
                                                  _modules[m].xMax + FramePad, _modules[m].yMax + FramePad);
            // Modules 1/2 and 3/4 sit one above the other: keep a clear gap between their frames.
            SeparateVertically(1, 2);
            SeparateVertically(3, 4);
            for (int m = 1; m <= 4; m++)
            {
                var r = _modules[m];
                if (r.width <= 0f) continue;
                // The number sits on the frame's outer corner: top for the upper modules, bottom for
                // the lower ones; left for the left modules, right for the right ones.
                bool right = r.center.x > size.x * 0.5f;
                bool lower = r.center.y > size.y * 0.5f;
                var n = new Label(m.ToString()) { pickingMode = PickingMode.Ignore };
                n.style.position = Position.Absolute;
                n.style.width = 44;
                n.style.height = 34;
                n.style.left = right ? r.xMax - 64 : r.xMin + 20;
                n.style.top = (lower ? r.yMax : r.yMin) - 17;
                n.style.unityTextAlign = TextAnchor.MiddleCenter;
                n.style.fontSize = 26;
                n.style.color = LineTheme.Red;
                n.style.backgroundColor = LineTheme.Backdrop;
                n.style.display = DisplayStyle.None;
                Add(n);
                _numbers[m] = n;
            }

            var tag = _tag = new Label("STOKOS  4") { pickingMode = PickingMode.Ignore };
            tag.style.position = Position.Absolute;
            tag.style.width = 380;
            tag.style.height = 56;
            tag.style.left = TagCentre.x - 190;
            tag.style.top = TagCentre.y - 28;
            tag.style.unityTextAlign = TextAnchor.MiddleCenter;
            tag.style.fontSize = 34;
            tag.style.letterSpacing = 14;
            tag.style.color = VectorTheme.Cream;
            tag.style.backgroundColor = VectorTheme.Slot;
            tag.style.borderTopLeftRadius = tag.style.borderTopRightRadius = 8;
            tag.style.borderBottomLeftRadius = tag.style.borderBottomRightRadius = 8;
            Add(tag);
        }

        /// <summary>Line skin: a switched-off module's frame and number fade.</summary>
        public void SetModuleOn(int module, bool on)
        {
            if (module < 1 || module > 4 || _moduleOn[module] == on) return;
            _moduleOn[module] = on;
            if (_numbers[module] != null) _numbers[module].style.color = on ? LineTheme.Red : VectorTheme.WithAlpha(LineTheme.Red, 0.3f);
            MarkDirtyRepaint();
        }

        void SeparateVertically(int upper, int lower)
        {
            Rect a = _modules[upper], b = _modules[lower];
            if (a.width <= 0f || b.width <= 0f || b.yMin - a.yMax >= FrameGap) return;
            float mid = (a.yMax + b.yMin) * 0.5f;
            _modules[upper] = Rect.MinMaxRect(a.xMin, a.yMin, a.xMax, mid - FrameGap * 0.5f);
            _modules[lower] = Rect.MinMaxRect(b.xMin, mid + FrameGap * 0.5f, b.xMax, b.yMax);
        }

        /// <summary>Chooses between the vector plate and the line skin's frames.</summary>
        public void SetLine(bool line)
        {
            if (_line == line) return;
            _line = line;
            foreach (var n in _numbers)
                if (n != null) n.style.display = line ? DisplayStyle.Flex : DisplayStyle.None;
            var tagCentre = line ? LineTagCentre : TagCentre;
            _tag.style.left = tagCentre.x - 190;
            _tag.style.top = tagCentre.y - 28;
            _tag.style.color = line ? LineTheme.Cream : VectorTheme.Cream;
            _tag.style.backgroundColor = line ? LineTheme.Backdrop : VectorTheme.Slot;
            float bw = line ? 2f : 0f;
            _tag.style.borderTopWidth = _tag.style.borderBottomWidth = bw;
            _tag.style.borderLeftWidth = _tag.style.borderRightWidth = bw;
            _tag.style.borderTopColor = _tag.style.borderBottomColor = LineTheme.Red;
            _tag.style.borderLeftColor = _tag.style.borderRightColor = LineTheme.Red;
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;
            if (_line)
            {
                for (int m = 1; m <= 4; m++)
                    if (_modules[m].width > 0f)
                        LineTheme.Stroke(p, _modules[m], 26f, _moduleOn[m] ? LineTheme.Frame : VectorTheme.WithAlpha(LineTheme.Frame, 0.35f), 2f);
                return;
            }
            VectorTheme.FillRoundRect(p, LeftEar, 28f, VectorTheme.Strip);
            VectorTheme.FillRoundRect(p, RightEar, 28f, VectorTheme.Strip);
            VectorTheme.FillRoundRect(p, PlateRect, 36f, VectorTheme.Plate);
            p.strokeColor = VectorTheme.PlateEdge;
            p.lineWidth = 4f;
            VectorTheme.RoundRect(p, PlateRect, 36f);
            p.Stroke();

            // Corner screws, as on the real rack panel.
            var screws = new[]
            {
                new Vector2(252, 108), new Vector2(2410, 106),
                new Vector2(250, 1490), new Vector2(2410, 1488),
            };
            foreach (var s in screws)
            {
                VectorTheme.FillCircle(p, s, 16f, VectorTheme.Body);
                VectorTheme.Line(p, s - new Vector2(9, 9), s + new Vector2(9, 9), VectorTheme.Slot, 4f);
            }
        }
    }
}
