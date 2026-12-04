using System.Collections.Generic;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.AI;

namespace Icaro
{
    // Peças comuns das habilidades de combate (Singularidade, Disco de Caça, Canhão de Plasma, Pisão Sísmico):
    // - os inimigos vivos da sala (os mesmos que a assistência de mira enxerga: RoomManager, chefe e alvos de treino);
    // - dano do jogador pelo caminho de sempre (CombatEvents.ApplyDamage, não é dano de item: os itens reagem a ele),
    //   com o multiplicador de dano dos tiros (PlayerStats.DamageMultiplier);
    // - deslocar um inimigo (puxão e empurrão): pelo NavMeshAgent.Move quando anda no chão (nunca sai da malha) ou
    //   direto no transform (voadores). Chefes, Golems e a Flor-canhão (presa no poleiro) não se mexem.
    public static class AbilityCombat
    {
        static readonly List<Health> s_Enemies = new List<Health>();

        public static GameObject Player => PlayerStats.Instance ? PlayerStats.Instance.gameObject : null;

        // Inimigos vivos agora (lista reaproveitada: copiar se for guardar)
        public static List<Health> Enemies()
        {
            s_Enemies.Clear();
            RoomManager room = RoomManager.Active;
            if (room)
            {
                IReadOnlyList<GameObject> alive = room.AliveEnemies;
                for (int i = 0; i < alive.Count; i++)
                {
                    GameObject enemy = alive[i];
                    if (enemy && enemy.activeInHierarchy && enemy.TryGetComponent(out Health health) && IsAlive(health))
                        s_Enemies.Add(health);
                }

                if (room.Boss && IsAlive(room.Boss) && !s_Enemies.Contains(room.Boss) &&
                    !(room.Boss.TryGetComponent(out BossAI boss) && boss.Vanished))
                    s_Enemies.Add(room.Boss);
            }

            foreach (Health extra in AimAssist.ExtraTargets)
                if (extra && IsAlive(extra) && !s_Enemies.Contains(extra))
                    s_Enemies.Add(extra);
            return s_Enemies;
        }

        public static bool IsAlive(Health health) => health && health.CurrentHealth > 0f;

        public static Vector3 CenterOf(Health health) => ItemProcs.CenterOf(health);

        // Multiplicador de dano do jogador (itens, Coração Aeônida e a Sobrecarga)
        public static float DamageScale => PlayerStats.Instance ? PlayerStats.Instance.DamageMultiplier : 1f;

        // Dano base 'amount' (já sem o multiplicador do jogador, que entra aqui)
        public static void Damage(Health enemy, float amount, Vector3 point, bool explosion)
        {
            if (!IsAlive(enemy))
                return;
            var damageable = enemy.GetComponentInChildren<Damageable>();
            if (damageable)
                CombatEvents.ApplyDamage(damageable, amount * DamageScale, Player, point, explosion: explosion);
        }

        // Dano em área: todos os inimigos com o centro a até 'radius'
        public static int Blast(Vector3 center, float radius, float amount)
        {
            int hits = 0;
            foreach (Health enemy in Enemies().ToArray())
            {
                Vector3 point = CenterOf(enemy);
                if ((point - center).sqrMagnitude > radius * radius)
                    continue;
                Damage(enemy, amount, point, explosion: true);
                hits++;
            }

            return hits;
        }

        // Pode ser puxado ou empurrado?
        public static bool CanDisplace(Health enemy)
        {
            if (!IsAlive(enemy))
                return false;
            var stats = enemy.GetComponent<EnemyStats>();
            if (!stats || stats.IsBoss)
                return false;
            return !enemy.GetComponent<GolemAI>() && !enemy.GetComponent<EspinhentoAI>() && !enemy.GetComponent<BossAI>();
        }

        // Desloca o inimigo em 'delta' metros neste frame
        public static void Displace(Health enemy, Vector3 delta)
        {
            if (!enemy || delta.sqrMagnitude < 1e-8f)
                return;
            var agent = enemy.GetComponent<NavMeshAgent>();
            if (agent && agent.enabled && agent.isOnNavMesh)
            {
                delta.y = 0f;
                agent.Move(delta);
            }
            else if (!agent || !agent.enabled)
                enemy.transform.position += delta;
        }

