using System.Collections.Generic;
using TMPro;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Icaro
{
    // Morte do ÍCARO-9 (pedido do usuário em 2026-12-09: queda e pane no espírito do ULTRAKILL, com a nossa linguagem:
    // o terminal da abertura, o visor e o tempo de Kairós). Começa no PlayerDeathEvent (GameMenus) e dura ~3,6 s:
    // 1. o golpe: o mundo trava 0,14 s (CombatTiming.WorldSpeed 0) e depois anda lento, a tela pisca branca, o visor
    //    racha no lado de onde veio o golpe e a música desacelera até parar (TapeStop, lido pela TimeMusic e BossMusic);
    // 2. a queda: a câmera cai de joelhos, tomba de lado virando para quem matou, bate no chão com um quique e fica
    //    deitada com tremidas de servo;
    // 3. a pane: o HUD treme, os números embaralham e os painéis apagam um a um; a imagem falha em rajadas (faixas,
    //    RGB separado, blocos, perda de cor) e o terminal volta falhando (linhas que travam, letras corrompidas, uma linha
    //    em laço, a barra de desligamento);
    // 4. o monitor desliga (linha, ponto, preto) e o GameMenus abre o relatório de falha.
    // Qualquer tecla de ação depois de 0,5 s pula para o desligamento. Tudo em tempo sem escala; a câmera é posta por
    // cima da do PlayerCharacterController no LateUpdate (como a IntroSequence).
    [DefaultExecutionOrder(600)]
    public class DeathSequence : MonoBehaviour
    {
        public static DeathSequence Instance { get; private set; }
        public static bool Playing => Instance;

        // Pronto para a tela de falha (o monitor já desligou)
        public static bool ScreenReady => Instance && Instance.m_Time >= k_End;

        // Música parando com a morte (0 tocando, 1 parada)
        public static float TapeStop => Instance ? Instance.m_Tape : 0f;

        // Quem matou (para o relatório de falha)
        public static string KillerName { get; private set; } = "";

        // ---------- tempos (s) ----------
        const float k_Freeze = 0.14f;
        const float k_KneeEnd = 0.5f;
        const float k_Impact = 1.05f;
        const float k_Settle = 1.4f;
        const float k_TermStart = 1.1f;
        const float k_CollapseStart = 3.0f;
        const float k_CollapseEnd = 3.45f;
        const float k_End = 3.6f;
        const float k_SkipAfter = 0.5f;
        const float k_CharsPerSecond = 42f;
        const float k_SlowWorld = 0.3f;
        // Os sons da destruição ficam nos primeiros segundos; depois, só a digitação baixa do terminal (pedido do
        // usuário em 2026-12-09: a estática aguda seguia o tempo todo na tela de morte)
        const float k_SoundEnd = 2f;

        static readonly Color k_Red = new Color(1f, 0.32f, 0.25f);
        static readonly Color k_Amber = new Color(1f, 0.7f, 0.3f);
        static readonly Color k_Cyan = new Color(0.45f, 0.9f, 1f);
        const string k_Corrupt = "#%&@$*/\\|<>=+?!";

        // Terminal de falha: texto, cor (0 vermelho, 1 âmbar, 2 ciano) e o que a linha faz (0 normal, 1 corrompe no fim,
        // 2 trava e repete, 3 barra de desligamento)
        static readonly (string Text, int Color, int Mode)[] k_Lines =
        {
            ("> ÍCARO-9 // FALHA CRÍTICA", 0, 0),
            ("NÚCLEO DE CRISTAL ......... INTEGRIDADE 0%", 0, 0),
            ("SINCRONIA COM KAIRÓS ...... PERDIDA", 1, 1),
            ("ERRO 0x00: FALHA NA LEITURA DO TEMPO", 0, 2),
            ("DESLIGANDO SISTEMAS ", 2, 3),
        };

        // ---------- último golpe no jogador ----------
        static GameObject s_LastAttacker;
        static Vector3 s_LastPoint;
        static float s_LastHitTime = -10f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            CombatEvents.OnDamage -= OnDamage;
            CombatEvents.OnDamage += OnDamage;
        }

        static void OnDamage(DamageInfo info)
        {
            if (!info.Victim || !info.Victim.GetComponentInParent<PlayerCharacterController>())
                return;
            s_LastAttacker = info.Attacker;
            s_LastPoint = info.Point;
            s_LastHitTime = Time.unscaledTime;
        }

        public static void Play()
        {
            if (Instance)
                return;
            new GameObject("Morte").AddComponent<DeathSequence>();
        }

        // ---------- estado ----------
        float m_Time;
        float m_Tape;
        PlayerCharacterController m_Player;
        Transform m_Camera;
        Camera m_MainCamera;
        Vector3 m_StartPos;
        float m_StartYaw, m_StartPitch, m_GroundY, m_TargetYaw, m_Side;
        Vector3 m_Back;
        float m_TwitchUntil, m_TwitchRoll;
        bool m_Impacted;

        Canvas m_Canvas;
        RawImage m_Screen;
        Material m_Glitch;
        RenderTexture m_Texture;
        Camera m_ClearCamera;
        RawImage m_Crack;
        Texture2D m_CrackTexture;
        Image m_Flash;
        Image m_Black;
        RectTransform m_LogRoot;
        readonly List<TextMeshProUGUI> m_LogLines = new List<TextMeshProUGUI>();
        readonly int[] m_Typed = new int[k_Lines.Length];
        AudioSource m_Source;
        AudioSource m_Keys;
        bool m_CollapseSound, m_PowerDown, m_Crack2;

        float m_BurstUntil, m_NextBurst;
        float m_BurstShift, m_BurstSplit, m_BurstBlock, m_BurstSeed;

        // HUD em pane
        readonly List<TextMeshProUGUI> m_HudTexts = new List<TextMeshProUGUI>();
        readonly List<(RectTransform Rect, Vector2 Home, float Off)> m_HudPanels = new List<(RectTransform, Vector2, float)>();
        float m_NextScramble;

        void Awake()
        {
            Instance = this;
            m_Player = FindAnyObjectByType<PlayerCharacterController>();
            m_MainCamera = m_Player ? m_Player.PlayerCamera : Camera.main;
            m_Camera = m_MainCamera ? m_MainCamera.transform : null;
            CutsceneSounds.Prepare(PodCutsceneSettings.Current);

            SetupFall();
            KillerName = FindKillerName();
            CollectHud();
            BuildOverlay();
            BeginScreen();

            m_Source = gameObject.AddComponent<AudioSource>();
            m_Source.playOnAwake = false;
            m_Source.spatialBlend = 0f;
            m_Source.ignoreListenerPause = true;
            m_Keys = CutsceneSounds.CreateSource(gameObject, false);
            m_Keys.ignoreListenerPause = true;

            m_Source.PlayOneShot(DeathSounds.Hit, 0.6f);
            m_Source.PlayOneShot(CutsceneSounds.Clip(CutsceneSounds.GlassCrack), 0.35f);
            CameraShake.AddTrauma(0.5f);
            WeaponSpriteHUD.Lower(this);
            CombatTiming.WorldSpeed = 0f;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            CombatTiming.WorldSpeed = 1f;
            EndScreen();
            if (m_Glitch)
                Destroy(m_Glitch);
            if (m_CrackTexture)
                Destroy(m_CrackTexture);
        }

        // ---------- queda ----------

        void SetupFall()
        {
            if (!m_Camera)
                return;
            m_StartPos = m_Camera.position;
            Vector3 euler = m_Camera.rotation.eulerAngles;
            m_StartYaw = euler.y;
            m_StartPitch = Mathf.DeltaAngle(0f, euler.x);

            // Chão embaixo do jogador (sem os colisores dele); no vazio, cai um pouco só
            m_GroundY = m_StartPos.y - 1.6f;
            Vector3 feet = m_Player ? m_Player.transform.position : m_StartPos - Vector3.up * 1.8f;
            RaycastHit[] hits = Physics.RaycastAll(feet + Vector3.up * 0.6f, Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            foreach (RaycastHit hit in hits)
            {
                if (m_Player && hit.collider.transform.IsChildOf(m_Player.transform))
                    continue;
                if (hit.distance < best)
                {
                    best = hit.distance;
                    m_GroundY = hit.point.y;
                }
            }

            // De onde veio o golpe: quem bateu (se foi agora) ou o ponto do impacto; sem nada, de frente
            Vector3 from = m_StartPos + m_Camera.forward * 3f;
            bool recent = Time.unscaledTime - s_LastHitTime < 3f;
            if (recent && s_LastAttacker)
                from = s_LastAttacker.transform.position + Vector3.up * 1.2f;
            else if (recent && s_LastPoint != Vector3.zero)
                from = s_LastPoint;
            Vector3 toHit = from - m_StartPos;
            toHit.y = 0f;
            if (toHit.sqrMagnitude < 0.01f)
                toHit = m_Camera.forward;
            toHit.Normalize();
            m_Side = Vector3.Dot(toHit, m_Camera.right) >= 0f ? 1f : -1f;
            m_TargetYaw = Mathf.Atan2(toHit.x, toHit.z) * Mathf.Rad2Deg;

            // Empurrado meio metro para longe do golpe, sem atravessar parede
            m_Back = -toHit * 0.5f;
            if (Physics.Raycast(m_StartPos, m_Back.normalized, out RaycastHit wall, 0.9f, ~0, QueryTriggerInteraction.Ignore) &&
                !(m_Player && wall.collider.transform.IsChildOf(m_Player.transform)))
                m_Back = m_Back.normalized * Mathf.Max(0f, wall.distance - 0.4f);
        }

        static string FindKillerName()
        {
            if (Time.unscaledTime - s_LastHitTime > 3f || !s_LastAttacker)
                return "";
            EnemyStats stats = s_LastAttacker.GetComponentInParent<EnemyStats>();
            if (stats && stats.Definition && !string.IsNullOrEmpty(stats.Definition.DisplayName))
                return stats.Definition.DisplayName;
            string name = s_LastAttacker.name.Replace("(Clone)", "").Trim();
            return name;
        }

        void LateUpdate()
        {
            if (!m_Camera)
                return;
            float t = m_Time;
            float height, pitch, roll, yaw = m_StartYaw;
            Vector3 drift;
            float ground = m_GroundY + 0.22f;
            float knee = Mathf.Min(m_StartPos.y, m_GroundY + 1.0f);

            if (t < k_Freeze)
            {
                // o golpe: um tranco curto para trás
                float u = t / k_Freeze;
                height = m_StartPos.y;
                pitch = m_StartPitch - 4f * Mathf.Sin(u * Mathf.PI);
                roll = m_Side * 3f * u;
                drift = m_Back * 0.15f * u;
            }
            else if (t < k_KneeEnd)
            {
                // cai de joelhos, o olhar desce
                float u = Smooth((t - k_Freeze) / (k_KneeEnd - k_Freeze));
                height = Mathf.Lerp(m_StartPos.y, knee, u);
                pitch = Mathf.Lerp(m_StartPitch, 22f, u);
                roll = Mathf.Lerp(m_Side * 3f, m_Side * 10f, u);
                drift = m_Back * Mathf.Lerp(0.15f, 0.45f, u);
            }
            else if (t < k_Impact)
            {
                // tomba de lado (acelerando), virando para quem matou
                float lin = (t - k_KneeEnd) / (k_Impact - k_KneeEnd);
                float u = lin * lin;
                height = Mathf.Lerp(knee, ground, u);
                pitch = Mathf.Lerp(22f, -4f, u);
                roll = Mathf.Lerp(m_Side * 10f, m_Side * 82f, u);
                yaw = Mathf.LerpAngle(m_StartYaw, m_TargetYaw, Smooth(lin));
                drift = m_Back * Mathf.Lerp(0.45f, 1f, u);
            }
            else
            {
                if (!m_Impacted)
                {
                    m_Impacted = true;
                    m_Source.PlayOneShot(DeathSounds.Thump, 0.7f);
                    m_Source.PlayOneShot(DeathSounds.Static, 0.25f);
                    CameraShake.AddTrauma(0.7f);
                    Burst(0.22f, 0.09f, 12f, 14f);
                    AddCracks(5);
                }

                // quique e assentar; depois, tremidas de servo de vez em quando
                float v = Mathf.Clamp01((t - k_Impact) / (k_Settle - k_Impact));
                height = ground + Mathf.Sin(v * Mathf.PI) * 0.1f * (1f - v);
                pitch = -4f + Mathf.Sin(v * Mathf.PI) * 3f * (1f - v);
                roll = m_Side * 82f + Mathf.Sin(v * Mathf.PI * 2f) * 4f * (1f - v);
                yaw = m_TargetYaw;
                drift = m_Back;
                if (t > k_Settle)
                {
                    if (Time.unscaledTime > m_TwitchUntil + 0.3f && Random.value < Time.unscaledDeltaTime * 1.8f)
                    {
                        m_TwitchUntil = Time.unscaledTime + 0.08f;
                        m_TwitchRoll = Random.Range(-3f, 3f);
                        if (m_Time < k_SoundEnd)
                            m_Source.PlayOneShot(DeathSounds.Static, 0.1f);
                    }
                    if (Time.unscaledTime < m_TwitchUntil)
                        roll += m_TwitchRoll;
                }
            }

            Vector3 pos = new Vector3(m_StartPos.x, height, m_StartPos.z) + new Vector3(drift.x, 0f, drift.z);
            m_Camera.SetPositionAndRotation(pos, Quaternion.Euler(pitch, yaw, roll));
        }

        static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        // ---------- quadro a quadro ----------

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            m_Time += dt;

            // Mundo: trava no golpe, depois anda lento
            CombatTiming.WorldSpeed = m_Time < k_Freeze ? 0f : Mathf.MoveTowards(CombatTiming.WorldSpeed, k_SlowWorld, dt * 2f);
            // Fita parando
            m_Tape = Mathf.Clamp01(m_Time / 1.6f);

            if (m_Time > k_SkipAfter && m_Time < k_CollapseStart && SkipPressed())
            {
                m_Time = k_CollapseStart;
            }

            UpdateHud();
            UpdateScreen();
            UpdateTerminal();
        }

        static bool SkipPressed()
        {
            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;
            return keyboard != null && (keyboard.spaceKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame ||
                                        keyboard.escapeKey.wasPressedThisFrame || keyboard.eKey.wasPressedThisFrame) ||
                   mouse != null && mouse.leftButton.wasPressedThisFrame;
        }

        // ---------- HUD em pane ----------

        void CollectHud()
        {
            foreach (Canvas canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!canvas.isRootCanvas || !canvas.enabled || canvas.GetComponentInParent<GameMenus>())
                    continue;
                var texts = new List<TextMeshProUGUI>();
                canvas.GetComponentsInChildren(false, texts);
                m_HudTexts.AddRange(texts);
                foreach (Transform child in canvas.transform)
                    if (child is RectTransform rect && child.gameObject.activeSelf)
                        m_HudPanels.Add((rect, rect.anchoredPosition, Random.Range(1.2f, 2.8f)));
            }
        }

        void UpdateHud()
        {
            if (m_Time < k_Freeze)
                return;
            float chaos = Mathf.Clamp01((m_Time - k_Freeze) / 2.2f);

            // painéis tremendo em degraus e apagando um a um
            foreach ((RectTransform rect, Vector2 home, float off) in m_HudPanels)
            {
                if (!rect || !rect.gameObject.activeSelf)
                    continue;
                if (m_Time >= off)
                {
                    rect.gameObject.SetActive(false);
                    if (m_Time < k_SoundEnd)
                        m_Source.PlayOneShot(CutsceneSounds.Clip(CutsceneSounds.Glitch), 0.15f);
                    continue;
                }
                bool jump = Random.value < 0.15f + chaos * 0.4f;
                rect.anchoredPosition = jump ? home + new Vector2(Random.Range(-1, 2) * 12f * (1f + chaos * 3f),
                    Random.Range(-1, 2) * 6f * (1f + chaos * 2f)) : home;
            }

            // números e letras embaralhando (cada vez mais)
            if (Time.unscaledTime < m_NextScramble)
                return;
            m_NextScramble = Time.unscaledTime + 0.05f;
            foreach (TextMeshProUGUI text in m_HudTexts)
            {
                if (!text || !text.isActiveAndEnabled || string.IsNullOrEmpty(text.text))
                    continue;
                text.text = Corrupt(text.text, 0.15f + chaos * 0.7f);
            }
        }

        // Troca parte das letras (fora das marcas <...>) por símbolos
        static string Corrupt(string text, float amount)
        {
            var chars = text.ToCharArray();
            bool tag = false;
            for (int i = 0; i < chars.Length; i++)
            {
                if (chars[i] == '<')
                    tag = true;
                if (!tag && chars[i] != ' ' && chars[i] != '\n' && Random.value < amount)
                    chars[i] = char.IsDigit(chars[i]) && Random.value < 0.6f
                        ? (char)('0' + Random.Range(0, 10))
                        : k_Corrupt[Random.Range(0, k_Corrupt.Length)];
                if (chars[i] == '>')
                    tag = false;
            }
            return new string(chars);
        }

        // ---------- tela ----------

        void BuildOverlay()
        {
            m_Canvas = ItemUI.CreateCanvas(transform, "MorteTela", 960);
            Transform root = m_Canvas.transform;

            var screenGo = new GameObject("Imagem", typeof(RectTransform));
            screenGo.transform.SetParent(root, false);
            Stretch((RectTransform)screenGo.transform);
            m_Screen = screenGo.AddComponent<RawImage>();
            m_Screen.raycastTarget = false;
            Shader shader = Resources.Load<Shader>("Cutscene/DeathGlitch");
            if (!shader)
                shader = Shader.Find("Icaro/DeathGlitch");
            if (shader)
            {
                m_Glitch = new Material(shader) { name = "Morte_Pane" };
                m_Screen.material = m_Glitch;
            }
            screenGo.SetActive(false);

            // Rachadura do visor (pixel art feita aqui, no lado do golpe)
            m_CrackTexture = new Texture2D(480, 270, TextureFormat.RGBA32, false)
            {
                name = "Morte_Rachadura", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp,
            };
            m_CrackTexture.SetPixels32(new Color32[480 * 270]);
            m_CrackOrigin = new Vector2(m_Side > 0f ? Random.Range(330, 400) : Random.Range(80, 150), Random.Range(100, 180));
            AddCracks(4);
            var crackGo = new GameObject("Rachadura", typeof(RectTransform));
            crackGo.transform.SetParent(root, false);
            Stretch((RectTransform)crackGo.transform);
            m_Crack = crackGo.AddComponent<RawImage>();
            m_Crack.texture = m_CrackTexture;
            m_Crack.raycastTarget = false;

            m_LogRoot = ItemUI.Rect("Terminal", root, new Vector2(0f, 1f), new Vector2(110f, -110f), new Vector2(1500f, 400f));
            for (int i = 0; i < k_Lines.Length; i++)
            {
                TextMeshProUGUI line = MenuKit.Label("Linha", m_LogRoot, new Vector2(0f, 1f), new Vector2(0f, -i * 44f),
                    new Vector2(1500f, 40f), 30f, TextAlignmentOptions.TopLeft, Tint(k_Lines[i].Color), ItemFonts.Bold);
                line.rectTransform.pivot = new Vector2(0f, 1f);
                line.richText = false;
                line.text = "";
                m_LogLines.Add(line);
            }

            m_Flash = ItemUI.Fill("Clarao", root, 0f, new Color(1f, 1f, 1f, 0f));
            m_Black = ItemUI.Fill("Preto", root, 0f, new Color(0f, 0f, 0f, 0f));
        }

        static Color Tint(int color) => color == 0 ? k_Red : color == 1 ? k_Amber : k_Cyan;

        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
        }

        // A câmera desenha numa textura mostrada com a pane (como a câmera ligando da abertura)
        void BeginScreen()
        {
            if (!m_MainCamera || !m_Glitch)
                return;
            int w = Mathf.Max(16, Screen.width), h = Mathf.Max(16, Screen.height);
            m_Texture = new RenderTexture(w, h, 24) { name = "Morte_Imagem", filterMode = FilterMode.Point };
            m_MainCamera.targetTexture = m_Texture;
            m_Screen.texture = m_Texture;
            m_Screen.gameObject.SetActive(true);

            var clear = new GameObject("Morte_TelaLimpa");
            clear.transform.SetParent(transform, false);
            m_ClearCamera = clear.AddComponent<Camera>();
            m_ClearCamera.cullingMask = 0;
            m_ClearCamera.clearFlags = CameraClearFlags.SolidColor;
            m_ClearCamera.backgroundColor = Color.black;
            m_ClearCamera.depth = -100f;
            m_ClearCamera.useOcclusionCulling = false;
        }

        void EndScreen()
        {
            if (m_MainCamera && m_MainCamera.targetTexture == m_Texture)
                m_MainCamera.targetTexture = null;
            if (m_Texture)
            {
                m_Texture.Release();
                Destroy(m_Texture);
                m_Texture = null;
            }
        }

        // Rajada de pane por 'duration' segundos
        void Burst(float duration, float shift, float split, float block)
        {
            m_BurstUntil = Time.unscaledTime + duration;
            m_BurstShift = shift;
            m_BurstSplit = split;
            m_BurstBlock = block;
        }

        void UpdateScreen()
        {
            // clarão do golpe e o preto do fim
            float flash = m_Time < 0.18f ? 0.85f * (1f - m_Time / 0.18f) : 0f;
            m_Flash.color = new Color(1f, 1f, 1f, Mathf.Ceil(flash * 4f) / 4f);

            float chaos = Mathf.Clamp01((m_Time - k_Freeze) / 2.6f);
            // rajadas cada vez mais frequentes
            if (m_Time > 0.3f && Time.unscaledTime >= m_NextBurst && m_Time < k_CollapseStart)
            {
                m_NextBurst = Time.unscaledTime + Mathf.Lerp(0.55f, 0.12f, chaos) * Random.Range(0.6f, 1.4f);
                Burst(Random.Range(0.04f, 0.14f), Random.Range(0.01f, 0.06f + chaos * 0.06f), Random.Range(2f, 10f),
                    Random.value < 0.3f + chaos * 0.4f ? Random.Range(4f, 18f) : 1f);
                if (Random.value < 0.5f && m_Time < k_SoundEnd)
                    m_Source.PlayOneShot(DeathSounds.Static, 0.06f + chaos * 0.08f);
            }

            bool burst = Time.unscaledTime < m_BurstUntil;
            if (burst)
                m_BurstSeed = Mathf.Floor(Time.unscaledTime * 30f);

            // desligamento
            float collapse = Mathf.Clamp01((m_Time - k_CollapseStart) / (k_CollapseEnd - k_CollapseStart));
            if (collapse > 0f && !m_CollapseSound)
            {
                m_CollapseSound = true;
                m_Source.PlayOneShot(DeathSounds.Collapse, 0.8f);
            }
            // o desligamento logo depois do golpe, acabando junto com a queda
            if (m_Time > 0.35f && !m_PowerDown)
            {
                m_PowerDown = true;
                m_Source.PlayOneShot(DeathSounds.PowerDown, 0.45f);
            }
            if (m_Time > 2.2f && !m_Crack2)
            {
                m_Crack2 = true;
                AddCracks(3);
            }

            if (m_Glitch)
            {
                m_Glitch.SetFloat("_Shift", burst ? m_BurstShift : 0f);
                m_Glitch.SetFloat("_Split", burst ? m_BurstSplit : (m_Time < 0.3f ? 6f : 1f + chaos * 2f));
                m_Glitch.SetFloat("_Block", burst ? m_BurstBlock : 1f);
                m_Glitch.SetFloat("_Levels", burst && m_BurstBlock > 1f ? 6f : 0f);
                m_Glitch.SetFloat("_BandChance", 0.25f + chaos * 0.3f);
                m_Glitch.SetFloat("_Seed", m_BurstSeed);
                m_Glitch.SetFloat("_Desat", Mathf.Lerp(0.15f, 0.75f, chaos));
                m_Glitch.SetFloat("_Red", Mathf.Lerp(0.05f, 0.3f, chaos));
                m_Glitch.SetFloat("_Scan", 0.15f + chaos * 0.2f);
                m_Glitch.SetFloat("_Bright", (m_Time < 0.18f ? 1.6f : 1f) * Mathf.Lerp(1f, 0.7f, chaos));
                m_Glitch.SetFloat("_Collapse", collapse);
            }

            // o terminal e a rachadura somem com o monitor
            float alive = 1f - Mathf.Clamp01(collapse * 2.5f);
            m_Crack.color = new Color(1f, 1f, 1f, alive);
            m_LogRoot.gameObject.SetActive(alive > 0f);
            float black = Mathf.Clamp01((m_Time - k_CollapseEnd) / 0.1f);
            m_Black.color = new Color(0f, 0f, 0f, m_Glitch ? black : Mathf.Clamp01((m_Time - 1.6f) / 1.6f));
        }

        // ---------- rachadura ----------

        Vector2 m_CrackOrigin;
        static readonly Color32 k_CrackLight = new Color32(225, 245, 255, 235);
        static readonly Color32 k_CrackDark = new Color32(10, 14, 20, 200);

        // Linhas quebradas saindo do ponto do golpe, com galhos; claro com contorno escuro (pixel art de 2 px)
        void AddCracks(int count)
        {
            if (!m_CrackTexture)
                return;
            Color32[] pixels = m_CrackTexture.GetPixels32();
            int w = m_CrackTexture.width, h = m_CrackTexture.height;
            for (int k = 0; k < count; k++)
                Crack(pixels, w, h, m_CrackOrigin, Random.Range(0f, 360f), Random.Range(60f, 170f), 2);
            m_CrackTexture.SetPixels32(pixels);
            m_CrackTexture.Apply(false, false);
        }

        static void Crack(Color32[] pixels, int w, int h, Vector2 from, float angle, float length, int depth)
        {
            Vector2 p = from;
            float travelled = 0f;
            while (travelled < length)
            {
                float step = Random.Range(8f, 22f);
                angle += Random.Range(-28f, 28f);
                Vector2 next = p + new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad)) * step;
                Line(pixels, w, h, p, next);
                if (depth > 0 && Random.value < 0.22f)
                    Crack(pixels, w, h, next, angle + Random.Range(35f, 70f) * (Random.value < 0.5f ? -1f : 1f),
                        (length - travelled) * Random.Range(0.25f, 0.55f), depth - 1);
                p = next;
                travelled += step;
            }
        }

        static void Line(Color32[] pixels, int w, int h, Vector2 a, Vector2 b)
        {
            int steps = Mathf.CeilToInt(Vector2.Distance(a, b));
            for (int i = 0; i <= steps; i++)
            {
                Vector2 q = Vector2.Lerp(a, b, i / (float)Mathf.Max(1, steps));
                int x = Mathf.RoundToInt(q.x), y = Mathf.RoundToInt(q.y);
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    Put(pixels, w, h, x + dx, y + dy, k_CrackDark, true);
                Put(pixels, w, h, x, y, k_CrackLight, false);
            }
        }

        static void Put(Color32[] pixels, int w, int h, int x, int y, Color32 c, bool under)
        {
            if (x < 0 || y < 0 || x >= w || y >= h)
                return;
            int i = y * w + x;
            if (under && pixels[i].a > 0)
                return;
            pixels[i] = c;
        }

        // ---------- terminal ----------

        void UpdateTerminal()
        {
            float t = m_Time - k_TermStart;
            float start = 0f;
            for (int i = 0; i < k_Lines.Length; i++)
            {
                (string text, int color, int mode) = k_Lines[i];
                float type = text.Length / k_CharsPerSecond;
                float local = t - start;
                start += type + (mode == 3 ? 0f : 0.12f);
                TextMeshProUGUI line = m_LogLines[i];
                if (local < 0f)
                {
                    line.text = "";
                    continue;
                }

                int count = Mathf.Min(text.Length, Mathf.FloorToInt(local * k_CharsPerSecond));
                if (count > m_Typed[i])
                {
                    m_Typed[i] = count;
                    char c = text[count - 1];
                    if (c != ' ')
                        PlayKey(c == '.' ? CutsceneSounds.KeyDot : CutsceneSounds.Key, 0.22f, Random.Range(0.85f, 1.05f));
                    if (count == text.Length && mode != 3)
                        PlayKey(CutsceneSounds.Warn, 0.2f, color == 0 ? 0.8f : 1f);
                }

                string shown = text.Substring(0, count);
                float after = local - type;
                switch (mode)
                {
                    case 1 when after > 0f:
                        // o fim da linha apodrece
                        shown = shown.Substring(0, Mathf.Max(0, shown.Length - 7)) +
                                Corrupt(shown.Substring(Mathf.Max(0, shown.Length - 7)), Mathf.Clamp01(after * 1.5f));
                        break;
                    case 2 when after > 0f:
                        // trava no meio e repete um pedaço
                        int cut = Mathf.Min(24, text.Length);
                        int loops = Mathf.Min(3, Mathf.FloorToInt(after * 4f));
                        shown = text.Substring(0, cut);
                        for (int k = 0; k < loops; k++)
                            shown += " " + text.Substring(10, cut - 10);
                        if (Random.value < 0.3f)
                            shown = Corrupt(shown, 0.12f);
                        break;
                    case 3 when after > 0f:
                        // barra de desligamento esvaziando
                        const int cells = 10;
                        int left = Mathf.Clamp(cells - Mathf.FloorToInt(after / 0.09f), 0, cells);
                        shown = text + "[" + new string('|', left) + new string('.', cells - left) + "] " + left * 10 + "%";
                        if (left < m_LastCells)
                            PlayKey(CutsceneSounds.Key, 0.2f, 0.6f + left * 0.04f);
                        m_LastCells = left;
                        break;
                }

                bool cursor = i == LastTyped() && Mathf.Repeat(Time.unscaledTime * 3f, 1f) < 0.5f;
                line.text = shown + (cursor ? "_" : "");
                // tremida do texto nas rajadas
                line.rectTransform.anchoredPosition = new Vector2(Time.unscaledTime < m_BurstUntil ? Random.Range(-1, 2) * 8f : 0f,
                    -i * 44f);
            }
        }

        int m_LastCells = 10;

        int LastTyped()
        {
            int last = 0;
            for (int i = 0; i < m_Typed.Length; i++)
                if (m_Typed[i] > 0)
                    last = i;
            return last;
        }

        void PlayKey(string clip, float volume, float pitch)
        {
            if (!m_Keys)
                return;
            m_Keys.pitch = pitch;
            m_Keys.PlayOneShot(CutsceneSounds.Clip(clip), volume);
        }
    }
}
