using System.Collections.Generic;
using UnityEngine;

namespace Icaro
{
    // Montador de malhas da cutscene da cápsula (interior e cenário de fora), tudo em código. Cada peça é somada às
    // listas e ToMesh fecha a malha. A ordem dos vértices de cada triângulo é acertada pela normal pedida, então as
    // peças nunca saem viradas do avesso. UV em metros nas caixas e na parede (a textura repete pela medida), de 0 a 1
    // nos discos e quads.
    public sealed class PodMeshKit
    {
        readonly List<Vector3> m_Vertices = new List<Vector3>();
        readonly List<Vector3> m_Normals = new List<Vector3>();
        readonly List<Vector2> m_Uvs = new List<Vector2>();
        readonly List<int> m_Triangles = new List<int>();

        public int VertexCount => m_Vertices.Count;

        int Add(Vector3 position, Vector3 normal, Vector2 uv)
        {
            m_Vertices.Add(position);
            m_Normals.Add(normal);
            m_Uvs.Add(uv);
            return m_Vertices.Count - 1;
        }

        // Triângulo com a frente para o lado da normal dos vértices
        void Tri(int a, int b, int c)
        {
            Vector3 face = Vector3.Cross(m_Vertices[b] - m_Vertices[a], m_Vertices[c] - m_Vertices[a]);
            Vector3 wanted = m_Normals[a] + m_Normals[b] + m_Normals[c];
            if (Vector3.Dot(face, wanted) < 0f)
                (b, c) = (c, b);
            m_Triangles.Add(a);
            m_Triangles.Add(b);
            m_Triangles.Add(c);
        }

        // Quadrilátero a-b-c-d (em volta), com a normal dada; UV de 0 a 1 (a = 0,0; b = 1,0; c = 1,1; d = 0,1)
        // multiplicada por uvScale
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Vector2 uvScale)
        {
            int i = Add(a, normal, Vector2.zero);
            Add(b, normal, new Vector2(uvScale.x, 0f));
            Add(c, normal, uvScale);
            Add(d, normal, new Vector2(0f, uvScale.y));
            Tri(i, i + 1, i + 2);
            Tri(i, i + 2, i + 3);
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal) => Quad(a, b, c, d, normal, Vector2.one);

        // Caixa com o centro, o tamanho e o giro dados; UV em metros em cada face
        public void Box(Vector3 center, Vector3 size, Quaternion rotation)
        {
            Vector3 h = size * 0.5f;
            Vector3 x = rotation * Vector3.right, y = rotation * Vector3.up, z = rotation * Vector3.forward;
            Face(center + x * h.x, z * h.z, y * h.y, x, new Vector2(size.z, size.y));
            Face(center - x * h.x, -z * h.z, y * h.y, -x, new Vector2(size.z, size.y));
            Face(center + y * h.y, x * h.x, z * h.z, y, new Vector2(size.x, size.z));
            Face(center - y * h.y, x * h.x, -z * h.z, -y, new Vector2(size.x, size.z));
            Face(center + z * h.z, -x * h.x, y * h.y, z, new Vector2(size.x, size.y));
            Face(center - z * h.z, x * h.x, y * h.y, -z, new Vector2(size.x, size.y));
        }

        public void Box(Vector3 center, Vector3 size) => Box(center, size, Quaternion.identity);

        void Face(Vector3 center, Vector3 right, Vector3 up, Vector3 normal, Vector2 uvScale) =>
            Quad(center - right - up, center + right - up, center + right + up, center - right + up, normal, uvScale);

        // Cilindro de a até b (normais lisas em volta), com tampas opcionais
        public void Cylinder(Vector3 a, Vector3 b, float radius, int sides, bool caps = true)
        {
            Vector3 axis = (b - a).normalized;
            Vector3 side = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Vector3 other = Vector3.Cross(axis, side);
            float length = Vector3.Distance(a, b);
            int first = m_Vertices.Count;
            for (int i = 0; i <= sides; i++)
            {
                float angle = i / (float)sides * Mathf.PI * 2f;
                Vector3 n = side * Mathf.Cos(angle) + other * Mathf.Sin(angle);
                float u = i / (float)sides * radius * Mathf.PI * 2f;
                Add(a + n * radius, n, new Vector2(u, 0f));
                Add(b + n * radius, n, new Vector2(u, length));
            }

            for (int i = 0; i < sides; i++)
            {
                int k = first + i * 2;
                Tri(k, k + 1, k + 3);
                Tri(k, k + 3, k + 2);
            }

            if (!caps)
                return;
            Cap(a, -axis, side, other, radius, sides);
            Cap(b, axis, side, other, radius, sides);
        }

