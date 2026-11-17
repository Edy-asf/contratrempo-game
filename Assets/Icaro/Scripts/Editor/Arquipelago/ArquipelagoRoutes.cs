using System.Collections.Generic;
using UnityEngine;
using MeshData = Icaro.EditorTools.GridSceneKit.MeshData;

namespace Icaro.EditorTools
{
    // As seis travessias longas do Arquipélago (150 a 250 m cada), cada uma com o seu momento:
    // 1 Anel > Bairro: a ilhota do mirante e um guardião encapuzado afundado até o peito, segurando a ampulheta
    // 2 Bairro > Rachada: um anel em pé atravessado pelo caminho e um anel caído deitado como ponte em curva
    // 3 Rachada > Farol: os telhados afogados (terraços e águas de telhado de casas afundadas para pular)
    // 4 Farol > Palácio: a ponte comprida partida, de onde se vê o feixe do farol girando
    // 5 Palácio > Santuário: a rua submersa, uma calçada rente à água entre fachadas afundadas
    // 6 Santuário > Cemitério: pedras, a calçada de blocos e a rampa de ponte até o anel de fora
    public static partial class ArquipelagoBuilder
    {
        // Liga uma lista de pontos (células): de cada um ao próximo, pela borda da terra; devolve as pontas de cada
        // ligação
        static List<(Vector3 a, Vector3 b)> Route(RuinMesh mesh, RuinMesh rocks, Vector2[] cells, int[] kinds,
            float[] gaps, int seed, System.Random random)
        {
            var ends = new List<(Vector3 a, Vector3 b)>();
            for (int i = 0; i + 1 < cells.Length; i++)
            {
                (Vector3 a, Vector3 b) = EdgePoints(cells[i], cells[i + 1]);
                switch (kinds[i])
                {
                    case 8: DrownedRoofs(mesh, rocks, a, b, random); break;
                    case 9: SunkenStreet(mesh, a, b, random); break;
                    default: Link(mesh, kinds[i], gaps[i], a, b, seed + i, random); break;
                }

                s_ConnectionPoints.AddRange(new[] { a, b });
                ends.Add((a, b));
            }

            return ends;
        }

        static Vector2[] Cells(Vector2 from, int[] islets, Vector2 to)
        {
            var cells = new List<Vector2> { from };
            foreach (int i in islets)
                cells.Add(k_Islands[i].Center);
            cells.Add(to);
            return cells.ToArray();
        }

