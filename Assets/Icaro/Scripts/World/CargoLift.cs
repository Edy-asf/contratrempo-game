using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;

namespace Icaro
{
    // Elevador de cristal dos mineiros na beira do paredão do Bosque (planta v3, pedido do usuário em 2026-11-21; refeito
    // no mesmo dia, sem cabo: a plataforma flutua sobre um cristal lilás). A torre sai do pé do paredão, 100 m abaixo,
    // até a altura da sala 7. Na sala (LiftObjective) o jogador desperta o cristal do altar: ele acende, o feixe corre
    // até a torre, o cristal da plataforma acende e ela sobe do pé até o alto durante a música. Com a sala limpa, em pé
    // nela, G desce; a SnapHeight m do chão o cristal falha (pisca, racha e apaga) e ela cai o resto com um baque e a
    // tela tremendo, sem dano. Só desce uma vez.
    // Desde 2026-12-08 (pedido do usuário) ela não quebra mais: com BreaksOnDescent desligado (o padrão) desce até o chão
    // freando, pousa com o cristal aceso e funciona como elevador normal (no pé, G sobe; no alto, G desce), fora das
    // salas em andamento. A queda continua aqui, desligada, se um dia voltar.
    // Efeitos da ativação (2026-12-09, pedido do usuário): o cristal do altar acende com uma onda no chão, o feixe corre
    // do altar até a coroa (CrystalBeam, feito em jogo entre as posições reais: segue o altar e a torre movidos à mão), a
    // coroa estoura em luz, um segundo feixe desce da coroa até o cristal da plataforma e só então ela acende e sobe,
    // soltando faíscas de cristal; ao chegar, onda e clarão, e os feixes se apagam. O feixe gerado (Beam) não é mais usado.
    // O objeto fica no pé da torre (o chão da plataforma embaixo é o y 0 local); a plataforma é filha e é movida aqui.
    // Quem está em pé nela é levado junto (como a OrbitingPlatform). Roda antes do controle do jogador.
    [DefaultExecutionOrder(-50)]
    public class CargoLift : MonoBehaviour
    {
        enum Phase { Bottom, Rising, Top, Closing, Descending, Failing, Falling, Landed, Ascending }

        [Header("Peças")]
        public Transform Cage;

        [Tooltip("Anéis de runas em volta do cristal da plataforma (giram com ela ligada)")]
        public Transform[] Rings;

        [Tooltip("Cristal aceso e apagado da plataforma (um ou outro)")]
        public GameObject CageCrystal;
        public GameObject CageCrystalDead;
        public Light CageLight;

        [Tooltip("Cristal aceso do altar e o feixe até a torre (ligados ao despertar)")]
        public GameObject AltarCrystal;
        public GameObject Beam;   // feixe gerado (antigo; não acende mais, os feixes são feitos em jogo)

        [Tooltip("Paredes invisíveis da plataforma, ligadas enquanto ela desce")]
        public GameObject Walls;

        public LiftObjective Objective;

        [Header("Percurso (m, local)")]
        [Tooltip("Altura do chão da plataforma no alto (a do tabuleiro da ponte)")]
        public float TopHeight = 100f;

        [Header("Descida")]
        public float DescentSpeed = 6f;
        public float DescentAccel = 2.5f;

        [Tooltip("Ligado: perto do chão o cristal falha e a plataforma cai (o efeito antigo). Desligado: desce e sobe normal")]
        public bool BreaksOnDescent = false;

        [Tooltip("A esta altura do chão o cristal falha")]
        public float SnapHeight = 12f;

        [Tooltip("Quanto o cristal pisca antes de apagar (s); a plataforma treme parada no ar")]
        public float FailTime = 0.9f;

        public float FallGravity = 13f;
        public float LandShake = 1.2f;

        [Tooltip("Giro dos anéis (graus por segundo)")]
        public float RingSpeed = 70f;

        [Header("Efeitos")]
        [Tooltip("Altura do cristal da coroa acima do alto da plataforma (m); usado só sem a luz da coroa")]
        public float CrownAbove = 6.1f;