        void Cap(Vector3 center, Vector3 normal, Vector3 side, Vector3 other, float radius, int sides)
        {
            int c = Add(center, normal, new Vector2(0.5f, 0.5f));
            for (int i = 0; i <= sides; i++)
            {
                float angle = i / (float)sides * Mathf.PI * 2f;
                Vector2 p = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Add(center + (side * p.x + other * p.y) * radius, normal, p * 0.5f + new Vector2(0.5f, 0.5f));
            }

            for (int i = 0; i < sides; i++)
                Tri(c, c + 1 + i, c + 2 + i);
        }

        // Tubo que passa pelos pontos dados (cabos e canos com curva)
        public void Tube(IList<Vector3> points, float radius, int sides)
        {
            for (int i = 0; i + 1 < points.Count; i++)
                Cylinder(points[i], points[i + 1], radius, sides, i == 0 || i + 2 == points.Count);
        }

        // Disco de frente para a normal, UV de 0 a 1 com o centro em 0,5 (o vidro da janela)
        public void Disc(Vector3 center, Vector3 normal, Vector3 up, float radius, int sides)
        {
            Vector3 right = Vector3.Cross(up, normal).normalized;
            up = Vector3.Cross(normal, right).normalized;
            Cap(center, normal, right, up, radius, sides);
        }

        // Peça torneada em volta do eixo Z (a moldura da janela): perfil em (raio, z), com a normal de cada trecho
        // apontando para longe do ponto de dentro dado
        public void Lathe(Vector3 center, IList<Vector2> profile, Vector2 inside, int sides)
        {
            for (int s = 0; s + 1 < profile.Count; s++)
            {
                Vector2 p = profile[s], q = profile[s + 1];
                Vector2 dir = (q - p).normalized;
                var n2 = new Vector2(dir.y, -dir.x);
                if (Vector2.Dot(n2, (p + q) * 0.5f - inside) < 0f)
                    n2 = -n2;
                float length = Vector2.Distance(p, q);
                int first = m_Vertices.Count;
                for (int i = 0; i <= sides; i++)
                {
                    float angle = i / (float)sides * Mathf.PI * 2f;
                    var radial = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                    Vector3 normal = radial * n2.x + Vector3.forward * n2.y;
                    float u = i / (float)sides * Mathf.PI * 2f * Mathf.Max(p.x, q.x);
                    Add(center + radial * p.x + Vector3.forward * p.y, normal, new Vector2(u, 0f));
                    Add(center + radial * q.x + Vector3.forward * q.y, normal, new Vector2(u, length));
                }

                for (int i = 0; i < sides; i++)
                {
                    int k = first + i * 2;
                    Tri(k, k + 1, k + 3);
                    Tri(k, k + 3, k + 2);
                }
            }
        }

