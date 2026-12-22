using System;
using System.Collections.Generic;
using Stokos.Core;
using Stokos.Panel;
using UnityEngine;
using UnityEngine.UIElements;

namespace Stokos.UI
{
    /// <summary>
    /// The panel: fills the screen, keeps it at 2670:1600 (letterbox), draws the background and
    /// the controls in the current skin (photo, clean photo or vector, chosen with the "C"
    /// button), the 30% longer top strip, the help sheet, the configuration page (outputs and
    /// reverb, TOGGLE_007) and the sliding start-up credit.
    /// Layers, bottom to top: zoom layer (photo/vector plate and panel controls), configuration
    /// page, top band, top strip, top-strip toggles, preset drop-down, credit.
    /// Module zoom (photo skins only): in the overview a tap on a module zooms it, with an eased
    /// animation, to the full height under the top strip, centred; only then are its controls
    /// editable. A tap outside the zoomed module goes back to the overview. One module at a time.
    /// Children are laid out in panel pixels; the whole panel is scaled to the screen.
    /// </summary>
    public sealed class PanelView : VisualElement
    {
        public const string Credit = "Stokos 4 synth, by Lluís Callejo (1974), Virtual release by Albert Callejo Amat";

        static readonly Color Backdrop = new Color32(28, 28, 28, 255);
        static readonly Color CreditColor = new Color32(210, 205, 193, 160);
        const float CreditSeconds = 25f;

        readonly PanelState _state;
        readonly VisualElement _panel;
        /// <summary>Clips the zoom layer to the panel.</summary>
        readonly VisualElement _zoomViewport;
        /// <summary>Plate and panel controls; scaled and moved to zoom into a module.</summary>
        readonly VisualElement _zoomLayer;
        /// <summary>Takes the taps on the plate that no control takes (zoom in / out).</summary>
        readonly VisualElement _zoomCatcher;
        /// <summary>While zoomed: the unzoomed panel above the zoom area, under the top strip.</summary>
        readonly VisualElement _topBand, _topBandImage;
        readonly VectorBackground _vectorBackground;
        readonly TopStrip _topStrip;
        readonly VisualElement _stripBacking, _stripBackingImage;
        readonly ConfigView _config;
        readonly PresetMenu _presetMenu;
        readonly ControlElement[] _controls;
        readonly Label _credit;
        readonly int _skinIndex, _helpIndex, _configIndex, _presetsIndex;
        /// <summary>On/off toggle of each module (1..4), or -1.</summary>
        readonly int[] _muteIndex = new int[StokosEngine.ModuleCount + 1];

        /// <summary>Opacity of a switched-off module's controls in the vector skins.</summary>
        const float OffModuleOpacity = 0.28f;

        // Module zoom.
        const float ZoomSeconds = 0.45f;
        /// <summary>Tap zone of a module around its controls (panel pixels).</summary>
        const float ZoneMargin = 24f;
        /// <summary>Extra frame around a zoomed module's tap zone, so the hand-written labels under
        /// its controls stay in view (panel pixels).</summary>
        const float FrameMargin = 28f;
        /// <summary>Space kept around a zoomed module (panel pixels, on screen).</summary>
        const float ZoomMargin = 14f;
        /// <summary>Finger travel (panel pixels on screen) below which a press on the plate is a tap.</summary>
        const float ZoomTapSlop = 24f;
        readonly Rect[] _moduleZones = new Rect[StokosEngine.ModuleCount + 1];
        /// <summary>Area a zoomed module fills: under the top strip, the whole panel width.</summary>
        readonly Rect _zoomArea;
        int _zoomModule;            // 0 = overview
        bool _zoomMoving;
        float _zoomScale = 1f, _zoomFromScale = 1f, _zoomToScale = 1f, _zoomStart;
        Vector2 _zoomOffset, _zoomFromOffset, _zoomToOffset;
        IVisualElementScheduledItem _zoomTask;
        int _tapPointer = -1;
        Vector2 _tapDown;

        /// <summary>The four preset slots of the "PRESET" button.</summary>
        public PanelPresets Presets { get; }

        /// <summary>Raised when the user changes the output settings on the configuration page.</summary>
        public event Action OutputChanged;

        /// <summary>Raised when the user switches "PLAY IN BACKGROUND" on the configuration page.</summary>
        public event Action<bool> PlayInBackgroundChanged;

