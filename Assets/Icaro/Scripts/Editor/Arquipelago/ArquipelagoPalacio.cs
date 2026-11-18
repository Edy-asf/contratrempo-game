using UnityEngine;
using MeshData = Icaro.EditorTools.GridSceneKit.MeshData;

namespace Icaro.EditorTools
{
    // Palácio Afogado (sala 13): o pátio de honra inundado (água rasa, o piso de lajes 0,5 m abaixo do mar) cercado
    // por galerias de dois andares em U (arcadas embaixo, um piso andável a 6,5 m com guarda-corpo e um trecho
    // desabado para pular), a escadaria monumental do pátio ao pódio do salão do trono (sem teto: muros partidos,
    // duas fileiras de colunas, o estrado e o trono), uma brecha nos fundos com escada para a saída e quatro torres de
    // canto partidas. No pátio, a fonte partida, estátuas tombadas e colunas afundando.
    // Coordenadas locais em metros a partir do meio da ilha (x para leste, z para o norte).
    public static partial class ArquipelagoBuilder
    {
        // Pátio (local, metros): x de -30 a 30, z de -32 a 16; piso a -0,5 m
        const float k_CourtHalfX = 30f, k_CourtSouth = -32f, k_CourtNorth = 16f, k_CourtFloor = -0.5f;
        const float k_GalleryDepth = 10f, k_GalleryTop = 6.5f, k_PodiumTop = 4.5f;

        static Vector3 PalacioCenter => CellToWorld(k_Islands[k_Palacio].Center, k_Islands[k_Palacio].Height);

        static Vector3 PL(float x, float y, float z) =>
            new Vector3(PalacioCenter.x + x, y, PalacioCenter.z + z);

        // Água parada (OceanCalmZone) num retângulo do plano, em coordenadas do bioma (pedido do usuário em 2026-11-17:
        // no pátio do Palácio e na bacia do Santuário a água não ondula)
        static void AddCalmWater(string name, Transform parent, Vector3 center, Vector2 size, float feather)
        {
            var zone = new GameObject(name).transform;
            zone.SetParent(parent, false);
            zone.localPosition = center;
            zone.localScale = new Vector3(size.x, 1f, size.y);
            zone.gameObject.AddComponent<OceanCalmZone>().Feather = feather;
        }

        static float PalacioMoss(Vector3 p)
        {
            // O pódio e o piso das galerias mais limpos no meio; musgo nas beiras e nas partes baixas
            float low = Mathf.InverseLerp(5f, 0f, p.y);
            return 0.25f + low * 0.3f + (MossNoise(p) - 0.5f) * 1.1f;
        }

        // Abre o pátio (sem chão de terra: o piso de lajes é ruína, em BuildPalacio)
        static void ShapePalacio()
        {
            Vector2 c = k_Islands[k_Palacio].Center;
            int x0 = Mathf.RoundToInt(c.x + -k_CourtHalfX / k_Cell), x1 = Mathf.RoundToInt(c.x + k_CourtHalfX / k_Cell);
            int z0 = Mathf.RoundToInt(c.y + k_CourtSouth / k_Cell), z1 = Mathf.RoundToInt(c.y + k_CourtNorth / k_Cell);
            for (int x = x0; x < x1; x++)
            for (int z = z0; z < z1; z++)
            {
                if (s_Island[x, z] == k_Palacio + 1)
                    s_Height[x, z] = k_SeaBed;
            }

            // O corte da escadaria monumental (12 m de largura, do pátio até o pódio)
            int zs = Mathf.RoundToInt(c.y + (k_CourtNorth + 8f) / k_Cell);
            for (int x = Mathf.RoundToInt(c.x - 3f); x < Mathf.RoundToInt(c.x + 3f); x++)
            for (int z = z1; z < zs; z++)
                s_Height[x, z] = k_SeaBed;

            Vector3 center = CellToWorld(c, 0f);
            Reserve(center + new Vector3(0f, 0f, (k_CourtSouth + k_CourtNorth) * 0.5f),
                new Vector2(k_CourtHalfX, (k_CourtNorth - k_CourtSouth) * 0.5f), 0f);
        }

