using Unity.FPS.Gameplay;
using UnityEngine;

namespace Icaro
{
    // Jogador derrubado (o paredão de cristal da ponte do elevador, pedido do usuário em 2026-12-09): voa para trás
    // sem controle como no PlayerThrow, bate no chão e fica caído (a câmera desce perto do chão, tomba de lado e olha
    // um pouco para cima) por 'downTime' segundos; depois levanta e o controle volta. No tempo do jogador (não sofre
    // o multiplicador). Adicionado ao jogador na primeira vez. Desde 2026-12-10 (pedido do usuário) a arma sai da tela
    // do golpe até levantar (WeaponSpriteHUD.Lower/Raise), e a queda no chão treme mais e levanta poeira.
    public class PlayerKnockdown : MonoBehaviour
    {
        const float k_LieHeight = 0.45f;
        const float k_LieRoll = 28f;
        const float k_LiePitch = -18f;
        const float k_FallTime = 0.25f;
        const float k_RiseTime = 0.55f;
        const float k_MaxFlight = 2.5f;

        enum Stage { Flying, Down, Rising }

        PlayerCharacterController m_Controller;
        CharacterController m_Character;
        Transform m_Camera;
        Vector3 m_Velocity;
        Stage m_Stage;
        float m_Time;
        float m_DownTime;
        Vector3 m_CameraPos;
        Quaternion m_CameraRot;
        bool m_DisabledController;

        public static bool Active { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Active = false;

        // velocity: velocidade inicial (m/s); downTime: segundos caído antes de levantar
        public static void Knock(Vector3 velocity, float downTime)
        {
            PlayerCharacterController player = BossTarget.Player;
            if (!player || player.IsDead || PlayerThrow.Active)
                return;
            var knock = player.GetComponent<PlayerKnockdown>();
            if (!knock)
                knock = player.gameObject.AddComponent<PlayerKnockdown>();
            knock.Begin(velocity, downTime);
        }

        void Awake()
        {
            m_Controller = GetComponent<PlayerCharacterController>();
            m_Character = GetComponent<CharacterController>();
        }

        void Begin(Vector3 velocity, float downTime)
        {
            m_Velocity = velocity;
            m_DownTime = Mathf.Max(0.1f, downTime);
            m_Stage = Stage.Flying;
            m_Time = 0f;
            m_Camera = m_Controller && m_Controller.PlayerCamera ? m_Controller.PlayerCamera.transform : null;
            if (m_Camera)
            {
                m_CameraPos = m_Camera.localPosition;
                m_CameraRot = m_Camera.localRotation;
            }

            if (m_Controller && m_Controller.enabled)
            {
                m_Controller.enabled = false;
                m_DisabledController = true;
            }

            Active = true;
            enabled = true;
            CameraShake.AddTrauma(0.8f);
            WeaponSpriteHUD.Lower(this);
        }

        void Update()
        {
            if (!Active)
            {
                enabled = false;
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f)
                return;
            if (m_Controller && m_Controller.IsDead)
            {
                End(false);
                return;
            }

            m_Time += dt;
            switch (m_Stage)
            {
                case Stage.Flying:
                    Fly(dt);
                    break;
                case Stage.Down:
                    Fall(dt);
                    Pose(Mathf.SmoothStep(0f, 1f, m_Time / k_FallTime));
                    if (m_Time >= m_DownTime)
                    {
                        m_Stage = Stage.Rising;
                        m_Time = 0f;
                    }
                    break;
                case Stage.Rising:
                    Fall(dt);
                    Pose(1f - Mathf.SmoothStep(0f, 1f, m_Time / k_RiseTime));
                    if (m_Time >= k_RiseTime)
                        End(true);
                    break;
            }
        }

        // Voo para trás com gravidade; ao bater no chão (ou no fim do tempo), cai deitado
        void Fly(float dt)
        {
            m_Velocity += Physics.gravity * dt;
            m_Velocity.x *= 1f - 0.6f * dt;
            m_Velocity.z *= 1f - 0.6f * dt;
            bool grounded = false;
            if (m_Character && m_Character.enabled)
            {
                CollisionFlags flags = m_Character.Move(m_Velocity * dt);
                if ((flags & CollisionFlags.Sides) != 0)
                {
                    m_Velocity.x *= 0.3f;
                    m_Velocity.z *= 0.3f;
                }
                grounded = (flags & CollisionFlags.Below) != 0 && m_Velocity.y < 0f;
            }

            if (grounded && m_Time > 0.15f || m_Time > k_MaxFlight)
            {
                m_Stage = Stage.Down;
                m_Time = 0f;
                m_Velocity.y = 0f;
                CameraShake.AddTrauma(0.75f);
                EnemySounds.Play(EnemySounds.MossLand, transform.position, 0.6f, 1.3f, 0.05f, 8f);
                // Poeira e pedrinhas onde ele bate no chão
                FxLibrary.GroundShock(transform.position + Vector3.up * 0.05f, 1.6f, FxPalette.Moss);
            }
        }

        // Caído: escorrega um pouco até parar e fica preso ao chão
        void Fall(float dt)
        {
            m_Velocity.x *= Mathf.Max(0f, 1f - 7f * dt);
            m_Velocity.z *= Mathf.Max(0f, 1f - 7f * dt);
            m_Velocity.y = Mathf.Min(0f, m_Velocity.y) + Physics.gravity.y * dt;
            if (m_Character && m_Character.enabled)
            {
                CollisionFlags flags = m_Character.Move(m_Velocity * dt);
                if ((flags & CollisionFlags.Below) != 0)
                    m_Velocity.y = -1f;
            }
        }

        // 0 = em pé (a pose de antes), 1 = deitado
        void Pose(float k)
        {
            if (!m_Camera)
                return;
            m_Camera.localPosition = Vector3.Lerp(m_CameraPos, new Vector3(m_CameraPos.x, k_LieHeight, m_CameraPos.z), k);
            m_Camera.localRotation = Quaternion.Slerp(m_CameraRot, Quaternion.Euler(k_LiePitch, 0f, k_LieRoll), k);
        }

        void End(bool restore)
        {
            Active = false;
            enabled = false;
            WeaponSpriteHUD.Raise(this);
            if (restore && m_Camera)
            {
                m_Camera.localPosition = m_CameraPos;
                m_Camera.localRotation = m_CameraRot;
            }

            if (m_DisabledController && m_Controller && !m_Controller.IsDead)
            {
                m_Controller.enabled = true;
                m_Controller.CharacterVelocity = Vector3.zero;
            }

            m_DisabledController = false;
        }

        void OnDisable()
        {
            if (Active)
                End(true);
        }
    }
}
