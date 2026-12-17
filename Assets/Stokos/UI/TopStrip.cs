using Stokos.Panel;
using UnityEngine;
using UnityEngine.UIElements;

namespace Stokos.UI
{
    /// <summary>
    /// The top strip that holds the toggles. V2 makes it 30% longer than in the photo (more buttons):
    /// the photo skins draw topBar.png (made by scripts/build_ui_art.py) over the photo, the vector
    /// skin draws a matching rounded strip. It sits above the configuration page, so the toggles
    /// stay usable there.
    /// </summary>
    public sealed class TopStrip : VisualElement
    {
        readonly Sprite _sprite;
        bool _vector;

        public TopStrip(PanelLayout layout)
        {
            name = "top-strip";
            pickingMode = PickingMode.Ignore;
            _sprite = layout.topBar;
            style.position = Position.Absolute;
            style.left = layout.topBarPosition.x;
            style.top = layout.topBarPosition.y;
            if (_sprite != null)
            {
                style.width = _sprite.rect.width;
                style.height = _sprite.rect.height;
            }
            else
            {
                style.width = 1474;
                style.height = 64;
            }
            generateVisualContent += Draw;
            SetVector(false);
        }

        public void SetVector(bool vector)
        {
            _vector = vector;
            style.backgroundImage = !vector && _sprite != null ? new StyleBackground(_sprite) : new StyleBackground(StyleKeyword.None);
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext ctx)
        {
            if (!_vector) return;
            var p = ctx.painter2D;
            var r = new Rect(0, 0, resolvedStyle.width, resolvedStyle.height + 32f);
            if (float.IsNaN(r.width)) return;
            VectorTheme.FillRoundRect(p, r, 18f, VectorTheme.Strip);
            p.strokeColor = VectorTheme.PlateEdge;
            p.lineWidth = 3f;
            VectorTheme.RoundRect(p, r, 18f);
            p.Stroke();
        }
    }
}
