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
    /// Layers, bottom to top: photo/vector plate, zoom catcher, panel controls, configuration page,
    /// module zoom (dark veil and card), top strip, top-strip toggles, preset drop-down, credit.
    /// Module zoom (phones only, see <see cref="ZoomEnabled"/> and <see cref="ModuleZoom"/>): in the overview the modules'
    /// controls take no touches; a tap on a module lifts it onto a card, centred under the top strip,
    /// where its controls work. A long press or a drag does the same, and the finger goes on moving the
    /// control it was put on. A tap on anything but a control puts it back.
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
        /// <summary>The photo and the modules' controls: what a picture stands in for behind an open card.</summary>
        readonly VisualElement _base;
        readonly VectorBackground _vectorBackground;
        readonly PanelSheen _sheen;
        /// <summary>Overview taps on the plate (they open the module zoom).</summary>
        readonly VisualElement _zoomCatcher;
        readonly ModuleZoom _zoom;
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

        /// <summary>Tap zone of a module around its controls' touch zones (panel pixels).</summary>
        const float ZoneMargin = 24f;
        /// <summary>Zoom card around the module's touch zones, so the hand-written labels show (panel pixels).</summary>
        const float CardMargin = 46f;
        /// <summary>
        /// The plate in the panel photo, inside the rack ears, their edge line and shadow (measured on
        /// hardware.png): zoom cards never take more of the photo than this.
        /// </summary>
        static readonly Rect PhotoPlate = Rect.MinMaxRect(176f, 70f, 2490f, 1530f);
        /// <summary>Space kept around an open card (panel pixels).</summary>
        const float ZoomMargin = 22f;
        /// <summary>Finger travel (panel pixels) that opens the zoom without waiting for the release.</summary>
        const float ZoomTapSlop = 20f;
        /// <summary>A still press opens the zoom after this time.</summary>
        const long ZoomHoldMs = 300;
        /// <summary>How far from a control's touch zone a press on the overview still takes it (panel pixels).</summary>
        const float CarryReach = 24f;
        readonly Rect[] _moduleZones = new Rect[StokosEngine.ModuleCount + 1];
        int _tapPointer = -1;
        Vector2 _tapDown, _tapLast;
        int _tapModule;                 // module under the press, 0 = none
        bool _carrying;                 // the press opened the zoom and the finger is still down
        ControlElement _carried;        // control under the press, or null
        IVisualElementScheduledItem _holdTask;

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

            _base = new VisualElement { name = "stokos-base", pickingMode = PickingMode.Ignore };
            _base.style.position = Position.Absolute;
            _base.style.left = _base.style.top = 0;
            _base.style.width = layout.size.x;
            _base.style.height = layout.size.y;
            _base.usageHints = UsageHints.GroupTransform;
            _panel.Add(_base);

            _vectorBackground = new VectorBackground(layout);
            _base.Add(_vectorBackground);
            _sheen = new PanelSheen(layout.size);
            _base.Add(_sheen);

            // Under the controls; in the overview the modules' controls let taps through to it.
            _zoomCatcher = new VisualElement { name = "zoom-catcher", pickingMode = PickingMode.Position };
            _zoomCatcher.style.position = Position.Absolute;
            _zoomCatcher.style.left = 0;
            _zoomCatcher.style.top = 0;
            _zoomCatcher.style.width = layout.size.x;
            _zoomCatcher.style.height = layout.size.y;
            _zoomCatcher.RegisterCallback<PointerDownEvent>(OnCatcherDown);
            _zoomCatcher.RegisterCallback<PointerMoveEvent>(OnCatcherMove);
            _zoomCatcher.RegisterCallback<PointerUpEvent>(OnCatcherUp);
            _zoomCatcher.RegisterCallback<PointerCancelEvent>(e => EndPress(e.pointerId));
            _zoomCatcher.RegisterCallback<PointerCaptureOutEvent>(e => EndPress(e.pointerId));
            _base.Add(_zoomCatcher);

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
                if (c.Def.kind != ControlKind.Toggle) _base.Add(c);
            }
            sweep.AttachTo(_panel);

            _config = new ConfigView(layout, output);
            _config.Changed += () => OutputChanged?.Invoke();
            _config.PlayInBackgroundChanged += on => PlayInBackgroundChanged?.Invoke(on);
            _panel.Add(_config);

            // Module zones (around each module's touch zones), cards and the area under the top strip.
            float barBottom = layout.topBarPosition.y + (layout.topBar != null ? layout.topBar.rect.height : 64);
            var touch = new Rect[_moduleZones.Length];
            foreach (var c in layout.controls)
            {
                var z = new Rect(c.hitZone.x, c.hitZone.y, c.hitZone.width, c.hitZone.height);
                if (c.kind == ControlKind.Toggle) { barBottom = Mathf.Max(barBottom, z.yMax); continue; }
                if (c.module < 1 || c.module >= touch.Length) continue;
                var m = touch[c.module];
                touch[c.module] = m.width <= 0f ? z : Rect.MinMaxRect(Mathf.Min(m.xMin, z.xMin), Mathf.Min(m.yMin, z.yMin),
                                                                      Mathf.Max(m.xMax, z.xMax), Mathf.Max(m.yMax, z.yMax));
            }
            var cards = new Rect[touch.Length];
            for (int m = 1; m < touch.Length; m++)
            {
                if (touch[m].width <= 0f) continue;
                _moduleZones[m] = Grow(touch[m], ZoneMargin);
                var card = Grow(touch[m], CardMargin);
                cards[m] = Rect.MinMaxRect(Mathf.Max(card.xMin, PhotoPlate.xMin), Mathf.Max(card.yMin, PhotoPlate.yMin),
                                           Mathf.Min(card.xMax, PhotoPlate.xMax), Mathf.Min(card.yMax, PhotoPlate.yMax));
            }
            var area = Rect.MinMaxRect(ZoomMargin, barBottom + ZoomMargin, layout.size.x - ZoomMargin, layout.size.y - ZoomMargin);
            _zoom = new ModuleZoom(state, cards, area, i => Create(state, i));
            _zoom.Closed += UpdateZoomPicking;
            _zoom.Closed += SyncLight;
            _zoom.Opened += SyncLight;
            _zoom.Closing += LightPanel;
            // Out of the screen instead of hidden: nothing has to be built again when it comes back.
            _zoom.Frozen += frozen => _base.style.translate = new Translate(frozen ? -10f * layout.size.x : 0f, 0f);
            _panel.Add(_zoom);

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
            // A tap in the letterbox margins also puts the card back.
            RegisterCallback<PointerDownEvent>(e => { if (e.target == this) _zoom.Close(); });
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
            _zoom.Refresh(index, value);
            // The picture behind an open card does not show changes elsewhere on the panel.
            bool strip = c.Def.kind == ControlKind.Toggle;
            if (strip ? c.IsVector && c.Def.role == ControlRole.Mute : c.Def.module != _zoom.Module) _zoom.Thaw();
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
            _base.style.backgroundImage = bg != null ? new StyleBackground(bg) : new StyleBackground(StyleKeyword.None);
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
            var metal = Skin == SkinControl.CleanPhoto ? layout.sheenClean : layout.sheen;
            _sheen.SetMask(vector || help || ConfigOn ? null : metal);
            if (ZoomAllowed) _zoom.SetSkin(front, metal, vector, line);
            else _zoom.Close(animate: false);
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

        /// <summary>Moves the reflections of the photo skins (metal sheet and knobs) with the device's tilt (-1..1).</summary>
        public void SetLight(Vector2 tilt)
        {
            _light = tilt;
            SyncLight();
        }

        Vector2? _light;             // device tilt, once known

        /// <summary>Only what shows well is lit: the open card or the panel, and nothing while a card moves.</summary>
        void SyncLight()
        {
            if (!_light.HasValue || _zoom.Moving) return;
            if (!_zoom.IsOpen) LightPanel();
            _zoom.SetLight(_light.Value);
        }

        void LightPanel()
        {
            if (!_light.HasValue) return;
            _sheen.SetLight(_light.Value);
            foreach (var c in _controls)
                if (c is KnobControl knob) knob.SetLight(_light.Value);
        }

        /// <summary>
        /// Screen capture for the module zoom's animation, set by the app: calls back at the end of the
        /// frame with a temporary texture. Null = the real card moves.
        /// </summary>
        public Action<Action<RenderTexture>> CaptureScreen
        {
            set => _zoom.Capture = value == null ? null : done =>
            {
                // The drop-down would be in the picture.
                if (PresetsOn) { done(null); return; }
                // So would the credit, which goes on sliding above it.
                _credit.style.visibility = Visibility.Hidden;
                value(shot =>
                {
                    _credit.style.visibility = Visibility.Visible;
                    done(shot);
                });
            };
        }

        static Rect Grow(Rect r, float by) => Rect.MinMaxRect(r.xMin - by, r.yMin - by, r.xMax + by, r.yMax + by);

        bool _zoomEnabled;

        /// <summary>Module zoom on or off (set by the app: on for phones; on bigger screens the controls work directly).</summary>
        public bool ZoomEnabled
        {
            get => _zoomEnabled;
            set
            {
                if (_zoomEnabled == value) return;
                _zoomEnabled = value;
                UpdateSkin();
            }
        }

        /// <summary>Module zoom works in every skin, with no page open.</summary>
        bool ZoomAllowed => _zoomEnabled && !HelpOn && !ConfigOn;

        /// <summary>The module on the zoom card (1..4), or 0 in the overview.</summary>
        public int ZoomedModule => _zoom.Module;

        /// <summary>Lifts a module (1..4) onto the zoom card, or puts it back (0).</summary>
        public void ZoomTo(int module)
        {
            if (module == 0) { _zoom.Close(); return; }
            if (!ZoomAllowed) return;
            _zoom.Open(module);
            UpdateModuleLights();
            _presetMenu.SelectModule(module);
        }

        /// <summary>
        /// With zoom (phones) the modules' controls on the panel take no touches: a tap on a module
        /// opens its card, whose copies take them. Without zoom every control works as before.
        /// </summary>
        void UpdateZoomPicking()
        {
            bool zoom = ZoomAllowed;
            _zoomCatcher.style.display = zoom ? DisplayStyle.Flex : DisplayStyle.None;
            foreach (var c in _controls)
            {
                if (c.Def.kind == ControlKind.Toggle) continue;
                bool live = !zoom || c.Def.module < 1;
                c.pickingMode = live ? PickingMode.Position : PickingMode.Ignore;
            }
        }

        // A press on a module always opens its card: on release (tap), after ZoomHoldMs (long press) or
        // as soon as it moves. The finger is captured, so while it stays down it goes on moving the
        // control it was put on, although the card has lifted that control away from it.
        void OnCatcherDown(PointerDownEvent e)
        {
            if (e.pointerId == PointerId.mousePointerId && e.button != 0) return;
            e.StopPropagation();   // no fader strokes on the overview
            if (_tapPointer != -1) return;   // another finger is already choosing a module
            _tapDown = _tapLast = _panel.WorldToLocal(e.position);
            _tapModule = 0;
            for (int m = 1; m < _moduleZones.Length && _tapModule == 0; m++)
                if (_moduleZones[m].width > 0f && _moduleZones[m].Contains(_tapDown)) _tapModule = m;
            if (_tapModule == 0) return;
            _tapPointer = e.pointerId;
            _zoomCatcher.CapturePointer(e.pointerId);
            if (_holdTask == null) _holdTask = schedule.Execute(OpenFromPress);
            _holdTask.ExecuteLater(ZoomHoldMs);
        }

        void OnCatcherMove(PointerMoveEvent e)
        {
            if (e.pointerId != _tapPointer) return;
            e.StopPropagation();
            var p = _panel.WorldToLocal(e.position);
            if (!_carrying)
            {
                if ((p - _tapDown).magnitude <= ZoomTapSlop) return;
                OpenFromPress();
            }
            // The travel since the press counts too. Scaled so the control keeps up with the finger on the open card.
            var delta = (p - _tapLast) / _zoom.OpenScale(_tapModule);
            _tapLast = p;
            if (_carried != null && _zoom.Module == _tapModule && delta != Vector2.zero) _carried.Carry(delta);
        }

        void OnCatcherUp(PointerUpEvent e)
        {
            if (e.pointerId != _tapPointer) return;
            e.StopPropagation();
            int module = _carrying ? 0 : _tapModule;
            EndPress(e.pointerId);
            if (module != 0) ZoomTo(module);
        }

        /// <summary>Opens the pressed module with the finger still down, and hands it the control under it.</summary>
        void OpenFromPress()
        {
            if (_tapPointer == -1 || _carrying) return;
            _holdTask.Pause();
            _carrying = true;
            _carried = ControlNear(_tapModule, _tapDown);
            _carried?.BeginCarry();
            ZoomTo(_tapModule);
        }

        void EndPress(int pointerId)
        {
            if (pointerId != _tapPointer) return;
            _tapPointer = -1;
            _carrying = false;
            _carried = null;
            _holdTask?.Pause();
            if (_zoomCatcher.HasPointerCapture(pointerId)) _zoomCatcher.ReleasePointer(pointerId);
        }

        /// <summary>The module's control at (or nearest to, within <see cref="CarryReach"/>) a panel position, or null.</summary>
        ControlElement ControlNear(int module, Vector2 p)
        {
            ControlElement best = null;
            float bestZone = CarryReach, bestCentre = float.MaxValue;
            foreach (var c in _controls)
            {
                if (c.Def.module != module || c.Def.kind == ControlKind.Toggle) continue;
                var z = c.Def.hitZone;
                float dx = Mathf.Max(0f, Mathf.Max(z.x - p.x, p.x - (z.x + z.width)));
                float dy = Mathf.Max(0f, Mathf.Max(z.y - p.y, p.y - (z.y + z.height)));
                float zone = Mathf.Sqrt(dx * dx + dy * dy);
                float centre = Vector2.Distance(p, new Vector2(z.x + z.width * 0.5f, z.y + z.height * 0.5f));
                if (zone > bestZone || (zone == bestZone && centre >= bestCentre)) continue;
                best = c;
                bestZone = zone;
                bestCentre = centre;
            }
            return best;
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
            _zoom.SetControlOpacity(vector && !ModuleOn(_zoom.Module) ? OffModuleOpacity : 1f);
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
            _zoom.Invalidate();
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
