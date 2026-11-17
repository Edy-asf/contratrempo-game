using System.Collections.Generic;
using UnityEngine;
using Paint = Icaro.EditorTools.GridTextureKit.Paint;

namespace Icaro.EditorTools
{
    // Moitas ("mato") do Bosque (etapa 3 da área inicial, 2026-11-16): touceiras de folhas largas e capim em pixel art,
    // de três tamanhos, densas na beira da mata (as primeiras fileiras fora do chão andável) e raras no meio das
    // clareiras e salas. Sprites do lote com vento (balançam e param com o tempo congelado). Sem colisão.
    public static partial class BosqueBuilder
    {
        static readonly Color k_LeafDark = new Color(0.05f, 0.14f, 0.16f);
        static readonly Color k_Leaf = new Color(0.11f, 0.28f, 0.29f);
        static readonly Color k_LeafLight = new Color(0.2f, 0.44f, 0.41f);
        static readonly Color k_LeafTip = new Color(0.36f, 0.6f, 0.5f);
        static readonly Color k_Berry = new Color(0.92f, 0.6f, 0.2f);

        // Touceira de 'w' x 'h' pixels: miolo de folhas em domo, folhas largas pontudas saindo da beira, lâminas de
        // capim passando por cima e umas bagas âmbar
        static Paint PaintBushClump(int w, int h, int seed)
        {
            Paint p = GridTextureKit.Transparent(w, h, seed);
            float cx = w * 0.5f, dome = h * 0.62f;
            int blobs = 4 + w / 6;
            for (int i = 0; i < blobs; i++)
            {
                float t = blobs == 1 ? 0.5f : (float)i / (blobs - 1);
                float x = Mathf.Lerp(w * 0.18f, w * 0.82f, t) + (p.Next - 0.5f) * w * 0.12f;
                float arch = 1f - Mathf.Pow((x - cx) / (w * 0.5f), 2f);
                float r = Mathf.Lerp(h * 0.18f, h * 0.3f, p.Next) * (0.7f + 0.3f * arch);
                float y = Mathf.Max(r * 0.7f, dome * arch * Mathf.Lerp(0.55f, 0.85f, p.Next));
                p.Blob(x, y, r, k_Leaf, k_LeafLight, k_LeafDark);
            }

            // Pé fechado (nada de buraco entre o domo e o chão)
            for (int x = Mathf.RoundToInt(w * 0.14f); x < Mathf.RoundToInt(w * 0.86f); x++)
            for (int y = 0; y < 2; y++)
                p.Set(x, y, p.Vary(k_LeafDark, 0.08f));

            // Folhas largas pontudas saindo da beira do domo
            int leaves = 3 + w / 7;
            for (int i = 0; i < leaves; i++)
            {
                float angle = Mathf.Lerp(20f, 160f, p.Next) * Mathf.Deg2Rad;
                var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.9f);
                var from = new Vector2(cx + dir.x * w * 0.3f, dome * 0.55f + dir.y * h * 0.3f);
                int length = p.Range(3, 3 + h / 5);
                for (int s = 0; s < length; s++)
                {
                    Vector2 q = from + dir * s;
                    float width = (1f - (float)s / length) * 1.4f;
                    for (int k = -1; k <= 1; k++)
                    {
                        if (Mathf.Abs(k) > width)
                            continue;
                        var side = new Vector2(-dir.y, dir.x) * k;
                        Color c = s == length - 1 ? k_LeafTip : k > 0 ? k_LeafLight : k_Leaf;
                        p.Set(Mathf.RoundToInt(q.x + side.x), Mathf.RoundToInt(q.y + side.y), p.Vary(c, 0.06f));
                    }
                }
            }

            // Lâminas de capim por cima
            int blades = 4 + w / 4;
            for (int i = 0; i < blades; i++)
            {
                int x0 = p.Range(Mathf.RoundToInt(w * 0.15f), Mathf.RoundToInt(w * 0.85f));
                int top = Mathf.Min(h - 1, Mathf.RoundToInt(dome * Mathf.Lerp(0.8f, 1.45f, p.Next)));
                float lean = (p.Next - 0.5f) * 0.6f + (x0 - cx) / w * 0.6f;
                for (int y = Mathf.RoundToInt(dome * 0.4f); y <= top; y++)
                {
                    int x = x0 + Mathf.RoundToInt(lean * (y - dome * 0.4f));
                    p.Set(x, y, y >= top - 1 ? k_LeafTip : y > top - 4 ? k_LeafLight : k_Leaf);
                }
            }

