using UnityEngine;
using UnityEngine.UIElements;

namespace Stokos.UI
{
    /// <summary>
    /// Portrait of Lluís Callejo on the rear panel, in pixels of light: every 30 s it appears pixel by
    /// pixel (in a fixed random order, faster and faster), holds with a glitter and a wink, fades out
    /// and rests. As in Albert's Spyro-Synth (Art/Callejo/ENCARREC.md), where it is green phosphor on an
    /// oscilloscope; here it is warm light on the metal. Pixels are drawn crisp, at a whole number of
    /// screen pixels each.
    /// </summary>
    public sealed class CallejoPortrait : VisualElement
    {
        // Cycle (s). The first appearance comes FirstDelay after the rear panel is shown.
        public const float Appear = 1.2f, Hold = 1.5f, Fade = 2.2f, Period = 30f;
        const float FirstDelay = 4f;
        const float AppearLevel = 0.85f;     // the first pixels are already bright
        const float GlitterShare = 0.02f;    // while holding, 2 % of the pixels flash white each frame
        const float WinkFps = 16f, WinkMargin = 0.2f;
        const byte MaxAlpha = 230;
        const float GlowAlpha = 0.55f;

        static readonly Color32 Light = new Color32(255, 247, 226, 255);
        static readonly Color32 Glitter = new Color32(255, 255, 255, 255);
        static readonly Color GlowColour = new Color32(255, 236, 190, 255);

        readonly Rect _box;                  // where it may go, in panel pixels
        readonly VisualElement _glow;
        bool[] _mask;                        // portrait, top row first
        bool[][] _wink;                      // wink frames, top row first
        int[] _lit;                          // indices of the portrait's pixels
        float[] _rank;                       // order in which they light up
        int _w, _h;
        Texture2D _texture, _glowTexture;
        Color32[] _pixels;
        uint _rng = 0x9E3779B9u;
        float _shownAt = -1f;
        Vector3 _placedFor = new Vector3(-1f, 0f, 0f); // scale and origin of the last Place (ppp folded in)
        bool _cleared;

        public CallejoPortrait(Rect box)
        {
            _box = box;
            name = "callejo-portrait";
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            if (!Load()) { style.display = DisplayStyle.None; return; }

            _glow = new VisualElement { pickingMode = PickingMode.Ignore };
            _glow.style.position = Position.Absolute;
            _glow.style.left = _glow.style.top = _glow.style.right = _glow.style.bottom = 0;
            _glow.style.backgroundImage = new StyleBackground(_glowTexture);
            _glow.style.unityBackgroundImageTintColor = GlowColour;
            _glow.style.opacity = 0f;
            var pixels = new VisualElement { pickingMode = PickingMode.Ignore };
            pixels.style.position = Position.Absolute;
            pixels.style.left = pixels.style.top = pixels.style.right = pixels.style.bottom = 0;
            pixels.style.backgroundImage = new StyleBackground(_texture);
            Add(_glow);
            Add(pixels);
            Place(1f, 1f);
            schedule.Execute(Tick).Every(16);
        }

        bool Load()
        {
            var portrait = Resources.Load<Texture2D>("callejo");
            var wink = Resources.Load<Texture2D>("callejo_ullet");
            if (portrait == null || !portrait.isReadable) return false;
            _w = portrait.width;
            _h = portrait.height;
            _mask = ReadFrame(portrait.GetPixels32(), _w, portrait.height, 0, _h);
            if (wink != null && wink.isReadable && wink.width == _w && wink.height % _h == 0)
            {
                var c = wink.GetPixels32();
                _wink = new bool[wink.height / _h][];
                for (int k = 0; k < _wink.Length; k++) _wink[k] = ReadFrame(c, _w, wink.height, k, _h);
            }

            var lit = new System.Collections.Generic.List<int>();
            _rank = new float[_w * _h];
            var random = new System.Random(1974); // the year of Phonos, as in Spyro-Synth
            for (int i = 0; i < _rank.Length; i++)
            {
                _rank[i] = (float)random.NextDouble();
                if (_mask[i]) lit.Add(i);
            }
            _lit = lit.ToArray();

            _texture = new Texture2D(_w, _h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "CallejoPortrait",
                hideFlags = HideFlags.DontSave,
            };
            _pixels = new Color32[_w * _h];
            Upload();
            _glowTexture = MakeGlow();
            return true;
        }

