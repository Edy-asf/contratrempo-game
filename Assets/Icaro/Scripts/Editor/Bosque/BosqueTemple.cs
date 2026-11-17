using System.Collections.Generic;
using UnityEngine;
using MeshData = Icaro.EditorTools.GridSceneKit.MeshData;

namespace Icaro.EditorTools
{
    // Detalhe do Templo Engolido (sala 6) e da Clareira de Anéis (sala 8, chefe), pedido do usuário em 2026-11-16: as
    // lajes e o pódio feitos de células (quadradinhos) viram construções de verdade. As células continuam as mesmas
    // (Kind.Stone, alturas, spawns e sorteios), só deixam de ser desenhadas (s_Covered): o pódio e o degrau dos anéis
    // ganham a malha da construção (com colisão) e as lajes do chão viram capim por baixo de lajes reais.
    // Tudo o que é novo tem sorteio próprio: o resto do mapa nasce igual.
    public static partial class BosqueBuilder
    {
        // Células cobertas por uma construção: 1 = o chão continua (capim por baixo das lajes); 2 = nada (o topo é da
        // construção, como o pódio)
        static byte[,] s_Covered;

        static int CoveredAt(int x, int z) => s_Covered != null && InMap(x, z) ? s_Covered[x, z] : 0;

        static void Cover(int x, int z, byte how)
        {
            if (s_Covered == null || s_Covered.GetLength(0) != k_Width || s_Covered.GetLength(1) != s_Depth)
                s_Covered = new byte[k_Width, s_Depth];
            if (InMap(x, z))
                s_Covered[x, z] = how;
        }

        // ---------- Templo Engolido ----------

        static void CoverTemple(Arena a)
        {
            (int x0, int x1, int z0, int z1) = TempleBox(a);
            foreach (Vector2Int cell in Cells(a))
            {
                if (s_Kind[cell.x, cell.y] != Kind.Stone)
                    continue;
                bool podium = cell.x >= x0 && cell.x <= x1 && cell.y >= z0 && cell.y <= z1;
                Cover(cell.x, cell.y, podium ? (byte)2 : (byte)1);
            }
        }

        struct TempleColumn
        {
            public Vector3 Foot;
            public bool Broken;
            public int Side, Row;
        }

        static void DetailTemple(Arena a, List<TempleColumn> columns)
        {
            System.Random saved = s_Random;
            s_Random = new System.Random(5203);
            try
            {
                (int x0, int x1, int z0, int z1) = TempleBox(a);
                float X0 = x0 * k_Cell, X1 = (x1 + 1) * k_Cell, Z0 = z0 * k_Cell, Z1 = (z1 + 1) * k_Cell;
                float cx = (X0 + X1) * 0.5f, mid = (Z0 + Z1) * 0.5f;
                float bottom = a.Base, top = a.Base + k_Podium;

                Vector3 podium = new Vector3(cx, top, mid);
                Piece("Templo_Podio", podium, () => Podium(a, X0, X1, Z0, Z1, bottom, top, cx));
                Piece("Templo_Patio", Spot(a, 0f, 0f, 0f), () => CourtPaving(a));
                Piece("Templo_Cobertura_Caida", podium, () => FallenRoof(a, columns, cx, top, Z0));
                Piece("Templo_Santuario", new Vector3(cx, top, Z1), () => Sanctuary(cx, mid, Z1, top));
            }
            finally
            {
                s_Random = saved;
            }
        }

