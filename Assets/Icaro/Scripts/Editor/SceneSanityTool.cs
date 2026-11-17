using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Icaro.EditorTools
{
    // Proteção contra transformações e malhas inválidas nas cenas geradas (pedido do usuário em 2026-11-16: uma
    // montanha dos Picos ficou com a transformação estragada depois de mexida; mover qualquer coisa dava "localPosition
    // ... is not valid (NaN)" e ela aparecia como triângulos pretos sobre as ilhas do fundo).
    // - Toda mudança feita no Editor com NaN ou infinito é descartada antes de entrar (Undo.postprocessModifications).
    // - Ao abrir uma cena, e no menu "Ícaro > Consertar transformações e malhas inválidas", cada objeto com posição,
    //   giro ou escala inválida (NaN, infinito, escala zerada num eixo, giro que não é um giro, posição absurda) volta
    //   para a pose do retrato da geração (UserSettings/Icaro/AjustesGerados_*.json), para a pose gerada da peça
    //   (GeneratedPiece) ou, sem nenhum dos dois, só o valor estragado é zerado. As malhas usadas na cena com vértices
    //   inválidos perdem esses triângulos e as normais inválidas são recalculadas pela face (malhas em Assets).
    [InitializeOnLoad]
    public static class SceneSanityTool
    {
        const float k_MinScale = 1e-4f, k_MaxPosition = 1e6f;

        static SceneSanityTool()
        {
            Undo.postprocessModifications += DropInvalid;
            EditorSceneManager.sceneOpened += (scene, mode) => EditorApplication.delayCall += () =>
            {
                if (scene.IsValid() && scene.isLoaded)
                    FixTransforms(scene, false);
            };
        }

        // ---------- guarda ----------

        static double s_LastWarning;

        static UndoPropertyModification[] DropInvalid(UndoPropertyModification[] modifications)
        {
            List<UndoPropertyModification> kept = null;
            for (int i = 0; i < modifications.Length; i++)
            {
                PropertyModification change = modifications[i].currentValue;
                bool bad = change != null && change.target is Transform && Invalid(change.propertyPath, change.value);
                if (bad && kept == null)
                {
                    kept = new List<UndoPropertyModification>(modifications.Length);
                    for (int k = 0; k < i; k++)
                        kept.Add(modifications[k]);
                }

                if (bad)
                {
                    if (EditorApplication.timeSinceStartup - s_LastWarning > 1.0)
                    {
                        s_LastWarning = EditorApplication.timeSinceStartup;
                        Debug.LogWarning($"[Ícaro] Mudança inválida descartada em '{change.target.name}' ({change.propertyPath} = " +
                                         $"{change.value}). Rode \"Ícaro > Consertar transformações e malhas inválidas\".",
                            change.target);
                    }

                    continue;
                }

                kept?.Add(modifications[i]);
            }

            return kept == null ? modifications : kept.ToArray();
        }

        static bool Invalid(string path, string value)
        {
            if (!path.StartsWith("m_Local") || string.IsNullOrEmpty(value))
                return false;
            string v = value.Trim();
            if (v.IndexOf("NaN", StringComparison.OrdinalIgnoreCase) >= 0 || v.IndexOf("Infinity", StringComparison.OrdinalIgnoreCase) >= 0 ||
                v.Contains("∞"))
                return true;
            return path.StartsWith("m_LocalScale") &&
                   float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture,
                       out float f) && Mathf.Abs(f) < k_MinScale;
        }

        // ---------- conserto ----------

        [MenuItem("Ícaro/Consertar transformações e malhas inválidas", priority = 190)]
        static void FixMenu()
        {
            int transforms = 0, meshes = 0;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded)
                    continue;
                transforms += FixTransforms(scene, true);
                meshes += FixMeshes(scene);
            }

            Debug.Log($"[Ícaro] Conserto: {transforms} transformações e {meshes} malhas consertadas.");
        }

        static bool Bad(float f) => float.IsNaN(f) || float.IsInfinity(f);
        static bool Bad(Vector3 v) => Bad(v.x) || Bad(v.y) || Bad(v.z);

        static bool BadPosition(Vector3 p) => Bad(p) || p.sqrMagnitude > k_MaxPosition * k_MaxPosition;
        static bool BadScale(Vector3 s) => Bad(s) || Mathf.Abs(s.x) < k_MinScale || Mathf.Abs(s.y) < k_MinScale || Mathf.Abs(s.z) < k_MinScale;

        static bool BadRotation(Quaternion q)
        {
            if (Bad(q.x) || Bad(q.y) || Bad(q.z) || Bad(q.w))
                return true;
            float n = q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w;
            return n < 0.98f || n > 1.02f;
        }

        [Serializable]
        class SnapshotRecord
        {
            public string Id;
            public Vector3 P;
            public Quaternion R;
            public Vector3 S;
        }

        [Serializable]
        class Snapshot
        {
            public string Scene;
            public List<SnapshotRecord> Records;
        }

        static Dictionary<string, SnapshotRecord> LoadSnapshot(Scene scene)
        {
            var result = new Dictionary<string, SnapshotRecord>();
            string folder = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Application.dataPath) ?? "", "UserSettings", "Icaro");
            if (!Directory.Exists(folder))
                return result;
            foreach (string file in Directory.GetFiles(folder, "AjustesGerados_*.json"))
            {
                try
                {
                    var snapshot = JsonUtility.FromJson<Snapshot>(File.ReadAllText(file));
                    if (snapshot?.Records == null || snapshot.Scene != scene.path)
                        continue;
                    foreach (SnapshotRecord record in snapshot.Records)
                        result[record.Id] = record;
                }
                catch (Exception error)
                {
                    Debug.LogWarning($"[Ícaro] Retrato {file} ilegível: {error.Message}");
                }
            }

            return result;
        }

        internal static int FixTransforms(Scene scene, bool verbose)
        {
            var broken = new List<Transform>();
            foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (BadPosition(t.localPosition) || BadRotation(t.localRotation) || BadScale(t.localScale))
                    broken.Add(t);
            }

            if (broken.Count == 0)
            {
                if (verbose)
                    Debug.Log($"[Ícaro] {scene.name}: nenhuma transformação inválida.");
                return 0;
            }

            Dictionary<string, SnapshotRecord> snapshot = LoadSnapshot(scene);
            foreach (Transform t in broken)
            {
                Undo.RecordObject(t, "Consertar transformação inválida");
                string before = $"pos {t.localPosition}, giro {t.localRotation}, escala {t.localScale}";
                string from;
                string id = GlobalObjectId.GetGlobalObjectIdSlow(t.gameObject).ToString();
                if (snapshot.TryGetValue(id, out SnapshotRecord record) && !BadPosition(record.P) && !BadRotation(record.R) &&
                    !BadScale(record.S))
                {
                    t.localPosition = record.P;
                    t.localRotation = record.R;
                    t.localScale = record.S;
                    from = "a pose da geração";
                }
                else if (t.TryGetComponent(out GeneratedPiece piece))
                {
                    piece.GeneratedWorld(out Vector3 generatedPosition, out Quaternion generatedRotation);
                    t.SetPositionAndRotation(generatedPosition, generatedRotation);
                    Vector3 parentScale = t.parent ? t.parent.lossyScale : Vector3.one;
                    t.localScale = BadScale(parentScale) ? piece.GeneratedScale
                        : new Vector3(piece.GeneratedScale.x / parentScale.x, piece.GeneratedScale.y / parentScale.y,
                            piece.GeneratedScale.z / parentScale.z);
                    from = "a pose gerada da peça";
                }
                else
                {
                    if (BadPosition(t.localPosition))
                        t.localPosition = Vector3.zero;
                    if (BadRotation(t.localRotation))
                        t.localRotation = Bad(t.localRotation.x) || Bad(t.localRotation.w) ? Quaternion.identity : Normalized(t.localRotation);
                    if (BadScale(t.localScale))
                        t.localScale = Vector3.one;
                    from = "valores padrão";
                }

                EditorSceneManager.MarkSceneDirty(scene);
                Debug.LogWarning($"[Ícaro] Transformação inválida em '{Path(t)}' ({before}) voltou para {from}.", t);
            }

            if (verbose)
                Selection.objects = broken.ConvertAll(t => (Object)t.gameObject).ToArray();
            return broken.Count;
        }

        static Quaternion Normalized(Quaternion q)
        {
            float n = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
            return n < 1e-6f ? Quaternion.identity : new Quaternion(q.x / n, q.y / n, q.z / n, q.w / n);
        }

        static string Path(Transform t)
        {
            string path = t.name;
            for (Transform p = t.parent; p; p = p.parent)
                path = p.name + "/" + path;
            return path;
        }

        // Malhas da cena (assets em Assets/) com vértices ou normais inválidos
        static int FixMeshes(Scene scene)
        {
            var seen = new HashSet<Mesh>();
            int fixedCount = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh mesh = filter.sharedMesh;
                if (!mesh || !seen.Add(mesh) || !mesh.isReadable)
                    continue;
                string path = AssetDatabase.GetAssetPath(mesh);
                if (string.IsNullOrEmpty(path) || !path.EndsWith(".asset"))
                    continue;
                if (RepairMesh(mesh))
                {
                    EditorUtility.SetDirty(mesh);
                    fixedCount++;
                    Debug.LogWarning($"[Ícaro] Malha com dados inválidos consertada: {path}", mesh);
                }
            }

            if (fixedCount > 0)
                AssetDatabase.SaveAssets();
            return fixedCount;
        }

        static bool RepairMesh(Mesh mesh)
        {
            bool colorsFixed = RepairColors(mesh);
            return RepairGeometry(mesh) || colorsFixed;
        }

        // Cor do vértice com lixo (fora de 0 a 1, NaN): o Mesh.Clear() guardava o canal de cor de uma versão antiga da
        // malha sem preencher. Branco é "nada" nos shaders do cenário (relevo e neve)
        static bool RepairColors(Mesh mesh)
        {
            if (!mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Color))
                return false;
            Color[] colors = mesh.colors;
            bool garbage = false;
            foreach (Color c in colors)
            {
                if (Bad(c.r) || Bad(c.g) || Bad(c.b) || Bad(c.a) || c.r < -0.01f || c.r > 1.01f || c.g < -0.01f ||
                    c.g > 1.01f || c.b < -0.01f || c.b > 1.01f || c.a < -0.01f || c.a > 1.01f)
                {
                    garbage = true;
                    break;
                }
            }

            if (!garbage)
                return false;
            var white = new Color[mesh.vertexCount];
            for (int i = 0; i < white.Length; i++)
                white[i] = Color.white;
            mesh.colors = white;
            return true;
        }

        static bool RepairGeometry(Mesh mesh)
        {
            Vector3[] vertices = mesh.vertices, normals = mesh.normals;
            bool badVertex = false, badNormal = false;
            for (int i = 0; i < vertices.Length; i++)
            {
                if (Bad(vertices[i]))
                    badVertex = true;
                if (normals.Length == vertices.Length && (Bad(normals[i]) || normals[i].sqrMagnitude < 1e-8f))
                    badNormal = true;
            }

            if (!badVertex && !badNormal)
                return false;

            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                int[] triangles = mesh.GetTriangles(s);
                var kept = new List<int>(triangles.Length);
                for (int i = 0; i + 2 < triangles.Length; i += 3)
                {
                    int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                    if (Bad(vertices[a]) || Bad(vertices[b]) || Bad(vertices[c]))
                        continue;
                    Vector3 face = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
                    if (normals.Length == vertices.Length && face.sqrMagnitude > 1e-12f)
                    {
                        face.Normalize();
                        foreach (int v in new[] { a, b, c })
                        {
                            if (Bad(normals[v]) || normals[v].sqrMagnitude < 1e-8f)
                                normals[v] = face;
                        }
                    }

                    kept.Add(a);
                    kept.Add(b);
                    kept.Add(c);
                }

                mesh.SetTriangles(kept, s, false);
            }

            for (int i = 0; i < vertices.Length; i++)
            {
                if (Bad(vertices[i]))
                    vertices[i] = Vector3.zero;
                if (normals.Length == vertices.Length && (Bad(normals[i]) || normals[i].sqrMagnitude < 1e-8f))
                    normals[i] = Vector3.up;
            }

            mesh.vertices = vertices;
            if (normals.Length == vertices.Length)
                mesh.normals = normals;
            mesh.RecalculateBounds();
            return true;
        }
    }
}
