using UnityEditor;
using UnityEngine;
using MeshData = Icaro.EditorTools.GridSceneKit.MeshData;
using Paint = Icaro.EditorTools.GridTextureKit.Paint;

namespace Icaro.EditorTools
{
    // Elevador de cristal dos mineiros (planta v3, etapa 2, pedido do usuário em 2026-11-21; refeito no mesmo dia, pedido
    // do usuário: o de treliça, madeira, cabo e guincho foi recusado, ele quis algo mágico movido pelo cristal). Torre de
    // ressonância na beira do paredão ao norte da sala 7: quatro pilares de pedra lavrada com veios lilás acesos, cintas
    // com runas, duas colunas-guia de liga, o tabuleiro de pedra no alto e, por cima, a coroa com um cristal pendurado.
    // A plataforma é uma laje de pedra que flutua sobre um cristal lilás preso em garras, com dois anéis de runas girando
    // em volta dele; não tem cabo. Na sala, no lugar da casa do guincho, um altar com um cristal apagado: o jogador o
    // desperta (LiftObjective), um feixe lilás corre do altar até a coroa e a plataforma sobe do pé da torre durante a
    // música da sala; limpa a sala, ele desce nela (CargoLift) até o chão, sem quebrar (desde 2026-12-08; sobe e desce de novo).
    // A torre (com a ponte, o mecanismo e a plataforma) e o altar são peças soltas (ajustes manuais). Sem sorteios do
    // mapa: o resto do Bosque nasce igual.
    public static partial class BosqueBuilder
    {
        static readonly Vector2 k_LiftTower = P(430, 1537);   // centro da torre, no talude (~24 m além da beira)
        static readonly Vector2 k_LiftTop = P(430, 1507);     // fim do caminho no alto, antes da beira
        const float k_TowerHalf = 4.5f;       // meia largura da torre (de eixo a eixo dos pilares)
        const float k_ShaftHalf = 2.45f;      // meia largura do poço da plataforma no tabuleiro
        const float k_CageHalf = 2.3f;        // meia largura da plataforma
        const float k_CrownHeight = 7.5f;     // coroa da torre acima do tabuleiro

        static CargoLift s_Lift;
        static Transform s_LiftLever;
        static Transform s_LiftBridge;
        static Material s_LiftAlloy, s_LiftGlow, s_LiftDead;

        static void BuildLift()
        {
            s_Lift = null;
            s_LiftLever = null;
            s_LiftBridge = null;
            Arena room = System.Array.Find(s_Arenas, a => a.Number == 7);
            PathSpec path = s_Paths.Find(p => p.Name == "Sala7_Elevador");
            if (room == null)
                return;

            s_LiftAlloy = LiftAlloy();
            s_LiftGlow = CrystalMaterial();
            s_LiftDead = DeadCrystal();
            Vector3 top = CellToWorld(path != null ? path.Points[path.Points.Length - 1] : k_LiftTop);
            float deck = path != null && path.Heights != null && path.Heights.Length > 0
                ? path.Heights[path.Heights.Length - 1]
                : SurfaceAt(top.x, top.z);
            Vector3 tower = CellToWorld(k_LiftTower);
            float h = k_TowerHalf;
            float baseHeight = float.MinValue, lowest = float.MaxValue;
            for (float dx = -h - 1f; dx <= h + 1.01f; dx += (h + 1f) * 0.5f)
            for (float dz = -h - 1f; dz <= h + 1.01f; dz += (h + 1f) * 0.5f)
            {
                float g = SurfaceAt(tower.x + dx, tower.z + dz);
                baseHeight = Mathf.Max(baseHeight, g);
                lowest = Mathf.Min(lowest, g);
            }
            // O pé da plataforma fica 3,6 m acima do talude: o cristal pendurado embaixo dela cabe no poço da sapata
            baseHeight += 3.85f;
            tower.y = baseHeight;
            Debug.Log($"[Ícaro] Bosque: elevador de cristal em {tower}, tabuleiro a {deck:0.0} m ({deck - baseHeight:0.0} m de percurso).");

            Piece("Elevador_Torre", tower, () => BuildLiftTower(tower, deck, lowest, top));
            BuildCrystalAltar(room, tower, deck);
            BuildCliffOverlook();   // etapa 4: mureta e pedras na beira, a mata recua (BosqueCanopy)

            BlockTrees(tower, 16f);
            for (float t = 0f; t <= 1f; t += 0.25f)
                BlockTrees(Vector3.Lerp(top, tower, t), 8f);
        }