        // Pódio: miolo maciço, soco saliente, duas fiadas de blocos desencontrados, cornija em duas faixas e lajes em
        // cima; as escadarias do sul e do norte passam pela face; duas quinas (sudoeste e nordeste) desabaram
        static void Podium(Arena a, float X0, float X1, float Z0, float Z1, float bottom, float top, float cx)
        {
            BlockMesh.ChamferBox(s_Ruins.Pick(), new Vector3(cx, (bottom - 0.5f + top - 0.12f) * 0.5f, (Z0 + Z1) * 0.5f),
                new Vector3(X1 - X0 - 0.5f, top - 0.12f - (bottom - 0.5f), Z1 - Z0 - 0.5f), Quaternion.identity, 0.05f);
            Pave(X0 + 0.3f, X1 - 0.3f, Z0 + 0.3f, Z1 - 0.3f, top, 0.06f, null);

            const float stair = 4.8f;
            // Quina desabada: perto do canto (a, b), as fiadas de cima e a cornija somem em parte
            bool Collapsed(float x, float z, float y)
            {
                foreach (Vector2 corner in new[] { new Vector2(X0, Z0), new Vector2(X1, Z1) })
                {
                    float d = Mathf.Max(Mathf.Abs(x - corner.x), Mathf.Abs(z - corner.y));
                    if (d < 5.5f - (y - bottom) * 0.4f && y > bottom + 1.1f)
                        return true;
                }

                return false;
            }

            // Uma fiada ao longo de um lado: 'start' a 'end' no eixo do lado, 'face' a posição da face, 'n' a normal
            void Course(Vector3 n, float face, float start, float end, float y0, float y1, float out_, float depth,
                bool stairs, float len0, float len1)
            {
                bool alongX = Mathf.Abs(n.z) > 0.5f;
                Quaternion yaw = Quaternion.LookRotation(n);
                float s = start + R(0f, 0.8f);
                // Primeiro bloco começa na quina
                s = start;
                while (s < end - 0.05f)
                {
                    float len = Mathf.Min(R(len0, len1), end - s);
                    float c = s + len * 0.5f;
                    s += len;
                    if (stairs && Mathf.Abs(c - cx) < stair + len * 0.5f && alongX)
                        continue;
                    float x = alongX ? c : face, z = alongX ? face : c;
                    float yMid = (y0 + y1) * 0.5f;
                    if (Collapsed(x, z, yMid) && s_Random.NextDouble() < 0.85)
                        continue;
                    float bulge = out_ + R(-0.02f, 0.04f);
                    Vector3 center = new Vector3(x, yMid, z) + n * (bulge - depth * 0.5f);
                    BlockMesh.ChamferBox(s_Ruins.Pick(), center, new Vector3(len - 0.04f, y1 - y0 - 0.02f, depth),
                        yaw * Quaternion.Euler(0f, R(-1f, 1f), 0f), 0.06f);
                }
            }

            var sides = new (Vector3 n, float face, float a, float b, bool stairs)[]
            {
                (Vector3.back, Z0, X0, X1, true), (Vector3.forward, Z1, X0, X1, true),
                (Vector3.left, X0, Z0, Z1, false), (Vector3.right, X1, Z0, Z1, false),
            };
            foreach (var side in sides)
            {
                Course(side.n, side.face, side.a, side.b, bottom - 0.35f, bottom + 0.55f, 0.3f, 0.95f, side.stairs, 1.8f, 2.8f);
                Course(side.n, side.face, side.a, side.b, bottom + 0.55f, bottom + 1.2f, 0.02f, 0.7f, side.stairs, 1.3f, 2.2f);
                Course(side.n, side.face, side.a, side.b, bottom + 1.2f, bottom + 1.85f, 0.02f, 0.7f, side.stairs, 1.3f, 2.2f);
                Course(side.n, side.face, side.a, side.b, bottom + 1.85f, bottom + 2.1f, 0.12f, 0.7f, side.stairs, 1.6f, 2.6f);
                Course(side.n, side.face, side.a, side.b, bottom + 2.1f, top - 0.02f, 0.36f, 0.95f, side.stairs, 1.6f, 2.6f);
                // Trepadeiras caindo da cornija
                for (int k = 0; k < 4; k++)
                {
                    float c = R(side.a + 1f, side.b - 1f);
                    if (side.stairs && Mathf.Abs(c - cx) < stair + 1f)
                        continue;
                    bool alongX = Mathf.Abs(side.n.z) > 0.5f;
                    Vector3 p = new Vector3(alongX ? c : side.face, top - 0.05f, alongX ? side.face : c) + side.n * 0.4f;
                    if (!Collapsed(p.x, p.z, top))
                        ArquipelagoRuinKit.HangVine(p, side.n, s_Random, R(0.9f, 1.4f));
                }
            }

            // Blocos caídos das quinas, no chão do pátio
            foreach (Vector2 corner in new[] { new Vector2(X0, Z0), new Vector2(X1, Z1) })
            {
                Vector2 outward = new Vector2(corner.x < cx ? -1f : 1f, corner.y < (Z0 + Z1) * 0.5f ? -1f : 1f);
                for (int k = 0; k < 6; k++)
                {
                    Vector2 p = corner + new Vector2(outward.x * R(0.6f, 3.2f), outward.y * R(-4f, 1.5f));
                    if (k % 2 == 1)
                        p = corner + new Vector2(outward.x * R(-4f, 1.5f), outward.y * R(0.6f, 3.2f));
                    Vector3 w = new Vector3(p.x, SurfaceAt(p.x, p.y) + 0.2f, p.y);
                    BlockMesh.ChamferBox(s_Ruins.Pick(), w, new Vector3(R(1.2f, 2f), 0.62f, 0.7f),
                        Quaternion.Euler(R(-14f, 14f), R(0f, 360f), R(-18f, 18f)), 0.06f);
                }
            }
        }

