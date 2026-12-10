using Unity.FPS.AI;
using Unity.FPS.Game;
using UnityEngine;
using UnityEngine.AI;

namespace Icaro
{
    // Carrapato de Cristal (sala 5 do Bosque, a Pedreira de Cristal; pedido do usuário em 2026-11-21): pequeno, rápido e
    // em bando. A prioridade é um veio de cristal quebrado (CrystalVein) perto: corre até ele, gruda e o reacende em
    // RelightTime (as lascas piscam; matá-lo antes impede); no máximo PerVein no mesmo veio. Sem veio, persegue o jogador
    // pelo NavMesh e, perto, agacha (o aviso) e dá um bote curto em arco até onde o jogador estava, mordendo no pouso.
    // Tempos no relógio dos inimigos (CombatTiming); valores da ficha (CarrapatoDefinition).
    [RequireComponent(typeof(EnemyController))]
    public class CarrapatoAI : MonoBehaviour, ISpriteActionSource
    {
        public enum State
        {
            Chase,
            Seek,
            Latch,
            Windup,
            Leap,
            Cooldown,
        }

        [Header("Sem ficha")]
        public float MoveSpeed = 6.2f;
        public float VeinSearchRadius = 70f;
        public float RelightTime = 3f;
        public int PerVein = 2;
        public float AttackRange = 4.5f;
        public float WindupDuration = 0.4f;
        public float LeapTime = 0.35f;
        public float LeapHeight = 1.1f;
        public float LeapMaxDistance = 6f;
        public float BiteRadius = 1.6f;
        public float Damage = 9f;
        public float Cooldown = 1.2f;

        [Tooltip("Vai atrás dos veios apagados para reacendê-los (a Pedreira antiga; desligado desde 2026-11-25)")]
        public bool SeekVeins;

        public State CurrentState { get; private set; } = State.Chase;

        public SpriteAction SpriteAction => CurrentState switch
        {
            State.Windup => SpriteAction.Windup,
            State.Leap => SpriteAction.Attack,
            State.Latch => SpriteAction.Windup2,
            _ => m_Agent && m_Agent.velocity.sqrMagnitude > 0.04f ? SpriteAction.Move : SpriteAction.Idle,
        };

        public float SpriteActionProgress => CurrentState == State.Windup || CurrentState == State.Leap
            ? Mathf.Clamp01(m_StateTime / Mathf.Max(0.0001f, m_StateDuration))
            : -1f;

        EnemyController m_Controller;
        NavMeshAgent m_Agent;
        float m_StateTime;
        float m_StateDuration;
        float m_NextThink;
        CrystalVein m_Vein;
        float m_RelightDuration;

        Vector3 m_LeapFrom;
        Vector3 m_LeapTarget;
        float m_AirTime;
        bool m_Landed;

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
                if (stats.Definition is CarrapatoDefinition d)
                {
                    MoveSpeed = d.MoveSpeed;
                    VeinSearchRadius = d.VeinSearchRadius;
                    RelightTime = d.RelightTime;
                    PerVein = d.PerVein;
                    AttackRange = d.AttackRange;
                    WindupDuration = d.WindupDuration;
                    LeapTime = d.LeapTime;
                    LeapHeight = d.LeapHeight;
                    LeapMaxDistance = d.LeapMaxDistance;
                    BiteRadius = d.BiteRadius;
                }
            }

