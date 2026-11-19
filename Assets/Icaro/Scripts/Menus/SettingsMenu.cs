using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Icaro
{
    // Tela de configurações (do título e da pausa): as abas são faixas na esquerda (a atual larga, com o texto ciano) e
    // a aba aberta fica num painel de vidro à direita, com "Restaurar padrão" (só daquela aba). Abas:
    // - Jogo: mira assistida e intensidade, números de dano, marcador de acerto, tremor de câmera, setas de ameaça,
    //   contador de FPS.
    // - Mira: liga e desliga a mira assistida (a mesma opção da aba Jogo), formato (colchetes do Ícaro, cruz, cruz em T, círculo, só o ponto), cor, opacidade,
    //   comprimento, espessura, espaço central, ponto, contorno e a detecção de inimigos (âmbar com alvo); a prévia fica à direita, num fundo
    //   escuro, num claro e ampliada 4x, e muda na hora (CrosshairGraphic, a mesma da mira do jogo).
    // - Vídeo: modo de tela, resolução, qualidade, VSync, limite de FPS, escala de renderização, sombras, brilho,
    //   campo de visão e intensidade dos efeitos de tempo na tela.
    // - Áudio: volume geral e da música.
    // - Controles: sensibilidade, inverter Y, agachar segurando ou alternando e as teclas (ações do Microgame, dash e loja).
    // Teclado: W/S passam pelas linhas, A/D ajustam, Enter altera, Q/E (ou Tab) trocam de aba, Esc volta. Tudo é
    // aplicado e salvo na hora (GameSettings).
    public class SettingsMenu
    {
        static readonly string[] k_Tabs = { "Jogo", "Mira", "Vídeo", "Áudio", "Controles" };
        const int k_CrosshairTab = 1;
        const float k_RowStep = 55f;
        const float k_TabFade = 0.18f;

        static readonly Vector2 k_PanelPosition = new Vector2(660f, -240f);
        static readonly Vector2 k_PanelSize = new Vector2(1170f, 690f);

        readonly MenuKit m_Nav = new MenuKit { Keyboard = false };
        readonly MenuKit m_Rows = new MenuKit();
        readonly List<MenuKit.StripButton> m_TabStrips = new List<MenuKit.StripButton>();
        RectTransform m_Root;
        RectTransform m_Content;
        CanvasGroup m_ContentGroup;
        TextMeshProUGUI m_Header;
        Action m_Back;
        int m_Tab;
        float m_TabAge;
        float m_ContentX;
        bool m_Closing;

        public bool IsWaitingKey => m_Rows.Waiting != null;

        public void Build(Transform parent, Action back)
        {
            m_Back = back;
            m_Closing = false;
            m_Root = ItemUI.Rect("Configuracoes", parent, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            m_Root.anchorMin = Vector2.zero;
            m_Root.anchorMax = Vector2.one;
            m_Root.sizeDelta = Vector2.zero;

            ItemUI.Fill("Escurecer", m_Root, 0f, new Color(MenuKit.Dark.r, MenuKit.Dark.g, MenuKit.Dark.b, 0.37f));
            MenuKit.LeftShade(m_Root, 900f, 0.9f);
            MenuTitle.Create(m_Root, "CONFIGURAÇÕES", new Vector2(96f, -70f), 96f, GameMenus.TitleBlue, false);

            for (int i = 0; i < k_Tabs.Length; i++)
            {
                int tab = i;
                m_TabStrips.Add(m_Nav.Strip(m_Root, k_Tabs[i], -300f - i * 75f, () => ShowTab(tab, false), i * 0.04f,
                    430f, 560f));
            }

            m_Nav.Strip(m_Root, "Voltar", -870f, Close, 0.2f, 430f, 560f);

            RectTransform panel = MenuKit.Glass(m_Root, "Painel", k_PanelPosition, k_PanelSize);
            m_Header = MenuKit.Label("Aba", panel, new Vector2(0f, 1f), new Vector2(40f, -30f), new Vector2(600f, 44f), 34f,
                TextAlignmentOptions.TopLeft, MenuKit.Accent, ItemFonts.VisorWide);
            m_Header.rectTransform.pivot = new Vector2(0f, 1f);

            m_Content = ItemUI.Rect("Conteudo", panel, new Vector2(0.5f, 1f), new Vector2(0f, -96f), Vector2.zero);
            m_Content.anchorMin = new Vector2(0f, 1f);
            m_Content.anchorMax = new Vector2(1f, 1f);
            m_Content.pivot = new Vector2(0.5f, 1f);
            m_Content.sizeDelta = new Vector2(-20f, 580f);
            m_Content.anchoredPosition = new Vector2(0f, -96f);
            m_ContentGroup = m_Content.gameObject.AddComponent<CanvasGroup>();

            MenuKit.Footer(m_Root, new[]
            {
                ("ENTER", "ALTERAR"), ("W/S", "NAVEGAR"), ("A/D", "AJUSTAR"), ("Q/E", "ABAS"), ("ESC", "VOLTAR"),
            }, "AS MUDANÇAS SÃO SALVAS NA HORA");

            ShowTab(m_Tab, true);
        }

        public void Destroy()
        {
            if (m_Root)
                UnityEngine.Object.Destroy(m_Root.gameObject);
            m_Root = null;
            m_Nav.Clear();
            m_Rows.Clear();
            m_TabStrips.Clear();
        }

        public void Tick()
        {
            if (!m_Root)
                return;

            Keyboard keyboard = Keyboard.current;
            if (!IsWaitingKey && !m_Nav.Busy && keyboard != null && !m_Closing)
            {
                if (keyboard.escapeKey.wasPressedThisFrame)
                {
                    UiSounds.Play(UiSounds.Unclick, 0.7f);
                    Close();
                    return;
                }

                int step = keyboard.eKey.wasPressedThisFrame || keyboard.tabKey.wasPressedThisFrame &&
                    !keyboard.shiftKey.isPressed ? 1 :
                    keyboard.qKey.wasPressedThisFrame || keyboard.tabKey.wasPressedThisFrame ? -1 : 0;
                if (step != 0)
                {
                    UiSounds.Play(UiSounds.Click, 0.6f);
                    ShowTab((m_Tab + step + k_Tabs.Length) % k_Tabs.Length, true);
                    return;
                }
            }

            for (int i = 0; i < m_TabStrips.Count; i++)
                m_TabStrips[i].Selected = i == m_Tab;
            if (!IsWaitingKey)
                m_Nav.Tick();
            if (!m_Root)
                return;
            m_Rows.Tick();

            // Linhas da aba nova entram deslizando
            m_TabAge += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(m_TabAge / k_TabFade);
            m_ContentGroup.alpha = Mathf.Ceil(u * 4f) / 4f;
            m_Content.anchoredPosition = new Vector2(m_ContentX + Mathf.Round((1f - u * (2f - u)) * 24f / 3f) * 3f, -96f);
        }

        void Close()
        {
            if (m_Closing)
                return;
            m_Closing = true;
            m_Back?.Invoke();
        }

        void ShowTab(int tab, bool focusFirst)
        {
            m_Tab = tab;
            m_TabAge = 0f;
            m_Rows.Clear();
            for (int i = m_Content.childCount - 1; i >= 0; i--)
                UnityEngine.Object.Destroy(m_Content.GetChild(i).gameObject);
            m_Header.text = k_Tabs[tab].ToUpperInvariant();

            // Na aba Mira as linhas ficam à esquerda e a prévia à direita do painel
            RectTransform panel = (RectTransform)m_Content.parent;
            bool crosshair = tab == k_CrosshairTab;
            m_ContentX = crosshair ? -(k_PreviewWidth + 50f) * 0.5f : 0f;
            m_Content.sizeDelta = new Vector2(crosshair ? -(k_PreviewWidth + 70f) : -20f, 580f);
            m_Rows.ControlWidth = crosshair ? 330f : 430f;
            Transform preview = panel.Find("Previa_Mira");
            if (preview)
                UnityEngine.Object.Destroy(preview.gameObject);

            switch (tab)
            {
                case 0: BuildGame(); break;
                case k_CrosshairTab: BuildCrosshair(panel); break;
                case 2: BuildVideo(); break;
                case 3: BuildAudio(); break;
                default: BuildControls(); break;
            }

            // O botão de restaurar fica no cabeçalho do painel, mas entra na lista depois das linhas (último com W/S)
            Transform old = panel.Find("Botao_Restaurar padrão");
            if (old)
                UnityEngine.Object.Destroy(old.gameObject);
            m_Rows.OutlineButton(panel, "Restaurar padrão", new Vector2(-40f, -30f), new Vector2(280f, 42f), () =>
            {
                GameSettings.ResetTab(m_Tab);
                m_Rows.RefreshAll();
            });

            if (focusFirst)
                m_Rows.FocusFirst();
        }

        static float Y(int row) => -row * k_RowStep;

        static string Percent(float value) => $"{Mathf.RoundToInt(value * 100f)}%";

        void BuildGame()
        {
            Transform c = m_Content;
            m_Rows.Toggle(c, "Mira assistida", Y(0), () => GameSettings.AimAssist, v => GameSettings.AimAssist = v);
            m_Rows.Slider(c, "Intensidade da mira assistida", Y(1), 0f, 1f, 0.05f,
                () => GameSettings.AimAssistIntensity, v => GameSettings.AimAssistIntensity = v, Percent);
            m_Rows.Toggle(c, "Números de dano", Y(2), () => GameSettings.DamageNumbers,
                v => GameSettings.DamageNumbers = v);
            m_Rows.Toggle(c, "Marcador de acerto", Y(3), () => GameSettings.HitMarker, v => GameSettings.HitMarker = v);
            m_Rows.Toggle(c, "Tremor da câmera", Y(4), () => GameSettings.CameraShakeOn,
                v => GameSettings.CameraShakeOn = v);
            m_Rows.Toggle(c, "Setas de ameaça e de dano", Y(5), () => GameSettings.ThreatIndicators,
                v => GameSettings.ThreatIndicators = v);
            m_Rows.Toggle(c, "Mostrar FPS", Y(6), () => GameSettings.ShowFps, v => GameSettings.ShowFps = v);
            m_Rows.Slider(c, "Destaque dos inimigos", Y(7), 0f, 1f, 0.05f, () => GameSettings.EnemyHighlight,
                v => GameSettings.EnemyHighlight = v, v => v < 0.001f ? "Desligado" : Percent(v));
        }

        const float k_PreviewWidth = 400f;

        void BuildCrosshair(RectTransform panel)
        {
            Transform c = m_Content;
            // 11 linhas: passo um pouco menor para caberem no painel
            float Y(int row) => -row * 52f;
            string Pixels(float v) => $"{Mathf.RoundToInt(v)} px";
            m_Rows.Toggle(c, "Mira assistida", Y(0), () => GameSettings.AimAssist, v => GameSettings.AimAssist = v);
            m_Rows.Choice(c, "Estilo", Y(1), () => GameSettings.CrosshairStyles, () => GameSettings.CrosshairStyle,
                v => GameSettings.CrosshairStyle = v);
            m_Rows.Choice(c, "Cor", Y(2), () => GameSettings.CrosshairColorNames, () => GameSettings.CrosshairColor,
                v => GameSettings.CrosshairColor = v);
            m_Rows.Slider(c, "Opacidade", Y(3), 0.1f, 1f, 0.05f, () => GameSettings.CrosshairOpacity,
                v => GameSettings.CrosshairOpacity = v, Percent);
            m_Rows.Slider(c, "Comprimento", Y(4), 0f, 20f, 1f, () => GameSettings.CrosshairLength,
                v => GameSettings.CrosshairLength = Mathf.RoundToInt(v), Pixels);
            m_Rows.Slider(c, "Espessura", Y(5), 1f, 6f, 1f, () => GameSettings.CrosshairThickness,
                v => GameSettings.CrosshairThickness = Mathf.RoundToInt(v), Pixels);
            m_Rows.Slider(c, "Espaço / raio", Y(6), 0f, 20f, 1f, () => GameSettings.CrosshairGap,
                v => GameSettings.CrosshairGap = Mathf.RoundToInt(v), Pixels);
            m_Rows.Toggle(c, "Ponto central", Y(7), () => GameSettings.CrosshairDot, v => GameSettings.CrosshairDot = v);
            m_Rows.Slider(c, "Tamanho do ponto", Y(8), 1f, 8f, 1f, () => GameSettings.CrosshairDotSize,
                v => GameSettings.CrosshairDotSize = Mathf.RoundToInt(v), Pixels);
            m_Rows.Slider(c, "Contorno", Y(9), 0f, 3f, 1f, () => GameSettings.CrosshairOutline,
                v => GameSettings.CrosshairOutline = Mathf.RoundToInt(v), v => v < 0.5f ? "Não" : Pixels(v));
            m_Rows.Toggle(c, "Detecção de inimigos", Y(10), () => GameSettings.CrosshairTargetTint,
                v => GameSettings.CrosshairTargetTint = v);

            BuildCrosshairPreview(panel);
        }

        // Prévia: a mira no tamanho do jogo sobre um fundo escuro e um claro, e ampliada 4x
        static void BuildCrosshairPreview(RectTransform panel)
        {
            var topLeft = new Vector2(0f, 1f);
            float x = k_PanelSize.x - 40f - k_PreviewWidth;
            RectTransform root = ItemUI.Rect("Previa_Mira", panel, topLeft, new Vector2(x, -96f),
                new Vector2(k_PreviewWidth, 570f));
            MenuKit.Label("Titulo", root, topLeft, Vector2.zero, new Vector2(k_PreviewWidth, 30f), 20f,
                TextAlignmentOptions.TopLeft, MenuKit.Muted, ItemFonts.VisorWide).text = "PRÉVIA";

            Band(root, "FUNDO ESCURO", 34f, 190f, new Color(0.05f, 0.08f, 0.09f, 1f), 1f);
            Band(root, "FUNDO CLARO", 232f, 190f, new Color(0.7f, 0.77f, 0.8f, 1f), 1f);
            Band(root, "AMPLIADA 4X", 430f, 140f, new Color(0.17f, 0.2f, 0.23f, 1f), 4f);
        }

        static void Band(RectTransform root, string label, float top, float height, Color background, float zoom)
        {
            var topLeft = new Vector2(0f, 1f);
            Image band = ItemUI.Panel("Fundo_" + label, root, topLeft, new Vector2(0f, -top),
                new Vector2(k_PreviewWidth, height), background);
            band.gameObject.AddComponent<RectMask2D>();
            Image line = ItemUI.Panel("Linha", band.transform, new Vector2(0.5f, 0f), Vector2.zero,
                new Vector2(k_PreviewWidth, 2f), new Color(MenuKit.Accent.r, MenuKit.Accent.g, MenuKit.Accent.b, 0.35f));

            RectTransform crosshair = ItemUI.Rect("Mira", band.transform, new Vector2(0.5f, 0.5f), Vector2.zero,
                Vector2.one);
            crosshair.gameObject.AddComponent<RawImage>();
            crosshair.gameObject.AddComponent<CrosshairGraphic>().Zoom = zoom;

            bool light = background.grayscale > 0.5f;
            MenuKit.Label("Rotulo", band.transform, topLeft, new Vector2(10f, -6f), new Vector2(240f, 24f), 16f,
                TextAlignmentOptions.TopLeft, light ? new Color(0.1f, 0.12f, 0.14f) : MenuKit.Muted,
                ItemFonts.Visor).text = label;
        }

        void BuildVideo()
        {
            Transform c = m_Content;
            // 11 linhas: passo um pouco menor para caberem no painel
            float Y(int row) => -row * 52f;
            m_Rows.Choice(c, "Modo de tela", Y(0), () => GameSettings.ScreenModes, () => GameSettings.ScreenMode,
                v => GameSettings.ScreenMode = v);
            m_Rows.Choice(c, "Resolução", Y(1), ResolutionNames, CurrentResolution,
                v => GameSettings.ResolutionIndex = v);
            m_Rows.Choice(c, "Qualidade", Y(2), () => QualitySettings.names,
                () => GameSettings.Quality >= 0 ? GameSettings.Quality : QualitySettings.GetQualityLevel(),
                v => GameSettings.Quality = v);
            m_Rows.Toggle(c, "VSync", Y(3), () => GameSettings.VSync, v => GameSettings.VSync = v);
            m_Rows.Choice(c, "Limite de FPS (sem VSync)", Y(4), FpsNames, () => GameSettings.FpsLimit,
                v => GameSettings.FpsLimit = v);
            m_Rows.Slider(c, "Escala de renderização", Y(5), 0.5f, 1f, 0.05f, () => GameSettings.RenderScale,
                v => GameSettings.RenderScale = v, Percent);
            m_Rows.Choice(c, "Sombras", Y(6), () => GameSettings.ShadowLevels, () => GameSettings.Shadows,
                v => GameSettings.Shadows = v);
            m_Rows.Slider(c, "Brilho", Y(7), -1f, 1f, 0.05f, () => GameSettings.Brightness,
                v => GameSettings.Brightness = v, v => (v >= 0f ? "+" : "") + v.ToString("0.00"));
            m_Rows.Slider(c, "Campo de visão", Y(8), GameSettings.MinFieldOfView, GameSettings.MaxFieldOfView, 1f,
                () => GameSettings.FieldOfView, v => GameSettings.FieldOfView = v, v => $"{v:0}°");
            m_Rows.Slider(c, "Efeitos de tempo na tela", Y(9), 0f, 1f, 0.05f, () => GameSettings.ScreenEffects,
                v => GameSettings.ScreenEffects = v, Percent);
            m_Rows.Choice(c, "Pixelização (céu e armas)", Y(10), () => GameSettings.PixelationLevels,
                () => GameSettings.Pixelation, v => GameSettings.Pixelation = v);
        }

        void BuildAudio()
        {
            Transform c = m_Content;
            m_Rows.Slider(c, "Volume geral", Y(0), 0f, 1f, 0.05f, () => GameSettings.MasterVolume,
                v => GameSettings.MasterVolume = v, Percent);
            m_Rows.Slider(c, "Música", Y(1), 0f, 1f, 0.05f, () => GameSettings.MusicVolume,
                v => GameSettings.MusicVolume = v, Percent);
        }

        void BuildControls()
        {
            Transform c = m_Content;
            // 13 linhas: um passo menor que o das outras abas para caberem no painel
            float Y(int row) => -row * 44f;
            m_Rows.Slider(c, "Sensibilidade do mouse", Y(0), 0.1f, 3f, 0.05f, () => GameSettings.MouseSensitivity,
                v => GameSettings.MouseSensitivity = v, v => v.ToString("0.00"));
            m_Rows.Toggle(c, "Inverter eixo Y", Y(1), () => GameSettings.InvertY, v => GameSettings.InvertY = v);
            m_Rows.Toggle(c, "Agachar segurando a tecla", Y(2), () => GameSettings.CrouchHold,
                v => GameSettings.CrouchHold = v);

            int row = 3;
            foreach ((string label, string action) in GameSettings.RebindableActions)
                m_Rows.KeyAction(c, label, Y(row++), action);
            m_Rows.KeyCustom(c, "Dash", Y(row++), () => GameSettings.DashKey, k => GameSettings.DashKey = k);
            m_Rows.KeyCustom(c, "Abrir loja", Y(row++), () => GameSettings.ShopKey, k => GameSettings.ShopKey = k);
            m_Rows.KeyCustom(c, "Habilidade 1", Y(row++), () => GameSettings.Ability1Key, k => GameSettings.Ability1Key = k);
            m_Rows.KeyCustom(c, "Habilidade 2", Y(row), () => GameSettings.Ability2Key, k => GameSettings.Ability2Key = k);
        }

        // ---------- listas ----------

        static string[] ResolutionNames()
        {
            Resolution[] resolutions = GameSettings.Resolutions;
            var names = new string[resolutions.Length];
            for (int i = 0; i < resolutions.Length; i++)
                names[i] = $"{resolutions[i].width} x {resolutions[i].height} " +
                           $"({resolutions[i].refreshRateRatio.value:0} Hz)";
            return names;
        }

        static int CurrentResolution()
        {
            if (GameSettings.ResolutionIndex >= 0)
                return GameSettings.ResolutionIndex;
            Resolution[] resolutions = GameSettings.Resolutions;
            for (int i = 0; i < resolutions.Length; i++)
            {
                if (resolutions[i].width == Screen.width && resolutions[i].height == Screen.height)
                    return i;
            }

            return resolutions.Length - 1;
        }

        static string[] FpsNames()
        {
            var names = new string[GameSettings.FpsLimits.Length];
            for (int i = 0; i < names.Length; i++)
                names[i] = GameSettings.FpsLimits[i] < 0 ? "Sem limite" : $"{GameSettings.FpsLimits[i]} FPS";
            return names;
        }
    }
}
