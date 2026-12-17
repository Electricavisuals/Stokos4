using Stokos.Panel;
using UnityEngine;
using UnityEngine.UIElements;

namespace Stokos.UI
{
    /// <summary>
    /// Base of the photo-skin controls. The element covers the control's touch zone (panel pixels)
    /// and owns the sprites drawn for it. Each control captures one pointer (finger) at a time, so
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

        int _pointerId = -1;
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

            RegisterCallback<PointerDownEvent>(OnPointerDown);
            RegisterCallback<PointerMoveEvent>(OnPointerMove);
            RegisterCallback<PointerUpEvent>(OnPointerUp);
            RegisterCallback<PointerCancelEvent>(OnPointerCancel);
            RegisterCallback<PointerCaptureOutEvent>(OnCaptureOut);
        }

        /// <summary>Updates the sprites for a value (see <see cref="PanelState"/> conventions).</summary>
        public abstract void Refresh(float value);

        protected float Value => State[Index];
        protected void SetValue(float v) => State.Set(Index, v);

        /// <summary>Finger down; position in panel pixels.</summary>
        protected virtual void OnPress(Vector2 panelPos) { }
        /// <summary>Finger moved; position and delta since the last move, in panel pixels.</summary>
        protected virtual void OnDrag(Vector2 panelPos, Vector2 delta) { }
        /// <summary>Finger up (or cancelled when <paramref name="cancelled"/>).</summary>
        protected virtual void OnRelease(Vector2 panelPos, bool tap, bool cancelled) { }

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
