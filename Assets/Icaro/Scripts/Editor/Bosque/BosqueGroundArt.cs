using UnityEngine;
using Paint = Icaro.EditorTools.GridTextureKit.Paint;

namespace Icaro.EditorTools
{
    // Texturas do chão orgânico do Bosque (pedido do usuário em 2026-11-15: chão variado como o dos Picos e do
    // Arquipélago, sem quadriculado): capim alto, almofadas de musgo, folhas caídas, pedra aflorando, terra batida da
    // trilha, terra revirada, terra queimada e o barranco em camadas. Pixel art a 16 px/m, 64 x 64 (4 m), repetindo sem
    // costura; a linha 0 da imagem é a de baixo (luz do alto à esquerda). O shader Icaro/ForestGround mistura todas pelo
    // mundo. Só usa a Paint e Color/Mathf, para a prévia fora do Unity (icaro-tools/preview-bosque) compilar o mesmo
    // arquivo.
    public static class BosqueGroundArt
    {
        public const int Size = 64;

        static readonly Color k_Moss = new Color(0.12f, 0.3f, 0.33f);
        static readonly Color k_MossDark = new Color(0.08f, 0.2f, 0.25f);
        static readonly Color k_MossLight = new Color(0.2f, 0.42f, 0.42f);
        static readonly Color k_Soil = new Color(0.3f, 0.23f, 0.34f);
        static readonly Color k_SoilDark = new Color(0.2f, 0.15f, 0.25f);
        static readonly Color k_SoilLight = new Color(0.4f, 0.31f, 0.42f);
        static readonly Color k_Slate = new Color(0.34f, 0.32f, 0.46f);
        static readonly Color k_SlateDark = new Color(0.2f, 0.19f, 0.29f);
        static readonly Color k_SlateLight = new Color(0.46f, 0.45f, 0.6f);
        static readonly Color k_Violet = new Color(0.45f, 0.3f, 0.62f);
        static readonly Color k_Root = new Color(0.5f, 0.4f, 0.38f);

        // ---------- ruído que repete na imagem ----------

        internal static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }

        static float Value(float x, float y, int cells, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            int ax = ((x0 % cells) + cells) % cells, bx = (ax + 1) % cells;
            int ay = ((y0 % cells) + cells) % cells, by = (ay + 1) % cells;
            float a = Mathf.Lerp(Hash(ax, ay, seed), Hash(bx, ay, seed), fx);
            float b = Mathf.Lerp(Hash(ax, by, seed), Hash(bx, by, seed), fx);
            return Mathf.Lerp(a, b, fy);
        }

        // Soma de oitavas (0 a 1); 'cells' divisões da oitava mais grossa na imagem
        internal static float Fbm(int x, int y, int cells, int seed)
        {
            float sum = 0f, weight = 0f, amp = 1f;
            for (int o = 0; o < 3; o++)
            {
                int c = cells << o;
                sum += Value((x + 0.5f) * c / Size, (y + 0.5f) * c / Size, c, seed + o * 17) * amp;
                weight += amp;
                amp *= 0.5f;
            }

            return sum / weight;
        }

        // Células de Voronoi que repetem: em cada pixel, a célula mais perto, a distância até ela e até a segunda, e o
        // desvio até o centro dela (para a luz)
        struct Cell
        {
            public int Id, SecondId;
            public float Near, Second, OffsetX, OffsetY;
        }

        static Cell[] Voronoi(int grid, int seed)
        {
            var cells = new Cell[Size * Size];
            float step = Size / (float)grid;
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int gx = Mathf.FloorToInt(x / step), gy = Mathf.FloorToInt(y / step);
                var best = new Cell { Near = 1e9f, Second = 1e9f };
                for (int j = -1; j <= 1; j++)
                for (int i = -1; i <= 1; i++)
                {
                    int cx = gx + i, cy = gy + j;
                    int wx = ((cx % grid) + grid) % grid, wy = ((cy % grid) + grid) % grid;
                    float px = (cx + 0.15f + 0.7f * Hash(wx, wy, seed)) * step;
                    float py = (cy + 0.15f + 0.7f * Hash(wx, wy, seed + 1)) * step;
                    float dx = x + 0.5f - px, dy = y + 0.5f - py;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < best.Near)
                    {
                        best.Second = best.Near;
                        best.SecondId = best.Id;
                        best.Near = d;
                        best.Id = wy * grid + wx;
                        best.OffsetX = dx;
                        best.OffsetY = dy;
                    }
                    else if (d < best.Second)
                    {
                        best.Second = d;
                        best.SecondId = wy * grid + wx;
                    }
                }

