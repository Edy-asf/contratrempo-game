using System.Collections.Generic;
using UnityEngine;

namespace Icaro
{
    // O interior da cápsula de evacuação visto pelo ÍCARO-9: só a parede da janela (o resto fica fora do quadro),
    // montada em código. No espaço da cápsula a câmera fica na origem olhando para +Z; a parede fica em z = WallZ com a
    // escotilha redonda no meio. Peças: parede de chapas com o furo, luva de borracha e moldura torneada com
    // parafusos, o vidro (PodGlass), nervuras dos lados, alça, lâmpada de emergência com grade, placa de perigo, monitor
    // com a telinha que muda (PodTextures.PaintScreen), botões, alavanca de ejeção e cabos. Quatro luzes de ponto: a da
    // sirene, a que entra pela janela, o brilho do monitor e um preenchimento fraco.
    public sealed class PodInterior
    {
        public const float WallZ = 0.95f;
        public const float HoleRadius = 0.32f;

        public Material Glass;
        public Material Lamp;
        public Material Screen;
        public Material ButtonsCalm;
        public Material ButtonsAlarm;
        public Texture2D ScreenTexture;
        public Color32[] ScreenPixels;
        public Light SirenLight;
        public Light WindowLight;
        public Light MonitorLight;
        public Light FillLight;
        public Transform Root;

        static readonly Color k_LampRed = new Color(1f, 0.08f, 0.04f);

