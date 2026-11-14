using UnityEditor;
using UnityEngine;

namespace Icaro
{
    // Seleciona o asset de ajustes da cutscene da cápsula (PodCutsceneSettings), criando se não existir, e, em Play,
    // toca a cutscene de novo para conferir
    public static class PodCutsceneSettingsMenu
    {
        [MenuItem("Ícaro/Ajustes da cutscene da cápsula", priority = 61)]
        static void Select()
        {
            PodCutsceneSettings settings = PodCutsceneSettings.CreateAsset();
            Selection.activeObject = settings;
            EditorGUIUtility.PingObject(settings);
        }

        [MenuItem("Ícaro/Teste: tocar a abertura completa", priority = 62)]
        static void Replay()
        {
            if (!Application.isPlaying)
            {
                Debug.Log("Entre em Play para tocar a abertura.");
                return;
            }

            IntroSequence.Play(true);
        }
    }
}
