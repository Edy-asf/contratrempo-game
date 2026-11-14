using System.Collections.Generic;
using Unity.FPS.Game;
using UnityEngine;
using UnityEngine.AI;

namespace Icaro
{
    // Chegada de um inimigo à arena (pedido do usuário em 2026-11-13: no Bosque os inimigos surgem fora da arena e
    // chegam andando, de vários pontos; o Golem sai do chão). Enquanto chega, a IA fica desligada (os componentes que
    // dizem a ação do sprite, ISpriteActionSource) e o NavMeshAgent também; no fim, o agente volta no NavMesh e a IA
    // liga (o Start dela roda nessa hora).
    // - Andando: segue o caminho já conferido pelo RoomManager (pontos no chão, de fora do domo até alguns metros para
    //   dentro), virado para onde vai, tocando "Move"; atravessa o domo (ondula onde passa). Intocável até entrar: do
    //   lado de fora o domo segura os tiros dos dois lados.
    // - Voando (Mariposa): o mesmo, numa reta no ar.
    // - Saindo do chão (Golem): parado no lugar tocando "Emerge" preso à duração; pode levar dano.
    // O ArenaDome não puxa para dentro quem ainda está chegando (IsArriving).
    public class ArenaArrival : MonoBehaviour
    {
        enum Mode
        {
            Walk,
            Fly,
            Emerge,
        }

        Mode m_Mode;
        readonly List<Vector3> m_Path = new List<Vector3>();
        int m_Index;
        float m_SpeedFactor;
        float m_FlySpeed;
        float m_Duration;
        float m_Age;
        float m_Timeout;
        bool m_Crossed;
        bool m_WasInvincible;
        NavMeshAgent m_Agent;
        Health m_Health;
        EnemyStats m_Stats;
        EnemySpriteView m_View;
        ArenaDome m_Dome;
        readonly List<Behaviour> m_Disabled = new List<Behaviour>();

        public static bool IsArriving(Component enemy) =>
            enemy && enemy.TryGetComponent(out ArenaArrival arrival) && !arrival.m_Done;

        // path: do ponto de fora até o de dentro (no chão; o inimigo já nasceu no último ponto, no NavMesh)
        public static void Walk(GameObject enemy, List<Vector3> path, ArenaDome dome, float speedFactor, float timeout)
        {
            ArenaArrival arrival = enemy.AddComponent<ArenaArrival>();
            arrival.m_Mode = Mode.Walk;
            arrival.m_SpeedFactor = speedFactor;
            arrival.Begin(path, dome, timeout, true);
        }

        public static void Fly(GameObject enemy, List<Vector3> path, ArenaDome dome, float speed, float timeout)
        {
            ArenaArrival arrival = enemy.AddComponent<ArenaArrival>();
            arrival.m_Mode = Mode.Fly;
            arrival.m_FlySpeed = speed;
            arrival.Begin(path, dome, timeout, true);
        }

        public static void Emerge(GameObject enemy, float duration)
        {
            ArenaArrival arrival = enemy.AddComponent<ArenaArrival>();
            arrival.m_Mode = Mode.Emerge;
            arrival.m_Duration = Mathf.Max(0.1f, duration);
            arrival.Begin(null, null, duration + 5f, false);
        }

        void Begin(List<Vector3> path, ArenaDome dome, float timeout, bool untouchable)
        {
            m_Dome = dome;
            m_Timeout = timeout;
            m_Agent = GetComponent<NavMeshAgent>();
            m_Health = GetComponent<Health>();
            m_Stats = GetComponent<EnemyStats>();
            m_View = GetComponentInChildren<EnemySpriteView>();
            if (path != null)
                m_Path.AddRange(path);

            if (m_Agent)
                m_Agent.enabled = false;
            foreach (MonoBehaviour behaviour in GetComponents<MonoBehaviour>())
            {
                if (behaviour is ISpriteActionSource && behaviour.enabled)
                {
                    behaviour.enabled = false;
                    m_Disabled.Add(behaviour);
                }
            }

            if (m_Health)
            {
                m_WasInvincible = m_Health.Invincible;
                if (untouchable)
                    m_Health.Invincible = true;
                m_Health.OnDie += OnDie;
            }

            if (m_View)
            {
                m_View.OverrideClip = m_Mode == Mode.Emerge ? "Emerge" : "Move";
                m_View.OverrideProgress = m_Mode == Mode.Emerge ? 0f : -1f;
            }

            if (m_Path.Count > 0)
            {
                transform.position = m_Path[0];
                m_Index = 1;
                Face(m_Path.Count > 1 ? m_Path[1] - m_Path[0] : Vector3.zero);
            }
        }

