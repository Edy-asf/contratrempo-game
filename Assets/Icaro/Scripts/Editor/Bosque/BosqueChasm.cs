using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using MeshData = Icaro.EditorTools.GridSceneKit.MeshData;

namespace Icaro.EditorTools
{
    // A fenda da passagem da sala 2 para a 3 (pedido do usuário em 2026-11-21, no lugar do precipício raso do Rio Leste,
    // que saiu): uma rachadura funda (fundo a -150 m) e mais larga, de paredes quase verticais, que vem de fora da borda
    // leste do mapa, passa debaixo da ponte de pedra e se fecha ao norte, onde o Rio Leste virava vale. Por dentro,
    // camadas de névoa na cor da névoa da cena (Icaro/ChasmMist) escondem o fundo. As paredes pretas do fundo da
    // floresta não ficam perto dela, e a mata continua até a margem do mapa em volta (ZoneWeight, junto com a beira do
    // paredão da planta v3). Sem sorteio.
    public static partial class BosqueBuilder
    {
        // Linha da fenda (planta), de fora da borda leste até o fim, ao norte. Desde 2026-11-26 (pedido do usuário: da
        // ponte não se vê onde ela acaba, em nenhum dos lados) a leste ela faz uma curva para o norte antes de sair do
        // mapa (a parede de fora da curva esconde a ponta) e ao norte segue entre os rios e as salas 3 a 7 até o
        // paredão da planta v3, ao lado da sala 7, onde se abre na face e se fecha no chão de baixo
        static readonly Vector2[] k_ChasmLine =
        {
            new Vector2(905, 760), new Vector2(860, 690), new Vector2(810, 620), new Vector2(745, 575),
            new Vector2(660, 560), new Vector2(560, 590),
            new Vector2(450, 620), new Vector2(370, 660), new Vector2(332, 740), new Vector2(320, 830),
            new Vector2(322, 905), new Vector2(334, 1000), new Vector2(350, 1100), new Vector2(346, 1200),
            new Vector2(332, 1300), new Vector2(338, 1400), new Vector2(348, 1480), new Vector2(350, 1560),
            new Vector2(348, 1640), new Vector2(346, 1700),
        };

        const float k_ChasmBottom = -150f;
        const float k_ChasmHalf = 13f;      // meia largura das paredes no fundo
        const float k_ChasmWall = 20f;      // inclinação das paredes (m de altura por m para o lado)
        const float k_ChasmEndStart = 1580f; // y da planta onde ela começa a se fechar (no chão de baixo do paredão)
        const float k_ChasmEnd = 1700f;

        static List<Vector2> s_ChasmPoints;   // células
        static float[,] s_ChasmDist;          // distância (m) até a linha da fenda, pela grade estendida

        static float ChasmClose(Vector2 cell)
        {
            float planY = cell.y * k_Cell - k_PlanSouth;
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(k_ChasmEndStart, k_ChasmEnd, planY));
        }

        static float ChasmHalfAt(Vector2 cell)
        {
            float wx = cell.x * k_Cell, wz = cell.y * k_Cell;
            float wobble = (Mathf.PerlinNoise(wx * 0.012f + 3.1f, wz * 0.012f + 8.4f) - 0.5f) * 8f;
            return Mathf.Max(0.5f, (k_ChasmHalf + wobble) * (1f - 0.9f * ChasmClose(cell)));
        }

        // Cava a fenda no relevo de fundo (depois dos vales dos rios) e marca as células dela
        static void CarveChasm(float[,] before)
        {
            var control = new Vector2[k_ChasmLine.Length];
            for (int i = 0; i < control.Length; i++)
                control[i] = P(k_ChasmLine[i].x, k_ChasmLine[i].y);
            s_ChasmPoints = Spline(control, 0.5f);

            int w = s_Terrain.GetLength(0), d = s_Terrain.GetLength(1);
            s_ChasmDist = new float[w, d];
            for (int x = 0; x < w; x++)
            for (int z = 0; z < d; z++)
                s_ChasmDist[x, z] = float.MaxValue;

            for (int i = 0; i < s_ChasmPoints.Count; i++)
            {
                Vector2 p = s_ChasmPoints[i];
                float half = ChasmHalfAt(p);
                float close = ChasmClose(p);
                int cx = Mathf.FloorToInt(p.x), cz = Mathf.FloorToInt(p.y);
                // Distância: campo largo, a cada 4 pontos (a zona sem paredes pretas vai a ~150 m)
                int far = i % 4 == 0 ? 80 : Mathf.CeilToInt((half + 14f) / k_Cell);
                for (int x = cx - far; x <= cx + far; x++)
                for (int z = cz - far; z <= cz + far; z++)
                {
                    if (!InExt(x, z))
                        continue;
                    int ex = x + k_Margin, ez = z + k_Margin;
                    float meters = Vector2.Distance(new Vector2(x + 0.5f, z + 0.5f), p) * k_Cell;
                    if (meters < s_ChasmDist[ex, ez])
                        s_ChasmDist[ex, ez] = meters;
                    if (meters > half + 14f)
                        continue;
                    // Fecha no fim: o fundo sobe até perto do relevo
                    float rim = before[ex, ez];
                    float bottom = Mathf.Lerp(k_ChasmBottom, rim - 4f, close * close);
                    float wall = (Mathf.PerlinNoise((x + 0.5f) * 0.31f, (z + 0.5f) * 0.31f) - 0.5f) * 1.6f;
                    float limit = bottom + k_ChasmWall * Mathf.Max(0f, meters - half + wall);
                    ref float t = ref s_Terrain[ex, ez];
                    if (limit < t)
                        t = limit;
                }
            }

            for (int x = 0; x < w; x++)
            for (int z = 0; z < d; z++)
                if (before[x, z] - s_Terrain[x, z] > 2.5f && s_ChasmDist[x, z] < 60f)
                    s_CanyonCell[x, z] = true;
        }

