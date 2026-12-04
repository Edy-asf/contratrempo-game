using System;
using System.Collections.Generic;
using UnityEngine;

namespace Icaro
{
    // Texturas dos efeitos (Fx) em pixel art, desenhadas em código (filtro Point, sem mipmap): pontos com o brilho em
    // degraus, fumaça em manchas com borda pontilhada (matriz de Bayer), anel, hexágonos, faixas, pedra, cristal e o
    // metal do Disco de Caça. Estilo B (pedido do usuário em 2026-11-27): os efeitos são 3D (volume, movimento, luz),
    // mas o que se vê de perto continua em pixels de borda dura, como o resto do jogo.
    public static class FxTextures
    {
        static readonly Dictionary<string, Texture2D> s_Cache = new Dictionary<string, Texture2D>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_Cache.Clear();

        static readonly float[] k_Bayer =
        {
            0f / 16f, 8f / 16f, 2f / 16f, 10f / 16f,
            12f / 16f, 4f / 16f, 14f / 16f, 6f / 16f,
            3f / 16f, 11f / 16f, 1f / 16f, 9f / 16f,
            15f / 16f, 7f / 16f, 13f / 16f, 5f / 16f,
        };

        public static float Bayer(int x, int y) => k_Bayer[(y & 3) * 4 + (x & 3)];

        // Valor em degraus com pontilhado na passagem de um degrau para o outro (sem gradiente liso)
        public static float Dither(float value, int steps, int x, int y)
        {
            float v = Mathf.Clamp01(value) * steps;
            float low = Mathf.Floor(v);
            return Mathf.Clamp01((low + (v - low > Bayer(x, y) ? 1f : 0f)) / steps);
        }

        static Texture2D Make(string name, int w, int h, Func<int, int, Color> paint, bool repeat = false)
        {
            if (s_Cache.TryGetValue(name, out Texture2D cached) && cached)
                return cached;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "Fx_" + name,
                filterMode = FilterMode.Point,
                wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };
            var pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                pixels[y * w + x] = paint(x, y);
            tex.SetPixels(pixels);
            tex.Apply(false, false);
            s_Cache[name] = tex;
            return tex;
        }

