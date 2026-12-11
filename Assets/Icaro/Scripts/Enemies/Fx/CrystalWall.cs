using System.Collections;
using System.Collections.Generic;
using Unity.FPS.Game;
using UnityEngine;

namespace Icaro
{
    // Paredão de cristal (pedido do usuário em 2026-12-09): na sala 7 do Bosque, quando o jogador vai até a ponte do
    // elevador, agulhas de cristal lilás gigantes rompem do chão numa barreira atravessada no caminho, do meio para as
    // pontas, e o jogador que estiver perto é ferido e jogado para trás no chão (PlayerKnockdown). A barreira fica de pé
    // (com colisão) até Shatter, quando racha, solta faíscas e afunda. As mesmas agulhas da chuva de cristais do Golem
    // Ancião (CrystalSpikeLine.SpikeMesh), bem maiores. Anda no relógio dos inimigos (CombatTiming).
    // 2026-12-10 (pedido do usuário): tamanho pela ficha ('scale', LiftWallScale), rompe debaixo do jogador que passou
    // da linha (a colisão só liga quando ele já foi jogado para fora dela), a terra estoura com poeira ao longo da
    // barreira (GroundEmergeFx) e o tremor é bem mais forte.
    public class CrystalWall : MonoBehaviour
    {
        const float k_Spacing = 1.5f;
        const float k_Height = 7f;
        const float k_Depth = 2.4f;
        const float k_SpreadTime = 0.3f;

        static readonly Color k_Lilac = new Color(0.78f, 0.5f, 1f);
        static Material s_Fallback;

        readonly List<Transform> m_Spikes = new List<Transform>();
        BoxCollider m_Collider;
        float m_Scale = 1f;
        bool m_Shattered;

        public bool Shattered => m_Shattered;

        // center: meio da barreira no chão; push: para onde o jogador é jogado (o lado de cá da barreira); width: largura
        public static CrystalWall Raise(Vector3 center, Vector3 push, float width, Material crystal, float scale = 1f)
        {
            push.y = 0f;
            if (push.sqrMagnitude < 0.01f)
                push = Vector3.back;
            push.Normalize();
            var go = new GameObject("Paredao_Cristal");
            go.transform.SetPositionAndRotation(Ground(center), Quaternion.LookRotation(push));
            var wall = go.AddComponent<CrystalWall>();
            wall.m_Scale = Mathf.Max(0.3f, scale);
            wall.StartCoroutine(wall.Erupt(width, crystal ? crystal : FallbackMaterial()));
            return wall;
        }

        // A barreira bate no jogador: ferido e jogado para trás (o arremesso só se ele estiver perto)
        public void Strike(float damage, Vector2 knockback, float downTime, float reach)
        {
            if (!BossTarget.Exists)
                return;
            Vector3 local = transform.InverseTransformPoint(BossTarget.Feet);
            if (local.z < -reach || local.z > reach * 2.5f || Mathf.Abs(local.y) > 6f)
                return;
            if (damage > 0f)
                BossTarget.Damage(damage, gameObject, BossTarget.Chest, heavy: true);
            PlayerKnockdown.Knock(transform.forward * knockback.x + Vector3.up * knockback.y, downTime);
        }

        IEnumerator Erupt(float width, Material crystal)
        {
            float height = k_Height * m_Scale, depth = k_Depth * m_Scale, spacing = k_Spacing * m_Scale;

            // O chão treme forte, racha em luz e a terra estoura com poeira ao longo de toda a barreira
            FxLibrary.GroundShock(transform.position, width * 0.5f, FxPalette.Lilac);
            EnemySounds.Play(LiftSounds.Crack, transform.position, 1f, 0.6f, 0.03f, 30f);
            EnemySounds.Play(EnemySounds.GolemEmerge, transform.position, 1f, 0.8f, 0.03f, 30f);
            CameraShake.AddTrauma(0.85f);
            int bursts = Mathf.Max(2, Mathf.CeilToInt(width / 4f));
            for (int i = 0; i < bursts; i++)
            {
                float x = (i - (bursts - 1) * 0.5f) * (width / bursts);
                GroundEmergeFx.Play(Ground(transform.TransformPoint(new Vector3(x, 0f, 0f))), 2.2f * m_Scale, 0.1f, 0.6f);
            }
            StartCoroutine(Rumble());

            // Colisão: liga quando o jogador já saiu de cima da linha (o paredão rompe debaixo dele) ou em 1 s
            m_Collider = gameObject.AddComponent<BoxCollider>();
            m_Collider.center = new Vector3(0f, height * 0.5f, 0f);
            m_Collider.size = new Vector3(width, height, depth);
            m_Collider.enabled = false;
            StartCoroutine(EnableCollider(width, depth));

            // Duas fileiras desencontradas, do meio para as pontas
            int count = Mathf.Max(3, Mathf.CeilToInt(width / spacing));
            var order = new List<(float x, float z, float delay)>();
            for (int row = 0; row < 2; row++)
            for (int i = 0; i < count; i++)
            {
                float x = (i - (count - 1) * 0.5f) * spacing + (row == 1 ? spacing * 0.5f : 0f);
                if (Mathf.Abs(x) > width * 0.5f)
                    continue;
                float z = (row == 0 ? -0.5f : 0.6f) * m_Scale;
                order.Add((x, z, Mathf.Abs(x) / (width * 0.5f) * k_SpreadTime + row * 0.05f));
            }
            order.Sort((a, b) => a.delay.CompareTo(b.delay));

            FxLights.Flash(transform.position + Vector3.up * 3f * m_Scale, k_Lilac, 12f, 28f, 0.7f);
            float start = CombatTiming.Now;
            int sound = 0;
            foreach ((float x, float z, float delay) in order)
            {
                while (CombatTiming.Now - start < delay)
                    yield return null;
                Vector3 p = Ground(transform.TransformPoint(new Vector3(x, 0f, z)));
                bool middle = Mathf.Abs(x) < width * 0.3f;
                m_Spikes.Add(Spike(p, crystal, m_Scale * (middle ? Random.Range(2.6f, 3.3f) : Random.Range(1.9f, 2.6f))));
                if (sound++ % 3 == 0)
                    EnemySounds.Play(LiftSounds.Crack, p, 0.6f, Random.Range(0.8f, 1.2f), 0.06f, 14f);
                if (sound % 4 == 0)
                    FxLibrary.Sparks(p + Vector3.up * 0.5f, Vector3.up, FxPalette.Lilac, 10, 1.2f);
            }
        }

