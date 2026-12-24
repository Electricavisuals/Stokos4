using UnityEngine;
using UnityEngine.InputSystem;

namespace Stokos.App
{
    /// <summary>
    /// How the device is held, for the reflections of the photo skins: x = leaning to the right,
    /// y = standing up more than usual, both about -1..1 and smoothed. Read from the gravity sensor (or
    /// the accelerometer); no permission needed. Without a sensor (desktop) there is no light.
    /// </summary>
    public sealed class TiltLight
    {
        /// <summary>Smoothing time constant (seconds): hides the hand's tremble.</summary>
        const float SmoothSeconds = 0.14f;
        /// <summary>Leaning that takes the light most of the way to a side (degrees).</summary>
        const float RollSpan = 28f, PitchSpan = 35f;
        /// <summary>Usual slope of a hand-held phone or tablet (0 = flat on the table, 90 = upright).</summary>
        const float RestPitch = 40f;
        /// <summary>Smaller changes are not worth a redraw.</summary>
        const float Step = 0.003f;

        Sensor _sensor;
        Vector2 _smooth, _shown;
        bool _started;

        /// <summary>Forces a tilt, to look at the effect in the editor; null = the sensor.</summary>
        public Vector2? Simulated { get; set; }

        public Vector2 Value => _shown;

        /// <summary>Turns the sensor on or off (off while the app is in the background).</summary>
        public void SetActive(bool on)
        {
            if (on)
            {
                _sensor = GravitySensor.current != null ? GravitySensor.current : (Sensor)Accelerometer.current;
                if (_sensor != null) InputSystem.EnableDevice(_sensor);
            }
            else if (_sensor != null)
            {
                InputSystem.DisableDevice(_sensor);
                _sensor = null;
            }
        }

        /// <summary>Reads the sensor; true when the light has moved.</summary>
        public bool Update(float seconds)
        {
            Vector2 target;
            if (Simulated.HasValue) target = Simulated.Value;
            else
            {
                Vector3 g = _sensor is GravitySensor gravity ? gravity.gravity.ReadValue()
                    : _sensor is Accelerometer accelerometer ? accelerometer.acceleration.ReadValue()
                    : Vector3.zero;
                if (g.sqrMagnitude < 0.01f) return false;   // no sensor, or no reading yet
                target = FromGravity(g);
            }
            _smooth = _started ? Vector2.Lerp(target, _smooth, Mathf.Exp(-seconds / SmoothSeconds)) : target;
            if (_started && (_smooth - _shown).sqrMagnitude < Step * Step) return false;
            _started = true;
            _shown = _smooth;
            return true;
        }

        /// <summary>Tilt from gravity in screen axes (x right, y up, z out of the back: flat on the table = 0, 0, -1).</summary>
        public static Vector2 FromGravity(Vector3 g)
        {
            g.Normalize();
            float roll = Mathf.Asin(Mathf.Clamp(g.x, -1f, 1f)) * Mathf.Rad2Deg;
            // On its side the pitch means nothing: fade it out instead of letting it jump.
            float sure = Mathf.Clamp01(new Vector2(g.y, g.z).magnitude * 2f);
            float pitch = Mathf.Atan2(-g.y, -g.z) * Mathf.Rad2Deg;
            return new Vector2(Soft(roll / RollSpan), Soft((pitch - RestPitch) / PitchSpan) * sure);
        }

        static float Soft(float v) => (float)System.Math.Tanh(v);
    }
}
