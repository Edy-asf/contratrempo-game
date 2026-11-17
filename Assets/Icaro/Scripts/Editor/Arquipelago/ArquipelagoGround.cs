using System.Collections.Generic;
using UnityEngine;
using MeshData = Icaro.EditorTools.GridSceneKit.MeshData;

namespace Icaro.EditorTools
{
    // Chão orgânico das ilhas (pedido do usuário em 2026-11-17: as ilhas eram células de 2 m com o topo plano e paredes
    // retas, com cara de quadriculado). As alturas das células continuam as mesmas, e o topo de cada célula nunca
    // desce (os pisos, as salas, as pontes e o NavMesh ficam onde estavam); o que muda é a beira: cada célula de terra
    // avança um pouco sobre o vizinho mais baixo (a distância tremida por ruído no mundo, então a linha da costa deixa
    // de seguir a grade) e desce dali em penhasco inclinado e irregular até o nível de baixo; sobre o mar, as ilhas
    // baixas (até 3 m) descem em praia de areia e as altas em penhasco até a água, e embaixo dela o fundo cai rápido.
    // A altura de um ponto é a maior das contribuições das células em volta (cada uma, um planalto com a encosta em
    // volta), então as quinas arredondam sozinhas. Perto das escadas e das áreas reservadas das fases a beira fica reta
    // (como antes), para nada furar as construções. As rampas de uma célula viram planos com os lados em encosta.
    // Feito depois das construções (precisa das escadas e das áreas reservadas); nenhuma delas usa raio no terreno.
    public static partial class ArquipelagoBuilder
    {
        const int k_GroundPad = 5;          // células além do mapa (o continente a oeste já está em HeightAt)
        const int k_GroundReach = 4;        // células olhadas em volta de cada ponto
        const int k_GroundSub = 4;          // cada célula com beira vira 4 x 4 quadrados de 0,5 m

        static readonly List<(Vector3 top, Vector3 bottom, float width)> s_StairZones =
            new List<(Vector3, Vector3, float)>();

        static int s_GroundX0, s_GroundZ0, s_GroundW, s_GroundD;
        static byte[,] s_GroundHard;   // 0 = não calculado, 1 = beira orgânica, 2 = beira reta

        static float CellTop(int x, int z, out bool ramp, out Vector2Int dir)
        {
            ramp = InGrid(x, z) && s_Ramp[x, z];
            dir = ramp ? s_RampDir[x, z] : default;
            return HeightAt(x, z);
        }

        static bool HardAt(int x, int z)
        {
            int i = x - s_GroundX0, j = z - s_GroundZ0;
            if (i < 0 || j < 0 || i >= s_GroundW || j >= s_GroundD)
                return false;
            if (s_GroundHard[i, j] == 0)
            {
                Vector3 c = GridSceneKit.CellCenter(x, z);
                bool hard = IsReserved(c, 1.5f);
                foreach ((Vector3 top, Vector3 bottom, float width) in s_StairZones)
                {
                    if (hard)
                        break;
                    var a = new Vector2(top.x, top.z);
                    var b = new Vector2(bottom.x, bottom.z);
                    var p = new Vector2(c.x, c.z);
                    Vector2 ab = b - a;
                    float length = ab.magnitude;
                    if (length < 0.01f)
                        continue;
                    Vector2 along = ab / length;
                    float t = Vector2.Dot(p - a, along);
                    float side = Mathf.Abs(Vector2.Dot(p - a, new Vector2(-along.y, along.x)));
                    hard = t > -3f && t < length + 3f && side < width * 0.5f + 3f;
                }

                s_GroundHard[i, j] = hard ? (byte)2 : (byte)1;
            }

            return s_GroundHard[i, j] == 2;
        }

