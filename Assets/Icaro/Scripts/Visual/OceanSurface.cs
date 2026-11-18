using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Icaro
{
    // Mar com ondas de verdade (shader Icaro/Ocean; pedido do usuário em 2026-11-17). Monta em jogo uma malha de anéis
    // em volta do centro, densa perto (0,4 m) e cada vez mais aberta até o fim da vista (Radius); o shader põe o centro
    // embaixo da câmera que desenha e a altura no objeto, então o mar cobre o mapa todo, também na Scene. A cada quadro
    // copia as cores do céu da cena (o material do céu, Icaro/NightSky) para o reflexo e liga a textura de
    // profundidade na câmera principal (espuma na beira e transparência no raso). A malha não é salva na cena.
    [ExecuteAlways]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class OceanSurface : MonoBehaviour
    {
        [Tooltip("Raio da malha (m): até o corte da câmera")]
        public float Radius = 3000f;

        [Tooltip("Divisões em volta de cada anel")]
        public int Segments = 256;

        [Tooltip("Distância entre os anéis perto do centro (m)")]
        public float NearSpacing = 0.4f;

        [Tooltip("Claridade do reflexo do céu sobre a cor do material do céu")]
        public float SkyTint = 1f;

        static readonly int s_Horizon = Shader.PropertyToID("_OceanSkyHorizon");
        static readonly int s_Mid = Shader.PropertyToID("_OceanSkyMid");
        static readonly int s_Top = Shader.PropertyToID("_OceanSkyTop");
        static readonly int s_Aurora = Shader.PropertyToID("_OceanAurora");
        static readonly int s_UseDepth = Shader.PropertyToID("_OceanUseDepth");
        static readonly int s_Calm = Shader.PropertyToID("_OceanCalm");
        static readonly int s_CalmAxis = Shader.PropertyToID("_OceanCalmAxis");
        static readonly int s_CalmCount = Shader.PropertyToID("_OceanCalmCount");
        static readonly Vector4[] s_CalmData = new Vector4[OceanCalmZone.Max];
        static readonly Vector4[] s_CalmAxisData = new Vector4[OceanCalmZone.Max];

        Camera m_DepthCamera;

        void OnEnable()
        {
            GetComponent<MeshFilter>().sharedMesh = BuildMesh();
            var renderer = GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            Shader.SetGlobalFloat(s_UseDepth, 0f);
            m_DepthCamera = null;
            CopySky();
        }

        void OnDisable()
        {
            var filter = GetComponent<MeshFilter>();
            if (!filter || !filter.sharedMesh)
                return;
            if (Application.isPlaying)
                Destroy(filter.sharedMesh);
            else
                DestroyImmediate(filter.sharedMesh);
            filter.sharedMesh = null;
        }

        void Update()
        {
            CopySky();
            CopyCalmZones();
            if (Application.isPlaying)
                EnsureDepth();
        }

        void CopySky()
        {
            Material sky = RenderSettings.skybox;
            Color horizon = new Color(0.12f, 0.28f, 0.62f), mid = new Color(0.24f, 0.07f, 0.38f), top = new Color(0.01f, 0.01f, 0.035f);
            Color aurora = Color.black;
            float bright = 1f;
            if (sky)
            {
                if (sky.HasProperty("_HorizonTint"))
                    horizon = sky.GetColor("_HorizonTint");
                if (sky.HasProperty("_HorizonColor"))
                    horizon = Color.Lerp(horizon, sky.GetColor("_HorizonColor"), 0.35f);
                if (sky.HasProperty("_MidColor"))
                    mid = sky.GetColor("_MidColor");
                if (sky.HasProperty("_TopColor"))
                    top = sky.GetColor("_TopColor");
                if (sky.HasProperty("_SkyBrightness"))
                    bright = sky.GetFloat("_SkyBrightness");
                if (sky.HasProperty("_AuroraStrength") && sky.HasProperty("_AuroraColorA"))
                    aurora = sky.GetColor("_AuroraColorA") * (sky.GetFloat("_AuroraStrength") * 0.35f);
            }

            bright *= SkyTint;
            Shader.SetGlobalVector(s_Horizon, horizon * bright);
            Shader.SetGlobalVector(s_Mid, mid * bright);
            Shader.SetGlobalVector(s_Top, top * bright);
            Shader.SetGlobalVector(s_Aurora, aurora);
        }

        // Água parada (OceanCalmZone): centro e meio lado no plano, o eixo x girado e a faixa de transição
        static void CopyCalmZones()
        {
            int count = 0;
            foreach (OceanCalmZone zone in OceanCalmZone.Zones)
            {
                if (!zone || count >= OceanCalmZone.Max)
                    continue;
                Transform t = zone.transform;
                Vector3 scale = t.lossyScale;
                float yaw = t.eulerAngles.y * Mathf.Deg2Rad;
                s_CalmData[count] = new Vector4(t.position.x, t.position.z, Mathf.Abs(scale.x) * 0.5f,
                    Mathf.Abs(scale.z) * 0.5f);
                s_CalmAxisData[count] = new Vector4(Mathf.Cos(yaw), Mathf.Sin(yaw), Mathf.Max(0.1f, zone.Feather), 0f);
                count++;
            }

            for (int i = count; i < OceanCalmZone.Max; i++)
            {
                s_CalmData[i] = Vector4.zero;
                s_CalmAxisData[i] = new Vector4(1f, 0f, 1f, 0f);
            }

            Shader.SetGlobalVectorArray(s_Calm, s_CalmData);
            Shader.SetGlobalVectorArray(s_CalmAxis, s_CalmAxisData);
            Shader.SetGlobalFloat(s_CalmCount, count);
        }

        // Espuma na beira e o raso transparente precisam da profundidade da cena
        void EnsureDepth()
        {
            Camera camera = Camera.main;
            if (!camera || camera == m_DepthCamera)
                return;
            m_DepthCamera = camera;
            camera.depthTextureMode |= DepthTextureMode.Depth;
            if (camera.TryGetComponent(out UniversalAdditionalCameraData data))
                data.requiresDepthOption = CameraOverrideOption.On;
            Shader.SetGlobalFloat(s_UseDepth, 1f);
        }

        // Anéis: um disco no meio e a distância entre anéis igual à distância entre vértices do anel (quadrados quase
        // iguais em toda a malha)
        Mesh BuildMesh()
        {
            int segments = Mathf.Clamp(Segments, 32, 1024);
            var radii = new System.Collections.Generic.List<float> { 0f };
            float r = NearSpacing;
            while (r < Radius)
            {
                radii.Add(r);
                r += Mathf.Max(NearSpacing, r * 2f * Mathf.PI / segments);
            }

            radii.Add(Radius);
            var vertices = new Vector3[1 + (radii.Count - 1) * segments];
            vertices[0] = Vector3.zero;
            for (int ring = 1; ring < radii.Count; ring++)
            for (int s = 0; s < segments; s++)
            {
                float a = (s + (ring % 2) * 0.5f) / segments * Mathf.PI * 2f;
                vertices[1 + (ring - 1) * segments + s] = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radii[ring];
            }

            var triangles = new int[segments * 3 + (radii.Count - 2) * segments * 6];
            int t = 0;
            for (int s = 0; s < segments; s++)
            {
                triangles[t++] = 0;
                triangles[t++] = 1 + (s + 1) % segments;
                triangles[t++] = 1 + s;
            }

            for (int ring = 1; ring < radii.Count - 1; ring++)
            {
                int inner = 1 + (ring - 1) * segments, outer = inner + segments;
                for (int s = 0; s < segments; s++)
                {
                    int s1 = (s + 1) % segments;
                    triangles[t++] = inner + s;
                    triangles[t++] = outer + s1;
                    triangles[t++] = outer + s;
                    triangles[t++] = inner + s;
                    triangles[t++] = inner + s1;
                    triangles[t++] = outer + s1;
                }
            }

            var mesh = new Mesh { name = "Mar_Oceano", hideFlags = HideFlags.DontSave, indexFormat = IndexFormat.UInt32 };
            mesh.vertices = vertices;
            var normals = new Vector3[vertices.Length];
            for (int i = 0; i < normals.Length; i++)
                normals[i] = Vector3.up;
            mesh.normals = normals;
            mesh.triangles = triangles;
            // O shader põe a malha embaixo da câmera: limites enormes para nunca sair da vista
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
            return mesh;
        }
    }
}
