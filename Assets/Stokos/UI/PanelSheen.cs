using UnityEngine;
using UnityEngine.UIElements;

namespace Stokos.UI
{
    /// <summary>
    /// A wide, faint reflection over the aluminium of the panel photo, that slides as the device is
    /// tilted (<see cref="SetLight"/>). It is a coarse grid, panel-sized, textured with a mask of the bare
    /// metal (sheen.png, made by scripts/build_metal_panel.py: no holes, screws, writing or labels);
    /// the light is only in the vertex colours, so moving it costs next to nothing.
    /// Nothing is drawn until the first <see cref="SetLight"/> (devices without a sensor).
    /// </summary>
    public sealed class PanelSheen : VisualElement
    {
        /// <summary>Strongest opacity of the bright band, and of the darker ones at its sides.</summary>
        const float Bright = 0.60f, Dark = 0.15f;
        const int Columns = 40, Rows = 10;

        Texture2D _mask;
        Vector2 _light;
        bool _lit;

        public PanelSheen(Vector2 size)
        {
            name = "panel-sheen";
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = 0;
            style.top = 0;
            style.width = size.x;
            style.height = size.y;
            generateVisualContent += Draw;
        }

        /// <summary>The bare metal of the current photo, or null for none (vector skins, help).</summary>
        public void SetMask(Sprite mask)
        {
            var texture = mask != null ? mask.texture : null;
            if (_mask == texture) return;
            _mask = texture;
            MarkDirtyRepaint();
        }

        /// <summary>Moves the light: x = device leaning right, y = standing up (-1..1).</summary>
        public void SetLight(Vector2 tilt)
        {
            _lit = true;
            _light = tilt;
            if (_mask != null) MarkDirtyRepaint();
        }

        static float Bump(float x, float centre, float width)
        {
            float d = (x - centre) / width;
            return Mathf.Exp(-d * d);
        }

        /// <summary>Light at a point of the panel (0..1, y down): above 0 brighter, below 0 darker.</summary>
        public static float LightAt(float x, float y, Vector2 tilt)
        {
            // The sheet is brushed sideways, so it mirrors a lamp as an upright band; it leans a little.
            float u = x + 0.16f * (y - 0.5f);
            float centre = 0.5f + 0.52f * tilt.x;
            float along = 0.45f + 0.55f * Bump(y, 0.5f - 0.55f * tilt.y, 0.55f);
            return Bump(u, centre, 0.17f) * along - 0.8f * Bump(u, centre - 0.36f, 0.16f) - 0.8f * Bump(u, centre + 0.36f, 0.16f);
        }

        void Draw(MeshGenerationContext ctx)
        {
            if (!_lit || _mask == null) return;
            float w = resolvedStyle.width, h = resolvedStyle.height;
            if (float.IsNaN(w) || w <= 0f) return;
            var mesh = ctx.Allocate((Columns + 1) * (Rows + 1), Columns * Rows * 6, _mask);
            for (int r = 0; r <= Rows; r++)
                for (int c = 0; c <= Columns; c++)
                {
                    float x = (float)c / Columns, y = (float)r / Rows;
                    float v = LightAt(x, y, _light);
                    Color tint = v >= 0f ? new Color(1f, 1f, 1f, v * Bright) : new Color(0f, 0f, 0f, -v * Dark);
                    mesh.SetNextVertex(new Vertex
                    {
                        position = new Vector3(x * w, y * h, Vertex.nearZ),
                        uv = new Vector2(x, 1f - y),
                        tint = tint,
                    });
                }
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Columns; c++)
                {
                    ushort a = (ushort)(r * (Columns + 1) + c), b = (ushort)(a + 1);
                    ushort d = (ushort)(a + Columns + 1), e = (ushort)(d + 1);
                    mesh.SetNextIndex(a); mesh.SetNextIndex(b); mesh.SetNextIndex(e);
                    mesh.SetNextIndex(e); mesh.SetNextIndex(d); mesh.SetNextIndex(a);
                }
        }
    }
}