        // Altura do chão orgânico no ponto (wx, wz)
        static float GroundField(float wx, float wz)
        {
            int cx = Mathf.FloorToInt(wx / k_Cell), cz = Mathf.FloorToInt(wz / k_Cell);
            float own = HeightAt(cx, cz);
            bool sea = own <= 0f;
            bool hard = HardAt(cx, cz);
            float n1 = Mathf.PerlinNoise(wx * 0.31f + 11.3f, wz * 0.31f + 4.7f);
            float n2 = Mathf.PerlinNoise(wx * 0.13f + 51.9f, wz * 0.13f + 23.1f);
            float rough = Mathf.PerlinNoise(wx * 1.15f + 7.1f, wz * 1.15f + 91.3f) - 0.5f;
            float best = k_SeaBed;
            for (int dx = -k_GroundReach; dx <= k_GroundReach; dx++)
            for (int dz = -k_GroundReach; dz <= k_GroundReach; dz++)
            {
                int x = cx + dx, z = cz + dz;
                float h = CellTop(x, z, out bool ramp, out Vector2Int dir);
                if (h <= 0f || h + (ramp ? 1f : 0f) <= best)
                    continue;
                float x0 = x * k_Cell, z0 = z * k_Cell;
                float px = Mathf.Clamp(wx, x0, x0 + k_Cell), pz = Mathf.Clamp(wz, z0, z0 + k_Cell);
                float d = Mathf.Sqrt((wx - px) * (wx - px) + (wz - pz) * (wz - pz));
                float top = h;
                if (ramp)
                {
                    // Plano subindo 1 m na direção da rampa (do lado de baixo ao de cima da célula)
                    float t = dir.x != 0 ? (px - x0) / k_Cell : (pz - z0) / k_Cell;
                    if (dir.x < 0 || dir.y < 0)
                        t = 1f - t;
                    top = h + t;
                }

                float v;
                if (d <= 0f)
                    v = top;
                else
                {
                    float reach = hard ? 0f : sea ? 0.25f + 0.95f * n1 : 0.1f + 0.35f * n1;
                    float x1 = d - reach;
                    if (x1 <= 0f)
                        v = top;
                    else if (sea)
                    {
                        // Praia nas ilhas baixas, penhasco nas altas; embaixo d'água o fundo cai rápido
                        float slope = hard ? 0.02f : top <= 3f ? Mathf.Lerp(1.2f, 1.9f, n2) : Mathf.Lerp(0.22f, 0.42f, n2);
                        v = x1 <= top * slope ? top - x1 / slope : -(x1 - top * slope) / 0.35f;
                        if (!hard && slope < 1f && v > 0f)
                            v += rough * 0.6f * Mathf.Min(1f, (top - v) / 1.5f) * Mathf.Min(1f, v / 1.5f);
                    }
                    else
                    {
                        // Degrau entre dois níveis de terra: barranco íngreme, no máximo 1,3 m além da beira
                        float drop = Mathf.Max(0.1f, top - own);
                        float slope = hard ? 0.02f : Mathf.Min(Mathf.Lerp(0.18f, 0.34f, n2), 1.3f / drop);
                        v = top - x1 / slope;
                        if (!hard && v > own)
                            v += rough * 0.45f * Mathf.Min(1f, (top - v) / 1.2f) * Mathf.Min(1f, (v - own) / 1.2f);
                    }

                    v = Mathf.Min(v, top);
                }

                if (v > best)
                    best = v;
            }

            return Mathf.Max(best, k_SeaBed);
        }

