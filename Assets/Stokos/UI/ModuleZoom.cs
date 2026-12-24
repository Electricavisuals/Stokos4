using System;
using System.Collections.Generic;
using Stokos.Panel;
using UnityEngine;
using UnityEngine.UIElements;

namespace Stokos.UI
{
    /// <summary>
    /// Module zoom (phones, all skins). A tap on a module lifts a copy of it out of the panel: a card with
    /// the photo (or, in the vector skins, the plain plate) cut around the module's touch zones (plus a
    /// margin), rounded corners and a soft shadow, holding live copies of the module's controls. The card grows with an eased animation
    /// from where the module is to the centre of the area under the top strip, while the rest of the
    /// panel darkens. A tap anywhere that is not a control (on the card or off it) shrinks it back. One module at a time.
    /// Sits above the panel and under the top strip, so the strip stays bright and usable.
    /// </summary>
    public sealed class ModuleZoom : VisualElement
    {
        const float OpenSeconds = 0.42f;
        const float CloseSeconds = 0.32f;
        /// <summary>Longest step of the animation: a slow frame (building the card) delays it instead of making it jump.</summary>
        const float MaxStep = 1f / 30f;
        /// <summary>Darkness of the panel under an open card.</summary>
        const float DimAlpha = 0.72f;
        /// <summary>Card corner radius and shadow, in card pixels (they grow with the card).</summary>
        const float Radius = 14f;
        const float ShadowSpread = 22f;
        const float ShadowDrop = 6f;
        const float ShadowAlpha = 0.55f;
        const int ShadowLayers = 12;
        /// <summary>Distances from the card's outline where the shadow is drawn, from under the card outwards.</summary>
        static readonly float[] ShadowRings = { -12f, 0f, 5.5f, 11f, 16.5f, ShadowSpread };
        /// <summary>Time the moving picture takes to dissolve into the real controls.</summary>
        const float FadeSeconds = 0.12f;
        static readonly Color EdgeColor = new Color(0f, 0f, 0f, 0.45f);
        /// <summary>Behind the card's photo: the panel photo has see-through fader slots.</summary>
        static readonly Color CardBackdrop = new Color32(28, 28, 28, 255);

        readonly PanelState _state;
        readonly Rect[] _frames;
        readonly Rect _area;
        readonly Func<int, ControlElement> _create;
        readonly VisualElement _dim, _card, _shadow, _clip, _inner, _edge;
        /// <summary>Line skin: the module number, as on the panel's frames.</summary>
        readonly Label _number;
        readonly FaderSweep _sweep = new FaderSweep();
        readonly PanelSheen _sheen;
        Vector2? _light;             // device tilt, once known
        readonly List<ControlElement> _copies = new List<ControlElement>();
        readonly Dictionary<int, ControlElement> _byIndex = new Dictionary<int, ControlElement>();

        Sprite _photo;               // null in the vector skins
        bool _vector, _line;
        float _controlOpacity = 1f;

        int _module;                 // module on the card, 0 = none
        bool _closing;
        float _t;                    // 0 = in place, 1 = fully open
        float _fromT, _toT, _seconds;
        float _elapsed, _lastTime;   // animation clock; _lastTime < 0 = not started yet
        float _scale = 1f;
        Vector2 _offset;
        IVisualElementScheduledItem _task, _fadeTask;

        // While the card moves it is a picture: a piece of a screen capture (_shot). The one taken on
        // opening also stands in for the panel behind an open card (_back), which is not drawn then.
        readonly SnapshotQuad _back, _shot;
        float _fade, _fadeTime;
        int _request;                // number of the last capture asked for; older ones are dropped
        bool _waiting, _stale;       // waiting for a capture; it will not be good (the skin or the size changed)

        /// <summary>Captures the screen at the end of this frame (null = not possible). Without it the real card moves.</summary>
        public Action<Action<RenderTexture>> Capture { get; set; }

        /// <summary>Raised with true when a picture stands in for the panel, false when the panel shows again.</summary>
        public event Action<bool> Frozen;