        /// <summary>The "PLAY IN BACKGROUND" button's state (set by the app).</summary>
        public bool PlayInBackground
        {
            get => _config.PlayInBackground;
            set => _config.PlayInBackground = value;
        }
        IVisualElementScheduledItem _creditTask;
        float _creditStart;

        public PanelView(PanelState state, OutputSettings output)
        {
            _state = state;
            var layout = state.Layout;
            name = "stokos-root";
            style.position = Position.Absolute;
            style.left = 0;
            style.top = 0;
            style.right = 0;
            style.bottom = 0;
            style.backgroundColor = Backdrop;
            style.overflow = Overflow.Hidden;

            _panel = new VisualElement { name = "stokos-panel" };
            _panel.style.position = Position.Absolute;
            _panel.style.width = layout.size.x;
            _panel.style.height = layout.size.y;
            _panel.style.transformOrigin = new TransformOrigin(0, 0);
            Add(_panel);

            _zoomViewport = new VisualElement { name = "zoom-viewport", pickingMode = PickingMode.Ignore };
            _zoomViewport.style.position = Position.Absolute;
            _zoomViewport.style.left = 0;
            _zoomViewport.style.top = 0;
            _zoomViewport.style.width = layout.size.x;
            _zoomViewport.style.height = layout.size.y;
            _zoomViewport.style.overflow = Overflow.Hidden;
            _panel.Add(_zoomViewport);

            // Pickable, so fader strokes can start on the plate between the faders (FaderSweep).
            _zoomLayer = new VisualElement { name = "zoom-layer", pickingMode = PickingMode.Position };
            _zoomLayer.style.position = Position.Absolute;
            _zoomLayer.style.left = 0;
            _zoomLayer.style.top = 0;
            _zoomLayer.style.width = layout.size.x;
            _zoomLayer.style.height = layout.size.y;
            _zoomLayer.style.transformOrigin = new TransformOrigin(0, 0);
            _zoomViewport.Add(_zoomLayer);

            _vectorBackground = new VectorBackground(layout);
            _zoomLayer.Add(_vectorBackground);

            // Under the controls: the zoomed module's controls take their own touches.
            _zoomCatcher = new VisualElement { name = "zoom-catcher", pickingMode = PickingMode.Position };
            _zoomCatcher.style.position = Position.Absolute;
            _zoomCatcher.style.left = 0;
            _zoomCatcher.style.top = 0;
            _zoomCatcher.style.width = layout.size.x;
            _zoomCatcher.style.height = layout.size.y;
            _zoomCatcher.RegisterCallback<PointerDownEvent>(OnCatcherDown);
            _zoomCatcher.RegisterCallback<PointerUpEvent>(OnCatcherUp);
            _zoomLayer.Add(_zoomCatcher);

            _controls = new ControlElement[layout.controls.Count];
            var sweep = new FaderSweep();
            for (int i = 0; i < layout.controls.Count; i++)
            {
                var c = Create(state, i);
                _controls[i] = c;
                if (c is FaderControl fader)
                {
                    fader.Sweep = sweep;
                    sweep.Add(fader);
                }
                if (c.Def.kind != ControlKind.Toggle) _zoomLayer.Add(c);
            }
            sweep.AttachTo(_zoomLayer);

            // Module tap zones (around the module's controls) and the zoom area (under the bar).
            float barBottom = layout.topBarPosition.y + (layout.topBar != null ? layout.topBar.rect.height : 64);
            foreach (var c in layout.controls)
            {
                var z = new Rect(c.hitZone.x, c.hitZone.y, c.hitZone.width, c.hitZone.height);
                if (c.kind == ControlKind.Toggle) { barBottom = Mathf.Max(barBottom, z.yMax); continue; }
                if (c.module < 1 || c.module >= _moduleZones.Length) continue;
                var m = _moduleZones[c.module];
                _moduleZones[c.module] = m.width <= 0f ? z : Rect.MinMaxRect(Mathf.Min(m.xMin, z.xMin), Mathf.Min(m.yMin, z.yMin),
                                                                             Mathf.Max(m.xMax, z.xMax), Mathf.Max(m.yMax, z.yMax));
            }
            for (int m = 1; m < _moduleZones.Length; m++)
                if (_moduleZones[m].width > 0f)
                    _moduleZones[m] = Rect.MinMaxRect(_moduleZones[m].xMin - ZoneMargin, _moduleZones[m].yMin - ZoneMargin,
                                                      _moduleZones[m].xMax + ZoneMargin, _moduleZones[m].yMax + ZoneMargin);
            _zoomArea = Rect.MinMaxRect(ZoomMargin, barBottom + ZoomMargin, layout.size.x - ZoomMargin, layout.size.y - ZoomMargin);

            _config = new ConfigView(layout, output);
            _config.Changed += () => OutputChanged?.Invoke();
            _config.PlayInBackgroundChanged += on => PlayInBackgroundChanged?.Invoke(on);
            _panel.Add(_config);

            // While zoomed, the panel above the zoom area stays as it is, under the top strip.
            _topBand = new VisualElement { name = "top-band", pickingMode = PickingMode.Ignore };
            _topBand.style.position = Position.Absolute;
            _topBand.style.left = 0;
            _topBand.style.top = 0;
            _topBand.style.width = layout.size.x;
            _topBand.style.height = _zoomArea.yMin;
            _topBand.style.overflow = Overflow.Hidden;
            _topBand.style.display = DisplayStyle.None;
            _topBandImage = new VisualElement { pickingMode = PickingMode.Ignore };
            _topBandImage.style.position = Position.Absolute;
            _topBandImage.style.left = 0;
            _topBandImage.style.top = 0;
            _topBandImage.style.width = layout.size.x;
            _topBandImage.style.height = layout.size.y;
            _topBand.Add(_topBandImage);
            _panel.Add(_topBand);

            // Under the photo strip, on the configuration page: the front panel as it is there, so its
            // button holes do not show the back of the machine.
            _stripBacking = new VisualElement { name = "strip-backing", pickingMode = PickingMode.Ignore };
            _stripBacking.style.position = Position.Absolute;
            _stripBacking.style.left = layout.topBarPosition.x;
            _stripBacking.style.top = layout.topBarPosition.y;
            _stripBacking.style.width = layout.topBar != null ? layout.topBar.rect.width : 1474;
            _stripBacking.style.height = layout.topBar != null ? layout.topBar.rect.height : 64;
            _stripBacking.style.overflow = Overflow.Hidden;
            _stripBackingImage = new VisualElement { pickingMode = PickingMode.Ignore };
            _stripBackingImage.style.position = Position.Absolute;
            _stripBackingImage.style.left = -layout.topBarPosition.x;
            _stripBackingImage.style.top = -layout.topBarPosition.y;
            _stripBackingImage.style.width = layout.size.x;
            _stripBackingImage.style.height = layout.size.y;
            _stripBacking.Add(_stripBackingImage);
            _panel.Add(_stripBacking);

            _topStrip = new TopStrip(layout);
            _panel.Add(_topStrip);
            foreach (var c in _controls)
                if (c.Def.kind == ControlKind.Toggle) _panel.Add(c);

            _skinIndex = state.IndexOf(0, ControlRole.Skin);
            _helpIndex = state.IndexOf(0, ControlRole.Help);
            _configIndex = state.IndexOf(0, ControlRole.Config);
            _presetsIndex = state.IndexOf(0, ControlRole.Presets);
            _muteIndex[0] = -1;
            for (int m = 1; m < _muteIndex.Length; m++) _muteIndex[m] = state.IndexOf(m, ControlRole.Mute);

            // Fade, not jump, when a module is switched on or off.
            foreach (var c in _controls)
            {
                c.style.transitionProperty = new List<StylePropertyName> { new StylePropertyName("opacity") };
                c.style.transitionDuration = new List<TimeValue> { new TimeValue(0.25f, TimeUnit.Second) };
            }

            // Preset drop-down, under its button, above everything but the credit.
            Presets = new PanelPresets(state);
            var presetsButton = _presetsIndex >= 0 ? layout.controls[_presetsIndex] : null;
            var anchor = presetsButton != null
                ? new Vector2(presetsButton.position.x, presetsButton.hitZone.yMax)
                : new Vector2(700, 90);
            _presetMenu = new PresetMenu(Presets, layout.size, anchor);
            _presetMenu.CloseRequested += () => { if (_presetsIndex >= 0) _state.Set(_presetsIndex, 0); };
            // Letterbox margins: a tap there also leaves the zoom.
            RegisterCallback<PointerDownEvent>(e => { if (e.target == this && _zoomModule != 0) ZoomTo(0); });
            _panel.Add(_presetMenu);

            _credit = new Label(Credit) { pickingMode = PickingMode.Ignore };
            _credit.style.position = Position.Absolute;
            _credit.style.bottom = 4;
            _credit.style.fontSize = 36;
            _credit.style.color = CreditColor;
            _credit.style.whiteSpace = WhiteSpace.NoWrap;
            _credit.style.left = layout.size.x;
            _panel.Add(_credit);

            state.Changed += OnChanged;
            RegisterCallback<GeometryChangedEvent>(_ => FitPanel());
            RegisterCallback<AttachToPanelEvent>(_ => StartCredit());
            RegisterCallback<DetachFromPanelEvent>(_ => _state.Changed -= OnChanged);

            UpdateSkin();
        }

