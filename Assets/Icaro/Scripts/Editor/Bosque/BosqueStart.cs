using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using MeshData = Icaro.EditorTools.GridSceneKit.MeshData;
using Paint = Icaro.EditorTools.GridTextureKit.Paint;

namespace Icaro.EditorTools
{
    // Área inicial do Bosque (redesenho de 2026-11-15/16): a cápsula de evacuação EV-09 caiu num platô 38 m acima do
    // vale e abriu uma cratera de verdade (BosqueCrater: paredes de terra, crista, poço, rampa de desabamento por onde
    // se sai); o jogador acorda dentro dela, ao lado da cápsula cravada de bico (modelo do Blender,
    // ArteFonte/Bosque/Capsula/capsula.py), entre destroços, fogo laranja e fumaça. Aqui ficam também o chão orgânico
    // (material Icaro/ForestGround: capim, trilha e cratera numa malha só, pela cor do vértice) e as ruínas do vale.
    // Usa um sorteio próprio: mexer aqui não muda as salas.
    public static partial class BosqueBuilder
    {
        const string k_ModelFolder = IcaroAssetUtility.Root + "/Models/Bosque";
        const int k_CraterSub = 5;   // cada célula da cratera vira 5 x 5 quadrados de 0,4 m

        // Peso da trilha em cada canto de célula (com a margem): 1 no meio do caminho, 0 a ~3,3 m dele
        static float[,] s_Trail;

        // ---------- chão orgânico ----------

        static void ComputeTrail()
        {
            int w = k_Width + 2 * k_Margin + 1, d = s_Depth + 2 * k_Margin + 1;
            s_Trail = new float[w, d];
            void Stamp(int cx, int cz, float value)
            {
                int i = cx + k_Margin, j = cz + k_Margin;
                if (i >= 0 && j >= 0 && i < w && j < d && value > s_Trail[i, j])
                    s_Trail[i, j] = value;
            }

            foreach (PathSpec path in s_Paths)
            {
                if (path.Samples == null)
                    continue;
                foreach (Vector2 p in path.Samples)
                {
                    for (int cx = Mathf.FloorToInt(p.x) - 2; cx <= p.x + 3; cx++)
                    for (int cz = Mathf.FloorToInt(p.y) - 2; cz <= p.y + 3; cz++)
                    {
                        float meters = Vector2.Distance(new Vector2(cx, cz), p) * k_Cell;
                        Stamp(cx, cz, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.1f, 3.3f, meters)));
                    }
                }
            }