        /// <summary>Finger travel (panel pixels) under which a press between the controls is a tap.</summary>
        const float GapTapSlop = 12f;
        int _gapPointer = -1;        // finger pressing between the controls, or -1
        Vector2 _gapDown;

        /// <summary>The module on the card (also while it opens or closes), or 0.</summary>
        public int Module => _module;

        /// <summary>True from a tap on a module until its card is back in place.</summary>
        public bool IsOpen => _module != 0;

        /// <summary>True while the card moves (its controls take no touches then).</summary>
        public bool Moving { get; private set; }

        /// <summary>How much bigger a module's open card is than the module on the panel.</summary>
        public float OpenScale(int module) =>
            Mathf.Min(_area.width / _frames[module].width, _area.height / _frames[module].height);

        /// <summary>Raised when a card has gone back into the panel.</summary>
        public event Action Closed;

        /// <summary>Raised when a card has finished opening, and when one starts to go back.</summary>
        public event Action Opened, Closing;

        /// <param name="frames">Card rectangle of each module (1..4), panel pixels.</param>
        /// <param name="area">Area an open card fits in, centred (panel pixels).</param>
        /// <param name="create">Makes a new control for a control index.</param>
        public ModuleZoom(PanelState state, Rect[] frames, Rect area, Func<int, ControlElement> create)
        {
            _state = state;
            _frames = frames;
            _area = area;
            _create = create;
            var size = state.Layout.size;
            name = "module-zoom";
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = 0;
            style.top = 0;
            style.width = size.x;
            style.height = size.y;
            style.display = DisplayStyle.None;

            _back = new SnapshotQuad("zoom-back", 0f);
            _back.style.left = _back.style.top = 0;
            _back.style.width = size.x;
            _back.style.height = size.y;
            Add(_back);

            _dim = new VisualElement { name = "zoom-dim", pickingMode = PickingMode.Position };
            _dim.style.position = Position.Absolute;
            _dim.style.left = 0;
            _dim.style.top = 0;
            _dim.style.width = size.x;
            _dim.style.height = size.y;
            _dim.style.backgroundColor = Color.black;
            _dim.style.opacity = 0f;
            _dim.usageHints = UsageHints.DynamicColor;
            _dim.RegisterCallback<PointerDownEvent>(e =>
            {
                Close();
                e.StopPropagation();
            });
            Add(_dim);

            _card = new VisualElement { name = "zoom-card", pickingMode = PickingMode.Ignore };
            _card.style.position = Position.Absolute;
            _card.style.transformOrigin = new TransformOrigin(0, 0);
            _card.usageHints = UsageHints.GroupTransform;   // the GPU moves the whole card as a block
            Add(_card);

            _shadow = new VisualElement { name = "zoom-shadow", pickingMode = PickingMode.Ignore };
            _shadow.style.position = Position.Absolute;
            _shadow.generateVisualContent += DrawShadow;
            _card.Add(_shadow);

            _clip = new VisualElement { name = "zoom-clip", pickingMode = PickingMode.Ignore };
            _clip.style.position = Position.Absolute;
            _clip.style.left = 0;
            _clip.style.top = 0;
            _clip.style.overflow = Overflow.Hidden;
            _clip.style.backgroundColor = CardBackdrop;
            _clip.style.borderTopLeftRadius = _clip.style.borderTopRightRadius =
                _clip.style.borderBottomLeftRadius = _clip.style.borderBottomRightRadius = Radius;
            _card.Add(_clip);

            // Panel-sized, moved so its panel coordinates line up: the copies sit where the originals do.
            // Pickable: fader strokes can start between the controls, and a tap there closes the card.
            _inner = new VisualElement { name = "zoom-inner", pickingMode = PickingMode.Position };
            _inner.style.position = Position.Absolute;
            _inner.style.width = size.x;
            _inner.style.height = size.y;
            _clip.Add(_inner);
            _sheen = new PanelSheen(size);
            _inner.Add(_sheen);
            // Before the sweep's callbacks: they release the finger on pointer up.
            _inner.RegisterCallback<PointerDownEvent>(OnGapDown);
            _inner.RegisterCallback<PointerMoveEvent>(OnGapMove);
            _inner.RegisterCallback<PointerUpEvent>(OnGapUp);
            _inner.RegisterCallback<PointerCancelEvent>(e => { if (e.pointerId == _gapPointer) _gapPointer = -1; });
            _sweep.AttachTo(_inner);

            // Thin edge over the photo or plate, on the card's rounded outline.
            var edge = _edge = new VisualElement { name = "zoom-edge", pickingMode = PickingMode.Ignore };
            edge.style.position = Position.Absolute;
            edge.style.left = edge.style.top = edge.style.right = edge.style.bottom = 0;
            edge.style.borderTopLeftRadius = edge.style.borderTopRightRadius =
                edge.style.borderBottomLeftRadius = edge.style.borderBottomRightRadius = Radius;
            edge.style.borderLeftWidth = edge.style.borderRightWidth =
                edge.style.borderTopWidth = edge.style.borderBottomWidth = 1.5f;
            _clip.Add(edge);

            _number = new Label { name = "zoom-number", pickingMode = PickingMode.Ignore };
            _number.style.position = Position.Absolute;
            _number.style.left = 14;
            _number.style.top = 6;
            _number.style.fontSize = 26;
            _number.style.color = LineTheme.Red;
            _clip.Add(_number);

            _shot = new SnapshotQuad("zoom-shot", Radius);
            _shot.style.left = _shot.style.top = 0;
            _card.Add(_shot);
            SetSkin(null, null, false, false);
        }

