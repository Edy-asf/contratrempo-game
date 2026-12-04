using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using MeshData = Icaro.EditorTools.GridSceneKit.MeshData;

namespace Icaro.EditorTools
{
    // Vista do alto do paredão (planta v3, etapa 4, pedido do usuário em 2026-11-21: "copas vistas de cima e a beira com
    // mureta e pedras"). Do fim do caminho da sala 7 e da ponte do elevador o jogador olha a mata 100 m abaixo; os
    // sprites das árvores ficam em pé e, vistos de cima, viram riscos, e a floresta de lá acabava em cartas pretas e na
    // parede preta do fundo. Agora cada árvore do chão de baixo ganha a copa vista de cima (disco deitado na altura da
    // copa do sprite, em pixel art pintada com as cores dele, shader Icaro/CanopyTop: só aparece para quem olha de cima,
    // da trilha de baixo não existe), além da parede preta a mata continua em copas até a borda do mapa, e a parede preta
    // de baixo fica abaixo das copas. Na beira, dos dois lados da ponte do elevador, uma mureta de cantaria partida com
    // pedras, e a mata recua para abrir a vista. Nada gasta o sorteio do mapa.
    public static partial class BosqueBuilder
    {
        const int k_CrownPixels = 96;     // lado de uma copa na textura
        const int k_CrownVariants = 3;

        class CrownShape
        {
            public float Center;    // altura do meio da copa (fração da altura do sprite)
            public float Radius;    // raio da copa (fração da largura do sprite)
            public Color[] Tones;   // do escuro ao claro
        }

        static readonly Dictionary<Texture, CrownShape> s_CrownShapes = new Dictionary<Texture, CrownShape>();
        static readonly Dictionary<string, Material> s_CrownMaterials = new Dictionary<string, Material>();
        static readonly Dictionary<Material, MeshData> s_Crowns = new Dictionary<Material, MeshData>();
        static float s_LowWallTop = k_WallHeight;

        static bool IsLow(Vector3 p) => LowMask(p.x, p.z) > 0.6f;

        // Antes da floresta: mede as copas dos sprites e acha a altura da parede preta de baixo (abaixo das copas)
        static void PrepareCanopy()
        {
            s_CrownShapes.Clear();
            s_Crowns.Clear();
            s_CrownMaterials.Clear();
            float lowest = k_WallHeight;
            foreach (GridTextureKit.TreeSpecies species in s_Forest.Trees)
            {
                GridTextureKit.TreeSize big = species.Sizes[species.Sizes.Length - 1];
                CrownShape shape = Crown(big.Near);
                if (shape != null)
                    lowest = Mathf.Min(lowest, (shape.Center - shape.Radius * big.Size.x / big.Size.y * 0.3f) *
                                               big.Size.y * 0.9f);
            }

            s_LowWallTop = Mathf.Clamp(lowest, 6f, k_WallHeight);
        }

        // A copa do desenho de uma árvore: as fileiras mais largas do sprite (o tronco fica de fora) e as cores delas
        static CrownShape Crown(Material material)
        {
            Texture source = material ? material.mainTexture : null;
            if (!source)
                return null;
            if (s_CrownShapes.TryGetValue(source, out CrownShape cached))
                return cached;
            string path = AssetDatabase.GetAssetPath(source);
            CrownShape shape = null;
            if (!string.IsNullOrEmpty(path) && File.Exists(path))
            {
                var texture = new Texture2D(2, 2);
                if (texture.LoadImage(File.ReadAllBytes(path)))
                    shape = MeasureCrown(texture);
                Object.DestroyImmediate(texture);
            }

            s_CrownShapes[source] = shape;
            return shape;
        }

