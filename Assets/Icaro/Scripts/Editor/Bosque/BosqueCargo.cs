using System.Collections.Generic;
using UnityEngine;
using MeshData = Icaro.EditorTools.GridSceneKit.MeshData;
using Paint = Icaro.EditorTools.GridTextureKit.Paint;

namespace Icaro.EditorTools
{
    // Planta v3, etapa 3 (pedido do usuário em 2026-11-21): na trilha de baixo, entre o pé do elevador e a Clareira de
    // Anéis, a carga de cristal caída. Uma caçamba de minério da linha de cabo antiga despencou do alto do paredão há
    // muito tempo: está tombada e meio enterrada ao lado da trilha, com o carrinho dela esmagado, duas vagonetas
    // reviradas, caixotes partidos e o cabo arrebentado serpenteando pelo chão. Da boca dela o cristal lilás das minas
    // se espalhou em leque até atravessar a trilha, aceso, com touceiras cravadas na terra. Sorteio próprio, uma peça
    // solta (ajustes manuais).
    public static partial class BosqueBuilder
    {
        static Material s_Crystal;

        static void CrystalCargo()
        {
            PathSpec path = FindPath("Sala7_8");
            if (path == null)
                return;
            int i = SampleAtFraction(path, 0.34f);
            Vector3 p = SampleAt(path, i), along = SampleDir(path, i);
            Vector3 side = Vector3.Cross(Vector3.up, along);   // à direita de quem desce
            Vector3 wreck = p + side * 9f + along * 2f;
            wreck.y = SurfaceAt(wreck.x, wreck.z);
            s_Crystal = CrystalMaterial();
            Material iron = MineIron(), wood = MineWood();

            Piece("Cargas_Cristal", wreck, () =>
            {
                var ironMesh = new MeshData();
                var woodMesh = new MeshData();
                var bigCrystals = new MeshData();
                var shards = new MeshData();
                Vector3 toPath = -side;
                Quaternion face = Quaternion.LookRotation(toPath);

                // Caçamba: caixa de chapas em trapézio, tombada de lado para a trilha e enterrada 0,5 m, com as cintas
                // de ferro, a alça e o carrinho do cabo amassado em cima
                Quaternion bucket = face * Quaternion.Euler(-28f, 0f, 62f);
                Vector3 b = wreck + Vector3.up * 0.75f;
                Vector3 L(float x, float y, float z) => b + bucket * new Vector3(x, y, z);
                BlockMesh.ChamferBox(ironMesh, L(0f, -0.85f, 0f), new Vector3(2.2f, 0.12f, 1.8f), bucket, 0.02f);
                foreach (float s in new[] { -1f, 1f })
                {
                    Quaternion slant = bucket * Quaternion.Euler(0f, 0f, s * 8f);
                    BlockMesh.ChamferBox(ironMesh, L(s * 1.2f, 0f, 0f), new Vector3(0.12f, 1.8f, 1.8f), slant, 0.02f);
                    BlockMesh.ChamferBox(ironMesh, L(0f, 0f, s * 0.95f), new Vector3(2.4f, 1.8f, 0.12f), bucket, 0.02f);
                    for (int k = -1; k <= 1; k++)
                        BlockMesh.ChamferBox(ironMesh, L(k * 0.8f, 0f, s * 1.02f), new Vector3(0.16f, 1.84f, 0.06f), bucket, 0.01f);
                }
                BlockMesh.ChamferBox(ironMesh, L(0f, 0.9f, 0f), new Vector3(2.6f, 0.14f, 0.14f), bucket, 0.02f);
                BlockMesh.RingArc(ironMesh, L(0f, 0.9f, 0f), bucket * Vector3.forward, bucket * Vector3.right, 1.3f,
                    0.12f, 0.12f, 0f, 160f, 10);
                BlockMesh.ChamferBox(ironMesh, L(0.3f, 2.3f, 0.2f), new Vector3(0.9f, 0.5f, 0.6f),
                    bucket * Quaternion.Euler(14f, 0f, 22f), 0.05f);
                foreach (float s in new[] { -1f, 1f })
                    BlockMesh.Prism(ironMesh, L(0.3f + s * 0.3f, 2.6f, -0.4f), bucket * Vector3.forward, 1.2f, 0.22f, 10);

                // Duas vagonetas reviradas: uma de lado, a outra de boca para baixo com uma roda solta
                Wagon(ironMesh, woodMesh, wreck + Rot(face, -4.2f, 0f, -1.5f), face * Quaternion.Euler(0f, 35f, 88f));
                Wagon(ironMesh, woodMesh, wreck + Rot(face, 4.5f, 0f, 1.2f), face * Quaternion.Euler(0f, -20f, 178f));
                Vector3 loose = Ground(wreck + Rot(face, 6.4f, 0f, -1.8f));
                BlockMesh.Prism(ironMesh, loose + Vector3.up * 0.06f, Quaternion.Euler(0f, 40f, 0f) * Vector3.right, 0.12f, 0.32f, 12);

                // Caixotes partidos e tábuas soltas
                for (int k = 0; k < 6; k++)
                {
                    Vector3 c = Ground(wreck + Rot(face, R(-6f, 6f), 0f, R(-4f, 1.5f)));
                    Quaternion yaw = Quaternion.Euler(R(-12f, 12f), R(0f, 360f), R(-12f, 12f));
                    if (k < 3)
                    {
                        float size = R(0.7f, 1f);
                        for (int f = 0; f < 4; f++)
                        {
                            Vector3 n = Quaternion.Euler(0f, f * 90f, 0f) * Vector3.forward;
                            if (f == k % 4)
                                continue;   // um lado arrebentado
                            BlockMesh.ChamferBox(woodMesh, c + yaw * (n * size * 0.48f + Vector3.up * size * 0.45f),
                                new Vector3(size, size * 0.9f, 0.07f), yaw * Quaternion.LookRotation(n), 0.01f);
                        }
                        BlockMesh.ChamferBox(woodMesh, c + Vector3.up * 0.04f, new Vector3(size, 0.07f, size), yaw, 0.01f);
                    }
                    else
                        for (int t = 0; t < 3; t++)
                            BlockMesh.ChamferBox(woodMesh, c + Vector3.up * (0.05f + t * 0.08f),
                                new Vector3(R(1.2f, 2f), 0.06f, 0.22f), yaw * Quaternion.Euler(0f, R(-40f, 40f), 0f), 0.01f);
                }

                // O cabo arrebentado: sai da caçamba e serpenteia pelo chão na direção do paredão
                Vector3 last = L(0.3f, 2.6f, 0.2f);
                Vector3 heading = Vector3.Lerp(-along, side, 0.35f).normalized;
                for (int k = 0; k < 14; k++)
                {
                    heading = Quaternion.Euler(0f, R(-24f, 24f), 0f) * heading;
                    Vector3 next = Ground(last + heading * 1.4f) + Vector3.up * 0.06f;
                    Beam(ironMesh, last, next, 0.07f);
                    last = next;
                }

                // Leque de cristal: da boca da caçamba até o outro lado da trilha. Touceiras grandes cravadas (com
                // colisão, fora da trilha) e cacos deitados (sem colisão, também na trilha)
                Vector3 mouth = Ground(wreck + toPath * 1.6f);
                for (int k = 0; k < 7; k++)
                {
                    float dist = R(0.5f, 6f);
                    Vector3 c = Ground(mouth + Quaternion.Euler(0f, R(-50f, 50f), 0f) * toPath * dist);
                    if (FlatDistance(c, p) < 4.5f)
                        continue;
                    int count = s_Random.Next(3, 7);
                    float scale = Mathf.Lerp(1.6f, 0.8f, dist / 6f);
                    for (int s = 0; s < count; s++)
                    {
                        Vector3 dir = Quaternion.Euler(R(-38f, 38f), R(0f, 360f), 0f) * Vector3.up;
                        float length = R(0.6f, 1.5f) * scale * (s == 0 ? 1.4f : 1f);
                        Shard(bigCrystals, c + new Vector3(R(-0.3f, 0.3f), -0.25f, R(-0.3f, 0.3f)), s == 0 ? Vector3.up : dir,
                            length, length * R(0.16f, 0.24f));
                    }
                }

                for (int k = 0; k < 70; k++)
                {
                    float dist = Mathf.Pow(R(0f, 1f), 0.7f) * 16f;
                    Vector3 c = Ground(mouth + Quaternion.Euler(0f, R(-42f, 42f), 0f) * toPath * dist);
                    Vector3 dir = Quaternion.Euler(R(70f, 95f), R(0f, 360f), 0f) * Vector3.up;
                    float length = R(0.15f, 0.55f) * Mathf.Lerp(1.3f, 0.6f, dist / 16f);
                    Shard(shards, c + Vector3.up * 0.04f, dir, length, length * R(0.2f, 0.3f));
                }

                // Dentro da caçamba ainda há cristal
                for (int s = 0; s < 6; s++)
                    Shard(bigCrystals, L(R(-0.8f, 0.8f), R(-0.7f, -0.3f), R(-0.6f, 0.6f)),
                        bucket * Quaternion.Euler(R(-30f, 30f), 0f, R(-30f, 30f)) * Vector3.up, R(0.6f, 1.1f), R(0.12f, 0.2f));

                GridSceneKit.CreateObject(s_Prefix + "_Cargas_Ferro", "Cargas_Ferro", ironMesh, iron, s_World, true);
                GridSceneKit.CreateObject(s_Prefix + "_Cargas_Madeira", "Cargas_Madeira", woodMesh, wood, s_World, true);
                GridSceneKit.CreateObject(s_Prefix + "_Cargas_Cristal", "Cargas_Cristal", bigCrystals, s_Crystal, s_World, true);
                GridSceneKit.CreateObject(s_Prefix + "_Cargas_Cacos", "Cargas_Cacos", shards, s_Crystal, s_World, false,
                    false, false);

                // Luz lilás do cristal: uma no leque e uma dentro da caçamba
                CrystalLight(mouth + toPath * 2.5f + Vector3.up * 1.2f, 9f, 1.6f);
                CrystalLight(L(0f, 0f, 0f) + Vector3.up * 0.8f, 5f, 1.1f);
            });

            BlockTrees(wreck, 10f);
            BlockTrees(wreck + side * 4f, 6f);
        }

