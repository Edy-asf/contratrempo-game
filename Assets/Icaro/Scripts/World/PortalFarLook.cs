using System.Collections.Generic;
using UnityEngine;

namespace Icaro
{
    // Portal gigante do Arquipélago visto de longe (pedido do usuário em 2026-11-21: da entrada do bioma não se via o
    // portal). A névoa do bioma (exponencial ao quadrado) apaga tudo a umas centenas de metros, então de longe os anéis
    // trocam o material de pedra pelo de vulto (shader Icaro/RuinSilhouette, o das ruínas gigantes do fundo) com a
    // mesma névoa do jogo, mas que nunca passa de MaxFog: o portal fica sempre visível como uma silhueta. A troca
    // acontece na distância em que a névoa do jogo chega a MaxFog, para as duas versões terem a mesma cor ali.
    // O PortalActivation adiciona este componente; não precisa gerar o mapa de novo.
    public class PortalFarLook : MonoBehaviour
    {
        [Tooltip("Névoa máxima sobre o portal de longe (1 = some na névoa como o resto)")]
        [Range(0f, 1f)] public float MaxFog = 0.6f;

        [Tooltip("Tom dos anéis de longe")]
        public Color Tint = new Color(0.55f, 0.8f, 0.8f);

        [Range(0f, 1f)] public float Shade = 0.45f;

        static readonly int k_Base = Shader.PropertyToID("_BaseMap");
        static readonly int k_Color = Shader.PropertyToID("_BaseColor");
        static readonly int k_Fog = Shader.PropertyToID("_FogDensity");
        static readonly int k_MaxFog = Shader.PropertyToID("_MaxFog");
        static readonly int k_Shade = Shader.PropertyToID("_Shade");

        readonly List<(Renderer renderer, Material[] near, Material[] far)> m_Rings =
            new List<(Renderer, Material[], Material[])>();
        readonly List<Material> m_Made = new List<Material>();
        bool m_Far;
        Vector3 m_Center;
        Camera m_Camera;

        void Start()
        {
            Shader shader = Shader.Find("Icaro/RuinSilhouette");
            if (!shader)
            {
                enabled = false;
                return;
            }

            // Centro do portal: onde ficam os anéis (a raiz "Portal" fica na origem do pai)
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name.StartsWith("AnelGirando_Portal_"))
                {
                    m_Center = t.position;
                    break;
                }
            }

            var cache = new Dictionary<Material, Material>();
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                // Só a pedra dos anéis (o núcleo de luz e a luz ficam como estão)
                if (!HasRingParent(r.transform) || HasNucleusParent(r.transform))
                    continue;
                Material[] near = r.sharedMaterials;
                var far = new Material[near.Length];
                for (int i = 0; i < near.Length; i++)
                {
                    Material source = near[i];
                    if (!source)
                        continue;
                    if (!cache.TryGetValue(source, out Material copy))
                    {
                        copy = new Material(shader) { name = source.name + "_Longe" };
                        if (source.HasProperty(k_Base))
                            copy.SetTexture(k_Base, source.GetTexture(k_Base));
                        copy.SetColor(k_Color, Tint);
                        copy.SetFloat(k_Shade, Shade);
                        cache[source] = copy;
                        m_Made.Add(copy);
                    }
                    far[i] = copy;
                }
                m_Rings.Add((r, near, far));
            }
        }

        static bool HasRingParent(Transform t)
        {
            for (; t; t = t.parent)
                if (t.name.StartsWith("AnelGirando_Portal_") && !t.name.EndsWith("Nucleo"))
                    return true;
            return false;
        }

        static bool HasNucleusParent(Transform t)
        {
            for (; t; t = t.parent)
                if (t.name.EndsWith("Nucleo"))
                    return true;
            return false;
        }

        void OnDestroy()
        {
            foreach (Material m in m_Made)
                Destroy(m);
        }

        void Update()
        {
            if (!m_Camera || !m_Camera.isActiveAndEnabled)
                m_Camera = Camera.main;
            if (!m_Camera || m_Rings.Count == 0)
                return;

            float density = RenderSettings.fog ? RenderSettings.fogDensity : 0f;
            foreach (Material m in m_Made)
            {
                m.SetFloat(k_Fog, density);
                m.SetFloat(k_MaxFog, MaxFog);
            }

            // Distância em que a névoa do jogo (1 - e^-(densidade·d)²) chega a MaxFog
            float swap = density > 0f ? Mathf.Sqrt(-Mathf.Log(1f - Mathf.Min(MaxFog, 0.999f))) / density : float.MaxValue;
            bool far = Vector3.Distance(m_Camera.transform.position, m_Center) > swap;
            if (far == m_Far)
                return;
            m_Far = far;
            foreach ((Renderer r, Material[] near, Material[] farMats) in m_Rings)
            {
                if (r)
                    r.sharedMaterials = far ? farMats : near;
            }
        }
    }
}
