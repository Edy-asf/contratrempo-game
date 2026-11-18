using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using MeshData = Icaro.EditorTools.GridSceneKit.MeshData;
using Paint = Icaro.EditorTools.GridTextureKit.Paint;

namespace Icaro.EditorTools
{
    // Torres da cidade afundada (pedido do usuário em 2026-11-17: o Arquipélago era uma cidade e só tinha a torre do
    // kit e o farol). Nove modelos feitos no Blender (ArteFonte/Arquipelago/Torres/torres.py, FBX em
    // Models/Arquipelago/Torres) em blocos de cantaria; aqui cada FBX é lido para dentro de uma malha de ruína (cada
    // bloco no tom que o Blender sorteou, os vãos no fundo escuro, o bronze num material próprio), então as torres
    // ganham o musgo, a pedra molhada abaixo da linha d'água e a franja como as outras ruínas. Espalhadas em todo canto
    // (sorteio próprio, 7177): nas ilhas das fases (fora das áreas reservadas, das pontes e da cobertura, com colisão),
    // nas ilhas avulsas à beira das travessias (as grandes: relógio, gêmeas, aqueduto) e no mar em volta, afundadas e
    // tortas, sem colisão. Cada torre reserva a própria área, então a cobertura, as ruínas do mar, os gigantes e os
    // tufos desviam dela. A torre de anéis tem o anel do meio girando (AnelGirando_Torre_*).
    public static partial class ArquipelagoBuilder
    {
        const string k_TowerFolder = "Assets/Icaro/Models/Arquipelago/Torres/";

        // Modelo, meia largura e meia profundidade da pegada (m, no espaço da torre: x de lado, z para a frente)
        static readonly (string model, float halfX, float halfZ)[] k_TowerModels =
        {
            ("AR_Torre_Relogio", 4.8f, 4.8f),
            ("AR_Campanario", 3.6f, 3.6f),
            ("AR_Torre_Aneis", 3.4f, 3.4f),
            ("AR_Torres_Gemeas", 13f, 3.6f),
            ("AR_Torre_Casa", 5.2f, 4.4f),
            ("AR_Torre_Inclinada", 5f, 5f),
            ("AR_Torre_Vigia", 4.5f, 4.5f),
            ("AR_Torre_Aqueduto", 23f, 4.8f),
            ("AR_Toco_Oco", 7.2f, 7.2f),
        };

        // Nas fases (com colisão): as que servem de cobertura e ponto alto; nas ilhas avulsas, as grandes
        static readonly string[] k_PhaseTowers =
            { "AR_Toco_Oco", "AR_Torre_Vigia", "AR_Torre_Inclinada", "AR_Campanario", "AR_Torre_Casa", "AR_Torre_Aneis" };
        static readonly string[] k_IsleTowers =
            { "AR_Torre_Relogio", "AR_Torres_Gemeas", "AR_Torre_Aqueduto", "AR_Torre_Casa", "AR_Campanario" };

        static readonly Dictionary<string, List<(Mesh mesh, Matrix4x4 local, Material[] materials)>> s_TowerCache =
            new Dictionary<string, List<(Mesh, Matrix4x4, Material[])>>();

        static Material s_Bronze;

