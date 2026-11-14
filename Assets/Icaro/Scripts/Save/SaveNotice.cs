using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Icaro
{
    // Aviso discreto de checkpoint no visor, no canto de baixo à esquerda, logo acima do painel de vida: um losango
    // girando, "PROGRESSO SALVO" e o nome do checkpoint, num vidro pequeno que entra deslizando, fica uns segundos e
    // some (SaveSystem.OnSaved). Tempo sem escala. Criado pelo CheckpointDirector em cada cena.
    public class SaveNotice : MonoBehaviour
    {
        const float k_Width = 300f;
        const float k_Height = 48f;
        const float k_In = 0.25f;
        const float k_Hold = 2.8f;
        const float k_Out = 0.6f;
        static readonly Vector2 k_Position = new Vector2(48f, 132f);

        RectTransform m_Root;
        CanvasGroup m_Group;
        RectTransform m_Icon;
        TextMeshProUGUI m_Name;
        float m_Start = -100f;
        string m_Pending;

        void OnEnable() => SaveSystem.OnSaved += Show;
        void OnDisable() => SaveSystem.OnSaved -= Show;

        void OnDestroy()
        {
            if (m_Root)
                Destroy(m_Root.gameObject);
        }

        void Show(SaveData data)
        {
            m_Pending = data != null ? data.CheckpointName : "";
            m_Start = Time.unscaledTime;
        }

        void Update()
        {
            float t = Time.unscaledTime - m_Start;
            if (t > k_In + k_Hold + k_Out)
            {
                if (m_Root && m_Root.gameObject.activeSelf)
                    m_Root.gameObject.SetActive(false);
                return;
            }

            if (!m_Root && !Build())
                return;
            if (m_Pending != null)
            {
                m_Name.text = m_Pending.ToUpperInvariant();
                m_Pending = null;
            }
            if (!m_Root.gameObject.activeSelf)
                m_Root.gameObject.SetActive(true);

            float enter = Mathf.Clamp01(t / k_In);
            float leave = Mathf.Clamp01((t - k_In - k_Hold) / k_Out);
            m_Group.alpha = Mathf.Ceil(enter * (1f - leave) * 6f) / 6f;
            m_Root.anchoredPosition = k_Position + new Vector2(-24f * (1f - enter) * (1f - enter), 0f);
            // O losango gira em degraus de 45°, como um tique de relógio
            m_Icon.localRotation = Quaternion.Euler(0f, 0f, 45f + Mathf.Floor(t * 6f) * 45f);
        }

        bool Build()
        {
            if (!HelmetVisor.TryGroup(VisorAnchor.BottomLeft, out RectTransform group))
                return false;
            var anchor = Vector2.zero;
            m_Root = ItemUI.Rect("ProgressoSalvo", group, anchor, k_Position, new Vector2(k_Width, k_Height));
            m_Root.pivot = Vector2.zero;
            m_Group = m_Root.gameObject.AddComponent<CanvasGroup>();
            m_Group.alpha = 0f;
            m_Group.blocksRaycasts = false;

            VisorUI.GlassPanel("Vidro", m_Root, anchor, Vector2.zero, m_Root.sizeDelta);
            ItemUI.Panel("Faixa", m_Root, anchor, Vector2.zero, new Vector2(4f, k_Height), VisorUI.Accent);

            Image icon = ItemUI.Panel("Icone", m_Root, new Vector2(0f, 0.5f), new Vector2(26f, 0f), Vector2.one * 12f,
                VisorUI.Accent);
            m_Icon = icon.rectTransform;
            m_Icon.pivot = new Vector2(0.5f, 0.5f);

            VisorUI.Label("Titulo", m_Root, new Vector2(0f, 1f), new Vector2(46f, -7f), new Vector2(240f, 20f), 15f,
                TextAlignmentOptions.TopLeft, VisorUI.Accent, true).text = "PROGRESSO SALVO";
            m_Name = VisorUI.Label("Nome", m_Root, new Vector2(0f, 0f), new Vector2(46f, 6f), new Vector2(240f, 18f), 13f,
                TextAlignmentOptions.BottomLeft, VisorUI.Dim);
            m_Root.gameObject.SetActive(false);
            return true;
        }
    }
}
