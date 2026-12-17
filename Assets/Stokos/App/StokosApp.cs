using System;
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

        [SerializeField] PanelLayout layout;
        [SerializeField] ThemeStyleSheet theme;

        public PanelState State { get; private set; }
        public StokosEngine Engine { get; private set; }

        EngineBinding _binding;
        PanelSettings _panelSettings;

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
            if (cam != null) cam.backgroundColor = new Color32(28, 28, 28, 255);

            State = new PanelState(layout);
            Engine = new StokosEngine(AudioSettings.outputSampleRate, (uint)DateTime.Now.Ticks);
            _binding = new EngineBinding(State, Engine);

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
            doc.rootVisualElement.Add(new PanelView(State));
        }

        void BuildAudio()
        {
            if (FindAnyObjectByType<AudioListener>() == null) gameObject.AddComponent<AudioListener>();

            var go = new GameObject("Audio");
            go.transform.SetParent(transform, false);
            go.AddComponent<AudioSource>();
            var output = go.AddComponent<StokosAudioOutput>();
            output.Engine = Engine;
        }

        void OnDestroy()
        {
            _binding?.Dispose();
            if (_panelSettings != null) Destroy(_panelSettings);
        }
    }
}