        static float ChasmDistance(float wx, float wz)
        {
            if (s_ChasmDist == null)
                return float.MaxValue;
            int ex = Mathf.FloorToInt(wx / k_Cell) + k_Margin, ez = Mathf.FloorToInt(wz / k_Cell) + k_Margin;
            return ex < 0 || ez < 0 || ex >= s_ChasmDist.GetLength(0) || ez >= s_ChasmDist.GetLength(1)
                ? float.MaxValue
                : s_ChasmDist[ex, ez];
        }

        // Célula sem chão (fundo vazio): além de k_FloorDepth do espaço andável, menos ao longo da fenda inteira. Desde
        // 2026-11-27 (pedido do usuário: as paredes vistas da ponte acabavam no vazio e a curva leste só existia vista
        // de cima) o chão, e com ele as paredes da fenda, segue a linha toda até k_ChasmGround dela, cobrindo também a
        // mata aberta em volta (ZoneWeight), que antes ficava sem chão
        const float k_ChasmGround = 160f;   // o campo de distância da fenda vai a ~160 m (CarveChasm)

        static bool Floorless(int x, int z) =>
            Dist(x, z) > k_FloorDepth && ChasmDistance((x + 0.5f) * k_Cell, (z + 0.5f) * k_Cell) > k_ChasmGround;

        // Onde a floresta não acaba em parede preta e continua até a margem do mapa (1 = inteiro): em volta da fenda e
        // perto da beira do paredão da planta v3, no alto e no chão de baixo
        static float ZoneWeight(float wx, float wz)
        {
            float chasm = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(110f, 170f, ChasmDistance(wx, wz)));
            float planY = wz - k_PlanSouth;
            float cliff = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1280f, 1360f, planY));
            return Mathf.Max(chasm, cliff);
        }

        // Camadas de névoa dentro da fenda, mais densas para baixo; a última opaca, bem abaixo da beira
        static void BuildChasmMist()
        {
            if (s_ChasmPoints == null || s_ChasmPoints.Count < 4)
                return;
            Shader shader = Shader.Find("Icaro/ChasmMist");
            if (!shader)
            {
                Debug.LogWarning("[Ícaro] Bosque: shader Icaro/ChasmMist não achado; a fenda fica sem névoa.");
                return;
            }

            string path = $"{GridTextureKit.MaterialsFolder}/Bosque_Fenda_Nevoa.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(shader) { name = "Bosque_Fenda_Nevoa" };
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader != shader)
                material.shader = shader;
            EditorUtility.SetDirty(material);

            // Profundidade abaixo da beira e densidade de cada camada
            (float depth, float density)[] layers =
            {
                (10f, 0.12f), (18f, 0.18f), (27f, 0.24f), (37f, 0.32f), (48f, 0.42f), (62f, 0.55f), (78f, 1f),
            };
            var mesh = new MeshData();
            mesh.PadColors();
            int stride = 2;
            foreach ((float depth, float density) in layers)
            {
                int start = mesh.Count, rows = 0;
                for (int i = 0; i < s_ChasmPoints.Count; i += stride)
                {
                    Vector2 p = s_ChasmPoints[i];
                    if (ChasmClose(p) > 0.85f)
                        break;
                    int ia = Mathf.Max(0, i - 2), ib = Mathf.Min(s_ChasmPoints.Count - 1, i + 2);
                    Vector2 dir2 = (s_ChasmPoints[ib] - s_ChasmPoints[ia]).normalized;
                    var side = new Vector3(-dir2.y, 0f, dir2.x);
                    Vector3 center = CellToWorld(p);
                    // A névoa acaba no paredão: dali a fenda é só um corte na face e no chão de baixo
                    if (HighSigned(center.x, center.z) < 2f)
                        break;
                    float rim = BaseTerrain(center.x, center.z);
                    float y = Mathf.Max(rim - depth, k_ChasmBottom + 2f);
                    // A largura da fenda nessa altura (com folga para dentro das paredes)
                    float half = ChasmHalfAt(p) + Mathf.Max(0f, y - k_ChasmBottom) / k_ChasmWall + 2.5f;
                    center.y = y;
                    foreach (float u in new[] { 0f, 1f })
                    {
                        mesh.Vertices.Add(center + side * ((u * 2f - 1f) * half));
                        mesh.Normals.Add(Vector3.up);
                        mesh.Uvs.Add(new Vector2(u, i * k_Cell * 0.5f));
                        mesh.Colors.Add(new Color(1f, 1f, 1f, density));
                    }

                    rows++;
                }

                for (int r = 0; r + 1 < rows; r++)
                {
                    int a = start + r * 2;
                    mesh.Triangles.Add(a);
                    mesh.Triangles.Add(a + 2);
                    mesh.Triangles.Add(a + 3);
                    mesh.Triangles.Add(a);
                    mesh.Triangles.Add(a + 3);
                    mesh.Triangles.Add(a + 1);
                }
            }

            GridSceneKit.CreateObject(s_Prefix + "_Fenda_Nevoa", "Fenda_Nevoa", mesh, material, s_World, false, false);
        }
    }
}
