using System.Collections.Generic;
using Unity.FPS.Game;
using UnityEngine;

namespace Icaro.EditorTools
{
    // Ponte de pedra antiga sobre o precipício do Rio Leste (etapa 4 da planta nova, 2026-11-16): onde um caminho passa
    // por cima do precipício (PathSpec.Gaps), um arco de aduelas de beira a beira com os tímpanos de cantaria, o tabuleiro
    // de lajes na altura do caminho, encontros maciços descendo pelas paredes até o fundo, o guarda-corpo de balaústres
    // (o da escadaria do penhasco, com colisão) e, nas quatro pontas, pedestais com estátuas partidas de Kairós. Cada
    // ponte é uma peça solta (ajustes manuais). Sorteio próprio: o resto do mapa nasce igual.
    public static partial class BosqueBuilder
    {
        const float k_BridgeHalf = 3.5f;   // meia largura do tabuleiro (o caminho tem 6,2 m)

        static void BuildBridges()
        {
            System.Random saved = s_Random;
            s_Random = new System.Random(5153);
            try
            {
                foreach (PathSpec path in s_Paths)
                {
                    if (path.Samples == null)
                        continue;
                    foreach (Vector2Int gap in path.Gaps)
                        BuildBridge(path, gap);
                }
            }
            finally
            {
                s_Random = saved;
            }
        }