        static CrownShape MeasureCrown(Texture2D texture)
        {
            int w = texture.width, h = texture.height;
            Color32[] pixels = texture.GetPixels32();
            var widths = new int[h];
            int widest = 0;
            for (int y = 0; y < h; y++)
            {
                int min = w, max = -1;
                for (int x = 0; x < w; x++)
                    if (pixels[y * w + x].a > 128)
                    {
                        min = Mathf.Min(min, x);
                        max = Mathf.Max(max, x);
                    }

                widths[y] = max >= min ? max - min + 1 : 0;
                widest = Mathf.Max(widest, widths[y]);
            }

            if (widest == 0)
                return null;
            float sum = 0f, weight = 0f;
            var colors = new List<Color>();
            for (int y = 0; y < h; y++)
            {
                if (widths[y] < widest * 0.45f)
                    continue;
                sum += y * widths[y];
                weight += widths[y];
                for (int x = 0; x < w; x += 2)
                {
                    Color32 c = pixels[y * w + x];
                    if (c.a > 128)
                        colors.Add(c);
                }
            }

            colors.Sort((a, b) => Luma(a).CompareTo(Luma(b)));
            var tones = new Color[5];
            float[] at = { 0.05f, 0.2f, 0.4f, 0.62f, 0.84f };
            for (int i = 0; i < tones.Length; i++)
                tones[i] = colors.Count > 0 ? colors[Mathf.Clamp((int)(at[i] * colors.Count), 0, colors.Count - 1)] : Color.gray;
            return new CrownShape
            {
                Center = (sum / Mathf.Max(weight, 1f) + 0.5f) / h,
                Radius = widest * 0.5f / w,
                Tones = tones,
            };
        }

        static float Luma(Color c) => c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;

        // Uma árvore do chão de baixo: a copa dela vista de cima, na altura e na largura da copa do sprite
        static void AddCrown(GridTextureKit.TreeSpecies species, GridTextureKit.TreeSize size, Material tint,
            Vector3 foot, Vector2 spriteSize, bool flip, int x, int z)
        {
            if (!IsLow(foot))
                return;
            CrownShape shape = Crown(size.Near);
            Material material = CrownMaterial(species, shape);
            if (shape == null || !material)
                return;
            if (!s_Crowns.TryGetValue(material, out MeshData mesh))
                s_Crowns[material] = mesh = new MeshData();

            // Um pouco mais larga que o desenho de frente (a copa é redonda) e um pouco abaixo do meio dela
            float radius = shape.Radius * spriteSize.x * 1.08f;
            var center = foot + Vector3.up * (shape.Center * spriteSize.y);
            Color color = tint && tint.HasProperty("_BaseColor") ? tint.GetColor("_BaseColor") : Color.white;
            float shade = 0.86f + Hash01(x, z, 4441) * 0.2f;
            color = new Color(color.r * shade, color.g * shade, color.b * shade, 1f);
            int variant = Mathf.Min(k_CrownVariants - 1, (int)(Hash01(x, z, 4447) * k_CrownVariants));
            float u0 = (float)variant / k_CrownVariants, u1 = (variant + 1f) / k_CrownVariants;
            if (flip)
                (u0, u1) = (u1, u0);
            // Gira em passos de 90° (a luz pintada continua vinda de um lado só)
            int turn = (int)(Hash01(x, z, 4451) * 2f) * 2;
            Vector3 r = Vector3.right * radius, f = Vector3.forward * radius;
            Vector3[] corners = { center - r - f, center - r + f, center + r + f, center + r - f };
            Vector2[] uvs = { new Vector2(u0, 0f), new Vector2(u0, 1f), new Vector2(u1, 1f), new Vector2(u1, 0f) };
            int start = mesh.Count;
            mesh.PadColors();
            for (int i = 0; i < 4; i++)
            {
                mesh.Vertices.Add(corners[i]);
                mesh.Normals.Add(Vector3.up);
                mesh.Uvs.Add(uvs[(i + turn) % 4]);
                mesh.Colors.Add(color);
            }

            mesh.Triangles.Add(start);
            mesh.Triangles.Add(start + 1);
            mesh.Triangles.Add(start + 2);
            mesh.Triangles.Add(start);
            mesh.Triangles.Add(start + 2);
            mesh.Triangles.Add(start + 3);
        }