        static void BuildPalacio(RuinMesh mesh, Transform parent)
        {
            var random = new System.Random(2222);
            float R(float min, float max) => min + (float)random.NextDouble() * (max - min);
            float ground = k_Islands[k_Palacio].Height;
            AddCalmWater("Agua_Parada_Palacio", parent, PL(0f, k_CourtFloor, (k_CourtSouth + k_CourtNorth) * 0.5f),
                new Vector2(k_CourtHalfX * 2f, k_CourtNorth - k_CourtSouth), 1.5f);

            // ---- o pátio inundado ----
            // Piso de lajes de 4 m (juntas de 6 cm) com o corpo até o fundo do mar
            for (float x = -k_CourtHalfX; x < k_CourtHalfX - 0.1f; x += 4f)
            for (float z = k_CourtSouth; z < k_CourtNorth - 0.1f; z += 4f)
            {
                Vector3 c = PL(x + 2f, 0f, z + 2f);
                float top = k_CourtFloor + (random.NextDouble() < 0.12 ? R(-0.12f, 0.08f) : 0f);
                BlockMesh.ChamferBox(mesh.Pick(), new Vector3(c.x, (top + k_SeaBed) * 0.5f, c.z),
                    new Vector3(3.94f, top - k_SeaBed, 3.94f), Quaternion.Euler(0f, R(-0.6f, 0.6f), 0f), 0.06f);
            }

            // Paredes de cantaria do pátio: cobrem a beira da terra (do piso até 5 cm acima do chão), menos onde
            // descem as escadas
            float wallTop = ground + 0.05f, wallBottom = k_CourtFloor - 0.3f;
            void CourtWall(float x0, float z0, float x1, float z1)
            {
                Vector3 a = PL(x0, 0f, z0), b = PL(x1, 0f, z1);
                Vector3 m = (a + b) * 0.5f;
                bool alongX = Mathf.Abs(x1 - x0) > Mathf.Abs(z1 - z0);
                float length = alongX ? Mathf.Abs(x1 - x0) : Mathf.Abs(z1 - z0);
                if (length < 0.5f)
                    return;
                BlockMesh.ChamferBox(mesh.Pick(), new Vector3(m.x, (wallTop + wallBottom) * 0.5f, m.z),
                    alongX ? new Vector3(length, wallTop - wallBottom, 0.6f) : new Vector3(0.6f, wallTop - wallBottom, length),
                    Quaternion.identity, 0.06f);
            }

            const float inset = 0.3f;
            CourtWall(-k_CourtHalfX, k_CourtSouth + inset, -7.3f, k_CourtSouth + inset);
            CourtWall(7.3f, k_CourtSouth + inset, k_CourtHalfX, k_CourtSouth + inset);
            CourtWall(-k_CourtHalfX, k_CourtNorth - inset, -6.4f, k_CourtNorth - inset);
            CourtWall(6.4f, k_CourtNorth - inset, k_CourtHalfX, k_CourtNorth - inset);
            CourtWall(-k_CourtHalfX + inset, k_CourtSouth, -k_CourtHalfX + inset, k_CourtNorth);
            CourtWall(k_CourtHalfX - inset, k_CourtSouth, k_CourtHalfX - inset, k_CourtNorth);

            // Escada de entrada: da terra do sul até o piso do pátio, larga
            Stairs(mesh, PL(0f, ground, k_CourtSouth), Vector3.forward, k_CourtFloor, ground, 14f, true, k_SeaBed);

            // Fonte partida no meio: bacia oitavada saindo da água, pilar e a taça caída
            Vector3 fountain = PL(0f, k_CourtFloor, -8f);
            BlockMesh.Tile = k_Cell * 0.75f;
            BlockMesh.SweepArc(mesh.Pick(), fountain, Vector3.up, Vector3.forward, 5f,
                BlockMesh.Chamfered(1f, 1.3f, 0.12f, new Vector2(0f, 0.65f)), 20f, 330f, 24);
            BlockMesh.Tile = k_Cell;
            BlockMesh.Prism(mesh.Pick(), fountain, Vector3.up, 3.4f, 1f, 8, 22.5f);
            BlockMesh.Prism(mesh.Pick(), fountain + Vector3.up * 3.4f, Vector3.up, 0.4f, 1.5f, 8, 22.5f);
            BlockMesh.Prism(mesh.Pick(), fountain + new Vector3(3.2f, 0.4f, 2.6f), new Vector3(0.6f, 0.75f, 0.3f).normalized,
                0.6f, 2.2f, 8, 0f);
            Reserve(fountain, new Vector2(6f, 6f), 0f);

            // Estátuas tombadas e colunas afundando no pátio
            (Vector2 pos, float yaw)[] statues = { (new Vector2(-18f, -20f), 40f), (new Vector2(19f, 2f), -70f) };
            foreach ((Vector2 pos, float yaw) in statues)
            {
                Vector3 p = PL(pos.x, k_CourtFloor, pos.y);
                Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
                // Corpo deitado (manto) com a cabeça encapuzada e o pedestal partido ao lado
                BlockMesh.ChamferBox(mesh.Pick(), p + Vector3.up * 0.9f, new Vector3(2.6f, 1.8f, 6f), rot, 0.4f);
                BlockMesh.Prism(mesh.Pick(), p + rot * new Vector3(0f, 1f, 3f), rot * Vector3.forward, 1.6f, 1.2f, 8, 22.5f);
                ArquipelagoRuinKit.Pillar(mesh.Pick(), p + rot * new Vector3(2.8f, 1f, -2f), new Vector2(2.2f, 2.2f), 2f,
                    rot, 0.15f);
                Reserve(p, new Vector2(4f, 4.5f), yaw);
            }

            foreach (Vector2 pos in new[] { new Vector2(-14f, 6f), new Vector2(14f, -24f), new Vector2(-22f, -4f) })
            {
                Vector3 p = PL(pos.x, k_CourtFloor, pos.y);
                ArquipelagoRuinKit.Column(mesh, p, R(3f, 5f), 0.9f, random, true);
                Reserve(p, new Vector2(2f, 2f), 0f);
            }

            AddSpawn(7, PL(-10f, k_CourtFloor, -16f));
            AddSpawn(7, PL(12f, k_CourtFloor, -12f));
            AddSpawn(7, PL(-6f, k_CourtFloor, 8f));

            // ---- galerias de dois andares em U (oeste, leste e sul) ----
            BuildGallery(mesh, new Vector2(-k_CourtHalfX - k_GalleryDepth * 0.5f, (k_CourtSouth + k_CourtNorth) * 0.5f),
                new Vector2(k_GalleryDepth, k_CourtNorth - k_CourtSouth), 1f, random, -1);
            BuildGallery(mesh, new Vector2(k_CourtHalfX + k_GalleryDepth * 0.5f, (k_CourtSouth + k_CourtNorth) * 0.5f),
                new Vector2(k_GalleryDepth, k_CourtNorth - k_CourtSouth), -1f, random, -1);
            // A ala sul: piso de cima inteiro menos um trecho desabado de 3 m (pular) e a passagem da entrada
            BuildGallery(mesh, new Vector2(0f, k_CourtSouth - k_GalleryDepth * 0.5f),
                new Vector2(2f * (k_CourtHalfX + k_GalleryDepth), k_GalleryDepth), 0f, random, 15.5f);

            // Escadas até o piso de cima: na ponta norte das alas oeste e leste, descendo para fora
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 top = PL(s * (k_CourtHalfX + k_GalleryDepth), k_GalleryTop, k_CourtNorth - 3f);
                Vector3 foot = Stairs(mesh, top, Vector3.right * s, ground, k_GalleryTop, 3.5f, true, ground - 0.5f);
                Reserve((top + foot) * 0.5f, new Vector2(3f, 5.5f), 0f);
                AddSpawn(7, PL(s * (k_CourtHalfX + k_GalleryDepth * 0.5f), k_GalleryTop, -6f));
            }