        [Tooltip("Tempo do feixe do altar até a coroa e da coroa até a plataforma (s)")]
        public float BeamUpTime = 0.8f;
        public float BeamDownTime = 1f;

        static readonly Color k_Lilac = new Color(0.72f, 0.5f, 1f);

        Phase m_Phase = Phase.Bottom;
        Transform m_AltarPoint, m_Crown, m_CageCore;
        Light m_CrownLight;
        float m_CrownBase;
        CrystalBeam m_BeamUp, m_BeamDown;
        ParticleSystem m_Motes;
        float m_Height;
        float m_Speed;
        float m_Timer;
        float m_Glow;
        bool m_GoingUp;
        PlayerCharacterController m_Player;
        CharacterController m_Controller;
        AudioSource m_Hum;
        AudioSource m_OneShot;

        void Start()
        {
            m_Player = FindAnyObjectByType<PlayerCharacterController>();
            if (m_Player)
                m_Controller = m_Player.GetComponent<CharacterController>();
            if (Walls)
                Walls.SetActive(false);

            m_Hum = MakeSource("Zumbido", true);
            m_Hum.clip = LiftSounds.Hum;
            m_OneShot = MakeSource("Sons", false);
            SetLit(false);
            if (AltarCrystal)
                AltarCrystal.SetActive(false);
            if (Beam)
                Beam.SetActive(false);
            Place(0f);
            SetupFx();
        }

        // Pontos dos efeitos pelas peças como estão na cena (com os ajustes manuais)
        void SetupFx()
        {
            Light altarLight = AltarCrystal ? AltarCrystal.GetComponentInChildren<Light>(true) : null;
            m_AltarPoint = altarLight ? altarLight.transform : Objective && Objective.Lever ? Objective.Lever : null;
            Transform crown = transform.parent ? transform.parent.Find("Elevador_Luz_Coroa") : null;
            m_CrownLight = crown ? crown.GetComponent<Light>() : null;
            if (m_CrownLight)
                m_CrownBase = m_CrownLight.intensity;
            if (!crown)
            {
                crown = new GameObject("Coroa_Ponto").transform;
                crown.SetParent(transform, false);
                crown.localPosition = Vector3.up * (TopHeight + CrownAbove);
            }
            m_Crown = crown;
            m_CageCore = CageLight ? CageLight.transform : Cage;

            Color beam = new Color(0.8f, 0.45f, 1f) * 3f;
            if (m_AltarPoint)
                m_BeamUp = CrystalBeam.Create(transform, "Feixe_Altar_Coroa", m_AltarPoint, m_Crown, 0.16f, beam);
            if (m_CageCore)
                m_BeamDown = CrystalBeam.Create(transform, "Feixe_Coroa_Plataforma", m_Crown, m_CageCore, 0.12f, beam);
            if (m_BeamUp)
                m_BeamUp.FromOffset = Vector3.up * 0.35f;

            // Poeira de cristal caindo do cristal da plataforma enquanto ela anda
            if (m_CageCore)
            {
                FxPalette p = FxPalette.Lilac;
                FxSystem motes = FxSystem.Create(m_CageCore, "Faiscas_Cristal", FxMaterials.Additive(FxTextures.Dot, 3))
                    .Rate(22f, 1f, true).Sphere(0.7f).Speed(0.2f, 0.9f).Life(0.8f, 1.6f).Size(0.06f, 0.13f)
                    .Gravity(0.12f).Drag(0.6f).Color(p.Hot, p.Core).Fade(0.4f, 3, p.Hot, p.Core, p.Rim);
                m_Motes = motes.System;
            }
        }

        Vector3 CrystalAt => m_CageCore ? m_CageCore.position : Cage ? Cage.position : transform.position;

