using System.Collections.Generic;
using UnityEngine;
using MeshData = Icaro.EditorTools.GridSceneKit.MeshData;

namespace Icaro.EditorTools
{
    // Chão orgânico das salas (pedido do usuário em 2026-11-16: os terraços em degraus de quadradinhos, com paredes
    // retas, pareciam Minecraft no meio do resto orgânico). As alturas das células continuam as mesmas (spawns,
    // rampas, NavMesh e a jogabilidade não mudam); o que muda é a malha: cada célula da sala vira 5 x 5 quadrados de
    // 0,4 m, e a altura de cada ponto sai das células em volta borradas (com um tremido no mundo, para a beira não
    // seguir a grade) e apertadas de volta nos níveis: topos planos e, entre dois níveis, um barranco íngreme de beira
    // curva. Desníveis altos viram rocha (como o penhasco), os baixos terra em camadas, pelo shader do chão.
    // Perto do que não é chão de sala (rampas, lajes, água, a borda da sala) o ponto volta à altura de antes, e onde
    // isso abre fresta entre duas células entra uma saia de rocha.
    public static partial class BosqueBuilder
    {
        const int k_OrganicSub = 5;
        const float k_OrganicFade = 1.2f;    // metros até um vizinho que não é chão de sala, onde volta à altura de antes
        const float k_OrganicWarp = 0.8f;    // tremido da beira (metros)
        const float k_OrganicSigma = 1.0f;   // raio do borrão (metros)

        // Células de chão de sala que viram chão orgânico
        static bool Organic(int x, int z) =>
            InMap(x, z) && s_Owner[x, z] != 0 && !s_Fixed[x, z] && (s_Kind[x, z] == Kind.Floor || s_Kind[x, z] == Kind.Path) &&
            s_Ramp[x, z] == 0 && !TouchesShore(x, z);

        // Célula orgânica no meio de chão plano (tudo orgânico e no mesmo nível a 3 células): fica um quadrado só
        static bool OrganicFlat(int x, int z)
        {
            float h = GroundAt(x, z);
            for (int dx = -3; dx <= 3; dx++)
            for (int dz = -3; dz <= 3; dz++)
            {
                int nx = x + dx, nz = z + dz;
                bool close = Mathf.Abs(dx) <= 1 && Mathf.Abs(dz) <= 1;
                if (Organic(nx, nz) ? Mathf.Abs(GroundAt(nx, nz) - h) > 0.01f : close)
                    return false;
            }

            return true;
        }

        // Altura do ponto (wx, wz) dentro da célula orgânica (x, z)
        static float OrganicHeight(int x, int z, float wx, float wz) => OrganicSample(x, z, wx, wz, out _, out _);

