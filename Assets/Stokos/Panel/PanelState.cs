using System;

namespace Stokos.Panel
{
    /// <summary>
    /// Current value of every panel control, indexed like <see cref="PanelLayout.controls"/>.
    /// The UI writes it, the sound engine and the app read it; neither knows about the other.
    /// Value conventions (see <see cref="PanelControlDef.initialValue"/>):
    /// fader/knob 0..1, switch/rotary/toggle = integer position, bang = momentary 0/1.
    /// Main thread only.
    /// </summary>
    public sealed class PanelState
    {
        public PanelLayout Layout { get; }

        readonly float[] _values;

        /// <summary>Raised after a control's value changes: (control index, new value).</summary>
        public event Action<int, float> Changed;

        /// <summary>Raised when a bang control is pressed (control index).</summary>
        public event Action<int> Banged;

        public PanelState(PanelLayout layout)
        {
            Layout = layout ?? throw new ArgumentNullException(nameof(layout));
            _values = new float[layout.controls.Count];
            ResetToInitial(notify: false);
        }

        public int Count => _values.Length;

        public float this[int index] => _values[index];

        public float Get(string controlName) => _values[IndexOf(controlName)];

        public int IndexOf(string controlName)
        {
            var list = Layout.controls;
            for (int i = 0; i < list.Count; i++)
                if (list[i].name == controlName) return i;
            throw new ArgumentException($"Unknown control '{controlName}'.", nameof(controlName));
        }

        /// <summary>Index of the first control with this module and role (and role index), or -1.</summary>
        public int IndexOf(int module, ControlRole role, int roleIndex = -1)
        {
            var list = Layout.controls;
            for (int i = 0; i < list.Count; i++)
            {
                var c = list[i];
                if (c.module == module && c.role == role && (roleIndex < 0 || c.roleIndex == roleIndex))
                    return i;
            }
            return -1;
        }

        public void Set(int index, float value)
        {
            value = Sanitize(Layout.controls[index], value);
            if (_values[index] == value) return;
            _values[index] = value;
            Changed?.Invoke(index, value);
        }

        public void Bang(int index) => Banged?.Invoke(index);

        public void ResetToInitial(bool notify = true)
        {
            var list = Layout.controls;
            for (int i = 0; i < list.Count; i++)
            {
                float v = Sanitize(list[i], list[i].initialValue);
                bool changed = _values[i] != v;
                _values[i] = v;
                if (notify && changed) Changed?.Invoke(i, v);
            }
        }

        static float Sanitize(PanelControlDef c, float v)
        {
            switch (c.kind)
            {
                case ControlKind.Fader:
                case ControlKind.Knob:
                    return v < 0f ? 0f : v > 1f ? 1f : v;
                case ControlKind.Bang:
                    return 0f;
                default:
                {
                    int n = c.PositionCount;
                    int p = (int)Math.Round(v);
                    if (c.kind == ControlKind.Rotary) return ((p % n) + n) % n; // wraps around
                    return p < 0 ? 0 : p > n - 1 ? n - 1 : p;
                }
            }
        }
    }
}
