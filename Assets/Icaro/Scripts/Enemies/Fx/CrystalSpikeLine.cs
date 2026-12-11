using System.Collections;
using System.Collections.Generic;
using Unity.FPS.Game;
using UnityEngine;

namespace Icaro
{
    // Chuva de cristais do Golem Ancião (pedido do usuário em 2026-11-25): ele bate o punho no chão e uma fileira de
    // agulhas de cristal lilás brota do chão em linha até onde o jogador estava. Aviso: a trilha acende no chão
    // (TelegraphLine pelo relevo, piscando cada vez mais rápido) durante 'warning'; depois as agulhas rompem uma a uma
    // a partir do golem, na velocidade 'speed', e cada uma fere o jogador que estiver a 'radius' dela (um acerto só por
    // fileira). Ficam um instante e afundam. Anda no relógio dos inimigos (CombatTiming).
    public class CrystalSpikeLine : MonoBehaviour
    {
        static Mesh s_Mesh;

        public static void Play(GameObject owner, Vector3 from, Vector3 to, float damage, float radius, float spacing,
            float speed, float warning, Material lineMaterial, Material crystal, Color color)
        {
            var go = new GameObject("Cristais_Fileira");
            var line = go.AddComponent<CrystalSpikeLine>();
            line.StartCoroutine(line.Run(owner, from, to, damage, radius, spacing, speed, warning, lineMaterial, crystal,
                color));
        }

        IEnumerator Run(GameObject owner, Vector3 from, Vector3 to, float damage, float radius, float spacing,
            float speed, float warning, Material lineMaterial, Material crystal, Color color)
        {
            Vector3 flat = to - from;
            flat.y = 0f;
            float length = flat.magnitude;
            if (length < 0.5f)
            {
                Destroy(gameObject);
                yield break;
            }

            Vector3 dir = flat / length;
            var points = new List<Vector3>();
            for (float d = 2.5f; d <= length + spacing * 0.5f; d += spacing)
                points.Add(Ground(from + dir * d));

            // Aviso: a trilha no chão
            TelegraphLine path = lineMaterial ? TelegraphLine.Create(transform, lineMaterial, "Trilha") : null;
            for (float t = 0f; t < warning; t += CombatTiming.DeltaTime)
            {
                float u = t / Mathf.Max(0.01f, warning);
                float blink = 0.5f + 0.5f * Mathf.Sin(t * Mathf.Lerp(10f, 36f, u));
                if (path)
                {
                    path.SetStyle(Mathf.Lerp(0.5f, radius * 1.4f, u), color * (0.45f + 0.55f * blink));
                    path.SetGroundPath(from + dir * 2f, from + dir * (length + spacing * 0.5f));
                }

                yield return null;
            }

            if (path)
                path.Hide();

            // As agulhas rompem uma a uma
            bool hit = false;
            var spikes = new List<Transform>();
            float step = spacing / Mathf.Max(1f, speed);
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 p = points[i];
                spikes.Add(Spike(p, crystal, i));
                if (i % 2 == 0)
                    EnemySounds.Play(LiftSounds.Crack, p, 0.45f, Random.Range(1.3f, 1.7f), 0.06f, 6f);
                if (!hit && BossTarget.Exists && BossTarget.FlatDistance(p) <= radius &&
                    Mathf.Abs(BossTarget.Feet.y - p.y) < 2.5f)
                {
                    hit = true;
                    BossTarget.Damage(damage, owner ? owner : gameObject, BossTarget.Chest);
                }

                yield return CombatTiming.Wait(step);
            }

            // Ficam um instante e afundam
            yield return CombatTiming.Wait(0.9f);
            for (float t = 0f; t < 0.5f; t += CombatTiming.DeltaTime)
            {
                foreach (Transform s in spikes)
                    if (s)
                        s.position += Vector3.down * (CombatTiming.DeltaTime * 4f);
                yield return null;
            }

            Destroy(gameObject);
        }

        // Uma touceira de agulhas: rompe do chão num instante, com tamanho e giro sorteados
        Transform Spike(Vector3 at, Material crystal, int index)
        {
            var go = new GameObject("Agulha");
            go.transform.SetParent(transform, false);
            go.transform.position = at;
            go.transform.rotation = Quaternion.Euler(Random.Range(-8f, 8f), Random.Range(0f, 360f), Random.Range(-8f, 8f));
            float size = Random.Range(0.85f, 1.25f);
            go.AddComponent<MeshFilter>().sharedMesh = SpikeMesh();
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = crystal;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            StartCoroutine(Rise(go.transform, size));
            return go.transform;
        }

        static IEnumerator Rise(Transform spike, float size)
        {
            for (float t = 0f; t < 0.12f && spike; t += CombatTiming.DeltaTime)
            {
                spike.localScale = new Vector3(size, size * Mathf.SmoothStep(0.1f, 1f, t / 0.12f), size);
                yield return null;
            }

            if (spike)
                spike.localScale = Vector3.one * size;
        }

        // Três agulhas de base hexagonal (a do meio maior), inclinadas para fora (também usada pelo CrystalWall)
        internal static Mesh SpikeMesh()
        {
            if (s_Mesh)
                return s_Mesh;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            void Needle(Vector3 basePos, Vector3 axis, float r, float h)
            {
                axis.Normalize();
                Vector3 side = Vector3.Cross(axis, Vector3.forward).sqrMagnitude > 0.01f
                    ? Vector3.Cross(axis, Vector3.forward).normalized
                    : Vector3.right;
                Vector3 other = Vector3.Cross(axis, side);
                Vector3 tip = basePos + axis * h;
                for (int k = 0; k < 6; k++)
                {
                    float a0 = k * Mathf.PI / 3f, a1 = (k + 1) * Mathf.PI / 3f;
                    Vector3 p0 = basePos + (side * Mathf.Cos(a0) + other * Mathf.Sin(a0)) * r;
                    Vector3 p1 = basePos + (side * Mathf.Cos(a1) + other * Mathf.Sin(a1)) * r;
                    // face plana por lado (normais duras, cara de cristal)
                    int i = vertices.Count;
                    vertices.Add(p0);
                    vertices.Add(tip);
                    vertices.Add(p1);
                    // sentido horário visto de fora (face da frente na Unity)
                    triangles.Add(i);
                    triangles.Add(i + 2);
                    triangles.Add(i + 1);
                }
            }

            Needle(new Vector3(0f, -0.4f, 0f), new Vector3(0f, 1f, 0f), 0.32f, 2.6f);
            Needle(new Vector3(0.35f, -0.4f, 0.1f), new Vector3(0.45f, 1f, 0.1f), 0.22f, 1.7f);
            Needle(new Vector3(-0.3f, -0.4f, -0.15f), new Vector3(-0.4f, 1f, -0.3f), 0.2f, 1.5f);
            s_Mesh = new Mesh { name = "Agulhas_Cristal" };
            s_Mesh.SetVertices(vertices);
            s_Mesh.SetTriangles(triangles, 0);
            s_Mesh.RecalculateNormals();
            s_Mesh.RecalculateBounds();
            return s_Mesh;
        }

        static Vector3 Ground(Vector3 p)
        {
            if (Physics.Raycast(p + Vector3.up * 4f, Vector3.down, out RaycastHit hit, 10f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && !hit.collider.GetComponentInParent<Health>())
                return hit.point;
            return p;
        }
    }
}