        static void BuildLiftTower(Vector3 tower, float deck, float lowest, Vector3 top)
        {
            float h = k_TowerHalf, y0 = tower.y;
            var alloy = new MeshData();
            var glow = new MeshData();
            Quaternion id = Quaternion.identity;
            Vector3 At(float x, float y, float z) => new Vector3(tower.x + x, y, tower.z + z);
            RuinMesh stone = s_Ruins;

            // Sapata de cantaria sob a torre, do talude até o pé da plataforma, oca no meio (o poço do cristal)
            float footTop = y0 - 0.45f, footDepth = footTop - (lowest - 1.5f);
            for (int i = 0; i < 3; i++)
            for (int j = 0; j < 3; j++)
            {
                if (i == 1 && j == 1)
                    continue;
                float s = (h + 1f) * 2f / 3f;
                Vector3 c = At(-h - 1f + s * (i + 0.5f), footTop - footDepth * 0.5f, -h - 1f + s * (j + 0.5f));
                BlockMesh.ChamferBox(stone.Pick(), c, new Vector3(s + 0.02f, footDepth, s + 0.02f), id, 0.08f);
            }

            // Soco em volta do poço, rente ao chão da plataforma embaixo (por onde se sai, ao norte)
            float ring = h + 1.2f;
            foreach (float s in new[] { -1f, 1f })
            {
                BlockMesh.ChamferBox(stone.Pick(), At(0f, footTop + 0.22f, s * (k_ShaftHalf + ring) * 0.5f),
                    new Vector3(2f * ring, 0.44f, ring - k_ShaftHalf), id, 0.06f);
                BlockMesh.ChamferBox(stone.Pick(), At(s * (k_ShaftHalf + ring) * 0.5f, footTop + 0.22f, 0f),
                    new Vector3(ring - k_ShaftHalf, 0.44f, 2f * k_ShaftHalf), id, 0.06f);
            }

            // Pilares de pedra lavrada nas quatro quinas, do soco até a coroa, com base, cintas e veios lilás acesos
            float crown = deck + k_CrownHeight;
            foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
            {
                BlockMesh.ChamferBox(stone.Pick(), At(sx * h, y0 + 0.9f, sz * h), new Vector3(2f, 1.8f, 2f), id, 0.1f);
                int courses = Mathf.Max(4, Mathf.RoundToInt((crown - y0 - 1.8f) / 2.4f));
                float course = (crown - y0 - 1.8f) / courses;
                for (int k = 0; k < courses; k++)
                {
                    float y = y0 + 1.8f + (k + 0.5f) * course;
                    float w = k % 2 == 0 ? 1.3f : 1.24f;
                    BlockMesh.ChamferBox(stone.Pick(), At(sx * h, y, sz * h), new Vector3(w, course - 0.04f, w), id, 0.07f);
                }

                // Veios: filetes acesos nas duas faces de fora, em trechos de 5 m
                for (float y = y0 + 2.6f; y < crown - 1.5f; y += 6f)
                {
                    float len = Mathf.Min(5f, crown - 1.5f - y);
                    BlockMesh.Box(glow, At(sx * (h + 0.66f), y + len * 0.5f, sz * h), new Vector3(0.05f, len, 0.14f), id);
                    BlockMesh.Box(glow, At(sx * h, y + len * 0.5f, sz * (h + 0.66f)), new Vector3(0.14f, len, 0.05f), id);
                }
            }

            // Cintas de pedra a cada ~12 m nas quatro faces (sem a de baixo ao norte, por onde se sai, nem a do alto ao
            // sul, por onde a ponte chega), cada uma com uma placa de runa acesa no meio
            int levels = Mathf.Max(2, Mathf.RoundToInt((deck - y0) / 12f));
            float step = (deck - y0) / levels;
            for (int l = 1; l <= levels; l++)
            {
                float y = y0 + l * step - (l == levels ? 1.4f : 0f);
                for (int side = 0; side < 4; side++)
                {
                    Vector3 n = side == 0 ? Vector3.back : side == 1 ? Vector3.forward : side == 2 ? Vector3.right : Vector3.left;
                    Vector3 c = At(0f, y, 0f) + n * h;
                    Vector3 size = Mathf.Abs(n.z) > 0.5f ? new Vector3(2f * h, 0.8f, 0.7f) : new Vector3(0.7f, 0.8f, 2f * h);
                    BlockMesh.ChamferBox(stone.Pick(), c, size, id, 0.06f);
                    BlockMesh.Box(glow, c + n * 0.37f, Mathf.Abs(n.z) > 0.5f ? new Vector3(0.9f, 0.4f, 0.04f)
                        : new Vector3(0.04f, 0.4f, 0.9f), id);
                }
            }

            // Colunas-guia de liga (leste e oeste do poço), com colares e braços até as cintas
            foreach (float s in new[] { -1f, 1f })
            {
                float gx = s * (k_ShaftHalf + 0.2f);
                BlockMesh.ChamferBox(alloy, At(gx, (y0 + crown) * 0.5f, 0f), new Vector3(0.34f, crown - y0, 0.5f), id, 0.04f);
                for (float y = y0 + 3f; y < crown - 1f; y += 6f)
                {
                    BlockMesh.ChamferBox(alloy, At(gx, y, 0f), new Vector3(0.5f, 0.3f, 0.7f), id, 0.05f);
                    BlockMesh.Box(glow, At(gx - s * 0.26f, y, 0f), new Vector3(0.02f, 0.12f, 0.4f), id);
                }
                for (int l = 1; l < levels; l++)
                {
                    float y = y0 + l * step;
                    BlockMesh.ChamferBox(alloy, At(s * (h + k_ShaftHalf + 0.2f) * 0.5f, y, 0f),
                        new Vector3(h - k_ShaftHalf - 0.2f, 0.26f, 0.26f), id, 0.03f);
                }
            }

            // Tabuleiro de pedra no alto em volta do poço, com a cornija por baixo
            float t = 0.4f, inner = k_ShaftHalf, outer = h + 0.6f;
            foreach (float s in new[] { -1f, 1f })
            {
                BlockMesh.ChamferBox(stone.Pick(), At(0f, deck - t * 0.5f, s * (inner + outer) * 0.5f),
                    new Vector3(2f * outer, t, outer - inner), id, 0.04f);
                BlockMesh.ChamferBox(stone.Pick(), At(s * (inner + outer) * 0.5f, deck - t * 0.5f, 0f),
                    new Vector3(outer - inner, t, 2f * inner), id, 0.04f);
                BlockMesh.ChamferBox(stone.Pick(), At(0f, deck - t - 0.25f, s * (outer - 0.2f)),
                    new Vector3(2f * outer + 0.3f, 0.5f, 0.6f), id, 0.05f);
                BlockMesh.ChamferBox(stone.Pick(), At(s * (outer - 0.2f), deck - t - 0.25f, 0f),
                    new Vector3(0.6f, 0.5f, 2f * outer), id, 0.05f);
            }

            // Balaustrada de pedra do tabuleiro (aberta ao sul, onde a ponte chega)
            for (int side = 0; side < 4; side++)
            {
                Vector3 n = side == 0 ? Vector3.back : side == 1 ? Vector3.forward : side == 2 ? Vector3.right : Vector3.left;
                Vector3 along = Vector3.Cross(Vector3.up, n);
                for (float u = -outer + 0.35f; u <= outer - 0.3f; u += 0.55f)
                {
                    if (side == 0 && Mathf.Abs(u) < 1.9f)
                        continue;
                    if (Mathf.Abs(Mathf.Abs(u) - h) < 1f)
                        continue;   // os pilares
                    Vector3 p = At(0f, deck, 0f) + n * (outer - 0.2f) + along * u;
                    BlockMesh.ChamferBox(stone.Pick(), p + Vector3.up * 0.45f, new Vector3(0.22f, 0.9f, 0.22f), id, 0.04f);
                }

                if (side == 0)
                {
                    foreach (float s in new[] { -1f, 1f })
                        BlockMesh.ChamferBox(stone.Pick(), At(s * (outer + 1.9f) * 0.5f, deck + 0.98f, -outer + 0.2f),
                            new Vector3(outer - 1.9f, 0.16f, 0.34f), id, 0.04f);
                    continue;
                }
                Vector3 c = At(0f, deck + 0.98f, 0f) + n * (outer - 0.2f);
                BlockMesh.ChamferBox(stone.Pick(), c, Mathf.Abs(n.z) > 0.5f
                    ? new Vector3(2f * outer, 0.16f, 0.34f) : new Vector3(0.34f, 0.16f, 2f * outer), id, 0.04f);
            }

            // Coroa: lintéis de pedra entre os pilares, capitéis, quatro braços de liga até o meio e o cristal da torre
            // pendurado de ponta para baixo, onde o feixe do altar chega
            foreach (float s in new[] { -1f, 1f })
            {
                BlockMesh.ChamferBox(stone.Pick(), At(0f, crown + 0.5f, s * h), new Vector3(2f * h + 1.4f, 1f, 1.1f), id, 0.08f);
                BlockMesh.ChamferBox(stone.Pick(), At(s * h, crown + 0.5f, 0f), new Vector3(1.1f, 1f, 2f * h + 1.4f), id, 0.08f);
                BlockMesh.Box(glow, At(0f, crown + 0.5f, s * (h + 0.56f)), new Vector3(2f * h - 1f, 0.12f, 0.04f), id);
                BlockMesh.Box(glow, At(s * (h + 0.56f), crown + 0.5f, 0f), new Vector3(0.04f, 0.12f, 2f * h - 1f), id);
            }
            foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
            {
                BlockMesh.ChamferBox(stone.Pick(), At(sx * h, crown + 1.35f, sz * h), new Vector3(1.6f, 0.7f, 1.6f), id, 0.1f);
                BlockMesh.ChamferBox(stone.Pick(), At(sx * h, crown + 2.1f, sz * h), new Vector3(0.9f, 0.8f, 0.9f), id, 0.08f);
                Beam(alloy, At(sx * (h - 0.4f), crown + 0.9f, sz * (h - 0.4f)), At(sx * 0.5f, crown - 0.2f, sz * 0.5f), 0.22f);
            }
            Vector3 crownCrystal = At(0f, crown - 1.4f, 0f);
            CrystalPoint(glow, crownCrystal, 0.75f, 2.6f, -1f);
            BlockMesh.ChamferBox(alloy, crownCrystal + Vector3.up * 1.3f, new Vector3(1.2f, 0.4f, 1.2f), id, 0.06f);

            // Ponte de pedra da beira até o tabuleiro: lajes, duas longarinas de liga por baixo e balaústres de pedra
            float startZ = top.z - 1.2f, endZ = tower.z - outer + 0.05f;
            float length = endZ - startZ, midZ = (startZ + endZ) * 0.5f;
            const float half = 1.6f;
            int slabs = Mathf.Max(2, Mathf.RoundToInt(length / 2f));
            for (int k = 0; k < slabs; k++)
            {
                float z = startZ + (k + 0.5f) * length / slabs;
                BlockMesh.ChamferBox(stone.Pick(), new Vector3(tower.x, deck - 0.2f, z),
                    new Vector3(2f * half, 0.4f, length / slabs + 0.01f), id, 0.04f);
            }
            foreach (float s in new[] { -1f, 1f })
            {
                float x = tower.x + s * (half - 0.3f);
                BlockMesh.ChamferBox(alloy, new Vector3(x, deck - 0.75f, midZ), new Vector3(0.3f, 0.7f, length), id, 0.04f);
                BlockMesh.Box(glow, new Vector3(x + s * 0.16f, deck - 0.75f, midZ), new Vector3(0.02f, 0.1f, length - 0.6f), id);
                float x2 = tower.x + s * (half + 0.02f);
                for (float z = startZ + 0.3f; z <= endZ - 0.2f; z += 0.55f)
                    BlockMesh.ChamferBox(stone.Pick(), new Vector3(x2, deck + 0.45f, z), new Vector3(0.2f, 0.9f, 0.2f), id, 0.04f);
                BlockMesh.ChamferBox(stone.Pick(), new Vector3(x2, deck + 0.98f, midZ), new Vector3(0.32f, 0.16f, length), id, 0.04f);
                BlockMesh.ChamferBox(stone.Pick(), new Vector3(x2, deck + 0.04f, midZ), new Vector3(0.36f, 0.12f, length), id, 0.03f);
            }

            // Encontro de cantaria na beira
            float ground = SurfaceAt(top.x, startZ + 1.5f);
            float abutDepth = deck - 0.2f - (ground - 2.5f);
            BlockMesh.ChamferBox(stone.Pick(), new Vector3(tower.x, deck - 0.4f - abutDepth * 0.5f, startZ + 1.2f),
                new Vector3(2f * half + 1.2f, abutDepth, 3.2f), id, 0.08f);

            // Escada de pedra do pé da torre até a trilha de baixo, com a rampa invisível por cima
            float stepStart = tower.z + h + 1f;
            float stepEnd = stepStart + Mathf.Max(4f, (y0 - SurfaceAt(tower.x, stepStart + 8f)) / 0.24f * 0.3f);
            float stepGround = SurfaceAt(tower.x, stepEnd + 0.4f);
            float drop = y0 - stepGround;
            if (drop > 0.2f)
            {
                int n = Mathf.Max(1, Mathf.CeilToInt(drop / 0.24f));
                float rise = drop / n, tread = (stepEnd - stepStart) / n;
                for (int k = 0; k < n; k++)
                {
                    float topY = y0 - (k + 1) * rise;
                    float bottom = stepGround - 1f;
                    BlockMesh.ChamferBox(stone.Pick(),
                        new Vector3(tower.x, (topY + bottom) * 0.5f, stepStart + (k + 0.5f) * tread),
                        new Vector3(4.6f, topY - bottom, tread + 0.02f), id, 0.04f);
                }

                var ramp = new GameObject("Elevador_Rampa");
                ramp.transform.SetParent(s_World, false);
                Vector3 from = new Vector3(tower.x, y0, stepStart), to = new Vector3(tower.x, stepGround, stepEnd);
                Vector3 dir = to - from;
                ramp.transform.position = (from + to) * 0.5f + Vector3.down * 0.1f;
                ramp.transform.rotation = Quaternion.LookRotation(dir);
                var box = ramp.AddComponent<BoxCollider>();
                box.size = new Vector3(4.4f, 0.2f, dir.magnitude);
            }

            GridSceneKit.CreateObject(s_Prefix + "_Elevador_Liga", "Elevador_Liga", alloy, s_LiftAlloy, s_World, true);
            GridSceneKit.CreateObject(s_Prefix + "_Elevador_Veios", "Elevador_Veios", glow, s_LiftGlow, s_World, false,
                false, false);

            // Colisão do guarda-corpo da ponte e do tabuleiro (os balaústres não têm colisão própria)
            // Começo da ponte, virado para a torre: onde o paredão de cristal da sala 7 rompe (LiftObjective.Bridge)
            var bridgeStart = new GameObject("Elevador_Ponte_Inicio").transform;
            bridgeStart.SetParent(s_World, false);
            bridgeStart.SetPositionAndRotation(new Vector3(tower.x, deck, startZ), Quaternion.LookRotation(Vector3.forward));
            s_LiftBridge = bridgeStart;

            var rails = new GameObject("Elevador_Guarda_Corpo");
            rails.transform.SetParent(s_World, false);
            foreach (float s in new[] { -1f, 1f })
                AddBox(rails.transform, "Ponte", new Vector3(tower.x + s * (half + 0.02f), deck + 0.55f, midZ),
                    new Vector3(0.3f, 1.1f, length));

            var light = new GameObject("Elevador_Luz_Coroa").AddComponent<Light>();
            light.transform.SetParent(s_World, false);
            light.transform.position = crownCrystal;
            light.type = LightType.Point;
            light.color = new Color(0.72f, 0.5f, 1f);
            light.range = 16f;
            light.intensity = 2.2f;
            light.shadows = LightShadows.None;

            BuildLiftMechanism(tower, deck);
        }

