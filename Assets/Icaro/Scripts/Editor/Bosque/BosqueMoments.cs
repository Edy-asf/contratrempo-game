using System.Collections.Generic;
using Unity.FPS.Game;
using UnityEngine;
using MeshData = Icaro.EditorTools.GridSceneKit.MeshData;
using Paint = Icaro.EditorTools.GridTextureKit.Paint;

namespace Icaro.EditorTools
{
    // Momentos dos caminhos da planta v2 (etapa 4, parte 3; Design/Bosque/planta_v2.png): cada caminho entre as salas
    // ganha uma coisa para ver. 1→2: um cais antigo descendo ao Rio Oeste e pedras no rio; 2→3: a ponte de pedra
    // (BosqueBridge); 3→4: o ramal até o portão da mina (madeira e ferro, trancado: a chave cai do Oren); 4→5: um
    // aqueduto de Kairós partido passando por cima do caminho; 5→6: a calçada antiga subindo entre muretas em degraus,
    // engolida pela mata; 6→7: o mirante virado para a confluência dos rios. Os acontecimentos do Pé-de-Musgo e o Méton
    // são a etapa 5. Cada momento é uma peça solta (ajustes manuais) e tem sorteio próprio: o resto do mapa nasce igual.
    public static partial class BosqueBuilder
    {
        static void BuildMoments()
        {
            System.Random saved = s_Random;
            s_Random = new System.Random(5167);
            try
            {
                RiverLanding();
                MineGate();
                Aqueduct();
                OvergrownStairs();
                Overlook();
                s_Random = new System.Random(5171);
                Encounters();
                s_Random = new System.Random(5181);
                MoreValleyRuins();
                EastSpring();
                s_Random = new System.Random(5291);
                CrystalCargo();   // planta v3: a carga de cristal caída na trilha de baixo
            }
            finally
            {
                s_Random = saved;
            }
        }

        // ---------- apoio ----------

        static PathSpec FindPath(string name)
        {
            PathSpec path = s_Paths.Find(spec => spec.Name == name);
            if (path?.Samples == null || path.Samples.Count < 4)
            {
                Debug.LogWarning($"[Ícaro] Bosque: caminho {name} não achado para o momento dele.");
                return null;
            }

            return path;
        }

        static Vector3 SampleAt(PathSpec path, int i) => CellToWorld(path.Samples[i], path.Heights[i]);

        // Direção do caminho na amostra (no plano)
        static Vector3 SampleDir(PathSpec path, int i)
        {
            int a = Mathf.Max(0, i - 2), b = Mathf.Min(path.Samples.Count - 1, i + 2);
            Vector2 d = (path.Samples[b] - path.Samples[a]).normalized;
            return new Vector3(d.x, 0f, d.y);
        }

        // Amostra a uma fração do comprimento do caminho
        static int SampleAtFraction(PathSpec path, float fraction)
        {
            float total = 0f;
            var along = new float[path.Samples.Count];
            for (int i = 1; i < path.Samples.Count; i++)
                along[i] = total += Vector2.Distance(path.Samples[i], path.Samples[i - 1]);
            float target = total * Mathf.Clamp01(fraction);
            for (int i = 0; i < along.Length; i++)
                if (along[i] >= target)
                    return i;
            return along.Length - 1;
        }

        // ---------- 1→2: cais antigo no Rio Oeste ----------

        // Do caminho até a água, quatro lajes descendo como degraus e dois toco de coluna na beira (onde amarravam
        // barcos); pedras espalhadas no leito em volta
        static void RiverLanding()
        {
            PathSpec path = FindPath("Sala1_2");
            River river = s_Rivers.Find(r => r.Name == "Rio_Oeste");
            if (path == null || river == null)
                return;

            int bestSample = 0, bestPoint = 0;
            float best = float.MaxValue;
            for (int i = 0; i < path.Samples.Count; i += 2)
            for (int k = 0; k < river.Points.Count; k += 2)
            {
                float d = (path.Samples[i] - river.Points[k]).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    bestSample = i;
                    bestPoint = k;
                }
            }

            float distance = Mathf.Sqrt(best) * k_Cell;
            if (distance > 34f)
            {
                Debug.LogWarning($"[Ícaro] Bosque: o caminho 1→2 passa a {distance:0} m do Rio Oeste; sem o cais.");
                return;
            }

            Vector3 start = SampleAt(path, bestSample);
            Vector3 water = CellToWorld(river.Points[bestPoint]);
            float surface = river.Surface[bestPoint];
            Vector3 toWater = water - start;
            toWater.y = 0f;
            toWater.Normalize();
            Quaternion yaw = Quaternion.LookRotation(toWater);
            float from = 4.2f, to = Mathf.Max(from + 3f, distance - river.HalfWidth + 1.2f);

            Piece("Cais_Rio", start + toWater * from, () =>
            {
                const int slabs = 4;
                float step = (to - from) / slabs;
                for (int k = 0; k < slabs; k++)
                {
                    float t = from + (k + 0.5f) * step;
                    Vector3 c = start + toWater * t;
                    float top = Mathf.Lerp(start.y - 0.1f, surface + 0.12f, (k + 0.5f) / slabs);
                    float bottom = Mathf.Min(SurfaceAt(c.x, c.z), surface - 0.4f) - 0.6f;
                    c.y = (top + bottom) * 0.5f;
                    BlockMesh.ChamferBox(s_Ruins.Pick(), c, new Vector3(3.2f, top - bottom, step + 0.05f),
                        yaw * Quaternion.Euler(0f, R(-3f, 3f), 0f), 0.08f);
                }

                Vector3 side = Vector3.Cross(Vector3.up, toWater);
                foreach (float s in new[] { -1f, 1f })
                {
                    Vector3 post = start + toWater * (to - step * 0.5f) + side * (s * 2.2f);
                    post.y = Mathf.Min(SurfaceAt(post.x, post.z), surface) - 0.3f;
                    ArquipelagoRuinKit.Column(s_Ruins, post, R(1.6f, 2.4f), 0.32f, s_Random, true);
                }

                // Pedras no leito, meio afundadas
                for (int n = 0; n < 10; n++)
                {
                    int k = Mathf.Clamp(bestPoint + s_Random.Next(-36, 37), 1, river.Points.Count - 2);
                    Vector2 along = (river.Points[k + 1] - river.Points[k - 1]).normalized;
                    var normal = new Vector2(-along.y, along.x);
                    Vector2 cell = river.Points[k] + normal * (R(-0.8f, 0.8f) * river.HalfWidth / k_Cell);
                    float size = R(0.8f, 1.9f);
                    ArquipelagoRuinKit.IrregularRock(s_Rocks, CellToWorld(cell, river.Surface[k] - 0.1f), size, s_Random);
                }
            });

