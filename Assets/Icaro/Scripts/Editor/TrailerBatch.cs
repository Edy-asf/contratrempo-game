using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Icaro.EditorTools
{
    // Gravação dos planos do trailer (TrailerRecorder). No Editor: "Ícaro > Trailer > ..." grava a prévia ou o vídeo de um
    // plano e sai do Play no fim. Em batch (Unity fechada), com o pedido já escrito em Trailer/pedido.txt:
    //   Unity.exe -batchmode -projectPath <projeto> -executeMethod Icaro.EditorTools.TrailerBatch.Run -logFile <log>
    // abre a cena do pedido, entra em Play e a Unity fecha sozinha no fim (código 0 = ok); um vigia fecha a Unity se a
    // gravação passar de 20 minutos.
    [InitializeOnLoad]
    public static class TrailerBatch
    {
        const string k_WatchKey = "Icaro.Trailer.BatchStart";
        const double k_Limit = 20 * 60;
        const double k_Settle = 25;

        const string k_SceneKey = "Icaro.Trailer.BatchScene";

        static TrailerBatch()
        {
            if (!Application.isBatchMode || SessionState.GetFloat(k_WatchKey, 0f) <= 0f)
                return;
            EditorApplication.update += Watch;
            if (!string.IsNullOrEmpty(SessionState.GetString(k_SceneKey, "")))
                EditorApplication.update += TryStart;
        }

        // Só entra em Play com tudo importado e compilado: uma recompilação no meio do Play recarrega os scripts e
        // perde a gravação
        static void TryStart()
        {
            // Logo depois de abrir, a Unity ainda pede uma recarga dos scripts (vista em 2026-12-07): espera ela passar
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.timeSinceStartup - SessionState.GetFloat(k_WatchKey, 0f) < k_Settle)
                return;
            EditorApplication.update -= TryStart;
            string scene = SessionState.GetString(k_SceneKey, "");
            SessionState.EraseString(k_SceneKey);
            if (!Open(scene))
            {
                EditorApplication.Exit(6);
                return;
            }

            EditorApplication.EnterPlaymode();
        }

        public static void Run()
        {
            if (!File.Exists(TrailerRecorder.RequestPath))
            {
                Debug.LogError("[Ícaro] Trailer: sem Trailer/pedido.txt.");
                EditorApplication.Exit(5);
                return;
            }

            string scene = null;
            foreach (string line in File.ReadAllLines(TrailerRecorder.RequestPath))
            {
                if (line.StartsWith("scene="))
                    scene = line.Substring(6).Trim();
                if (line.StartsWith("shot=") && scene == null)
                    scene = TrailerShots.Find(line.Substring(5).Trim())?.Scene;
            }

            SessionState.SetFloat(k_WatchKey, (float)EditorApplication.timeSinceStartup);
            SessionState.SetString(k_SceneKey, scene ?? "");
            EditorApplication.update -= Watch;
            EditorApplication.update += Watch;
            AssetDatabase.Refresh();
            EditorApplication.update -= TryStart;
            EditorApplication.update += TryStart;
        }

        static void Watch()
        {
            if (EditorApplication.timeSinceStartup - SessionState.GetFloat(k_WatchKey, 0f) > k_Limit)
            {
                Debug.LogError("[Ícaro] Trailer: tempo esgotado.");
                EditorApplication.Exit(7);
            }
        }

        static bool Open(string scene)
        {
            foreach (string guid in AssetDatabase.FindAssets($"t:Scene {scene}"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path) != scene)
                    continue;
                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                return true;
            }

            Debug.LogError($"[Ícaro] Trailer: cena '{scene}' não encontrada.");
            return false;
        }

        // ---------- menus ----------

        [MenuItem("Ícaro/Trailer/Prévia do plano de teste (Arquipélago)", priority = 60)]
        static void PreviewTest() => Record("arquipelago_vista", "stills", "times=0,3.5,7");

        [MenuItem("Ícaro/Trailer/Gravar o plano de teste (Arquipélago)", priority = 61)]
        static void VideoTest() => Record("arquipelago_vista", "video", null);

        public static void Record(string shotId, string mode, string extra)
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[Ícaro] Saia do Play antes de gravar um plano do trailer.");
                return;
            }

            TrailerShot shot = TrailerShots.Find(shotId);
            if (shot == null || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo() || !Open(shot.Scene))
                return;
            Directory.CreateDirectory(TrailerRecorder.Root);
            File.WriteAllText(TrailerRecorder.RequestPath,
                $"shot={shotId}\nmode={mode}\nsize=1920x1080\nfps=60\nquit=0\n{extra ?? ""}\n");
            EditorApplication.EnterPlaymode();
        }
    }
}