        // Lajes reais num retângulo (fiadas desencontradas de largura e comprimento variados), topo em 'top'; 'keep'
        // decide se a laje fica (null = todas); falta uma aqui e ali e as juntas mostram o que está embaixo
        static void Pave(float xa, float xb, float za, float zb, float top, float missing, System.Func<Vector3, bool> keep,
            bool onGround = false)
        {
            float z = za;
            while (z < zb - 0.3f)
            {
                float depth = Mathf.Min(R(1.3f, 2.1f), zb - z);
                float x = xa + (s_Random.NextDouble() < 0.5 ? -R(0f, 0.9f) : 0f);
                while (x < xb - 0.3f)
                {
                    float len = R(1.1f, 2.4f);
                    float x0 = Mathf.Max(x, xa), x1c = Mathf.Min(x + len, xb);
                    x += len;
                    if (x1c - x0 < 0.4f || s_Random.NextDouble() < missing)
                        continue;
                    var c = new Vector3((x0 + x1c) * 0.5f, 0f, z + depth * 0.5f);
                    if (keep != null && !keep(c))
                        continue;
                    float lift = s_Random.NextDouble() < 0.08 ? R(0.05f, 0.12f) : R(0f, 0.03f);
                    float y = (onGround ? SurfaceAt(c.x, c.z) + 0.05f : top) + lift;
                    float tilt = lift > 0.04f ? 6f : 1.2f;
                    BlockMesh.ChamferBox(s_Ruins.Pick(), new Vector3(c.x, y - 0.2f, c.z),
                        new Vector3(x1c - x0 - 0.07f, 0.4f, depth - 0.07f),
                        Quaternion.Euler(R(-tilt, tilt), R(-1.5f, 1.5f), R(-tilt, tilt)), 0.05f);
                }

                z += depth;
            }
        }

        // O pátio: lajes reais sobre o capim, só nas células que eram lajes (os buracos de capim continuam)
        static void CourtPaving(Arena a)
        {
            RectInt b = a.Bounds;
            Pave(b.xMin * k_Cell, b.xMax * k_Cell, b.yMin * k_Cell, b.yMax * k_Cell, 0f, 0.1f, c =>
            {
                int x = Mathf.FloorToInt(c.x / k_Cell), z = Mathf.FloorToInt(c.z / k_Cell);
                return CoveredAt(x, z) == 1 && s_Owner[x, z] == a.Index + 1;
            }, true);
        }