        // Cristal de seis faces com a ponta para cima (dir 1) ou para baixo (-1); 'radius' e 'height' em metros
        static void CrystalPoint(MeshData mesh, Vector3 center, float radius, float height, float dir)
        {
            const int sides = 6;
            Vector3 tip = center + Vector3.up * (dir * height * 0.6f);
            Vector3 tail = center - Vector3.up * (dir * height * 0.25f);
            var ring = new Vector3[sides];
            for (int k = 0; k < sides; k++)
            {
                float a = k * Mathf.PI * 2f / sides;
                ring[k] = center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
            }
            mesh.PadColors();
            for (int k = 0; k < sides; k++)
            {
                Vector3 a = ring[k], b = ring[(k + 1) % sides];
                OutwardTri(mesh, a, b, tip, center);
                OutwardTri(mesh, a, b, tail, center);
            }
        }

        // Triângulo com a face virada para longe do eixo vertical que passa por 'center'
        static void OutwardTri(MeshData mesh, Vector3 a, Vector3 b, Vector3 c, Vector3 center)
        {
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            Vector3 mid = (a + b + c) / 3f;
            Vector3 away = mid - new Vector3(center.x, mid.y, center.z) + (mid.y - center.y) * Vector3.up * 0.3f;
            if (Vector3.Dot(n, away) < 0f)
            {
                (a, b) = (b, a);
                n = -n;
            }
            int start = mesh.Count;
            foreach (Vector3 v in new[] { a, b, c })
            {
                mesh.Vertices.Add(v);
                mesh.Normals.Add(n);
                mesh.Uvs.Add(new Vector2(v.x + v.z, v.y));
                mesh.Colors.Add(Color.white);
            }
            mesh.Triangles.Add(start);
            mesh.Triangles.Add(start + 1);
            mesh.Triangles.Add(start + 2);
        }

