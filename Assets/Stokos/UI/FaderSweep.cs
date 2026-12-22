using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Stokos.UI
{
    /// <summary>
    /// Shared stroke gesture for all the faders: a finger sliding sideways or diagonally over
    /// the panel sets every fader it passes to the height where it crossed it, so a curve can be
    /// drawn over a group (as the help page says). A fader also jumps to the finger when touched.
    /// The path between two pointer events is followed, so a fast sweep does not skip faders.
    /// Strokes may also start in the gaps between faders (handled on the panel element).
    /// Every finger draws its own stroke. Faders that take no touches (picking ignored: a module
    /// not zoomed in) are left alone.
    /// </summary>
    public sealed class FaderSweep
    {
        readonly List<FaderControl> _faders = new List<FaderControl>();
        readonly List<Rect> _groups = new List<Rect>();
        readonly Dictionary<int, Vector2> _strokes = new Dictionary<int, Vector2>();
        VisualElement _panel;

        public void Add(FaderControl fader)
        {
            _faders.Add(fader);
            // One area per module: the union of its faders' touch zones (to start in a gap).
            var z = fader.Def.hitZone;
            var r = new Rect(z.x, z.y, z.width, z.height);
            int m = fader.Def.module;
            while (_groups.Count <= m) _groups.Add(Rect.zero);
            var g = _groups[m];
            _groups[m] = g.width <= 0 ? r : Rect.MinMaxRect(Mathf.Min(g.xMin, r.xMin), Mathf.Min(g.yMin, r.yMin),
                                                            Mathf.Max(g.xMax, r.xMax), Mathf.Max(g.yMax, r.yMax));
        }

        /// <summary>Forgets every fader and stroke (the zoom card's copies go away).</summary>
        public void Clear()
        {
            _faders.Clear();
            _groups.Clear();
            _strokes.Clear();
        }

        /// <summary>Sets every visible fader the finger passed over going from <paramref name="from"/> to <paramref name="to"/> (panel pixels).</summary>
        public void Stroke(Vector2 from, Vector2 to)
        {
            foreach (var f in _faders)
            {
                if (f.resolvedStyle.display == DisplayStyle.None) continue;   // hidden under help or config
                if (f.pickingMode == PickingMode.Ignore) continue;            // module not zoomed in
                var z = f.Def.hitZone;
                float x = f.Def.position.x;
                float y;
                if (from.x != to.x && (from.x - x) * (to.x - x) <= 0f)
                    y = Mathf.Lerp(from.y, to.y, (x - from.x) / (to.x - from.x));   // crossed its rail
                else if (to.x >= z.xMin && to.x <= z.xMax)
                    y = to.y;                                                       // moving on it
                else
                    continue;
                if (y < z.yMin || y > z.yMax) continue;
                f.SetFromY(y);
            }
        }

        /// <summary>Lets strokes start on the panel itself, between the faders of a module.</summary>
        public void AttachTo(VisualElement panel)
        {
            _panel = panel;
            panel.RegisterCallback<PointerDownEvent>(OnDown);
            panel.RegisterCallback<PointerMoveEvent>(OnMove);
            panel.RegisterCallback<PointerUpEvent>(e => End(e.pointerId));
            panel.RegisterCallback<PointerCancelEvent>(e => End(e.pointerId));
            panel.RegisterCallback<PointerCaptureOutEvent>(e => _strokes.Remove(e.pointerId));
        }

        Vector2 ToPanel(Vector3 position) => _panel.WorldToLocal(position);

        void OnDown(PointerDownEvent e)
        {
            if (e.pointerId == PointerId.mousePointerId && e.button != 0) return;
            if (_strokes.ContainsKey(e.pointerId)) return;
            if (_faders.Count == 0 || _faders[0].resolvedStyle.display == DisplayStyle.None) return;   // a page is open
            var p = ToPanel(e.position);
            bool inGroup = false;
            for (int m = 0; m < _groups.Count && !inGroup; m++)
                if (_groups[m].width > 0 && _groups[m].Contains(p) && AnyLive(m)) inGroup = true;
            if (!inGroup) return;
            _strokes[e.pointerId] = p;
            _panel.CapturePointer(e.pointerId);
            Stroke(p, p);
            e.StopPropagation();
        }

        bool AnyLive(int module)
        {
            foreach (var f in _faders)
                if (f.Def.module == module && f.pickingMode == PickingMode.Position) return true;
            return false;
        }

        void OnMove(PointerMoveEvent e)
        {
            if (!_strokes.TryGetValue(e.pointerId, out var last)) return;
            var p = ToPanel(e.position);
            Stroke(last, p);
            _strokes[e.pointerId] = p;
            e.StopPropagation();
        }

        void End(int pointerId)
        {
            if (!_strokes.Remove(pointerId)) return;
            if (_panel.HasPointerCapture(pointerId)) _panel.ReleasePointer(pointerId);
        }
    }
}
