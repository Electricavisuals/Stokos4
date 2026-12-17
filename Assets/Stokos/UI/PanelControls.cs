using Stokos.Panel;
using UnityEngine;
using UnityEngine.UIElements;
using T = Stokos.UI.VectorTheme;

namespace Stokos.UI
{
    /// <summary>
    /// Vertical fader. The cap goes to the finger; with a <see cref="FaderSweep"/> a finger sliding
    /// sideways or diagonally sets every fader it passes (draw a curve over the group).
    /// Without one it falls back to a relative drag.
    /// </summary>
    public sealed class FaderControl : ControlElement
    {
        readonly VisualElement _cap;

        /// <summary>Shared stroke gesture of all the faders (set by the panel).</summary>
        public FaderSweep Sweep { get; set; }

        public FaderControl(PanelState state, int index) : base(state, index)
        {
            _cap = AddSprite(Def.sprite, Def.position);
            Refresh(Value);
        }

        float Travel => Mathf.Max(1f, Def.faderBottomY - Def.faderTopY);
        float CapY(float value) => Mathf.Lerp(Def.faderBottomY, Def.faderTopY, value);

        /// <summary>Puts the cap at a panel height (clamped to the travel).</summary>
        public void SetFromY(float y) => SetValue(Mathf.InverseLerp(Def.faderBottomY, Def.faderTopY, y));

        protected override void OnPress(Vector2 panelPos) => Sweep?.Stroke(panelPos, panelPos);

        protected override void OnDrag(Vector2 panelPos, Vector2 delta)
        {
            if (Sweep != null) Sweep.Stroke(panelPos - delta, panelPos);
            else SetValue(Value - delta.y / Travel);
        }

        public override void Refresh(float value) => PlaceSprite(_cap, new Vector2(Def.position.x, CapY(value)));

