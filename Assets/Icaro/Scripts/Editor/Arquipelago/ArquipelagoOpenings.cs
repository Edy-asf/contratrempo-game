using System.Collections.Generic;
using UnityEngine;
using MeshData = Icaro.EditorTools.GridSceneKit.MeshData;
using Paint = Icaro.EditorTools.GridTextureKit.Paint;

namespace Icaro.EditorTools
{
    // Portas e janelas de verdade no Arquipélago (pedido do usuário em 2026-11-17: os blocos pretos no lugar das portas,
    // janelas e alçapões ficavam estranhos). Um atlas em pixel art (16 px/m) com porta de tábuas, porta de almofadas,
    // janela de vidraças, venezianas fechadas, alçapão e grade de bueiro; cada vão recebe um quadrilátero com a região
    // certa do atlas (na camada Openings da RuinMesh, objeto "Portas_Janelas"). A variação (que porta, vidro ou
    // veneziana) sai da posição, sem gastar sorteios do gerador.
    public static partial class ArquipelagoBuilder
    {
        enum OpeningKind { PlankDoor, PanelDoor, Window, Shutters, Trapdoor, Grate }

        const int k_OpeningAtlas = 64;

        // Região de cada peça no atlas, em pixels (y para cima)
        static RectInt OpeningRegion(OpeningKind kind)
        {
            switch (kind)
            {
                case OpeningKind.PlankDoor: return new RectInt(0, 0, 16, 32);
                case OpeningKind.PanelDoor: return new RectInt(16, 0, 16, 32);
                case OpeningKind.Window: return new RectInt(32, 0, 16, 24);
                case OpeningKind.Shutters: return new RectInt(48, 0, 16, 24);
                case OpeningKind.Trapdoor: return new RectInt(0, 32, 16, 16);
                default: return new RectInt(16, 32, 16, 16);
            }
        }

        static float OpeningHash(Vector3 p)
        {
            float h = Mathf.Sin(p.x * 12.9898f + p.y * 4.1414f + p.z * 78.233f) * 43758.5453f;
            return h - Mathf.Floor(h);
        }

        static OpeningKind DoorKind(Vector3 p) => OpeningHash(p) < 0.55f ? OpeningKind.PlankDoor : OpeningKind.PanelDoor;

        static OpeningKind WindowKind(Vector3 p) => OpeningHash(p + Vector3.one * 3.7f) < 0.68f
            ? OpeningKind.Window
            : OpeningKind.Shutters;

        // Quadrilátero w x h virado para 'normal', com 'up' para cima da imagem; 'flip' espelha (a segunda folha de uma
        // porta dupla)
        static void OpeningQuad(MeshData mesh, Vector3 center, Vector3 normal, Vector3 up, float w, float h,
            OpeningKind kind, bool flip = false)
        {
            normal.Normalize();
            up = Vector3.ProjectOnPlane(up, normal).normalized;
            Vector3 right = Vector3.Cross(normal, up);   // a direita de quem olha de frente
            RectInt r = OpeningRegion(kind);
            const float inset = 0.25f;
            float u0 = (r.x + inset) / k_OpeningAtlas, u1 = (r.xMax - inset) / k_OpeningAtlas;
            float v0 = (r.y + inset) / k_OpeningAtlas, v1 = (r.yMax - inset) / k_OpeningAtlas;
            if (flip)
                (u0, u1) = (u1, u0);
            Vector3 hw = right * (w * 0.5f), hh = up * (h * 0.5f);
            int start = mesh.Vertices.Count;
            mesh.Vertices.Add(center - hw - hh);
            mesh.Vertices.Add(center - hw + hh);
            mesh.Vertices.Add(center + hw + hh);
            mesh.Vertices.Add(center + hw - hh);
            mesh.Uvs.Add(new Vector2(u0, v0));
            mesh.Uvs.Add(new Vector2(u0, v1));
            mesh.Uvs.Add(new Vector2(u1, v1));
            mesh.Uvs.Add(new Vector2(u1, v0));
            for (int i = 0; i < 4; i++)
                mesh.Normals.Add(normal);
            mesh.Triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
        }

        // Porta (uma folha, ou duas acima de 1,6 m de largura) ou janela num vão w x h
        static void FillOpening(MeshData mesh, Vector3 center, Vector3 normal, Vector3 up, float w, float h, bool door)
        {
            if (!door)
            {
                OpeningQuad(mesh, center, normal, up, w, h, WindowKind(center));
                return;
            }

            OpeningKind kind = DoorKind(center);
            if (w <= 1.6f)
            {
                OpeningQuad(mesh, center, normal, up, w, h, kind);
                return;
            }

            Vector3 right = Vector3.Cross(normal.normalized, Vector3.ProjectOnPlane(up, normal).normalized);
            OpeningQuad(mesh, center - right * (w * 0.25f), normal, up, w * 0.5f, h, kind);
            OpeningQuad(mesh, center + right * (w * 0.25f), normal, up, w * 0.5f, h, kind, true);
        }