        // A tap on the card that hits no control (controls keep their own presses) puts the card back.
        // A finger that slides is a fader stroke, not a tap; nothing closes while another finger holds a control.
        void OnGapDown(PointerDownEvent e)
        {
            if (e.pointerId == PointerId.mousePointerId && e.button != 0) return;
            if (Moving || _gapPointer != -1 && _gapPointer != e.pointerId) { _gapPointer = -1; return; }
            _gapPointer = e.pointerId;
            _gapDown = _inner.WorldToLocal(e.position);
        }

        void OnGapMove(PointerMoveEvent e)
        {
            if (e.pointerId == _gapPointer && GapTravel(e.position) > GapTapSlop) _gapPointer = -1;
        }

        void OnGapUp(PointerUpEvent e)
        {
            if (e.pointerId != _gapPointer) return;
            _gapPointer = -1;
            if (Moving || GapTravel(e.position) > GapTapSlop) return;
            foreach (var c in _copies)
                if (c.Held) return;
            Close();
        }

        float GapTravel(Vector3 position) => Vector2.Distance(_inner.WorldToLocal(position), _gapDown);

        /// <summary>Lifts a module (1..4) out of the panel onto the card, in the skin of <see cref="SetSkin"/>.</summary>
        public void Open(int module)
        {
            if (module < 1 || module >= _frames.Length || _frames[module].width <= 0f) return;
            bool fresh = _module != module;
            if (fresh)
            {
                Finish(raise: false);
                _module = module;
                Build();
            }
            else if (_waiting && !_closing) return;
            _closing = false;
            _waiting = false;
            _request++;
            if (fresh && Capture != null)
            {
                // Hidden until the picture of the untouched panel is taken.
                Moving = true;
                SetLive(false);
                Ask(Lift);
                return;
            }
            style.display = DisplayStyle.Flex;
            Animate(1f, OpenSeconds);
        }

        void Ask(Action<RenderTexture> then)
        {
            int request = ++_request;
            _waiting = true;
            _stale = false;
            Capture(shot =>
            {
                if (request != _request || _stale)
                {
                    if (shot != null) RenderTexture.ReleaseTemporary(shot);
                    shot = null;
                    if (request != _request) return;
                }
                _waiting = false;
                then(shot);
            });
        }