                cells[y * Size + x] = best;
            }

            return cells;
        }

        static Color Shade(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, 1f);

        static Color Mix(Color a, Color b, float t) => Color.Lerp(a, b, t);

        // Pinta só se cair dentro (a Paint repete na horizontal; aqui também na vertical)
        static void Put(Paint p, int x, int y, Color c) => p.Set(((x % Size) + Size) % Size, ((y % Size) + Size) % Size, c);

        // ---------- capim e musgo ----------

        // Capim alto visto de cima: tufos de lâminas curtas, claras do lado da luz, sobre o musgo escuro
        internal static Paint PaintTallGrass(int seed)
        {
            Paint p = GridTextureKit.Tile(Size, Size, seed, k_MossDark);
            var lush = new Color(0.17f, 0.4f, 0.34f);
            var tip = new Color(0.3f, 0.52f, 0.4f);
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float n = Fbm(x, y, 8, seed);
                Color c = n < 0.42f ? k_MossDark : n < 0.6f ? k_Moss : lush;
                Put(p, x, y, Shade(c, 0.96f + 0.08f * Hash(x, y, seed + 3)));
            }

            // Tufos: três a cinco lâminas saindo de um ponto, cada uma um traço de 2 a 4 px com a ponta clara
            for (int i = 0; i < 150; i++)
            {
                int cx = Mathf.FloorToInt(Hash(i, 1, seed + 5) * Size), cy = Mathf.FloorToInt(Hash(i, 2, seed + 5) * Size);
                int blades = 3 + Mathf.FloorToInt(Hash(i, 3, seed + 5) * 3f);
                for (int b = 0; b < blades; b++)
                {
                    int dir = Mathf.FloorToInt(Hash(i, 10 + b, seed + 5) * 5f) - 2;      // inclinação
                    int length = 2 + Mathf.FloorToInt(Hash(i, 20 + b, seed + 5) * 3f);
                    int bx = cx + Mathf.FloorToInt(Hash(i, 30 + b, seed + 5) * 3f) - 1;
                    for (int s = 0; s < length; s++)
                    {
                        int x = bx + (dir * s) / 3, y = cy + s;
                        Put(p, x, y, s == length - 1 ? tip : s == 0 ? k_MossDark : lush);
                    }
                }

                // Sombra do tufo embaixo à direita
                Put(p, cx + 1, cy - 1, Shade(k_MossDark, 0.78f));
            }

            return p;
        }

        // Almofadas de musgo: montinhos macios de tamanhos variados, claros no alto à esquerda e com sombra só do lado
        // de baixo à direita (sem contorno em volta: com ele pareciam pedras de calçamento)
        internal static Paint PaintMoss(int seed)
        {
            Paint p = GridTextureKit.Tile(Size, Size, seed, k_MossDark);
            Cell[] cells = Voronoi(6, seed);
            var mid = new Color(0.14f, 0.36f, 0.33f);
            var light = new Color(0.21f, 0.47f, 0.4f);
            var bright = new Color(0.31f, 0.58f, 0.46f);
            var deep = new Color(0.07f, 0.2f, 0.22f);
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                Cell cell = cells[y * Size + x];
                float edge = cell.Second - cell.Near;
                // Luz pelo lugar dentro do montinho, com a beira torta pelo ruído
                float lit = (-cell.OffsetX + cell.OffsetY) / 7f + (Fbm(x, y, 16, seed + 2) - 0.5f) * 0.9f;
                float tone = Hash(cell.Id, 7, seed);
                Color c;
                if (edge < 1.6f && lit < -0.15f)
                    c = deep;
                else if (lit > 0.75f)
                    c = tone > 0.6f ? bright : light;
                else if (lit > 0.2f)
                    c = light;
                else if (lit > -0.45f)
                    c = mid;
                else
                    c = Shade(mid, 0.78f);
                float grain = Hash(x, y, seed + 9);
                if (grain > 0.9f)
                    c = Shade(c, 1.16f);
                else if (grain < 0.12f)
                    c = Shade(c, 0.86f);
                Put(p, x, y, c);
            }

            // Florzinhas violeta raras
            for (int i = 0; i < 7; i++)
                Put(p, Mathf.FloorToInt(Hash(i, 4, seed + 11) * Size), Mathf.FloorToInt(Hash(i, 5, seed + 11) * Size),
                    k_Violet);
            return p;
        }

        // ---------- folhas, pedra e trilha ----------

        // Folhas caídas sobre a terra escura: folhinhas ovais violeta, âmbar apagado e verde-azuladas, e gravetos
        internal static Paint PaintLitter(int seed)
        {
            Paint p = GridTextureKit.Tile(Size, Size, seed, k_SoilDark);
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float n = Fbm(x, y, 8, seed);
                Color c = n < 0.45f ? Shade(k_SoilDark, 0.85f) : n < 0.62f ? k_SoilDark : Mix(k_SoilDark, k_Soil, 0.5f);
                Put(p, x, y, Shade(c, 0.95f + 0.1f * Hash(x, y, seed + 3)));
            }

            Color[] leaves =
            {
                new Color(0.34f, 0.23f, 0.46f), new Color(0.42f, 0.28f, 0.2f), new Color(0.14f, 0.27f, 0.3f),
                new Color(0.5f, 0.36f, 0.22f), new Color(0.26f, 0.18f, 0.36f), new Color(0.2f, 0.34f, 0.34f),
            };
            for (int i = 0; i < 120; i++)
            {
                int cx = Mathf.FloorToInt(Hash(i, 1, seed + 5) * Size), cy = Mathf.FloorToInt(Hash(i, 2, seed + 5) * Size);
                Color leaf = leaves[Mathf.FloorToInt(Hash(i, 3, seed + 5) * leaves.Length) % leaves.Length];
                int kind = Mathf.FloorToInt(Hash(i, 4, seed + 5) * 4f);
                // Folha de 3 x 2 ou 2 x 3 px, com a nervura clara e a sombra embaixo
                int w = kind < 2 ? 3 : 2, h = kind < 2 ? 2 : 3;
                for (int dy = 0; dy < h; dy++)
                for (int dx = 0; dx < w; dx++)
                {
                    bool corner = (dx == 0 || dx == w - 1) && (dy == 0 || dy == h - 1) && (dx + dy) % 2 == kind % 2;
                    if (corner)
                        continue;
                    Put(p, cx + dx, cy + dy, dy == h - 1 && dx == 0 ? Shade(leaf, 1.3f) : dy == 0 ? Shade(leaf, 0.75f) : leaf);
                }

                Put(p, cx + 1, cy - 1, Shade(k_SoilDark, 0.6f));
            }

            // Gravetos: traços finos de 4 a 8 px
            for (int i = 0; i < 12; i++)
            {
                int x = Mathf.FloorToInt(Hash(i, 6, seed + 7) * Size), y = Mathf.FloorToInt(Hash(i, 7, seed + 7) * Size);
                int length = 4 + Mathf.FloorToInt(Hash(i, 8, seed + 7) * 5f);
                int sx = Hash(i, 9, seed + 7) < 0.5f ? 1 : -1;
                bool steep = Hash(i, 10, seed + 7) < 0.5f;
                for (int s = 0; s < length; s++)
                {
                    int px = x + (steep ? sx * (s / 2) : sx * s), py = y + (steep ? s : s / 2);
                    Put(p, px, py, s % 3 == 0 ? k_Root : Shade(k_Root, 0.62f));
                }
            }

            return p;
        }

        // Pedra aflorando: lajes grandes de ardósia com fendas finas, veios de camada e musgo nas fendas
        internal static Paint PaintOutcrop(int seed)
        {
            Paint p = GridTextureKit.Tile(Size, Size, seed, k_Slate);
            Cell[] cells = Voronoi(3, seed);
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                Cell cell = cells[y * Size + x];
                float edge = cell.Second - cell.Near;
                float tone = 0.93f + 0.14f * Hash(cell.Id, 3, seed);
                float lit = (-cell.OffsetX + cell.OffsetY) / 12f;
                // Veios da camada: linhas tortas, numa direção por laje
                float skew = Hash(cell.Id, 5, seed) - 0.5f;
                float vein = y + x * skew + (Fbm(x, y, 8, seed + 6) - 0.5f) * 9f;
                bool veinLine = Mathf.Abs(vein % 7f - 3.5f) < 0.5f && Hash(x / 5, y / 3, seed + 8) > 0.35f;
                Color c;
                if (edge < 0.8f)
                    c = Hash(x, y, seed + 2) < 0.35f ? k_MossDark : Shade(k_SlateDark, 0.62f);
                else if (edge < 2f && lit > 0.25f)
                    c = Shade(k_SlateLight, tone);
                else if (edge < 2f && lit < -0.25f)
                    c = Shade(k_SlateDark, tone);
                else if (veinLine)
                    c = Shade(k_Slate, tone * 0.84f);
                else
                    c = Shade(k_Slate, tone * (0.95f + 0.1f * Fbm(x, y, 12, seed + 4)));
                float grain = Hash(x, y, seed + 9);
                if (edge >= 2f && grain > 0.94f)
                    c = Shade(c, 1.13f);
                else if (edge >= 2f && grain < 0.06f)
                    c = Shade(c, 0.84f);
                Put(p, x, y, c);
            }

            // Líquen e tufinhos de musgo em cima da pedra
            for (int i = 0; i < 14; i++)
            {
                int x = Mathf.FloorToInt(Hash(i, 1, seed + 12) * Size), y = Mathf.FloorToInt(Hash(i, 2, seed + 12) * Size);
                Color c = Hash(i, 3, seed + 12) < 0.5f ? k_Moss : k_MossDark;
                Put(p, x, y, c);
                Put(p, x + 1, y, c);
                if (Hash(i, 4, seed + 12) < 0.5f)
                    Put(p, x, y + 1, k_MossLight);
            }

            return p;
        }

        // Terra batida da trilha: tons próximos em manchas pequenas, pedrinhas de ardósia com brilho e sombra
        internal static Paint PaintTrail(int seed)
        {
            Paint p = GridTextureKit.Tile(Size, Size, seed, k_Soil);
            Color dark = Mix(k_SoilDark, k_Soil, 0.55f), light = Mix(k_Soil, k_SoilLight, 0.45f);
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float n = Fbm(x, y, 11, seed);
                Color c = n < 0.41f ? dark : n < 0.6f ? k_Soil : light;
                float grain = Hash(x, y, seed + 3);
                Put(p, x, y, Shade(c, grain > 0.9f ? 1.12f : grain < 0.12f ? 0.86f : 1f));
            }

            for (int i = 0; i < 26; i++)
            {
                int x = Mathf.FloorToInt(Hash(i, 1, seed + 5) * Size), y = Mathf.FloorToInt(Hash(i, 2, seed + 5) * Size);
                bool big = Hash(i, 3, seed + 5) < 0.3f;
                Put(p, x, y, k_Slate);
                Put(p, x + 1, y, k_SlateDark);
                Put(p, x, y + 1, k_SlateLight);
                if (big)
                {
                    Put(p, x + 1, y + 1, k_Slate);
                    Put(p, x + 2, y, k_SlateDark);
                }

                Put(p, x + 1, y - 1, Shade(k_SoilDark, 0.7f));
            }

            return p;
        }

        // ---------- cratera ----------

        // Terra revirada: terra solta e granulada com torrões de tamanhos variados por cima (claros em cima, com a
        // sombra embaixo à direita), pedras e raízes arrancadas
        internal static Paint PaintTurned(int seed)
        {
            Paint p = GridTextureKit.Tile(Size, Size, seed, k_Soil);
            Cell[] cells = Voronoi(9, seed);
            var crevice = new Color(0.1f, 0.07f, 0.13f);
            var clay = new Color(0.44f, 0.33f, 0.4f);
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                Cell cell = cells[y * Size + x];
                float edge = cell.Second - cell.Near;
                float tone = Hash(cell.Id, 3, seed);
                bool clod = Hash(cell.Id, 4, seed) > 0.56f;
                bool nextClod = Hash(cell.SecondId, 4, seed) > 0.56f;
                float lit = (-cell.OffsetX + cell.OffsetY) / 5f;
                float grain = Hash(x, y, seed + 9);
                Color c;
                if (clod)
                {
                    Color body = tone > 0.75f ? clay : tone < 0.3f ? Mix(k_SoilDark, k_Soil, 0.5f) : k_Soil;
                    if (edge < 0.9f)
                        c = lit < 0.1f ? crevice : Shade(body, 0.7f);
                    else if (lit > 0.45f)
                        c = Mix(body, k_SoilLight, 0.75f);
                    else if (lit < -0.5f)
                        c = Shade(body, 0.7f);
                    else
                        c = body;
                    if (edge >= 0.9f && grain > 0.93f)
                        c = Shade(c, 1.15f);
                }
                else
                {
                    // Terra solta: granulada, escura ao pé dos torrões vizinhos
                    float n = Fbm(x, y, 12, seed + 1);
                    c = n < 0.42f ? k_SoilDark : n < 0.63f ? Mix(k_SoilDark, k_Soil, 0.6f) : k_Soil;
                    if (nextClod && edge < 1.3f)
                        c = crevice;
                    else if (grain > 0.9f)
                        c = Mix(c, k_SoilLight, 0.7f);
                    else if (grain < 0.16f)
                        c = Shade(c, 0.72f);
                }

                Put(p, x, y, c);
            }

            // Pedras arrancadas
            for (int i = 0; i < 9; i++)
            {
                int x = Mathf.FloorToInt(Hash(i, 1, seed + 5) * Size), y = Mathf.FloorToInt(Hash(i, 2, seed + 5) * Size);
                Put(p, x, y, k_Slate);
                Put(p, x + 1, y, k_Slate);
                Put(p, x, y + 1, k_SlateLight);
                Put(p, x + 1, y + 1, k_SlateLight);
                Put(p, x + 2, y, k_SlateDark);
                Put(p, x + 1, y - 1, crevice);
                Put(p, x + 2, y - 1, crevice);
            }

            // Raízes arrancadas: traços claros tortos
            for (int i = 0; i < 8; i++)
            {
                int x = Mathf.FloorToInt(Hash(i, 6, seed + 7) * Size), y = Mathf.FloorToInt(Hash(i, 7, seed + 7) * Size);
                int length = 5 + Mathf.FloorToInt(Hash(i, 8, seed + 7) * 6f);
                int sx = Hash(i, 9, seed + 7) < 0.5f ? 1 : -1;
                for (int k = 0; k < length; k++)
                {
                    int wobble = Hash(i, 20 + k, seed + 7) < 0.3f ? 1 : 0;
                    Put(p, x + sx * k, y + k / 2 + wobble, k % 4 == 3 ? Shade(k_Root, 0.6f) : k_Root);
                }
            }

            // Tufos de capim arrancados
            for (int i = 0; i < 6; i++)
            {
                int x = Mathf.FloorToInt(Hash(i, 11, seed + 13) * Size), y = Mathf.FloorToInt(Hash(i, 12, seed + 13) * Size);
                Put(p, x, y, k_Moss);
                Put(p, x + 1, y, k_MossDark);
                Put(p, x, y + 1, k_MossLight);
            }

            return p;
        }

        // Terra queimada: carvão quase preto com cinza, placas de terra vitrificada (lisas, com um risco de brilho e
        // rachaduras) e brasas raras
        internal static Paint PaintBurnt(int seed)
        {
            var char0 = new Color(0.065f, 0.055f, 0.075f);
            var char1 = new Color(0.1f, 0.085f, 0.11f);
            var ash = new Color(0.3f, 0.29f, 0.32f);
            var ashLight = new Color(0.44f, 0.43f, 0.46f);
            var glass = new Color(0.09f, 0.085f, 0.15f);
            var glint = new Color(0.36f, 0.34f, 0.52f);
            var ember = new Color(0.78f, 0.3f, 0.07f);
            Paint p = GridTextureKit.Tile(Size, Size, seed, char0);
            Cell[] cells = Voronoi(6, seed);
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                Cell cell = cells[y * Size + x];
                float edge = cell.Second - cell.Near;
                bool glazed = Hash(cell.Id, 3, seed) > 0.7f;
                float n = Fbm(x, y, 8, seed + 1);
                Color c;
                if (glazed)
                {
                    // Placa vitrificada: lisa, rachadura na beira e um risco de brilho na diagonal
                    float streak = (cell.OffsetX + cell.OffsetY) * 0.5f;
                    c = edge < 1f ? Shade(char0, 0.7f)
                        : Mathf.Abs(streak + 2.5f) < 0.6f && edge > 2.5f ? glint
                        : (-cell.OffsetX + cell.OffsetY) > 3.5f && edge > 1.6f ? Mix(glass, glint, 0.35f)
                        : glass;
                }
                else
                {
                    c = n < 0.45f ? char0 : char1;
                    float grain = Hash(x, y, seed + 9);
                    if (grain > 0.955f)
                        c = ashLight;
                    else if (grain > 0.86f)
                        c = ash;
                    else if (grain < 0.08f)
                        c = Shade(char0, 0.6f);
                }

                Put(p, x, y, c);
            }

            for (int i = 0; i < 9; i++)
            {
                int x = Mathf.FloorToInt(Hash(i, 1, seed + 5) * Size), y = Mathf.FloorToInt(Hash(i, 2, seed + 5) * Size);
                Put(p, x, y, ember);
                if (Hash(i, 3, seed + 5) < 0.5f)
                    Put(p, x + 1, y, Shade(ember, 0.55f));
            }

            return p;
        }

        // Barranco de terra visto de lado, 4 m de fundo (a linha de cima é o chão): húmus escuro com raízes penduradas,
        // terra violeta com pedras, uma faixa de argila mais clara, uma camada pedregosa e a terra compacta do fundo.
        // As divisas das camadas ondulam e repetem na horizontal.
        internal static Paint PaintStrata(int seed)
        {
            var humus = new Color(0.1f, 0.14f, 0.15f);
            var clay = new Color(0.43f, 0.33f, 0.4f);
            var clayLight = new Color(0.52f, 0.41f, 0.46f);
            var compact = new Color(0.16f, 0.12f, 0.2f);
            Paint p = GridTextureKit.Tile(Size, Size, seed, k_Soil);
            for (int x = 0; x < Size; x++)
            {
                float a = x * Mathf.PI * 2f / Size;
                // Limites das camadas em pixels a partir do alto
                float l0 = 5.5f + 1.2f * Mathf.Sin(a * 2f + 0.4f) + 0.8f * Mathf.Sin(a * 5f + 1.3f);
                float l1 = 24f + 2.2f * Mathf.Sin(a + 2.1f) + 1.2f * Mathf.Sin(a * 3f + 0.2f);
                float l2 = 34f + 1.6f * Mathf.Sin(a * 2f + 4f) + 1f * Mathf.Sin(a * 4f + 2.6f);
                float l3 = 53f + 2f * Mathf.Sin(a + 5f) + 1f * Mathf.Sin(a * 3f + 3.3f);
                for (int row = 0; row < Size; row++)
                {
                    int y = Size - 1 - row;
                    float grain = Hash(x, y, seed + 3);
                    float n = Fbm(x, y, 8, seed + 1);
                    Color c;
                    if (row < l0)
                        c = grain > 0.85f ? k_MossDark : n < 0.5f ? humus : Shade(humus, 1.25f);
                    else if (row < l1)
                        c = n < 0.42f ? k_SoilDark : n < 0.7f ? k_Soil : k_SoilLight;
                    else if (row < l2)
                        c = n < 0.5f ? clay : clayLight;
                    else if (row < l3)
                        c = n < 0.5f ? k_SoilDark : k_Soil;
                    else
                        c = n < 0.55f ? compact : Shade(compact, 1.3f);
                    // Linha de sombra logo abaixo de cada divisa
                    if (Mathf.Abs(row - l0) < 0.6f || Mathf.Abs(row - l1) < 0.6f || Mathf.Abs(row - l2) < 0.6f ||
                        Mathf.Abs(row - l3) < 0.6f)
                        c = Shade(c, 0.62f);
                    else if (grain > 0.93f)
                        c = Shade(c, 1.15f);
                    else if (grain < 0.09f)
                        c = Shade(c, 0.82f);
                    Put(p, x, y, c);
                }
            }

            // Pedras: poucas na terra violeta, muitas na camada pedregosa
            for (int i = 0; i < 34; i++)
            {
                bool stony = i >= 8;
                int x = Mathf.FloorToInt(Hash(i, 1, seed + 5) * Size);
                int row = stony ? 37 + Mathf.FloorToInt(Hash(i, 2, seed + 5) * 14f) : 9 + Mathf.FloorToInt(Hash(i, 2, seed + 5) * 13f);
                int y = Size - 1 - row;
                int w = 2 + Mathf.FloorToInt(Hash(i, 3, seed + 5) * (stony ? 3f : 2f));
                for (int dx = 0; dx < w; dx++)
                {
                    Put(p, x + dx, y, dx == w - 1 ? k_SlateDark : k_Slate);
                    Put(p, x + dx, y + 1, dx == 0 ? k_SlateLight : k_Slate);
                    Put(p, x + dx, y - 1, Shade(k_SoilDark, 0.6f));
                }
            }

            // Raízes penduradas do húmus
            for (int i = 0; i < 9; i++)
            {
                int x = Mathf.FloorToInt(Hash(i, 6, seed + 7) * Size);
                int length = 5 + Mathf.FloorToInt(Hash(i, 7, seed + 7) * 12f);
                int px = x;
                for (int s = 0; s < length; s++)
                {
                    if (Hash(i, 20 + s, seed + 7) < 0.3f)
                        px += Hash(i, 40 + s, seed + 7) < 0.5f ? 1 : -1;
                    Put(p, px, Size - 4 - s, s > length - 3 ? Shade(k_Root, 0.65f) : k_Root);
                }
            }

            return p;
        }
    }
}
