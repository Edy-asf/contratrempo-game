using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;

namespace Icaro
{
    // Esfera do Canhão de Plasma (pedido do usuário em 2026-11-26): sai reta pela mira e explode no primeiro inimigo,
    // parede ou chão (ou no fim do alcance), com dano e raio de PlasmaDamage/PlasmaBlastRadius vezes a carga (de
    // PlasmaMinCharge a 1). Muito mais dano e área que a Singularidade. Relógio do jogador. Desde 2026-11-27 em 3D:
    // esfera azul com rastro e luz, explosão grande com bola de fogo azul, onda no chão, pedras e fumaça.
    public class PlasmaShot : MonoBehaviour
    {
        Vector3 m_Velocity;
        float m_Travelled;
        float m_Charge;
        Transform m_Orb;
        FxEffect m_Trail;
        AudioSource m_Hum;
        int m_Light = -1;

        public static void Fire(Vector3 origin, Vector3 direction, float charge)
        {
            var go = new GameObject("CanhaoDePlasma");
            go.transform.position = origin;
            var shot = go.AddComponent<PlasmaShot>();
            AbilitySettings s = AbilitySettings.Current;
            shot.m_Velocity = direction.normalized * s.PlasmaSpeed;
            shot.m_Charge = charge;
            shot.BuildVisual(Mathf.Lerp(0.35f, 0.7f, charge));
            FxAudio.Play2D("Habilidades/Plasma_Disparo", Mathf.Lerp(0.75f, 1f, charge), Mathf.Lerp(1.08f, 0.94f, charge));
            FxLibrary.Sparks(origin, direction, FxPalette.Blue, 16, 0.6f);
            CameraShake.AddTrauma(0.12f + 0.15f * charge);
        }

        void Update()
        {
            AbilitySettings s = AbilitySettings.Current;
            Vector3 step = m_Velocity * Time.deltaTime;
            float length = step.magnitude;
            RaycastHit[] hits = Physics.SphereCastAll(transform.position, 0.35f, step / Mathf.Max(0.0001f, length),
                length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            Vector3 point = Vector3.zero;
            foreach (RaycastHit hit in hits)
            {
                if (hit.collider.GetComponentInParent<PlayerCharacterController>() || hit.distance >= nearest)
                    continue;
                nearest = hit.distance;
                point = hit.distance > 0f ? hit.point : transform.position;
            }

            if (nearest < float.MaxValue)
            {
                Explode(point, s);
                return;
            }

            transform.position += step;
            m_Travelled += length;
            if (m_Travelled >= s.PlasmaRange)
                Explode(transform.position, s);
        }

        // Esfera azul de faixas rolando com o miolo branco, rastro de faíscas e plasma, luz e o zumbido em voo
        void BuildVisual(float size)
        {
            Material shell = FxMaterials.Fresnel("Plasma_Casca", new Color(0.5f, 0.8f, 3f, 1f), new Color(0.1f, 0.2f, 0.9f, 1f),
                1.8f, 4, FxTextures.Bands, 0.5f, new Vector2(0f, 2.2f));
            Material core = FxMaterials.Fresnel("Plasma_Miolo", new Color(1.5f, 1.8f, 3f, 1f), new Color(2.4f, 2.6f, 3.2f, 1f),
                1f, 2);
            m_Orb = new GameObject("Esfera").transform;
            m_Orb.SetParent(transform, false);
            m_Orb.localScale = Vector3.one * size;
            foreach ((string name, Material material, float scale) in new[] { ("Casca", shell, 1f), ("Miolo", core, 0.55f) })
            {
                var go = new GameObject(name);
                go.transform.SetParent(m_Orb, false);
                go.transform.localScale = Vector3.one * scale;
                go.AddComponent<MeshFilter>().sharedMesh = FxMeshes.Sphere;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            m_Trail = FxEffect.Play("Plasma_Rastro", BuildTrail, transform.position, Vector3.up, size / 0.5f);
            if (m_Trail)
            {
                m_Trail.Duration = float.PositiveInfinity;
                m_Trail.Follow(transform);
            }

            m_Light = FxLights.Attach(transform, Vector3.zero, new Color(0.4f, 0.55f, 1f), 3.5f, 7f);
            m_Hum = FxAudio.Loop("Habilidades/Plasma_Voo", transform, 0.7f, 4f, 1f);
        }

        static FxEffect BuildTrail(Transform root)
        {
            FxSystem.Create(root, "Faiscas", FxMaterials.Additive(FxTextures.Dot, 3, 2.6f)).PerMeter(7f).Sphere(0.18f)
                .Speed(0.5f, 2f).Life(0.2f, 0.45f).Size(0.06f, 0.12f).Drag(1.5f).Max(120)
                .Color(new Color(0.7f, 0.8f, 1f), new Color(0.35f, 0.45f, 1f))
                .Fade(0.4f, 3, new Color(0.8f, 0.9f, 1f), new Color(0.4f, 0.55f, 1f), new Color(0.3f, 0.2f, 0.9f));
            FxSystem.Create(root, "Plasma", FxMaterials.Additive(FxTextures.Smoke, 3, 1.4f)).PerMeter(2.2f).Sphere(0.1f)
                .Speed(0f, 0.3f).Life(0.25f, 0.4f).Size(0.4f, 0.6f).Grow(1f, 0.2f).Sheet(4).Spin(-90f, 90f).Max(60)
                .Color(new Color(0.4f, 0.55f, 1f)).Fade(0.3f, 3, new Color(0.5f, 0.65f, 1f), new Color(0.3f, 0.3f, 0.9f));
            var effect = root.gameObject.AddComponent<FxEffect>();
            effect.Duration = float.PositiveInfinity;
            return effect;
        }

        void LateUpdate()
        {
            if (m_Orb)
                m_Orb.localRotation = Quaternion.Euler(Time.time * 300f, Time.time * 410f, 0f);
        }

        void OnDestroy()
        {
            if (m_Trail)
                m_Trail.StopEmitting();
            if (m_Light >= 0)
                FxLights.Release(m_Light, 0.05f);
            if (m_Hum)
                m_Hum.Stop();
        }

        void Explode(Vector3 point, AbilitySettings s)
        {
            float radius = s.PlasmaBlastRadius * Mathf.Lerp(0.6f, 1f, m_Charge);
            AbilityCombat.Blast(point, radius, s.PlasmaDamage * m_Charge);
            // Explosão grande: no chão (com pedras e onda) ou no ar/parede
            bool ground = Physics.Raycast(point + Vector3.up * 0.5f, Vector3.down, out RaycastHit floor, 1.6f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            FxLibrary.Explosion(ground ? floor.point : point, radius * 0.6f, FxPalette.Blue, ground);
            if (ground)
                FxLibrary.GroundShock(floor.point, radius * 1.1f, FxPalette.Blue);
            FxAudio.Play3D("Habilidades/Plasma_Explosao", point, 1f, Mathf.Lerp(1.1f, 0.95f, m_Charge), 14f, 0.03f);
            GameObject player = AbilityCombat.Player;
            if (player && Vector3.Distance(player.transform.position, point) < 25f)
                CameraShake.AddTrauma(0.35f * m_Charge);
            Destroy(gameObject);
        }
    }
}
