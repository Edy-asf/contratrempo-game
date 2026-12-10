using System.Collections.Generic;
using Unity.FPS.Game;
using UnityEngine;
using UnityEngine.AI;

namespace Icaro
{
    // Atordoamento do soco (PlayerMelee; pedido do usuário em 2026-12-08): por alguns segundos a IA do inimigo fica
    // parada onde estava (cada IA consulta IsStunned no começo do Update e não avança estado, aviso nem ataque; o aviso
    // em curso continua de onde parou quando o atordoamento acaba), o NavMeshAgent para de andar e faíscas ciano
    // estalam em cima da cabeça. O knockback (EnemyKnockback) continua movendo o corpo. Chefes, Golems e a Flor-canhão
    // não são atordoados (AbilityCombat.CanDisplace). Tempo do jogador. Adicionado ao inimigo no primeiro soco.
    public class EnemyStun : MonoBehaviour
    {
        const float k_SparkInterval = 0.18f;

        static readonly HashSet<GameObject> s_Stunned = new HashSet<GameObject>();

        Health m_Health;
        NavMeshAgent m_Agent;
        bool m_AgentWasStopped;
        float m_Remaining;
        float m_NextSpark;
        float m_Top;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_Stunned.Clear();

        // A IA deste inimigo deve ficar parada agora?
        public static bool IsStunned(GameObject enemy) => s_Stunned.Count > 0 && s_Stunned.Contains(enemy);

        // Atordoa por 'seconds' (renova se já estiver atordoado; fica o mais longo)
        public static void Apply(Health enemy, float seconds)
        {
            if (seconds <= 0f || !AbilityCombat.CanDisplace(enemy))
                return;
            var stun = enemy.GetComponent<EnemyStun>();
            if (!stun)
                stun = enemy.gameObject.AddComponent<EnemyStun>();
            stun.Begin(enemy, seconds);
        }

        void Begin(Health enemy, float seconds)
        {
            m_Health = enemy;
            bool fresh = m_Remaining <= 0f;
            m_Remaining = Mathf.Max(m_Remaining, seconds);
            enabled = true;
            if (!fresh)
                return;

            s_Stunned.Add(gameObject);
            m_Agent = GetComponent<NavMeshAgent>();
            if (m_Agent && m_Agent.enabled && m_Agent.isOnNavMesh)
            {
                m_AgentWasStopped = m_Agent.isStopped;
                m_Agent.isStopped = true;
                m_Agent.velocity = Vector3.zero;
            }
            else
                m_Agent = null;

            // Altura da cabeça: topo dos colisores
            m_Top = 1.5f;
            foreach (Collider collider in GetComponentsInChildren<Collider>())
                if (collider.enabled && !collider.isTrigger)
                    m_Top = Mathf.Max(m_Top, collider.bounds.max.y - transform.position.y);
            m_NextSpark = 0f;
        }

        void Update()
        {
            m_Remaining -= Time.deltaTime;
            if (m_Remaining <= 0f || !AbilityCombat.IsAlive(m_Health))
            {
                End();
                return;
            }

            if (m_Agent && m_Agent.enabled && m_Agent.isOnNavMesh)
            {
                m_Agent.isStopped = true;
                m_Agent.velocity = Vector3.zero;
            }

            m_NextSpark -= Time.deltaTime;
            if (m_NextSpark <= 0f)
            {
                m_NextSpark = k_SparkInterval;
                Vector3 head = transform.position + Vector3.up * (m_Top + 0.15f);
                Vector3 side = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * 0.25f;
                FxLibrary.Sparks(head + side, Vector3.up + side, FxPalette.Cyan, 5, 0.45f, true);
            }
        }

        void End()
        {
            if (m_Remaining > 0f && AbilityCombat.IsAlive(m_Health))
                return;
            m_Remaining = 0f;
            s_Stunned.Remove(gameObject);
            if (m_Agent && m_Agent.enabled && m_Agent.isOnNavMesh)
                m_Agent.isStopped = m_AgentWasStopped;
            m_Agent = null;
            enabled = false;
        }

        // Voltou ao pool, morreu ou a cena trocou: solta na hora
        void OnDisable()
        {
            if (m_Remaining > 0f)
            {
                m_Remaining = 0f;
                s_Stunned.Remove(gameObject);
                if (m_Agent && m_Agent.enabled && m_Agent.isOnNavMesh)
                    m_Agent.isStopped = m_AgentWasStopped;
                m_Agent = null;
            }
        }

        void OnDestroy() => s_Stunned.Remove(gameObject);
    }
}