        /// <summary>The panel is captured: its picture takes over and the card starts to grow.</summary>
        void Lift(RenderTexture shot)
        {
            style.display = DisplayStyle.Flex;
            if (shot != null)
            {
                SetPicture(_back, shot, new Rect(Vector2.zero, _state.Layout.size));
                ShowShot(shot, _frames[_module]);
                Frozen?.Invoke(true);
            }
            Animate(1f, OpenSeconds);
        }

        /// <summary>The open card is captured: its picture shrinks back into the panel.</summary>
        void Lower(RenderTexture shot)
        {
            if (shot != null) ShowShot(shot, new Rect(_frames[_module].position + _offset, _frames[_module].size * _scale));
            Thaw();
            Animate(0f, CloseSeconds);
        }

        void ShowShot(RenderTexture shot, Rect panelRect)
        {
            _fadeTask?.Pause();
            SetPicture(_shot, shot, panelRect);
            _clip.style.display = DisplayStyle.None;
        }

        void DropShot()
        {
            _fadeTask?.Pause();
            SetPicture(_shot, null, default);
            _clip.style.display = DisplayStyle.Flex;
        }

        /// <summary>Shows a panel rectangle of a capture on a quad (null = hides it), and frees the capture it had.</summary>
        void SetPicture(SnapshotQuad quad, RenderTexture shot, Rect panelRect)
        {
            var old = quad.Texture;
            var part = default(Rect);
            if (shot != null)
            {
                var screen = panel.visualTree.worldBound;
                var world = parent.LocalToWorld(panelRect);
                part = new Rect((world.x - screen.x) / screen.width, (world.y - screen.y) / screen.height,
                                world.width / screen.width, world.height / screen.height);
            }
            quad.Show(shot, part);
            if (old != null && old != _back.Texture && old != _shot.Texture) RenderTexture.ReleaseTemporary(old);
        }

        /// <summary>Shows the real panel again behind the card (something on it has changed).</summary>
        public void Thaw()
        {
            if (_back.Texture == null) return;
            SetPicture(_back, null, default);
            Frozen?.Invoke(false);
        }

        /// <summary>Drops every picture, also the one on its way: the skin or the screen size has changed.</summary>
        public void Invalidate()
        {
            _stale = true;
            if (_shot.Texture != null) DropShot();
            Thaw();
        }

        // The real card is under its picture by now; the picture dissolves.
        void FadeShot()
        {
            float now = Time.realtimeSinceStartup;
            if (_fadeTime >= 0f) _fade = Advance(_fade, now - _fadeTime);
            _fadeTime = now;
            _shot.style.opacity = 1f - Mathf.Clamp01(_fade / FadeSeconds);
            if (_fade >= FadeSeconds) DropShot();
        }

        /// <summary>Puts the card back into the panel (at once when <paramref name="animate"/> is false).</summary>
        public void Close(bool animate = true)
        {
            if (_module == 0) return;
            if (!_closing) Closing?.Invoke();
            bool settled = !Moving;
            if (_closing && _waiting && animate) return;
            _closing = true;
            if (animate && settled && Capture != null)
            {
                Moving = true;
                SetLive(false);
                Ask(Lower);
                return;
            }
            if (animate && _t > 0f)
            {
                Thaw();
                Animate(0f, CloseSeconds);
                return;
            }
            _task?.Pause();
            Finish();
        }

        /// <summary>Sets the card's skin, also while it is open. <paramref name="photo"/> is only used by the photo skins, and <paramref name="sheen"/>, its bare metal, too.</summary>
        public void SetSkin(Sprite photo, Sprite sheen, bool vector, bool line)
        {
            Invalidate();
            _sheen.SetMask(vector ? null : sheen);
            _photo = vector ? null : photo;
            _vector = vector;
            _line = line && vector;
            _inner.style.backgroundImage = _photo != null ? new StyleBackground(_photo) : new StyleBackground(StyleKeyword.None);
            _clip.style.backgroundColor = _line ? LineTheme.Backdrop : _vector ? VectorTheme.Plate : CardBackdrop;
            var edge = _line ? LineTheme.Faint : _vector ? VectorTheme.BodyEdge : EdgeColor;
            _edge.style.borderLeftColor = _edge.style.borderRightColor =
                _edge.style.borderTopColor = _edge.style.borderBottomColor = edge;
            _number.style.display = _line ? DisplayStyle.Flex : DisplayStyle.None;
            foreach (var c in _copies) c.SetVector(_vector, _line);
        }

