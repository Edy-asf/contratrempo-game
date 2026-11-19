using System;
using System.Collections.Generic;

namespace Icaro
{
    // Letras do título CONTRATEMPO (pedido do usuário em 2026-11-18): monolinha branca de traço fino, geométrica e bem
    // espaçada, desenhada pixel a pixel na resolução da tela (sem ampliar), sem animação. O último O é o eclipse do
    // fundo (TitleSkyBackdrop): o anel da letra é a borda do sol, e o disco preto e a coroa vêm do céu. Sem UnityEngine,
    // para a prévia fora do Unity compilar o mesmo arquivo. Coordenadas em pixels de tela com y para baixo.
    public static class TitleWordmarkArt
    {
        public const string Title = "CONTRATEMPO";
        public const string Prompt = "PRESSIONE QUALQUER TECLA";

        // Medidas a 1080p (escalam com a altura da tela)
        const float k_TitleHeight = 104f;
        const float k_TitleTrack = 0.46f;
        const float k_TitleTop = 0.40f;     // fração da altura
        const float k_TitleTopMenu = 0.26f; // com as opções abertas embaixo (lift 1)
        const float k_TitleHalf = 1.0f;     // meia espessura do traço (2 px a 1080p)
        const float k_PromptHeight = 13f;
        const float k_PromptTrack = 0.62f;
        const float k_PromptTop = 0.86f;
        const float k_PromptHalf = 0.62f;
        // Opções do menu principal (lista sob o título, pedido do usuário em 2026-11-19)
        const float k_ItemHeight = 20f;
        const float k_ItemTrack = 0.62f;
        const float k_ItemHalf = 0.8f;
        const float k_ItemTop = 0.50f;      // fração da altura do topo da primeira opção
        const float k_ItemStep = 50f;       // de uma opção à próxima, a 1080p
        const float k_MarkLength = 1.3f;    // traço da opção em foco, em alturas da letra
        const float k_MarkGap = 0.9f;
        // Folga acima (acentos) e abaixo (cedilha) das letras, em alturas
        const float k_Above = 0.32f, k_Below = 0.28f;

        public struct Layout
        {
            public int TitleX, TitleY;        // canto de cima à esquerda das letras
            public float TitleHeight, TitleWidth;
            public float EclipseX, EclipseY;  // centro do último O
            public float RingRadius;
        }

        public sealed class Image
        {
            public int Width, Height;
            public byte[] Alpha;              // linha 0 = topo
            public int Left, Top;             // onde o canto de cima à esquerda da imagem fica na tela
        }

        struct Prim
        {
            public bool Arc;
            public float A, B, C, D, E;       // linha: x0 y0 x1 y1; arco: cx cy r a0 a1 (graus, y para baixo)
            public static Prim L(float x0, float y0, float x1, float y1) => new Prim { A = x0, B = y0, C = x1, D = y1 };
            public static Prim Ar(float cx, float cy, float r, float a0, float a1) =>
                new Prim { Arc = true, A = cx, B = cy, C = r, D = a0, E = a1 };
        }

        static float Scale(int screenHeight) => Math.Max(0.25f, screenHeight / 1080f);

        public static Layout Measure(int screenWidth, int screenHeight, float lift = 0f)
        {
            float s = Scale(screenHeight);
            float h = (float)Math.Round(k_TitleHeight * s);
            float width = TextWidth(Title, h, k_TitleTrack, out float lastX);
            var layout = new Layout
            {
                TitleHeight = h,
                TitleWidth = width,
                TitleX = (int)Math.Round((screenWidth - width) / 2f),
                TitleY = (int)Math.Round(screenHeight * (k_TitleTop + (k_TitleTopMenu - k_TitleTop) * Clamp01(lift))),
            };
            layout.EclipseX = layout.TitleX + lastX + 0.5f * h;
            layout.EclipseY = layout.TitleY + 0.5f * h;
            layout.RingRadius = 0.5f * h;
            return layout;
        }

        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;

        public static Image PaintTitle(int screenWidth, int screenHeight, float lift = 0f)
        {
            Layout layout = Measure(screenWidth, screenHeight, lift);
            float half = Math.Max(0.6f, k_TitleHalf * Scale(screenHeight));
            return Paint(Title, layout.TitleX, layout.TitleY, layout.TitleHeight, k_TitleTrack, half);
        }

