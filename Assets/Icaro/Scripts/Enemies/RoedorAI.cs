using Unity.FPS.AI;
using UnityEngine;
using UnityEngine.AI;

namespace Icaro
{
    // Roedor de Cristal (feito em 2026-11-23 para a ampulheta da sala 6; desde 2026-11-25 está na Pedreira de Cristal,
    // sala 5, só como caçador, pedido do usuário): toupeira de cristal que sai do chão e persegue o jogador pelo NavMesh;
    // perto, para, ergue as garras (o aviso) e dá uma patada curta na frente. Tempos no relógio dos inimigos
    // (CombatTiming); valores da ficha (RoedorDefinition).
    [RequireComponent(typeof(EnemyController))]
    public class RoedorAI : MonoBehaviour, ISpriteActionSource
    {
        public enum State
        {
            Chase,
            Windup,
            Swipe,
            Cooldown,
        }

        [Header("Sem ficha")]
        public float MoveSpeed = 5.2f;
        public float AttackRange = 2.4f;
        public float WindupDuration = 0.45f;
        public float SwipeDuration = 0.25f;
        public float SwipeRadius = 2.6f;
        public float Damage = 10f;
        public float Cooldown = 1.4f;

        public State CurrentState { get; private set; } = State.Chase;

        public SpriteAction SpriteAction => CurrentState switch
        {
            State.Windup => SpriteAction.Windup,
            State.Swipe => SpriteAction.Attack,
            _ => m_Agent && m_Agent.velocity.sqrMagnitude > 0.04f ? SpriteAction.Move : SpriteAction.Idle,
        };

        public float SpriteActionProgress => CurrentState == State.Windup || CurrentState == State.Swipe
            ? Mathf.Clamp01(m_StateTime / Mathf.Max(0.0001f, m_StateDuration))
            : -1f;

        EnemyController m_Controller;
        NavMeshAgent m_Agent;
        float m_StateTime;
        float m_StateDuration;
        float m_NextThink;
        float m_NextSwipe;
        bool m_Hit;

        void Start()
        {
            m_Controller = GetComponent<EnemyController>();
            m_Controller.onDetectedTarget += () => { };
            m_Controller.onLostTarget += () => { };
            m_Agent = GetComponent<NavMeshAgent>();

            var stats = GetComponent<EnemyStats>();
            if (stats && stats.Definition)
            {
                Damage = stats.Damage;
                Cooldown = stats.AttackCooldown;
                if (stats.Definition is RoedorDefinition d)
                {
                    MoveSpeed = d.MoveSpeed;
                    AttackRange = d.AttackRange;
                    WindupDuration = d.WindupDuration;
                    SwipeDuration = d.SwipeDuration;
                    SwipeRadius = d.SwipeRadius;
                }
            }

            // Antes do EnemyTimeScaler guardar a velocidade base
            m_Agent.speed = MoveSpeed;
        }

        void Update()
        {
            // Atordoado pelo soco (EnemyStun): a IA fica parada onde estava
            if (EnemyStun.IsStunned(gameObject))
                return;
            if (!BossTarget.Exists)
                return;
            m_StateTime += CombatTiming.DeltaTime;
            switch (CurrentState)
            {
                case State.Chase:
                    UpdateChase();
                    break;
                case State.Windup:
                    UpdateWindup();
                    break;
                case State.Swipe:
                    UpdateSwipe();
                    break;
                case State.Cooldown:
                    if (m_StateTime >= m_StateDuration)
                        EnterState(State.Chase, 0f);
                    break;
            }
        }

        // ---------- caça e patada ----------

        void UpdateChase()
        {
            if (CombatTiming.Now >= m_NextThink)
            {
                m_NextThink = CombatTiming.Now + CombatTiming.Scaled(0.4f);
                if (m_Agent.isOnNavMesh)
                {
                    m_Agent.isStopped = false;
                    m_Controller.SetNavDestination(TargetFeet);
                }
            }

            TrySwipe();
        }

        bool TrySwipe()
        {
            if (CombatTiming.Now < m_NextSwipe || !m_Agent.isOnNavMesh)
                return false;
            if (TargetFlat(transform.position) > AttackRange ||
                Mathf.Abs(TargetFeet.y - transform.position.y) > 1.8f)
                return false;

            StopAgent();
            float windup = CombatTiming.Warning(WindupDuration);
            EnterState(State.Windup, windup);
            ThreatSignals.Report(transform, windup + CombatTiming.Scaled(SwipeDuration));
            EnemySounds.Play(EnemySounds.MossGrowl, transform.position, 0.3f, 2.2f, 0.08f, 4f);
            return true;
        }

        void UpdateWindup()
        {
            FacePlayer(14f);
            if (m_StateTime < m_StateDuration)
                return;
            m_Hit = false;
            EnterState(State.Swipe, CombatTiming.Scaled(SwipeDuration));
            EnemySounds.Play(EnemySounds.MossSwipe, transform.position, 0.5f, 1.8f, 0.1f, 4f);
        }

        // A patada acerta na frente, no meio do golpe, se o jogador estiver no alcance e no arco de 120°
        void UpdateSwipe()
        {
            if (!m_Hit && m_StateTime >= m_StateDuration * 0.4f)
            {
                m_Hit = true;
                Vector3 to = TargetFeet - transform.position;
                to.y = 0f;
                if (to.magnitude <= SwipeRadius && Vector3.Angle(transform.forward, to) <= 60f &&
                    Mathf.Abs(TargetFeet.y - transform.position.y) < 1.8f)
                    HoloDecoy.DamageTarget(gameObject, Damage, BossTarget.Chest);
            }

            if (m_StateTime >= m_StateDuration)
            {
                m_NextSwipe = CombatTiming.Now + CombatTiming.Scaled(Cooldown);
                EnterState(State.Cooldown, CombatTiming.Scaled(0.25f));
            }
        }

        void FacePlayer(float speed)
        {
            Vector3 to = TargetFeet - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to),
                    1f - Mathf.Exp(-speed * CombatTiming.DeltaTime));
        }

        void StopAgent()
        {
            if (m_Agent.isOnNavMesh)
            {
                m_Agent.isStopped = true;
                m_Agent.ResetPath();
            }
        }

        void OnTimeRewound()
        {
            if (m_Agent && m_Agent.isOnNavMesh)
                m_Agent.Warp(transform.position);
            m_Hit = true;
            EnterState(State.Cooldown, CombatTiming.Scaled(0.5f));
        }

        void EnterState(State state, float duration)
        {
            CurrentState = state;
            m_StateTime = 0f;
            m_StateDuration = duration;
        }

        // Alvo: o jogador ou, se este inimigo foi atraído pelo Eco Holográfico, o holograma
        Vector3 TargetFeet => HoloDecoy.FeetFor(gameObject, BossTarget.Feet);

        float TargetFlat(Vector3 position)
        {
            Vector3 offset = TargetFeet - position;
            offset.y = 0f;
            return offset.magnitude;
        }
    }
}