        static void BuildRoutes(RuinMesh mesh, RuinMesh rocks, Transform parent, ref Crossing crossing)
        {
            var random = new System.Random(3131);

            // 1 Anel Partido (metade leste) > Bairro Inclinado
            List<(Vector3 a, Vector3 b)> r1 = Route(mesh, rocks,
                Cells(k_Islands[2].Center, k_Route1, k_Islands[k_Bairro].Center + new Vector2(0f, -10f)),
                new[] { 1, 0, 2, 3, 0 }, new[] { 3f, 0f, 0f, 0f, 0f }, 410, random);
            Exit(r1[0].a, r1[0].b, out crossing.AnelExit, out crossing.AnelExitForward);
            Door(r1[r1.Count - 1].a, r1[r1.Count - 1].b, out crossing.BairroDoor, out crossing.BairroForward);
            // A ilhota do mirante: o mirante de runas para o lado de fora do caminho e o guardião afundado do outro
            Island lookout = k_Islands[k_Route1[1]];
            Vector2 path = (k_Islands[k_Route1[2]].Center - k_Islands[k_Route1[0]].Center).normalized;
            var perp = new Vector2(-path.y, path.x);
            RuneLookout(mesh, lookout.Center + perp * 3.6f, Mathf.Atan2(path.x, path.y) * Mathf.Rad2Deg, lookout.Height,
                random);
            Vector3 statue = CellToWorld(lookout.Center - perp * 13f, 0f);
            Vector3 toIslet = CellToWorld(lookout.Center, 0f) - statue;
            SunkenGuardian(mesh, statue, toIslet, 1f, random);

            // 2 Bairro Inclinado > Ilha Rachada
            List<(Vector3 a, Vector3 b)> r2 = Route(mesh, rocks,
                Cells(k_Islands[k_Bairro].Center + new Vector2(-6f, 14f), k_Route2,
                    k_Islands[k_Rachada].Center + new Vector2(2f, -16f)),
                new[] { 0, 5, 4, 2, 1 }, new[] { 0f, 0f, 0f, 0f, 3f }, 420, random);
            Exit(r2[0].a, r2[0].b, out crossing.BairroExit, out crossing.BairroExitForward);
            Door(r2[r2.Count - 1].a, r2[r2.Count - 1].b, out crossing.RachadaDoor, out crossing.RachadaForward);
            // O anel em pé atravessado pelo caminho, na ilhota do meio (o caminho passa por dentro dele)
            Island ringIslet = k_Islands[k_Route2[1]];
            Vector2 through = (k_Islands[k_Route2[2]].Center - k_Islands[k_Route2[0]].Center).normalized;
            Vector3 ringCenter = CellToWorld(ringIslet.Center, -5f);
            var normal = new Vector3(through.x, 0f, through.y);
            BlockMesh.Tile = k_Cell * 1.5f;
            // (com o zero na horizontal, 90° fica embaixo e 270° no alto: o pedaço que falta é o do alto)
            ArquipelagoRuinKit.RichRing(mesh, ringCenter, normal, Vector3.Cross(normal, Vector3.up), 17f, 2.6f, 3.2f,
                -72f, 252f, random, true, true, 0f, 3);
            BlockMesh.Tile = k_Cell;

            // 3 Ilha Rachada > Farol
            List<(Vector3 a, Vector3 b)> r3 = Route(mesh, rocks,
                Cells(k_Islands[k_Rachada].Center + new Vector2(10f, 16f), k_Route3,
                    k_Islands[k_FarolIsland].Center + new Vector2(-4f, -20f)),
                new[] { 0, 8, 0, 0 }, new[] { 0f, 0f, 0f, 0f }, 430, random);
            Exit(r3[0].a, r3[0].b, out crossing.RachadaExit, out crossing.RachadaExitForward);
            Door(r3[r3.Count - 1].a, r3[r3.Count - 1].b, out crossing.FarolDoor, out crossing.FarolForward);

            // 4 Farol > Palácio Afogado: a ponte comprida partida (vão de 3,2 m no meio) e destroços dela no mar
            List<(Vector3 a, Vector3 b)> r4 = Route(mesh, rocks,
                Cells(k_Islands[k_FarolIsland].Center + new Vector2(-6f, 20f), k_Route4,
                    k_Islands[k_Palacio].Center + new Vector2(0f, -26f)),
                new[] { 0, 1, 3, 0 }, new[] { 0f, 3.2f, 0f, 0f }, 440, random);
            Exit(r4[0].a, r4[0].b, out crossing.FarolExit, out crossing.FarolExitForward);
            Door(r4[r4.Count - 1].a, r4[r4.Count - 1].b, out crossing.PalacioDoor, out crossing.PalacioForward);
            FallenSpans(mesh, r4[1].a, r4[1].b, random);

            // 5 Palácio Afogado > Santuário: a rua submersa
            List<(Vector3 a, Vector3 b)> r5 = Route(mesh, rocks,
                Cells(k_Islands[k_Palacio].Center + new Vector2(5f, 27f), k_Route5,
                    k_Islands[k_Santuario].Center + new Vector2(0f, -22f)),
                new[] { 0, 9, 9 }, new[] { 0f, 0f, 0f }, 450, random);
            Exit(r5[0].a, r5[0].b, out crossing.PalacioExit, out crossing.PalacioExitForward);
            Door(r5[r5.Count - 1].a, r5[r5.Count - 1].b, out crossing.SantuarioDoor, out crossing.SantuarioForward);

            // 6 Santuário > Cemitério: ponte, pedras, a calçada de blocos e a rampa de ponte até o anel de fora
            Island last = k_Islands[k_Route6[k_Route6.Length - 1]];
            List<(Vector3 a, Vector3 b)> r6 = Route(mesh, rocks,
                Cells(k_Islands[k_Santuario].Center + new Vector2(0f, 21f),
                    new[] { k_Route6[0], k_Route6[1] }, last.Center),
                new[] { 0, 2, 7 }, new[] { 0f, 0f, 0f }, 460, random);
            Exit(r6[0].a, r6[0].b, out crossing.SantuarioExit, out crossing.SantuarioExitForward);
            (float outerRadius, float outerWidth, float outerTop) = k_CemeteryRings[0];
            float outerEdge = outerRadius + outerWidth * 0.5f;
            Vector3 shore = ShorePoint(last, Vector2.up);
            Vector3 ring = OnCemetery(270f, outerEdge + 1.5f, outerTop + 0.05f);
            Bridge(mesh, shore, ring, 0f, 96);
            Vector3 door = OnCemetery(270f, outerEdge + 1f, 0f);
            door.y = Mathf.Lerp(shore.y, ring.y, Mathf.InverseLerp(shore.z - 1.5f, ring.z + 1.5f, door.z));
            crossing.CemeteryDoor = door;
            crossing.CemeteryForward = Vector3.forward;
            s_ConnectionPoints.AddRange(new[] { shore, ring });
        }

