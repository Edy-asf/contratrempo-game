using System.Collections.Generic;
using UnityEngine;
using MeshData = Icaro.EditorTools.GridSceneKit.MeshData;

namespace Icaro.EditorTools
{
    // Templo dos Mineiros (sala 6 do Bosque; refeito do zero em 2026-11-21, pedido do usuário: o Templo Engolido
    // ficava pouco detalhado e a escultura simples). Uma igreja em cruz num pódio de 2,4 m: a nave ao sul com a
    // fachada partida (portal em arco, rosácea, contrafortes), as arcadas de colunas e a abóbada de berço coberta em
    // parte (um tramo inteiro, dois partidos, um caído); no cruzeiro, quatro pilares e quatro arcos grandes levantam a
    // torre do cruzeiro, o tambor com janelas e a cúpula de fiadas partida a sudeste, por onde cai o céu; embaixo dela,
    // num pedestal oitavado, o guardião ajoelhado erguendo a ampulheta de cristal (modelo do Blender,
    // ArteFonte/Bosque/Templo/guardiao.py). Os braços do transepto estão sem teto, com as paredes partidas, a rosácea
    // do oeste em pé e a do leste caída no pátio; ao norte, a abside em meia-volta com o altar das oferendas. Tema dos
    // mineiros: cristais lilás nas oferendas, trilhos e uma vagoneta com cristal no transepto leste.
    // Escadarias nos quatro braços (sul, norte, leste e oeste). Tudo com sorteio próprio (5401): mexer no templo não
    // muda o resto do mapa. Peças soltas para os ajustes manuais (Templo_*).
    public static partial class BosqueBuilder
    {
        // Planta em cruz, em metros a partir da quina da célula do centro da sala (x para leste, z para o norte),
        // em retângulos que não se sobrepõem (só encostam)
        static readonly Rect[] k_TempleRects =
        {
            new Rect(-8f, -22f, 16f, 18f),   // nave
            new Rect(-8f, -4f, 16f, 16f),    // cruzeiro
            new Rect(-20f, -2f, 12f, 12f),   // transepto oeste
            new Rect(8f, -2f, 12f, 12f),     // transepto leste
            new Rect(-6f, 12f, 12f, 6f),     // abside
        };

        // Escadarias: meio da beira de cima (planta), para onde descem e a largura
        static readonly (Vector2 at, Vector2 dir, float width)[] k_TempleStairs =
        {
            (new Vector2(0f, -22f), new Vector2(0f, -1f), 8f),
            (new Vector2(0f, 18f), new Vector2(0f, 1f), 5f),
            (new Vector2(-20f, 4f), new Vector2(-1f, 0f), 6f),
            (new Vector2(20f, 4f), new Vector2(1f, 0f), 6f),
        };

        static readonly Vector2 k_TempleCrossing = new Vector2(0f, 4f);
        const float k_DomeBreak = 45f;   // direção do rombo da cúpula (graus, 0 = leste, 90 = sul)

        static Vector3 TempleOrigin(Arena a) =>
            new Vector3(Mathf.RoundToInt(a.Center.x) * k_Cell, a.Base, Mathf.RoundToInt(a.Center.y) * k_Cell);

        static bool InTemple(float x, float z)
        {
            foreach (Rect r in k_TempleRects)
                if (x > r.xMin && x < r.xMax && z > r.yMin && z < r.yMax)
                    return true;
            return false;
        }

        // Distância (m, em quadrado) até a planta
        static float TempleDistance(float x, float z)
        {
            float best = float.MaxValue;
            foreach (Rect r in k_TempleRects)
            {
                float dx = Mathf.Max(r.xMin - x, 0f, x - r.xMax), dz = Mathf.Max(r.yMin - z, 0f, z - r.yMax);
                best = Mathf.Min(best, Mathf.Max(dx, dz));
            }

            return best;
        }

        // ---------- células ----------

        static void ShapeTemple(Arena a)
        {
            Vector3 t = TempleOrigin(a);
            foreach (Vector2Int cell in Cells(a))
            {
                int x = cell.x, z = cell.y;
                float lx = (x + 0.5f) * k_Cell - t.x, lz = (z + 0.5f) * k_Cell - t.z;
                if (InTemple(lx, lz))
                {
                    s_Kind[x, z] = Kind.Stone;
                    s_Height[x, z] = k_Podium;
                    continue;
                }

                // Lajes do pátio em volta, com buracos de capim (mais longe, mais buracos)
                float d = TempleDistance(lx, lz);
                if (d < 12f && Mathf.PerlinNoise(x * 0.31f + 3f, z * 0.31f + 7f) > 0.3f + 0.25f * Mathf.InverseLerp(6f, 12f, d))
                    s_Kind[x, z] = Kind.Stone;
            }

            CoverTemple(a);
        }

        static void CoverTemple(Arena a)
        {
            Vector3 t = TempleOrigin(a);
            foreach (Vector2Int cell in Cells(a))
            {
                if (s_Kind[cell.x, cell.y] != Kind.Stone)
                    continue;
                float lx = (cell.x + 0.5f) * k_Cell - t.x, lz = (cell.y + 0.5f) * k_Cell - t.z;
                Cover(cell.x, cell.y, InTemple(lx, lz) ? (byte)2 : (byte)1);
            }
        }

        // ---------- montagem ----------

        // Cada parte do templo é uma peça solta (pedido do usuário em 2026-11-21: mexer em cada uma à mão): pilares,
        // arcos, paredes, colunas, fiadas do tambor e da cúpula, contrafortes, rosáceas e cada pedra caída
        static void TP(string name, Vector3 pivot, System.Action build) => Piece("Templo_" + name, pivot, build);

        static int s_TempleCrystals;

        static void TempleCrystals(MeshData mesh, Material glow) =>
            GridSceneKit.CreateObject($"{s_Prefix}_Templo_Cristais_{s_TempleCrystals++}", "Cristais", mesh, glow, s_World,
                false, false, false);

        static void DressTemple(Arena a)
        {
            System.Random saved = s_Random;
            s_Random = new System.Random(5401);
            s_TempleCrystals = 0;
            try
            {
                Vector3 t = TempleOrigin(a);
                float floor = a.Base + k_Podium;
                Vector3 L(float x, float h, float z) => new Vector3(t.x + x, floor + h, t.z + z);
                Vector3 G(float x, float z)
                {
                    var p = new Vector3(t.x + x, 0f, t.z + z);
                    p.y = SurfaceAt(p.x, p.z);
                    return p;
                }

                Material alloy = LiftAlloy(), glow = CrystalMaterial();

                foreach (var s in k_TempleStairs)
                {
                    Vector3 dir = new Vector3(s.dir.x, 0f, s.dir.y);
                    StoneStairs(L(s.at.x, 0f, s.at.y), dir, a.Base, floor, s.width);
                    a.Reserved.Add(L(s.at.x, 0f, s.at.y) + dir * 3f);
                }

                // Nada de árvore nem cobertura sorteada no templo
                for (float x = -20f; x <= 20f; x += 5f)
                for (float z = -22f; z <= 18f; z += 5f)
                    if (InTemple(x, z))
                        a.Reserved.Add(L(x, -k_Podium, z));

                CrossPodium(t, a.Base, floor);
                TempleFacade(L);
                TempleNave(L);
                TempleCrossing(L);
                TempleDome(L);
                TempleTransept(L, -1f);
                TempleTransept(L, 1f);
                TempleApse(L, glow);
                TempleRubble(L);
                TP("Pedestal", L(0f, 0f, 4.3f), () => GuardianPedestal(L, glow));
                MineCart(L, alloy, glow);
                PlaceGuardian(L);

                // Pátio: lajes reais, muros e colunas partidas, pedras, poleiros e árvores
                TP("Patio", L(0f, -k_Podium, 0f), () => CourtPaving(a));
                RuinWall(G(-29f, -16f), 0f, 6f, 3f);
                RuinWall(G(29f, 17f), 90f, 6f, 2.6f);
                RuinWall(G(-27f, 15f), 90f, 4.5f, 2.2f);
                BrokenColumn(G(-13f, -27f), 3.5f);
                BrokenColumn(G(14f, -26f), 4f);
                BrokenColumn(G(25f, -8f), 2.6f);
                RockPile(G(-31f, 4f), R(2.4f, 3f), R(2.6f, 3.4f), V3(1, 0, 0));
                RockCluster(G(31f, -4f), 2.5f, 3);
                Perch(a, G(-30f, -10f), 0f);
                Perch(a, G(30f, 12f), 0f);
                Perch(a, G(-22f, 20f), 0f);
                Perch(a, G(24f, -18f), 0f);
                ArenaTrees(a, 5);
            }
            finally
            {
                s_Random = saved;
            }
        }

        // ---------- pedras caídas ----------

        // Bloco caído: a quina mais baixa encosta no chão em 'foot' (afunda 'sink' m), nunca solto no ar
        static void RestBlock(Vector3 foot, Vector3 size, Quaternion rot, float sink = 0.05f)
        {
            float ey = Mathf.Abs((rot * Vector3.right).y) * size.x * 0.5f + Mathf.Abs((rot * Vector3.up).y) * size.y * 0.5f +
                       Mathf.Abs((rot * Vector3.forward).y) * size.z * 0.5f;
            BlockMesh.ChamferBox(s_Ruins.Pick(), foot + Vector3.up * (ey - sink), size, rot, 0.06f);
        }