        void Update()
        {
            if (m_Done || m_ReleaseTimer >= 0f)
                return;
            float dt = CombatTiming.DeltaTime;
            m_Age += dt;
            if (m_Age > m_Timeout)
            {
                if (m_Path.Count > 0)
                    transform.position = m_Path[m_Path.Count - 1];
                Finish();
                return;
            }

            if (m_Mode == Mode.Emerge)
            {
                float u = Mathf.Clamp01(m_Age / m_Duration);
                if (m_View)
                    m_View.OverrideProgress = u;
                if (u >= 1f)
                    Finish();
                return;
            }

            // Andando ou voando ao longo do caminho
            float speed = m_Mode == Mode.Fly
                ? m_FlySpeed * CombatTiming.Movement(m_Stats) * CombatTiming.WorldSpeed
                : (m_Agent ? m_Agent.speed : 3.5f) * m_SpeedFactor;
            float step = Mathf.Max(0.5f, speed) * dt;
            Vector3 position = transform.position;
            while (step > 0f && m_Index < m_Path.Count)
            {
                Vector3 target = m_Path[m_Index];
                Vector3 offset = target - position;
                float distance = offset.magnitude;
                if (distance <= step)
                {
                    position = target;
                    step -= distance;
                    m_Index++;
                    continue;
                }

                position += offset / distance * step;
                step = 0f;
                Face(offset);
            }

            transform.position = position;

            // Atravessou a parede do domo: ondula onde passou
            if (!m_Crossed && m_Dome && m_Dome.Contains(position))
            {
                m_Crossed = true;
                m_Dome.Ripple(position + Vector3.up * 1.5f);
            }

            if (m_Index >= m_Path.Count)
                Finish();
        }

        void Face(Vector3 direction)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction),
                    Mathf.Clamp01(CombatTiming.DeltaTime * 10f));
        }

        // Chegou: agente no NavMesh, IA ligada
        void Finish()
        {
            if (m_Done)
                return;
            m_Done = true;
            Restore();
            if (m_Agent)
            {
                m_Agent.enabled = true;
                if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 3f, m_Agent.areaMask))
                    m_Agent.Warp(hit.position);
            }

            EnableAI();
            Destroy(this);
        }

        void Restore()
        {
            if (m_Health)
            {
                m_Health.OnDie -= OnDie;
                m_Health.Invincible = m_WasInvincible;
            }

            if (m_View)
                m_View.OverrideClip = null;
        }

        void EnableAI()
        {
            foreach (Behaviour behaviour in m_Disabled)
                if (behaviour)
                    behaviour.enabled = true;
            m_Disabled.Clear();
        }

        bool m_Done;
        float m_ReleaseTimer = -1f;

        // Morreu chegando (o Golem saindo do chão pode levar dano; a Mariposa só se a sala cortar os reforços). A
        // morte segue normal; o reaproveitado (Mariposa) volta ao pool daqui, porque a IA dele está desligada.
        void OnDie()
        {
            Restore();
            if (m_Stats && m_Stats.Definition && m_Stats.Definition.Pooled)
            {
                m_ReleaseTimer = 0.4f;
                return;
            }

            m_Done = true;
            m_Disabled.Clear();
            Destroy(this);
        }

        void LateUpdate()
        {
            if (m_ReleaseTimer < 0f)
                return;
            m_ReleaseTimer -= Time.deltaTime;
            if (m_ReleaseTimer <= 0f)
                PrefabPool.Release(gameObject);
        }

        // Desligado por fora no meio da chegada (volta ao pool pela volta no tempo ou pela morte): a IA volta a ficar
        // ligada com o objeto já inativo, então o OnEnable dela só roda quando ele renascer
        void OnDisable()
        {
            if (m_Done)
                return;
            m_Done = true;
            Restore();
            if (m_Agent)
                m_Agent.enabled = true;
            EnableAI();
            Destroy(this);
        }

        void OnDestroy()
        {
            if (m_Health)
                m_Health.OnDie -= OnDie;
        }
    }
}
