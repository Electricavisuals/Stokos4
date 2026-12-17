using UnityEditor;
using UnityEngine;

namespace Stokos.Panel.Editor
{
    /// <summary>
    /// Import rules for the Stokos assets:
    /// - PNGs under Assets/Stokos/Art become UI sprites at full resolution (the panel photo is 2670x1600,
    ///   so the default 2048 max size would downscale it). Applied only on first import, so manual
    ///   tweaks in the inspector are kept.
    /// - CSVs under Assets/Stokos/Data are assigned the <see cref="PanelCsvImporter"/> override.
    /// </summary>
    public sealed class PanelAssetRules : AssetPostprocessor
    {
        public const string ArtFolder = "Assets/Stokos/Art/";
        public const string DataFolder = "Assets/Stokos/Data/";

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(ArtFolder, System.StringComparison.Ordinal)) return;
            if (!assetImporter.importSettingsMissing) return;

            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
            ti.maxTextureSize = 4096;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
        }

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            foreach (var path in imported)
            {
                if (!path.StartsWith(DataFolder, System.StringComparison.Ordinal)) continue;
                if (!path.EndsWith(".csv", System.StringComparison.OrdinalIgnoreCase)) continue;
                if (AssetImporter.GetAtPath(path) is PanelCsvImporter) continue;
                // Persisted in the .meta file; triggers a reimport with the panel importer.
                AssetDatabase.SetImporterOverride<PanelCsvImporter>(path);
            }
        }
    }
}
