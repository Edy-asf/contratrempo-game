using Unity.FPS.Game;
using UnityEditor;
using UnityEngine;
using MeshData = Icaro.EditorTools.GridSceneKit.MeshData;
using Paint = Icaro.EditorTools.GridTextureKit.Paint;

namespace Icaro.EditorTools
{
    // 5 Pedreira de Cristal (planta v3; pedido do usuário em 2026-11-21, no lugar da Encosta em Terraços; modo "veios
    // vivos" e o Carrapato de Cristal, escolhas do usuário): a pedreira dos mineiros em três bancadas cortadas na rocha
    // (0, 2,4 e 4,8 m, subindo de oeste para leste, com as faces de rocha à mostra e três rampas). Nas faces cortadas e
    // no chão ficam os veios de cristal (CrystalVein): começam apagados e brotam na luta, acelerando o tempo; quebrados
    // a tiros, baixam o multiplicador (QuarryObjective). Em volta, o trabalho largado: pilhas de blocos cortados, uma
    // cábrea de madeira com um bloco pendurado, trilhos com uma vagoneta de cristal e lascas de cristal acesas presas nas
    // faces. Tudo em peças soltas (Pedreira_*, Veio_Cristal) com sorteio próprio (5501).
    public static partial class BosqueBuilder
    {
        const float k_Bench = 2.4f;

        static void ShapeQuarry(Arena a)
        {
            foreach (Vector2Int cell in Cells(a))
            {
                float x = cell.x + 0.5f - a.Center.x - 1.5f * Mathf.Sin((cell.y + 0.5f - a.Shift.y) * 0.35f);
                s_Height[cell.x, cell.y] = x > 9f ? 2f * k_Bench : x > 0f ? k_Bench : 0f;
            }

            AddRamp(a, a.Center + new Vector2(4f, -8f), V(-1, 0), 6, 1, 0f, k_Bench, false);
            AddRamp(a, a.Center + new Vector2(4f, 8f), V(-1, 0), 6, 1, 0f, k_Bench, false);
            AddRamp(a, a.Center + new Vector2(13f, 1f), V(-1, 0), 6, 1, k_Bench, 2f * k_Bench, false);
        }

        static void DressQuarry(Arena a)
        {
            System.Random saved = s_Random;
            s_Random = new System.Random(5501);
            try
            {
                Material glow = CrystalMaterial(), dead = DeadCrystalMaterial(), wood = MineWood(), alloy = LiftAlloy();
                int vein = 0;

                // Veios nas faces cortadas (fora das rampas) e afloramentos soltos no chão de cada bancada
                foreach (float dz in new[] { -13f, -3f, 3f, 13f })
                    FaceVein(a, dz, -4f, 0f, k_Bench, glow, dead, vein++);
                foreach (float dz in new[] { -11f, -5f, 5f, 11f })
                    FaceVein(a, dz, 4f, k_Bench, 2f * k_Bench, glow, dead, vein++);
                foreach (Vector2 p in new[] { new Vector2(-8f, -5f), new Vector2(-13f, 5f), new Vector2(5f, -4f),
                             new Vector2(14f, -8f), new Vector2(13f, 9f) })
                    FloorVein(a, p, glow, dead, vein++);

                // Lascas de cristal acesas presas nas faces, entre os veios (só cenário)
                foreach (float dz in new[] { -8.5f, 0f, 8.5f })
                    FaceCrystals(a, dz, -4f, 0f, k_Bench, glow);
                foreach (float dz in new[] { -8f, 8f })
                    FaceCrystals(a, dz, 4f, k_Bench, 2f * k_Bench, glow);

                // Blocos cortados empilhados, a cábrea, os trilhos e o cascalho
                BlockStack(a, new Vector2(-12f, -10f), 0f, 20f);
                BlockStack(a, new Vector2(-15f, 1f), 0f, 95f);
                BlockStack(a, new Vector2(6f, 12f), k_Bench, -15f);
                BlockStack(a, new Vector2(15f, -13f), 2f * k_Bench, 60f);
                QuarryCrane(a, new Vector2(11.5f, 6.5f), wood);
                QuarryRails(a, glow, alloy);
                RockCluster(Spot(a, -3f, -11f, 0f), 2f, 4);
                RockCluster(Spot(a, 7f, 3f, k_Bench), 1.8f, 3);
                RockCluster(Spot(a, -10f, 12f, 0f), 2.2f, 4);

                Perch(a, Spot(a, -15f, -4f, 0f), 0f);
                Perch(a, Spot(a, -14f, 11f, 0f), 0f);
                Perch(a, Spot(a, 7f, -13f, k_Bench), k_Bench);
                Perch(a, Spot(a, 15f, 2f, 2f * k_Bench), 2f * k_Bench);
                ArenaTrees(a, 3);
            }
            finally
            {
                s_Random = saved;
            }
        }

