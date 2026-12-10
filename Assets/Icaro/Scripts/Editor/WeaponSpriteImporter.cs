using UnityEditor;
using UnityEngine;

namespace Icaro.EditorTools
{
    // Configura a importação das artes das armas em 1ª pessoa (Assets/Icaro/Resources/Armas/<Arma>/*.png): pixel art
    // nítido (filtro Point), sem compressão nem mipmaps, transparência ligada e tamanho máximo grande. Roda sozinho ao
    // importar ou reimportar a imagem. As artes da vitrine do Arsenal ficam com filtro bilinear e mipmaps. As mãos das
    // habilidades (Assets/Icaro/Resources/Maos/*.png, AbilityHand) entram do mesmo jeito que as armas.
    public class WeaponSpriteImporter : AssetPostprocessor
    {
        public const string Folder = "Assets/Icaro/Resources/Armas/";
        public const string HandsFolder = "Assets/Icaro/Resources/Maos/";

        void OnPreprocessTexture()
        {
            string path = assetPath.Replace('\\', '/');
            if (!path.StartsWith(Folder) && !path.StartsWith(HandsFolder))
                return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            // Artes da vitrine do Arsenal (lateral.png, fundo.png, skins/): pintadas em alta resolução e mostradas em
            // vários tamanhos (lista, cartão, skins) e girando com o mouse, então filtro bilinear com mipmaps
            string file = System.IO.Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
            if (file == "lateral" || file == "fundo" || assetPath.Replace('\\', '/').Contains("/skins/"))
            {
                importer.filterMode = FilterMode.Bilinear;
                importer.mipmapEnabled = true;
                importer.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
            }
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 4096;
        }
    }
}
