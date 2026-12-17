using Stokos.Panel;
using UnityEngine;
using UnityEngine.UIElements;

namespace Stokos.UI
{
    /// <summary>
    /// The panel: fills the screen, keeps it at 2670:1600 (letterbox), draws the background and
    /// the 79 controls in the current skin (photo, clean photo or vector, chosen with the "C"
    /// button), handles the help toggle and the sliding start-up credit.
    /// Children are laid out in panel pixels; the whole panel is scaled to the screen.
    /// </summary>
    public sealed class PanelView : VisualElement
    {
        public const string Credit = "Stokos 4 synth, by Lluís Callejo (1974), Virtual release by Albert Callejo Amat";

        static readonly Color Backdrop = new Color32(28, 28, 28, 255);
        static readonly Color CreditColor = new Color32(210, 205, 193, 160);
        const float CreditSeconds = 25f;

        readonly PanelState _state;
        readonly VisualElement _panel;
        readonly VectorBackground _vectorBackground;
        readonly ControlElement[] _controls;
        readonly Label _credit;
        readonly int _skinIndex, _helpIndex;
        IVisualElementScheduledItem _creditTask;
        float _creditStart;

        public PanelView(PanelState state)
        {
            _state = state;
            var layout = state.Layout;
            name = "stokos-root";
            style.position = Position.Absolute;
            style.left = 0;
            style.top = 0;
            style.right = 0;
            style.bottom = 0;
            style.backgroundColor = Backdrop;
            style.overflow = Overflow.Hidden;

            _panel = new VisualElement { name = "stokos-panel" };
            _panel.style.position = Position.Absolute;
            _panel.style.width = layout.size.x;
            _panel.style.height = layout.size.y;
            _panel.style.transformOrigin = new TransformOrigin(0, 0);
            Add(_panel);

            _vectorBackground = new VectorBackground(layout.size);
            _panel.Add(_vectorBackground);

            _controls = new ControlElement[layout.controls.Count];
            for (int i = 0; i < layout.controls.Count; i++)
            {
                var c = Create(state, i);
                _controls[i] = c;
                _panel.Add(c);
            }

            _skinIndex = state.IndexOf(0, ControlRole.Skin);
            _helpIndex = state.IndexOf(0, ControlRole.Help);

            _credit = new Label(Credit) { pickingMode = PickingMode.Ignore };
            _credit.style.position = Position.Absolute;
            _credit.style.bottom = 4;
            _credit.style.fontSize = 36;
            _credit.style.color = CreditColor;
            _credit.style.whiteSpace = WhiteSpace.NoWrap;
            _credit.style.left = layout.size.x;
            _panel.Add(_credit);

            state.Changed += OnChanged;
            RegisterCallback<GeometryChangedEvent>(_ => FitPanel());
            RegisterCallback<AttachToPanelEvent>(_ => StartCredit());
            RegisterCallback<DetachFromPanelEvent>(_ => _state.Changed -= OnChanged);

            UpdateSkin();
        }

        static ControlElement Create(PanelState state, int i)
        {
            var def = state.Layout.controls[i];
            if (def.role == ControlRole.Skin) return new SkinControl(state, i);
            switch (def.kind)
            {
                case ControlKind.Fader: return new FaderControl(state, i);
                case ControlKind.Knob: return new KnobControl(state, i);
                case ControlKind.Switch2:
                case ControlKind.Switch3: return new SwitchControl(state, i);
                case ControlKind.Rotary: return new RotaryControl(state, i);
                case ControlKind.Toggle: return new ToggleControl(state, i);
                default: return new BangControl(state, i);
            }
        }

        void OnChanged(int index, float value)
        {
            var c = _controls[index];
            c.Refresh(value);
            if (c.IsVector) c.MarkDirtyRepaint();
            if (index == _skinIndex || index == _helpIndex) UpdateSkin();
        }

        /// <summary>Current skin: <see cref="SkinControl.Photo"/>, CleanPhoto or Vector.</summary>
        public int Skin => _skinIndex >= 0 ? Mathf.RoundToInt(_state[_skinIndex]) : SkinControl.Photo;

        bool HelpOn => _helpIndex >= 0 && _state[_helpIndex] > 0.5f;

        void UpdateSkin()
        {
            var layout = _state.Layout;
            bool help = HelpOn;
            // The help sheet is a photo, so help is always shown in the photo skin.
            bool vector = Skin == SkinControl.Vector && !help;

            Sprite bg = help ? layout.help
                : vector ? null
                : Skin == SkinControl.CleanPhoto ? layout.backgroundClean
                : layout.background;
            _panel.style.backgroundImage = bg != null ? new StyleBackground(bg) : new StyleBackground(StyleKeyword.None);
            _vectorBackground.style.display = vector ? DisplayStyle.Flex : DisplayStyle.None;
            style.backgroundColor = vector ? VectorTheme.Backdrop : Backdrop;

            foreach (var c in _controls)
            {
                c.SetVector(vector);
                // In help mode only the toggles are shown (and usable), as in the old app.
                c.style.display = !help || c.Def.kind == ControlKind.Toggle ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        void FitPanel()
        {
            var size = _state.Layout.size;
            float w = resolvedStyle.width, h = resolvedStyle.height;
            if (float.IsNaN(w) || float.IsNaN(h) || w <= 0 || h <= 0) return;
            float s = Mathf.Min(w / size.x, h / size.y);
            _panel.style.scale = new Scale(new Vector2(s, s));
            _panel.style.left = (w - size.x * s) * 0.5f;
            _panel.style.top = (h - size.y * s) * 0.5f;
        }

        void StartCredit()
        {
            _creditStart = Time.realtimeSinceStartup;
            _creditTask?.Pause();
            _creditTask = schedule.Execute(StepCredit).Every(16);
        }

        void StepCredit()
        {
            float t = (Time.realtimeSinceStartup - _creditStart) / CreditSeconds;
            float width = _credit.resolvedStyle.width;
            if (float.IsNaN(width)) width = 1600f;
            if (t >= 1f)
            {
                _credit.style.display = DisplayStyle.None;
                _creditTask.Pause();
                return;
            }
            float panelWidth = _state.Layout.size.x;
            _credit.style.left = Mathf.Lerp(panelWidth, -width, t);
        }
    }
}