        // Cobertura caída: arquitraves em cima das colunas inteiras vizinhas, as vigas das partidas caídas no pódio,
        // lajes do telhado pelo pódio e o frontão partido no pátio, do lado da escadaria do sul
        static void FallenRoof(Arena a, List<TempleColumn> columns, float cx, float top, float south)
        {
            const float columnHeight = 6.5f;
            foreach (TempleColumn c in columns)
            {
                TempleColumn next = columns.Find(o => o.Side == c.Side && o.Row == c.Row + 1);
                if (next.Foot == Vector3.zero)
                    continue;
                Vector3 mid = (c.Foot + next.Foot) * 0.5f;
                float span = Vector3.Distance(c.Foot, next.Foot);
                if (!c.Broken && !next.Broken)
                {
                    BlockMesh.ChamferBox(s_Ruins.Pick(), mid + Vector3.up * (columnHeight + 0.42f),
                        new Vector3(1.3f, 0.85f, span - 0.05f), Quaternion.identity, 0.08f);
                    BlockMesh.ChamferBox(s_Ruins.Pick(), mid + Vector3.up * (columnHeight + 0.98f),
                        new Vector3(1.6f, 0.28f, span - 0.05f), Quaternion.identity, 0.06f);
                    continue;
                }

                // Viga caída: partida em dois no pódio, do lado de dentro da colunata
                float inward = c.Foot.x < cx ? 1f : -1f;
                for (int k = 0; k < 2; k++)
                {
                    Vector3 p = mid + new Vector3(inward * R(1.4f, 2.4f), 0.42f, (k == 0 ? -1f : 1f) * span * R(0.18f, 0.26f));
                    BlockMesh.ChamferBox(s_Ruins.Pick(), p, new Vector3(1.2f, 0.82f, span * 0.42f),
                        Quaternion.Euler(R(-4f, 4f), R(-18f, 18f), R(-10f, 10f)), 0.08f);
                }
            }

            // Lajes do telhado nas faixas de fora da colunata
            foreach (float s in new[] { -1f, 1f })
            for (int k = 0; k < 3; k++)
            {
                var p = new Vector3(cx + s * R(12.2f, 13.2f), top + 0.25f, south + R(4f, 26f));
                BlockMesh.ChamferBox(s_Ruins.Pick(), p, new Vector3(2.2f, 0.32f, 2.8f),
                    Quaternion.Euler(R(-9f, 9f), R(0f, 360f), R(-9f, 9f)), 0.05f);
            }

            // Frontão partido no pátio, a sudeste da escadaria: duas metades deitadas e lascas da cornija
            Vector2[] left = { new Vector2(-5f, 0f), new Vector2(0.6f, 0f), new Vector2(0.6f, 1.94f), new Vector2(0f, 2.2f) };
            Vector2[] right = { new Vector2(1f, 0f), new Vector2(5f, 0f), new Vector2(1f, 1.76f) };
            var pa = new Vector3(cx + 9.5f, 0f, south - 7f);
            var pb = new Vector3(cx + 14.5f, 0f, south - 4.5f);
            pa.y = SurfaceAt(pa.x, pa.z) + 0.42f;
            pb.y = SurfaceAt(pb.x, pb.z) + 0.55f;
            BlockMesh.Extrude(s_Ruins.Pick(), pa, Quaternion.Euler(0f, 18f, 0f) * Quaternion.Euler(86f, 0f, 0f), left, 0.9f);
            BlockMesh.Extrude(s_Ruins.Pick(), pb, Quaternion.Euler(0f, -32f, 0f) * Quaternion.Euler(78f, 0f, 0f), right, 0.9f);
            for (int k = 0; k < 5; k++)
            {
                var p = new Vector3(cx + R(7f, 16f), 0f, south - R(3f, 10f));
                if (PathDistance(p) < 3f)
                    continue;
                p.y = SurfaceAt(p.x, p.z) + 0.18f;
                BlockMesh.ChamferBox(s_Ruins.Pick(), p, new Vector3(R(0.9f, 1.6f), 0.36f, 0.55f),
                    Quaternion.Euler(R(-10f, 10f), R(0f, 360f), R(-10f, 10f)), 0.05f);
            }

            BlockTrees(new Vector3(cx + 11f, 0f, south - 6f), 6f);
        }

