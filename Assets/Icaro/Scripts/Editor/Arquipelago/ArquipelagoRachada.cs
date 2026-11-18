using UnityEngine;
using MeshData = Icaro.EditorTools.GridSceneKit.MeshData;

namespace Icaro.EditorTools
{
    // Ilha Rachada (sala 11): a ilha partida em três pedaços por três fendas que saem de um poço no meio até o mar,
    // cada pedaço numa altura (o sul, por onde se chega, a 3 m; o leste a 4,5 m; o oeste a 6 m). Pontes de rocha
    // naturais atravessam as fendas (uma em cada fenda, a do oeste com duas) e uma torre tombada liga o leste ao
    // oeste por cima da fenda do norte. Nas beiras de cada fenda, o chão levantado em lascas de rocha (a ilha
    // "abrindo"); em cima dos pedaços, ruínas tortas (muros inclinados, colunas tombando, um pórtico partido).
    public static partial class ArquipelagoBuilder
    {
        // Ângulos das três fendas (graus, 0 = leste, 90 = norte), raio do poço do meio e alturas dos três pedaços
        // (pedaço entre a fenda i e a i+1: 0 = sul, 1 = leste, 2 = oeste)
        static readonly float[] k_RachadaCracks = { 100f, 220f, 335f };
        const float k_RachadaPit = 7f;   // células (era 3,5, depois 5)
        static readonly float[] k_RachadaHeights = { 3f, 4.5f, 6f };

        // Meia largura da fenda (células) a 'r' células do meio (pedidos do usuário em 2026-11-17: 1,6 célula a mais,
        // os pedaços quase se encostavam; depois mais 2 células, ~19 m de fenda, o vão ainda era curto)
        static float RachadaCrackHalf(int crack, float r) =>
            4.75f + 0.35f * Mathf.Sin(r * 0.55f + crack * 2.1f) + 0.25f * Mathf.Sin(r * 1.7f + crack) +
            Mathf.Max(0f, 0.6f - r * 0.05f);

        // Pedaço da célula pelo ângulo em volta do meio
        static int RachadaPiece(float angle)
        {
            angle = Mathf.Repeat(angle, 360f);
            if (angle >= k_RachadaCracks[1] && angle < k_RachadaCracks[2])
                return 0;   // sul
            if (angle >= k_RachadaCracks[2] || angle < k_RachadaCracks[0])
                return 1;   // leste
            return 2;       // oeste
        }

        static void ShapeRachada()
        {
            Island island = k_Islands[k_Rachada];
            for (int x = 0; x < k_SizeX; x++)
            for (int z = 0; z < k_SizeZ; z++)
            {
                if (s_Island[x, z] != k_Rachada + 1)
                    continue;
                Vector2 d = new Vector2(x + 0.5f, z + 0.5f) - island.Center;
                float r = d.magnitude;
                float angle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
                bool crack = r < k_RachadaPit + 0.6f * Mathf.Sin(angle * 0.05f);
                for (int i = 0; i < k_RachadaCracks.Length && !crack; i++)
                {
                    float a = k_RachadaCracks[i] * Mathf.Deg2Rad;
                    var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    float along = Vector2.Dot(d, dir);
                    if (along <= 0f)
                        continue;
                    // A fenda serpenteia um pouco
                    float wiggle = 0.9f * Mathf.Sin(along * 0.23f + i * 1.3f);
                    float off = Mathf.Abs(dir.x * d.y - dir.y * d.x - wiggle);
                    crack = off < RachadaCrackHalf(i, along);
                }

                // A fenda fica com a ilha (o gatilho da sala e o NavMesh a cobrem), mas sem chão
                s_Height[x, z] = crack ? k_SeaBed : k_RachadaHeights[RachadaPiece(angle)];
            }

            Vector3 c = CellToWorld(island.Center, 0f);
            Reserve(c, new Vector2(k_RachadaPit * k_Cell + 3f, k_RachadaPit * k_Cell + 3f), 0f);
        }