        // Clarão de cristal num ponto: luz, faíscas e (no chão) a onda
        static void Burst(Vector3 at, float size, Vector3? ground = null)
        {
            FxLights.Flash(at, k_Lilac, 9f * size, 12f * size, 0.5f);
            FxLibrary.Sparks(at, Vector3.up, FxPalette.Lilac, 24, size);
            if (ground.HasValue)
                FxLibrary.GroundShock(ground.Value, 3f * size, FxPalette.Lilac);
        }
        AudioSource MakeSource(string name, bool loop)
        {
            Transform parent = Cage ? Cage : transform;
            var source = new GameObject(name).AddComponent<AudioSource>();
            source.transform.SetParent(parent, false);
            source.transform.localPosition = Vector3.up * 0.5f;
            source.loop = loop;
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 6f;
            source.maxDistance = 160f;
            source.dopplerLevel = 0f;
            source.outputAudioMixerGroup = AudioUtility.GetAudioGroup(AudioUtility.AudioGroups.EnemyAttack);
            return source;
        }

        void OnDisable() => InteractPrompt.Set(this, null);

        // O jogador despertou o cristal do altar: o feixe corre até a torre e a plataforma acende e começa a subir
        public void WinchStarted()
        {
            if (AltarCrystal)
                AltarCrystal.SetActive(true);
            if (m_Phase == Phase.Bottom)
                m_Phase = Phase.Rising;
            Play(LiftSounds.Chime, 0.7f);

            // O cristal do altar acende com uma onda no chão; o feixe corre até a coroa
            Vector3 altar = m_AltarPoint ? m_AltarPoint.position : transform.position;
            Vector3 foot = Objective && Objective.Lever ? Objective.Lever.position : altar + Vector3.down * 2.5f;
            Burst(altar, 1f, foot);
            EnemySounds.Play(EnemySounds.PlasmaCharge, altar, 0.7f, 0.7f, 0f, 30f);
            CameraShake.AddTrauma(0.15f);
            if (m_BeamUp)
                m_BeamUp.Shoot(BeamUpTime, CrownReached);
            else
                CrownReached();
        }

        // A coroa estoura em luz e manda o feixe para baixo, até o cristal da plataforma
        void CrownReached()
        {
            if (m_Crown)
            {
                FxLights.Flash(m_Crown.position, k_Lilac, 14f, 26f, 0.8f);
                FxLibrary.Sparks(m_Crown.position, Vector3.down, FxPalette.Lilac, 40, 1.6f);
                EnemySounds.Play(EnemySounds.PlasmaCharge, m_Crown.position, 0.8f, 1.1f, 0f, 80f);
            }
            if (m_BeamDown)
                m_BeamDown.Shoot(BeamDownTime, CageReached);
            else
                CageReached();
        }

        // O cristal da plataforma acende: clarão, onda no pé da torre e o zumbido
        void CageReached()
        {
            if (m_Phase == Phase.Rising || m_Phase == Phase.Top)
                SetLit(true);
            Burst(CrystalAt, 1.2f, Cage ? Cage.position : (Vector3?)null);
            Play(LiftSounds.Pulse, 1f);
        }

        // A plataforma chegou no alto (fim da música)
        public void Arrived()
        {
            if (m_Phase != Phase.Rising && m_Phase != Phase.Bottom)
                return;
            m_Phase = Phase.Top;
            SetLit(true);
            Place(TopHeight);
            Play(LiftSounds.Chime, 0.9f);
            Burst(CrystalAt, 1.3f, Cage ? Cage.position : (Vector3?)null);
            CameraShake.AddTrauma(0.2f);
            if (m_BeamUp)
                m_BeamUp.Fade(1.2f);
            if (m_BeamDown)
                m_BeamDown.Fade(0.6f);
        }

