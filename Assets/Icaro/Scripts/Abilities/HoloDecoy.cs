using System.Collections.Generic;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.AI;

namespace Icaro
{
    // Eco Holográfico (pedido do usuário em 2026-11-26): um holograma do Ícaro fica exatamente onde a habilidade foi
    // usada (ele "descola" do jogador: nasce claro e um pouco maior e assenta em ciano, com a varredura subindo)
    // enquanto o jogador esquiva para o lado (PlayerAbilities.RunDodge). Todo
    // inimigo que chegar a DecoyRadius dele enquanto ele existe passa a persegui-lo e atacá-lo no lugar do jogador
    // (chefes não caem nessa). As IAs perguntam o alvo por Redirect/RedirectTransform/FeetFor e ferem pelo
    // DamageTarget; os tiros dos inimigos que batem nele também contam (IsPlayerOrDecoy). Ele aguenta DecoyHealth de
    // dano (CombatEvents.ApplyDamage desvia para Absorb) e some em DecoyDuration; quando some, quem estava atrás dele
    // fica DecoyConfusion segundos parado no lugar vazio, com "???" na cabeça, e volta a caçar o jogador.
    public class HoloDecoy : MonoBehaviour
    {
        public static HoloDecoy Instance { get; private set; }

        // Existe (inclui a confusão do fim, para o HUD mostrar a habilidade agindo)
        public static bool Active => Instance;

        readonly HashSet<GameObject> m_Attracted = new HashSet<GameObject>();
        float m_End;
        float m_Health;
        bool m_Gone;
        float m_DestroyAt;
        float m_Born;
        const float k_Materialize = 0.35f;
        AbilitySpriteLoop m_Sprite;
        HoloDecoyVisual m_Visual;
        Collider m_Collider;

        static AbilitySettings Settings => AbilitySettings.Current;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        // ---------- consultas das IAs ----------

        // O alvo deste inimigo: o holograma (se ele foi atraído) ou o jogador
        public static GameObject Redirect(GameObject enemy, GameObject player) =>
            Targets(enemy) ? Instance.gameObject : player;

        public static Transform RedirectTransform(GameObject enemy, Transform player) =>
            Targets(enemy) ? Instance.transform : player;

        // Pés do alvo (as IAs que usam o BossTarget)
        public static Vector3 FeetFor(GameObject enemy, Vector3 playerFeet) =>
            Targets(enemy) ? Instance.transform.position : playerFeet;

        public static bool Targets(GameObject enemy) => Instance && enemy && Instance.Attracts(enemy);

        // Golpe de uma IA que fere pelo BossTarget: no holograma, se é ele o alvo; senão no jogador
        public static void DamageTarget(GameObject enemy, float amount, Vector3 playerPoint)
        {
            if (Targets(enemy))
            {
                Instance.Absorb(amount);
                return;
            }

            BossTarget.Damage(amount, enemy, playerPoint);
        }

        // Um tiro de inimigo que bateu neste colisor deve ferir (jogador ou holograma inteiro)?
        public static bool IsPlayerOrDecoy(Collider collider)
        {
            if (!collider)
                return false;
            if (collider.GetComponentInParent<PlayerCharacterController>())
                return true;
            var decoy = collider.GetComponentInParent<HoloDecoy>();
            return decoy && !decoy.m_Gone;
        }

        public static bool IsDecoy(Collider collider) => collider && collider.GetComponentInParent<HoloDecoy>();

        // ---------- criar ----------

