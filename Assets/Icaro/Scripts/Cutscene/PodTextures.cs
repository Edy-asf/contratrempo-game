using System.Collections.Generic;
using UnityEngine;

namespace Icaro
{
    // Texturas em pixel art do interior da cápsula, pintadas em código (64 px/m, sem filtro): chapas da parede com
    // juntas, rebites, riscos e a marca "EV-09"; metal escovado da moldura; faixa de perigo; e a telinha do monitor,
    // repintada durante a cutscene (altitude caindo, barras e o alerta piscando). Letras numa fonte de 3 x 5 pixels.
    public static class PodTextures
    {
        public const int ScreenWidth = 64, ScreenHeight = 40;

        static readonly Dictionary<char, string> k_Glyphs = new Dictionary<char, string>
        {
            { 'A', "010101111101101" }, { 'B', "110101110101110" }, { 'C', "011100100100011" },
            { 'D', "110101101101110" }, { 'E', "111100110100111" }, { 'F', "111100110100100" },
            { 'G', "011100101101011" }, { 'H', "101101111101101" }, { 'I', "111010010010111" },
            { 'J', "001001001101010" }, { 'K', "101101110101101" }, { 'L', "100100100100111" },
            { 'M', "101111111101101" }, { 'N', "110101101101101" }, { 'O', "010101101101010" },
            { 'P', "110101110100100" }, { 'Q', "010101101110011" }, { 'R', "110101110101101" },
            { 'S', "011100010001110" }, { 'T', "111010010010010" }, { 'U', "101101101101111" },
            { 'V', "101101101101010" }, { 'W', "101101111111101" }, { 'X', "101101010101101" },
            { 'Y', "101101010010010" }, { 'Z', "111001010100111" }, { '0', "111101101101111" },
            { '1', "010110010010111" }, { '2', "110001010100111" }, { '3', "110001010001110" },
            { '4', "101101111001001" }, { '5', "111100110001110" }, { '6', "011100110101010" },
            { '7', "111001010010010" }, { '8', "010101010101010" }, { '9', "010101011001110" },
            { '-', "000000111000000" }, { '.', "000000000000010" }, { ':', "000010000010000" },
            { '%', "101001010100101" }, { '/', "001001010100100" }, { '!', "010010010000010" },
        };

        static Texture2D Create(string name, int width, int height, TextureWrapMode wrap)
        {
            return new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = name, filterMode = FilterMode.Point, wrapMode = wrap, hideFlags = HideFlags.HideAndDontSave,
            };
        }

        static Color32 Shade(Color32 c, float k)
        {
            return new Color32((byte)Mathf.Clamp(c.r * k, 0f, 255f), (byte)Mathf.Clamp(c.g * k, 0f, 255f),
                (byte)Mathf.Clamp(c.b * k, 0f, 255f), c.a);
        }

        // Escreve com a fonte 3 x 5 (x, y = canto de cima à esquerda, contando de cima); devolve a largura escrita
        public static int Text(Color32[] pixels, int width, int height, int x, int y, string text, Color32 color, int scale = 1)
        {
            int start = x;
            foreach (char raw in text)
            {
                char c = char.ToUpperInvariant(raw);
                if (c != ' ' && k_Glyphs.TryGetValue(c, out string glyph))
                {
                    for (int i = 0; i < 15; i++)
                    {
                        if (glyph[i] != '1')
                            continue;
                        for (int sy = 0; sy < scale; sy++)
                        {
                            for (int sx = 0; sx < scale; sx++)
                                Set(pixels, width, height, x + (i % 3) * scale + sx, y + (i / 3) * scale + sy, color);
                        }
                    }
                }

                x += 4 * scale;
            }

            return x - start;
        }

        // Pixel contando de cima (a linha 0 da textura do Unity é a de baixo)
        static void Set(Color32[] pixels, int width, int height, int x, int y, Color32 color)
        {
            if (x < 0 || y < 0 || x >= width || y >= height)
                return;
            pixels[(height - 1 - y) * width + x] = color;
        }

        static void Rect(Color32[] pixels, int width, int height, int x, int y, int w, int h, Color32 color)
        {
            for (int j = 0; j < h; j++)
            {
                for (int i = 0; i < w; i++)
                    Set(pixels, width, height, x + i, y + j, color);
            }
        }

