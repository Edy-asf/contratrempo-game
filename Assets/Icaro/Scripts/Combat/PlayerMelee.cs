using System.Collections;
using System.Collections.Generic;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Icaro
{
    // Soco do ÍCARO-9, que também é o parry (pedido do usuário em 2026-12-08, no espírito do ULTRAKILL). Tecla
    // GameSettings.MeleeKey (V por padrão):
    // - o braço esquerdo entra e dá a estocada (MeleeArm); no fim dela, os inimigos a até Range metros dentro do cone
    //   levam o dano do soco e um empurrão;
    // - parry: do aperto até ParryWindow segundos, todo tiro inimigo perto e na frente (IParryable: tiros do Explorador
    //   e da Mariposa, morteiro, torrão e tiros dos chefes) some e volta como um ParriedShot ciano para o ponto da mira,
    //   com dano alto e explosão; o parry devolve um pouco de vida, congela a tela um instante e toca o som próprio.
    // Números na ficha MeleeSettings. Habilidades tomam a mão no meio do soco (Interrupt); a mão das habilidades ocupada
    // impede o soco. Adicionado pelo PlayerStats.
    public class PlayerMelee : MonoBehaviour
    {
        const float k_StopScale = 0.02f; // não 0: Time.timeScale 0 é "menu aberto" para outros sistemas

        public static PlayerMelee Instance { get; private set; }

        // No meio de um soco (o braço está na tela)
        public static bool Punching => Instance && Instance.m_Arm && Instance.m_Arm.Busy;

        // Parry feito (para HUD, itens, conquistas)
        public static event System.Action<Vector3> OnParry;

        static MeleeSettings S => MeleeSettings.Current;

        PlayerCharacterController m_Controller;
        PlayerInputHandler m_Input;
        Health m_Health;
        MeleeArm m_Arm;
        float m_NextPunch;
        float m_ParryLeft;
        int m_ParriesThisPunch;
        Coroutine m_Stop;
        readonly List<IParryable> m_ToParry = new List<IParryable>();

        void Awake()
        {
            Instance = this;
            m_Controller = GetComponent<PlayerCharacterController>();
            m_Input = GetComponent<PlayerInputHandler>();
            m_Health = GetComponent<Health>();
            m_Arm = GetComponent<MeleeArm>();
            if (!m_Arm)
                m_Arm = gameObject.AddComponent<MeleeArm>();
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        void OnDisable()
        {
            m_ParryLeft = 0f;
            EndStop();
        }

        // Uma habilidade tomou a mão: o soco some na hora (o parry em curso acaba)
        public static void Interrupt()
        {
            if (!Instance)
                return;
            Instance.m_ParryLeft = 0f;
            if (Instance.m_Arm && Instance.m_Arm.Busy)
                Instance.m_Arm.Cancel();
        }

        void Update()
        {
            if (m_Controller && m_Controller.IsDead)
            {
                if (m_Arm.Busy)
                    m_Arm.Cancel();
                m_ParryLeft = 0f;
                return;
            }

            if (m_ParryLeft > 0f)
            {
                m_ParryLeft -= Time.deltaTime;
                TryParry();
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || !keyboard[GameSettings.MeleeKey].wasPressedThisFrame)
                return;
            if (m_Input && !m_Input.CanProcessInput())
                return;
            TryPunch();
        }

        public bool TryPunch()
        {
            if (Time.time < m_NextPunch || m_Arm.Busy || TimeRewind.Rewinding)
                return false;
            if (AbilityHand.Instance && AbilityHand.Instance.Busy)
                return false;
            if (!m_Arm.Punch(Strike))
                return false;

            MeleeSettings s = S;
            m_NextPunch = Time.time + s.Cooldown;
            m_ParryLeft = s.ParryWindow;
            m_ParriesThisPunch = 0;
            FxAudio.Play2D("Habilidades/Soco_Vento", 0.7f, 1f, 0.06f);
            // Tiro já colado no rosto no aperto também conta
            TryParry();
            return true;
        }

        // ---------- soco ----------

        // Fim da estocada: acerta os inimigos ao alcance dentro do cone
        void Strike()
        {
            Camera view = AbilityCombat.ViewCamera;
            if (!view)
                return;
            MeleeSettings s = S;
            Vector3 eye = view.transform.position;
            Vector3 forward = view.transform.forward;
            float cos = Mathf.Cos(s.Angle * Mathf.Deg2Rad);
            int hits = 0;
            Vector3 lastPoint = eye + forward * s.Range;

            foreach (Health enemy in AbilityCombat.Enemies().ToArray())
            {
                if (!ClosestPoint(enemy, eye, out Vector3 point))
                    continue;
                Vector3 to = point - eye;
                float distance = to.magnitude;
                if (distance > s.Range)
                    continue;
                // Encostado conta mesmo fora do cone (o centro decide a direção quando a borda está colada)
                Vector3 direction = distance > 0.3f ? to / distance : (AbilityCombat.CenterOf(enemy) - eye).normalized;
                if (distance > 0.8f && Vector3.Dot(direction, forward) < cos)
                    continue;
                if (Blocked(eye, point, enemy))
                    continue;

                AbilityCombat.Damage(enemy, s.Damage, point, explosion: false);
                Knockback(enemy, eye, forward, s);
                EnemyStun.Apply(enemy, s.StunTime);
                FxLibrary.Sparks(point, -forward, FxPalette.Cyan, 12, 0.8f, true);
                FxLibrary.Impact(point, -forward, FxLibrary.Surface.Energy, FxPalette.Cyan, 0.9f, true);
                lastPoint = point;
                hits++;
            }

            if (hits == 0)
                return;
            FxAudio.Play3D("Habilidades/Soco_Impacto", lastPoint, 1f, 1f, 6f);
            CameraShake.AddTrauma(s.HitShake);
            m_Arm.Impact();
            // No parry a congelada já foi maior
            if (m_ParriesThisPunch == 0)
                HitStop(s.HitStop);
        }

        // Joga o inimigo para longe do jogador (metade na direção da mira, metade para fora do jogador, então quem leva o
        // soco de lado vai para o lado) e um pouco para cima nos voadores. O empurrão cai com o quadrado do tempo
        // (EnemyKnockback), então a distância percorrida é velocidade x tempo / 3.
        static void Knockback(Health enemy, Vector3 eye, Vector3 forward, MeleeSettings s)
        {
            if (s.KnockbackDistance <= 0f || s.KnockbackTime <= 0f)
                return;
            Vector3 away = AbilityCombat.CenterOf(enemy) - eye;
            away.y = 0f;
            Vector3 aim = forward;
            aim.y = 0f;
            Vector3 direction = (away.normalized + aim.normalized);
            if (direction.sqrMagnitude < 1e-4f)
                direction = aim.sqrMagnitude > 1e-4f ? aim : away;
            if (direction.sqrMagnitude < 1e-4f)
                return;
            direction = (direction.normalized + Vector3.up * s.KnockbackLift).normalized;
            float speed = 3f * s.KnockbackDistance / s.KnockbackTime;
            EnemyKnockback.Push(enemy, direction * speed, s.KnockbackTime);
        }

        // Ponto da borda do inimigo mais perto dos olhos (pelas caixas dos colisores sólidos; sem colisor, o centro)
        static bool ClosestPoint(Health enemy, Vector3 eye, out Vector3 point)
        {
            point = AbilityCombat.CenterOf(enemy);
            if (!enemy)
                return false;
            float best = float.MaxValue;
            foreach (Collider collider in enemy.GetComponentsInChildren<Collider>())
            {
                if (!collider.enabled || collider.isTrigger)
                    continue;
                Vector3 p = collider.bounds.ClosestPoint(eye);
                float d = (p - eye).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    point = p;
                }
            }

            return true;
        }

        // Parede entre os olhos e o inimigo (o próprio inimigo e o jogador não contam)
        static bool Blocked(Vector3 eye, Vector3 point, Health enemy)
        {
            Vector3 to = point - eye;
            float distance = to.magnitude;
            if (distance < 0.05f)
                return false;
            RaycastHit[] hits = Physics.RaycastAll(eye, to / distance, distance - 0.05f, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            foreach (RaycastHit hit in hits)
            {
                if (hit.collider.GetComponentInParent<Health>() == enemy ||
                    hit.collider.GetComponentInParent<PlayerCharacterController>() ||
                    hit.collider.GetComponentInParent<EnemyStats>())
                    continue;
                return true;
            }

            return false;
        }

        // ---------- parry ----------

        void TryParry()
        {
            Camera view = AbilityCombat.ViewCamera;
            if (!view)
                return;
            MeleeSettings s = S;
            Vector3 eye = view.transform.position;
            m_ToParry.Clear();
            m_ToParry.AddRange(ParryRegistry.Within(eye, view.transform.forward, s.ParryRange, s.ParryAngle));
            foreach (IParryable item in m_ToParry)
            {
                Vector3 position = item.ParryPosition;
                item.OnParried();
                Vector3 direction = AbilityCombat.AimDirection(position);
                ParriedShot.Fire(position, direction, s.ReflectSpeed, s.ParryDamage, s.ParryBlastRadius,
                    s.ParryBlastDamage);
                FxLibrary.Sparks(position, direction, FxPalette.Cyan, 18, 1.1f, true);
                FxLights.Flash(position, new Color(0.6f, 0.95f, 1f), 7f, 7f, 0.2f, true);

                if (m_ParriesThisPunch == 0)
                {
                    // O primeiro do soco: som, vida, tranco e congelada (os outros do mesmo soco só voltam)
                    FxAudio.Play2D("Habilidades/Parry", 1f, 1f, 0.02f);
                    if (m_Health && s.ParryHeal > 0f)
                        m_Health.Heal(s.ParryHeal);
                    CameraShake.AddTrauma(s.ParryShake);
                    m_Arm.Impact(1.5f);
                    HitStop(s.ParryStop);
                }

                m_ParriesThisPunch++;
                OnParry?.Invoke(position);
            }
        }

        // ---------- congelada ----------

        // Segura o jogo inteiro por 'seconds' reais (só se o tempo estiver normal: menus, cartas e a câmera lenta do fim
        // da sala mandam no Time.timeScale e a congelada sai do caminho)
        void HitStop(float seconds)
        {
            if (seconds <= 0f || !isActiveAndEnabled)
                return;
            if (m_Stop != null)
            {
                StopCoroutine(m_Stop);
                m_Stop = null;
            }
            else if (!Mathf.Approximately(Time.timeScale, 1f))
                return;
            m_Stop = StartCoroutine(RunStop(seconds));
        }

        IEnumerator RunStop(float seconds)
        {
            Time.timeScale = k_StopScale;
            // Pelo relógio sem escala quadro a quadro (e não pelo relógio de parede): na gravação quadro a quadro do
            // trailer (Time.captureFramerate) a congelada dura o mesmo número de quadros que no jogo
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
                yield return null;
            EndStop();
        }

        void EndStop()
        {
            if (m_Stop != null)
                StopCoroutine(m_Stop);
            m_Stop = null;
            // Só devolve se ninguém mexeu no tempo durante a congelada
            if (Mathf.Approximately(Time.timeScale, k_StopScale))
                Time.timeScale = 1f;
        }
    }
}
