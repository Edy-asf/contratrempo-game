using System.Collections.Generic;
using UnityEngine;
using MeshData = Icaro.EditorTools.GridSceneKit.MeshData;

namespace Icaro.EditorTools
{
    // Malhas das ruínas separadas por material. Cada bloco sorteia um dos tons de pedra (Pick), para as peças não
    // ficarem de uma cor só; recessos (vãos de janela) vão para Dark. No fim, Split separa o musgo (faces viradas para
    // cima) e a pedra molhada com cracas (o que fica abaixo da linha d'água; as faces que cruzam a linha são cortadas
    // nela). Com 'single', tudo vai para uma malha só (silhuetas do fundo, que têm um material único).
    // Com uma máscara de musgo (SplitMasked), os topos grandes (pisos, tabuleiros, passarelas) são cortados numa grade
    // no mundo e cada pedaço vira laje limpa, um dos passos de transição laje-musgo ou musgo, pelo valor da máscara no
    // meio dele (0 = laje, 1 = musgo); as peças pequenas continuam com o musgo de sempre no topo.
    public sealed class RuinMesh
    {
        readonly MeshData[] m_Tones;
        readonly MeshData m_Dark;
        readonly MeshData m_Openings = new MeshData();   // portas, janelas, alçapões e grades (atlas OpeningArt)
        readonly System.Random m_Random;
        readonly bool m_Single;
        RuinMesh m_Redirect;   // peça solta em montagem: o que vier para cá vai para a malha da peça (ArquipelagoPieces)

        public RuinMesh(int seed, int tones = 3, bool single = false)
        {
            m_Single = single;
            m_Random = new System.Random(seed);
            m_Tones = new MeshData[single ? 1 : tones];
            for (int i = 0; i < m_Tones.Length; i++)
                m_Tones[i] = new MeshData();
            m_Dark = single ? m_Tones[0] : new MeshData();
        }

        public MeshData[] Tones => m_Redirect != null ? m_Redirect.Tones : m_Tones;

        public MeshData Pick() => m_Redirect != null ? m_Redirect.Pick() : m_Tones[m_Random.Next(m_Tones.Length)];

        public MeshData Dark => m_Redirect != null ? m_Redirect.Dark : m_Dark;

        public MeshData Openings => m_Redirect != null ? m_Redirect.Openings : m_Openings;

        // Malha vazia do mesmo formato (mesmo número de tons)
        public RuinMesh Fresh(int seed) => new RuinMesh(seed, m_Tones.Length, m_Single);

        // Manda a geometria nova para 'target' (null volta ao normal); devolve o desvio de antes
        public RuinMesh RedirectTo(RuinMesh target)
        {
            RuinMesh before = m_Redirect;
            m_Redirect = target;
            return before;
        }

        public bool IsEmpty
        {
            get
            {
                foreach (MeshData tone in m_Tones)
                    if (tone.Count > 0)
                        return false;
                return m_Dark.Count == 0 && m_Openings.Count == 0;
            }
        }

        public struct Layers
        {
            public MeshData[] Tones;
            public MeshData Moss;
            public MeshData Wet;
            public MeshData Dark;
            public MeshData Openings;
            public MeshData[] Masked;   // topos grandes: lajes (variações), passos de transição e musgo (SplitMasked)
            public MeshData MossSide;   // musgo escorrendo pela beira das faces laterais (com drape no SplitMasked)
        }

        struct Vert
        {
            public Vector3 Position;
            public Vector3 Normal;
            public Vector2 Uv;
        }

        // Musgo nas faces com normal.y acima de 'mossSlope' (fora da água) e pedra molhada abaixo de 'waterLine'
        public Layers Split(float waterLine, float mossSlope = 0.7f) => SplitMasked(waterLine, mossSlope, null);

        // ---------- escadas sem musgo (pedido do usuário em 2026-11-17) ----------

