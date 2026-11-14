using System;
using System.IO;
using UnityEngine;

namespace Icaro
{
    // Saves em 3 espaços, um arquivo JSON por espaço em Application.persistentDataPath/saves/espaco{n}.json (no
    // Windows, %USERPROFILE%/AppData/LocalLow/<empresa>/<produto>/saves). A run em jogo pertence a um espaço
    // (CurrentSlot, escolhido na tela de Jogar); os checkpoints (Checkpoint) gravam nele. Sem espaço (atalhos de
    // teste do Editor), nada é gravado. A gravação vai para um arquivo temporário e só então troca o antigo, para um
    // fechamento no meio não estragar o save.
    public static class SaveSystem
    {
        public const int SlotCount = 3;

        // Espaço da run em jogo (-1 = nenhum: nada é gravado)
        public static int CurrentSlot { get; private set; } = -1;

        // Checkpoint de onde a run atual foi carregada (não grava de novo ao nascer nele)
        public static string LoadedCheckpoint { get; set; } = "";

        // Disparado depois de gravar (o aviso "Progresso salvo" do visor escuta)
        public static event Action<SaveData> OnSaved;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            CurrentSlot = -1;
            LoadedCheckpoint = "";
            OnSaved = null;
        }

        static string Folder => Path.Combine(Application.persistentDataPath, "saves");

        static string PathOf(int slot) => Path.Combine(Folder, $"espaco{slot + 1}.json");

        static bool Valid(int slot) => slot >= 0 && slot < SlotCount;

        public static bool Exists(int slot) => Valid(slot) && File.Exists(PathOf(slot));

        // O save do espaço (null se vazio ou ilegível)
        public static SaveData Read(int slot)
        {
            if (!Exists(slot))
                return null;
            try
            {
                var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(PathOf(slot)));
                return data != null && !string.IsNullOrEmpty(data.ScenePath) ? data : null;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Ícaro] Save do espaço {slot + 1} ilegível: {e.Message}");
                return null;
            }
        }

        public static bool Write(int slot, SaveData data)
        {
            if (!Valid(slot) || data == null)
                return false;
            try
            {
                Directory.CreateDirectory(Folder);
                string path = PathOf(slot);
                string temp = path + ".tmp";
                File.WriteAllText(temp, JsonUtility.ToJson(data, true));
                if (File.Exists(path))
                    File.Replace(temp, path, null);
                else
                    File.Move(temp, path);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[Ícaro] Não deu para gravar o save do espaço {slot + 1}: {e.Message}");
                return false;
            }
        }

        public static void Delete(int slot)
        {
            if (!Exists(slot))
                return;
            try
            {
                File.Delete(PathOf(slot));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Ícaro] Não deu para apagar o save do espaço {slot + 1}: {e.Message}");
            }
        }

        // Novo jogo: o espaço fica vazio e passa a ser o da run (o primeiro checkpoint grava nele)
        public static void BeginNewRun(int slot)
        {
            if (!Valid(slot))
                return;
            Delete(slot);
            CurrentSlot = slot;
            LoadedCheckpoint = "";
        }

        // Continuar: a run carregada pertence ao espaço
        public static void UseSlot(int slot)
        {
            if (Valid(slot))
                CurrentSlot = slot;
        }

        // Grava a run atual no espaço da run, no checkpoint dado
        public static bool SaveCheckpoint(string id, string checkpointName, string biome, Vector3 spawn, float yaw)
        {
            if (!Valid(CurrentSlot))
                return false;
            SaveData data = RunCarry.CaptureSave();
            data.CheckpointId = id;
            data.CheckpointName = checkpointName;
            data.BiomeName = biome;
            data.ScenePath = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
            data.HomeScenePath = string.IsNullOrEmpty(RunCarry.HomeScenePath) ? data.ScenePath : RunCarry.HomeScenePath;
            data.SpawnPosition = spawn;
            data.SpawnYaw = yaw;
            data.SavedAtTicks = DateTime.Now.Ticks;
            if (!Write(CurrentSlot, data))
                return false;
            Debug.Log($"[Ícaro] Progresso salvo no espaço {CurrentSlot + 1}: {checkpointName} ({biome}).");
            OnSaved?.Invoke(data);
            return true;
        }

        // Volta ao último checkpoint do espaço da run (a morte usa)
        public static bool LoadCurrent()
        {
            SaveData data = Read(CurrentSlot);
            if (data == null)
                return false;
            RunCarry.LoadSave(data);
            return true;
        }

        public static bool CurrentHasSave => Exists(CurrentSlot);
    }
}
