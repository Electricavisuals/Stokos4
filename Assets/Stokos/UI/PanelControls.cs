using Stokos.Panel;
using UnityEngine;
using UnityEngine.UIElements;
using L = Stokos.UI.LineTheme;
using T = Stokos.UI.VectorTheme;

namespace Stokos.UI
{
    /// <summary>
    /// Vertical fader. The cap goes to the finger; with a <see cref="FaderSweep"/> a finger sliding
    /// sideways or diagonally sets every fader it passes (draw a curve over the group).
    /// Without one it falls back to a relative drag.
    /// </summary>
    public sealed class FaderControl : EasedControl
    {
        readonly VisualElement _cap;

        /// <summary>Shared stroke gesture of all the faders (set by the panel).</summary>
        public FaderSweep Sweep { get; set; }

        public FaderControl(PanelState state, int index) : base(state, index)
        {
            _cap = AddSprite(Def.sprite, Def.position);
            _cap.usageHints = UsageHints.DynamicTransform;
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

        /// <summary>Carried from the overview: this fader only, relative (no jump, no sweep).</summary>
        protected override void OnCarry(Vector2 panelPos, Vector2 delta) => SetValue(Value - delta.y / Travel);

        protected override void PlaceSprites() =>
            _cap.style.translate = new Translate(0f, CapY(Shown) - Def.position.y);   // no layout pass, unlike left/top

        protected override void DrawVector(Painter2D p)
        {
            const float capH = 30f;
            float x = Def.position.x;
            float capY = CapY(Shown);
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

        /// <summary>Line skin: an outlined slot filled from the bottom up to the value (band faders red, range faders cream).</summary>
        protected override void DrawLine(Painter2D p)
        {
            const float w = 30f, pad = 16f;
            float x = Def.position.x;
            var top = Local(x - w * 0.5f, Def.faderTopY - pad);
            var slot = new Rect(top.x, top.y, w, Def.faderBottomY - Def.faderTopY + 2f * pad);
            L.Stroke(p, slot, 9f, L.Faint, 2f);
            float capY = Local(x, CapY(Shown)).y;
            float bottom = Local(x, Def.faderBottomY).y;
            var fill = Rect.MinMaxRect(slot.xMin + 5f, capY, slot.xMax - 5f, bottom);
            Color c = Def.role == ControlRole.BandWeight ? L.Red : L.Cream;
            if (fill.height > 1f) L.Fill(p, fill, 4f, T.WithAlpha(c, 0.8f));
            L.GlowLine(p, new Vector2(slot.xMin - 5f, capY), new Vector2(slot.xMax + 5f, capY), L.Cream, 5f);
        }
    }

    /// <summary>
    /// Rotary knob. Relative vertical drag (up = clockwise), the value comes from the angle
    /// (the old app sent the finger's absolute Y instead). Base and highlight stay still, the line turns.
    /// </summary>
    public sealed class KnobControl : EasedControl
    {
        /// <summary>Degrees per panel pixel of vertical drag.</summary>
        const float DegreesPerPixel = 0.45f;

        /// <summary>Degrees the reflection turns when the device leans fully to a side, and stands up fully.</summary>
        const float LightRoll = 150f, LightPitch = 65f;

        readonly VisualElement _line, _specular;

        public KnobControl(PanelState state, int index) : base(state, index)
        {
            AddSprite(Def.sprite, Def.position);
            _specular = AddSprite(Def.specular, Def.position);
            // The turned face's centre in knobSpecular.png (the sprite is a pixel wider on one side).
            _specular.style.transformOrigin = new TransformOrigin(86f, 86.5f);
            _specular.usageHints = UsageHints.DynamicTransform;
            _line = AddSprite(Def.line, Def.position);
            _line.usageHints = UsageHints.DynamicTransform;
            Refresh(Value);
        }

        /// <summary>Turns the reflection on the knob's face with the device's tilt; the pointer line stays.</summary>
        public void SetLight(Vector2 tilt) =>
            _specular.style.rotate = new Rotate(new Angle(tilt.x * LightRoll + tilt.y * LightPitch, AngleUnit.Degree));

        float Range => Mathf.Max(1f, Def.maxAngleDegrees - Def.minAngleDegrees);
        float AngleOf(float value) => Mathf.Lerp(Def.minAngleDegrees, Def.maxAngleDegrees, value);

        // The line skin draws a horizontal bar, so a sideways drag counts fully there.
        protected override void OnDrag(Vector2 panelPos, Vector2 delta) =>
            SetValue(Value + (-delta.y + delta.x * (IsLine ? 1f : 0.5f)) * DegreesPerPixel / Range);

        protected override void PlaceSprites() =>
            _line.style.rotate = new Rotate(new Angle(AngleOf(Shown), AngleUnit.Degree));

        protected override void DrawVector(Painter2D p)
        {
            var c = Local(Def.position);
            float r = Mathf.Min(Def.hitZone.width, Def.hitZone.height) * 0.5f - 10f;
            float angle = AngleOf(Shown);
            T.ArcStroke(p, c, r, Def.minAngleDegrees, Def.maxAngleDegrees, T.Slot, 9f);
            T.ArcStroke(p, c, r, Def.minAngleDegrees, angle, Accent, 9f);
            T.FillCircle(p, c, r * 0.68f, T.Body);
            T.StrokeCircle(p, c, r * 0.68f, T.BodyEdge, 2f);
            var d = T.Direction(angle);
            T.Line(p, c + d * (r * 0.18f), c + d * (r * 0.6f), T.Cream, 7f);
        }

        /// <summary>Line skin: a horizontal bar in ten steps, filled left to right.</summary>
        protected override void DrawLine(Painter2D p)
        {
            var c = Local(Def.position);
            var box = new Rect(c.x - 60f, c.y - 22f, 120f, 44f);
            L.Stroke(p, box, 11f, L.Faint, 2f);
            var inner = new Rect(box.x + 6f, box.y + 6f, box.width - 12f, box.height - 12f);
            float fw = inner.width * Shown;
            if (fw > 1f) L.GlowFill(p, new Rect(inner.x, inner.y, fw, inner.height), 5f, L.Red);
            for (int i = 1; i < 10; i++)
            {
                float x = inner.x + inner.width * i / 10f;
                T.Line(p, new Vector2(x, inner.y + 2f), new Vector2(x, inner.yMax - 2f), L.Backdrop, 3f);
            }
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

        /// <summary>Line skin: equal cells of <see cref="LineCell"/> pixels centred in the touch zone
        /// (the photo positions are only ~20 px apart, too small to draw as buttons).</summary>
        const float LineCell = 36f;
        float LineX(int position) => Def.hitZone.center.x + (position - (Positions - 1) * 0.5f) * LineCell;

        /// <summary>Position centre used for touch: where the current skin draws it.</summary>
        float HitX(int position) => IsLine ? LineX(position) : XOf(position);

        int Nearest(float x)
        {
            int best = 0;
            float bestD = float.MaxValue;
            for (int p = 0; p < Positions; p++)
            {
                float d = Mathf.Abs(x - HitX(p));
                if (d < bestD) { bestD = d; best = p; }
            }
            return best;
        }

        protected override void OnDrag(Vector2 panelPos, Vector2 delta) => SetValue(Nearest(panelPos.x));

        /// <summary>Carried from the overview: starts at the lever, wherever the finger is.</summary>
        protected override Vector2 CarryStart => new Vector2(HitX(Mathf.RoundToInt(Value)), Def.position.y);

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

        /// <summary>Line skin: a segmented button, one cell per position.</summary>
        protected override void DrawLine(Painter2D p)
        {
            const float h = 38f;
            int n = Positions, on = Mathf.RoundToInt(Value);
            float y = Def.position.y;
            float Edge(int i) => LineX(i) - LineCell * 0.5f;
            var a = Local(Edge(0), y - h * 0.5f);
            var b = Local(Edge(n), y + h * 0.5f);
            var outer = Rect.MinMaxRect(a.x, a.y, b.x, b.y);
            L.Stroke(p, outer, 9f, L.Faint, 2f);
            for (int i = 1; i < n; i++)
            {
                float x = Local(Edge(i), y).x;
                T.Line(p, new Vector2(x, outer.yMin + 8f), new Vector2(x, outer.yMax - 8f), L.Faint, 2f);
            }
            float x0 = Local(Edge(on), y).x, x1 = Local(Edge(on + 1), y).x;
            L.GlowFill(p, Rect.MinMaxRect(x0 + 4f, outer.yMin + 4f, x1 - 4f, outer.yMax - 4f), 6f, L.Red);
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
        protected override void OnCarryBegin() => _accum = 0f;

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

        /// <summary>Line skin: twelve cells (4 x 3, reading order), the current one lit.</summary>
        protected override void DrawLine(Painter2D p)
        {
            const float cw = 25f, ch = 30f, gap = 5f;
            var c = Local(Def.position);
            float w = 4f * cw + 3f * gap, h = 3f * ch + 2f * gap;
            L.Stroke(p, new Rect(c.x - w * 0.5f - 7f, c.y - h * 0.5f - 7f, w + 14f, h + 14f), 12f, L.Faint, 2f);
            int current = Mathf.RoundToInt(Value) % 12;
            for (int k = 0; k < 12; k++)
            {
                var r = new Rect(c.x - w * 0.5f + (k % 4) * (cw + gap), c.y - h * 0.5f + (k / 4) * (ch + gap), cw, ch);
                if (k == current) L.GlowFill(p, r, 5f, L.Red);
                else L.Stroke(p, new Rect(r.x + 1f, r.y + 1f, r.width - 2f, r.height - 2f), 5f, L.Frame, 2f);
            }
        }
    }

    /// <summary>
    /// On/off button of the top strip: toggles on press. In the photo skins every button is a square
    /// sprite with its glyph: the original ones (C, 1-4, !) and the letters of V2 (P, U), drawn in the
    /// same style by scripts/build_letter_buttons.py. The label is for the vector skins only.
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
            // The photo sprite carries the glyph; the label is for the vector skins only.
            _label = AddLabel(LabelText, Def.position, new Vector2(ButtonSize, ButtonSize), 34f, SkinPart.Vector);
            Refresh(Value);
        }

        /// <summary>Side of the square button in the vector skins.</summary>
        protected const float ButtonSize = 60f;

        /// <summary>U = UI (skin), C = config, P = presets (Albert, 2026-12-19).</summary>
        protected virtual string LabelText => Def.role switch
        {
            ControlRole.Mute => Def.module.ToString(),
            ControlRole.Help => "!",
            ControlRole.Skin => "U",
            ControlRole.Config => "C",
            ControlRole.Presets => "P",
            _ => "",
        };

        protected bool Lit => Value > 0.5f;

        protected override void OnPress(Vector2 panelPos) => SetValue(Lit ? 0 : 1);

        public override void Refresh(float value)
        {
            var frames = Def.frames;
            SetSprite(_image, frames != null && frames.Length == 2 ? frames[value > 0.5f ? 1 : 0] : Def.sprite, Def.position);
            StyleLabel(_label, value > 0.5f);
        }

        protected override void OnSkinChanged() => StyleLabel(_label, Lit);

        /// <summary>Colours a label for the current skin and state.</summary>
        protected void StyleLabel(Label l, bool lit)
        {
            if (IsLine)
            {
                l.style.color = lit ? L.Cream : T.WithAlpha(L.Cream, 0.8f);
                l.style.unityTextOutlineWidth = 0f;
            }
            else if (IsVector)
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
            return new Rect(c.x - ButtonSize * 0.5f, c.y - ButtonSize * 0.5f, ButtonSize, ButtonSize);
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

        /// <summary>Line skin: outlined when off, filled red when lit.</summary>
        protected override void DrawLine(Painter2D p)
        {
            var r = VectorRect();
            if (Lit) L.GlowFill(p, r, 12f, L.Red);
            else L.Stroke(p, new Rect(r.x + 1f, r.y + 1f, r.width - 2f, r.height - 2f), 12f, T.WithAlpha(L.Cream, 0.6f), 2.5f);
        }
    }

    /// <summary>
    /// The "U" (UI) button: chooses the panel skin. Each tap goes to the next skin, round and round
    /// (<see cref="Order"/>: photo, clean photo, line, vector), from the current one. Four pips in a
    /// column at its right, top to bottom in that order, show the current skin. Lit when the skin
    /// is not the plain photo.
    /// </summary>
    public sealed class SkinControl : ToggleControl
    {
        public const int Photo = 0, CleanPhoto = 1, Vector = 2, Line = 3, Count = 4;

        /// <summary>Cycle order of the skins (Albert, 2026-12-18: "1 2 4 3").</summary>
        public static readonly int[] Order = { Photo, CleanPhoto, Line, Vector };

        const float PipSize = 7f, PipStep = 11f, PipGap = 34f;
        // Photo skins: the pips stand on the cream strip, like small lamps.
        static readonly Color PipOnPhoto = new Color32(236, 40, 36, 255);
        static readonly Color PipOffPhoto = new Color32(118, 104, 94, 255);

        readonly VisualElement[] _pips = new VisualElement[Count];

        public SkinControl(PanelState state, int index) : base(state, index)
        {
            for (int i = 0; i < Count; i++)
            {
                var pip = new VisualElement();
                pip.style.position = Position.Absolute;
                pip.style.width = PipSize;
                pip.style.height = PipSize;
                float r = PipSize * 0.5f;
                pip.style.borderTopLeftRadius = pip.style.borderTopRightRadius = r;
                pip.style.borderBottomLeftRadius = pip.style.borderBottomRightRadius = r;
                var c = new Vector2(Def.position.x + PipGap, Def.position.y + (i - 1.5f) * PipStep);
                pip.style.left = c.x - r - Def.hitZone.x;
                pip.style.top = c.y - r - Def.hitZone.y;
                AddPart(pip, SkinPart.Both);
                _pips[i] = pip;
            }
            Refresh(Value);
        }

        /// <summary>Position of a skin in <see cref="Order"/>.</summary>
        public static int OrderOf(int skin) => System.Math.Max(0, System.Array.IndexOf(Order, skin));

        /// <summary>The skin after this one in the cycle.</summary>
        public static int Next(int skin) => Order[(OrderOf(skin) + 1) % Order.Length];

        protected override void OnPress(Vector2 panelPos) => SetValue(Next(Mathf.RoundToInt(Value)));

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
            for (int i = 0; i < Count; i++)
            {
                bool on = Order[i] == skin;
                Color c = IsLine
                    ? (on ? L.Red : T.WithAlpha(L.Cream, 0.35f))
                    : IsVector
                    ? (on ? T.Cream : T.Dim)
                    : (on ? PipOnPhoto : PipOffPhoto);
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

        /// <summary>Line skin: a square key with a red dot that fills when pressed.</summary>
        protected override void DrawLine(Painter2D p)
        {
            var c = Local(Def.position);
            var r = new Rect(c.x - 23f, c.y - 23f, 46f, 46f);
            if (_lit)
            {
                L.GlowFill(p, r, 10f, L.Red);
                T.FillCircle(p, c, 9f, L.Cream);
            }
            else
            {
                L.Stroke(p, r, 10f, T.WithAlpha(L.Cream, 0.6f), 2.5f);
                T.FillCircle(p, c, 9f, L.Red);
            }
        }
    }
}