        static void BuildTowers(Transform world)
        {
            s_TowerCache.Clear();
            s_Bronze = null;
            var random = new System.Random(7177);
            float R(float min, float max) => min + (float)random.NextDouble() * (max - min);
            var land = RegisterPieceMesh(new RuinMesh(7178), "Torres", s_Materials.StoneTones, true, mask: RubbleMoss,
                maskSmall: true);
            var sea = RegisterPieceMesh(new RuinMesh(7179), "Torres_Mar", s_Materials.StoneTones, false, mask: RubbleMoss,
                maskSmall: true);
            var landBronze = new MeshData();
            var seaBronze = new MeshData();
            var placed = new List<(Vector3 p, float r)>();
            int phaseCount = 0, isleCount = 0, seaCount = 0;

            bool FarFromOthers(Vector3 p, float r, float gap) =>
                !placed.Exists(t => Vector2.Distance(new Vector2(t.p.x, t.p.z), new Vector2(p.x, p.z)) < t.r + r + gap);

            // Nas fases: até duas por ilha de arena (menos o Cemitério, que é ruína sobre o mar)
            var perArena = new Dictionary<int, int>();
            for (int attempt = 0; attempt < 60000 && phaseCount < 12; attempt++)
            {
                int x = random.Next(0, k_SizeX), z = random.Next(0, k_SizeZ);
                int island = s_Island[x, z];
                if (island == 0 || island - 1 >= k_Islands.Length)
                    continue;
                int arena = k_Islands[island - 1].Arena;
                if (arena == 0 || arena == 5 || (perArena.TryGetValue(arena, out int n) && n >= 2))
                    continue;
                string model = k_PhaseTowers[random.Next(k_PhaseTowers.Length)];
                (float hx, float hz) = TowerFootprint(model);
                float yaw = R(0f, 360f);
                Vector3 p = GridSceneKit.CellCenter(x, z) + Vector3.up * s_Height[x, z];
                float radius = Mathf.Max(hx, hz);
                if (!FarFromOthers(p, radius, 30f) || !TowerFits(p, yaw, hx + 2f, hz + 2f, island))
                    continue;
                float tilt = model == "AR_Torre_Inclinada" ? R(9f, 14f) : R(0f, 1.5f);
                float sink = model == "AR_Torre_Inclinada" ? 1.2f : 0.15f;
                PlaceTower(land, landBronze, world, model, p + Vector3.down * sink, yaw, tilt, R(0f, 360f), random);
                placed.Add((p, radius));
                perArena[arena] = n + 1;
                phaseCount++;
            }

            // Nas ilhas avulsas, à beira das travessias: as grandes
            for (int attempt = 0; attempt < 60000 && isleCount < 10; attempt++)
            {
                int x = random.Next(0, k_SizeX), z = random.Next(0, k_SizeZ);
                if (s_Island[x, z] != k_FarIslands + 1)
                    continue;
                string model = k_IsleTowers[random.Next(k_IsleTowers.Length)];
                (float hx, float hz) = TowerFootprint(model);
                float yaw = R(0f, 360f);
                Vector3 p = GridSceneKit.CellCenter(x, z) + Vector3.up * s_Height[x, z];
                float radius = Mathf.Max(hx, hz);
                if (!FarFromOthers(p, radius, 40f) || !TowerFits(p, yaw, hx + 1f, hz + 1f, k_FarIslands + 1))
                    continue;
                PlaceTower(land, landBronze, world, model, p + Vector3.down * 0.15f, yaw, R(0f, 2.5f), R(0f, 360f),
                    random);
                placed.Add((p, radius));
                isleCount++;
            }

            // No mar: afundadas e tortas, longe da terra, das travessias e do Cemitério (sem colisão)
            int[,] distance = LandDistance();
            Vector2 cemetery = k_Islands[k_Cemetery].Center;
            for (int attempt = 0; attempt < 20000 && seaCount < 24; attempt++)
            {
                var cell = new Vector2(R(2f, k_SizeX - 2f), R(30f, k_SizeZ - 2f));
                int d = distance[Mathf.FloorToInt(cell.x), Mathf.FloorToInt(cell.y)];
                if (d < 9 || d > 60 || Vector2.Distance(cell, cemetery) < 130f)
                    continue;
                string model = k_TowerModels[random.Next(k_TowerModels.Length)].model;
                if (model == "AR_Toco_Oco")
                    continue;
                (float hx, float hz) = TowerFootprint(model);
                float radius = Mathf.Max(hx, hz);
                Vector3 p = CellToWorld(cell, 0f);
                if (!FarFromOthers(p, radius, 45f) || IsReserved(p, radius + 6f) ||
                    s_Crossings.Exists(c => DistanceToSegment(p, c.a, c.b) < radius + 18f))
                    continue;
                float tilt = model == "AR_Torre_Inclinada" ? R(14f, 24f) : R(2f, 11f);
                PlaceTower(sea, seaBronze, world, model, p + Vector3.down * R(2f, 9f), R(0f, 360f), tilt, R(0f, 360f),
                    random);
                placed.Add((p, radius));
                seaCount++;
            }

            CreateRuin("Torres", land, s_Materials.StoneTones, world, true, mossMask: RubbleMoss, maskSmall: true);
            CreateRuin("Torres_Mar", sea, s_Materials.StoneTones, world, false, mossMask: RubbleMoss, maskSmall: true);
            Material bronze = BronzeMaterial();
            GridSceneKit.CreateObject(k_Prefix + "_Torres_Bronze", "Torres_Bronze", landBronze, bronze, world, false);
            GridSceneKit.CreateObject(k_Prefix + "_Torres_Mar_Bronze", "Torres_Mar_Bronze", seaBronze, bronze, world,
                false);
            Debug.Log($"Arquipélago: torres da cidade: {phaseCount} nas fases, {isleCount} nas ilhas avulsas e " +
                      $"{seaCount} no mar.");
        }

