using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Icaro
{
    // Perfil do jogador, que vale para todas as runs e todos os espaços de save (Application.persistentDataPath/
    // perfil.json): inimigos e chefes já vistos (o Bestiário mostra), quantos de cada foram abatidos, armas já
    // compradas alguma vez (o Arsenal desbloqueia) e skins obtidas e equipadas. Tudo pelo nome da ficha (o asset).
    // Descobertas e compras gravam na hora; os abates, a cada poucos segundos e ao sair (ProfileTracker).
    public static class PlayerProfile
    {
        [Serializable]
        class Data
        {
            public int Version = 1;
            public List<string> SeenEnemies = new List<string>();
            public List<string> KillKeys = new List<string>();
            public List<int> KillCounts = new List<int>();
            public List<string> Weapons = new List<string>();
            public List<string> Skins = new List<string>();
            public List<string> EquippedWeapons = new List<string>();
            public List<string> EquippedSkins = new List<string>();
        }

        static Data s_Data;
        static bool s_Dirty;

        // Algo novo foi descoberto (o menu e avisos podem escutar)
        public static event Action<string> OnDiscovered;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Data = null;
            s_Dirty = false;
            OnDiscovered = null;
        }

        static string FilePath => Path.Combine(Application.persistentDataPath, "perfil.json");

        static Data D
        {
            get
            {
                if (s_Data != null)
                    return s_Data;
                try
                {
                    if (File.Exists(FilePath))
                        s_Data = JsonUtility.FromJson<Data>(File.ReadAllText(FilePath));
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[Ícaro] Perfil ilegível, começando um novo: {e.Message}");
                }
                return s_Data ??= new Data();
            }
        }

        public static bool HasSeen(string enemy) => !string.IsNullOrEmpty(enemy) && D.SeenEnemies.Contains(enemy);

        public static void MarkSeen(string enemy)
        {
            if (string.IsNullOrEmpty(enemy) || D.SeenEnemies.Contains(enemy))
                return;
            D.SeenEnemies.Add(enemy);
            Save();
            OnDiscovered?.Invoke(enemy);
        }

        public static int Kills(string enemy)
        {
            int index = D.KillKeys.IndexOf(enemy);
            return index >= 0 && index < D.KillCounts.Count ? D.KillCounts[index] : 0;
        }

        public static void AddKill(string enemy)
        {
            if (string.IsNullOrEmpty(enemy))
                return;
            MarkSeen(enemy);
            int index = D.KillKeys.IndexOf(enemy);
            if (index < 0)
            {
                D.KillKeys.Add(enemy);
                D.KillCounts.Add(1);
            }
            else
            {
                while (D.KillCounts.Count <= index)
                    D.KillCounts.Add(0);
                D.KillCounts[index]++;
            }
            s_Dirty = true;
        }

        public static bool HasWeapon(string weapon) => !string.IsNullOrEmpty(weapon) && D.Weapons.Contains(weapon);

        public static void UnlockWeapon(string weapon)
        {
            if (string.IsNullOrEmpty(weapon) || D.Weapons.Contains(weapon))
                return;
            D.Weapons.Add(weapon);
            Save();
            OnDiscovered?.Invoke(weapon);
        }

        public static bool OwnsSkin(string skin) => !string.IsNullOrEmpty(skin) && D.Skins.Contains(skin);

        public static void UnlockSkin(string skin)
        {
            if (string.IsNullOrEmpty(skin) || D.Skins.Contains(skin))
                return;
            D.Skins.Add(skin);
            Save();
        }

        // Skin equipada na arma ("" = a original)
        public static string EquippedSkin(string weapon)
        {
            int index = D.EquippedWeapons.IndexOf(weapon);
            return index >= 0 && index < D.EquippedSkins.Count ? D.EquippedSkins[index] : "";
        }

        public static void EquipSkin(string weapon, string skin)
        {
            if (string.IsNullOrEmpty(weapon))
                return;
            int index = D.EquippedWeapons.IndexOf(weapon);
            if (index < 0)
            {
                D.EquippedWeapons.Add(weapon);
                D.EquippedSkins.Add(skin ?? "");
            }
            else
                D.EquippedSkins[index] = skin ?? "";
            Save();
        }

        // Grava os abates pendentes
        public static void Flush()
        {
            if (s_Dirty)
                Save();
        }

        static void Save()
        {
            s_Dirty = false;
            try
            {
                string temp = FilePath + ".tmp";
                File.WriteAllText(temp, JsonUtility.ToJson(D, true));
                if (File.Exists(FilePath))
                    File.Replace(temp, FilePath, null);
                else
                    File.Move(temp, FilePath);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Ícaro] Não deu para gravar o perfil: {e.Message}");
            }
        }

#if UNITY_EDITOR
        // Testes: esquece tudo
        public static void ResetAll()
        {
            s_Data = new Data();
            Save();
        }

        // Testes: tudo visto e comprado
        public static void UnlockAll(CodexCatalog codex)
        {
            if (!codex)
                return;
            foreach (CodexCatalog.Creature creature in codex.Creatures)
            {
                if (creature.Definition && !D.SeenEnemies.Contains(creature.Key))
                    D.SeenEnemies.Add(creature.Key);
            }
            foreach (WeaponDefinition weapon in codex.Weapons)
            {
                if (weapon && !D.Weapons.Contains(weapon.name))
                    D.Weapons.Add(weapon.name);
            }
            Save();
        }
#endif
    }
}