        protected override void DrawVector(Painter2D p)
        {
            const float capH = 30f;
            float x = Def.position.x;
            float capY = CapY(Value);
            var top = Local(x, Def.faderTopY - capH * 0.5f);
            var bottom = Local(x, Def.faderBottomY + capH * 0.5f);
            T.Line(p, top, bottom, T.Slot, 10f);
            T.Line(p, Local(x, capY), bottom, T.WithAlpha(Accent, 0.85f), 10f);

            float capW = Mathf.Min(Def.hitZone.width - 6f, 58f);
            var c = Local(x, capY);
            var cap = new Rect(c.x - capW * 0.5f, c.y - capH * 0.5f, capW, capH);
            T.FillRoundRect(p, cap, 6f, T.Cream);
            T.Line(p, new Vector2(cap.xMin + 7f, c.y), new Vector2(cap.xMax - 7f, c.y), Accent, 4f);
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
        float AngleOf(float value) => Mathf.Lerp(Def.minAngleDegrees, Def.maxAngleDegrees, value);

        protected override void OnDrag(Vector2 panelPos, Vector2 delta) =>
            SetValue(Value + (-delta.y + delta.x * 0.5f) * DegreesPerPixel / Range);

        public override void Refresh(float value) =>
            _line.style.rotate = new Rotate(new Angle(AngleOf(value), AngleUnit.Degree));

        protected override void DrawVector(Painter2D p)
        {
            var c = Local(Def.position);
            float r = Mathf.Min(Def.hitZone.width, Def.hitZone.height) * 0.5f - 10f;
            float angle = AngleOf(Value);
            T.ArcStroke(p, c, r, Def.minAngleDegrees, Def.maxAngleDegrees, T.Slot, 9f);
            T.ArcStroke(p, c, r, Def.minAngleDegrees, angle, Accent, 9f);
            T.FillCircle(p, c, r * 0.68f, T.Body);
            T.StrokeCircle(p, c, r * 0.68f, T.BodyEdge, 2f);
            var d = T.Direction(angle);
            T.Line(p, c + d * (r * 0.18f), c + d * (r * 0.6f), T.Cream, 7f);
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

        public override void Refresh(float value) =>
            PlaceSprite(_lever, new Vector2(XOf(Mathf.RoundToInt(value)), Def.position.y));

        protected override void DrawVector(Painter2D p)
        {
            const float h = 34f, lever = 15f;
            float y = Def.position.y;
            var a = Local(XOf(0) - 22f, y);
            var b = Local(XOf(Positions - 1) + 22f, y);
            T.FillRoundRect(p, new Rect(a.x, a.y - h * 0.5f, b.x - a.x, h), h * 0.5f, T.Slot);
            for (int i = 0; i < Positions; i++)
                T.FillCircle(p, Local(XOf(i), y), 4f, T.Dim);
            var c = Local(XOf(Mathf.RoundToInt(Value)), y);
            T.FillCircle(p, c, lever, T.Cream);
            T.StrokeCircle(p, c, lever, Accent, 4f);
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

        protected override void DrawVector(Painter2D p)
        {
            var c = Local(Def.position);
            float r = Mathf.Min(Def.hitZone.width, Def.hitZone.height) * 0.5f - 8f;
            int current = Mathf.RoundToInt(Value) % 12;
            for (int k = 0; k < 12; k++)
            {
                var d = T.Direction(k * 30f);
                bool on = k == current;
                T.Line(p, c + d * (r * (on ? 0.7f : 0.8f)), c + d * r, on ? Accent : T.Dim, on ? 7f : 4f);
            }
            T.FillCircle(p, c, r * 0.58f, T.Body);
            T.StrokeCircle(p, c, r * 0.58f, T.BodyEdge, 2f);
            var dir = T.Direction(current * 30f);
            T.Line(p, c, c + dir * (r * 0.5f), T.Cream, 7f);
            T.FillCircle(p, c, 6f, T.Cream);
        }
    }

    /// <summary>
    /// On/off button of the top strip: toggles on press. Normal buttons use the original sprites
    /// (glyph included) in the photo skin; wide buttons (<see cref="IsWide"/>) use the glyph-less
    /// wide sprite plus a text label, in the same style.
    /// </summary>
    public class ToggleControl : ControlElement
    {
        /// <summary>Label colours imitating the glyphs of the original buttons.</summary>
        static readonly Color GlyphOff = new Color32(196, 78, 74, 255);
        static readonly Color GlyphOn = new Color32(255, 238, 232, 255);
        static readonly Color GlyphOutline = new Color32(70, 8, 8, 255);

        readonly VisualElement _image;
        readonly Label _label;

        public ToggleControl(PanelState state, int index) : base(state, index)
        {
            _image = AddSprite(Def.sprite, Def.position);
            var size = new Vector2(IsWide ? WideWidth : 76f, 60f);
            // Normal buttons: the photo sprite carries the glyph, the label is for the vector skin only.
            _label = AddLabel(LabelText, LabelCentre, size, IsWide ? 24f : 34f, IsWide ? SkinPart.Both : SkinPart.Vector);
            if (IsWide) _label.style.letterSpacing = 2f;
            Refresh(Value);
        }

        /// <summary>Wide buttons of V2 (skin, config).</summary>
        protected bool IsWide => Def.role == ControlRole.Skin || Def.role == ControlRole.Config;
        protected const float WideWidth = 116f;

        protected virtual string LabelText => Def.role switch
        {
            ControlRole.Mute => Def.module.ToString(),
            ControlRole.Help => "!",
            ControlRole.Skin => "C",
            ControlRole.Config => "CONFIG",
            _ => "",
        };

        protected virtual Vector2 LabelCentre => Def.position;

        protected bool Lit => Value > 0.5f;

        protected override void OnPress(Vector2 panelPos) => SetValue(Lit ? 0 : 1);

        public override void Refresh(float value)
        {
            var frames = Def.frames;
            SetSprite(_image, frames != null && frames.Length == 2 ? frames[value > 0.5f ? 1 : 0] : Def.sprite);
            StyleLabel(_label, value > 0.5f);
        }

        protected override void OnSkinChanged() => StyleLabel(_label, Lit);

        /// <summary>Colours a label for the current skin and state.</summary>
        protected void StyleLabel(Label l, bool lit)
        {
            if (IsVector)
            {
                l.style.color = lit ? T.Slot : T.Dim;
                l.style.unityTextOutlineWidth = 0f;
            }
            else
            {
                l.style.color = lit ? GlyphOn : GlyphOff;
                l.style.unityTextOutlineWidth = lit ? 1.2f : 0.6f;
                l.style.unityTextOutlineColor = GlyphOutline;
            }
        }

        protected Rect VectorRect()
        {
            var c = Local(Def.position);
            float w = IsWide ? WideWidth : 76f;
            return new Rect(c.x - w * 0.5f, c.y - 30f, w, 60f);
        }

        protected override void DrawVector(Painter2D p)
        {
            var r = VectorRect();
            if (Lit)
            {
                T.FillRoundRect(p, new Rect(r.x - 6f, r.y - 6f, r.width + 12f, r.height + 12f), 14f, T.WithAlpha(Accent, 0.25f));
                T.FillRoundRect(p, r, 10f, Accent);
            }
            else
            {
                T.FillRoundRect(p, r, 10f, T.Body);
                p.strokeColor = T.BodyEdge;
                p.lineWidth = 2f;
                T.RoundRect(p, r, 10f);
                p.Stroke();
            }
        }
    }

    /// <summary>
    /// The wide "C" button: chooses the panel skin. A single tap flips photo / clean photo, as the
    /// old toggle did; the third tap of a quick burst (each tap within <see cref="MaxTapGap"/> of the
    /// previous one) switches to the vector skin; from the vector skin a tap goes back to the photo.
    /// Three pips show the current skin. Lit when the skin is not the plain photo.
    /// </summary>
    public sealed class SkinControl : ToggleControl
    {
        public const int Photo = 0, CleanPhoto = 1, Vector = 2;

        /// <summary>Longest pause between taps of one burst, in seconds.</summary>
        public const float MaxTapGap = 0.7f;

        const float PipSize = 10f;
        static readonly Color PipOffPhoto = new Color32(90, 20, 20, 255);

        readonly VisualElement[] _pips = new VisualElement[3];
        float _lastTap = -10f;
        int _taps;

        public SkinControl(PanelState state, int index) : base(state, index)
        {
            for (int i = 0; i < 3; i++)
            {
                var pip = new VisualElement();
                pip.style.position = Position.Absolute;
                pip.style.width = PipSize;
                pip.style.height = PipSize;
                float r = PipSize * 0.5f;
                pip.style.borderTopLeftRadius = pip.style.borderTopRightRadius = r;
                pip.style.borderBottomLeftRadius = pip.style.borderBottomRightRadius = r;
                var c = new Vector2(Def.position.x + 6f + i * 15f, Def.position.y + 1f);
                pip.style.left = c.x - r - Def.hitZone.x;
                pip.style.top = c.y - r - Def.hitZone.y;
                AddPart(pip, SkinPart.Both);
                _pips[i] = pip;
            }
            Refresh(Value);
        }

        protected override Vector2 LabelCentre => new Vector2(Def.position.x - 30f, Def.position.y);

        protected override void OnPress(Vector2 panelPos)
        {
            float now = Time.realtimeSinceStartup;
            _taps = now - _lastTap <= MaxTapGap ? _taps + 1 : 1;
            _lastTap = now;

            int current = Mathf.RoundToInt(Value);
            int next = _taps % 3 == 0 ? Vector : current == Photo ? CleanPhoto : Photo;
            SetValue(next);
        }

        public override void Refresh(float value)
        {
            base.Refresh(value);
            UpdatePips();
        }

        protected override void OnSkinChanged()
        {
            base.OnSkinChanged();
            UpdatePips();
        }

        void UpdatePips()
        {
            if (_pips[0] == null) return; // called from the base constructor
            int skin = Mathf.RoundToInt(Value);
            bool lit = Lit;
            for (int i = 0; i < 3; i++)
            {
                bool on = i == skin;
                Color c = IsVector
                    ? (on ? (lit ? T.Slot : T.Cream) : (lit ? T.WithAlpha(T.Slot, 0.35f) : T.Dim))
                    : (on ? Color.white : lit ? new Color32(150, 30, 30, 255) : PipOffPhoto);
                _pips[i].style.backgroundColor = c;
            }
        }
    }

    /// <summary>Momentary push button: fires on press and lights while held (at least <see cref="MinFlashMs"/>).</summary>
    public sealed class BangControl : ControlElement
    {
        const long MinFlashMs = 150;

        readonly VisualElement _image;
        float _pressedAt;
        bool _lit;
        IVisualElementScheduledItem _off;

        public BangControl(PanelState state, int index) : base(state, index)
        {
            _image = AddSprite(Def.sprite, Def.position);
            Light(false);
        }

        void Light(bool on)
        {
            _lit = on;
            var frames = Def.frames;
            SetSprite(_image, frames != null && frames.Length == 2 ? frames[on ? 1 : 0] : Def.sprite);
            MarkDirtyRepaint();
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

        protected override void DrawVector(Painter2D p)
        {
            var c = Local(Def.position);
            if (_lit)
            {
                T.FillCircle(p, c, 34f, T.WithAlpha(T.Cream, 0.25f));
                T.FillCircle(p, c, 22f, T.Cream);
            }
            else
            {
                T.FillCircle(p, c, 22f, T.Body);
            }
            T.StrokeCircle(p, c, 22f, T.Cream, 3f);
        }
    }
}
