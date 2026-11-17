using System.Collections.Generic;
using UnityEngine;
using MeshData = Icaro.EditorTools.GridSceneKit.MeshData;

namespace Icaro.EditorTools
{
    // Rochas angulosas de malha (pedido do usuário em 2026-11-17: as pilhas de caixas chanfradas pareciam blocos de
    // Minecraft). Um icosaedro dividido uma vez (42 pontos), deformado por lóbulos sorteados e cortado por planos
    // sorteados (cada corte vira uma face lisa grande, como pedra lascada), com a base achatada para assentar no chão;
    // faces facetadas (normal por triângulo) e a textura projetada no plano de cada face, em metros do mundo
    // (BlockMesh.Tile), então as camadas da rocha ficam na horizontal.
    public static class RockShapes
    {
        static Vector3[] s_Points;
        static int[] s_Triangles;

        static void EnsureSphere()
        {
            if (s_Points != null)
                return;
            float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
            var points = new List<Vector3>
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            };
            int[] faces =
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
            };
            for (int i = 0; i < points.Count; i++)
                points[i] = points[i].normalized;
            var middles = new Dictionary<long, int>();
            int Middle(int a, int b)
            {
                long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                if (middles.TryGetValue(key, out int index))
                    return index;
                points.Add(((points[a] + points[b]) * 0.5f).normalized);
                middles[key] = points.Count - 1;
                return points.Count - 1;
            }

            var triangles = new List<int>();
            for (int i = 0; i < faces.Length; i += 3)
            {
                int a = faces[i], b = faces[i + 1], c = faces[i + 2];
                int ab = Middle(a, b), bc = Middle(b, c), ca = Middle(c, a);
                triangles.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
            }

            s_Points = points.ToArray();
            s_Triangles = triangles.ToArray();
        }

        // Uma rocha: 'extent' é a meia medida em cada eixo local (antes do giro); 'flatTop' (altura no mundo) apara
        // tudo acima dela num topo plano (poleiros); 'sink' (0 a 1) é quanto da meia altura fica achatado embaixo
        public static void Boulder(MeshData mesh, Vector3 center, Vector3 extent, Quaternion rotation,
            System.Random random, float flatTop = float.NaN, float sink = 0.55f)
        {
            EnsureSphere();
            float R(float min, float max) => min + (float)random.NextDouble() * (max - min);
            Vector3 RandomDir() => new Vector3(R(-1f, 1f), R(-0.6f, 1f), R(-1f, 1f)).normalized;

            var lobes = new (Vector3 dir, float amount)[3];
            for (int i = 0; i < lobes.Length; i++)
                lobes[i] = (RandomDir(), R(0.12f, 0.3f));
            int cutCount = 4 + random.Next(4);
            var cuts = new (Vector3 normal, float offset)[cutCount];
            for (int i = 0; i < cutCount; i++)
                cuts[i] = (RandomDir(), R(0.62f, 0.86f));

            var world = new Vector3[s_Points.Length];
            for (int i = 0; i < s_Points.Length; i++)
            {
                Vector3 d = s_Points[i];
                float r = R(0.9f, 1.04f);
                foreach ((Vector3 dir, float amount) in lobes)
                    r += amount * Mathf.Max(0f, Vector3.Dot(d, dir)) - amount * 0.35f;
                Vector3 p = d * r;
                foreach ((Vector3 normal, float offset) in cuts)
                {
                    float over = Vector3.Dot(p, normal) - offset;
                    if (over > 0f)
                        p -= normal * over;
                }

                p.y = Mathf.Max(p.y, -1f + sink);
                p = rotation * Vector3.Scale(p, extent) + center;
                if (!float.IsNaN(flatTop))
                    p.y = Mathf.Min(p.y, flatTop);
                world[i] = p;
            }

            for (int i = 0; i < s_Triangles.Length; i += 3)
            {
                Vector3 a = world[s_Triangles[i]], b = world[s_Triangles[i + 1]], c = world[s_Triangles[i + 2]];
                Vector3 normal = Vector3.Cross(b - a, c - a);
                if (normal.sqrMagnitude < 1e-8f)
                    continue;
                if (Vector3.Dot(normal, (a + b + c) / 3f - center) < 0f)
                    normal = -normal;
                mesh.AddTriangleAuto(a, b, c, normal, BlockMesh.Tile);
            }
        }

        // Pedra solta no chão (no lugar da ArquipelagoRuinKit.IrregularRock nos biomas de rocha orgânica): uma rocha
        // grande e, às vezes, uma ou duas menores encostadas nela
        public static void Irregular(RuinMesh mesh, Vector3 center, float size, System.Random random)
        {
            float R(float min, float max) => min + (float)random.NextDouble() * (max - min);
            int parts = 1 + random.Next(3);
            for (int k = 0; k < parts; k++)
            {
                float scale = k == 0 ? 1f : R(0.4f, 0.65f);
                var extent = new Vector3(R(0.55f, 0.75f), R(0.4f, 0.6f), R(0.5f, 0.7f)) * (size * scale);
                Vector3 offset = k == 0 ? Vector3.zero
                    : new Vector3(R(-0.6f, 0.6f), R(-0.15f, 0.1f), R(-0.6f, 0.6f)) * size;
                Boulder(mesh.Pick(), center + offset, extent, Quaternion.Euler(R(-12f, 12f), R(0f, 360f), R(-12f, 12f)),
                    random);
            }
        }

        // Rochedo do chão até 'height' acima de 'foot': um corpo alto de rocha lascada, mais largo embaixo, com
        // rochas menores encostadas no pé; com 'flatTop', o alto é aparado num topo plano nessa altura
        public static void Crag(RuinMesh mesh, Vector3 foot, float width, float height, System.Random random,
            float flatTop = float.NaN)
        {
            float R(float min, float max) => min + (float)random.NextDouble() * (max - min);
            Quaternion yaw = Quaternion.Euler(R(-4f, 4f), R(0f, 360f), R(-4f, 4f));
            float body = height + 0.8f;
            Boulder(mesh.Pick(), foot + Vector3.up * (body * 0.5f - 0.8f),
                new Vector3(width * R(0.5f, 0.58f), body * 0.58f, width * R(0.42f, 0.52f)), yaw, random, flatTop, 0.25f);
            // Ombro mais largo embaixo
            Boulder(mesh.Pick(), foot + Vector3.up * (height * 0.18f - 0.3f) + yaw * new Vector3(R(-0.3f, 0.3f), 0f,
                    R(-0.3f, 0.3f)) * width,
                new Vector3(width * R(0.62f, 0.75f), height * 0.3f + 0.5f, width * R(0.55f, 0.68f)),
                yaw * Quaternion.Euler(0f, R(25f, 65f), 0f), random, flatTop, 0.3f);
            int extra = 1 + random.Next(3);
            for (int k = 0; k < extra; k++)
            {
                float angle = R(0f, Mathf.PI * 2f);
                var dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                float size = width * R(0.28f, 0.45f);
                Boulder(mesh.Pick(), foot + dir * (width * R(0.45f, 0.7f)) + Vector3.up * (size * 0.15f),
                    new Vector3(size, size * R(0.6f, 0.9f), size * R(0.75f, 1f)),
                    Quaternion.Euler(R(-15f, 15f), R(0f, 360f), R(-15f, 15f)), random);
            }
        }
    }
}
