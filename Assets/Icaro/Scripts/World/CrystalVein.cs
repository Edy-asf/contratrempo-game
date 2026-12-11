using System.Collections;
using System.Collections.Generic;
using Unity.FPS.Game;
using UnityEngine;

namespace Icaro
{
    // Veio de cristal da Pedreira de Cristal (sala 5 do Bosque; "veios vivos", pedido do usuário em 2026-11-21; refeito
    // em 2026-11-25: "veios como arma"). Aceso, é uma bomba: quebrado a tiros, explode e fere os inimigos em volta
    // (CombatBalance.VeinBlastDamage e VeinBlastRadius, sem ferir o jogador) e estoura em cadeia os outros veios acesos
    // no raio. Apagado, o objetivo faz brotar de novo com o tempo. (Feed, a recarga pelo Carrapato, ficou sem uso.)
    // Montado pelo gerador do Bosque: o cristal aceso
    // no filho Lit (com os colisores que levam tiro e o Damageable), o toco escuro em Dead (sempre à vista) e a luz.
    // Decorativo (2026-12-10, a Pedreira virou sala comum): aceso desde o começo, sem sino, quebrado a tiros não
    // explode nem fere ninguém e não brota de novo; quebrado durante a luta, deixa o mundo em câmera lenta como a
    // habilidade (PlayerAbilities.TriggerSlow).
    [RequireComponent(typeof(Health))]
    public class CrystalVein : MonoBehaviour
    {
        public enum State
        {
            Dormant,
            Growing,
            Lit,
        }

        [Tooltip("Cristal aceso (os colisores dele levam os tiros)")]
        public Transform Lit;

        [Tooltip("Toco escuro do veio, à vista o tempo todo")]
        public GameObject Dead;

        public Light Glow;

        [Tooltip("Onde o Carrapato gruda para reacender (no chão, na frente do veio)")]
        public Transform Anchor;

        [Tooltip("Tempo brotando até ficar aceso (s a 1,0x)")]
        public float GrowTime = 1.4f;

        public static readonly List<CrystalVein> All = new List<CrystalVein>();

        // Só decoração: não explode, não brota de novo e, quebrado na luta, liga a câmera lenta
        public bool Decorative { get; set; }

        public State Current { get; private set; } = State.Dormant;
        public bool IsLit => Current == State.Lit;
        public bool IsDormant => Current == State.Dormant;
        public Vector3 AnchorPoint => Anchor ? Anchor.position : transform.position;

        // Quanto da recarga de um Carrapato já foi (0 a 1)
        public float RelightProgress => m_Relight;

        Health m_Health;
        Collider[] m_Colliders;
        Renderer[] m_Renderers;
        Vector3 m_LitScale = Vector3.one;
        float m_LightIntensity;
        float m_Grow;
        float m_Relight;
        float m_LastFed = -10f;
        readonly List<Object> m_Claims = new List<Object>();

