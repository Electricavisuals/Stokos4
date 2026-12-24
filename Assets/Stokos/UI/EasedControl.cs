using Stokos.Panel;
using UnityEngine;
using UnityEngine.UIElements;

namespace Stokos.UI
{
    /// <summary>
    /// A continuous control (fader, knob) whose drawing glides to its value instead of jumping.
    /// Only the picture is eased: the state, and so the sound, changes at once. The timer runs
    /// only while the control is on its way. Subclasses draw <see cref="Shown"/>, not the value.
    /// </summary>
    public abstract class EasedControl : ControlElement
    {
        /// <summary>Time constant of the glide in seconds (95% of the way in three times this).</summary>
        public const float EaseSeconds = 0.06f;

        /// <summary>Closer than this (0..1) the control lands on its value; under half a pixel of travel.</summary>
        const float Landed = 0.001f;

        float _target;
        float _lastTime;
        bool _placed, _gliding;
        IVisualElementScheduledItem _task;

        protected EasedControl(PanelState state, int index) : base(state, index) { }

        /// <summary>The value as drawn now (0..1).</summary>
        protected float Shown { get; private set; }

        /// <summary>Moves the sprites to <see cref="Shown"/>.</summary>
        protected abstract void PlaceSprites();

        /// <summary>One step towards the target; the same glide at any frame rate.</summary>
        public static float Step(float shown, float target, float seconds)
        {
            float next = Mathf.Lerp(target, shown, Mathf.Exp(-Mathf.Max(0f, seconds) / EaseSeconds));
            return Mathf.Abs(next - target) < Landed ? target : next;
        }

        public sealed override void Refresh(float value)
        {
            _target = value;
            // First placing, or not on screen: no glide.
            if (!_placed || panel == null)
            {
                _placed = true;
                Show(value);
                return;
            }
            if (_gliding || Shown == value) return;
            _gliding = true;
            _lastTime = Time.realtimeSinceStartup;
            if (_task == null) _task = schedule.Execute(Glide).Every(1);
            else _task.Resume();
        }

        void Glide()
        {
            float now = Time.realtimeSinceStartup;
            Show(Step(Shown, _target, now - _lastTime));
            _lastTime = now;
            if (Shown != _target) return;
            _gliding = false;
            _task.Pause();
        }

        void Show(float value)
        {
            Shown = value;
            PlaceSprites();
            if (IsVector) MarkDirtyRepaint();
        }
    }
}
