using UnityEngine;

namespace Icaro
{
    // Peça de malha animada de um efeito (FxEffect): casca de energia que incha, anel de choque que abre, coluna de
    // luz. Escala de ScaleFrom a ScaleTo (curva Ease: potência; > 1 começa rápido), cor de ColorFrom a ColorTo em
    // degraus (Steps) no material por MaterialPropertyBlock, depois de Delay e durante Life (segundos do relógio do
    // efeito). Spin gira em graus por segundo.
    [RequireComponent(typeof(MeshRenderer))]
    public class FxShell : MonoBehaviour
    {
        public float Delay;
        public float Life = 0.5f;
        public Vector3 ScaleFrom = Vector3.one * 0.1f;
        public Vector3 ScaleTo = Vector3.one;
        public float Ease = 3f;
        public Color ColorFrom = Color.white;
        public Color ColorTo = new Color(1f, 1f, 1f, 0f);
        public int Steps = 4;
        public Vector3 Spin;
        public string ColorProperty = "_BaseColor";

        MeshRenderer m_Renderer;
        MaterialPropertyBlock m_Block;
        int m_Property;

        public static FxShell Create(Transform parent, string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            var shell = go.AddComponent<FxShell>();
            if (material && material.HasProperty("_RimColor"))
                shell.ColorProperty = "_RimColor";
            return shell;
        }

        public float End => Delay + Life;

        // age: segundos desde o começo do efeito
        public void Evaluate(float age)
        {
            if (m_Block == null)
            {
                m_Renderer = GetComponent<MeshRenderer>();
                m_Block = new MaterialPropertyBlock();
                m_Property = Shader.PropertyToID(ColorProperty);
            }

            float t = (age - Delay) / Mathf.Max(0.0001f, Life);
            bool visible = t >= 0f && t < 1f;
            if (m_Renderer.enabled != visible)
                m_Renderer.enabled = visible;
            if (!visible)
                return;

            float eased = 1f - Mathf.Pow(1f - t, Ease);
            transform.localScale = Vector3.LerpUnclamped(ScaleFrom, ScaleTo, eased);
            if (Spin != Vector3.zero)
                transform.localRotation = Quaternion.Euler(Spin * (age - Delay));
            float stepped = Steps > 0 ? Mathf.Floor(t * Steps) / Steps : t;
            m_Block.SetColor(m_Property, Color.LerpUnclamped(ColorFrom, ColorTo, stepped));
            m_Renderer.SetPropertyBlock(m_Block);
        }

        public void Hide()
        {
            if (m_Block == null)
                m_Renderer = GetComponent<MeshRenderer>();
            m_Renderer.enabled = false;
        }
    }
}