        /// <summary>Frame k of a strip of frames (GetPixels32 runs bottom-up), top row first. Lit = green &gt; 127.</summary>
        static bool[] ReadFrame(Color32[] c, int w, int stripHeight, int k, int h)
        {
            var f = new bool[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    f[y * w + x] = c[(stripHeight - 1 - (k * h + y)) * w + x].g > 127;
            return f;
        }

        /// <summary>A soft halo of the whole face (blurred mask, drawn smooth under the pixels).</summary>
        Texture2D MakeGlow()
        {
            const int r = 3;
            var a = new float[_w * _h];
            var tmp = new float[_w * _h];
            for (int i = 0; i < a.Length; i++) a[i] = _mask[i] ? 1f : 0f;
            for (int pass = 0; pass < 2; pass++) // two box blurs, each way
            {
                for (int y = 0; y < _h; y++)
                    for (int x = 0; x < _w; x++)
                    {
                        float s = 0; int n = 0;
                        for (int d = -r; d <= r; d++) { int xx = x + d; if (xx >= 0 && xx < _w) { s += a[y * _w + xx]; n++; } }
                        tmp[y * _w + x] = s / n;
                    }
                for (int y = 0; y < _h; y++)
                    for (int x = 0; x < _w; x++)
                    {
                        float s = 0; int n = 0;
                        for (int d = -r; d <= r; d++) { int yy = y + d; if (yy >= 0 && yy < _h) { s += tmp[yy * _w + x]; n++; } }
                        a[y * _w + x] = s / n;
                    }
            }
            var t = new Texture2D(_w, _h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "CallejoGlow",
                hideFlags = HideFlags.DontSave,
            };
            var px = new Color32[_w * _h];
            for (int y = 0; y < _h; y++)
                for (int x = 0; x < _w; x++)
                    px[(_h - 1 - y) * _w + x] = new Color32(255, 255, 255, (byte)(255f * Mathf.Clamp01(a[y * _w + x] * 1.4f)));
            t.SetPixels32(px);
            t.Apply(false);
            return t;
        }

        /// <summary>
        /// State of the cycle at time t: share of the pixels lit, brightness, glitter, wink frame (-1 none).
        /// </summary>
        public static void Cycle(float t, int winkFrames, out float shown, out float level, out bool glitter, out int wink)
        {
            float u = t % Period;
            if (u < 0f) u += Period;
            glitter = false;
            wink = -1;
            if (u < Appear)
            {
                float x = u / Appear; // few at first, then faster and faster
                shown = 0.01f + 0.99f * (Mathf.Exp(4f * x) - 1f) / (Mathf.Exp(4f) - 1f);
                level = AppearLevel + (1f - AppearLevel) * x;
                return;
            }
            u -= Appear;
            if (u < Hold)
            {
                shown = 1f; level = 1f; glitter = true;
                float w = u - Mathf.Max(0f, Hold - WinkMargin - winkFrames / WinkFps);
                if (winkFrames > 0 && w >= 0f) { int k = (int)(w * WinkFps); if (k < winkFrames) wink = k; }
                return;
            }
            u -= Hold;
            if (u < Fade)
            {
                float x = u / Fade; // all together, smoothly
                shown = 1f;
                level = 1f - x * x * (3f - 2f * x);
                return;
            }
            shown = 0f; level = 0f;
        }

        void Tick()
        {
            bool visible = parent != null && parent.resolvedStyle.display != DisplayStyle.None && panel != null;
            float now = Time.realtimeSinceStartup;
            if (!visible) { _shownAt = -1f; return; }
            if (_shownAt < 0f) _shownAt = now;

            Place(worldTransform.lossyScale.x, scaledPixelsPerPoint);
            float t = now - _shownAt - FirstDelay;
            int frames = _wink?.Length ?? 0;
            if (t < 0f) { Clear(); return; }
            Cycle(t, frames, out float shown, out float level, out bool glitter, out int wink);
            if (level <= 0.003f) { Clear(); return; }

            _cleared = false;
            System.Array.Clear(_pixels, 0, _pixels.Length);
            var on = new Color32(Light.r, Light.g, Light.b, (byte)(MaxAlpha * level));
            if (wink >= 0)
            {
                var f = _wink[wink]; // the whole frame, every pixel lit
                for (int i = 0; i < f.Length; i++) if (f[i]) Set(i, on);
            }
            else
                for (int k = 0; k < _lit.Length; k++)
                {
                    int i = _lit[k];
                    if (_rank[i] < shown) Set(i, on);
                }
            if (glitter)
            {
                int n = (int)(_lit.Length * GlitterShare);
                for (int k = 0; k < n; k++)
                {
                    _rng ^= _rng << 13; _rng ^= _rng >> 17; _rng ^= _rng << 5;
                    Set(_lit[_rng % (uint)_lit.Length], Glitter);
                }
            }
            Upload();
            _glow.style.opacity = GlowAlpha * level * shown;
        }

        void Set(int i, Color32 c) => _pixels[(_h - 1 - i / _w) * _w + i % _w] = c; // texture rows run bottom-up

        void Clear()
        {
            if (_cleared) return;
            _cleared = true;
            System.Array.Clear(_pixels, 0, _pixels.Length);
            Upload();
            _glow.style.opacity = 0f;
        }

        void Upload()
        {
            _texture.SetPixels32(_pixels);
            _texture.Apply(false);
            MarkDirtyRepaint();
        }

        /// <summary>
        /// Size and place it so each portrait pixel is a whole number k of screen pixels (the dither stays
        /// crisp), as large as fits the box, centred, on the screen's pixel grid. On a screen too small for
        /// one pixel each, it just fits the box. <paramref name="lossy"/>: points per panel pixel;
        /// <paramref name="ppp"/>: screen pixels per point.
        /// </summary>
        void Place(float lossy, float ppp)
        {
            if (lossy <= 0f || float.IsNaN(lossy)) lossy = 1f;
            if (ppp <= 0f || float.IsNaN(ppp)) ppp = 1f;
            float scale = lossy * ppp; // screen pixels per panel pixel
            var at = parent != null ? parent.worldBound.position : Vector2.zero; // points
            var key = new Vector3(scale, at.x, at.y);
            if (key == _placedFor) return;
            _placedFor = key;
            float fit = Mathf.Min(_box.height / _h, _box.width / _w) * scale; // screen pixels per portrait pixel
            int k = Mathf.FloorToInt(fit);
            float cell = (k >= 1 ? k : fit) / scale;
            float w = _w * cell, h = _h * cell;
            float left = _box.x + (_box.width - w) * 0.5f, top = _box.y + (_box.height - h) * 0.5f;
            if (parent != null)
            {
                var origin = parent.worldBound.position;
                left = (Mathf.Round((origin.x + left * lossy) * ppp) / ppp - origin.x) / lossy;
                top = (Mathf.Round((origin.y + top * lossy) * ppp) / ppp - origin.y) / lossy;
            }
            style.left = left;
            style.top = top;
            style.width = w;
            style.height = h;
        }
    }
}
