using System.Collections.Generic;
using Stokos.Panel;
using UnityEngine;
using UnityEngine.UIElements;

namespace Stokos.UI
{
    /// <summary>
    /// Base of the panel controls. The element covers the control's touch zone (panel pixels)
    /// and draws the control in one of two skins: photo (sprite children) or vector
    /// (Painter2D in <see cref="DrawVector"/>), switchable at run time. Each control captures one pointer (finger) at a time, so
    /// several fingers can move several controls at once (pointerId -> control).
    /// Visuals are only touched when the value changes (retained mode, no per-frame redraw).
    /// </summary>
    public abstract class ControlElement : VisualElement
    {
        /// <summary>Pointer travel (panel pixels) below which a press counts as a tap.</summary>
        protected const float TapSlop = 12f;

        public PanelControlDef Def { get; }
        public int Index { get; }
        protected PanelState State { get; }

        readonly List<VisualElement> _photoParts = new List<VisualElement>();
        readonly List<VisualElement> _vectorParts = new List<VisualElement>();

        /// <summary>True when drawn with a vector skin (Painter2D).</summary>
        public bool IsVector { get; private set; }

        /// <summary>True for the "line" vector skin (outlined rectangles and bars, see <see cref="LineTheme"/>).</summary>
        public bool IsLine { get; private set; }

        int _pointerId = -1;

        /// <summary>True while a finger holds the control.</summary>
        public bool Held => _pointerId != -1;

        Vector2 _downPos;
        Vector2 _lastPos;
        bool _moved;

        protected ControlElement(PanelState state, int index)
        {
            State = state;
            Index = index;
            Def = state.Layout.controls[index];
            name = Def.name;

            var z = Def.hitZone;
            style.position = Position.Absolute;
            style.left = z.x;
            style.top = z.y;
            style.width = z.width;
            style.height = z.height;
            pickingMode = PickingMode.Position;

            generateVisualContent += ctx =>
            {
                if (!IsVector) return;
                if (IsLine) DrawLine(ctx.painter2D);
                else DrawVector(ctx.painter2D);
            };

            RegisterCallback<PointerDownEvent>(OnPointerDown);
            RegisterCallback<PointerMoveEvent>(OnPointerMove);
            RegisterCallback<PointerUpEvent>(OnPointerUp);
            RegisterCallback<PointerCancelEvent>(OnPointerCancel);
            RegisterCallback<PointerCaptureOutEvent>(OnCaptureOut);
        }

        /// <summary>Updates the sprites for a value (see <see cref="PanelState"/> conventions).</summary>
        public abstract void Refresh(float value);

        /// <summary>Draws the control for the vector skin, in local coordinates (see <see cref="Local"/>).</summary>
        protected abstract void DrawVector(Painter2D p);

        /// <summary>Draws the control for the line skin; defaults to the vector drawing.</summary>
        protected virtual void DrawLine(Painter2D p) => DrawVector(p);

        /// <summary>Switches between the photo skin and the vector skins (<paramref name="line"/>: the line skin).</summary>
        public void SetVector(bool vector, bool line = false)
        {
            line &= vector;
            if (IsVector == vector && IsLine == line) return;
            IsVector = vector;
            IsLine = line;
            foreach (var e in _photoParts) e.style.display = vector ? DisplayStyle.None : DisplayStyle.Flex;
            foreach (var e in _vectorParts) e.style.display = vector ? DisplayStyle.Flex : DisplayStyle.None;
            OnSkinChanged();
            MarkDirtyRepaint();
        }

        /// <summary>Panel pixels to this element's local coordinates.</summary>
        protected Vector2 Local(Vector2 panel) => new Vector2(panel.x - Def.hitZone.x, panel.y - Def.hitZone.y);
        protected Vector2 Local(float x, float y) => new Vector2(x - Def.hitZone.x, y - Def.hitZone.y);

        /// <summary>Accent colour of the control's module in the vector skin.</summary>
        protected Color Accent => VectorTheme.Accent(Def.module);

        /// <summary>Which skin shows a child part.</summary>
        protected enum SkinPart { Photo, Vector, Both }

        /// <summary>Text label centred on a panel position, shown in one or both skins.</summary>
        protected Label AddLabel(string text, Vector2 centre, Vector2 size, float fontSize, SkinPart part)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            l.style.position = Position.Absolute;
            l.style.width = size.x;
            l.style.height = size.y;
            l.style.left = centre.x - size.x * 0.5f - Def.hitZone.x;
            l.style.top = centre.y - size.y * 0.5f - Def.hitZone.y;
            l.style.unityTextAlign = TextAnchor.MiddleCenter;
            l.style.fontSize = fontSize;
            l.style.unityFontStyleAndWeight = FontStyle.Bold;
            l.style.marginLeft = l.style.marginRight = l.style.marginTop = l.style.marginBottom = 0;
            l.style.paddingLeft = l.style.paddingRight = l.style.paddingTop = l.style.paddingBottom = 0;
            AddPart(l, part);
            return l;
        }

        /// <summary>Adds a non-interactive child that belongs to one or both skins.</summary>
        protected void AddPart(VisualElement e, SkinPart part)
        {
            e.pickingMode = PickingMode.Ignore;
            if (part == SkinPart.Photo) _photoParts.Add(e);
            else if (part == SkinPart.Vector) _vectorParts.Add(e);
            bool visible = part == SkinPart.Both || (part == SkinPart.Vector) == IsVector;
            e.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            Add(e);
        }

