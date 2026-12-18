using System.Linq;
using NUnit.Framework;
using UnityEditor;

namespace Stokos.Panel.Tests
{
    /// <summary>Preset data: capture/apply round trip, what is stored, factory presets (no PlayerPrefs used).</summary>
    public sealed class PanelPresetsTests
    {
        const string CsvPath = "Assets/Stokos/Data/Resources/CONTROLS.csv";
        PanelLayout _layout;

        [OneTimeSetUp]
        public void Load()
        {
            _layout = AssetDatabase.LoadAssetAtPath<PanelLayout>(CsvPath);
            Assert.IsNotNull(_layout);
        }

        void AssertSameStored(PanelState a, PanelState b)
        {
            for (int i = 0; i < a.Count; i++)
                if (PanelPresets.IsStored(_layout.controls[i]))
                    Assert.AreEqual(a[i], b[i], 1e-6f, _layout.controls[i].name);
        }

        [Test]
        public void CaptureThenApplyRestoresThePanel()
        {
            var a = new PanelState(_layout);
            a.Set(a.IndexOf("FADER_005"), 0.123f);
            a.Set(a.IndexOf("KNOB_004"), 0.77f);
            a.Set(a.IndexOf("SWITCH_003"), 2);
            a.Set(a.IndexOf("R_SWITCH_002"), 7);
            a.Set(a.IndexOf("TOGGLE_005"), 1);
            string data = new PanelPresets(a).Capture();

            var b = new PanelState(_layout);
            new PanelPresets(b).Apply(data);
            AssertSameStored(a, b);
        }

        [Test]
        public void UiTogglesAndBangAreNotStored()
        {
            string data = new PanelPresets(new PanelState(_layout)).Capture();
            foreach (var name in new[] { "TOGGLE_001", "TOGGLE_006", "TOGGLE_007", "TOGGLE_008", "BANG" })
                StringAssert.DoesNotContain(name + "=", data);
            StringAssert.Contains("TOGGLE_002=", data); // module on/off is part of the sound
        }

        [Test]
        public void ApplyIgnoresUnknownAndMalformedEntries()
        {
            var s = new PanelState(_layout);
            float before = s[s.IndexOf("FADER_001")];
            new PanelPresets(s).Apply("NOPE=1;FADER_001=abc;;=3;TOGGLE_001=2");
            Assert.AreEqual(before, s[s.IndexOf("FADER_001")]);
            Assert.AreEqual(0f, s[s.IndexOf("TOGGLE_001")], "UI toggles are never set by a preset");
        }

        [Test]
        public void FactoryOriginalIsThePhotoPanel()
        {
            var s = new PanelState(_layout);
            var p = new PanelPresets(s);
            s.Set(s.IndexOf("FADER_010"), 0.95f);
            s.Set(s.IndexOf("SWITCH_006"), 2);
            p.Apply(p.Factory(0));
            AssertSameStored(new PanelState(_layout), s);
        }

        [Test]
        public void FactoryPresetsAreDifferent()
        {
            var p = new PanelPresets(new PanelState(_layout));
            var all = Enumerable.Range(0, PanelPresets.SlotCount).Select(p.Factory).ToList();
            Assert.AreEqual(PanelPresets.SlotCount, all.Distinct().Count());
            Assert.AreEqual(PanelPresets.SlotCount, PanelPresets.FactoryNames.Length);
        }
    }
}