            BlockTrees(start + toWater * (to * 0.5f), to * 0.5f + 3f);
        }

        // ---------- 3→4: portão da mina ----------

        // No fim do ramal "Mina", um portal de pedra encaixado num paredão de rocha, com o portão gigante de madeira e
        // ferro de duas folhas, trancado por corrente e cadeado; trilhos saindo por baixo dele
        static void MineGate()
        {
            PathSpec path = FindPath("Mina");
            if (path == null)
                return;
            int last = path.Samples.Count - 1;
            Vector3 end = SampleAt(path, last), travel = SampleDir(path, last);
            Vector3 gate = end + travel * 1.6f;
            gate.y = SurfaceAt(gate.x, gate.z);
            Vector3 face = -travel, right = Vector3.Cross(Vector3.up, face);
            Quaternion yaw = Quaternion.LookRotation(face);
            Debug.Log($"[Ícaro] Bosque: portão da mina em {gate}.");

            Piece("Portao_Mina", gate, () =>
            {
                Material wood = MineWood(), iron = MineIron();
                var planks = new MeshData();
                var metal = new MeshData();
                var rails = new MeshData();
                var sleepers = new MeshData();
                float g = gate.y;

                // Portal de pedra: soleira, ombreiras, verga e a pedra-chave
                BlockMesh.ChamferBox(s_Ruins.Pick(), gate + Vector3.up * -0.3f, new Vector3(11f, 0.7f, 2.6f), yaw, 0.08f);
                foreach (float s in new[] { -1f, 1f })
                {
                    BlockMesh.ChamferBox(s_Ruins.Pick(), gate + right * (s * 4.75f) + Vector3.up * 4.3f,
                        new Vector3(1.7f, 9.6f, 2.2f), yaw, 0.1f);
                    BlockMesh.ChamferBox(s_Ruins.Pick(), gate + right * (s * 4.75f) + face * 0.15f + Vector3.up * 0.4f,
                        new Vector3(2.1f, 1.2f, 2.6f), yaw, 0.1f);
                }

                BlockMesh.ChamferBox(s_Ruins.Pick(), gate + Vector3.up * 9.6f, new Vector3(11.4f, 1.6f, 2.4f), yaw, 0.12f);
                BlockMesh.ChamferBox(s_Ruins.Pick(), gate + Vector3.up * 9.7f + face * 0.25f, new Vector3(1.3f, 2.1f, 2.4f),
                    yaw, 0.1f);

                // As duas folhas: tábuas em pé, travessa em Z, cintas de ferro e a corrente com o cadeado
                foreach (float s in new[] { -1f, 1f })
                {
                    Vector3 leaf = gate + right * (s * 1.97f) + face * -0.2f;
                    for (int k = 0; k < 8; k++)
                    {
                        float x = -1.75f + k * 0.5f;
                        float h = 8.4f - (k % 3 == 1 ? 0.12f : 0f);
                        BlockMesh.ChamferBox(planks, leaf + right * x + Vector3.up * (h * 0.5f),
                            new Vector3(0.47f, h, 0.32f), yaw, 0.03f);
                    }

                    foreach (float y in new[] { 1.2f, 7.2f })
                        BlockMesh.ChamferBox(planks, leaf + face * 0.2f + Vector3.up * y, new Vector3(3.8f, 0.42f, 0.14f),
                            yaw, 0.03f);
                    Quaternion brace = yaw * Quaternion.Euler(0f, 0f, s * 56f);
                    BlockMesh.ChamferBox(planks, leaf + face * 0.2f + Vector3.up * 4.2f, new Vector3(0.4f, 6.6f, 0.14f),
                        brace, 0.03f);
                    foreach (float y in new[] { 0.5f, 2.6f, 5.6f, 7.9f })
                        BlockMesh.ChamferBox(metal, leaf + face * 0.3f + Vector3.up * y, new Vector3(3.9f, 0.24f, 0.06f),
                            yaw, 0.01f);
                    // Dobradiças compridas na ombreira
                    foreach (float y in new[] { 1.6f, 6.8f })
                        BlockMesh.ChamferBox(metal, leaf + right * (s * 1.55f) + face * 0.32f + Vector3.up * y,
                            new Vector3(1.1f, 0.34f, 0.07f), yaw, 0.01f);
                }

                for (int k = 0; k < 9; k++)
                {
                    float x = -2f + k * 0.5f;
                    float y = 4.2f - 0.55f * Mathf.Cos(x * 0.75f);
                    BlockMesh.ChamferBox(metal, gate + right * x + face * 0.42f + Vector3.up * y, new Vector3(0.42f, 0.14f, 0.06f),
                        yaw * Quaternion.Euler(0f, 0f, k % 2 == 0 ? 0f : 90f), 0.01f);
                }

                BlockMesh.ChamferBox(metal, gate + face * 0.5f + Vector3.up * 3.55f, new Vector3(0.62f, 0.8f, 0.26f), yaw, 0.05f);

                // Paredão de rocha em volta e por cima do portal
                foreach (float s in new[] { -1f, 1f })
                {
                    RockPile(gate + right * (s * 7.8f) - face * 0.5f, R(5f, 6.5f), R(13f, 16f), face);
                    RockPile(gate + right * (s * 12.5f) - face * 2.5f, R(5.5f, 7f), R(10f, 13f), face);
                    RockPile(gate + right * (s * 4f) - face * 5f, R(6f, 7.5f), R(15f, 18f), face);
                }

                ArquipelagoRuinKit.Pillar(s_Rocks.Pick(), gate - face * 1.6f + Vector3.up * 13f, new Vector2(13f, 5f), 5f,
                    yaw * Quaternion.Euler(R(-4f, 4f), 0f, R(-3f, 3f)), 0.8f);
                for (int k = 0; k < 5; k++)
                    ArquipelagoRuinKit.HangVine(gate + right * R(-5.5f, 5.5f) + face * 1.3f + Vector3.up * R(10f, 12.5f),
                        face, s_Random, R(1f, 1.8f));

                // Trilhos saindo de baixo do portão pelos últimos ~12 m do ramal
                for (int i = last; i > 0 && Vector3.Distance(SampleAt(path, i), end) < 12f; i--)
                {
                    Vector3 a = SampleAt(path, i), b = SampleAt(path, i - 1);
                    Vector3 d = b - a;
                    Quaternion along = Quaternion.LookRotation(d);
                    Vector3 side = Vector3.Cross(Vector3.up, new Vector3(d.x, 0f, d.z).normalized);
                    foreach (float s in new[] { -0.62f, 0.62f })
                        BlockMesh.ChamferBox(rails, (a + b) * 0.5f + side * s + Vector3.up * 0.06f,
                            new Vector3(0.08f, 0.1f, d.magnitude + 0.02f), along, 0.01f);
                    if (i % 2 == 0)
                        BlockMesh.ChamferBox(sleepers, a + Vector3.up * 0.02f, new Vector3(1.7f, 0.08f, 0.24f), along, 0.01f);
                }

                GridSceneKit.CreateObject(s_Prefix + "_Mina_Madeira", "Portao_Madeira", planks, wood, s_World, true);
                GridSceneKit.CreateObject(s_Prefix + "_Mina_Ferro", "Portao_Ferro", metal, iron, s_World, false);
                GridSceneKit.CreateObject(s_Prefix + "_Mina_Trilhos", "Trilhos", rails, iron, s_World, false);
                GridSceneKit.CreateObject(s_Prefix + "_Mina_Dormentes", "Dormentes", sleepers, wood, s_World, false);
            });

            BlockTrees(gate, 16f);
        }

