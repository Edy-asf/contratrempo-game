using System.Reflection;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Icaro
{
    // Agachar segurando ou alternando e o deslize do Ícaro (pedido do usuário em 2026-11-13).
    // - Agachar: o Microgame alterna ao apertar a tecla. Com GameSettings.CrouchHold, soltar a tecla levanta (tenta de
    //   novo enquanto houver teto em cima).
    // - Deslize: correndo (Shift) no chão, rápido o bastante (SlideMinSpeedRatio), apertar Agachar desliza na direção do
    //   movimento, começando a SlideSpeedBoost x a corrida (ou mais, se já vinha mais rápido) e freando até a velocidade de
    //   andar agachado em ~SlideDuration; ladeira abaixo acelera, acima freia; dá para virar um pouco (SlideSteer). Para ao
    //   soltar a tecla (segurando) ou ao apertar de novo (alternando), ao pular ou quando a velocidade cai (fica agachado;
    //   segurando o Shift no modo alternar, levanta e volta a correr, pronto para outro deslize).
    // - No ar: pular (correndo ou do deslize) ou sair de uma beira mantém a velocidade, também agachando no ar (piso do MaxSpeedInAir pelo
    //   PlayerStats.AirSpeedFloor, que só deixa cair, nunca crescer); agachar no ar com velocidade dá o impulso do deslize na
    //   hora, ainda no ar (uma vez por pulo), e o jogador já cai deslizando; cair deslizando logo depois de pular de um deslize soma SlideChainBonus (encadear), até
    //   o teto SlideSpeedCapRatio x a corrida, com SlideCooldown entre um deslize e outro.
    // Como funciona sem editar o Microgame: roda antes do PlayerCharacterController; durante o deslize desliga a ação
    // "Player/Sprint" (senão correr levanta o jogador) e zera o MovementSharpnessOnGround (o controlador mantém a
    // velocidade que este componente põe). O PlayerStats adiciona este componente. O jogador não sofre o multiplicador.
    [DefaultExecutionOrder(-50)]
    [RequireComponent(typeof(PlayerCharacterController))]
    public class PlayerSlide : MonoBehaviour
    {
        const float k_LandSpeedGrace = 0.5f;

        static MethodInfo s_SetCrouching;

        public bool IsSliding { get; private set; }
        public float SlideSpeed => m_Speed;

        PlayerCharacterController m_Controller;
        CharacterController m_Character;
        PlayerInputHandler m_Input;
        PlayerStats m_Stats;
        CombatBalance m_Balance;
        InputAction m_Sprint;
        InputAction m_Crouch;

        float m_BaseSharpness;
        bool m_SharpnessZeroed;
        bool m_SprintBlocked;
        bool m_WaitSprintRelease;
        bool m_Armed;

        Vector3 m_Direction;
        float m_Speed;
        float m_LastSlideEnd = -10f;

        bool m_WasGrounded;
        float m_Carry;
        bool m_CarryFromSlide;
        float m_LandTime = -10f;
        bool m_ChainReady;
        bool m_AirBoosted;

        float Sprint => m_Controller.MaxSpeedOnGround * m_Controller.SprintSpeedModifier;
        float CrouchSpeed => m_Controller.MaxSpeedOnGround * m_Controller.MaxSpeedCrouchedRatio;
        float Cap => Sprint * (m_Balance ? m_Balance.SlideSpeedCapRatio : 1.6f);

        void Awake()
        {
            m_Controller = GetComponent<PlayerCharacterController>();
            m_Character = GetComponent<CharacterController>();
            m_Input = GetComponent<PlayerInputHandler>();
            m_Stats = GetComponent<PlayerStats>();
            s_SetCrouching ??= typeof(PlayerCharacterController).GetMethod("SetCrouchingState",
                BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(bool), typeof(bool) }, null);
        }

        void Start()
        {
            var balance = GetComponent<PlayerBalance>();
            m_Balance = balance ? balance.Balance : null;
            m_Sprint = InputSystem.actions ? InputSystem.actions.FindAction("Player/Sprint") : null;
            m_Crouch = InputSystem.actions ? InputSystem.actions.FindAction("Player/Crouch") : null;
            m_BaseSharpness = m_Controller.MovementSharpnessOnGround;
            m_WasGrounded = m_Controller.IsGrounded;
        }

        void OnDisable() => ResetAll();

        void OnDestroy() => ResetAll();

        void ResetAll()
        {
            IsSliding = false;
            m_Armed = false;
            m_WaitSprintRelease = false;
            SetSharpnessZero(false);
            SetSprintBlocked(false);
            m_Carry = 0f;
            m_AirBoosted = false;
            if (m_Stats)
                m_Stats.AirSpeedFloor = 0f;
        }

        void Update()
        {
            if (!m_Controller || !m_Controller.enabled || m_Input == null || !m_Input.CanProcessInput() ||
                m_Controller.IsDead)
            {
                if (IsSliding || m_Armed || m_SprintBlocked || m_SharpnessZeroed)
                    ResetAll();
                m_WasGrounded = m_Controller && m_Controller.IsGrounded;
                return;
            }

            bool grounded = m_Controller.IsGrounded;
            bool hold = GameSettings.CrouchHold;
            bool crouchHeld = m_Crouch != null && m_Crouch.IsPressed();
            bool crouchPressed = m_Crouch != null && m_Crouch.WasPressedThisFrame();
            bool sprintHeld = PhysicallyPressed(m_Sprint);
            Vector3 velocity = m_Controller.CharacterVelocity;
            float horizontal = Vector3.ProjectOnPlane(velocity, Vector3.up).magnitude;
            float minSpeed = m_Controller.MaxSpeedOnGround * (m_Balance ? m_Balance.SlideMinSpeedRatio : 0.75f);

            if (m_WaitSprintRelease && !sprintHeld)
                m_WaitSprintRelease = false;

            // Segurando: soltar a tecla levanta (o Microgame só alterna ao apertar)
            if (hold && !crouchHeld && m_Controller.IsCrouching && !crouchPressed)
                SetCrouching(false);

            // Pousou
            if (grounded && !m_WasGrounded)
            {
                m_LandTime = Time.time;
                // o impulso (e o bônus de encadear) já veio no ar: o deslize do pouso não soma de novo
                m_ChainReady = m_CarryFromSlide && !m_AirBoosted;
                m_Carry = 0f;
                m_CarryFromSlide = false;
            }

            if (IsSliding)
            {
                if (!grounded)
                {
                    // Pulou ou saiu de uma beira deslizando: a velocidade vai junto para o ar
                    LeaveGround(horizontal, true);
                    EndSlide(false);
                }
                else if (!m_Controller.IsCrouching)
                    EndSlide(false);
                else
                    UpdateSlide(velocity);
            }
            else if (grounded)
            {
                // Pousou armado (agachado no ar) ou apertou agachar correndo
                bool cooled = Time.time >= m_LastSlideEnd + (m_Balance ? m_Balance.SlideCooldown : 0.35f);
                bool landed = m_Armed && m_Controller.IsCrouching && Time.time - m_LandTime <= k_LandSpeedGrace;
                bool fresh = crouchPressed && !m_Controller.IsCrouching && sprintHeld && !m_WaitSprintRelease;
                if (cooled && (landed || fresh) && horizontal >= minSpeed)
                {
                    float chainWindow = m_Balance ? m_Balance.SlideChainWindow : 0.5f;
                    bool chain = m_ChainReady && Time.time - m_LandTime <= chainWindow;
                    StartSlide(velocity, horizontal, chain, !(landed && m_AirBoosted));
                }
                else if (m_Armed)
                {
                    m_Armed = false;
                    SetSharpnessZero(false);
                }

                m_AirBoosted = false;
                m_ChainReady = m_ChainReady && Time.time - m_LandTime <= (m_Balance ? m_Balance.SlideChainWindow : 0.5f);
            }
            else
            {
                // No ar: a velocidade que veio do chão só cai (paredes), nunca cresce
                if (!m_WasGrounded)
                    m_Carry = Mathf.Min(m_Carry, horizontal);
                else
                    LeaveGround(horizontal, false);

                // Agachado no ar (ou vai ficar, neste quadro) com velocidade: já cai deslizando
                bool willCrouch = hold ? crouchHeld : m_Controller.IsCrouching ^ crouchPressed;
                bool arm = willCrouch && horizontal >= minSpeed;
                if (arm != m_Armed)
                {
                    m_Armed = arm;
                    // sem amortecer no quadro do pouso (o controlador vê o chão antes deste componente)
                    SetSharpnessZero(arm);
                    if (arm && !m_AirBoosted &&
                        Time.time >= m_LastSlideEnd + (m_Balance ? m_Balance.SlideCooldown : 0.35f))
                        AirBoost(velocity, horizontal);
                }
            }

            // Correr levanta o jogador: fica desligado deslizando, armado, segurando agachar (no modo segurar) e, depois
            // de um deslize que acabou parado, até soltar o Shift
            bool block = IsSliding || m_Armed || (hold && crouchHeld) ||
                         (m_WaitSprintRelease && m_Controller.IsCrouching);
            SetSprintBlocked(block);

            UpdateAirFloor(sprintHeld && !block);
            m_WasGrounded = grounded;
        }

        // Agachou no ar com velocidade: o impulso do deslize vem na hora, no ar (pedido do usuário em 2026-11-14), uma
        // vez por pulo; mantido pelo piso do ar (m_Carry), com o bônus de encadear se o pulo saiu de um deslize
        void AirBoost(Vector3 velocity, float horizontal)
        {
            Vector3 flat = Vector3.ProjectOnPlane(velocity, Vector3.up);
            if (flat.sqrMagnitude < 0.01f)
                return;
            float speed = Mathf.Max(horizontal, Sprint * (m_Balance ? m_Balance.SlideSpeedBoost : 1.1f));
            if (m_CarryFromSlide)
                speed += m_Balance ? m_Balance.SlideChainBonus : 1.5f;
            speed = Mathf.Min(speed, Cap);
            m_AirBoosted = true;
            if (speed <= horizontal + 0.01f)
                return;
            m_Controller.CharacterVelocity = flat.normalized * speed + Vector3.up * velocity.y;
            m_Carry = speed;
            UiSounds.Play(UiSounds.Whoosh, 0.35f, m_CarryFromSlide ? 0.8f : 0.65f);
        }

        void LeaveGround(float horizontal, bool fromSlide)
        {
            // Também num pulo comum: agachar no ar desliga a corrida, e o controlador cortaria a velocidade para a de
            // andar no ar (o jogador caía reto); o piso mantém o arco do pulo (pedido do usuário em 2026-11-14)
            m_CarryFromSlide = fromSlide;
            m_Carry = Mathf.Min(horizontal, Cap);
        }

        // O controlador limita a velocidade no ar a MaxSpeedInAir x (1,5 correndo); o piso deixa a velocidade trazida
        void UpdateAirFloor(bool sprinting)
        {
            if (!m_Stats)
                return;
            float floor = 0f;
            if (!m_Controller.IsGrounded && m_Carry > 0f)
                floor = m_Carry / (sprinting ? m_Controller.SprintSpeedModifier : 1f);
            m_Stats.AirSpeedFloor = floor;
        }

        void StartSlide(Vector3 velocity, float horizontal, bool chain, bool boosted = true)
        {
            float boost = m_Balance ? m_Balance.SlideSpeedBoost : 1.1f;
            float speed = boosted ? Mathf.Max(horizontal, Sprint * boost) : horizontal;
            if (chain)
                speed += m_Balance ? m_Balance.SlideChainBonus : 1.5f;
            m_Speed = Mathf.Min(speed, Cap);

            Vector3 dir = Vector3.ProjectOnPlane(velocity, Vector3.up);
            if (dir.sqrMagnitude < 0.01f)
                dir = transform.forward;
            m_Direction = dir.normalized;

            IsSliding = true;
            m_Armed = false;
            m_ChainReady = false;
            SetSharpnessZero(true);
            SetSprintBlocked(true);
            UiSounds.Play(UiSounds.Whoosh, 0.35f, chain ? 0.8f : 0.65f);
            ApplyVelocity();
        }

        void UpdateSlide(Vector3 velocity)
        {
            float dt = Time.deltaTime;

            // Bateu em algo: o controlador projetou a velocidade na parede
            float actual = velocity.magnitude;
            if (actual + 0.05f < m_Speed)
                m_Speed = actual;
            Vector3 flat = Vector3.ProjectOnPlane(velocity, Vector3.up);
            if (flat.sqrMagnitude > 0.25f)
                m_Direction = flat.normalized;

            // Virar um pouco para onde o jogador aponta o movimento
            Vector3 input = transform.TransformVector(m_Input.GetMoveInput());
            input = Vector3.ProjectOnPlane(input, Vector3.up);
            if (input.sqrMagnitude > 0.01f)
            {
                float steer = (m_Balance ? m_Balance.SlideSteer : 70f) * Mathf.Deg2Rad * dt;
                m_Direction = Vector3.RotateTowards(m_Direction, input.normalized, steer, 0f).normalized;
            }

            // Atrito: da corrida até a velocidade agachado em SlideDuration; a ladeira soma ou tira
            float duration = m_Balance ? m_Balance.SlideDuration : 1.4f;
            float friction = Mathf.Max(0.1f, (Sprint - CrouchSpeed) / duration);
            m_Speed -= friction * dt;
            Vector3 normal = GroundNormal();
            Vector3 downhill = Vector3.ProjectOnPlane(Vector3.down * m_Controller.GravityDownForce, normal);
            Vector3 along = Vector3.ProjectOnPlane(m_Direction, normal).normalized;
            m_Speed += Vector3.Dot(downhill, along) * (m_Balance ? m_Balance.SlideSlopeGravity : 1f) * dt;
            m_Speed = Mathf.Min(m_Speed, Cap);

            if (m_Speed <= CrouchSpeed)
            {
                // Perdeu a velocidade: fica agachado (no modo alternar, correr só levanta depois de soltar o Shift)
                m_Speed = CrouchSpeed;
                ApplyVelocity();
                EndSlide(true);
                return;
            }

            ApplyVelocity();
        }

        void ApplyVelocity()
        {
            Vector3 along = Vector3.ProjectOnPlane(m_Direction, GroundNormal()).normalized;
            if (along.sqrMagnitude < 0.01f)
                along = m_Direction;
            m_Controller.CharacterVelocity = along * m_Speed;
        }

        void EndSlide(bool stopped)
        {
            IsSliding = false;
            m_LastSlideEnd = Time.time;
            SetSharpnessZero(false);
            // Segurando o Shift, o deslize que acabou parado levanta e volta a correr (o Microgame levanta ao correr),
            // pronto para o próximo deslize (pedido do usuário em 2026-11-14: antes ficava agachado até soltar o Shift)
        }

        Vector3 GroundNormal()
        {
            Vector3 from = transform.position + Vector3.up * 0.5f;
            if (Physics.Raycast(from, Vector3.down, out RaycastHit hit, 1.6f, m_Controller.GroundCheckLayers,
                    QueryTriggerInteraction.Ignore))
                return hit.normal;
            return Vector3.up;
        }

        void SetCrouching(bool crouched)
        {
            if (s_SetCrouching != null)
                s_SetCrouching.Invoke(m_Controller, new object[] { crouched, false });
        }

        void SetSharpnessZero(bool zero)
        {
            if (!m_Controller || zero == m_SharpnessZeroed)
                return;
            if (zero)
                m_BaseSharpness = m_Controller.MovementSharpnessOnGround;
            m_Controller.MovementSharpnessOnGround = zero ? 0f : m_BaseSharpness;
            m_SharpnessZeroed = zero;
        }

        void SetSprintBlocked(bool blocked)
        {
            if (m_Sprint == null || blocked == m_SprintBlocked)
                return;
            if (blocked)
                m_Sprint.Disable();
            else
            {
                // A ação é um Button sem verificação de estado inicial: religada, não via o Shift já segurado e o
                // jogador só voltava a correr soltando e apertando de novo (pedido do usuário em 2026-11-14)
                m_Sprint.wantsInitialStateCheck = true;
                m_Sprint.Enable();
            }
            m_SprintBlocked = blocked;
        }

        // A tecla de correr apertada de verdade (a ação fica desligada durante o deslize)
        static bool PhysicallyPressed(InputAction action)
        {
            if (action == null)
                return false;
            if (action.enabled)
                return action.IsPressed();
            foreach (InputControl control in action.controls)
                if (control.IsPressed())
                    return true;
            return false;
        }
    }
}