        // Parede no plano z, de frente para -Z, com um furo redondo: do círculo até a borda do retângulo. UV em metros.
        public void HoleWall(Vector2 min, Vector2 max, Vector2 hole, float radius, float z, int sides)
        {
            Vector3 normal = Vector3.back;
            int first = m_Vertices.Count;
            for (int i = 0; i <= sides; i++)
            {
                float angle = i / (float)sides * Mathf.PI * 2f;
                var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 inner = hole + dir * radius;
                // onde o raio que sai do furo bate na borda do retângulo
                float tx = dir.x > 1e-5f ? (max.x - hole.x) / dir.x : dir.x < -1e-5f ? (min.x - hole.x) / dir.x : float.MaxValue;
                float ty = dir.y > 1e-5f ? (max.y - hole.y) / dir.y : dir.y < -1e-5f ? (min.y - hole.y) / dir.y : float.MaxValue;
                Vector2 outer = hole + dir * Mathf.Min(tx, ty);
                Add(new Vector3(inner.x, inner.y, z), normal, inner);
                Add(new Vector3(outer.x, outer.y, z), normal, outer);
            }

            for (int i = 0; i < sides; i++)
            {
                int k = first + i * 2;
                Tri(k, k + 1, k + 3);
                Tri(k, k + 3, k + 2);
            }

            // os quatro cantos, que ficam entre dois raios
            Corner(first, sides, new Vector2(max.x, max.y), z, normal);
            Corner(first, sides, new Vector2(min.x, max.y), z, normal);
            Corner(first, sides, new Vector2(min.x, min.y), z, normal);
            Corner(first, sides, new Vector2(max.x, min.y), z, normal);
        }

        void Corner(int first, int sides, Vector2 corner, float z, Vector3 normal)
        {
            for (int i = 0; i < sides; i++)
            {
                Vector3 a = m_Vertices[first + i * 2 + 1], b = m_Vertices[first + i * 2 + 3];
                bool edgeA = Mathf.Abs(a.x - corner.x) < 1e-4f || Mathf.Abs(a.y - corner.y) < 1e-4f;
                bool edgeB = Mathf.Abs(b.x - corner.x) < 1e-4f || Mathf.Abs(b.y - corner.y) < 1e-4f;
                bool sameEdge = Mathf.Abs(a.x - b.x) < 1e-4f || Mathf.Abs(a.y - b.y) < 1e-4f;
                if (!edgeA || !edgeB || sameEdge)
                    continue;
                int c = Add(new Vector3(corner.x, corner.y, z), normal, corner);
                Tri(first + i * 2 + 1, first + i * 2 + 3, c);
                return;
            }
        }

        // Esfera (normais para fora; UV por longitude e latitude)
        public void Sphere(Vector3 center, float radius, int longitude, int latitude)
        {
            int first = m_Vertices.Count;
            for (int y = 0; y <= latitude; y++)
            {
                float v = y / (float)latitude;
                float polar = v * Mathf.PI;
                for (int x = 0; x <= longitude; x++)
                {
                    float u = x / (float)longitude;
                    float around = u * Mathf.PI * 2f;
                    var n = new Vector3(Mathf.Sin(polar) * Mathf.Cos(around), Mathf.Cos(polar), Mathf.Sin(polar) * Mathf.Sin(around));
                    Add(center + n * radius, n, new Vector2(u, 1f - v));
                }
            }

            int row = longitude + 1;
            for (int y = 0; y < latitude; y++)
            {
                for (int x = 0; x < longitude; x++)
                {
                    int k = first + y * row + x;
                    if (y > 0)
                        Tri(k, k + 1, k + row + 1);
                    if (y < latitude - 1)
                        Tri(k, k + row + 1, k + row);
                }
            }
        }

        // Plano horizontal em grade (normal para cima), de -half a +half em X e Z: o chão e o mar de nuvens, divididos
        // para a posição interpolada não perder precisão em triângulos gigantes
        public void Grid(float half, int cells)
        {
            int first = m_Vertices.Count;
            for (int z = 0; z <= cells; z++)
            {
                for (int x = 0; x <= cells; x++)
                {
                    var p = new Vector3(Mathf.Lerp(-half, half, x / (float)cells), 0f, Mathf.Lerp(-half, half, z / (float)cells));
                    Add(p, Vector3.up, new Vector2(x / (float)cells, z / (float)cells));
                }
            }

            int row = cells + 1;
            for (int z = 0; z < cells; z++)
            {
                for (int x = 0; x < cells; x++)
                {
                    int k = first + z * row + x;
                    Tri(k, k + row, k + row + 1);
                    Tri(k, k + row + 1, k + 1);
                }
            }
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            if (m_Vertices.Count > 65000)
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(m_Vertices);
            mesh.SetNormals(m_Normals);
            mesh.SetUVs(0, m_Uvs);
            mesh.SetTriangles(m_Triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