        // Além da floresta do fundo, no chão de baixo: copas das árvores grandes a cada ~8 m até a borda do mapa (de
        // cima a mata não acaba numa parede preta)
        static void FarCanopy(GridBiomeBuilder.Groves groves)
        {
            int filled = 0;
            for (int x = -k_Margin; x < k_Width + k_Margin; x += 4)
            for (int z = -k_Margin; z < s_Depth + k_Margin; z += 4)
            {
                if (Beyond(z) || Dist(x, z) <= k_DarkDepth - 2 ||
                    ZoneWeight((x + 0.5f) * k_Cell, (z + 0.5f) * k_Cell) > 0.5f)
                    continue;
                System.Random random = CellRandom(x, z, 4457);
                int cx = x + random.Next(4), cz = z + random.Next(4);
                if (Beyond(cz) || Dist(cx, cz) <= k_DarkDepth - 2)
                    continue;
                var foot = new Vector3((cx + (float)random.NextDouble()) * k_Cell, 0f,
                    (cz + (float)random.NextDouble()) * k_Cell);
                if (!IsLow(foot))
                    continue;
                foot.y = GroundAt(cx, cz);
                GridTextureKit.TreeSpecies species = groves.SpeciesAt(foot, random);
                GridTextureKit.TreeSize size = species.Sizes[species.Sizes.Length - 1];
                float jitter = 0.9f + (float)random.NextDouble() * 0.25f;
                AddCrown(species, size, size.NearTints[random.Next(size.NearTints.Length)], foot, size.Size * jitter,
                    random.NextDouble() < 0.5, cx, cz);
                filled++;
            }

            Debug.Log($"[Ícaro] Bosque: {filled} copas além da floresta do chão de baixo.");
        }

        static void BuildCanopy(Transform parent)
        {
            int count = 0;
            foreach (KeyValuePair<Material, MeshData> pair in s_Crowns)
            {
                count += pair.Value.Count / 4;
                GridSceneKit.CreateObject($"{s_Prefix}_{pair.Key.name}", pair.Key.name, pair.Value, pair.Key, parent,
                    false, false);
            }

            Debug.Log($"[Ícaro] Bosque: {count} copas vistas de cima no chão de baixo (parede preta de baixo a {s_LowWallTop:0.0} m).");
            s_Crowns.Clear();
        }

        // ---------- textura das copas ----------

        static Material CrownMaterial(GridTextureKit.TreeSpecies species, CrownShape shape)
        {
            if (shape == null)
                return null;
            if (s_CrownMaterials.TryGetValue(species.Name, out Material cached))
                return cached;
            Shader shader = Shader.Find("Icaro/CanopyTop");
            if (!shader)
            {
                Debug.LogWarning("[Ícaro] Bosque: shader Icaro/CanopyTop não achado; sem copas vistas de cima.");
                s_CrownMaterials[species.Name] = null;
                return null;
            }

            string name = $"Bosque_Copa_{species.Name}";
            Texture2D texture = GridTextureKit.Save(name, k_CrownPixels * k_CrownVariants, PaintCrowns(species.Name, shape),
                true);
            string path = $"{GridTextureKit.MaterialsFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader != shader)
                material.shader = shader;

            material.SetTexture("_BaseMap", texture);
            material.renderQueue = -1;
            EditorUtility.SetDirty(material);
            s_CrownMaterials[species.Name] = material;
            return material;
        }