        // Chapas da parede: 128 x 128 px para 2 x 2 m, juntas a cada 0,5 m. A marca "EV-09" fica onde a parede da
        // janela a mostra no alto, à esquerda (a textura segue as medidas da parede, com o zero no meio dela).
        public static Texture2D Panel()
        {
            const int size = 128, cell = 32;
            var random = new System.Random(907);
            var pixels = new Color32[size * size];
            var baseColor = new Color32(52, 58, 72, 255);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int px = x / cell, py = y / cell, lx = x % cell, ly = y % cell;
                    float tone = 0.9f + ((px * 7 + py * 13) % 5) * 0.045f;
                    tone *= 1f - ly / (float)cell * 0.12f;            // sujeira descendo em cada chapa
                    tone *= 0.97f + (float)random.NextDouble() * 0.06f;
                    Color32 c = Shade(baseColor, tone);
                    if (lx == 0 || ly == 0)
                        c = Shade(baseColor, 0.42f);                  // junta
                    else if (lx == 1 || ly == 1)
                        c = Shade(baseColor, tone * 1.22f);           // beira clara
                    else if (lx == cell - 1 || ly == cell - 1)
                        c = Shade(baseColor, tone * 0.72f);           // beira escura
                    Set(pixels, size, size, x, y, c);
                }
            }

            // rebites nos cantos de cada chapa
            for (int py = 0; py < size / cell; py++)
            {
                for (int px = 0; px < size / cell; px++)
                {
                    foreach ((int ox, int oy) in new[] { (4, 4), (cell - 5, 4), (4, cell - 5), (cell - 5, cell - 5) })
                    {
                        int x = px * cell + ox, y = py * cell + oy;
                        Set(pixels, size, size, x, y, Shade(baseColor, 1.55f));
                        Set(pixels, size, size, x + 1, y, Shade(baseColor, 1.25f));
                        Set(pixels, size, size, x, y + 1, Shade(baseColor, 0.5f));
                        Set(pixels, size, size, x + 1, y + 1, Shade(baseColor, 0.5f));
                    }
                }
            }

            // riscos e manchas
            for (int i = 0; i < 26; i++)
            {
                int x = random.Next(size), y = random.Next(size), length = 3 + random.Next(9);
                int dx = random.Next(2) == 0 ? 1 : -1;
                bool steep = random.Next(3) == 0;
                for (int k = 0; k < length; k++)
                {
                    int sx = (x + (steep ? k / 3 * dx : k * dx) + size) % size, sy = (y + (steep ? k : k / 3)) % size;
                    if (sx % cell < 2 || sy % cell < 2)
                        continue;
                    Set(pixels, size, size, sx, sy, Shade(baseColor, 1.3f));
                }
            }

            for (int i = 0; i < 9; i++)
            {
                int cx = random.Next(size), cy = random.Next(size), radius = 2 + random.Next(4);
                for (int y = -radius; y <= radius; y++)
                {
                    for (int x = -radius; x <= radius; x++)
                    {
                        if (x * x + y * y > radius * radius || random.Next(3) == 0)
                            continue;
                        int sx = (cx + x + size) % size, sy = (cy + y + size) % size;
                        Color32 c = pixels[(size - 1 - sy) * size + sx];
                        Set(pixels, size, size, sx, sy, Shade(c, 0.8f));
                    }
                }
            }

            // "EV-09" em amarelo gasto: parede x de -0,76 a -0,45 m, y de 0,12 a 0,04 m (a textura cobre 2 m)
            var paint = new Color32(196, 164, 62, 255);
            int tx = Mathf.RoundToInt((2f - 0.76f) * 64f), ty = size - Mathf.RoundToInt(0.12f * 64f);
            var stencil = new Color32[size * size];
            Text(stencil, size, size, tx, ty, "EV-09", new Color32(255, 255, 255, 255));
            for (int i = 0; i < stencil.Length; i++)
            {
                if (stencil[i].a != 0 && random.Next(7) != 0)
                    pixels[i] = Shade(paint, 0.8f + (float)random.NextDouble() * 0.25f);
            }

            Texture2D texture = Create("Capsula_Chapa", size, size, TextureWrapMode.Repeat);
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        // Metal escovado (moldura, alças): riscos horizontais finos
        public static Texture2D Brushed()
        {
            const int size = 32;
            var random = new System.Random(311);
            var pixels = new Color32[size * size];
            var baseColor = new Color32(128, 134, 146, 255);
            for (int y = 0; y < size; y++)
            {
                float row = 0.88f + (float)random.NextDouble() * 0.2f;
                for (int x = 0; x < size; x++)
                    pixels[y * size + x] = Shade(baseColor, row * (0.96f + (float)random.NextDouble() * 0.08f));
            }

            Texture2D texture = Create("Capsula_Escovado", size, size, TextureWrapMode.Repeat);
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        // Faixa de perigo: listras amarelas e pretas em diagonal, gastas (32 x 8 px, repete em X)
        public static Texture2D Hazard()
        {
            const int width = 32, height = 8;
            var random = new System.Random(53);
            var pixels = new Color32[width * height];
            var yellow = new Color32(214, 170, 44, 255);
            var black = new Color32(26, 26, 30, 255);
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    bool stripe = (x + y) / 4 % 2 == 0;
                    Color32 c = Shade(stripe ? yellow : black, 0.85f + (float)random.NextDouble() * 0.2f);
                    if (random.Next(13) == 0)
                        c = Shade(c, 0.6f);
                    if (y == 0 || y == height - 1)
                        c = Shade(c, 0.55f);
                    pixels[y * width + x] = c;
                }
            }

            Texture2D texture = Create("Capsula_Perigo", width, height, TextureWrapMode.Repeat);
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        public static Texture2D Screen() => Create("Capsula_Tela", ScreenWidth, ScreenHeight, TextureWrapMode.Clamp);

        // A telinha: na órbita, leitura calma em ciano; na reentrada e na queda, a altitude despencando, as barras
        // tremendo e "ALERTA" piscando com a sirene. 'altitude' já vem no número que a tela mostra.
        public static void PaintScreen(Texture2D texture, Color32[] pixels, int scene, float time, int altitude,
            float danger, bool flash)
        {
            const int w = ScreenWidth, h = ScreenHeight;
            var back = new Color32(4, 14, 18, 255);
            var cyan = new Color32(110, 230, 255, 255);
            var dim = new Color32(40, 110, 130, 255);
            var amber = new Color32(255, 180, 70, 255);
            var red = new Color32(255, 70, 50, 255);
            bool alarm = scene >= 2;
            Color32 ink = alarm ? amber : cyan;

            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = alarm && flash ? new Color32(40, 8, 6, 255) : back;

            // moldura e título
            Rect(pixels, w, h, 0, 0, w, 1, dim);
            Rect(pixels, w, h, 0, h - 1, w, 1, dim);
            Text(pixels, w, h, 2, 2, "EVAC-09", ink);
            if (alarm)
            {
                if (flash)
                    Text(pixels, w, h, 36, 2, "ALERTA", red);
            }
            else
            {
                Text(pixels, w, h, 44, 2, Mathf.Repeat(time, 1.2f) < 0.6f ? "OK" : "OK.", dim);
            }

            Rect(pixels, w, h, 0, 8, w, 1, dim);

            // altitude e velocidade
            Text(pixels, w, h, 2, 11, "ALT", dim);
            Text(pixels, w, h, 18, 11, Mathf.Max(0, altitude).ToString("00000"), danger > 0.75f && flash ? red : ink);
            Text(pixels, w, h, 2, 18, "VEL", dim);
            int speed = scene == 1 ? 7600 + (int)(Mathf.Sin(time * 2f) * 4f) : scene == 2 ? 2900 - (int)(time * 90f) : 1015 + (int)(Mathf.Sin(time * 31f) * 9f);
            Text(pixels, w, h, 18, 18, speed.ToString("00000"), ink);

            // barras: casco, escudo térmico e paraquedas (que não abre)
            float hull = Mathf.Lerp(1f, 0.34f, danger), heat = scene == 1 ? 0.06f : Mathf.Lerp(0.55f, 1f, danger);
            Bar(pixels, 2, 26, hull, hull < 0.5f ? red : ink, dim, alarm ? time * 23f : 0f);
            Bar(pixels, 2, 30, heat, heat > 0.8f ? red : ink, dim, alarm ? time * 31f : 0f);
            Bar(pixels, 2, 34, scene == 1 ? 1f : 0f, ink, alarm && flash ? red : dim, 0f);

            // traço do sinal à direita
            for (int x = 0; x < 20; x++)
            {
                float wave = scene == 1
                    ? Mathf.Sin((x + time * 9f) * 0.6f) * 2f
                    : (Mathf.PerlinNoise(x * 0.9f, time * 14f) - 0.5f) * 9f * (0.5f + danger);
                Set(pixels, w, h, 42 + x, 30 + Mathf.RoundToInt(wave), alarm ? red : cyan);
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, false);
        }

        static void Bar(Color32[] pixels, int x, int y, float amount, Color32 fill, Color32 empty, float jitter)
        {
            const int w = ScreenWidth, h = ScreenHeight, length = 36;
            if (jitter != 0f)
                amount += (Mathf.PerlinNoise(jitter, y) - 0.5f) * 0.12f;
            int filled = Mathf.Clamp(Mathf.RoundToInt(amount * length), 0, length);
            for (int i = 0; i < length; i += 2)
                Rect(pixels, w, h, x + i, y, 1, 2, i < filled ? fill : empty);
        }
    }
}
