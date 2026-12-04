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
    // O objeto fica no pé da torre (o chão da plataforma embaixo é o y 0 local); a plataforma é filha e é movida aqui.
    // Quem está em pé nela é levado junto (como a OrbitingPlatform). Roda antes do controle do jogador.
    [DefaultExecutionOrder(-50)]
    public class CargoLift : MonoBehaviour
    {
        enum Phase { Bottom, Rising, Top, Closing, Descending, Failing, Falling, Landed }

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
        public GameObject Beam;

        [Tooltip("Paredes invisíveis da plataforma, ligadas enquanto ela desce")]
        public GameObject Walls;

        public LiftObjective Objective;

        [Header("Percurso (m, local)")]
        [Tooltip("Altura do chão da plataforma no alto (a do tabuleiro da ponte)")]
        public float TopHeight = 100f;

        [Header("Descida")]
        public float DescentSpeed = 6f;
        public float DescentAccel = 2.5f;

        [Tooltip("A esta altura do chão o cristal falha")]
        public float SnapHeight = 12f;

        [Tooltip("Quanto o cristal pisca antes de apagar (s); a plataforma treme parada no ar")]
        public float FailTime = 0.9f;

        public float FallGravity = 13f;
        public float LandShake = 1.2f;

        [Tooltip("Giro dos anéis (graus por segundo)")]
        public float RingSpeed = 70f;

        Phase m_Phase = Phase.Bottom;
        float m_Height;
        float m_Speed;
        float m_Timer;
        float m_Glow;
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
            if (Beam)
                Beam.SetActive(true);
            SetLit(true);
            Play(LiftSounds.Pulse, 1f);
            Play(LiftSounds.Chime, 0.7f);
            if (m_Phase == Phase.Bottom)
                m_Phase = Phase.Rising;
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
                        m_Phase = Phase.Descending;
                        m_Speed = 0f;
                    }
                    break;
                case Phase.Descending:
                    m_Speed = Mathf.MoveTowards(m_Speed, DescentSpeed, DescentAccel * dt);
                    Place(Mathf.Max(SnapHeight, m_Height - m_Speed * dt));
                    if (m_Height <= SnapHeight + 0.001f)
                        BeginFailing();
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
        }

        // No alto, com a sala limpa: em pé na plataforma, G desce
        void UpdateBoarding()
        {
            bool ready = Objective == null || Objective.Complete && !(RoomManager.Active && RoomManager.Active.Objective == Objective);
            bool on = ready && OnCage();
            InteractPrompt.Set(this, on ? "Descer no elevador" : null);
            if (on && InteractPrompt.Pressed)
            {
                InteractPrompt.Set(this, null);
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
            if (Rings == null || m_Glow <= 0f || m_Phase == Phase.Bottom || m_Phase == Phase.Falling ||
                m_Phase == Phase.Landed)
                return;
            bool moving = m_Phase == Phase.Rising || m_Phase == Phase.Descending;
            float speed = RingSpeed * (moving ? 1.8f : 1f) * dt;
            for (int i = 0; i < Rings.Length; i++)
                if (Rings[i])
                    Rings[i].Rotate(Vector3.up, i % 2 == 0 ? speed : -speed * 1.4f, Space.Self);
        }

        void UpdateHum()
        {
            if (!m_Hum)
                return;
            bool on = m_Glow > 0f && m_Phase != Phase.Bottom && m_Phase != Phase.Falling && m_Phase != Phase.Landed;
            if (on && !m_Hum.isPlaying)
                m_Hum.Play();
            else if (!on && m_Hum.isPlaying)
                m_Hum.Stop();
            bool moving = m_Phase == Phase.Rising || m_Phase == Phase.Descending;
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
