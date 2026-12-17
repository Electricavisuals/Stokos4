using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEngine;

namespace Stokos.Build.Editor
{
    /// <summary>
    /// Applies the Android player settings of the app in one place, so they are
    /// reproducible and reviewable instead of being clicked in Project Settings.
    /// Run from the menu, or in batch mode with
    /// <c>-executeMethod Stokos.Build.Editor.AndroidPlayerSetup.Apply</c>.
    /// The icons are also set by themselves when the editor loads and none is set yet.
    /// </summary>
    [InitializeOnLoad]
    public static class AndroidPlayerSetup
    {
        // Same identity as the old Android app (Google Play listing com.DimaVJ.Stokos4),
        // so V2 can ship as an update of it. Old release: versionCode 8, "Castellassa".
        public const string CompanyName = "DimaVJ";
        public const string ProductName = "Stokos4";
        public const string ApplicationId = "com.DimaVJ.Stokos4";
        public const string Version = "2.0";
        public const int VersionCode = 9;

        // Highest API level installed with this Unity (SDK Platform 17).
        public const int TargetSdk = 37;
        public const AndroidSdkVersions MinSdk = AndroidSdkVersions.AndroidApiLevel26;

        public const string MainScene = "Assets/Scenes/STOKOS4.unity";

        // Launcher icon of the old app (144x144, res/drawable-xxhdpi), copied by scripts/build_ui_art.py.
        public const string IconPath = "Assets/Stokos/Icon/ic_launcher.png";
        // Adaptive icon layers (Android 8+), made from it by scripts/build_icon.py.
        public const string AdaptiveBackPath = "Assets/Stokos/Icon/icon_adaptive_back.png";
        public const string AdaptiveForePath = "Assets/Stokos/Icon/icon_adaptive_fore.png";

        static AndroidPlayerSetup()
        {
            // Once, after the first compile: fill the icons if the project has none.
            EditorApplication.delayCall += () =>
            {
                if (Application.isBatchMode) return;
                var current = PlayerSettings.GetIcons(NamedBuildTarget.Unknown, IconKind.Any);
                if (current.Length > 0 && current[0] != null) return;
                if (ApplyIcons()) AssetDatabase.SaveAssets();
            };
        }

        [MenuItem("Stokos/Apply Android Player Settings")]
        public static void Apply()
        {
            PlayerSettings.companyName = CompanyName;
            PlayerSettings.productName = ProductName;
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, ApplicationId);

            PlayerSettings.Android.bundleVersionCode = VersionCode;
            PlayerSettings.Android.minSdkVersion = MinSdk;
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)TargetSdk;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);

            // The panel is a 2670x1600 landscape photo: landscape only, either way up.
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

            bool icon = ApplyIcons();

            // The template left SampleScene (deleted) in the build list.
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(MainScene, true) };

            AssetDatabase.SaveAssets();
            Debug.Log($"[Stokos] Android player settings applied: {ApplicationId} {Version} ({VersionCode}), " +
                      $"minSdk {(int)MinSdk}, targetSdk {TargetSdk}, IL2CPP ARM64, landscape only, icon {(icon ? "set" : "missing")}.");
        }

        /// <summary>
        /// Sets the default icon and the Android adaptive icon (cream ground + the icon inside the
        /// safe zone; Unity 6.7 only has adaptive icons on Android, minSdk 26). Returns false if the icon is missing.
        /// </summary>
        public static bool ApplyIcons()
        {
            var icon = LoadIcon(IconPath);
            if (icon == null)
            {
                Debug.LogWarning($"[Stokos] Icon not found at {IconPath}.");
                return false;
            }
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);

            var back = LoadIcon(AdaptiveBackPath);
            var fore = LoadIcon(AdaptiveForePath);
            if (back != null && fore != null) SetAndroidIcons(AndroidPlatformIconKind.Adaptive, back, fore);
            else Debug.LogWarning("[Stokos] Adaptive icon layers missing: run scripts/build_icon.py.");
            Debug.Log("[Stokos] App icon set.");
            return true;
        }

        /// <summary>Same textures for every size of an Android icon kind (layers: background, foreground).</summary>
        static void SetAndroidIcons(PlatformIconKind kind, params Texture2D[] layers)
        {
            var icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
            foreach (var i in icons) i.SetTextures(layers);
            PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
        }

        /// <summary>Loads an icon texture; the project imports images as sprites, an icon must be a plain texture.</summary>
        static Texture2D LoadIcon(string path)
        {
            if (AssetImporter.GetAtPath(path) is TextureImporter ti && ti.textureType != TextureImporterType.Default)
            {
                ti.textureType = TextureImporterType.Default;
                ti.mipmapEnabled = false;
                ti.alphaIsTransparency = true;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
