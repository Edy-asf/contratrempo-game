using System.Collections.Generic;
using Unity.FPS.Game;
using UnityEngine;
using UnityEngine.UI;

namespace Icaro
{
    // Aviso de dano rápido (pedido do usuário em 2026-11-27; refeito em 2026-11-28: "não quero nenhuma dessas dicas
    // escancaradas [...] queria que o efeito fosse só um visual forte que o player notasse que o personagem tomou muito
    // dano"). Soma o dano que o jogador levou nos últimos RewindSeconds; passando de RewindHintDamage da vida máxima, a
    // borda da tela fecha em vermelho escuro com pontilhado em degraus: um golpe forte que sobe de uma vez, uma segunda
    // pulsada mais fraca (como um coração) e some devagar. Sem texto, sem som e sem depender de habilidade equipada.
    // No máximo um aviso a cada RewindHintCooldown. Relógio do jogador. O PlayerAbilities adiciona este componente;
    // números no AbilitySettings.
    public class RewindHint : MonoBehaviour
    {
        const float k_PulseTime = 1.9f;
        static readonly Color k_Blood = new Color(0.62f, 0.03f, 0.05f);

        readonly Queue<(float time, float amount)> m_Recent = new Queue<(float, float)>();
        float m_RecentSum;
        float m_LastHint = float.NegativeInfinity;
        float m_PulseAge = 99f;

        Health m_Health;
        RawImage m_Edge;
        static Texture2D s_EdgeTexture;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_EdgeTexture = null;

        static AbilitySettings Settings => AbilitySettings.Current;

        void Awake() => m_Health = GetComponent<Health>();

        void OnEnable() => CombatEvents.OnDamage += OnDamage;
        void OnDisable() => CombatEvents.OnDamage -= OnDamage;

        void OnDamage(DamageInfo info)
        {
            if (info.Victim != gameObject || info.Amount <= 0f)
                return;
            m_Recent.Enqueue((Time.time, info.Amount));
            m_RecentSum += info.Amount;
            Trim();
            if (ShouldHint())
            {
                m_LastHint = Time.time;
                m_PulseAge = 0f;
            }
        }

        void Trim()
        {
            float oldest = Time.time - Settings.RewindSeconds;
            while (m_Recent.Count > 0 && m_Recent.Peek().time < oldest)
                m_RecentSum -= m_Recent.Dequeue().amount;
            if (m_Recent.Count == 0)
                m_RecentSum = 0f;
        }

        bool ShouldHint() =>
            m_Health && m_Health.CurrentHealth > 0f && Time.time - m_LastHint >= Settings.RewindHintCooldown &&
            m_RecentSum >= m_Health.MaxHealth * Settings.RewindHintDamage && !TimeRewind.Rewinding;

        void Update()
        {
            // Voltou no tempo: o dano somado foi desfeito, a borda sai
            if (TimeRewind.Rewinding)
            {
                m_Recent.Clear();
                m_RecentSum = 0f;
                m_PulseAge = 99f;
            }

            m_PulseAge += Time.unscaledDeltaTime;
            float strength = Settings.RewindHintVignette * Mathf.Max(0.6f, GameSettings.ScreenEffects);
            if (m_PulseAge >= k_PulseTime || strength <= 0f)
            {
                if (m_Edge && m_Edge.enabled)
                    m_Edge.enabled = false;
                return;
            }

            if (!m_Edge)
                Build();
            // Golpe: sobe em 0,06 s e segura um instante; pulsada mais fraca em 0,55 s; depois apaga devagar
            float t = m_PulseAge;
            float hit = t < 0.06f ? t / 0.06f : Mathf.Clamp01(1f - (t - 0.2f) / 0.5f);
            float beat = t < 0.55f ? 0f : t < 0.65f ? (t - 0.55f) / 0.1f : Mathf.Clamp01(1f - (t - 0.65f) / 1.25f);
            float shape = Mathf.Max(hit, beat * 0.7f);
            shape = Mathf.Ceil(shape * 7f) / 7f;
            Color c = k_Blood;
            c.a = shape * strength;
            m_Edge.color = c;
            m_Edge.enabled = shape > 0f;
            // A borda fecha um pouco no golpe
            float scale = 1.08f - 0.08f * shape;
            m_Edge.rectTransform.localScale = new Vector3(scale, scale, 1f);
        }

        void Build()
        {
            Canvas canvas = ItemUI.CreateCanvas(transform, "Aviso_Dano", 35);
            var go = new GameObject("Borda", typeof(RectTransform));
            go.transform.SetParent(canvas.transform, false);
            m_Edge = go.AddComponent<RawImage>();
            m_Edge.texture = EdgeTexture();
            m_Edge.raycastTarget = false;
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            m_Edge.enabled = false;
        }

        // Borda grossa em elipse com pontilhado em degraus, cheia nos cantos; o centro da mira fica limpo
        static Texture2D EdgeTexture()
        {
            if (s_EdgeTexture)
                return s_EdgeTexture;
            const int w = 320, h = 180;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "Aviso_Dano_Borda", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };
            var pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w * 2f - 1f, v = (y + 0.5f) / h * 2f - 1f;
                float d = Mathf.Sqrt(u * u * 0.75f + v * v * 1.1f);
                float a = FxTextures.Dither(Mathf.Pow(Mathf.InverseLerp(0.45f, 1.15f, d), 1.2f), 5, x, y);
                pixels[y * w + x] = new Color(1f, 1f, 1f, a);
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return s_EdgeTexture = tex;
        }
    }
}