        // Janela ou porta numa face lisa feita em código: moldura de pedra (ombreiras, verga e, na janela, o peitoril)
        // saindo da face e a folha ou as vidraças 4 cm à frente dela. Porta a partir de 1,9 m de altura. Sem moldura
        // ('frame' falso), só a folha (onde a moldura bateria em degraus, como no farol).
        static void Opening(RuinMesh mesh, Vector3 faceCenter, Vector3 outward, Vector2 size, bool frame = true)
        {
            outward.Normalize();
            Quaternion rotation = Quaternion.LookRotation(outward, Vector3.up);
            bool door = size.y >= 1.9f;
            FillOpening(mesh.Openings, faceCenter + outward * 0.04f, outward, Vector3.up, size.x, size.y, door);
            if (!frame)
                return;
            Vector3 right = rotation * Vector3.right, up = Vector3.up;
            const float jamb = 0.18f, depth = 0.16f;
            foreach (float s in new[] { -1f, 1f })
                BlockMesh.ChamferBox(mesh.Pick(), faceCenter + right * (s * (size.x + jamb) * 0.5f) + outward * (depth * 0.5f),
                    new Vector3(jamb, size.y + (door ? 0.1f : 0.04f), depth), rotation, 0.02f);
            BlockMesh.ChamferBox(mesh.Pick(), faceCenter + up * ((size.y + 0.2f) * 0.5f) + outward * (depth * 0.5f + 0.01f),
                new Vector3(size.x + jamb * 2f + 0.08f, 0.2f, depth + 0.02f), rotation, 0.03f);
            if (!door)
                BlockMesh.ChamferBox(mesh.Pick(), faceCenter - up * ((size.y + 0.12f) * 0.5f) + outward * 0.13f,
                    new Vector3(size.x + jamb * 2f + 0.1f, 0.12f, 0.26f), rotation, 0.02f);
        }

        // Boca escura de verdade (gruta, rosto na sombra do capuz): caixa rasa 3 cm à frente da face
        static void DarkOpening(RuinMesh mesh, Vector3 faceCenter, Vector3 outward, Vector2 size)
        {
            outward.Normalize();
            Quaternion rotation = Quaternion.LookRotation(outward, Vector3.up);
            BlockMesh.Box(mesh.Dark, faceCenter + outward * 0.03f, new Vector3(size.x, size.y, 0.06f), rotation);
        }

        // Alçapão de tábuas ou grade de bueiro deitada no chão (2 cm acima dele)
        static void FloorOpening(RuinMesh mesh, Vector3 center, Quaternion rotation, Vector2 size, bool grate)
        {
            Vector3 up = rotation * Vector3.up;
            OpeningQuad(mesh.Openings, center + up * 0.02f, up, rotation * Vector3.forward, size.x, size.y,
                grate ? OpeningKind.Grate : OpeningKind.Trapdoor);
        }

