using UnityEditor;
using UnityEngine;

namespace Icaro
{
    // Ajustes das habilidades ativas (AbilitySettings) e um atalho de teste que dá as duas em Play
    public static class AbilitySettingsMenu
    {
        [MenuItem("Ícaro/Ajustes das habilidades", priority = 61)]
        static void Select()
        {
            AbilitySettings settings = AbilitySettings.CreateAsset();
            Selection.activeObject = settings;
            EditorGUIUtility.PingObject(settings);
        }

        [MenuItem("Ícaro/Teste: dar as habilidades", priority = 62)]
        static void GiveAll()
        {
            PlayerAbilities abilities = PlayerAbilities.Instance;
            if (!abilities)
            {
                Debug.LogWarning("Ícaro: entre em Play com o jogador na cena para dar as habilidades.");
                return;
            }

            abilities.Give(AbilityType.TimeRewind);
            abilities.Give(AbilityType.TimeSlow);
            Debug.Log("Ícaro: habilidades dadas (Voltar no tempo e Câmera lenta).");
        }

        [MenuItem("Ícaro/Teste: dar as habilidades", true)]
        static bool CanGiveAll() => Application.isPlaying;

        // Põe uma habilidade na tecla Z (a que estava em Z vai para o X); em Play
        static void EquipZ(AbilityType type)
        {
            PlayerAbilities abilities = PlayerAbilities.Instance;
            if (!abilities)
            {
                Debug.LogWarning("Ícaro: entre em Play com o jogador na cena para testar as habilidades.");
                return;
            }

            abilities.Equip(type, 0);
            Debug.Log("Ícaro: " + AbilitySettings.Current.NameOf(type) + " na tecla Z.");
        }

        const string k_Equip = "Ícaro/Teste: habilidade na tecla Z/";

        [MenuItem(k_Equip + "Retorno de Kairós", priority = 63)] static void EquipRewind() => EquipZ(AbilityType.TimeRewind);
        [MenuItem(k_Equip + "Fôlego de Kairós", priority = 64)] static void EquipSlow() => EquipZ(AbilityType.TimeSlow);
        [MenuItem(k_Equip + "Singularidade", priority = 65)] static void EquipSingularity() => EquipZ(AbilityType.Singularity);
        [MenuItem(k_Equip + "Disco de Caça", priority = 66)] static void EquipGlaive() => EquipZ(AbilityType.Glaive);
        [MenuItem(k_Equip + "Sobrecarga", priority = 67)] static void EquipOverdrive() => EquipZ(AbilityType.Overdrive);
        [MenuItem(k_Equip + "Canhão de Plasma", priority = 68)] static void EquipPlasma() => EquipZ(AbilityType.PlasmaCannon);
        [MenuItem(k_Equip + "Pisão Sísmico", priority = 69)] static void EquipStomp() => EquipZ(AbilityType.Stomp);
        [MenuItem(k_Equip + "Égide", priority = 70)] static void EquipAegis() => EquipZ(AbilityType.Aegis);
        [MenuItem(k_Equip + "Eco Holográfico", priority = 71)] static void EquipDecoy() => EquipZ(AbilityType.Decoy);
    }
}
