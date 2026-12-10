using UnityEngine;

namespace Icaro
{
    // Carga do Canhão de Plasma na frente da mão (pedido do usuário em 2026-11-27): faíscas azuis convergindo para um
    // ponto ao lado da arma e uma esfera que cresce com a carga (casca de borda acesa + miolo quente), tremendo quando
    // cheia; som da carga subindo e, cheia, o zumbido em laço. Presa à câmera do jogador (anda junto com a vista).
    // Com a mão das habilidades (AbilityHand), fica presa na palma, na camada das armas, para desenhar na frente da mão;
    // a Singularidade usa a mesma esfera em ciano, carregando rápido antes do lançamento.
    public class PlasmaChargeVisual : MonoBehaviour
    {
        static readonly Color k_Blue = new Color(0.4f, 0.6f, 1f);
        static readonly Color k_Cyan = new Color(0.35f, 1f, 1f);

        bool m_Singularity;
        float m_GatherScale = -1f;
        Color Glow => m_Singularity ? k_Cyan : k_Blue;

        Transform m_Shell, m_Core;
        FxEffect m_Gather;
        AudioSource m_Full;
        int m_Light = -1;
        bool m_WasFull;

        public static PlasmaChargeVisual Begin()
        {
            Camera camera = AbilityCombat.ViewCamera;
            if (!camera)
                return null;
            var go = new GameObject("Plasma_Carga");
            go.transform.SetParent(camera.transform, false);
            Transform view = camera.transform;
            go.transform.position = AbilityCombat.LaunchPoint() + view.forward * 0.15f;
            var visual = go.AddComponent<PlasmaChargeVisual>();
            visual.Build();
            return visual;
        }

        // Presa num ponto (a palma da mão das habilidades), com a escala dele, na camada indicada; gatherScale: tamanho das
        // faíscas que convergem (separado da esfera, que pode ser bem maior que a palma)
        public static PlasmaChargeVisual Begin(Transform anchor, int layer, bool singularity, float gatherScale = -1f)
        {
            if (!anchor)
                return Begin();
            var go = new GameObject(singularity ? "Singularidade_Carga" : "Plasma_Carga");
            go.transform.SetParent(anchor, false);
            var visual = go.AddComponent<PlasmaChargeVisual>();
            visual.m_Singularity = singularity;
            visual.m_GatherScale = gatherScale;
            visual.Build();
            SetLayer(go.transform, layer);
            if (visual.m_Gather)
                SetLayer(visual.m_Gather.transform, layer);
            return visual;
        }

        static void SetLayer(Transform root, int layer)
        {
            root.gameObject.layer = layer;
            foreach (Transform child in root)
                SetLayer(child, layer);
        }

        void Build()
        {
            Material shell = m_Singularity
                ? FxMaterials.Fresnel("Singularidade_CargaCasca", new Color(0.5f, 3f, 3f, 1f), new Color(0.05f, 0.6f, 0.8f, 1f),
                    1.8f, 4, FxTextures.Bands, 0.5f, new Vector2(0f, -2.6f))
                : FxMaterials.Fresnel("Plasma_Casca", new Color(0.5f, 0.8f, 3f, 1f), new Color(0.1f, 0.2f, 0.9f, 1f),
                    1.8f, 4, FxTextures.Bands, 0.5f, new Vector2(0f, 2.2f));
            Material core = m_Singularity
                ? FxMaterials.Fresnel("Singularidade_CargaMiolo", new Color(1.6f, 3f, 3f, 1f), new Color(2.6f, 3.2f, 3.2f, 1f),
                    1f, 2)
                : FxMaterials.Fresnel("Plasma_Miolo", new Color(1.5f, 1.8f, 3f, 1f), new Color(2.4f, 2.6f, 3.2f, 1f), 1f, 2);
            m_Shell = Part("Casca", shell);
            m_Core = Part("Miolo", core);
            float scale = m_GatherScale > 0f ? m_GatherScale : transform.lossyScale.x;
            m_Gather = m_Singularity
                ? FxEffect.Play("Singularidade_Carga", BuildGatherCyan, transform.position, transform.forward, 0.35f * scale)
                : FxEffect.Play("Plasma_Carga", BuildGather, transform.position, transform.forward, 0.35f * scale);
            if (m_Gather)
            {
                m_Gather.Duration = float.PositiveInfinity;
                m_Gather.Follow(transform);
            }

            m_Light = FxLights.Attach(transform, Vector3.zero, Glow, 0.6f, 3f);
            // A Singularidade carrega em meio segundo: o mesmo som, mais agudo
            FxAudio.Play2D("Habilidades/Plasma_Carga", m_Singularity ? 0.6f : 0.75f, m_Singularity ? 1.6f : 1f, 0f);
            SetCharge(0f);
        }