        // Plataforma flutuante, cristal e anéis: objetos que se movem (sem marca de estático), com o CargoLift no pé
        static void BuildLiftMechanism(Vector3 tower, float deck)
        {
            var root = new GameObject("Elevador_Mecanismo").transform;
            root.SetParent(s_World, false);
            root.position = tower;
            float travel = deck - tower.y;
            Quaternion id = Quaternion.identity;
            float c = k_CageHalf;

            // Plataforma (o chão no y 0 local dela): laje de pedra com aro de liga e a grade baixa dos lados leste e
            // oeste (os das colunas-guia), com as sapatas que correm nelas
            var cage = new GameObject("Plataforma").transform;
            cage.SetParent(root, false);
            var floor = new MeshData();
            var frame = new MeshData();
            var glow = new MeshData();
            BlockMesh.ChamferBox(floor, new Vector3(0f, -0.2f, 0f), new Vector3(2f * c, 0.4f, 2f * c), id, 0.05f);
            foreach (float s in new[] { -1f, 1f })
            {
                BlockMesh.ChamferBox(frame, new Vector3(0f, -0.3f, s * c), new Vector3(2f * c + 0.2f, 0.26f, 0.2f), id, 0.03f);
                BlockMesh.ChamferBox(frame, new Vector3(s * c, -0.3f, 0f), new Vector3(0.2f, 0.26f, 2f * c), id, 0.03f);
                BlockMesh.Box(glow, new Vector3(0f, -0.3f, s * (c + 0.11f)), new Vector3(2f * c - 0.4f, 0.06f, 0.02f), id);
                foreach (float y in new[] { 0.5f, 1.05f })
                    BlockMesh.ChamferBox(frame, new Vector3(s * c, y, 0f), new Vector3(0.1f, 0.1f, 2f * c), id, 0.02f);
                for (float z = -c + 0.45f; z < c - 0.2f; z += 0.9f)
                    BlockMesh.ChamferBox(frame, new Vector3(s * c, 0.55f, z), new Vector3(0.08f, 1.1f, 0.08f), id, 0.02f);
                foreach (float y in new[] { 0.3f, 0.9f })
                    BlockMesh.ChamferBox(frame, new Vector3(s * (c + 0.1f), y, 0f), new Vector3(0.2f, 0.36f, 0.8f), id, 0.03f);
            }

            // Garras de liga embaixo da laje segurando o cristal (ponta para baixo)
            float hang = -1.9f;
            foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
            {
                Vector3 a = new Vector3(sx * (c - 0.4f), -0.35f, sz * (c - 0.4f));
                Vector3 knee = new Vector3(sx * 0.9f, hang + 0.6f, sz * 0.9f);
                Beam(frame, a, knee, 0.16f);
                Beam(frame, knee, new Vector3(sx * 0.35f, hang - 0.2f, sz * 0.35f), 0.12f);
            }
            BlockMesh.ChamferBox(frame, new Vector3(0f, -0.5f, 0f), new Vector3(1f, 0.3f, 1f), id, 0.05f);

            Moving(GridSceneKit.CreateObject(s_Prefix + "_Elevador_Plataforma", "Laje", floor, FloatingStone(), cage,
                false, true, false));
            Moving(GridSceneKit.CreateObject(s_Prefix + "_Elevador_Garras", "Garras", frame, s_LiftAlloy, cage, false,
                true, false));
            Moving(GridSceneKit.CreateObject(s_Prefix + "_Elevador_Aro", "Aro", glow, s_LiftGlow, cage, false, false,
                false));

            // O cristal aceso e o apagado (o CargoLift troca um pelo outro)
            var lit = new MeshData();
            CrystalPoint(lit, new Vector3(0f, hang, 0f), 0.6f, 2.4f, -1f);
            GameObject crystal = GridSceneKit.CreateObject(s_Prefix + "_Elevador_Cristal", "Cristal", lit, s_LiftGlow, cage,
                false, false, false);
            Moving(crystal);
            var dead = new MeshData();
            CrystalPoint(dead, new Vector3(0f, hang, 0f), 0.6f, 2.4f, -1f);
            GameObject deadCrystal = GridSceneKit.CreateObject(s_Prefix + "_Elevador_Cristal_Apagado", "Cristal_Apagado", dead,
                s_LiftDead, cage, false, false, false);
            Moving(deadCrystal);

            // Dois anéis de runas em volta do cristal, girando em sentidos e eixos diferentes
            var rings = new Transform[2];
            for (int k = 0; k < 2; k++)
            {
                var ringRoot = new GameObject(k == 0 ? "Anel_Runas" : "Anel_Runas_Inclinado").transform;
                ringRoot.SetParent(cage, false);
                ringRoot.localPosition = new Vector3(0f, hang + 0.1f, 0f);
                ringRoot.localRotation = k == 0 ? Quaternion.identity : Quaternion.Euler(28f, 0f, 14f);
                float radius = k == 0 ? 1.55f : 1.15f;
                var ringMesh = new MeshData();
                var runes = new MeshData();
                BlockMesh.RingArc(ringMesh, Vector3.zero, Vector3.up, Vector3.right, radius, 0.1f, 0.18f, 0f, 360f, 36);
                for (int r = 0; r < 9; r++)
                {
                    float a = r * 40f * Mathf.Deg2Rad;
                    var p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
                    BlockMesh.Box(runes, p + Vector3.up * 0.09f, new Vector3(0.22f, 0.03f, 0.08f),
                        Quaternion.LookRotation(new Vector3(-p.z, 0f, p.x)));
                }
                Moving(GridSceneKit.CreateObject($"{s_Prefix}_Elevador_Anel{k}", "Anel", ringMesh, s_LiftAlloy, ringRoot,
                    false, false, false));
                Moving(GridSceneKit.CreateObject($"{s_Prefix}_Elevador_Anel{k}_Runas", "Runas", runes, s_LiftGlow, ringRoot,
                    false, false, false));
                rings[k] = ringRoot;
            }

            var cageLight = new GameObject("Luz_Cristal").AddComponent<Light>();
            cageLight.transform.SetParent(cage, false);
            cageLight.transform.localPosition = new Vector3(0f, hang, 0f);
            cageLight.type = LightType.Point;
            cageLight.color = new Color(0.72f, 0.5f, 1f);
            cageLight.range = 14f;
            cageLight.intensity = 3f;
            cageLight.shadows = LightShadows.None;

            var floorBox = new GameObject("Chao_Colisao");
            floorBox.transform.SetParent(cage, false);
            floorBox.transform.localPosition = new Vector3(0f, -0.2f, 0f);
            floorBox.AddComponent<BoxCollider>().size = new Vector3(2f * c, 0.4f, 2f * c);
            foreach (float s in new[] { -1f, 1f })
                AddBox(cage, "Grade_Colisao", new Vector3(s * c, 0.6f, 0f), new Vector3(0.12f, 1.2f, 2f * c));

            // Paredes invisíveis enquanto desce (ninguém salta para fora no meio do paredão)
            const float wallHeight = 3.2f;
            var walls = new GameObject("Paredes");
            walls.transform.SetParent(cage, false);
            foreach (float s in new[] { -1f, 1f })
            {
                AddBox(walls.transform, "Parede", new Vector3(0f, wallHeight * 0.5f, s * c), new Vector3(2f * c, wallHeight, 0.12f));
                AddBox(walls.transform, "Parede", new Vector3(s * c, wallHeight * 0.5f, 0f), new Vector3(0.12f, wallHeight, 2f * c));
            }
            AddBox(walls.transform, "Teto", new Vector3(0f, wallHeight, 0f), new Vector3(2f * c, 0.2f, 2f * c));

            var lift = root.gameObject.AddComponent<CargoLift>();
            lift.Cage = cage;
            lift.Walls = walls;
            lift.TopHeight = travel;
            lift.Rings = rings;
            lift.CageCrystal = crystal;
            lift.CageCrystalDead = deadCrystal;
            lift.CageLight = cageLight;
            s_Lift = lift;
        }

