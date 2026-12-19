using System.Linq;
using NUnit.Framework;
using UnityEditor;

namespace Stokos.Panel.Tests
{
    /// <summary>Module presets: capture/apply, moving a sound to another module, factory and user presets (no PlayerPrefs used).</summary>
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
            var p = New(s);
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
            string data = New(new PanelState(_layout)).Capture(1);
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
            New(s).Apply(2, "NOPE=1;BandWeight0=abc;;=3;Mute=0");
            Assert.AreEqual(before, s[f]);
        }

        sealed class MemoryStore : IPresetStore
        {
            public readonly System.Collections.Generic.Dictionary<string, string> Values = new System.Collections.Generic.Dictionary<string, string>();
            public string Get(string key) => Values.TryGetValue(key, out var v) ? v : null;
            public void Set(string key, string value) => Values[key] = value;
            public void Delete(string key) => Values.Remove(key);
        }

        PanelPresets New(PanelState s, MemoryStore store = null) => new PanelPresets(s, store ?? new MemoryStore());

        [Test]
        public void FactoryInitIsEachModulesStartUpSound()
        {
            var s = new PanelState(_layout);
            var p = New(s);
            int f3 = Index(s, 3, ControlRole.BandWeight, 6);
            float init3 = s[f3];
            s.Set(f3, init3 > 0.5f ? 0.1f : 0.9f);
            p.Load(2, 3); // INIT 3 into module 3
            Assert.AreEqual(init3, s[f3], 1e-6f);

            p.Load(3, 1); // INIT 4 into module 1: module 1 takes module 4's start-up sound
            Assert.AreEqual(s.Layout.controls[Index(s, 4, ControlRole.BandWeight, 0)].initialValue,
                s[Index(s, 1, ControlRole.BandWeight, 0)], 1e-6f);
            Assert.AreEqual(1f, s[s.IndexOf(1, ControlRole.Mute)], "loading switches the module on");
        }

        [Test]
        public void StartUpHasOnlyModule1On()
        {
            var s = new PanelState(_layout);
            Assert.AreEqual(1f, s[s.IndexOf(1, ControlRole.Mute)]);
            for (int m = 2; m <= 4; m++) Assert.AreEqual(0f, s[s.IndexOf(m, ControlRole.Mute)], $"module {m}");
        }

        [Test]
        public void FactoryPresetsAreDifferent()
        {
            var p = New(new PanelState(_layout));
            var all = Enumerable.Range(0, PanelPresets.FactoryCount).Select(i => p.Factory(i, 2)).ToList();
            Assert.AreEqual(PanelPresets.FactoryCount, all.Distinct().Count());
        }

        [Test]
        public void SavingAddsUserPresetsAndNeverTouchesTheFactoryOnes()
        {
            var s = new PanelState(_layout);
            var store = new MemoryStore();
            var p = New(s, store);
            string factory = p.Factory(4, 2);
            int a = p.SaveNew(2);
            int b = p.SaveNew(3);
            Assert.AreEqual(PanelPresets.FactoryCount, a);
            Assert.AreEqual(PanelPresets.FactoryCount + 1, b);
            Assert.AreEqual("USER 001", p.Name(a));
            Assert.AreEqual("USER 002", p.Name(b));
            Assert.AreEqual(factory, p.Factory(4, 2));
            Assert.IsFalse(p.Rename(0, "X"));
            Assert.IsFalse(p.Delete(0));
            Assert.AreEqual(PanelPresets.FactoryCount + 2, p.Count);

            // Kept: a new instance on the same store reads them back.
            var again = New(s, store);
            Assert.AreEqual(p.Count, again.Count);
            Assert.AreEqual("USER 002", again.Name(b));
        }

        [Test]
        public void UserPresetsRenameDeleteAndLoad()
        {
            var s = new PanelState(_layout);
            var store = new MemoryStore();
            var p = New(s, store);
            int band = Index(s, 1, ControlRole.BandWeight, 3);
            s.Set(band, 0.42f);
            int a = p.SaveNew(1);
            int b = p.SaveNew(1);
            Assert.IsTrue(p.Rename(a, "  nuvols\tde nit  "));
            Assert.AreEqual("NUVOLSDE NIT", p.Name(a));
            Assert.IsFalse(p.Rename(a, "   "));

            Assert.IsTrue(p.Delete(a));
            Assert.AreEqual("USER 002", p.Name(a), "the next one moves up");
            Assert.AreEqual(a, p.Current(1), "current follows the moved preset");
            Assert.AreEqual("USER 001", p.Name(p.SaveNew(1)), "the free name is reused");

            s.Set(Index(s, 4, ControlRole.BandWeight, 3), 0f);
            p.Load(a, 4);
            Assert.AreEqual(0.42f, s[Index(s, 4, ControlRole.BandWeight, 3)], 1e-6f);
            Assert.AreEqual(p.Count, New(s, store).Count);
        }

        [Test]
        public void OldSlotsBecomeUserPresets()
        {
            var store = new MemoryStore();
            store.Set("stokos.modulepreset.1", "BandWeight0=0.5");
            store.Set("stokos.modulepreset.3", "BandWeight0=0.25");
            var p = New(new PanelState(_layout), store);
            Assert.AreEqual(PanelPresets.FactoryCount + 2, p.Count);
            Assert.IsNull(store.Get("stokos.modulepreset.1"));
            Assert.AreEqual(PanelPresets.FactoryCount + 2, New(new PanelState(_layout), store).Count, "migrated once");
        }

        [Test]
        public void SaveNewTakesTheGivenNameOrTheNextUserName()
        {
            var p = New(new PanelState(_layout));
            Assert.AreEqual("USER 001", p.NextUserName());
            Assert.AreEqual("DARK RAIN", p.Name(p.SaveNew(1, "  dark rain ")));
            Assert.AreEqual("USER 001", p.Name(p.SaveNew(1, "   ")), "an empty name falls back to USER 00n");
            Assert.AreEqual("USER 002", p.NextUserName());
        }
    }
}