        // Guardião encapuzado afundado até o peito: tronco e capa saindo da água, capuz com o rosto na sombra e as
        // mãos segurando uma ampulheta na linha d'água, virado para 'facing'
        static void SunkenGuardian(RuinMesh mesh, Vector3 water, Vector3 facing, float scale, System.Random random) =>
            AutoPiece("Guardiao_Afundado", water, () => SunkenGuardianBody(mesh, water, facing, scale, random));

        static void SunkenGuardianBody(RuinMesh mesh, Vector3 water, Vector3 facing, float scale, System.Random random)
        {
            facing.y = 0f;
            Quaternion yaw = Quaternion.LookRotation(facing.normalized, Vector3.up);
            Quaternion lean = yaw * Quaternion.Euler(6f, 0f, (float)random.NextDouble() * 6f - 3f);
            Vector3 up = lean * Vector3.up, forward = lean * Vector3.forward, right = lean * Vector3.right;
            Vector3 P(float x, float y, float z) => water + (right * x + up * y + forward * z) * scale;
            float s = scale;
            BlockMesh.Tile = k_Cell * 1.5f;
            // Tronco (do fundo até os ombros) e a capa nos ombros
            ArquipelagoRuinKit.Pillar(mesh.Pick(), P(0f, 1f, 0f), new Vector2(9f, 5.5f) * s, 12f * s, lean, 0.6f * s);
            BlockMesh.ChamferBox(mesh.Pick(), P(0f, 6.6f, -0.3f), new Vector3(11.5f, 2.6f, 6.2f) * s, lean, 0.7f * s);
            // Capuz em três trechos que afinam, com o rosto escuro na frente
            BlockMesh.Prism(mesh.Pick(), P(0f, 7.6f, 0.2f), up, 4.2f * s, 3.3f * s, 8, 22.5f);
            BlockMesh.Prism(mesh.Pick(), P(0f, 11.8f, 0.1f), up, 1.5f * s, 2.6f * s, 8, 22.5f);
            BlockMesh.Prism(mesh.Pick(), P(0f, 13.3f, -0.1f), up, 0.9f * s, 1.4f * s, 8, 22.5f);
            float apothem = 3.3f * Mathf.Cos(22.5f * Mathf.Deg2Rad);
            Opening(mesh, P(0f, 9.6f, 0.2f + apothem), forward, new Vector2(3f, 3.2f) * s);
            // Braços dobrados para a frente e as mãos juntas na ampulheta
            foreach (float side in new[] { -1f, 1f })
            {
                BlockMesh.ChamferBox(mesh.Pick(), P(side * 3.9f, 3.2f, 1.6f), new Vector3(2.2f, 5.5f, 2.4f) * s,
                    lean * Quaternion.Euler(-25f, side * -8f, 0f), 0.4f * s);
                BlockMesh.ChamferBox(mesh.Pick(), P(side * 2.4f, 0.9f, 4.2f), new Vector3(2f, 1.8f, 4.4f) * s,
                    lean * Quaternion.Euler(0f, side * 30f, 0f), 0.4f * s);
            }

            BlockMesh.Prism(mesh.Pick(), P(0f, -0.6f, 6.1f), up, 0.4f * s, 1.6f * s, 8, 0f);
            BlockMesh.Prism(mesh.Pick(), P(0f, -0.2f, 6.1f), up, 1.3f * s, 1.1f * s, 8, 0f);
            BlockMesh.Prism(mesh.Pick(), P(0f, 1.1f, 6.1f), up, 0.4f * s, 0.45f * s, 8, 0f);
            BlockMesh.Prism(mesh.Pick(), P(0f, 1.5f, 6.1f), up, 1.3f * s, 1.1f * s, 8, 0f);
            BlockMesh.Prism(mesh.Pick(), P(0f, 2.8f, 6.1f), up, 0.4f * s, 1.6f * s, 8, 0f);
            ArquipelagoRuinKit.HangVine(P(4.5f, 7.8f, 2.8f), forward, random, 1.4f);
            ArquipelagoRuinKit.HangVine(P(-3.5f, 7.8f, 2.8f), forward, random, 1.2f);
            BlockMesh.Tile = k_Cell;
        }