        // Altar do cristal dentro da sala 7, a nordeste da avenida (onde ficava a casa do guincho): degraus de pedra,
        // um pedestal com garras de liga segurando um cristal apagado; ao despertar, o cristal acende e um feixe lilás
        // corre dele até a coroa da torre
        static void BuildCrystalAltar(Arena a, Vector3 tower, float deck)
        {
            Vector3 altar = Spot(a, 7f, 10.5f, 0f);
            altar.y = SurfaceAt(altar.x, altar.z);
            a.Reserved.Add(altar);
            Vector3 crownCrystal = new Vector3(tower.x, deck + k_CrownHeight - 1.4f, tower.z);

            Piece("Elevador_Altar", altar, () =>
            {
                var alloy = new MeshData();
                var glow = new MeshData();
                Quaternion id = Quaternion.identity, turn = Quaternion.Euler(0f, 45f, 0f);
                Vector3 At(float x, float y, float z) => altar + new Vector3(x, y, z);

                // Três degraus oitavados (dois quadrados girados) e o pedestal
                float[] sizes = { 4.2f, 3.2f, 2.2f };
                for (int k = 0; k < sizes.Length; k++)
                {
                    float y = -0.3f + k * 0.32f + 0.16f;
                    BlockMesh.ChamferBox(s_Ruins.Pick(), At(0f, y, 0f), new Vector3(sizes[k], 0.32f + (k == 0 ? 0.6f : 0f),
                        sizes[k]), id, 0.06f);
                    BlockMesh.ChamferBox(s_Ruins.Pick(), At(0f, y, 0f), new Vector3(sizes[k] * 0.86f, 0.3f + (k == 0 ? 0.6f : 0f),
                        sizes[k] * 0.86f), turn, 0.06f);
                }
                float top = 0.66f;
                BlockMesh.ChamferBox(s_Ruins.Pick(), At(0f, top + 0.5f, 0f), new Vector3(0.9f, 1f, 0.9f), id, 0.08f);
                BlockMesh.ChamferBox(s_Ruins.Pick(), At(0f, top + 1.08f, 0f), new Vector3(1.2f, 0.18f, 1.2f), id, 0.05f);
                foreach (Quaternion q in new[] { id, turn })
                    BlockMesh.Box(glow, At(0f, top + 0.55f, 0f), new Vector3(0.94f, 0.07f, 0.94f), q);
                // Garras de liga
                Vector3 seat = At(0f, top + 2f, 0f);
                for (int k = 0; k < 4; k++)
                {
                    float ang = (k * 90f + 45f) * Mathf.Deg2Rad;
                    var o = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    Vector3 foot = At(0f, top + 1.17f, 0f) + o * 0.45f;
                    Vector3 knee = seat + o * 0.62f + Vector3.down * 0.3f;
                    Beam(alloy, foot, knee, 0.11f);
                    Beam(alloy, knee, seat + o * 0.32f + Vector3.up * 0.35f, 0.08f);
                }
                // Quatro marcos baixos nas quinas com runas acesas
                foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                {
                    Vector3 p = At(sx * 1.75f, 0.75f, sz * 1.75f);
                    BlockMesh.ChamferBox(s_Ruins.Pick(), p, new Vector3(0.45f, 1.1f, 0.45f), id, 0.06f);
                    BlockMesh.Box(glow, p + new Vector3(sx * 0.23f, 0.15f, 0f), new Vector3(0.02f, 0.4f, 0.16f), id);
                }

                GridSceneKit.CreateObject(s_Prefix + "_Altar_Liga", "Altar_Liga", alloy, s_LiftAlloy, s_World, true);
                GridSceneKit.CreateObject(s_Prefix + "_Altar_Runas", "Altar_Runas", glow, s_LiftGlow, s_World, false, false,
                    false);

                // Cristal apagado (sempre) e o aceso por cima (ligado ao despertar), com a luz e o feixe até a coroa
                var dead = new MeshData();
                CrystalPoint(dead, seat + Vector3.up * 0.1f, 0.34f, 1.3f, 1f);
                GridSceneKit.CreateObject(s_Prefix + "_Altar_Cristal_Apagado", "Altar_Cristal_Apagado", dead, s_LiftDead,
                    s_World, false, true, false);
                var lit = new MeshData();
                CrystalPoint(lit, seat + Vector3.up * 0.1f, 0.37f, 1.38f, 1f);
                GameObject litObject = GridSceneKit.CreateObject(s_Prefix + "_Altar_Cristal", "Altar_Cristal", lit, s_LiftGlow,
                    s_World, false, false, false);
                var altarLight = new GameObject("Altar_Luz").AddComponent<Light>();
                altarLight.transform.SetParent(litObject ? litObject.transform : s_World, false);
                altarLight.transform.position = seat + Vector3.up * 0.4f;
                altarLight.type = LightType.Point;
                altarLight.color = new Color(0.72f, 0.5f, 1f);
                altarLight.range = 10f;
                altarLight.intensity = 2.5f;
                altarLight.shadows = LightShadows.None;
                if (litObject)
                    litObject.SetActive(false);

                var beam = new MeshData();
                Vector3 from = seat + Vector3.up * 0.75f;
                Beam(beam, from, crownCrystal, 0.09f);
                GameObject beamObject = GridSceneKit.CreateObject(s_Prefix + "_Altar_Feixe", "Altar_Feixe", beam, s_LiftGlow,
                    s_World, false, false, false);
                if (beamObject)
                    beamObject.SetActive(false);

                var lever = new GameObject("Altar_Cristal_Ponto").transform;
                lever.SetParent(s_World, false);
                lever.position = altar;
                s_LiftLever = lever;
                if (s_Lift)
                {
                    s_Lift.AltarCrystal = litObject;
                    s_Lift.Beam = beamObject;
                }
            });
        }

