using UnityEngine;
using MeshData = Icaro.EditorTools.GridSceneKit.MeshData;

namespace Icaro.EditorTools
{
    // Santuário dos Guardiões (sala 14): um claustro quadrado em volta de uma bacia inundada (funda). Corredores
    // cobertos nos quatro lados (colunata do lado da bacia, muro de fundo com portas no meio de cada lado) e, em
    // cima deles, um terraço contínuo com guarda-corpo (escadas por fora, nos lados sul e norte). Duas pontes cruzam
    // a bacia do sul ao norte até um pódio no meio, onde um anel em pé gira devagar (o ensaio do portal, meio
    // enterrado no pódio: passa-se por dentro dele); quatro guardiões encapuzados afundados nos cantos da bacia.
    // Fora do claustro, anéis menores em pé girando (os do sul e do norte servem de portal da entrada e da saída),
    // pedestais com estátuas partidas, muros baixos e tambores caídos de cobertura.
    // Coordenadas locais em metros a partir do meio da ilha (x para leste, z para o norte).
    public static partial class ArquipelagoBuilder
    {
        const float k_BasinHalf = 24f;                 // a bacia: quadrado de 48 m
        const float k_CloisterIn = 25.5f, k_CloisterOut = 34f, k_CloisterTop = 6f;

        static Vector3 SantuarioCenter => CellToWorld(k_Islands[k_Santuario].Center, k_Islands[k_Santuario].Height);

        static Vector3 SL(float x, float y, float z) =>
            new Vector3(SantuarioCenter.x + x, y, SantuarioCenter.z + z);

        static float SantuarioMoss(Vector3 p)
        {
            // O terraço de cima mais limpo; o chão do claustro e as pontes com mais musgo perto da água
            float low = Mathf.InverseLerp(5f, 1f, p.y);
            return 0.3f + low * 0.25f + (MossNoise(p) - 0.5f) * 1.1f;
        }

        static void ShapeSantuario()
        {
            Vector2 c = k_Islands[k_Santuario].Center;
            int half = Mathf.RoundToInt(k_BasinHalf / k_Cell);
            for (int x = Mathf.RoundToInt(c.x) - half; x < Mathf.RoundToInt(c.x) + half; x++)
            for (int z = Mathf.RoundToInt(c.y) - half; z < Mathf.RoundToInt(c.y) + half; z++)
            {
                if (s_Island[x, z] == k_Santuario + 1)
                    s_Height[x, z] = k_SeaBed;
            }

            Reserve(CellToWorld(c, 0f), new Vector2(k_BasinHalf, k_BasinHalf), 0f);
        }