        static void BuildBridge(PathSpec path, Vector2Int gap)
        {
            List<Vector2> s = path.Samples;
            int n = s.Count;
            int i0 = Mathf.Max(0, gap.x - 6), i1 = Mathf.Min(n - 1, gap.y + 6);
            Vector3 e0 = CellToWorld(s[i0], path.Heights[i0]), e1 = CellToWorld(s[i1], path.Heights[i1]);
            Vector3 g0 = CellToWorld(s[Mathf.Max(0, gap.x - 1)], path.Heights[Mathf.Max(0, gap.x - 1)]);
            Vector3 g1 = CellToWorld(s[Mathf.Min(n - 1, gap.y + 1)], path.Heights[Mathf.Min(n - 1, gap.y + 1)]);
            Vector3 flat = e1 - e0;
            flat.y = 0f;
            if (flat.sqrMagnitude < 1f)
                return;
            Vector3 dir = flat.normalized, side = Vector3.Cross(Vector3.up, dir);
            float length = flat.magnitude;
            float slope = (e1.y - e0.y) / length;
            float At(float t) => e0.y + slope * t;   // altura do piso
            float T(Vector3 p) => Vector3.Dot(p - e0, dir);
            Vector3 Axis(float t) => new Vector3(e0.x, 0f, e0.z) + dir * t;

            float gapStart = T(g0), gapEnd = T(g1);
            Vector3 mid = Axis((gapStart + gapEnd) * 0.5f);
            mid.y = At((gapStart + gapEnd) * 0.5f);
            Debug.Log($"[Ícaro] Bosque: ponte de pedra em {mid}, vão de {gapEnd - gapStart:0.0} m, tabuleiro de {length:0.0} m.");

            Piece("Ponte_Pedra", mid, () =>
            {
                var colliders = new GameObject("Ponte_Colisao");
                colliders.transform.SetParent(s_World, false);
                colliders.AddComponent<IgnoreHitDetection>();
                Quaternion yaw = Quaternion.LookRotation(dir);

                // Tabuleiro: lajes de ~2,4 m de ponta a ponta (o topo 4 cm acima do caminho, 0,9 m de espessura)
                int slabs = Mathf.Max(2, Mathf.RoundToInt(length / 2.4f));
                float step = length / slabs;
                for (int k = 0; k < slabs; k++)
                {
                    float t = (k + 0.5f) * step;
                    Vector3 c = Axis(t);
                    c.y = At(t) + 0.04f - 0.45f;
                    Quaternion tilt = Quaternion.LookRotation(dir + Vector3.up * slope);
                    BlockMesh.ChamferBox(s_Ruins.Pick(), c, new Vector3(2f * k_BridgeHalf, 0.9f, step + 0.01f), tilt, 0.05f);
                }

                // Cornija dos dois lados, logo abaixo do tabuleiro
                foreach (float sgn in new[] { -1f, 1f })
                {
                    Vector3 c = Axis(length * 0.5f) + side * (sgn * (k_BridgeHalf + 0.05f));
                    c.y = At(length * 0.5f) - 0.95f;
                    BlockMesh.ChamferBox(s_Ruins.Pick(), c, new Vector3(0.45f, 0.3f, length - 0.4f),
                        Quaternion.LookRotation(dir + Vector3.up * slope), 0.06f);
                }

                // Encontros: das pontas do tabuleiro até 1,5 m para dentro do vão, descendo até o chão (no vão, o fundo)
                void Abutment(float a, float b)
                {
                    float t0 = Mathf.Min(a, b), t1 = Mathf.Max(a, b);
                    float low = float.MaxValue;
                    for (int u = 0; u <= 3; u++)
                    for (int v = -1; v <= 1; v++)
                    {
                        Vector3 p = Axis(Mathf.Lerp(t0, t1, u / 3f)) + side * (v * k_BridgeHalf);
                        low = Mathf.Min(low, SurfaceAt(p.x, p.z));
                    }

                    float top = Mathf.Min(At(t0), At(t1)) - 0.9f;
                    low = Mathf.Max(low, top - 45f);   // a fenda não tem fundo à vista: o encontro some na névoa
                    if (top - low < 0.3f)
                        return;
                    Vector3 c = Axis((t0 + t1) * 0.5f);
                    c.y = (top + low - 1.5f) * 0.5f;
                    BlockMesh.ChamferBox(s_Ruins.Pick(), c, new Vector3(2f * k_BridgeHalf - 0.3f, top - low + 1.5f, t1 - t0),
                        yaw, 0.12f);
                    // Contrafortes nas quinas, para fora
                    foreach (float sgn in new[] { -1f, 1f })
                    {
                        Vector3 b2 = Axis((t0 + t1) * 0.5f) + side * (sgn * (k_BridgeHalf + 0.2f));
                        b2.y = c.y - 0.4f;
                        BlockMesh.ChamferBox(s_Ruins.Pick(), b2, new Vector3(1.2f, top - low + 0.7f, Mathf.Min(2.4f, t1 - t0)),
                            yaw, 0.12f);
                    }
                }

                float pierIn = 1.5f;
                Abutment(gapStart - 3f, gapStart + pierIn);
                Abutment(gapEnd - pierIn, gapEnd + 3f);

                // Arco de aduelas entre as faces dos encontros: abatido (flecha de 38% do vão), o fecho 0,7 m abaixo
                // do tabuleiro; tímpanos de cantaria nas duas faces até o tabuleiro
                float s1 = gapStart + pierIn, s2 = gapEnd - pierIn, span = s2 - s1;
                if (span > 3f)
                {
                    float crownT = (s1 + s2) * 0.5f;
                    float rise = span * 0.38f;
                    float crown = At(crownT) - 0.9f - 1.25f;          // intradorso no fecho
                    float spring = crown - rise;
                    float radius = (span * span * 0.25f + rise * rise) / (2f * rise);
                    float centerY = spring + rise - radius;
                    float half = Mathf.Asin(Mathf.Clamp(span * 0.5f / radius, -1f, 1f));
                    int stones = Mathf.Max(7, Mathf.RoundToInt(2f * half * radius / 1.05f) | 1);
                    for (int k = 0; k < stones; k++)
                    {
                        float ang = -half + (k + 0.5f) * (2f * half / stones);
                        var radial = new Vector3(0f, Mathf.Cos(ang), 0f) + dir * Mathf.Sin(ang);
                        Vector3 c = Axis(crownT) + radial * (radius + 0.6f);
                        c.y += centerY;
                        Vector3 tangent = dir * Mathf.Cos(ang) - Vector3.up * Mathf.Sin(ang);
                        BlockMesh.ChamferBox(s_Ruins.Pick(), c,
                            new Vector3(2f * k_BridgeHalf - 0.1f, 1.2f, 2f * half * radius / stones + 0.02f),
                            Quaternion.LookRotation(tangent, radial), 0.06f);
                    }

                    // Tímpanos: faixas de 1,2 m do extradorso até o tabuleiro, nas duas faces (0,8 m de espessura)
                    int bands = Mathf.Max(2, Mathf.CeilToInt(span / 1.2f));
                    for (int k = 0; k < bands; k++)
                    {
                        float t = s1 + (k + 0.5f) * (span / bands);
                        float x = t - crownT;
                        float intrados = centerY + Mathf.Sqrt(Mathf.Max(0f, radius * radius - x * x));
                        float bottom = intrados + 0.9f, top = At(t) - 0.9f;
                        if (top - bottom < 0.2f)
                            continue;
                        foreach (float sgn in new[] { -1f, 1f })
                        {
                            Vector3 c = Axis(t) + side * (sgn * (k_BridgeHalf - 0.45f));
                            c.y = (bottom + top) * 0.5f;
                            BlockMesh.ChamferBox(s_Ruins.Pick(), c, new Vector3(0.85f, top - bottom, span / bands + 0.01f),
                                yaw, 0.04f);
                        }
                    }

                    // Trepadeiras penduradas do tabuleiro e do arco
                    for (int k = 0; k < 7; k++)
                    {
                        float t = Mathf.Lerp(s1, s2, (float)s_Random.NextDouble());
                        float sgn = s_Random.NextDouble() < 0.5 ? -1f : 1f;
                        Vector3 top = Axis(t) + side * (sgn * (k_BridgeHalf + 0.3f));
                        top.y = At(t) - 1.1f;
                        ArquipelagoRuinKit.HangVine(top, side * sgn, s_Random, R(0.9f, 1.6f));
                    }
                }

                // Guarda-corpo de balaústres nos dois lados, de ponta a ponta
                foreach (float sgn in new[] { -1f, 1f })
                {
                    Vector3 a = Axis(0f) + side * (sgn * (k_BridgeHalf - 0.25f));
                    Vector3 b = Axis(length) + side * (sgn * (k_BridgeHalf - 0.25f));
                    a.y = At(0f) + 0.04f;
                    b.y = At(length) + 0.04f;
                    Railing(colliders.transform, a, Vector3.Lerp(a, b, 0.5f), b);
                }

                // Estátuas partidas nas quatro pontas, fora do guarda-corpo
                int statue = 0;
                foreach (float t in new[] { -0.8f, length + 0.8f })
                foreach (float sgn in new[] { -1f, 1f })
                    BrokenStatue(Axis(t) + side * (sgn * (k_BridgeHalf + 1.3f)), dir * (t < length * 0.5f ? -1f : 1f), statue++);
            });

            BlockTrees(mid, length * 0.5f + 8f);
        }