        public static PodInterior Build(Transform parent, int layer, List<Object> owned)
        {
            var interior = new PodInterior();
            var root = new GameObject("Capsula_Interior");
            root.transform.SetParent(parent, false);
            interior.Root = root.transform;

            Texture2D panelTexture = Own(PodTextures.Panel(), owned);
            Texture2D brushedTexture = Own(PodTextures.Brushed(), owned);
            Texture2D hazardTexture = Own(PodTextures.Hazard(), owned);
            interior.ScreenTexture = Own(PodTextures.Screen(), owned);
            interior.ScreenPixels = new Color32[PodTextures.ScreenWidth * PodTextures.ScreenHeight];

            Material panel = Own(Lit("Capsula_Chapa", Color.white, 0.55f, 0.38f, panelTexture, new Vector2(0.5f, 0.5f)), owned);
            Material frame = Own(Lit("Capsula_Nervura", new Color(0.5f, 0.52f, 0.58f), 0.6f, 0.4f, panelTexture, new Vector2(0.5f, 0.5f)), owned);
            Material steel = Own(Lit("Capsula_Aco", Color.white, 0.85f, 0.55f, brushedTexture, new Vector2(4f, 4f)), owned);
            Material rubber = Own(Lit("Capsula_Borracha", new Color(0.035f, 0.036f, 0.04f), 0f, 0.25f, null, Vector2.one), owned);
            Material plastic = Own(Lit("Capsula_Plastico", new Color(0.07f, 0.075f, 0.085f), 0.1f, 0.45f, null, Vector2.one), owned);
            Material hazard = Own(Lit("Capsula_Perigo", Color.white, 0.2f, 0.3f, hazardTexture, Vector2.one), owned);
            interior.Lamp = Own(Lit("Capsula_Lampada", new Color(0.35f, 0.03f, 0.02f), 0f, 0.7f, null, Vector2.one), owned);
            Emit(interior.Lamp, k_LampRed * 0.15f, null);
            interior.Screen = Own(Lit("Capsula_Tela", Color.black, 0f, 0.8f, null, Vector2.one), owned);
            Emit(interior.Screen, Color.white * 1.6f, interior.ScreenTexture);
            interior.ButtonsCalm = Own(Lit("Capsula_Botoes", new Color(0.1f, 0.08f, 0.03f), 0f, 0.5f, null, Vector2.one), owned);
            Emit(interior.ButtonsCalm, new Color(1f, 0.6f, 0.15f) * 1.2f, null);
            interior.ButtonsAlarm = Own(Lit("Capsula_BotoesAlerta", new Color(0.1f, 0.02f, 0.02f), 0f, 0.5f, null, Vector2.one), owned);
            Emit(interior.ButtonsAlarm, k_LampRed * 0.1f, null);
            Shader glassShader = Resources.Load<Shader>("Cutscene/PodGlass");
            interior.Glass = Own(new Material(glassShader ? glassShader : Shader.Find("Sprites/Default"))
            {
                name = "Capsula_Vidro", hideFlags = HideFlags.HideAndDontSave,
            }, owned);

            const float z = WallZ, r = HoleRadius;

            // parede com o furo, e as paredes de fora do quadro (para o tremor nunca mostrar o vazio)
            var kit = new PodMeshKit();
            kit.HoleWall(new Vector2(-1.5f, -1.1f), new Vector2(1.5f, 1.1f), Vector2.zero, r + 0.004f, z, 72);
            kit.Quad(new Vector3(-1.5f, -1.1f, -0.8f), new Vector3(-1.5f, -1.1f, z), new Vector3(-1.5f, 1.1f, z),
                new Vector3(-1.5f, 1.1f, -0.8f), Vector3.right, new Vector2(z + 0.8f, 2.2f));
            kit.Quad(new Vector3(1.5f, -1.1f, z), new Vector3(1.5f, -1.1f, -0.8f), new Vector3(1.5f, 1.1f, -0.8f),
                new Vector3(1.5f, 1.1f, z), Vector3.left, new Vector2(z + 0.8f, 2.2f));
            kit.Quad(new Vector3(-1.5f, 1.1f, z), new Vector3(1.5f, 1.1f, z), new Vector3(1.5f, 1.1f, -0.8f),
                new Vector3(-1.5f, 1.1f, -0.8f), Vector3.down, new Vector2(3f, z + 0.8f));
            kit.Quad(new Vector3(-1.5f, -1.1f, -0.8f), new Vector3(1.5f, -1.1f, -0.8f), new Vector3(1.5f, -1.1f, z),
                new Vector3(-1.5f, -1.1f, z), Vector3.up, new Vector2(3f, z + 0.8f));
            Piece(root.transform, "Parede", kit, panel, layer, owned);

            // nervuras dos lados e a travessa de baixo
            kit = new PodMeshKit();
            kit.Box(new Vector3(-0.81f, 0f, z - 0.035f), new Vector3(0.08f, 2.2f, 0.07f));
            kit.Box(new Vector3(0.81f, 0f, z - 0.035f), new Vector3(0.08f, 2.2f, 0.07f));
            kit.Box(new Vector3(0f, -0.475f, z - 0.03f), new Vector3(1.54f, 0.05f, 0.06f));
            kit.Box(new Vector3(0f, 0.475f, z - 0.03f), new Vector3(1.54f, 0.05f, 0.06f));
            Piece(root.transform, "Nervuras", kit, frame, layer, owned);

            // luva de borracha por dentro do furo (a espessura do casco)
            kit = new PodMeshKit();
            kit.Lathe(Vector3.zero, new[] { new Vector2(r, z - 0.05f), new Vector2(r, z + 0.16f) }, new Vector2(r + 1f, z), 64);
            Piece(root.transform, "Luva", kit, rubber, layer, owned);

            // moldura torneada com doze parafusos, alça e os suportes da lâmpada
            kit = new PodMeshKit();
            kit.Lathe(Vector3.zero, new[]
            {
                new Vector2(r, z - 0.05f), new Vector2(r + 0.018f, z - 0.078f), new Vector2(r + 0.088f, z - 0.078f),
                new Vector2(r + 0.112f, z - 0.048f), new Vector2(r + 0.112f, z),
            }, new Vector2(r + 0.06f, z), 64);
            for (int i = 0; i < 12; i++)
            {
                float angle = (i + 0.5f) / 12f * Mathf.PI * 2f;
                var p = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * (r + 0.053f);
                kit.Cylinder(p + Vector3.forward * (z - 0.078f), p + Vector3.forward * (z - 0.092f), 0.013f, 6);
            }

            // alça à esquerda
            const float barX = -0.66f, barZ = z - 0.075f;
            kit.Cylinder(new Vector3(barX, -0.34f, barZ), new Vector3(barX, 0.0f, barZ), 0.014f, 10);
            kit.Cylinder(new Vector3(barX, -0.31f, z), new Vector3(barX, -0.31f, barZ), 0.011f, 8);
            kit.Cylinder(new Vector3(barX, -0.03f, z), new Vector3(barX, -0.03f, barZ), 0.011f, 8);
            kit.Box(new Vector3(barX, -0.31f, z - 0.004f), new Vector3(0.05f, 0.05f, 0.008f));
            kit.Box(new Vector3(barX, -0.03f, z - 0.004f), new Vector3(0.05f, 0.05f, 0.008f));
            // base e grade da lâmpada de emergência
            var lamp = new Vector3(-0.61f, 0.33f, z);
            kit.Box(lamp + new Vector3(0f, 0f, -0.01f), new Vector3(0.13f, 0.1f, 0.02f));
            kit.Cylinder(lamp + new Vector3(-0.045f, 0f, -0.02f), lamp + new Vector3(-0.045f, 0f, -0.085f), 0.004f, 6);
            kit.Cylinder(lamp + new Vector3(0.045f, 0f, -0.02f), lamp + new Vector3(0.045f, 0f, -0.085f), 0.004f, 6);
            kit.Cylinder(lamp + new Vector3(-0.045f, 0f, -0.085f), lamp + new Vector3(0.045f, 0f, -0.085f), 0.004f, 6);
            kit.Cylinder(lamp + new Vector3(0f, -0.035f, -0.02f), lamp + new Vector3(0f, -0.035f, -0.085f), 0.004f, 6);
            kit.Cylinder(lamp + new Vector3(0f, 0.035f, -0.02f), lamp + new Vector3(0f, 0.035f, -0.085f), 0.004f, 6);
            kit.Cylinder(lamp + new Vector3(0f, -0.035f, -0.085f), lamp + new Vector3(0f, 0.035f, -0.085f), 0.004f, 6);
            // haste da alavanca
            kit.Cylinder(new Vector3(0.61f, -0.3f, z - 0.02f), new Vector3(0.61f, -0.2f, z - 0.1f), 0.01f, 8);
            Piece(root.transform, "Metal", kit, steel, layer, owned);

            // a lâmpada
            kit = new PodMeshKit();
            kit.Cylinder(lamp + new Vector3(0f, 0f, -0.02f), lamp + new Vector3(0f, 0f, -0.07f), 0.032f, 14);
            Piece(root.transform, "Lampada", kit, interior.Lamp, layer, owned);

            // placa de perigo debaixo da lâmpada, faixa na travessa e o punho da alavanca
            kit = new PodMeshKit();
            HazardPlate(kit, new Vector3(-0.61f, 0.215f, z - 0.004f), 0.24f, 0.045f);
            HazardPlate(kit, new Vector3(0.61f, -0.385f, z - 0.004f), 0.2f, 0.035f);
            kit.Cylinder(new Vector3(0.565f, -0.2f, z - 0.1f), new Vector3(0.655f, -0.2f, z - 0.1f), 0.017f, 10);
            Piece(root.transform, "Perigo", kit, hazard, layer, owned);

            // monitor, caixa dos botões e a base da alavanca
            kit = new PodMeshKit();
            var monitor = new Vector3(0.61f, 0.13f, z);
            kit.Box(monitor + new Vector3(0f, 0f, -0.03f), new Vector3(0.28f, 0.2f, 0.06f));
            kit.Box(monitor + new Vector3(0f, -0.145f, -0.02f), new Vector3(0.28f, 0.06f, 0.04f));
            kit.Box(new Vector3(0.61f, -0.27f, z - 0.01f), new Vector3(0.12f, 0.16f, 0.02f));
            Piece(root.transform, "Plastico", kit, plastic, layer, owned);

            // a tela (um pouco à frente da caixa)
            kit = new PodMeshKit();
            float sz = monitor.z - 0.062f;
            kit.Quad(monitor + new Vector3(-0.118f, -0.076f, 0f) + Vector3.forward * (sz - monitor.z),
                monitor + new Vector3(0.118f, -0.076f, 0f) + Vector3.forward * (sz - monitor.z),
                monitor + new Vector3(0.118f, 0.076f, 0f) + Vector3.forward * (sz - monitor.z),
                monitor + new Vector3(-0.118f, 0.076f, 0f) + Vector3.forward * (sz - monitor.z), Vector3.back);
            Piece(root.transform, "Tela", kit, interior.Screen, layer, owned);

            // botões: três âmbar sempre acesos e dois vermelhos que piscam no alerta
            kit = new PodMeshKit();
            for (int i = 0; i < 3; i++)
                kit.Box(monitor + new Vector3(-0.1f + i * 0.045f, -0.145f, -0.046f), new Vector3(0.024f, 0.024f, 0.012f));
            Piece(root.transform, "Botoes", kit, interior.ButtonsCalm, layer, owned);
            kit = new PodMeshKit();
            for (int i = 0; i < 2; i++)
                kit.Box(monitor + new Vector3(0.055f + i * 0.045f, -0.145f, -0.046f), new Vector3(0.024f, 0.024f, 0.012f));
            Piece(root.transform, "BotoesAlerta", kit, interior.ButtonsAlarm, layer, owned);

            // cabos: do alto até o monitor, e um solto do outro lado
            kit = new PodMeshKit();
            kit.Tube(Sag(new Vector3(0.2f, 0.47f, z - 0.02f), new Vector3(0.6f, 0.23f, z - 0.03f), 0.07f, 8), 0.008f, 6);
            kit.Tube(Sag(new Vector3(0.34f, 0.47f, z - 0.02f), new Vector3(0.7f, 0.23f, z - 0.03f), 0.04f, 8), 0.006f, 6);
            kit.Tube(Sag(new Vector3(-0.77f, 0.2f, z - 0.02f), new Vector3(-0.72f, -0.47f, z - 0.02f), -0.03f, 8), 0.007f, 6);
            Piece(root.transform, "Cabos", kit, rubber, layer, owned);

            // vidro
            kit = new PodMeshKit();
            kit.Disc(new Vector3(0f, 0f, z + 0.1f), Vector3.back, Vector3.up, r + 0.004f, 48);
            Piece(root.transform, "Vidro", kit, interior.Glass, layer, owned);

            int mask = 1 << layer;
            interior.SirenLight = PointLight(root.transform, "Luz_Sirene", lamp + new Vector3(0.12f, -0.06f, -0.3f), k_LampRed, 2.6f, mask, layer);
            interior.WindowLight = PointLight(root.transform, "Luz_Janela", new Vector3(0f, 0f, z - 0.3f), Color.white, 2.4f, mask, layer);
            interior.MonitorLight = PointLight(root.transform, "Luz_Monitor", monitor + new Vector3(0f, -0.02f, -0.16f), new Color(0.4f, 0.9f, 1f), 0.55f, mask, layer);
            interior.FillLight = PointLight(root.transform, "Luz_Fundo", new Vector3(0.25f, 0.3f, -0.5f), new Color(0.3f, 0.36f, 0.55f), 4f, mask, layer);
            return interior;
        }