        /// <summary>Called after the skin changes (photo &lt;-&gt; vector).</summary>
        protected virtual void OnSkinChanged() { }

        protected float Value => State[Index];
        protected void SetValue(float v) => State.Set(Index, v);

        /// <summary>Finger down; position in panel pixels.</summary>
        protected virtual void OnPress(Vector2 panelPos) { }
        /// <summary>Finger moved; position and delta since the last move, in panel pixels.</summary>
        protected virtual void OnDrag(Vector2 panelPos, Vector2 delta) { }
        /// <summary>Finger up (or cancelled when <paramref name="cancelled"/>).</summary>
        protected virtual void OnRelease(Vector2 panelPos, bool tap, bool cancelled) { }

        Vector2 _carryPos;

        /// <summary>
        /// Starts moving the control with a finger that is not on it (the press that opened the module
        /// zoom). Nothing changes until the finger moves.
        /// </summary>
        public void BeginCarry()
        {
            _carryPos = CarryStart;
            OnCarryBegin();
        }

        /// <summary>Moves the control by a finger travel in panel pixels, from where it was.</summary>
        public void Carry(Vector2 delta)
        {
            _carryPos += delta;
            OnCarry(_carryPos, delta);
        }

        /// <summary>Where a carrying finger is taken to start (panel pixels).</summary>
        protected virtual Vector2 CarryStart => Def.position;
        protected virtual void OnCarryBegin() { }
        protected virtual void OnCarry(Vector2 panelPos, Vector2 delta) => OnDrag(panelPos, delta);

        /// <summary>Creates a non-interactive sprite child whose centre is at a panel position.</summary>
        protected VisualElement AddSprite(Sprite sprite, Vector2 centre)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            e.style.position = Position.Absolute;
            if (sprite != null)
            {
                e.style.backgroundImage = new StyleBackground(sprite);
                e.style.width = sprite.rect.width;
                e.style.height = sprite.rect.height;
            }
            e.style.display = IsVector ? DisplayStyle.None : DisplayStyle.Flex;
            _photoParts.Add(e);
            Add(e);
            PlaceSprite(e, centre);
            return e;
        }

        /// <summary>Moves a sprite child so its centre is at a panel position.</summary>
        protected void PlaceSprite(VisualElement e, Vector2 centre)
        {
            float w = e.resolvedStyle.width, h = e.resolvedStyle.height;
            if (float.IsNaN(w) || w <= 0) w = e.style.width.value.value;
            if (float.IsNaN(h) || h <= 0) h = e.style.height.value.value;
            e.style.left = centre.x - w * 0.5f - Def.hitZone.x;
            e.style.top = centre.y - h * 0.5f - Def.hitZone.y;
        }

        /// <summary>Changes a sprite child's picture and takes the new one's size, centred on a panel position
        /// (a lit button is bigger than the unlit one: it carries its halo).</summary>
        protected void SetSprite(VisualElement e, Sprite sprite, Vector2 centre)
        {
            SetSprite(e, sprite);
            if (sprite == null) return;
            float w = sprite.rect.width, h = sprite.rect.height;
            e.style.width = w;
            e.style.height = h;
            e.style.left = centre.x - w * 0.5f - Def.hitZone.x;
            e.style.top = centre.y - h * 0.5f - Def.hitZone.y;
        }

        protected static void SetSprite(VisualElement e, Sprite sprite)
        {
            e.style.backgroundImage = sprite != null ? new StyleBackground(sprite) : new StyleBackground(StyleKeyword.None);
        }

        Vector2 ToPanel(Vector3 local) => new Vector2(local.x + Def.hitZone.x, local.y + Def.hitZone.y);

        void OnPointerDown(PointerDownEvent evt)
        {
            if (_pointerId != -1) return; // already held by another finger
            if (evt.pointerId == PointerId.mousePointerId && evt.button != 0) return;
            _pointerId = evt.pointerId;
            this.CapturePointer(evt.pointerId);
            _downPos = _lastPos = ToPanel(evt.localPosition);
            _moved = false;
            OnPress(_downPos);
            evt.StopPropagation();
        }

        void OnPointerMove(PointerMoveEvent evt)
        {
            if (evt.pointerId != _pointerId) return;
            var p = ToPanel(evt.localPosition);
            if (!_moved && (p - _downPos).sqrMagnitude > TapSlop * TapSlop) _moved = true;
            var delta = p - _lastPos;
            _lastPos = p;
            if (delta != Vector2.zero) OnDrag(p, delta);
            evt.StopPropagation();
        }

        void OnPointerUp(PointerUpEvent evt)
        {
            if (evt.pointerId != _pointerId) return;
            var p = ToPanel(evt.localPosition);
            Finish(p, cancelled: false);
            evt.StopPropagation();
        }

        void OnPointerCancel(PointerCancelEvent evt)
        {
            if (evt.pointerId != _pointerId) return;
            Finish(_lastPos, cancelled: true);
        }

        void OnCaptureOut(PointerCaptureOutEvent evt)
        {
            if (evt.pointerId != _pointerId) return;
            Finish(_lastPos, cancelled: true);
        }

        void Finish(Vector2 p, bool cancelled)
        {
            int id = _pointerId;
            _pointerId = -1;
            if (this.HasPointerCapture(id)) this.ReleasePointer(id);
            OnRelease(p, tap: !_moved, cancelled);
        }
    }
}
