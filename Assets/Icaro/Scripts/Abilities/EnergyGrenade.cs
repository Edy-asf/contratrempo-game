using System.Collections;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;

namespace Icaro
{
    // Singularidade (pedido do usuário em 2026-11-26): a esfera de energia voa em arco, para no primeiro obstáculo ou
    // inimigo, sobe até flutuar um pouco acima do chão e puxa por SingularityPullTime segundos os inimigos a até
    // SingularityPullRadius (inclusive os voadores; chefes, Golems e a Flor-canhão não se mexem). Depois explode
    // (SingularityBlastRadius, SingularityDamage). Relógio do jogador. Desde 2026-11-27 em 3D (SingularityVisual):
    // núcleo escuro de borda ciano, anéis de acreção, redemoinho em espiral, colapso e explosão com onda no chão.
    public class EnergyGrenade : MonoBehaviour
    {
        const float k_Gravity = 22f;
        const float k_MaxFlight = 2.5f;

        public static void Throw(Vector3 origin, Vector3 direction)
        {
            var go = new GameObject("Singularidade");
            go.transform.position = origin;
            var grenade = go.AddComponent<EnergyGrenade>();
            grenade.StartCoroutine(grenade.Run(direction));
        }

        IEnumerator Run(Vector3 direction)
        {
            AbilitySettings s = AbilitySettings.Current;
            SingularityVisual orb = SingularityVisual.Create(transform);
            orb.SetCore(0.32f);
            FxAudio.Play2D("Habilidades/Singularidade_Lancar", 0.8f);
            FxEffect trail = FxEffect.Play("Singularidade_Rastro", BuildTrail, transform.position, Vector3.up);
            if (trail)
            {
                trail.Duration = float.PositiveInfinity;
                trail.Follow(transform);
            }

            // Voo em arco até bater em algo
            Vector3 velocity = direction.normalized * s.SingularityThrowSpeed + Vector3.up * s.SingularityThrowLift;
            Vector3 normal = Vector3.up;
            bool grounded = false;
            for (float t = 0f; t < k_MaxFlight; t += Time.deltaTime)
            {
                float dt = Time.deltaTime;
                velocity += Vector3.down * (k_Gravity * dt);
                Vector3 step = velocity * dt;
                if (Physics.SphereCast(transform.position, 0.25f, step.normalized, out RaycastHit hit, step.magnitude,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                    !hit.collider.GetComponentInParent<PlayerCharacterController>())
                {
                    transform.position = hit.point + hit.normal * 0.3f;
                    normal = hit.normal;
                    grounded = hit.normal.y > 0.6f;
                    break;
                }

                transform.position += step;
                yield return null;
            }

            if (trail)
                trail.StopEmitting();
            // Crava: baque grave e o campo se abrindo (no lugar do plim agudo)
            FxAudio.Play3D("Habilidades/Singularidade_Armar", transform.position, 1f, 1f, 6f);
            FxLibrary.Sparks(transform.position, normal, FxPalette.Cyan, 18);

            // Sobe até flutuar (no chão) ou fica onde bateu (parede, teto, inimigo)
            Vector3 start = transform.position;
            Vector3 hover = grounded ? start + Vector3.up * s.SingularityHover : start + normal * 0.4f;
            for (float t = 0f; t < 0.2f; t += Time.deltaTime)
            {
                transform.position = Vector3.Lerp(start, hover, Mathf.SmoothStep(0f, 1f, t / 0.2f));
                yield return null;
            }

            transform.position = hover;

            // Puxão
            Vector3 center = transform.position;
            float radius = s.SingularityPullRadius;
            orb.BeginVortex(radius);
            AudioSource hum = FxAudio.Loop("Habilidades/Singularidade_Puxao", transform, 0.85f, 6f, 0f);
            // O colapso começa um pouco antes do fim do puxão (o núcleo se fecha e a sucção sobe)
            float collapseAt = Mathf.Max(0f, s.SingularityPullTime - 0.45f);
            bool collapsing = false;
            for (float t = 0f; t < s.SingularityPullTime; t += Time.deltaTime)
            {
                float u = t / s.SingularityPullTime;
                if (hum)
                    hum.pitch = Mathf.Lerp(0.9f, 1.3f, u);
                if (!collapsing && t >= collapseAt)
                {
                    collapsing = true;
                    FxAudio.Play3D("Habilidades/Singularidade_Colapso", center, 1f, 1f, 8f, 0f);
                }

                float size = collapsing
                    ? Mathf.Lerp(0.9f, 0.12f, Mathf.SmoothStep(0f, 1f, (t - collapseAt) / 0.45f))
                    : Mathf.Lerp(0.45f, 0.9f, Mathf.SmoothStep(0f, 1f, t / Mathf.Max(0.01f, collapseAt)));
                orb.SetCore(size);
                orb.SetPull(u);
                Pull(center, radius, s, Time.deltaTime);
                yield return null;
            }

            if (hum)
                hum.Stop();
            orb.Release();

            // Explosão
            AbilityCombat.Blast(center, s.SingularityBlastRadius, s.SingularityDamage);
            bool nearGround = Physics.Raycast(center, Vector3.down, out RaycastHit floor, s.SingularityBlastRadius,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            FxLibrary.Explosion(center, s.SingularityBlastRadius * 0.55f, FxPalette.Cyan, false);
            if (nearGround)
                FxLibrary.GroundShock(floor.point, s.SingularityBlastRadius, FxPalette.Cyan);
            FxAudio.Play3D("Habilidades/Singularidade_Explosao", center, 1f, 1f, 10f, 0.03f);
            GameObject player = AbilityCombat.Player;
            if (player && Vector3.Distance(player.transform.position, center) < 15f)
                CameraShake.AddTrauma(0.2f);
            Destroy(gameObject);
        }

        // Rastro de faíscas ciano da esfera em voo
        static FxEffect BuildTrail(Transform root)
        {
            FxSystem.Create(root, "Rastro", FxMaterials.Additive(FxTextures.Dot, 3, 2.4f)).PerMeter(9f).Sphere(0.12f)
                .Speed(0.2f, 0.8f).Life(0.25f, 0.45f).Size(0.08f, 0.16f).Grow(1f, 0.2f).Max(80)
                .Color(new Color(0.6f, 1f, 1f), new Color(0.2f, 0.7f, 1f))
                .Fade(0.4f, 3, new Color(0.7f, 1f, 1f), new Color(0.3f, 0.8f, 1f), new Color(0.1f, 0.4f, 0.9f));
            var effect = root.gameObject.AddComponent<FxEffect>();
            effect.Duration = float.PositiveInfinity;
            return effect;
        }

        static void Pull(Vector3 center, float radius, AbilitySettings s, float dt)
        {
            foreach (Health enemy in AbilityCombat.Enemies().ToArray())
            {
                if (!AbilityCombat.CanDisplace(enemy))
                    continue;
                Vector3 offset = center - AbilityCombat.CenterOf(enemy);
                float distance = offset.magnitude;
                if (distance > radius || distance < 0.8f)
                    continue;
                float speed = Mathf.Lerp(s.SingularityPullSpeed, s.SingularityPullEdgeSpeed, distance / radius);
                float step = Mathf.Min(speed * dt, distance - 0.8f);
                AbilityCombat.Displace(enemy, offset / distance * step);
            }
        }
    }
}
