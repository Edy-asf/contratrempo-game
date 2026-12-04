using Unity.FPS.Game;
using UnityEngine;

namespace Icaro
{
    // Visual da Sobrecarga (pedido do usuário em 2026-11-27): arcos elétricos estalando em volta da arma e da mão (na
    // frente da câmera, embaixo à direita, onde fica o sprite da arma), redesenhados em saltos (estilo em pixel, sem
    // tremor liso), e a cada acerto do jogador faíscas elétricas no alvo com um estalo (Sobrecarga_Estalo, com limite
    // por segundo). Na cor da habilidade. Relógio do jogador.
    public class OverdriveVisual : MonoBehaviour
    {
        const int k_Arcs = 3;
        const int k_Points = 7;
        const float k_Redraw = 0.05f;

        static OverdriveVisual s_Instance;

        LineRenderer[] m_Arcs;
        Transform m_Anchor;
        float m_End;
        float m_NextRedraw;
        float m_LastCrack;
        FxPalette m_Palette;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_Instance = null;

        public static void Begin(float duration)
        {
            if (!s_Instance)
                s_Instance = new GameObject("Sobrecarga_Visual").AddComponent<OverdriveVisual>();
            s_Instance.m_End = Time.time + duration;
            Color color = AbilitySettings.ColorOf(AbilityType.Overdrive);
            s_Instance.m_Palette = FxPalette.From("Sobrecarga", color);
            s_Instance.Attach(color);
            s_Instance.enabled = true;
        }

        void Attach(Color color)
        {
            Camera camera = AbilityCombat.ViewCamera;
            if (!camera)
                return;
            if (!m_Anchor)
            {
                m_Anchor = new GameObject("Arcos").transform;
                m_Arcs = new LineRenderer[k_Arcs];
                Material material = FxMaterials.Additive(FxTextures.White, 2, 2.4f);
                for (int i = 0; i < k_Arcs; i++)
                {
                    var go = new GameObject("Arco_" + i);
                    go.transform.SetParent(m_Anchor, false);
                    var line = go.AddComponent<LineRenderer>();
                    line.sharedMaterial = material;
                    line.useWorldSpace = false;
                    line.positionCount = k_Points;
                    line.widthMultiplier = 0.006f;
                    line.numCapVertices = 0;
                    line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    line.receiveShadows = false;
                    m_Arcs[i] = line;
                }
            }

            m_Anchor.SetParent(camera.transform, false);
            m_Anchor.localPosition = new Vector3(0.2f, -0.17f, 0.55f);
            m_Anchor.localRotation = Quaternion.identity;
            Color light = Color.Lerp(color, Color.white, 0.5f);
            foreach (LineRenderer line in m_Arcs)
            {
                line.startColor = light;
                line.endColor = color;
                line.enabled = true;
            }
        }

        void OnEnable() => CombatEvents.OnDamage += OnDamage;
        void OnDisable() => CombatEvents.OnDamage -= OnDamage;

        void OnDamage(DamageInfo info)
        {
            if (!info.AttackerIsPlayer || info.IsItem || info.VictimIsPlayer || Time.time >= m_End)
                return;
            FxLibrary.Sparks(info.Point, Vector3.up, m_Palette, 10, 0.6f);
            if (Time.time - m_LastCrack < 0.07f)
                return;
            m_LastCrack = Time.time;
            FxAudio.Play3D("Habilidades/Sobrecarga_Estalo", info.Point, 0.7f, 1f, 4f, 0.08f);
        }

        void Update()
        {
            if (Time.time >= m_End || !m_Anchor)
            {
                if (m_Arcs != null)
                    foreach (LineRenderer line in m_Arcs)
                        if (line)
                            line.enabled = false;
                enabled = false;
                return;
            }

            if (Time.time < m_NextRedraw)
                return;
            m_NextRedraw = Time.time + k_Redraw;
            // Cada arco liga dois pontos sorteados em volta da arma, com o meio quebrado em zigue-zague; às vezes some
            // por um quadro (estalando)
            for (int i = 0; i < m_Arcs.Length; i++)
            {
                LineRenderer line = m_Arcs[i];
                line.enabled = Random.value > 0.25f;
                Vector3 a = new Vector3(Random.Range(-0.12f, 0.1f), Random.Range(-0.08f, 0.06f), Random.Range(-0.05f, 0.1f));
                Vector3 b = new Vector3(Random.Range(-0.12f, 0.12f), Random.Range(-0.08f, 0.08f), Random.Range(0f, 0.2f));
                for (int k = 0; k < k_Points; k++)
                {
                    float t = k / (k_Points - 1f);
                    Vector3 p = Vector3.Lerp(a, b, t);
                    if (k > 0 && k < k_Points - 1)
                        p += Random.insideUnitSphere * 0.025f;
                    line.SetPosition(k, p);
                }

                line.widthMultiplier = Random.Range(0.004f, 0.009f);
            }
        }
    }
}
