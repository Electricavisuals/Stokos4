using UnityEngine;
using UnityEngine.UIElements;

namespace Stokos.UI
{
    /// <summary>
    /// Plate of the vector skin, drawn once with Painter2D in panel pixels (2670x1600):
    /// rack plate, top strip for the toggles and the "STOKOS 4" name tag.
    /// The controls draw themselves on top.
    /// </summary>
    public sealed class VectorBackground : VisualElement
    {
        // Positions taken from the panel photo.
        static readonly Rect PlateRect = new Rect(150, 66, 2370, 1470);
        static readonly Rect LeftEar = new Rect(40, 10, 150, 1580);
        static readonly Rect RightEar = new Rect(2480, 10, 150, 1580);
        static readonly Rect StripRect = new Rect(770, 0, 1130, 96);
        static readonly Vector2 TagCentre = new Vector2(1320, 799);

        public VectorBackground(Vector2Int size)
        {
            name = "vector-background";
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = 0;
            style.top = 0;
            style.width = size.x;
            style.height = size.y;
            generateVisualContent += Draw;

            var tag = new Label("STOKOS  4") { pickingMode = PickingMode.Ignore };
            tag.style.position = Position.Absolute;
            tag.style.width = 380;
            tag.style.height = 56;
            tag.style.left = TagCentre.x - 190;
            tag.style.top = TagCentre.y - 28;
            tag.style.unityTextAlign = TextAnchor.MiddleCenter;
            tag.style.fontSize = 34;
            tag.style.letterSpacing = 14;
            tag.style.color = VectorTheme.Cream;
            tag.style.backgroundColor = VectorTheme.Slot;
            tag.style.borderTopLeftRadius = tag.style.borderTopRightRadius = 8;
            tag.style.borderBottomLeftRadius = tag.style.borderBottomRightRadius = 8;
            Add(tag);
        }

        static void Draw(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;
            VectorTheme.FillRoundRect(p, LeftEar, 28f, VectorTheme.Strip);
            VectorTheme.FillRoundRect(p, RightEar, 28f, VectorTheme.Strip);
            VectorTheme.FillRoundRect(p, PlateRect, 36f, VectorTheme.Plate);
            p.strokeColor = VectorTheme.PlateEdge;
            p.lineWidth = 4f;
            VectorTheme.RoundRect(p, PlateRect, 36f);
            p.Stroke();

            VectorTheme.FillRoundRect(p, StripRect, 18f, VectorTheme.Strip);
            p.strokeColor = VectorTheme.PlateEdge;
            p.lineWidth = 3f;
            VectorTheme.RoundRect(p, StripRect, 18f);
            p.Stroke();

            // Corner screws, as on the real rack panel.
            var screws = new[]
            {
                new Vector2(252, 108), new Vector2(2410, 106),
                new Vector2(250, 1490), new Vector2(2410, 1488),
            };
            foreach (var s in screws)
            {
                VectorTheme.FillCircle(p, s, 16f, VectorTheme.Body);
                VectorTheme.Line(p, s - new Vector2(9, 9), s + new Vector2(9, 9), VectorTheme.Slot, 4f);
            }
        }
    }
}
