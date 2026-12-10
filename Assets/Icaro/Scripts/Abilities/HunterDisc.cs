using System.Collections;
using System.Collections.Generic;
using Unity.FPS.Game;
using UnityEngine;

namespace Icaro
{
    // Disco de Caça (pedido do usuário em 2026-11-26, como o bumerangue da Caçadora do Risk of Rain 2): o primeiro alvo
    // é o inimigo mais perto da mira dentro de uma zona larga no centro da tela (GlaiveAimZone; os cantos não contam).
    // O disco voa até ele, ricocheteia no inimigo mais próximo ainda não atingido (GlaiveBounceRange, com linha de
    // visão) até GlaiveTargets acertos, cada um GlaiveBounceBonus mais forte, e volta perseguindo o jogador
    // (atravessa paredes na volta). Sem alvo na zona, voa reto pela mira, acerta quem cruzar o caminho e volta.
    // Desde 2026-11-27 é um disco 3D de verdade (HunterDiscVisual), com faíscas a cada corte e sons próprios
    // (Disco_Lancar, Disco_Giro, Disco_Corte, Disco_Pegar).
    public class HunterDisc : MonoBehaviour
    {
        const float k_HitDistance = 0.9f;
        const float k_StraightDistance = 22f;
        const float k_MaxLife = 7f;

        public static void Launch(Vector3 origin)
        {
            var go = new GameObject("DiscoDeCaca");
            go.transform.position = origin;
            var disc = go.AddComponent<HunterDisc>();
            disc.StartCoroutine(disc.Run());
        }

        readonly HashSet<Health> m_Hit = new HashSet<Health>();
        float m_Life;

        IEnumerator Run()
        {
            AbilitySettings s = AbilitySettings.Current;
            HunterDiscVisual visual = HunterDiscVisual.Create(transform);
            FxAudio.Play2D("Habilidades/Disco_Lancar", 0.85f);

            Health target = AbilityCombat.PickNearCrosshair(transform.position, s.GlaiveAimZone, s.GlaiveRange);
            if (!target)
            {
                // Reto pela mira, acertando quem estiver no caminho
                Vector3 direction = AbilityCombat.AimDirection(transform.position);
                for (float d = 0f; d < k_StraightDistance && m_Hit.Count < s.GlaiveTargets; d += s.GlaiveSpeed * Time.deltaTime)
                {
                    transform.position += direction * (s.GlaiveSpeed * Time.deltaTime);
                    foreach (Health enemy in AbilityCombat.Enemies().ToArray())
                        if (!m_Hit.Contains(enemy) &&
                            Vector3.Distance(AbilityCombat.CenterOf(enemy), transform.position) < k_HitDistance * 1.6f)
                            Strike(enemy, s);
                    if (Blocked(direction, s.GlaiveSpeed * Time.deltaTime))
                        break;
                    yield return null;
                }
            }
            else
            {
                // Ricochetes
                while (target && m_Hit.Count < s.GlaiveTargets && m_Life < k_MaxLife)
                {
                    if (!AbilityCombat.IsAlive(target))
                    {
                        target = AbilityCombat.Nearest(transform.position, s.GlaiveBounceRange, m_Hit);
                        continue;
                    }

                    Vector3 aim = AbilityCombat.CenterOf(target);
                    Vector3 offset = aim - transform.position;
                    float step = s.GlaiveSpeed * Time.deltaTime;
                    if (offset.magnitude <= Mathf.Max(k_HitDistance, step))
                    {
                        transform.position = aim;
                        Strike(target, s);
                        target = m_Hit.Count < s.GlaiveTargets
                            ? AbilityCombat.Nearest(transform.position, s.GlaiveBounceRange, m_Hit)
                            : null;
                        continue;
                    }

                    transform.position += offset.normalized * step;
                    m_Life += Time.deltaTime;
                    yield return null;
                }
            }

            // Volta para o jogador (atravessa tudo)
            bool catchReady = false;
            FxAudio.Play3D("Habilidades/Esquiva", transform.position, 0.6f, 0.85f, 3f);
            while (m_Life < k_MaxLife)
            {
                GameObject player = AbilityCombat.Player;
                if (!player)
                    break;
                Vector3 chest = player.transform.position + Vector3.up * 1.3f;
                Vector3 offset = chest - transform.position;
                float step = s.GlaiveSpeed * 1.2f * Time.deltaTime;
                // A mão aberta sobe um pouco antes de o disco chegar (AbilityHand)
                if (!catchReady && AbilityHand.Instance &&
                    offset.magnitude - 1.2f <= s.GlaiveSpeed * 1.2f * AbilityHandSettings.Current.CatchLead)
                {
                    catchReady = true;
                    AbilityHand.Instance.PrepareCatch();
                }

                if (offset.magnitude <= Mathf.Max(1.2f, step))
                {
                    if (AbilityHand.Instance)
                        AbilityHand.Instance.Catch();
                    // 'Clack' mecânico da mão pegando o disco (no lugar do plim agudo)
                    FxAudio.Play2D("Habilidades/Disco_Pegar", 0.8f);
                    break;
                }

                transform.position += offset.normalized * step;
                m_Life += Time.deltaTime;
                yield return null;
            }

            visual.Release();
            Destroy(gameObject);
        }

        void Strike(Health enemy, AbilitySettings s)
        {
            float damage = s.GlaiveDamage * (1f + s.GlaiveBounceBonus * m_Hit.Count);
            m_Hit.Add(enemy);
            AbilityCombat.Damage(enemy, damage, transform.position, explosion: false);
            // Faíscas de metal e de energia saindo para o lado do corte, e o 'shing'
            Vector3 away = transform.position - (AbilityCombat.Player ? AbilityCombat.Player.transform.position : transform.position - transform.forward);
            FxLibrary.Sparks(transform.position, away.sqrMagnitude > 0.01f ? away.normalized : Vector3.up, FxPalette.Cyan, 22);
            FxLibrary.Sparks(transform.position, Vector3.up, FxPalette.Amber, 14, 0.8f);
            FxAudio.Play3D("Habilidades/Disco_Corte", transform.position, 1f, 1f, 6f, 0.05f);
        }

        bool Blocked(Vector3 direction, float distance) =>
            Physics.Raycast(transform.position, direction, out RaycastHit hit, distance + 0.2f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
            !hit.collider.GetComponentInParent<EnemyStats>() &&
            !hit.collider.GetComponentInParent<Unity.FPS.Gameplay.PlayerCharacterController>();
    }
}
