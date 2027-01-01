using System;
using UnityEditor;
using UnityEngine;

internal sealed class KaolineAssetPostprocessor : AssetPostprocessor
{
    private void OnPreprocessTexture()
    {
        const string root = "Assets/Resources/Kaoline/";
        if (!assetPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) return;
        bool ui = assetPath.StartsWith(root + "Art/Figma/", StringComparison.Ordinal) ||
                  assetPath.StartsWith(root + "Art/Samples/", StringComparison.Ordinal) ||
                  assetPath.StartsWith(root + "Words/Demo", StringComparison.Ordinal) ||
                  assetPath.StartsWith(root + "Media/Prototype", StringComparison.Ordinal);
        bool pixelArt = ui ||
                        assetPath.StartsWith("Assets/Art/", StringComparison.Ordinal) ||
                        assetPath.StartsWith(root + "Art/", StringComparison.Ordinal) ||
                        assetPath.StartsWith(root + "Words/", StringComparison.Ordinal) ||
                        assetPath.StartsWith(root + "Media/", StringComparison.Ordinal) ||
                        assetPath.StartsWith("Assets/StageContent/Media/", StringComparison.Ordinal);
        if (!pixelArt) return;

        var texture = (TextureImporter)assetImporter;
        // USS must use the entire texture, including disconnected shapes in the logo.
        if (ui)
        {
            texture.textureType = TextureImporterType.Default;
            texture.spriteImportMode = SpriteImportMode.None;
        }
        texture.filterMode = FilterMode.Point;
        texture.textureCompression = TextureImporterCompression.Uncompressed;
        texture.npotScale = TextureImporterNPOTScale.None;
        texture.mipmapEnabled = false;
    }
}