            AddSpawn(7, PL(-20f, k_GalleryTop, k_CourtSouth - k_GalleryDepth * 0.5f));

            // ---- a escadaria monumental e o pódio do salão do trono ----
            Vector3 stairTop = PL(0f, k_PodiumTop, k_CourtNorth + 7.8f);
            Stairs(mesh, stairTop, Vector3.back, k_CourtFloor, k_PodiumTop, 12f, true, k_SeaBed);
            // Pódio: bloco maciço de x -20 a 20, z 24 a 50, com cornija e o soco escuro
            const float podiumSouth = k_CourtNorth + 7.8f, podiumNorth = 50f;
            Vector3 podium = PL(0f, 0f, (podiumSouth + podiumNorth) * 0.5f);
            float podiumDepth = podiumNorth - podiumSouth;
            BlockMesh.ChamferBox(mesh.Pick(), podium + Vector3.up * ((k_PodiumTop + k_SeaBed) * 0.5f),
                new Vector3(40f, k_PodiumTop - k_SeaBed, podiumDepth), Quaternion.identity, 0.2f);
            foreach (float s in new[] { -1f, 1f })
            {
                // Cornija das laterais e da frente (a frente abre na escadaria)
                BlockMesh.ChamferBox(mesh.Pick(), podium + new Vector3(s * 20.2f, k_PodiumTop - 0.3f, 0f),
                    new Vector3(0.8f, 0.6f, podiumDepth + 0.8f), Quaternion.identity, 0.08f);
                BlockMesh.ChamferBox(mesh.Pick(), PL(s * 13.1f, k_PodiumTop - 0.3f, podiumSouth - 0.2f),
                    new Vector3(13.8f, 0.6f, 0.8f), Quaternion.identity, 0.08f);
                Railing(mesh, PL(s * 6.4f, k_PodiumTop, podiumSouth + 0.4f), PL(s * 19.6f, k_PodiumTop, podiumSouth + 0.4f),
                    random, 0.25f);
            }