        // Ponto no meio da fenda 'crack' a 'r' células do centro (no chão do mar) e a direção atravessada
        static (Vector3 middle, Vector3 across) RachadaCrackPoint(int crack, float r)
        {
            Island island = k_Islands[k_Rachada];
            float a = k_RachadaCracks[crack] * Mathf.Deg2Rad;
            var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            var normal = new Vector2(-dir.y, dir.x);
            float wiggle = 0.9f * Mathf.Sin(r * 0.23f + crack * 1.3f);
            Vector2 cell = island.Center + dir * r + normal * wiggle;
            return (CellToWorld(cell, 0f), new Vector3(normal.x, 0f, normal.y));
        }

        // Primeiro chão firme a partir de 'from' andando em 'dir' (metros), na altura da célula
        static Vector3 FirstGround(Vector3 from, Vector3 dir, float maxDistance = 20f)
        {
            dir.y = 0f;
            dir.Normalize();
            for (float s = 0f; s < maxDistance; s += 0.25f)
            {
                Vector3 p = from + dir * s;
                int x = Mathf.FloorToInt(p.x / k_Cell), z = Mathf.FloorToInt(p.z / k_Cell);
                if (IsLand(x, z))
                    return new Vector3(p.x, HeightAt(x, z), p.z) + dir * 1.2f;
            }

            return from + dir * maxDistance;
        }