        // Também devolve o nível de cima do barranco onde o ponto está (NaN fora de barranco) e o desnível
        static float OrganicSample(int x, int z, float wx, float wz, out float upper, out float drop)
        {
            upper = float.NaN;
            drop = 0f;
            (float sw, float se, float ne, float nw) = Corners(x, z);
            float tx = Mathf.Clamp01(wx / k_Cell - x), tz = Mathf.Clamp01(wz / k_Cell - z);
            float baseHeight = Mathf.Lerp(Mathf.Lerp(sw, se, tx), Mathf.Lerp(nw, ne, tx), tz);

            // Distância até o vizinho mais perto que não é chão orgânico
            float near = float.MaxValue;
            for (int dx = -1; dx <= 1; dx++)
            for (int dz = -1; dz <= 1; dz++)
            {
                int nx = Mathf.FloorToInt(wx / k_Cell) + dx, nz = Mathf.FloorToInt(wz / k_Cell) + dz;
                if (Organic(nx, nz))
                    continue;
                float ex = Mathf.Max(0f, Mathf.Max(nx * k_Cell - wx, wx - (nx + 1) * k_Cell));
                float ez = Mathf.Max(0f, Mathf.Max(nz * k_Cell - wz, wz - (nz + 1) * k_Cell));
                near = Mathf.Min(near, Mathf.Sqrt(ex * ex + ez * ez));
            }

            float keep = 1f - Mathf.SmoothStep(0f, 1f, near / k_OrganicFade);
            if (keep >= 0.999f)
                return baseHeight;

            // Borrão das células em volta do ponto tremido, só as orgânicas
            float qx = wx + (Mathf.PerlinNoise(wx * 0.17f + 31.7f, wz * 0.17f + 5.3f) - 0.5f) * 2f * k_OrganicWarp;
            float qz = wz + (Mathf.PerlinNoise(wx * 0.17f + 77.1f, wz * 0.17f + 41.9f) - 0.5f) * 2f * k_OrganicWarp;
            int cx = Mathf.FloorToInt(qx / k_Cell), cz = Mathf.FloorToInt(qz / k_Cell);
            float sum = 0f, weights = 0f;
            var levels = s_OrganicLevels;
            levels.Clear();
            for (int dx = -2; dx <= 2; dx++)
            for (int dz = -2; dz <= 2; dz++)
            {
                int nx = cx + dx, nz = cz + dz;
                if (!Organic(nx, nz))
                    continue;
                float h = GroundAt(nx, nz);
                float ox = (nx + 0.5f) * k_Cell - qx, oz = (nz + 0.5f) * k_Cell - qz;
                float w = Mathf.Exp(-(ox * ox + oz * oz) / (2f * k_OrganicSigma * k_OrganicSigma));
                sum += w * h;
                weights += w;
                bool known = false;
                foreach (float l in levels)
                    known |= Mathf.Abs(l - h) < 0.05f;
                if (!known)
                    levels.Add(h);
            }

            if (weights < 1e-4f)
                return baseHeight;
            float blur = sum / weights;
            levels.Sort();

            // Aperta de volta nos níveis: entre dois níveis vizinhos, a passagem fica num barranco estreito
            float organic = blur;
            for (int i = 0; i + 1 < levels.Count; i++)
            {
                float low = levels[i], high = levels[i + 1];
                if (blur < low - 0.001f || blur > high + 0.001f)
                    continue;
                float step = high - low;
                float t = Mathf.Clamp01((blur - low) / Mathf.Max(1e-4f, step));
                // Degrau baixo (até 0,6 m) fica uma encosta lisa; os maiores, barranco
                float sharp = Mathf.InverseLerp(0.6f, 1.6f, step) * 0.27f;
                float shaped = sharp > 0f ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(sharp, 1f - sharp, t)) : t;
                shaped = Mathf.Lerp(t, shaped, Mathf.InverseLerp(0.6f, 1.2f, step));
                // Rocha irregular no meio da face
                float face = 4f * shaped * (1f - shaped);
                float rough = (Mathf.PerlinNoise(wx * 0.9f + 13f, wz * 0.9f + 3f) - 0.5f) * Mathf.Min(step, 3f) * 0.12f;
                organic = low + step * shaped + rough * face;
                if (shaped > 0.02f && shaped < 0.98f)
                {
                    upper = high;
                    drop = step;
                }
                break;
            }

            return Mathf.Lerp(organic, baseHeight, keep);
        }

        static readonly List<float> s_OrganicLevels = new List<float>();

