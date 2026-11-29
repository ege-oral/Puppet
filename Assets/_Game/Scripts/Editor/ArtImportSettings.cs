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
            // Only a file's first import: after that its settings are left alone, so a texture set
            // up on purpose (e.g. a repeating floor or curtain) isn't turned back into a sprite.
            if (!importer.importSettingsMissing) return;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = UnityEngine.TextureWrapMode.Clamp;
            importer.spritePixelsPerUnit = 100f;
        }
    }
}
