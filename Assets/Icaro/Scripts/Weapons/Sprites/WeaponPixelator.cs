using System.Collections.Generic;
using UnityEngine;

namespace Icaro
{
    // Pixelização da arte pintada das armas (pedido do usuário em 2026-11-18: o céu e as armas eram as únicas coisas
    // lisas num jogo de pixel art; fixo em 4 px, sem opção). A arte pintada (quadros em Resources/Armas/<chave>/ e as
    // artes de lado e das skins do Arsenal) é reduzida na placa de vídeo para que um pixel dela ocupe PixelSize pixels
    // de tela a 1080p (escala com a altura da tela) e mostrada sem filtro. As cópias ficam guardadas por imagem e
    // tamanho; o desenho em código já é pixel art e não passa aqui. O céu (Icaro/NightSky) usa o mesmo tamanho.
    public static class WeaponPixelator
    {
        public const int PixelSize = 4;

        static Material s_Material;
        static bool s_Missing;
        static readonly Dictionary<(Texture2D, int), Texture2D> s_Cache = new Dictionary<(Texture2D, int), Texture2D>();

        // screenFraction: quanto da altura da tela a imagem inteira ocupa
        public static Texture Get(Texture2D source, float screenFraction, int pixelSize = PixelSize)
        {
            if (!source || pixelSize <= 1 || s_Missing)
                return source;
            int rows = Mathf.Max(8, Mathf.RoundToInt(screenFraction * 1080f / pixelSize));
            if (rows >= source.height)
                return source;
            if (s_Cache.TryGetValue((source, rows), out Texture2D cached) && cached)
                return cached;

            if (!s_Material)
            {
                Shader shader = Resources.Load<Shader>("Sprites/PixelReduce");
                if (!shader || !shader.isSupported)
                {
                    s_Missing = true;
                    Debug.LogWarning("[Ícaro] Pixelização das armas: shader Hidden/Icaro/PixelReduce não encontrado.");
                    return source;
                }
                s_Material = new Material(shader) { name = "ReduzirPixel", hideFlags = HideFlags.HideAndDontSave };
            }

            int columns = Mathf.Max(1, Mathf.RoundToInt(source.width * (float)rows / source.height));
            s_Material.SetVector("_OutSize", new Vector4(columns, rows, 0f, 0f));
            RenderTexture target = RenderTexture.GetTemporary(columns, rows, 0, RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.sRGB);
            Graphics.Blit(source, target, s_Material);

            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = target;
            var result = new Texture2D(columns, rows, TextureFormat.RGBA32, false, false)
            {
                name = source.name + "_Pixel" + pixelSize,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };
            result.ReadPixels(new Rect(0, 0, columns, rows), 0, 0, false);
            result.Apply(false, true);
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);

            s_Cache[(source, rows)] = result;
            return result;
        }
    }
}