        static ControlElement Create(PanelState state, int i)
        {
            var def = state.Layout.controls[i];
            if (def.role == ControlRole.Skin) return new SkinControl(state, i);
            switch (def.kind)
            {
                case ControlKind.Fader: return new FaderControl(state, i);
                case ControlKind.Knob: return new KnobControl(state, i);
                case ControlKind.Switch2:
                case ControlKind.Switch3: return new SwitchControl(state, i);
                case ControlKind.Rotary: return new RotaryControl(state, i);
                case ControlKind.Toggle: return new ToggleControl(state, i);
                default: return new BangControl(state, i);
            }
        }

        void OnChanged(int index, float value)
        {
            var c = _controls[index];
            c.Refresh(value);
            if (c.IsVector) c.MarkDirtyRepaint();
            // Help and configuration are exclusive pages.
            if (value > 0.5f && index == _helpIndex && _configIndex >= 0) _state.Set(_configIndex, 0);
            if (value > 0.5f && index == _configIndex && _helpIndex >= 0) _state.Set(_helpIndex, 0);
            // The preset menu closes when a page opens.
            if (value > 0.5f && (index == _helpIndex || index == _configIndex) && _presetsIndex >= 0) _state.Set(_presetsIndex, 0);
            if (index == _skinIndex || index == _helpIndex || index == _configIndex || index == _presetsIndex) UpdateSkin();
            else if (c.Def.role == ControlRole.Mute) UpdateModuleLights();
        }

