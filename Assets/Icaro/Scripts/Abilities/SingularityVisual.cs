using UnityEngine;

namespace Icaro
{
    // Visual da Singularidade (pedido do usuário em 2026-11-27: efeitos 3D bem feitos): núcleo escuro com a borda
    // ciano acesa (buraco negro), halo de faixas rolando, dois anéis de acreção inclinados girando e, no puxão, o
    // redemoinho de faíscas e poeira caindo em espiral para o centro (FxEffect em laço). No fim o núcleo colapsa e o
    // EnergyGrenade solta a explosão. Luz ciano presa.
    public class SingularityVisual : MonoBehaviour
    {
        static readonly Color k_Cyan = new Color(0.3f, 1f, 1f);

        Transform m_Core, m_Halo, m_RingA, m_RingB;
        FxEffect m_Vortex;
        int m_Light = -1;
        float m_Size = 0.35f;
        float m_Spin;
        float m_Pull;

        public static SingularityVisual Create(Transform parent)
        {
            var go = new GameObject("Visual");
            go.transform.SetParent(parent, false);
            var visual = go.AddComponent<SingularityVisual>();
            visual.Build();
            return visual;
        }

        void Build()
        {
            Material core = FxMaterials.Fresnel("Singularidade_Nucleo", new Color(0.35f, 1.8f, 2.2f, 1f),
                new Color(0.01f, 0.02f, 0.04f, 0.97f), 2.2f, 4, null, 0f, default, additive: false);
            Material halo = FxMaterials.Fresnel("Singularidade_Halo", new Color(0.2f, 1.2f, 1.6f, 1f),
                new Color(0f, 0f, 0f, 0f), 1.4f, 3, FxTextures.Bands, 0.7f, new Vector2(0f, -1.6f));
            Material ring = FxMaterials.AdditiveMesh(FxTextures.Ring, 4);
            m_Core = Part("Nucleo", FxMeshes.Sphere, core);
            m_Halo = Part("Halo", FxMeshes.Sphere, halo);
            m_RingA = Part("Anel_A", FxMeshes.Quad, ring);
            m_RingB = Part("Anel_B", FxMeshes.Quad, ring);
            Tint(m_RingA, new Color(0.25f, 1.3f, 1.6f, 1f));
            Tint(m_RingB, new Color(0.15f, 0.7f, 1.4f, 1f));
            m_Light = FxLights.Attach(transform, Vector3.zero, k_Cyan, 2.5f, 5f);
            Apply();
        }

        Transform Part(string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            return go.transform;
        }

        static void Tint(Transform part, Color color)
        {
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            part.GetComponent<MeshRenderer>().SetPropertyBlock(block);
        }

        // Tamanho do núcleo (m); pull: 0 a 1 ao longo do puxão (os anéis abrem e giram mais)
        public void SetCore(float size) => m_Size = size;

        public void SetPull(float pull) => m_Pull = pull;

        // Começa o redemoinho que cai para o centro (raio do puxão)
        public FxEffect BeginVortex(float radius)
        {
            m_Vortex = FxEffect.Play("Singularidade_Vortice", BuildVortex, transform.position, Vector3.up, radius);
            if (m_Vortex)
                m_Vortex.Duration = float.PositiveInfinity;
            FxLights.SetAttached(m_Light, k_Cyan, 3.5f, Mathf.Max(6f, radius * 0.9f));
            return m_Vortex;
        }

        static FxEffect BuildVortex(Transform root)
        {
            Material dot = FxMaterials.Additive(FxTextures.Dot, 3, 2.6f);
            Material smoke = FxMaterials.Alpha(FxTextures.Smoke, 3);
            // Faíscas da beira do raio caindo em espiral (feito para 1 m: a escala é o raio do puxão)
            FxSystem.Create(root, "Espiral", dot).Rate(140f, 1f, true).Sphere(1f, true).Speed(0f, 0f)
                .Orbit(-1.55f, 3.2f).Life(0.55f, 0.62f).Size(0.05f, 0.1f).Stretch(0.12f, 1f).Max(120)
                .Color(new Color(0.6f, 1f, 1f), new Color(0.2f, 0.7f, 1f))
                .Fade(0.6f, 2, new Color(0.3f, 0.8f, 1f), new Color(0.7f, 1f, 1f));
            FxSystem.Create(root, "Poeira", smoke).Rate(24f, 1f, true).Sphere(0.9f, true).Speed(0f, 0f)
                .Orbit(-1.1f, 2.2f).Life(0.7f, 0.8f).Size(0.35f, 0.6f).Grow(1f, 0.3f).Sheet(4).Max(40)
                .Color(new Color(0.25f, 0.32f, 0.36f, 0.5f)).Fade(0.7f, 2).Detail();
            var effect = root.gameObject.AddComponent<FxEffect>();
            effect.Duration = float.PositiveInfinity;
            return effect;
        }

        void LateUpdate()
        {
            m_Spin += Time.deltaTime * Mathf.Lerp(160f, 520f, m_Pull);
            Apply();
            if (m_Vortex)
                m_Vortex.transform.position = transform.position;
        }

        void Apply()
        {
            float wobble = 1f + 0.06f * Mathf.Sin(Time.time * 23f);
            m_Core.localScale = Vector3.one * m_Size;
            m_Halo.localScale = Vector3.one * (m_Size * 1.35f * wobble);
            m_Halo.localRotation = Quaternion.Euler(0f, m_Spin * 0.5f, 0f);
            float ring = m_Size * Mathf.Lerp(2.6f, 3.6f, m_Pull);
            m_RingA.localScale = Vector3.one * ring;
            m_RingB.localScale = Vector3.one * (ring * 0.8f);
            m_RingA.rotation = Quaternion.Euler(90f - 22f, 0f, 0f) * Quaternion.Euler(0f, 0f, m_Spin);
            m_RingB.rotation = Quaternion.Euler(90f + 30f, 40f, 0f) * Quaternion.Euler(0f, 0f, -m_Spin * 1.3f);
        }

        // Explodiu: o redemoinho para de soltar e a luz apaga
        public void Release()
        {
            if (m_Vortex)
                m_Vortex.StopEmitting();
            m_Vortex = null;
            FxLights.Release(m_Light, 0.05f);
            m_Light = -1;
            gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            if (m_Vortex)
                m_Vortex.StopEmitting();
            if (m_Light >= 0)
                FxLights.Release(m_Light, 0.05f);
        }
    }
}