        void Play(AudioClip clip, float volume)
        {
            if (m_OneShot && clip)
                m_OneShot.PlayOneShot(clip, volume);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
                return;

            float before = m_Height;
            switch (m_Phase)
            {
                case Phase.Rising:
                    if (Objective)
                        Place(Mathf.Max(m_Height, TopHeight * Objective.Progress));
                    break;
                case Phase.Top:
                    UpdateBoarding();
                    break;
                case Phase.Closing:
                    m_Timer += dt;
                    if (m_Timer >= 1.2f)
                    {
                        m_Phase = m_GoingUp ? Phase.Ascending : Phase.Descending;
                        m_Speed = 0f;
                    }
                    break;
                case Phase.Descending:
                    if (BreaksOnDescent)
                    {
                        m_Speed = Mathf.MoveTowards(m_Speed, DescentSpeed, DescentAccel * dt);
                        Place(Mathf.Max(SnapHeight, m_Height - m_Speed * dt));
                        if (m_Height <= SnapHeight + 0.001f)
                            BeginFailing();
                        break;
                    }

                    // Desce freando para parar no chão
                    m_Speed = Mathf.Min(Mathf.MoveTowards(m_Speed, DescentSpeed, DescentAccel * dt),
                        Mathf.Max(0.4f, Mathf.Sqrt(2f * DescentAccel * m_Height)));
                    Place(Mathf.Max(0f, m_Height - m_Speed * dt));
                    if (m_Height <= 0.001f)
                        Arrive(Phase.Landed);
                    break;
                case Phase.Ascending:
                    m_Speed = Mathf.Min(Mathf.MoveTowards(m_Speed, DescentSpeed, DescentAccel * dt),
                        Mathf.Max(0.4f, Mathf.Sqrt(2f * DescentAccel * (TopHeight - m_Height))));
                    Place(Mathf.Min(TopHeight, m_Height + m_Speed * dt));
                    if (m_Height >= TopHeight - 0.001f)
                        Arrive(Phase.Top);
                    break;
                case Phase.Landed:
                    if (!BreaksOnDescent)
                        UpdateBoarding();
                    break;
                case Phase.Failing:
                    UpdateFailing(dt);
                    break;
                case Phase.Falling:
                    m_Speed += FallGravity * dt;
                    Place(Mathf.Max(0f, m_Height - m_Speed * dt));
                    if (m_Height <= 0f)
                        Land();
                    break;
            }

            float moved = m_Height - before;
            SpinRings(dt);
            Carry(moved);
            UpdateHum();
            UpdateFx();
        }

        // Parou num dos dois pontos (descida ou subida normal): pousa sem tremer, com o cristal aceso
        void Arrive(Phase phase)
        {
            m_Phase = phase;
            m_Speed = 0f;
            Place(phase == Phase.Top ? TopHeight : 0f);
            Play(LiftSounds.Chime, 0.8f);
            if (Walls)
                Walls.SetActive(false);
            FxLights.Flash(CrystalAt, k_Lilac, 6f, 9f, 0.4f);
            if (Cage)
                FxLibrary.GroundShock(Cage.position, 2.6f, FxPalette.Lilac);
        }

        // Faíscas da plataforma andando; a luz da coroa pulsa enquanto o feixe a liga à plataforma
        void UpdateFx()
        {
            bool moving = m_Glow > 0f && (m_Phase == Phase.Rising && m_Height > 0.01f || m_Phase == Phase.Descending ||
                                          m_Phase == Phase.Ascending);
            if (m_Motes)
            {
                if (moving && !m_Motes.isEmitting)
                    m_Motes.Play();
                else if (!moving && m_Motes.isEmitting)
                    m_Motes.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            }

            if (m_CrownLight)
            {
                bool linked = m_BeamDown && m_BeamDown.Visible;
                m_CrownLight.intensity = linked
                    ? m_CrownBase * (1.8f + 0.5f * Mathf.Sin(Time.time * 5f))
                    : Mathf.MoveTowards(m_CrownLight.intensity, m_CrownBase, Time.deltaTime * 4f);
            }
        }

        // No alto (com a sala limpa) ou no pé depois da descida: em pé na plataforma, G desce ou sobe. Durante uma sala
        // em andamento ela fica parada
        void UpdateBoarding()
        {
            bool ready = Objective == null || Objective.Complete && !(RoomManager.Active && RoomManager.Active.Objective == Objective);
            if (m_Phase == Phase.Landed)
                ready = RoomManager.Active == null;
            bool on = ready && OnCage();
            bool up = m_Phase == Phase.Landed;
            InteractPrompt.Set(this, on ? (up ? "Subir no elevador" : "Descer no elevador") : null);
            if (on && InteractPrompt.Pressed)
            {
                InteractPrompt.Set(this, null);
                m_GoingUp = up;
                m_Phase = Phase.Closing;
                m_Timer = 0f;
                if (Walls)
                    Walls.SetActive(true);
                Play(LiftSounds.Chime, 0.8f);
            }
        }

