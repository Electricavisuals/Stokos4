using Stokos.Panel;
using UnityEngine;
using UnityEngine.UIElements;

namespace Stokos.UI
{
    /// <summary>
    /// The photo skin of the panel: fills the screen, keeps the panel at 2670:1600 (letterbox),
    /// draws the photo and the 79 controls, and handles the UI-only toggles
    /// (clean background, help) and the sliding start-up credit.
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
        readonly ControlElement[] _controls;
        readonly Label _credit;
        readonly int _cleanIndex, _helpIndex;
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

            _controls = new ControlElement[layout.controls.Count];
            for (int i = 0; i < layout.controls.Count; i++)
            {
                var c = Create(state, i);
                _controls[i] = c;
                _panel.Add(c);
            }

            _cleanIndex = state.IndexOf(0, ControlRole.CleanBackground);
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

            UpdateBackground();
        }

        static ControlElement Create(PanelState state, int i)
        {
            switch (state.Layout.controls[i].kind)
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
            _controls[index].Refresh(value);
            if (index == _cleanIndex || index == _helpIndex) UpdateBackground();
        }

        bool IsOn(int index) => index >= 0 && _state[index] > 0.5f;

        void UpdateBackground()
        {
            var layout = _state.Layout;
            bool help = IsOn(_helpIndex);
            var bg = help ? layout.help : IsOn(_cleanIndex) ? layout.backgroundClean : layout.background;
            _panel.style.backgroundImage = bg != null ? new StyleBackground(bg) : new StyleBackground(StyleKeyword.None);

            // In help mode only the toggles are shown (and usable), as in the old app.
            foreach (var c in _controls)
                c.style.display = !help || c.Def.kind == ControlKind.Toggle ? DisplayStyle.Flex : DisplayStyle.None;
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