        /// <summary>Moves the reflections with the device's tilt.</summary>
        public void SetLight(Vector2 tilt)
        {
            _light = tilt;
            if (_module == 0) return;
            _sheen.SetLight(tilt);
            foreach (var c in _copies)
                if (c is KnobControl knob) knob.SetLight(tilt);
        }

        /// <summary>Opacity of the card's controls (the vector skins fade a switched-off module).</summary>
        public void SetControlOpacity(float opacity)
        {
            _controlOpacity = opacity;
            _number.style.opacity = opacity;
            foreach (var c in _copies) c.style.opacity = opacity;
        }

        /// <summary>Keeps a copy on the card in step with the panel state.</summary>
        public void Refresh(int index, float value)
        {
            if (!_byIndex.TryGetValue(index, out var c)) return;
            c.Refresh(value);
            if (c.IsVector) c.MarkDirtyRepaint();
        }

        void Build()
        {
            var f = _frames[_module];
            _card.style.left = f.x;
            _card.style.top = f.y;
            _card.style.width = f.width;
            _card.style.height = f.height;
            _shadow.style.left = -ShadowSpread;
            _shadow.style.top = -ShadowSpread;
            _shadow.style.width = f.width + 2f * ShadowSpread;
            _shadow.style.height = f.height + 2f * ShadowSpread;
            _shadow.MarkDirtyRepaint();
            _clip.style.width = f.width;
            _clip.style.height = f.height;
            _shot.style.width = f.width;
            _shot.style.height = f.height;
            _inner.style.left = -f.x;
            _inner.style.top = -f.y;
            _number.text = _module.ToString();

            var controls = _state.Layout.controls;
            for (int i = 0; i < controls.Count; i++)
            {
                var def = controls[i];
                if (def.module != _module || def.kind == ControlKind.Toggle) continue;
                var c = _create(i);
                c.pickingMode = PickingMode.Ignore;
                c.SetVector(_vector, _line);
                c.style.opacity = _controlOpacity;
                if (c is FaderControl fader)
                {
                    fader.Sweep = _sweep;
                    _sweep.Add(fader);
                }
                _copies.Add(c);
                _byIndex[i] = c;
                _inner.Add(c);
            }
            if (_light.HasValue) SetLight(_light.Value);
        }

        void Clear(bool resetT)
        {
            foreach (var c in _copies) c.RemoveFromHierarchy();
            _copies.Clear();
            _byIndex.Clear();
            _sweep.Clear();
            _module = 0;
            if (resetT) Apply(0f);
        }

        void Animate(float to, float seconds)
        {
            _fromT = _t;
            _toT = to;
            _seconds = seconds * Mathf.Abs(to - _t);
            _elapsed = 0f;
            _lastTime = -1f;
            Moving = true;
            SetLive(false);
            if (_seconds <= 0f)
            {
                Apply(to);
                Done();
                return;
            }
            if (_task == null) _task = schedule.Execute(Step).Every(1);   // every frame: 16 ms would miss some at 60 Hz
            else _task.Resume();
        }

        void Step()
        {
            float now = Time.realtimeSinceStartup;
            // The clock starts on the first frame after the card is built.
            if (_lastTime >= 0f) _elapsed = Advance(_elapsed, now - _lastTime);
            _lastTime = now;
            float u = Mathf.Clamp01(_elapsed / _seconds);
            // Opening: ease out (quick lift, soft landing). Closing: ease in-out.
            float k = _toT > _fromT
                ? 1f - Mathf.Pow(1f - u, 3f)
                : (u < 0.5f ? 4f * u * u * u : 1f - Mathf.Pow(-2f * u + 2f, 3f) * 0.5f);
            Apply(Mathf.Lerp(_fromT, _toT, k));
            if (u >= 1f)
            {
                _task.Pause();
                Done();
            }
        }