        // Liga dos Kairós: placas escuras azuladas com juntas, um chanfro claro e rebites rentes
        static Material LiftAlloy()
        {
            var plate = new Color(0.15f, 0.16f, 0.21f);
            Paint p = GridTextureKit.Tile(32, 32, 961, plate);
            for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                float n = BosqueGroundArt.Fbm(x, y, 8, 962);
                Color c = plate * (0.85f + 0.3f * Mathf.Floor(n * 4f) / 3f);
                if (x % 16 == 0 || y % 16 == 0)
                    c *= 0.5f;
                else if (x % 16 == 1 || y % 16 == 1)
                    c = Color.Lerp(c, new Color(0.42f, 0.44f, 0.52f), 0.5f);
                if ((x % 16 == 3 || x % 16 == 13) && (y % 16 == 3 || y % 16 == 13))
                    c = new Color(0.4f, 0.42f, 0.5f);
                c.a = 1f;
                p.Set(x, y, c);
            }

            return GridTextureKit.Surface("Bosque_Liga", p, Color.black);
        }

        static Material DeadCrystal()
        {
            var deep = new Color(0.16f, 0.13f, 0.2f);
            Paint p = GridTextureKit.Tile(16, 16, 971, deep);
            for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                float band = Mathf.Floor(BosqueGroundArt.Fbm(x * 2, y, 5, 972) * 4f) / 3f;
                Color c = Color.Lerp(deep, new Color(0.34f, 0.3f, 0.4f), band * 0.6f);
                if (x % 4 == 0)
                    c = Color.Lerp(c, new Color(0.5f, 0.46f, 0.56f), 0.4f);
                c.a = 1f;
                p.Set(x, y, c);
            }