        // Tábuas escuras e velhas (64 px = 4 m, faixas de 8 px), com veios, frestas e musgo subindo da barra
        static Material MineWood()
        {
            var plank = new Color(0.27f, 0.19f, 0.14f);
            Paint p = GridTextureKit.Tile(64, 64, 931, plank);
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                int board = x / 8;
                float grain = BosqueGroundArt.Fbm(x * 3 + board * 29, y, 9, 932);   // veio em pé
                Color c = plank * (0.82f + 0.3f * Mathf.Floor(grain * 4f) / 3f) * (0.9f + 0.1f * (board % 3));
                if (x % 8 == 0)
                    c *= 0.45f;
                if (BosqueGroundArt.Hash(x, y, 933) < 0.02f)
                    c *= 0.7f;
                float moss = BosqueGroundArt.Fbm(x, y, 6, 934) + y / 64f * 0.6f;
                if (moss < 0.42f)
                    c = Color.Lerp(c, new Color(0.13f, 0.28f, 0.24f), 0.65f);
                c.a = 1f;
                p.Set(x, y, c);
            }

            return GridTextureKit.Surface("Bosque_Mina_Madeira", p, Color.black);
        }

        static Material MineIron() => GridTextureKit.Surface("Bosque_Mina_Ferro",
            PaintMottled(935, new Color(0.13f, 0.12f, 0.13f), new Color(0.32f, 0.2f, 0.14f), 0.4f), Color.black);

        // ---------- 4→5: aqueduto partido ----------

        // Atravessando o caminho no meio dele, uma linha de arcos de 10 m com o canal em cima: os três vãos do meio
        // inteiros (o do caminho entre eles), o de uma ponta caído e o da outra partido no meio, com blocos no chão
        static void Aqueduct()
        {
            PathSpec path = FindPath("Sala4_5");
            if (path == null)
                return;
            int i = SampleAtFraction(path, 0.5f);
            Vector3 p = SampleAt(path, i), along = SampleDir(path, i);
            Vector3 axis = Vector3.Cross(Vector3.up, along);   // o aqueduto corre de lado ao caminho
            Quaternion yaw = Quaternion.LookRotation(axis);
            const float bay = 10f, pier = 1.6f, depth = 2.4f;
            float radius = (bay - pier) * 0.5f;
            float[] piers = { -25f, -15f, -5f, 5f, 15f, 25f };
            float ground = float.MinValue;
            foreach (float u in piers)
            {
                Vector3 q = p + axis * u;
                ground = Mathf.Max(ground, SurfaceAt(q.x, q.z));
            }

            float spring = Mathf.Max(p.y + 5.4f, ground + 2.5f);
            float deck = spring + radius + 1.4f;
            Debug.Log($"[Ícaro] Bosque: aqueduto em {p}, {deck - p.y:0.0} m acima do caminho.");

            Piece("Aqueduto", p + Vector3.up * deck, () =>
            {
                Vector3 At(float u, float y) => new Vector3(p.x, 0f, p.z) + axis * u + Vector3.up * y;

                // Pilares (o da ponta -25 só um toco, o de +25 partido a meia altura)
                foreach (float u in piers)
                {
                    Vector3 q = p + axis * u;
                    float low = SurfaceAt(q.x, q.z) - 1f;
                    float top = u < -20f ? low + 1f + R(1.5f, 2.5f) : u > 20f ? low + 1f + (spring - low) * 0.55f : spring;
                    BlockMesh.ChamferBox(s_Ruins.Pick(), At(u, (low + top) * 0.5f), new Vector3(depth, top - low, pier),
                        yaw, 0.08f);
                    if (top >= spring - 0.01f)
                        BlockMesh.ChamferBox(s_Ruins.Pick(), At(u, spring + 0.15f), new Vector3(depth + 0.4f, 0.3f, pier + 0.4f),
                            yaw, 0.05f);
                    BlockTrees(q, 5f);
                }

                // Vãos inteiros: -15..-5, -5..5 (sobre o caminho) e 5..15; o de 15..25 partido em 19
                void Span(float u0, float u1, float cut)
                {
                    float mid = (u0 + u1) * 0.5f;
                    int stones = 11;
                    for (int k = 0; k < stones; k++)
                    {
                        float a = -90f + (k + 0.5f) * (180f / stones);
                        float r = Mathf.Deg2Rad * a;
                        float u = mid + Mathf.Sin(r) * (radius + 0.4f);
                        if (u > cut)
                            continue;
                        Vector3 radial = Vector3.up * Mathf.Cos(r) + axis * Mathf.Sin(r);
                        Vector3 tangent = axis * Mathf.Cos(r) - Vector3.up * Mathf.Sin(r);
                        BlockMesh.ChamferBox(s_Ruins.Pick(), At(mid, spring) + radial * (radius + 0.4f),
                            new Vector3(depth, 0.8f, Mathf.PI * radius / stones + 0.03f),
                            Quaternion.LookRotation(tangent, radial), 0.05f);
                    }

                    // Tímpanos em faixas de 1 m, do extradorso até o canal
                    for (float u = u0 + pier * 0.5f; u < Mathf.Min(u1 - pier * 0.5f, cut); u += 1f)
                    {
                        float x = u + 0.5f - mid;
                        float bottom = spring + Mathf.Sqrt(Mathf.Max(0f, (radius + 0.8f) * (radius + 0.8f) - x * x));
                        float top = deck - 0.6f;
                        if (top - bottom > 0.1f)
                            BlockMesh.ChamferBox(s_Ruins.Pick(), At(u + 0.5f, (bottom + top) * 0.5f),
                                new Vector3(depth - 0.1f, top - bottom, 1.01f), yaw, 0.03f);
                    }

                    // Canal: laje e as duas paredinhas
                    float end = Mathf.Min(u1, cut);
                    float length = end - u0;
                    BlockMesh.ChamferBox(s_Ruins.Pick(), At((u0 + end) * 0.5f, deck - 0.3f),
                        new Vector3(depth + 0.3f, 0.6f, length + 0.02f), yaw, 0.04f);
                    foreach (float s in new[] { -1f, 1f })
                        BlockMesh.ChamferBox(s_Ruins.Pick(), At((u0 + end) * 0.5f, deck + 0.4f) + along * (s * (depth * 0.5f - 0.05f)),
                            new Vector3(0.4f, 0.8f, length + 0.02f), yaw, 0.04f);
                    for (int k = 0; k < 3; k++)
                        ArquipelagoRuinKit.HangVine(At(R(u0, end), deck - 0.6f) + along * (k % 2 == 0 ? 1.35f : -1.35f),
                            along * (k % 2 == 0 ? 1f : -1f), s_Random, R(1f, 1.8f));
                }

                Span(-15f, -5f, float.MaxValue);
                Span(-5f, 5f, float.MaxValue);
                Span(5f, 15f, float.MaxValue);
                Span(15f, 25f, 19f);

                // Blocos caídos debaixo dos vãos partidos
                foreach (float u in new[] { -22f, -19f, -17f, 20f, 22.5f, 24f })
                {
                    Vector3 q = p + axis * (u + R(-1f, 1f)) + along * R(-2.5f, 2.5f);
                    q.y = SurfaceAt(q.x, q.z) + 0.25f;
                    if (PathDistance(q) < 4.5f)
                        continue;
                    BlockMesh.ChamferBox(s_Ruins.Pick(), q, new Vector3(R(1f, 1.6f), R(0.6f, 0.9f), R(1.2f, 2f)),
                        Quaternion.Euler(R(-12f, 12f), R(0f, 360f), R(-12f, 12f)), 0.06f);
                }
            });

            for (float u = -25f; u <= 25f; u += 5f)
                BlockTrees(p + axis * u, 4.5f);
        }

        // ---------- 5→6: calçada antiga engolida pela mata ----------

        // No trecho do meio, lajes velhas inclinadas com o caminho (falta uma aqui e ali, o capim cresce no lugar),
        // muretas em degraus dos dois lados, quebradas e com trepadeiras, e pedestais com colunas partidas nas pontas
        static void OvergrownStairs()
        {
            PathSpec path = FindPath("Sala5_6");
            if (path == null)
                return;
            int i0 = SampleAtFraction(path, 0.3f), i1 = SampleAtFraction(path, 0.68f);
            Piece("Calcada_Antiga", SampleAt(path, (i0 + i1) / 2), () =>
            {
                float walked = 0f;
                int count = 0;
                for (int i = i0; i < i1; i++)
                {
                    walked += Vector2.Distance(path.Samples[i], path.Samples[i + 1]) * k_Cell;
                    if (walked < 2.2f)
                        continue;
                    walked = 0f;
                    count++;
                    Vector3 c = SampleAt(path, i), dir = SampleDir(path, i);
                    int ahead = Mathf.Min(path.Samples.Count - 1, i + 3), back = Mathf.Max(0, i - 3);
                    float slope = (path.Heights[ahead] - path.Heights[back]) /
                                  Mathf.Max(0.1f, Vector2.Distance(path.Samples[ahead], path.Samples[back]) * k_Cell);
                    Quaternion tilt = Quaternion.LookRotation(dir + Vector3.up * slope);
                    Vector3 side = Vector3.Cross(Vector3.up, dir);

                    if (s_Random.NextDouble() > 0.2)
                        BlockMesh.ChamferBox(s_Ruins.Pick(), c + Vector3.up * -0.2f, new Vector3(5.2f, 0.46f, 2.1f),
                            tilt * Quaternion.Euler(0f, R(-1.5f, 1.5f), 0f), 0.05f);
                    else
                        BlockMesh.ChamferBox(s_Ruins.Pick(), c + side * R(-1.5f, 1.5f) + Vector3.up * -0.2f,
                            new Vector3(1.8f, 0.46f, 1.4f), tilt * Quaternion.Euler(0f, R(10f, 30f), 0f), 0.05f);

                    // Muretas: um bloco horizontal por degrau, do lado de fora da calçada
                    foreach (float s in new[] { -1f, 1f })
                    {
                        if (s_Random.NextDouble() < 0.18)
                            continue;
                        float high = s_Random.NextDouble() < 0.25 ? R(0.3f, 0.55f) : 0.95f;
                        Vector3 w = c + side * (s * 3.45f);
                        float low = SurfaceAt(w.x, w.z) - 0.4f;
                        float top = c.y + high;
                        BlockMesh.ChamferBox(s_Ruins.Pick(), new Vector3(w.x, (low + top) * 0.5f, w.z),
                            new Vector3(0.65f, top - low, 2.25f), Quaternion.LookRotation(dir), 0.05f);
                        if (count % 3 == 0 && high > 0.9f)
                            ArquipelagoRuinKit.HangVine(new Vector3(w.x, top, w.z) + side * (s * 0.35f), side * s, s_Random,
                                R(0.7f, 1.1f));
                    }
                }

                // Pedestais com colunas partidas no começo e no fim
                foreach (int i in new[] { i0, i1 })
                {
                    Vector3 c = SampleAt(path, i), side = Vector3.Cross(Vector3.up, SampleDir(path, i));
                    foreach (float s in new[] { -1f, 1f })
                    {
                        Vector3 f = c + side * (s * 4.3f);
                        f.y = SurfaceAt(f.x, f.z);
                        BlockMesh.ChamferBox(s_Ruins.Pick(), f + Vector3.up * 0.6f, new Vector3(1.5f, 1.6f, 1.5f),
                            Quaternion.LookRotation(side), 0.08f);
                        if (s_Random.NextDouble() < 0.75)
                            ArquipelagoRuinKit.Column(s_Ruins, f + Vector3.up * 1.4f, R(1.6f, 3.4f), 0.5f, s_Random, true);
                    }
                }
            });
        }

        // ---------- 6→7: mirante da confluência ----------

        // No fim do ramal "Mirante", uma plataforma oitavada de pedra na altura do caminho, com o guarda-corpo em meia
        // volta virado para onde os dois rios se encontram
        static void Overlook()
        {
            PathSpec path = FindPath("Mirante");
            if (path == null)
                return;
            int last = path.Samples.Count - 1;
            Vector3 end = SampleAt(path, last), forward = SampleDir(path, last);
            Piece("Mirante_Confluencia", end, () =>
            {
                float top = end.y + 0.04f;
                float low = LowestGround(end.x - 4f, end.x + 4f, end.z - 4f, end.z + 4f) - 1f;
                BlockMesh.Extrude(s_Ruins.Pick(), new Vector3(end.x, (top + low) * 0.5f, end.z),
                    Quaternion.LookRotation(forward) * Quaternion.Euler(-90f, 0f, 0f),
                    BlockMesh.Chamfered(7.4f, 7.4f, 2.15f), top - low);
                // Cornija
                BlockMesh.Extrude(s_Ruins.Pick(), new Vector3(end.x, top - 0.25f, end.z),
                    Quaternion.LookRotation(forward) * Quaternion.Euler(-90f, 0f, 0f),
                    BlockMesh.Chamfered(7.9f, 7.9f, 2.3f), 0.3f);

                var colliders = new GameObject("Mirante_Colisao");
                colliders.transform.SetParent(s_World, false);
                colliders.AddComponent<IgnoreHitDetection>();
                var line = new List<Vector3>();
                Vector3 side = Vector3.Cross(Vector3.up, forward);
                for (float a = -100f; a <= 100.01f; a += 12.5f)
                {
                    float r = a * Mathf.Deg2Rad;
                    line.Add(new Vector3(end.x, top, end.z) + (forward * Mathf.Cos(r) + side * Mathf.Sin(r)) * 3.25f);
                }

                Railing(colliders.transform, line.ToArray());
                foreach (float s in new[] { -1f, 1f })
                {
                    Vector3 f = new Vector3(end.x, top, end.z) + side * (s * 3.1f) - forward * 1.6f;
                    ArquipelagoRuinKit.Column(s_Ruins, f, R(1.4f, 2.6f), 0.36f, s_Random, true);
                }
            });

            // Só a volta da plataforma fica sem árvores (pedido do usuário em 2026-11-17: o cone de 70 m que abria a
            // vista chegava à entrada do Portal e deixava um trecho desmatado atrás da parede invisível)
            BlockTrees(end, 7f);
            BlockTrees(end + forward * 8f, 4.3f);
        }

        // ---------- etapa 5: o Pé-de-Musgo rondando e o Méton nos caminhos ----------

        const string k_MossSet = "Assets/Icaro/Art/Sprites/Inimigos/Chefe_PeDeMusgo/Chefe_PeDeMusgo_Sprites.asset";

        // Marcas da planta v2: silhueta na outra margem (1→2), pegadas e rosnado (4→5), marcas de garra (7→8) e o
        // Méton esperando depois das salas 3 (no caminho 3→4) e 6 (no 6→7)
        static void Encounters()
        {
            var events = new GameObject("Acontecimentos").transform;
            events.SetParent(s_World, false);
            var set = UnityEditor.AssetDatabase.LoadAssetAtPath<EnemySpriteSet>(k_MossSet);
            if (!set)
                Debug.LogWarning("[Ícaro] Bosque: folha do Pé-de-Musgo não achada; o vulto da outra margem fica de fora.");

            // O vulto, as pegadas com o rosnado e os muros com garras saíram (pedido do usuário em 2026-11-18); o código
            // fica sem uso
            MetonSpot(events, "Sala3_4", P(455, 868), 3);
            MetonSpot(events, "Sala6_7", P(530, 1375), 6);
        }

        static int NearestSample(PathSpec path, Vector2 cell)
        {
            int best = 0;
            float distance = float.MaxValue;
            for (int i = 0; i < path.Samples.Count; i++)
            {
                float d = (path.Samples[i] - cell).sqrMagnitude;
                if (d < distance)
                {
                    distance = d;
                    best = i;
                }
            }

            return best;
        }

        static Transform Marker(Transform parent, string name, Vector3 position)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            return go.transform;
        }

        static Vector3 OnGround(Vector3 p)
        {
            p.y = SurfaceAt(p.x, p.z);
            return p;
        }

        // 1→2: do caminho, olhando para o Rio Oeste, o vulto parado na mata da outra margem
        static void MossSilhouette(Transform events, EnemySpriteSet set)
        {
            PathSpec path = FindPath("Sala1_2");
            River river = s_Rivers.Find(r => r.Name == "Rio_Oeste");
            if (path == null || river == null || !set)
                return;
            Vector3 trigger = SampleAt(path, NearestSample(path, P(245, 560)));
            int k = 0;
            float best = float.MaxValue;
            for (int i = 0; i < river.Points.Count; i++)
            {
                float d = (CellToWorld(river.Points[i]) - trigger).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    k = i;
                }
            }

            Vector3 water = CellToWorld(river.Points[k]);
            Vector3 across = water - trigger;
            across.y = 0f;
            across.Normalize();
            Vector3 source = OnGround(water + across * (river.HalfWidth + 16f));
            BlockTrees(source, 6f);
            var stalker = Marker(events, "PeDeMusgo_Silhueta", trigger).gameObject.AddComponent<MossStalkerEvent>();
            stalker.Kind = MossStalkerEvent.EventKind.Silhouette;
            stalker.Radius = 26f;
            stalker.Set = set;
            stalker.Source = Marker(stalker.transform, "Vulto", source);
            Debug.Log($"[Ícaro] Bosque: vulto do Pé-de-Musgo em {source} (gatilho em {trigger}).");
        }

        // 4→5: pegadas enormes atravessando o caminho de um lado da mata ao outro; ao passar por elas, o rosnado sai
        // da mata para onde vão e um baque mais longe
        static void MossFootprints(Transform events)
        {
            PathSpec path = FindPath("Sala4_5");
            if (path == null)
                return;
            int i = NearestSample(path, P(520, 1060));
            Vector3 c = SampleAt(path, i), along = SampleDir(path, i);
            Vector3 side = Vector3.Cross(Vector3.up, along);
            Vector3 walk = (side + along * 0.45f).normalized;   // cruza o caminho na diagonal
            Material print = FootprintMaterial();
            var mesh = new MeshData();
            for (int n = -4; n <= 4; n++)
            {
                Vector3 foot = c + walk * (n * 2.6f) + Vector3.Cross(Vector3.up, walk) * (n % 2 == 0 ? 0.9f : -0.9f);
                AddFootprint(mesh, foot, walk, n % 2 == 0);
            }

            Piece("Pegadas", c, () =>
                GridSceneKit.CreateObject(s_Prefix + "_Pegadas", "Pegadas", mesh, print, s_World, false, false));

            var growl = Marker(events, "PeDeMusgo_Rosnado", c).gameObject.AddComponent<MossStalkerEvent>();
            growl.Kind = MossStalkerEvent.EventKind.Growl;
            growl.Radius = 9f;
            growl.Source = Marker(growl.transform, "Rosnado", OnGround(c + walk * 30f) + Vector3.up * 3f);
            growl.Away = Marker(growl.transform, "Salto", OnGround(c + walk * 85f + along * 20f) + Vector3.up * 2f);
        }

        // Pegada de 2 x 3 m deitada no chão (grade de 3 x 4 que segue o relevo), a ponta para 'walk'
        static void AddFootprint(MeshData mesh, Vector3 foot, Vector3 walk, bool mirror)
        {
            Vector3 right = Vector3.Cross(Vector3.up, walk) * (mirror ? -1f : 1f);
            Quaternion turn = Quaternion.AngleAxis(R(-8f, 8f), Vector3.up);
            walk = turn * walk;
            right = turn * right;
            int start = mesh.Count;
            const int nx = 3, nz = 4;
            for (int z = 0; z <= nz; z++)
            for (int x = 0; x <= nx; x++)
            {
                float u = x / (float)nx, v = z / (float)nz;
                Vector3 p = foot + right * ((u - 0.5f) * 2f) + walk * ((v - 0.5f) * 3f);
                p.y = SurfaceAt(p.x, p.z) + 0.05f;
                mesh.Vertices.Add(p);
                mesh.Normals.Add(Vector3.up);
                mesh.Uvs.Add(new Vector2(u, v));
            }

            for (int z = 0; z < nz; z++)
            for (int x = 0; x < nx; x++)
            {
                int a = start + z * (nx + 1) + x, b = a + 1, d = a + nx + 1, e = d + 1;
                bool flip = mirror;
                mesh.Triangles.AddRange(flip ? new[] { a, b, d, b, e, d } : new[] { a, d, b, b, d, e });
            }
        }

        // Pixel art da pegada (32 x 48 = 2 x 3 m): calcanhar e planta afundados, três dedos com garras, a borda de
        // terra empurrada mais clara e musgo arrancado em volta
        static Material FootprintMaterial()
        {
            var p = new Paint(32, 48, 941, Color.clear, false);
            var deep = new Color(0.1f, 0.075f, 0.06f, 1f);
            var mud = new Color(0.2f, 0.15f, 0.11f, 1f);
            var rim = new Color(0.33f, 0.26f, 0.18f, 1f);
            var moss = new Color(0.14f, 0.27f, 0.2f, 1f);
            float Inside(float x, float y)
            {
                float best = Ellipse(x, y, 16f, 15f, 10f, 13f);                // planta e calcanhar
                best = Mathf.Min(best, Ellipse(x, y, 7f, 32f, 4.2f, 7f));     // dedo de fora
                best = Mathf.Min(best, Ellipse(x, y, 16f, 35f, 4.6f, 8f));    // dedo do meio
                best = Mathf.Min(best, Ellipse(x, y, 25f, 31f, 4.2f, 7f));    // dedo de dentro
                best = Mathf.Min(best, Ellipse(x, y, 6f, 41f, 1.5f, 3f));     // garras
                best = Mathf.Min(best, Ellipse(x, y, 16f, 45f, 1.6f, 3f));
                best = Mathf.Min(best, Ellipse(x, y, 26f, 40f, 1.5f, 3f));
                return best;
            }

            for (int y = 0; y < 48; y++)
            for (int x = 0; x < 32; x++)
            {
                float d = Inside(x + 0.5f, y + 0.5f) + (BosqueGroundArt.Hash(x, y, 942) - 0.5f) * 0.18f;
                Color c = Color.clear;
                if (d < 0.55f)
                    c = deep;
                else if (d < 1f)
                    c = mud;
                else if (d < 1.3f)
                    c = rim;
                else if (d < 1.6f && BosqueGroundArt.Hash(x, y, 943) < 0.45f)
                    c = moss;
                p.Set(x, y, c);
            }

            return GridTextureKit.Sprite("Bosque_Pegada_Musgo", p, Color.black);
        }

        static float Ellipse(float x, float y, float cx, float cy, float rx, float ry)
        {
            float dx = (x - cx) / rx, dy = (y - cy) / ry;
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        // 7→8: muros partidos ao lado do caminho com a face rasgada por quatro garras, e pedaços arrancados no chão
        static void MossClaws()
        {
            PathSpec path = FindPath("Sala7_8");
            if (path == null)
                return;
            Material scratch = ClawMaterial();
            int first = NearestSample(path, P(422, 1570));
            int second = SampleAtFraction(path, 0.78f);
            int n = 0;
            foreach (int i in new[] { first, second })
            {
                float s = n++ == 0 ? 1f : -1f;
                Vector3 c = SampleAt(path, i), along = SampleDir(path, i);
                Vector3 side = Vector3.Cross(Vector3.up, along) * s;
                Vector3 foot = OnGround(c + side * 4.6f);
                Quaternion face = Quaternion.LookRotation(-side);
                Piece("Muro_Garras", foot, () =>
                {
                    var marks = new MeshData();
                    for (int b = -1; b <= 1; b++)
                    {
                        float h = b == 1 ? R(1.6f, 2.2f) : R(3f, 3.6f);
                        Vector3 block = foot + along * (b * 1.95f);
                        block.y = Mathf.Min(foot.y, SurfaceAt(block.x, block.z)) - 0.4f;
                        BlockMesh.ChamferBox(s_Ruins.Pick(), block + Vector3.up * ((h + 0.4f) * 0.5f),
                            new Vector3(1.9f, h + 0.4f, 0.9f), face, 0.06f);
                    }

                    // As garras na face virada para o caminho (4 cm à frente dela)
                    Vector3 center = foot + Vector3.up * 1.5f - side * 0.49f - along * 0.98f;
                    Vector3 right = Vector3.Cross(Vector3.up, -side);
                    int start = marks.Count;
                    foreach (Vector3 corner in new[]
                             {
                                 center - right * 1.6f - Vector3.up * 1f, center + right * 1.6f - Vector3.up * 1f,
                                 center - right * 1.6f + Vector3.up * 1f, center + right * 1.6f + Vector3.up * 1f
                             })
                    {
                        marks.Vertices.Add(corner);
                        marks.Normals.Add(-side);
                    }

                    marks.Uvs.AddRange(new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) });
                    marks.Triangles.AddRange(new[] { start, start + 2, start + 1, start + 1, start + 2, start + 3 });
                    GridSceneKit.CreateObject(s_Prefix + "_Garras", "Garras", marks, scratch, s_World, false, false);

                    // Lascas arrancadas no chão, entre o muro e o caminho
                    for (int k = 0; k < 6; k++)
                    {
                        Vector3 chip = OnGround(foot - side * R(0.8f, 2.2f) + along * R(-2.5f, 2.5f)) + Vector3.up * 0.08f;
                        BlockMesh.ChamferBox(s_Ruins.Pick(), chip, new Vector3(R(0.25f, 0.5f), R(0.15f, 0.25f), R(0.3f, 0.6f)),
                            Quaternion.Euler(R(-20f, 20f), R(0f, 360f), R(-20f, 20f)), 0.03f);
                    }
                });
                BlockTrees(foot, 4f);
            }
        }

        // Pixel art das garras (52 x 38 = 3,2 x 2,4 m): quatro rasgos diagonais com a pedra clara por dentro e a beira
        // escura, mais fundos no meio
        static Material ClawMaterial()
        {
            var p = new Paint(52, 38, 951, Color.clear, false);
            var inner = new Color(0.62f, 0.6f, 0.55f, 1f);
            var mid = new Color(0.42f, 0.41f, 0.38f, 1f);
            var edge = new Color(0.1f, 0.1f, 0.1f, 1f);
            for (int g = 0; g < 4; g++)
            {
                float x0 = 8f + g * 10f, y0 = 34f - g * 1.5f;
                for (float t = 0f; t <= 1f; t += 0.01f)
                {
                    float x = x0 + t * 9f, y = y0 - t * 30f;
                    float width = Mathf.Sin(t * Mathf.PI) * 2.6f + 0.4f;
                    for (int dx = -4; dx <= 4; dx++)
                    {
                        int px = Mathf.RoundToInt(x + dx), py = Mathf.RoundToInt(y);
                        if (px < 0 || px >= 52 || py < 0 || py >= 38)
                            continue;
                        float d = Mathf.Abs(dx) / width;
                        if (d > 1.35f)
                            continue;
                        Color c = d < 0.45f ? inner : d < 1f ? mid : edge;
                        if (p.Pixels[py * 52 + px].a > 0f && c != edge && p.Pixels[py * 52 + px] == edge)
                            p.Set(px, py, c);
                        else if (p.Pixels[py * 52 + px].a == 0f || c == inner)
                            p.Set(px, py, c);
                    }
                }
            }

            return GridTextureKit.Sprite("Bosque_Garras_Musgo", p, Color.black);
        }

        // O Méton esperando à beira do caminho depois de uma sala (MerchantSpot com AfterRoom)
        static void MetonSpot(Transform events, string pathName, Vector2 cell, int room)
        {
            PathSpec path = FindPath(pathName);
            if (path == null)
                return;
            int i = NearestSample(path, cell);
            Vector3 c = SampleAt(path, i), side = Vector3.Cross(Vector3.up, SampleDir(path, i));
            Vector3 spot = OnGround(c + side * 1.8f);
            var merchant = Marker(events, $"Meton_Depois_Sala{room}", spot).gameObject.AddComponent<MerchantSpot>();
            merchant.AfterRoom = room;
            merchant.Radius = 35f;
            BlockTrees(spot, 3f);
        }

        // ---------- estátua, ruínas do vale e nascente do Rio Leste ----------

        // Guardião de Kairós de manto e capuz (2,45 m), as mãos juntas segurando uma ampulheta no peito, o rosto
        // escuro no fundo do capuz; um tom de pedra só (sem sorteio), pé no ponto dado, frente para 'yaw'
        static void RobedStatue(Vector3 foot, Quaternion yaw, float scale = 1f)
        {
            MeshData stone = s_Ruins.Tones[0], dark = s_Ruins.Dark;
            Vector3 up = Vector3.up * scale, fwd = yaw * Vector3.forward * scale, right = yaw * Vector3.right * scale;
            void Box(MeshData mesh, float x, float y, float z, Vector3 size, Quaternion turn, float chamfer) =>
                BlockMesh.ChamferBox(mesh, foot + right * x + up * y + fwd * z, size * scale, yaw * turn, chamfer * scale);
            Quaternion none = Quaternion.identity;

            Box(stone, 0f, 0.1f, 0f, new Vector3(1f, 0.2f, 0.7f), none, 0.04f);          // plinto
            Box(stone, 0f, 0.5f, 0f, new Vector3(0.86f, 0.6f, 0.58f), none, 0.08f);      // barra do manto
            Box(stone, 0f, 1.07f, 0.01f, new Vector3(0.78f, 0.56f, 0.52f), none, 0.08f);
            Box(stone, 0f, 1.55f, 0.01f, new Vector3(0.72f, 0.44f, 0.46f), none, 0.08f); // peito
            Box(stone, 0f, 1.84f, 0f, new Vector3(0.84f, 0.18f, 0.5f), none, 0.07f);     // ombros
            Box(stone, 0f, 2.12f, -0.03f, new Vector3(0.44f, 0.46f, 0.46f), none, 0.1f); // capuz
            Box(stone, 0f, 2.38f, -0.06f, new Vector3(0.28f, 0.14f, 0.3f), Quaternion.Euler(-12f, 0f, 0f), 0.05f);
            Box(dark, 0f, 2.08f, 0.2f, new Vector3(0.26f, 0.28f, 0.06f), none, 0.02f);   // rosto na sombra
            foreach (float s in new[] { -1f, 1f })
            {
                // Mangas descendo dos ombros até as mãos juntas
                Box(stone, s * 0.27f, 1.52f, 0.17f, new Vector3(0.2f, 0.56f, 0.24f),
                    Quaternion.Euler(-38f, 0f, s * 24f), 0.06f);
                Box(stone, s * 0.1f, 1.3f, 0.32f, new Vector3(0.14f, 0.12f, 0.16f), none, 0.04f);
            }

            // Ampulheta nas mãos
            Box(stone, 0f, 1.24f, 0.36f, new Vector3(0.2f, 0.05f, 0.18f), none, 0.01f);
            Box(stone, 0f, 1.32f, 0.36f, new Vector3(0.12f, 0.12f, 0.12f), Quaternion.Euler(0f, 45f, 0f), 0.03f);
            Box(stone, 0f, 1.45f, 0.36f, new Vector3(0.12f, 0.12f, 0.12f), Quaternion.Euler(0f, 45f, 0f), 0.03f);
            Box(stone, 0f, 1.53f, 0.36f, new Vector3(0.2f, 0.05f, 0.18f), none, 0.01f);
            // Dobras do manto na frente
            foreach (float x in new[] { -0.22f, 0f, 0.22f })
                Box(stone, x, 0.68f, 0.29f, new Vector3(0.07f, 0.9f, 0.06f), none, 0.02f);
        }

        // Mais da ruína do vale (o caminho da escadaria à sala 1): um piso de lajes partido, uma coluna tombada em
        // tambores, a estátua caída e o degrau de um embasamento atrás do muro
        static void MoreValleyRuins()
        {
            Vector2 glade = k_RuinsGlade;
            Vector3 floor = OnSurface(CellToWorld(glade + new Vector2(-1f, -3f)));
            Piece("Piso_Ruina", floor, () =>
            {
                for (int x = -2; x <= 2; x++)
                for (int z = -1; z <= 1; z++)
                {
                    if (s_Random.NextDouble() < 0.3)
                        continue;
                    Vector3 p = floor + new Vector3(x * 1.95f + R(-0.08f, 0.08f), 0f, z * 1.95f + R(-0.08f, 0.08f));
                    if (!FreeSpot(p, 3.5f))
                        continue;
                    p.y = SurfaceAt(p.x, p.z) - 0.08f;
                    BlockMesh.ChamferBox(s_Ruins.Pick(), p, new Vector3(1.85f, 0.36f, 1.85f),
                        Quaternion.Euler(R(-3f, 3f), R(-4f, 4f), R(-3f, 3f)), 0.05f);
                }
            });

            Vector3 drums = OnSurface(CellToWorld(glade + new Vector2(3.5f, -1.5f)));
            if (FreeSpot(drums, 3.5f))
            {
                Piece("Coluna_Tombada", drums, () =>
                    ArquipelagoRuinKit.FallenDrums(s_Ruins, drums, Quaternion.Euler(0f, R(0f, 360f), 0f), 0.6f, s_Random));
                BlockTrees(drums, 3.5f);
            }

            Vector3 statue = OnSurface(CellToWorld(glade + new Vector2(-3.5f, 6f)));
            if (FreeSpot(statue, 3f))
            {
                Piece("Estatua_Caida", statue, () => BrokenStatue(statue, Vector3.back, 1));
                BlockTrees(statue, 3.5f);
            }

            // Degraus de um embasamento atrás do muro (o templo que ficava ali)
            Vector3 podium = OnSurface(CellToWorld(glade + new Vector2(9.5f, 3f)));
            if (FreeSpot(podium, 4f))
            {
                Piece("Embasamento", podium, () =>
                {
                    Quaternion yaw = Quaternion.Euler(0f, 75f, 0f);
                    float low = podium.y - 0.6f;
                    for (int k = 0; k < 3; k++)
                    {
                        float top = podium.y + 0.3f + k * 0.35f;
                        BlockMesh.ChamferBox(s_Ruins.Pick(), podium + yaw * new Vector3(0f, 0f, k * 0.7f) +
                                                             Vector3.up * ((top + low) * 0.5f - podium.y),
                            new Vector3(9f - k * 0.8f, top - low, 4.2f - k * 0.7f), yaw, 0.06f);
                    }
                });
                BlockTrees(podium, 5f);
            }
        }

        // Nascente do Rio Leste: a água sai de uma gruta baixa no fundo do precipício (boca de rocha com uma laje por
        // cima, o fundo escuro), com pedras em volta do poço
        static void EastSpring()
        {
            River river = s_Rivers.Find(r => r.Name == "Rio_Leste");
            if (river == null || river.Points.Count < 6)
                return;
            Vector3 source = OnSurface(CellToWorld(river.Points[0]));
            Vector3 flow = CellToWorld(river.Points[5]) - CellToWorld(river.Points[0]);
            flow.y = 0f;
            flow.Normalize();
            Vector3 back = -flow, side = Vector3.Cross(Vector3.up, flow);
            Vector3 mouth = source + back * (river.Pool + 1f);
            mouth.y = SurfaceAt(mouth.x, mouth.z);
            Piece("Nascente_Leste", mouth, () =>
            {
                Quaternion yaw = Quaternion.LookRotation(flow);
                BlockMesh.ChamferBox(s_Ruins.Dark, mouth + back * 1.2f + Vector3.up * 1.6f, new Vector3(5f, 4f, 0.4f), yaw, 0.05f);
                foreach (float s in new[] { -1f, 1f })
                {
                    RockPile(mouth + side * (s * 4.2f), R(3.5f, 4.5f), R(6f, 8f), flow);
                    RockPile(mouth + side * (s * 7f) + flow * 3f, R(3f, 4f), R(3f, 5f), flow);
                }

                ArquipelagoRuinKit.Pillar(s_Rocks.Pick(), mouth + Vector3.up * 5.2f + back * 0.4f, new Vector2(9.5f, 4f), 2.4f,
                    yaw * Quaternion.Euler(R(-5f, 5f), 0f, R(-4f, 4f)), 0.6f);
                RockPile(mouth + back * 3f + Vector3.up * 5f, R(7f, 9f), R(6f, 8f), flow);
                for (int k = 0; k < 4; k++)
                    ArquipelagoRuinKit.HangVine(mouth + side * R(-3.5f, 3.5f) + flow * 1.6f + Vector3.up * R(5.6f, 6.4f), flow,
                        s_Random, R(0.9f, 1.4f));
                for (int k = 0; k < 8; k++)
                {
                    float a = R(-110f, 110f) * Mathf.Deg2Rad;
                    Vector3 p = source + (flow * Mathf.Cos(a) + side * Mathf.Sin(a)) * (river.Pool + R(0.2f, 1.2f));
                    ArquipelagoRuinKit.IrregularRock(s_Rocks, OnSurface(p), R(0.8f, 1.6f), s_Random);
                }
            });
        }
    }
}
