using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace Stokos.Panel
{
    /// <summary>
    /// Four module preset slots (the "PRESET" button of the top strip). A preset is the sound of ONE
    /// module (its 10 band faders, range faders, clock knob, note knob, galeta, switches), saved from
    /// any module and loadable into any module: e.g. a melody on module 1 and a texture on module 3.
    /// Not stored: the module's on/off toggle (loading switches the module on), unassigned controls,
    /// the UI toggles and the bang.
    /// Each slot starts with a factory preset; saving overwrites it in PlayerPrefs
    /// (<see cref="Reset"/> brings the factory one back).
    /// Data format: "ROLE=value;..." by role (band faders "BandWeight0".."BandWeight9"), invariant
    /// culture, so a preset fits every module.
    /// </summary>
    public sealed class PanelPresets
    {
        public const int SlotCount = 4;
        public const int ModuleCount = 4;
        const string PrefsKey = "stokos.modulepreset.";

        /// <summary>Factory presets. PROVISIONAL: the sound of 2-4 is a first guess, to be tuned by ear.</summary>
        public static readonly string[] FactoryNames = { "ORIGINAL", "MELODY", "TEXTURE", "DRONE" };

        readonly PanelState _state;
        // Per module (1..4): role key -> control index.
        readonly Dictionary<string, int>[] _byKey = new Dictionary<string, int>[ModuleCount + 1];
        readonly int[] _current = { -1, -1, -1, -1, -1 };

        /// <summary>Raised after a slot is loaded, saved or reset.</summary>
        public event Action Changed;

        public PanelPresets(PanelState state)
        {
            _state = state ?? throw new ArgumentNullException(nameof(state));
            for (int m = 1; m <= ModuleCount; m++) _byKey[m] = new Dictionary<string, int>();
            var list = state.Layout.controls;
            for (int i = 0; i < list.Count; i++)
                if (IsStored(list[i])) _byKey[list[i].module][Key(list[i])] = i;
        }

        /// <summary>True for the controls a module preset holds.</summary>
        public static bool IsStored(PanelControlDef c) =>
            c.module >= 1 && c.module <= ModuleCount &&
            c.kind != ControlKind.Toggle && c.kind != ControlKind.Bang &&
            c.role != ControlRole.Unassigned;

        /// <summary>Module-independent name of a control: its role (band faders with their band).</summary>
        public static string Key(PanelControlDef c) =>
            c.role == ControlRole.BandWeight ? "BandWeight" + c.roleIndex.ToString(CultureInfo.InvariantCulture) : c.role.ToString();

        /// <summary>Last slot loaded into or saved from a module, or -1.</summary>
        public int Current(int module) => module >= 1 && module <= ModuleCount ? _current[module] : -1;

        /// <summary>True when the slot holds a preset saved by the user.</summary>
        public bool IsUser(int slot) => PlayerPrefs.HasKey(PrefsKey + slot);

        public string Name(int slot) => IsUser(slot) ? $"USER {slot + 1}" : FactoryNames[slot];

        /// <summary>Loads a slot into a module and switches the module on.</summary>
        public void Load(int slot, int module)
        {
            Apply(module, IsUser(slot) ? PlayerPrefs.GetString(PrefsKey + slot) : Factory(slot, module));
            int mute = _state.IndexOf(module, ControlRole.Mute);
            if (mute >= 0) _state.Set(mute, 1f);
            _current[module] = slot;
            Changed?.Invoke();
        }

        /// <summary>Saves a module's sound into a slot.</summary>
        public void Save(int slot, int module)
        {
            PlayerPrefs.SetString(PrefsKey + slot, Capture(module));
            PlayerPrefs.Save();
            _current[module] = slot;
            Changed?.Invoke();
        }

        /// <summary>Forgets the user's preset in a slot (the factory one comes back).</summary>
        public void Reset(int slot)
        {
            PlayerPrefs.DeleteKey(PrefsKey + slot);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        /// <summary>The stored controls of a module, by role.</summary>
        public string Capture(int module)
        {
            var sb = new StringBuilder();
            var list = _state.Layout.controls;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].module != module || !IsStored(list[i])) continue;
                Append(sb, Key(list[i]), _state[i]);
            }
            return sb.ToString();
        }

        /// <summary>Sets a module from preset data, in layout order (the galeta before the clock knob,
        /// so the stored knob wins). Unknown keys are skipped; controls not in the data keep their value.</summary>
        public void Apply(int module, string data)
        {
            if (string.IsNullOrEmpty(data) || module < 1 || module > ModuleCount) return;
            var values = new float?[_state.Count];
            foreach (var pair in data.Split(';'))
            {
                int eq = pair.IndexOf('=');
                if (eq <= 0) continue;
                if (!_byKey[module].TryGetValue(pair.Substring(0, eq), out int index)) continue;
                if (float.TryParse(pair.Substring(eq + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out float v))
                    values[index] = v;
            }
            for (int i = 0; i < values.Length; i++)
                if (values[i].HasValue) _state.Set(i, values[i].Value);
        }

        /// <summary>
        /// Factory preset of a slot for a module. 1 ORIGINAL: the module as in the photo.
        /// 2 MELODY: weight on the middle bands, moderate clock, sine.
        /// 3 TEXTURE: every band, fast clock, triangle.
        /// 4 DRONE: the lowest bands only, slow clock, sine.
        /// Other controls keep the module's photo values.
        /// </summary>
        public string Factory(int slot, int module)
        {
            var sb = new StringBuilder();
            foreach (var c in _state.Layout.controls)
            {
                if (c.module != module || !IsStored(c)) continue;
                Append(sb, Key(c), FactoryValue(slot, c));
            }
            return sb.ToString();
        }

        static void Append(StringBuilder sb, string key, float v)
        {
            if (sb.Length > 0) sb.Append(';');
            sb.Append(key).Append('=').Append(v.ToString("R", CultureInfo.InvariantCulture));
        }

        static float FactoryValue(int slot, PanelControlDef c)
        {
            if (slot <= 0 || slot >= SlotCount) return c.initialValue;
            int band = c.roleIndex; // 0 (low) .. 9 (high)
            switch (c.role)
            {
                case ControlRole.BandWeight:
                    switch (slot)
                    {
                        case 1: return band >= 3 && band <= 6 ? (band == 4 || band == 5 ? 1f : 0.6f) : 0.05f;
                        case 2: return 0.8f;
                        default: return band <= 2 ? 1f : 0f;
                    }
                case ControlRole.ClockSpeed:
                    return slot == 1 ? 0.45f : slot == 2 ? 0.9f : 0.1f;
                case ControlRole.Waveform:
                    return slot == 2 ? 1f : 0f; // 0 sine, 1 triangle
                default:
                    return c.initialValue;
            }
        }
    }
}
