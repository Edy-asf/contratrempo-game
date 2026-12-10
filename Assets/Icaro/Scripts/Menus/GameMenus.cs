using System.Collections.Generic;
using TMPro;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using Unity.FPS.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Icaro
{
    // Menus do jogo, no lugar do menu de pausa e das cenas de fim do Microgame:
    // - Título (ao abrir o jogo): "CONTRATEMPO" com as letras caindo, "Pressione qualquer tecla" na primeira vez e
    //   depois as faixas Jogar, Configurações, Créditos, Sair entrando em cascata. Pulado ao recomeçar uma run e nos
    //   atalhos de teste do Editor (Testar a partir de / Simular sala). Jogar: as faixas saem, a tela some e o jogo
    //   começa.
    // - Pausa (Esc): a cena desfocada atrás (MenuBackdropFx), Continuar, Configurações, Reiniciar run, Menu principal,
    //   Sair e, à direita, o resumo da run e a grade dos itens (passar o mouse mostra a descrição).
    // - Morte (refeita em 2026-12-09): primeiro a queda e a pane do ÍCARO-9 (DeathSequence); com o monitor desligado,
    //   o relatório de falha em terminal (fundo preto, linhas digitadas com pontos até o valor, a causa da morte e as
    //   estatísticas da run contando) e os comandos "> REINICIAR DO CHECKPOINT" etc. (W/S, Enter, mouse). R reinicia na
    //   hora, também durante a queda.
    // - Configurações (SettingsMenu) e Créditos.
    // Com uma tela aberta, o jogo fica pausado (Time.timeScale = 0) e o cursor livre; a pausa também pausa o áudio.
    // Teclado em todas as telas (MenuKit: W/S, Enter, Esc). Rodapé com as teclas e a versão.
    // Aplica as configurações que dependem da cena (sensibilidade, inverter Y, campo de visão, brilho) e mostra o
    // contador de FPS. Desliga o InGameMenuManager e o GameFlowManager do Microgame (este último antes do Start dele,
    // para não zerar o volume nem carregar a cena de derrota). O PlayerBalance cria este componente.
    // Visual (do Luciano, polido): no título, a tela de início com CONTRATEMPO em traço fino (TitleWordmark); nas outras telas, títulos
    // no alto à esquerda na fonte FonteRE (MenuTitle: contorno branco, sombra e os acentos desenhados), faixas
    // encostadas na borda esquerda (MenuKit.Strip) sobre um degradê escuro. Fundo das telas do título: a janela da
    // céu em pixels com o eclipse e Kairós (TitleSkyBackdrop). Com uma tela aberta, o HUD do jogo some (os outros Canvas ligados são desligados e, ao fechar, só
    // esses voltam).
    [DefaultExecutionOrder(-200)]
    public class GameMenus : MonoBehaviour
    {
        public static GameMenus Instance { get; private set; }

        // Ao recarregar a cena para recomeçar a run, pula o título uma vez
        public static bool SkipTitleOnce;

        public static readonly Color TitleBlue = new Color(0.051f, 0.149f, 0.549f);
        static readonly Color k_DeathRed = new Color(0.78f, 0.1f, 0.12f);

        // "Pressione qualquer tecla" só na primeira vez que o título aparece
        static bool s_TitleIntroDone;

        enum Page
        {
            None,
            Title,
            Pause,
            Death,
            Settings,
            Credits,
            Saves,
            Slot,
            Confirm,
            Bestiary,
            Arsenal,
        }

        // Sem a sequência de morte (ou se ela travar), a tela de falha abre depois disto
        const float k_DeathScreenDelay = 8f;
        const float k_PageFade = 0.16f;
        const float k_StartFade = 0.5f;

        Canvas m_Canvas;
        RectTransform m_Layer;
        RectTransform m_PageRoot;
        CanvasGroup m_PageGroup;
        float m_PageAge;
        readonly MenuKit m_Kit = new MenuKit();
        SettingsMenu m_Settings;
        CodexMenu m_Codex;
        Page m_Page = Page.None;
        Page m_ReturnPage;
        TextMeshProUGUI m_Fps;
        float m_FpsSmoothed = 60f;
        ColorAdjustments m_Exposure;
        bool m_Dead;
        float m_DeathTime;
        TitleSkyBackdrop m_Backdrop;
        MenuMusic m_MenuMusic;
        readonly List<Canvas> m_HiddenCanvases = new List<Canvas>();

        // Título esperando a primeira tecla
        TitleWordmark m_Wordmark;
        RectTransform m_TitlePanel;

        // Saída do título para o jogo (m_StartAction: o que vem depois do escuro; sem ela, a abertura)
        bool m_Starting;
        float m_StartAge;
        System.Action m_StartAction;

        // Carregando um save: a tela fica parada até a cena trocar
        bool m_Loading;

        // Jogar: espaços de save
        int m_Slot;
        readonly SaveData[] m_SlotData = new SaveData[SaveSystem.SlotCount];
        readonly List<(MenuKit.Control Control, int Slot)> m_SlotStrips = new List<(MenuKit.Control, int)>();
        RectTransform m_SlotPanel;
        int m_SlotShown = -2;
        string m_ConfirmTitle, m_ConfirmText, m_ConfirmYes;
        System.Action m_ConfirmAction;

        // Pausa: grade de itens e descrição
        readonly List<(RectTransform Rect, ItemDefinition Item, int Count)> m_ItemCells =
            new List<(RectTransform, ItemDefinition, int)>();
        TextMeshProUGUI m_ItemTooltip;

        public bool IsOpen => m_Page != Page.None;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            // Play sem recarregar o domínio: a primeira vez de cada Play mostra "Pressione qualquer tecla"
            s_TitleIntroDone = false;
            SkipTitleOnce = false;
        }

        public static void EnsureExists()
        {
            if (!Instance)
                new GameObject("Menus").AddComponent<GameMenus>();
        }

        void Awake()
        {
            Instance = this;

            var flow = FindAnyObjectByType<GameFlowManager>();
            if (flow)
                flow.enabled = false;
            var menu = FindAnyObjectByType<InGameMenuManager>(FindObjectsInactive.Include);
            if (menu)
            {
                if (menu.MenuRoot)
                    menu.MenuRoot.SetActive(false);
                Destroy(menu);
            }

            m_Canvas = ItemUI.CreateCanvas(transform, "MenusIcaro", 999);
            m_Layer = (RectTransform)m_Canvas.transform;
            m_Fps = ItemUI.Text("FPS", m_Layer, new Vector2(0f, 1f), new Vector2(16f, -8f), new Vector2(200f, 30f), 20f,
                TextAlignmentOptions.TopLeft, new Color(0.7f, 1f, 0.7f));
            m_Fps.rectTransform.pivot = new Vector2(0f, 1f);

            gameObject.AddComponent<RunStats>();
            CreateBrightnessVolume();
            GameSettings.Changed += ApplySceneSettings;
            EventManager.AddListener<PlayerDeathEvent>(OnPlayerDeath);
        }

        void OnDestroy()
        {
            GameSettings.Changed -= ApplySceneSettings;
            EventManager.RemoveListener<PlayerDeathEvent>(OnPlayerDeath);
            MenuBackdropFx.Target = 0f;
            if (Instance == this)
                Instance = null;
        }

        void Start()
        {
            GameSettings.Apply();
            bool debugStart = PlayerPrefs.HasKey(ViaDebugTeleport.StartBiomeKey) ||
                              PlayerPrefs.HasKey(ViaDebugTeleport.StartRoomKey);
            if (RunCarry.Arriving)
            {
                // Chegando por um portal de outra cena: a run continua, sem título nem abertura
                SkipTitleOnce = false;
            }
            else if (SkipTitleOnce)
            {
                // Recomeçar a run: só o visor religando
                SkipTitleOnce = false;
                IntroSequence.Play(false);
            }
            else if (debugStart || TestRoom.Instance || TrailerRecorder.Active)
            {
                // Atalhos de teste do Editor e a sala de testes: direto no jogo
            }
            else
                ShowTitle();
        }

        // ---------- quadro a quadro ----------

        void Update()
        {
            UpdateFps();

            if (m_Dead && !m_Loading && (m_Page == Page.None || m_Page == Page.Death) && Keyboard.current != null &&
                Keyboard.current.rKey.wasPressedThisFrame)
            {
                QuickRestart();
                return;
            }

            if (m_Dead && m_Page == Page.None &&
                (DeathSequence.ScreenReady || !DeathSequence.Playing || Time.unscaledTime >= m_DeathTime))
                ShowDeath();

            if (m_Page == Page.None)
            {
                UpdateGameplay();
                return;
            }

            // Tela aberta: jogo pausado e cursor livre
            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (m_Loading)
                return;

            m_PageAge += Time.unscaledDeltaTime;
            if (m_PageGroup)
                m_PageGroup.alpha = Mathf.Ceil(Mathf.Clamp01(m_PageAge / k_PageFade) * 4f) / 4f;

            if (m_Starting)
            {
                UpdateStart();
                return;
            }

            if (m_Page == Page.Settings)
            {
                m_Settings?.Tick();
                return;
            }

            if (m_Page == Page.Bestiary || m_Page == Page.Arsenal)
            {
                m_Codex?.Tick();
                return;
            }

            if (m_Page == Page.Title && m_Wordmark)
            {
                UpdatePressAnyKey();
                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame && !m_Kit.Busy)
            {
                if (m_Page == Page.Pause)
                {
                    UiSounds.Play(UiSounds.Unclick, 0.7f);
                    Resume();
                    return;
                }
                if (m_Page == Page.Credits)
                {
                    UiSounds.Play(UiSounds.Unclick, 0.7f);
                    ShowPage(m_ReturnPage);
                    return;
                }
                if (m_Page == Page.Saves || m_Page == Page.Slot || m_Page == Page.Confirm)
                {
                    UiSounds.Play(UiSounds.Unclick, 0.7f);
                    ShowPage(m_Page == Page.Saves ? Page.Title : m_Page == Page.Slot ? Page.Saves : Page.Slot);
                    return;
                }
            }

            if (m_Page == Page.Pause)
                UpdateItemTooltip();
            if (m_Page == Page.Death)
            {
                UpdateDeathTerminal();
                return;
            }
            m_Kit.Tick();
            if (m_Page == Page.Saves)
                UpdateSlotFocus();
        }

        // Sem tela aberta: Esc abre a pausa e um clique tranca o cursor (o que o menu do Microgame fazia)
        void UpdateGameplay()
        {
            if (m_Dead || OtherOverlayOpen())
                return;

            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                ShowPause();
                return;
            }

            if (mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        static bool OtherOverlayOpen() =>
            ItemDraft.Instance && ItemDraft.Instance.IsOpen || ShopUI.Instance && ShopUI.Instance.IsOpen ||
            WeaponSpriteTuner.IsOpen || IntroSequence.Playing || DialogueUI.Talking || TestRoom.PanelOpen;

        void UpdateFps()
        {
            bool show = GameSettings.ShowFps;
            if (m_Fps.gameObject.activeSelf != show)
                m_Fps.gameObject.SetActive(show);
            if (!show)
                return;
            float dt = Mathf.Max(0.0001f, Time.unscaledDeltaTime);
            m_FpsSmoothed = Mathf.Lerp(m_FpsSmoothed, 1f / dt, 0.05f);
            m_Fps.text = $"{m_FpsSmoothed:0} FPS";
        }

        // ---------- configurações da cena ----------

        void CreateBrightnessVolume()
        {
            var go = new GameObject("Volume_Brilho");
            go.transform.SetParent(transform, false);
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 60f;
            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            m_Exposure = profile.Add<ColorAdjustments>(true);
            volume.profile = profile;
        }

        void ApplySceneSettings()
        {
            var input = FindAnyObjectByType<PlayerInputHandler>();
            if (input)
            {
                input.LookSensitivity = GameSettings.MouseSensitivity;
                input.InvertYAxis = GameSettings.InvertY;
            }

            var weapons = FindAnyObjectByType<PlayerWeaponsManager>();
            if (weapons)
                weapons.DefaultFov = Mathf.Clamp(GameSettings.FieldOfView, GameSettings.MinFieldOfView,
                    GameSettings.MaxFieldOfView);

            if (m_Exposure)
                m_Exposure.postExposure.Override(GameSettings.Brightness);
        }

        // ---------- telas ----------

        void ShowPage(Page page)
        {
            ClearPage();
            m_Page = page;
            HideHud();

            // Fundo: o vídeo nas telas do título; a cena desfocada nas telas abertas durante o jogo
            bool fromTitle = page == Page.Title || page == Page.Saves || page == Page.Slot || page == Page.Confirm ||
                page == Page.Bestiary || page == Page.Arsenal ||
                (page == Page.Settings || page == Page.Credits) && m_ReturnPage == Page.Title;
            ShowBackdrop(fromTitle);
            MenuBackdropFx.Target = fromTitle ? 0f : 1f;

            m_PageRoot = ItemUI.Rect("Pagina", m_Layer, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            m_PageRoot.anchorMin = Vector2.zero;
            m_PageRoot.anchorMax = Vector2.one;
            m_PageRoot.sizeDelta = Vector2.zero;
            m_PageGroup = m_PageRoot.gameObject.AddComponent<CanvasGroup>();
            m_PageGroup.alpha = 0f;
            // Todo texto da tela nas letras finas do título (2026-11-19)
            m_PageRoot.gameObject.AddComponent<ThinTextScope>();
            m_PageAge = 0f;

            switch (page)
            {
                case Page.Title: BuildTitle(); break;
                case Page.Pause: BuildPause(); break;
                case Page.Death: BuildDeath(); break;
                case Page.Credits: BuildCredits(); break;
                case Page.Saves: BuildSaves(); break;
                case Page.Slot: BuildSlot(); break;
                case Page.Confirm: BuildConfirm(); break;
                case Page.Bestiary:
                case Page.Arsenal:
                    m_Codex = new CodexMenu();
                    m_Codex.Build(m_PageRoot, page == Page.Bestiary ? CodexMenu.Mode.Bestiary : CodexMenu.Mode.Arsenal,
                        () => ShowPage(Page.Title));
                    break;
                case Page.Settings:
                    m_Settings = new SettingsMenu();
                    m_Settings.Build(m_PageRoot, () => ShowPage(m_ReturnPage));
                    break;
            }

            m_Kit.FocusFirst();
            m_Fps.transform.SetAsLastSibling();
        }

        void ClearPage()
        {
            m_Kit.Clear();
            if (m_Settings != null)
            {
                m_Settings.Destroy();
                m_Settings = null;
            }
            if (m_Codex != null)
            {
                m_Codex.Destroy();
                m_Codex = null;
            }
            if (m_PageRoot)
                Destroy(m_PageRoot.gameObject);
            m_PageRoot = null;
            m_PageGroup = null;
            m_Wordmark = null;
            m_TitlePanel = null;
            m_ItemCells.Clear();
            m_ItemTooltip = null;
            m_DeathLines.Clear();
            m_DeathOptions.Clear();
            m_SlotStrips.Clear();
            m_SlotPanel = null;
            m_SlotShown = -2;
        }

        void ShowTitle() => ShowPage(Page.Title);

        // A tela de título pedida de fora (o final do trailer, TrailerRecorder)
        public void ShowTitleScreen() => ShowTitle();

        void ShowPause()
        {
            AudioListener.pause = true;
            m_ReturnPage = Page.Pause;
            UiSounds.Play(UiSounds.Whoosh, 0.35f, 1.2f);
            ShowPage(Page.Pause);
        }

        void ShowDeath()
        {
            // Silêncio do mundo atrás do terminal (os sons da interface tocam mesmo assim)
            AudioListener.pause = true;
            m_ReturnPage = Page.Death;
            ShowPage(Page.Death);
        }

        void OpenSettings(Page returnTo)
        {
            m_ReturnPage = returnTo;
            ShowPage(Page.Settings);
        }

        void Resume()
        {
            ClearPage();
            m_Page = Page.None;
            m_Starting = false;
            ShowBackdrop(false);
            MenuBackdropFx.Target = 0f;
            RestoreHud();
            AudioListener.pause = false;
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        // Desliga os outros Canvas ligados (HUD, visor, barras) e guarda quais foram, para religar só esses
        void HideHud()
        {
            foreach (Canvas canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!canvas.enabled || canvas == m_Canvas || canvas.transform.IsChildOf(transform))
                    continue;
                canvas.enabled = false;
                m_HiddenCanvases.Add(canvas);
            }
        }

        void RestoreHud()
        {
            foreach (Canvas canvas in m_HiddenCanvases)
            {
                if (canvas)
                    canvas.enabled = true;
            }
            m_HiddenCanvases.Clear();
        }

        void OnPlayerDeath(PlayerDeathEvent evt)
        {
            m_Dead = true;
            m_DeathTime = Time.unscaledTime + k_DeathScreenDelay;
            DeathSequence.Play();
        }

        // ---------- fundo ----------

        // O céu em pixels com o eclipse e Kairós (TitleSkyBackdrop). Fica fora da página (não recomeça ao trocar entre
        // o título, os espaços de save, as configurações e os créditos).
        void ShowBackdrop(bool show)
        {
            // A música do menu acompanha o fundo do título (MenuMusic)
            if (show && !m_MenuMusic)
                m_MenuMusic = MenuMusic.Create(transform);
            if (m_MenuMusic && !m_Starting)
                m_MenuMusic.Play(show);

            if (!m_Backdrop)
            {
                if (!show)
                    return;
                m_Backdrop = TitleSkyBackdrop.Create(transform, m_Layer);
            }
            m_Backdrop.Show(show);
        }

        // ---------- peças comuns ----------

        // Coluna de faixas encostadas na borda esquerda, a partir de 'top', entrando em cascata depois de 'delay'
        void Buttons(Transform panel, float top, float delay, params (string Label, System.Action Action)[] buttons)
        {
            for (int i = 0; i < buttons.Length; i++)
                m_Kit.Strip(panel, buttons[i].Label, top - i * 75f, buttons[i].Action, delay + i * 0.055f);
        }

        void Footer(params (string Key, string Label)[] hints) => MenuKit.ThinFooter(m_PageRoot, hints, MenuKit.VersionText);

        static TextMeshProUGUI Header(Transform panel, string text, Vector2 position)
        {
            TextMeshProUGUI header = MenuKit.Label("Cabecalho", panel, new Vector2(0f, 1f), position,
                new Vector2(900f, 40f), 28f, TextAlignmentOptions.TopLeft, MenuKit.Accent, ItemFonts.VisorWide);
            header.rectTransform.pivot = new Vector2(0f, 1f);
            header.text = text;
            return header;
        }

        // ---------- título ----------

        // Primeira vez de cada Play: a tela de início, só com o título e "pressione qualquer tecla" (TitleWordmark);
        // depois da tecla, o título sobe e as opções entram embaixo dele, em lista centrada nas mesmas letras finas
        // (pedidos do usuário em 2026-11-18 e 2026-11-19). Voltando ao título depois disso, o menu já aparece aberto.
        void BuildTitle()
        {
            m_TitlePanel = m_PageRoot;
            m_Wordmark = TitleWordmark.Create(m_PageRoot, s_TitleIntroDone);
            if (s_TitleIntroDone)
                OpenTitleMenu(true);
        }

        void OpenTitleMenu(bool quick)
        {
            m_Wordmark.OpenMenu(new (string, System.Action)[]
            {
                ("JOGAR", () => ShowPage(Page.Saves)),
                ("BESTIÁRIO", () => ShowPage(Page.Bestiary)),
                ("ARSENAL", () => ShowPage(Page.Arsenal)),
                ("CONFIGURAÇÕES", () => OpenSettings(Page.Title)),
                ("CRÉDITOS", () =>
                {
                    m_ReturnPage = Page.Title;
                    ShowPage(Page.Credits);
                }),
                ("SAIR", Quit),
            }, quick);
            Footer(("ENTER", "SELECIONAR"), ("W/S", "NAVEGAR"));
        }

        // Espera qualquer tecla ou clique; então o título sobe e as opções entram (o menu cuida de si depois)
        void UpdatePressAnyKey()
        {
            if (m_Wordmark.MenuOpen || !m_Wordmark.Ready)
                return;

            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;
            bool pressed = keyboard != null && keyboard.anyKey.wasPressedThisFrame ||
                           mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame);
            if (!pressed)
                return;

            s_TitleIntroDone = true;
            UiSounds.Play(UiSounds.Confirm, 0.6f);
            OpenTitleMenu(false);
        }

        // Jogar: as faixas voltam para a esquerda e a tela some; então o jogo começa (a abertura, ou 'then')
        void StartGame() => StartGame(null);

        void StartGame(System.Action then)
        {
            m_StartAction = then;
            m_Starting = true;
            m_StartAge = 0f;
            if (m_MenuMusic)
                m_MenuMusic.FadeOut(0.15f + k_StartFade);
            foreach (MenuKit.StripButton strip in m_Kit.Strips)
                strip.Leaving = true;
            UiSounds.Play(UiSounds.Whoosh, 0.55f, 0.9f);
        }

        void UpdateStart()
        {
            m_StartAge += Time.unscaledDeltaTime;
            m_Kit.Tick();
            float fade = Mathf.Clamp01((m_StartAge - 0.15f) / k_StartFade);
            float alpha = 1f - fade * fade;
            if (m_PageGroup)
                m_PageGroup.alpha = Mathf.Ceil(alpha * 6f) / 6f;
            // O fundo escurece até o preto, sempre opaco: ficar transparente deixava a cena aparecer por trás antes
            // da abertura cobrir a tela
            if (m_Backdrop && m_Backdrop.Image)
                m_Backdrop.Image.color = Color.Lerp(Color.white, Color.black, fade);
            if (fade >= 1f)
            {
                if (m_StartAction != null)
                {
                    // Carregar um save: a tela fica preta até a cena trocar
                    System.Action action = m_StartAction;
                    m_StartAction = null;
                    m_Starting = false;
                    m_Loading = true;
                    action();
                    return;
                }
                Resume();
                IntroSequence.Play(true);
            }
        }

        // ---------- jogar: espaços de save ----------

        // Os três espaços à esquerda; à direita, o resumo do espaço em foco (checkpoint, bioma, tempo, itens, data).
        // Espaço vazio: novo jogo direto. Espaço com save: Continuar, Novo jogo (com confirmação) e Apagar.
        void BuildSaves()
        {
            MenuKit.Veil(m_PageRoot, 0.3f);
            MenuKit.Heading(m_PageRoot, "JOGAR", new Vector2(96f, -84f));
            for (int i = 0; i < SaveSystem.SlotCount; i++)
            {
                m_SlotData[i] = SaveSystem.Read(i);
                int slot = i;
                string label = m_SlotData[i] != null ? $"Espaço {i + 1}" : $"Espaço {i + 1} · Vazio";
                MenuKit.StripButton strip = m_Kit.Strip(m_PageRoot, label, -330f - i * 75f, () => ChooseSlot(slot),
                    i * 0.055f);
                m_SlotStrips.Add((strip, slot));
            }
            m_Kit.Strip(m_PageRoot, "Voltar", -330f - SaveSystem.SlotCount * 75f - 30f, () => ShowPage(Page.Title),
                SaveSystem.SlotCount * 0.055f);

            m_SlotPanel = MenuKit.Area(m_PageRoot, "Espaco", new Vector2(780f, -300f), new Vector2(1050f, 520f));
            Footer(("ENTER", "SELECIONAR"), ("W/S", "NAVEGAR"), ("ESC", "VOLTAR"));
            m_Kit.FocusFirst();
            if (m_Slot >= 0 && m_Slot < m_SlotStrips.Count)
                m_Kit.FocusOn(m_SlotStrips[m_Slot].Control);
            UpdateSlotFocus();
        }

        // O painel da direita acompanha o espaço em foco (no "Voltar", fica o último mostrado)
        void UpdateSlotFocus()
        {
            int shown = -1;
            foreach ((MenuKit.Control control, int slot) in m_SlotStrips)
            {
                if (m_Kit.Focused == control)
                    shown = slot;
            }
            if (shown < 0)
            {
                if (m_SlotShown >= 0)
                    return;
                shown = 0;
            }
            if (shown == m_SlotShown || !m_SlotPanel)
                return;
            m_SlotShown = shown;
            SlotDetail(m_SlotPanel, shown);
        }

        void SlotDetail(RectTransform panel, int slot)
        {
            for (int i = panel.childCount - 1; i >= 0; i--)
            {
                Transform child = panel.GetChild(i);
                if (child.name == "Detalhe")
                    Destroy(child.gameObject);
            }
            RectTransform root = ItemUI.Rect("Detalhe", panel, new Vector2(0f, 1f), Vector2.zero, panel.sizeDelta);
            root.pivot = new Vector2(0f, 1f);

            SaveData data = m_SlotData[slot];
            Header(root, $"ESPAÇO {slot + 1}", new Vector2(40f, -30f));
            if (data == null)
            {
                TextMeshProUGUI empty = MenuKit.Label("Vazio", root, new Vector2(0f, 1f), new Vector2(40f, -96f),
                    new Vector2(970f, 80f), 26f, TextAlignmentOptions.TopLeft, MenuKit.Muted, ItemFonts.Visor);
                empty.rectTransform.pivot = new Vector2(0f, 1f);
                empty.text = "Vazio. Escolha para começar um novo jogo aqui.";
                return;
            }

            string date = data.SavedAt > System.DateTime.MinValue ? data.SavedAt.ToString("dd/MM/yyyy  HH:mm") : "-";
            StatColumn(root, new Vector2(40f, -90f), new[]
            {
                ("Checkpoint", data.CheckpointName),
                ("Bioma", data.BiomeName),
                ("Tempo de run", RunStats.FormatTime(data.PlayTime)),
                ("Itens", data.ItemTotal.ToString()),
            });
            StatColumn(root, new Vector2(540f, -90f), new[]
            {
                ("Salas limpas", (data.Stats != null ? data.Stats.RoomsCleared : 0).ToString()),
                ("Chefes derrotados", (data.Stats != null ? data.Stats.BossesDefeated : 0).ToString()),
                ("Cronitas", data.Cronitas.ToString()),
                ("Vida", $"{data.HealthRatio * 100f:0}%"),
            });
            TextMeshProUGUI saved = MenuKit.Label("Data", root, new Vector2(0f, 0f), new Vector2(40f, 30f),
                new Vector2(970f, 36f), 22f, TextAlignmentOptions.BottomLeft, MenuKit.Muted, ItemFonts.Visor);
            saved.rectTransform.pivot = Vector2.zero;
            saved.text = $"Salvo em {date}";
        }

        void ChooseSlot(int slot)
        {
            m_Slot = slot;
            if (m_SlotData[slot] == null)
            {
                NewGame(slot);
                return;
            }
            ShowPage(Page.Slot);
        }

        void BuildSlot()
        {
            MenuKit.Veil(m_PageRoot, 0.3f);
            MenuKit.Heading(m_PageRoot, $"ESPAÇO {m_Slot + 1}", new Vector2(96f, -84f));
            m_SlotData[m_Slot] = SaveSystem.Read(m_Slot);
            int slot = m_Slot;
            Buttons(m_PageRoot, -330f, 0f,
                ("Continuar", () => ContinueSlot(slot)),
                ("Novo jogo", () => AskConfirm("SOBRESCREVER",
                    $"O save do Espaço {slot + 1} será apagado e um novo jogo começa nele.", "Sim, novo jogo",
                    () => NewGame(slot))),
                ("Apagar", () => AskConfirm("APAGAR", $"O save do Espaço {slot + 1} será apagado para sempre.",
                    "Sim, apagar", () =>
                    {
                        SaveSystem.Delete(slot);
                        ShowPage(Page.Saves);
                    })),
                ("Voltar", () => ShowPage(Page.Saves)));
            RectTransform panel = MenuKit.Area(m_PageRoot, "Espaco", new Vector2(780f, -300f), new Vector2(1050f, 520f));
            SlotDetail(panel, slot);
            Footer(("ENTER", "SELECIONAR"), ("W/S", "NAVEGAR"), ("ESC", "VOLTAR"));
        }

        void AskConfirm(string title, string text, string yes, System.Action action)
        {
            m_ConfirmTitle = title;
            m_ConfirmText = text;
            m_ConfirmYes = yes;
            m_ConfirmAction = action;
            ShowPage(Page.Confirm);
        }

        // Confirmação: "Não" vem primeiro (e com o foco), para um Enter sem querer não apagar nada
        void BuildConfirm()
        {
            MenuKit.Veil(m_PageRoot, 0.3f);
            MenuKit.Heading(m_PageRoot, m_ConfirmTitle, new Vector2(96f, -84f)).color = k_DeathRed;
            TextMeshProUGUI text = MenuKit.Label("Texto", m_PageRoot, new Vector2(0f, 1f), new Vector2(102f, -222f),
                new Vector2(1200f, 40f), 26f, TextAlignmentOptions.TopLeft, MenuKit.Text, ItemFonts.Visor);
            text.rectTransform.pivot = new Vector2(0f, 1f);
            text.text = m_ConfirmText;
            System.Action action = m_ConfirmAction;
            Buttons(m_PageRoot, -330f, 0f,
                ("Não, voltar", () => ShowPage(Page.Slot)),
                (m_ConfirmYes, () => action?.Invoke()));
            Footer(("ENTER", "SELECIONAR"), ("W/S", "NAVEGAR"), ("ESC", "VOLTAR"));
        }

        // Novo jogo no espaço: ele fica vazio e o primeiro checkpoint grava nele; começa pela abertura
        void NewGame(int slot)
        {
            SaveSystem.BeginNewRun(slot);
            StartGame();
        }

        // Continuar: as faixas saem, a tela escurece e a run volta no checkpoint do save (sem a abertura)
        void ContinueSlot(int slot)
        {
            SaveData data = SaveSystem.Read(slot);
            if (data == null)
            {
                ShowPage(Page.Saves);
                return;
            }
            SaveSystem.UseSlot(slot);
            StartGame(() => RunCarry.LoadSave(data));
        }

        // Morte: volta ao último checkpoint do espaço da run
        void LoadCheckpoint()
        {
            m_Loading = true;
            UiSounds.Play(UiSounds.Whoosh, 0.55f, 0.9f);
            if (!SaveSystem.LoadCurrent())
            {
                m_Loading = false;
                Reload(true);
            }
        }

        // ---------- pausa ----------

        void BuildPause()
        {
            ItemUI.Fill("Escurecer", m_PageRoot, 0f, new Color(MenuKit.Dark.r, MenuKit.Dark.g, MenuKit.Dark.b, 0.45f));
            MenuKit.Veil(m_PageRoot, 0.3f);
            MenuKit.Heading(m_PageRoot, "PAUSADO", new Vector2(96f, -84f));
            Buttons(m_PageRoot, -330f, 0f,
                ("Continuar", Resume),
                ("Configurações", () => OpenSettings(Page.Pause)),
                ("Reiniciar run", () => Reload(true)),
                ("Menu principal", () => Reload(false)),
                ("Sair do jogo", Quit));

            RectTransform panel = MenuKit.Area(m_PageRoot, "Resumo", new Vector2(780f, -240f), new Vector2(1050f, 690f));
            Header(panel, "RESUMO DA RUN", new Vector2(40f, -30f));
            RunStats stats = RunStats.Instance;
            if (stats)
            {
                StatColumn(panel, new Vector2(40f, -90f), new[]
                {
                    ("Tempo de run", RunStats.FormatTime(stats.PlayTime)),
                    ("Salas limpas", stats.RoomsCleared.ToString()),
                    ("Chefes derrotados", stats.BossesDefeated.ToString()),
                    ("Abates", stats.Kills.ToString()),
                });
                StatColumn(panel, new Vector2(540f, -90f), new[]
                {
                    ("Multiplicador agora", $"{TimeManager.CurrentMultiplier:0.0}x"),
                    ("Maior multiplicador", $"{stats.MaxMultiplier:0.0}x"),
                    ("Dano causado", $"{stats.DamageDealt:0}"),
                    ("Cronitas ganhas", stats.CronitasEarned.ToString()),
                });
            }

            Header(panel, "ITENS", new Vector2(40f, -330f));
            ItemGrid(panel, new Vector2(40f, -380f));
            m_ItemTooltip = MenuKit.Label("Descricao", panel, new Vector2(0f, 0f), new Vector2(40f, 28f),
                new Vector2(970f, 96f), 22f, TextAlignmentOptions.BottomLeft, MenuKit.Text, ItemFonts.Regular);
            m_ItemTooltip.rectTransform.pivot = Vector2.zero;
            m_ItemTooltip.textWrappingMode = TextWrappingModes.Normal;
            m_ItemTooltip.text = "";

            Footer(("ENTER", "SELECIONAR"), ("W/S", "NAVEGAR"), ("ESC", "CONTINUAR"));
        }

        // Linhas de rótulo e valor (rótulo na fonte do visor, valor em pixel à direita)
        static void StatColumn(Transform panel, Vector2 position, (string Label, string Value)[] lines)
        {
            for (int i = 0; i < lines.Length; i++)
                StatRow(panel, position + new Vector2(0f, -i * 50f), lines[i].Label, lines[i].Value, 440f);
        }

        static (TextMeshProUGUI Label, TextMeshProUGUI Value) StatRow(Transform panel, Vector2 position, string label,
            string value, float width)
        {
            var topLeft = new Vector2(0f, 1f);
            TextMeshProUGUI caption = MenuKit.Label("Rotulo", panel, topLeft, position, new Vector2(width, 40f), 24f,
                TextAlignmentOptions.MidlineLeft, MenuKit.Muted, ItemFonts.Visor);
            caption.rectTransform.pivot = topLeft;
            caption.text = label;
            TextMeshProUGUI number = MenuKit.Label("Valor", panel, topLeft, position, new Vector2(width, 40f), 28f,
                TextAlignmentOptions.MidlineRight, MenuKit.Text, ItemFonts.Bold);
            number.rectTransform.pivot = topLeft;
            number.text = value;
            Image line = ItemUI.Panel("Separador", panel, topLeft, position + new Vector2(0f, -42f),
                new Vector2(width, 2f), new Color(1f, 1f, 1f, 0.06f));
            line.rectTransform.pivot = topLeft;
            return (caption, number);
        }

        // Ícones dos itens da run (célula de vidro, linha na cor da raridade e quantidade), 13 por linha
        void ItemGrid(Transform panel, Vector2 position)
        {
            PlayerStats player = PlayerStats.Instance;
            if (!player || player.Items.Count == 0)
            {
                TextMeshProUGUI none = MenuKit.Label("Vazio", panel, new Vector2(0f, 1f), position,
                    new Vector2(900f, 40f), 22f, TextAlignmentOptions.TopLeft, MenuKit.Muted, ItemFonts.Visor);
                none.rectTransform.pivot = new Vector2(0f, 1f);
                none.text = "Nenhum item ainda. Limpe uma arena para escolher cartas.";
                return;
            }

            const float cell = 64f, gap = 10f;
            const int perRow = 13;
            var topLeft = new Vector2(0f, 1f);
            for (int i = 0; i < player.Items.Count; i++)
            {
                PlayerStats.ItemStack stack = player.Items[i];
                if (!stack.Item)
                    continue;
                var at = position + new Vector2(i % perRow * (cell + gap), -(i / perRow) * (cell + gap));
                Image slot = ItemUI.Panel("Item_" + stack.Item.name, panel, topLeft, at, new Vector2(cell, cell),
                    new Color(1f, 1f, 1f, 0.05f));
                slot.rectTransform.pivot = topLeft;
                Color rarity = player.Catalog ? player.Catalog.ColorOf(stack.Item.Rarity) : Color.white;
                Image line = ItemUI.Panel("Raridade", slot.transform, new Vector2(0.5f, 0f), Vector2.zero,
                    new Vector2(cell, 3f), rarity);
                line.rectTransform.pivot = new Vector2(0.5f, 0f);
                Sprite icon = ItemArt.IconFor(stack.Item);
                if (icon)
                {
                    Image image = ItemUI.Fill("Icone", slot.transform, 6f, Color.white);
                    image.sprite = icon;
                    image.preserveAspect = true;
                }
                if (stack.Count > 1)
                {
                    TextMeshProUGUI count = MenuKit.Label("Quantidade", slot.transform, new Vector2(1f, 0f),
                        new Vector2(-4f, 4f), new Vector2(50f, 24f), 20f, TextAlignmentOptions.BottomRight, Color.white,
                        ItemFonts.Bold);
                    count.rectTransform.pivot = new Vector2(1f, 0f);
                    count.text = $"x{stack.Count}";
                }

                m_ItemCells.Add((slot.rectTransform, stack.Item, stack.Count));
            }
        }

        void UpdateItemTooltip()
        {
            if (!m_ItemTooltip)
                return;
            foreach ((RectTransform rect, ItemDefinition item, int count) in m_ItemCells)
            {
                if (!ItemUI.MouseOver(rect))
                    continue;
                PlayerStats player = PlayerStats.Instance;
                Color rarity = player && player.Catalog ? player.Catalog.ColorOf(item.Rarity) : Color.white;
                m_ItemTooltip.text = $"<color=#{ItemUI.Hex(rarity)}>{item.DisplayName}</color>  " +
                                     ItemUI.Describe(item, count).Replace("\n", "   ");
                return;
            }

            m_ItemTooltip.text = "";
        }

        // ---------- morte ----------

        // Relatório de falha: linhas de terminal com rótulo, pontos e o valor (que conta), digitadas uma a uma
        class DeathLine
        {
            public TextMeshProUGUI Text;
            public TextMeshProUGUI Value;
            public string Label;
            public float Target;
            public System.Func<float, string> Format;   // nulo: só o rótulo (o valor já vem em Fixed)
            public string Fixed;
            public Color ValueColor;
            public float Delay;
            public int Typed;
        }

        readonly List<DeathLine> m_DeathLines = new List<DeathLine>();
        readonly List<(TextMeshProUGUI Text, string Label, System.Action Action)> m_DeathOptions =
            new List<(TextMeshProUGUI, string, System.Action)>();
        int m_DeathSelected;
        float m_DeathOptionsAt;

        const float k_DeathCps = 55f;
        const float k_DeathValueColumn = 760f;

        void BuildDeath()
        {
            ItemUI.Fill("Preto", m_PageRoot, 0f, Color.black);
            var topLeft = new Vector2(0f, 1f);
            TextMeshProUGUI title = MenuKit.Label("Titulo", m_PageRoot, topLeft, new Vector2(110f, -80f),
                new Vector2(1700f, 70f), 52f, TextAlignmentOptions.TopLeft, k_DeathRed, ItemFonts.VisorWide);
            title.rectTransform.pivot = topLeft;
            title.characterSpacing = 6f;
            title.text = "ÍCARO-9 // RELATÓRIO DE FALHA";

            bool checkpoint = SaveSystem.CurrentHasSave;
            string cause = string.IsNullOrEmpty(DeathSequence.KillerName) ? "DESCONHECIDA" : DeathSequence.KillerName.ToUpperInvariant();
            float delay = 0.25f;
            AddDeathLine("CAUSA", 0f, null, cause, k_DeathRed, ref delay);
            AddDeathLine("ÚLTIMO CHECKPOINT", 0f, null, checkpoint ? "DISPONÍVEL" : "NENHUM: ITENS E CRONITAS PERDIDOS",
                checkpoint ? MenuKit.Accent : new Color(1f, 0.7f, 0.3f), ref delay);
            delay += 0.15f;
            RunStats stats = RunStats.Instance;
            if (stats)
            {
                AddDeathLine("TEMPO DE RUN", stats.PlayTime, RunStats.FormatTime, null, MenuKit.Text, ref delay);
                AddDeathLine("SALAS LIMPAS", stats.RoomsCleared, v => $"{v:0}", null, MenuKit.Text, ref delay);
                AddDeathLine("CHEFES DERROTADOS", stats.BossesDefeated, v => $"{v:0}", null, MenuKit.Text, ref delay);
                AddDeathLine("ABATES", stats.Kills, v => $"{v:0}", null, MenuKit.Text, ref delay);
                AddDeathLine("MAIOR MULTIPLICADOR", stats.MaxMultiplier, v => $"{v:0.0}X", null, MenuKit.Text, ref delay);
                AddDeathLine("DANO CAUSADO", stats.DamageDealt, v => $"{v:0}", null, MenuKit.Text, ref delay);
                AddDeathLine("DANO RECEBIDO", stats.DamageTaken, v => $"{v:0}", null, MenuKit.Text, ref delay);
                AddDeathLine("CRONITAS GANHAS", stats.CronitasEarned, v => $"{v:0}", null, MenuKit.Text, ref delay);
                AddDeathLine("ITENS", stats.ItemsCollected, v => $"{v:0}", null, MenuKit.Text, ref delay);
            }

            // Comandos
            m_DeathOptionsAt = delay + 0.2f;
            var options = new List<(string, System.Action)>();
            if (checkpoint)
                options.Add(("REINICIAR DO CHECKPOINT", LoadCheckpoint));
            options.Add((checkpoint ? "RECOMEÇAR DO INÍCIO" : "RECOMEÇAR", () => Reload(true)));
            options.Add(("MENU PRINCIPAL", () => Reload(false)));
            options.Add(("SAIR DO JOGO", Quit));
            float y = -190f - m_DeathLines.Count * 46f - 40f;
            for (int i = 0; i < options.Count; i++)
            {
                TextMeshProUGUI text = MenuKit.Label("Comando", m_PageRoot, topLeft, new Vector2(110f, y - i * 54f),
                    new Vector2(900f, 48f), 34f, TextAlignmentOptions.MidlineLeft, MenuKit.Text, ItemFonts.Bold);
                text.rectTransform.pivot = topLeft;
                text.text = "";
                m_DeathOptions.Add((text, options[i].Item1, options[i].Item2));
            }
            m_DeathSelected = 0;
            Footer(("R", "REINICIAR"), ("ENTER", "EXECUTAR"), ("W/S", "NAVEGAR"));
        }

        void AddDeathLine(string label, float target, System.Func<float, string> format, string fixedValue, Color color,
            ref float delay)
        {
            var topLeft = new Vector2(0f, 1f);
            TextMeshProUGUI text = MenuKit.Label("Linha", m_PageRoot, topLeft, new Vector2(110f, -190f - m_DeathLines.Count * 46f),
                new Vector2(1600f, 42f), 30f, TextAlignmentOptions.TopLeft, MenuKit.Muted, ItemFonts.Bold);
            text.rectTransform.pivot = topLeft;
            text.text = "";
            TextMeshProUGUI value = MenuKit.Label("Valor", m_PageRoot, topLeft,
                new Vector2(110f + k_DeathValueColumn, -190f - m_DeathLines.Count * 46f), new Vector2(900f, 42f), 30f,
                TextAlignmentOptions.TopLeft, color, ItemFonts.Bold);
            value.rectTransform.pivot = topLeft;
            value.text = "";
            var line = new DeathLine
            {
                Text = text, Value = value, Label = label, Target = target, Format = format, Fixed = fixedValue, ValueColor = color,
                Delay = delay,
            };
            m_DeathLines.Add(line);
            delay += label.Length / k_DeathCps + 0.12f;
        }

        // Linhas digitadas com tique, valores contando, depois os comandos; W/S, Enter e o mouse
        void UpdateDeathTerminal()
        {
            foreach (DeathLine line in m_DeathLines)
            {
                float t = m_PageAge - line.Delay;
                if (t < 0f)
                    continue;
                string head = line.Label;
                int count = Mathf.Min(head.Length, Mathf.FloorToInt(t * k_DeathCps));
                if (count > line.Typed)
                {
                    if (head[count - 1] != ' ')
                        UiSounds.Play(UiSounds.Hover, 0.25f, head[count - 1] == '.' ? 1.6f : 1.25f);
                    if (count == head.Length)
                        UiSounds.Play(UiSounds.Click, 0.35f, 1.4f);
                    line.Typed = count;
                }

                string value = "";
                if (count >= head.Length)
                {
                    float c = Mathf.Clamp01((t - head.Length / k_DeathCps) / 0.4f);
                    c = 1f - (1f - c) * (1f - c);
                    value = line.Format != null ? line.Format(line.Target * c) : line.Fixed;
                }
                line.Text.text = head.Substring(0, count) + (count < head.Length ? "_" : "");
                line.Value.text = value;
                line.Value.color = line.ValueColor;
            }

            bool ready = m_PageAge >= m_DeathOptionsAt;
            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;
            int count2 = m_DeathOptions.Count;
            if (ready && count2 > 0 && !m_Loading)
            {
                if (keyboard != null && (keyboard.wKey.wasPressedThisFrame || keyboard.upArrowKey.wasPressedThisFrame))
                {
                    m_DeathSelected = (m_DeathSelected + count2 - 1) % count2;
                    UiSounds.Play(UiSounds.Hover, 0.5f);
                }
                if (keyboard != null && (keyboard.sKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame))
                {
                    m_DeathSelected = (m_DeathSelected + 1) % count2;
                    UiSounds.Play(UiSounds.Hover, 0.5f);
                }

                bool clicked = false;
                if (mouse != null)
                {
                    Vector2 point = mouse.position.ReadValue();
                    for (int i = 0; i < count2; i++)
                    {
                        if (!RectTransformUtility.RectangleContainsScreenPoint(m_DeathOptions[i].Text.rectTransform, point))
                            continue;
                        if (m_DeathSelected != i && mouse.delta.ReadValue().sqrMagnitude > 0.01f)
                        {
                            m_DeathSelected = i;
                            UiSounds.Play(UiSounds.Hover, 0.5f);
                        }
                        clicked |= mouse.leftButton.wasPressedThisFrame && m_DeathSelected == i;
                    }
                }

                if (clicked || keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame))
                {
                    UiSounds.Play(UiSounds.Confirm, 0.6f);
                    m_DeathOptions[m_DeathSelected].Action?.Invoke();
                    return;
                }
            }

            for (int i = 0; i < count2; i++)
            {
                float t = m_PageAge - m_DeathOptionsAt - i * 0.07f;
                (TextMeshProUGUI text, string label, _) = m_DeathOptions[i];
                if (t < 0f)
                {
                    text.text = "";
                    continue;
                }
                bool selected = i == m_DeathSelected;
                bool cursor = selected && Mathf.Repeat(Time.unscaledTime * 2.5f, 1f) < 0.5f;
                text.text = (selected ? "> " : "  ") + label + (cursor ? "_" : "");
                text.color = selected ? MenuKit.Accent : MenuKit.Muted;
            }
        }

        // R: volta ao checkpoint na hora (sem checkpoint, recomeça a run)
        void QuickRestart()
        {
            UiSounds.Play(UiSounds.Confirm, 0.6f);
            if (SaveSystem.CurrentHasSave)
            {
                if (m_Page == Page.None)
                    ShowDeath();
                LoadCheckpoint();
            }
            else
                Reload(true);
        }

        // ---------- créditos ----------

        void BuildCredits()
        {
            if (m_ReturnPage != Page.Title)
                ItemUI.Fill("Escurecer", m_PageRoot, 0f, new Color(MenuKit.Dark.r, MenuKit.Dark.g, MenuKit.Dark.b, 0.45f));
            else
                ItemUI.Fill("Escurecer", m_PageRoot, 0f, new Color(MenuKit.Dark.r, MenuKit.Dark.g, MenuKit.Dark.b, 0.37f));
            MenuKit.Veil(m_PageRoot, 0.3f);
            MenuKit.Heading(m_PageRoot, "CRÉDITOS", new Vector2(96f, -84f));

            RectTransform panel = MenuKit.Area(m_PageRoot, "Lista", new Vector2(660f, -240f), new Vector2(1170f, 690f));
            Header(panel, "ÍCARO", new Vector2(40f, -30f));
            TextMeshProUGUI text = MenuKit.Label("Texto", panel, new Vector2(0f, 1f), new Vector2(40f, -96f),
                new Vector2(1090f, 560f), 26f, TextAlignmentOptions.TopLeft, MenuKit.Text, ItemFonts.Visor);
            text.rectTransform.pivot = new Vector2(0f, 1f);
            text.textWrappingMode = TextWrappingModes.Normal;
            text.lineSpacing = 18f;
            text.text =
                "Base: Unity FPS Microgame\n" +
                "Menus: visual de Luciano\n" +
                "Chefes: Ultimate Monsters Pack, de Quaternius (CC BY 4.0)\n" +
                "Nave Dédalo: SPACESHIP - CARGO, de Keremz (CC BY 4.0)\n" +
                "Texturas e céu: Poly Haven (CC0)\n" +
                "Sons de combate: Kenney (CC0)\n" +
                "Fontes: Kenney Future e Pixel Operator (CC0), BLANGKON\n" +
                "Música: composta em código para o jogo\n\n" +
                "<color=#8C98A6>Lista completa em Assets/Icaro/CREDITOS.md</color>";

            m_Kit.Strip(m_PageRoot, "Voltar", -870f, () => ShowPage(m_ReturnPage), 0.05f, 430f, 560f);
            Footer(("ENTER", "VOLTAR"), ("ESC", "VOLTAR"));
        }

        // ---------- recomeçar e sair ----------

        static void Reload(bool skipTitle)
        {
            SkipTitleOnce = skipTitle;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            MenuBackdropFx.Target = 0f;
            Scene scene = SceneManager.GetActiveScene();
            // A run trocou de cena por um portal: recomeçar (ou o menu) volta para a cena onde ela começou
            string home = RunCarry.TakeHomeScene(scene.path);
            if (home != scene.path)
            {
                RunCarry.LoadScene(home);
                return;
            }
#if UNITY_EDITOR
            // No Editor a cena pode não estar nas Build Settings
            if (scene.buildIndex < 0)
            {
                UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path,
                    new LoadSceneParameters(LoadSceneMode.Single));
                return;
            }
#endif
            SceneManager.LoadScene(scene.buildIndex);
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