        // Objetivo da sala (depois dos ajustes manuais: pega os veios que ficaram, movidos e copiados)
        static void AttachQuarryObjective(Arena a, RoomManager room)
        {
            if (a.Number != 5)
                return;
            var objective = room.gameObject.AddComponent<QuarryObjective>();
            Vector3 center = Spot(a, 0f, 0f, 0f);
            var veins = new System.Collections.Generic.List<CrystalVein>();
            foreach (CrystalVein vein in s_World.GetComponentsInChildren<CrystalVein>(true))
            {
                Vector3 d = vein.transform.position - center;
                d.y = 0f;
                if (d.magnitude < Mathf.Max(a.RadiusX, a.RadiusZ) * k_Cell + 10f)
                    veins.Add(vein);
            }

            objective.Veins = veins.ToArray();
            // Carrapatos e Roedores de Cristal (desde 2026-11-25 os dois só caçam o jogador)
            CarrapatoDefinition tick = CombatAssetsBuilder.Carrapato;
            RoedorDefinition mole = CombatAssetsBuilder.Roedor;
            var extra = new System.Collections.Generic.List<CombatBalance.SpawnWeight>();
            if (tick)
                extra.Add(new CombatBalance.SpawnWeight { Enemy = tick, Weight = 4f });
            if (mole)
                extra.Add(new CombatBalance.SpawnWeight { Enemy = mole, Weight = 4f });
            else
                Debug.LogWarning("[Ícaro] Pedreira de Cristal: a ficha do Roedor não existe ainda; rode \"Ícaro > Gerar prefabs\".");
            objective.Extra = extra.ToArray();
            if (!tick)
                Debug.LogWarning("[Ícaro] Pedreira de Cristal: a ficha do Carrapato não existe ainda; rode \"Ícaro > Gerar prefabs\".");
            Debug.Log($"[Ícaro] Pedreira de Cristal: {veins.Count} veios.");
        }

        // ---------- faces ----------

        // Ponto da face cortada entre 'low' e 'high' na linha dz da sala, procurando de 'fromDx' para o leste: onde o
        // chão passa do meio da altura; 'foot' fica no pé dela, no chão de baixo
        static bool FindFace(Arena a, float dz, float fromDx, float low, float high, out Vector3 face, out Vector3 foot)
        {
            float mid = a.Base + (low + high) * 0.5f;
            for (float dx = fromDx; dx < fromDx + 20f; dx += 0.1f)
            {
                Vector3 p = Spot(a, dx, dz, 0f);
                if (SurfaceAt(p.x, p.z) < mid)
                    continue;
                face = p;
                face.y = a.Base + low;
                foot = p + Vector3.left * 0.7f;
                foot.y = LowestGround(p + Vector3.left * 2.2f, 1f);
                return true;
            }

            face = foot = Vector3.zero;
            return false;
        }

        static void FaceVein(Arena a, float dz, float fromDx, float low, float high, Material glow, Material dead, int index)
        {
            if (!FindFace(a, dz, fromDx, low, high, out _, out Vector3 foot))
                return;
            a.Reserved.Add(foot);
            BuildVein(foot, Quaternion.LookRotation(Vector3.left), false, glow, dead, index);
        }

        static void FloorVein(Arena a, Vector2 at, Material glow, Material dead, int index)
        {
            Vector3 foot = Spot(a, at.x, at.y, 0f);
            foot.y = LowestGround(foot, 1.2f);
            Vector3 toCenter = Spot(a, 0f, 0f, 0f) - foot;
            toCenter.y = 0f;
            a.Reserved.Add(foot);
            BuildVein(foot, Quaternion.LookRotation(toCenter.normalized), true, glow, dead, index);
        }