        // Telhados afogados (no lugar do recife dos barcos de pedra, que o usuário recusou em 2026-11-17): de 'a' a
        // 'b', o alto de casas da cidade afundada saindo da água, usado como caminho. A cada três peças, o terraço
        // plano de um sobrado (parapeito partido, chaminé, alçapão escuro e as janelas do último andar rente à
        // água); entre eles, águas de telhado de lajes de casas tortas, inclinadas de leve, com a cumeeira. Vãos de no
        // máximo ~2 m entre as peças.
        static void DrownedRoofs(RuinMesh mesh, RuinMesh rocks, Vector3 a, Vector3 b, System.Random random) =>
            AutoPiece("Telhados_Afogados", (a + b) * 0.5f, () => DrownedRoofsBody(mesh, rocks, a, b, random));

        static void DrownedRoofsBody(RuinMesh mesh, RuinMesh rocks, Vector3 a, Vector3 b, System.Random random)
        {
            s_Crossings.Add((a, b));
            float R(float min, float max) => min + (float)random.NextDouble() * (max - min);
            Vector3 flat = new Vector3(b.x - a.x, 0f, b.z - a.z);
            float length = flat.magnitude;
            Vector3 dir = flat / length, side = Vector3.Cross(Vector3.up, dir);
            float s = 0.6f;   // onde termina a peça anterior
            int index = 0;
            while (s < length - 1.5f)
            {
                float gap = R(1.1f, 1.9f);
                bool terrace = index % 3 == 1;
                float size = terrace ? R(8f, 10f) : R(3.6f, 4.8f);
                if (s + gap + size > length - 0.5f)
                    size = Mathf.Max(2.5f, length - 0.5f - s - gap);
                float mid = s + gap + size * 0.5f;
                float t = Mathf.Clamp01(mid / length);
                float top = Mathf.Lerp(a.y, b.y, t) * 0.35f + 0.75f + R(0f, 0.3f);
                Vector3 p = a + dir * mid + side * R(-1.2f, 1.2f);
                p.y = top;
                Quaternion yaw = Quaternion.LookRotation(Quaternion.Euler(0f, R(-10f, 10f), 0f) * dir);
                if (terrace)
                    DrownedTerrace(mesh, p, yaw, size, random);
                else
                    DrownedRoofSlope(mesh, p, yaw, size, random.NextDouble() < 0.5 ? 1f : -1f, random);
                s += gap + size;
                index++;
            }

            // Fora do caminho: cumeeiras e chaminés saindo da água e uma casa inteira tombada de lado
            for (int k = 0; k < 6; k++)
            {
                Vector3 p = a + dir * R(0.1f, 0.9f) * length + side * R(8f, 17f) * (k % 2 == 0 ? 1f : -1f);
                Quaternion yaw = Quaternion.LookRotation(Quaternion.Euler(0f, R(0f, 360f), 0f) * dir);
                if (k % 3 == 2)
                    DrownedChimney(mesh, new Vector3(p.x, R(1.2f, 2.6f), p.z), yaw);
                else
                    DrownedGable(mesh, new Vector3(p.x, R(0.6f, 2.2f), p.z), yaw * Quaternion.Euler(0f, 0f, R(-12f, 12f)),
                        R(6f, 9f), R(5f, 7f), random);
            }

            for (int k = 0; k < 4; k++)
            {
                Vector3 p = a + dir * R(0.1f, 0.9f) * length + side * R(6f, 14f) * (k % 2 == 0 ? -1f : 1f);
                ArquipelagoRuinKit.IrregularRock(rocks, p + Vector3.up * R(-0.6f, 0.1f), R(1.2f, 2.2f), random);
            }

            Vector3 leaning = a + dir * (length * 0.55f) + side * 12f;
            leaning.y = 1.4f;
            DrownedGable(mesh, leaning, Quaternion.LookRotation(Quaternion.Euler(0f, 60f, 0f) * dir) *
                                        Quaternion.Euler(0f, 0f, 28f), 9f, 6.5f, random);
        }

