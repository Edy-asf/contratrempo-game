using UnityEngine;

namespace Icaro
{
    // Visual do Disco de Caça (pedido do usuário em 2026-11-27: um disco de verdade): a malha de metal (aro chanfrado,
    // quatro lâminas, raios e cubo, FxMeshes.DiscMetal) com a faixa de energia acesa, o anel de energia por dentro,
    // girando rápido (SpinSpeed) e um pouco inclinado para o lado da curva; rastro ciano na borda, luz presa e o zunido
    // em laço com Doppler (passa mais agudo e se afasta mais grave). Fica num filho "Visual" do disco.
    public class HunterDiscVisual : MonoBehaviour
    {
        const float k_Size = 0.62f;          // a malha tem ~1,16 m; o disco fica com ~0,72 m de ponta a ponta
        const float k_SpinSpeed = 1500f;     // graus por segundo

        static readonly Color k_Energy = new Color(0.35f, 1f, 1f);

        Transform m_Spinner;
        Transform m_Tilt;
        TrailRenderer[] m_Trails;
        AudioSource m_Whir;
        int m_Light = -1;
        Vector3 m_LastPosition;
        Vector3 m_Heading = Vector3.forward;
        float m_Spin;
        float m_Bank;

        public static HunterDiscVisual Create(Transform disc)
        {
            var go = new GameObject("Visual");
            go.transform.SetParent(disc, false);
            var visual = go.AddComponent<HunterDiscVisual>();
            visual.Build();
            return visual;
        }

        void Build()
        {
            m_Tilt = new GameObject("Inclinacao").transform;
            m_Tilt.SetParent(transform, false);
            m_Spinner = new GameObject("Giro").transform;
            m_Spinner.SetParent(m_Tilt, false);
            m_Spinner.localScale = Vector3.one * k_Size;

            Material metal = FxMaterials.Solid("Disco_Metal", FxTextures.DiscMetal, new Color(0.5f, 0.56f, 0.6f),
                new Color(0.2f, 1.8f, 2.1f), FxTextures.DiscGlow, 0.55f);
            AddMesh("Metal", FxMeshes.DiscMetal, metal);
            Material glow = FxMaterials.Fresnel("Disco_Anel", new Color(0.3f, 1.7f, 1.9f), new Color(0.05f, 0.75f, 0.95f, 1f),
                1.5f, 3, FxTextures.Bands, 0.6f, new Vector2(2.5f, 0f), true, true);
            AddMesh("Anel", FxMeshes.DiscGlow, glow);

            // Dois rastros nas bordas dos lados (não giram com o disco): duas fitas finas atrás dele
            m_Trails = new TrailRenderer[2];
            Material trailMaterial = FxMaterials.Additive(FxTextures.White, 4, 2.2f);
            for (int i = 0; i < 2; i++)
            {
                var tip = new GameObject("Rastro_" + i);
                tip.transform.SetParent(m_Tilt, false);
                tip.transform.localPosition = new Vector3(i == 0 ? 0.34f : -0.34f, 0f, 0f);
                var trail = tip.AddComponent<TrailRenderer>();
                trail.sharedMaterial = trailMaterial;
                trail.time = 0.16f;
                trail.minVertexDistance = 0.12f;
                trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.09f), new Keyframe(1f, 0f));
                trail.colorGradient = new Gradient
                {
                    mode = GradientMode.Fixed,
                    colorKeys = new[]
                    {
                        new GradientColorKey(Color.white, 0.25f), new GradientColorKey(k_Energy, 0.6f),
                        new GradientColorKey(new Color(0.1f, 0.5f, 0.9f), 1f),
                    },
                    alphaKeys = new[]
                    {
                        new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(0.6f, 0.65f), new GradientAlphaKey(0.25f, 1f),
                    },
                };
                trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                trail.receiveShadows = false;
                m_Trails[i] = trail;
            }

            m_Light = FxLights.Attach(transform, Vector3.zero, k_Energy, 2.6f, 4.5f);
            m_Whir = FxAudio.Loop("Habilidades/Disco_Giro", transform, 0.55f, 3f, 1.2f);
            m_LastPosition = transform.position;
        }

        void AddMesh(string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(m_Spinner, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            Vector3 position = transform.position;
            Vector3 moved = position - m_LastPosition;
            m_LastPosition = position;
            if (moved.sqrMagnitude > 0.0001f)
            {
                Vector3 flat = new Vector3(moved.x, 0f, moved.z);
                Vector3 heading = flat.sqrMagnitude > 0.0001f ? flat.normalized : m_Heading;
                // Inclina para o lado da curva (como um disco de verdade)
                float turn = Vector3.SignedAngle(m_Heading, heading, Vector3.up) / Mathf.Max(dt, 0.001f);
                m_Bank = Mathf.Lerp(m_Bank, Mathf.Clamp(-turn * 0.08f, -35f, 35f), dt * 8f);
                m_Heading = heading;
            }

            m_Tilt.rotation = Quaternion.LookRotation(m_Heading, Vector3.up) * Quaternion.Euler(-6f, 0f, 12f + m_Bank);
            m_Spin = (m_Spin + k_SpinSpeed * dt) % 360f;
            m_Spinner.localRotation = Quaternion.Euler(0f, -m_Spin, 0f);
        }

        // Pega na mão: some o visual (o rastro termina sozinho) e o som para
        public void Release()
        {
            FxLights.Release(m_Light, 0.08f);
            m_Light = -1;
            if (m_Whir)
                m_Whir.Stop();
            if (m_Spinner)
                m_Spinner.gameObject.SetActive(false);
            foreach (TrailRenderer trail in m_Trails)
                if (trail)
                {
                    // Solta os rastros para terminarem no lugar
                    trail.transform.SetParent(null, true);
                    trail.autodestruct = true;
                    trail.emitting = false;
                    Destroy(trail.gameObject, trail.time + 0.1f);
                }
        }

        void OnDestroy()
        {
            if (m_Light >= 0)
                FxLights.Release(m_Light, 0.05f);
        }
    }
}
