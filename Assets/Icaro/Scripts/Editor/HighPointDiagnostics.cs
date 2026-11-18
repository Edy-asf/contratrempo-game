using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Icaro.EditorTools
{
    // Diz, para cada ponto alto (poleiro da Flor-canhão) da cena aberta, se ele vale e o que tapa a linha de visão do
    // cano até o centro e até a entrada da arena (menu "Ícaro > Diagnóstico dos poleiros"; também em batch por
    // -executeMethod Icaro.EditorTools.HighPointDiagnostics.RunVia)
    public static class HighPointDiagnostics
    {
        [MenuItem("Ícaro/Diagnóstico dos poleiros")]
        public static void Run()
        {
            Physics.SyncTransforms();
            int total = 0, valid = 0;
            foreach (RoomManager room in Object.FindObjectsByType<RoomManager>(FindObjectsSortMode.None))
            {
                if (room.HighSpawnPoints == null)
                    continue;
                foreach (HighSpawnPoint point in room.HighSpawnPoints)
                {
                    if (!point)
                        continue;
                    total++;
                    bool ok = point.Validate();
                    if (ok)
                        valid++;
                    string Describe(Vector3 target)
                    {
                        Collider c = point.FirstBlocker(target);
                        if (!c)
                            return "livre";
                        Vector3 from = point.Muzzle, to = target + Vector3.up * 1.2f;
                        c.Raycast(new Ray(from, (to - from).normalized), out RaycastHit hit, (to - from).magnitude);
                        return $"{Path(c.transform)} em {hit.point} ({hit.distance:0.0} de {(to - from).magnitude:0.0} m)";
                    }

                    Debug.Log($"[Poleiro] {room.RoomName} {point.name} {(ok ? "OK" : "INVÁLIDO")} pos {point.transform.position} " +
                              $"altura {point.transform.position.y - point.ArenaFloorHeight:0.0} | centro: {Describe(HighSpawnPoint.OnFloor(point.ArenaCenter))} " +
                              $"| entrada: {Describe(HighSpawnPoint.OnFloor(point.ArenaEntrance))}");
                }
            }

            Debug.Log($"[Poleiro] {valid} de {total} válidos.");
        }

        public static void RunVia()
        {
            EditorSceneManager.OpenScene("Assets/Icaro/Scenes/Via_Grade.unity");
            Run();
        }

        static string Path(Transform t)
        {
            string path = t.name;
            for (int i = 0; i < 3 && t.parent; i++)
            {
                t = t.parent;
                path = t.name + "/" + path;
            }

            return path;
        }
    }
}
