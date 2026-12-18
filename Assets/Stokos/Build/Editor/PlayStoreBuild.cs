using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEngine;

namespace Stokos.Build.Editor
{
    /// <summary>
    /// Release build for Google Play (com.DimaVJ.Stokos4): an Android App Bundle (.aab), signed with
    /// the app's own keystore, IL2CPP for ARM64 + ARMv7 (Play serves each device only its ABI; ARMv7
    /// keeps the old app's 32-bit users), native symbol table inside the bundle.
    /// Uses the build profile Assets/Settings/Build Profiles/Android Play Store.asset (App Bundle on,
    /// release, symbols); the everyday profile for Build And Run to the phone stays untouched.
    /// The keystore is never copied into the project: pick it in Player Settings > Publishing Settings
    /// (Unity keeps only its path; the passwords live in memory until the editor closes).
    /// </summary>
    public static class PlayStoreBuild
    {
        public const string ProfilePath = "Assets/Settings/Build Profiles/Android Play Store.asset";
        /// <summary>Output folder, next to the project (as the phone builds).</summary>
        public const string OutputFolder = "../BUILD";
        /// <summary>Google Play has versionCode 8 (old app, "Castellassa"); every upload needs a higher one.</summary>
        public const int PlayVersionCode = 8;

        const AndroidArchitecture ReleaseArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.ARMv7;

        [MenuItem("Stokos/Play Store/Build App Bundle (.aab)", priority = 20)]
        public static void Build()
        {
            AndroidPlayerSetup.Apply();

            string problem = CheckSigning();
            if (problem != null)
            {
                EditorUtility.DisplayDialog("Stokos - signing", problem +
                    "\n\nProject Settings > Player > Android > Publishing Settings:\n" +
                    "1. Custom Keystore on, Select... the app's .keystore (from its folder; do not copy it into the project).\n" +
                    "2. Type the keystore password, choose the alias, type its password.\n" +
                    "Unity forgets the passwords when the editor closes.", "Open Player Settings");
                SettingsService.OpenProjectSettings("Project/Player");
                return;
            }

            var profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(ProfilePath);
            if (profile == null)
            {
                EditorUtility.DisplayDialog("Stokos", $"Build profile not found: {ProfilePath}", "OK");
                return;
            }

            int code = PlayerSettings.Android.bundleVersionCode;
            string version = PlayerSettings.bundleVersion;
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", OutputFolder));
            string path = Path.Combine(folder, $"Stokos4-{version}-{code}.aab");
            string warn = code <= PlayVersionCode ? $"\n\nWARNING: Google Play already has versionCode {PlayVersionCode}: this one must be higher." : "";
            if (!EditorUtility.DisplayDialog("Stokos - Play Store bundle",
                    $"{PlayerSettings.applicationIdentifier}\nversion {version}, versionCode {code}\n" +
                    $"targetSdk {(int)PlayerSettings.Android.targetSdkVersion}, ARM64 + ARMv7, IL2CPP\n\n{path}" +
                    "\n\nEvery upload to Google Play needs a new versionCode (Stokos > Play Store > Bump Version Code)." + warn,
                    "Build", "Cancel"))
                return;

            Directory.CreateDirectory(folder);
            var architectures = PlayerSettings.Android.targetArchitectures;
            try
            {
                PlayerSettings.Android.targetArchitectures = ReleaseArchitectures;
                var report = BuildPipeline.BuildPlayer(new BuildPlayerWithProfileOptions
                {
                    buildProfile = profile,
                    locationPathName = path,
                    options = BuildOptions.None,
                });
                var s = report.summary;
                if (s.result == UnityEditor.Build.Reporting.BuildResult.Succeeded)
                {
                    Debug.Log($"[Stokos] Play Store bundle built: {path} ({s.totalSize / (1024f * 1024f):0.0} MB, {s.totalTime:mm\\:ss}).");
                    EditorUtility.RevealInFinder(path);
                }
                else
                {
                    Debug.LogError($"[Stokos] Play Store bundle failed: {s.result}, {s.totalErrors} errors (see the Console).");
                }
            }
            finally
            {
                // The everyday phone builds stay ARM64 only (faster).
                PlayerSettings.Android.targetArchitectures = architectures;
                AssetDatabase.SaveAssets();
            }
        }

        [MenuItem("Stokos/Play Store/Bump Version Code", priority = 21)]
        public static void BumpVersionCode()
        {
            int code = PlayerSettings.Android.bundleVersionCode + 1;
            if (!EditorUtility.DisplayDialog("Stokos", $"versionCode {code - 1} -> {code}?", "Bump", "Cancel")) return;
            PlayerSettings.Android.bundleVersionCode = code;
            AssetDatabase.SaveAssets();
            Debug.Log($"[Stokos] versionCode {code}.");
        }

        /// <summary>Null when the custom keystore is set and unlocked, otherwise what is missing.</summary>
        static string CheckSigning()
        {
            if (!PlayerSettings.Android.useCustomKeystore)
                return "Google Play needs the bundle signed with the app's own key (the one the old app was signed with), not Unity's debug key.";
            string ks = PlayerSettings.Android.keystoreName;
            if (string.IsNullOrEmpty(ks) || !File.Exists(ks))
                return $"Keystore not found: '{ks}'.";
            if (string.IsNullOrEmpty(PlayerSettings.Android.keystorePass))
                return "The keystore password is not set (Unity does not save it between sessions).";
            if (string.IsNullOrEmpty(PlayerSettings.Android.keyaliasName))
                return "No key alias chosen.";
            if (string.IsNullOrEmpty(PlayerSettings.Android.keyaliasPass))
                return "The key alias password is not set (Unity does not save it between sessions).";
            return null;
        }
    }
}