        void Awake()
        {
            m_Health = GetComponent<Health>();
            m_Health.OnDamaged += OnDamaged;
            if (!GetComponent<DamageReporter>())
                gameObject.AddComponent<DamageReporter>();
            if (Lit)
            {
                m_Colliders = Lit.GetComponentsInChildren<Collider>(true);
                m_Renderers = Lit.GetComponentsInChildren<Renderer>(true);
                m_LitScale = Lit.localScale;
            }

            if (Glow)
                m_LightIntensity = Glow.intensity;
            Apply(0f, false);
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        void OnDestroy()
        {
            if (m_Health)
                m_Health.OnDamaged -= OnDamaged;
        }

        // ---------- estados ----------

        // Começa a brotar (do toco apagado até aceso)
        public void Sprout()
        {
            if (Current != State.Dormant)
                return;
            Current = State.Growing;
            m_Grow = 0f;
            m_Relight = 0f;
            m_Claims.Clear();
        }

        // Aceso na hora, sem brotar nem som (os veios decorativos começam assim)
        public void LightUp()
        {
            Current = State.Lit;
            m_Grow = 1f;
            m_Relight = 0f;
            if (m_Health)
                m_Health.CurrentHealth = m_Health.MaxHealth;
            Apply(1f, true);
        }

        // Quebra e apaga. 'blast' (a tiros ou em cadeia): explode, fere os inimigos em volta e estoura os veios acesos
        // no raio; sem 'blast' (o fim da sala), só se desfaz
        public void Break(bool blast)
        {
            if (Current == State.Dormant)
                return;
            bool wasLit = Current == State.Lit;
            Current = State.Dormant;
            m_Grow = 0f;
            m_Relight = 0f;
            Vector3 center = Lit ? Lit.position : transform.position + Vector3.up;
            blast &= wasLit;
            if (Decorative)
            {
                // Sem explosão: estilhaça e, na luta, o tempo fica lento
                EnemySounds.Play(LiftSounds.Crack, center, 0.8f, 1.25f, 0.08f, 9f);
                CameraShake.AddTrauma(0.12f);
                StartCoroutine(Shards(center, 18, 7f));
                Apply(0f, false);
                if (wasLit && TimeManager.CurrentlyRunning && PlayerAbilities.Instance)
                    PlayerAbilities.Instance.TriggerSlow();
                return;
            }
            EnemySounds.Play(LiftSounds.Crack, center, blast ? 1f : 0.6f, 1.25f, 0.08f, 9f);
            CameraShake.AddTrauma(blast ? 0.25f : 0.05f);
            StartCoroutine(Shards(center, blast ? 22 : 10, blast ? 9f : 5f));
            Apply(0f, false);
            if (blast)
                Explode(center);
        }

        // Explosão do veio: dano nos inimigos no raio (escala pela sala, como a vida deles), luz e estrondo, e os veios
        // acesos no raio estouram em seguida, um atrás do outro
        void Explode(Vector3 center)
        {
            RoomManager room = RoomManager.Active;
            CombatBalance balance = room ? room.Balance : null;
            float radius = balance ? balance.VeinBlastRadius : 6.5f;
            float damage = balance ? balance.VeinBlastDamage : 160f;
            if (balance && room)
                damage *= balance.RoomHealthMultiplier(room.ArenaNumber, false);

            EnemySounds.Play(EnemySounds.MortarBlast, center, 0.9f, 1.35f, 0.08f, 14f);
            StartCoroutine(Flash(center, radius));

            GameObject attacker = BossTarget.Player ? BossTarget.Player.gameObject : gameObject;
            s_Hit.Clear();
            int count = Physics.OverlapSphereNonAlloc(center, radius, s_Overlap, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider c = s_Overlap[i];
                if (!c || c.GetComponentInParent<CrystalVein>() || !c.GetComponentInParent<EnemyStats>())
                    continue;
                var health = c.GetComponentInParent<Health>();
                if (!health || health.CurrentHealth <= 0f || !s_Hit.Add(health))
                    continue;
                var target = c.GetComponentInParent<Damageable>();
                if (!target)
                    continue;
                float falloff = Mathf.Lerp(1f, 0.5f, Vector3.Distance(center, c.bounds.center) / radius);
                CombatEvents.ApplyDamage(target, damage * falloff, attacker, c.ClosestPoint(center), explosion: true);
            }

            float delay = balance ? balance.VeinChainDelay : 0.18f;
            foreach (CrystalVein other in All.ToArray())
            {
                if (other == this || !other.IsLit)
                    continue;
                Vector3 at = other.Lit ? other.Lit.position : other.transform.position;
                if (Vector3.Distance(at, center) <= radius)
                    other.StartCoroutine(other.ChainBreak(delay));
            }
        }

        static readonly Collider[] s_Overlap = new Collider[96];
        static readonly HashSet<Health> s_Hit = new HashSet<Health>();

        IEnumerator ChainBreak(float delay)
        {
            yield return CombatTiming.Wait(delay);
            Break(true);
        }

        // Clarão lilás curto no ponto da explosão
        IEnumerator Flash(Vector3 center, float radius)
        {
            var go = new GameObject("Clarao_Veio");
            go.transform.position = center;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(0.8f, 0.55f, 1f);
            light.range = radius * 2.2f;
            light.shadows = LightShadows.None;
            for (float t = 0f; t < 0.45f; t += Time.deltaTime)
            {
                light.intensity = Mathf.Lerp(9f, 0f, t / 0.45f);
                yield return null;
            }

            Destroy(go);
        }

        // Um Carrapato grudado no veio apagado: 'amount' da recarga por chamada; cheia, o veio brota de novo
        public void Feed(float amount)
        {
            if (Current != State.Dormant)
                return;
            m_LastFed = Time.time;
            m_Relight = Mathf.Clamp01(m_Relight + amount);
            if (m_Relight >= 1f)
            {
                Sprout();
                m_Grow = 0.5f;   // reacende mais rápido que brotando sozinho
            }
        }

        // Quem vai atrás deste veio (no máximo 'limit' ao mesmo tempo)
        public bool Claim(Object who, int limit)
        {
            m_Claims.RemoveAll(c => !c);
            if (m_Claims.Contains(who))
                return true;
            if (m_Claims.Count >= limit)
                return false;
            m_Claims.Add(who);
            return true;
        }

        public void Release(Object who) => m_Claims.Remove(who);

        // Veio apagado mais perto de 'from' que ainda aceita mais um, a até 'radius'
        public static CrystalVein NearestDormant(Vector3 from, float radius, Object who, int limit)
        {
            CrystalVein best = null;
            float bestDistance = radius;
            foreach (CrystalVein vein in All)
            {
                if (!vein.IsDormant)
                    continue;
                float d = Vector3.Distance(from, vein.AnchorPoint);
                if (d >= bestDistance)
                    continue;
                vein.m_Claims.RemoveAll(c => !c);
                if (vein.m_Claims.Count >= limit && !vein.m_Claims.Contains(who))
                    continue;
                best = vein;
                bestDistance = d;
            }

            return best;
        }

        void OnDamaged(float amount, GameObject source)
        {
            if (Current != State.Lit)
            {
                m_Health.CurrentHealth = m_Health.MaxHealth;
                return;
            }

            if (m_Health.CurrentHealth <= 0f)
                Break(true);
        }

        void Update()
        {
            switch (Current)
            {
                case State.Growing:
                    m_Grow += CombatTiming.DeltaTime / Mathf.Max(0.05f, GrowTime);
                    if (m_Grow >= 1f)
                    {
                        Current = State.Lit;
                        m_Health.CurrentHealth = m_Health.MaxHealth;
                        Apply(1f, true);
                        EnemySounds.Play(LiftSounds.Pulse, transform.position, 0.4f, 1.5f, 0.06f, 8f);
                    }
                    else
                        Apply(Mathf.SmoothStep(0.12f, 1f, m_Grow), false);
                    break;
                case State.Dormant:
                    // Sem ninguém alimentando, a recarga some aos poucos
                    if (Time.time - m_LastFed > 0.3f)
                        m_Relight = Mathf.MoveTowards(m_Relight, 0f, Time.deltaTime * 0.5f);
                    Apply(m_Relight > 0.01f ? 0.08f + 0.3f * m_Relight * (0.8f + 0.2f * Mathf.Sin(Time.time * 18f)) : 0f,
                        false);
                    break;
            }
        }

        // Tamanho do cristal aceso (0 = escondido) e se ele leva tiro
        void Apply(float size, bool solid)
        {
            if (Lit)
            {
                bool visible = size > 0.01f;
                if (Lit.gameObject.activeSelf != visible)
                    Lit.gameObject.SetActive(visible);
                Lit.localScale = m_LitScale * Mathf.Max(0.01f, size);
            }

            if (m_Colliders != null)
                foreach (Collider c in m_Colliders)
                    if (c)
                        c.enabled = solid;
            if (Glow)
            {
                Glow.enabled = size > 0.01f;
                Glow.intensity = m_LightIntensity * size;
            }
        }

        // Lascas do cristal voando e caindo ao quebrar (cubinhos com o material do cristal)
        IEnumerator Shards(Vector3 center, int count, float speed)
        {
            Material material = m_Renderers != null && m_Renderers.Length > 0 && m_Renderers[0]
                ? m_Renderers[0].sharedMaterial
                : null;
            var pieces = new Transform[count];
            var velocity = new Vector3[count];
            var spin = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(cube.GetComponent<Collider>());
                if (material)
                    cube.GetComponent<Renderer>().sharedMaterial = material;
                cube.transform.position = center + Random.insideUnitSphere * 0.4f;
                cube.transform.localScale = Vector3.one * Random.Range(0.12f, 0.3f);
                cube.transform.rotation = Random.rotation;
                pieces[i] = cube.transform;
                velocity[i] = Random.onUnitSphere * Random.Range(speed * 0.4f, speed) + Vector3.up * 3f;
                spin[i] = Random.onUnitSphere * Random.Range(200f, 600f);
            }

            for (float t = 0f; t < 1.1f; t += Time.deltaTime)
            {
                float dt = Time.deltaTime;
                for (int i = 0; i < count; i++)
                {
                    velocity[i] += Vector3.down * 12f * dt;
                    pieces[i].position += velocity[i] * dt;
                    pieces[i].Rotate(spin[i] * dt, Space.World);
                    pieces[i].localScale *= 1f - dt * 0.9f;
                }

                yield return null;
            }

            foreach (Transform piece in pieces)
                if (piece)
                    Destroy(piece.gameObject);
        }
    }
}