        // Tremor que continua um pouco depois do estouro, sumindo
        IEnumerator Rumble()
        {
            for (float t = 0f; t < 0.8f; t += Time.deltaTime)
            {
                CameraShake.AddTrauma(Time.deltaTime * 0.9f * (1f - t / 0.8f));
                yield return null;
            }
        }

        IEnumerator EnableCollider(float width, float depth)
        {
            float start = Time.time;
            while (Time.time - start < 1f && BossTarget.Exists)
            {
                Vector3 local = transform.InverseTransformPoint(BossTarget.Feet);
                bool inside = Mathf.Abs(local.x) < width * 0.5f + 0.8f && Mathf.Abs(local.z) < depth * 0.5f + 0.8f;
                if (!inside)
                    break;
                yield return null;
            }

            if (m_Collider && !m_Shattered)
                m_Collider.enabled = true;
        }

        // Racha e afunda (o Golem Ancião morreu)
        public void Shatter()
        {
            if (m_Shattered)
                return;
            m_Shattered = true;
            if (m_Collider)
                m_Collider.enabled = false;
            StartCoroutine(Sink());
        }

        IEnumerator Sink()
        {
            FxLights.Flash(transform.position + Vector3.up * 3f, k_Lilac, 8f, 20f, 0.6f);
            EnemySounds.Play(LiftSounds.Crack, transform.position, 1f, 0.8f, 0.03f, 30f);
            for (int i = 0; i < m_Spikes.Count; i += 3)
                if (m_Spikes[i])
                    FxLibrary.Sparks(m_Spikes[i].position + Vector3.up * 2f, Vector3.up, FxPalette.Lilac, 12, 1.4f);
            CameraShake.AddTrauma(0.35f);
            for (float t = 0f; t < 1.2f; t += CombatTiming.DeltaTime)
            {
                float speed = Mathf.Lerp(2f, 10f, t / 1.2f) * m_Scale;
                foreach (Transform s in m_Spikes)
                    if (s)
                        s.position += Vector3.down * (CombatTiming.DeltaTime * speed);
                yield return null;
            }

            Destroy(gameObject);
        }

        Transform Spike(Vector3 at, Material crystal, float size)
        {
            var go = new GameObject("Agulha");
            go.transform.SetParent(transform, true);
            go.transform.position = at;
            go.transform.rotation = Quaternion.Euler(Random.Range(-10f, 10f), Random.Range(0f, 360f), Random.Range(-10f, 10f));
            go.AddComponent<MeshFilter>().sharedMesh = CrystalSpikeLine.SpikeMesh();
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = crystal;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            StartCoroutine(Rise(go.transform, size));
            return go.transform;
        }

        static IEnumerator Rise(Transform spike, float size)
        {
            for (float t = 0f; t < 0.14f && spike; t += CombatTiming.DeltaTime)
            {
                spike.localScale = new Vector3(size, size * Mathf.SmoothStep(0.1f, 1f, t / 0.14f), size);
                yield return null;
            }

            if (spike)
                spike.localScale = Vector3.one * size;
        }

        static Vector3 Ground(Vector3 p)
        {
            if (Physics.Raycast(p + Vector3.up * 6f, Vector3.down, out RaycastHit hit, 14f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && !hit.collider.GetComponentInParent<Health>() &&
                !hit.collider.GetComponentInParent<CrystalWall>())
                return hit.point;
            return p;
        }

        // Sem o material do Golem Ancião: cristal lilás aceso em URP/Lit
        static Material FallbackMaterial()
        {
            if (s_Fallback)
                return s_Fallback;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            s_Fallback = new Material(shader ? shader : Shader.Find("Standard")) { name = "Cristal_Paredao" };
            s_Fallback.SetColor("_BaseColor", new Color(0.62f, 0.4f, 0.9f));
            s_Fallback.SetFloat("_Smoothness", 0.8f);
            s_Fallback.EnableKeyword("_EMISSION");
            s_Fallback.SetColor("_EmissionColor", k_Lilac * 1.6f);
            s_Fallback.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            return s_Fallback;
        }
    }
}
