using UnityEngine;

namespace Icaro
{
    // Peças 3D do Eco Holográfico (pedido do usuário em 2026-11-27), em volta do sprite do holograma: o emissor no chão
    // (disco de anel girando), dois anéis de varredura subindo pelo corpo em laço, a coluna de luz ao surgir, faíscas
    // digitais quando leva um golpe (com o tremido) e a dissolução em pixels subindo quando some. Sons Eco_Surgir,
    // Eco_Golpe e Eco_Sumir. Relógio do jogador.
    public class HoloDecoyVisual : MonoBehaviour
    {
        static readonly Color k_Cyan = new Color(0.35f, 1f, 1f);
        const float k_Height = 2f;

        Transform m_Emitter, m_ScanA, m_ScanB;
        MeshRenderer m_ScanRendererA, m_ScanRendererB;
        MaterialPropertyBlock m_Block;
        int m_Light = -1;
        float m_Age;

        public static HoloDecoyVisual Create(Transform decoy)
        {
            var go = new GameObject("Visual3D");
            go.transform.SetParent(decoy, false);
            var visual = go.AddComponent<HoloDecoyVisual>();
            visual.Build();
            return visual;
        }

        void Build()
        {
            m_Block = new MaterialPropertyBlock();
            Material ring = FxMaterials.AdditiveMesh(FxTextures.Ring, 4);
            Material scan = FxMaterials.AdditiveMesh(FxTextures.Bands, 3);
            m_Emitter = Part("Emissor", FxMeshes.Quad, ring, out MeshRenderer emitter);
            m_Emitter.localPosition = Vector3.up * 0.04f;
            m_Emitter.localRotation = Quaternion.Euler(90f, 0f, 0f);
            m_Emitter.localScale = Vector3.one * 1.5f;
            SetColor(emitter, k_Cyan * 1.6f);
            m_ScanA = Part("Varredura_A", FxMeshes.Tube, scan, out m_ScanRendererA);
            m_ScanB = Part("Varredura_B", FxMeshes.Tube, scan, out m_ScanRendererB);
            m_Light = FxLights.Attach(transform, Vector3.up * 1f, k_Cyan, 1.4f, 4f);

            FxEffect.Play("Eco_Surgir", BuildAppear, transform.position, Vector3.up);
            FxAudio.Play3D("Habilidades/Eco_Surgir", transform.position, 0.9f, 1f, 5f, 0f);
        }

        Transform Part(string name, Mesh mesh, Material material, out MeshRenderer renderer)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go.transform;
        }

        void SetColor(MeshRenderer renderer, Color color)
        {
            m_Block.SetColor("_BaseColor", color);
            renderer.SetPropertyBlock(m_Block);
        }

        // Coluna de luz que sobe do emissor e faíscas digitais subindo pelo corpo
        static FxEffect BuildAppear(Transform root)
        {
            FxShell beam = FxShell.Create(root, "Coluna", FxMeshes.Tube, FxMaterials.AdditiveMesh(FxTextures.Bands, 3));
            beam.Life = 0.45f;
            beam.ScaleFrom = new Vector3(1.6f, 1.6f, 0.1f);
            beam.ScaleTo = new Vector3(0.9f, 0.9f, 2.6f);
            beam.ColorFrom = new Color(0.6f, 2.4f, 2.6f, 1f);
            beam.ColorTo = new Color(0.1f, 0.6f, 0.9f, 0f);
            FxSystem.Create(root, "Pixels", FxMaterials.Additive(FxTextures.White, 2, 2.2f)).Burst(40).Ring(0.45f, 0.3f)
                .Speed(0f, 0.2f).Velocity(Vector3.up * 2.4f).Life(0.4f, 0.9f).Size(0.04f, 0.07f)
                .Color(new Color(0.7f, 1f, 1f), new Color(0.3f, 0.8f, 1f)).Fade(0.5f, 3, new Color(0.7f, 1f, 1f),
                    new Color(0.3f, 0.8f, 1f));
            var effect = root.gameObject.AddComponent<FxEffect>();
            effect.ComputeDuration();
            return effect;
        }

        // Some: o corpo vira pixels que sobem e se espalham
        static FxEffect BuildVanish(Transform root)
        {
            FxSystem.Create(root, "Pixels", FxMaterials.Additive(FxTextures.White, 2, 2.2f)).Burst(90).Ring(0.35f, 1f)
                .Speed(0f, 0.6f).Velocity(Vector3.up * 1.6f).Noise(0.8f, 1.2f).Life(0.5f, 1.2f).Size(0.05f, 0.09f)
                .Max(100).Color(new Color(0.7f, 1f, 1f), new Color(0.25f, 0.7f, 1f))
                .Fade(0.3f, 4, new Color(0.8f, 1f, 1f), new Color(0.35f, 0.85f, 1f), new Color(0.1f, 0.4f, 0.9f));
            var effect = root.gameObject.AddComponent<FxEffect>();
            effect.ComputeDuration();
            return effect;
        }

        float m_LastHit = -1f;

        public void Hit()
        {
            if (Time.time - m_LastHit < 0.12f)
                return;
            m_LastHit = Time.time;
            FxLibrary.Sparks(transform.position + Vector3.up * Random.Range(0.6f, 1.6f), Random.onUnitSphere,
                FxPalette.Cyan, 10, 0.6f);
            FxAudio.Play3D("Habilidades/Eco_Golpe", transform.position + Vector3.up, 0.8f, 1f, 4f, 0.06f);
        }

        public void Vanish()
        {
            // Os pixels saem do corpo inteiro (a forma é um anel no chão; a subida faz a coluna)
            FxEffect.Play("Eco_Sumir", BuildVanish, transform.position + Vector3.up * 0.2f, Vector3.up);
            FxAudio.Play3D("Habilidades/Eco_Sumir", transform.position + Vector3.up, 0.9f, 1f, 5f, 0f);
            FxLights.Release(m_Light, 0.3f);
            m_Light = -1;
            gameObject.SetActive(false);
        }

        void Update()
        {
            m_Age += Time.deltaTime;
            m_Emitter.localRotation = Quaternion.Euler(90f, 0f, m_Age * 90f);
            Scan(m_ScanA, m_ScanRendererA, Mathf.Repeat(m_Age / 1.4f, 1f));
            Scan(m_ScanB, m_ScanRendererB, Mathf.Repeat(m_Age / 1.4f + 0.5f, 1f));
        }

        // Anel de varredura subindo do pé à cabeça: fino, em volta do corpo, apagando no alto
        void Scan(Transform ring, MeshRenderer renderer, float u)
        {
            ring.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            ring.localPosition = Vector3.up * (u * k_Height);
            ring.localScale = new Vector3(1.05f, 1.05f, 0.06f);
            float a = u < 0.85f ? 1f : (1f - u) / 0.15f;
            SetColor(renderer, new Color(0.3f, 1.4f, 1.6f, Mathf.Floor(a * 4f) / 4f));
        }

        void OnDestroy()
        {
            if (m_Light >= 0)
                FxLights.Release(m_Light, 0.1f);
        }
    }
}
