using System;
using Unity.FPS.Game;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Icaro
{
    // Configurações do jogador, salvas entre sessões (PlayerPrefs, prefixo "Icaro.Config."). Apply aplica o que é
    // global (volume, qualidade, tela, VSync, limite de FPS, escala de renderização, sombras) e avisa Changed; o que é
    // da cena (sensibilidade, FOV, brilho, música, mira assistida, efeitos de tempo) o GameMenus aplica ao receber o
    // aviso, e os sistemas leem os valores direto (números de dano, marcador de acerto, setas de ameaça, teclas).
    // As escalas de renderização e as sombras mexem numa cópia do pipeline URP feita em jogo, nunca no asset.
    public static class GameSettings
    {
        const string k_Prefix = "Icaro.Config.";
        const string k_Bindings = k_Prefix + "Teclas";

        // ---------- Jogo ----------
        public static bool AimAssist = true;
        public static float AimAssistIntensity = 1f;
        public static bool DamageNumbers = true;
        public static bool HitMarker = true;
        public static bool ThreatIndicators = true;
        public static bool ShowFps;
        public static float EnemyHighlight = 0.7f; // contorno, névoa e brilho dos inimigos (EnemyHighlightSettings), 0 a 1

        public static bool CameraShakeOn
        {
            get => CameraShake.Enabled;
            set => CameraShake.Enabled = value;
        }

        // ---------- Mira (aba própria; CrosshairGraphic desenha) ----------
        public static int CrosshairStyle;            // CrosshairShape
        public static int CrosshairColor;            // índice em CrosshairColors
        public static float CrosshairOpacity = 0.85f;
        public static int CrosshairLength = 6;       // medidas em pixels de 1080p
        public static int CrosshairThickness = 2;
        public static int CrosshairGap = 4;
        public static bool CrosshairDot = true;
        public static int CrosshairDotSize = 4;
        public static int CrosshairOutline = 1;
        public static bool CrosshairTargetTint = true; // detecção de inimigos: âmbar com alvo na zona ou sob a mira

        public static readonly string[] CrosshairStyles =
            { "Colchetes do Ícaro", "Cruz", "Cruz em T", "Círculo", "Só o ponto" };
        public static readonly string[] CrosshairColorNames =
            { "Gelo", "Branco", "Ciano", "Verde", "Amarelo", "Magenta", "Vermelho" };
        public static readonly Color[] CrosshairColors =
        {
            new Color(0.85f, 0.95f, 1f), Color.white, new Color(0.45f, 0.9f, 1f), new Color(0.35f, 1f, 0.45f),
            new Color(1f, 0.92f, 0.3f), new Color(1f, 0.35f, 0.9f), new Color(1f, 0.3f, 0.3f),
        };

        public static CrosshairParams Crosshair => new CrosshairParams
        {
            Shape = (CrosshairShape)Mathf.Clamp(CrosshairStyle, 0, CrosshairStyles.Length - 1),
            Length = CrosshairLength, Thickness = CrosshairThickness, Gap = CrosshairGap, Dot = CrosshairDot,
            DotSize = CrosshairDotSize, Outline = CrosshairOutline,
        };

        public static Color CrosshairTint
        {
            get
            {
                Color color = CrosshairColors[Mathf.Clamp(CrosshairColor, 0, CrosshairColors.Length - 1)];
                color.a = Mathf.Clamp01(CrosshairOpacity);
                return color;
            }
        }

        // ---------- Vídeo ----------
        public static int ScreenMode;          // 0 tela cheia, 1 janela sem borda, 2 janela
        public static int ResolutionIndex = -1; // -1 = a atual
        public static int Quality = -1;         // -1 = a do projeto
        public static bool VSync = true;
        public static int FpsLimit = 1;         // índice em FpsLimits
        public static float RenderScale = 1f;
        // Pixelização da tela inteira (teste pedido pelo usuário em 2026-11-18): índice em PixelationLevels
        public static int Pixelation = 2;
        public static readonly string[] PixelationLevels = { "Desligada", "2 px", "4 px" };
        static readonly int[] k_PixelSizes = { 1, 2, 4 };
        public static int PixelSize => k_PixelSizes[Mathf.Clamp(Pixelation, 0, k_PixelSizes.Length - 1)];
        public static int Shadows = 3;          // 0 desligadas, 1 baixa, 2 média, 3 alta
        public static float Brightness;         // exposição, -1 a +1
        public static float FieldOfView = 70f;
        public const float MinFieldOfView = 60f, MaxFieldOfView = 90f;   // teto pedido pelo usuário (2026-10-31)
        public static float ScreenEffects = 1f; // vinheta e aberração do multiplicador, 0 a 1

        public static readonly int[] FpsLimits = { 30, 60, 120, 144, 240, -1 };
        public static readonly string[] ScreenModes = { "Tela cheia", "Janela sem borda", "Janela" };
        public static readonly string[] ShadowLevels = { "Desligadas", "Baixas", "Médias", "Altas" };
        static readonly float[] k_ShadowDistances = { 0f, 35f, 70f, 120f };

        // ---------- Áudio ----------
        public static float MasterVolume = 0.8f;
        public static float MusicVolume = 1f;

        // ---------- Controles ----------
        public static float MouseSensitivity = 1f;
        public static bool InvertY;
        // Agachar segurando a tecla (ligado) ou alternando a cada toque (desligado, como no Microgame); PlayerSlide aplica
        public static bool CrouchHold;
        public static Key DashKey = Key.F;
        public static Key ShopKey = Key.G;
        public static Key Ability1Key = Key.Z;
        public static Key Ability2Key = Key.X;

        // Ações do Microgame que podem ter a tecla trocada (nome mostrado, caminho da ação)
        public static readonly (string Label, string Action)[] RebindableActions =
        {
            ("Atirar", "Player/Fire"),
            ("Mirar", "Player/Aim"),
            ("Pular", "Player/Jump"),
            ("Correr", "Player/Sprint"),
            ("Agachar", "Player/Crouch"),
            ("Recarregar", "Player/Reload"),
        };

        public static event Action Changed;

        static bool s_Loaded;
        static RenderPipelineAsset s_OriginalPipeline;
        static UniversalRenderPipelineAsset s_RuntimePipeline;
        static UpscalingFilterSelection s_DefaultUpscaling;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Initialize()
        {
            // Play sem recarregar o domínio: estes valores sobrevivem entre um Play e outro
            s_Loaded = false;
            s_RuntimePipeline = null;
            Application.quitting -= RestorePipeline;
            Application.quitting += RestorePipeline;
            Load();
            Apply();
        }

        public static void Load()
        {
            s_Loaded = true;
            AimAssist = GetBool("MiraAssistida", AimAssist);
            AimAssistIntensity = PlayerPrefs.GetFloat(k_Prefix + "MiraIntensidade", AimAssistIntensity);
            DamageNumbers = GetBool("NumerosDano", DamageNumbers);
            HitMarker = GetBool("MarcadorAcerto", HitMarker);
            ThreatIndicators = GetBool("SetasAmeaca", ThreatIndicators);
            ShowFps = GetBool("MostrarFps", ShowFps);
            EnemyHighlight = PlayerPrefs.GetFloat(k_Prefix + "DestaqueInimigos", EnemyHighlight);

            CrosshairStyle = PlayerPrefs.GetInt(k_Prefix + "MiraEstilo", CrosshairStyle);
            CrosshairColor = PlayerPrefs.GetInt(k_Prefix + "MiraCor", CrosshairColor);
            CrosshairOpacity = PlayerPrefs.GetFloat(k_Prefix + "MiraOpacidade", CrosshairOpacity);
            CrosshairLength = PlayerPrefs.GetInt(k_Prefix + "MiraComprimento", CrosshairLength);
            CrosshairThickness = PlayerPrefs.GetInt(k_Prefix + "MiraEspessura", CrosshairThickness);
            CrosshairGap = PlayerPrefs.GetInt(k_Prefix + "MiraEspaco", CrosshairGap);
            CrosshairDot = GetBool("MiraPonto", CrosshairDot);
            CrosshairDotSize = PlayerPrefs.GetInt(k_Prefix + "MiraTamanhoPonto", CrosshairDotSize);
            CrosshairOutline = PlayerPrefs.GetInt(k_Prefix + "MiraContorno", CrosshairOutline);
            CrosshairTargetTint = GetBool("MiraCorAlvo", CrosshairTargetTint);

            ScreenMode = PlayerPrefs.GetInt(k_Prefix + "ModoTela", ScreenMode);
            ResolutionIndex = PlayerPrefs.GetInt(k_Prefix + "Resolucao", ResolutionIndex);
            Quality = PlayerPrefs.GetInt(k_Prefix + "Qualidade", Quality);
            VSync = GetBool("VSync", VSync);
            FpsLimit = PlayerPrefs.GetInt(k_Prefix + "LimiteFps", FpsLimit);
            RenderScale = PlayerPrefs.GetFloat(k_Prefix + "EscalaRender", RenderScale);
            Pixelation = PlayerPrefs.GetInt(k_Prefix + "PixelizacaoTela", Pixelation);
            Shadows = PlayerPrefs.GetInt(k_Prefix + "Sombras", Shadows);
            Brightness = PlayerPrefs.GetFloat(k_Prefix + "Brilho", Brightness);
            FieldOfView = Mathf.Clamp(PlayerPrefs.GetFloat(k_Prefix + "Fov", FieldOfView), MinFieldOfView, MaxFieldOfView);
            ScreenEffects = PlayerPrefs.GetFloat(k_Prefix + "EfeitosTela", ScreenEffects);

            MasterVolume = PlayerPrefs.GetFloat(k_Prefix + "VolumeGeral", MasterVolume);
            MusicVolume = PlayerPrefs.GetFloat(k_Prefix + "VolumeMusica", MusicVolume);

            MouseSensitivity = PlayerPrefs.GetFloat(k_Prefix + "Sensibilidade", MouseSensitivity);
            InvertY = GetBool("InverterY", InvertY);
            CrouchHold = GetBool("AgacharSegurando", CrouchHold);
            DashKey = (Key)PlayerPrefs.GetInt(k_Prefix + "TeclaDash", (int)DashKey);
            ShopKey = (Key)PlayerPrefs.GetInt(k_Prefix + "TeclaLoja", (int)ShopKey);
            Ability1Key = (Key)PlayerPrefs.GetInt(k_Prefix + "TeclaHabilidade1", (int)Ability1Key);
            Ability2Key = (Key)PlayerPrefs.GetInt(k_Prefix + "TeclaHabilidade2", (int)Ability2Key);

            string bindings = PlayerPrefs.GetString(k_Bindings, "");
            if (!string.IsNullOrEmpty(bindings) && InputSystem.actions)
                InputSystem.actions.LoadBindingOverridesFromJson(bindings);
        }

        public static void Save()
        {
            SetBool("MiraAssistida", AimAssist);
            PlayerPrefs.SetFloat(k_Prefix + "MiraIntensidade", AimAssistIntensity);
            SetBool("NumerosDano", DamageNumbers);
            SetBool("MarcadorAcerto", HitMarker);
            SetBool("SetasAmeaca", ThreatIndicators);
            SetBool("MostrarFps", ShowFps);
            PlayerPrefs.SetFloat(k_Prefix + "DestaqueInimigos", EnemyHighlight);

            PlayerPrefs.SetInt(k_Prefix + "MiraEstilo", CrosshairStyle);
            PlayerPrefs.SetInt(k_Prefix + "MiraCor", CrosshairColor);
            PlayerPrefs.SetFloat(k_Prefix + "MiraOpacidade", CrosshairOpacity);
            PlayerPrefs.SetInt(k_Prefix + "MiraComprimento", CrosshairLength);
            PlayerPrefs.SetInt(k_Prefix + "MiraEspessura", CrosshairThickness);
            PlayerPrefs.SetInt(k_Prefix + "MiraEspaco", CrosshairGap);
            SetBool("MiraPonto", CrosshairDot);
            PlayerPrefs.SetInt(k_Prefix + "MiraTamanhoPonto", CrosshairDotSize);
            PlayerPrefs.SetInt(k_Prefix + "MiraContorno", CrosshairOutline);
            SetBool("MiraCorAlvo", CrosshairTargetTint);

            PlayerPrefs.SetInt(k_Prefix + "ModoTela", ScreenMode);
            PlayerPrefs.SetInt(k_Prefix + "Resolucao", ResolutionIndex);
            PlayerPrefs.SetInt(k_Prefix + "Qualidade", Quality);
            SetBool("VSync", VSync);
            PlayerPrefs.SetInt(k_Prefix + "LimiteFps", FpsLimit);
            PlayerPrefs.SetFloat(k_Prefix + "EscalaRender", RenderScale);
            PlayerPrefs.SetInt(k_Prefix + "PixelizacaoTela", Pixelation);
            PlayerPrefs.SetInt(k_Prefix + "Sombras", Shadows);
            PlayerPrefs.SetFloat(k_Prefix + "Brilho", Brightness);
            PlayerPrefs.SetFloat(k_Prefix + "Fov", FieldOfView);
            PlayerPrefs.SetFloat(k_Prefix + "EfeitosTela", ScreenEffects);

            PlayerPrefs.SetFloat(k_Prefix + "VolumeGeral", MasterVolume);
            PlayerPrefs.SetFloat(k_Prefix + "VolumeMusica", MusicVolume);

            PlayerPrefs.SetFloat(k_Prefix + "Sensibilidade", MouseSensitivity);
            SetBool("InverterY", InvertY);
            SetBool("AgacharSegurando", CrouchHold);
            PlayerPrefs.SetInt(k_Prefix + "TeclaDash", (int)DashKey);
            PlayerPrefs.SetInt(k_Prefix + "TeclaLoja", (int)ShopKey);
            PlayerPrefs.SetInt(k_Prefix + "TeclaHabilidade1", (int)Ability1Key);
            PlayerPrefs.SetInt(k_Prefix + "TeclaHabilidade2", (int)Ability2Key);
            if (InputSystem.actions)
                PlayerPrefs.SetString(k_Bindings, InputSystem.actions.SaveBindingOverridesAsJson());
            PlayerPrefs.Save();
        }

        // Aplica o que é global e avisa quem cuida do resto
        public static void Apply()
        {
            if (!s_Loaded)
                Load();

            // O AudioUtility do Microgame precisa do AudioManager da cena (antes da cena carregar, ainda não existe)
            if (UnityEngine.Object.FindAnyObjectByType<AudioManager>())
                AudioUtility.SetMasterVolume(MasterVolume);

            if (Quality >= 0 && Quality < QualitySettings.names.Length && QualitySettings.GetQualityLevel() != Quality)
                QualitySettings.SetQualityLevel(Quality, true);

            QualitySettings.vSyncCount = VSync ? 1 : 0;
            int limit = FpsLimits[Mathf.Clamp(FpsLimit, 0, FpsLimits.Length - 1)];
            Application.targetFrameRate = VSync ? -1 : limit;

#if !UNITY_EDITOR
            ApplyScreen();
#endif
            ApplyPipeline();
            // O céu não tem mais pixelização própria (a da tela inteira cobre tudo)
            Shader.SetGlobalFloat("_IcaroSkyPixel", 1f);
            Changed?.Invoke();
        }

        // Muda e salva: atalho para os controles do menu
        public static void Commit()
        {
            Save();
            Apply();
        }

        public static void ResetBindings()
        {
            if (InputSystem.actions)
                InputSystem.actions.RemoveAllBindingOverrides();
            DashKey = Key.F;
            ShopKey = Key.G;
            Ability1Key = Key.Z;
            Ability2Key = Key.X;
            Commit();
        }

        // Volta uma aba das configurações aos valores de fábrica (0 Jogo, 1 Mira, 2 Vídeo, 3 Áudio, 4 Controles) e salva
        public static void ResetTab(int tab)
        {
            switch (tab)
            {
                case 0:
                    AimAssist = true;
                    AimAssistIntensity = 1f;
                    DamageNumbers = true;
                    HitMarker = true;
                    CameraShakeOn = true;
                    ThreatIndicators = true;
                    ShowFps = false;
                    EnemyHighlight = 0.7f;
                    break;
                case 1:
                    CrosshairStyle = 0;
                    CrosshairColor = 0;
                    CrosshairOpacity = 0.85f;
                    CrosshairLength = 6;
                    CrosshairThickness = 2;
                    CrosshairGap = 4;
                    CrosshairDot = true;
                    CrosshairDotSize = 4;
                    CrosshairOutline = 1;
                    CrosshairTargetTint = true;
                    break;
                case 2:
                    ScreenMode = 0;
                    ResolutionIndex = -1;
                    Quality = -1;
                    VSync = true;
                    FpsLimit = 1;
                    RenderScale = 1f;
                    Pixelation = 2;
                    Shadows = 3;
                    Brightness = 0f;
                    FieldOfView = 70f;
                    ScreenEffects = 1f;
                    break;
                case 3:
                    MasterVolume = 0.8f;
                    MusicVolume = 1f;
                    break;
                default:
                    MouseSensitivity = 1f;
                    InvertY = false;
                    CrouchHold = false;
                    ResetBindings();
                    return;
            }

            Commit();
        }

        public static Resolution[] Resolutions => Screen.resolutions;

        static void ApplyScreen()
        {
            FullScreenMode mode = ScreenMode switch
            {
                0 => FullScreenMode.ExclusiveFullScreen,
                1 => FullScreenMode.FullScreenWindow,
                _ => FullScreenMode.Windowed,
            };
            Resolution[] resolutions = Screen.resolutions;
            if (ResolutionIndex >= 0 && ResolutionIndex < resolutions.Length)
            {
                Resolution r = resolutions[ResolutionIndex];
                Screen.SetResolution(r.width, r.height, mode, r.refreshRateRatio);
            }
            else
            {
                Screen.fullScreenMode = mode;
            }
        }

        // Escala de renderização e sombras numa cópia do pipeline (o asset do projeto não muda)
        static void ApplyPipeline()
        {
            RenderPipelineAsset current = QualitySettings.renderPipeline ? QualitySettings.renderPipeline
                : GraphicsSettings.defaultRenderPipeline;
            if (current != s_RuntimePipeline)
            {
                s_OriginalPipeline = current;
                s_RuntimePipeline = current is UniversalRenderPipelineAsset urp
                    ? UnityEngine.Object.Instantiate(urp)
                    : null;
                if (!s_RuntimePipeline)
                    return;
                s_RuntimePipeline.name = current.name + " (Ícaro)";
                s_DefaultUpscaling = s_RuntimePipeline.upscalingFilter;
                QualitySettings.renderPipeline = s_RuntimePipeline;
            }

            if (!s_RuntimePipeline)
                return;
            // Pixelização: a imagem 3D (cenário, céu, inimigos e a câmera das armas, que vai na pilha da principal) é
            // feita em 1/PixelSize da resolução e ampliada sem filtro, então cada pixel vira um bloco de PixelSize px.
            // Os Canvas em Screen Space Overlay (menus, mira, cartas) ficam nítidos; ligada, ela manda na escala.
            int pixel = PixelSize;
            if (pixel > 1)
            {
                s_RuntimePipeline.renderScale = 1f / pixel;
                s_RuntimePipeline.upscalingFilter = UpscalingFilterSelection.Point;
            }
            else
            {
                s_RuntimePipeline.renderScale = Mathf.Clamp(RenderScale, 0.5f, 1f);
                s_RuntimePipeline.upscalingFilter = s_DefaultUpscaling;
            }
            s_RuntimePipeline.shadowDistance = k_ShadowDistances[Mathf.Clamp(Shadows, 0, k_ShadowDistances.Length - 1)];
        }

        // Volta o pipeline original (no Editor, ao sair do Play, a cópia não pode ficar nas configurações do projeto)
        static void RestorePipeline()
        {
            if (s_RuntimePipeline && QualitySettings.renderPipeline == s_RuntimePipeline)
                QualitySettings.renderPipeline = s_OriginalPipeline == GraphicsSettings.defaultRenderPipeline
                    ? null
                    : s_OriginalPipeline;
            s_RuntimePipeline = null;
        }

        static bool GetBool(string key, bool fallback) => PlayerPrefs.GetInt(k_Prefix + key, fallback ? 1 : 0) == 1;
        static void SetBool(string key, bool value) => PlayerPrefs.SetInt(k_Prefix + key, value ? 1 : 0);

        // Nome legível de uma tecla ou botão
        public static string KeyName(Key key) => key.ToString().ToUpperInvariant();
    }
}