        // O chão mais baixo embaixo de uma peça de raio 'radius' (para ela afundar um pouco em vez de flutuar)
        static float LowestGround(Vector3 p, float radius)
        {
            float low = SurfaceAt(p.x, p.z);
            for (int k = 0; k < 8; k++)
            {
                float ang = k * Mathf.PI / 4f;
                low = Mathf.Min(low, SurfaceAt(p.x + Mathf.Cos(ang) * radius, p.z + Mathf.Sin(ang) * radius));
            }

            return low;
        }

        // Pedra caída no pátio, uma peça
        static void CourtBlock(Vector3 at, Vector3 size, Quaternion rot)
        {
            at.y = LowestGround(at, Mathf.Max(size.x, size.z) * 0.5f);
            TP("Bloco_Caido", at, () => RestBlock(at, size, rot));
        }

        // ---------- pódio em cruz ----------

        static readonly string[] k_TempleRectNames = { "Nave", "Cruzeiro", "Transepto_Oeste", "Transepto_Leste", "Abside" };
        static readonly Vector2[] k_PodiumCollapsed = { new Vector2(-20f, -2f), new Vector2(20f, 10f) };

        static bool PodiumCollapsed(float x, float z, float y, float bottom)
        {
            foreach (Vector2 c in k_PodiumCollapsed)
            {
                float d = Mathf.Max(Mathf.Abs(x - c.x), Mathf.Abs(z - c.y));
                if (d < 2.5f + (y - bottom) * 0.8f && y > bottom + 1.1f)   // falta mais em cima: degraus de desabamento
                    return true;
            }

            return false;
        }

        // Miolo maciço, fiadas de blocos desencontrados nas faces expostas, cornija e lajes em cima; as escadarias
        // passam pela face e duas quinas dos transeptos desabaram. Cada braço da cruz é uma peça
        static void CrossPodium(Vector3 t, float bottom, float top)
        {
            for (int i = 0; i < k_TempleRects.Length; i++)
            {
                Rect r = k_TempleRects[i];
                TP("Podio_" + k_TempleRectNames[i], new Vector3(t.x + r.center.x, bottom, t.z + r.center.y),
                    () => PodiumArm(t, r, bottom, top));
            }

            // Blocos caídos das quinas desabadas, no chão do pátio
            foreach (Vector2 c in k_PodiumCollapsed)
            {
                var outward = new Vector2(Mathf.Sign(c.x), c.y < 4f ? -1f : 1f);
                for (int k = 0; k < 7; k++)
                {
                    Vector2 p = k % 2 == 0
                        ? c + new Vector2(outward.x * R(0.6f, 3.4f), outward.y * R(-4f, 1.5f))
                        : c + new Vector2(outward.x * R(-4f, 1.5f), outward.y * R(0.6f, 3.4f));
                    var size = new Vector3(R(1.2f, 2f), 0.62f, 0.7f);
                    Quaternion rot = Quaternion.Euler(R(-14f, 14f), R(0f, 360f), R(-18f, 18f));
                    if (InTemple(p.x, p.y) || TempleDistance(p.x, p.y) < 1f)
                        continue;
                    CourtBlock(new Vector3(t.x + p.x, 0f, t.z + p.y), size, rot);
                }
            }
        }

        static void PodiumArm(Vector3 t, Rect r, float bottom, float top)
        {
            System.Func<float, float, float, bool> collapsed = (x, z, y) => PodiumCollapsed(x, z, y, bottom);

            // Lado exposto inteiro: o miolo recua 0,25 m (as fiadas cobrem)
            bool Exposed(Vector2 a, Vector2 b, Vector2 n)
            {
                for (float k = 0.1f; k < 1f; k += 0.2f)
                {
                    Vector2 p = Vector2.Lerp(a, b, k) + n * 0.3f;
                    if (InTemple(p.x, p.y))
                        return false;
                }

                return true;
            }

            float x0 = r.xMin + (Exposed(new Vector2(r.xMin, r.yMin), new Vector2(r.xMin, r.yMax), Vector2.left) ? 0.25f : 0f);
            float x1 = r.xMax - (Exposed(new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMax), Vector2.right) ? 0.25f : 0f);
            float z0 = r.yMin + (Exposed(new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin), Vector2.down) ? 0.25f : 0f);
            float z1 = r.yMax - (Exposed(new Vector2(r.xMin, r.yMax), new Vector2(r.xMax, r.yMax), Vector2.up) ? 0.25f : 0f);
            BlockMesh.ChamferBox(s_Ruins.Pick(), new Vector3(t.x + (x0 + x1) * 0.5f, (bottom - 0.5f + top - 0.12f) * 0.5f,
                    t.z + (z0 + z1) * 0.5f), new Vector3(x1 - x0, top - 0.12f - (bottom - 0.5f), z1 - z0),
                Quaternion.identity, 0.05f);
            Pave(t.x + r.xMin + 0.3f, t.x + r.xMax - 0.3f, t.z + r.yMin + 0.3f, t.z + r.yMax - 0.3f, top, 0.06f, null);