        // O cristal falha: pisca cada vez mais rápido, a plataforma treme parada e ele racha e apaga
        void BeginFailing()
        {
            m_Phase = Phase.Failing;
            m_Timer = 0f;
            m_Speed = 0f;
            Play(LiftSounds.Falter, 1f);
            CameraShake.AddTrauma(0.2f);
        }

        void UpdateFailing(float dt)
        {
            m_Timer += dt;
            float k = Mathf.Clamp01(m_Timer / Mathf.Max(0.05f, FailTime));
            float rate = Mathf.Lerp(6f, 22f, k);
            SetLit(Mathf.Repeat(m_Timer * rate, 1f) > 0.35f + 0.3f * k);
            if (m_Timer < FailTime)
                return;
            SetLit(false);
            if (Beam)
                Beam.SetActive(false);
            if (m_BeamUp)
                m_BeamUp.Fade(0.2f);
            if (m_BeamDown)
                m_BeamDown.Fade(0.2f);
            m_Phase = Phase.Falling;
            Play(LiftSounds.Crack, 1f);
            CameraShake.AddTrauma(0.35f);
        }

        void Land()
        {
            m_Phase = Phase.Landed;
            m_Speed = 0f;
            Play(LiftSounds.Thump, 1f);
            CameraShake.AddTrauma(LandShake);
            if (Walls)
                Walls.SetActive(false);
        }

        void SetLit(bool lit)
        {
            m_Glow = lit ? 1f : 0f;
            if (CageCrystal)
                CageCrystal.SetActive(lit);
            if (CageCrystalDead)
                CageCrystalDead.SetActive(!lit);
            if (CageLight)
                CageLight.enabled = lit;
        }

        void Place(float height)
        {
            m_Height = height;
            if (Cage)
                Cage.localPosition = new Vector3(0f, height, 0f);
        }

        // Os anéis giram com o cristal aceso (um para cada lado), mais rápido andando
        void SpinRings(float dt)
        {
            if (Rings == null || m_Glow <= 0f || m_Phase == Phase.Bottom || m_Phase == Phase.Falling)
                return;
            bool moving = m_Phase == Phase.Rising || m_Phase == Phase.Descending || m_Phase == Phase.Ascending;
            float speed = RingSpeed * (moving ? 1.8f : 1f) * dt;
            for (int i = 0; i < Rings.Length; i++)
                if (Rings[i])
                    Rings[i].Rotate(Vector3.up, i % 2 == 0 ? speed : -speed * 1.4f, Space.Self);
        }

        void UpdateHum()
        {
            if (!m_Hum)
                return;
            bool on = m_Glow > 0f && m_Phase != Phase.Bottom && m_Phase != Phase.Falling;
            if (on && !m_Hum.isPlaying)
                m_Hum.Play();
            else if (!on && m_Hum.isPlaying)
                m_Hum.Stop();
            bool moving = m_Phase == Phase.Rising || m_Phase == Phase.Descending || m_Phase == Phase.Ascending;
            m_Hum.pitch = moving ? 1.08f : 0.94f;
            m_Hum.volume = moving ? 0.6f : 0.35f;
        }

        // Quem está em pé na plataforma desce (ou sobe) junto
        void Carry(float moved)
        {
            if (Mathf.Abs(moved) < 1e-5f)
                return;
            Physics.SyncTransforms();
            if (!m_Controller || !m_Controller.enabled || !OnCage(true))
                return;
            m_Controller.Move(Vector3.up * moved);
        }

        bool OnCage(bool loose = false)
        {
            if (!m_Player || !Cage || !m_Player.IsGrounded && !loose)
                return false;
            Vector3 feet = m_Player.transform.position + Vector3.up * 0.3f;
            return Physics.Raycast(feet, Vector3.down, out RaycastHit hit, loose ? 1.6f : 0.8f, ~0,
                       QueryTriggerInteraction.Ignore) && hit.collider.transform.IsChildOf(Cage);
        }
    }
}