        // Três copas vistas de cima lado a lado: tufos redondos de folhas sobrepostos (um no meio, um anel em volta e
        // alguns soltos), cada tufo sombreado como uma meia esfera com a luz de um lado, os do alto por cima dos de
        // baixo, uma linha escura onde um tufo passa por cima de outro e o grão das folhas; as cores são as do sprite
        static Color[] PaintCrowns(string species, CrownShape shape)
        {
            int n = k_CrownPixels, width = n * k_CrownVariants;
            var pixels = new Color[width * n];
            var light = new Vector3(-0.55f, 0.5f, 0.67f).normalized;
            Color[] tones = shape.Tones;
            for (int v = 0; v < k_CrownVariants; v++)
            {
                var random = new System.Random(species.GetHashCode() ^ (v * 7919 + 4463));
                float Rnd(float a, float b) => a + (float)random.NextDouble() * (b - a);
                var clumps = new List<(Vector2 c, float r, float h, float phase)>();
                float outer = n * 0.47f;
                clumps.Add((new Vector2(n * 0.5f + Rnd(-3f, 3f), n * 0.5f + Rnd(-3f, 3f)), Rnd(15f, 19f), 1f, Rnd(0f, 6f)));
                int ring = 6 + random.Next(4);
                float spin = Rnd(0f, Mathf.PI * 2f);
                for (int k = 0; k < ring; k++)
                {
                    float a = spin + k * Mathf.PI * 2f / ring + Rnd(-0.25f, 0.25f);
                    float r = Rnd(11f, 16f);
                    float d = outer - r - Rnd(0f, 4f);
                    clumps.Add((new Vector2(n * 0.5f + Mathf.Cos(a) * d, n * 0.5f + Mathf.Sin(a) * d), r, Rnd(0.55f, 0.75f),
                        Rnd(0f, 6f)));
                }

                for (int k = 0; k < 3 + random.Next(3); k++)
                {
                    float a = Rnd(0f, Mathf.PI * 2f), d = Rnd(6f, 18f);
                    clumps.Add((new Vector2(n * 0.5f + Mathf.Cos(a) * d, n * 0.5f + Mathf.Sin(a) * d), Rnd(9f, 13f),
                        Rnd(0.78f, 0.95f), Rnd(0f, 6f)));
                }

                var owner = new int[n * n];
                var shades = new float[n * n];
                var tops = new float[n * n];
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int best = -1;
                    float top = float.MinValue, shade = 0f;
                    for (int k = 0; k < clumps.Count; k++)
                    {
                        (Vector2 c, float r, float h, float phase) = clumps[k];
                        float dx = x + 0.5f - c.x, dy = y + 0.5f - c.y;
                        float angle = Mathf.Atan2(dy, dx);
                        float edge = r * (1f + 0.07f * Mathf.Sin(angle * 3f + phase) + 0.05f * Mathf.Sin(angle * 7f + phase * 2f) +
                                           (Hash01(x, y, 4471 + k) - 0.5f) * 0.08f);
                        float q = (dx * dx + dy * dy) / (edge * edge);
                        if (q >= 1f)
                            continue;
                        float nz = Mathf.Sqrt(1f - q);
                        float height = h * 20f + nz * r * 0.6f;
                        if (height <= top)
                            continue;
                        top = height;
                        best = k;
                        var normal = new Vector3(dx / edge, dy / edge, nz).normalized;
                        shade = Vector3.Dot(normal, light) * 0.65f + nz * 0.2f + h * 0.25f;
                    }

                    owner[y * n + x] = best;
                    shades[y * n + x] = shade;
                    tops[y * n + x] = top;
                }

                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int i = y * n + x;
                    Color color = Color.clear;
                    if (owner[i] >= 0)
                    {
                        // Linha escura onde o tufo de baixo some sob outro (do lado de quem fica embaixo)
                        bool under = false;
                        for (int k = 0; k < 4 && !under; k++)
                        {
                            int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), ny = y + (k == 2 ? 1 : k == 3 ? -1 : 0);
                            if (nx < 0 || ny < 0 || nx >= n || ny >= n)
                                continue;
                            int j = ny * n + nx;
                            under = owner[j] >= 0 && owner[j] != owner[i] && tops[j] > tops[i] + 1.5f;
                        }

                        float grain = (Hash01(x + v * 131, y, 4467) - 0.5f) * 0.32f;
                        float s = shades[i] + grain + (Bayer4(x, y) - 0.5f) * 0.12f;
                        // Quatro tons pelo sombreado; o mais claro só em pontinhos de folha no lado da luz
                        int tone = under ? 0 : Mathf.Clamp(Mathf.FloorToInt(s * 3.4f + 0.2f), 0, 3);
                        if (!under && s > 0.72f && grain > 0.1f)
                            tone = 4;
                        color = tones[tone];
                        color.a = 1f;
                    }

