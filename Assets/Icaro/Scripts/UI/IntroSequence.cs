using System.Collections.Generic;
using TMPro;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Icaro
{
    // Abertura da run: o ÍCARO-9 religa caído ao lado da cápsula. Versão completa (Jogar no título): primeiro a cutscene
    // da queda (PodCutscene, ~24 s; segurar Espaço, Enter ou o clique pula); depois o terminal (registro de inicialização escrito com um bip
    // por letra, zumbido do monitor, cursor piscando e tremidas), a câmera do robô liga (linha de monitor abrindo,
    // estática, o foco caçando e "ÓPTICA: CALIBRANDO"), uma falha de sinal, a câmera deitada olhando o céu senta e
    // levanta até a altura de sempre, e o visor liga piscando com "ÍCARO-9 // SISTEMAS ONLINE". Versão curta (ao
    // recomeçar a run, ~3,5 s): só o visor religando, já em pé. Depois da cutscene, qualquer tecla ou clique pula para o
    // fim (o visor ligando). Durante a abertura o
    // jogador não se mexe nem atira (o cursor fica solto e invisível, então o Input do Microgame não lê nada), não
    // leva dano, e o HUD e a arma ficam escondidos até o visor ligar. A câmera é posta por cima da do
    // PlayerCharacterController no LateUpdate e termina na pose dele, sem salto. Tudo em tempo sem escala.
    [DefaultExecutionOrder(500)]
    public class IntroSequence : MonoBehaviour
    {
        public static bool Playing => s_Instance;

        static IntroSequence s_Instance;

        // Tempos da versão completa (segundos)
        // Registro do terminal: rótulo, valor (depois dos pontos; vazio = linha sem valor) e o tipo (0 normal, 1 aviso
        // em âmbar, 2 falha em vermelho)
        static readonly (string Label, string Value, int Kind)[] k_Log =
        {
            ("ÍCARO-9 // REINICIALIZANDO...", "", 0),
            ("IMPACTO DETECTADO", "", 1),
            ("SISTEMA DE POUSO", "FALHA", 2),
            ("INTEGRIDADE DO CHASSI", "61%", 1),
            ("SERVOMOTORES", "87%", 0),
            ("NÚCLEO TEMPORAL", "OK", 0),
            ("ALERTA: DESCOMPASSO TEMPORAL DETECTADO", "", 1),
        };

        const int k_DotColumn = 30;

        // Texto puro de uma linha (rótulo, pontos até a coluna do valor e o valor)
        static string Plain(int index) => k_Log[index].Value.Length == 0
            ? k_Log[index].Label
            : k_Log[index].Label + " " + new string('.', Mathf.Max(3, k_DotColumn - k_Log[index].Label.Length)) + " " +
              k_Log[index].Value;

        // Registro: letras por segundo, pausa entre uma linha e a próxima e quanto tempo o registro inteiro fica na tela
        // depois da última linha (pedido do usuário: as frases passavam rápido demais para ler)
        const float k_LogStart = 0.6f;
        const float k_CharsPerSecond = 30f;
        const float k_LinePause = 0.45f;
        const float k_LogHold = 1.6f;

        // Segunda tela do terminal (pedido do usuário em 2026-11-14): o diagnóstico da estrutura do ÍCARO-9. Rótulo,
        // valor, tipo (0 normal, 1 aviso, 2 falha) e quantos segundos a linha fica "CALIBRANDO" antes do valor (0 = o
        // valor é escrito direto)
        static readonly (string Label, string Value, int Kind, float Calib)[] k_Diag =
        {
            ("DIAGNÓSTICO ESTRUTURAL // ÍCARO-9", "", 0, 0f),
            ("PLACAS DORSAIS", "AMASSADAS", 1, 0f),
            ("BRAÇO DIREITO", "OK", 0, 0f),
            ("BRAÇO ESQUERDO", "OK", 0, 0f),
            ("ATUADORES DAS PERNAS", "OK", 0, 1.6f),
            ("GIROSCÓPIO", "OK", 0, 1.3f),
            ("RESERVA DE ENERGIA", "74%", 1, 0f),
            ("REFRIGERAÇÃO", "OK", 0, 0f),
            ("MÓDULO DE ARMAS", "ONLINE", 0, 1.1f),
            ("SINCRONIA TEMPORAL", "INSTÁVEL", 1, 0f),
        };

        // Última linha da segunda tela: a calibração óptica, com uma barra que enche (e trava um pouco no meio)
        const string k_OpticLabel = "CALIBRAÇÃO ÓPTICA";
        const int k_OpticCells = 20;
        const float k_OpticFill = 4.2f;
        const float k_DiagHold = 1.3f;

        // A imagem ganhando resolução (pedido do usuário: bem mais lenta)
        const float k_PixelTime = 6.5f;

        // O resto conta a partir do fim do terminal; o visor liga com a imagem já nítida e só depois o ÍCARO-9 senta,
        // levanta e pega a arma
        static readonly float k_EyesOpen = OpticEnd() + k_DiagHold;
        static readonly float k_VisorOn = k_EyesOpen + k_PixelTime + 0.4f;
        static readonly float k_SitUp = k_VisorOn + 2.4f;
        static readonly float k_StandUp = k_SitUp + 1.4f;
        static readonly float k_Standing = k_StandUp + 1.0f;
        static readonly float k_End = k_Standing + 1.4f;

        // Versão curta: a primeira linha inteira, legível, e o visor religando
        const float k_ShortEyes = 0.25f;
        static readonly float k_ShortLineEnd = 0.2f + TypeTime(0);
        static readonly float k_ShortVisor = k_ShortLineEnd + 0.3f;
        static readonly float k_ShortEnd = k_ShortVisor + 2.2f;

        static readonly Color k_Cyan = new Color(0.45f, 0.9f, 1f);
        static readonly Color k_Amber = new Color(1f, 0.7f, 0.3f);
        static readonly Color k_Red = new Color(1f, 0.32f, 0.25f);


        // Tempo para escrever a linha (os pontos de preenchimento vão mais rápido que as letras)
        static float TypeTime(int index) => TypeTime(Plain(index));

        static float TypeTime(string text)
        {
            int dots = 0;
            foreach (char c in text)
            {
                if (c == '.')
                    dots++;
            }

            return (text.Length - dots) / k_CharsPerSecond + dots / (k_CharsPerSecond * 3f);
        }

        // Quando cada linha começa: depois que a anterior termina, com uma pausa
        static float LineStart(int index)
        {
            float t = k_LogStart;
            for (int i = 0; i < index; i++)
                t += TypeTime(i) + k_LinePause;
            return t;
        }

        static float LogEnd() => LineStart(k_Log.Length - 1) + TypeTime(k_Log.Length - 1);

        // Fim da primeira tela (o registro fica na tela um tempo) e começo da segunda
        static float Page1End() => LogEnd() + k_LogHold;
        static float Page2Start() => Page1End() + 0.6f;

        // Rótulo e pontos até a coluna do valor (a parte escrita letra a letra)
        static string DiagHead(string label, bool value) => value
            ? label + " " + new string('.', Mathf.Max(3, k_DotColumn - label.Length)) + " "
            : label;

        static string DiagHead(int index) => DiagHead(k_Diag[index].Label, k_Diag[index].Value.Length > 0);

        // Linhas que calibram escrevem só o rótulo; as outras escrevem o valor junto
        static float DiagLineTime(int index)
        {
            var line = k_Diag[index];
            return line.Calib > 0f ? TypeTime(DiagHead(index)) + line.Calib : TypeTime(DiagHead(index) + line.Value);
        }

        static float DiagLineStart(int index)
        {
            float t = Page2Start();
            for (int i = 0; i < index; i++)
                t += DiagLineTime(i) + k_LinePause;
            return t;
        }

        static float OpticStart() => DiagLineStart(k_Diag.Length);
        static float OpticEnd() => OpticStart() + TypeTime(DiagHead(k_OpticLabel, true)) + k_OpticFill;

        bool m_Full;
        float m_Time;
        bool m_Skipped;
        int m_LogShown;
        bool m_VisorShown;
        bool m_WeaponRaised;
        bool m_Online;

        PlayerCharacterController m_Player;
        Transform m_Camera;
        Camera m_WeaponCamera;
        bool m_WeaponCameraWasOn;
        Health m_Health;
        bool m_WasInvincible;

        PodCutscene m_Cutscene;

        // Pular a cutscene: qualquer tecla mostra o aviso; segurar Espaço, Enter ou o clique por k_SkipHold pula
        const float k_SkipHold = 0.9f;
        const float k_SkipHintTime = 3f;
        TextMeshProUGUI m_SkipText;
        float m_SkipHeld;
        float m_SkipShownAt = -10f;
        AudioSource m_TermHum;
        AudioSource m_Keys;
        readonly int[] m_Typed = new int[16];
        readonly int[] m_DiagTyped = new int[16];
        readonly int[] m_DiagTick = new int[16];
        readonly bool[] m_DiagDoneLine = new bool[16];
        int m_OpticTyped;
        int m_OpticCell;
        bool m_OpticOk;
        bool m_TermBooted;
        bool m_OpticsBooted;
        float m_JitterUntil;
        Vector2 m_LogHome;
        TextMeshProUGUI m_OpticText;

        // Câmera ligando: a câmera principal desenha numa imagem que o shader Icaro/PixelBoot mostra em blocos;
        // uma câmera vazia mantém a tela limpa por trás enquanto isso
        RawImage m_Diag;
        Material m_DiagMaterial;
        RenderTexture m_DiagTexture;
        Camera m_DiagCamera;
        Camera m_ScreenCamera;
        bool m_DiagDone;

        Canvas m_Canvas;
        Image m_TopLid;
        Image m_BottomLid;
        RawImage m_Scanlines;
        RectTransform m_LogRoot;
        readonly List<TextMeshProUGUI> m_LogLines = new List<TextMeshProUGUI>();
        TextMeshProUGUI m_OnlineText;
        Texture2D m_ScanTexture;

        readonly List<Canvas> m_Hidden = new List<Canvas>();
        float m_NextScan;

        // Começa a abertura (completa ao sair do título, curta ao recomeçar a run)
        public static void Play(bool full)
        {
            if (s_Instance)
                Destroy(s_Instance.gameObject);
            var go = new GameObject("Abertura");
            // O Awake roda dentro do AddComponent: a versão tem que estar decidida antes
            s_PendingFull = full;
            s_Instance = go.AddComponent<IntroSequence>();
        }

        static bool s_PendingFull;

        void Awake()
        {
            m_Full = s_PendingFull;
            m_Player = FindAnyObjectByType<PlayerCharacterController>();
            if (m_Player)
            {
                m_Camera = m_Player.PlayerCamera ? m_Player.PlayerCamera.transform : null;
                m_Health = m_Player.GetComponent<Health>();
                var weapons = m_Player.GetComponent<PlayerWeaponsManager>();
                m_WeaponCamera = weapons ? weapons.WeaponCamera : null;
            }

            if (m_Health)
            {
                m_WasInvincible = m_Health.Invincible;
                m_Health.Invincible = true;
            }

            if (m_WeaponCamera)
            {
                m_WeaponCameraWasOn = m_WeaponCamera.enabled;
                m_WeaponCamera.enabled = false;
            }

            BuildOverlay();
            HideCanvases();
            MenuBackdropFx.Target = 1f;
            if (m_Full)
            {
                // A cutscene da queda vem antes do terminal; os sons do terminal começam a ser gerados junto
                m_Cutscene = PodCutscene.Play(m_Canvas.transform);
                AudioListener.pause = true;
            }
            else
            {
                CutsceneSounds.Prepare(PodCutsceneSettings.Current);
            }

            m_TermHum = CutsceneSounds.CreateSource(gameObject, true);
            m_Keys = CutsceneSounds.CreateSource(gameObject, false);
            // A arma começa abaixada (fora da tela) e só levanta depois que o ÍCARO-9 fica de pé
            WeaponSpriteHUD.Lower(this, true);
        }

        void OnDestroy()
        {
            if (s_Instance == this)
                s_Instance = null;
            Finish();
            if (m_ScanTexture)
                Destroy(m_ScanTexture);
            if (m_DiagMaterial)
                Destroy(m_DiagMaterial);
        }

        bool m_Finished;

        // Devolve tudo como estava (também se a cena trocar no meio)
        void Finish()
        {
            if (m_Finished)
                return;
            m_Finished = true;
            if (m_Cutscene)
                Destroy(m_Cutscene.gameObject);
            if (m_TermHum)
                m_TermHum.Stop();
            EndDiagnostic();
            AudioListener.pause = GameMenus.Instance && GameMenus.Instance.IsOpen;
            RestoreCamera();
            WeaponSpriteHUD.Raise(this);
            if (m_Health)
                m_Health.Invincible = m_WasInvincible;
            if (m_WeaponCamera)
                m_WeaponCamera.enabled = m_WeaponCameraWasOn || m_WeaponCamera.enabled;
            RestoreCanvases();
            MenuBackdropFx.Target = 0f;
            if (!(GameMenus.Instance && GameMenus.Instance.IsOpen))
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        void Update()
        {
            // Com a pausa aberta (não deveria: Esc pula a abertura), espera
            if (GameMenus.Instance && GameMenus.Instance.IsOpen)
                return;

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = false;

            // A cutscene da queda toca antes de tudo, sem pular; o relógio da abertura espera ela acabar
            if (m_Cutscene && !m_Cutscene.Done)
            {
                UpdateCutsceneSkip();
                if (Time.unscaledTime >= m_NextScan)
                {
                    m_NextScan = Time.unscaledTime + 0.25f;
                    HideCanvases();
                }

                return;
            }

            if (m_Cutscene)
            {
                Destroy(m_Cutscene.gameObject);
                m_Cutscene = null;
                AudioListener.pause = true;
            }

            if (m_SkipText)
            {
                Destroy(m_SkipText.gameObject);
                m_SkipText = null;
            }

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            m_Time += dt;

            float visorAt = m_Full ? k_VisorOn : k_ShortVisor;
            float end = m_Full ? k_End : k_ShortEnd;
            if (!m_Skipped && m_Time > 0.4f && m_Time < visorAt && SkipPressed())
            {
                m_Skipped = true;
                m_Time = visorAt - 0.15f;
            }

            if (Time.unscaledTime >= m_NextScan && !m_VisorShown)
            {
                m_NextScan = Time.unscaledTime + 0.25f;
                HideCanvases();
            }

            UpdateLog();
            UpdateEyes();
            UpdateVisor(visorAt);

            // Levanta a arma (em arco, pelo WeaponSpriteHUD) quando o visor termina de piscar e, na versão completa,
            // depois de ficar de pé
            float raiseAt = visorAt + 0.5f;
            if (m_Full && !m_Skipped)
                raiseAt = Mathf.Max(raiseAt, k_Standing + 0.1f);
            if (!m_WeaponRaised && m_Time >= raiseAt)
            {
                m_WeaponRaised = true;
                WeaponSpriteHUD.Raise(this);
            }

            if (m_Time >= end)
                Destroy(gameObject);
        }

        // Aviso no canto de baixo à direita com a barra enchendo enquanto segura; some 3 s depois do último aperto
        void UpdateCutsceneSkip()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            if (SkipPressed())
                m_SkipShownAt = Time.unscaledTime;
            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;
            bool held = keyboard != null && (keyboard.spaceKey.isPressed || keyboard.enterKey.isPressed ||
                                             keyboard.numpadEnterKey.isPressed) ||
                        mouse != null && mouse.leftButton.isPressed;
            bool visible = Time.unscaledTime - m_SkipShownAt < k_SkipHintTime;
            if (held && visible)
                m_SkipShownAt = Time.unscaledTime;
            m_SkipHeld = held && visible ? m_SkipHeld + dt : Mathf.MoveTowards(m_SkipHeld, 0f, dt * 3f);

            if (!m_SkipText && visible)
            {
                m_SkipText = MenuKit.Label("Pular", m_Canvas.transform, new Vector2(1f, 0f), new Vector2(-60f, 50f),
                    new Vector2(900f, 40f), 24f, TextAlignmentOptions.BottomRight, k_Cyan, ItemFonts.Bold);
            }

            if (m_SkipText)
            {
                m_SkipText.transform.SetAsLastSibling();
                float since = Time.unscaledTime - m_SkipShownAt;
                m_SkipText.alpha = since < k_SkipHintTime - 0.5f ? 0.9f : Mathf.Clamp01((k_SkipHintTime - since) / 0.5f) * 0.9f;
                int cells = Mathf.Clamp(Mathf.FloorToInt(m_SkipHeld / k_SkipHold * 10f), 0, 10);
                m_SkipText.text = "SEGURE [ESPAÇO] PARA PULAR  <color=#" + ItemUI.Hex(k_Amber) + ">" +
                                  new string('|', cells) + "</color><alpha=#55>" + new string('|', 10 - cells);
            }

            if (m_SkipHeld >= k_SkipHold)
            {
                m_SkipHeld = 0f;
                m_Cutscene.Skip();
            }
        }

        static bool SkipPressed()
        {
            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;
            return keyboard != null && keyboard.anyKey.wasPressedThisFrame ||
                   mouse != null && mouse.leftButton.wasPressedThisFrame;
        }

        // ---------- câmera ----------

        // Pose de pé da câmera, guardada antes da primeira mudança. O controlador do Microgame só põe a posição da
        // câmera quando a altura muda (agachar), não a cada frame: ler a posição atual como "de pé" somava o recuo de
        // todo frame e jogava a câmera centenas de metros para trás.
        Vector3 m_Stand;
        bool m_HasStand;
        bool m_CameraMoved;

        void LateUpdate()
        {
            if (!m_Camera)
                return;
            if (!m_HasStand)
            {
                m_Stand = m_Camera.localPosition;
                m_HasStand = true;
            }

            if (!m_Full || m_Skipped)
            {
                RestoreCamera();
                return;
            }

            Vector3 stand = m_Stand;
            float t = m_Time;
            float height, pitch, roll, forward;
            if (t < k_SitUp)
            {
                // Deitado olhando o céu, respirando
                float breath = Mathf.Sin(t * 1.6f) * 0.012f;
                height = 0.32f + breath;
                pitch = -68f + Mathf.Sin(t * 0.7f) * 2f;
                roll = 16f;
                forward = -0.5f;
            }
            else if (t < k_StandUp)
            {
                // Senta: o olhar desce do céu para a frente
                float u = Smooth((t - k_SitUp) / (k_StandUp - k_SitUp));
                height = Mathf.Lerp(0.32f, 1.05f, u);
                pitch = Mathf.Lerp(-68f, 18f, u);
                roll = Mathf.Lerp(16f, 4f, u);
                forward = Mathf.Lerp(-0.5f, 0.15f, u);
            }
            else if (t < k_Standing)
            {
                // Levanta até a altura de sempre
                float u = Smooth((t - k_StandUp) / (k_Standing - k_StandUp));
                height = Mathf.Lerp(1.05f, stand.y, u);
                pitch = Mathf.Lerp(18f, 0f, u);
                roll = Mathf.Lerp(4f, 0f, u);
                forward = Mathf.Lerp(0.15f, 0f, u);
            }
            else
            {
                RestoreCamera();
                return;
            }

            m_CameraMoved = true;

            m_Camera.localPosition = new Vector3(stand.x, height, stand.z + forward);
            m_Camera.localRotation = Quaternion.Euler(pitch, 0f, roll);
        }

        // Devolve a câmera exatamente à pose de pé (uma vez)
        void RestoreCamera()
        {
            if (!m_CameraMoved || !m_Camera || !m_HasStand)
                return;
            m_CameraMoved = false;
            m_Camera.localPosition = m_Stand;
            m_Camera.localRotation = Quaternion.identity;
        }

        static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        // ---------- tela ----------

        void BuildOverlay()
        {
            m_Canvas = ItemUI.CreateCanvas(transform, "AberturaTela", 950);
            Transform root = m_Canvas.transform;

            // Linhas de varredura: textura de 1 x 4 (duas linhas escuras) repetida a cada 4 px de referência
            m_ScanTexture = new Texture2D(1, 4, TextureFormat.RGBA32, false)
            {
                name = "Abertura_Varredura", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat,
            };
            m_ScanTexture.SetPixels32(new[]
            {
                new Color32(0, 0, 0, 255), new Color32(0, 0, 0, 255), new Color32(0, 0, 0, 0), new Color32(0, 0, 0, 0),
            });
            m_ScanTexture.Apply(false, false);
            m_TopLid = Lid(root, "TelaCima", new Vector2(0.5f, 1f));
            m_BottomLid = Lid(root, "TelaBaixo", new Vector2(0.5f, 0f));

            // Imagem da câmera ligando, em blocos (escondida até a hora)
            var diagGo = new GameObject("Diagnostico", typeof(RectTransform));
            diagGo.transform.SetParent(root, false);
            var diagRect = (RectTransform)diagGo.transform;
            diagRect.anchorMin = Vector2.zero;
            diagRect.anchorMax = Vector2.one;
            diagRect.sizeDelta = Vector2.zero;
            m_Diag = diagGo.AddComponent<RawImage>();
            m_Diag.raycastTarget = false;
            Shader diagShader = Shader.Find("Icaro/PixelBoot");
            if (diagShader)
            {
                m_DiagMaterial = new Material(diagShader) { name = "Abertura_Diagnostico" };
                m_Diag.material = m_DiagMaterial;
            }

            diagGo.SetActive(false);

            m_LogRoot = ItemUI.Rect("Registro", root, new Vector2(0f, 1f), new Vector2(120f, -380f), new Vector2(1400f, 400f));
            m_LogHome = m_LogRoot.anchoredPosition;
            for (int i = 0; i < Mathf.Max(k_Log.Length, k_Diag.Length + 1); i++)
            {
                bool amber = i < k_Log.Length && k_Log[i].Kind == 1 && k_Log[i].Value.Length == 0;
                                TextMeshProUGUI line = MenuKit.Label("Linha", m_LogRoot, new Vector2(0f, 1f), new Vector2(0f, -i * 40f),
                    new Vector2(1400f, 36f), 28f, TextAlignmentOptions.TopLeft, amber ? k_Amber : k_Cyan, ItemFonts.Bold);
                line.rectTransform.pivot = new Vector2(0f, 1f);
                line.richText = true;
                line.text = "";
                m_LogLines.Add(line);
            }

            // Linhas de varredura por cima do terminal e da imagem da câmera ligando
            var scanGo = new GameObject("Varredura", typeof(RectTransform));
            scanGo.transform.SetParent(root, false);
            var scanRect = (RectTransform)scanGo.transform;
            scanRect.anchorMin = Vector2.zero;
            scanRect.anchorMax = Vector2.one;
            scanRect.sizeDelta = Vector2.zero;
            m_Scanlines = scanGo.AddComponent<RawImage>();
            m_Scanlines.texture = m_ScanTexture;
            m_Scanlines.uvRect = new Rect(0f, 0f, 1f, 1080f / 4f);
            m_Scanlines.raycastTarget = false;

            m_OpticText = MenuKit.Label("Optica", root, new Vector2(0f, 0f), new Vector2(60f, 50f), new Vector2(900f, 40f),
                26f, TextAlignmentOptions.BottomLeft, k_Cyan, ItemFonts.Bold);
            m_OpticText.rectTransform.pivot = Vector2.zero;
            m_OpticText.richText = true;
            m_OpticText.text = "";

            m_OnlineText = MenuKit.Label("Online", root, new Vector2(0.5f, 0.5f), new Vector2(0f, 120f),
                new Vector2(1400f, 60f), 40f, TextAlignmentOptions.Center, k_Cyan, ItemFonts.VisorWide);
            m_OnlineText.characterSpacing = 8f;
            m_OnlineText.text = "ÍCARO-9 // SISTEMAS ONLINE";
            m_OnlineText.alpha = 0f;
        }

        // Metade da tela (de cima ou de baixo), esticada pelas âncoras: cobre qualquer proporção de tela
        static Image Lid(Transform root, string name, Vector2 anchor)
        {
            Image lid = ItemUI.Panel(name, root, anchor, Vector2.zero, Vector2.zero, Color.black);
            lid.rectTransform.anchorMin = new Vector2(0f, anchor.y > 0.5f ? 0.5f : 0f);
            lid.rectTransform.anchorMax = new Vector2(1f, anchor.y > 0.5f ? 1f : 0.5f);
            lid.rectTransform.sizeDelta = Vector2.zero;
            return lid;
        }

        // ---------- terminal ----------

        // Registro escrito letra a letra, uma linha por vez, com o monitor ligando antes; some quando a câmera liga
        void UpdateLog()
        {
            if (!m_TermBooted && (m_Full ? m_Time >= k_LogStart - 0.5f : m_Time >= 0.05f))
            {
                m_TermBooted = true;
                PlayKey(CutsceneSounds.TermBoot, 0.7f, 1f);
                if (m_Full && m_TermHum)
                {
                    m_TermHum.clip = CutsceneSounds.Clip(CutsceneSounds.TermHum);
                    m_TermHum.volume = 0.5f;
                    m_TermHum.Play();
                }
            }

            // tremidas do monitor: depois de cada alerta e, de vez em quando, sozinhas
            Vector2 jitter = Vector2.zero;
            if (Time.unscaledTime < m_JitterUntil)
                jitter = new Vector2(Random.Range(-1, 2) * 4f, Random.Range(-1, 2) * 2f);
            else if (Random.value < 0.004f)
                m_JitterUntil = Time.unscaledTime + 0.06f;
            m_LogRoot.anchoredPosition = m_LogHome + jitter;

            if (!m_Full)
            {
                // Versão curta: só a primeira linha
                SetLine(0, Mathf.Clamp01((m_Time - 0.2f) / TypeTime(0)), m_Time < k_ShortVisor + 1.2f ? 1f : 0f);
                return;
            }

            // o monitor liga piscando
            float boot = m_Time - (k_LogStart - 0.5f);
            float flicker = boot < 0.5f ? (Mathf.Repeat(boot * 14f, 1f) < 0.5f ? 0.35f : 1f) : 1f;
            if (m_Time < Page2Start())
            {
                // corte seco entre as telas (ainda é o terminal)
                float fade = (m_Time < Page1End() ? 1f : 0f) * flicker;
                for (int i = 0; i < k_Log.Length; i++)
                {
                    float typed = Mathf.Clamp01((m_Time - LineStart(i)) / TypeTime(i));
                    SetLine(i, typed, fade);
                }

                return;
            }

            // Segunda tela: o diagnóstico da estrutura e, por último, a calibração óptica
            float alpha = m_Time < k_EyesOpen ? 1f : 0f;
            for (int i = 0; i < k_Diag.Length; i++)
                SetDiagLine(i, m_Time - DiagLineStart(i), alpha);
            SetOpticLine(m_Time - OpticStart(), alpha);
            for (int i = k_Diag.Length + 1; i < m_LogLines.Count; i++)
                m_LogLines[i].text = "";
        }

        // Uma linha do diagnóstico: o rótulo letra a letra; nas que calibram, "CALIBRANDO 37%" contando em âmbar com um
        // tique a cada 10% e o valor no fim; nas outras, o valor escrito junto
        void SetDiagLine(int index, float t, float alpha)
        {
            TextMeshProUGUI label = m_LogLines[index];
            label.color = k_Cyan;
            label.alpha = Mathf.Ceil(alpha * 4f) / 4f;
            if (t < 0f)
            {
                label.text = "";
                return;
            }

            var line = k_Diag[index];
            string head = DiagHead(index);
            bool calib = line.Calib > 0f;
            string typedText = calib ? head : head + line.Value;
            float typeTime = TypeTime(typedText);
            int count = Mathf.RoundToInt(typedText.Length * Mathf.Clamp01(t / typeTime));
            if (count > m_DiagTyped[index])
            {
                char c = typedText[count - 1];
                if (c != ' ')
                    PlayKey(c == '.' ? CutsceneSounds.KeyDot : CutsceneSounds.Key, c == '.' ? 0.35f : 0.5f, Random.Range(0.94f, 1.06f));
                m_DiagTyped[index] = count;
            }

            string valueColor = "#" + ItemUI.Hex(line.Kind == 2 ? k_Red : line.Kind == 1 ? k_Amber : k_Cyan);
            string text;
            bool finished;
            if (!calib)
            {
                int headCount = Mathf.Min(count, head.Length);
                text = typedText.Substring(0, headCount);
                if (count > head.Length)
                    text += "<color=" + valueColor + ">" + typedText.Substring(head.Length, count - head.Length) + "</color>";
                finished = count == typedText.Length;
            }
            else
            {
                text = typedText.Substring(0, count);
                float u = (t - typeTime) / line.Calib;
                finished = u >= 1f;
                if (u >= 0f && !finished)
                {
                    int percent = Mathf.Min(99, Mathf.FloorToInt(Mathf.Pow(u, 0.85f) * 100f));
                    if (percent / 10 > m_DiagTick[index])
                    {
                        m_DiagTick[index] = percent / 10;
                        PlayKey(CutsceneSounds.KeyDot, 0.3f, 1f + percent * 0.004f);
                    }

                    text += "<color=#" + ItemUI.Hex(k_Amber) + ">CALIBRANDO " + percent + "%</color>";
                }
                else if (finished)
                {
                    text += "<color=" + valueColor + ">" + line.Value + "</color>";
                }
            }

            if (finished && !m_DiagDoneLine[index] && (line.Value.Length > 0 || line.Kind > 0))
            {
                m_DiagDoneLine[index] = true;
                PlayKey(line.Kind > 0 ? CutsceneSounds.Warn : CutsceneSounds.LineOk, line.Kind > 0 ? 0.55f : 0.45f, 1f);
                if (line.Kind > 0)
                    m_JitterUntil = Time.unscaledTime + 0.18f;
            }

            bool last = !finished || index == k_Diag.Length - 1 && m_Time < OpticStart();
            bool cursor = last && (t < typeTime || Mathf.Repeat(Time.unscaledTime * 2.5f, 1f) < 0.5f);
            label.text = text + (cursor ? "_" : "");
        }

        // A calibração óptica: o rótulo, uma barra de 20 traços enchendo (trava em 60% por um instante, em âmbar), a
        // porcentagem e "OK" no fim, com os mesmos sons do terminal
        void SetOpticLine(float t, float alpha)
        {
            int index = k_Diag.Length;
            if (index >= m_LogLines.Count)
                return;
            TextMeshProUGUI label = m_LogLines[index];
            label.color = k_Cyan;
            label.alpha = Mathf.Ceil(alpha * 4f) / 4f;
            if (t < 0f)
            {
                label.text = "";
                return;
            }

            string head = DiagHead(k_OpticLabel, true);
            float typeTime = TypeTime(head);
            int count = Mathf.RoundToInt(head.Length * Mathf.Clamp01(t / typeTime));
            if (count > m_OpticTyped)
            {
                char c = head[count - 1];
                if (c != ' ')
                    PlayKey(c == '.' ? CutsceneSounds.KeyDot : CutsceneSounds.Key, c == '.' ? 0.35f : 0.5f, Random.Range(0.94f, 1.06f));
                m_OpticTyped = count;
            }

            string text = head.Substring(0, count);
            float u = (t - typeTime) / k_OpticFill;
            bool stalled = false;
            if (u >= 0f)
            {
                // enche até 60%, trava, realinha e termina
                float fill = u < 0.42f ? u / 0.42f * 0.6f : u < 0.62f ? 0.6f : 0.6f + (u - 0.62f) / 0.38f * 0.4f;
                stalled = u >= 0.42f && u < 0.62f;
                fill = Mathf.Clamp01(fill);
                int cells = Mathf.FloorToInt(fill * k_OpticCells);
                if (cells > m_OpticCell)
                {
                    m_OpticCell = cells;
                    PlayKey(CutsceneSounds.Key, 0.45f, 0.9f + cells * 0.02f);
                }

                string bar = "[" + new string('|', cells) + new string('.', k_OpticCells - cells) + "] ";
                if (u >= 1f)
                {
                    if (!m_OpticOk)
                    {
                        m_OpticOk = true;
                        PlayKey(CutsceneSounds.LineOk, 0.5f, 1f);
                    }

                    text += bar + "100% <color=#" + ItemUI.Hex(k_Cyan) + ">OK</color>";
                }
                else
                {
                    string percent = Mathf.FloorToInt(fill * 100f) + "%";
                    text += bar + (stalled ? "<color=#" + ItemUI.Hex(k_Amber) + ">" + percent + " REALINHANDO</color>" : percent);
                }
            }

            bool cursor = u < 1f || Mathf.Repeat(Time.unscaledTime * 2.5f, 1f) < 0.5f;
            label.text = text + (cursor ? "_" : "");
        }

        void SetLine(int index, float typed, float alpha)
        {
            if (index >= m_LogLines.Count)
                return;
            string plain = Plain(index);
            string value = k_Log[index].Value;
            int kind = k_Log[index].Kind;
            int count = Mathf.RoundToInt(plain.Length * typed);
            if (typed > 0f && index >= m_LogShown)
                m_LogShown = index + 1;

            // um bip por letra (os pontos com o tique curto), no máximo um som por quadro
            if (count > m_Typed[index])
            {
                char c = plain[count - 1];
                if (c != ' ')
                    PlayKey(c == '.' ? CutsceneSounds.KeyDot : CutsceneSounds.Key, c == '.' ? 0.35f : 0.5f, Random.Range(0.94f, 1.06f));
                if (count == plain.Length && (value.Length > 0 || kind > 0))
                {
                    PlayKey(kind > 0 ? CutsceneSounds.Warn : CutsceneSounds.LineOk, kind > 0 ? 0.55f : 0.45f, 1f);
                    if (kind > 0)
                        m_JitterUntil = Time.unscaledTime + 0.18f;
                }

                m_Typed[index] = count;
            }

            // o valor em cor própria (vermelho na falha, âmbar no aviso)
            int head = value.Length == 0 ? plain.Length : plain.Length - value.Length;
            string text = plain.Substring(0, Mathf.Min(count, head));
            if (count > head)
            {
                Color color = kind == 2 ? k_Red : kind == 1 ? k_Amber : k_Cyan;
                text += "<color=#" + ItemUI.Hex(color) + ">" + plain.Substring(head, count - head) + "</color>";
            }

            bool cursor = typed > 0f && (typed < 1f || index == m_LogShown - 1 && Mathf.Repeat(Time.unscaledTime * 2.5f, 1f) < 0.5f);
            m_LogLines[index].text = text + (cursor ? "_" : "");
            m_LogLines[index].alpha = Mathf.Ceil(alpha * 4f) / 4f;
        }

        void PlayKey(string clip, float volume, float pitch)
        {
            if (!m_Keys)
                return;
            m_Keys.pitch = pitch;
            m_Keys.PlayOneShot(CutsceneSounds.Clip(clip), volume);
        }

        // ---------- câmera do robô ligando ----------

        // Blocos da imagem ligando, em pixels de uma tela de 1080 linhas, do maior ao menor
        static readonly float[] k_BootBlocks =
            { 200f, 160f, 128f, 100f, 80f, 64f, 50f, 40f, 32f, 25f, 20f, 15f, 11f, 8f, 6f, 4f, 3f, 2f };

        // A câmera liga ganhando resolução (pedido do usuário em 2026-11-14; a linha de monitor com estática e a visão
        // de diagnóstico foram recusadas), depois da calibração óptica do terminal: a imagem nasce em blocos enormes,
        // com poucos tons e fria, e os blocos diminuem devagar em degraus até ela ficar nítida. Sem som próprio.
        void UpdateEyes()
        {
            float scan;
            float progress;
            float bright = 1f;
            bool boot;
            if (m_Full && !m_Skipped)
            {
                float t = m_Time - k_EyesOpen;
                if (t >= 0f && !m_OpticsBooted)
                {
                    m_OpticsBooted = true;
                    if (m_TermHum)
                        m_TermHum.Stop();
                }

                // o som do mundo volta junto com a imagem
                if (t >= 0.3f)
                    ResumeWorldAudio();

                const float duration = k_PixelTime;
                boot = t >= 0f && t < duration + 0.1f;
                // degraus mais lentos no começo, mais rápidos no fim
                progress = Mathf.Pow(Mathf.Clamp01(t / duration), 0.8f);
                // a imagem acende piscando
                if (t < 0.18f)
                    bright = Mathf.Repeat(t * 22f, 1f) < 0.5f ? 0.4f : 1f;
                scan = t < 0f ? 0.35f : 0.3f * (1f - Mathf.Clamp01(t / 3f));
                MenuBackdropFx.Target = t < 0f ? 1f : 0f;

                // a calibração já aconteceu no terminal
                m_OpticText.text = "";
            }
            else
            {
                // Versão curta (recomeçar ou pular): os mesmos degraus em 0,6 s
                float start = m_Full ? k_VisorOn - 0.15f : k_ShortEyes;
                float t = m_Time - start;
                boot = t >= 0f && t < 0.7f;
                progress = Mathf.Clamp01(t / 0.6f);
                scan = 0.3f * (1f - Mathf.Clamp01(t / 0.8f));
                MenuBackdropFx.Target = t < 0f ? 0.6f : 0f;
                m_OpticText.text = "";
                if (t >= 0f)
                    ResumeWorldAudio();
            }

            // As duas metades pretas cobrem a tela até a câmera ligar
            float lid = m_DiagDone || boot ? 0f : 0.5f;
            m_TopLid.rectTransform.anchorMin = new Vector2(0f, 1f - lid);
            m_BottomLid.rectTransform.anchorMax = new Vector2(1f, lid);
            m_TopLid.rectTransform.offsetMin = new Vector2(0f, lid > 0f ? -1f : 0f);
            m_BottomLid.rectTransform.offsetMax = new Vector2(0f, lid > 0f ? 1f : 0f);
            m_Scanlines.color = new Color(1f, 1f, 1f, scan);
            float scroll = Mathf.Repeat(Time.unscaledTime * 0.5f, 1f);
            m_Scanlines.uvRect = new Rect(0f, scroll, 1f, 1080f / 4f);

            if (boot && !m_DiagDone)
            {
                int step = Mathf.Min(Mathf.FloorToInt(progress * (k_BootBlocks.Length + 1)), k_BootBlocks.Length);
                float block = step < k_BootBlocks.Length ? k_BootBlocks[step] * TrailerRecorder.ScreenHeight / 1080f : 1f;
                float levels = step < 5 ? 3f : step < 10 ? 6f : step < 14 ? 14f : 0f;
                float tint = 0.6f * (1f - step / (float)k_BootBlocks.Length);
                UpdateDiagnostic(Mathf.Max(1f, Mathf.Round(block)), levels, tint, bright);
            }
            else if (m_DiagTexture || !boot && m_Diag && m_Diag.gameObject.activeSelf)
            {
                EndDiagnostic();
            }
        }

        void UpdateDiagnostic(float block, float levels, float tint, float bright)
        {
            Camera camera = m_Player ? m_Player.PlayerCamera : null;
            if (!camera || !m_DiagMaterial)
            {
                m_DiagDone = true;
                return;
            }

            if (!m_DiagTexture || m_DiagTexture.width != TrailerRecorder.ScreenWidth ||
                m_DiagTexture.height != TrailerRecorder.ScreenHeight)
            {
                if (m_DiagTexture)
                {
                    camera.targetTexture = null;
                    m_DiagTexture.Release();
                    Destroy(m_DiagTexture);
                }

                m_DiagTexture = new RenderTexture(Mathf.Max(16, TrailerRecorder.ScreenWidth), Mathf.Max(16, TrailerRecorder.ScreenHeight), 24)
                {
                    name = "Abertura_Diagnostico", filterMode = FilterMode.Point,
                };
                m_DiagCamera = camera;
                camera.targetTexture = m_DiagTexture;
                m_Diag.texture = m_DiagTexture;

                // Sem nenhuma câmera desenhando na tela, o Editor mostra "No cameras rendering": uma câmera vazia
                // limpa a tela por trás da imagem
                if (!m_ScreenCamera)
                {
                    var screenGo = new GameObject("Abertura_TelaLimpa");
                    screenGo.transform.SetParent(transform, false);
                    m_ScreenCamera = screenGo.AddComponent<Camera>();
                    m_ScreenCamera.cullingMask = 0;
                    m_ScreenCamera.clearFlags = CameraClearFlags.SolidColor;
                    m_ScreenCamera.backgroundColor = Color.black;
                    m_ScreenCamera.depth = -100f;
                    m_ScreenCamera.useOcclusionCulling = false;
                }

                m_ScreenCamera.enabled = true;
            }

            m_Diag.gameObject.SetActive(true);
            m_DiagMaterial.SetFloat("_Block", block);
            m_DiagMaterial.SetFloat("_Levels", levels);
            m_DiagMaterial.SetFloat("_Tint", tint);
            m_DiagMaterial.SetFloat("_Bright", bright);
        }

        // Devolve a câmera principal à tela e esconde a imagem em blocos
        void EndDiagnostic()
        {
            m_DiagDone = m_DiagDone || m_DiagTexture;
            if (m_DiagCamera && m_DiagCamera.targetTexture == m_DiagTexture)
                m_DiagCamera.targetTexture = null;
            m_DiagCamera = null;
            if (m_DiagTexture)
            {
                m_DiagTexture.Release();
                Destroy(m_DiagTexture);
                m_DiagTexture = null;
            }

            if (m_ScreenCamera)
                m_ScreenCamera.enabled = false;
            if (m_Diag)
            {
                m_Diag.texture = null;
                m_Diag.gameObject.SetActive(false);
            }
        }

        static void ResumeWorldAudio()
        {
            if (AudioListener.pause && !(GameMenus.Instance && GameMenus.Instance.IsOpen))
                AudioListener.pause = false;
        }

        // Visor ligando: o HUD volta piscando (a arma continua abaixada e levanta depois) e o aviso de sistemas online
        // aparece e some
        void UpdateVisor(float visorAt)
        {
            float t = m_Time - visorAt;
            if (t < 0f)
                return;

            if (!m_VisorShown)
            {
                m_VisorShown = true;
                RestoreCanvases();
                UiSounds.Play(UiSounds.Boot, 0.6f);
            }

            // Pisca nos primeiros 0,45 s (liga, desliga, liga, meio, liga)
            bool on = t > 0.45f || t > 0.05f && t < 0.12f || t > 0.2f && t < 0.3f || t > 0.36f;
            if (m_WeaponCamera)
                m_WeaponCamera.enabled = on;

            if (!m_Online && t > 0.3f)
            {
                m_Online = true;
                UiSounds.Play(UiSounds.Confirm, 0.5f);
            }

            float shown = Mathf.Clamp01((t - 0.3f) / 0.15f) * (1f - Mathf.Clamp01((t - 1.9f) / 0.4f));
            bool flicker = t < 0.6f && Mathf.Repeat(Time.unscaledTime * 18f, 1f) < 0.25f;
            m_OnlineText.alpha = Mathf.Ceil(shown * 4f) / 4f * (flicker ? 0.4f : 1f);
            if (!m_Full)
                m_OnlineText.alpha *= 0.85f;
        }

        // ---------- HUD ----------

        void HideCanvases()
        {
            foreach (Canvas canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!canvas.isRootCanvas || !canvas.enabled || canvas == m_Canvas ||
                    canvas.GetComponentInParent<GameMenus>())
                    continue;
                canvas.enabled = false;
                m_Hidden.Add(canvas);
            }
        }

        void RestoreCanvases()
        {
            foreach (Canvas canvas in m_Hidden)
            {
                if (canvas)
                    canvas.enabled = true;
            }

            m_Hidden.Clear();
        }
    }
}
