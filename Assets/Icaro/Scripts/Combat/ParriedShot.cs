using System.Collections.Generic;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;

namespace Icaro
{
    // Tiro rebatido pelo soco (PlayerMelee): nasce onde o tiro inimigo estava e voa reto para o ponto da mira, ciano
    // (agora é do jogador), no tempo do jogador. Testa o trecho do frame com um SphereCast: passa pelo jogador, acerta
    // o primeiro inimigo ou parede e explode (dano cheio em quem levou o tiro, dano menor nos outros dentro do raio).
    // Dano pelo caminho de sempre (AbilityCombat.Damage → CombatEvents). Reaproveitado aqui mesmo, sem prefab.
    public class ParriedShot : MonoBehaviour
    {
        const float k_Radius = 0.3f;
        const float k_Lifetime = 4f;

        static readonly Stack<ParriedShot> s_Pool = new Stack<ParriedShot>();
        static readonly List<ParriedShot> s_Active = new List<ParriedShot>();
        static readonly RaycastHit[] s_Hits = new RaycastHit[12];

        Vector3 m_Velocity;
        float m_Damage, m_BlastRadius, m_BlastDamage, m_Life;
        EnemyProjectileVisual m_Body;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Pool.Clear();
            s_Active.Clear();
        }

        public static void Fire(Vector3 origin, Vector3 direction, float speed, float damage, float blastRadius,
            float blastDamage)
        {
            if (direction.sqrMagnitude < 1e-6f)
                return;
            ParriedShot shot = null;
            while (s_Pool.Count > 0 && !shot)
                shot = s_Pool.Pop();
            if (!shot)
            {
                var go = new GameObject("Tiro_Rebatido");
                shot = go.AddComponent<ParriedShot>();
                shot.m_Body = EnemyProjectileVisual.Create(go.transform);
            }

            shot.m_Velocity = direction.normalized * speed;
            shot.m_Damage = damage;
            shot.m_BlastRadius = blastRadius;
            shot.m_BlastDamage = blastDamage;
            shot.m_Life = k_Lifetime;
            shot.transform.position = origin;
            shot.gameObject.SetActive(true);
            shot.m_Body.Show(EnemyFxStyle.Plasma);
            s_Active.Add(shot);
        }

        // Some com todos (volta no tempo, troca de cena)
        public static void ClearAll()
        {
            foreach (ParriedShot shot in s_Active.ToArray())
                if (shot)
                    shot.Release();
            s_Active.Clear();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
                return;
            m_Life -= dt;
            if (m_Life <= 0f)
            {
                Release();
                return;
            }

            Vector3 start = transform.position;
            Vector3 step = m_Velocity * dt;
            float length = step.magnitude;
            if (FindHit(start, step / length, length, out RaycastHit hit))
            {
                Explode(hit);
                return;
            }

            transform.position = start + step;
        }

        bool FindHit(Vector3 start, Vector3 direction, float length, out RaycastHit best)
        {
            best = default;
            int count = Physics.SphereCastNonAlloc(start, k_Radius, direction, s_Hits, length,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = s_Hits[i];
                if (hit.distance >= nearest || hit.collider.GetComponentInParent<PlayerCharacterController>())
                    continue;
                nearest = hit.distance;
                best = hit;
                found = true;
            }

            return found;
        }

        void Explode(RaycastHit hit)
        {
            Vector3 point = hit.distance <= 0f ? transform.position : hit.point;
            Health direct = hit.collider.GetComponentInParent<Health>();
            if (direct && direct.gameObject == AbilityCombat.Player)
                direct = null;
            if (direct)
                AbilityCombat.Damage(direct, m_Damage, point, explosion: false);

            if (m_BlastRadius > 0f && m_BlastDamage > 0f)
            {
                float sqr = m_BlastRadius * m_BlastRadius;
                foreach (Health enemy in AbilityCombat.Enemies().ToArray())
                {
                    if (enemy == direct)
                        continue;
                    Vector3 center = AbilityCombat.CenterOf(enemy);
                    if ((center - point).sqrMagnitude <= sqr)
                        AbilityCombat.Damage(enemy, m_BlastDamage, center, explosion: true);
                }
            }

            Vector3 back = -m_Velocity.normalized;
            FxLibrary.Explosion(point + back * 0.2f, Mathf.Max(1f, m_BlastRadius), FxPalette.Cyan, false, true);
            FxLights.Flash(point, new Color(0.4f, 0.9f, 1f), 6f, 8f, 0.25f, true);
            FxAudio.Play3D("Habilidades/Plasma_Explosao", point, 0.75f, 1.15f, 6f);
            Release();
        }

        void Release()
        {
            s_Active.Remove(this);
            if (m_Body)
                m_Body.Hide();
            gameObject.SetActive(false);
            s_Pool.Push(this);
        }
    }
}
