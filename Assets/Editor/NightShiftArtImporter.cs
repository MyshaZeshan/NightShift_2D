#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace NightShiftLastCheckout.Editor
{
    /// <summary>Keep the individual crops from the supplied sprite sheets crisp and consistently sliced.</summary>
    public sealed class NightShiftArtImporter : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Resources/NightShiftArt/")) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
#pragma warning disable 618
            importer.spritesheet = System.Array.Empty<SpriteMetaData>();
#pragma warning restore 618
            importer.spritePixelsPerUnit = 64;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.alphaIsTransparency = true;
        }
    }
}
#endif
