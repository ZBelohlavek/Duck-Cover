using UnityEditor;

namespace DuckAndCover.EditorTools
{
    /// <summary>
    /// Import settings for the modelled environment pieces in Data/Resources/EnvArt (see Game/Env/EnvArt) and the
    /// weapons in Data/Resources/HeroWeapons (Game/Weapons/HeroWeaponArt): the *_n textures are tangent-space
    /// normal maps, *_c painted colour and *_g glow (sRGB), and fx_atlas a mask (linear).
    /// </summary>
    public class EnvArtImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Contains("/Resources/EnvArt/") && !assetPath.Contains("/Resources/HeroWeapons/")) return;
            var importer = (TextureImporter)assetImporter;
            // A plain 2D texture: the first imports on the owner's PC came in as cubemaps, which
            // Resources.Load<Texture2D> can't return, and every piece drew white.
            importer.textureShape = TextureImporterShape.Texture2D;
            if (assetPath.EndsWith("_n.jpg") || assetPath.EndsWith("_n.png"))
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.sRGBTexture = false;
            }
            else
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = !assetPath.EndsWith("fx_atlas.jpg");
            }
            importer.mipmapEnabled = true;
            importer.maxTextureSize = 2048;
        }
    }
}
