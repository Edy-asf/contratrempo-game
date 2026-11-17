using System.Collections.Generic;
using UnityEngine;
using MeshData = Icaro.EditorTools.GridSceneKit.MeshData;

namespace Icaro.EditorTools
{
    // As seis travessias longas do Arquipélago (150 a 250 m cada), cada uma com o seu momento:
    // 1 Anel > Bairro: a ilhota do mirante e um guardião encapuzado afundado até o peito, segurando a ampulheta
    // 2 Bairro > Rachada: um anel em pé atravessado pelo caminho e um anel caído deitado como ponte em curva
    // 3 Rachada > Farol: o recife dos barcos de pedra (cascos encalhados e lajes de recife para pular)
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
                    case 8: Reef(mesh, rocks, a, b, random); break;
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
        static void SunkenGuardian(RuinMesh mesh, Vector3 water, Vector3 facing, float scale, System.Random random)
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

        // Recife dos barcos de pedra: de 'a' a 'b', cascos de pedra encalhados (deitados ao longo do caminho, com o
        // convés andável) e lajes de recife baixas, com vãos de no máximo ~2 m entre eles
        static void Reef(RuinMesh mesh, RuinMesh rocks, Vector3 a, Vector3 b, System.Random random)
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
                bool boat = index % 3 == 1;
                float size = boat ? R(9f, 11f) : R(3.2f, 4.6f);
                if (s + gap + size > length - 0.5f)
                    size = Mathf.Max(2.5f, length - 0.5f - s - gap);
                float mid = s + gap + size * 0.5f;
                float t = Mathf.Clamp01(mid / length);
                float top = Mathf.Lerp(a.y, b.y, t) * 0.35f + 0.75f + R(0f, 0.3f);
                Vector3 p = a + dir * mid + side * R(-1.4f, 1.4f);
                p.y = top;
                if (boat)
                    StoneBoat(mesh, p, Quaternion.LookRotation(Quaternion.Euler(0f, R(-14f, 14f), 0f) * dir), size,
                        random);
                else
                {
                    float height = top - k_SeaBed;
                    ArquipelagoRuinKit.Pillar(rocks.Pick(), new Vector3(p.x, k_SeaBed + height * 0.5f, p.z),
                        new Vector2(R(3.4f, 4.4f), size), height,
                        Quaternion.LookRotation(dir) * Quaternion.Euler(0f, R(-20f, 20f), 0f), 0.6f);
                    if (random.NextDouble() < 0.5)
                        ArquipelagoRuinKit.IrregularRock(rocks, p + side * R(2.5f, 4f) * (random.NextDouble() < 0.5 ? -1f : 1f),
                            R(1.2f, 2.2f), random);
                }

                s += gap + size;
                index++;
            }

            // Mais recife e um casco tombado de lado, fora do caminho
            for (int k = 0; k < 6; k++)
            {
                Vector3 p = a + dir * R(0.1f, 0.9f) * length + side * R(7f, 16f) * (k % 2 == 0 ? 1f : -1f);
                ArquipelagoRuinKit.IrregularRock(rocks, p + Vector3.up * R(-0.4f, 0.3f), R(1.6f, 3f), random);
            }

            Vector3 wreck = a + dir * (length * 0.55f) + side * 11f + Vector3.up * 0.2f;
            StoneBoat(mesh, wreck, Quaternion.LookRotation(Quaternion.Euler(0f, 60f, 0f) * dir) *
                                    Quaternion.Euler(0f, 0f, 32f), 10f, random);
        }

        // Casco de pedra: o convés plano no topo ('deck'), o casco afinando para a quilha, a proa em ponta, a borda
        // de pedra e um toco de mastro; 'length' ao longo de 'rotation'
        static void StoneBoat(RuinMesh mesh, Vector3 deck, Quaternion rotation, float length, System.Random random)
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
        static void FallenSpans(RuinMesh mesh, Vector3 a, Vector3 b, System.Random random)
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
        static void SunkenStreet(RuinMesh mesh, Vector3 a, Vector3 b, System.Random random)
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
