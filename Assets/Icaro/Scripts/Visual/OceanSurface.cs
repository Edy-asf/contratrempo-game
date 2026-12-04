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

        static readonly int s_Calm = Shader.PropertyToID("_OceanCalm");
        static readonly int s_CalmAxis = Shader.PropertyToID("_OceanCalmAxis");
        static readonly int s_CalmCount = Shader.PropertyToID("_OceanCalmCount");
        static readonly Vector4[] s_CalmData = new Vector4[OceanCalmZone.Max];
        static readonly Vector4[] s_CalmAxisData = new Vector4[OceanCalmZone.Max];

        void OnEnable()
        {
            GetComponent<MeshFilter>().sharedMesh = BuildMesh();
            var renderer = GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            WaterSky.ResetDepth();
            WaterSky.Copy(SkyTint);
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
            WaterSky.Copy(SkyTint);
            CopyCalmZones();
            if (Application.isPlaying)
                WaterSky.EnsureDepth();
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