            Reserve(podium, new Vector2(21f, podiumDepth * 0.5f + 1f), 0f);
            Reserve(PL(0f, 0f, k_CourtNorth + 4f), new Vector2(7f, 4.5f), 0f);

            // Salão sem teto: muros laterais partidos, o muro dos fundos com a brecha (x de 5 a 14), duas fileiras
            // de colunas, o estrado e o trono
            float hallFloor = k_PodiumTop;
            foreach (float s in new[] { -1f, 1f })
                ArquipelagoRuinKit.AshlarWall(mesh, PL(s * 19f, hallFloor, (podiumSouth + podiumNorth) * 0.5f + 1f),
                    Quaternion.Euler(0f, 90f, 0f), podiumDepth - 4f, R(6f, 8f), 1.2f, random);
            ArquipelagoRuinKit.AshlarWall(mesh, PL(-6.5f, hallFloor, podiumNorth - 1f), Quaternion.identity, 23f, 7f, 1.2f,
                random);
            ArquipelagoRuinKit.AshlarWall(mesh, PL(16.5f, hallFloor, podiumNorth - 1f), Quaternion.identity, 4f, 4f, 1.2f,
                random);
            for (float z = podiumSouth + 4f; z < podiumNorth - 5f; z += 5.5f)
            foreach (float s in new[] { -1f, 1f })
            {
                bool broken = random.NextDouble() < 0.6;
                ArquipelagoRuinKit.Column(mesh, PL(s * 10f, hallFloor, z), broken ? R(2.5f, 5f) : 7.5f, 0.85f, random,
                    broken);
            }