        // Cada escada registra a linha das quinas (do alto ao pé) e a largura; os degraus, as muretas e os patamares
        // dentro dessa faixa ficam de pedra: sem musgo no topo, sem lajes da máscara e sem a franja da beira
        static readonly List<(Vector3 top, Vector3 bottom, float half)> s_NoMoss =
            new List<(Vector3, Vector3, float)>();

        // Áreas inteiras sem musgo (caixas no mundo): a escadaria da costa do Arquipélago com os patamares e os
        // balaústres (pedido do usuário em 2026-11-17)
        static readonly List<Bounds> s_NoMossAreas = new List<Bounds>();

        public static void ClearNoMoss()
        {
            s_NoMoss.Clear();
            s_NoMossAreas.Clear();
        }

        public static void AddNoMossArea(Bounds area) => s_NoMossAreas.Add(area);

        public static void AddNoMoss(Vector3 top, Vector3 bottom, float width) =>
            s_NoMoss.Add((top, bottom, width * 0.5f + 1.1f));

        public static bool InNoMoss(Vector3 p)
        {
            foreach (Bounds area in s_NoMossAreas)
                if (area.Contains(p))
                    return true;
            foreach ((Vector3 top, Vector3 bottom, float half) in s_NoMoss)
            {
                Vector3 along = bottom - top;
                var flat = new Vector2(along.x, along.z);
                float length = flat.magnitude;
                if (length < 0.01f)
                    continue;
                Vector2 dir = flat / length;
                var d = new Vector2(p.x - top.x, p.z - top.z);
                float t = Vector2.Dot(d, dir);
                if (t < -1.2f || t > length + 1.2f)
                    continue;
                if (Mathf.Abs(dir.x * d.y - dir.y * d.x) > half)
                    continue;
                float line = top.y + along.y * Mathf.Clamp01(t / length);
                if (p.y < line + 1.6f && p.y > line - 2.5f)
                    return true;
            }

            return false;
        }

        // Como Split, mas os topos com área acima de 'minArea' são cortados em quadrados de 'cell' metros alinhados no
        // mundo; cada pedaço vai para Masked[camada] pelo nível da máscara no meio dele, em 'steps' passos: 0 = laje
        // (sorteia uma das 'pavings' variações pelo quadrado), 1 a steps-1 = transições, steps = musgo. UVs no mundo:
        // xz / 'pavingTile' nas lajes e transições, xz / 'mossTile' no musgo.
        public Layers SplitMasked(float waterLine, float mossSlope, System.Func<Vector3, float> mask, int pavings = 3,
            int steps = 6, float cell = 4f, float minArea = 6f, float pavingTile = 8f, float mossTile = 2f,
            bool drape = false, bool binarySmall = false)
        {
            var layers = new Layers
            {
                Tones = new MeshData[Tones.Length], Moss = new MeshData(), Wet = new MeshData(), Dark = m_Dark, Openings = m_Openings,
                Masked = new MeshData[mask != null ? pavings + steps : 0], MossSide = new MeshData(),
            };
            DrapeCover cover = drape && !m_Single ? new DrapeCover(Tones) : null;
            for (int i = 0; i < layers.Masked.Length; i++)
                layers.Masked[i] = new MeshData();
            var above = new List<Vert>(6);
            var below = new List<Vert>(6);
            var triangle = new Vert[3];
            for (int t = 0; t < Tones.Length; t++)
            {
                MeshData source = Tones[t];
                var target = layers.Tones[t] = new MeshData();
                for (int i = 0; i < source.Triangles.Count; i += 3)
                {
                    for (int k = 0; k < 3; k++)
                    {
                        int index = source.Triangles[i + k];
                        triangle[k] = new Vert
                        {
                            Position = source.Vertices[index], Normal = source.Normals[index], Uv = source.Uvs[index],
                        };
                    }

                    bool top = triangle[0].Normal.y > mossSlope;
                    bool any = s_NoMoss.Count > 0 || s_NoMossAreas.Count > 0;
                    bool bare = any &&
                                InNoMoss((triangle[0].Position + triangle[1].Position + triangle[2].Position) / 3f);
                    // A franja da beira olha o ponto mais alto da face (o meio de uma face alta de degrau fica muito
                    // abaixo da linha da escada e a franja aparecia na beira de cada degrau)
                    bool bareEdge = bare || any && InNoMoss(Highest(triangle));
                    Clip(triangle, waterLine, above, below);
                    if (bare)
                        AddPolygon(target, above);
                    else if (top && mask != null && Area(triangle) > minArea)
                        AddMasked(layers.Masked, above, mask, pavings, steps, cell, pavingTile, mossTile);
                    else if (top && mask != null && binarySmall)
                    {
                        // Topos pequenos (lajes soltas, capas de muro): a pedra limpa ou o musgo inteiro pela máscara
                        Vector3 middle = (triangle[0].Position + triangle[1].Position + triangle[2].Position) / 3f;
                        AddPolygon(mask(middle) > 0.5f ? layers.Moss : target, above);
                    }
                    else
                        AddPolygon(top ? layers.Moss : target, above);
                    AddPolygon(layers.Wet, below);
                    if (cover != null && !top && !bareEdge)
                        AddDrape(layers.MossSide, triangle, waterLine, mask, cover);
                }
            }

            return layers;
        }