        // Tiros e ataques dos inimigos no ar a até 'radius' de 'center' somem (Pisão Sísmico)
        public static void ClearHostilesWithin(Vector3 center, float radius)
        {
            EnemyBolt.ClearWithin(center, radius);
            EnemyMortar.ClearWithin(center, radius);
            float sqr = radius * radius;
            foreach (ZangaoProjectile p in Object.FindObjectsByType<ZangaoProjectile>(FindObjectsInactive.Exclude))
                if ((p.transform.position - center).sqrMagnitude <= sqr)
                    PrefabPool.Release(p.gameObject);
            foreach (BossProjectile p in Object.FindObjectsByType<BossProjectile>(FindObjectsInactive.Exclude))
                if ((p.transform.position - center).sqrMagnitude <= sqr)
                    PrefabPool.Release(p.gameObject);
            foreach (WorldSpeedProjectile p in Object.FindObjectsByType<WorldSpeedProjectile>(FindObjectsInactive.Exclude))
                if ((p.transform.position - center).sqrMagnitude <= sqr)
                    Object.Destroy(p.gameObject);
        }

        // Câmera do jogador (a das armas) e um ponto de saída das habilidades um pouco abaixo e à direita dos olhos
        public static Camera ViewCamera
        {
            get
            {
                var weapons = Player ? Player.GetComponent<PlayerWeaponsManager>() : null;
                return weapons && weapons.WeaponCamera ? weapons.WeaponCamera : Camera.main;
            }
        }

        public static Vector3 LaunchPoint()
        {
            Camera camera = ViewCamera;
            if (!camera)
                return Player ? Player.transform.position + Vector3.up * 1.6f : Vector3.zero;
            Transform view = camera.transform;
            return view.position + view.forward * 0.6f + view.right * 0.25f - view.up * 0.2f;
        }

        // Direção de mira: o ponto que o centro da tela acerta (a assistência de mira decide, como num tiro sem alvo)
        public static Vector3 AimDirection(Vector3 from)
        {
            var assist = Player ? Player.GetComponent<AimAssist>() : null;
            if (assist)
                return assist.CenterDirection(from);
            Camera camera = ViewCamera;
            return camera ? camera.transform.forward : Vector3.forward;
        }

        // Inimigo mais perto do centro da tela dentro de 'zone' (fração da altura) e do alcance, com linha de visão
        public static Health PickNearCrosshair(Vector3 from, float zone, float range)
        {
            Camera camera = ViewCamera;
            var assist = Player ? Player.GetComponent<AimAssist>() : null;
            if (!camera)
                return null;
            Health best = null;
            float bestScore = float.MaxValue;
            foreach (Health enemy in Enemies())
            {
                Vector3 aim = CenterOf(enemy);
                float distance = Vector3.Distance(camera.transform.position, aim);
                if (distance > range)
                    continue;
                Vector3 viewport = camera.WorldToViewportPoint(aim);
                if (viewport.z <= 0f)
                    continue;
                float dx = (viewport.x - 0.5f) * camera.aspect, dy = viewport.y - 0.5f;
                float screen = Mathf.Sqrt(dx * dx + dy * dy);
                if (screen > zone)
                    continue;
                float score = screen / zone + 0.15f * distance / range;
                if (score >= bestScore || (assist && !assist.HasLineOfSight(from, aim, enemy)))
                    continue;
                best = enemy;
                bestScore = score;
            }

            return best;
        }

        // Inimigo vivo mais perto de 'from' fora de 'exclude', a até 'range', com linha de visão
        public static Health Nearest(Vector3 from, float range, ICollection<Health> exclude)
        {
            var assist = Player ? Player.GetComponent<AimAssist>() : null;
            Health best = null;
            float bestDistance = range;
            foreach (Health enemy in Enemies())
            {
                if (exclude != null && exclude.Contains(enemy))
                    continue;
                Vector3 aim = CenterOf(enemy);
                float distance = Vector3.Distance(from, aim);
                if (distance >= bestDistance || (assist && !assist.HasLineOfSight(from, aim, enemy)))
                    continue;
                best = enemy;
                bestDistance = distance;
            }

            return best;
        }
    }
}
