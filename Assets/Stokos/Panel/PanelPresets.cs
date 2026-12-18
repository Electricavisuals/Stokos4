using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace Stokos.Panel
{
    /// <summary>
    /// Four preset slots of the whole panel (the "PRESET" button of the top strip).
    /// A preset holds every sound control (faders, knobs, switches, rotaries, module on/off),
    /// not the UI toggles (skin, help, config, presets) nor the bang.
    /// Each slot starts with a factory preset; saving overwrites it in PlayerPrefs
    /// (<see cref="Reset"/> brings the factory one back).
    /// Data format: "CONTROL_NAME=value;..." (invariant culture), by name so it survives layout changes.
    /// </summary>
    public sealed class PanelPresets
    {
        public const int SlotCount = 4;
        const string PrefsKey = "stokos.preset.";

        /// <summary>Factory presets. PROVISIONAL: the sound of 2-4 is a first guess, to be tuned by ear.</summary>
        public static readonly string[] FactoryNames = { "ORIGINAL", "LOW", "HIGH", "STORM" };

        readonly PanelState _state;
        readonly Dictionary<string, int> _byName = new Dictionary<string, int>();

        /// <summary>Last slot loaded or saved, or -1.</summary>
        public int Current { get; private set; } = -1;

        /// <summary>Raised after a slot is loaded, saved or reset.</summary>
        public event Action Changed;

        public PanelPresets(PanelState state)
        {
            _state = state ?? throw new ArgumentNullException(nameof(state));
            var list = state.Layout.controls;
            for (int i = 0; i < list.Count; i++) _byName[list[i].name] = i;
        }

        /// <summary>True for the controls a preset holds.</summary>
        public static bool IsStored(PanelControlDef c) =>
            c.kind != ControlKind.Bang &&
            c.role != ControlRole.Skin && c.role != ControlRole.Help &&
            c.role != ControlRole.Config && c.role != ControlRole.Presets;

        /// <summary>True when the slot holds a preset saved by the user.</summary>
        public bool IsUser(int slot) => PlayerPrefs.HasKey(PrefsKey + slot);

        public string Name(int slot) => IsUser(slot) ? $"USER {slot + 1}" : FactoryNames[slot];

        public void Load(int slot)
        {
            Apply(IsUser(slot) ? PlayerPrefs.GetString(PrefsKey + slot) : Factory(slot));
            Current = slot;
            Changed?.Invoke();
        }

        public void Save(int slot)
        {
            PlayerPrefs.SetString(PrefsKey + slot, Capture());
            PlayerPrefs.Save();
            Current = slot;
            Changed?.Invoke();
        }

        /// <summary>Forgets the user's preset in a slot (the factory one comes back).</summary>
        public void Reset(int slot)
        {
            PlayerPrefs.DeleteKey(PrefsKey + slot);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        /// <summary>The stored controls of the current panel state.</summary>
        public string Capture()
        {
            var sb = new StringBuilder();
            var list = _state.Layout.controls;
            for (int i = 0; i < list.Count; i++)
            {
                if (!IsStored(list[i])) continue;
                if (sb.Length > 0) sb.Append(';');
                sb.Append(list[i].name).Append('=').Append(_state[i].ToString("R", CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        /// <summary>Sets the panel from preset data, in layout order (rotaries before the clock knobs,
        /// so the stored knob wins). Unknown names are skipped; controls not in the data keep their value.</summary>
        public void Apply(string data)
        {
            if (string.IsNullOrEmpty(data)) return;
            var values = new float?[_state.Count];
            foreach (var pair in data.Split(';'))
            {
                int eq = pair.IndexOf('=');
                if (eq <= 0) continue;
                if (!_byName.TryGetValue(pair.Substring(0, eq), out int index)) continue;
                if (!IsStored(_state.Layout.controls[index])) continue;
                if (float.TryParse(pair.Substring(eq + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out float v))
                    values[index] = v;
            }
            for (int i = 0; i < values.Length; i++)
                if (values[i].HasValue) _state.Set(i, values[i].Value);
        }

        /// <summary>
        /// Factory preset of a slot: the panel as in the photo (initial values), and three variations
        /// of it. 1 ORIGINAL: the photo. 2 LOW: weight on the low bands, slow clocks, sine, modules 1-2.
        /// 3 HIGH: weight on the high bands, quicker clocks, triangle, modules 1 and 3.
        /// 4 STORM: alternating bands, fast clocks, square, all four modules.
        /// </summary>
        public string Factory(int slot)
        {
            var sb = new StringBuilder();
            foreach (var c in _state.Layout.controls)
            {
                if (!IsStored(c)) continue;
                float v = FactoryValue(slot, c);
                if (sb.Length > 0) sb.Append(';');
                sb.Append(c.name).Append('=').Append(v.ToString("R", CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        static float FactoryValue(int slot, PanelControlDef c)
        {
            float v = c.initialValue;
            if (slot <= 0 || slot >= SlotCount) return v;
            float b = c.roleIndex / 9f; // band 0 (low) .. 9 (high)
            switch (c.role)
            {
                case ControlRole.BandWeight:
                    return slot == 1 ? 1f - 0.9f * b
                         : slot == 2 ? 0.1f + 0.9f * b
                         : c.roleIndex % 2 == 0 ? 0.9f : 0.3f;
                case ControlRole.ClockSpeed:
                    return slot == 1 ? 0.3f : slot == 2 ? 0.62f : 0.85f;
                case ControlRole.Waveform:
                    return slot - 1; // 0 sine, 1 triangle, 2 square
                case ControlRole.Mute:
                    return slot == 1 ? (c.module <= 2 ? 1f : 0f)
                         : slot == 2 ? (c.module == 1 || c.module == 3 ? 1f : 0f)
                         : 1f;
                default:
                    return v;
            }
        }
    }
}
