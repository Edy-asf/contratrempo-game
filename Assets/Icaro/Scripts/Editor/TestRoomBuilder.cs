using CollectObjects = Unity.AI.Navigation.CollectObjects;
using NavMeshSurface = Unity.AI.Navigation.NavMeshSurface;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using MeshData = Icaro.EditorTools.GridSceneKit.MeshData;
using Paint = Icaro.EditorTools.GridTextureKit.Paint;

namespace Icaro.EditorTools
{
    // Sala de testes (cena própria Sala_Testes; pedido do usuário em 2026-12-03): um galpão de treino de 96 x 96 m com
    // piso quadriculado (linhas a cada 1 m, mais fortes a cada 4 m, para medir distâncias), paredes de 10 m e:
    // - no oeste, cobertura de várias alturas (mureta de 1 m, blocos de 2 e 4 m) e uma plataforma de 6 m com rampa;
    // - no leste, quatro painéis de superfície (pedra, cristal, planta e metal) para conferir os impactos dos tiros;
    // - pilares a cada 10 m da largada, no corredor da direita, para medir alcance;
    // - o fundo (norte) aberto para os chefes (ponto do chefe).
    // O jogador começa no sul olhando para o norte. O TestRoom põe o painel de testes (F12) e pula a tela de título.
    // "Jogar" abre a cena e entra em Play; regerar sempre recria a cena inteira (nada aqui é ajustado à mão).
    public static class TestRoomBuilder
    {
        public const string ScenePath = IcaroAssetUtility.ScenesFolder + "/Sala_Testes.unity";
        const string k_NavMeshFolder = IcaroAssetUtility.ScenesFolder + "/Sala_Testes_NavMesh";
        const string k_Prefix = "Testes";
        const float k_Half = 48f;        // meia largura da sala
        const float k_WallHeight = 10f;
        const float k_Tile = 4f;         // textura de 64 px a cada 4 m (16 px/m)
        static readonly Vector3 k_Start = new Vector3(0f, 0f, -38f);
        static readonly Vector3 k_Boss = new Vector3(0f, 0f, 30f);

        static readonly Color k_Floor = new Color(0.12f, 0.14f, 0.17f);
        static readonly Color k_FloorLine = new Color(0.19f, 0.22f, 0.26f);
        static readonly Color k_FloorMajor = new Color(0.25f, 0.55f, 0.62f);
        static readonly Color k_Wall = new Color(0.17f, 0.19f, 0.23f);
        static readonly Color k_WallSeam = new Color(0.09f, 0.1f, 0.13f);
        static readonly Color k_Block = new Color(0.27f, 0.29f, 0.32f);
        static readonly Color k_Hazard = new Color(0.95f, 0.62f, 0.15f);

        static GridTheme Theme() => new GridTheme
        {
            Biome = "Testes",
            BiomeIndex = 0,
            SceneName = "Sala_Testes",
            FogColor = new Color(0.06f, 0.08f, 0.11f),
            FogDensity = 0.0025f,
            AmbientSky = new Color(0.75f, 0.82f, 0.95f),
            AmbientEquator = new Color(0.45f, 0.5f, 0.58f),
            AmbientGround = new Color(0.2f, 0.22f, 0.25f),
            MoonColor = new Color(0.85f, 0.9f, 1f),
            MoonIntensity = 1.2f,
            SkyBlue = new Color(0.05f, 0.1f, 0.18f),
            SkyPurple = new Color(0.08f, 0.05f, 0.14f),
            PlanetSize = 0.12f,
            StarDensity = 0.6f,
            AuroraStrength = 0f,
        };

        [MenuItem("Ícaro/Sala de testes/Gerar cena", priority = 40)]
        static void GenerateMenu()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            Generate();
        }

