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

        // Icon master of the old app (1024x1024, from E:\FEINES\Stokos-4_Virtual\RENDER\ICONS\).
        public const string IconPath = "Assets/Stokos/Icon/icon-1024.png";
        // Adaptive icon layers (Android 8+), one set per size, made from it by scripts/build_icon.py:
        // Adaptive/{back,fore,mono}_<size>.png (background, foreground, monochrome for themed icons).
        public const string AdaptiveFolder = "Assets/Stokos/Icon/Adaptive";
        static readonly string[] AdaptiveLayers = { "back", "fore", "mono" };
        // Android TV banner (Adaptive/banner_{back,fore}_<width>.png): the panel photo.
        static readonly string[] BannerLayers = { "banner_back", "banner_fore" };

        static AndroidPlayerSetup()
        {
            // After a compile: fill the icons if the project has none (default or adaptive).
            EditorApplication.delayCall += () =>
            {
                if (Application.isBatchMode) return;
                bool changed = ApplyIdentifiers();
                if (!IconsComplete()) changed |= ApplyIcons();
                if (changed) AssetDatabase.SaveAssets();
            };
        }

        [MenuItem("Stokos/Apply Android Player Settings")]
        public static void Apply()
        {
            PlayerSettings.companyName = CompanyName;
            PlayerSettings.productName = ProductName;
            PlayerSettings.bundleVersion = Version;
            ApplyIdentifiers();

            // Never lower it: every Google Play upload needs a higher versionCode (Stokos > Play Store > Bump Version Code).
            PlayerSettings.Android.bundleVersionCode = System.Math.Max(PlayerSettings.Android.bundleVersionCode, VersionCode);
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
        /// Sets the default icon and the Android adaptive icon, each size with its own layers (cream
        /// ground, the icon inside the safe zone, monochrome; Unity 6.7 only has adaptive icons on
        /// Android, minSdk 26). Returns false if the icon is missing.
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

            string adaptive = SetLayers(AndroidPlatformIconKind.Adaptive, AdaptiveLayers);
            string banner = SetLayers(AndroidPlatformIconKind.AdaptiveBanner, BannerLayers);
            Debug.Log($"[Stokos] App icon set (adaptive {adaptive}, TV banner {banner}).");
            return true;
        }

        /// <summary>Gives every size of an Android icon kind its own layer files (&lt;layer&gt;_&lt;width&gt;.png). Returns "set/total".</summary>
        static string SetLayers(PlatformIconKind kind, string[] names)
        {
            var icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
            int set = 0;
            foreach (var i in icons)
            {
                // The icon asks for a fixed number of layers (adaptive: background, foreground, monochrome).
                var layers = new Texture2D[i.maxLayerCount];
                bool ok = true;
                for (int l = 0; l < layers.Length; l++)
                {
                    layers[l] = l < names.Length ? LoadIcon($"{AdaptiveFolder}/{names[l]}_{i.width}.png") : null;
                    ok &= l >= i.minLayerCount || layers[l] != null;
                }
                if (!ok) continue;
                i.SetTextures(layers);
                set++;
            }
            PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
            if (set < icons.Length)
                Debug.LogWarning($"[Stokos] {kind}: layers missing for {icons.Length - set} of {icons.Length} sizes: run scripts/build_icon.py.");
            return $"{set}/{icons.Length}";
        }

        /// <summary>Same application identifier on every platform (Google Play: com.DimaVJ.Stokos4). Returns true if one changed.</summary>
        public static bool ApplyIdentifiers()
        {
            bool changed = false;
            foreach (var target in new[] { NamedBuildTarget.Android, NamedBuildTarget.iOS, NamedBuildTarget.Standalone })
            {
                if (PlayerSettings.GetApplicationIdentifier(target) == ApplicationId) continue;
                PlayerSettings.SetApplicationIdentifier(target, ApplicationId);
                changed = true;
            }
            return changed;
        }

        /// <summary>True when the default icon and every adaptive size have their layers.</summary>
        static bool IconsComplete()
        {
            var current = PlayerSettings.GetIcons(NamedBuildTarget.Unknown, IconKind.Any);
            if (current.Length == 0 || current[0] == null || AssetDatabase.GetAssetPath(current[0]) != IconPath) return false;
            foreach (var kind in new[] { AndroidPlatformIconKind.Adaptive, AndroidPlatformIconKind.AdaptiveBanner })
                foreach (var i in PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind))
                {
                    var t = i.GetTextures();
                    if (t.Length < 2 || t[0] == null || t[1] == null) return false;
                }
            return true;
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
