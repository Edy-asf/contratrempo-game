using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Icaro.EditorTools
{
    // Ajustes de relevo do Bosque feitos à mão (TerrainPatch): guardados em Balance/Editor/RelevoBosque.asset, aplicados
    // no relevo de fundo (BosqueBuilder.BaseTerrain, depois do corte da escadaria) e postos de volta na cena a cada
    // geração, no objeto "Ajustes_Relevo". As caixas não entram nos ajustes manuais (HideFlags.DontSaveInBuild) nem no
    // build. Valem na cena do Bosque e na Via (mesmas coordenadas do mundo).
    public class BosqueTerrainPatches : ScriptableObject
    {
        [System.Serializable]
        public struct Entry
        {
            public Vector3 Position;   // y = altura alvo
            public float Yaw;
            public Vector2 Size;
            public TerrainPatch.PatchMode Mode;
            public float Feather;
        }

        public List<Entry> Entries = new List<Entry>();

        const string k_AssetPath = "Assets/Icaro/Balance/Editor/RelevoBosque.asset";
        const string k_RootName = "Ajustes_Relevo";
        const HideFlags k_Flags = HideFlags.DontSaveInBuild;

        static List<Entry> s_Active = new List<Entry>();

        // Fora dos ajustes manuais e do build (a marca vale no objeto e no Transform, que é o que eles conferem)
        static GameObject Mark(GameObject go)
        {
            go.hideFlags = k_Flags;
            go.transform.hideFlags = k_Flags;
            return go;
        }

        static BosqueTerrainPatches LoadAsset(bool create)
        {
            var asset = AssetDatabase.LoadAssetAtPath<BosqueTerrainPatches>(k_AssetPath);
            if (asset == null && create)
            {
                asset = CreateInstance<BosqueTerrainPatches>();
                AssetDatabase.CreateAsset(asset, k_AssetPath);
            }

            return asset;
        }

        // Guarda as caixas da cena aberta (se ela tiver o objeto dos ajustes ou alguma caixa); devolve quantas
        public static int SaveFromScene(bool quiet)
        {
            var patches = Object.FindObjectsByType<TerrainPatch>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            GameObject root = GameObject.Find(k_RootName);
            if (patches.Length == 0 && root == null)
                return -1;   // cena sem os ajustes (outra cena aberta): o asset fica como está

            var entries = new List<Entry>();
            foreach (TerrainPatch patch in patches)
            {
                Transform t = patch.transform;
                Vector3 scale = t.lossyScale;
                var entry = new Entry
                {
                    Position = t.position, Yaw = t.eulerAngles.y,
                    Size = new Vector2(Mathf.Max(0.2f, Mathf.Abs(scale.x)), Mathf.Max(0.2f, Mathf.Abs(scale.z))),
                    Mode = patch.Mode, Feather = Mathf.Max(0f, patch.Feather),
                };
                // Cópias no mesmo lugar contam uma vez
                if (!entries.Exists(e => (e.Position - entry.Position).sqrMagnitude < 0.0001f && e.Size == entry.Size &&
                                         e.Mode == entry.Mode))
                    entries.Add(entry);
                // Caixas novas ou copiadas também ficam fora dos ajustes manuais
                Mark(patch.gameObject);
                if (t.parent)
                    Mark(t.parent.gameObject);
            }

            BosqueTerrainPatches asset = LoadAsset(true);
            Undo.RecordObject(asset, "Ajustes de relevo");
            asset.Entries = entries;
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            if (!quiet)
                Debug.Log($"[Ícaro] Relevo do Bosque: {entries.Count} ajuste(s) guardado(s) em {k_AssetPath}. " +
                          "Gere o Bosque (ou a Via) de novo para aplicar.");
            return entries.Count;
        }

        // Começo da geração: guarda o que está na cena e carrega os ajustes
        public static void BeginGeneration()
        {
            SaveFromScene(true);
            BosqueTerrainPatches asset = LoadAsset(false);
            s_Active = asset != null ? new List<Entry>(asset.Entries) : new List<Entry>();
        }

        // Fim da geração: as caixas voltam para a cena, para serem editadas
        public static void PlaceInScene()
        {
            if (s_Active.Count == 0)
                return;
            var root = Mark(new GameObject(k_RootName));
            foreach (Entry e in s_Active)
            {
                var go = Mark(new GameObject($"Relevo_{e.Mode}"));
                go.transform.SetParent(root.transform, false);
                go.transform.SetPositionAndRotation(e.Position, Quaternion.Euler(0f, e.Yaw, 0f));
                go.transform.localScale = new Vector3(e.Size.x, 1f, e.Size.y);
                var patch = go.AddComponent<TerrainPatch>();
                patch.Mode = e.Mode;
                patch.Feather = e.Feather;
            }
        }

        // Relevo com os ajustes (chamado pelo BaseTerrain)
        public static float Apply(float wx, float wz, float height)
        {
            for (int i = 0; i < s_Active.Count; i++)
            {
                Entry e = s_Active[i];
                float dx = wx - e.Position.x, dz = wz - e.Position.z;
                float yaw = -e.Yaw * Mathf.Deg2Rad;
                float lx = dx * Mathf.Cos(yaw) + dz * Mathf.Sin(yaw);
                float lz = -dx * Mathf.Sin(yaw) + dz * Mathf.Cos(yaw);
                float outside = Mathf.Max(Mathf.Abs(lx) - e.Size.x * 0.5f, Mathf.Abs(lz) - e.Size.y * 0.5f);
                if (outside > e.Feather)
                    continue;
                float weight = outside <= 0f ? 1f : Mathf.SmoothStep(1f, 0f, outside / Mathf.Max(0.01f, e.Feather));
                float target = e.Mode == TerrainPatch.PatchMode.Baixar ? Mathf.Min(height, e.Position.y) :
                    e.Mode == TerrainPatch.PatchMode.Subir ? Mathf.Max(height, e.Position.y) : e.Position.y;
                height = Mathf.Lerp(height, target, weight);
            }

            return height;
        }

        public static void EndGeneration() => s_Active = new List<Entry>();

        [MenuItem("Ícaro/Relevo do Bosque/Novo ajuste de relevo aqui")]
        static void NewPatch()
        {
            SceneView view = SceneView.lastActiveSceneView;
            Vector3 point = view != null ? view.pivot : Vector3.zero;
            if (Physics.Raycast(point + Vector3.up * 200f, Vector3.down, out RaycastHit hit, 400f))
                point = hit.point;
            GameObject root = GameObject.Find(k_RootName);
            if (root == null)
            {
                root = Mark(new GameObject(k_RootName));
                Undo.RegisterCreatedObjectUndo(root, "Ajuste de relevo");
            }

            var go = Mark(new GameObject("Relevo_Subir"));
            Undo.RegisterCreatedObjectUndo(go, "Ajuste de relevo");
            go.transform.SetParent(root.transform, false);
            go.transform.position = point;
            go.transform.localScale = new Vector3(6f, 1f, 6f);
            go.AddComponent<TerrainPatch>();
            Selection.activeGameObject = go;
            EditorSceneManager.MarkSceneDirty(go.scene);
        }

        [MenuItem("Ícaro/Relevo do Bosque/Salvar ajustes de relevo")]
        static void SaveMenu()
        {
            if (SaveFromScene(false) < 0)
                Debug.LogWarning("[Ícaro] Relevo do Bosque: a cena aberta não tem ajustes de relevo (nada foi mudado).");
            else
                EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        }
    }
}
