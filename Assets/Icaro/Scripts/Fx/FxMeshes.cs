using System.Collections.Generic;
using UnityEngine;

namespace Icaro
{
    // Malhas dos efeitos (Fx), feitas em código e facetadas (normais por face: as faces ficam legíveis, no estilo do
    // jogo): esfera de 80 faces (cascas de energia), pedras, cacos de cristal e o Disco de Caça (aro chanfrado com
    // lâminas, raios, cubo e o anel de energia numa malha à parte).
    public static class FxMeshes
    {
        static Mesh s_Sphere, s_DiscMetal, s_DiscGlow, s_Quad, s_Tube;
        static Mesh[] s_Rocks, s_Shards;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Sphere = s_DiscMetal = s_DiscGlow = s_Quad = s_Tube = null;
            s_Rocks = s_Shards = null;
        }

        // Construtor de malha facetada: cada triângulo com os próprios vértices e a normal da face
        class Builder
        {
            readonly List<Vector3> m_V = new List<Vector3>();
            readonly List<Vector3> m_N = new List<Vector3>();
            readonly List<Vector2> m_Uv = new List<Vector2>();
            readonly List<int> m_T = new List<int>();

            // Triângulo com a face virada para longe de 'inside' (troca a ordem se precisar)
            public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 inside, Vector2 ua, Vector2 ub, Vector2 uc)
            {
                Vector3 n = Vector3.Cross(b - a, c - a);
                if (Vector3.Dot(n, (a + b + c) / 3f - inside) < 0f)
                {
                    (b, c) = (c, b);
                    (ub, uc) = (uc, ub);
                    n = -n;
                }

                n.Normalize();
                int i = m_V.Count;
                m_V.Add(a);
                m_V.Add(b);
                m_V.Add(c);
                m_N.Add(n);
                m_N.Add(n);
                m_N.Add(n);
                m_Uv.Add(ua);
                m_Uv.Add(ub);
                m_Uv.Add(uc);
                m_T.Add(i);
                m_T.Add(i + 1);
                m_T.Add(i + 2);
            }

