using System;
using UnityEngine;

namespace Stokos.Panel
{
    /// <summary>
    /// Static definition of one panel control, imported from CONTROLS.csv.
    /// All coordinates are in panel pixels of the original photo (2670x1600),
    /// origin top-left, y down. Sprite positions are sprite centres.
    /// </summary>
    [Serializable]
    public sealed class PanelControlDef
    {
        [Tooltip("1-based row index in CONTROLS.csv (kept for reference only; never use it as an identifier).")]
        public int csvIndex;
        public string name;
        public ControlKind kind;
        [Tooltip("0 = global / UI, 1..4 = voice module.")]
        public int module;
        public ControlRole role;
        [Tooltip("Band index 0 (low) .. 9 (high) for BandWeight; -1 otherwise.")]
        public int roleIndex = -1;

        [Tooltip("Sprite centre at rest, in panel pixels.")]
        public Vector2Int position;
        [Tooltip("Touch zone in panel pixels (x, y = top-left corner).")]
        public RectInt hitZone;

        [Header("Fader")]
        [Tooltip("Sprite centre y at the top of the travel (value 1).")]
        public int faderTopY;
        [Tooltip("Sprite centre y at the bottom of the travel (value 0).")]
        public int faderBottomY;

        [Header("Switch")]
        [Tooltip("Sprite centre x for position 0 (left).")]
        public int switchLeftX;
        [Tooltip("Sprite centre x for the centre position (Switch3 only).")]
        public int switchCenterX;
        [Tooltip("Sprite centre x for the right position.")]
        public int switchRightX;

        [Header("Knob / rotary")]
        [Tooltip("Initial angle in degrees, clockwise from 12 o'clock.")]
        public float angleDegrees;
        [Tooltip("Knob travel limits in degrees, clockwise from 12 o'clock.")]
        public float minAngleDegrees = -120f;
        public float maxAngleDegrees = 120f;

        [Header("Initial value")]
        [Tooltip("Fader/knob: 0..1. Switch: position index (0, 1 = right for Switch2; 0, 1 = centre, 2 = right for Switch3). Rotary: 0..11. Toggle: 0/1 (Skin toggle: 0..2).")]
        public float initialValue;

        [Header("Sprites")]
        [Tooltip("Base sprite (fader cap, knob base, switch lever, toggle off, bang up, rotary frame 0).")]
        public Sprite sprite;
        [Tooltip("Rotary: 12 frames (frame k = k*30 degrees clockwise). Toggle/Bang: [off, on].")]
        public Sprite[] frames = Array.Empty<Sprite>();
        [Tooltip("Knob: specular highlight drawn on top, not rotated.")]
        public Sprite specular;
        [Tooltip("Knob: indicator line, rotated with the knob.")]
        public Sprite line;

        /// <summary>Number of discrete positions (switches, rotary, toggle); 0 for continuous controls.</summary>
        public int PositionCount => kind switch
        {
            ControlKind.Switch2 => 2,
            ControlKind.Switch3 => 3,
            ControlKind.Rotary => 12,
            ControlKind.Toggle => role == ControlRole.Skin ? 3 : 2,
            _ => 0,
        };
    }
}
