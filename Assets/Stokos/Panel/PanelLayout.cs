using System.Collections.Generic;
using UnityEngine;

namespace Stokos.Panel
{
    /// <summary>
    /// The whole Stokos-4 panel: background images and the 79 controls.
    /// Produced by the CONTROLS.csv importer (read-only asset); edit the CSV, not this.
    /// </summary>
    public sealed class PanelLayout : ScriptableObject
    {
        [Tooltip("Size of the panel photo in pixels; every coordinate refers to it.")]
        public Vector2Int size = new Vector2Int(2670, 1600);

        public Sprite background;
        public Sprite backgroundClean;
        public Sprite help;

        [Tooltip("Bare metal of the two photos (alpha), where the tilt reflection shows.")]
        public Sprite sheen;
        public Sprite sheenClean;

        [Tooltip("Top strip with the toggles (V2: 30% longer than in the photo), drawn over the photo.")]
        public Sprite topBar;
        [Tooltip("Top-left corner of the top strip, in panel pixels.")]
        public Vector2Int topBarPosition;

        [Tooltip("Rear panel of the real machine (configuration page), same size as the panel.")]
        public Sprite rear;

        public List<PanelControlDef> controls = new List<PanelControlDef>();

        /// <summary>Panel aspect ratio (width / height).</summary>
        public float Aspect => (float)size.x / size.y;

        /// <summary>Control by name (e.g. "FADER_012"), or null.</summary>
        public PanelControlDef Find(string controlName)
        {
            foreach (var c in controls)
                if (c.name == controlName) return c;
            return null;
        }

        /// <summary>First control with this module and role (and role index, if given), or null.</summary>
        public PanelControlDef Find(int module, ControlRole role, int roleIndex = -1)
        {
            foreach (var c in controls)
                if (c.module == module && c.role == role && (roleIndex < 0 || c.roleIndex == roleIndex))
                    return c;
            return null;
        }
    }
}
