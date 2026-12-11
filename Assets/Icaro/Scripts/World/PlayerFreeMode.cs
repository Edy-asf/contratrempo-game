using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Icaro
{
    // Modo livre para tirar prints (só no Editor e em builds de desenvolvimento; adicionado pelo PlayerStats).
    // F11 liga e desliga: o jogador fica imortal e voa atravessando tudo (sem gravidade nem colisão), olhando com o
    // mouse como sempre. WASD (ou as teclas de movimento configuradas) anda para onde a câmera olha, Espaço sobe,
    // Ctrl ou C desce, Shift acelera e a rodinha muda a velocidade. H esconde o HUD (1x: tudo menos a arma; 2x: a
    // arma também; 3x: volta). P salva um print sem o HUD do modo livre na pasta Prints/ da raiz do projeto. M marca um
    // ponto (posição, direção do olhar e o chão logo abaixo) no fim de Prints/pontos.txt, para combinar lugares do mapa.
    // J esconde o HUD inteiro menos a mira (o canvas "Mira" do AimAssistHUD) e a arma, para filmar; J de novo volta.
    // Telas que pausam o jogo (pausa, cartas, loja) aparecem mesmo com o HUD escondido. Desligar o modo devolve o
    // controle normal (o jogador cai de onde estiver, ainda sem dano no frame da volta).
    // No chão (pedido do usuário em 2026-12-10): o botão do menu F3 (FreeModeMenu) troca o voo por andar normalmente,
    // com gravidade, pulo, dash e tiro, continuando imortal. O mesmo menu dá qualquer arma, carta ou habilidade.
    [DefaultExecutionOrder(-200)]
    public class PlayerFreeMode : MonoBehaviour
    {
        public static PlayerFreeMode Instance { get; private set; }

        [Tooltip("Velocidade do voo (m/s); a rodinha muda em jogo")]
        public float Speed = 10f;

        [Tooltip("Multiplicador com Shift")]
        public float FastMultiplier = 3f;

        [Tooltip("Quão rápido a velocidade chega na pedida (maior = mais seco)")]
        public float Sharpness = 8f;

        public bool Active { get; private set; }

        // Imortal andando no chão, com o controle normal (sem voar)
        public bool Grounded { get; private set; }

        // Voando agora (modo livre ligado e fora do chão)
        bool Flying => Active && !Grounded;

        // 0 = HUD normal, 1 = sem HUD (arma visível), 2 = sem HUD e sem arma, 3 = só a mira e a arma
        int m_HudMode;

        // Só a mira e a arma na tela (para filmar)
        public bool CrosshairOnly => Active && m_HudMode == 3;

        public void SetCrosshairOnly(bool on) => SetHudMode(on ? 3 : 0);

        PlayerCharacterController m_Controller;
        PlayerInputHandler m_Input;
        PlayerWeaponsManager m_Weapons;
        PlayerDash m_Dash;
        Health m_Health;
        float m_Pitch;
        Vector3 m_Velocity;
        bool m_DashWasEnabled;

        readonly List<Canvas> m_HiddenCanvases = new List<Canvas>();
        float m_NextScan;
        Camera m_HiddenWeaponCamera;

        int m_HideLabelFrames;
        string m_Message;
        float m_MessageUntil;
        GUIStyle m_Style;

        static readonly FieldInfo s_PitchField =
            typeof(PlayerCharacterController).GetField("m_CameraVerticalAngle",
                BindingFlags.Instance | BindingFlags.NonPublic);

        void Awake()
        {
            Instance = this;
            if (!GetComponent<FreeModeMenu>())
                gameObject.AddComponent<FreeModeMenu>();
            m_Controller = GetComponent<PlayerCharacterController>();
            m_Input = GetComponent<PlayerInputHandler>();
            m_Weapons = GetComponent<PlayerWeaponsManager>();
            m_Health = GetComponent<Health>();
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        void OnDisable()
        {
            if (Active)
                SetActive(false);
        }

        public void SetActive(bool active)
        {
            if (active == Active || !m_Controller)
                return;
            Active = active;
            if (!m_Dash)
                m_Dash = GetComponent<PlayerDash>();

            if (active)
            {
                if (!Grounded)
                    BeginFlight();
                Show(Grounded ? "MODO LIVRE ligado (no chão)" : "MODO LIVRE ligado");
            }
            else
            {
                if (!Grounded)
                    EndFlight();
                if (m_Health)
                {
                    PlayerDefenses defenses = GetComponent<PlayerDefenses>();
                    m_Health.Invincible = defenses && defenses.IsHitInvulnerable;
                }

                SetHudMode(0);
                Show("MODO LIVRE desligado");
            }
        }

        // Troca entre voar e andar no chão (liga o modo livre se estiver desligado)
        public void SetGrounded(bool grounded)
        {
            if (!Active)
            {
                Grounded = grounded;
                SetActive(true);
                return;
            }

            if (grounded == Grounded)
                return;
            Grounded = grounded;
            if (grounded)
                EndFlight();
            else
                BeginFlight();
            Show(grounded ? "No chão (imortal)" : "Voando");
        }

        void BeginFlight()
        {
            // Assume a câmera de onde ela estava (o ângulo vertical do controle do Microgame é privado)
            float x = m_Controller.PlayerCamera.transform.localEulerAngles.x;
            m_Pitch = x > 180f ? x - 360f : x;
            m_Velocity = Vector3.zero;
            m_Controller.CharacterVelocity = Vector3.zero;
            m_Controller.enabled = false;
            if (m_Dash)
            {
                m_DashWasEnabled = m_Dash.enabled;
                m_Dash.enabled = false;
            }
        }

        void EndFlight()
        {
            s_PitchField?.SetValue(m_Controller, m_Pitch);
            m_Controller.CharacterVelocity = Vector3.zero;
            m_Controller.enabled = true;
            if (m_Dash)
                m_Dash.enabled = m_DashWasEnabled;
        }

        void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f11Key.wasPressedThisFrame)
                SetActive(!Active);
            if (!Active)
                return;

            KeepAlive();
            if (keyboard != null)
            {
                if (keyboard.hKey.wasPressedThisFrame)
                    SetHudMode(m_HudMode >= 2 ? 0 : m_HudMode + 1);
                if (keyboard.jKey.wasPressedThisFrame)
                    SetHudMode(m_HudMode == 3 ? 0 : 3);
                if (keyboard.pKey.wasPressedThisFrame)
                    StartCoroutine(Capture());
                if (keyboard.mKey.wasPressedThisFrame)
                    MarkPoint();
            }

            if (Flying && Time.timeScale > 0f)
            {
                Look();
                Fly(keyboard);
            }

            UpdateHud();
        }

        // Depois de tudo, de novo: nenhum dano do frame fica
        void LateUpdate()
        {
            if (Active)
                KeepAlive();
        }

        void KeepAlive()
        {
            if (!m_Health)
                return;
            m_Health.Invincible = true;
            if (m_Health.CurrentHealth > 0f)
                m_Health.CurrentHealth = m_Health.MaxHealth;
        }

        // ---------- voo ----------

        void Look()
        {
            if (!m_Input)
                return;
            float speed = m_Controller.RotationSpeed * m_Controller.RotationMultiplier;
            transform.Rotate(0f, m_Input.GetLookInputsHorizontal() * speed, 0f, Space.Self);
            m_Pitch = Mathf.Clamp(m_Pitch + m_Input.GetLookInputsVertical() * speed, -89f, 89f);
            m_Controller.PlayerCamera.transform.localEulerAngles = new Vector3(m_Pitch, 0f, 0f);
        }

        void Fly(Keyboard keyboard)
        {
            Vector3 move = m_Input ? m_Input.GetMoveInput() : Vector3.zero;
            Transform view = m_Controller.PlayerCamera.transform;
            Vector3 wish = view.forward * move.z + view.right * move.x;
            if (keyboard != null)
            {
                if (keyboard.spaceKey.isPressed)
                    wish += Vector3.up;
                if (keyboard.leftCtrlKey.isPressed || keyboard.cKey.isPressed)
                    wish += Vector3.down;

                float scroll = Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    Speed = Mathf.Clamp(Speed * (scroll > 0f ? 1.2f : 1f / 1.2f), 1f, 120f);
                    Show($"Velocidade {Speed:0.#} m/s");
                }
            }

            float target = Speed * (keyboard != null && keyboard.leftShiftKey.isPressed ? FastMultiplier : 1f);
            Vector3 desired = Vector3.ClampMagnitude(wish, 1f) * target;
            // Tempo sem escala: o multiplicador de Kairós não mexe no jogador, e a câmera fica lisa
            float dt = Time.unscaledDeltaTime;
            m_Velocity = Vector3.Lerp(m_Velocity, desired, 1f - Mathf.Exp(-Sharpness * dt));
            transform.position += m_Velocity * dt;
        }

        // ---------- HUD ----------

        void SetHudMode(int mode)
        {
            m_HudMode = mode;
            RestoreHud();
            m_NextScan = 0f;
            if (mode > 0)
                Show(mode == 1 ? "HUD escondido" : mode == 2 ? "HUD e arma escondidos" : "Só a mira (J volta)");
        }

        void UpdateHud()
        {
            // Pausa, cartas e loja precisam aparecer
            if (m_HudMode == 0 || Time.timeScale <= 0f)
            {
                RestoreHud();
                return;
            }

            if (Time.unscaledTime < m_NextScan)
                return;
            m_NextScan = Time.unscaledTime + 0.25f;
            AimAssistHUD aim = m_HudMode == 3 ? FindAnyObjectByType<AimAssistHUD>() : null;
            Canvas crosshair = aim ? aim.Canvas : null;
            foreach (Canvas canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!canvas.isRootCanvas || !canvas.enabled || canvas.GetComponentInParent<GameMenus>())
                    continue;
                if (m_HudMode == 3 && canvas == crosshair)
                    continue;
                canvas.enabled = false;
                m_HiddenCanvases.Add(canvas);
            }

            Camera weaponCamera = m_Weapons ? m_Weapons.WeaponCamera : null;
            if (m_HudMode == 2 && weaponCamera && weaponCamera.enabled)
            {
                weaponCamera.enabled = false;
                m_HiddenWeaponCamera = weaponCamera;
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
            if (m_HiddenWeaponCamera)
                m_HiddenWeaponCamera.enabled = true;
            m_HiddenWeaponCamera = null;
        }

        // ---------- prints ----------

        IEnumerator Capture()
        {
            // Um frame sem o texto do modo livre antes de capturar
            m_HideLabelFrames = 3;
            yield return null;
            string folder = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", "Prints");
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, $"print_{System.DateTime.Now:yyyyMMdd_HHmmss}.png");
            ScreenCapture.CaptureScreenshot(path);
            yield return null;
            Show($"Print salvo: Prints/{Path.GetFileName(path)}");
            Debug.Log($"[Ícaro] Print salvo em {path}");
        }

        // Ponto marcado: uma linha por ponto em Prints/pontos.txt (posição do jogador, giro Y da câmera e a altura do chão
        // logo abaixo, ou "-" se não houver chão em 500 m)
        void MarkPoint()
        {
            string folder = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", "Prints");
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, "pontos.txt");
            int number = File.Exists(path) ? File.ReadAllLines(path).Length + 1 : 1;
            Vector3 p = transform.position;
            float yaw = Camera.main ? Camera.main.transform.eulerAngles.y : transform.eulerAngles.y;
            var culture = System.Globalization.CultureInfo.InvariantCulture;
            string ground = Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 500f, ~0,
                QueryTriggerInteraction.Ignore) ? hit.point.y.ToString("0.0", culture) : "-";
            string line = string.Format(culture, "{0}  {1:yyyy-MM-dd HH:mm:ss}  pos {2:0.0} {3:0.0} {4:0.0}  olhar {5:0}  chao {6}",
                number, System.DateTime.Now, p.x, p.y, p.z, yaw, ground);
            File.AppendAllText(path, line + System.Environment.NewLine);
            Show($"Ponto {number} marcado (Prints/pontos.txt)");
            Debug.Log($"[Ícaro] Ponto {number}: {line}");
        }

        void Show(string message)
        {
            m_Message = message;
            m_MessageUntil = Time.unscaledTime + 2.5f;
        }

        void OnGUI()
        {
            if (m_HideLabelFrames > 0)
            {
                if (Event.current.type == EventType.Repaint)
                    m_HideLabelFrames--;
                return;
            }

            bool message = Time.unscaledTime < m_MessageUntil;
            if (!Active && !message)
                return;

            m_Style ??= new GUIStyle(GUI.skin.label) { fontSize = 15, richText = true };
            var text = new System.Text.StringBuilder();
            if (Flying && m_HudMode == 0)
                text.Append("<b>MODO LIVRE</b> (F11 sai) · imortal · WASD anda · Espaço sobe · Ctrl/C desce · " +
                            $"Shift rápido · rodinha velocidade ({Speed:0.#} m/s) · H esconde o HUD · P salva print · " +
                            "M marca ponto · J só a mira · F3 menu\n");
            else if (Active && m_HudMode == 0)
                text.Append("<b>MODO LIVRE no chão</b> (F11 sai) · imortal · H esconde o HUD · J só a mira · " +
                            "P salva print · M marca ponto · F3 menu\n");
            if (message)
                text.Append(m_Message);
            if (text.Length == 0)
                return;

            var rect = new Rect(16f, Screen.height - 64f, Screen.width - 32f, 56f);
            GUI.color = new Color(0f, 0f, 0f, 0.8f);
            GUI.Label(new Rect(rect.x + 1f, rect.y + 1f, rect.width, rect.height), StripTags(text.ToString()), m_Style);
            GUI.color = Color.white;
            GUI.Label(rect, text.ToString(), m_Style);
        }

        static string StripTags(string text) => text.Replace("<b>", "").Replace("</b>", "");
    }
}