        /// <summary>The animation clock after a frame of <paramref name="frame"/> seconds.</summary>
        public static float Advance(float elapsed, float frame) => elapsed + Mathf.Clamp(frame, 0f, MaxStep);

        void Done()
        {
            Moving = false;
            if (_closing && _t <= 0f) Finish();
            else
            {
                SetLive(true);
                if (_shot.Texture != null)
                {
                    _clip.style.display = DisplayStyle.Flex;
                    _fade = 0f;
                    _fadeTime = -1f;
                    if (_fadeTask == null) _fadeTask = schedule.Execute(FadeShot).Every(1);
                    else _fadeTask.Resume();
                }
                Opened?.Invoke();
            }
        }

        void Finish(bool raise = true)
        {
            _task?.Pause();
            Moving = false;
            _closing = false;
            _waiting = false;
            _request++;
            DropShot();
            Thaw();
            Clear(resetT: true);
            style.display = DisplayStyle.None;
            if (raise) Closed?.Invoke();
        }

        void SetLive(bool live)
        {
            foreach (var c in _copies) c.pickingMode = live ? PickingMode.Position : PickingMode.Ignore;
        }

        /// <summary>Places the card between in place (0) and fully open (1).</summary>
        void Apply(float t)
        {
            _t = t;
            _dim.style.opacity = DimAlpha * t;
            if (_module == 0)
            {
                _scale = 1f;
                _offset = Vector2.zero;
            }
            else
            {
                var f = _frames[_module];
                float s = OpenScale(_module);
                // Open: the card's centre on the area's centre.
                var open = _area.center - f.position - f.size * (0.5f * s);
                // Grow geometrically (an even zoom speed); the offset follows so the card moves along
                // a straight zoom about a fixed point.
                _scale = Mathf.Pow(s, t);
                float a = s > 1.0001f ? (_scale - 1f) / (s - 1f) : t;
                _offset = open * a;
            }
            _card.style.scale = new Scale(new Vector3(_scale, _scale, 1f));
            _card.style.translate = new Translate(_offset.x, _offset.y);
        }

        void DrawShadow(MeshGenerationContext ctx)
        {
            if (_module == 0) return;
            // Only a ring around the card: filling it would paint the whole card area for nothing.
            var f = _frames[_module];
            var r = new Rect(ShadowSpread, ShadowSpread + ShadowDrop, f.width, f.height);
            const int n = SnapshotQuad.Points;
            int rings = ShadowRings.Length;
            var mesh = ctx.Allocate(n * rings, n * (rings - 1) * 6);
            foreach (float d in ShadowRings)
            {
                var outline = Rect.MinMaxRect(r.xMin - d, r.yMin - d, r.xMax + d, r.yMax + d);
                float a = 1f - Mathf.Pow(1f - ShadowAlpha / ShadowLayers, ShadowLayers * (1f - Mathf.Max(0f, d) / ShadowSpread));
                for (int k = 0; k < n; k++)
                {
                    var p = SnapshotQuad.Outline(outline, Radius + d, k);
                    mesh.SetNextVertex(new Vertex { position = new Vector3(p.x, p.y, Vertex.nearZ), tint = new Color(0f, 0f, 0f, a) });
                }
            }
            for (int ring = 0; ring < rings - 1; ring++)
                for (int k = 0; k < n; k++)
                {
                    int next = (k + 1) % n;
                    ushort inA = (ushort)(ring * n + k), inB = (ushort)(ring * n + next);
                    ushort outA = (ushort)(inA + n), outB = (ushort)(inB + n);
                    mesh.SetNextIndex(outA); mesh.SetNextIndex(outB); mesh.SetNextIndex(inB);
                    mesh.SetNextIndex(inB); mesh.SetNextIndex(inA); mesh.SetNextIndex(outA);
                }
        }
    }
}