            // As quatro faces: só os trechos expostos levam fiadas
            var sides = new (Vector2 a, Vector2 b, Vector2 n)[]
            {
                (new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin), Vector2.down),
                (new Vector2(r.xMin, r.yMax), new Vector2(r.xMax, r.yMax), Vector2.up),
                (new Vector2(r.xMin, r.yMin), new Vector2(r.xMin, r.yMax), Vector2.left),
                (new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMax), Vector2.right),
            };
            foreach (var side in sides)
            {
                float length = Vector2.Distance(side.a, side.b);
                Vector2 along = (side.b - side.a) / length;
                var runs = new List<Vector2>();
                float start = -1f;
                for (float u = 0f; u <= length + 0.01f; u += 0.25f)
                {
                    Vector2 p = side.a + along * Mathf.Min(u + 0.125f, length - 0.01f) + side.n * 0.3f;
                    bool open = !InTemple(p.x, p.y) && u < length;
                    if (open && start < 0f)
                        start = u;
                    else if (!open && start >= 0f)
                    {
                        runs.Add(new Vector2(start, u));
                        start = -1f;
                    }
                }

                // Vãos das escadarias nesta face
                var gaps = new List<Vector2>();
                foreach (var s in k_TempleStairs)
                {
                    if (Vector2.Dot(s.dir, side.n) < 0.9f)
                        continue;
                    float off = Vector2.Dot(s.at - side.a, side.n);
                    float pos = Vector2.Dot(s.at - side.a, along);
                    if (Mathf.Abs(off) < 0.1f && pos > -1f && pos < length + 1f)
                        gaps.Add(new Vector2(pos, s.width * 0.5f + 0.75f));
                }

                foreach (Vector2 run in runs)
                {
                    PodiumCourse(t, side.a, along, side.n, run, gaps, bottom - 0.35f, bottom + 0.55f, 0.3f, 0.95f, 1.8f, 2.8f, collapsed);
                    PodiumCourse(t, side.a, along, side.n, run, gaps, bottom + 0.55f, bottom + 1.2f, 0.02f, 0.7f, 1.3f, 2.2f, collapsed);
                    PodiumCourse(t, side.a, along, side.n, run, gaps, bottom + 1.2f, bottom + 1.85f, 0.02f, 0.7f, 1.3f, 2.2f, collapsed);
                    PodiumCourse(t, side.a, along, side.n, run, gaps, bottom + 1.85f, bottom + 2.1f, 0.12f, 0.7f, 1.6f, 2.6f, collapsed);
                    PodiumCourse(t, side.a, along, side.n, run, gaps, bottom + 2.1f, top - 0.02f, 0.36f, 0.95f, 1.6f, 2.6f, collapsed);

                    // Trepadeiras caindo da cornija
                    for (int k = 0; k < Mathf.CeilToInt((run.y - run.x) / 6f); k++)
                    {
                        float u = R(run.x + 0.5f, run.y - 0.5f);
                        bool inGap = false;
                        foreach (Vector2 g in gaps)
                            inGap |= Mathf.Abs(u - g.x) < g.y + 0.5f;
                        Vector2 p = side.a + along * u;
                        if (inGap || collapsed(p.x, p.y, top))
                            continue;
                        ArquipelagoRuinKit.HangVine(new Vector3(t.x + p.x, top - 0.05f, t.z + p.y) +
                            new Vector3(side.n.x, 0f, side.n.y) * 0.4f, new Vector3(side.n.x, 0f, side.n.y), s_Random,
                            R(0.9f, 1.4f));
                    }
                }
            }
        }

        // Uma fiada do pódio ao longo de um trecho exposto ('run' em metros a partir de 'a'), pulando as escadarias
        static void PodiumCourse(Vector3 t, Vector2 a, Vector2 along, Vector2 n, Vector2 run, List<Vector2> gaps, float y0,
            float y1, float bulge, float depth, float len0, float len1, System.Func<float, float, float, bool> collapsed)
        {
            var normal = new Vector3(n.x, 0f, n.y);
            Quaternion yaw = Quaternion.LookRotation(normal);
            float s = run.x;
            while (s < run.y - 0.05f)
            {
                float len = Mathf.Min(R(len0, len1), run.y - s);
                float c = s + len * 0.5f;
                s += len;
                bool inGap = false;
                foreach (Vector2 g in gaps)
                    inGap |= Mathf.Abs(c - g.x) < g.y + len * 0.5f;
                if (inGap)
                    continue;
                Vector2 p = a + along * c;
                float yMid = (y0 + y1) * 0.5f;
                if (collapsed(p.x, p.y, yMid) && s_Random.NextDouble() < 0.85)
                    continue;
                Vector3 center = new Vector3(t.x + p.x, yMid, t.z + p.y) + normal * (bulge + R(-0.02f, 0.04f) - depth * 0.5f);
                BlockMesh.ChamferBox(s_Ruins.Pick(), center, new Vector3(len - 0.04f, y1 - y0 - 0.02f, depth),
                    yaw * Quaternion.Euler(0f, R(-1f, 1f), 0f), 0.06f);
            }
        }

        // ---------- cantaria ----------

        // Muro de cantaria de 'a' a 'b' (pontos no pé do muro): fiadas de 'course' m desencontradas até top(u) (u em
        // metros a partir de 'a', altura a partir do pé); hole(u, y) diz onde não há pedra (portas, arcos, janelas)
        static void TempleWall(Vector3 a, Vector3 b, System.Func<float, float> top, float thick,
            System.Func<float, float, bool> hole = null, float course = 0.62f)
        {
            Vector3 d = b - a;
            d.y = 0f;
            float length = d.magnitude;
            if (length < 0.3f)
                return;
            Vector3 dir = d / length;
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            Quaternion yaw = Quaternion.Euler(0f, -Mathf.Atan2(dir.z, dir.x) * Mathf.Rad2Deg, 0f);
            const float step = 0.2f;
            int samples = Mathf.Max(1, Mathf.RoundToInt(length / step));
            float cell = length / samples;
            float highest = 0f;
            for (int k = 0; k < samples; k++)
                highest = Mathf.Max(highest, top((k + 0.5f) * cell));
            int courses = Mathf.CeilToInt(highest / course);

            for (int c = 0; c < courses; c++)
            {
                float y0 = c * course, y1 = y0 + course, ym = (y0 + y1) * 0.5f;
                bool Solid(int k)
                {
                    float u = (k + 0.5f) * cell;
                    return y1 <= top(u) + course * 0.45f && (hole == null || !hole(u, ym));
                }

                int s = 0;
                while (s < samples)
                {
                    if (!Solid(s))
                    {
                        s++;
                        continue;
                    }

                    int e = s;
                    while (e < samples && Solid(e))
                        e++;
                    float r0 = s * cell, r1 = e * cell, x = r0;
                    bool first = true;
                    while (x < r1 - 0.05f)
                    {
                        float len = first && c % 2 == 1 ? R(0.45f, 0.85f) : R(0.9f, 1.7f);
                        first = false;
                        len = Mathf.Min(len, r1 - x);
                        if (r1 - (x + len) < 0.35f)
                            len = r1 - x;
                        Vector3 center = a + dir * (x + len * 0.5f) + Vector3.up * ym + side * R(-0.03f, 0.03f);
                        BlockMesh.ChamferBox(s_Ruins.Pick(), center, new Vector3(len - 0.05f, course - 0.05f, thick),
                            yaw * Quaternion.Euler(0f, R(-1f, 1f), R(-0.6f, 0.6f)), 0.06f);
                        x += len;
                    }

                    s = e;
                }
            }
        }

        // Topo quebrado: 'height' com dentes e um trecho caído (u em metros); 'drop' 0 a 1 = quanto cai no trecho
        static System.Func<float, float> Broken(float height, float jag, float from = -1f, float to = -1f,
            float dropTo = 0f)
        {
            float seedA = R(0f, 10f), seedB = R(0f, 10f);
            return u =>
            {
                float h = height - jag * (0.5f + 0.35f * Mathf.Sin(u * 0.9f + seedA) + 0.15f * Mathf.Sin(u * 2.7f + seedB));
                if (from >= 0f)
                {
                    float edge = Mathf.Min(u - from, to - u);
                    if (edge > 0f)
                        h = Mathf.Lerp(h, dropTo + 0.4f * Mathf.Sin(u * 3.1f + seedA), Mathf.Clamp01(edge / 1.5f));
                }

                return h;
            };
        }

        static bool ArchHole(float u, float y, float center, float half, float spring) =>
            Mathf.Abs(u - center) < half && (y < spring || (u - center) * (u - center) + (y - spring) * (y - spring) < half * half);

        // Rosácea: aro, aro de dentro, raios e lóbulos, no plano perpendicular a 'normal'
        static void Rose(Vector3 center, Vector3 normal, Vector3 zero, float radius, float depth)
        {
            BlockMesh.RingArc(s_Ruins.Pick(), center, normal, zero, radius, 0.32f, depth, 0f, 360f, 32);
            BlockMesh.RingArc(s_Ruins.Pick(), center, normal, zero, radius * 0.3f, 0.2f, depth * 0.9f, 0f, 360f, 16);
            Vector3 u = Vector3.ProjectOnPlane(zero, normal).normalized, w = Vector3.Cross(normal, u);
            for (int k = 0; k < 8; k++)
            {
                float ang = k * Mathf.PI / 4f;
                Vector3 dir = Mathf.Cos(ang) * u + Mathf.Sin(ang) * w;
                float r0 = radius * 0.3f + 0.1f, r1 = radius - 0.16f;
                BlockMesh.Box(s_Ruins.Pick(), center + dir * ((r0 + r1) * 0.5f), new Vector3(0.14f, r1 - r0, depth * 0.8f),
                    Quaternion.LookRotation(normal, dir));
                float lobe = ang + Mathf.PI / 8f;
                Vector3 lc = center + (Mathf.Cos(lobe) * u + Mathf.Sin(lobe) * w) * (radius * 0.64f);
                BlockMesh.RingArc(s_Ruins.Pick(), lc, normal, zero, radius * 0.18f, 0.1f, depth * 0.7f, 0f, 360f, 10);
            }
        }

        static void Buttress(Vector3 foot, float height, Vector3 outward, float width = 1.5f)
        {
            Quaternion yaw = Quaternion.LookRotation(outward);
            BlockMesh.ChamferBox(s_Ruins.Pick(), foot + Vector3.up * (height * 0.35f) + outward * 0.4f,
                new Vector3(width, height * 0.7f, 2.4f), yaw, 0.08f);
            BlockMesh.ChamferBox(s_Ruins.Pick(), foot + Vector3.up * (height * 0.85f), new Vector3(width * 0.85f, height * 0.3f, 1.6f),
                yaw, 0.08f);
            BlockMesh.ChamferBox(s_Ruins.Pick(), foot + Vector3.up * (height * 0.7f) + outward * 0.95f,
                new Vector3(width + 0.1f, 0.3f, 0.9f), yaw * Quaternion.Euler(-35f, 0f, 0f), 0.05f);
        }
        // ---------- fachada ----------

        static void TempleFacade(System.Func<float, float, float, Vector3> L)
        {
            // Muro da frente com empena, partida do lado leste (a quebra começa depois da rosácea, para ela ficar toda
            // na parede); portal em arco, rosácea e duas lancetas
            TP("Fachada_Parede", L(0f, 0f, -21.4f), () =>
            {
                System.Func<float, float> broken = Broken(9.5f, 0.6f);
                TempleWall(L(-8f, 0f, -21.4f), L(8f, 0f, -21.4f), u =>
                    {
                        float x = u - 8f;
                        float gable = 9.5f + 3.5f * (1f - Mathf.Abs(x) / 8f);
                        if (x > 2.8f)
                            gable = Mathf.Min(gable, 10.5f - (x - 2.8f) * 1.15f + 0.6f * Mathf.Sin(x * 2.3f));
                        return Mathf.Max(1.2f, Mathf.Min(gable, broken(u) + 3.5f * (1f - Mathf.Abs(x) / 8f)));
                    }, 1.2f,
                    (u, y) =>
                    {
                        float x = u - 8f;
                        return ArchHole(x, y, 0f, 2.4f, 3.6f) || x * x + (y - 8.4f) * (y - 8.4f) < 1.7f * 1.7f ||
                               ArchHole(x, y - 2.4f, -5.4f, 0.5f, 2.6f) && y > 2.4f ||
                               ArchHole(x, y - 2.4f, 5.4f, 0.5f, 2.6f) && y > 2.4f;
                    });
            });

            // Moldura do portal: ombreiras com colunelos e a arquivolta
            TP("Fachada_Portal", L(0f, 0f, -22.15f), () =>
            {
                ArquipelagoRuinKit.RichRing(s_Ruins, L(0f, 3.6f, -22.15f), Vector3.forward, Vector3.right, 2.75f, 0.7f, 0.5f,
                    0f, 180f, s_Random, false, false, L(0f, 0f, 0f).y, 0);
                ArquipelagoRuinKit.RichRing(s_Ruins, L(0f, 3.6f, -22.35f), Vector3.forward, Vector3.right, 3.2f, 0.32f, 0.3f,
                    0f, 180f, s_Random, false, false, L(0f, 0f, 0f).y, 0);
                foreach (float s in new[] { -1f, 1f })
                {
                    BlockMesh.ChamferBox(s_Ruins.Pick(), L(s * 2.75f, 1.8f, -22.15f), new Vector3(0.7f, 3.6f, 0.5f),
                        Quaternion.identity, 0.06f);
                    BlockMesh.Prism(s_Ruins.Pick(), L(s * 3.25f, 0f, -22.3f), Vector3.up, 3.6f, 0.18f, 8);
                    BlockMesh.ChamferBox(s_Ruins.Pick(), L(s * 3.25f, 3.65f, -22.3f), new Vector3(0.5f, 0.2f, 0.5f),
                        Quaternion.identity, 0.04f);
                }
            });

            foreach (float s in new[] { -1f, 1f })
                TP("Fachada_Lanceta", L(s * 5.4f, 5f, -22.05f), () =>
                    BlockMesh.RingArc(s_Ruins.Pick(), L(s * 5.4f, 5f, -22.05f), Vector3.forward, Vector3.right, 0.6f, 0.2f,
                        0.2f, 0f, 180f, 8));

            TP("Fachada_Rosacea", L(0f, 8.4f, -21.4f), () =>
            {
                Rose(L(0f, 8.4f, -21.4f), Vector3.forward, Vector3.right, 1.7f, 1.0f);
                BlockMesh.RingArc(s_Ruins.Pick(), L(0f, 8.4f, -22.05f), Vector3.forward, Vector3.right, 1.95f, 0.36f, 0.25f,
                    0f, 360f, 32);
            });

            // Cornija na linha da empena e contrafortes nas quinas (o do leste, partido)
            TP("Fachada_Cornija", L(-4.5f, 9.3f, -22.05f), () =>
                BlockMesh.ChamferBox(s_Ruins.Pick(), L(-4.5f, 9.3f, -22.05f), new Vector3(7f, 0.3f, 0.4f),
                    Quaternion.identity, 0.04f));
            TempleButtress(L(-8.75f, -k_Podium, -21.4f), k_Podium + 8f, Vector3.back);
            TempleButtress(L(8.75f, -k_Podium, -21.4f), k_Podium + 4.5f, Vector3.back);
            TempleButtress(L(-8.75f, -k_Podium, -21.4f), k_Podium + 6f, Vector3.left, 1.2f);
        }

        static void TempleButtress(Vector3 foot, float height, Vector3 outward, float width = 1.5f) =>
            TP("Contraforte", foot, () => Buttress(foot, height, outward, width));

        // ---------- nave ----------

        // Apoios da nave (z): a fachada, três pares de colunas e os pilares do cruzeiro
        static readonly float[] k_NaveSupports = { -20.8f, -16.6f, -12.4f, -8.2f, -4f };

        // Tramos em pé de cada lado (oeste, leste) e o pedaço da abóbada que ficou (graus; 27 = leste, 153 = oeste)
        static readonly bool[] k_NaveWest = { false, false, true, true };
        static readonly bool[] k_NaveEast = { true, true, false, true };
        static readonly Vector2[] k_NaveVault =
        {
            new Vector2(27f, 27f),     // caída
            new Vector2(27f, 74f),     // só a parte do leste
            new Vector2(102f, 153f),   // só a parte do oeste
            new Vector2(27f, 153f),    // inteira
        };

        const float k_ArcadeSpring = 5.5f, k_NaveWallTop = 10.2f, k_VaultRadius = 8.6f, k_VaultCenter = 6.27f;

        // A coluna de oeste do primeiro par está partida (não segura nada)
        static bool NaveSupportSound(float side, int k) => !(side < 0f && k == 1);

        static void TempleNave(System.Func<float, float, float, Vector3> L)
        {
            int bays = k_NaveSupports.Length - 1;
            foreach (float side in new[] { -1f, 1f })
            {
                bool[] standing = side < 0f ? k_NaveWest : k_NaveEast;
                float x = side * 7.2f;

                // Colunas
                for (int k = 1; k < bays; k++)
                {
                    bool broken = !NaveSupportSound(side, k);
                    Vector3 foot = L(x, 0f, k_NaveSupports[k]);
                    TP("Nave_Coluna", foot, () =>
                        ArquipelagoRuinKit.Column(s_Ruins, foot, broken ? 3.2f : k_ArcadeSpring, 0.5f, s_Random, broken));
                }

                // Arcos da arcada
                for (int b = 0; b < bays; b++)
                {
                    if (!standing[b])
                        continue;
                    float mid = (k_NaveSupports[b] + k_NaveSupports[b + 1]) * 0.5f;
                    float half = (k_NaveSupports[b + 1] - k_NaveSupports[b]) * 0.5f;
                    TP("Nave_Arco", L(x, k_ArcadeSpring, mid), () =>
                        ArquipelagoRuinKit.RichRing(s_Ruins, L(x, k_ArcadeSpring, mid), Vector3.right, Vector3.back, half,
                            0.55f, 0.95f, 0f, 180f, s_Random, false, false, L(0f, 0f, 0f).y, 0));
                }

                // Parede alta por cima das arcadas, com as janelas do clerestório, um trecho por tramo. Num tramo caído
                // só sobra um toco junto do apoio que ainda segura o tramo vizinho em pé (nada em cima da coluna partida)
                System.Func<float, float> jag = Broken(k_NaveWallTop, 0.3f);
                float z0 = k_NaveSupports[0];
                float TopAt(float z)
                {
                    int b = 0;
                    while (b < bays - 1 && z > k_NaveSupports[b + 1])
                        b++;
                    float full = jag(z - z0);
                    if (standing[b])
                        return full;
                    float h = 0f;
                    for (int end = 0; end < 2; end++)
                    {
                        int k = b + end, neighbor = end == 0 ? b - 1 : b + 1;
                        if (neighbor < 0 || neighbor >= bays || !standing[neighbor] || !NaveSupportSound(side, k))
                            continue;
                        h = Mathf.Max(h, Mathf.Lerp(full, 0f, Mathf.Clamp01(Mathf.Abs(z - k_NaveSupports[k]) / 0.7f)));
                    }

                    return h;
                }

                bool HoleAt(float z, float y)
                {
                    if (y < k_ArcadeSpring)
                        return true;
                    for (int b = 0; b < bays; b++)
                    {
                        float mid = (k_NaveSupports[b] + k_NaveSupports[b + 1]) * 0.5f;
                        float r = (k_NaveSupports[b + 1] - k_NaveSupports[b]) * 0.5f + 0.3f;
                        if ((z - mid) * (z - mid) + (y - k_ArcadeSpring) * (y - k_ArcadeSpring) < r * r)
                            return true;
                        if (Mathf.Abs(z - mid) < 0.42f && y > 8.1f && y < 9.6f)
                            return true;
                    }

                    return false;
                }

                for (int b = 0; b < bays; b++)
                {
                    bool keeps = standing[b] ||
                                 b > 0 && standing[b - 1] && NaveSupportSound(side, b) ||
                                 b < bays - 1 && standing[b + 1] && NaveSupportSound(side, b + 1);
                    if (!keeps)
                        continue;
                    float za = k_NaveSupports[b], zb = k_NaveSupports[b + 1];
                    TP("Nave_Parede", L(x, k_ArcadeSpring, (za + zb) * 0.5f), () =>
                        TempleWall(L(x, 0f, za), L(x, 0f, zb), u => TopAt(za + u), 0.9f, (u, y) => HoleAt(za + u, y)));
                }

                // Cornija em cima da parede, nos tramos em pé
                for (int b = 0; b < bays; b++)
                {
                    if (!standing[b])
                        continue;
                    Vector3 c = L(x + side * 0.55f, k_NaveWallTop - 0.2f, (k_NaveSupports[b] + k_NaveSupports[b + 1]) * 0.5f);
                    float length = k_NaveSupports[b + 1] - k_NaveSupports[b];
                    TP("Nave_Cornija", c, () =>
                        BlockMesh.ChamferBox(s_Ruins.Pick(), c, new Vector3(0.5f, 0.35f, length), Quaternion.identity, 0.05f));
                }
            }

            // Abóbada de berço abatida, tramo a tramo, e os arcos-diafragma nas linhas dos apoios
            for (int b = 0; b < bays; b++)
            {
                Vector2 span = k_NaveVault[b];
                if (span.y - span.x < 1f)
                    continue;
                float mid = (k_NaveSupports[b] + k_NaveSupports[b + 1]) * 0.5f;
                float length = k_NaveSupports[b + 1] - k_NaveSupports[b];
                TP("Nave_Abobada", L(0f, k_VaultCenter, mid), () =>
                    ArquipelagoRuinKit.RichRing(s_Ruins, L(0f, k_VaultCenter, mid), Vector3.forward, Vector3.right,
                        k_VaultRadius, 0.6f, length - 0.05f, span.x, span.y, s_Random, span.x > 28f, span.y < 152f,
                        L(0f, 0f, 0f).y, 0));
            }

            for (int k = 1; k < k_NaveSupports.Length; k++)
            {
                Vector2 before = k_NaveVault[k - 1];
                Vector2 after = k < bays ? k_NaveVault[k] : new Vector2(27f, 153f);
                float from = Mathf.Max(27f, Mathf.Min(before.y > before.x ? before.x : 999f, after.y > after.x ? after.x : 999f));
                float to = Mathf.Max(before.y > before.x ? before.y : 0f, after.y > after.x ? after.y : 0f);
                if (to - from < 5f)
                    continue;
                float z = k_NaveSupports[k];
                TP("Nave_Arco_Diafragma", L(0f, k_VaultCenter, z), () =>
                    ArquipelagoRuinKit.RichRing(s_Ruins, L(0f, k_VaultCenter, z), Vector3.forward, Vector3.right,
                        k_VaultRadius - 0.45f, 0.7f, 0.7f, from, to, s_Random, from > 28f, to < 152f, L(0f, 0f, 0f).y, 0));
            }
        }

        // ---------- cruzeiro ----------

        static readonly Vector2[] k_CrossingPiers =
        {
            new Vector2(-6.7f, -2.7f), new Vector2(6.7f, -2.7f), new Vector2(-6.7f, 10.7f), new Vector2(6.7f, 10.7f),
        };

        const float k_CrossingSpring = 9.5f, k_DrumBase = 15.6f, k_DrumHeight = 2.8f, k_DomeRadius = 6f;

        static bool BrokenCorner(Vector2 p) => p.x > 0f && p.y < 0f;   // a quina sudeste, por onde a cúpula caiu

        static void TempleCrossing(System.Func<float, float, float, Vector3> L)
        {
            // Pilares de cantaria com base e capitel
            foreach (Vector2 p in k_CrossingPiers)
                TP("Cruzeiro_Pilar", L(p.x, 0f, p.y), () =>
                {
                    BlockMesh.ChamferBox(s_Ruins.Pick(), L(p.x, 0.3f, p.y), new Vector3(3.2f, 0.6f, 3.2f), Quaternion.identity, 0.08f);
                    for (float y = 0.6f; y < k_CrossingSpring - 0.6f; y += 0.9f)
                        BlockMesh.ChamferBox(s_Ruins.Pick(), L(p.x, y + 0.45f, p.y), new Vector3(2.6f, 0.86f, 2.6f),
                            Quaternion.Euler(0f, R(-1f, 1f), 0f), 0.08f);
                    BlockMesh.ChamferBox(s_Ruins.Pick(), L(p.x, k_CrossingSpring - 0.3f, p.y), new Vector3(3.1f, 0.55f, 3.1f),
                        Quaternion.identity, 0.08f);
                });

            // Quatro arcos grandes e a torre do cruzeiro por cima deles (partida no canto sudeste)
            float cx = k_TempleCrossing.x, cz = k_TempleCrossing.y;
            var arches = new (Vector3 at, Vector3 normal, Vector3 zero)[]
            {
                (L(cx, k_CrossingSpring, -2.7f), Vector3.forward, Vector3.right),
                (L(cx, k_CrossingSpring, 10.7f), Vector3.forward, Vector3.right),
                (L(-6.7f, k_CrossingSpring, cz), Vector3.right, Vector3.back),
                (L(6.7f, k_CrossingSpring, cz), Vector3.right, Vector3.back),
            };
            foreach (var arch in arches)
                TP("Cruzeiro_Arco", arch.at, () =>
                    ArquipelagoRuinKit.RichRing(s_Ruins, arch.at, arch.normal, arch.zero, 5.8f, 0.8f, 2.4f, 0f, 180f,
                        s_Random, false, false, L(0f, 0f, 0f).y, 3));

            float tower = k_DrumBase - k_CrossingSpring;
            System.Func<float, float, bool> archHole = (u, y) => (u - 6.7f) * (u - 6.7f) + y * y < 6.25f * 6.25f;
            // Sul (de oeste para leste): cai perto do leste; leste (de sul para norte): cai perto do sul
            TP("Cruzeiro_Torre_Parede", L(0f, k_CrossingSpring, -2.7f), () =>
                TempleWall(L(-6.7f, k_CrossingSpring, -2.7f), L(6.7f, k_CrossingSpring, -2.7f),
                    Broken(tower, 0.12f, 9.5f, 14f, 2.2f), 1.6f, archHole));
            TP("Cruzeiro_Torre_Parede", L(0f, k_CrossingSpring, 10.7f), () =>
                TempleWall(L(-6.7f, k_CrossingSpring, 10.7f), L(6.7f, k_CrossingSpring, 10.7f), Broken(tower, 0.12f), 1.6f,
                    archHole));
            TP("Cruzeiro_Torre_Parede", L(-6.7f, k_CrossingSpring, cz), () =>
                TempleWall(L(-6.7f, k_CrossingSpring, -2.7f), L(-6.7f, k_CrossingSpring, 10.7f), Broken(tower, 0.12f), 1.6f,
                    archHole));
            TP("Cruzeiro_Torre_Parede", L(6.7f, k_CrossingSpring, cz), () =>
                TempleWall(L(6.7f, k_CrossingSpring, -2.7f), L(6.7f, k_CrossingSpring, 10.7f),
                    Broken(tower, 0.12f, -1f, 3.8f, 2.5f), 1.6f, archHole));

            // Pináculos das quinas (menos o do sudeste)
            foreach (Vector2 p in k_CrossingPiers)
            {
                if (BrokenCorner(p))
                    continue;
                Vector3 c = L(p.x, k_DrumBase, p.y);
                TP("Cruzeiro_Pinaculo", c, () =>
                {
                    BlockMesh.ChamferBox(s_Ruins.Pick(), c + Vector3.up * 0.2f, new Vector3(2.2f, 0.4f, 2.2f), Quaternion.identity, 0.06f);
                    BlockMesh.ChamferBox(s_Ruins.Pick(), c + Vector3.up * 1.4f, new Vector3(1.4f, 2f, 1.4f), Quaternion.identity, 0.06f);
                    BlockMesh.ChamferBox(s_Ruins.Pick(), c + Vector3.up * 2.55f, new Vector3(1.7f, 0.3f, 1.7f), Quaternion.identity, 0.05f);
                    BlockMesh.ChamferBox(s_Ruins.Pick(), c + Vector3.up * 3.2f, new Vector3(0.9f, 1f, 0.9f), Quaternion.Euler(0f, 45f, 0f), 0.05f);
                    BlockMesh.ChamferBox(s_Ruins.Pick(), c + Vector3.up * 3.95f, new Vector3(0.45f, 0.5f, 0.45f), Quaternion.Euler(0f, 45f, 0f), 0.04f);
                });
            }

            // Pendentes: mísulas em degraus que enchem as quinas, do meio das paredes até onde o tambor redondo passa
            // por cima do vazio (a de cima chega até a beira de dentro do tambor e as de baixo entram nas paredes)
            foreach (Vector2 p in k_CrossingPiers)
            {
                if (BrokenCorner(p))
                    continue;
                Vector2 diag = (p - k_TempleCrossing).normalized;
                Quaternion yaw = Quaternion.LookRotation(new Vector3(diag.x, 0f, diag.y));
                TP("Cruzeiro_Pendente", L(cx + diag.x * 7f, k_DrumBase - 1.5f, cz + diag.y * 7f), () =>
                {
                    (float dist, float width, float depth)[] steps = { (6.9f, 4.6f, 2.8f), (7.4f, 3.6f, 2.2f), (7.9f, 2.6f, 1.6f) };
                    for (int k = 0; k < steps.Length; k++)
                        BlockMesh.ChamferBox(s_Ruins.Pick(),
                            L(cx + diag.x * steps[k].dist, k_DrumBase - 0.35f - k * 0.7f, cz + diag.y * steps[k].dist),
                            new Vector3(steps[k].width, 0.68f, steps[k].depth), yaw, 0.06f);
                });
            }
        }

        // ---------- tambor e cúpula ----------

        static float AngleTo(float a, float b) => Mathf.Abs(Mathf.DeltaAngle(a, b));

        // Tamanho do rombo (graus para cada lado de k_DomeBreak): cresce para cima, e cada fiada só existe onde a de
        // baixo existe (o tambor sobre o canto sudeste, que perdeu as paredes da torre, caiu inteiro)
        static float DrumGap(int course) => 34f + course * 3f;
        const float k_DrumCorniceGap = 50f;
        static float DomeGap(int course, int courses) => 52f + 54f * Mathf.Pow(course / (float)(courses - 1), 1.3f);

        static void TempleDome(System.Func<float, float, float, Vector3> L)
        {
            float cx = k_TempleCrossing.x, cz = k_TempleCrossing.y;

            // Tambor: quatro fiadas de blocos com oito janelas
            const float course = 0.7f;
            for (int c = 0; c < 4; c++)
            {
                int cc = c;
                TP("Cupula_Tambor", L(cx, k_DrumBase + c * course, cz), () =>
                {
                    const int blocks = 24;
                    for (int k = 0; k < blocks; k++)
                    {
                        float a0 = k * 15f + (cc % 2) * 7.5f, a1 = a0 + 15f, mid = (a0 + a1) * 0.5f;
                        if (cc >= 1 && cc <= 2 && k % 3 == 1)
                            continue;   // janelas
                        if (AngleTo(mid, k_DomeBreak) < DrumGap(cc) + R(0f, 3f))
                            continue;
                        BlockMesh.RingArc(s_Ruins.Pick(), L(cx, k_DrumBase + cc * course + course * 0.5f, cz), Vector3.up,
                            Vector3.right, 6.2f + R(-0.03f, 0.03f), 1.0f, course - 0.05f, a0 + 0.3f, a1 - 0.3f, 3);
                    }
                });
            }

            // Pilastras entre as janelas e a cornija do tambor
            for (int k = 0; k < 8; k++)
            {
                float ang = k * 45f + 22.5f;
                if (AngleTo(ang, k_DomeBreak) < 30f)
                    continue;
                float r = ang * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Cos(r), 0f, -Mathf.Sin(r));
                Vector3 c = L(cx, k_DrumBase + k_DrumHeight * 0.5f, cz) + dir * 6.85f;
                TP("Cupula_Pilastra", c, () =>
                    BlockMesh.ChamferBox(s_Ruins.Pick(), c, new Vector3(0.6f, k_DrumHeight, 0.5f), Quaternion.LookRotation(dir), 0.05f));
            }

            TP("Cupula_Cornija", L(cx, k_DrumBase + k_DrumHeight + 0.15f, cz), () =>
            {
                for (int k = 0; k < 16; k++)
                {
                    float a0 = k * 22.5f, a1 = a0 + 22.5f;
                    if (AngleTo((a0 + a1) * 0.5f, k_DomeBreak) < k_DrumCorniceGap)
                        continue;
                    BlockMesh.RingArc(s_Ruins.Pick(), L(cx, k_DrumBase + k_DrumHeight + 0.15f, cz), Vector3.up, Vector3.right,
                        6.35f, 1.5f, 0.3f, a0 + 0.2f, a1 - 0.2f, 3);
                }
            });

            // Cúpula de fiadas, cada uma recuando para dentro; o rombo abre do sudeste e cresce para cima, e o fecho
            // caiu (o céu entra)
            float baseY = k_DrumBase + k_DrumHeight + 0.3f;
            const int courses = 10;
            for (int c = 0; c < courses - 1; c++)
            {
                float lat = (c + 0.5f) * 90f / courses * Mathf.Deg2Rad;
                float radius = k_DomeRadius * Mathf.Cos(lat), y = baseY + k_DomeRadius * Mathf.Sin(lat);
                int cc = c;
                TP("Cupula_Fiada", L(cx, y, cz), () =>
                {
                    int blocks = Mathf.Max(5, Mathf.RoundToInt(2f * Mathf.PI * radius / 1.5f));
                    float step = 360f / blocks, shift = (cc % 2) * step * 0.5f;
                    float gap = DomeGap(cc, courses);
                    for (int k = 0; k < blocks; k++)
                    {
                        float a0 = k * step + shift, a1 = a0 + step, mid = (a0 + a1) * 0.5f;
                        if (AngleTo(mid, k_DomeBreak) < gap + R(0f, 8f))
                            continue;
                        if (cc == courses - 2 && s_Random.NextDouble() < 0.5)
                            continue;
                        BlockMesh.RingArc(s_Ruins.Pick(), L(cx, y, cz), Vector3.up, Vector3.right, radius, 0.85f,
                            k_DomeRadius * 0.16f, a0 + 0.25f, a1 - 0.25f, 2);
                    }
                });
            }

            // Nervuras por cima da cúpula, só do lado que ficou inteiro até o alto
            for (int k = 0; k < 8; k++)
            {
                float ang = k * 45f;
                if (AngleTo(ang, k_DomeBreak) < 120f)
                    continue;
                float r = ang * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Cos(r), 0f, -Mathf.Sin(r));
                Vector3 normal = Vector3.Cross(Vector3.up, dir);
                TP("Cupula_Nervura", L(cx, baseY, cz) + dir * k_DomeRadius, () =>
                    ArquipelagoRuinKit.RichRing(s_Ruins, L(cx, baseY, cz), normal, dir, k_DomeRadius + 0.35f, 0.45f, 0.55f, 0f,
                        R(62f, 76f), s_Random, false, true, L(0f, 0f, 0f).y, 0));
            }
        }

        // ---------- transepto ----------

        static void TempleTransept(System.Func<float, float, float, Vector3> L, float side)
        {
            bool east = side > 0f;
            float inner = side * 8f, outer = side * 19.4f;
            string name = east ? "Transepto_Leste" : "Transepto_Oeste";

            // Paredes do sul e do norte, partidas, com lancetas e uma brecha por onde se passa
            System.Func<float, float, bool> lancets = (u, y) =>
                y > 1.8f && (ArchHole(u, y - 1.8f, 2.4f, 0.45f, 2.2f) || ArchHole(u, y - 1.8f, 8.6f, 0.45f, 2.2f));
            TP(name + "_Parede", L((inner + outer) * 0.5f, 0f, -1.4f), () =>
                TempleWall(L(inner, 0f, -1.4f), L(outer, 0f, -1.4f),
                    east ? Broken(4f, 1.6f, 4f, 6.6f, 0.5f) : Broken(6f, 1.4f, 4.2f, 6.6f, 0.6f), 0.9f, lancets));
            TP(name + "_Parede", L((inner + outer) * 0.5f, 0f, 9.4f), () =>
                TempleWall(L(inner, 0f, 9.4f), L(outer, 0f, 9.4f),
                    east ? Broken(6.5f, 1.4f, 7f, 9.5f, 0.5f) : Broken(7.5f, 1.2f, 2.8f, 5f, 0.6f), 0.9f, lancets));

            // Parede do fundo: portal e rosácea (a do leste caiu e a parede ficou baixa, sem arco por cima da porta)
            TP(name + "_Fundo", L(outer, 0f, 4f), () =>
            {
                System.Func<float, float> gable = east
                    ? Broken(2.8f, 1.2f)
                    : (u => Mathf.Min(8.5f + 3f * (1f - Mathf.Abs(u - 5.4f) / 5.4f), 12f - Mathf.Max(0f, 4f - u) * 1.4f));
                TempleWall(L(outer, 0f, -1.4f), L(outer, 0f, 9.4f), gable, 1.1f,
                    (u, y) => ArchHole(u, y, 5.4f, 1.6f, 2.8f) || (!east && (u - 5.4f) * (u - 5.4f) + (y - 7.2f) * (y - 7.2f) < 2.25f));
            });
            if (!east)
            {
                TP(name + "_Portal", L(outer - 0.65f, 2.8f, 4f), () =>
                    ArquipelagoRuinKit.RichRing(s_Ruins, L(outer - 0.65f, 2.8f, 4f), Vector3.right, Vector3.back, 1.95f, 0.6f,
                        0.45f, 0f, 180f, s_Random, false, false, L(0f, 0f, 0f).y, 0));
                TP(name + "_Rosacea", L(outer, 7.2f, 4f), () =>
                {
                    Rose(L(outer, 7.2f, 4f), Vector3.right, Vector3.back, 1.5f, 1.0f);
                    BlockMesh.RingArc(s_Ruins.Pick(), L(outer - 0.6f, 7.2f, 4f), Vector3.right, Vector3.back, 1.75f, 0.32f,
                        0.25f, 0f, 360f, 32);
                });
            }

            // Contrafortes nas quinas de fora (a quina sudoeste e a nordeste do pódio desabaram)
            if (east)
                TempleButtress(L(outer + 0.6f, -k_Podium, -1.4f), k_Podium + 3.5f, Vector3.right, 1.2f);
            else
                TempleButtress(L(outer - 0.6f, -k_Podium, 9.4f), k_Podium + 7.5f, Vector3.left, 1.2f);

            // Colunas encostadas nas paredes (umas partidas)
            foreach (float u in new[] { 4f, 9f })
            foreach (float z in new[] { -0.5f, 8.5f })
            {
                bool broken = s_Random.NextDouble() < (east ? 0.7 : 0.4);
                float height = broken ? R(1.6f, 3.4f) : 5f;
                Vector3 foot = L(side * (8f + u), 0f, z);
                TP(name + "_Coluna", foot, () => ArquipelagoRuinKit.Column(s_Ruins, foot, height, 0.32f, s_Random, broken));
            }

            if (!east)
                return;

            // A rosácea do leste caiu deitada no pátio, partida, e o arco da porta caiu junto
            Vector3 p = L(25.5f, -k_Podium, 11.5f);
            p.y = LowestGround(p, 1.9f) + 0.42f;
            Vector3 roseNormal = Quaternion.Euler(R(-4f, 4f), 0f, R(-4f, 4f)) * Vector3.up;
            TP("Rosacea_Caida", p, () =>
            {
                BlockMesh.RingArc(s_Ruins.Pick(), p, roseNormal, Vector3.right, 1.5f, 0.32f, 0.9f, 0f, 250f, 26);
                BlockMesh.RingArc(s_Ruins.Pick(), p, roseNormal, Vector3.right, 0.45f, 0.2f, 0.8f, 0f, 360f, 12);
                for (int k = 0; k < 5; k++)
                {
                    float ang = k * 45f * Mathf.Deg2Rad;
                    Vector3 dir = Vector3.ProjectOnPlane(new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)), roseNormal).normalized;
                    BlockMesh.Box(s_Ruins.Pick(), p + dir * 0.95f, new Vector3(0.14f, 0.12f, 0.95f),
                        Quaternion.LookRotation(dir, roseNormal));
                }
            });

            Vector3 arch = L(23.4f, -k_Podium, 5.2f);
            arch.y = LowestGround(arch, 2.2f) + 0.2f;
            TP("Arco_Caido", arch, () =>
                BlockMesh.RingArc(s_Ruins.Pick(),
                    arch - new Vector3(Mathf.Cos(35f * Mathf.Deg2Rad), 0f, -Mathf.Sin(35f * Mathf.Deg2Rad)) * 1.95f,
                    Vector3.up, Vector3.right, 1.95f, 0.6f, 0.45f, 0f, 70f, 6));

            Vector3 origin = L(0f, 0f, 0f);
            for (int k = 0; k < 6; k++)
            {
                Vector3 q = L(R(19f, 26f), -k_Podium, R(-1f, 10f));
                var size = new Vector3(R(0.8f, 1.6f), 0.55f, R(0.5f, 0.8f));
                Quaternion rot = Quaternion.Euler(R(-14f, 14f), R(0f, 360f), R(-14f, 14f));
                if (TempleDistance(q.x - origin.x, q.z - origin.z) < 1f)
                    continue;
                CourtBlock(q, size, rot);
            }
        }

        // ---------- abside e altar ----------

        static void TempleApse(System.Func<float, float, float, Vector3> L, Material glow)
        {
            // Meia-volta de blocos curvos (norte), com a porta no meio, duas lancetas e o lado leste mais baixo
            const float radius = 5.4f, course = 0.62f;
            Vector3 center = L(0f, 0f, 12f);
            TP("Abside_Parede", center + Vector3.forward * radius, () =>
            {
                for (int c = 0; c * course < 8.2f; c++)
                {
                    float ym = c * course + course * 0.5f;
                    const int blocks = 12;
                    float step = 180f / blocks, shift = (c % 2) * step * 0.5f;
                    for (int k = -1; k < blocks; k++)
                    {
                        float a0 = Mathf.Max(180f, 180f + k * step + shift), a1 = Mathf.Min(360f, 180f + (k + 1) * step + shift);
                        if (a1 - a0 < 2f)
                            continue;
                        float mid = (a0 + a1) * 0.5f;
                        float top = 7.6f + 0.6f * Mathf.Sin(mid * 0.11f) - Mathf.Max(0f, mid - 300f) * 0.07f;
                        if (ym > top)
                            continue;
                        if (AngleTo(mid, 270f) < 17f && (ym < 3.2f || ym < 3.2f + 1.6f * Mathf.Cos(Mathf.Clamp01(AngleTo(mid, 270f) / 17f) * Mathf.PI * 0.5f)))
                            continue;   // porta para a escadaria do norte
                        if ((AngleTo(mid, 225f) < 5f || AngleTo(mid, 315f) < 5f) && ym > 2.2f && ym < 5.6f)
                            continue;   // lancetas
                        BlockMesh.RingArc(s_Ruins.Pick(), center + Vector3.up * ym, Vector3.up, Vector3.right, radius, 0.9f,
                            course - 0.05f, a0 + 0.2f, a1 - 0.2f, 2);
                    }
                }
            });

            // Altar: bloco moldurado, a laje de cima, as oferendas de cristal e a luz lilás
            Vector3 altar = L(0f, 0f, 15.2f);
            TP("Altar", altar, () =>
            {
                var crystals = new MeshData();
                BlockMesh.ChamferBox(s_Ruins.Pick(), altar + Vector3.up * 0.15f, new Vector3(3.6f, 0.3f, 1.9f), Quaternion.identity, 0.06f);
                BlockMesh.ChamferBox(s_Ruins.Pick(), altar + Vector3.up * 0.7f, new Vector3(3f, 0.8f, 1.4f), Quaternion.identity, 0.08f);
                BlockMesh.ChamferBox(s_Ruins.Pick(), altar + Vector3.up * 1.2f, new Vector3(3.4f, 0.22f, 1.7f), Quaternion.identity, 0.05f);
                for (int k = 0; k < 7; k++)
                {
                    Vector3 p = altar + new Vector3(R(-1.4f, 1.4f), 1.31f, R(-0.6f, 0.6f));
                    if (k < 4)
                    {
                        float h = R(0.3f, 0.55f);
                        CrystalPoint(crystals, p + Vector3.up * (h * 0.25f), R(0.06f, 0.11f), h, 1f);
                    }
                    else
                        BlockMesh.Prism(s_Ruins.Pick(), p, Vector3.up, 0.12f, 0.08f, 6);
                }

                TempleCrystals(crystals, glow);
                var light = new GameObject("Luz_Oferendas").AddComponent<Light>();
                light.transform.SetParent(s_World, false);
                light.transform.position = altar + Vector3.up * 2f;
                light.type = LightType.Point;
                light.color = new Color(0.72f, 0.5f, 1f);
                light.range = 8f;
                light.intensity = 1.6f;
                light.shadows = LightShadows.None;
            });

            // Duas pilhas de cristal bruto nos degraus da abside, trazidas pelos mineiros
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 foot = L(s * 2.8f, 0f, 14.4f);
                TP("Cristais_Oferenda", foot, () =>
                {
                    var crystals = new MeshData();
                    CrystalHeap(crystals, foot, 0.7f);
                    TempleCrystals(crystals, glow);
                });
            }
        }

        // Monte de cristais lilás de tamanhos variados (de pé, um pouco espalhados)
        static void CrystalHeap(MeshData mesh, Vector3 foot, float spread)
        {
            for (int k = 0; k < 6; k++)
            {
                Vector3 p = foot + new Vector3(R(-spread, spread), 0f, R(-spread, spread));
                float h = k == 0 ? R(0.8f, 1.1f) : R(0.3f, 0.7f);
                CrystalPoint(mesh, p + Vector3.up * (h * 0.25f), h * 0.18f, h, 1f);
            }
        }

        // ---------- escombros da cúpula e da abóbada ----------

        // Fora do pedestal do guardião (oitavado de 4,2 m em volta do cruzeiro)
        static Vector2 OffPedestal(Vector2 p)
        {
            var c = new Vector2(k_TempleCrossing.x, k_TempleCrossing.y + 0.3f);
            Vector2 rel = p - c;
            return rel.magnitude < 4.7f ? c + rel.normalized * 4.9f : p;
        }

        static void TempleRubble(System.Func<float, float, float, Vector3> L)
        {
            // Embaixo do rombo da cúpula (sudeste do cruzeiro), fora do pedestal; cada bloco uma peça, assentado no piso
            for (int k = 0; k < 16; k++)
            {
                Vector2 p = OffPedestal(new Vector2(R(1.5f, 5.2f), R(-1.2f, 2.2f)));
                float size = R(0.6f, 1.3f);
                var dims = new Vector3(size * 1.4f, size * 0.6f, size);
                Quaternion rot = Quaternion.Euler(R(-20f, 20f), R(0f, 360f), R(-20f, 20f));
                Vector3 foot = L(p.x, 0f, p.y);
                TP("Escombro", foot, () => RestBlock(foot, dims, rot));
            }

            // Pedaços curvos das fiadas da cúpula, deitados no piso
            for (int k = 0; k < 3; k++)
            {
                Vector2 p = OffPedestal(new Vector2(R(2.5f, 5f), R(-1.5f, 1.5f) + (k == 2 ? -6f : 0f)));
                float a0 = R(0f, 360f), sweep = R(28f, 48f), mid = (a0 + a0 + sweep) * 0.5f * Mathf.Deg2Rad;
                Vector3 foot = L(p.x, 0f, p.y);
                Vector3 center = foot - new Vector3(Mathf.Cos(mid), 0f, -Mathf.Sin(mid)) * 2.4f + Vector3.up * 0.32f;
                TP("Escombro_Cupula", foot, () =>
                    BlockMesh.RingArc(s_Ruins.Pick(), center, Vector3.up, Vector3.right, 2.4f, 0.8f, 0.7f, a0, a0 + sweep, 3));
            }

            // Tramo caído da nave: aduelas da abóbada e da arcada no chão do primeiro tramo
            for (int k = 0; k < 14; k++)
            {
                Vector3 p = L(R(-6f, 4f), 0f, R(-20f, -17f));
                if (Mathf.Abs(p.x - L(0f, 0f, 0f).x) < 1.2f && k % 2 == 0)
                    p.x += 2.5f;   // deixa o meio passável
                var dims = new Vector3(R(0.8f, 1.6f), 0.55f, R(0.5f, 0.9f));
                Quaternion rot = Quaternion.Euler(R(-16f, 16f), R(0f, 360f), R(-16f, 16f));
                TP("Escombro", p, () => RestBlock(p, dims, rot));
            }

            Vector3 drumsA = L(-5.5f, 0f, -14.5f), drumsB = L(5.6f, 0f, -10.3f);
            TP("Tambores_Caidos", drumsA, () =>
                ArquipelagoRuinKit.FallenDrums(s_Ruins, drumsA, Quaternion.Euler(0f, 70f, 0f), 0.5f, s_Random));
            TP("Tambores_Caidos", drumsB, () =>
                ArquipelagoRuinKit.FallenDrums(s_Ruins, drumsB, Quaternion.Euler(0f, -20f, 0f), 0.5f, s_Random));
        }

        // ---------- pedestal e guardião ----------

        static void GuardianPedestal(System.Func<float, float, float, Vector3> L, Material glow)
        {
            Vector3 c = L(k_TempleCrossing.x, 0f, k_TempleCrossing.y + 0.3f);
            BlockMesh.Prism(s_Ruins.Pick(), c, Vector3.up, 0.5f, 4.2f, 8, 22.5f);
            BlockMesh.Prism(s_Ruins.Pick(), c + Vector3.up * 0.5f, Vector3.up, 0.5f, 3.6f, 8, 22.5f);
            // Plinto moldurado (soco, corpo e cornija), comprido para caber o manto que se arrasta atrás
            BlockMesh.ChamferBox(s_Ruins.Pick(), c + Vector3.up * 1.15f, new Vector3(5.2f, 0.3f, 6.6f), Quaternion.identity, 0.06f);
            BlockMesh.ChamferBox(s_Ruins.Pick(), c + Vector3.up * 1.65f, new Vector3(4.8f, 0.7f, 6.2f), Quaternion.identity, 0.08f);
            BlockMesh.ChamferBox(s_Ruins.Pick(), c + Vector3.up * 2.12f, new Vector3(5.1f, 0.26f, 6.5f), Quaternion.identity, 0.05f);

            // Faixa de runas acesas no corpo do plinto e cristais de oferenda nos degraus
            var runes = new MeshData();
            var random = s_Random;
            foreach (float s in new[] { -1f, 1f })
            {
                for (float u = -2.6f; u <= 2.6f; u += 0.65f)
                    Glyph(runes, c + new Vector3(u * 0.85f, 1.65f, s * 3.11f), Vector3.forward * s, random);
                for (float u = -2.2f; u <= 2.2f; u += 0.65f)
                    Glyph(runes, c + new Vector3(s * 2.41f, 1.65f, u), Vector3.right * s, random);
            }

            for (int k = 0; k < 8; k++)
            {
                float ang = (k * 45f + 22.5f) * Mathf.Deg2Rad;
                Vector3 p = c + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * 3.85f + Vector3.up * 0.5f;
                if (k % 2 == 0)
                    CrystalHeap(runes, p, 0.25f);
                else
                    BlockMesh.Prism(s_Ruins.Pick(), p, Vector3.up, 0.14f, 0.1f, 6);
            }

            TempleCrystals(runes, glow);
        }

        // Runa de Kairós (a da ponte do Arquipélago): um traço de base e dois ou três traços sorteados, numa face
        static void Glyph(MeshData mesh, Vector3 center, Vector3 normal, System.Random random)
        {
            Vector3 right = Vector3.Cross(Vector3.up, normal);
            Quaternion q = Quaternion.LookRotation(normal);
            Vector3 c = center + normal * 0.015f;
            BlockMesh.Box(mesh, c + Vector3.down * 0.16f, new Vector3(0.36f, 0.05f, 0.03f), q);
            int strokes = 2 + random.Next(2);
            for (int k = 0; k < strokes; k++)
            {
                float ox = (random.Next(3) - 1) * 0.12f;
                bool vertical = random.NextDouble() < 0.6;
                BlockMesh.Box(mesh, c + right * ox + Vector3.up * (vertical ? 0.02f : random.Next(2) * 0.14f - 0.04f),
                    vertical ? new Vector3(0.05f, 0.3f, 0.03f) : new Vector3(0.24f, 0.05f, 0.03f), q);
            }
        }

        // Guardião ajoelhado (modelo do Blender) no pedestal, de frente para a nave; a luz lilás da ampulheta
        static void PlaceGuardian(System.Func<float, float, float, Vector3> L)
        {
            var materials = new Dictionary<string, Material>
            {
                ["MAT_Pedra"] = s_Stone.StoneTones[Mathf.Min(1, s_Stone.StoneTones.Length - 1)],
                ["MAT_Musgo"] = s_Stone.Moss,
                ["MAT_Sombra"] = s_Stone.Shadow,
                ["MAT_Runa"] = CrystalMaterial(),
                ["MAT_Cristal"] = CrystalMaterial(),
                ["MAT_Areia"] = CrystalMaterial(),
            };
            var root = new GameObject("Templo_Guardiao").transform;
            root.SetParent(s_World, false);
            Vector3 foot = L(k_TempleCrossing.x, 2.25f, k_TempleCrossing.y + 0.3f);
            GameObject statue = PlaceModel("PR_Guardiao_Ajoelhado", foot, Quaternion.Euler(0f, 180f, 0f), 1f, root,
                materials, true);
            if (statue)
                ManualAdjustmentsTool.Register(statue, "PR_Guardiao_Ajoelhado");

            var light = new GameObject("Luz_Ampulheta").AddComponent<Light>();
            light.transform.SetParent(root, false);
            light.transform.position = foot + new Vector3(0f, 8.2f, -0.36f);
            light.type = LightType.Point;
            light.color = new Color(0.72f, 0.5f, 1f);
            light.range = 16f;
            light.intensity = 2.4f;
            light.shadows = LightShadows.None;
        }

        // ---------- objetivo da sala: a ampulheta ----------

        // Sala 6: a ampulheta do guardião (HourglassObjective). Procura o guardião já com os ajustes manuais aplicados
        // (pode ter sido movido): o pedestal é o pé dele no chão do pódio e o meio da ampulheta é o centro do vidro. Sem
        // o modelo, o pedestal fica no cruzeiro.
        static void AttachTempleObjective(Arena a, RoomManager room)
        {
            if (a.Number != 6)
                return;
            var objective = room.gameObject.AddComponent<HourglassObjective>();
            Transform root = s_World.Find("Templo_Guardiao");
            Transform statue = null;
            foreach (Transform t in s_World.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("PR_Guardiao_Ajoelhado"))
                {
                    statue = t;
                    break;
                }

            var glass = new List<Renderer>();
            if (statue)
                foreach (Renderer renderer in statue.GetComponentsInChildren<Renderer>(true))
                    if (renderer.name.StartsWith("Ampulheta") || renderer.name.StartsWith("Areia"))
                        glass.Add(renderer);
            objective.Glass = glass.ToArray();

            Vector3 foot = statue ? statue.position : Spot(a, k_TempleCrossing.x, k_TempleCrossing.y + 0.3f, 2.25f);
            var pedestal = new GameObject("Ampulheta_Pedestal").transform;
            pedestal.SetParent(room.transform, false);
            pedestal.position = foot + Vector3.down * 2.25f;
            objective.Pedestal = pedestal;

            var center = new GameObject("Ampulheta_Centro").transform;
            center.SetParent(room.transform, false);
            Bounds bounds = default;
            for (int i = 0; i < glass.Count; i++)
            {
                if (i == 0)
                    bounds = glass[i].bounds;
                else
                    bounds.Encapsulate(glass[i].bounds);
            }
            center.position = glass.Count > 0 ? bounds.center : foot + new Vector3(0f, 8.2f, -0.36f);
            objective.Center = center;
            objective.Glow = root ? root.GetComponentInChildren<Light>(true) : null;

            // O Golem também entra aqui (pedido do usuário em 2026-11-25), antes do MinArena dele
            GolemDefinition golem = CombatAssetsBuilder.Golem;
            objective.Extra = golem
                ? new[] { new CombatBalance.SpawnWeight { Enemy = golem, Weight = 1.5f } }
                : new CombatBalance.SpawnWeight[0];
            if (glass.Count == 0)
                Debug.LogWarning("[Ícaro] Templo dos Mineiros: o vidro da ampulheta não foi achado no guardião.");
        }

        // ---------- vagoneta dos mineiros ----------

        // Trilhos do portal do transepto leste até perto do cruzeiro e uma vagoneta carregada de cristal, parada
        static void MineCart(System.Func<float, float, float, Vector3> L, Material alloy, Material glow)
        {
            const float z = 4f, gauge = 0.45f;
            TP("Trilhos", L(14.1f, 0f, z), () =>
            {
                var iron = new MeshData();
                for (float x = 9.2f; x < 19f; x += 0.8f)
                    BlockMesh.ChamferBox(s_Ruins.Pick(), L(x, 0.06f, z), new Vector3(0.3f, 0.12f, 1.5f),
                        Quaternion.Euler(0f, R(-3f, 3f), 0f), 0.03f);
                foreach (float s in new[] { -1f, 1f })
                    BlockMesh.Box(iron, L(14.1f, 0.17f, z + s * gauge), new Vector3(9.8f, 0.1f, 0.08f), Quaternion.identity);
                GridSceneKit.CreateObject(s_Prefix + "_Templo_Trilhos_Ferro", "Ferro", iron, alloy, s_World, true);
            });

            // Caçamba com as bordas de ferro, quatro rodas e a carga de cristal
            Vector3 cart = L(12.4f, 0f, z);
            TP("Vagoneta", cart, () =>
            {
                var iron = new MeshData();
                var crystals = new MeshData();
                Quaternion yaw = Quaternion.Euler(0f, 4f, 0f);
                BlockMesh.ChamferBox(iron, cart + Vector3.up * 0.55f, new Vector3(1.9f, 0.12f, 1.1f), yaw, 0.02f);
                foreach (float s in new[] { -1f, 1f })
                {
                    BlockMesh.ChamferBox(iron, cart + yaw * new Vector3(0f, 0.95f, s * 0.56f), new Vector3(2f, 0.8f, 0.08f),
                        yaw * Quaternion.Euler(s * 8f, 0f, 0f), 0.02f);
                    BlockMesh.ChamferBox(iron, cart + yaw * new Vector3(s * 0.98f, 0.95f, 0f), new Vector3(0.08f, 0.8f, 1.2f),
                        yaw * Quaternion.Euler(0f, 0f, -s * 8f), 0.02f);
                    foreach (float w in new[] { -1f, 1f })
                        BlockMesh.Prism(iron, cart + yaw * new Vector3(w * 0.6f, 0.3f, s * (gauge + 0.07f)) - yaw * Vector3.forward * 0.06f,
                            yaw * Vector3.forward * s, 0.1f, 0.24f, 10);
                    // Eixo: liga as rodas à caçamba
                    BlockMesh.Box(iron, cart + yaw * new Vector3(s * 0.6f, 0.3f, 0f), new Vector3(0.08f, 0.08f, 1.15f), yaw);
                    BlockMesh.Box(iron, cart + yaw * new Vector3(s * 0.6f, 0.42f, 0f), new Vector3(0.12f, 0.2f, 0.6f), yaw);
                }

                for (int k = 0; k < 7; k++)
                {
                    Vector3 p = cart + yaw * new Vector3(R(-0.7f, 0.7f), 0.62f, R(-0.35f, 0.35f));
                    float h = R(0.35f, 0.75f);
                    CrystalPoint(crystals, p + Vector3.up * (h * 0.25f), h * 0.2f, h, 1f);
                }

                GridSceneKit.CreateObject(s_Prefix + "_Templo_Vagoneta_Ferro", "Ferro", iron, alloy, s_World, true);
                TempleCrystals(crystals, glow);
            });

            // Uma picareta largada no chão
            Vector3 pick = L(16.8f, 0f, z + 1.6f);
            TP("Picareta", pick, () =>
            {
                var iron = new MeshData();
                Beam(iron, pick + Vector3.up * 0.05f, pick + new Vector3(1f, 0.05f, 0.35f), 0.05f);
                BlockMesh.ChamferBox(iron, pick + new Vector3(1f, 0.05f, 0.35f), new Vector3(0.1f, 0.08f, 0.7f),
                    Quaternion.Euler(0f, -19f, 0f), 0.02f);
                GridSceneKit.CreateObject(s_Prefix + "_Templo_Picareta_Ferro", "Ferro", iron, alloy, s_World, true);
            });
        }
    }
}