        public static bool Spawn(Transform player)
        {
            if (Instance)
                Destroy(Instance.gameObject);

            // No ponto exato em que foi usado (no chão do NavMesh logo abaixo, se o jogador estiver no ar)
            Vector3 position = player.position;
            if (Physics.Raycast(position + Vector3.up * 0.5f, Vector3.down, out RaycastHit ground, 30f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                !ground.collider.GetComponentInParent<PlayerCharacterController>())
                position = ground.point;
            if (NavMesh.SamplePosition(position, out NavMeshHit nav, 1.5f, NavMesh.AllAreas))
                position = nav.position;

            var go = new GameObject("EcoHolografico");
            go.transform.position = position;
            var decoy = go.AddComponent<HoloDecoy>();
            decoy.Init(player);
            return true;
        }

        void Init(Transform player)
        {
            Instance = this;
            m_End = Time.time + Settings.DecoyDuration;
            m_Health = Settings.DecoyHealth;

            // Corpo para os tiros dos inimigos baterem (o jogador atravessa)
            var capsule = gameObject.AddComponent<CapsuleCollider>();
            capsule.center = Vector3.up * 1f;
            capsule.height = 2f;
            capsule.radius = 0.45f;
            m_Collider = capsule;
            var character = player.GetComponent<CharacterController>();
            if (character)
                Physics.IgnoreCollision(character, capsule);

            // Os golpes que passam por um Damageable (Golem, Predador) chegam ao Absorb pelo CombatEvents
            var health = gameObject.AddComponent<Health>();
            health.MaxHealth = Settings.DecoyHealth;
            health.Invincible = true;
            gameObject.AddComponent<Damageable>();

            m_Sprite = AbilitySpriteLoop.Create(transform, AbilityArt.Hologram(), 8f);
            m_Sprite.transform.localPosition = Vector3.up * 1f;
            m_Sprite.Renderer.color = new Color(2f, 2f, 2f, 1f);
            m_Born = Time.time;
            // Emissor no chão, varredura subindo, coluna de luz e o som digital de surgir (HoloDecoyVisual)
            m_Visual = HoloDecoyVisual.Create(transform);
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        // ---------- regras ----------

        bool Attracts(GameObject enemy)
        {
            if (m_Attracted.Contains(enemy))
                return true;
            if (m_Gone)
                return false;
            var stats = enemy.GetComponent<EnemyStats>();
            if (stats && stats.IsBoss || enemy.GetComponent<BossAI>())
                return false;
            if ((enemy.transform.position - transform.position).sqrMagnitude > Settings.DecoyRadius * Settings.DecoyRadius)
                return false;
            m_Attracted.Add(enemy);
            return true;
        }

        public void Absorb(float amount)
        {
            if (m_Gone || amount <= 0f)
                return;
            m_Health -= amount;
            // Pisca a cada golpe
            if (m_Sprite)
                m_Sprite.Renderer.color = new Color(1f, 0.6f, 0.6f, 1f);
            if (m_Visual)
                m_Visual.Hit();
            if (m_Health <= 0f)
                Vanish();
        }

        void Update()
        {
            if (m_Gone)
            {
                if (Time.time >= m_DestroyAt)
                    Destroy(gameObject);
                return;
            }

            if (Time.time >= m_End)
            {
                Vanish();
                return;
            }

            // Nascendo: descola do jogador claro e maior e assenta no tamanho e na cor do holograma
            float born = (Time.time - m_Born) / k_Materialize;
            if (m_Sprite && born < 1f)
            {
                float e = 1f - (1f - born) * (1f - born);
                m_Sprite.transform.localScale = new Vector3(Mathf.Lerp(1.25f, 1f, e), Mathf.Lerp(1.08f, 1f, e), 1f);
                m_Sprite.Renderer.color = Color.Lerp(new Color(2f, 2f, 2f, 1f), new Color(1f, 1f, 1f, 0.85f), e);
                return;
            }

            if (m_Sprite)
                m_Sprite.transform.localScale = Vector3.one;

            // Tremido de holograma: some por um quadro de vez em quando; no último segundo, mais
            if (m_Sprite)
            {
                float left = m_End - Time.time;
                bool flicker = Random.value < (left < 1f ? 0.25f : 0.05f);
                Color color = m_Sprite.Renderer.color;
                color = Color.Lerp(color, new Color(1f, 1f, 1f, 0.85f), Time.deltaTime * 8f);
                color.a = flicker ? 0.25f : color.a;
                m_Sprite.Renderer.color = color;
            }
        }

        // Some: os atraídos ficam confusos no lugar vazio por um instante
        void Vanish()
        {
            m_Gone = true;
            m_DestroyAt = Time.time + Settings.DecoyConfusion;
            if (m_Collider)
                m_Collider.enabled = false;
            if (m_Sprite)
                m_Sprite.gameObject.SetActive(false);
            if (m_Visual)
                m_Visual.Vanish();

            foreach (GameObject enemy in m_Attracted)
            {
                if (!enemy || !enemy.activeInHierarchy)
                    continue;
                var mark = new GameObject("Confuso");
                mark.transform.SetParent(enemy.transform, false);
                mark.transform.localPosition = Vector3.up * 2.6f;
                AbilitySpriteLoop.Create(mark.transform, AbilityArt.Confused(), 6f);
                Destroy(mark, Settings.DecoyConfusion);
            }
        }
    }
}