        // Luz da sirene (0 a 1) na lâmpada, nos botões de alerta e no reflexo do vidro
        public void SetSiren(float level, float strength)
        {
            SirenLight.intensity = 0.5f * strength * level;
            SirenLight.enabled = level > 0.002f;
            Lamp.SetColor("_EmissionColor", k_LampRed * (0.15f + 7f * level));
            ButtonsAlarm.SetColor("_EmissionColor", k_LampRed * (0.1f + 2.5f * level));
        }

        static void HazardPlate(PodMeshKit kit, Vector3 center, float width, float height)
        {
            Vector3 x = Vector3.right * (width * 0.5f), y = Vector3.up * (height * 0.5f);
            kit.Quad(center - x - y, center + x - y, center + x + y, center - x + y, Vector3.back,
                new Vector2(width / 0.5f, 1f));
        }

        // Cabo pendurado entre dois pontos (a barriga cai 'sag' metros no meio; negativo = para o lado)
        static List<Vector3> Sag(Vector3 a, Vector3 b, float sag, int steps)
        {
            var points = new List<Vector3>();
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                Vector3 p = Vector3.Lerp(a, b, t);
                float belly = Mathf.Sin(t * Mathf.PI) * sag;
                p += sag >= 0f ? Vector3.down * belly : Vector3.right * belly;
                p.z -= Mathf.Sin(t * Mathf.PI) * 0.015f;
                points.Add(p);
            }