        static void BuildRachada(RuinMesh mesh, RuinMesh rocks)
        {
            var random = new System.Random(2121);
            float R(float min, float max) => min + (float)random.NextDouble() * (max - min);
            Island island = k_Islands[k_Rachada];
            Vector3 center = CellToWorld(island.Center, 0f);

            // ---- pontes de rocha naturais: uma em cada fenda (a do oeste-sul com duas) ----
            (int crack, float r)[] arches = { (1, 11f), (1, 22f), (2, 15f) };
            foreach ((int crack, float r) in arches)
            {
                (Vector3 middle, Vector3 across) = RachadaCrackPoint(crack, r);
                Vector3 a = FirstGround(middle, -across), b = FirstGround(middle, across);
                RockBridge(rocks, a, b, random);
                s_ConnectionPoints.AddRange(new[] { a, b });
            }

            // ---- a torre tombada por cima da fenda do norte, do leste (4,5 m) ao oeste (6 m) ----
            {
                (Vector3 middle, Vector3 across) = RachadaCrackPoint(0, 16f);
                Vector3 a = FirstGround(middle, across), b = FirstGround(middle, -across);
                if (a.y > b.y)
                    (a, b) = (b, a);
                FallenTower(mesh, a, b, random);
                s_ConnectionPoints.AddRange(new[] { a, b });
                // A base partida da torre no pedaço de baixo, de onde ela caiu
                Vector3 back = (a - b);
                back.y = 0f;
                back.Normalize();
                Vector3 foot = a + back * 5f;
                foot.y = a.y;
                for (int k = 0; k < 3; k++)
                {
                    float h = R(1.5f, 3.5f);
                    float angle = k * 120f + R(-20f, 20f);
                    Vector3 p = foot + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * 2.6f;
                    BlockMesh.ChamferBox(mesh.Pick(), p + Vector3.up * (h * 0.5f - 0.2f), new Vector3(2.4f, h + 0.4f, 1.6f),
                        Quaternion.Euler(0f, angle, R(-4f, 4f)), 0.15f);
                }

                Reserve(foot, new Vector2(4.5f, 4.5f), 0f);
            }

            // ---- beiras das fendas levantadas em lascas (a ilha abrindo) ----
            for (int crack = 0; crack < k_RachadaCracks.Length; crack++)
            {
                for (float r = 8f; r < 33f; r += R(3.2f, 4.6f))
                {
                    (Vector3 middle, Vector3 across) = RachadaCrackPoint(crack, r);
                    foreach (float s in new[] { -1f, 1f })
                    {
                        if (random.NextDouble() < 0.35)
                            continue;
                        Vector3 edge = FirstGround(middle, across * s, 16f);
                        if (Vector3.Distance(new Vector3(edge.x, 0f, edge.z), middle) > 14.5f)
                            continue;
                        if (s_ConnectionPoints.Exists(q => Vector3.Distance(new Vector3(q.x, 0f, q.z),
                                new Vector3(edge.x, 0f, edge.z)) < 5f))
                            continue;
                        // Lasca inclinada para fora da fenda, enterrada na beira
                        Vector3 tiltAxis = Vector3.Cross(Vector3.up, across * s);
                        Quaternion tilt = Quaternion.AngleAxis(R(18f, 32f), tiltAxis) *
                                          Quaternion.LookRotation(tiltAxis, Vector3.up);
                        Vector3 p = edge - across * s * 0.6f + Vector3.up * 0.1f;
                        BlockMesh.ChamferBox(rocks.Pick(), p, new Vector3(R(2.5f, 4f), R(0.9f, 1.6f), R(1.4f, 2.2f)),
                            tilt, 0.25f);
                    }
                }
            }

            // ---- ruínas tortas em cada pedaço ----
            // (pedaço, ângulo em volta do meio, raio em células, tipo)
            (int piece, float angle, float r, int kind)[] pieces =
            {
                (0, 255f, 14f, 0), (0, 300f, 22f, 1), (0, 280f, 8f, 2), (0, 240f, 24f, 3),
                (1, 15f, 12f, 1), (1, 50f, 20f, 0), (1, 62f, 10f, 3), (1, 355f, 24f, 2),
                (2, 150f, 12f, 4), (2, 185f, 22f, 1), (2, 130f, 23f, 0), (2, 172f, 10f, 3),
            };
            foreach ((int piece, float angle, float r, int kind) in pieces)
            {
                float a = angle * Mathf.Deg2Rad;
                Vector2 cell = island.Center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                int cx = Mathf.FloorToInt(cell.x), cz = Mathf.FloorToInt(cell.y);
                if (!IsLand(cx, cz) || !Interior(cx, cz, 2))
                    continue;
                Vector3 p = CellToWorld(cell, HeightAt(cx, cz));
                if (NearConnection(p))
                    continue;
                // A inclinação segue o pedaço: tudo tomba para longe do meio (a ilha abrindo)
                Vector3 outward = (p - center);
                outward.y = 0f;
                outward.Normalize();
                Vector3 axis = Vector3.Cross(Vector3.up, outward);
                Quaternion lean = Quaternion.AngleAxis(R(5f, 11f), axis);
                Quaternion yaw = Quaternion.LookRotation(axis, Vector3.up);
                switch (kind)
                {
                    case 0: // muro inclinado
                        ArquipelagoRuinKit.AshlarWall(mesh, p, lean * yaw, R(6f, 9f), R(2.8f, 4.2f), 1.1f, random);
                        Reserve(p, new Vector2(5f, 1.5f), yaw.eulerAngles.y);
                        break;
                    case 1: // duas colunas tombando para fora e uma caída
                        foreach (float s in new[] { -2.6f, 2.6f })
                        {
                            Vector3 foot = p + axis * s;
                            BlockMesh.Prism(mesh.Pick(), foot - Vector3.up * 0.3f, lean * Vector3.up,
                                R(3f, 5.5f), 0.8f, 8, 22.5f);
                            BlockMesh.Prism(mesh.Pick(), foot - Vector3.up * 0.3f, Vector3.up, 0.8f, 1.15f, 8, 22.5f);
                        }

                        ArquipelagoRuinKit.FallenDrums(mesh, p + outward * 3f, yaw, 0.8f, random);
                        Reserve(p, new Vector2(4.5f, 4f), yaw.eulerAngles.y);
                        break;
                    case 2: // pilha de blocos
                        BlockMesh.ChamferBox(mesh.Pick(), p + Vector3.up * 0.9f, new Vector3(2.6f, 1.8f, 2.2f),
                            lean * yaw, 0.2f);
                        BlockMesh.ChamferBox(mesh.Pick(), p + Vector3.up * 2.3f + axis * 0.4f, new Vector3(1.7f, 1.2f, 1.6f),
                            lean * yaw * Quaternion.Euler(0f, 25f, 0f), 0.15f);
                        Reserve(p, new Vector2(2.5f, 2.5f), 0f);
                        break;
                    case 3: // pedra de rocha saindo do chão (o fundo da ilha empurrado para cima)
                        ArquipelagoRuinKit.IrregularRock(rocks, p + Vector3.up * 0.6f, R(2.2f, 3.4f), random);
                        Reserve(p, new Vector2(3f, 3f), 0f);
                        break;
                    default: // pórtico partido: dois pilares e a verga caída de um lado
                        foreach (float s in new[] { -3f, 3f })
                            ArquipelagoRuinKit.Pillar(mesh.Pick(), p + axis * s + Vector3.up * 2.2f,
                                new Vector2(1.4f, 1.4f), s < 0f ? 4.8f : 3.2f, lean * yaw, 0.12f);
                        BlockMesh.ChamferBox(mesh.Pick(), p + axis * -1f + Vector3.up * 3.5f + outward * 0.3f,
                            new Vector3(5.5f, 1f, 1.2f), lean * yaw * Quaternion.Euler(0f, 0f, 24f), 0.12f);
                        Reserve(p, new Vector2(4.5f, 2f), yaw.eulerAngles.y);
                        break;
                }
            }

            // Pontos de spawn no alto de cada pedaço (as células cuidam do resto)
            AddSpawn(6, CellToWorld(island.Center + new Vector2(-14f, 6f), k_RachadaHeights[2]));
            AddSpawn(6, CellToWorld(island.Center + new Vector2(16f, 4f), k_RachadaHeights[1]));
        }

