using UnityEngine;
using UnityEngine.AI;

namespace Icaro
{
    // Reação do inimigo ao dano (pelo evento central): um pequeno recuo para longe do ponto de impacto e, no
    // abate, uma explosão de partículas. O piscar branco é o flash do EnemyController (gradiente branco e curto,
    // configurado nos prefabs). O recuo usa o NavMeshAgent, então não atravessa paredes nem sai do NavMesh.
    // Desde 2026-11-27 a morte é o efeito 3D do FxLibrary.Death (clarão, estilhaços, faíscas, fumaça e luz), na cor
    // do inimigo (DeathColor; sem cor, adivinhada pelo nome), com o som de morte pequeno ou grande pelo tamanho.
    public class HitReaction : MonoBehaviour
    {
        [Tooltip("Distância do recuo por acerto (crítico: x1,5). Inimigos grandes recuam pouco")]
        public float RecoilDistance = 0.25f;

        [Tooltip("Tempo em que o recuo é aplicado")]
        public float RecoilDuration = 0.08f;

        public GameObject DeathBurst;
        public float DeathBurstScale = 1f;

        [Tooltip("Altura do centro do corpo, de onde sai a explosão")]
        public float CenterHeight = 0.8f;

        [Tooltip("Cor dos estilhaços da morte (alfa 0: adivinhada pelo nome do inimigo)")]
        public Color DeathColor = new Color(0f, 0f, 0f, 0f);

        [Tooltip("Morre em cacos de cristal (Carrapato, Golem)")]
        public bool CrystalDeath;

        NavMeshAgent m_Agent;
        Vector3 m_RecoilVelocity;
        float m_RecoilTime;

        void Awake()
        {
            m_Agent = GetComponent<NavMeshAgent>();
            if (DeathColor.a <= 0f)
                GuessDeathLook();
        }

        // Cor e material dos estilhaços pelo inimigo (as fichas não guardam cor)
        void GuessDeathLook()
        {
            string name = gameObject.name;
            DeathColor = new Color(0.55f, 0.8f, 0.4f);                       // musgo
            if (name.Contains("Carrapato") || name.Contains("Cristal"))
            {
                DeathColor = new Color(0.8f, 0.55f, 1f);
                CrystalDeath = true;
            }
            else if (name.Contains("Golem"))
            {
                DeathColor = new Color(0.75f, 0.6f, 1f);
                CrystalDeath = true;
            }
            else if (name.Contains("Zangao") || name.Contains("Mariposa"))
                DeathColor = new Color(1f, 0.75f, 0.3f);                     // lanterna âmbar
            else if (name.Contains("Cascudo") || name.Contains("Orbe"))
                DeathColor = new Color(0.35f, 0.95f, 1f);                    // ciano
            else if (name.Contains("Espinhento") || name.Contains("Flor"))
                DeathColor = new Color(1f, 0.5f, 0.35f);
            else if (name.Contains("Vagante"))
                DeathColor = new Color(0.6f, 0.85f, 1f);
        }

        void OnEnable() => CombatEvents.OnDamage += OnDamage;
        void OnDisable() => CombatEvents.OnDamage -= OnDamage;

        void OnDamage(DamageInfo info)
        {
            if (info.Victim != gameObject)
                return;

            if (info.Killed)
            {
                SpawnBurst();
                return;
            }

            Vector3 away = transform.position - info.Point;
            away.y = 0f;
            if (away.sqrMagnitude < 0.0001f)
                away = -transform.forward;
            float distance = RecoilDistance * (info.IsCritical ? 1.5f : 1f);
            m_RecoilVelocity = away.normalized * (distance / RecoilDuration);
            m_RecoilTime = RecoilDuration;
        }

        void Update()
        {
            if (m_RecoilTime <= 0f)
                return;

            float dt = Mathf.Min(Time.deltaTime, m_RecoilTime);
            m_RecoilTime -= dt;
            if (m_Agent && m_Agent.enabled && m_Agent.isOnNavMesh)
                m_Agent.Move(m_RecoilVelocity * dt);
        }

        void SpawnBurst()
        {
            float scale = DeathBurstScale * transform.lossyScale.x;
            Vector3 center = transform.position + Vector3.up * CenterHeight * scale;
            FxLibrary.Death(center, DeathColor, scale, CrystalDeath);
            bool big = scale >= 1.25f;
            FxAudio.Play3D(big ? "Efeitos/Morte_Grande" : "Efeitos/Morte_Pequena", center, big ? 1f : 0.85f, 1f,
                big ? 8f : 5f, 0.06f);
        }
    }
}