        /// <summary>Audio device channel count, shown on the configuration page.</summary>
        public int DeviceChannels
        {
            get => _config.DeviceChannels;
            set { _config.DeviceChannels = value; _config.Refresh(); }
        }

        /// <summary>Re-reads the output settings (after loading them).</summary>
        public void RefreshOutput() => _config.Refresh();

        /// <summary>Current skin: <see cref="SkinControl.Photo"/>, CleanPhoto, Vector or Line.</summary>
        public int Skin => _skinIndex >= 0 ? Mathf.RoundToInt(_state[_skinIndex]) : SkinControl.Photo;

        bool HelpOn => _helpIndex >= 0 && _state[_helpIndex] > 0.5f;
        bool ConfigOn => _configIndex >= 0 && _state[_configIndex] > 0.5f;
        bool PresetsOn => _presetsIndex >= 0 && _state[_presetsIndex] > 0.5f;

        void UpdateSkin()
        {
            var layout = _state.Layout;
            bool help = HelpOn;
            // The help sheet is a photo, so help is always shown in the photo skin.
            bool line = Skin == SkinControl.Line && !help;
            bool vector = (Skin == SkinControl.Vector || line) && !help;

            Sprite bg = help ? layout.help
                : vector ? null
                : Skin == SkinControl.CleanPhoto ? layout.backgroundClean
                : layout.background;
            _zoomLayer.style.backgroundImage = bg != null ? new StyleBackground(bg) : new StyleBackground(StyleKeyword.None);
            _vectorBackground.style.display = vector ? DisplayStyle.Flex : DisplayStyle.None;
            _vectorBackground.SetLine(line);
            style.backgroundColor = line ? LineTheme.Backdrop : vector ? VectorTheme.Backdrop : Backdrop;
            // The line skin is lettered in OCR-A, like the help sheet.
            _panel.style.unityFontDefinition = line && ConfigView.OcrFont != null
                ? new StyleFontDefinition(FontDefinition.FromFont(ConfigView.OcrFont))
                : new StyleFontDefinition(StyleKeyword.Null);
            _topStrip.SetVector(vector, line);
            _config.SetVector(Skin == SkinControl.Vector || Skin == SkinControl.Line);
            _config.style.display = ConfigOn ? DisplayStyle.Flex : DisplayStyle.None;
            var front = Skin == SkinControl.CleanPhoto ? layout.backgroundClean : layout.background;
            bool backing = ConfigOn && !vector && !help && front != null;
            _stripBacking.style.display = backing ? DisplayStyle.Flex : DisplayStyle.None;
            if (backing) _stripBackingImage.style.backgroundImage = new StyleBackground(front);
            _presetMenu.SetSkin(vector, line);
            _topBandImage.style.backgroundImage = front != null ? new StyleBackground(front) : new StyleBackground(StyleKeyword.None);
            if (!ZoomAllowed && (_zoomModule != 0 || _zoomMoving)) ZoomTo(0, animate: false);
            UpdateModuleLights();
            _presetMenu.style.display = PresetsOn ? DisplayStyle.Flex : DisplayStyle.None;
            if (ConfigOn) _config.Refresh();

            foreach (var c in _controls)
            {
                c.SetVector(vector, line);
                // In help mode only the toggles are shown (and usable), as in the old app;
                // under the configuration page the panel controls are hidden too.
                bool page = help || ConfigOn;
                c.style.display = !page || c.Def.kind == ControlKind.Toggle ? DisplayStyle.Flex : DisplayStyle.None;
            }
            UpdateZoomPicking();
        }