        // Terraço de um sobrado afundado: a laje andável no topo ('deck'), o corpo de cantaria descendo até o fundo, as
        // janelas do último andar rente à água, a cornija, o parapeito com falhas, uma chaminé e o alçapão escuro
        static void DrownedTerrace(RuinMesh mesh, Vector3 deck, Quaternion rotation, float length, System.Random random)
        {
            float R(float min, float max) => min + (float)random.NextDouble() * (max - min);
            Vector3 forward = rotation * Vector3.forward, up = rotation * Vector3.up, right = rotation * Vector3.right;
            float width = R(6.5f, 7.5f);
            float height = deck.y - k_SeaBed;
            // Corpo (até o fundo), cornija saliente e a laje
            ArquipelagoRuinKit.Pillar(mesh.Pick(), deck - up * (0.6f + (height - 0.6f) * 0.5f),
                new Vector2(width, length), height - 0.6f, rotation, 0.12f);
            BlockMesh.ChamferBox(mesh.Pick(), deck - up * 0.45f, new Vector3(width + 0.6f, 0.3f, length + 0.6f), rotation,
                0.08f);
            BlockMesh.ChamferBox(mesh.Pick(), deck - up * 0.15f, new Vector3(width, 0.3f, length), rotation, 0.05f);
            // Janelas do último andar: o alto do vão aparece acima da água
            foreach (float s in new[] { -1f, 1f })
                for (float z = -length * 0.5f + 1.6f; z < length * 0.5f - 1f; z += 2.6f)
                    Opening(mesh, deck + right * s * (width * 0.5f) + forward * z - up * 1.4f, right * s,
                        new Vector2(1.1f, 1.3f));
            // Parapeito baixo nos dois lados compridos, com falhas (o caminho entra pelas pontas)
            foreach (float s in new[] { -1f, 1f })
                for (float z = -length * 0.5f + 0.6f; z < length * 0.5f - 0.6f; z += 1.5f)
                {
                    if (random.NextDouble() < 0.3)
                        continue;
                    BlockMesh.ChamferBox(mesh.Pick(), deck + right * s * (width * 0.5f - 0.25f) + forward * (z + 0.7f) +
                                                      up * 0.3f, new Vector3(0.45f, 0.6f, 1.4f), rotation, 0.06f);
                }

            // Chaminé num canto e o alçapão escuro no meio
            float cs = random.NextDouble() < 0.5 ? -1f : 1f;
            Vector3 chimney = deck + right * cs * (width * 0.5f - 1.1f) + forward * (length * 0.5f - 1.3f);
            for (int k = 0; k < 4; k++)
                BlockMesh.ChamferBox(mesh.Pick(), chimney + up * (0.25f + k * 0.5f),
                    new Vector3(k % 2 == 0 ? 1f : 0.95f, 0.48f, k % 2 == 0 ? 0.95f : 1f), rotation, 0.04f);
            BlockMesh.ChamferBox(mesh.Pick(), chimney + up * 2.08f, new Vector3(1.2f, 0.18f, 1.2f), rotation, 0.04f);
            BlockMesh.Box(mesh.Dark, chimney + up * 2.18f, new Vector3(0.6f, 0.03f, 0.6f), rotation);
            BlockMesh.Box(mesh.Dark, deck + right * (-cs * 1.2f) + up * 0.01f, new Vector3(1f, 0.03f, 1f), rotation);
            ArquipelagoRuinKit.HangVine(deck + right * cs * (width * 0.5f + 0.05f) - up * 0.3f, right * cs, random, 0.7f);
        }