        // Um veio: toco escuro (sempre à vista), o cristal aceso (brota e quebra; leva os tiros), a luz e o ponto onde o
        // Carrapato gruda. 'round': afloramento solto, com lascas para todos os lados; senão, encostado na face (a
        // frente do objeto é para fora dela)
        static void BuildVein(Vector3 foot, Quaternion facing, bool round, Material glow, Material dead, int index)
        {
            Piece("Veio_Cristal", foot, () =>
            {
                var root = new GameObject("Veio_Cristal");
                root.transform.SetParent(s_World, false);
                root.transform.SetPositionAndRotation(foot, facing);
                var health = root.AddComponent<Health>();
                health.MaxHealth = 160f;
                root.AddComponent<DamageReporter>();
                var vein = root.AddComponent<CrystalVein>();

                // As lascas: bases em volta do pé, apontando para cima e para fora
                var lit = new MeshData();
                var stump = new MeshData();
                int count = round ? 7 : 6;
                for (int k = 0; k < count; k++)
                {
                    float ang = round ? k * Mathf.PI * 2f / count + R(-0.3f, 0.3f) : Mathf.Lerp(-1.1f, 1.1f, k / (count - 1f));
                    Vector3 side = round
                        ? new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang))
                        : new Vector3(Mathf.Sin(ang), 0f, 0.35f);
                    Vector3 basePos = side * R(0.15f, 0.55f) + (round ? Vector3.zero : Vector3.back * 0.25f);
                    Vector3 dir = Vector3.up + side * R(0.35f, 0.8f);
                    float length = k == count / 2 ? R(2.2f, 2.7f) : R(1.1f, 2f);
                    VeinShard(lit, basePos, dir, R(0.16f, 0.3f), length);
                    VeinShard(stump, basePos, dir, R(0.18f, 0.3f), R(0.35f, 0.65f));
                }

                for (int k = 0; k < 4; k++)
                {
                    float ang = R(0f, Mathf.PI * 2f);
                    var side = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang) * (round ? 1f : 0.4f) + (round ? 0f : 0.3f));
                    VeinShard(lit, side * R(0.5f, 0.9f), Vector3.up * 0.6f + side, R(0.08f, 0.14f), R(0.4f, 0.8f));
                }

