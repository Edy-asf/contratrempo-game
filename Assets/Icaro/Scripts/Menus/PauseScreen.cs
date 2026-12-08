using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Icaro
{
    // Menu de pausa (o GameMenus cria ao abrir a página Pause): coluna à esquerda com a placa "MENU DE PAUSA" e
    // botões em placas (MenuStyle), e o resumo da run à direita no mesmo estilo. Mouse ou setas/W/S escolhem, clique ou
    // Enter confirmam; Esc continua (tratado pelo GameMenus).
    // O menu principal usa a mesma tela no modo título (CreateTitle): nome do jogo grande no lugar da placa, sem o
    // resumo da run e com o escurecimento só à esquerda, para o vídeo de fundo aparecer.
    public class PauseScreen : MonoBehaviour
    {
        const string k_Title = "Menu de pausa";
        const string k_GameName = "Contratempo";
        const string k_SummaryTitle = "Resumo da run";
        const float k_FadeTime = 0.18f;

        CanvasGroup m_Group;
        float m_Start;
        int m_Selected;
        Vector2 m_LastMouse;
        bool m_TitleMode;
        RectTransform m_GameName;
        readonly List<MenuStyle.PlateButton> m_Buttons = new List<MenuStyle.PlateButton>();
        readonly List<UnityEngine.Object> m_Owned = new List<UnityEngine.Object>();

        public static PauseScreen Create(RectTransform layer, MenuKit kit, params (string Label, Action Action)[] buttons)
        {
            var screen = MenuStyle.FullRect("TelaPausa", layer).gameObject.AddComponent<PauseScreen>();
            screen.Build(kit, buttons);
            return screen;
        }

        // Menu principal: mesmo estilo, com o nome do jogo no lugar da placa (o fundo, como o vídeo, fica por conta
        // de quem chama, criado antes no mesmo layer)
        public static PauseScreen CreateTitle(RectTransform layer, MenuKit kit,
            params (string Label, Action Action)[] buttons)
        {
            var screen = MenuStyle.FullRect("TelaTitulo", layer).gameObject.AddComponent<PauseScreen>();
            screen.m_TitleMode = true;
            screen.Build(kit, buttons);
            return screen;
        }

        void Build(MenuKit kit, (string Label, Action Action)[] buttons)
        {
            var root = (RectTransform)transform;
            m_Start = Time.unscaledTime;
            m_Group = gameObject.AddComponent<CanvasGroup>();
            m_Group.alpha = 0f;
            Mouse mouse = Mouse.current;
            m_LastMouse = mouse != null ? mouse.position.ReadValue() : Vector2.zero;

            MenuStyle.Backdrop(root, m_TitleMode, m_Owned);

            // Coluna da esquerda: placa do título (ou nome do jogo) e botões
            RectTransform left = ItemUI.Rect("Coluna", root, new Vector2(0f, 1f),
                m_TitleMode ? new Vector2(80f, -90f) : new Vector2(40f, -70f), new Vector2(1200f, 900f));
            float top;
            if (m_TitleMode)
            {
                GameName(left);
                top = -250f;
            }
            else
            {
                MenuStyle.Header(left, k_Title, Vector2.zero, 520f, m_Owned);
                top = -120f;
            }

            for (int i = 0; i < buttons.Length; i++)
            {
                MenuStyle.PlateButton button = MenuStyle.Button(left, buttons[i].Label, new Vector2(0f, 1f),
                    new Vector2(10f, top - i * MenuStyle.ButtonStep), MenuStyle.ButtonWidth, buttons[i].Action,
                    m_Owned);
                button.Animate(-1f, 0f, false);
                kit.Add(button);
                m_Buttons.Add(button);
            }

            if (!m_TitleMode) BuildSummary(root);
        }

        void OnDestroy()
        {
            foreach (UnityEngine.Object owned in m_Owned)
            {
                if (owned) Destroy(owned);
            }
        }

        void Update()
        {
            float t = Time.unscaledTime - m_Start;
            float dt = Time.unscaledDeltaTime;
            m_Group.alpha = Mathf.Clamp01(t / (m_TitleMode ? 0.6f : k_FadeTime));
            if (m_GameName)
            {
                float settle = Mathf.SmoothStep(0f, 1f, t / 0.8f);
                m_GameName.anchoredPosition = new Vector2(Mathf.Lerp(-40f, 0f, settle), 0f);
            }

            // Mouse em cima escolhe (só quando o mouse se mexe, para não brigar com as setas)
            Mouse mouse = Mouse.current;
            Vector2 mousePos = mouse != null ? mouse.position.ReadValue() : m_LastMouse;
            bool mouseMoved = (mousePos - m_LastMouse).sqrMagnitude > 1f;
            m_LastMouse = mousePos;
            for (int i = 0; i < m_Buttons.Count; i++)
            {
                if (m_Buttons[i].Hovered && mouseMoved) m_Selected = i;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && m_Buttons.Count > 0)
            {
                if (keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame)
                    m_Selected = (m_Selected + 1) % m_Buttons.Count;
                if (keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame)
                    m_Selected = (m_Selected - 1 + m_Buttons.Count) % m_Buttons.Count;
            }

            for (int i = 0; i < m_Buttons.Count; i++)
                m_Buttons[i].Animate(t - (m_TitleMode ? 0.35f + i * 0.06f : i * 0.035f), dt, i == m_Selected);

            if (keyboard != null && t > 0.15f && m_Selected < m_Buttons.Count &&
                (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
                m_Buttons[m_Selected].OnClick?.Invoke();
        }

        // Nome do jogo grande na fonte RE (ciano com sombra) e linha embaixo
        void GameName(RectTransform parent)
        {
            RectTransform block = ItemUI.Rect("NomeDoJogo", parent, new Vector2(0f, 1f), Vector2.zero,
                new Vector2(1200f, 170f));
            m_GameName = block;

            TextMeshProUGUI name = MenuStyle.REText("Nome", block, new Vector2(0f, 1f), Vector2.zero,
                new Vector2(1200f, 150f), 128f, TextAlignmentOptions.TopLeft, MenuStyle.Title, k_GameName);
            name.characterSpacing = 4f;
            Material shadow = new Material(name.fontSharedMaterial);
            m_Owned.Add(shadow);
            shadow.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            shadow.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0f, 0.02f, 0.06f, 0.9f));
            shadow.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.5f);
            shadow.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.5f);
            shadow.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.2f);
            shadow.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.4f);
            name.fontSharedMaterial = shadow;

            ItemUI.Panel("Linha", block, new Vector2(0f, 1f), new Vector2(4f, -158f), new Vector2(560f, 3f),
                MenuStyle.Border);
            ItemUI.Panel("Marca", block, new Vector2(0f, 1f), new Vector2(4f, -152f), new Vector2(140f, 6f),
                MenuStyle.Title);
        }

        // Resumo da run à direita: placa de título e uma linha por estatística
        void BuildSummary(RectTransform root)
        {
            RunStats stats = RunStats.Instance;
            if (!stats) return;

            (string, string)[] rows =
            {
                ("Tempo de run", RunStats.FormatTime(stats.PlayTime)),
                ("Salas limpas", stats.RoomsCleared.ToString()),
                ("Chefes derrotados", stats.BossesDefeated.ToString()),
                ("Abates", stats.Kills.ToString()),
                ("Itens", stats.ItemsCollected.ToString()),
                ("Dano causado", stats.DamageDealt.ToString("0")),
                ("Dano recebido", stats.DamageTaken.ToString("0")),
                ("Cronitas ganhas", stats.CronitasEarned.ToString()),
                ("Maior multiplicador", stats.MaxMultiplier.ToString("0.0") + "x"),
                ("Multiplicador agora", TimeManager.CurrentMultiplier.ToString("0.0") + "x"),
            };

            const float width = 460f;
            const float rowHeight = 38f;
            RectTransform right = ItemUI.Rect("Resumo", root, new Vector2(1f, 1f), new Vector2(-60f, -70f),
                new Vector2(width, 900f));
            MenuStyle.Header(right, k_SummaryTitle, Vector2.zero, width, m_Owned);

            Color fill = MenuStyle.Fill;
            for (int i = 0; i < rows.Length; i++)
            {
                Image row = ItemUI.Panel("Linha", right, new Vector2(0f, 1f),
                    new Vector2(10f, -110f - i * (rowHeight + 6f)), new Vector2(width - 10f, rowHeight),
                    new Color(fill.r, fill.g, fill.b, i % 2 == 0 ? 0.85f : 0.65f));
                ItemUI.Panel("Marca", row.transform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(4f, rowHeight),
                    MenuStyle.Border);

                MenuStyle.REText("Rotulo", row.transform, new Vector2(0f, 0.5f), new Vector2(18f, 1f),
                    new Vector2(300f, rowHeight), 19f, TextAlignmentOptions.MidlineLeft, MenuStyle.Muted,
                    rows[i].Item1);

                TextMeshProUGUI value = ItemUI.Text("Valor", row.transform, new Vector2(1f, 0.5f),
                    new Vector2(-16f, 0f), new Vector2(160f, rowHeight), 24f, TextAlignmentOptions.MidlineRight,
                    MenuStyle.Text);
                value.fontStyle = FontStyles.Bold;
                value.text = rows[i].Item2;
            }
        }
    }
}
