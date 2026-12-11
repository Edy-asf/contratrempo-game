using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Icaro.EditorTools
{
    // Conserta, na cena aberta, a colisão dos guarda-corpos de balaústres do Bosque (escadaria do penhasco, mirante,
    // ponte da fenda e as cópias feitas à mão) sem gerar de novo: a caixa ia até 3,1 m, quase o dobro do corrimão
    // (pedido do usuário em 2026-12-10). Só mexe nas caixas antigas (0,5 x 3,4 m) dos objetos "Guarda_Corpo"; o objeto
    // fica no lugar, então os ajustes manuais não mudam. Na escadaria e na beira do penhasco põe também a barreira
    // invisível acima do corrimão (BosqueBuilder.AddRailingBarrier), que segura o jogador e deixa os tiros passarem.
    public static class RailingColliderFix
    {
        [MenuItem("Ícaro/Consertar colisão dos guarda-corpos (cena aberta)")]
        static void Fix()
        {
            int count = 0, barriers = 0;
            foreach (BoxCollider box in Object.FindObjectsByType<BoxCollider>(FindObjectsInactive.Include))
            {
                if (!box.name.StartsWith("Guarda_Corpo"))
                    continue;
                // Escadaria e beira do penhasco: barreira invisível acima do corrimão, que só segura o jogador
                Transform parent = box.transform.parent;
                if (parent && parent.name.StartsWith("Escadaria_Colisao") &&
                    !box.transform.Find(BosqueBuilder.RailingBarrierName))
                {
                    var before = new System.Collections.Generic.HashSet<Transform>(box.transform.GetComponentsInChildren<Transform>(true));
                    BosqueBuilder.AddRailingBarrier(box.transform, box.size.z);
                    foreach (Transform t in box.transform)
                        if (!before.Contains(t))
                            Undo.RegisterCreatedObjectUndo(t.gameObject, "Barreira dos guarda-corpos");
                    EditorSceneManager.MarkSceneDirty(box.gameObject.scene);
                    barriers++;
                }
                if (Mathf.Abs(box.size.y - 3.4f) > 0.05f || Mathf.Abs(box.size.x - 0.5f) > 0.05f)
                    continue;
                Undo.RecordObject(box, "Colisão dos guarda-corpos");
                box.center = BosqueBuilder.RailingColliderCenter;
                box.size = new Vector3(box.size.x, BosqueBuilder.RailingColliderHeight, box.size.z);
                EditorSceneManager.MarkSceneDirty(box.gameObject.scene);
                count++;
            }

            Debug.Log($"[Ícaro] Guarda-corpos: {count} caixas de colisão ajustadas à altura do corrimão e {barriers} barreiras " +
                      "invisíveis postas na escadaria e na beira do penhasco. Salve a cena (Ctrl+S).");
        }
    }
}