        static float Hash(int x, int y, int seed)
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 2147483647);
            h = (h ^ (h >> 13)) * 1274126177u;
            return (h ^ (h >> 16)) / 4294967295f;
        }

        // Ruído de valor suave (0 a 1), repetindo a cada 'period' pixels
        static float ValueNoise(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float a = Hash(((x0 % period) + period) % period, ((y0 % period) + period) % period, seed);
            float b = Hash((((x0 + 1) % period) + period) % period, ((y0 % period) + period) % period, seed);
            float c = Hash(((x0 % period) + period) % period, (((y0 + 1) % period) + period) % period, seed);
            float d = Hash((((x0 + 1) % period) + period) % period, (((y0 + 1) % period) + period) % period, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static float Radial(int x, int y, int size)
        {
            float c = (size - 1) * 0.5f;
            float dx = (x - c) / (size * 0.5f), dy = (y - c) / (size * 0.5f);
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        // Ponto de brilho: miolo cheio e dois degraus em volta (faíscas, brasas, ciscos)
        public static Texture2D Dot => Make("Ponto", 16, 16, (x, y) =>
        {
            float r = Radial(x, y, 16);
            float a = r < 0.3f ? 1f : r < 0.55f ? 0.7f : r < 0.8f ? 0.35f : 0f;
            return new Color(1f, 1f, 1f, a);
        });

        // Clarão: brilho maior com a borda pontilhada
        public static Texture2D Glow => Make("Clarao", 32, 32, (x, y) =>
        {
            float r = Radial(x, y, 32);
            float v = Mathf.Pow(Mathf.Clamp01(1f - r), 1.6f);
            return new Color(1f, 1f, 1f, Dither(v, 5, x, y));
        });

        // Fumaça e bola de fogo: 4 manchas (folha de 4 quadros), miolo mais claro, borda irregular pontilhada
        public static Texture2D Smoke => Make("Fumaca", 128, 32, (x, y) =>
        {
            int frame = x / 32, lx = x % 32;
            float r = Radial(lx, y, 32);
            float n = ValueNoise(lx / 6f + frame * 7.3f, y / 6f + frame * 3.1f, 64, 11) * 0.65f +
                      ValueNoise(lx / 3f + frame * 2.7f, y / 3f, 64, 23) * 0.35f;
            float body = Mathf.Clamp01((1f - r * 1.15f) * 1.6f + (n - 0.5f) * 0.9f);
            float a = Dither(body, 3, lx, y);
            float shade = Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(1f - r + (n - 0.5f) * 0.6f));
            shade = Mathf.Round(shade * 4f) / 4f;
            return new Color(shade, shade, shade, a);
        });

        // Anel fino com o lado de dentro sumindo em degraus (ondas de choque)
        public static Texture2D Ring => Make("Anel", 64, 64, (x, y) =>
        {
            float r = Radial(x, y, 64);
            float a = r > 0.98f ? 0f : r > 0.86f ? 1f : r > 0.74f ? 0.55f : r > 0.6f ? 0.22f : 0f;
            return new Color(1f, 1f, 1f, Dither(a, 4, x, y));
        });

        // Branco liso (linhas dos raios elétricos)
        public static Texture2D White => Make("Branco", 4, 4, (x, y) => Color.white);

        // Faixas horizontais (rolam sobre as esferas de energia)
        public static Texture2D Bands => Make("Faixas", 16, 16, (x, y) =>
        {
            float v = (y % 8) < 2 ? 1f : (y % 8) < 3 ? 0.4f : 0f;
            return new Color(v, v, v, 1f);
        }, true);

        // Hexágonos (o escudo da Égide), em grade que se repete
        public static Texture2D Hex => Make("Hexagonos", 32, 28, (x, y) =>
        {
            // Distância à borda da célula hexagonal mais próxima
            float px = x + 0.5f, py = y + 0.5f;
            float best = 99f;
            for (int i = -1; i <= 2; i++)
            for (int j = -1; j <= 2; j++)
            {
                float cx = i * 16f + (j & 1) * 8f, cy = j * 14f;
                float dx = Mathf.Abs(px - cx), dy = Mathf.Abs(py - cy);
                float d = Mathf.Max(dx * 0.866f + dy * 0.5f, dy);
                best = Mathf.Min(best, d);
            }
            float edge = best > 7f ? 1f : best > 6f ? 0.45f : 0f;
            return new Color(edge, edge, edge, 1f);
        }, true);

        // Pedra: manchas de cinza em 4 tons (pedras, torrões; a cor vem da partícula)
        public static Texture2D Rock => Make("Pedra", 16, 16, (x, y) =>
        {
            float n = ValueNoise(x / 3f, y / 3f, 16, 5) * 0.7f + Hash(x, y, 9) * 0.3f;
            float v = Mathf.Round(Mathf.Lerp(0.5f, 1f, n) * 4f) / 4f;
            return new Color(v, v, v, 1f);
        }, true);

        // Cristal: faixas diagonais claras (cacos lilás, espinhos do Golem)
        public static Texture2D Crystal => Make("Cristal", 16, 16, (x, y) =>
        {
            int d = (x + y) % 8;
            float v = d == 0 ? 1f : d < 3 ? 0.82f : 0.62f;
            return new Color(v, v, v, 1f);
        }, true);

        // Brilho total (máscara de emissão cheia)
        public static Texture2D Full => Make("Cheio", 4, 4, (x, y) => Color.white);

        // Metal do Disco de Caça: chapas com rebites e linhas de painel (U ao longo do aro, V de dentro para fora)
        public static Texture2D DiscMetal => Make("Disco_Metal", 32, 16, (x, y) =>
        {
            float v = 0.72f + Hash(x, y, 31) * 0.08f;
            if (x % 8 == 0)
                v = 0.45f;                           // juntas entre as chapas
            if (y == 3 || y == 12)
                v = 0.55f;                           // vincos
            if (x % 8 == 4 && (y == 7 || y == 8))
                v = 0.95f;                           // rebites
            v = Mathf.Round(v * 8f) / 8f;
            return new Color(v, v, v, 1f);
        }, true);

        // Máscara da emissão do disco: a faixa de energia no meio do aro e as pontas das lâminas
        public static Texture2D DiscGlow => Make("Disco_Brilho", 32, 16, (x, y) =>
        {
            float g = (y >= 6 && y <= 9) && x % 8 != 0 ? 1f : 0f;
            return new Color(g, g, g, 1f);
        }, true);
    }
}
