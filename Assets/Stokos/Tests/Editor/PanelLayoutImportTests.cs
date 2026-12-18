using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Stokos.Panel.Tests
{
    /// <summary>Checks the PanelLayout imported from Assets/Stokos/Data/Resources/CONTROLS.csv.</summary>
    public sealed class PanelLayoutImportTests
    {
        const string CsvPath = "Assets/Stokos/Data/Resources/CONTROLS.csv";
        PanelLayout _layout;

        [OneTimeSetUp]
        public void Load()
        {
            _layout = AssetDatabase.LoadAssetAtPath<PanelLayout>(CsvPath);
            Assert.IsNotNull(_layout, $"{CsvPath} is not imported as a PanelLayout (importer override missing?)");
        }

        [Test]
        public void Has81UniquelyNamedControls()
        {
            // 79 of the original panel + TOGGLE_007 (Config) and TOGGLE_008 (Presets) of V2.
            Assert.AreEqual(81, _layout.controls.Count);
            Assert.AreEqual(81, _layout.controls.Select(c => c.name).Distinct().Count());
        }

        [Test]
        public void KindCounts()
        {
            int Count(ControlKind k) => _layout.controls.Count(c => c.kind == k);
            Assert.AreEqual(1, Count(ControlKind.Bang));
            Assert.AreEqual(48, Count(ControlKind.Fader));
            Assert.AreEqual(8, Count(ControlKind.Knob));
            Assert.AreEqual(8, Count(ControlKind.Switch2));
            Assert.AreEqual(4, Count(ControlKind.Switch3));
            Assert.AreEqual(4, Count(ControlKind.Rotary));
            Assert.AreEqual(8, Count(ControlKind.Toggle));
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void EachModuleHasTheFullSetOfRoles(int module)
        {
            var mod = _layout.controls.Where(c => c.module == module).ToList();
            var bands = mod.Where(c => c.role == ControlRole.BandWeight).OrderBy(c => c.roleIndex).ToList();
            CollectionAssert.AreEqual(Enumerable.Range(0, 10).ToList(), bands.Select(c => c.roleIndex).ToList());
            foreach (var role in new[] { ControlRole.RangeCenter, ControlRole.RangeWidth, ControlRole.TimePreset,
                         ControlRole.ClockSpeed, ControlRole.NoteTime, ControlRole.Waveform,
                         ControlRole.ClockMultiplier, ControlRole.Mute })
                Assert.AreEqual(1, mod.Count(c => c.role == role), $"module {module}: {role}");
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void BandsGoLowToHighFromLeftToRight(int module)
        {
            var xs = _layout.controls.Where(c => c.module == module && c.role == ControlRole.BandWeight)
                .OrderBy(c => c.roleIndex).Select(c => c.position.x).ToList();
            CollectionAssert.IsOrdered(xs);
        }

        [Test]
        public void HitZonesAreInsideThePanelAndDoNotOverlap()
        {
            var panel = new RectInt(0, 0, _layout.size.x, _layout.size.y);
            var cs = _layout.controls;
            for (int i = 0; i < cs.Count; i++)
            {
                var z = cs[i].hitZone;
                Assert.IsTrue(z.xMin >= panel.xMin && z.yMin >= panel.yMin && z.xMax <= panel.xMax && z.yMax <= panel.yMax, cs[i].name);
                Assert.IsTrue(z.Contains(cs[i].position) || OnEdge(z, cs[i].position), $"{cs[i].name}: position outside its zone");
                for (int j = i + 1; j < cs.Count; j++)
                    Assert.IsFalse(z.Overlaps(cs[j].hitZone), $"{cs[i].name} overlaps {cs[j].name}");
            }
        }

        static bool OnEdge(RectInt z, Vector2Int p) =>
            p.x >= z.xMin && p.x <= z.xMax && p.y >= z.yMin && p.y <= z.yMax;

        [Test]
        public void AllSpritesResolved()
        {
            Assert.IsNotNull(_layout.background);
            Assert.IsNotNull(_layout.backgroundClean);
            Assert.IsNotNull(_layout.help);
            Assert.IsNotNull(_layout.topBar, "topBar.png (scripts/build_ui_art.py)");
            Assert.IsNotNull(_layout.rear, "rearPanel.png (scripts/build_ui_art.py)");
            Assert.AreEqual(_layout.size.x, (int)_layout.rear.rect.width, "rear photo was downscaled on import");
            Assert.AreEqual(_layout.size.x, (int)_layout.background.rect.width, "panel photo was downscaled on import");
            Assert.AreEqual(_layout.size.y, (int)_layout.background.rect.height, "panel photo was downscaled on import");

            var missing = new List<string>();
            foreach (var c in _layout.controls)
            {
                if (c.sprite == null) missing.Add(c.name + ".sprite");
                if (c.kind == ControlKind.Knob && (c.specular == null || c.line == null)) missing.Add(c.name + ".knob parts");
                int expectedFrames = c.kind switch
                {
                    ControlKind.Rotary => 12,
                    ControlKind.Toggle => 2,
                    ControlKind.Bang => 2,
                    _ => 0,
                };
                if (c.frames.Length != expectedFrames || c.frames.Any(f => f == null)) missing.Add(c.name + ".frames");
            }
            CollectionAssert.IsEmpty(missing);
        }

        [Test]
        public void InitialValuesFromThePhoto()
        {
            Assert.AreEqual(1f, _layout.Find("TOGGLE_002").initialValue, "module 1 starts on");
            Assert.AreEqual(0f, _layout.Find("TOGGLE_003").initialValue);
            Assert.AreEqual(1, (int)_layout.Find("R_SWITCH_001").initialValue);
            Assert.AreEqual(4, (int)_layout.Find("R_SWITCH_002").initialValue);
            Assert.AreEqual(11, (int)_layout.Find("R_SWITCH_003").initialValue);
            Assert.AreEqual(7, (int)_layout.Find("R_SWITCH_004").initialValue);
            Assert.AreEqual(2, (int)_layout.Find("SWITCH_003").initialValue, "3-position switch at the right");
            Assert.AreEqual(0, (int)_layout.Find("SWITCH_006").initialValue);
            Assert.AreEqual(0f, _layout.Find("KNOB_008").initialValue, 1e-4f, "KNOB_008 at -120 degrees");
            // V2 defaults ("initial" column): module 3 starts low and slow instead of the photo's high texture.
            Assert.AreEqual(0.1f, _layout.Find("FADER_036").initialValue, 1e-4f, "module 3 range centre low");
            Assert.AreEqual(0.85f, _layout.Find("FADER_034").initialValue, 1e-4f, "module 3 lowest band heavy");
            Assert.AreEqual(0.25f, _layout.Find("KNOB_006").initialValue, 1e-4f, "module 3 clock slower");
            foreach (var c in _layout.controls.Where(c => c.kind == ControlKind.Fader || c.kind == ControlKind.Knob))
                Assert.That(c.initialValue, Is.InRange(0f, 1f), c.name);
        }

        [Test]
        public void FindByRole()
        {
            Assert.AreEqual("FADER_012", _layout.Find(1, ControlRole.RangeCenter).name);
            Assert.AreEqual("FADER_034", _layout.Find(3, ControlRole.BandWeight, 0).name);
            Assert.AreEqual("KNOB_008", _layout.Find(4, ControlRole.ClockSpeed).name);
        }
    }
}