            // Bagas âmbar (sem brilho: só as árvores brilham)
            int berries = w / 12;
            for (int i = 0; i < berries * 3; i++)
            {
                int x = p.Range(2, w - 2), y = p.Range(2, Mathf.RoundToInt(dome));
                if (!p.Filled(x, y) || !p.Filled(x + 1, y))
                    continue;
                p.Set(x, y, k_Berry);
                if (p.Next < 0.5f)
                    p.Set(x + 1, y, k_Berry * 0.75f);
                if (--berries < 0)
                    break;
            }

            return p;
        }

        // Os três tamanhos de moita (1,25 x 0,9 m, 2 x 1,4 m e 3 x 2 m), duas variações cada
        static List<GridTextureKit.DecorItem> Bushes()
        {
            var bushes = new List<GridTextureKit.DecorItem>();
            (int W, int H)[] sizes = { (20, 14), (32, 22), (48, 32) };
            for (int size = 0; size < sizes.Length; size++)
            {
                var materials = new Material[2];
                for (int v = 0; v < 2; v++)
                {
                    Paint paint = PaintBushClump(sizes[size].W, sizes[size].H, 7100 + size * 10 + v);
                    materials[v] = GridTextureKit.Sprite($"Bosque_Moita_{size + 1}_{v + 1}", paint, Color.black);
                    GridTextureKit.SpriteWind[materials[v]] = 0.07f - size * 0.012f;
                }

                bushes.Add(new GridTextureKit.DecorItem
                {
                    Materials = materials,
                    Size = new Vector2(sizes[size].W, sizes[size].H) / GridTextureKit.PixelsPerMeter,
                    Scale = new Vector2(0.85f, 1.2f),
                });
            }

            return bushes;
        }

        // Onde não vai moita na área inicial: o acampamento, a cratera e a escadaria
        static bool NoBush(Vector3 p)
        {
            if (InCamp(p))
                return true;
            Vector3 crater = CellToWorld(k_Crater);
            if (new Vector2(p.x - crater.x, p.z - crater.z).sqrMagnitude < 15f * 15f)
                return true;
            return p.x > k_StairX0 - k_StairLanding - 3f && p.x < k_StairX1 + k_StairLanding + 3f &&
                   p.z > k_StairSouth - 3f && p.z < k_StairSouth + 4f * k_StairLane + 3f;
        }

        // Moitas: na beira da mata (1 a 3 células fora do chão andável) bem juntas; no chão seco das clareiras e das
        // salas, uma ou outra
        static int PlaceBushes(Mesh quad)
        {
            List<GridTextureKit.DecorItem> bushes = Bushes();
            var root = new GameObject("Moitas").transform;
            root.SetParent(s_World, false);
            int count = 0;
            for (int x = -k_Margin; x < k_Width + k_Margin; x++)
            for (int z = -k_Margin; z < s_Depth + k_Margin; z++)
            {
                if (Beyond(z) || Steep(x, z) || RampAt(x, z))
                    continue;
                Kind kind = KindAt(x, z);
                int distance = Dist(x, z);
                float chance;
                if (kind == Kind.Void)
                    chance = distance == 1 ? 0.6f : distance == 2 ? 0.4f : distance == 3 ? 0.2f : 0f;
                else if (kind == Kind.Floor && distance == 0)
                    chance = 0.025f;
                else
                    continue;
                System.Random random = CellRandom(x, z, 7177);
                if (random.NextDouble() >= chance)
                    continue;

                Vector3 position = Jittered(V(x, z), random, 0.8f);
                if (NoBush(position))
                    continue;
                // Na beira mais perto do chão, as pequenas; mais para dentro da mata, as grandes
                double roll = random.NextDouble();
                int size = kind == Kind.Floor ? (roll < 0.7 ? 0 : 1)
                    : distance == 1 ? (roll < 0.5 ? 0 : roll < 0.9 ? 1 : 2)
                    : roll < 0.2 ? 0 : roll < 0.6 ? 1 : 2;
                GridTextureKit.DecorItem item = bushes[size];
                Material material = item.Materials[random.Next(item.Materials.Length)];
                Vector2 scale = item.Size * Mathf.Lerp(item.Scale.x, item.Scale.y, (float)random.NextDouble());
                ManualAdjustmentsTool.Register(GridSceneKit.Billboard("Moita", quad, material, scale,
                    position + Vector3.down * 0.05f, root, random.NextDouble() < 0.5), "Moita");
                count++;
            }

            return count;
        }
    }
}