        static void BuildSantuario(RuinMesh mesh, Transform parent)
        {
            var random = new System.Random(2323);
            float R(float min, float max) => min + (float)random.NextDouble() * (max - min);
            float ground = k_Islands[k_Santuario].Height;
            AddCalmWater("Agua_Parada_Santuario", parent, SL(0f, 0f, 0f), new Vector2(k_BasinHalf * 2f, k_BasinHalf * 2f),
                1.5f);

            // ---- a bacia: paredes de cantaria, o pódio do meio e as pontes ----
            float top = ground + 0.05f;
            foreach (float s in new[] { -1f, 1f })
            {
                // Paredes norte/sul (com a abertura das pontes) e leste/oeste, 0,3 m para dentro da beira
                foreach ((float x0, float x1) in new[] { (-k_BasinHalf, -2.2f), (2.2f, k_BasinHalf) })
                    BlockMesh.ChamferBox(mesh.Pick(), SL((x0 + x1) * 0.5f, (top + k_SeaBed) * 0.5f, s * (k_BasinHalf - 0.3f)),
                        new Vector3(x1 - x0, top - k_SeaBed, 0.6f), Quaternion.identity, 0.06f);
                BlockMesh.ChamferBox(mesh.Pick(), SL(s * (k_BasinHalf - 0.3f), (top + k_SeaBed) * 0.5f, 0f),
                    new Vector3(0.6f, top - k_SeaBed, 2f * k_BasinHalf - 1.2f), Quaternion.identity, 0.06f);
            }

            const float plinthTop = 2.18f, deckTop = 2.12f;
            Vector3 plinth = SL(0f, 0f, 0f);
            BlockMesh.Prism(mesh.Pick(), new Vector3(plinth.x, k_SeaBed, plinth.z), Vector3.up, plinthTop - k_SeaBed, 7f, 8,
                22.5f);
            BlockMesh.Prism(mesh.Pick(), new Vector3(plinth.x, plinthTop - 0.5f, plinth.z), Vector3.up, 0.42f, 7.4f, 8, 22.5f);
            float apothem = 7f * Mathf.Cos(22.5f * Mathf.Deg2Rad);
            foreach (float s in new[] { -1f, 1f })
            {
                // Ponte do pódio até a beira (tabuleiro, pilares até o fundo e guarda-corpo com falhas)
                Vector3 a = SL(0f, deckTop, s * (apothem - 0.4f)), b = SL(0f, deckTop, s * (k_BasinHalf - 0.1f));
                Vector3 m = (a + b) * 0.5f;
                float length = Vector3.Distance(a, b);
                BlockMesh.ChamferBox(mesh.Pick(), m - Vector3.up * 0.4f, new Vector3(4f, 0.8f, length), Quaternion.identity, 0.1f);
                for (float d = 4f; d < length - 2f; d += 5.5f)
                {
                    Vector3 pier = a + (b - a).normalized * d;
                    BlockMesh.ChamferBox(mesh.Pick(), new Vector3(pier.x, (k_SeaBed + deckTop - 0.8f) * 0.5f, pier.z),
                        new Vector3(2.6f, deckTop - 0.8f - k_SeaBed, 1.6f), Quaternion.identity, 0.12f);
                }

                foreach (float side in new[] { -1f, 1f })
                    Railing(mesh, a + Vector3.right * (side * 1.75f), b + Vector3.right * (side * 1.75f), random, 0.3f);
                s_ConnectionPoints.AddRange(new[] { a, b });
            }

            Reserve(plinth, new Vector2(8f, 8f), 0f);
            AddSpawn(4, SL(3.5f, plinthTop, 3.5f));

            // O anel do meio, meio enterrado no pódio (passa-se por dentro dele), girando devagar em volta do eixo
            // sul-norte; a parte de baixo gira dentro do pódio (sem colisão: é cenário)
            RotatingRing(parent, "Santuario_Meio", SL(0f, plinthTop + 7.2f, 0f), Vector3.forward, 8.2f, 1.1f, 1.6f, 28f,
                4f, 2330);

            // Guardiões encapuzados afundados nos cantos da bacia, olhando para o anel
            foreach (Vector2 corner in new[] { new Vector2(-17f, -17f), new Vector2(17f, -17f), new Vector2(-17f, 17f),
                         new Vector2(17f, 17f) })
            {
                Vector3 water = SL(corner.x, -1.6f, corner.y);
                SunkenGuardian(mesh, water, SL(0f, 0f, 0f) - water, 0.55f, random);
            }

            // ---- o claustro ----
            BuildCloister(mesh, random, ground);

            // ---- fora do claustro: anéis em pé, pedestais e cobertura ----
            // Os do sul e do norte, de frente para o caminho (portais da entrada e da saída); os do leste e do oeste,
            // de frente para o claustro. Meio metro enterrados no chão
            (Vector2 pos, Vector3 normal, float radius, float speed)[] rings =
            {
                (new Vector2(0f, -45f), Vector3.forward, 4.8f, 6f), (new Vector2(0f, 45f), Vector3.forward, 4.8f, -6f),
                (new Vector2(-45f, 0f), Vector3.right, 4f, 9f), (new Vector2(45f, 0f), Vector3.right, 4f, -9f),
            };
            for (int i = 0; i < rings.Length; i++)
            {
                (Vector2 pos, Vector3 normal, float radius, float speed) = rings[i];
                Vector3 c = SL(pos.x, ground + radius - 0.6f, pos.y);
                RotatingRing(parent, $"Santuario_{i + 1}", c, normal, radius, 0.7f, 1f, i < 2 ? 0f : 22f, speed, 2331 + i);
                // Berço de pedra: dois blocos encostados na parte de baixo do anel, dos dois lados
                Vector3 side = Vector3.Cross(Vector3.up, normal);
                foreach (float s in new[] { -1f, 1f })
                {
                    Vector3 p = SL(pos.x, ground, pos.y) + side * s * (radius * 0.55f);
                    BlockMesh.ChamferBox(mesh.Pick(), p + Vector3.up * 0.55f, new Vector3(1.6f, 1.5f, 2.2f),
                        Quaternion.LookRotation(normal, Vector3.up) * Quaternion.Euler(0f, 0f, s * 8f), 0.15f);
                }

                Reserve(SL(pos.x, 0f, pos.y), i < 2 ? new Vector2(radius + 1.5f, 3f) : new Vector2(3f, radius + 1.5f), 0f);
            }

            // Pedestais com estátuas partidas (de frente para o claustro), muros baixos e tambores caídos
            int placed = 0;
            for (int attempt = 0; attempt < 400 && placed < 18; attempt++)
            {
                float x = R(-58f, 58f), z = R(-58f, 58f);
                float r = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));
                if (r < k_CloisterOut + 4f || Mathf.Abs(x) < 6f && Mathf.Abs(z) > k_CloisterOut ||
                    Mathf.Abs(z) < 6f && Mathf.Abs(x) > k_CloisterOut)
                    continue;
                Vector3 p = SL(x, ground, z);
                int cx = Mathf.FloorToInt(p.x / k_Cell), cz = Mathf.FloorToInt(p.z / k_Cell);
                if (!IsLand(cx, cz) || !Interior(cx, cz, 2) || IsReserved(p, 2f) || NearConnection(p))
                    continue;
                Vector3 toCenter = SantuarioCenter - p;
                toCenter.y = 0f;
                Quaternion face = Quaternion.LookRotation(toCenter.normalized, Vector3.up);
                switch (placed % 3)
                {
                    case 0: // pedestal com a estátua partida (só o manto até a cintura)
                        ArquipelagoRuinKit.Pillar(mesh.Pick(), p + Vector3.up * 0.6f, new Vector2(2.6f, 2.6f), 1.6f, face, 0.15f);
                        BlockMesh.ChamferBox(mesh.Pick(), p + Vector3.up * 2.5f, new Vector3(1.8f, 2.2f, 1.2f), face, 0.3f);
                        BlockMesh.ChamferBox(mesh.Pick(), p + face * new Vector3(1.6f, 0.4f, 1.8f), new Vector3(1.2f, 0.8f, 1f),
                            face * Quaternion.Euler(20f, 40f, 0f), 0.2f);
                        break;
                    case 1:
                        ArquipelagoRuinKit.AshlarWall(mesh, p, face * Quaternion.Euler(0f, 90f, 0f), R(5f, 7f),
                            R(1.8f, 2.6f), 1f, random);
                        break;
                    default:
                        ArquipelagoRuinKit.FallenDrums(mesh, p, face, 0.9f, random);
                        break;
                }