        // Vãos dos modelos do Blender (MAT_Vao): cada retângulo em pé de tamanho de porta ou janela (o fundo do vão,
        // atrás da parede) vira porta (a partir de 2,2 m de altura) ou janela; o resto (mostradores, chaminés, o oco
        // das torres) continua escuro
        static void AddModelOpenings(RuinMesh mesh, List<Vector3> positions, List<Vector3> normals, List<int> triangles,
            Vector3 modelUp)
        {
            // Grupos de triângulos ligados pela posição dos vértices
            var key = new Dictionary<Vector3Int, int>();
            var parent = new int[positions.Count];
            for (int i = 0; i < parent.Length; i++)
                parent[i] = i;
            int Find(int i)
            {
                while (parent[i] != i)
                    i = parent[i] = parent[parent[i]];
                return i;
            }

            for (int i = 0; i < positions.Count; i++)
            {
                Vector3 p = positions[i];
                var k = new Vector3Int(Mathf.RoundToInt(p.x * 200f), Mathf.RoundToInt(p.y * 200f), Mathf.RoundToInt(p.z * 200f));
                if (key.TryGetValue(k, out int other))
                    parent[Find(i)] = Find(other);
                else
                    key[k] = i;
            }

            for (int t = 0; t < triangles.Count; t += 3)
            {
                parent[Find(triangles[t + 1])] = Find(triangles[t]);
                parent[Find(triangles[t + 2])] = Find(triangles[t]);
            }

            var groups = new Dictionary<int, List<int>>();
            for (int t = 0; t < triangles.Count; t += 3)
            {
                int g = Find(triangles[t]);
                if (!groups.TryGetValue(g, out List<int> list))
                    groups[g] = list = new List<int>();
                list.Add(t);
            }

            foreach (List<int> group in groups.Values)
            {
                var corners = new List<Vector3>();
                Vector3 normal = Vector3.zero;
                foreach (int t in group)
                    for (int c = 0; c < 3; c++)
                    {
                        int index = triangles[t + c];
                        normal += normals[index];
                        Vector3 p = positions[index];
                        if (!corners.Exists(q => (q - p).sqrMagnitude < 1e-4f))
                            corners.Add(p);
                    }

                bool converted = false;
                if (group.Count == 2 && corners.Count == 4 && normal.sqrMagnitude > 1e-6f)
                {
                    normal.Normalize();
                    Vector3 up = Vector3.ProjectOnPlane(modelUp, normal).normalized;
                    if (Mathf.Abs(Vector3.Dot(normal, modelUp)) < 0.3f && up.sqrMagnitude > 0.5f)
                    {
                        Vector3 right = Vector3.Cross(normal, up);
                        Vector3 center = Vector3.zero;
                        foreach (Vector3 p in corners)
                            center += p;
                        center /= 4f;
                        float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
                        foreach (Vector3 p in corners)
                        {
                            float x = Vector3.Dot(p - center, right), y = Vector3.Dot(p - center, up);
                            minX = Mathf.Min(minX, x);
                            maxX = Mathf.Max(maxX, x);
                            minY = Mathf.Min(minY, y);
                            maxY = Mathf.Max(maxY, y);
                        }

                        float w = maxX - minX, h = maxY - minY;
                        if (w > 0.3f && w < 4.5f && h > 0.5f && h < 6f)
                        {
                            Vector3 middle = center + right * ((minX + maxX) * 0.5f) + up * ((minY + maxY) * 0.5f);
                            FillOpening(mesh.Openings, middle, normal, up, w, h, h >= 2.2f);
                            converted = true;
                        }
                    }
                }

                if (converted)
                    continue;
                MeshData dark = mesh.Dark;
                var map = new Dictionary<int, int>();
                foreach (int t in group)
                    for (int c = 0; c < 3; c++)
                    {
                        int index = triangles[t + c];
                        if (!map.TryGetValue(index, out int mapped))
                        {
                            mapped = dark.Vertices.Count;
                            dark.Vertices.Add(positions[index]);
                            dark.Normals.Add(normals[index]);
                            dark.Uvs.Add(Vector2.zero);
                            map[index] = mapped;
                        }

                        dark.Triangles.Add(mapped);
                    }
            }
        }

        // ---------- atlas (64 x 64 px) ----------

        static readonly Color k_Wood = new Color(0.25f, 0.19f, 0.14f);
        static readonly Color k_WoodDark = new Color(0.13f, 0.1f, 0.08f);
        static readonly Color k_WoodLight = new Color(0.36f, 0.28f, 0.2f);
        static readonly Color k_Iron = new Color(0.11f, 0.12f, 0.13f);
        static readonly Color k_IronLight = new Color(0.24f, 0.25f, 0.26f);
        static readonly Color k_Rust = new Color(0.33f, 0.18f, 0.1f);
        static readonly Color k_Glass = new Color(0.07f, 0.17f, 0.19f);
        static readonly Color k_GlassLight = new Color(0.34f, 0.55f, 0.56f);
        static readonly Color k_GlassDeep = new Color(0.03f, 0.08f, 0.1f);
        static readonly Color k_Algae = new Color(0.12f, 0.3f, 0.26f);

        internal static Paint PaintOpenings()
        {
            var p = new Paint(k_OpeningAtlas, k_OpeningAtlas, 4242, k_WoodDark, false);
            PaintPlankDoor(p, OpeningRegion(OpeningKind.PlankDoor));
            PaintPanelDoor(p, OpeningRegion(OpeningKind.PanelDoor));
            PaintWindow(p, OpeningRegion(OpeningKind.Window));
            PaintShutters(p, OpeningRegion(OpeningKind.Shutters));
            PaintTrapdoor(p, OpeningRegion(OpeningKind.Trapdoor));
            PaintGrate(p, OpeningRegion(OpeningKind.Grate));
            return p;
        }