        /// <summary>Module zoom works in the photo skins, with no page open.</summary>
        bool ZoomAllowed => (Skin == SkinControl.Photo || Skin == SkinControl.CleanPhoto) && !HelpOn && !ConfigOn;

        /// <summary>The module zoomed in (1..4), or 0 in the overview.</summary>
        public int ZoomedModule => _zoomModule;

        /// <summary>
        /// Which controls take touches: all of them without zoom; in the overview none of the
        /// modules' (a tap zooms instead); while zoomed only the zoomed module's; none while moving.
        /// </summary>
        void UpdateZoomPicking()
        {
            bool zoom = ZoomAllowed;
            _zoomCatcher.style.display = zoom ? DisplayStyle.Flex : DisplayStyle.None;
            foreach (var c in _controls)
            {
                if (c.Def.kind == ControlKind.Toggle) continue;
                bool live = !zoom || (!_zoomMoving && (_zoomModule == 0 ? c.Def.module < 1 : c.Def.module == _zoomModule));
                c.pickingMode = live ? PickingMode.Position : PickingMode.Ignore;
            }
        }

        void OnCatcherDown(PointerDownEvent e)
        {
            if (e.pointerId == PointerId.mousePointerId && e.button != 0) return;
            _tapPointer = e.pointerId;
            _tapDown = _zoomLayer.WorldToLocal(e.position);
            // In the overview nothing else may start here (fader strokes); while zoomed, strokes
            // may start in the gaps between the zoomed module's faders.
            if (_zoomModule == 0) e.StopPropagation();
        }

        void OnCatcherUp(PointerUpEvent e)
        {
            if (e.pointerId != _tapPointer) return;
            _tapPointer = -1;
            if (!ZoomAllowed || _zoomMoving) return;
            var p = _zoomLayer.WorldToLocal(e.position);
            if ((p - _tapDown).magnitude * _zoomScale > ZoomTapSlop) return;
            if (_zoomModule == 0)
            {
                for (int m = 1; m < _moduleZones.Length; m++)
                    if (_moduleZones[m].Contains(p)) { ZoomTo(m); break; }
            }
            else if (!_moduleZones[_zoomModule].Contains(p))
                ZoomTo(0);
        }

        /// <summary>Zooms into a module (1..4), or back to the overview (0).</summary>
        public void ZoomTo(int module, bool animate = true)
        {
            if (module < 0 || module >= _moduleZones.Length || (module > 0 && _moduleZones[module].width <= 0f)) module = 0;
            if (module > 0 && !ZoomAllowed) return;
            _zoomModule = module;
            _zoomFromScale = _zoomScale;
            _zoomFromOffset = _zoomOffset;
            ZoomTarget(module, out _zoomToScale, out _zoomToOffset);
            if (module > 0) _presetMenu.SelectModule(module);
            _zoomTask?.Pause();
            if (!animate)
            {
                FinishZoom();
                return;
            }
            _zoomMoving = true;
            _zoomStart = Time.realtimeSinceStartup;
            _topBand.style.display = DisplayStyle.Flex;
            UpdateZoomPicking();
            if (_zoomTask == null) _zoomTask = schedule.Execute(StepZoom).Every(16);
            else _zoomTask.Resume();
        }