        public static Image PaintPrompt(int screenWidth, int screenHeight)
        {
            float s = Scale(screenHeight);
            float h = (float)Math.Round(k_PromptHeight * s);
            float width = TextWidth(Prompt, h, k_PromptTrack, out _);
            int x = (int)Math.Round((screenWidth - width) / 2f);
            int y = (int)Math.Round(screenHeight * k_PromptTop);
            return Paint(Prompt, x, y, h, k_PromptTrack, Math.Max(0.5f, k_PromptHalf * s));
        }

        // Uma opção do menu, centrada na tela, na linha 'index'; 'marked' põe o traço dos dois lados (o foco)
        public static Image PaintItem(string text, int index, int screenWidth, int screenHeight, bool marked)
        {
            float s = Scale(screenHeight);
            float h = (float)Math.Round(k_ItemHeight * s);
            float width = TextWidth(text, h, k_ItemTrack, out _);
            int x = (int)Math.Round((screenWidth - width) / 2f);
            int y = (int)Math.Round(screenHeight * k_ItemTop + index * k_ItemStep * s);
            float half = Math.Max(0.55f, k_ItemHalf * s);
            if (!marked)
                return Paint(text, x, y, h, k_ItemTrack, half);

            // Traços: a imagem cresce para os lados e o texto fica no meio dela
            int side = (int)Math.Ceiling((k_MarkLength + k_MarkGap) * h);
            Image image = Paint(text, x - side, y, h, k_ItemTrack, half, side);
            int pad = (int)Math.Ceiling(half) + 3;
            int midY = pad + (int)Math.Round(k_Above * h + 0.5f * h);
            int t = Math.Max(1, (int)Math.Round(half * 2f));
            int len = (int)Math.Round(k_MarkLength * h);
            int textLeft = pad + side, textRight = pad + side + (int)Math.Round(width);
            int gap = (int)Math.Round(k_MarkGap * h);
            for (int k = 0; k < t; k++)
            for (int i = 0; i < len; i++)
            {
                int row = (midY - t / 2 + k) * image.Width;
                image.Alpha[row + textLeft - gap - 1 - i] = 255;
                image.Alpha[row + textRight + gap + i] = 255;
            }
            return image;
        }

        static float TextWidth(string text, float h, float track, out float lastX)
        {
            float x = 0f;
            lastX = 0f;
            foreach (char c in text)
            {
                lastX = x;
                x += (Glyph(c, null) + track) * h;
            }
            return x - track * h;
        }

        static Image Paint(string text, int left, int top, float h, float track, float half, int extra = 0)
        {
            int pad = (int)Math.Ceiling(half) + 3;
            float width = TextWidth(text, h, track, out _);
            int above = (int)Math.Round(k_Above * h);
            var image = new Image
            {
                Width = (int)Math.Ceiling(width) + pad * 2 + 2 + extra * 2,
                Height = (int)Math.Ceiling(h * (1f + k_Below)) + above + pad * 2 + 2,
                Left = left - pad,
                Top = top - pad - above,
            };
            image.Alpha = new byte[image.Width * image.Height];
            var prims = new List<Prim>();
            float x = 0f;
            foreach (char c in text)
            {
                prims.Clear();
                float w = Glyph(c, prims);
                if (prims.Count > 0)
                {
                    float gx = pad + extra + x, gy = pad + above;
                    int x0 = Math.Max(0, (int)(gx - 0.2f * h) - pad);
                    int x1 = Math.Min(image.Width, (int)(gx + (Math.Max(w, 0.1f) + 0.2f) * h) + pad + 2);
                    for (int py = 0; py < image.Height; py++)
                    for (int px = x0; px < x1; px++)
                    {
                        float ux = (px + 0.5f - gx) / h, uy = (py + 0.5f - gy) / h;
                        if (Distance(ux, uy, prims) * h <= half)
                            image.Alpha[py * image.Width + px] = 255;
                    }
                }
                x += (w + track) * h;
            }
            return image;
        }

        static float Distance(float px, float py, List<Prim> prims)
        {
            float best = float.MaxValue;
            foreach (Prim p in prims)
            {
                float d;
                if (!p.Arc)
                {
                    float vx = p.C - p.A, vy = p.D - p.B;
                    float t = ((px - p.A) * vx + (py - p.B) * vy) / (vx * vx + vy * vy);
                    t = Math.Max(0f, Math.Min(1f, t));
                    d = Hypot(px - (p.A + t * vx), py - (p.B + t * vy));
                }
                else
                {
                    double ang = Math.Atan2(py - p.B, px - p.A) * 180.0 / Math.PI;
                    double rel = ((ang - p.D) % 360.0 + 360.0) % 360.0;
                    if (rel <= p.E - p.D + 1e-4)
                        d = Math.Abs(Hypot(px - p.A, py - p.B) - p.C);
                    else
                    {
                        double a0 = p.D * Math.PI / 180.0, a1 = p.E * Math.PI / 180.0;
                        float e0 = Hypot(px - (p.A + p.C * (float)Math.Cos(a0)), py - (p.B + p.C * (float)Math.Sin(a0)));
                        float e1 = Hypot(px - (p.A + p.C * (float)Math.Cos(a1)), py - (p.B + p.C * (float)Math.Sin(a1)));
                        d = Math.Min(e0, e1);
                    }
                }
                best = Math.Min(best, d);
            }
            return best;
        }

