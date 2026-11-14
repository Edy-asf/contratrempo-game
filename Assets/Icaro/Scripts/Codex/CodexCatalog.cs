using System;
using System.Collections.Generic;
using UnityEngine;

namespace Icaro
{
    // O que o Bestiário e o Arsenal do menu principal listam, na ordem: as criaturas das salas, os chefes e as armas.
    // Fica em Resources/Codex e é montado sozinho pelo Editor (CodexBuilder, a cada recompilação e no menu "Ícaro >
    // Atualizar bestiário e arsenal") a partir do CombatBalance (tabelas de spawn e chefes) e do catálogo de armas; as
    // descrições e o bioma de cada entrada podem ser editados aqui à mão (o construtor não sobrescreve o que já tem
    // texto). O que foi visto, abatido e comprado fica no perfil (PlayerProfile), pelo nome da ficha.
    [CreateAssetMenu(menuName = "Ícaro/Bestiário e arsenal", fileName = "Codex")]
    public class CodexCatalog : ScriptableObject
    {
        [Serializable]
        public class Creature
        {
            public EnemyDefinition Definition;
            public bool Boss;
            public string Biome = "";
            [TextArea(2, 6)] public string Description = "";

            [Tooltip("Folha de sprite (vem do prefab; vazio = sem retrato)")]
            public EnemySpriteSet Sprite;

            public string Key => Definition ? Definition.name : "";

            public string Name => !Definition ? "?" :
                !string.IsNullOrEmpty(Definition.DisplayName) ? Definition.DisplayName :
                Definition.name.Replace("Inimigo_", "").Replace("Chefe_", "");
        }

        public List<Creature> Creatures = new List<Creature>();

        public List<WeaponDefinition> Weapons = new List<WeaponDefinition>();

        [Tooltip("Arma inicial: já vem desbloqueada no Arsenal")]
        public WeaponDefinition StarterWeapon;

        static CodexCatalog s_Instance;

        public static CodexCatalog Instance =>
            s_Instance ? s_Instance : s_Instance = Resources.Load<CodexCatalog>("Codex");

        public Creature Find(EnemyDefinition definition)
        {
            if (!definition)
                return null;
            foreach (Creature creature in Creatures)
            {
                if (creature.Definition == definition)
                    return creature;
            }
            return null;
        }

        public bool IsUnlocked(WeaponDefinition weapon) =>
            weapon && (weapon == StarterWeapon || PlayerProfile.HasWeapon(weapon.name));
    }
}
