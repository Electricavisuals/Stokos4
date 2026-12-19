using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace Stokos.Panel
{
    /// <summary>Where the user's presets are kept (PlayerPrefs in the app, memory in tests).</summary>
    public interface IPresetStore
    {
        string Get(string key);
        void Set(string key, string value);
        void Delete(string key);
    }

    /// <summary><see cref="IPresetStore"/> on PlayerPrefs.</summary>
    public sealed class PlayerPrefsPresetStore : IPresetStore
    {
        public string Get(string key) => PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key) : null;

        public void Set(string key, string value)
        {
            PlayerPrefs.SetString(key, value);
            PlayerPrefs.Save();
        }

        public void Delete(string key)
        {
            PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
        }
    }

    /// <summary>
    /// Module presets (the "P" button). A preset is the sound of ONE module (its 10 band faders,
    /// range faders, clock knob, note knob, galeta, switches), saved from any module and loadable into
    /// any module. Not stored: the module's on/off toggle (loading switches the module on),
    /// unassigned controls, the UI toggles and the bang.
    /// The list: first the factory presets (read only, never overwritten), then the user's, which
    /// grows as the user saves ("USER 001", "USER 002"…; renamable, deletable).
    /// Data format: "ROLE=value;..." by role (band faders "BandWeight0".."BandWeight9"), invariant
    /// culture, so a preset fits every module.
    /// </summary>
    public sealed class PanelPresets
    {
        public const int ModuleCount = 4;
        public const int MaxNameLength = 16;

        /// <summary>User presets: one string, entries "name\tdata" separated by new lines.</summary>
        const string UserKey = "stokos.userpresets";
        /// <summary>Before 2026-12-19: four overwritable slots "stokos.modulepreset.0..3" (migrated).</summary>
        const string OldSlotKey = "stokos.modulepreset.";

        /// <summary>
        /// Factory presets. INIT 1-4: each module of Albert's start-up sound (the CSV initial values,
        /// 2026-12-19), loadable into any module. MELODY, TEXTURE, DRONE: PROVISIONAL first guesses.
        /// </summary>
        public static readonly string[] FactoryNames = { "INIT 1", "INIT 2", "INIT 3", "INIT 4", "MELODY", "TEXTURE", "DRONE" };
        public static int FactoryCount => FactoryNames.Length;

        readonly PanelState _state;
        readonly IPresetStore _store;
        // Per module (1..4): role key -> control index.
        readonly Dictionary<string, int>[] _byKey = new Dictionary<string, int>[ModuleCount + 1];
        readonly int[] _current = { -1, -1, -1, -1, -1 };
        readonly List<string> _userNames = new List<string>();
        readonly List<string> _userData = new List<string>();

        /// <summary>Raised after a preset is loaded, saved, renamed or deleted.</summary>
        public event Action Changed;

        public PanelPresets(PanelState state, IPresetStore store = null)
        {
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _store = store ?? new PlayerPrefsPresetStore();
            for (int m = 1; m <= ModuleCount; m++) _byKey[m] = new Dictionary<string, int>();
            var list = state.Layout.controls;
            for (int i = 0; i < list.Count; i++)
                if (IsStored(list[i])) _byKey[list[i].module][Key(list[i])] = i;
            ReadUser();
        }

        /// <summary>True for the controls a module preset holds.</summary>
        public static bool IsStored(PanelControlDef c) =>
            c.module >= 1 && c.module <= ModuleCount &&
            c.kind != ControlKind.Toggle && c.kind != ControlKind.Bang &&
            c.role != ControlRole.Unassigned;

        /// <summary>Module-independent name of a control: its role (band faders with their band).</summary>
        public static string Key(PanelControlDef c) =>
            c.role == ControlRole.BandWeight ? "BandWeight" + c.roleIndex.ToString(CultureInfo.InvariantCulture) : c.role.ToString();

        // ---------- the list ----------

        /// <summary>Factory presets, then the user's.</summary>
        public int Count => FactoryCount + _userNames.Count;

        public bool IsUser(int index) => index >= FactoryCount && index < Count;

        public string Name(int index) =>
            index < 0 || index >= Count ? "" : index < FactoryCount ? FactoryNames[index] : _userNames[index - FactoryCount];

        /// <summary>Last preset loaded into or saved from a module, or -1.</summary>
        public int Current(int module) => module >= 1 && module <= ModuleCount ? _current[module] : -1;

        /// <summary>Loads a preset into a module and switches the module on.</summary>
        public void Load(int index, int module)
        {
            if (index < 0 || index >= Count || module < 1 || module > ModuleCount) return;
            Apply(module, index < FactoryCount ? Factory(index, module) : _userData[index - FactoryCount]);
            int mute = _state.IndexOf(module, ControlRole.Mute);
            if (mute >= 0) _state.Set(mute, 1f);
            _current[module] = index;
            Changed?.Invoke();
        }

        /// <summary>Saves a module's sound as a new user preset ("USER 00n"); returns its index.</summary>
        public int SaveNew(int module) => SaveNew(module, null);

        /// <summary>
        /// Saves the module as a new user preset with the given name (cleaned; empty or null gives the
        /// next free "USER 00n"). Returns its index.
        /// </summary>
        public int SaveNew(int module, string name)
        {
            name = CleanName(name);
            _userNames.Add(name.Length > 0 ? name : NextUserName());
            _userData.Add(Capture(module));
            WriteUser();
            int index = Count - 1;
            if (module >= 1 && module <= ModuleCount) _current[module] = index;
            Changed?.Invoke();
            return index;
        }

        /// <summary>Renames a user preset (factory ones are read only). Empty names are ignored.</summary>
        public bool Rename(int index, string name)
        {
            if (!IsUser(index)) return false;
            name = CleanName(name);
            if (name.Length == 0) return false;
            _userNames[index - FactoryCount] = name;
            WriteUser();
            Changed?.Invoke();
            return true;
        }

        /// <summary>Deletes a user preset (factory ones are read only).</summary>
        public bool Delete(int index)
        {
            if (!IsUser(index)) return false;
            _userNames.RemoveAt(index - FactoryCount);
            _userData.RemoveAt(index - FactoryCount);
            for (int m = 1; m <= ModuleCount; m++)
            {
                if (_current[m] == index) _current[m] = -1;
                else if (_current[m] > index) _current[m]--;
            }
            WriteUser();
            Changed?.Invoke();
            return true;
        }

        /// <summary>Upper case, no separators, at most <see cref="MaxNameLength"/> characters.</summary>
        public static string CleanName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            var sb = new StringBuilder();
            foreach (char ch in name.Trim().ToUpperInvariant())
            {
                if (ch == '\t' || ch == '\n' || ch == '\r') continue;
                sb.Append(ch);
                if (sb.Length >= MaxNameLength) break;
            }
            return sb.ToString().Trim();
        }

        /// <summary>The next free "USER 00n" name (the suggestion when saving).</summary>
        public string NextUserName()
        {
            int n = 1;
            for (;;)
            {
                string name = "USER " + n.ToString("000", CultureInfo.InvariantCulture);
                if (!_userNames.Contains(name)) return name;
                n++;
            }
        }

        void ReadUser()
        {
            _userNames.Clear();
            _userData.Clear();
            string all = _store.Get(UserKey);
            if (!string.IsNullOrEmpty(all))
            {
                foreach (var line in all.Split('\n'))
                {
                    int tab = line.IndexOf('\t');
                    if (tab <= 0) continue;
                    _userNames.Add(line.Substring(0, tab));
                    _userData.Add(line.Substring(tab + 1));
                }
            }

            // Migration: the old four slots become user presets, the slot keys go.
            bool migrated = false;
            for (int slot = 0; slot < 4; slot++)
            {
                string old = _store.Get(OldSlotKey + slot);
                if (old == null) continue;
                _userNames.Add(NextUserName());
                _userData.Add(old);
                _store.Delete(OldSlotKey + slot);
                migrated = true;
            }
            if (migrated) WriteUser();
        }

        void WriteUser()
        {
            var sb = new StringBuilder();
            for (int i = 0; i < _userNames.Count; i++)
            {
                if (i > 0) sb.Append('\n');
                sb.Append(_userNames[i]).Append('\t').Append(_userData[i]);
            }
            _store.Set(UserKey, sb.ToString());
        }

        // ---------- data ----------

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

        /// <summary>Sets a module from preset data, in layout order. Unknown keys are skipped;
        /// controls not in the data keep their value.</summary>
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
        /// Factory preset data for loading into a module.
        /// 0-3 INIT 1-4: the start-up values of module 1-4, whatever the target module.
        /// 4 MELODY: weight on the middle bands, moderate clock, sine.
        /// 5 TEXTURE: every band, fast clock, triangle.
        /// 6 DRONE: the lowest bands only, slow clock, sine.
        /// MELODY, TEXTURE and DRONE keep the target module's start-up values for the other controls.
        /// </summary>
        public string Factory(int index, int module)
        {
            var sb = new StringBuilder();
            bool init = index >= 0 && index < ModuleCount;
            int source = init ? index + 1 : module;
            foreach (var c in _state.Layout.controls)
            {
                if (c.module != source || !IsStored(c)) continue;
                Append(sb, Key(c), init ? c.initialValue : FactoryValue(index, c));
            }
            return sb.ToString();
        }

        static void Append(StringBuilder sb, string key, float v)
        {
            if (sb.Length > 0) sb.Append(';');
            sb.Append(key).Append('=').Append(v.ToString("R", CultureInfo.InvariantCulture));
        }

        static float FactoryValue(int index, PanelControlDef c)
        {
            int band = c.roleIndex; // 0 (low) .. 9 (high)
            switch (c.role)
            {
                case ControlRole.BandWeight:
                    switch (index)
                    {
                        case 4: return band >= 3 && band <= 6 ? (band == 4 || band == 5 ? 1f : 0.6f) : 0.05f;
                        case 5: return 0.8f;
                        default: return band <= 2 ? 1f : 0f;
                    }
                case ControlRole.ClockSpeed:
                    return index == 4 ? 0.8f : index == 5 ? 1f : 0.2f;
                case ControlRole.Waveform:
                    return index == 5 ? 1f : 0f; // 0 sine, 1 triangle
                default:
                    return c.initialValue;
            }
        }
    }
}
