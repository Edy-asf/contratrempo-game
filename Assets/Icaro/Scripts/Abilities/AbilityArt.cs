using System;
using System.Collections.Generic;
using UnityEngine;

namespace Icaro
{
    // Quadros em pixel art das habilidades de combate, desenhados em código (estilo dos efeitos dos inimigos:
    // EnemyFxArt). Projéteis a 24 px/m, explosões e anéis do chão a 12 px/m. Sem brilho suave: miolo branco, rampa da
    // cor e borda em pixels saltados. Os Sprites ficam guardados para reaproveitar.
    public static class AbilityArt
    {
        public const int PixelsPerMeter = 24;
        public const int GroundPixelsPerMeter = 12;

        static readonly Dictionary<string, Sprite[]> s_Cache = new Dictionary<string, Sprite[]>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_Cache.Clear();

        static readonly Px k_White = new Px(255, 255, 255);

        // Rampas: escuro -> claro
        static readonly Px[] k_Cyan =
            { new Px(10, 70, 90), new Px(20, 130, 150), new Px(40, 200, 210), new Px(120, 245, 240), new Px(210, 255, 250) };
        static readonly Px[] k_Blue =
            { new Px(20, 40, 110), new Px(40, 80, 190), new Px(70, 140, 255), new Px(140, 200, 255), new Px(215, 240, 255) };
        static readonly Px[] k_Green =
            { new Px(15, 80, 50), new Px(30, 150, 80), new Px(80, 220, 120), new Px(160, 255, 170), new Px(225, 255, 225) };
        static readonly Px[] k_Ember =
            { new Px(80, 40, 20), new Px(150, 80, 35), new Px(215, 130, 60), new Px(250, 190, 110), new Px(255, 235, 190) };

        public enum Palette { Cyan, Blue, Green, Ember }

        static Px[] Ramp(Palette p) => p switch
        {
            Palette.Blue => k_Blue,
            Palette.Green => k_Green,
            Palette.Ember => k_Ember,
            _ => k_Cyan,
        };

        // ---------- sprites ----------

        public static Sprite[] Orb() => Get("Orbe", () => DrawOrb(22, Palette.Cyan, 4), PixelsPerMeter);

        public static Sprite[] PlasmaBall() => Get("Plasma", () => DrawOrb(30, Palette.Blue, 4), PixelsPerMeter);

        public static Sprite[] Disc() => Get("Disco", DrawDisc, PixelsPerMeter);

        // Redemoinho em volta da Singularidade (de frente para a câmera), raio em metros
        public static Sprite[] Vortex(float radius) =>
            Get("Vortice_" + radius.ToString("0.0"), () => DrawVortex(radius), GroundPixelsPerMeter);

        public static Sprite[] Blast(float radius, Palette palette) =>
            Get("Explosao_" + palette + "_" + radius.ToString("0.0"), () => DrawBlast(radius, palette),
                GroundPixelsPerMeter);

        // Anel deitado no chão que corre para fora (Pisão Sísmico)
        public static Sprite[] ShockRing(float radius) =>
            Get("Anel_" + radius.ToString("0.0"), () => DrawRing(radius, Palette.Ember), GroundPixelsPerMeter);

        // Holograma do Ícaro (Eco Holográfico), 2 m de altura
        public static Sprite[] Hologram() => Get("Holograma", DrawHologram, PixelsPerMeter);

        // "???" na cabeça dos inimigos confusos
        public static Sprite[] Confused() => Get("Confuso", DrawConfused, PixelsPerMeter);

        static Sprite[] Get(string key, Func<PixelCanvas[]> draw, float pixelsPerMeter)
        {
            if (s_Cache.TryGetValue(key, out Sprite[] cached) && cached[0])
                return cached;
            PixelCanvas[] frames = draw();
            var sprites = new Sprite[frames.Length];
            for (int i = 0; i < frames.Length; i++)
            {
                Texture2D texture = ItemArt.ToTexture(frames[i], "Habilidade_" + key + "_" + i);
                sprites[i] = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height),
                    new Vector2(0.5f, 0.5f), pixelsPerMeter, 0, SpriteMeshType.FullRect);
                sprites[i].name = "Habilidade_" + key + "_" + i;
            }

