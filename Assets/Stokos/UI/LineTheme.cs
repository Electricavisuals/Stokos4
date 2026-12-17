using UnityEngine;
using UnityEngine.UIElements;

namespace Stokos.UI
{
    /// <summary>
    /// Colours and Painter2D helpers of the "line" skin: black ground, outlined rounded
    /// rectangles and filled bars in cream and red, with a soft halo (no knobs drawn as knobs).
    /// </summary>
    public static class LineTheme
    {
        public static readonly Color Backdrop = new Color32(7, 7, 7, 255);
        public static readonly Color Cream = new Color32(240, 231, 210, 255);
        public static readonly Color Red = new Color32(236, 56, 44, 255);
        /// <summary>Outlines of idle shapes.</summary>
        public static readonly Color Faint = new Color(Cream.r, Cream.g, Cream.b, 0.32f);
        /// <summary>Module frames.</summary>
        public static readonly Color Frame = new Color(Cream.r, Cream.g, Cream.b, 0.2f);

        static Color A(Color c, float a) => new Color(c.r, c.g, c.b, c.a * a);

        static Rect Grow(Rect r, float d) => new Rect(r.x - d, r.y - d, r.width + 2f * d, r.height + 2f * d);

        public static void Stroke(Painter2D p, Rect r, float radius, Color c, float width)
        {
            p.strokeColor = c;
            p.lineWidth = width;
            VectorTheme.RoundRect(p, r, radius);
            p.Stroke();
        }

        public static void Fill(Painter2D p, Rect r, float radius, Color c) => VectorTheme.FillRoundRect(p, r, radius, c);

        /// <summary>Filled rounded rectangle with a soft halo around it.</summary>
        public static void GlowFill(Painter2D p, Rect r, float radius, Color c)
        {
            Fill(p, Grow(r, 7f), radius + 7f, A(c, 0.07f));
            Fill(p, Grow(r, 3.5f), radius + 3.5f, A(c, 0.14f));
            Fill(p, r, radius, c);
        }

        /// <summary>Outlined rounded rectangle with a soft halo.</summary>
        public static void GlowStroke(Painter2D p, Rect r, float radius, Color c, float width)
        {
            Stroke(p, r, radius, A(c, 0.08f), width + 9f);
            Stroke(p, r, radius, A(c, 0.16f), width + 4f);
            Stroke(p, r, radius, c, width);
        }

        public static void GlowLine(Painter2D p, Vector2 a, Vector2 b, Color c, float width)
        {
            VectorTheme.Line(p, a, b, A(c, 0.1f), width + 9f);
            VectorTheme.Line(p, a, b, A(c, 0.2f), width + 4f);
            VectorTheme.Line(p, a, b, c, width);
        }
    }
}