        // Parte de dentro de cada torre (centro no plano e lado inteiro, no espaço do modelo), onde inimigo nenhum
        // nasce (pedido do usuário em 2026-11-17): o fuste oco; nas gêmeas as duas torres, no aqueduto só a torre
        static readonly (string model, Vector2 center, Vector2 size)[] k_TowerInteriors =
        {
            ("AR_Torre_Relogio", Vector2.zero, new Vector2(9.6f, 9.6f)),
            ("AR_Campanario", Vector2.zero, new Vector2(7.2f, 7.2f)),
            ("AR_Torre_Aneis", Vector2.zero, new Vector2(6.8f, 6.8f)),
            ("AR_Torres_Gemeas", new Vector2(-9.5f, 0f), new Vector2(7.2f, 7.2f)),
            ("AR_Torres_Gemeas", new Vector2(9.5f, 0f), new Vector2(7.2f, 7.2f)),
            ("AR_Torre_Casa", Vector2.zero, new Vector2(10.4f, 8.8f)),
            ("AR_Torre_Inclinada", Vector2.zero, new Vector2(8f, 8f)),
            ("AR_Torre_Vigia", Vector2.zero, new Vector2(7f, 7f)),
            ("AR_Torre_Aqueduto", Vector2.zero, new Vector2(9.6f, 9.6f)),
            ("AR_Toco_Oco", Vector2.zero, new Vector2(13f, 13f)),
        };

        // Caixa sem spawn (NoSpawnZone) presa à peça em montagem: 'size' é o lado inteiro, da base para cima
        static void AddNoSpawnZone(string name, Matrix4x4 place, Vector2 center, Vector3 size)
        {
            Transform parent = PieceParent(s_PieceWorld);
            if (!parent)
                return;
            var zone = new GameObject("SemSpawn_" + name).transform;
            zone.SetParent(parent, false);
            zone.position = place.MultiplyPoint3x4(new Vector3(center.x, size.y / 2f - 1f, center.y));
            zone.rotation = place.rotation;
            zone.localScale = Vector3.one;
            Vector3 lossy = zone.lossyScale;
            zone.localScale = new Vector3(size.x / lossy.x, size.y / lossy.y, size.z / lossy.z);
            zone.gameObject.AddComponent<NoSpawnZone>();
        }

        static (float, float) TowerFootprint(string model)
        {
            foreach ((string m, float hx, float hz) in k_TowerModels)
                if (m == model)
                    return (hx, hz);
            return (5f, 5f);
        }

