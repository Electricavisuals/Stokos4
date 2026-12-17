using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Stokos.Build.Editor
{
    /// <summary>
    /// Applies the Android player settings of the app in one place, so they are
    /// reproducible and reviewable instead of being clicked in Project Settings.
    /// Run from the menu, or in batch mode with
    /// <c>-executeMethod Stokos.Build.Editor.AndroidPlayerSetup.Apply</c>.
    /// </summary>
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

            // Default icon: Unity scales it to every Android legacy/round size.
            // The project imports images as sprites by default; an icon must be a plain texture.
            if (AssetImporter.GetAtPath(IconPath) is TextureImporter ti && ti.textureType != TextureImporterType.Default)
            {
                ti.textureType = TextureImporterType.Default;
                ti.mipmapEnabled = false;
                ti.alphaIsTransparency = true;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.SaveAndReimport();
            }
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            if (icon != null) PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            else Debug.LogWarning($"[Stokos] Icon not found at {IconPath}.");

            // The template left SampleScene (deleted) in the build list.
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(MainScene, true) };

            AssetDatabase.SaveAssets();
            Debug.Log($"[Stokos] Android player settings applied: {ApplicationId} {Version} ({VersionCode}), " +
                      $"minSdk {(int)MinSdk}, targetSdk {TargetSdk}, IL2CPP ARM64, landscape only, icon {(icon != null ? "set" : "missing")}.");
        }
    }
}
