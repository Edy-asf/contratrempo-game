using System;
using System.Collections.Generic;
using UnityEngine;

namespace Icaro
{
    // Um save: a run inteira no último checkpoint (itens, armas, vida, Cronitas, fichas, habilidades, tradutor,
    // conversas ouvidas e o relatório da run) e onde o jogador volta (cena, ponto e direção). Gravado em JSON pelo
    // SaveSystem. Itens e armas vão pelo nome da ficha (o asset), achados de volta nos catálogos ao carregar.
    [Serializable]
    public class SaveData
    {
        public const int CurrentVersion = 1;

        public int Version = CurrentVersion;

        // Checkpoint
        public string CheckpointId = "";
        public string CheckpointName = "";
        public string BiomeName = "";
        public string ScenePath = "";
        public string HomeScenePath = "";
        public Vector3 SpawnPosition;
        public float SpawnYaw;

        // Data e hora do save (DateTime.Ticks, hora local)
        public long SavedAtTicks;

        // A run
        public List<string> Items = new List<string>();
        public List<int> ItemCounts = new List<int>();
        public List<string> Weapons = new List<string>();
        public string ActiveWeapon = "";
        public float HealthRatio = 1f;
        public int Cronitas, RerollTokens;
        public RunStats.Totals Stats = new RunStats.Totals();
        public List<int> AbilitySlots = new List<int>();
        public List<int> AbilityStored = new List<int>();
        public bool Translator;
        public List<string> HeardDialogues = new List<string>();

        public DateTime SavedAt => SavedAtTicks > 0 ? new DateTime(SavedAtTicks) : DateTime.MinValue;

        public int ItemTotal
        {
            get
            {
                int total = 0;
                foreach (int count in ItemCounts)
                    total += Mathf.Max(0, count);
                return total;
            }
        }

        public float PlayTime => Stats != null ? Stats.PlayTime : 0f;
    }
}