        static float Hypot(float x, float y) => (float)Math.Sqrt(x * x + y * y);

        // Largura da letra em alturas; 'prims' (se não for nulo) recebe os traços, em unidades da altura
        static float Glyph(char c, List<Prim> prims)
        {
            void Add(Prim p) => prims?.Add(p);

            // Letras com sinal: a base e o sinal centrado nela (acima das letras; a cedilha embaixo do C)
            char mark = '\0', bare = c;
            switch (c)
            {
                case 'Á': bare = 'A'; mark = 'a'; break;
                case 'Â': bare = 'A'; mark = 'c'; break;
                case 'Ã': bare = 'A'; mark = 't'; break;
                case 'À': bare = 'A'; mark = 'g'; break;
                case 'É': bare = 'E'; mark = 'a'; break;
                case 'Ê': bare = 'E'; mark = 'c'; break;
                case 'Í': bare = 'I'; mark = 'a'; break;
                case 'Ó': bare = 'O'; mark = 'a'; break;
                case 'Ô': bare = 'O'; mark = 'c'; break;
                case 'Õ': bare = 'O'; mark = 't'; break;
                case 'Ú': bare = 'U'; mark = 'a'; break;
                case 'Ç': bare = 'C'; mark = 'z'; break;
            }
            if (mark != '\0')
            {
                float bw = Glyph(bare, prims);
                float m = bare == 'C' ? 0.5f : bare == 'E' ? bw * 0.45f : bw / 2f;
                switch (mark)
                {
                    case 'a': Add(Prim.L(m - 0.07f, -0.08f, m + 0.09f, -0.24f)); break;      // agudo
                    case 'g': Add(Prim.L(m + 0.07f, -0.08f, m - 0.09f, -0.24f)); break;      // grave
                    case 'c': Add(Prim.L(m - 0.13f, -0.08f, m, -0.22f)); Add(Prim.L(m, -0.22f, m + 0.13f, -0.08f)); break;
                    case 't':                                                                  // til
                        Add(Prim.L(m - 0.16f, -0.10f, m - 0.06f, -0.20f)); Add(Prim.L(m - 0.06f, -0.20f, m + 0.06f, -0.10f));
                        Add(Prim.L(m + 0.06f, -0.10f, m + 0.16f, -0.20f));
                        break;
                    default:                                                                   // cedilha
                        Add(Prim.L(m, 1.0f, m, 1.09f)); Add(Prim.L(m, 1.09f, m + 0.08f, 1.15f));
                        Add(Prim.L(m + 0.08f, 1.15f, m - 0.07f, 1.24f));
                        break;
                }
                return bw;
            }

            switch (c)
            {
                case 'B':
                {
                    const float w = 0.60f, r1 = 0.235f, r2 = 0.265f;
                    Add(Prim.L(0, 0, 0, 1));
                    Add(Prim.L(0, 0, w - 0.04f - r1, 0)); Add(Prim.Ar(w - 0.04f - r1, r1, r1, -90f, 90f));
                    Add(Prim.L(w - 0.04f - r1, 2 * r1, 0, 2 * r1));
                    Add(Prim.L(0, 2 * r1, w - r2, 2 * r1)); Add(Prim.Ar(w - r2, 1 - r2, r2, -90f, 90f));
                    Add(Prim.L(w - r2, 1, 0, 1));
                    return w;
                }
                case 'D':
                {
                    const float w = 0.72f;
                    Add(Prim.L(0, 0, 0, 1)); Add(Prim.L(0, 0, w - 0.5f, 0)); Add(Prim.Ar(w - 0.5f, 0.5f, 0.5f, -90f, 90f));
                    Add(Prim.L(w - 0.5f, 1, 0, 1));
                    return w;
                }
                case 'F':
                {
                    const float w = 0.52f;
                    Add(Prim.L(0, 0, 0, 1)); Add(Prim.L(0, 0, w, 0)); Add(Prim.L(0, 0.5f, w * 0.84f, 0.5f));
                    return w;
                }
                case 'G':
                    Add(Prim.Ar(0.5f, 0.5f, 0.5f, 0f, 320f)); Add(Prim.L(0.52f, 0.5f, 1f, 0.5f));
                    return 1f;
                case 'H':
                {
                    const float w = 0.70f;
                    Add(Prim.L(0, 0, 0, 1)); Add(Prim.L(w, 0, w, 1)); Add(Prim.L(0, 0.5f, w, 0.5f));
                    return w;
                }
                case 'J':
                {
                    const float w = 0.50f, r = 0.25f;
                    Add(Prim.L(w, 0, w, 1 - r)); Add(Prim.Ar(r, 1 - r, r, 0f, 180f));
                    return w;
                }
                case 'V':
                {
                    const float w = 0.78f;
                    Add(Prim.L(0, 0, w / 2, 1)); Add(Prim.L(w / 2, 1, w, 0));
                    return w;
                }
                case 'C': Add(Prim.Ar(0.5f, 0.5f, 0.5f, 40f, 320f)); return 0.88f;
                case 'O': Add(Prim.Ar(0.5f, 0.5f, 0.5f, 0f, 360f)); return 1f;
                case 'Q':
                    Add(Prim.Ar(0.5f, 0.5f, 0.5f, 0f, 360f));
                    Add(Prim.L(0.64f, 0.70f, 0.98f, 1.04f));
                    return 1f;
                case 'N':
                {
                    const float w = 0.74f;
                    Add(Prim.L(0, 1, 0, 0)); Add(Prim.L(0, 0, w, 1)); Add(Prim.L(w, 1, w, 0));
                    return w;
                }
                case 'T':
                {
                    const float w = 0.70f;
                    Add(Prim.L(0, 0, w, 0)); Add(Prim.L(w / 2, 0, w / 2, 1));
                    return w;
                }
                case 'R':
                {
                    const float w = 0.64f, r = 0.25f;
                    Add(Prim.L(0, 0, 0, 1)); Add(Prim.L(0, 0, w - r, 0)); Add(Prim.Ar(w - r, r, r, -90f, 90f));
                    Add(Prim.L(w - r, 2 * r, 0, 2 * r)); Add(Prim.L(0.30f, 2 * r, w, 1));
                    return w;
                }
                case 'P':
                {
                    const float w = 0.62f, r = 0.26f;
                    Add(Prim.L(0, 0, 0, 1)); Add(Prim.L(0, 0, w - r, 0)); Add(Prim.Ar(w - r, r, r, -90f, 90f));
                    Add(Prim.L(w - r, 2 * r, 0, 2 * r));
                    return w;
                }
                case 'A':
                {
                    const float w = 0.84f, y = 0.66f;
                    float x = (1 - y) * w / 2;
                    Add(Prim.L(0, 1, w / 2, 0)); Add(Prim.L(w / 2, 0, w, 1)); Add(Prim.L(x, y, w - x, y));
                    return w;
                }
                case 'E':
                {
                    const float w = 0.56f;
                    Add(Prim.L(0, 0, 0, 1)); Add(Prim.L(0, 0, w, 0)); Add(Prim.L(0, 0.5f, w * 0.84f, 0.5f));
                    Add(Prim.L(0, 1, w, 1));
                    return w;
                }
                case 'M':
                {
                    const float w = 0.92f;
                    Add(Prim.L(0, 1, 0, 0)); Add(Prim.L(0, 0, w / 2, 1)); Add(Prim.L(w / 2, 1, w, 0));
                    Add(Prim.L(w, 0, w, 1));
                    return w;
                }
                case 'S':
                {
                    const float r = 0.25f;
                    Add(Prim.Ar(0.28f, r, r, 100f, 330f)); Add(Prim.Ar(0.28f, 1 - r, r, -80f, 150f));
                    return 0.56f;
                }
                case 'I': Add(Prim.L(0, 0, 0, 1)); return 0f;
                case 'U':
                {
                    const float w = 0.70f, r = 0.35f;
                    Add(Prim.L(0, 0, 0, 1 - r)); Add(Prim.Ar(r, 1 - r, r, 0f, 180f)); Add(Prim.L(w, 1 - r, w, 0));
                    return w;
                }
                case 'L':
                {
                    const float w = 0.52f;
                    Add(Prim.L(0, 0, 0, 1)); Add(Prim.L(0, 1, w, 1));
                    return w;
                }
                default: return 0.4f;
            }
        }
    }
}
