using UnityEngine;

namespace Icaro
{
    // Feixe de energia de cristal entre dois pontos, montado em tempo de jogo (pedido do usuário em 2026-12-09: os
    // efeitos do elevador da sala 7 seguem o altar e a torre onde quer que tenham sido postos à mão). Dois tubos
    // aditivos (miolo claro e casca em faixas), com a ponta que corre de A até B (Shoot), pulsação contínua, luz na
    // ponta enquanto corre e esmaecer (Fade). Relógio do jogador: o elevador não segue o multiplicador.
    public class CrystalBeam : MonoBehaviour
    {
        public Transform From;
        public Transform To;
        public Vector3 FromOffset;
        public Vector3 ToOffset;
        public float Width = 0.22f;
        public Color Color = new Color(0.8f, 0.45f, 1f) * 3f;

        static readonly int k_BaseColor = Shader.PropertyToID("_BaseColor");

        Transform m_Shell, m_Core;
        MeshRenderer m_ShellRenderer, m_CoreRenderer;
        MaterialPropertyBlock m_Block;
        float m_Grow = 1f, m_GrowTime, m_Alpha = 1f, m_FadeTime;
        bool m_Growing, m_Fading;
        int m_Light = -1;
        Transform m_Head;
        System.Action m_OnArrive;

        public bool Visible => gameObject.activeSelf && m_Alpha > 0f;

        public static CrystalBeam Create(Transform parent, string name, Transform from, Transform to, float width, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var beam = go.AddComponent<CrystalBeam>();
            beam.From = from;
            beam.To = to;
            beam.Width = width;
            beam.Color = color;
            beam.Build();
            go.SetActive(false);
            return beam;
        }

        void Build()
        {
            if (m_Shell)
                return;
            m_Block = new MaterialPropertyBlock();
            m_Shell = Part("Casca", FxMaterials.AdditiveMesh(FxTextures.Bands, 3), out m_ShellRenderer);
            m_Core = Part("Miolo", FxMaterials.AdditiveMesh(FxTextures.Full, 3), out m_CoreRenderer);
            m_Head = new GameObject("Ponta").transform;
            m_Head.SetParent(transform, false);
        }

        Transform Part(string name, Material material, out MeshRenderer renderer)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = FxMeshes.Tube;
            renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return go.transform;
        }

        Vector3 A => From ? From.position + FromOffset : transform.position + FromOffset;
        Vector3 B => To ? To.position + ToOffset : transform.position + ToOffset;

        // A ponta sai de A e chega em B em 'duration' segundos; 'onArrive' quando chega
        public void Shoot(float duration, System.Action onArrive = null)
        {
            Build();
            gameObject.SetActive(true);
            m_Fading = false;
            m_Alpha = 1f;
            m_Grow = 0f;
            m_GrowTime = Mathf.Max(0.05f, duration);
            m_Growing = true;
            m_OnArrive = onArrive;
            if (m_Light < 0)
                m_Light = FxLights.Attach(m_Head, Vector3.zero, Color / Mathf.Max(0.01f, Color.maxColorComponent), 6f, 9f);
            Apply();
        }

        // Liga já inteiro (sem a ponta correndo)
        public void Show()
        {
            Build();
            gameObject.SetActive(true);
            m_Growing = m_Fading = false;
            m_Grow = 1f;
            m_Alpha = 1f;
            Apply();
        }

        public void Fade(float duration)
        {
            if (!gameObject.activeSelf)
                return;
            m_Fading = true;
            m_FadeTime = Mathf.Max(0.05f, duration);
        }

        void OnDisable() => ReleaseLight();

        void ReleaseLight()
        {
            if (m_Light >= 0)
                FxLights.Release(m_Light, 0.25f);
            m_Light = -1;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (m_Growing)
            {
                m_Grow = Mathf.MoveTowards(m_Grow, 1f, dt / m_GrowTime);
                if (m_Grow >= 1f)
                {
                    m_Growing = false;
                    ReleaseLight();
                    System.Action arrive = m_OnArrive;
                    m_OnArrive = null;
                    arrive?.Invoke();
                }
            }

            if (m_Fading)
            {
                m_Alpha = Mathf.MoveTowards(m_Alpha, 0f, dt / m_FadeTime);
                if (m_Alpha <= 0f)
                {
                    m_Fading = false;
                    gameObject.SetActive(false);
                    return;
                }
            }

            Apply();
        }

        void Apply()
        {
            Vector3 a = A, b = B;
            Vector3 d = b - a;
            float length = d.magnitude;
            if (length < 0.01f)
                return;
            // A ponta corre acelerando (sai devagar do cristal, chega rápido)
            float reach = m_Growing ? m_Grow * m_Grow : 1f;
            Vector3 head = a + d * reach;
            m_Head.position = head;
            Quaternion look = Quaternion.LookRotation(d / length);

            float t = Time.time;
            // Pulsação: a casca respira e um brilho corre em degraus (estilo dos sprites)
            float pulse = 0.85f + 0.15f * Mathf.Sin(t * 7f) + (m_Growing ? 0.5f : 0f);
            float flicker = Mathf.Floor((0.5f + 0.5f * Mathf.Sin(t * 23f)) * 3f) / 3f;
            float w = Width * (0.9f + 0.2f * flicker);

            m_Shell.SetPositionAndRotation(a, look);
            m_Shell.localScale = new Vector3(w * 2.2f, w * 2.2f, length * reach);
            m_Core.SetPositionAndRotation(a, look);
            m_Core.localScale = new Vector3(w, w, length * reach);

            Color shell = Color * (0.45f * pulse * m_Alpha);
            shell.a = m_Alpha;
            m_Block.SetColor(k_BaseColor, shell);
            m_ShellRenderer.SetPropertyBlock(m_Block);
            Color core = Color.Lerp(Color, new Color(1f, 1f, 1f) * Color.maxColorComponent, 0.55f) * (pulse * m_Alpha);
            core.a = m_Alpha;
            m_Block.SetColor(k_BaseColor, core);
            m_CoreRenderer.SetPropertyBlock(m_Block);
        }
    }
}
