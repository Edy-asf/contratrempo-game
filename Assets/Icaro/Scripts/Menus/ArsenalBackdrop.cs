using System;

namespace Icaro
{
    // Fundo da vitrine do Arsenal em pixel art, na cor da arma (sem UnityEngine, para a prévia fora do Unity compilar o
    // mesmo arquivo): céu escuro em degradê, brilho atrás da arma, anéis tracejados de relógio com as marcas dos
    // minutos, chão em grade em perspectiva até o horizonte, estrelas, linhas de varredura e vinheta em degraus.
    // A imagem é desenhada a 4 px de tela por pixel (1920 x 1080) com 6 px de folga em volta para o movimento do mouse.
    // RGBA, linha 0 embaixo (como a Texture2D).
    public static class ArsenalBackdrop
    {
        public const int Width = 492;
        public const int Height = 276;
        public const int Scale = 4;
        public const float CenterY = 111f; // centro dos anéis (atrás da arma), em pixels a partir do alto
        public const float Horizon = 165f; // começo do chão

        static readonly float[] k_Bayer = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
        static readonly float[] k_Rings = { 44f, 72f, 104f, 142f, 188f, 244f };
        const float k_TickRing = 104f;

        public static byte[] Paint(float r, float g, float b)
        {
            int w = Width, h = Height;
            var pixels = new byte[w * h * 4];
            float cx = w * 0.5f, cy = CenterY;
            // Cor dos traços: a da arma puxada para o branco
            float lr = Lerp(r, 1f, 0.3f) * 255f, lg = Lerp(g, 1f, 0.3f) * 255f, lb = Lerp(b, 1f, 0.3f) * 255f;

            for (int yt = 0; yt < h; yt++)
            for (int x = 0; x < w; x++)
            {
                float v = yt / (float)(h - 1);
                float cr = Lerp(4f, 9f, v), cg = Lerp(6f, 13f, v), cb = Lerp(12f, 22f, v);
                float dx = x + 0.5f - cx, dy = yt + 0.5f - cy;
                float d = (float)Math.Sqrt(dx * dx + dy * dy);
                bool floor = yt > Horizon;

                // Brilho atrás da arma, em degraus pontilhados
                float glow = Quant((float)Math.Pow(Math.Max(0f, 1f - d / 230f), 2.2f), 7, x, yt) * 0.3f;
                cr += r * 255f * glow;
                cg += g * 255f * glow;
                cb += b * 255f * glow;

                // Anéis tracejados (mais fracos atrás do chão)
                float fade = floor ? 0.3f : 1f;
                double angle = Math.Atan2(dy, dx) / (2.0 * Math.PI) + 0.5;
                for (int k = 0; k < k_Rings.Length; k++)
                {
                    if (Math.Abs(d - k_Rings[k]) > 0.55f)
                        continue;
                    double count = 16 + k * 10;
                    double f = Frac((angle + k * 0.13) * count);
                    if (f < (k % 2 == 0 ? 0.7 : 0.35))
                        Mix(ref cr, ref cg, ref cb, lr, lg, lb, (0.34f - k * 0.045f) * fade);
                }

                // Marcas dos minutos no anel do meio (a cada cinco, maiores)
                if (d > k_TickRing + 0.5f && d < k_TickRing + 9f)
                {
                    double minute = angle * 60.0;
                    double nearest = Math.Round(minute);
                    bool major = (int)nearest % 5 == 0;
                    double across = Math.Abs(minute - nearest) * 2.0 * Math.PI / 60.0 * d;
                    if (across < 0.6 && d < k_TickRing + (major ? 9f : 4.5f))
                        Mix(ref cr, ref cg, ref cb, lr, lg, lb, (major ? 0.42f : 0.22f) * fade);
                }

                if (floor)
                {
                    // Grade em perspectiva: linhas onde a coordenada do chão passa de um inteiro para o outro
                    float depth = yt - Horizon;
                    bool across = Math.Floor(600.0 / depth / 26.0) != Math.Floor(600.0 / (depth + 1.0) / 26.0);
                    bool along = Math.Floor(dx / depth * 2.2) != Math.Floor((dx + 1f) / depth * 2.2);
                    float near = Math.Min(1f, depth / (h - Horizon));
                    cr *= 0.85f;
                    cg *= 0.85f;
                    cb *= 0.85f;
                    if (across || along)
                        Mix(ref cr, ref cg, ref cb, lr, lg, lb, (0.05f + 0.3f * near) * Clamp01((depth - 3f) / 14f));
                }
                else if ((int)Horizon == yt)
                {
                    Mix(ref cr, ref cg, ref cb, lr, lg, lb, 0.5f);
                }
                else if (Hash(x, yt, 11u) < 0.003f && d > 60f)
                {
                    float star = 70f + Hash(x, yt, 29u) * 110f;
                    cr = Math.Max(cr, star);
                    cg = Math.Max(cg, star);
                    cb = Math.Max(cb, star * 1.08f);
                }

                // Linhas de varredura e vinheta em degraus
                if (yt % 3 == 2)
                {
                    cr *= 0.92f;
                    cg *= 0.92f;
                    cb *= 0.92f;
                }

                float ex = (x + 0.5f - w * 0.5f) / (w * 0.5f), ey = (yt + 0.5f - h * 0.5f) / (h * 0.5f);
                float edge = (float)Math.Sqrt(ex * ex * 0.8f + ey * ey);
                float dark = Quant(Clamp01((edge - 0.55f) / 0.6f), 4, x, yt);
                float keep = 1f - 0.75f * dark;

                int i = ((h - 1 - yt) * w + x) * 4;
                pixels[i] = Byte(cr * keep);
                pixels[i + 1] = Byte(cg * keep);
                pixels[i + 2] = Byte(cb * keep);
                pixels[i + 3] = 255;
            }

            return pixels;
        }

        // Mancha redonda branca com o alfa caindo em degraus pontilhados (brilho e sombra da arma, tingidos depois)
        public static byte[] Glow(int size)
        {
            var pixels = new byte[size * size * 4];
            float c = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f - c) / c, dy = (y + 0.5f - c) / c;
                float a = Quant((float)Math.Pow(Clamp01(1f - (float)Math.Sqrt(dx * dx + dy * dy)), 1.6f), 6, x, y);
                int i = (y * size + x) * 4;
                pixels[i] = pixels[i + 1] = pixels[i + 2] = 255;
                pixels[i + 3] = Byte(a * 255f);
            }

            return pixels;
        }

        static float Quant(float value, int levels, int x, int y)
        {
            float bayer = (k_Bayer[(y & 3) * 4 + (x & 3)] + 0.5f) / 16f;
            return Clamp01((float)Math.Floor(value * levels + bayer - 0.5f) / levels);
        }

        static void Mix(ref float r, ref float g, ref float b, float tr, float tg, float tb, float amount)
        {
            r += (tr - r) * amount;
            g += (tg - g) * amount;
            b += (tb - b) * amount;
        }

        static float Hash(int x, int y, uint seed)
        {
            uint n = (uint)x * 374761393u + (uint)y * 668265263u + seed * 2246822519u;
            n = (n ^ (n >> 13)) * 1274126177u;
            n ^= n >> 16;
            return (n & 0xFFFFFF) / 16777216f;
        }

        static double Frac(double v) => v - Math.Floor(v);
        static float Lerp(float a, float b, float t) => a + (b - a) * t;
        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
        static byte Byte(float v) => (byte)(v < 0f ? 0 : v > 255f ? 255 : v);
    }
}
