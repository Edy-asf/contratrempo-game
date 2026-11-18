using System;
using System.Collections.Generic;

namespace Icaro
{
    // O logotipo do título (CONTRATEMPO) em pixel art desenhada em código, sem fonte (sem UnityEngine, para a prévia
    // fora do Unity compilar o mesmo arquivo). Letras próprias numa grade de células (13 de altura, traço vertical de 3
    // e horizontal de 2, quinas chanfradas), cada célula vira Scale x Scale pixels de metal grafite com bisel (luz em
    // cima e à esquerda, sombra embaixo e à direita), um friso gravado atravessando a palavra, contorno escuro e
    // sombra. Uma fratura diagonal racha a palavra: o lado de baixo fica deslocado (o tempo fora do compasso) e a luz
    // lilás vaza pela fresta; o núcleo lilás aceso fica dentro do último O. Devolve a imagem, o brilho lilás (para a
    // camada que pulsa) e onde cada letra começa e termina (para animar as letras em pedaços).
    // RGBA, linha 0 embaixo (como a Texture2D).
    public static class TitleLogoArt
    {
        public const int Scale = 3;
        const int k_Rows = 13;
        const int k_Gap = 2;          // células entre as letras
        const int k_Margin = 10;      // pixels em volta (contorno, sombra e brilho)
        const int k_ShiftX = 3, k_ShiftY = 2;
        const float k_Slant = 0.22f;   // itálico: pixels para a direita por pixel de altura

        public sealed class Result
        {
            public int Width, Height;
            public byte[] Pixels;
            public byte[] Glow;
            public int[] LetterStart, LetterEnd;   // em pixels, a partir da esquerda
            public int Top, Bottom;                // linhas das letras, a partir do alto
        }

        // Material de cada pixel
        const byte Empty = 0, Metal = 1, Core = 2, Crack = 3;

        static readonly byte[] k_Outline = { 10, 10, 18 };
        static readonly byte[] k_Lilac = { 206, 150, 255 };
        static readonly byte[] k_LilacHot = { 246, 226, 255 };

