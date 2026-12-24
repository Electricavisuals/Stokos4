using System;
using System.Collections;
using Stokos.Audio;
using Stokos.Core;
using Stokos.Panel;
using Stokos.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Stokos.App
{
    /// <summary>
    /// Composition root: loads the panel layout, creates the panel state, the sound engine,
    /// the binding between them, the UI Toolkit photo skin and the audio output.
    /// Created automatically after the first scene loads if the scene has none, so the
    /// scene needs no setup.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class StokosApp : MonoBehaviour
    {
        public const string LayoutResource = "CONTROLS";
        public const string ThemeResource = "StokosTheme";
        const string OutputPrefsKey = "stokos.output";
        const string BackgroundPrefsKey = "stokos.background";
        const string SkinPrefsKey = "stokos.skin";
        const string OldPitchPrefsKey = "stokos.pitch"; // removed pitch selector (2026-12-19)

        [SerializeField] PanelLayout layout;
        [SerializeField] ThemeStyleSheet theme;

        public PanelState State { get; private set; }
        public StokosEngine Engine { get; private set; }

        EngineBinding _binding;
        BackgroundAudio _background;
        PanelSettings _panelSettings;
        PanelView _view;
        readonly TiltLight _tilt = new TiltLight();

        /// <summary>Reflections that follow the device's tilt.</summary>
        public TiltLight Tilt => _tilt;
        Vector2Int _screen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (FindAnyObjectByType<StokosApp>() != null) return;
            new GameObject("Stokos").AddComponent<StokosApp>();
        }

        void Awake()
        {
            if (layout == null) layout = Resources.Load<PanelLayout>(LayoutResource);
            if (theme == null) theme = Resources.Load<ThemeStyleSheet>(ThemeResource);
            if (layout == null)
            {
                Debug.LogError($"[Stokos] Panel layout '{LayoutResource}' not found in Resources.");
                enabled = false;
                return;
            }

            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep; // the old app kept the screen on too
            var cam = Camera.main;
            if (cam != null)
            {
                // Everything is UI: the camera only clears the screen (no sky, no HDR buffer, no objects).
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color32(28, 28, 28, 255);
                cam.allowHDR = false;
                cam.cullingMask = 0;
            }

            State = new PanelState(layout);
            // The app opens in the skin it was left in.
            int skin = State.IndexOf(0, ControlRole.Skin);
            if (skin >= 0)
            {
                State.Set(skin, PlayerPrefs.GetInt(SkinPrefsKey, 0));
                State.Changed += (i, v) =>
                {
                    if (i != skin) return;
                    PlayerPrefs.SetInt(SkinPrefsKey, Mathf.RoundToInt(v));
                    PlayerPrefs.Save();
                };
            }
            Engine = new StokosEngine(AudioSettings.outputSampleRate, (uint)DateTime.Now.Ticks);
            Engine.Output.Deserialize(PlayerPrefs.GetString(OutputPrefsKey, ""));
            _binding = new EngineBinding(State, Engine);
            PlayerPrefs.DeleteKey(OldPitchPrefsKey);

            BuildUi();
            BuildAudio();
        }

        void BuildUi()
        {
            _panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
            _panelSettings.name = "Stokos Panel Settings";
            _panelSettings.themeStyleSheet = theme;
            _panelSettings.scaleMode = PanelScaleMode.ConstantPixelSize;
            _panelSettings.scale = 1f;

            var go = new GameObject("UI");
            go.SetActive(false);
            go.transform.SetParent(transform, false);
            var doc = go.AddComponent<UIDocument>();
            doc.panelSettings = _panelSettings;
            go.SetActive(true);
            _view = new PanelView(State, Engine.Output);
            _view.DeviceChannels = DeviceChannels();
            _view.OutputChanged += SaveOutput;
            _view.PlayInBackgroundChanged += on => SetBackground(on);
            _view.CaptureScreen = done => StartCoroutine(CaptureScreen(done));
            doc.rootVisualElement.Add(_view);
            UpdateZoom();
            _tilt.SetActive(true);
        }

        static IEnumerator CaptureScreen(Action<RenderTexture> done)
        {
            yield return new WaitForEndOfFrame();
            var shot = RenderTexture.GetTemporary(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32);
            shot.filterMode = FilterMode.Bilinear;
            shot.wrapMode = TextureWrapMode.Clamp;
            ScreenCapture.CaptureScreenshotIntoRenderTexture(shot);
            done(shot);
        }

        void OnApplicationPause(bool paused) => _tilt.SetActive(!paused);

        void Update()
        {
            if (_tilt.Update(Time.unscaledDeltaTime)) _view.SetLight(_tilt.Value);
            // Folding phones and split screen change the size while running.
            if (_screen.x != Screen.width || _screen.y != Screen.height) UpdateZoom();
        }

        /// <summary>Tapping a module zooms it on phones only; tablets and desktops have room enough.</summary>
        void UpdateZoom()
        {
            _screen = new Vector2Int(Screen.width, Screen.height);
            _view.ZoomEnabled = ScreenClass.IsPhone();
        }

        /// <summary>Output channels of the audio device (2 on phones; 4+ on some desktop interfaces).</summary>
        static int DeviceChannels()
        {
            switch (AudioSettings.GetConfiguration().speakerMode)
            {
                case AudioSpeakerMode.Mono: return 1;
                case AudioSpeakerMode.Quad: return 4;
                case AudioSpeakerMode.Surround: return 5;
                case AudioSpeakerMode.Mode5point1: return 6;
                case AudioSpeakerMode.Mode7point1: return 8;
                default: return 2;
            }
        }

        void SaveOutput()
        {
            PlayerPrefs.SetString(OutputPrefsKey, Engine.Output.Serialize());
            PlayerPrefs.Save();
        }

        void BuildAudio()
        {
            if (FindAnyObjectByType<AudioListener>() == null) gameObject.AddComponent<AudioListener>();

            var go = new GameObject("Audio");
            go.transform.SetParent(transform, false);
            go.AddComponent<AudioSource>();
            var output = go.AddComponent<StokosAudioOutput>();
            output.Engine = Engine;

            _background = new BackgroundAudio(Engine, output, AudioSettings.outputSampleRate);
            SetBackground(PlayerPrefs.GetInt(BackgroundPrefsKey, 0) != 0);
        }

        /// <summary>"PLAY IN BACKGROUND" (Config page): keeps sounding with the screen off or in another app.</summary>
        void SetBackground(bool on)
        {
            _background.SetEnabled(on);
            _view.PlayInBackground = on;
            PlayerPrefs.SetInt(BackgroundPrefsKey, on ? 1 : 0);
            PlayerPrefs.Save();
        }

        void OnDestroy()
        {
            _tilt.SetActive(false);
            _background?.Dispose();
            _binding?.Dispose();
            if (_panelSettings != null) Destroy(_panelSettings);
        }
    }
}