            // Trilhas desenhadas dentro das salas
            for (int x = 0; x < k_Width; x++)
            for (int z = 0; z < s_Depth; z++)
            {
                if (s_Owner[x, z] == 0 || s_Kind[x, z] != Kind.Path)
                    continue;
                Stamp(x, z, 1f);
                Stamp(x + 1, z, 1f);
                Stamp(x, z + 1, 1f);
                Stamp(x + 1, z + 1, 1f);
            }
        }

        static float TrailAt(int cx, int cz)
        {
            int i = cx + k_Margin, j = cz + k_Margin;
            return s_Trail == null || i < 0 || j < 0 || i >= s_Trail.GetLength(0) || j >= s_Trail.GetLength(1)
                ? 0f
                : s_Trail[i, j];
        }

        // Células que levam a malha fina da cratera (20 m em volta do centro, com folga)
        static bool InCrater(int x, int z) =>
            x >= Mathf.FloorToInt(k_Crater.x) - 11 && x < Mathf.FloorToInt(k_Crater.x) + 11 &&
            z >= Mathf.FloorToInt(k_Crater.y) - 11 && z < Mathf.FloorToInt(k_Crater.y) + 12;

        // O que a cratera soma ao chão num ponto do mundo (0 fora dela)
        static float CraterOffset(float wx, float wz) =>
            BosqueCrater.Height(wx - k_Crater.x * k_Cell, wz - k_Crater.y * k_Cell);

        // Ponto a 'distance' metros do centro da cratera, na direção 'angle' (graus a partir do leste)
        static Vector3 CraterPoint(float distance, float angle) =>
            CellToWorld(k_Crater) + new Vector3(Mathf.Cos(angle * Mathf.Deg2Rad), 0f, Mathf.Sin(angle * Mathf.Deg2Rad)) *
            distance;

        // Célula de encosta muito inclinada (a face do penhasco): sem árvores nem plantas
        static bool Steep(int x, int z)
        {
            if (!Smooth(x, z))
                return false;
            (float sw, float se, float ne, float nw) = Corners(x, z);
            return Mathf.Max(Mathf.Max(sw, se), Mathf.Max(ne, nw)) - Mathf.Min(Mathf.Min(sw, se), Mathf.Min(ne, nw)) >
                   3.5f;
        }

        // Topo de célula do chão orgânico: a cor do vértice leva a trilha (R = 0 nela) e a UV0.y marca a rocha do
        // penhasco (UV0.x, a profundidade da cratera, fica 0)
        static void AddGround(MeshData mesh, int x, int z, float sw, float se, float ne, float nw, bool flat)
        {
            float x0 = x * k_Cell, x1 = x0 + k_Cell, z0 = z * k_Cell, z1 = z0 + k_Cell;
            int start = mesh.Vertices.Count;
            mesh.Vertices.Add(new Vector3(x0, sw, z0));
            mesh.Vertices.Add(new Vector3(x0, nw, z1));
            mesh.Vertices.Add(new Vector3(x1, ne, z1));
            mesh.Vertices.Add(new Vector3(x1, se, z0));
            mesh.Normals.Add(flat ? Vector3.up : CornerNormal(x, z));
            mesh.Normals.Add(flat ? Vector3.up : CornerNormal(x, z + 1));
            mesh.Normals.Add(flat ? Vector3.up : CornerNormal(x + 1, z + 1));
            mesh.Normals.Add(flat ? Vector3.up : CornerNormal(x + 1, z));
            for (int k = 0; k < 4; k++)
            {
                int cx = x + (k >= 2 ? 1 : 0), cz = z + (k == 1 || k == 2 ? 1 : 0);
                mesh.Uvs.Add(new Vector2(0f, !flat && OnCliff(cx * k_Cell, cz * k_Cell) ? 1f : 0f));
                mesh.Colors.Add(new Color(1f - TrailAt(cx, cz), 1f - TurnedAt(cx, cz), 1f, 1f - WetAt(cx, cz)));
            }

            if (Mathf.Abs(sw - ne) <= Mathf.Abs(se - nw))
            {
                mesh.Triangles.Add(start);
                mesh.Triangles.Add(start + 1);
                mesh.Triangles.Add(start + 2);
                mesh.Triangles.Add(start);
                mesh.Triangles.Add(start + 2);
                mesh.Triangles.Add(start + 3);
            }
            else
            {
                mesh.Triangles.Add(start);
                mesh.Triangles.Add(start + 1);
                mesh.Triangles.Add(start + 3);
                mesh.Triangles.Add(start + 1);
                mesh.Triangles.Add(start + 2);
                mesh.Triangles.Add(start + 3);
            }
        }

        // Célula da cratera: o chão de antes (os cantos da célula) mais a forma da cratera, em quadrados de 0,4 m. A
        // cor do vértice leva a terra revirada (G = 0) e o queimado (B = 0), e a UV0.x a profundidade abaixo do chão
        // de antes (as faces íngremes mostram a terra em camadas por ela)
        static void AddCraterCell(MeshData mesh, int x, int z, float sw, float se, float ne, float nw)
        {
            Vector3 center = CellToWorld(k_Crater);
            int start = mesh.Vertices.Count, n = k_CraterSub + 1;
            float slopeX = (se - sw + ne - nw) * 0.5f / k_Cell, slopeZ = (nw - sw + ne - se) * 0.5f / k_Cell;
            float t00 = TrailAt(x, z), t10 = TrailAt(x + 1, z), t01 = TrailAt(x, z + 1), t11 = TrailAt(x + 1, z + 1);
            const float e = 0.2f;
            for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                float tx = (float)i / k_CraterSub, tz = (float)j / k_CraterSub;
                float wx = (x + tx) * k_Cell, wz = (z + tz) * k_Cell;
                float dx = wx - center.x, dz = wz - center.z;
                float offset = BosqueCrater.Height(dx, dz);
                float ground = Mathf.Lerp(Mathf.Lerp(sw, se, tx), Mathf.Lerp(nw, ne, tx), tz);
                float hx = (BosqueCrater.Height(dx + e, dz) - BosqueCrater.Height(dx - e, dz)) / (2f * e) + slopeX;
                float hz = (BosqueCrater.Height(dx, dz + e) - BosqueCrater.Height(dx, dz - e)) / (2f * e) + slopeZ;
                BosqueCrater.Masks(dx, dz, out float turned, out float burnt);
                float trail = Mathf.Lerp(Mathf.Lerp(t00, t10, tx), Mathf.Lerp(t01, t11, tx), tz);
                mesh.Vertices.Add(new Vector3(wx, ground + offset, wz));
                mesh.Normals.Add(new Vector3(-hx, 1f, -hz).normalized);
                mesh.Uvs.Add(new Vector2(-offset, 0f));
                mesh.Colors.Add(new Color(1f - trail, 1f - Mathf.Clamp01(turned), 1f - Mathf.Clamp01(burnt), 1f));
            }

            for (int j = 0; j < k_CraterSub; j++)
            for (int i = 0; i < k_CraterSub; i++)
            {
                int a = start + j * n + i;
                mesh.Triangles.Add(a);
                mesh.Triangles.Add(a + n);
                mesh.Triangles.Add(a + n + 1);
                mesh.Triangles.Add(a);
                mesh.Triangles.Add(a + n + 1);
                mesh.Triangles.Add(a + 1);
            }
        }

        // Material do chão: as texturas novas (BosqueGroundArt) sobre o capim e a rocha do tema
        static Material GroundMaterial()
        {
            Texture2D Tex(string name, Paint paint) => GridTextureKit.Save(name, paint.W, paint.Pixels);
            Material material = GridTextureKit.LoadOrCreate("Bosque_Chao_Organico");
            Shader shader = Shader.Find("Icaro/ForestGround");
            if (!shader)
            {
                Debug.LogError("[Ícaro] Shader Icaro/ForestGround não encontrado: o chão fica com o capim antigo.");
                return s_Forest.Grass;
            }

            material.shader = shader;
            material.SetTexture("_BaseMap", s_Forest.Grass.GetTexture("_BaseMap"));
            material.SetTexture("_CliffMap", s_Forest.Rock.GetTexture("_BaseMap"));
            material.SetTexture("_TallMap", Tex("Bosque_Chao_CapimAlto", BosqueGroundArt.PaintTallGrass(4101)));
            // O musgo saiu do chão (pedido do usuário em 2026-11-16): apaga a textura das gerações anteriores
            string moss = GridTextureKit.Folder + "/Bosque_Chao_Musgo.png";
            if (AssetDatabase.LoadMainAssetAtPath(moss))
                AssetDatabase.DeleteAsset(moss);
            material.SetTexture("_LitterMap", Tex("Bosque_Chao_Folhas", BosqueGroundArt.PaintLitter(4103)));
            material.SetTexture("_StoneMap", Tex("Bosque_Chao_Pedra", BosqueGroundArt.PaintOutcrop(4104)));
            material.SetTexture("_TrailMap", Tex("Bosque_Chao_Trilha", BosqueGroundArt.PaintTrail(4105)));
            material.SetTexture("_TurnedMap", Tex("Bosque_Chao_Revirada", BosqueGroundArt.PaintTurned(4106)));
            material.SetTexture("_BurntMap", Tex("Bosque_Chao_Queimado", BosqueGroundArt.PaintBurnt(4107)));
            material.SetTexture("_StrataMap", Tex("Bosque_Chao_Camadas", BosqueGroundArt.PaintStrata(4108)));
            // As manchas de lajes de ardósia no capim saíram (pedido do usuário em 2026-11-17)
            material.SetFloat("_StoneAmount", 0f);
            material.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(material);
            return material;
        }

        // ---------- cratera, cápsula e ruínas do vale ----------

        static void BuildStart()
        {
            System.Random saved = s_Random;
            s_Random = new System.Random(4127);
            try
            {
                // Cada construção da área inicial é uma peça solta (ajustes manuais, BosquePieces; as malhas antigas
                // saem no começo da geração, antes das salas)
                BuildCrashSite();
                StairHeights();
                Piece("Escadaria", new Vector3((k_StairX0 + k_StairX1) * 0.5f, s_StairBottom, k_StairSouth + 2f * k_StairLane),
                    BuildCliffStairs);
                River plateau = s_Rivers.Find(river => river.Plateau);
                if (plateau != null)
                    Piece("Cachoeira", OnSurface(CellToWorld(plateau.Points[plateau.Points.Count - 1])), BuildWaterfall);
                BuildCliffFoot();
                BuildValleyRuins();
                BuildCamp();
                DecoratePaths();
                BuildBridges();
                BuildMoments();
            }
            finally
            {
                s_Random = saved;
            }
        }

        static void BuildCrashSite()
        {
            var root = new GameObject("Cratera_Queda").transform;
            root.SetParent(s_World, false);
            Dictionary<string, Material> materials = CapsuleMaterials();

            // Cápsula: a ponta do bico no fundo do poço, enterrada ao longo do eixo; o escudo pende para noroeste e
            // a escotilha fica virada para onde o jogador acorda
            float lean = BosqueCrater.CapsuleLean * Mathf.Deg2Rad;
            float leanAngle = BosqueCrater.CapsuleLeanAngle * Mathf.Deg2Rad;
            float hatchAngle = BosqueCrater.CapsuleHatchAngle * Mathf.Deg2Rad;
            var axis = new Vector3(Mathf.Sin(lean) * Mathf.Cos(leanAngle), Mathf.Cos(lean),
                Mathf.Sin(lean) * Mathf.Sin(leanAngle));
            var hatch = new Vector3(Mathf.Cos(hatchAngle), 0f, Mathf.Sin(hatchAngle));
            Vector3 front = (hatch - axis * Vector3.Dot(hatch, axis)).normalized;
            Quaternion pose = Quaternion.LookRotation(front, axis);
            Vector3 origin = OnSurface(CellToWorld(k_Crater)) - axis * BosqueCrater.CapsuleBury;
            ManualAdjustmentsTool.Register(PlaceModel("PR_Capsula_EV09", origin, pose, 1f, root, materials, true),
                "PR_Capsula_EV09");
            Vector3 Local(float[] p) => origin + pose * new Vector3(p[0], p[1], p[2]);

            // Sinalizador de emergência (âmbar, falhando) e a lâmpada de dentro
            Light beacon = PointLight("Luz_Sinalizador", Local(BosqueCrater.CapsuleBeacon) + front * 0.4f, root,
                new Color(1f, 0.62f, 0.2f), 5f, 9f);
            beacon.gameObject.AddComponent<LightFlicker>();
            PointLight("Luz_Cabine", Local(BosqueCrater.CapsuleCabinLamp), root, new Color(1f, 0.6f, 0.22f), 2f, 4f);

            // Fogo no rasgo do casco
            Vector3 hullFire = Local(BosqueCrater.CapsuleFire);
            Flame(hullFire, 1.3f, root);
            Smoke(hullFire + Vector3.up * 0.8f, 0.8f, root);
            PointLight("Luz_Fogo_Casco", hullFire + Vector3.up * 0.9f, root, new Color(1f, 0.52f, 0.18f), 9f, 13f);

            // Destroços espalhados, assentados no chão da cratera
            foreach (BosqueCrater.Piece piece in BosqueCrater.Debris)
            {
                Vector3 p = CraterPoint(piece.Distance, piece.Angle);
                Vector3 ground = OnSurface(p);
                const float e = 0.3f;
                var normal = new Vector3(SurfaceAt(p.x - e, p.z) - SurfaceAt(p.x + e, p.z), 2f * e,
                    SurfaceAt(p.x, p.z - e) - SurfaceAt(p.x, p.z + e)).normalized;
                Quaternion rotation = Quaternion.FromToRotation(Vector3.up, normal) *
                                      Quaternion.Euler(piece.Pitch, -piece.Yaw, piece.Roll);
                bool solid = piece.Model.EndsWith("Tanque") || piece.Model.EndsWith("Propulsor");
                ManualAdjustmentsTool.Register(
                    PlaceModel(piece.Model, ground - normal * piece.Sink, rotation, piece.Scale, root, materials, solid),
                    piece.Model);
            }

            // Fogos no chão (laranja, fogo comum), os maiores com fumaça e luz
            float[] fires = BosqueCrater.Fires;
            for (int i = 0; i + 3 < fires.Length; i += 4)
            {
                Vector3 p = OnSurface(CraterPoint(fires[i], fires[i + 1]));
                Flame(p, fires[i + 2], root);
                if (fires[i + 3] < 0.5f)
                    continue;
                Smoke(p + Vector3.up * fires[i + 2] * 0.7f, 0.6f, root);
                PointLight("Luz_Fogo", p + Vector3.up * (fires[i + 2] * 0.6f + 0.3f), root, new Color(1f, 0.52f, 0.18f),
                    7f, 11f);
            }

            // Pedras arrancadas, na terra jogada para fora (longe da rampa)
            foreach ((float distance, float angle) in new[] { (15f, 200f), (16.5f, 320f), (14.8f, 140f), (17f, 22f), (15.5f, 255f) })
            {
                Vector3 p = OnSurface(CraterPoint(distance, angle));
                Piece("Pedras", p, () => RockCluster(p, 1.5f, 3));
            }
        }

        static GameObject PlaceModel(string model, Vector3 position, Quaternion rotation, float scale, Transform parent,
            Dictionary<string, Material> materials, bool collider)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{k_ModelFolder}/{model}.fbx");
            if (!prefab)
            {
                Debug.LogWarning($"[Ícaro] Bosque: falta {k_ModelFolder}/{model}.fbx (rode ArteFonte/Bosque/Capsula/capsula.py no Blender).");
                return null;
            }

            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.SetPositionAndRotation(position, rotation * prefab.transform.rotation);
            go.transform.localScale = prefab.transform.localScale * scale;
            foreach (MeshRenderer renderer in go.GetComponentsInChildren<MeshRenderer>())
            {
                Material[] slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    if (slots[i] && materials.TryGetValue(slots[i].name, out Material replacement))
                        slots[i] = replacement;
                }

                renderer.sharedMaterials = slots;
                if (collider && renderer.TryGetComponent(out MeshFilter filter))
                    renderer.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
            }

            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            return go;
        }

        static Light PointLight(string name, Vector3 position, Transform parent, Color color, float intensity,
            float range)
        {
            var light = new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(parent, false);
            light.transform.position = position;
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
            return light;
        }

        static void Flame(Vector3 foot, float height, Transform parent)
        {
            var flame = new GameObject("Chama").AddComponent<SpriteFlame>();
            flame.Warm = true;
            flame.Height = height;
            flame.transform.SetParent(parent, false);
            flame.transform.position = foot + Vector3.down * (height * 0.06f);
        }

        // Fumaça escura subindo, em rolos de pixel art; partículas em laço (param com o mundo congelado)
        static void Smoke(Vector3 position, float scale, Transform parent)
        {
            var go = new GameObject("Fumaca");
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var system = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = system.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(8f, 12f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f * scale, 2.3f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(1.6f * scale, 3f * scale);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.13f, 0.12f, 0.14f, 0.85f),
                new Color(0.27f, 0.24f, 0.26f, 0.7f));
            main.maxParticles = 120;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 6f;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 10f;
            shape.radius = 0.5f * scale;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            ParticleSystem.VelocityOverLifetimeModule velocity = system.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
            velocity.y = new ParticleSystem.MinMaxCurve(0f, 0f);
            velocity.z = new ParticleSystem.MinMaxCurve(0.15f, 0.4f);
            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 2.8f));
            ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
            color.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.75f, 0.55f), 0f), new GradientColorKey(Color.white, 0.15f),
                        new GradientColorKey(new Color(0.8f, 0.8f, 0.85f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0.6f, 0.6f),
                        new GradientAlphaKey(0f, 1f) });
            color.color = fade;
            ParticleSystem.NoiseModule noise = system.noise;
            noise.enabled = true;
            noise.strength = 0.4f * scale;
            noise.frequency = 0.15f;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = SmokeMaterial();
            renderer.sortMode = ParticleSystemSortMode.Distance;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            // Fagulhas
            var sparks = new GameObject("Fagulhas");
            sparks.transform.SetParent(go.transform, false);
            var sparkSystem = sparks.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule sm = sparkSystem.main;
            sm.loop = true;
            sm.prewarm = true;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(2f, 4.5f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
            sm.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.45f, 0.12f), new Color(1f, 0.75f, 0.3f));
            sm.maxParticles = 60;
            sm.simulationSpace = ParticleSystemSimulationSpace.World;
            ParticleSystem.EmissionModule se = sparkSystem.emission;
            se.rateOverTime = 7f * scale;
            ParticleSystem.ShapeModule ss = sparkSystem.shape;
            ss.shapeType = ParticleSystemShapeType.Cone;
            ss.angle = 22f;
            ss.radius = 0.4f * scale;
            ss.rotation = new Vector3(-90f, 0f, 0f);
            ParticleSystem.NoiseModule sn = sparkSystem.noise;
            sn.enabled = true;
            sn.strength = 1f;
            sn.frequency = 0.6f;
            ParticleSystem.ColorOverLifetimeModule sc = sparkSystem.colorOverLifetime;
            sc.enabled = true;
            var glow = new Gradient();
            glow.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.3f, 0.1f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
            sc.color = glow;
            var sr = sparks.GetComponent<ParticleSystemRenderer>();
            sr.sharedMaterial = GridTextureKit.SporeMaterial();
            sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static Material s_SmokeMaterial;

        // Rolo de fumaça em pixel art (32 x 32: círculos sobrepostos em três tons, a beira em degraus)
        static Material SmokeMaterial()
        {
            if (s_SmokeMaterial)
                return s_SmokeMaterial;
            const int n = 32;
            var pixels = new Color[n * n];
            var random = new System.Random(5177);
            var blobs = new List<(float x, float y, float r)>();
            for (int k = 0; k < 7; k++)
                blobs.Add((10f + (float)random.NextDouble() * 12f, 9f + (float)random.NextDouble() * 12f,
                    5f + (float)random.NextDouble() * 4f));
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float best = 0f, light = 0f;
                foreach ((float bx, float by, float r) in blobs)
                {
                    float d = Mathf.Sqrt((x + 0.5f - bx) * (x + 0.5f - bx) + (y + 0.5f - by) * (y + 0.5f - by)) / r;
                    if (1f - d <= best)
                        continue;
                    best = 1f - d;
                    light = Mathf.Clamp01((y - by) / r * 0.5f + 0.5f + (bx - x) / r * 0.2f);
                }

                float tone = light > 0.66f ? 1f : light > 0.33f ? 0.82f : 0.66f;
                float alpha = best > 0.25f ? 1f : best > 0.1f ? 0.7f : 0.4f;
                pixels[y * n + x] = best <= 0f ? new Color(1f, 1f, 1f, 0f) : new Color(tone, tone, tone * 1.03f, alpha);
            }

            Texture2D texture = GridTextureKit.Save("Bosque_Fumaca", n, pixels);
            string path = $"{GridTextureKit.MaterialsFolder}/Bosque_Fumaca.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "Bosque_Fumaca" };
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(material);
            s_SmokeMaterial = material;
            return material;
        }

        // Ruínas de Kairós na clareira do vale: colunata partida a oeste do caminho, um muro, pedras e um portal de
        // duas colunas na saída norte
        static void BuildValleyRuins()
        {
            Vector2 glade = k_RuinsGlade;
            for (int i = 0; i < 5; i++)
            {
                Vector3 p = OnSurface(CellToWorld(glade + new Vector2(-6f + R(-0.5f, 0.5f), -9f + i * 4.5f)));
                if (!FreeSpot(p, 4.5f))
                    continue;
                Piece("Coluna_Partida", p, () => BrokenColumn(p, R(1.6f, 4.2f)));
                BlockTrees(p, 2.5f);
            }

            Vector3 wall = OnSurface(CellToWorld(glade + new Vector2(7f, 3f)));
            if (FreeSpot(wall, 6f))
            {
                Piece("Muro", wall, () => RuinWall(wall + Vector3.down * 0.3f, 75f, 9f, 2.4f));
                BlockTrees(wall, 6f);
            }

            foreach (Vector2 offset in new[] { new Vector2(7f, -7f), new Vector2(-8f, 8f), new Vector2(5f, 10f) })
            {
                Vector3 p = OnSurface(CellToWorld(glade + offset));
                if (FreeSpot(p, 4f))
                    Piece("Pedras", p, () => RockCluster(p, 2.5f, 4));
            }

            PathSpec entry = s_Paths.Find(spec => spec.Name == "Queda_1");
            Vector2 gate = glade + new Vector2(0f, 11f);
            int nearest = 0;
            for (int i = 1; i < entry.Samples.Count; i++)
            {
                if ((entry.Samples[i] - gate).sqrMagnitude < (entry.Samples[nearest] - gate).sqrMagnitude)
                    nearest = i;
            }

            Vector2 along = (entry.Samples[Mathf.Min(nearest + 1, entry.Samples.Count - 1)] -
                             entry.Samples[Mathf.Max(nearest - 1, 0)]).normalized;
            var side = new Vector2(-along.y, along.x);
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 p = OnSurface(CellToWorld(entry.Samples[nearest] + side * (s * 2.6f)));
                Piece("Coluna_Portal", p, () => ArquipelagoRuinKit.Column(s_Ruins, p + Vector3.down * 0.2f,
                    s < 0 ? 5.5f : R(3.2f, 4f), 0.85f, s_Random, s > 0));
                BlockTrees(p, 2f);
            }
        }

        // Beira dos caminhos detalhados: a cada ~20 m, alternando os lados, pedras, uma pilha de rocha ou uma coluna
        // partida, a 5,5 m do meio
        static void DecoratePaths()
        {
            foreach (PathSpec path in s_Paths)
            {
                if (!path.Decorate)
                    continue;
                int count = 0;
                for (int i = 30; i + 1 < path.Samples.Count - 20; i += 40)
                {
                    Vector2 dir = (path.Samples[i + 1] - path.Samples[i]).normalized;
                    var normal = new Vector2(-dir.y, dir.x) * (count % 2 == 0 ? 1f : -1f);
                    Vector2 cell = path.Samples[i] + normal * (R(5f, 6.5f) / k_Cell);
                    Vector3 p = OnSurface(CellToWorld(cell));
                    count++;
                    if (!FreeSpot(p, 4.5f))
                        continue;
                    var toPath = new Vector3(-normal.x, 0f, -normal.y);
                    switch (s_Random.Next(3))
                    {
                        case 0:
                            Piece("Pedras", p, () => RockCluster(p, 2f, 3 + s_Random.Next(2)));
                            break;
                        case 1:
                            Piece("Pilha_Rocha", p, () => RockPile(p, R(2f, 2.8f), R(2.2f, 3.6f), toPath));
                            break;
                        default:
                            Piece("Coluna_Partida", p, () => BrokenColumn(p, R(1.4f, 3.8f)));
                            break;
                    }

                    BlockTrees(p, 3f);
                }
            }
        }

        // ---------- materiais da cápsula ----------

        // Texturas em pixel art (64 px = 4 m, como a UV do modelo), trocadas pelo nome do material do Blender
        static Dictionary<string, Material> CapsuleMaterials() => new Dictionary<string, Material>
        {
            ["MAT_Casco"] = GridTextureKit.Surface("Bosque_Capsula_Casco",
                PaintPlates(891, new Color(0.56f, 0.58f, 0.63f), 16, 0.045f, false), Color.black),
            ["MAT_Casco_Queimado"] = GridTextureKit.Surface("Bosque_Capsula_Queimado",
                PaintPlates(892, new Color(0.15f, 0.13f, 0.14f), 16, 0.3f, true), Color.black),
            ["MAT_Escudo"] = GridTextureKit.Surface("Bosque_Capsula_Escudo",
                PaintPlates(893, new Color(0.11f, 0.085f, 0.08f), 8, 0.22f, true), Color.black),
            ["MAT_Estrutura"] = GridTextureKit.Surface("Bosque_Capsula_Estrutura",
                PaintPlates(894, new Color(0.2f, 0.2f, 0.26f), 4, 0.1f, false), Color.black),
            ["MAT_Interior"] = GridTextureKit.Surface("Bosque_Capsula_Interior",
                PaintPlates(895, new Color(0.34f, 0.35f, 0.41f), 8, 0.08f, false), Color.black),
            ["MAT_Laranja"] = GridTextureKit.Surface("Bosque_Capsula_Laranja",
                PaintPlates(896, new Color(0.84f, 0.38f, 0.09f), 32, 0.12f, false), Color.black),
            ["MAT_Vidro"] = GridTextureKit.Surface("Bosque_Capsula_Vidro", PaintGlass(), Color.black),
            ["MAT_Marca"] = GridTextureKit.Sprite("Bosque_Capsula_Marca", PaintMarking(), Color.black),
            ["MAT_Luz_Ambar"] = GridTextureKit.Surface("Bosque_Capsula_Luz", PaintLamp(), new Color(1f, 0.6f, 0.18f) * 2.2f),
        };

        // Chapas com juntas escuras, beira clara em cima, rebites nos cantos e manchas (fuligem nas queimadas)
        static Paint PaintPlates(int seed, Color plate, int size, float wear, bool soot)
        {
            Paint p = GridTextureKit.Tile(64, 64, seed, plate);
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                int lx = x % size, ly = y % size;
                Color c = plate * (0.94f + 0.12f * BosqueGroundArt.Fbm(x, y, 8, seed));
                if (lx == 0 || ly == 0)
                    c = plate * 0.55f;
                else if (ly == size - 1)
                    c = plate * 1.18f;
                else if (size >= 8 && (lx == 2 || lx == size - 2) && (ly == 2 || ly == size - 3))
                    c = plate * 1.3f;
                float stain = BosqueGroundArt.Fbm(x, y, 5, seed + 3);
                if (stain > 1f - wear * 1.6f)
                    c *= soot ? 0.6f : 0.82f;
                else if (soot && BosqueGroundArt.Hash(x, y, seed + 5) > 0.965f)
                    c = new Color(0.42f, 0.18f, 0.07f);
                else if (BosqueGroundArt.Hash(x, y, seed + 7) < wear * 0.5f)
                    c *= 0.86f;
                c.a = 1f;
                p.Set(x, y, c);
            }

            return p;
        }

        // Vidro escuro trincado
        static Paint PaintGlass()
        {
            var glass = new Color(0.05f, 0.08f, 0.12f);
            Paint p = GridTextureKit.Tile(32, 32, 897, glass);
            for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                bool crack = (x + y * 2) % 13 == 0 && BosqueGroundArt.Hash(x / 3, y / 3, 897) > 0.4f ||
                             (x * 2 - y + 64) % 17 == 0 && BosqueGroundArt.Hash(x / 4, y / 2, 898) > 0.5f;
                p.Set(x, y, crack ? new Color(0.45f, 0.55f, 0.62f) : glass * (0.9f + 0.3f * BosqueGroundArt.Fbm(x, y, 4, 899)));
            }

            return p;
        }

        // Marca "EV-09" (recortada): letras escuras de 5 x 7 em dobro, com uma faixa laranja embaixo
        static Paint PaintMarking()
        {
            Paint p = GridTextureKit.Transparent(64, 16, 900);
            string[][] glyphs =
            {
                new[] { "11111", "10000", "10000", "11110", "10000", "10000", "11111" },
                new[] { "10001", "10001", "10001", "10001", "01010", "01010", "00100" },
                new[] { "00000", "00000", "00000", "11111", "00000", "00000", "00000" },
                new[] { "01110", "10001", "10011", "10101", "11001", "10001", "01110" },
                new[] { "01110", "10001", "10001", "01111", "00001", "00010", "01100" },
            };
            var ink = new Color(0.1f, 0.1f, 0.15f);
            for (int g = 0; g < glyphs.Length; g++)
            for (int row = 0; row < 7; row++)
            for (int col = 0; col < 5; col++)
            {
                if (glyphs[g][row][col] != '1')
                    continue;
                // A linha 0 da textura é a de baixo
                int x = 3 + g * 12 + col * 2, y = 15 - row * 2 - 1;
                Color c = BosqueGroundArt.Hash(x, y, 901) < 0.12f ? ink * 2.2f : ink;
                p.Set(x, y, c);
                p.Set(x + 1, y, c);
                p.Set(x, y - 1, c);
                p.Set(x + 1, y - 1, c);
            }

            for (int x = 3; x < 61; x++)
            {
                if (BosqueGroundArt.Hash(x, 0, 902) > 0.1f)
                    p.Set(x, 0, new Color(0.84f, 0.38f, 0.09f));
            }

            return p;
        }

        static Paint PaintLamp()
        {
            var amber = new Color(1f, 0.68f, 0.25f);
            Paint p = GridTextureKit.Tile(8, 8, 903, amber);
            for (int y = 0; y < 8; y++)
            for (int x = 0; x < 8; x++)
                p.Set(x, y, amber * (0.9f + 0.1f * BosqueGroundArt.Hash(x, y, 903)), true);
            return p;
        }
    }
}
