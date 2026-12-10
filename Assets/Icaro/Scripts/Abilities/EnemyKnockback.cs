using Unity.FPS.Game;
using UnityEngine;

namespace Icaro
{
    // Empurrão de uma habilidade do jogador (Pisão Sísmico) ou do soco (PlayerMelee): o inimigo desliza para longe com a
    // velocidade caindo até zero em 'duration' segundos (relógio do jogador). Andando no chão, pelo NavMeshAgent (nunca
    // sai da malha nem atravessa paredes); voando, pelo transform, parando ao bater numa parede. Um empurrão novo
    // substitui o anterior. Some sozinho no fim.
    public class EnemyKnockback : MonoBehaviour
    {
        Health m_Health;
        bool m_Agent;
        Vector3 m_Velocity;
        float m_Duration;
        float m_Age;

        public static void Push(Health enemy, Vector3 velocity, float duration)
        {
            if (!AbilityCombat.CanDisplace(enemy) || duration <= 0f)
                return;
            var push = enemy.GetComponent<EnemyKnockback>();
            if (!push)
                push = enemy.gameObject.AddComponent<EnemyKnockback>();
            push.m_Health = enemy;
            var agent = enemy.GetComponent<UnityEngine.AI.NavMeshAgent>();
            push.m_Agent = agent && agent.enabled;
            push.m_Velocity = velocity;
            push.m_Duration = duration;
            push.m_Age = 0f;
            push.enabled = true;
        }

        void Update()
        {
            m_Age += Time.deltaTime;
            if (m_Age >= m_Duration || !AbilityCombat.IsAlive(m_Health))
            {
                Destroy(this);
                return;
            }

            float fade = 1f - m_Age / m_Duration;
            Vector3 delta = m_Velocity * (fade * fade * Time.deltaTime);
            // Voadores andam pelo transform: param na parede em vez de atravessar (os do chão o NavMeshAgent segura)
            if (!m_Agent && HitsWall(delta))
            {
                Destroy(this);
                return;
            }

            AbilityCombat.Displace(m_Health, delta);
        }

        static readonly RaycastHit[] s_Hits = new RaycastHit[8];

        bool HitsWall(Vector3 delta)
        {
            float length = delta.magnitude;
            if (length < 1e-5f)
                return false;
            Vector3 center = AbilityCombat.CenterOf(m_Health);
            int count = Physics.RaycastNonAlloc(center, delta / length, s_Hits, length + 0.6f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider other = s_Hits[i].collider;
                if (other.transform.IsChildOf(m_Health.transform) || other.GetComponentInParent<EnemyStats>() ||
                    other.GetComponentInParent<Unity.FPS.Gameplay.PlayerCharacterController>())
                    continue;
                return true;
            }

            return false;
        }
    }
}