                var deadObject = GridSceneKit.CreateObject($"{s_Prefix}_Pedreira_Veio_{index}_Toco", "Toco", stump, dead,
                    root.transform, false);
                var litRoot = new GameObject("Aceso").transform;
                litRoot.SetParent(root.transform, false);
                GridSceneKit.CreateObject($"{s_Prefix}_Pedreira_Veio_{index}_Aceso", "Cristal", lit, glow, litRoot, false,
                    false);
                var box = litRoot.gameObject.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, 1.1f, round ? 0f : 0.2f);
                box.size = round ? new Vector3(1.8f, 2.2f, 1.8f) : new Vector3(2f, 2.2f, 1.1f);
                litRoot.gameObject.AddComponent<Damageable>();

                var light = new GameObject("Luz").AddComponent<Light>();
                light.transform.SetParent(litRoot, false);
                light.transform.localPosition = new Vector3(0f, 1.4f, round ? 0f : 0.7f);
                light.type = LightType.Point;
                light.color = new Color(0.72f, 0.5f, 1f);
                light.range = 7f;
                light.intensity = 2f;
                light.shadows = LightShadows.None;

                var anchor = new GameObject("Ancora").transform;
                anchor.SetParent(root.transform, false);
                anchor.localPosition = new Vector3(0f, 0f, round ? 1.8f : 1.6f);

                vein.Lit = litRoot;
                vein.Dead = deadObject;
                vein.Glow = light;
                vein.Anchor = anchor;

                // O cristal aceso cresce e encolhe em jogo: nada estático nele
                foreach (Transform t in litRoot.GetComponentsInChildren<Transform>(true))
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
                GameObjectUtility.SetStaticEditorFlags(root, 0);
            });
        }

        // Lascas acesas presas na face, com a base dentro da rocha (só cenário)
        static void FaceCrystals(Arena a, float dz, float fromDx, float low, float high, Material glow)
        {
            if (!FindFace(a, dz, fromDx, low, high, out Vector3 face, out _))
                return;
            Vector3 at = face + Vector3.up * R(0.8f, 1.4f);
            Piece("Pedreira_Cristais_Face", at, () =>
            {
                var mesh = new MeshData();
                for (int k = 0; k < 5; k++)
                {
                    Vector3 basePos = at + new Vector3(0.2f, R(-0.5f, 0.6f), R(-0.8f, 0.8f));
                    Vector3 dir = Vector3.left + Vector3.up * R(0.2f, 0.9f) + Vector3.forward * R(-0.4f, 0.4f);
                    VeinShard(mesh, basePos, dir, R(0.08f, 0.18f), R(0.5f, 1.1f));
                }

                GridSceneKit.CreateObject($"{s_Prefix}_Pedreira_Cristais_{Mathf.RoundToInt(at.x)}_{Mathf.RoundToInt(at.z)}",
                    "Cristais", mesh, glow, s_World, false, false);
            });
        }

        // ---------- trabalho largado ----------

        // Blocos cortados em fileiras, dois de altura, assentados no chão
        static void BlockStack(Arena a, Vector2 at, float level, float yaw)
        {
            Vector3 center = Spot(a, at.x, at.y, level);
            center.y = LowestGround(center, 2f);
            a.Reserved.Add(center);
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            Piece("Pedreira_Blocos", center, () =>
            {
                var size = new Vector3(1.5f, 0.8f, 0.9f);
                int rows = 2 + s_Random.Next(2);
                for (int r = 0; r < rows; r++)
                for (int k = 0; k < 2; k++)
                {
                    int layers = k == 1 && r == rows - 1 ? 1 : 2;
                    for (int l = 0; l < layers; l++)
                    {
                        Vector3 p = center + rot * new Vector3((r - (rows - 1) * 0.5f) * 1.6f, 0.4f + l * 0.82f,
                            (k - 0.5f) * 1f);
                        BlockMesh.ChamferBox(s_Ruins.Pick(), p, size, rot * Quaternion.Euler(0f, R(-3f, 3f), 0f), 0.05f);
                    }
                }

                // Um bloco caído de lado, perto
                Vector3 fallen = center + rot * new Vector3(rows * 0.9f + 0.8f, 0f, R(-0.6f, 0.6f));
                fallen.y = LowestGround(fallen, 0.9f);
                RestBlock(fallen, size, rot * Quaternion.Euler(R(-8f, 8f), R(20f, 60f), R(70f, 85f)));
            });
        }

        // Cábrea: tripé de troncos na beira da bancada de cima (um pé na bancada de baixo), com a corda e um bloco
        // pendurado sobre o vão
        static void QuarryCrane(Arena a, Vector2 at, Material wood)
        {
            Vector3 c = Spot(a, at.x, at.y, 2f * k_Bench);
            c.y = SurfaceAt(c.x, c.z);
            a.Reserved.Add(c);
            Piece("Pedreira_Cabrea", c, () =>
            {
                var beams = new MeshData();
                Vector3 apex = c + new Vector3(-2.2f, 5.6f, 0f);
                Vector3 f1 = c + new Vector3(0.8f, 0f, -1.8f), f2 = c + new Vector3(0.8f, 0f, 1.8f);
                Vector3 f3 = c + new Vector3(-4.6f, 0f, 0f);
                f1.y = SurfaceAt(f1.x, f1.z) - 0.1f;
                f2.y = SurfaceAt(f2.x, f2.z) - 0.1f;
                f3.y = SurfaceAt(f3.x, f3.z) - 0.1f;
                foreach (Vector3 f in new[] { f1, f2, f3 })
                    Beam(beams, f, apex + (f - apex).normalized * -0.25f, 0.22f);
                // Travessa e a roldana no alto, corda até o bloco
                Beam(beams, Vector3.Lerp(f1, apex, 0.35f), Vector3.Lerp(f2, apex, 0.35f), 0.14f);
                Beam(beams, apex + new Vector3(-0.2f, -0.1f, -0.3f), apex + new Vector3(-0.2f, -0.1f, 0.3f), 0.2f);
                Vector3 hook = apex + Vector3.down * 2.6f;
                Beam(beams, apex + Vector3.down * 0.2f, hook, 0.05f);
                Beam(beams, hook + new Vector3(-0.5f, -0.2f, 0f), hook + new Vector3(0.5f, -0.2f, 0f), 0.05f);
                GridSceneKit.CreateObject($"{s_Prefix}_Pedreira_Cabrea_Madeira", "Madeira", beams, wood, s_World, true);
                BlockMesh.ChamferBox(s_Ruins.Pick(), hook + Vector3.down * 0.65f, new Vector3(1.2f, 0.8f, 0.8f),
                    Quaternion.Euler(0f, 12f, 0f), 0.05f);
            });
        }

        // Trilhos na bancada de baixo, do pé da face até perto da entrada, com uma vagoneta cheia de cristal
        static void QuarryRails(Arena a, Material glow, Material alloy)
        {
            Vector3 start = Spot(a, -6f, -12f, 0f), end = Spot(a, -6f, 0f, 0f);
            Piece("Pedreira_Trilhos", (start + end) * 0.5f, () =>
            {
                var iron = new MeshData();
                Vector3 dir = (end - start).normalized;
                Vector3 side = Vector3.Cross(Vector3.up, dir);
                float length = Vector3.Distance(start, end);
                Quaternion yaw = Quaternion.LookRotation(dir);
                for (float s = 0f; s <= length; s += 0.8f)
                {
                    Vector3 p = start + dir * s;
                    p.y = SurfaceAt(p.x, p.z);
                    BlockMesh.ChamferBox(s_Ruins.Pick(), p + Vector3.up * 0.04f, new Vector3(1.5f, 0.12f, 0.3f),
                        yaw * Quaternion.Euler(0f, R(-3f, 3f), 0f), 0.03f);
                    foreach (float k in new[] { -1f, 1f })
                        BlockMesh.Box(iron, p + side * (k * 0.45f) + Vector3.up * 0.15f, new Vector3(0.08f, 0.1f, 0.82f), yaw);
                }

                GridSceneKit.CreateObject($"{s_Prefix}_Pedreira_Trilhos_Ferro", "Ferro", iron, alloy, s_World, true);
            });

            Vector3 cart = Vector3.Lerp(start, end, 0.45f);
            cart.y = SurfaceAt(cart.x, cart.z) + 0.1f;
            Piece("Pedreira_Vagoneta", cart, () =>
            {
                var iron = new MeshData();
                var crystals = new MeshData();
                Quaternion yaw = Quaternion.LookRotation(end - start);
                BlockMesh.ChamferBox(iron, cart + Vector3.up * 0.55f, new Vector3(1.1f, 0.12f, 1.9f), yaw, 0.02f);
                foreach (float s in new[] { -1f, 1f })
                {
                    BlockMesh.ChamferBox(iron, cart + yaw * new Vector3(s * 0.56f, 0.95f, 0f), new Vector3(0.08f, 0.8f, 2f),
                        yaw * Quaternion.Euler(0f, 0f, s * -8f), 0.02f);
                    BlockMesh.ChamferBox(iron, cart + yaw * new Vector3(0f, 0.95f, s * 0.98f), new Vector3(1.2f, 0.8f, 0.08f),
                        yaw * Quaternion.Euler(s * 8f, 0f, 0f), 0.02f);
                    foreach (float w in new[] { -1f, 1f })
                        BlockMesh.Prism(iron, cart + yaw * new Vector3(s * 0.52f - s * 0.06f, 0.24f, w * 0.6f), yaw * Vector3.right * s,
                            0.1f, 0.24f, 10);
                    BlockMesh.Box(iron, cart + yaw * new Vector3(0f, 0.3f, s * 0.6f), new Vector3(1.15f, 0.08f, 0.08f), yaw);
                    BlockMesh.Box(iron, cart + yaw * new Vector3(0f, 0.42f, s * 0.6f), new Vector3(0.6f, 0.2f, 0.12f), yaw);
                }

                for (int k = 0; k < 8; k++)
                {
                    Vector3 p = cart + yaw * new Vector3(R(-0.35f, 0.35f), 0.62f, R(-0.7f, 0.7f));
                    VeinShard(crystals, p, Vector3.up + new Vector3(R(-0.4f, 0.4f), 0f, R(-0.4f, 0.4f)), R(0.07f, 0.13f), R(0.4f, 0.8f));
                }

                GridSceneKit.CreateObject($"{s_Prefix}_Pedreira_Vagoneta_Ferro", "Ferro", iron, alloy, s_World, true);
                GridSceneKit.CreateObject($"{s_Prefix}_Pedreira_Vagoneta_Cristais", "Cristais", crystals, glow, s_World,
                    false, false);
            });
        }

        // ---------- cristal ----------

        // Lasca de cristal de seis faces de 'basePos' na direção 'dir' (a base um pouco enterrada): corpo, ombro e ponta
        static void VeinShard(MeshData mesh, Vector3 basePos, Vector3 dir, float radius, float length)
        {
            dir.Normalize();
            Vector3 u = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            Vector3 w = Vector3.Cross(dir, u);
            const int sides = 6;
            var ring0 = new Vector3[sides];
            var ring1 = new Vector3[sides];
            float twist = R(0f, 1f);
            for (int k = 0; k < sides; k++)
            {
                float ang = (k + twist) * Mathf.PI * 2f / sides;
                Vector3 off = Mathf.Cos(ang) * u + Mathf.Sin(ang) * w;
                ring0[k] = basePos - dir * (0.15f * length) + off * radius;
                ring1[k] = basePos + dir * (0.72f * length) + off * (radius * 0.85f);
            }

            Vector3 tip = basePos + dir * length;
            for (int k = 0; k < sides; k++)
            {
                int n = (k + 1) % sides;
                ShardTri(mesh, basePos, dir, ring0[k], ring0[n], ring1[n]);
                ShardTri(mesh, basePos, dir, ring0[k], ring1[n], ring1[k]);
                ShardTri(mesh, basePos, dir, ring1[k], ring1[n], tip);
            }
        }

        // Triângulo com a face virada para fora do eixo da lasca
        static void ShardTri(MeshData mesh, Vector3 axisPoint, Vector3 axis, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            Vector3 centroid = (a + b + c) / 3f;
            Vector3 outward = centroid - (axisPoint + axis * Vector3.Dot(centroid - axisPoint, axis));
            if (Vector3.Dot(n, outward) < 0f)
            {
                (b, c) = (c, b);
                n = -n;
            }

            n.Normalize();
            int i = mesh.Count;
            mesh.Vertices.Add(a);
            mesh.Vertices.Add(b);
            mesh.Vertices.Add(c);
            mesh.Normals.Add(n);
            mesh.Normals.Add(n);
            mesh.Normals.Add(n);
            mesh.Uvs.Add(new Vector2(0f, 0f));
            mesh.Uvs.Add(new Vector2(1f, 0f));
            mesh.Uvs.Add(new Vector2(0.5f, 1f));
            mesh.Triangles.Add(i);
            mesh.Triangles.Add(i + 1);
            mesh.Triangles.Add(i + 2);
        }

        // Cristal apagado dos veios quebrados: lilás bem escuro, sem brilho
        static Material DeadCrystalMaterial()
        {
            var deep = new Color(0.13f, 0.09f, 0.2f);
            Paint p = GridTextureKit.Tile(16, 16, 961, deep);
            for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                float band = Mathf.Floor(BosqueGroundArt.Fbm(x * 2, y, 5, 962) * 4f) / 3f;
                Color c = Color.Lerp(deep, new Color(0.3f, 0.24f, 0.4f), band * 0.6f);
                if (x % 4 == 0)
                    c = Color.Lerp(c, new Color(0.45f, 0.4f, 0.55f), 0.35f);
                c.a = 1f;
                p.Set(x, y, c, true);
            }

            return GridTextureKit.Surface("Bosque_Cristal_Apagado", p, Color.black);
        }
    }
}
