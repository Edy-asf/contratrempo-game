using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Icaro
{
    // Alimenta o perfil (PlayerProfile) durante o jogo: um inimigo ou chefe conta como descoberto quando o jogador o vê
    // (na tela, a até MaxDistance da câmera e sem cenário na frente do centro do corpo; conferido a cada 0,2 s só para
    // os ainda não vistos) e cada abate pelo evento central de dano soma no bestiário. As compras de arma são marcadas
    // pela loja (ShopUI). Criado sozinho no começo do jogo e mantido entre as cenas.
    public class ProfileTracker : MonoBehaviour
    {
        const float k_CheckInterval = 0.2f;
        const float k_FlushInterval = 5f;
        const float k_MaxDistance = 90f;

        static readonly RaycastHit[] s_Hits = new RaycastHit[16];

        float m_NextCheck, m_NextFlush;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (FindAnyObjectByType<ProfileTracker>())
                return;
            var go = new GameObject("Perfil_Bestiario");
            DontDestroyOnLoad(go);
            go.AddComponent<ProfileTracker>();
        }

        void OnEnable()
        {
            CombatEvents.OnDamage += OnDamage;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        void OnDisable()
        {
            CombatEvents.OnDamage -= OnDamage;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            PlayerProfile.Flush();
        }

        void OnApplicationQuit() => PlayerProfile.Flush();

        void OnSceneLoaded(Scene scene, LoadSceneMode mode) => PlayerProfile.Flush();

        static void OnDamage(DamageInfo info)
        {
            if (!info.Killed || !info.Victim)
                return;
            var stats = info.Victim.GetComponentInParent<EnemyStats>();
            if (stats && stats.Definition)
                PlayerProfile.AddKill(stats.Definition.name);
        }

        void Update()
        {
            float now = Time.unscaledTime;
            if (now >= m_NextFlush)
            {
                m_NextFlush = now + k_FlushInterval;
                PlayerProfile.Flush();
            }

            if (now < m_NextCheck)
                return;
            m_NextCheck = now + k_CheckInterval;

            Camera camera = Camera.main;
            if (!camera || !camera.isActiveAndEnabled)
                return;

            var enemies = EnemyStats.Active;
            for (int i = enemies.Count - 1; i >= 0; i--)
            {
                EnemyStats enemy = i < enemies.Count ? enemies[i] : null;
                if (!enemy || !enemy.Definition || PlayerProfile.HasSeen(enemy.Definition.name))
                    continue;
                var health = enemy.GetComponent<Health>();
                if (health && health.CurrentHealth <= 0f)
                    continue;
                if (Visible(camera, enemy))
                    PlayerProfile.MarkSeen(enemy.Definition.name);
            }
        }

        static bool Visible(Camera camera, EnemyStats enemy)
        {
            var actor = enemy.GetComponent<Actor>();
            Vector3 target;
            if (actor && actor.AimPoint)
                target = actor.AimPoint.position;
            else
            {
                var body = enemy.GetComponentInChildren<Collider>();
                target = body ? body.bounds.center : enemy.transform.position + Vector3.up;
            }

            Vector3 view = camera.WorldToViewportPoint(target);
            if (view.z <= 0.1f || view.z > k_MaxDistance || view.x < 0f || view.x > 1f || view.y < 0f || view.y > 1f)
                return false;

            Vector3 from = camera.transform.position;
            Vector3 offset = target - from;
            float distance = offset.magnitude;
            int count = Physics.RaycastNonAlloc(from, offset / distance, s_Hits, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider hit = s_Hits[i].collider;
                if (!hit || hit.GetComponentInParent<EnemyStats>() || hit.GetComponentInParent<PlayerCharacterController>() ||
                    hit.GetComponentInParent<ArenaDome>())
                    continue;
                return false;
            }
            return true;
        }
    }
}