        // Madeira com veio vertical: tábuas de 'plank' px separadas por uma junta escura
        static void Planks(Paint p, RectInt r, int plank, bool vertical)
        {
            for (int y = r.y; y < r.yMax; y++)
            for (int x = r.x; x < r.xMax; x++)
            {
                int along = vertical ? x - r.x : y - r.y;
                int board = along / plank;
                bool seam = along % plank == plank - 1;
                bool edge = along % plank == 0;
                Color c = seam ? k_WoodDark : edge ? k_WoodLight : k_Wood * (board % 2 == 0 ? 1f : 0.9f);
                if (!seam && p.Next < 0.12f)
                    c *= 0.82f;   // veio
                p.Set(x, y, p.Vary(c, 0.05f));
            }
        }

        static void Frame(Paint p, RectInt r, Color c)
        {
            for (int x = r.x; x < r.xMax; x++)
            {
                p.Set(x, r.y, p.Vary(c, 0.04f));
                p.Set(x, r.yMax - 1, p.Vary(c, 0.04f));
            }

            for (int y = r.y; y < r.yMax; y++)
            {
                p.Set(r.x, y, p.Vary(c, 0.04f));
                p.Set(r.xMax - 1, y, p.Vary(c, 0.04f));
            }
        }

        // Pé encharcado: algas e madeira escura nas últimas fileiras
        static void WetFoot(Paint p, RectInt r, int rows)
        {
            for (int y = r.y; y < r.y + rows; y++)
            for (int x = r.x; x < r.xMax; x++)
                if (p.Next < 0.55f - (y - r.y) * 0.15f)
                    p.Set(x, y, p.Vary(p.Next < 0.5f ? k_Algae : k_WoodDark, 0.08f));
        }

        static void PaintPlankDoor(Paint p, RectInt r)
        {
            Planks(p, r, 4, true);
            // Duas cintas de ferro com cravos e as dobradiças compridas
            foreach (int band in new[] { r.y + 6, r.y + 24 })
                for (int x = r.x + 1; x < r.xMax - 1; x++)
                {
                    p.Set(x, band, p.Vary(p.Next < 0.2f ? k_Rust : k_Iron, 0.05f));
                    p.Set(x, band + 1, p.Vary(k_Iron * 0.8f, 0.05f));
                    if ((x - r.x) % 4 == 2)
                        p.Set(x, band + 1, k_IronLight);
                }

            // Argola
            int cx = r.x + 11, cy = r.y + 15;
            foreach (Vector2Int d in new[] { new Vector2Int(0, 1), new Vector2Int(-1, 0), new Vector2Int(1, 0),
                         new Vector2Int(0, -1), new Vector2Int(-1, -1), new Vector2Int(1, -1) })
                p.Set(cx + d.x, cy + d.y - 1, k_IronLight);
            p.Set(cx, cy, k_Iron);
            Frame(p, r, k_WoodDark);
            WetFoot(p, r, 3);
        }

        static void PaintPanelDoor(Paint p, RectInt r)
        {
            Planks(p, r, 16, true);
            // Quatro almofadas rebaixadas: borda clara em cima e à esquerda, escura embaixo e à direita
            foreach (RectInt panel in new[]
                     {
                         new RectInt(r.x + 3, r.y + 4, 4, 10), new RectInt(r.x + 9, r.y + 4, 4, 10),
                         new RectInt(r.x + 3, r.y + 17, 4, 11), new RectInt(r.x + 9, r.y + 17, 4, 11),
                     })
            {
                for (int y = panel.y; y < panel.yMax; y++)
                for (int x = panel.x; x < panel.xMax; x++)
                {
                    bool top = y == panel.yMax - 1, left = x == panel.x;
                    bool bottom = y == panel.y, rightEdge = x == panel.xMax - 1;
                    Color c = top || left ? k_WoodLight : bottom || rightEdge ? k_WoodDark : k_Wood * 0.85f;
                    p.Set(x, y, p.Vary(c, 0.05f));
                }
            }

            // Maçaneta de ferro e espelho
            p.Set(r.x + 13, r.y + 15, k_IronLight);
            p.Set(r.x + 13, r.y + 16, k_Iron);
            p.Set(r.x + 13, r.y + 14, k_Iron);
            Frame(p, r, k_WoodDark);
            WetFoot(p, r, 2);
        }