        void ZoomTarget(int module, out float scale, out Vector2 offset)
        {
            if (module == 0)
            {
                scale = 1f;
                offset = Vector2.zero;
                return;
            }
            var z = _moduleZones[module];
            var r = Rect.MinMaxRect(z.xMin - FrameMargin, z.yMin - FrameMargin, z.xMax + FrameMargin, z.yMax + FrameMargin);
            scale = Mathf.Min(_zoomArea.width / r.width, _zoomArea.height / r.height);
            offset = _zoomArea.center - r.center * scale;
        }

        void StepZoom()
        {
            float t = Mathf.Clamp01((Time.realtimeSinceStartup - _zoomStart) / ZoomSeconds);
            if (t >= 1f)
            {
                _zoomTask.Pause();
                FinishZoom();
                return;
            }
            // Ease in-out (cubic).
            float k = t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
            // Scale geometrically, so the zoom speed looks even; the offset follows the eased point.
            float s = _zoomFromScale * Mathf.Pow(_zoomToScale / _zoomFromScale, k);
            float a = Mathf.Abs(_zoomToScale - _zoomFromScale) > 1e-4f ? (s - _zoomFromScale) / (_zoomToScale - _zoomFromScale) : k;
            ApplyZoom(s, Vector2.LerpUnclamped(_zoomFromOffset, _zoomToOffset, a));
        }

        void FinishZoom()
        {
            _zoomMoving = false;
            ApplyZoom(_zoomToScale, _zoomToOffset);
            _topBand.style.display = _zoomModule != 0 ? DisplayStyle.Flex : DisplayStyle.None;
            UpdateZoomPicking();
        }

        void ApplyZoom(float scale, Vector2 offset)
        {
            _zoomScale = scale;
            _zoomOffset = offset;
            _zoomLayer.style.scale = new Scale(new Vector3(scale, scale, 1f));
            _zoomLayer.style.translate = new Translate(offset.x, offset.y);
        }

        bool ModuleOn(int module) =>
            module < 1 || module >= _muteIndex.Length || _muteIndex[module] < 0 || _state[_muteIndex[module]] > 0.5f;

        /// <summary>
        /// Vector skins: a switched-off module (its top-strip toggle off) fades out, controls and frame;
        /// it lights up again when switched on. The photo skins show the panel as it is.
        /// </summary>
        void UpdateModuleLights()
        {
            bool vector = Skin == SkinControl.Vector || Skin == SkinControl.Line;
            foreach (var c in _controls)
            {
                bool dim = vector && c.Def.kind != ControlKind.Toggle && !ModuleOn(c.Def.module);
                c.style.opacity = dim ? OffModuleOpacity : 1f;
            }
            for (int m = 1; m < _muteIndex.Length; m++) _vectorBackground.SetModuleOn(m, ModuleOn(m));
        }

        void FitPanel()
        {
            var size = _state.Layout.size;
            float w = resolvedStyle.width, h = resolvedStyle.height;
            if (float.IsNaN(w) || float.IsNaN(h) || w <= 0 || h <= 0) return;
            float s = Mathf.Min(w / size.x, h / size.y);
            _panel.style.scale = new Scale(new Vector2(s, s));
            _panel.style.left = (w - size.x * s) * 0.5f;
            _panel.style.top = (h - size.y * s) * 0.5f;
        }

        void StartCredit()
        {
            _creditStart = Time.realtimeSinceStartup;
            _creditTask?.Pause();
            _creditTask = schedule.Execute(StepCredit).Every(16);
        }

        void StepCredit()
        {
            float t = (Time.realtimeSinceStartup - _creditStart) / CreditSeconds;
            float width = _credit.resolvedStyle.width;
            if (float.IsNaN(width)) width = 1600f;
            if (t >= 1f)
            {
                _credit.style.display = DisplayStyle.None;
                _creditTask.Pause();
                return;
            }
            float panelWidth = _state.Layout.size.x;
            _credit.style.left = Mathf.Lerp(panelWidth, -width, t);
        }
    }
}