            Vector3 dais = PL(-3f, hallFloor, podiumNorth - 6f);
            BlockMesh.ChamferBox(mesh.Pick(), dais + Vector3.up * 0.3f, new Vector3(10f, 0.6f, 5f), Quaternion.identity, 0.08f);
            BlockMesh.ChamferBox(mesh.Pick(), dais + Vector3.up * 0.8f + Vector3.forward * 0.3f, new Vector3(7f, 0.4f, 3.4f),
                Quaternion.identity, 0.06f);
            // Trono: assento, braços e o espaldar alto partido
            Vector3 seat = dais + Vector3.up * 1f + Vector3.forward * 0.6f;
            BlockMesh.ChamferBox(mesh.Pick(), seat + Vector3.up * 0.5f, new Vector3(2.6f, 1f, 2f), Quaternion.identity, 0.1f);
            foreach (float s in new[] { -1f, 1f })
                BlockMesh.ChamferBox(mesh.Pick(), seat + new Vector3(s * 1.45f, 0.9f, 0f), new Vector3(0.5f, 1.8f, 2f),
                    Quaternion.identity, 0.08f);
            BlockMesh.ChamferBox(mesh.Pick(), seat + new Vector3(0f, 2.4f, 0.9f), new Vector3(2.8f, 4.8f, 0.5f),
                Quaternion.Euler(0f, 0f, 4f), 0.1f);
            BlockMesh.ChamferBox(mesh.Pick(), seat + new Vector3(2.6f, 0.3f, -1.6f), new Vector3(1.6f, 0.6f, 1.1f),
                Quaternion.Euler(0f, 30f, 10f), 0.08f);
            AddSpawn(7, PL(-12f, hallFloor, podiumSouth + 10f));
            AddSpawn(7, PL(13f, hallFloor, podiumSouth + 14f));

            // Brecha nos fundos (x de 5 a 14) e a escada para a terra do norte, até a saída
            Stairs(mesh, PL(9.5f, hallFloor, podiumNorth), Vector3.forward, ground, hallFloor, 5f, true, ground - 0.5f);
            Reserve(PL(9.5f, 0f, podiumNorth + 3f), new Vector2(3.5f, 3f), 0f);

            // ---- torres de canto partidas ----
            Vector2[] towers =
            {
                new Vector2(-k_CourtHalfX - k_GalleryDepth - 3f, k_CourtSouth - k_GalleryDepth - 3f),
                new Vector2(k_CourtHalfX + k_GalleryDepth + 3f, k_CourtSouth - k_GalleryDepth - 3f),
                new Vector2(-24f, podiumNorth + 3f), new Vector2(26f, podiumNorth + 2f),
            };
            foreach (Vector2 t in towers)
            {
                Vector3 p = PL(t.x, ground, t.y);
                CornerTower(mesh, p, R(9f, 16f), random);
                Reserve(p, new Vector2(4.5f, 4.5f), 0f);
            }
        }

        // Ala de galeria de dois andares: arcada de pilares no lado do pátio (e no de fora), piso de cima a 6,5 m com
        // guarda-corpo do lado do pátio, muro de fundo com janelas. 'courtSide' é o lado do pátio no eixo curto
        // (+1/-1 em x para as alas oeste/leste; 0 = ala sul, pátio ao norte). 'gapAt' (x local) abre um trecho
        // desabado de 3 m no piso de cima (negativo = sem)
        static void BuildGallery(RuinMesh mesh, Vector2 center, Vector2 size, float courtSide, System.Random random,
            float gapAt) =>
            AutoPiece("Galeria", PalacioCenter, () => BuildGalleryBody(mesh, center, size, courtSide, random, gapAt));

