using UnityEngine;
using UnityEngine.UIElements;

namespace Stokos.UI
{
    /// <summary>
    /// A piece of a screen capture drawn as one flat picture, optionally with rounded corners: the
    /// module zoom moves this instead of the real controls, and freezes the panel behind an open card.
    /// </summary>
    public sealed class SnapshotQuad : VisualElement
    {
        /// <summary>Segments of each rounded corner.</summary>
        public const int CornerSteps = 6;
        /// <summary>Points around a rounded rectangle.</summary>
        public const int Points = 4 * (CornerSteps + 1);

        readonly float _radius;
        RenderTexture _texture;
        Rect _uv;

        public SnapshotQuad(string name, float radius)
        {
            this.name = name;
            _radius = radius;
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.display = DisplayStyle.None;
            usageHints = UsageHints.DynamicColor;   // fades
            generateVisualContent += Draw;
        }

        public RenderTexture Texture => _texture;

        /// <summary>Shows a piece of a capture (<paramref name="part"/>: 0..1 of the screen, y down), or nothing (null).</summary>
        public void Show(RenderTexture texture, Rect part)
        {
            _texture = texture;
            _uv = part;
            style.opacity = 1f;
            style.display = texture != null ? DisplayStyle.Flex : DisplayStyle.None;
            MarkDirtyRepaint();
        }

        /// <summary>Point of a rounded rectangle's outline, clockwise from the top-left corner's left end.</summary>
        public static Vector2 Outline(Rect r, float radius, int point)
        {
            int corner = point / (CornerSteps + 1), step = point % (CornerSteps + 1);
            var centre = new Vector2(corner == 0 || corner == 3 ? r.xMin + radius : r.xMax - radius,
                                     corner < 2 ? r.yMin + radius : r.yMax - radius);
            float a = (180f + 90f * (corner + (float)step / CornerSteps)) * Mathf.Deg2Rad;
            return centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
        }

        void Draw(MeshGenerationContext ctx)
        {
            float w = resolvedStyle.width, h = resolvedStyle.height;
            if (_texture == null || float.IsNaN(w) || w <= 0f || h <= 0f) return;
            // Captures come upside down where the graphics API counts rows from the top (Vulkan, D3D).
            bool fromTop = SystemInfo.graphicsUVStartsAtTop;
            var r = new Rect(0f, 0f, w, h);
            var mesh = ctx.Allocate(Points + 1, Points * 3, _texture);
            for (int i = 0; i <= Points; i++)
            {
                var p = i == Points ? r.center : Outline(r, _radius, i);
                float u = _uv.x + p.x / w * _uv.width, v = _uv.y + p.y / h * _uv.height;
                mesh.SetNextVertex(new Vertex
                {
                    position = new Vector3(p.x, p.y, Vertex.nearZ),
                    uv = new Vector2(u, fromTop ? v : 1f - v),
                    tint = Color.white,
                });
            }
            for (int i = 0; i < Points; i++)
            {
                mesh.SetNextIndex((ushort)Points);
                mesh.SetNextIndex((ushort)i);
                mesh.SetNextIndex((ushort)((i + 1) % Points));
            }
        }
    }
}