        // A célula orgânica em 5 x 5 quadrados no chão orgânico; a cor e a UV como no AddGround (a UV0.x leva a
        // profundidade abaixo do nível de cima, para a terra em camadas, e a UV0.y = 1 a rocha nos desníveis altos)
        static void AddOrganicCell(MeshData mesh, int x, int z)
        {
            const int n = k_OrganicSub;
            float step = k_Cell / n;
            int start = mesh.Vertices.Count;
            float t00 = TrailAt(x, z), t10 = TrailAt(x + 1, z), t11 = TrailAt(x + 1, z + 1), t01 = TrailAt(x, z + 1);
            float g00 = TurnedAt(x, z), g10 = TurnedAt(x + 1, z), g11 = TurnedAt(x + 1, z + 1), g01 = TurnedAt(x, z + 1);
            for (int j = 0; j <= n; j++)
            for (int i = 0; i <= n; i++)
            {
                float wx = x * k_Cell + i * step, wz = z * k_Cell + j * step;
                float h = OrganicSample(x, z, wx, wz, out float upper, out float drop);
                mesh.Vertices.Add(new Vector3(wx, h, wz));
                const float e = 0.2f;
                float hl = OrganicHeight(x, z, wx - e, wz), hr = OrganicHeight(x, z, wx + e, wz);
                float hb = OrganicHeight(x, z, wx, wz - e), ht = OrganicHeight(x, z, wx, wz + e);
                mesh.Normals.Add(new Vector3(hl - hr, 2f * e, hb - ht).normalized);
                float depth = float.IsNaN(upper) ? 0f : Mathf.Max(0f, upper - h);
                mesh.Uvs.Add(new Vector2(depth, !float.IsNaN(upper) && drop >= 2.2f ? 1f : 0f));
                float u = (float)i / n, v = (float)j / n;
                float trail = Mathf.Lerp(Mathf.Lerp(t00, t10, u), Mathf.Lerp(t01, t11, u), v);
                float turned = Mathf.Lerp(Mathf.Lerp(g00, g10, u), Mathf.Lerp(g01, g11, u), v);
                mesh.Colors.Add(new Color(1f - trail, 1f - turned, 1f, 1f));
            }

            for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                int a = start + j * (n + 1) + i, b = a + 1, c = a + n + 1, d = c + 1;
                float sa = mesh.Vertices[a].y, sb = mesh.Vertices[b].y, sc = mesh.Vertices[c].y, sd = mesh.Vertices[d].y;
                if (Mathf.Abs(sa - sd) <= Mathf.Abs(sb - sc))
                    mesh.Triangles.AddRange(new[] { a, c, d, a, d, b });
                else
                    mesh.Triangles.AddRange(new[] { a, c, b, b, c, d });
            }
        }

        // Saia entre duas células orgânicas vizinhas onde as bordas não batem (só perto do que não é chão de sala):
        // da borda mais baixa até a mais alta, do lado da célula mais alta
        static void AddOrganicSkirt(MeshData mesh, int x, int z, Vector2Int d)
        {
            int nx = x + d.x, nz = z + d.y;
            (Vector2Int ca, Vector2Int cb) = EdgeCorners(x, z, d);
            const int n = k_OrganicSub;
            var normal = new Vector3(d.x, 0f, d.y);
            for (int k = 0; k < n; k++)
            {
                Vector2 a = Vector2.Lerp(ca, cb, (float)k / n) * k_Cell, b = Vector2.Lerp(ca, cb, (float)(k + 1) / n) * k_Cell;
                float myA = OrganicHeight(x, z, a.x, a.y), myB = OrganicHeight(x, z, b.x, b.y);
                float nA = OrganicHeight(nx, nz, a.x, a.y), nB = OrganicHeight(nx, nz, b.x, b.y);
                if (myA + myB <= nA + nB + 0.01f || myA - nA < 0.005f && myB - nB < 0.005f)
                    continue;
                var p0 = new Vector3(a.x, Mathf.Min(nA, myA), a.y);
                var p1 = new Vector3(a.x, Mathf.Max(nA, myA), a.y);
                var p2 = new Vector3(b.x, Mathf.Max(nB, myB), b.y);
                var p3 = new Vector3(b.x, Mathf.Min(nB, myB), b.y);
                mesh.AddTriangleAuto(p0, p1, p2, normal);
                mesh.AddTriangleAuto(p0, p2, p3, normal);
            }
        }
    }
}