        // Ponte de rocha natural entre 'a' e 'b' (pontos no chão das duas beiras): tabuleiro de rocha que afina no
        // meio e engrossa nas pontas, com o topo liso (andável) e o fundo irregular, e pingos de rocha embaixo
        static void RockBridge(RuinMesh rocks, Vector3 a, Vector3 b, System.Random random) =>
            AutoPiece("Ponte_Rocha", (a + b) * 0.5f, () => RockBridgeBody(rocks, a, b, random));

        static void RockBridgeBody(RuinMesh rocks, Vector3 a, Vector3 b, System.Random random)
        {
            float R(float min, float max) => min + (float)random.NextDouble() * (max - min);
            Vector3 span = b - a;
            Vector3 flat = new Vector3(span.x, 0f, span.z);
            float length = flat.magnitude;
            Quaternion rotation = Quaternion.LookRotation(span.normalized, Vector3.up);
            // Topo: uma laje inclinada de ponta a ponta (entra 1,5 m em cada beira)
            Vector3 a0 = a - flat.normalized * 1.5f, b0 = b + flat.normalized * 1.5f;
            Slope(rocks.Pick(), a0, b0, 4.6f);
            // Corpo: três blocos que engrossam para as pontas
            for (int k = 0; k < 3; k++)
            {
                float t = (k + 0.5f) / 3f;
                Vector3 p = Vector3.Lerp(a0, b0, t);
                float thick = k == 1 ? R(1.6f, 2.2f) : R(3f, 4.5f);
                BlockMesh.ChamferBox(rocks.Pick(), p - rotation * Vector3.up * (thick * 0.5f + 0.6f),
                    new Vector3(R(4.2f, 5f), thick, (length + 3f) / 3f + 0.6f),
                    rotation * Quaternion.Euler(R(-4f, 4f), R(-6f, 6f), R(-5f, 5f)), 0.5f);
            }

            // Pingos de rocha embaixo do meio
            for (int k = 0; k < 2; k++)
            {
                Vector3 p = Vector3.Lerp(a0, b0, R(0.35f, 0.65f)) - Vector3.up * R(2.6f, 3.4f);
                BlockMesh.ChamferBox(rocks.Pick(), p, new Vector3(R(1f, 1.6f), R(1.4f, 2.4f), R(1f, 1.6f)),
                    Quaternion.Euler(R(-10f, 10f), R(0f, 90f), R(-10f, 10f)), 0.3f);
            }

            s_Crossings.Add((a, b));
        }
    }
}