        // O retângulo girado cabe todo em chão da mesma ilha, na mesma altura, sem rampa, fora das áreas reservadas e
        // longe das pontes e passagens
        static bool TowerFits(Vector3 center, float yaw, float hx, float hz, int island)
        {
            Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
            float height = center.y;
            for (float u = -hx; u <= hx + 0.01f; u += 1f)
            for (float v = -hz; v <= hz + 0.01f; v += 1f)
            {
                Vector3 p = center + rotation * new Vector3(u, 0f, v);
                int x = Mathf.FloorToInt(p.x / k_Cell), z = Mathf.FloorToInt(p.z / k_Cell);
                if (!InGrid(x, z) || s_Island[x, z] != island || s_Ramp[x, z] ||
                    !Mathf.Approximately(s_Height[x, z], height))
                    return false;
            }

            if (IsReserved(center, Mathf.Max(hx, hz)) || NearConnection(center))
                return false;
            foreach (Vector3 corner in new[]
                     {
                         center + rotation * new Vector3(hx, 0f, hz), center + rotation * new Vector3(-hx, 0f, hz),
                         center + rotation * new Vector3(hx, 0f, -hz), center + rotation * new Vector3(-hx, 0f, -hz)
                     })
                if (IsReserved(corner, 1f) || NearConnection(corner))
                    return false;
            return true;
        }

        // Uma torre: a pose (base no ponto, giro, inclinação para um lado) e os blocos do FBX para dentro da malha
        static void PlaceTower(RuinMesh mesh, MeshData bronze, Transform world, string model, Vector3 basePoint,
            float yaw, float tilt, float tiltDirection, System.Random random) =>
            AutoPiece("Torre_" + model.Replace("AR_", ""), basePoint, () => PlaceTowerBody(mesh, PieceBronze(bronze), world,
                model, basePoint, yaw, tilt, tiltDirection, random));

        static void PlaceTowerBody(RuinMesh mesh, MeshData bronze, Transform world, string model, Vector3 basePoint,
            float yaw, float tilt, float tiltDirection, System.Random random)
        {
            Quaternion lean = Quaternion.AngleAxis(tilt,
                Quaternion.Euler(0f, tiltDirection, 0f) * Vector3.right);
            Quaternion rotation = lean * Quaternion.Euler(0f, yaw, 0f);
            Matrix4x4 place = Matrix4x4.TRS(basePoint, rotation, Vector3.one);
            if (!AddTowerModel(mesh, bronze, model, place))
                return;
            foreach ((string m, Vector2 center, Vector2 size) in k_TowerInteriors)
                if (m == model)
                    AddNoSpawnZone(model.Replace("AR_", ""), place, center, new Vector3(size.x, 45f, size.y));
            (float hx, float hz) = TowerFootprint(model);
            Reserve(basePoint, new Vector2(hx + 1f, hz + 1f), yaw);

            if (model == "AR_Torre_Aneis")
            {
                // O anel do meio gira (o FBX dele tem o pivô no meio), um pouco inclinado
                var ring = new GameObject("AnelGirando_Torre_" + Mathf.RoundToInt(basePoint.x) + "_" +
                                          Mathf.RoundToInt(basePoint.z)).transform;
                ring.SetParent(world, false);
                ring.position = place.MultiplyPoint3x4(new Vector3(0f, 31f, 0f));
                Quaternion ringTilt = rotation * Quaternion.Euler((float)random.NextDouble() * 18f + 8f, 0f, 0f);
                ring.rotation = ringTilt;
                var ringMesh = new RuinMesh(7180 + random.Next(1000));
                var ringBronze = new MeshData();
                AddTowerModel(ringMesh, ringBronze, "AR_Torre_Aneis_Anel", Matrix4x4.identity);
                CreateRuin(ring.name, ringMesh, s_Materials.StoneTones, ring, false, -1000f, 2f);
                foreach (Transform child in ring.GetComponentsInChildren<Transform>())
                    GameObjectUtility.SetStaticEditorFlags(child.gameObject, 0);
                var spin = ring.gameObject.AddComponent<SlowRotation>();
                spin.Axis = ringTilt * Vector3.up;
                spin.DegreesPerSecond = ((float)random.NextDouble() < 0.5f ? -1f : 1f) *
                                        (4f + (float)random.NextDouble() * 4f);
                spin.Bob = 0f;
            }
        }