        // Água de telhado de uma casa afundada e torta: as lajes em fiadas desencontradas sobre a parede de cantaria,
        // inclinada uns 9° para 'tiltSide', com a cumeeira na beira alta; o topo fica na altura de 'top'
        static void DrownedRoofSlope(RuinMesh mesh, Vector3 top, Quaternion rotation, float length, float tiltSide,
            System.Random random)
        {
            float R(float min, float max) => min + (float)random.NextDouble() * (max - min);
            const float width = 4.2f;
            Quaternion tilt = rotation * Quaternion.Euler(0f, 0f, tiltSide * R(7f, 10f));
            Vector3 forward = tilt * Vector3.forward, up = tilt * Vector3.up, right = tilt * Vector3.right;
            float height = top.y - k_SeaBed;
            // Parede embaixo (do fundo até 0,5 m abaixo das lajes)
            ArquipelagoRuinKit.Pillar(mesh.Pick(), new Vector3(top.x, k_SeaBed + (height - 0.5f) * 0.5f, top.z),
                new Vector2(width - 0.6f, length - 0.6f), height - 0.5f, rotation, 0.12f);
            // Lajes do telhado em fiadas (uma falta às vezes, mostrando o caibro escuro)
            int rows = Mathf.Max(2, Mathf.RoundToInt(length / 1f));
            float row = length / rows;
            for (int r = 0; r < rows; r++)
            {
                float stagger = r % 2 == 0 ? 0f : 0.5f;
                for (float x = -width * 0.5f - stagger; x < width * 0.5f - 0.1f; x += 1.05f)
                {
                    float x0 = Mathf.Max(-width * 0.5f, x), x1 = Mathf.Min(width * 0.5f, x + 1.05f);
                    if (x1 - x0 < 0.25f)
                        continue;
                    Vector3 c = top + right * ((x0 + x1) * 0.5f) + forward * (-length * 0.5f + (r + 0.5f) * row) -
                                up * 0.1f;
                    if (random.NextDouble() < 0.06)
                    {
                        BlockMesh.Box(mesh.Dark, c - up * 0.12f, new Vector3(x1 - x0 - 0.05f, 0.04f, row - 0.05f), tilt);
                        continue;
                    }

                    BlockMesh.ChamferBox(mesh.Pick(), c, new Vector3(x1 - x0 - 0.05f, 0.2f, row - 0.05f),
                        tilt * Quaternion.Euler(R(-1.5f, 1.5f), 0f, 0f), 0.03f);
                }
            }

            // Laje de baixo das telhas (cobre o vão entre as lajes e a parede) e a cumeeira na beira alta
            BlockMesh.ChamferBox(mesh.Pick(), top - up * 0.35f, new Vector3(width - 0.1f, 0.3f, length - 0.1f), tilt, 0.05f);
            BlockMesh.ChamferBox(mesh.Pick(), top - right * tiltSide * (width * 0.5f) + up * 0.08f,
                new Vector3(0.4f, 0.36f, length + 0.1f), tilt, 0.05f);
        }

        // Empena de uma casa afundada (só o telhado de duas águas e o alto das paredes saindo da água), fora do caminho
        static void DrownedGable(RuinMesh mesh, Vector3 eaves, Quaternion rotation, float length, float width,
            System.Random random)
        {
            Vector3 forward = rotation * Vector3.forward, up = rotation * Vector3.up, right = rotation * Vector3.right;
            float height = eaves.y - k_SeaBed + 1f;
            ArquipelagoRuinKit.Pillar(mesh.Pick(), eaves - up * (height * 0.5f - 0.2f), new Vector2(width, length), height,
                rotation, 0.12f);
            BlockMesh.ChamferBox(mesh.Pick(), eaves + up * 0.3f, new Vector3(width + 0.5f, 0.3f, length + 0.4f), rotation,
                0.06f);
            BlockMesh.Prism(mesh.Pick(), eaves + up * 0.45f - forward * (length * 0.5f + 0.2f), forward, length + 0.4f,
                width * 0.58f, 3, 90f);
            // Janelinha da empena e uma chaminé
            Opening(mesh, eaves + forward * (length * 0.5f + 0.2f) + up * 1.3f, forward, new Vector2(0.9f, 1f));
            if (random.NextDouble() < 0.6)
                DrownedChimney(mesh, eaves + right * (width * 0.22f) + forward * (length * 0.2f) + up * 1.2f, rotation);
            ArquipelagoRuinKit.HangVine(eaves + forward * (length * 0.5f + 0.25f) + up * 0.2f, forward, random, 0.6f);
        }

        // Chaminé de tijolos de pedra em quatro fiadas desencontradas, com a boca escura
        static void DrownedChimney(RuinMesh mesh, Vector3 foot, Quaternion rotation)
        {
            Vector3 up = rotation * Vector3.up;
            float height = foot.y - k_SeaBed;
            ArquipelagoRuinKit.Pillar(mesh.Pick(), foot - up * (height * 0.5f), new Vector2(1f, 1f), height, rotation, 0.05f);
            for (int k = 0; k < 3; k++)
                BlockMesh.ChamferBox(mesh.Pick(), foot + up * (0.25f + k * 0.5f),
                    new Vector3(k % 2 == 0 ? 1.05f : 1f, 0.48f, k % 2 == 0 ? 1f : 1.05f), rotation, 0.04f);
            BlockMesh.ChamferBox(mesh.Pick(), foot + up * 1.58f, new Vector3(1.25f, 0.18f, 1.25f), rotation, 0.04f);
            BlockMesh.Box(mesh.Dark, foot + up * 1.68f, new Vector3(0.6f, 0.03f, 0.6f), rotation);
        }

