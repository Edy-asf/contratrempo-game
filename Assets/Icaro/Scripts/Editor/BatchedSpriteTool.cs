using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Icaro.EditorTools
{
    // Sprites do lote (árvores, moitas e plantas do Bosque; BatchedSprite) editáveis um a um na Scene (pedido do usuário
    // em 2026-11-16):
    // - Clicar no desenho de um sprite seleciona o objeto dele (o desenho do lote não é selecionável).
    // - O sprite selecionado ganha um contorno virado para a câmera.
    // - Mover, escalar, copiar (Ctrl+D), desligar ou apagar um sprite refaz o desenho do lote logo depois (uns décimos de
    //   segundo sem mexer em nada), então dá para ver onde a árvore ficou.
    // Para valer na próxima geração: "Ícaro > Ajustes manuais > Salvar ajustes da cena", como qualquer outro objeto.
    [InitializeOnLoad]
    public static class BatchedSpriteTool
    {
        static readonly HashSet<SpriteBatchRoot> s_Dirty = new HashSet<SpriteBatchRoot>();
        static readonly Dictionary<SpriteBatchRoot, int> s_Signature = new Dictionary<SpriteBatchRoot, int>();
        static double s_RebuildAt;
        static bool s_CheckAll;

        static BatchedSpriteTool()
        {
            HandleUtility.pickGameObjectCustomPasses += Pick;
            ObjectChangeEvents.changesPublished += OnChanges;
            EditorApplication.update += Update;
            EditorSceneManager.sceneOpened += (scene, mode) => EditorApplication.delayCall += () => Prepare(scene);
            EditorApplication.delayCall += () =>
            {
                for (int i = 0; i < SceneManager.sceneCount; i++)
                    Prepare(SceneManager.GetSceneAt(i));
            };
        }

        // Ao abrir a cena: o desenho dos lotes não pega clique (o clique vai para o sprite) e guarda a assinatura atual
        static void Prepare(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded || Application.isPlaying)
                return;
            foreach (SpriteBatchRoot root in Object.FindObjectsByType<SpriteBatchRoot>(FindObjectsInactive.Include,
                         FindObjectsSortMode.None))
            {
                if (root.gameObject.scene != scene)
                    continue;
                DisableHolderPicking(root);
                s_Signature[root] = Signature(root);
            }
        }

        static void DisableHolderPicking(SpriteBatchRoot root)
        {
            foreach (Transform child in root.transform)
                if (child.name == "Sprites" && child.hideFlags == HideFlags.NotEditable)
                    SceneVisibilityManager.instance.DisablePicking(child.gameObject, true);
        }

        // ---------- refazer o lote ----------

        static void OnChanges(ref ObjectChangeEventStream stream)
        {
            if (Application.isPlaying)
                return;
            for (int i = 0; i < stream.length; i++)
            {
                switch (stream.GetEventType(i))
                {
                    case ObjectChangeKind.ChangeGameObjectOrComponentProperties:
                        stream.GetChangeGameObjectOrComponentPropertiesEvent(i, out var props);
                        Touch(EditorUtility.EntityIdToObject(props.entityId));
                        break;
                    case ObjectChangeKind.ChangeGameObjectStructure:
                        stream.GetChangeGameObjectStructureEvent(i, out var structure);
                        Touch(EditorUtility.EntityIdToObject(structure.entityId));
                        break;
                    case ObjectChangeKind.ChangeGameObjectParent:
                        stream.GetChangeGameObjectParentEvent(i, out var parent);
                        Touch(EditorUtility.EntityIdToObject(parent.entityId));
                        break;
                    case ObjectChangeKind.CreateGameObjectHierarchy:
                        stream.GetCreateGameObjectHierarchyEvent(i, out var created);
                        Touch(EditorUtility.EntityIdToObject(created.entityId));
                        break;
                    case ObjectChangeKind.ChangeGameObjectStructureHierarchy:
                    case ObjectChangeKind.DestroyGameObjectHierarchy:
                    case ObjectChangeKind.ChangeScene:
                        // Apagado (o objeto já não existe): confere todos os lotes pela assinatura
                        s_CheckAll = true;
                        s_RebuildAt = EditorApplication.timeSinceStartup + 0.35;
                        break;
                }
            }
        }

        static void Touch(Object changed)
        {
            GameObject go = changed as GameObject ?? (changed as Component)?.gameObject;
            if (!go)
                return;
            bool any = false;
            foreach (BatchedSprite sprite in go.GetComponentsInChildren<BatchedSprite>(true))
            {
                if (!sprite.Batch)
                    continue;
                var root = sprite.Batch.GetComponent<SpriteBatchRoot>();
                if (root)
                {
                    s_Dirty.Add(root);
                    any = true;
                }
            }

            if (any)
                s_RebuildAt = EditorApplication.timeSinceStartup + 0.35;
        }

        static void Update()
        {
            if ((s_Dirty.Count == 0 && !s_CheckAll) || EditorApplication.timeSinceStartup < s_RebuildAt ||
                Application.isPlaying)
                return;
            if (GUIUtility.hotControl != 0)
            {
                s_RebuildAt = EditorApplication.timeSinceStartup + 0.2;   // ainda arrastando
                return;
            }

            if (s_CheckAll)
            {
                foreach (SpriteBatchRoot root in Object.FindObjectsByType<SpriteBatchRoot>(FindObjectsInactive.Include,
                             FindObjectsSortMode.None))
                {
                    int signature = Signature(root);
                    if (!s_Signature.TryGetValue(root, out int old) || old != signature)
                        s_Dirty.Add(root);
                }

                s_CheckAll = false;
            }

            foreach (SpriteBatchRoot root in s_Dirty)
            {
                if (!root)
                    continue;
                GridSceneKit.BillboardBatch.Rebuild(root);
                DisableHolderPicking(root);
                s_Signature[root] = Signature(root);
                EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
            }

            s_Dirty.Clear();
        }

        // Quantos sprites, onde e de que tamanho: muda quando qualquer um é mexido, copiado ou apagado
        static int Signature(SpriteBatchRoot root)
        {
            unchecked
            {
                int hash = 17;
                foreach (BatchedSprite sprite in root.GetComponentsInChildren<BatchedSprite>(false))
                {
                    if (sprite.Batch != root.transform)
                        continue;
                    Transform t = sprite.transform;
                    hash = hash * 31 + t.position.GetHashCode();
                    hash = hash * 31 + t.lossyScale.GetHashCode();
                }

                return hash;
            }
        }

        // ---------- clique e contorno ----------

        static GameObject Pick(Camera camera, int layers, Vector2 position, GameObject[] ignore, GameObject[] filter,
            out int materialIndex)
        {
            materialIndex = -1;
            if (!camera || Application.isPlaying)
                return null;
            var ignored = ignore != null ? new HashSet<GameObject>(ignore) : null;
            var allowed = filter != null ? new HashSet<GameObject>(filter) : null;
            Ray ray = HandleUtility.GUIPointToWorldRay(position);
            GameObject best = null;
            float bestDistance = float.MaxValue;
            foreach (BatchedSprite sprite in Object.FindObjectsByType<BatchedSprite>(FindObjectsSortMode.None))
            {
                GameObject go = sprite.gameObject;
                if ((layers & (1 << go.layer)) == 0 || (ignored != null && ignored.Contains(go)) ||
                    (allowed != null && !allowed.Contains(go)) || SceneVisibilityManager.instance.IsPickingDisabled(go))
                    continue;
                if (!HitsSprite(sprite, ray, camera, out float distance) || distance >= bestDistance)
                    continue;
                bestDistance = distance;
                best = go;
            }

            return best;
        }

        // O raio passa pelo retângulo do sprite (de pé no chão, virado para a câmera só no eixo vertical, como no jogo)
        static bool HitsSprite(BatchedSprite sprite, Ray ray, Camera camera, out float distance)
        {
            distance = 0f;
            Transform t = sprite.transform;
            Vector3 foot = t.position;
            Vector3 toCamera = camera.transform.position - foot;
            toCamera.y = 0f;
            if (toCamera.sqrMagnitude < 1e-6f)
                return false;
            Vector3 normal = toCamera.normalized;
            var plane = new Plane(normal, foot);
            if (!plane.Raycast(ray, out distance) || distance > 600f)
                return false;
            Vector3 hit = ray.GetPoint(distance) - foot;
            Vector3 right = Vector3.Cross(Vector3.up, normal);
            Vector3 scale = t.lossyScale;
            float halfWidth = sprite.Size.x * Mathf.Abs(scale.x) * 0.5f, height = sprite.Size.y * Mathf.Abs(scale.y);
            // Só o miolo do retângulo conta (as bordas do desenho costumam ser transparentes)
            return Mathf.Abs(Vector3.Dot(hit, right)) <= halfWidth * 0.8f && hit.y >= 0f && hit.y <= height * 0.95f;
        }

        [DrawGizmo(GizmoType.Selected | GizmoType.Active)]
        static void DrawSelected(BatchedSprite sprite, GizmoType type)
        {
            Camera camera = SceneView.currentDrawingSceneView ? SceneView.currentDrawingSceneView.camera : Camera.current;
            if (!camera)
                return;
            Transform t = sprite.transform;
            Vector3 foot = t.position;
            Vector3 toCamera = camera.transform.position - foot;
            toCamera.y = 0f;
            if (toCamera.sqrMagnitude < 1e-6f)
                toCamera = Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, toCamera.normalized);
            Vector3 scale = t.lossyScale;
            Vector3 half = right * (sprite.Size.x * Mathf.Abs(scale.x) * 0.5f);
            Vector3 up = Vector3.up * (sprite.Size.y * Mathf.Abs(scale.y));
            Gizmos.color = new Color(1f, 0.8f, 0.2f);
            Vector3 a = foot - half, b = foot + half, c = foot + half + up, d = foot - half + up;
            Gizmos.DrawLine(a, b);
            Gizmos.DrawLine(b, c);
            Gizmos.DrawLine(c, d);
            Gizmos.DrawLine(d, a);
            Gizmos.DrawWireSphere(foot, 0.25f);
        }

        [MenuItem("Ícaro/Ajustes manuais/Refazer os lotes de sprites da cena", priority = 205)]
        static void RebuildAll()
        {
            int count = 0;
            foreach (SpriteBatchRoot root in Object.FindObjectsByType<SpriteBatchRoot>(FindObjectsInactive.Include,
                         FindObjectsSortMode.None))
            {
                GridSceneKit.BillboardBatch.Rebuild(root);
                DisableHolderPicking(root);
                s_Signature[root] = Signature(root);
                EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
                count++;
            }

            Debug.Log($"[Ícaro] {count} lote(s) de sprites refeitos pela posição de cada sprite.");
        }
    }
}
