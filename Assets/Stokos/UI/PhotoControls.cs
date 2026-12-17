using Stokos.Panel;
using UnityEngine;
using UnityEngine.UIElements;

namespace Stokos.UI
{
    /// <summary>Vertical fader. Relative drag: the cap follows the finger from where it was grabbed (no jump).</summary>
    public sealed class FaderControl : ControlElement
    {
        readonly VisualElement _cap;

        public FaderControl(PanelState state, int index) : base(state, index)
        {
            _cap = AddSprite(Def.sprite, Def.position);
            Refresh(Value);
        }

        float Travel => Mathf.Max(1f, Def.faderBottomY - Def.faderTopY);

        protected override void OnDrag(Vector2 panelPos, Vector2 delta) => SetValue(Value - delta.y / Travel);

        public override void Refresh(float value)
        {
            float y = Mathf.Lerp(Def.faderBottomY, Def.faderTopY, value);
            PlaceSprite(_cap, new Vector2(Def.position.x, y));
        }
    }

    /// <summary>
    /// Rotary knob. Relative vertical drag (up = clockwise), the value comes from the angle
    /// (the old app sent the finger's absolute Y instead). Base and highlight stay still, the line turns.
    /// </summary>
    public sealed class KnobControl : ControlElement
    {
        /// <summary>Degrees per panel pixel of vertical drag.</summary>
        const float DegreesPerPixel = 0.45f;

        readonly VisualElement _line;

        public KnobControl(PanelState state, int index) : base(state, index)
        {
            AddSprite(Def.sprite, Def.position);
            AddSprite(Def.specular, Def.position);
            _line = AddSprite(Def.line, Def.position);
            Refresh(Value);
        }

        float Range => Mathf.Max(1f, Def.maxAngleDegrees - Def.minAngleDegrees);

        protected override void OnDrag(Vector2 panelPos, Vector2 delta) =>
            SetValue(Value + (-delta.y + delta.x * 0.5f) * DegreesPerPixel / Range);

        public override void Refresh(float value)
        {
            float angle = Mathf.Lerp(Def.minAngleDegrees, Def.maxAngleDegrees, value);
            _line.style.rotate = new Rotate(new Angle(angle, AngleUnit.Degree));
        }
    }

    /// <summary>
    /// Lever switch with 2 or 3 positions. Drag: the lever goes to the position nearest the finger.
    /// Tap: a 2-position switch flips; a 3-position one goes to the position nearest the tap
    /// (the centre works, unlike the old app).
    /// </summary>
    public sealed class SwitchControl : ControlElement
    {
        readonly VisualElement _lever;

        public SwitchControl(PanelState state, int index) : base(state, index)
        {
            _lever = AddSprite(Def.sprite, Def.position);
            Refresh(Value);
        }

        int Positions => Def.PositionCount;

        float XOf(int position) => Positions == 2
            ? (position == 0 ? Def.switchLeftX : Def.switchRightX)
            : (position == 0 ? Def.switchLeftX : position == 1 ? Def.switchCenterX : Def.switchRightX);

        int Nearest(float x)
        {
            int best = 0;
            float bestD = float.MaxValue;
            for (int p = 0; p < Positions; p++)
            {
                float d = Mathf.Abs(x - XOf(p));
                if (d < bestD) { bestD = d; best = p; }
            }
            return best;
        }

        protected override void OnDrag(Vector2 panelPos, Vector2 delta) => SetValue(Nearest(panelPos.x));

        protected override void OnRelease(Vector2 panelPos, bool tap, bool cancelled)
        {
            if (!tap || cancelled) return;
            if (Positions == 2) SetValue(1 - Mathf.RoundToInt(Value));
            else SetValue(Nearest(panelPos.x));
        }

        public override void Refresh(float value)
        {
            PlaceSprite(_lever, new Vector2(XOf(Mathf.RoundToInt(value)), Def.position.y));
        }
    }

    /// <summary>12-position rotary switch ("galeta"). Vertical drag steps it (up = clockwise), tap = one step; wraps around.</summary>
    public sealed class RotaryControl : ControlElement
    {
        /// <summary>Panel pixels of vertical drag per step.</summary>
        const float PixelsPerStep = 40f;

        readonly VisualElement _image;
        float _accum;

        public RotaryControl(PanelState state, int index) : base(state, index)
        {
            _image = AddSprite(FrameOf(0), Def.position);
            Refresh(Value);
        }

        Sprite FrameOf(int k) => Def.frames != null && Def.frames.Length == 12 ? Def.frames[k] : Def.sprite;

        protected override void OnPress(Vector2 panelPos) => _accum = 0f;

        protected override void OnDrag(Vector2 panelPos, Vector2 delta)
        {
            _accum += -delta.y + delta.x * 0.5f;
            while (_accum >= PixelsPerStep) { _accum -= PixelsPerStep; SetValue(Value + 1); }
            while (_accum <= -PixelsPerStep) { _accum += PixelsPerStep; SetValue(Value - 1); }
        }

        protected override void OnRelease(Vector2 panelPos, bool tap, bool cancelled)
        {
            if (tap && !cancelled) SetValue(Value + 1);
        }

        public override void Refresh(float value) => SetSprite(_image, FrameOf(Mathf.RoundToInt(value) % 12));
    }

    /// <summary>On/off button: toggles on press.</summary>
    public sealed class ToggleControl : ControlElement
    {
        readonly VisualElement _image;

        public ToggleControl(PanelState state, int index) : base(state, index)
        {
            _image = AddSprite(Def.sprite, Def.position);
            Refresh(Value);
        }

        protected override void OnPress(Vector2 panelPos) => SetValue(Value > 0.5f ? 0 : 1);

        public override void Refresh(float value)
        {
            var frames = Def.frames;
            SetSprite(_image, frames != null && frames.Length == 2 ? frames[value > 0.5f ? 1 : 0] : Def.sprite);
        }
    }

    /// <summary>Momentary push button: fires on press and lights while held (at least <see cref="MinFlashMs"/>).</summary>
    public sealed class BangControl : ControlElement
    {
        const long MinFlashMs = 150;

        readonly VisualElement _image;
        float _pressedAt;
        IVisualElementScheduledItem _off;

        public BangControl(PanelState state, int index) : base(state, index)
        {
            _image = AddSprite(Def.sprite, Def.position);
            Light(false);
        }

        void Light(bool on)
        {
            var frames = Def.frames;
            SetSprite(_image, frames != null && frames.Length == 2 ? frames[on ? 1 : 0] : Def.sprite);
        }

        protected override void OnPress(Vector2 panelPos)
        {
            _off?.Pause();
            _pressedAt = Time.realtimeSinceStartup;
            Light(true);
            State.Bang(Index);
        }

        protected override void OnRelease(Vector2 panelPos, bool tap, bool cancelled)
        {
            long held = (long)((Time.realtimeSinceStartup - _pressedAt) * 1000f);
            if (held >= MinFlashMs) Light(false);
            else _off = schedule.Execute(() => Light(false)).StartingIn(MinFlashMs - held);
        }

        public override void Refresh(float value) { }
    }
}