        // Lê o FBX: os pedaços de MAT_Pedra_n vão para o tom n da malha de ruína, os de MAT_Vao para o fundo escuro e
        // os de MAT_Bronze para o bronze
        static bool AddTowerModel(RuinMesh mesh, MeshData bronze, string model, Matrix4x4 place,
            string folder = k_TowerFolder)
        {
            if (!s_TowerCache.TryGetValue(folder + model, out var parts))
            {
                parts = new List<(Mesh, Matrix4x4, Material[])>();
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(folder + model + ".fbx");
                if (asset == null)
                {
                    Debug.LogWarning($"Arquipélago: falta o modelo {model} em {folder} (rodar o script do Blender).");
                    s_TowerCache[folder + model] = parts;
                    return false;
                }

                // A raiz do FBX guarda o giro da troca de eixos do Blender; só a posição dela é tirada
                Matrix4x4 rootInverse = Matrix4x4.Translate(-asset.transform.position);
                foreach (MeshFilter filter in asset.GetComponentsInChildren<MeshFilter>(true))
                {
                    var renderer = filter.GetComponent<MeshRenderer>();
                    if (filter.sharedMesh == null || renderer == null)
                        continue;
                    parts.Add((filter.sharedMesh, rootInverse * filter.transform.localToWorldMatrix,
                        renderer.sharedMaterials));
                }

                s_TowerCache[folder + model] = parts;
            }

            if (parts.Count == 0)
                return false;
            foreach ((Mesh source, Matrix4x4 local, Material[] materials) in parts)
            {
                Matrix4x4 matrix = place * local;
                Vector3[] vertices = source.vertices;
                Vector3[] normals = source.normals;
                Vector2[] uvs = source.uv;
                for (int sub = 0; sub < source.subMeshCount; sub++)
                {
                    string name = sub < materials.Length && materials[sub] != null ? materials[sub].name : "";
                    MeshData target;
                    if (name.StartsWith("MAT_Pedra_") && int.TryParse(name.Substring(10, 1), out int tone))
                        target = mesh.Tones[(tone - 1) % mesh.Tones.Length];
                    else if (name.StartsWith("MAT_Vao"))
                        target = mesh.Dark;
                    else if (name.StartsWith("MAT_Abertura"))
                        target = mesh.Openings;   // portas e janelas modeladas no Blender, UV no atlas das aberturas
                    else if (name.StartsWith("MAT_Bronze"))
                        target = bronze;
                    else
                        target = mesh.Tones[0];
                    int[] triangles = source.GetTriangles(sub);
                    var map = new Dictionary<int, int>();
                    foreach (int index in triangles)
                    {
                        if (!map.TryGetValue(index, out int mapped))
                        {
                            mapped = target.Vertices.Count;
                            target.Vertices.Add(matrix.MultiplyPoint3x4(vertices[index]));
                            target.Normals.Add(normals.Length > index
                                ? matrix.MultiplyVector(normals[index]).normalized
                                : Vector3.up);
                            target.Uvs.Add(uvs.Length > index ? uvs[index] : Vector2.zero);
                            map[index] = mapped;
                        }

                        target.Triangles.Add(mapped);
                    }
                }
            }

            return true;
        }

        // Bronze com azinhavre: verde-azulado manchado com veios mais escuros
        static Material BronzeMaterial()
        {
            if (s_Bronze != null)
                return s_Bronze;
            var verdigris = new Color(0.22f, 0.4f, 0.36f);
            var dark = new Color(0.16f, 0.2f, 0.17f);
            Paint p = GridTextureKit.Tile(32, 32, 7181, verdigris);
            for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                bool streak = (x * 7 + y * 3) % 13 == 0 || (x + y / 4) % 11 == 0;
                p.Set(x, y, p.Vary(streak ? dark : verdigris, 0.07f));
            }

            s_Bronze = GridTextureKit.Surface("Arquipelago_Bronze", p, Color.black);
            return s_Bronze;
        }
    }
}
