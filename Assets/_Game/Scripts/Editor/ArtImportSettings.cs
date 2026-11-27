using UnityEditor;

namespace PuppetGame.EditorTools
{
    /// <summary>Everything dropped into Assets/_Game/Art imports as a UI-ready sprite.</summary>
    public class ArtImportSettings : AssetPostprocessor
    {
        const string ArtFolder = "Assets/_Game/Art/";

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(ArtFolder)) return;
            var importer = (TextureImporter)assetImporter;
            if (!importer.importSettingsMissing && importer.textureType == TextureImporterType.Sprite) return;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = UnityEngine.TextureWrapMode.Clamp;
            importer.spritePixelsPerUnit = 100f;
        }
    }
}