        static void PaintWindow(Paint p, RectInt r)
        {
            // Vidro com reflexo em diagonal; caixilho de madeira, um montante e duas travessas
            for (int y = r.y; y < r.yMax; y++)
            for (int x = r.x; x < r.xMax; x++)
            {
                int lx = x - r.x, ly = y - r.y;
                bool streak = (lx + ly) % 9 == 0 || (lx + ly) % 9 == 1 && p.Next < 0.5f;
                Color c = streak ? Color.Lerp(k_Glass, k_GlassLight, 0.6f) : ly > 16 ? k_Glass * 1.12f : k_Glass;
                p.Set(x, y, p.Vary(c, 0.05f));
            }

            // Uma vidraça quebrada (escura, com os cacos na beira)
            for (int y = r.y + 2; y < r.y + 7; y++)
            for (int x = r.x + 9; x < r.x + 14; x++)
                if (!(x == r.x + 9 && y == r.y + 6) && !(x == r.x + 13 && y == r.y + 2))
                    p.Set(x, y, p.Vary(k_GlassDeep, 0.1f));
            p.Set(r.x + 10, r.y + 6, k_GlassLight);
            p.Set(r.x + 13, r.y + 4, k_GlassLight);

            for (int y = r.y; y < r.yMax; y++)
            {
                p.Set(r.x + 7, y, p.Vary(k_Wood, 0.05f));
                p.Set(r.x + 8, y, p.Vary(k_WoodDark, 0.05f));
            }

            foreach (int t in new[] { r.y + 8, r.y + 16 })
                for (int x = r.x; x < r.xMax; x++)
                    p.Set(x, t, p.Vary(k_Wood, 0.05f));
            Frame(p, r, k_WoodLight * 0.9f);
            for (int x = r.x; x < r.xMax; x++)
                p.Set(x, r.y + 1, p.Vary(k_WoodDark, 0.05f));
        }

        static void PaintShutters(Paint p, RectInt r)
        {
            // Duas folhas de venezianas fechadas: palhetas de 2 px (luz em cima, sombra embaixo)
            for (int y = r.y; y < r.yMax; y++)
            for (int x = r.x; x < r.xMax; x++)
            {
                int ly = y - r.y;
                Color c = ly % 2 == 0 ? k_WoodDark * 1.2f : k_WoodLight * 0.95f;
                p.Set(x, y, p.Vary(c, 0.06f));
            }

            foreach (int x in new[] { r.x, r.x + 7, r.x + 8, r.xMax - 1 })
                for (int y = r.y; y < r.yMax; y++)
                    p.Set(x, y, p.Vary(x == r.x + 8 ? k_WoodDark : k_Wood, 0.05f));
            foreach (int y in new[] { r.y, r.y + 11, r.y + 12, r.yMax - 1 })
                for (int x = r.x; x < r.xMax; x++)
                    p.Set(x, y, p.Vary(k_Wood, 0.05f));
            // Dobradiças e a tranca
            foreach (int y in new[] { r.y + 4, r.y + 19 })
            {
                p.Set(r.x, y, k_Iron);
                p.Set(r.x + 1, y, k_Iron);
                p.Set(r.xMax - 1, y, k_Iron);
                p.Set(r.xMax - 2, y, k_Iron);
            }

            p.Set(r.x + 7, r.y + 12, k_IronLight);
            p.Set(r.x + 8, r.y + 12, k_Rust);
        }

        static void PaintTrapdoor(Paint p, RectInt r)
        {
            Planks(p, r, 4, false);
            Frame(p, r, k_Iron);
            for (int x = r.x + 2; x < r.xMax - 2; x++)
                p.Set(x, r.y + 8, p.Vary(p.Next < 0.25f ? k_Rust : k_Iron, 0.05f));
            // Argola deitada
            p.Set(r.x + 7, r.y + 4, k_IronLight);
            p.Set(r.x + 8, r.y + 4, k_IronLight);
            p.Set(r.x + 6, r.y + 3, k_IronLight);
            p.Set(r.x + 9, r.y + 3, k_IronLight);
            p.Set(r.x + 7, r.y + 2, k_IronLight);
            p.Set(r.x + 8, r.y + 2, k_IronLight);
        }

        static void PaintGrate(Paint p, RectInt r)
        {
            // Grade de ferro: barras a cada 3 px, com o fundo molhado e escuro entre elas
            for (int y = r.y; y < r.yMax; y++)
            for (int x = r.x; x < r.xMax; x++)
            {
                int lx = x - r.x, ly = y - r.y;
                bool bar = lx % 3 == 0 || ly == 0 || ly == r.height - 1 || ly == r.height / 2;
                Color c = bar ? (p.Next < 0.2f ? k_Rust : (lx + ly) % 4 == 0 ? k_IronLight : k_Iron)
                    : p.Next < 0.15f ? k_Algae * 0.6f : k_GlassDeep * 0.7f;
                p.Set(x, y, p.Vary(c, 0.06f));
            }
        }
    }
}
