using UnityEditor;
using UnityEngine;

namespace TempOctopus.EditorTools
{
    /// <summary>
    /// Cartes malus, art de la maquette Figma et personnages : importés sans compression (sinon le texte des
    /// cartes devient flou et baveux), avec des mipmaps nets (Kaiser) et un filtrage trilinéaire pour rester
    /// lisibles même affichés petits sur la table.
    /// </summary>
    public class SharpUiTextures : AssetPostprocessor
    {
        // changer ce numéro réimporte les textures concernées
        public override uint GetVersion() => 2;

        static bool Concerned(string path) =>
            path.Contains("/Resources/Cards/") || path.Contains("/Resources/Refonte/") || path.Contains("/Resources/Noel/") || path.Contains("/Resources/Personnages/");

        void OnPreprocessTexture()
        {
            if (!Concerned(assetPath)) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default;
            ti.alphaIsTransparency = true;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.mipmapEnabled = true;
            ti.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
            ti.mipMapBias = -0.6f;
            ti.filterMode = FilterMode.Trilinear;
            ti.anisoLevel = 4;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.maxTextureSize = 2048;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            var web = ti.GetPlatformTextureSettings("WebGL");
            web.overridden = true;
            web.maxTextureSize = 2048;
            web.format = TextureImporterFormat.RGBA32;
            web.textureCompression = TextureImporterCompression.Uncompressed;
            ti.SetPlatformTextureSettings(web);
        }
    }
}