        // Casco de pedra: o convés plano no topo ('deck'), o casco afinando para a quilha, a proa em ponta, a borda
        // de pedra e um toco de mastro; 'length' ao longo de 'rotation'
        static void StoneBoat(RuinMesh mesh, Vector3 deck, Quaternion rotation, float length, System.Random random) =>
            AutoPiece("Barco_Pedra", deck, () => StoneBoatBody(mesh, deck, rotation, length, random));

        static void StoneBoatBody(RuinMesh mesh, Vector3 deck, Quaternion rotation, float length, System.Random random)
        {
            Vector3 forward = rotation * Vector3.forward, up = rotation * Vector3.up, right = rotation * Vector3.right;
            const float beam = 3.4f;
            float body = length * 0.72f;
            Vector3 center = deck - forward * (length * 0.12f);
            // Convés e casco (do convés até o fundo, mais estreito embaixo)
            BlockMesh.ChamferBox(mesh.Pick(), center - up * 0.35f, new Vector3(beam, 0.7f, body), rotation, 0.12f);
            BlockMesh.ChamferBox(mesh.Pick(), center - up * 2.6f, new Vector3(beam * 0.75f, 3.8f, body * 0.92f), rotation,
                0.3f);
            BlockMesh.ChamferBox(mesh.Pick(), center - up * 5.6f, new Vector3(beam * 0.4f, 2.4f, body * 0.8f), rotation,
                0.2f);
            // Proa: duas lâminas que se juntam na ponta
            Vector3 bowBase = center + forward * (body * 0.5f);
            float bow = length - body;
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 tip = bowBase + forward * bow;
                Vector3 start = bowBase + right * s * (beam * 0.45f);
                Vector3 mid = (tip + start) * 0.5f - up * 1.3f;
                BlockMesh.ChamferBox(mesh.Pick(), mid, new Vector3(0.6f, 3.2f, Vector3.Distance(tip, start)),
                    Quaternion.LookRotation(tip - start, up), 0.1f);
            }

            BlockMesh.ChamferBox(mesh.Pick(), bowBase + forward * (bow * 0.4f) - up * 0.35f,
                new Vector3(beam * 0.55f, 0.7f, bow * 0.8f), rotation, 0.12f);
            // Borda (amurada) baixa nas laterais, com falhas
            foreach (float s in new[] { -1f, 1f })
            for (int k = 0; k < 3; k++)
            {
                if (random.NextDouble() < 0.3)
                    continue;
                float along = (k - 1f) * body / 3f;
                BlockMesh.Box(mesh.Pick(), center + right * s * (beam * 0.5f - 0.15f) + forward * along + up * 0.25f,
                    new Vector3(0.3f, 0.5f, body / 3f - 0.15f), rotation);
            }

            // Toco do mastro
            BlockMesh.Prism(mesh.Pick(), center + forward * (body * 0.1f), up, 1.6f + (float)random.NextDouble() * 1.4f,
                0.35f, 8, 22.5f);
        }

        // Pedaços do tabuleiro da ponte partida caídos no mar, perto do vão
        static void FallenSpans(RuinMesh mesh, Vector3 a, Vector3 b, System.Random random) =>
            AutoPiece("Ponte_Partida", (a + b) * 0.5f, () => FallenSpansBody(mesh, a, b, random));

        static void FallenSpansBody(RuinMesh mesh, Vector3 a, Vector3 b, System.Random random)
        {
            Vector3 mid = (a + b) * 0.5f;
            Vector3 dir = Vector3.ProjectOnPlane(b - a, Vector3.up).normalized, side = Vector3.Cross(Vector3.up, dir);
            for (int k = 0; k < 3; k++)
            {
                float s = k == 0 ? 6f : -6f;
                Vector3 p = mid + dir * ((float)random.NextDouble() * 6f - 3f) + side * s * (k == 2 ? 1.6f : 1f);
                p.y = -0.6f;
                BlockMesh.ChamferBox(mesh.Pick(), p, new Vector3(4f, 0.6f, 3f + (float)random.NextDouble() * 2f),
                    Quaternion.LookRotation(dir) * Quaternion.Euler((float)random.NextDouble() * 30f - 15f,
                        (float)random.NextDouble() * 60f - 30f, (float)random.NextDouble() * 40f - 20f), 0.12f);
            }
        }

