using System.Collections.Generic;
using UnityEngine;
using MeshData = Icaro.EditorTools.GridSceneKit.MeshData;

namespace Icaro.EditorTools
{
    // Peças comuns das construções de células (pedido do usuário em 2026-11-16): as lajes e os pódios feitos de células
    // (quadradinhos) viram construções de verdade. As células continuam as mesmas (Kind.Stone, alturas, spawns), só
    // deixam de ser desenhadas (s_Covered): a construção ganha a malha (com colisão) e as lajes do chão viram capim por
    // baixo de lajes reais (Pave). Usadas pelo Templo dos Mineiros (sala 6, BosqueMinersTemple), pela avenida do
    // Portal (sala 7) e pela Clareira de Anéis (sala 8, BosqueRings).
    public static partial class BosqueBuilder
    {
        // Células cobertas por uma construção: 1 = o chão continua (capim por baixo das lajes); 2 = nada (o topo é da
        // construção, como o pódio)
        static byte[,] s_Covered;

        static int CoveredAt(int x, int z) => s_Covered != null && InMap(x, z) ? s_Covered[x, z] : 0;

        static void Cover(int x, int z, byte how)
        {
            if (s_Covered == null || s_Covered.GetLength(0) != k_Width || s_Covered.GetLength(1) != s_Depth)
                s_Covered = new byte[k_Width, s_Depth];
            if (InMap(x, z))
                s_Covered[x, z] = how;
        }

        // Lajes reais num retângulo (fiadas desencontradas de largura e comprimento variados), topo em 'top'; 'keep'
        // decide se a laje fica (null = todas); falta uma aqui e ali e as juntas mostram o que está embaixo
        static void Pave(float xa, float xb, float za, float zb, float top, float missing, System.Func<Vector3, bool> keep,
            bool onGround = false)
        {
            float z = za;
            while (z < zb - 0.3f)
            {
                float depth = Mathf.Min(R(1.3f, 2.1f), zb - z);
                float x = xa + (s_Random.NextDouble() < 0.5 ? -R(0f, 0.9f) : 0f);
                while (x < xb - 0.3f)
                {
                    float len = R(1.1f, 2.4f);
                    float x0 = Mathf.Max(x, xa), x1c = Mathf.Min(x + len, xb);
                    x += len;
                    if (x1c - x0 < 0.4f || s_Random.NextDouble() < missing)
                        continue;
                    var c = new Vector3((x0 + x1c) * 0.5f, 0f, z + depth * 0.5f);
                    if (keep != null && !keep(c))
                        continue;
                    float lift = s_Random.NextDouble() < 0.08 ? R(0.05f, 0.12f) : R(0f, 0.03f);
                    float y = (onGround ? SurfaceAt(c.x, c.z) + 0.05f : top) + lift;
                    float tilt = lift > 0.04f ? 6f : 1.2f;
                    // O tom é sorteado da cantaria (o sorteio não muda) e a laje vai para os ladrilhos da peça, sem
                    // colisão (pedido do usuário em 2026-12-08: as quinas das lajes prendiam o passo nas salas 6 e 7)
                    MeshData tone = s_Ruins.Pick();
                    if (s_Tiles != null)
                        tone = s_Tiles.Tones[System.Array.IndexOf(s_Ruins.Tones, tone)];
                    BlockMesh.ChamferBox(tone, new Vector3(c.x, y - 0.2f, c.z),
                        new Vector3(x1c - x0 - 0.07f, 0.4f, depth - 0.07f),
                        Quaternion.Euler(R(-tilt, tilt), R(-1.5f, 1.5f), R(-tilt, tilt)), 0.05f);
                }

                z += depth;
            }
        }

        // O pátio: lajes reais sobre o capim, só nas células que eram lajes (os buracos de capim continuam)
        static void CourtPaving(Arena a)
        {
            RectInt b = a.Bounds;
            Pave(b.xMin * k_Cell, b.xMax * k_Cell, b.yMin * k_Cell, b.yMax * k_Cell, 0f, 0.1f, c =>
            {
                int x = Mathf.FloorToInt(c.x / k_Cell), z = Mathf.FloorToInt(c.z / k_Cell);
                return CoveredAt(x, z) == 1 && s_Owner[x, z] == a.Index + 1;
            }, true);
        }
    }
}
