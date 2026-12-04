using Unity.FPS.Game;
using UnityEngine;

namespace Icaro
{
    // Empurrão de uma habilidade do jogador (Pisão Sísmico): o inimigo desliza para longe com a velocidade caindo até
    // zero em 'duration' segundos (relógio do jogador). Andando no chão, pelo NavMeshAgent (nunca sai da malha nem
    // atravessa paredes); voando, pelo transform. Um empurrão novo substitui o anterior. Some sozinho no fim.
    public class EnemyKnockback : MonoBehaviour
    {
        Health m_Health;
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
            AbilityCombat.Displace(m_Health, m_Velocity * (fade * fade * Time.deltaTime));
        }
    }
}