        [MenuItem("Ícaro/Sala de testes/Jogar", priority = 41)]
        static void Play()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[Ícaro] Saia do Play antes de ir para a sala de testes.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath))
                Generate();
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        public static void Generate()
        {
            try
            {
                EditorUtility.DisplayProgressBar("Sala de testes", "Texturas", 0.1f);
                GridTextureKit.BeginSession();
                Material floor = GridTextureKit.Surface(k_Prefix + "_Piso", PaintFloor(), k_FloorMajor * 0.6f);
                Material wall = GridTextureKit.Surface(k_Prefix + "_Parede", PaintWall(), Color.black);
                Material block = GridTextureKit.Surface(k_Prefix + "_Bloco", PaintBlock(), Color.black);
                Material rock = GridTextureKit.Surface(k_Prefix + "_Pedra", GridTextureKit.PaintRock(), Color.black);
                Material crystal = GridTextureKit.Surface(k_Prefix + "_Cristal", PaintCrystal(),
                    new Color(0.7f, 0.4f, 1f) * 1.6f);
                Material plant = GridTextureKit.Surface(k_Prefix + "_Musgo", PaintMoss(), Color.black);
                Material metal = GridTextureKit.Surface(k_Prefix + "_Metal", PaintMetal(), Color.black);

                EditorUtility.DisplayProgressBar("Sala de testes", "Cena", 0.3f);
                GridTheme theme = Theme();
                Material sky = GridSceneKit.NightSkyMaterial(theme);
                VisualSettingsBuilder.Result visuals = VisualSettingsBuilder.Apply(BiomePalettes.Bosque);
                Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                Transform systems = SceneSystemsBuilder.BuildSystems(scene, visuals);
                GridSceneKit.ApplyNight(theme, sky, systems);

                var world = new GameObject("SalaDeTestes").transform;
                BuildRoom(world, floor, wall, block);
                BuildSurfaces(world, rock, crystal, plant, metal);

                Transform start = Marker("Largada", k_Start, Vector3.forward, world);
                Transform bossPoint = Marker("PontoDoChefe", k_Boss, Vector3.back, world);
                PlacePlayer(scene, start);

                var test = new GameObject("TestesDaSala").AddComponent<TestRoom>();
                test.transform.SetParent(world, false);
                test.Balance = CombatAssetsBuilder.Balance;
                test.Weapons = WeaponAssetsBuilder.Catalog;
                test.BossPoint = bossPoint;
                test.PlayerStart = start;
                FillDefinitions(test);

                EditorUtility.DisplayProgressBar("Sala de testes", "NavMesh", 0.7f);
                EditorSceneManager.SaveScene(scene, ScenePath);
                var navObject = new GameObject("NavMesh");
                navObject.transform.SetParent(world, false);
                var surface = navObject.AddComponent<NavMeshSurface>();
                surface.collectObjects = CollectObjects.Volume;
                surface.center = new Vector3(0f, 6f, 0f);
                surface.size = new Vector3(k_Half * 2f + 4f, 24f, k_Half * 2f + 4f);
                surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
                GridSceneKit.BakeNavMesh(surface, k_NavMeshFolder, "Sala_Testes");

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
                Debug.Log($"[Ícaro] Sala de testes gerada em {ScenePath}. Dê Play e aperte F12 para o painel.");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        // As fichas gravadas na cena (no Editor o TestRoom completa sozinho com as do projeto)
        static void FillDefinitions(TestRoom test)
        {
            test.Enemies.Clear();
            test.Bosses.Clear();
            foreach (string guid in AssetDatabase.FindAssets("t:EnemyDefinition"))
            {
                var definition = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (!definition || !definition.Prefab || test.Hidden.Contains(definition.name))
                    continue;
                bool boss = definition is BossDefinition || definition.name.StartsWith("Chefe_");
                (boss ? test.Bosses : test.Enemies).Add(definition);
            }
        }

        static Transform Marker(string name, Vector3 position, Vector3 forward, Transform parent)
        {
            var marker = new GameObject(name).transform;
            marker.SetParent(parent, false);
            marker.SetPositionAndRotation(position, Quaternion.LookRotation(forward));
            return marker;
        }

        static void PlacePlayer(Scene scene, Transform start)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(IcaroPrefabBuilder.PlayerVariantPath);
            if (!prefab)
            {
                Debug.LogError("[Ícaro] Player_Icaro não encontrado: rode Ícaro > Gerar prefabs.");
                return;
            }

            var player = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            player.transform.SetPositionAndRotation(start.position + Vector3.up * 0.2f, start.rotation);
        }

        // ---------- sala ----------

        static void BuildRoom(Transform world, Material floorMaterial, Material wallMaterial, Material blockMaterial)
        {
            // Piso: uma laje só, com 1 m de espessura (o topo em y = 0)
            var floor = new MeshData();
            Box(floor, new Vector3(0f, -0.5f, 0f), new Vector3(k_Half * 2f, 1f, k_Half * 2f), true);
            GridSceneKit.CreateObject(k_Prefix + "_Piso", "Piso", floor, floorMaterial, world, true);

            // Paredes por fora do piso (encostam só pela quina, sem faces coplanares com o topo do piso)
            var walls = new MeshData();
            float t = 2f, h = k_WallHeight, span = k_Half * 2f + t * 2f;
            Box(walls, new Vector3(0f, h * 0.5f - 1f, k_Half + t * 0.5f), new Vector3(span, h + 1f, t), false);
            Box(walls, new Vector3(0f, h * 0.5f - 1f, -k_Half - t * 0.5f), new Vector3(span, h + 1f, t), false);
            Box(walls, new Vector3(k_Half + t * 0.5f, h * 0.5f - 1f, 0f), new Vector3(t, h + 1f, k_Half * 2f), false);
            Box(walls, new Vector3(-k_Half - t * 0.5f, h * 0.5f - 1f, 0f), new Vector3(t, h + 1f, k_Half * 2f), false);
            GridSceneKit.CreateObject(k_Prefix + "_Paredes", "Paredes", walls, wallMaterial, world, true);

            // Cobertura e níveis no oeste; pilares de distância no corredor da direita
            var blocks = new MeshData();
            Box(blocks, new Vector3(-30f, 0.5f, -22f), new Vector3(8f, 1f, 1f), false);       // mureta de 1 m
            Box(blocks, new Vector3(-20f, 0.5f, -14f), new Vector3(1f, 1f, 6f), false);
            Box(blocks, new Vector3(-36f, 1f, -10f), new Vector3(2f, 2f, 2f), false);         // blocos de 2 m
            Box(blocks, new Vector3(-26f, 1f, -6f), new Vector3(2f, 2f, 2f), false);
            Box(blocks, new Vector3(-18f, 1f, 2f), new Vector3(2f, 2f, 4f), false);
            Box(blocks, new Vector3(-38f, 2f, 6f), new Vector3(4f, 4f, 4f), false);           // bloco de 4 m
            Box(blocks, new Vector3(-24f, 2f, 12f), new Vector3(6f, 4f, 2f), false);
            Box(blocks, new Vector3(-36f, 3f, 26f), new Vector3(10f, 6f, 8f), false);         // plataforma de 6 m
            Ramp(blocks, new Vector3(-36f, 0f, 22f), 4f, 12f, 6f);                          // rampa até ela
            for (int i = 1; i <= 6; i++)
                Box(blocks, new Vector3(20f, 1.5f, k_Start.z + i * 10f), new Vector3(1f, 3f, 1f), false);
            GridSceneKit.CreateObject(k_Prefix + "_Blocos", "Cobertura", blocks, blockMaterial, world, true);
        }

        // Painéis de superfície no leste (o nome do objeto e do material diz a superfície ao impacto dos tiros)
        static void BuildSurfaces(Transform world, Material rock, Material crystal, Material plant, Material metal)
        {
            (string name, Material material)[] panels =
            {
                ("Painel_Pedra", rock), ("Painel_Cristal", crystal), ("Painel_Planta_Musgo", plant), ("Painel_Metal", metal),
            };
            for (int i = 0; i < panels.Length; i++)
            {
                var data = new MeshData();
                Box(data, new Vector3(42f, 3f, -18f + i * 9f), new Vector3(1.5f, 6f, 6f), false);
                GridSceneKit.CreateObject($"{k_Prefix}_{panels[i].name}", panels[i].name, data, panels[i].material,
                    world, true);
            }
        }

        // Caixa com a textura em 4 m por face; 'withBottom' fecha a face de baixo
        static void Box(MeshData data, Vector3 center, Vector3 size, bool withBottom)
        {
            Vector3 e = size * 0.5f;
            Vector3 c = center;
            Vector3 P(float x, float y, float z) => c + new Vector3(x * e.x, y * e.y, z * e.z);
            data.AddQuadAuto(P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), Vector3.up, k_Tile);
            if (withBottom)
                data.AddQuadAuto(P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1), Vector3.down, k_Tile);
            data.AddQuadAuto(P(-1, -1, 1), P(-1, 1, 1), P(1, 1, 1), P(1, -1, 1), Vector3.forward, k_Tile);
            data.AddQuadAuto(P(1, -1, -1), P(1, 1, -1), P(-1, 1, -1), P(-1, -1, -1), Vector3.back, k_Tile);
            data.AddQuadAuto(P(1, -1, 1), P(1, 1, 1), P(1, 1, -1), P(1, -1, -1), Vector3.right, k_Tile);
            data.AddQuadAuto(P(-1, -1, -1), P(-1, 1, -1), P(-1, 1, 1), P(-1, -1, 1), Vector3.left, k_Tile);
        }

        // Rampa que sobe para +z: começa no chão em 'foot' (meio da beirada de baixo) e chega a 'height' depois de
        // 'length' metros, com as laterais e o fundo fechados
        static void Ramp(MeshData data, Vector3 foot, float width, float length, float height)
        {
            float w = width * 0.5f;
            Vector3 bl = foot + new Vector3(-w, 0f, -length), br = foot + new Vector3(w, 0f, -length);
            Vector3 tl = foot + new Vector3(-w, height, 0f), tr = foot + new Vector3(w, height, 0f);
            Vector3 fl = foot + new Vector3(-w, 0f, 0f), fr = foot + new Vector3(w, 0f, 0f);
            Vector3 up = new Vector3(0f, length, -height).normalized;
            data.AddQuadAuto(bl, tl, tr, br, up, k_Tile);
            data.AddTriangleAuto(bl, fl, tl, Vector3.left, k_Tile);
            data.AddTriangleAuto(br, tr, fr, Vector3.right, k_Tile);
        }

        // ---------- texturas (64 px = 4 m) ----------

        // Piso de treino: placas escuras, linha fina a cada metro e a linha acesa de 4 m nas beiras
        static Paint PaintFloor()
        {
            Paint p = GridTextureKit.Tile(64, 64, 3101, k_Floor);
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                Color c = p.Vary(k_Floor, 0.025f);
                if (x % 16 == 0 || y % 16 == 0)
                    c = p.Vary(k_FloorLine, 0.02f);
                p.Set(x, y, c);
            }

            for (int i = 0; i < 64; i++)
            {
                p.Set(i, 0, k_FloorMajor, true);
                p.Set(0, i, k_FloorMajor, true);
            }

            return p;
        }

        // Parede de painéis: juntas a cada 2 m e uma faixa escura no meio
        static Paint PaintWall()
        {
            Paint p = GridTextureKit.Tile(64, 64, 3102, k_Wall);
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                Color c = p.Vary(k_Wall, 0.03f);
                if (x % 32 == 0 || y % 32 == 0)
                    c = k_WallSeam;
                else if (y == 31 || x == 31)
                    c = Color.Lerp(k_Wall, Color.white, 0.12f);
                p.Set(x, y, c);
            }

            return p;
        }

        // Blocos de treino: cinza com juntas a cada metro e a faixa listrada de aviso no alto
        static Paint PaintBlock()
        {
            Paint p = GridTextureKit.Tile(64, 64, 3103, k_Block);
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                Color c = p.Vary(k_Block, 0.03f);
                if (x % 16 == 0 || y % 16 == 0)
                    c = Color.Lerp(k_Block, Color.black, 0.35f);
                if (y >= 58 && y <= 61)
                    c = ((x + y) / 4) % 2 == 0 ? k_Hazard : new Color(0.08f, 0.08f, 0.09f);
                p.Set(x, y, c);
            }

            return p;
        }

        // Cristal lilás em facetas, com veios acesos
        static Paint PaintCrystal()
        {
            var dark = new Color(0.22f, 0.1f, 0.34f);
            var mid = new Color(0.45f, 0.25f, 0.7f);
            var light = new Color(0.85f, 0.7f, 1f);
            Paint p = GridTextureKit.Tile(64, 64, 3104, dark);
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                int facet = ((x / 8) * 7 + (y / 8) * 3) % 5;
                p.Set(x, y, p.Vary(Color.Lerp(dark, mid, facet / 4f), 0.04f));
            }

            for (int i = 0; i < 9; i++)
            {
                int x0 = p.Range(0, 64), y0 = p.Range(0, 64), length = p.Range(8, 20);
                for (int k = 0; k < length; k++)
                    p.Set((x0 + k) % 64, (y0 + k / 2) % 64, light, true);
            }

            return p;
        }

        // Musgo verde em tufos
        static Paint PaintMoss()
        {
            var baseColor = new Color(0.14f, 0.24f, 0.1f);
            Paint p = GridTextureKit.Tile(64, 64, 3105, baseColor);
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
                p.Set(x, y, p.Vary(baseColor, 0.05f));
            for (int i = 0; i < 70; i++)
                p.Dot(p.Range(0, 64), p.Range(0, 64), p.Vary(new Color(0.3f, 0.48f, 0.16f), 0.06f), p.Range(1, 3));
            for (int i = 0; i < 40; i++)
                p.Set(p.Range(0, 64), p.Range(0, 64), new Color(0.07f, 0.12f, 0.05f));
            return p;
        }

        // Chapas de metal com rebites
        static Paint PaintMetal()
        {
            var steel = new Color(0.36f, 0.39f, 0.43f);
            Paint p = GridTextureKit.Tile(64, 64, 3106, steel);
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                Color c = p.Vary(Color.Lerp(steel, Color.white, (y % 32) / 160f), 0.02f);
                if (x % 32 == 0 || y % 32 == 0)
                    c = new Color(0.16f, 0.17f, 0.19f);
                p.Set(x, y, c);
            }

            for (int bx = 0; bx < 2; bx++)
            for (int by = 0; by < 2; by++)
            foreach (Vector2Int corner in new[] { new Vector2Int(4, 4), new Vector2Int(27, 4), new Vector2Int(4, 27),
                         new Vector2Int(27, 27) })
            {
                int x = bx * 32 + corner.x, y = by * 32 + corner.y;
                p.Set(x, y, new Color(0.65f, 0.68f, 0.72f));
                p.Set(x + 1, y, new Color(0.2f, 0.21f, 0.23f));
            }

            return p;
        }
    }
}