        Transform Part(string name, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = FxMeshes.Sphere;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go.transform;
        }

        static FxEffect BuildGather(Transform root)
        {
            // Feito para 1 m (a escala do uso encolhe para a mão)
            FxSystem.Create(root, "Faiscas", FxMaterials.Additive(FxTextures.Dot, 3, 2.6f)).Local().Rate(70f, 1f, true)
                .Sphere(1f, true).Speed(0f, 0f).Orbit(-2.6f, 4f).Life(0.34f, 0.38f).Size(0.06f, 0.11f)
                .Stretch(0.1f, 1f).Max(60).Color(new Color(0.6f, 0.75f, 1f), new Color(0.35f, 0.45f, 1f))
                .Fade(0.6f, 2, new Color(0.4f, 0.55f, 1f), new Color(0.8f, 0.9f, 1f));
            var effect = root.gameObject.AddComponent<FxEffect>();
            effect.Duration = float.PositiveInfinity;
            return effect;
        }

        static FxEffect BuildGatherCyan(Transform root)
        {
            FxSystem.Create(root, "Faiscas", FxMaterials.Additive(FxTextures.Dot, 3, 2.6f)).Local().Rate(90f, 1f, true)
                .Sphere(1f, true).Speed(0f, 0f).Orbit(-3.2f, 5f).Life(0.26f, 0.3f).Size(0.06f, 0.11f)
                .Stretch(0.1f, 1f).Max(60).Color(new Color(0.6f, 1f, 1f), new Color(0.25f, 0.85f, 1f))
                .Fade(0.6f, 2, new Color(0.35f, 0.9f, 1f), new Color(0.85f, 1f, 1f));
            var effect = root.gameObject.AddComponent<FxEffect>();
            effect.Duration = float.PositiveInfinity;
            return effect;
        }

        // fraction: 0 a 1 da carga
        public void SetCharge(float fraction)
        {
            bool full = fraction >= 0.999f;
            float shake = full ? 0.08f * Mathf.Sin(Time.time * 71f) : 0f;
            float size = Mathf.Lerp(0.04f, 0.2f, fraction) * (1f + shake);
            m_Shell.localScale = Vector3.one * size;
            m_Core.localScale = Vector3.one * (size * 0.55f);
            m_Shell.localRotation = Quaternion.Euler(0f, Time.time * 240f, Time.time * 90f);
            FxLights.SetAttached(m_Light, Glow, Mathf.Lerp(0.6f, 2.6f, fraction), Mathf.Lerp(2.5f, 5f, fraction));
            if (full && !m_WasFull && !m_Singularity)
            {
                m_Full = FxAudio.Loop("Habilidades/Plasma_Cheio", transform, 0.55f, 2f, 0f);
                if (m_Full)
                    m_Full.spatialBlend = 0f;
            }

            m_WasFull = full;
        }

        // Disparou ou cancelou: tudo some
        public void End()
        {
            if (m_Gather)
                m_Gather.StopEmitting();
            FxLights.Release(m_Light, 0.05f);
            m_Light = -1;
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (m_Gather && m_Gather.Playing)
                m_Gather.StopEmitting();
            if (m_Light >= 0)
                FxLights.Release(m_Light, 0.05f);
        }
    }
}
