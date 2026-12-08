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
using UnityEngine.Video;

namespace Icaro
{
    [DefaultExecutionOrder(-200)]
    public class GameMenus : MonoBehaviour
    {
        public static GameMenus Instance { get; private set; }

        public static bool SkipTitleOnce;

        enum Page { None, Title, Pause, Death, Settings, Credits }

        const float k_DeathScreenDelay = 1.6f;

        Canvas m_Canvas;
        RectTransform m_Layer;
        readonly MenuKit m_Kit = new MenuKit();
        SettingsMenu m_Settings;
        Page m_Page = Page.None;
        Page m_ReturnPage;
        TextMeshProUGUI m_Fps;
        float m_FpsSmoothed = 60f;
        ColorAdjustments m_Exposure;
        bool m_Dead;
        float m_DeathTime;
        
        RenderTexture m_VideoTexture; 

        public bool IsOpen => m_Page != Page.None;

        public static void EnsureExists()
        {
            if (!Instance)
                new GameObject("Menus").AddComponent<GameMenus>();
        }

        void Awake()
        {
            Instance = this;

            m_VideoTexture = new RenderTexture(1920, 1080, 0);

            var flow = FindAnyObjectByType<GameFlowManager>();
            if (flow) flow.enabled = false;
            
            var menu = FindAnyObjectByType<InGameMenuManager>(FindObjectsInactive.Include);
            if (menu)
            {
                if (menu.MenuRoot) menu.MenuRoot.SetActive(false);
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
            
            if (m_VideoTexture != null) m_VideoTexture.Release();
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            GameSettings.Apply();
            bool debugStart = PlayerPrefs.HasKey(ViaDebugTeleport.StartBiomeKey) ||
                              PlayerPrefs.HasKey(ViaDebugTeleport.StartRoomKey);
            if (SkipTitleOnce || debugStart) SkipTitleOnce = false;
            else ShowTitle();
        }

        void Update()
        {
            UpdateFps();

            if (m_Dead && m_Page == Page.None && Time.unscaledTime >= m_DeathTime)
                ShowDeath();

            if (m_Page == Page.None)
            {
                UpdateGameplay();
                return;
            }

            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (m_Page == Page.Settings)
            {
                m_Settings.Tick();
                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                if (m_Page == Page.Pause) { Resume(); return; }
                if (m_Page == Page.Credits) { ShowPage(m_ReturnPage); return; }
            }

            m_Kit.Tick();
        }

        void UpdateGameplay()
        {
            if (m_Dead || OtherOverlayOpen()) return;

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
            WeaponSpriteTuner.IsOpen;

        void UpdateFps()
        {
            bool show = GameSettings.ShowFps;
            if (m_Fps.gameObject.activeSelf != show) m_Fps.gameObject.SetActive(show);
            if (!show) return;
            float dt = Mathf.Max(0.0001f, Time.unscaledDeltaTime);
            m_FpsSmoothed = Mathf.Lerp(m_FpsSmoothed, 1f / dt, 0.05f);
            m_Fps.text = $"{m_FpsSmoothed:0} FPS";
        }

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
            if (weapons) weapons.DefaultFov = GameSettings.FieldOfView;

            if (m_Exposure) m_Exposure.postExposure.Override(GameSettings.Brightness);
        }

        void ShowPage(Page page)
        {
            ClearPage();
            m_Page = page;
            SetHudVisible(page == Page.None);

            switch (page)
            {
                case Page.Title: BuildTitle(); break;
                case Page.Pause: BuildPause(); break;
                case Page.Death: BuildDeath(); break;
                case Page.Credits: BuildCredits(); break;
                case Page.Settings:
                    m_Settings = new SettingsMenu();
                    m_Settings.Build(m_Layer, () => ShowPage(m_ReturnPage));
                    break;
            }
        }

        void ClearPage()
        {
            m_Kit.Clear();
            if (m_Settings != null)
            {
                m_Settings.Destroy();
                m_Settings = null;
            }
            for (int i = m_Layer.childCount - 1; i >= 0; i--)
            {
                Transform child = m_Layer.GetChild(i);
                if (child != m_Fps.transform) Destroy(child.gameObject);
            }
        }

        void ShowTitle() => ShowPage(Page.Title);
        void ShowPause() { AudioListener.pause = true; ShowPage(Page.Pause); }
        void ShowDeath() { AudioListener.pause = false; ShowPage(Page.Death); }

        void OpenSettings(Page returnTo)
        {
            m_ReturnPage = returnTo;
            ShowPage(Page.Settings);
        }

        void Resume()
        {
            ClearPage();
            m_Page = Page.None;
            SetHudVisible(true);
            AudioListener.pause = false;
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        void SetHudVisible(bool visible)
        {
            Canvas[] allCanvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (Canvas c in allCanvases)
            {
                if (c == m_Canvas || c.transform.IsChildOf(transform)) continue;
                c.enabled = visible;
            }
        }

        void OnPlayerDeath(PlayerDeathEvent evt)
        {
            m_Dead = true;
            m_DeathTime = Time.unscaledTime + k_DeathScreenDelay;
        }

        // Vídeo de fundo em tela cheia, lido direto da pasta StreamingAssets
        void VideoBackground(string file, float alpha)
        {
            GameObject videoObj = new GameObject("FundoVideo");
            videoObj.transform.SetParent(m_Layer, false);

            RectTransform rt = videoObj.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.sizeDelta = Vector2.zero;

            RawImage rawImage = videoObj.AddComponent<RawImage>();
            rawImage.color = new Color(1f, 1f, 1f, alpha);

            VideoPlayer vp = videoObj.AddComponent<VideoPlayer>();
            vp.playOnAwake = true;
            vp.isLooping = true;
            vp.audioOutputMode = VideoAudioOutputMode.None;
            vp.renderMode = VideoRenderMode.RenderTexture;
            vp.targetTexture = m_VideoTexture;
            vp.source = VideoSource.Url;
            vp.url = System.IO.Path.Combine(Application.streamingAssetsPath, file);

            rawImage.texture = m_VideoTexture;
            vp.Play();
        }

        // Menu principal no mesmo estilo da pausa (PauseScreen.CreateTitle), com o vídeo de fundo
        private void BuildTitle()
        {
            VideoBackground("bg_title.webm", 1f);
            PauseScreen.CreateTitle(m_Layer, m_Kit,
                ("Jogar", Resume),
                ("Configurações", () => OpenSettings(Page.Title)),
                ("Créditos", () =>
                {
                    m_ReturnPage = Page.Title;
                    ShowPage(Page.Credits);
                }),
                ("Sair", Quit)
            );
        }

        // Menu de pausa próprio (PauseScreen): fonte RE, placas azul-escuras (MenuStyle), resumo da run à direita
        private void BuildPause()
        {
            PauseScreen.Create(m_Layer, m_Kit,
                ("Continuar", Resume),
                ("Configurações", () => OpenSettings(Page.Pause)),
                ("Reiniciar run", () => Reload(true)),
                ("Menu principal", () => Reload(false)),
                ("Sair do jogo", Quit)
            );
        }

        // Tela de morte própria (DeathScreen): fonte RE, fundo vermelho e botões com atalho no canto inferior esquerdo
        private void BuildDeath()
        {
            DeathScreen.Create(m_Layer, m_Kit,
                restart: () => Reload(true),
                menu: () => Reload(false),
                quit: Quit);
        }

        // Créditos no estilo dos menus (CreditsScreen)
        void BuildCredits()
        {
            CreditsScreen.Create(m_Layer, m_Kit, () => ShowPage(m_ReturnPage));
        }

        static void Reload(bool skipTitle)
        {
            SkipTitleOnce = skipTitle;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            Scene scene = SceneManager.GetActiveScene();
#if UNITY_EDITOR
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