        // Santuário no fundo: uma cela de paredes partidas atrás do altar, a porta virada para ele, e dentro, contra a
        // parede do fundo, a estátua grande do guardião da ampulheta num pedestal, com oferendas aos pés
        static void Sanctuary(float cx, float mid, float north, float top)
        {
            float front = mid + 3.2f, back = north - 4.4f;
            var foot = new Vector3(cx, top, 0f);
            ArquipelagoRuinKit.AshlarWall(s_Ruins, new Vector3(cx, top, back), Quaternion.identity, 12f, 4.6f, 0.9f, s_Random);
            ArquipelagoRuinKit.AshlarWall(s_Ruins, new Vector3(cx - 6f, top, (front + back) * 0.5f), Quaternion.Euler(0f, 90f, 0f),
                back - front - 0.9f, 3.4f, 0.9f, s_Random);
            ArquipelagoRuinKit.AshlarWall(s_Ruins, new Vector3(cx + 6f, top, (front + back) * 0.5f), Quaternion.Euler(0f, 90f, 0f),
                back - front - 0.9f, 2.1f, 0.9f, s_Random);
            ArquipelagoRuinKit.AshlarWall(s_Ruins, new Vector3(cx - 4.2f, top, front), Quaternion.identity, 3.6f, 2.5f, 0.9f,
                s_Random);
            ArquipelagoRuinKit.AshlarWall(s_Ruins, new Vector3(cx + 4.2f, top, front), Quaternion.identity, 3.6f, 1.3f, 0.9f,
                s_Random);

            // Pedestal e estátua (2x: ~4,9 m) virada para a porta
            float statueZ = back - 1.6f;
            BlockMesh.ChamferBox(s_Ruins.Pick(), new Vector3(cx, top + 0.45f, statueZ), new Vector3(2.6f, 0.9f, 1.9f),
                Quaternion.identity, 0.1f);
            BlockMesh.ChamferBox(s_Ruins.Pick(), new Vector3(cx, top + 1.05f, statueZ), new Vector3(2.2f, 0.3f, 1.6f),
                Quaternion.identity, 0.06f);
            RobedStatue(new Vector3(cx, top + 1.2f, statueZ), Quaternion.LookRotation(Vector3.back), 2f);

            // Oferendas: bacia de pedra, pedrinhas empilhadas e copinhos votivos
            Vector3 offering = new Vector3(cx, top, statueZ - 1.6f);
            BlockMesh.Prism(s_Ruins.Pick(), offering + new Vector3(0f, 0.05f, 0f), Vector3.up, 0.45f, 0.6f, 8, 22.5f);
            BlockMesh.Prism(s_Ruins.Dark, offering + new Vector3(0f, 0.44f, 0f), Vector3.up, 0.03f, 0.46f, 8, 22.5f);
            for (int k = 0; k < 7; k++)
            {
                float angle = R(0f, 360f) * Mathf.Deg2Rad, r = R(0.9f, 1.6f);
                Vector3 p = offering + new Vector3(Mathf.Cos(angle) * r, 0f, Mathf.Sin(angle) * r * 0.6f);
                if (k < 4)
                    BlockMesh.Prism(s_Ruins.Pick(), p, Vector3.up, 0.16f, 0.09f, 6);
                else
                {
                    float y = 0f;
                    for (int j = 0; j < 3; j++)
                    {
                        float size = 0.3f - j * 0.07f;
                        BlockMesh.ChamferBox(s_Ruins.Pick(), p + Vector3.up * (y + size * 0.3f),
                            new Vector3(size, size * 0.6f, size * 0.8f), Quaternion.Euler(0f, R(0f, 360f), 0f), size * 0.25f);
                        y += size * 0.6f;
                    }
                }
            }

            // Escombros nos cantos de dentro
            foreach (float s in new[] { -1f, 1f })
            for (int k = 0; k < 3; k++)
            {
                var p = new Vector3(cx + s * R(3.8f, 5f), top + 0.25f, R(front + 1f, back - 1f));
                BlockMesh.ChamferBox(s_Ruins.Pick(), p, new Vector3(R(0.6f, 1.2f), 0.5f, R(0.5f, 0.9f)),
                    Quaternion.Euler(R(-12f, 12f), R(0f, 360f), R(-12f, 12f)), 0.05f);
            }
        }
    }
}
