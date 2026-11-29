using UnityEditor;

namespace MusicTowers.EditorTools
{
    /// <summary>
    /// Import settings for the rune-frame HUD pieces in <c>Resources/HUD</c> (cut from the kit sheets by
    /// Tools/Art/cut_hud_kit.py): kept at their exact pixel size (no power-of-two rescale, so the 9-slice borders in
    /// <see cref="RuneHud"/> line up), no mipmaps, clamped, uncompressed so the ink lines stay crisp.
    /// </summary>
    public sealed class HudTextureImport : AssetPostprocessor
    {
        const string Folder = "Assets/MusicTowers/Resources/HUD/";

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder)) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.wrapMode = UnityEngine.TextureWrapMode.Clamp;
            ti.filterMode = UnityEngine.FilterMode.Bilinear;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.sRGBTexture = true;
        }
    }
}