        // Estátua de Kairós num pedestal: figura de manto (corpo, ombros e cabeça em blocos), umas inteiras até o peito,
        // outras partidas na cintura com o pedaço de cima caído ao lado
        static void BrokenStatue(Vector3 foot, Vector3 facing, int index)
        {
            foot.y = SurfaceAt(foot.x, foot.z);
            Quaternion yaw = Quaternion.LookRotation(facing) * Quaternion.Euler(0f, R(-12f, 12f), 0f);
            Vector3 up = Vector3.up;
            BlockMesh.ChamferBox(s_Ruins.Pick(), foot + up * 0.2f, new Vector3(1.7f, 1.4f, 1.7f), yaw, 0.08f);   // soco
            BlockMesh.ChamferBox(s_Ruins.Pick(), foot + up * 1.15f, new Vector3(1.35f, 0.9f, 1.35f), yaw, 0.06f);
            BlockMesh.ChamferBox(s_Ruins.Pick(), foot + up * 1.7f, new Vector3(1.55f, 0.2f, 1.55f), yaw, 0.05f);  // cornija
            Vector3 base0 = foot + up * 1.8f;
            BlockMesh.ChamferBox(s_Ruins.Pick(), base0 + up * 0.75f, new Vector3(0.95f, 1.5f, 0.7f), yaw, 0.12f); // manto
            bool broken = index % 2 == 1;
            if (!broken)
            {
                BlockMesh.ChamferBox(s_Ruins.Pick(), base0 + up * 1.9f, new Vector3(1.05f, 0.8f, 0.62f), yaw, 0.15f);
                BlockMesh.ChamferBox(s_Ruins.Pick(), base0 + up * 2.45f, new Vector3(1.25f, 0.3f, 0.6f), yaw, 0.1f);
                // A cabeça partida: só o pescoço
                BlockMesh.ChamferBox(s_Ruins.Pick(), base0 + up * 2.7f, new Vector3(0.3f, 0.25f, 0.3f), yaw, 0.06f);
                return;
            }

            // O tronco caído ao lado do pedestal, deitado
            Vector3 right = yaw * Vector3.right * (index % 4 == 1 ? 1f : -1f);
            Vector3 lying = foot + right * 1.9f + yaw * Vector3.forward * R(-0.4f, 0.4f);
            lying.y = SurfaceAt(lying.x, lying.z) + 0.3f;
            Quaternion down = Quaternion.LookRotation(right, Vector3.up) * Quaternion.Euler(0f, 0f, R(70f, 95f));
            BlockMesh.ChamferBox(s_Ruins.Pick(), lying, new Vector3(1.05f, 0.62f, 0.8f), down, 0.15f);
            Vector3 head = lying + right * 0.9f;
            head.y = SurfaceAt(head.x, head.z) + 0.22f;
            BlockMesh.ChamferBox(s_Ruins.Pick(), head, new Vector3(0.45f, 0.45f, 0.5f),
                Quaternion.Euler(R(-20f, 20f), R(0f, 360f), R(60f, 110f)), 0.12f);
        }
    }
}