        public static Result Paint(string text)
        {
            text = text.ToUpperInvariant();
            var glyphs = new List<bool[,]>();
            int cells = 0;
            foreach (char c in text)
            {
                bool[,] g = Glyph(c);
                glyphs.Add(g);
                cells += g.GetLength(0);
            }
            cells += k_Gap * Math.Max(0, glyphs.Count - 1);

            int slant = (int)Math.Ceiling(k_Rows * Scale * k_Slant);
            int w = cells * Scale + k_Margin * 2 + k_ShiftX + slant;
            int h = k_Rows * Scale + k_Margin * 2 + k_ShiftY;
            var mat = new byte[w, h];          // y para baixo
            var letter = new int[w, h];
            var res = new Result
            {
                Width = w, Height = h, LetterStart = new int[glyphs.Count], LetterEnd = new int[glyphs.Count],
                Top = k_Margin, Bottom = k_Margin + k_Rows * Scale + k_ShiftY,
            };

            // Letras na grade
            int cx = 0;
            int lastO = text.LastIndexOf('O');
            for (int i = 0; i < glyphs.Count; i++)
            {
                bool[,] g = glyphs[i];
                int gw = g.GetLength(0);
                res.LetterStart[i] = k_Margin + cx * Scale - 2;
                res.LetterEnd[i] = k_Margin + (cx + gw) * Scale + k_ShiftX + slant + 2;
                for (int gx = 0; gx < gw; gx++)
                for (int gy = 0; gy < k_Rows; gy++)
                {
                    if (!g[gx, gy])
                        continue;
                    for (int sx = 0; sx < Scale; sx++)
                    for (int sy = 0; sy < Scale; sy++)
                    {
                        int y = k_Margin + gy * Scale + sy;
                        int x = k_Margin + (cx + gx) * Scale + sx + Lean(y);
                        mat[x, y] = Metal;
                        letter[x, y] = i + 1;
                    }
                }

                // Núcleo aceso no último O: um losango no miolo
                if (i == lastO)
                {
                    float oy = k_Margin + k_Rows * 0.5f * Scale;
                    float ox = k_Margin + (cx + gw * 0.5f) * Scale + Lean((int)oy);
                    for (int x = (int)ox - 6; x <= (int)ox + 6; x++)
                    for (int y = (int)oy - 9; y <= (int)oy + 9; y++)
                    {
                        float d = Math.Abs(x + 0.5f - ox - Lean(y) + Lean((int)oy)) / 4.6f + Math.Abs(y + 0.5f - oy) / 7.6f;
                        if (d <= 1f && mat[x, y] == Empty)
                        {
                            mat[x, y] = Core;
                            letter[x, y] = i + 1;
                        }
                    }
                }

                cx += gw + k_Gap;
            }

            // Fratura: uma linha diagonal pelo meio da palavra; o que fica abaixo dela desce e anda para a direita, e
            // a fresta acende em lilás
            float ax = w * 0.43f, bx = w * 0.53f;   // de cima (ax) para baixo (bx)
            var cut = new byte[w, h];
            var cutLetter = new int[w, h];
            for (int y = h - 1; y >= 0; y--)
            for (int x = w - 1; x >= 0; x--)
            {
                float t = (y - res.Top) / (float)(k_Rows * Scale);
                float lx = ax + (bx - ax) * t + (float)Math.Sin(y * 0.9f) * 0.8f;
                if (x + 0.5f > lx)
                {
                    int sx = x - k_ShiftX, sy = y - k_ShiftY;
                    if (sx >= 0 && sy >= 0 && sx + 0.5f > lx)
                    {
                        cut[x, y] = mat[sx, sy];
                        cutLetter[x, y] = letter[sx, sy];
                    }
                }
                else
                {
                    cut[x, y] = mat[x, y];
                    cutLetter[x, y] = letter[x, y];
                }
            }
            // A fresta: os pixels vazios entre as duas metades, na altura das letras e encostados no metal de um dos
            // lados, viram luz
            for (int y = res.Top; y < res.Bottom; y++)
            for (int x = 1; x < w - 1; x++)
            {
                if (cut[x, y] != Empty)
                    continue;
                float t = (y - res.Top) / (float)(k_Rows * Scale);
                float lx = ax + (bx - ax) * t + (float)Math.Sin(y * 0.9f) * 0.8f;
                if (x + 0.5f < lx - 1f || x + 0.5f > lx + k_ShiftX + 1f)
                    continue;
                int owner = 0;
                for (int k = 1; k <= 3 && owner == 0; k++)
                {
                    if (x - k >= 0 && cut[x - k, y] == Metal) owner = cutLetter[x - k, y];
                    else if (x + k < w && cut[x + k, y] == Metal) owner = cutLetter[x + k, y];
                }
                if (owner == 0)
                    continue;
                cut[x, y] = Crack;
                cutLetter[x, y] = owner;
            }
            mat = cut;

            // Cor
            var px = new byte[w * h * 4];
            var lit = new float[w, h];         // quanto cada pixel emite (para o brilho)
            float panel = res.Top + k_Rows * Scale * 0.64f;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                byte m = mat[x, y];
                float r, g, b, a = 1f;
                if (m == Empty)
                {
                    // contorno e sombra
                    if (Near(mat, x, y, 1))
                    {
                        r = k_Outline[0]; g = k_Outline[1]; b = k_Outline[2];
                    }
                    else if (Solid(mat, x - 3, y - 3) || Solid(mat, x - 2, y - 3) || Solid(mat, x - 3, y - 2))
                    {
                        r = g = b = 0f;
                        a = 0.55f;
                    }
                    else
                        continue;
                }
                else if (m == Core || m == Crack)
                {
                    bool hot = m == Core
                        ? CountNeighbors(mat, x, y, Core) >= 8 && (x + y) % 3 != 0
                        : CountNeighbors(mat, x, y, Crack) >= 3;
                    byte[] c = hot ? k_LilacHot : k_Lilac;
                    r = c[0]; g = c[1]; b = c[2];
                    lit[x, y] = hot ? 1f : 0.8f;
                }
                else
                {
                    // grafite em degradê vertical, puxado para o lilás perto da fresta e do núcleo
                    float v = (y - res.Top) / (float)(k_Rows * Scale + k_ShiftY);
                    v = Math.Max(0f, Math.Min(1f, v));
                    r = Lerp(118f, 50f, v);
                    g = Lerp(124f, 53f, v);
                    b = Lerp(146f, 70f, v);
                    // faixas escovadas
                    if (y % 4 == 1)
                    {
                        r *= 0.93f; g *= 0.93f; b *= 0.93f;
                    }
                    // friso gravado atravessando a palavra
                    if (Math.Abs(y + 0.5f - panel) < 0.6f)
                    {
                        r *= 0.55f; g *= 0.55f; b *= 0.62f;
                    }
                    else if (Math.Abs(y + 0.5f - (panel + 1f)) < 0.6f)
                    {
                        r = r * 0.7f + 60f; g = g * 0.7f + 62f; b = b * 0.7f + 74f;
                    }

                    // bisel: luz em cima e à esquerda, sombra embaixo e à direita
                    bool up = !IsMetal(mat, x, y - 1), down = !IsMetal(mat, x, y + 1);
                    bool leftE = !IsMetal(mat, x - 1, y), rightE = !IsMetal(mat, x + 1, y);
                    if (up)
                    {
                        r = 214f; g = 220f; b = 236f;
                    }
                    else if (leftE)
                    {
                        r += 46f; g += 48f; b += 54f;
                    }
                    else if (down)
                    {
                        r *= 0.48f; g *= 0.48f; b *= 0.56f;
                    }
                    else if (rightE)
                    {
                        r *= 0.68f; g *= 0.68f; b *= 0.76f;
                    }
                    else if (!IsMetal(mat, x, y - 2))
                    {
                        r += 26f; g += 27f; b += 30f;
                    }

                    // reflexo lilás perto da luz
                    float near = LightNear(mat, x, y, 5);
                    if (near > 0f)
                    {
                        float k = (float)Math.Ceiling(near * 3f) / 3f * 0.45f;
                        r = Lerp(r, k_Lilac[0], k);
                        g = Lerp(g, k_Lilac[1], k);
                        b = Lerp(b, k_Lilac[2], k);
                    }
                }

                int i = ((h - 1 - y) * w + x) * 4;
                px[i] = B(r); px[i + 1] = B(g); px[i + 2] = B(b); px[i + 3] = B(a * 255f);
            }