        static void BuildGalleryBody(RuinMesh mesh, Vector2 center, Vector2 size, float courtSide, System.Random random,
            float gapAt)
        {
            float R(float min, float max) => min + (float)random.NextDouble() * (max - min);
            float ground = k_Islands[k_Palacio].Height;
            bool south = Mathf.Approximately(courtSide, 0f);
            // Eixo comprido da ala e o lado do pátio
            Vector3 along = south ? Vector3.right : Vector3.forward;
            Vector3 toCourt = south ? Vector3.forward : Vector3.right * courtSide;
            float length = south ? size.x : size.y, depth = south ? size.y : size.x;
            Vector3 c = PL(center.x, ground, center.y);
            Quaternion rot = Quaternion.LookRotation(along, Vector3.up);

            // Pilares nos dois lados a cada 6 m (os do lado do pátio com as arcadas)
            int bays = Mathf.Max(2, Mathf.RoundToInt(length / 6f));
            float bay = length / bays;
            for (int k = 0; k <= bays; k++)
            {
                float s = -length * 0.5f + k * bay;
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector3 p = c + along * s + toCourt * side * (depth * 0.5f - 0.7f);
                    // Na ala sul, a passagem da entrada fica livre (sem pilar no meio)
                    if (south && Mathf.Abs(s) < 4f)
                        continue;
                    ArquipelagoRuinKit.Pillar(mesh.Pick(), p + Vector3.up * ((k_GalleryTop - 0.7f + ground - 0.5f) * 0.5f - ground),
                        new Vector2(1.4f, 1.4f), k_GalleryTop - 0.7f - ground + 0.5f, rot, 0.1f);
                }
            }

            // Arcos (vergas) entre os pilares do lado do pátio e do de fora
            for (int k = 0; k < bays; k++)
            {
                float s = -length * 0.5f + (k + 0.5f) * bay;
                foreach (float side in new[] { -1f, 1f })
                    BlockMesh.ChamferBox(mesh.Pick(), c + along * s + toCourt * side * (depth * 0.5f - 0.7f) +
                                                      Vector3.up * (k_GalleryTop - 1.3f - ground),
                        new Vector3(1.2f, 1.2f, bay - 1.4f), rot, 0.1f);
            }

            // Piso de cima (laje de 0,7 m), em trechos; o desabado fica de fora
            float floorY = k_GalleryTop;
            for (int k = 0; k < bays; k++)
            {
                float s0 = -length * 0.5f + k * bay, s1 = s0 + bay;
                float gx = gapAt;
                bool collapsed = gapAt > -0.5f && (south ? (s0 < gx + 1.5f && s1 > gx - 1.5f) : false);
                if (collapsed)
                {
                    // Só as pontas do trecho, deixando um vão de 3 m, e os pedaços caídos embaixo
                    float left = gx - 1.5f - s0, right = s1 - (gx + 1.5f);
                    if (left > 0.3f)
                        Slab(mesh.Pick(), c + along * (s0 + left * 0.5f), floorY, south ? new Vector2(left, depth) : new Vector2(depth, left), 0f, 0.7f);
                    if (right > 0.3f)
                        Slab(mesh.Pick(), c + along * (s1 - right * 0.5f), floorY, south ? new Vector2(right, depth) : new Vector2(depth, right), 0f, 0.7f);
                    for (int n = 0; n < 3; n++)
                        BlockMesh.ChamferBox(mesh.Pick(), c + along * (gx + R(-1.5f, 1.5f)) + toCourt * R(-3f, 3f) +
                                                          Vector3.up * 0.4f,
                            new Vector3(R(1.4f, 2.6f), 0.7f, R(1.2f, 2f)), Quaternion.Euler(R(-15f, 15f), R(0f, 90f), R(-15f, 15f)), 0.1f);
                    continue;
                }

                Vector3 m = c + along * ((s0 + s1) * 0.5f);
                Slab(mesh.Pick(), m, floorY, south ? new Vector2(bay - 0.06f, depth) : new Vector2(depth, bay - 0.06f), 0f, 0.7f);
            }