            return points;
        }

        static T Own<T>(T value, List<Object> owned) where T : Object
        {
            owned.Add(value);
            return value;
        }

        public static Material Lit(string name, Color color, float metallic, float smoothness, Texture2D texture, Vector2 tiling)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            var material = new Material(shader ? shader : Shader.Find("Sprites/Default"))
            {
                name = name, hideFlags = HideFlags.HideAndDontSave,
            };
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            if (texture)
            {
                material.SetTexture("_BaseMap", texture);
                material.SetTextureScale("_BaseMap", tiling);
            }

            return material;
        }

        static void Emit(Material material, Color color, Texture2D map)
        {
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            material.SetColor("_EmissionColor", color);
            if (map)
                material.SetTexture("_EmissionMap", map);
        }

        public static GameObject Piece(Transform parent, string name, PodMeshKit kit, Material material, int layer, List<Object> owned)
        {
            Mesh mesh = kit.ToMesh(name);
            owned.Add(mesh);
            return Piece(parent, name, mesh, material, layer);
        }

        public static GameObject Piece(Transform parent, string name, Mesh mesh, Material material, int layer)
        {
            var go = new GameObject(name) { layer = layer };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return go;
        }

        static Light PointLight(Transform parent, string name, Vector3 position, Color color, float range, int mask, int layer)
        {
            var go = new GameObject(name) { layer = layer };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.range = range;
            light.intensity = 0f;
            light.shadows = LightShadows.None;
            light.cullingMask = mask;
            return light;
        }
    }
}