        static Vector3 Highest(Vert[] triangle)
        {
            Vector3 p = triangle[0].Position;
            for (int k = 1; k < 3; k++)
                if (triangle[k].Position.y > p.y)
                    p = triangle[k].Position;
            return p;
        }

        // ---------- musgo escorrendo pela beira (2026-11-16) ----------

        const float k_DrapeDepth = 1f;      // metros da franja (a textura tem 16 px)
        const float k_DrapeOffset = 0.02f;  // à frente da face, para não piscar com ela
        const float k_DrapeTile = 2f;       // metros por volta da textura na horizontal

        // Faces de baixo das peças num balde de 2 m: a beira de cima de um bloco que tem outro bloco assentado em cima
        // (fiadas de muro, colunas) não ganha a franja
        sealed class DrapeCover
        {
            readonly Dictionary<long, List<(Vector3 a, Vector3 b, Vector3 c)>> m_Cells =
                new Dictionary<long, List<(Vector3, Vector3, Vector3)>>();

            static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;

            public DrapeCover(MeshData[] tones)
            {
                foreach (MeshData mesh in tones)
                {
                    for (int i = 0; i < mesh.Triangles.Count; i += 3)
                    {
                        int i0 = mesh.Triangles[i], i1 = mesh.Triangles[i + 1], i2 = mesh.Triangles[i + 2];
                        if (mesh.Normals[i0].y > -0.6f)
                            continue;
                        Vector3 a = mesh.Vertices[i0], b = mesh.Vertices[i1], c = mesh.Vertices[i2];
                        int x0 = Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x)) / 2f), x1 = Mathf.FloorToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x)) / 2f);
                        int z0 = Mathf.FloorToInt(Mathf.Min(a.z, Mathf.Min(b.z, c.z)) / 2f), z1 = Mathf.FloorToInt(Mathf.Max(a.z, Mathf.Max(b.z, c.z)) / 2f);
                        if ((x1 - x0 + 1) * (z1 - z0 + 1) > 400)
                            continue;
                        for (int x = x0; x <= x1; x++)
                        for (int z = z0; z <= z1; z++)
                        {
                            if (!m_Cells.TryGetValue(Key(x, z), out var list))
                                m_Cells[Key(x, z)] = list = new List<(Vector3, Vector3, Vector3)>();
                            list.Add((a, b, c));
                        }
                    }
                }
            }

            // Tem face de baixo cobrindo o ponto (no plano), de 3 cm abaixo a 30 cm acima dele
            public bool Covered(Vector3 p)
            {
                if (!m_Cells.TryGetValue(Key(Mathf.FloorToInt(p.x / 2f), Mathf.FloorToInt(p.z / 2f)), out var list))
                    return false;
                foreach ((Vector3 a, Vector3 b, Vector3 c) in list)
                {
                    if (!Inside(p, a, b, c, out float y))
                        continue;
                    if (y > p.y - 0.03f && y < p.y + 0.3f)
                        return true;
                }

                return false;
            }

            static bool Inside(Vector3 p, Vector3 a, Vector3 b, Vector3 c, out float y)
            {
                y = 0f;
                float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
                if (Mathf.Abs(d) < 1e-6f)
                    return false;
                float l0 = ((b.z - c.z) * (p.x - c.x) + (c.x - b.x) * (p.z - c.z)) / d;
                float l1 = ((c.z - a.z) * (p.x - c.x) + (a.x - c.x) * (p.z - c.z)) / d;
                float l2 = 1f - l0 - l1;
                if (l0 < -0.01f || l1 < -0.01f || l2 < -0.01f)
                    return false;
                y = l0 * a.y + l1 * b.y + l2 * c.y;
                return true;
            }
        }

        // A parte de cima de uma face lateral (até 1 m abaixo da beira de cima dela) vira a franja de musgo, 2 cm à
        // frente; só se a beira está descoberta, fora da água e, com máscara, onde ela pede musgo
        static void AddDrape(MeshData mesh, Vert[] triangle, float waterLine, System.Func<Vector3, float> mask,
            DrapeCover cover)
        {
            Vector3 n = triangle[0].Normal;
            if (n.y < -0.3f)
                return;
            var flat = new Vector3(n.x, 0f, n.z);
            if (flat.sqrMagnitude < 0.04f)
                return;
            flat.Normalize();
            Vector3 topVertex = triangle[0].Position;
            for (int k = 1; k < 3; k++)
            {
                if (triangle[k].Position.y > topVertex.y)
                    topVertex = triangle[k].Position;
            }

            float top = topVertex.y;
            float low = Mathf.Min(triangle[0].Position.y, Mathf.Min(triangle[1].Position.y, triangle[2].Position.y));
            // Peças baixas (lajes do chão, capas, degraus) ficam sem franja
            if (top < waterLine + 0.3f || top - low < 0.5f && n.y < 0.2f)
                return;
            Vector3 inside = topVertex - flat * 0.08f;
            if (cover.Covered(inside))
                return;
            if (mask != null && mask(inside) < 0.5f)
                return;

            var poly = new List<Vert>(6);
            var under = new List<Vert>(6);
            float cut = Mathf.Max(top - k_DrapeDepth, waterLine);
            Clip(triangle, cut, poly, under);
            if (poly.Count < 3)
                return;
            Vector3 tangent = Vector3.Cross(Vector3.up, flat);
            for (int i = 0; i < poly.Count; i++)
            {
                Vert v = poly[i];
                v.Position += n * k_DrapeOffset;
                v.Uv = new Vector2(Vector3.Dot(v.Position, tangent) / k_DrapeTile,
                    Mathf.Clamp(1f - (top - v.Position.y) / k_DrapeDepth, 0.002f, 0.998f));
                poly[i] = v;
            }

            AddPolygon(mesh, poly);
        }

        static float Area(Vert[] t) =>
            Vector3.Cross(t[1].Position - t[0].Position, t[2].Position - t[0].Position).magnitude * 0.5f;

        // Corta o polígono (topo) em quadrados de 'cell' alinhados no mundo e manda cada pedaço para a camada do nível
        // da máscara no meio dele
        static void AddMasked(MeshData[] layers, List<Vert> polygon, System.Func<Vector3, float> mask, int pavings,
            int steps, float cell, float pavingTile, float mossTile)
        {
            if (polygon.Count < 3)
                return;
            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            foreach (Vert v in polygon)
            {
                minX = Mathf.Min(minX, v.Position.x);
                maxX = Mathf.Max(maxX, v.Position.x);
                minZ = Mathf.Min(minZ, v.Position.z);
                maxZ = Mathf.Max(maxZ, v.Position.z);
            }

            var strip = new List<Vert>();
            var piece = new List<Vert>();
            var scratch = new List<Vert>();
            for (int cx = Mathf.FloorToInt(minX / cell); cx * cell < maxX; cx++)
            {
                ClipAxis(polygon, 0, cx * cell, true, scratch);
                ClipAxis(scratch, 0, (cx + 1) * cell, false, strip);
                if (strip.Count < 3)
                    continue;
                for (int cz = Mathf.FloorToInt(minZ / cell); cz * cell < maxZ; cz++)
                {
                    ClipAxis(strip, 2, cz * cell, true, scratch);
                    ClipAxis(scratch, 2, (cz + 1) * cell, false, piece);
                    if (piece.Count < 3)
                        continue;
                    Vector3 middle = Vector3.zero;
                    foreach (Vert v in piece)
                        middle += v.Position;
                    middle /= piece.Count;
                    int level = Mathf.RoundToInt(Mathf.Clamp01(mask(middle)) * steps);
                    int layer;
                    if (level == 0)
                    {
                        int hash = (cx * 73856093) ^ (cz * 19349663);
                        layer = (hash % pavings + pavings) % pavings;
                    }
                    else
                        layer = pavings + level - 1;
                    float tile = level == steps ? mossTile : pavingTile;
                    for (int i = 0; i < piece.Count; i++)
                    {
                        Vert v = piece[i];
                        v.Uv = new Vector2(v.Position.x, v.Position.z) / tile;
                        piece[i] = v;
                    }

                    AddPolygon(layers[layer], piece);
                }
            }
        }

        // Corta o polígono no plano (eixo 0 = x, 2 = z) = h, ficando com o lado de cima ('keepAbove') ou o de baixo
        static void ClipAxis(List<Vert> polygon, int axis, float h, bool keepAbove, List<Vert> result)
        {
            result.Clear();
            float sign = keepAbove ? 1f : -1f;
            for (int i = 0; i < polygon.Count; i++)
            {
                Vert a = polygon[i], b = polygon[(i + 1) % polygon.Count];
                float da = (a.Position[axis] - h) * sign, db = (b.Position[axis] - h) * sign;
                if (da >= 0f)
                    result.Add(a);
                if (da >= 0f == db >= 0f)
                    continue;
                float t = da / (da - db);
                result.Add(new Vert
                {
                    Position = Vector3.Lerp(a.Position, b.Position, t), Normal = a.Normal,
                    Uv = Vector2.Lerp(a.Uv, b.Uv, t),
                });
            }
        }

        // Corta o triângulo no plano y = h (Sutherland-Hodgman): a parte de cima e a de baixo, na mesma ordem
        static void Clip(Vert[] triangle, float h, List<Vert> above, List<Vert> below)
        {
            above.Clear();
            below.Clear();
            for (int i = 0; i < 3; i++)
            {
                Vert a = triangle[i], b = triangle[(i + 1) % 3];
                bool aUp = a.Position.y >= h, bUp = b.Position.y >= h;
                (aUp ? above : below).Add(a);
                if (aUp == bUp)
                    continue;
                float t = (h - a.Position.y) / (b.Position.y - a.Position.y);
                var cut = new Vert
                {
                    Position = Vector3.Lerp(a.Position, b.Position, t), Normal = a.Normal,
                    Uv = Vector2.Lerp(a.Uv, b.Uv, t),
                };
                above.Add(cut);
                below.Add(cut);
            }
        }

        static void AddPolygon(MeshData mesh, List<Vert> polygon)
        {
            if (polygon.Count < 3)
                return;
            int start = mesh.Vertices.Count;
            foreach (Vert v in polygon)
            {
                mesh.Vertices.Add(v.Position);
                mesh.Normals.Add(v.Normal);
                mesh.Uvs.Add(v.Uv);
            }

            for (int i = 1; i < polygon.Count - 1; i++)
            {
                mesh.Triangles.Add(start);
                mesh.Triangles.Add(start + i);
                mesh.Triangles.Add(start + i + 1);
            }
        }
    }
}
