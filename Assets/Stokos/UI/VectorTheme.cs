using UnityEngine;
using UnityEngine.UIElements;

namespace Stokos.UI
{
    /// <summary>Colours and Painter2D helpers of the vector skin.</summary>
    public static class VectorTheme
    {
        public static readonly Color Backdrop = new Color32(20, 19, 18, 255);
        public static readonly Color Plate = new Color32(42, 39, 36, 255);
        public static readonly Color PlateEdge = new Color32(58, 54, 50, 255);
        public static readonly Color Strip = new Color32(33, 31, 29, 255);
        public static readonly Color Slot = new Color32(17, 16, 15, 255);
        public static readonly Color Body = new Color32(64, 59, 54, 255);
        public static readonly Color BodyEdge = new Color32(84, 78, 72, 255);
        public static readonly Color Cream = new Color32(236, 227, 207, 255);
        public static readonly Color Dim = new Color32(132, 124, 112, 255);

        static readonly Color[] ModuleAccents =
        {
            new Color32(236, 227, 207, 255), // global
            new Color32(242, 165, 65, 255),  // module 1: amber
            new Color32(79, 193, 176, 255),  // module 2: teal
            new Color32(239, 111, 90, 255),  // module 3: coral
            new Color32(166, 140, 240, 255), // module 4: violet
        };

        public static Color Accent(int module) =>
            ModuleAccents[module >= 0 && module < ModuleAccents.Length ? module : 0];

        public static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);

        /// <summary>UI Toolkit angle (0 = +x, clockwise) from the panel convention (0 = 12 o'clock, clockwise).</summary>
        public static Angle FromTwelve(float degrees) => new Angle(degrees - 90f, AngleUnit.Degree);

        /// <summary>Unit direction for an angle in the panel convention (y down).</summary>
        public static Vector2 Direction(float degreesFromTwelve)
        {
            float r = (degreesFromTwelve - 90f) * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(r), Mathf.Sin(r));
        }

        public static void RoundRect(Painter2D p, Rect r, float radius)
        {
            radius = Mathf.Max(0f, Mathf.Min(radius, Mathf.Min(r.width, r.height) * 0.5f));
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin + radius, r.yMin));
            p.ArcTo(new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMax), radius);
            p.ArcTo(new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax), radius);
            p.ArcTo(new Vector2(r.xMin, r.yMax), new Vector2(r.xMin, r.yMin), radius);
            p.ArcTo(new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin), radius);
            p.ClosePath();
        }

        public static void FillRoundRect(Painter2D p, Rect r, float radius, Color fill)
        {
            p.fillColor = fill;
            RoundRect(p, r, radius);
            p.Fill();
        }

        public static void Circle(Painter2D p, Vector2 c, float radius)
        {
            p.BeginPath();
            p.Arc(c, radius, new Angle(0f, AngleUnit.Degree), new Angle(360f, AngleUnit.Degree));
            p.ClosePath();
        }

        public static void FillCircle(Painter2D p, Vector2 c, float radius, Color fill)
        {
            p.fillColor = fill;
            Circle(p, c, radius);
            p.Fill();
        }

        public static void StrokeCircle(Painter2D p, Vector2 c, float radius, Color stroke, float width)
        {
            p.strokeColor = stroke;
            p.lineWidth = width;
            Circle(p, c, radius);
            p.Stroke();
        }

        public static void Line(Painter2D p, Vector2 a, Vector2 b, Color stroke, float width)
        {
            p.strokeColor = stroke;
            p.lineWidth = width;
            p.lineCap = LineCap.Round;
            p.BeginPath();
            p.MoveTo(a);
            p.LineTo(b);
            p.Stroke();
        }

        /// <summary>Stroked arc between two angles in the panel convention (clockwise from a to b).</summary>
        public static void ArcStroke(Painter2D p, Vector2 c, float radius, float fromDeg, float toDeg, Color stroke, float width)
        {
            if (toDeg - fromDeg < 0.5f) return;
            p.strokeColor = stroke;
            p.lineWidth = width;
            p.lineCap = LineCap.Round;
            p.BeginPath();
            p.Arc(c, radius, FromTwelve(fromDeg), FromTwelve(toDeg));
            p.Stroke();
        }
    }
}