                Reserve(p, new Vector2(3.5f, 3.5f), 0f);
                placed++;
            }
        }

        // O claustro: chão de lajes, colunata do lado da bacia, muro de fundo com portas no meio de cada lado, o
        // terraço de cima com guarda-corpo e as escadas por fora (dois lances no sul e dois no norte)
        static void BuildCloister(RuinMesh mesh, System.Random random, float ground) =>
            AutoPiece("Claustro", SantuarioCenter, () => BuildCloisterBody(mesh, random, ground));

        static void BuildCloisterBody(RuinMesh mesh, System.Random random, float ground)
        {
            float R(float min, float max) => min + (float)random.NextDouble() * (max - min);
            float depth = k_CloisterOut - k_CloisterIn + 1.2f;
            float middle = (k_CloisterIn + k_CloisterOut) * 0.5f;
            const float floorTop = 2.06f;
            for (int side = 0; side < 4; side++)
            {
                // Lado 0 sul, 1 norte, 2 oeste, 3 leste
                bool alongX = side < 2;
                float sign = side % 2 == 0 ? -1f : 1f;
                Vector3 outward = alongX ? Vector3.forward * sign : Vector3.right * sign;
                Vector3 along = alongX ? Vector3.right : Vector3.forward;
                // Norte e sul vão de ponta a ponta; oeste e leste ficam entre eles
                float length = alongX ? 2f * (k_CloisterOut + 0.6f) : 2f * (k_CloisterIn - 0.6f);
                Vector3 c = SL(0f, ground, 0f) + outward * middle;
                Quaternion rot = Quaternion.LookRotation(along, Vector3.up);

                // Chão de lajes do corredor
                Slab(mesh.Pick(), c, floorTop, alongX ? new Vector2(length, depth) : new Vector2(depth, length), 0f, 0.4f);

                // Colunata (pilares de 1 m a cada 4 m) e vergas
                int bays = Mathf.RoundToInt(length / 4f);
                float bay = length / bays;
                for (int k = 0; k <= bays; k++)
                {
                    float s = -length * 0.5f + k * bay;
                    if (alongX && Mathf.Abs(s) < 2.5f)
                        continue;   // a ponte chega no meio
                    Vector3 p = c + along * s - outward * (middle - k_CloisterIn);
                    float h = k_CloisterTop - 0.7f - floorTop;
                    ArquipelagoRuinKit.Pillar(mesh.Pick(), p + Vector3.up * (floorTop + h * 0.5f - ground),
                        new Vector2(1f, 1f), h, rot, 0.08f);
                }

                for (int k = 0; k < bays; k++)
                {
                    float s = -length * 0.5f + (k + 0.5f) * bay;
                    Vector3 p = c + along * s - outward * (middle - k_CloisterIn);
                    BlockMesh.ChamferBox(mesh.Pick(), p + Vector3.up * (k_CloisterTop - 1.2f - ground),
                        new Vector3(0.9f, 1f, bay - 1f), rot, 0.08f);
                }

                // Muro de fundo (até o terraço) com a porta de 6 m no meio
                Vector3 back = c + outward * (k_CloisterOut - middle);
                float wallH = k_CloisterTop - 0.7f - floorTop;
                foreach (float s in new[] { -1f, 1f })
                {
                    // (no oeste e no leste o muro vai até a quina, por trás do corredor do norte e do sul)
                    float segment = (alongX ? length * 0.5f : k_CloisterOut + 0.5f) - 3f;
                    Vector3 p = back + along * s * (3f + segment * 0.5f);
                    BlockMesh.ChamferBox(mesh.Pick(), p + Vector3.up * (floorTop + wallH * 0.5f - ground),
                        alongX ? new Vector3(segment, wallH, 1f) : new Vector3(1f, wallH, segment), Quaternion.identity, 0.08f);
                    // As janelas em fenda da face de fora saíram (pedido do usuário em 2026-11-27: posição errada e
                    // feias); os três sorteios de tom da moldura de cada uma continuam, para não mudar o resto
                    for (float w = 4f; w < segment - 2f; w += 6f)
                        for (int r = 0; r < 3; r++)
                            mesh.Pick();
                }

                // Verga da porta
                BlockMesh.ChamferBox(mesh.Pick(), back + Vector3.up * (k_CloisterTop - 1.2f - ground),
                    alongX ? new Vector3(6.4f, 1f, 1.1f) : new Vector3(1.1f, 1f, 6.4f), Quaternion.identity, 0.08f);

                // Terraço de cima (laje de 0,7 m) e guarda-corpo nos dois lados
                Slab(mesh.Pick(), c, k_CloisterTop, alongX ? new Vector2(length, depth) : new Vector2(depth, length), 0f, 0.7f);
                Vector3 inner = c - outward * (middle - k_CloisterIn + 0.3f), outer = c + outward * (k_CloisterOut - middle + 0.3f);
                inner.y = outer.y = k_CloisterTop;
                Vector3 ends = along * (length * 0.5f - 0.2f);
                Railing(mesh, inner - ends, inner + ends, random, 0.2f);
                if (alongX)
                {
                    // Por fora, no sul e no norte, o guarda-corpo abre onde chegam as escadas (x = ±18)
                    Railing(mesh, outer - ends, outer + along * -20f, random, 0.15f);
                    Railing(mesh, outer + along * -16f, outer + along * 16f, random, 0.15f);
                    Railing(mesh, outer + along * 20f, outer + ends, random, 0.15f);
                    foreach (float s in new[] { -18f, 18f })
                    {
                        Vector3 stairTop = c + along * s + outward * (k_CloisterOut - middle + 0.6f);
                        stairTop.y = k_CloisterTop;
                        Vector3 foot = Stairs(mesh, stairTop, outward, ground, k_CloisterTop, 3.5f, true, ground - 0.5f);
                        Reserve((stairTop + foot) * 0.5f, alongX ? new Vector2(2.5f, 4f) : new Vector2(4f, 2.5f), 0f);
                    }

                    AddSpawn(4, c + along * R(-26f, -8f) + Vector3.up * (k_CloisterTop - ground));
                }
                else
                {
                    Railing(mesh, outer - ends, outer + ends, random, 0.15f);
                    AddSpawn(4, c + along * R(6f, 20f) + Vector3.up * (k_CloisterTop - ground));
                }

                Reserve(c, alongX ? new Vector2(length * 0.5f, depth * 0.5f) : new Vector2(depth * 0.5f, length * 0.5f), 0f);
                AddSpawn(4, c + along * R(-20f, 20f) + Vector3.up * (floorTop - ground));
            }
        }
    }
}