        // Rua submersa: uma calçada de lajes rente à água (desce até ~0,4 m no meio), com meio-fio, entre fachadas de
        // casas afundadas dos dois lados (muros com janelas e portas escuras, os topos partidos, umas tortas)
        static void SunkenStreet(RuinMesh mesh, Vector3 a, Vector3 b, System.Random random) =>
            AutoPiece("Rua_Submersa", (a + b) * 0.5f, () => SunkenStreetBody(mesh, a, b, random));

        static void SunkenStreetBody(RuinMesh mesh, Vector3 a, Vector3 b, System.Random random)
        {
            s_Crossings.Add((a, b));
            float R(float min, float max) => min + (float)random.NextDouble() * (max - min);
            Vector3 flat = new Vector3(b.x - a.x, 0f, b.z - a.z);
            float length = flat.magnitude;
            Vector3 dir = flat / length, side = Vector3.Cross(Vector3.up, dir);
            Quaternion along = Quaternion.LookRotation(dir);
            float Top(float s)
            {
                float t = Mathf.Clamp01(s / length);
                return Mathf.Max(0.4f, Mathf.Lerp(a.y, b.y, t) - 1.6f * Mathf.Sin(Mathf.PI * t));
            }

            // Lajes de 3 m (juntas de 6 cm, sem faces no mesmo plano), a primeira e a última entrando na terra
            const float width = 5f;
            int count = Mathf.CeilToInt((length + 3f) / 3f);
            float step = (length + 3f) / count;
            for (int i = 0; i < count; i++)
            {
                float s0 = -1.5f + i * step, s1 = s0 + step, s = (s0 + s1) * 0.5f;
                float y0 = Top(s0), y1 = Top(s1);
                Vector3 p0 = a + dir * s0, p1 = a + dir * s1;
                p0.y = y0;
                p1.y = y1;
                Vector3 c = (p0 + p1) * 0.5f;
                Quaternion tilt = Quaternion.LookRotation(p1 - p0, Vector3.up);
                float height = c.y - k_SeaBed;
                BlockMesh.ChamferBox(mesh.Pick(), c - Vector3.up * (height * 0.5f), new Vector3(width, height,
                    Vector3.Distance(p0, p1) - 0.06f), tilt, 0.1f);
                foreach (float k in new[] { -1f, 1f })
                    if (random.NextDouble() < 0.8)
                        BlockMesh.Box(mesh.Pick(), c + side * k * (width * 0.5f - 0.2f) + Vector3.up * 0.1f,
                            new Vector3(0.4f, 0.2f, step - 0.2f), tilt);
            }

            // Fachadas dos dois lados, 4 a 6 m fora da calçada
            for (float s = 4f; s < length - 4f;)
            {
                foreach (float k in new[] { -1f, 1f })
                {
                    if (random.NextDouble() < 0.2)
                        continue;
                    float facade = R(6f, 9f);
                    float height = R(4f, 9f);
                    float offset = width * 0.5f + R(4f, 6f);
                    Vector3 foot = a + dir * (s + facade * 0.5f) + side * k * offset;
                    foot.y = -2f;
                    // A fachada fica ao longo da rua, de frente para ela (o comprimento do muro vai no 'right')
                    Quaternion yaw = Quaternion.LookRotation(-side * k, Vector3.up) *
                                     Quaternion.Euler(R(-4f, 4f), R(-6f, 6f), R(-5f, 5f));
                    ArquipelagoRuinKit.AshlarWall(mesh, foot, yaw, facade, height + 2f, 1f, random);
                    Vector3 outward = yaw * Vector3.forward, alongWall = yaw * Vector3.right;
                    Vector3 face = foot + outward * 0.53f;
                    // Janelas escuras no andar de cima (só onde o muro chega) e a porta meio afogada
                    if (height > 6.2f)
                        for (int w = -1; w <= 1; w++)
                            Opening(mesh, face + alongWall * (w * facade * 0.3f) + Vector3.up * 4.6f, outward,
                                new Vector2(1f, 1.5f));
                    Opening(mesh, face + Vector3.up * 2.6f, outward, new Vector2(1.4f, 1.6f));
                }

                s += R(8f, 11f);
            }
        }
    }
}