            // Antes do EnemyTimeScaler guardar a velocidade base
            m_Agent.speed = MoveSpeed;
        }

        void OnDisable()
        {
            ReleaseVein();
            if (m_Agent && !m_Agent.updatePosition)
                m_Agent.updatePosition = true;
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
                case State.Cooldown:
                    UpdateChase();
                    break;
                case State.Seek:
                    UpdateSeek();
                    break;
                case State.Latch:
                    UpdateLatch();
                    break;
                case State.Windup:
                    UpdateWindup();
                    break;
                case State.Leap:
                    UpdateLeap();
                    break;
            }
        }

        // ---------- veios ----------

        bool TryFindVein()
        {
            CrystalVein vein = CrystalVein.NearestDormant(transform.position, VeinSearchRadius, this, PerVein);
            if (!vein || !vein.Claim(this, PerVein))
                return false;
            m_Vein = vein;
            EnterState(State.Seek, 0f);
            if (m_Agent.isOnNavMesh)
            {
                m_Agent.isStopped = false;
                m_Controller.SetNavDestination(vein.AnchorPoint);
            }
            return true;
        }

        void ReleaseVein()
        {
            if (m_Vein)
                m_Vein.Release(this);
            m_Vein = null;
        }

        void UpdateSeek()
        {
            if (!m_Vein || !m_Vein.IsDormant)
            {
                ReleaseVein();
                EnterState(State.Chase, 0f);
                return;
            }

            if (FlatDistance(m_Vein.AnchorPoint) <= 1.4f)
            {
                if (m_Agent.isOnNavMesh)
                {
                    m_Agent.isStopped = true;
                    m_Agent.ResetPath();
                }
                m_RelightDuration = CombatTiming.Warning(RelightTime);
                EnterState(State.Latch, m_RelightDuration);
                EnemySounds.Play(EnemySounds.PlasmaCharge, transform.position, 0.45f, 1.6f, 0.08f, 4f);
                return;
            }

            if (CombatTiming.Now >= m_NextThink && m_Agent.isOnNavMesh)
            {
                m_Agent.isStopped = false;
                m_Controller.SetNavDestination(m_Vein.AnchorPoint);
                m_NextThink = CombatTiming.Now + CombatTiming.Scaled(0.4f);
            }
        }

        // Grudado no veio: a cabeça enterrada no cristal, a recarga enchendo; se o veio acender, volta a caçar
        void UpdateLatch()
        {
            if (!m_Vein || !m_Vein.IsDormant)
            {
                ReleaseVein();
                EnterState(State.Cooldown, CombatTiming.Scaled(0.3f));
                return;
            }

            Vector3 toVein = m_Vein.transform.position - transform.position;
            toVein.y = 0f;
            if (toVein.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toVein),
                    1f - Mathf.Exp(-8f * CombatTiming.DeltaTime));
            m_Vein.Feed(CombatTiming.DeltaTime / Mathf.Max(0.1f, m_RelightDuration));
        }

        // ---------- caça e bote ----------

        void UpdateChase()
        {
            if (CurrentState == State.Cooldown && m_StateTime >= m_StateDuration)
                EnterState(State.Chase, 0f);

            if (CombatTiming.Now >= m_NextThink)
            {
                m_NextThink = CombatTiming.Now + CombatTiming.Scaled(0.4f);
                // Desde 2026-11-25 (veios como arma) o Carrapato não reacende mais os veios: só caça em bando
                if (SeekVeins && TryFindVein())
                    return;
                if (m_Agent.isOnNavMesh)
                {
                    m_Agent.isStopped = false;
                    m_Controller.SetNavDestination(TargetFeet);
                }
            }

            if (CurrentState == State.Chase && FlatDistance(TargetFeet) <= AttackRange && m_Agent.isOnNavMesh)
                BeginWindup();
        }

        void BeginWindup()
        {
            Vector3 offset = TargetFeet - transform.position;
            offset.y = 0f;
            if (offset.magnitude > LeapMaxDistance)
                offset = offset.normalized * LeapMaxDistance;
            Vector3 target = transform.position + offset;
            if (NavMesh.SamplePosition(target, out NavMeshHit onMesh, 2f, NavMesh.AllAreas))
                target = onMesh.position;
            m_LeapTarget = target;

            m_Agent.isStopped = true;
            m_Agent.ResetPath();
            float windup = CombatTiming.Warning(WindupDuration);
            m_AirTime = CombatTiming.Scaled(LeapTime);
            EnterState(State.Windup, windup);
            ThreatSignals.Report(transform, windup + m_AirTime);
            EnemySounds.Play(EnemySounds.PlasmaCharge, transform.position, 0.4f, 1.9f, 0.08f, 3f);
        }

        void UpdateWindup()
        {
            Vector3 to = m_LeapTarget - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to),
                    1f - Mathf.Exp(-14f * CombatTiming.DeltaTime));
            if (m_StateTime < m_StateDuration)
                return;
            m_LeapFrom = transform.position;
            m_Landed = false;
            m_Agent.updatePosition = false;
            EnterState(State.Leap, m_AirTime + CombatTiming.Scaled(0.15f));
        }

        void UpdateLeap()
        {
            if (!m_Landed)
            {
                float u = Mathf.Clamp01(m_StateTime / Mathf.Max(0.0001f, m_AirTime));
                Vector3 p = Vector3.Lerp(m_LeapFrom, m_LeapTarget, u);
                p.y += 4f * LeapHeight * u * (1f - u);
                transform.position = p;
                // Morde no ar se passar pelo jogador
                if (u > 0.4f && TargetFlat(transform.position) <= BiteRadius &&
                    Mathf.Abs(TargetFeet.y - transform.position.y) < 1.6f)
                    Bite();
                if (u >= 1f)
                    Land();
                return;
            }

            if (m_StateTime >= m_StateDuration)
                EnterState(State.Cooldown, CombatTiming.Scaled(Cooldown));
        }

        bool m_Bitten;

        void Bite()
        {
            if (m_Bitten)
                return;
            m_Bitten = true;
            HoloDecoy.DamageTarget(gameObject, Damage, BossTarget.Chest);
            EnemySounds.Play(EnemySounds.MothHit, transform.position, 0.6f, 0.8f, 0.1f, 3f);
        }

        void Land()
        {
            m_Landed = true;
            if (m_Agent.isOnNavMesh || NavMesh.SamplePosition(m_LeapTarget, out _, 2f, NavMesh.AllAreas))
                m_Agent.Warp(m_LeapTarget);
            m_Agent.updatePosition = true;
            transform.position = m_LeapTarget;
            if (TargetFlat(m_LeapTarget) <= BiteRadius)
                Bite();
            m_Bitten = false;
        }

        void OnTimeRewound()
        {
            ReleaseVein();
            if (m_Agent)
            {
                m_Agent.updatePosition = true;
                if (m_Agent.isOnNavMesh)
                    m_Agent.Warp(transform.position);
            }
            m_Bitten = false;
            EnterState(State.Cooldown, CombatTiming.Scaled(0.5f));
        }

        void EnterState(State state, float duration)
        {
            if (state != State.Seek && state != State.Latch && CurrentState is State.Seek or State.Latch)
                ReleaseVein();
            CurrentState = state;
            m_StateTime = 0f;
            m_StateDuration = duration;
        }

        float FlatDistance(Vector3 position)
        {
            Vector3 offset = position - transform.position;
            offset.y = 0f;
            return offset.magnitude;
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