            // Brilho lilás: a luz espalhada em degraus pontilhados (alfa), para a camada que pulsa
            var glow = new byte[w * h * 4];
            const int radius = 9;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float best = 0f;
                for (int dy = -radius; dy <= radius; dy++)
                for (int dx = -radius; dx <= radius; dx++)
                {
                    int sx = x + dx, sy = y + dy;
                    if (sx < 0 || sy < 0 || sx >= w || sy >= h || lit[sx, sy] <= 0f)
                        continue;
                    float d = (float)Math.Sqrt(dx * dx + dy * dy) / radius;
                    if (d < 1f)
                        best = Math.Max(best, (1f - d) * (1f - d) * lit[sx, sy]);
                }
                float a = Quant(best, 4, x, y);
                int i = ((h - 1 - y) * w + x) * 4;
                glow[i] = k_Lilac[0]; glow[i + 1] = k_Lilac[1]; glow[i + 2] = k_Lilac[2];
                glow[i + 3] = B(a * 255f);
            }

            res.Pixels = px;
            res.Glow = glow;
            return res;
        }

        // ---------- letras ----------

        static bool[,] Glyph(char c)
        {
            switch (c)
            {
                case 'C':
                {
                    var g = New(10);
                    Rect(g, 0, 0, 9, 1); Rect(g, 0, 0, 2, 12); Rect(g, 0, 11, 9, 12);
                    Chamfer(g, 3, true, false, true, false);
                    return g;
                }
                case 'O':
                {
                    var g = New(11);
                    Rect(g, 0, 0, 10, 1); Rect(g, 0, 11, 10, 12); Rect(g, 0, 0, 2, 12); Rect(g, 8, 0, 10, 12);
                    Chamfer(g, 3, true, true, true, true);
                    return g;
                }
                case 'N':
                {
                    var g = New(11);
                    Rect(g, 0, 0, 2, 12); Rect(g, 8, 0, 10, 12); Line(g, 1.5f, 0.5f, 9f, 12f, 1.25f);
                    Chamfer(g, 2, true, false, false, false);
                    return g;
                }
                case 'T':
                {
                    var g = New(11);
                    Rect(g, 0, 0, 10, 1); Rect(g, 4, 0, 6, 12);
                    return g;
                }
                case 'R':
                {
                    var g = New(11);
                    Rect(g, 0, 0, 2, 12); Rect(g, 0, 0, 9, 1); Rect(g, 8, 0, 10, 6); Rect(g, 0, 6, 9, 7);
                    Line(g, 5.5f, 7f, 9.5f, 12f, 1.25f);
                    Chamfer(g, 3, false, true, false, false);
                    return g;
                }
                case 'A':
                {
                    var g = New(11);
                    Rect(g, 0, 0, 2, 12); Rect(g, 8, 0, 10, 12); Rect(g, 0, 0, 10, 1); Rect(g, 0, 6, 10, 7);
                    Chamfer(g, 4, true, true, false, false);
                    return g;
                }
                case 'E':
                {
                    var g = New(10);
                    Rect(g, 0, 0, 2, 12); Rect(g, 0, 0, 9, 1); Rect(g, 0, 5, 7, 6); Rect(g, 0, 11, 9, 12);
                    Chamfer(g, 2, true, false, true, false);
                    return g;
                }
                case 'M':
                {
                    var g = New(13);
                    Rect(g, 0, 0, 2, 12); Rect(g, 10, 0, 12, 12);
                    Line(g, 1.5f, 0.5f, 6.5f, 7.5f, 1.25f); Line(g, 11.5f, 0.5f, 6.5f, 7.5f, 1.25f);
                    return g;
                }
                case 'P':
                {
                    var g = New(11);
                    Rect(g, 0, 0, 2, 12); Rect(g, 0, 0, 9, 1); Rect(g, 8, 0, 10, 7); Rect(g, 0, 6, 9, 7);
                    Chamfer(g, 3, false, true, false, false);
                    CutCorner(g, 10, 7, 2, false, true);
                    return g;
                }
                default:
                    return New(c == ' ' ? 5 : 8);
            }
        }

        static int Lean(int y) => (int)Math.Floor((k_Margin + k_Rows * Scale - y) * k_Slant);

        static bool[,] New(int width) => new bool[width, k_Rows];

        static void Rect(bool[,] g, int x0, int y0, int x1, int y1)
        {
            for (int x = x0; x <= x1; x++)
            for (int y = y0; y <= y1; y++)
                g[x, y] = true;
        }

        static void Line(bool[,] g, float x0, float y0, float x1, float y1, float half)
        {
            for (int x = 0; x < g.GetLength(0); x++)
            for (int y = 0; y < k_Rows; y++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                float dx = x1 - x0, dy = y1 - y0;
                float t = Math.Max(0f, Math.Min(1f, ((px - x0) * dx + (py - y0) * dy) / (dx * dx + dy * dy)));
                float ex = px - (x0 + dx * t), ey = py - (y0 + dy * t);
                // a distância medida na horizontal, para o traço diagonal ficar da grossura das hastes
                if (Math.Abs(ex) <= half * 1.25f && Math.Abs(ey) <= half * 1.6f && ex * ex + ey * ey <= half * half * 2.2f)
                    g[x, y] = true;
            }
        }

        // Corta a 45° as quinas da caixa da letra (em cima à esquerda, em cima à direita, embaixo à esquerda, embaixo
        // à direita)
        static void Chamfer(bool[,] g, int n, bool tl, bool tr, bool bl, bool br)
        {
            int w = g.GetLength(0);
            if (tl) CutCorner(g, 0, 0, n, true, false);
            if (tr) CutCorner(g, w - 1, 0, n, false, false);
            if (bl) CutCorner(g, 0, k_Rows - 1, n, true, true);
            if (br) CutCorner(g, w - 1, k_Rows - 1, n, false, true);
        }

        static void CutCorner(bool[,] g, int cx, int cy, int n, bool left, bool bottom)
        {
            for (int i = 0; i < n; i++)
            for (int j = 0; j < n - i; j++)
            {
                int x = left ? cx + i : cx - i, y = bottom ? cy - j : cy + j;
                if (x >= 0 && y >= 0 && x < g.GetLength(0) && y < k_Rows)
                    g[x, y] = false;
            }
        }

        // ---------- auxiliares ----------

        static bool Solid(byte[,] m, int x, int y) =>
            x >= 0 && y >= 0 && x < m.GetLength(0) && y < m.GetLength(1) && m[x, y] != Empty;

        static bool IsMetal(byte[,] m, int x, int y) =>
            x >= 0 && y >= 0 && x < m.GetLength(0) && y < m.GetLength(1) && m[x, y] == Metal;

        static bool Near(byte[,] m, int x, int y, int r)
        {
            for (int dy = -r; dy <= r; dy++)
            for (int dx = -r; dx <= r; dx++)
                if (Solid(m, x + dx, y + dy))
                    return true;
            return false;
        }

        static int CountNeighbors(byte[,] m, int x, int y, byte kind)
        {
            int n = 0;
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int sx = x + dx, sy = y + dy;
                if ((dx != 0 || dy != 0) && sx >= 0 && sy >= 0 && sx < m.GetLength(0) && sy < m.GetLength(1) &&
                    m[sx, sy] == kind)
                    n++;
            }
            return n;
        }

        // 0 a 1: perto de luz (núcleo ou fresta) a até r pixels
        static float LightNear(byte[,] m, int x, int y, int r)
        {
            float best = 0f;
            for (int dy = -r; dy <= r; dy++)
            for (int dx = -r; dx <= r; dx++)
            {
                int sx = x + dx, sy = y + dy;
                if (sx < 0 || sy < 0 || sx >= m.GetLength(0) || sy >= m.GetLength(1))
                    continue;
                if (m[sx, sy] == Core || m[sx, sy] == Crack)
                    best = Math.Max(best, 1f - (float)Math.Sqrt(dx * dx + dy * dy) / (r + 1));
            }
            return best;
        }

        static readonly float[] k_Bayer = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

        static float Quant(float value, int levels, int x, int y)
        {
            float bayer = (k_Bayer[(y & 3) * 4 + (x & 3)] + 0.5f) / 16f;
            float q = (float)Math.Floor(value * levels + bayer - 0.5f) / levels;
            return q < 0f ? 0f : q > 1f ? 1f : q;
        }

        static float Lerp(float a, float b, float t) => a + (b - a) * t;
        static byte B(float v) => (byte)(v < 0f ? 0 : v > 255f ? 255 : v);
    }
}