            s_Cache[key] = sprites;
            return sprites;
        }

        // ---------- desenhos ----------

        // Esfera de energia: miolo branco, rampa para a borda e faíscas girando em volta
        static PixelCanvas[] DrawOrb(int size, Palette palette, int count)
        {
            Px[] ramp = Ramp(palette);
            var frames = new PixelCanvas[count];
            float m = size / 2f;
            float r = size * 0.32f;
            for (int f = 0; f < count; f++)
            {
                var c = new PixelCanvas(size, size);
                float pulse = r * (1f + 0.08f * (f % 2 == 0 ? 1 : -1));
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - m, dy = y + 0.5f - m;
                    float u = Mathf.Sqrt(dx * dx + dy * dy) / pulse;
                    if (u > 1f)
                        continue;
                    Px color = u < 0.35f ? k_White : u < 0.6f ? ramp[4] : u < 0.82f ? ramp[3] : ramp[2];
                    c.Set(x, y, color);
                }

                // Faíscas em órbita, girando quadro a quadro
                for (int s = 0; s < 4; s++)
                {
                    float a = (s * 90f + f * 22.5f) * Mathf.Deg2Rad;
                    float d = r * 1.35f;
                    int sx = Mathf.RoundToInt(m + Mathf.Cos(a) * d - 0.5f), sy = Mathf.RoundToInt(m + Mathf.Sin(a) * d - 0.5f);
                    c.Set(sx, sy, ramp[4]);
                    c.Set(sx + (s % 2 == 0 ? 1 : 0), sy + (s % 2 == 0 ? 0 : 1), ramp[2]);
                }

                frames[f] = c;
            }

            return frames;
        }

        // Disco: aro verde com três lâminas girando e o miolo claro
        static PixelCanvas[] DrawDisc()
        {
            const int size = 18;
            float m = size / 2f;
            var frames = new PixelCanvas[4];
            for (int f = 0; f < 4; f++)
            {
                var c = new PixelCanvas(size, size);
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - m, dy = y + 0.5f - m;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg + f * 30f;
                    float blade = Mathf.Repeat(a, 120f);
                    if (d < 2.2f)
                        c.Set(x, y, k_White);
                    else if (d < 5.5f)
                        c.Set(x, y, k_Green[3]);
                    else if (d < 7f)
                        c.Set(x, y, blade < 70f ? k_Green[2] : k_Green[1]);
                    else if (d < 8.6f && blade < 28f)
                        c.Set(x, y, blade < 10f ? k_White : k_Green[4]);
                }

                frames[f] = c;
            }

            return frames;
        }

        // Redemoinho: braços em espiral pontilhados, girando para dentro
        static PixelCanvas[] DrawVortex(float radius)
        {
            int r = Mathf.CeilToInt(radius * GroundPixelsPerMeter);
            int size = r * 2 + 4;
            float m = size / 2f;
            var frames = new PixelCanvas[4];
            for (int f = 0; f < 4; f++)
            {
                var c = new PixelCanvas(size, size);
                for (int arm = 0; arm < 5; arm++)
                {
                    for (float t = 0.08f; t < 1f; t += 0.5f / r)
                    {
                        float a = arm * 72f + f * 18f + t * 300f;
                        float d = t * r;
                        int x = Mathf.RoundToInt(m + Mathf.Cos(a * Mathf.Deg2Rad) * d);
                        int y = Mathf.RoundToInt(m + Mathf.Sin(a * Mathf.Deg2Rad) * d);
                        // Pontilhado, mais denso e claro perto do centro
                        if (((x + y + f) & 1) == 0 || t < 0.35f)
                            c.Set(x, y, t < 0.3f ? new Px(210, 255, 250, 220) : new Px(80, 230, 230, (byte)(200 * (1.1f - t))));
                    }
                }

                frames[f] = c;
            }

            return frames;
        }

        // Explosão de energia de frente: clarão branco, bola na cor que cresce e se desfaz em pixels saltados
        static PixelCanvas[] DrawBlast(float radius, Palette palette)
        {
            Px[] ramp = Ramp(palette);
            int r = Mathf.CeilToInt(radius * GroundPixelsPerMeter);
            int size = r * 2 + 4;
            float m = size / 2f;
            float[] grow = { 0.3f, 0.6f, 0.85f, 1f, 1.04f, 1.06f };
            var frames = new PixelCanvas[grow.Length];
            var random = new System.Random(57);
            double w0 = random.NextDouble() * 6.28, w1 = random.NextDouble() * 6.28;
            for (int f = 0; f < grow.Length; f++)
            {
                var c = new PixelCanvas(size, size);
                float R = r * grow[f];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    double dx = x + 0.5 - m, dy = y + 0.5 - m;
                    double a = Math.Atan2(dy, dx);
                    double edge = R * (1 + 0.08 * Math.Sin(a * 6 + w0) + 0.05 * Math.Sin(a * 11 + w1));
                    double u = Math.Sqrt(dx * dx + dy * dy) / edge;
                    if (u > 1)
                        continue;
                    bool even = ((x + y) & 1) == 0;
                    Px? color = f switch
                    {
                        0 => u < 0.7 ? k_White : ramp[4],
                        1 => u < 0.4 ? k_White : u < 0.7 ? ramp[4] : u < 0.9 ? ramp[3] : ramp[2],
                        2 => u < 0.25 ? ramp[4] : u < 0.6 ? ramp[3] : u < 0.88 ? ramp[2] : ramp[1],
                        3 => u > 0.55 ? (u < 0.8 ? ramp[2] : ramp[1]) : even ? ramp[2] : (Px?)null,
                        4 => u > 0.7 ? (even ? ramp[1] : (Px?)null) : (x % 3 == 0 && y % 3 == 0 ? ramp[1] : (Px?)null),
                        _ => u > 0.85 && x % 2 == 0 && y % 3 == 0 ? ramp[0] : (Px?)null,
                    };
                    if (color.HasValue)
                        c.Set(x, y, color.Value);
                }

                frames[f] = c;
            }

            return frames;
        }

        // Silhueta de autômato em ciano translúcido (cabeça com visor, ombros largos, braços, pernas), com linhas de
        // varredura que descem quadro a quadro e o contorno mais claro
        static PixelCanvas[] DrawHologram()
        {
            const int w = 30, h = 48;
            var frames = new PixelCanvas[3];
            for (int f = 0; f < frames.Length; f++)
            {
                var body = new PixelCanvas(w, h);
                var fill = new Px(60, 200, 230, 150);
                // (y = 0 é o alto do quadro)
                body.FillFlat(PixelCanvas.Plate(11, 3, 8, 7, 1.5f, 2f), fill);        // cabeça
                body.FillFlat(PixelCanvas.Plate(7, 11, 16, 15, 1.5f, 3f), fill);      // tronco
                body.FillFlat(PixelCanvas.Plate(3, 13, 4, 16, 1f, 1.5f), fill);       // braço esquerdo
                body.FillFlat(PixelCanvas.Plate(23, 13, 4, 16, 1f, 1.5f), fill);      // braço direito
                body.FillFlat(PixelCanvas.Plate(9, 26, 5, 21, 1f, 1.5f), fill);       // perna esquerda
                body.FillFlat(PixelCanvas.Plate(16, 26, 5, 21, 1f, 1.5f), fill);      // perna direita

                var c = new PixelCanvas(w, h);
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    Px p = body.Get(x, y);
                    if (p.A == 0)
                        continue;
                    bool edge = body.Get(x - 1, y).A == 0 || body.Get(x + 1, y).A == 0 ||
                                body.Get(x, y - 1).A == 0 || body.Get(x, y + 1).A == 0;
                    // Linhas de varredura: uma faixa escura a cada 4 pixels, descendo
                    bool scan = ((y - f) % 4 + 4) % 4 == 0;
                    if (edge)
                        c.Set(x, y, new Px(190, 255, 255, 230));
                    else if (!scan)
                        c.Set(x, y, p);
                    else
                        c.Set(x, y, new Px(40, 140, 170, 70));
                }

                // Visor
                for (int x = 12; x <= 17; x++)
                    c.Set(x, 6, new Px(230, 255, 255, 255));
                frames[f] = c;
            }

            return frames;
        }

        // Três pontos de interrogação vermelhos, balançando
        static PixelCanvas[] DrawConfused()
        {
            var frames = new PixelCanvas[2];
            var red = new Px(240, 90, 90);
            var dark = new Px(120, 30, 30);
            int[] mark = // 5 x 7, de cima para baixo
            {
                0, 1, 1, 1, 0,
                1, 0, 0, 0, 1,
                0, 0, 0, 1, 0,
                0, 0, 1, 0, 0,
                0, 0, 1, 0, 0,
                0, 0, 0, 0, 0,
                0, 0, 1, 0, 0,
            };
            for (int f = 0; f < 2; f++)
            {
                var c = new PixelCanvas(21, 10);
                for (int q = 0; q < 3; q++)
                {
                    int ox = q * 7 + 1, oy = (q + f) % 2;
                    for (int i = 0; i < mark.Length; i++)
                    {
                        if (mark[i] == 0)
                            continue;
                        int x = ox + i % 5, y = 1 + oy + i / 5;
                        c.Set(x + 1, y + 1, dark);
                        c.Set(x, y, red);
                    }
                }

                frames[f] = c;
            }

            return frames;
        }

        // Anel de choque deitado: faixa clara que corre do centro até a borda, com poeira atrás
        static PixelCanvas[] DrawRing(float radius, Palette palette)
        {
            Px[] ramp = Ramp(palette);
            int r = Mathf.CeilToInt(radius * GroundPixelsPerMeter);
            int size = r * 2 + 4;
            float m = size / 2f;
            const int count = 6;
            var frames = new PixelCanvas[count];
            for (int f = 0; f < count; f++)
            {
                var c = new PixelCanvas(size, size);
                float front = r * (0.25f + 0.75f * (f + 1) / count);
                float width = Mathf.Max(3f, r * 0.08f);
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - m, dy = y + 0.5f - m;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float behind = front - d;
                    bool even = ((x + y) & 1) == 0;
                    if (behind >= 0f && behind < width)
                        c.Set(x, y, behind < width * 0.4f ? ramp[4] : ramp[3]);
                    else if (behind >= width && behind < width * 3f && even && f < count - 1)
                        c.Set(x, y, ramp[1]);
                }

                frames[f] = c;
            }

            return frames;
        }
    }
}