            return GridTextureKit.Surface("Bosque_Cristal_Apagado", p, Color.black);
        }

        // A laje da plataforma: a pedra das ruínas (o primeiro tom do bioma)
        static Material FloatingStone() => s_Stone.StoneTones[0];

        // Sem parede invisível na faixa da ponte (do fim do caminho até a torre): o guarda-corpo da ponte segura
        static void MarkLiftBridge()
        {
            int x0 = Mathf.FloorToInt(k_LiftTower.x) - 1, x1 = Mathf.FloorToInt(k_LiftTower.x) + 1;
            int z0 = Mathf.FloorToInt(k_LiftTop.y), z1 = Mathf.CeilToInt(k_LiftTower.y) + 3;
            for (int x = x0; x <= x1; x++)
            for (int z = z0; z <= z1; z++)
                if (InMap(x, z))
                    s_NoBarrier[x, z] = true;
        }

        // Sala 7: o objetivo do elevador no objeto da sala
        static void AttachLiftObjective(Arena a, RoomManager room)
        {
            if (a.Number != 7 || !s_Lift)
                return;
            room.RoomName = "Elevador de Cristal";
            var objective = room.gameObject.AddComponent<LiftObjective>();
            objective.Lift = s_Lift;
            objective.Lever = s_LiftLever;
            objective.Bridge = s_LiftBridge;
            objective.MiniBoss = CombatAssetsBuilder.GolemAnciao;
            // Com o Golem Ancião vivo, só o Zangão e a Flor-canhão (pedido do usuário em 2026-12-09)
            var golemEnemies = new System.Collections.Generic.List<EnemyDefinition>();
            if (CombatAssetsBuilder.Zangao)
                golemEnemies.Add(CombatAssetsBuilder.Zangao);
            if (CombatAssetsBuilder.Espinhento)
                golemEnemies.Add(CombatAssetsBuilder.Espinhento);
            objective.GolemEnemies = golemEnemies.ToArray();
            if (!objective.MiniBoss)
                Debug.LogWarning("[Ícaro] Elevador de Cristal: a ficha do Golem Ancião não existe ainda; rode \"Ícaro > Gerar prefabs\".");
            s_Lift.Objective = objective;
        }

        static void Moving(GameObject go)
        {
            if (go)
                GameObjectUtility.SetStaticEditorFlags(go, 0);
        }

        static void AddBox(Transform parent, string name, Vector3 local, Vector3 size)
        {
            var box = new GameObject(name);
            box.transform.SetParent(parent, false);
            box.transform.localPosition = local;
            box.AddComponent<BoxCollider>().size = size;
        }

        // Viga de seção quadrada de 'a' a 'b'
        static void Beam(MeshData mesh, Vector3 a, Vector3 b, float width)
        {
            Vector3 d = b - a;
            if (d.sqrMagnitude < 1e-4f)
                return;
            BlockMesh.Box(mesh, (a + b) * 0.5f, new Vector3(width, width, d.magnitude), Quaternion.LookRotation(d));
        }
    }
}
