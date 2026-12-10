using UnityEditor;

namespace Icaro
{
    // Seleciona o asset de ajustes da mão das habilidades (AbilityHandSettings) no Inspector, criando se não existir
    public static class AbilityHandSettingsMenu
    {
        [MenuItem("Ícaro/Ajustes da mão das habilidades", priority = 63)]
        static void Select()
        {
            AbilityHandSettings settings = AbilityHandSettings.CreateAsset();
            Selection.activeObject = settings;
            EditorGUIUtility.PingObject(settings);
        }
    }
}