            public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 inside) =>
                Tri(a, b, c, inside, Planar(a), Planar(b), Planar(c));

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 inside, Vector2 ua, Vector2 ub,
                Vector2 uc, Vector2 ud)
            {
                Tri(a, b, c, inside, ua, ub, uc);
                Tri(a, c, d, inside, ua, uc, ud);
            }

            static Vector2 Planar(Vector3 p) => new Vector2(p.x + p.z, p.y + p.z * 0.5f) * 1.5f;

            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = "Fx_" + name, hideFlags = HideFlags.DontSave };
                mesh.SetVertices(m_V);
                mesh.SetNormals(m_N);
                mesh.SetUVs(0, m_Uv);
                // Cor de vértice branca: os shaders dos efeitos multiplicam por ela (partículas de malha)
                var colors = new Color[m_V.Count];
                for (int i = 0; i < colors.Length; i++)
                    colors[i] = Color.white;
                mesh.colors = colors;
                mesh.SetTriangles(m_T, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        static readonly Vector3[] k_IcoVerts = BuildIcoVerts();
        static readonly int[] k_IcoTris =
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
        };

        static Vector3[] BuildIcoVerts()
        {
            float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
            var v = new[]
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            };
            for (int i = 0; i < v.Length; i++)
                v[i] = v[i].normalized;
            return v;
        }

        // Esfera facetada de raio 0,5 (80 faces)
        public static Mesh Sphere
        {
            get
            {
                if (s_Sphere)
                    return s_Sphere;
                var b = new Builder();
                for (int i = 0; i < k_IcoTris.Length; i += 3)
                {
                    Vector3 a = k_IcoVerts[k_IcoTris[i]], c1 = k_IcoVerts[k_IcoTris[i + 1]], c2 = k_IcoVerts[k_IcoTris[i + 2]];
                    Vector3 ab = ((a + c1) * 0.5f).normalized, bc = ((c1 + c2) * 0.5f).normalized,
                        ca = ((c2 + a) * 0.5f).normalized;
                    foreach ((Vector3 p, Vector3 q, Vector3 r) in new[] { (a, ab, ca), (ab, c1, bc), (ca, bc, c2), (ab, bc, ca) })
                        b.Tri(p * 0.5f, q * 0.5f, r * 0.5f, Vector3.zero, Sph(p), Sph(q), Sph(r));
                }

                return s_Sphere = b.Build("Esfera");
            }
        }

        static Vector2 Sph(Vector3 p) => new Vector2(Mathf.Atan2(p.z, p.x) / (2f * Mathf.PI) + 0.5f, p.y * 0.5f + 0.5f);

        // Quadrado de 1 m no plano XY, virado para +z (anéis de choque deitados no plano do efeito)
        public static Mesh Quad
        {
            get
            {
                if (s_Quad)
                    return s_Quad;
                var mesh = new Mesh { name = "Fx_Quadrado", hideFlags = HideFlags.DontSave };
                mesh.vertices = new[]
                {
                    new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f),
                    new Vector3(-0.5f, 0.5f, 0f),
                };
                mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
                mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
                mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                mesh.RecalculateBounds();
                return s_Quad = mesh;
            }
        }

        // Tubo aberto (só a parede) de raio 0,5 e 1 m de altura ao longo de +z, base em z = 0: varredura do holograma,
        // coluna de luz; V vai de 0 (base) a 1 (topo)
        public static Mesh Tube
        {
            get
            {
                if (s_Tube)
                    return s_Tube;
                const int segments = 24;
                var verts = new List<Vector3>();
                var uvs = new List<Vector2>();
                var normals = new List<Vector3>();
                var tris = new List<int>();
                for (int i = 0; i <= segments; i++)
                {
                    float a = i * Mathf.PI * 2f / segments;
                    var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                    verts.Add(dir * 0.5f);
                    verts.Add(dir * 0.5f + Vector3.forward);
                    uvs.Add(new Vector2(i / (float)segments * 4f, 0f));
                    uvs.Add(new Vector2(i / (float)segments * 4f, 1f));
                    normals.Add(dir);
                    normals.Add(dir);
                    if (i == segments)
                        continue;
                    int b = i * 2;
                    tris.AddRange(new[] { b, b + 1, b + 3, b, b + 3, b + 2 });
                }

                var mesh = new Mesh { name = "Fx_Tubo", hideFlags = HideFlags.DontSave };
                mesh.SetVertices(verts);
                mesh.SetUVs(0, uvs);
                mesh.SetNormals(normals);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateBounds();
                return s_Tube = mesh;
            }
        }

        // Pedras: icosaedros amassados (3 variações), ~1 m
        public static Mesh[] Rocks
        {
            get
            {
                if (s_Rocks != null && s_Rocks[0])
                    return s_Rocks;
                s_Rocks = new Mesh[3];
                for (int k = 0; k < 3; k++)
                {
                    var random = new System.Random(40 + k);
                    var stretch = new Vector3(1f + (float)random.NextDouble() * 0.4f, 0.7f + (float)random.NextDouble() * 0.3f,
                        0.85f + (float)random.NextDouble() * 0.3f);
                    var verts = new Vector3[12];
                    for (int i = 0; i < 12; i++)
                        verts[i] = Vector3.Scale(k_IcoVerts[i] * (0.38f + (float)random.NextDouble() * 0.16f), stretch);
                    var b = new Builder();
                    for (int i = 0; i < k_IcoTris.Length; i += 3)
                        b.Tri(verts[k_IcoTris[i]], verts[k_IcoTris[i + 1]], verts[k_IcoTris[i + 2]], Vector3.zero);
                    s_Rocks[k] = b.Build("Pedra_" + k);
                }

                return s_Rocks;
            }
        }

        // Cacos de cristal: bipirâmides compridas e tortas de 5 lados (3 variações), ~1 m de comprimento em +y
        public static Mesh[] Shards
        {
            get
            {
                if (s_Shards != null && s_Shards[0])
                    return s_Shards;
                s_Shards = new Mesh[3];
                for (int k = 0; k < 3; k++)
                {
                    var random = new System.Random(70 + k);
                    const int sides = 5;
                    var ring = new Vector3[sides];
                    for (int i = 0; i < sides; i++)
                    {
                        float a = i * Mathf.PI * 2f / sides + (float)random.NextDouble() * 0.3f;
                        float r = 0.13f + (float)random.NextDouble() * 0.07f;
                        ring[i] = new Vector3(Mathf.Cos(a) * r, (float)random.NextDouble() * 0.08f, Mathf.Sin(a) * r);
                    }

                    var top = new Vector3((float)random.NextDouble() * 0.08f, 0.62f, 0f);
                    var bottom = new Vector3(0f, -0.3f, 0f);
                    var center = new Vector3(0f, 0.05f, 0f);
                    var b = new Builder();
                    for (int i = 0; i < sides; i++)
                    {
                        Vector3 p = ring[i], q = ring[(i + 1) % sides];
                        b.Tri(p, q, top, center, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 2f));
                        b.Tri(p, q, bottom, center, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, -1f));
                    }

                    s_Shards[k] = b.Build("Caco_" + k);
                }

                return s_Shards;
            }
        }

        // ---------- Disco de Caça ----------

        const int k_DiscSegments = 32;
        const float k_RimIn = 0.3f, k_RimOut = 0.42f, k_RimEdge = 0.46f, k_RimHalf = 0.028f;

        // Metal do disco, deitado no plano XZ (eixo Y), ~1,1 m de ponta a ponta: aro chanfrado, quatro lâminas curvas
        // para fora, três raios e o cubo com a ponta
        public static Mesh DiscMetal
        {
            get
            {
                if (s_DiscMetal)
                    return s_DiscMetal;
                var b = new Builder();
                // Aro: perfil (raio, altura) girado; as faces de cima e de baixo e o chanfro da borda
                (float r, float y)[] profile =
                {
                    (k_RimIn, k_RimHalf), (k_RimOut, k_RimHalf), (k_RimEdge, 0f), (k_RimOut, -k_RimHalf),
                    (k_RimIn, -k_RimHalf), (k_RimIn, k_RimHalf),
                };
                for (int s = 0; s < k_DiscSegments; s++)
                {
                    float a0 = s * Mathf.PI * 2f / k_DiscSegments, a1 = (s + 1) * Mathf.PI * 2f / k_DiscSegments;
                    float u0 = s / (float)k_DiscSegments * 4f, u1 = (s + 1) / (float)k_DiscSegments * 4f;
                    for (int p = 0; p + 1 < profile.Length; p++)
                    {
                        Vector3 A = Lathe(profile[p], a0), B = Lathe(profile[p], a1);
                        Vector3 C = Lathe(profile[p + 1], a1), D = Lathe(profile[p + 1], a0);
                        // Referência de dentro: o meio da seção do aro
                        Vector3 inside = Lathe(((k_RimIn + k_RimOut) * 0.5f, 0f), (a0 + a1) * 0.5f);
                        float v0 = p / (profile.Length - 1f), v1 = (p + 1) / (profile.Length - 1f);
                        b.Quad(A, B, C, D, inside, new Vector2(u0, v0), new Vector2(u1, v0), new Vector2(u1, v1),
                            new Vector2(u0, v1));
                    }
                }

                // Lâminas: quatro dentes curvos que saem do aro, varridos para trás (o disco gira no sentido anti-horário)
                for (int k = 0; k < 4; k++)
                {
                    float a = k * Mathf.PI * 0.5f;
                    Vector3 root0 = Polar(k_RimOut - 0.02f, a - 0.32f), root1 = Polar(k_RimOut - 0.02f, a + 0.05f);
                    Vector3 tip = Polar(0.58f, a - 0.42f);
                    Vector3 mid = Polar(0.5f, a - 0.12f);
                    Blade(b, root0, mid, tip, root1, 0.016f);
                }

                // Três raios do aro ao cubo
                for (int k = 0; k < 3; k++)
                {
                    float a = k * Mathf.PI * 2f / 3f + 0.4f;
                    Box(b, Polar(0.17f, a), Polar(k_RimIn + 0.01f, a), 0.045f, 0.02f);
                }

                // Cubo: tambor baixo com uma ponta cônica dos dois lados
                const int hub = 10;
                for (int s = 0; s < hub; s++)
                {
                    float a0 = s * Mathf.PI * 2f / hub, a1 = (s + 1) * Mathf.PI * 2f / hub;
                    Vector3 p0 = Polar(0.15f, a0), p1 = Polar(0.15f, a1);
                    Vector3 up = Vector3.up * 0.04f;
                    b.Quad(p0 + up, p1 + up, p1 - up, p0 - up, Vector3.zero, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                    b.Tri(p0 + up, p1 + up, Vector3.up * 0.1f, Vector3.zero);
                    b.Tri(p0 - up, p1 - up, Vector3.down * 0.1f, Vector3.zero);
                }

                return s_DiscMetal = b.Build("Disco_Metal");
            }
        }

        // Anel de energia entre o cubo e o aro (aditivo, à parte) e as pontas acesas das lâminas
        public static Mesh DiscGlow
        {
            get
            {
                if (s_DiscGlow)
                    return s_DiscGlow;
                var b = new Builder();
                const float inner = 0.2f, outer = 0.285f;
                for (int s = 0; s < k_DiscSegments; s++)
                {
                    float a0 = s * Mathf.PI * 2f / k_DiscSegments, a1 = (s + 1) * Mathf.PI * 2f / k_DiscSegments;
                    foreach (float side in new[] { 1f, -1f })
                    {
                        Vector3 h = Vector3.up * (0.006f * side);
                        b.Quad(Polar(inner, a0) + h, Polar(outer, a0) + h, Polar(outer, a1) + h, Polar(inner, a1) + h,
                            -Vector3.up * side, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                            new Vector2(0.5f, 0.5f));
                    }
                }

                return s_DiscGlow = b.Build("Disco_Brilho");
            }
        }

        static Vector3 Lathe((float r, float y) p, float a) => new Vector3(Mathf.Cos(a) * p.r, p.y, Mathf.Sin(a) * p.r);

        static Vector3 Polar(float r, float a) => new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);

        // Lâmina chata de espessura 2·half: contorno a-b-c-d no plano XZ
        static void Blade(Builder b, Vector3 a, Vector3 m, Vector3 tip, Vector3 d, float half)
        {
            Vector3 h = Vector3.up * half;
            Vector3 center = (a + m + tip + d) / 4f;
            Vector3[] outline = { a, m, tip, d };
            b.Tri(a + h, m + h, tip + h, center - h * 4f);
            b.Tri(a + h, tip + h, d + h, center - h * 4f);
            b.Tri(a - h, m - h, tip - h, center + h * 4f);
            b.Tri(a - h, tip - h, d - h, center + h * 4f);
            for (int i = 0; i < outline.Length; i++)
            {
                Vector3 p = outline[i], q = outline[(i + 1) % outline.Length];
                b.Quad(p + h, q + h, q - h, p - h, center, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0.2f),
                    new Vector2(0f, 0.2f));
            }
        }

        // Barra de 'from' a 'to' (largura w, meia altura h)
        static void Box(Builder b, Vector3 from, Vector3 to, float w, float h)
        {
            Vector3 along = (to - from).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, along) * (w * 0.5f);
            Vector3 up = Vector3.up * h;
            Vector3 center = (from + to) * 0.5f;
            Vector3[] c =
            {
                from - side - up, from + side - up, from + side + up, from - side + up,
                to - side - up, to + side - up, to + side + up, to - side + up,
            };
            int[][] faces = { new[] { 0, 1, 2, 3 }, new[] { 4, 5, 6, 7 }, new[] { 0, 1, 5, 4 }, new[] { 3, 2, 6, 7 }, new[] { 0, 3, 7, 4 }, new[] { 1, 2, 6, 5 } };
            foreach (int[] f in faces)
                b.Quad(c[f[0]], c[f[1]], c[f[2]], c[f[3]], center, new Vector2(0f, 0f), new Vector2(1f, 0f),
                    new Vector2(1f, 0.3f), new Vector2(0f, 0.3f));
        }
    }
}