            // Guarda-corpo do lado do pátio e muro de fundo baixo do lado de fora (no piso de cima)
            Vector3 courtEdge = c + toCourt * (depth * 0.5f - 0.3f);
            Vector3 outerEdge = c - toCourt * (depth * 0.5f - 0.4f);
            Vector3 ends = along * (length * 0.5f - 0.3f);
            courtEdge.y = outerEdge.y = floorY;
            Railing(mesh, courtEdge - ends, courtEdge + ends, random, 0.2f);
            // (nas alas oeste e leste o muro para 6 m antes da ponta norte, onde chega a escada)
            float wallLength = south ? length - 1f : length - 6.5f;
            float wallShift = south ? 0f : -(length - wallLength) * 0.5f + 0.5f;
            ArquipelagoRuinKit.AshlarWall(mesh, outerEdge + along * wallShift, Quaternion.LookRotation(toCourt, Vector3.up),
                wallLength, R(1.4f, 2.4f), 0.8f, random);
            // Janelas escuras no muro de fundo do térreo (entre os pilares de fora)
            for (int k = 0; k < bays; k++)
            {
                float s = -length * 0.5f + (k + 0.5f) * bay;
                if (south && Mathf.Abs(s) < 4f)
                    continue;
                Vector3 wall = c + along * s - toCourt * (depth * 0.5f - 0.7f);
                ArquipelagoRuinKit.AshlarWall(mesh, wall, Quaternion.LookRotation(toCourt, Vector3.up), bay - 1.5f,
                    k_GalleryTop - 1.9f - ground, 0.6f, random);
            }

            Reserve(c, south ? new Vector2(length * 0.5f, depth * 0.5f + 0.5f) : new Vector2(depth * 0.5f + 0.5f, length * 0.5f), 0f);
        }

        // Torre de canto partida: fuste oitavado em três trechos que afinam, o alto em dentes e os blocos caídos no
        // pé; uma fresta escura em cada trecho
        static void CornerTower(RuinMesh mesh, Vector3 foot, float height, System.Random random) =>
            AutoPiece("Torre_Canto", foot, () => CornerTowerBody(mesh, foot, height, random));

        static void CornerTowerBody(RuinMesh mesh, Vector3 foot, float height, System.Random random)
        {
            float R(float min, float max) => min + (float)random.NextDouble() * (max - min);
            BlockMesh.Prism(mesh.Pick(), foot - Vector3.up * 0.5f, Vector3.up, 1.3f, 4.6f, 8, 22.5f);
            float y = 0.8f, radius = 4f;
            for (int k = 0; k < 3 && y < height; k++)
            {
                float h = Mathf.Min(height - y, height / 3f + 0.4f);
                BlockMesh.Prism(mesh.Pick(), foot + Vector3.up * y, Vector3.up, h, radius, 8, 22.5f);
                BlockMesh.Prism(mesh.Pick(), foot + Vector3.up * (y + h - 0.4f), Vector3.up, 0.4f, radius + 0.35f, 8, 22.5f);
                float face = radius * Mathf.Cos(22.5f * Mathf.Deg2Rad);
                Quaternion around = Quaternion.Euler(0f, k * 67.5f + 22.5f, 0f);
                Opening(mesh, foot + Vector3.up * (y + h * 0.5f) + around * Vector3.forward * face, around * Vector3.forward,
                    new Vector2(0.6f, 1.5f));
                y += h;
                radius -= 0.4f;
            }

            // Dentes do alto partido
            for (int k = 0; k < 5; k++)
            {
                Quaternion around = Quaternion.Euler(0f, k * 72f + R(-10f, 10f), 0f);
                float h = R(0.8f, 2.6f);
                BlockMesh.ChamferBox(mesh.Pick(), foot + Vector3.up * (y + h * 0.5f) + around * Vector3.forward * (radius * 0.7f),
                    new Vector3(1.6f, h, 1f), around, 0.1f);
            }

            for (int k = 0; k < 4; k++)
            {
                Vector3 p = foot + Quaternion.Euler(0f, R(0f, 360f), 0f) * Vector3.forward * R(5.5f, 8f);
                BlockMesh.ChamferBox(mesh.Pick(), p + Vector3.up * 0.4f, new Vector3(R(1f, 1.8f), 0.8f, R(1f, 1.6f)),
                    Quaternion.Euler(R(-12f, 12f), R(0f, 90f), R(-12f, 12f)), 0.12f);
            }
        }
    }
}