                    pixels[y * width + v * n + x] = color;
                }
            }

            return pixels;
        }

        static float Bayer4(int x, int y)
        {
            int[] m = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
            return (m[(y & 3) * 4 + (x & 3)] + 0.5f) / 16f;
        }

        // ---------- a beira do paredão ----------

        // Mureta de cantaria partida dos dois lados da ponte do elevador, rente à beira do alto, e pedras ao longo dela;
        // a mata recua na faixa para abrir a vista do chão de baixo
        static void BuildCliffOverlook()
        {
            var random = new System.Random(5307);
            float Rnd(float a, float b) => a + (float)random.NextDouble() * (b - a);
            Vector3 tower = CellToWorld(k_LiftTower);
            const float reach = 30f, gap = 4.2f;

            // A linha da beira, 1,2 m para dentro do alto
            var edge = new List<Vector3>();
            for (float dx = -reach; dx <= reach + 0.01f; dx += 1f)
            {
                float wx = tower.x + dx;
                float lo = tower.z - 60f, hi = tower.z + 10f;
                if (HighSigned(wx, lo) < 1.2f || HighSigned(wx, hi) > 1.2f)
                    continue;
                for (int k = 0; k < 24; k++)
                {
                    float mid = (lo + hi) * 0.5f;
                    if (HighSigned(wx, mid) > 1.2f)
                        lo = mid;
                    else
                        hi = mid;
                }

                edge.Add(new Vector3(wx, SurfaceAt(wx, lo), lo));
            }

            if (edge.Count < 4)
            {
                Debug.LogWarning("[Ícaro] Bosque: beira do paredão não achada perto do elevador; sem mureta.");
                return;
            }

            foreach (Vector3 p in edge)
                BlockTrees(p - Vector3.forward * 3f, 7f);

            Piece("Mureta_Paredao", new Vector3(tower.x, edge[edge.Count / 2].y, edge[edge.Count / 2].z), () =>
            {
                int i = 0;
                while (i < edge.Count - 1)
                {
                    int length = Mathf.Min(edge.Count - 1 - i, 2 + random.Next(3));
                    Vector3 a = edge[i], b = edge[i + length];
                    i += length;
                    float midX = (a.x + b.x) * 0.5f - tower.x;
                    // A ponte passa no meio; uma ou outra parte da mureta caiu (só sobra a base e blocos no chão)
                    if (Mathf.Abs(midX) < gap + 1f || Mathf.Abs(a.x - tower.x) < gap || Mathf.Abs(b.x - tower.x) < gap)
                        continue;
                    Vector3 d = b - a;
                    float yaw = Mathf.Atan2(-d.z, d.x) * Mathf.Rad2Deg;
                    var foot = (a + b) * 0.5f;
                    foot.y = Mathf.Min(a.y, b.y) - 0.15f;
                    float run = new Vector2(d.x, d.z).magnitude + 0.3f;
                    if (random.NextDouble() < 0.2)
                    {
                        ArquipelagoRuinKit.IrregularRock(s_Ruins, foot + Vector3.up * 0.2f, Rnd(0.6f, 0.9f), random);
                        continue;
                    }

                    ArquipelagoRuinKit.AshlarWall(s_Ruins, foot, Quaternion.Euler(0f, yaw, 0f), run, Rnd(1.2f, 1.6f), 0.55f,
                        random);
                }

                // Pedras soltas atrás da mureta, no alto
                foreach (Vector3 p in edge)
                {
                    if (Mathf.Abs(p.x - tower.x) < gap + 1.5f || random.NextDouble() > 0.22)
                        continue;
                    Vector3 at = p + new Vector3(Rnd(-0.8f, 0.8f), 0f, -Rnd(0.8f, 2.4f));
                    at.y = SurfaceAt(at.x, at.z);
                    ArquipelagoRuinKit.IrregularRock(s_Rocks, at + Vector3.up * 0.2f, Rnd(0.5f, 1.3f), random);
                }
            });
        }
    }
}
