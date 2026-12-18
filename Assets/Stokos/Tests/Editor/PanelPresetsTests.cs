using System.Linq;
using NUnit.Framework;
using UnityEditor;

namespace Stokos.Panel.Tests
{
    /// <summary>Module presets: capture/apply, moving a sound to another module, factory presets (no PlayerPrefs used).</summary>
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

        int Index(PanelState s, int module, ControlRole role, int roleIndex = -1) => s.IndexOf(module, role, roleIndex);

        [Test]
        public void EveryModuleHasTheSameKeys()
        {
            string Keys(int m) => string.Join(",", _layout.controls
                .Where(c => c.module == m && PanelPresets.IsStored(c) && c.role != ControlRole.FollowModule1)
                .Select(PanelPresets.Key).OrderBy(k => k));
            for (int m = 2; m <= 4; m++) Assert.AreEqual(Keys(1), Keys(m), $"module {m}");
            Assert.AreEqual(17, _layout.controls.Count(c => c.module == 1 && PanelPresets.IsStored(c)),
                "10 bands, centre, width, galeta, clock, note, clock range, waveform");
        }

        [Test]
        public void ASoundMovesToAnotherModule()
        {
            var s = new PanelState(_layout);
            var p = new PanelPresets(s);
            s.Set(Index(s, 1, ControlRole.BandWeight, 4), 0.123f);
            s.Set(Index(s, 1, ControlRole.ClockSpeed), 0.77f);
            s.Set(Index(s, 1, ControlRole.Waveform), 2);
            s.Set(Index(s, 1, ControlRole.TimePreset), 7);
            string data = p.Capture(1);

            float other = s[Index(s, 2, ControlRole.BandWeight, 4)];
            p.Apply(3, data);
            Assert.AreEqual(0.123f, s[Index(s, 3, ControlRole.BandWeight, 4)], 1e-6f);
            Assert.AreEqual(0.77f, s[Index(s, 3, ControlRole.ClockSpeed)], 1e-6f, "the stored knob wins over the galeta");
            Assert.AreEqual(2f, s[Index(s, 3, ControlRole.Waveform)]);
            Assert.AreEqual(7f, s[Index(s, 3, ControlRole.TimePreset)]);
            Assert.AreEqual(other, s[Index(s, 2, ControlRole.BandWeight, 4)], "other modules untouched");
        }

        [Test]
        public void TogglesAndBangAreNotStored()
        {
            string data = new PanelPresets(new PanelState(_layout)).Capture(1);
            StringAssert.DoesNotContain("Mute=", data);
            StringAssert.DoesNotContain("Unassigned=", data);
            StringAssert.Contains("BandWeight9=", data);
        }

        [Test]
        public void ApplyIgnoresUnknownAndMalformedEntries()
        {
            var s = new PanelState(_layout);
            int f = Index(s, 2, ControlRole.BandWeight, 0);
            float before = s[f];
            new PanelPresets(s).Apply(2, "NOPE=1;BandWeight0=abc;;=3;Mute=0");
            Assert.AreEqual(before, s[f]);
        }

        [Test]
        public void FactoryOriginalIsTheModuleAsInThePhoto()
        {
            var s = new PanelState(_layout);
            var p = new PanelPresets(s);
            int f = Index(s, 4, ControlRole.BandWeight, 6);
            float photo = s[f];
            s.Set(f, photo > 0.5f ? 0.1f : 0.9f);
            p.Apply(4, p.Factory(0, 4));
            Assert.AreEqual(photo, s[f], 1e-6f);
        }

        [Test]
        public void FactoryPresetsAreDifferent()
        {
            var p = new PanelPresets(new PanelState(_layout));
            var all = Enumerable.Range(0, PanelPresets.SlotCount).Select(slot => p.Factory(slot, 2)).ToList();
            Assert.AreEqual(PanelPresets.SlotCount, all.Distinct().Count());
            Assert.AreEqual(PanelPresets.SlotCount, PanelPresets.FactoryNames.Length);
        }
    }
}