        static Vector3 Rot(Quaternion q, float x, float y, float z) => q * new Vector3(x, y, z);

        static Vector3 Ground(Vector3 p) => new Vector3(p.x, SurfaceAt(p.x, p.z), p.z);

        static float FlatDistance(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        // Vagoneta de mina: caixa de tábuas com cantoneiras de ferro, chassi e quatro rodas
        static void Wagon(MeshData iron, MeshData wood, Vector3 position, Quaternion rotation)
        {
            position = Ground(position) + Vector3.up * 0.55f;
            Vector3 W(float x, float y, float z) => position + rotation * new Vector3(x, y, z);
            const float hx = 0.8f, hz = 0.55f, h = 0.8f;
            BlockMesh.ChamferBox(wood, W(0f, -0.1f, 0f), new Vector3(2f * hx, 0.08f, 2f * hz), rotation, 0.01f);
            foreach (float s in new[] { -1f, 1f })
            {
                BlockMesh.ChamferBox(wood, W(s * hx, h * 0.5f - 0.1f, 0f), new Vector3(0.07f, h, 2f * hz), rotation, 0.01f);
                BlockMesh.ChamferBox(wood, W(0f, h * 0.5f - 0.1f, s * hz), new Vector3(2f * hx, h, 0.07f), rotation, 0.01f);
                BlockMesh.ChamferBox(iron, W(0f, h - 0.1f, s * hz), new Vector3(2f * hx + 0.06f, 0.08f, 0.1f), rotation, 0.01f);
                BlockMesh.ChamferBox(iron, W(s * hx, h - 0.1f, 0f), new Vector3(0.1f, 0.08f, 2f * hz + 0.06f), rotation, 0.01f);
                BlockMesh.ChamferBox(iron, W(s * hx * 0.6f, -0.25f, 0f), new Vector3(0.12f, 0.16f, 2f * hz + 0.3f), rotation, 0.01f);
                foreach (float t in new[] { -1f, 1f })
                    BlockMesh.Prism(iron, W(s * hx * 0.6f, -0.32f, t * (hz + 0.12f)), rotation * Vector3.forward * t,
                        0.1f, 0.24f, 10);
            }
        }

        // Prisma de cristal de seis faces com a ponta em pirâmide (base em 'basePoint', crescendo em 'dir')
        static void Shard(MeshData mesh, Vector3 basePoint, Vector3 dir, float length, float radius)
        {
            dir = dir.normalized;
            Vector3 a = Vector3.Cross(dir, Mathf.Abs(dir.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Vector3 c = Vector3.Cross(dir, a);
            float twist = R(0f, 60f) * Mathf.Deg2Rad;
            float body = length * R(0.62f, 0.78f);
            Vector3 tip = basePoint + dir * length;
            var ring = new Vector3[6];
            for (int k = 0; k < 6; k++)
            {
                float ang = twist + k * Mathf.PI / 3f;
                ring[k] = (a * Mathf.Cos(ang) + c * Mathf.Sin(ang)) * radius * (k % 2 == 0 ? 1f : R(0.8f, 1f));
            }

            for (int k = 0; k < 6; k++)
            {
                Vector3 r0 = ring[k], r1 = ring[(k + 1) % 6];
                Vector3 b0 = basePoint + r0, b1 = basePoint + r1, t0 = basePoint + dir * body + r0, t1 = basePoint + dir * body + r1;
                Quad(mesh, b0, b1, t1, t0, new Vector2(k * 0.25f, 0f), new Vector2((k + 1) * 0.25f, body));
                Tri(mesh, t0, t1, tip);
            }
        }

        static void Quad(MeshData mesh, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 uv0, Vector2 uv1)
        {
            Vector3 n = Vector3.Cross(b - a, d - a).normalized;
            int i = mesh.Count;
            mesh.Vertices.Add(a); mesh.Vertices.Add(b); mesh.Vertices.Add(c); mesh.Vertices.Add(d);
            for (int k = 0; k < 4; k++)
                mesh.Normals.Add(-n);
            mesh.Uvs.Add(uv0); mesh.Uvs.Add(new Vector2(uv1.x, uv0.y)); mesh.Uvs.Add(uv1); mesh.Uvs.Add(new Vector2(uv0.x, uv1.y));
            mesh.Triangles.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
        }

        static void Tri(MeshData mesh, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            int i = mesh.Count;
            mesh.Vertices.Add(a); mesh.Vertices.Add(b); mesh.Vertices.Add(c);
            for (int k = 0; k < 3; k++)
                mesh.Normals.Add(-n);
            mesh.Uvs.Add(new Vector2(0f, 0f)); mesh.Uvs.Add(new Vector2(0.25f, 0f)); mesh.Uvs.Add(new Vector2(0.12f, 0.4f));
            mesh.Triangles.AddRange(new[] { i, i + 2, i + 1 });
        }

        static void CrystalLight(Vector3 position, float range, float intensity)
        {
            var go = new GameObject("Luz_Cristal");
            go.transform.SetParent(s_World, false);
            go.transform.position = position;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(0.78f, 0.55f, 1f);
            light.range = range;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
        }

        // Cristal lilás das minas em pixel art: faces em faixas de tom com veios claros, todo aceso
        static Material CrystalMaterial()
        {
            var deep = new Color(0.36f, 0.2f, 0.58f);
            Paint p = GridTextureKit.Tile(16, 16, 951, deep);
            for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                float band = Mathf.Floor(BosqueGroundArt.Fbm(x * 2, y, 5, 952) * 4f) / 3f;
                Color c = Color.Lerp(deep, new Color(0.78f, 0.6f, 1f), band * 0.7f);
                if (x % 4 == 0)
                    c = Color.Lerp(c, new Color(0.95f, 0.88f, 1f), 0.55f);
                if (BosqueGroundArt.Hash(x, y, 953) < 0.06f)
                    c = new Color(1f, 0.95f, 1f);
                c.a = 1f;
                p.Set(x, y, c, true);
            }

            return GridTextureKit.Surface("Bosque_Cristal_Lilas", p, new Color(0.62f, 0.4f, 1f) * 1.4f);
        }
    }
}