        static void BuildOrganicTerrain(Transform parent)
        {
            s_GroundX0 = -k_WestCoast - k_GroundPad;
            s_GroundZ0 = -k_GroundPad;
            s_GroundW = k_SizeX + k_WestCoast + 2 * k_GroundPad;
            s_GroundD = k_SizeZ + 2 * k_GroundPad;
            s_GroundHard = new byte[s_GroundW, s_GroundD];

            // Células com beira: alguma vizinha (4 lados) com altura diferente, ou rampa; a zona é até 4 células delas
            var height = new float[s_GroundW, s_GroundD];
            for (int i = 0; i < s_GroundW; i++)
            for (int j = 0; j < s_GroundD; j++)
                height[i, j] = HeightAt(i + s_GroundX0, j + s_GroundZ0);
            var zone = new bool[s_GroundW, s_GroundD];
            for (int i = 1; i < s_GroundW - 1; i++)
            for (int j = 1; j < s_GroundD - 1; j++)
            {
                float h = height[i, j];
                bool edge = InGrid(i + s_GroundX0, j + s_GroundZ0) && s_Ramp[i + s_GroundX0, j + s_GroundZ0] ||
                            Mathf.Abs(height[i + 1, j] - h) > 0.01f || Mathf.Abs(height[i - 1, j] - h) > 0.01f ||
                            Mathf.Abs(height[i, j + 1] - h) > 0.01f || Mathf.Abs(height[i, j - 1] - h) > 0.01f;
                if (!edge || h <= 0f && height[i + 1, j] <= 0f && height[i - 1, j] <= 0f && height[i, j + 1] <= 0f &&
                    height[i, j - 1] <= 0f)
                    continue;
                for (int a = -k_GroundReach; a <= k_GroundReach; a++)
                for (int b = -k_GroundReach; b <= k_GroundReach; b++)
                {
                    int ii = i + a, jj = j + b;
                    if (ii >= 0 && jj >= 0 && ii < s_GroundW && jj < s_GroundD)
                        zone[ii, jj] = true;
                }
            }

            var grass = new MeshData();
            var cliffs = new MeshData();
            var sand = new MeshData();
            const int n = k_GroundSub;
            float step = k_Cell / n;
            var grid = new float[n + 1, n + 1];
            int organicCells = 0;
            for (int i = 0; i < s_GroundW; i++)
            for (int j = 0; j < s_GroundD; j++)
            {
                int x = i + s_GroundX0, z = j + s_GroundZ0;
                if (!zone[i, j])
                {
                    if (height[i, j] > 0f)
                        grass.AddHorizontal(x, z, height[i, j]);
                    continue;
                }

                float x0 = x * k_Cell, z0 = z * k_Cell;
                // Amostra grossa: célula toda no mesmo nível vira um quadrado só (ou nada, no fundo do mar)
                float first = GroundField(x0 + k_Cell * 0.5f, z0 + k_Cell * 0.5f);
                bool flat = true;
                for (int a = 0; a <= 2 && flat; a++)
                for (int b = 0; b <= 2 && flat; b++)
                    flat = Mathf.Abs(GroundField(x0 + a * k_Cell * 0.5f, z0 + b * k_Cell * 0.5f) - first) < 0.005f;
                if (flat)
                {
                    if (first > k_SeaBed + 0.01f)
                        (first < 0.9f ? sand : grass).AddHorizontal(x, z, first);
                    continue;
                }

                organicCells++;
                for (int a = 0; a <= n; a++)
                for (int b = 0; b <= n; b++)
                    grid[a, b] = GroundField(x0 + a * step, z0 + b * step);
                for (int a = 0; a < n; a++)
                for (int b = 0; b < n; b++)
                {
                    float h00 = grid[a, b], h10 = grid[a + 1, b], h01 = grid[a, b + 1], h11 = grid[a + 1, b + 1];
                    if (Mathf.Max(Mathf.Max(h00, h10), Mathf.Max(h01, h11)) <= k_SeaBed + 0.01f)
                        continue;
                    var p00 = new Vector3(x0 + a * step, h00, z0 + b * step);
                    var p10 = new Vector3(x0 + (a + 1) * step, h10, z0 + b * step);
                    var p01 = new Vector3(x0 + a * step, h01, z0 + (b + 1) * step);
                    var p11 = new Vector3(x0 + (a + 1) * step, h11, z0 + (b + 1) * step);
                    // A diagonal que segue a encosta
                    if (Mathf.Abs(h00 - h11) <= Mathf.Abs(h10 - h01))
                    {
                        GroundTriangle(grass, cliffs, sand, p00, p01, p11);
                        GroundTriangle(grass, cliffs, sand, p00, p11, p10);
                    }
                    else
                    {
                        GroundTriangle(grass, cliffs, sand, p00, p01, p10);
                        GroundTriangle(grass, cliffs, sand, p10, p01, p11);
                    }
                }
            }

            Debug.Log($"Arquipélago: chão orgânico em {organicCells} células com beira " +
                      $"({grass.Count + cliffs.Count + sand.Count} vértices).");
            GridSceneKit.CreateObject(k_Prefix + "_Capim", "Ilhas_Topo", grass, s_Materials.Grass, parent, true);
            GridSceneKit.CreateObject(k_Prefix + "_Penhascos", "Ilhas_Penhascos", cliffs, s_Materials.Cliff, parent, true);
            GridSceneKit.CreateObject(k_Prefix + "_Praias", "Ilhas_Praias", sand, s_Materials.Sand, parent, true);
            s_GroundHard = null;
        }

        // Um triângulo do chão orgânico, facetado: capim no quase plano, areia no quase plano perto da água (e no que
        // fica embaixo dela, menos íngreme) e rocha no íngreme. A textura do topo vai pelo plano (x, z) e a das faces
        // pelo eixo horizontal dominante e a altura, em metros do mundo
        static void GroundTriangle(MeshData grass, MeshData cliffs, MeshData sand, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a);
            if (normal.sqrMagnitude < 1e-10f)
                return;
            if (normal.y < 0f)
            {
                (b, c) = (c, b);
                normal = -normal;
            }

            normal.Normalize();
            float y = (a.y + b.y + c.y) / 3f;
            MeshData target = normal.y > 0.8f ? (y < 0.9f ? sand : grass) : normal.y > 0.55f && y < 1.2f ? sand : cliffs;
            bool topMap = target != cliffs;
            bool alongX = Mathf.Abs(normal.z) > Mathf.Abs(normal.x);
            int start = target.Vertices.Count;
            foreach (Vector3 p in new[] { a, b, c })
            {
                target.Vertices.Add(p);
                target.Normals.Add(normal);
                target.Uvs.Add(topMap ? new Vector2(p.x, p.z) / k_Cell
                    : new Vector2(alongX ? p.x : p.z, p.y) / k_Cell);
            }

            target.Triangles.Add(start);
            target.Triangles.Add(start + 1);
            target.Triangles.Add(start + 2);
        }
    }
}
