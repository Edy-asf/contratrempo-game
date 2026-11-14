using System.Collections;
using System.Collections.Generic;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Icaro
{
    // Leva a run de uma cena para outra (portal do Arquipélago → chegada dos Picos): guarda o que vive no jogador
    // (itens, armas e a da mão, vida, Cronitas, fichas, melhorias da loja e o relatório da run), carrega a cena com um
    // clarão que atravessa a troca e, na chegada, devolve tudo ao jogador novo. A cena onde a run começou fica guardada
    // (HomeScenePath): recomeçar ou voltar ao menu volta para ela. O mesmo guardar e devolver serve ao save em disco
    // (SaveData, CaptureSave): LoadSave escurece, abre a cena do checkpoint e põe o jogador no ponto dele.
    public class RunCarry : MonoBehaviour
    {
        // Chegando de um portal: o menu de título e a abertura não aparecem
        public static bool Arriving { get; private set; }

        // Cena onde a run começou (vazio = a run nunca trocou de cena)
        public static string HomeScenePath { get; private set; } = "";

        static RunCarry s_Instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Arriving = false;
            HomeScenePath = "";
            s_Instance = null;
        }

        SaveData m_Snapshot;
        SaveData m_Load;
        string m_ScenePath;
        string m_Title, m_Subtitle;
        Image m_Flash;
        Volume m_Volume;
        VolumeProfile m_Profile;
        Color m_Tint = new Color(0.85f, 1f, 0.98f, 0f);

        public static bool Traveling => s_Instance;

        // Guarda a run e troca para a cena (caminho a partir de Assets/), com o título da chegada na faixa do visor
        public static void Travel(string scenePath, string arrivalTitle, string arrivalSubtitle)
        {
            if (s_Instance || string.IsNullOrEmpty(scenePath))
                return;
            var go = new GameObject("Travessia_Cena");
            DontDestroyOnLoad(go);
            s_Instance = go.AddComponent<RunCarry>();
            s_Instance.m_ScenePath = scenePath;
            s_Instance.m_Title = arrivalTitle;
            s_Instance.m_Subtitle = arrivalSubtitle;
            s_Instance.StartCoroutine(s_Instance.Run());
        }

        // Carrega um save: escurece, abre a cena do checkpoint (sem título nem abertura), devolve a run ao jogador
        // e o põe no ponto do checkpoint (o menu de Jogar e a morte usam, pelo SaveSystem)
        public static void LoadSave(SaveData data)
        {
            if (s_Instance || data == null || string.IsNullOrEmpty(data.ScenePath))
                return;
            var go = new GameObject("Carregando_Save");
            DontDestroyOnLoad(go);
            s_Instance = go.AddComponent<RunCarry>();
            s_Instance.m_Load = data;
            s_Instance.m_ScenePath = data.ScenePath;
            s_Instance.m_Title = data.CheckpointName;
            s_Instance.m_Subtitle = data.BiomeName;
            s_Instance.m_Tint = new Color(0f, 0f, 0f, 0f);
            s_Instance.StartCoroutine(s_Instance.Run());
        }

        // A cena para onde recomeçar a run (a de início, se a run trocou de cena) e esquece a viagem
        public static string TakeHomeScene(string current)
        {
            string home = string.IsNullOrEmpty(HomeScenePath) ? current : HomeScenePath;
            HomeScenePath = "";
            return home;
        }

        // Carrega uma cena pelo caminho; no Editor, também as que não estão nas Build Settings
        public static void LoadScene(string path)
        {
            int index = SceneUtility.GetBuildIndexByScenePath(path);
#if UNITY_EDITOR
            if (index < 0)
            {
                UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(path,
                    new LoadSceneParameters(LoadSceneMode.Single));
                return;
            }
#endif
            if (index < 0)
            {
                Debug.LogError($"[Ícaro] A cena {path} não está nas Build Settings (Ícaro > Usar a Via como cena inicial).");
                return;
            }

            SceneManager.LoadScene(index);
        }

        void OnDestroy()
        {
            if (s_Instance == this)
                s_Instance = null;
            if (m_Profile)
                Destroy(m_Profile);
        }

        IEnumerator Run()
        {
            CreateOverlay();

            // Clarão e distorção do tempo subindo (como o portal quebrado do Bastião); num save, só escurece
            float rise = m_Load != null ? 0.3f : 0.6f;
            for (float t = 0f; t < rise; t += Time.unscaledDeltaTime)
            {
                SetFade(t / rise);
                yield return null;
            }

            SetFade(1f);
            if (m_Load != null)
            {
                m_Snapshot = m_Load;
                HomeScenePath = m_Load.HomeScenePath == m_Load.ScenePath ? "" : m_Load.HomeScenePath;
                SaveSystem.LoadedCheckpoint = m_Load.CheckpointId;
            }
            else
            {
                m_Snapshot = Capture();
                if (string.IsNullOrEmpty(HomeScenePath))
                    HomeScenePath = SceneManager.GetActiveScene().path;
            }

            Arriving = true;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            bool loaded = false;
            UnityEngine.Events.UnityAction<Scene, LoadSceneMode> onLoaded = (s, m) => loaded = true;
            SceneManager.sceneLoaded += onLoaded;
            LoadScene(m_ScenePath);
            for (float t = 0f; !loaded && t < 30f; t += Time.unscaledDeltaTime)
                yield return null;
            SceneManager.sceneLoaded -= onLoaded;

            // O jogador novo monta as armas iniciais no Start: espera ele ficar pronto antes de devolver a run
            for (int i = 0; i < 300 && (!PlayerStats.Instance || !PlayerArsenal.Instance); i++)
                yield return null;
            yield return null;
            yield return null;
            Restore(m_Snapshot);
            if (m_Load != null)
            {
                PlaceAt(m_Load.SpawnPosition, m_Load.SpawnYaw);
                // O menu da cena anterior pausava o jogo até o último quadro dela
                Time.timeScale = 1f;
                AudioListener.pause = false;
                MenuBackdropFx.Target = 0f;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            Arriving = false;

            yield return new WaitForSecondsRealtime(0.25f);
            if (!string.IsNullOrEmpty(m_Title))
                VisorBanner.Show(m_Title, m_Subtitle, BannerTone.Normal);

            for (float t = 0f; t < 1.2f; t += Time.unscaledDeltaTime)
            {
                SetFade(1f - t / 1.2f);
                yield return null;
            }

            Destroy(gameObject);
        }

        void CreateOverlay()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5000;
            m_Flash = new GameObject("Clarao").AddComponent<Image>();
            m_Flash.transform.SetParent(transform, false);
            m_Flash.rectTransform.anchorMin = Vector2.zero;
            m_Flash.rectTransform.anchorMax = Vector2.one;
            m_Flash.rectTransform.offsetMin = m_Flash.rectTransform.offsetMax = Vector2.zero;
            m_Flash.raycastTarget = false;
            m_Flash.color = m_Tint;

            m_Volume = gameObject.AddComponent<Volume>();
            m_Volume.isGlobal = true;
            m_Volume.priority = 200f;
            m_Volume.weight = 0f;
            m_Profile = ScriptableObject.CreateInstance<VolumeProfile>();
            m_Profile.Add<LensDistortion>(true).intensity.Override(-0.75f);
            m_Profile.Add<ChromaticAberration>(true).intensity.Override(1f);
            m_Volume.profile = m_Profile;
        }

        void SetFade(float k)
        {
            k = Mathf.Clamp01(k);
            m_Volume.weight = m_Load != null ? 0f : k;
            m_Tint.a = m_Load != null ? k : k * k;
            m_Flash.color = m_Tint;
        }

        // Põe o jogador no ponto do checkpoint e aplica na hora a atmosfera do bioma em volta dele
        static void PlaceAt(Vector3 position, float yaw)
        {
            var player = FindAnyObjectByType<PlayerCharacterController>();
            if (!player)
                return;
            var controller = player.GetComponent<CharacterController>();
            bool enabled = controller && controller.enabled;
            if (controller)
                controller.enabled = false;
            player.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            player.CharacterVelocity = Vector3.zero;
            if (controller)
                controller.enabled = enabled;
            Physics.SyncTransforms();

            BiomeZone best = null;
            float bestDistance = float.MaxValue;
            foreach (BiomeZone zone in FindObjectsByType<BiomeZone>(FindObjectsSortMode.None))
            {
                var box = zone.GetComponent<Collider>();
                if (!box)
                    continue;
                Bounds bounds = box.bounds;
                bounds.Expand(2f);
                float distance = (bounds.ClosestPoint(position) - position).sqrMagnitude;
                if (bounds.Contains(position) && distance < bestDistance)
                {
                    best = zone;
                    bestDistance = distance;
                }
            }
            if (best)
                best.ApplyInstant();
        }

        // ---------- guardar e devolver ----------

        // A run atual num SaveData (sem o checkpoint, que o SaveSystem preenche)
        public static SaveData CaptureSave() => Capture();

        static SaveData Capture()
        {
            var snapshot = new SaveData();
            PlayerStats stats = PlayerStats.Instance;
            if (stats)
            {
                foreach (PlayerStats.ItemStack stack in stats.Items)
                {
                    if (stack.Item && stack.Count > 0)
                    {
                        snapshot.Items.Add(stack.Item.name);
                        snapshot.ItemCounts.Add(stack.Count);
                    }
                }

                var health = stats.GetComponent<Health>();
                if (health && health.MaxHealth > 0f)
                    snapshot.HealthRatio = Mathf.Clamp01(health.CurrentHealth / health.MaxHealth);

                var weapons = stats.GetComponent<PlayerWeaponsManager>();
                for (int i = 0; weapons && i < 9; i++)
                {
                    WeaponController weapon = weapons.GetWeaponAtSlotIndex(i);
                    var icaro = weapon ? weapon.GetComponent<IcaroWeapon>() : null;
                    if (icaro && icaro.Definition)
                        snapshot.Weapons.Add(icaro.Definition.name);
                }

                WeaponController active = weapons ? weapons.GetActiveWeapon() : null;
                var activeIcaro = active ? active.GetComponent<IcaroWeapon>() : null;
                snapshot.ActiveWeapon = activeIcaro && activeIcaro.Definition ? activeIcaro.Definition.name : "";

                var abilities = stats.GetComponent<PlayerAbilities>();
                if (abilities)
                {
                    for (int i = 0; i < PlayerAbilities.SlotCount; i++)
                        snapshot.AbilitySlots.Add((int)abilities.SlotAt(i));
                    foreach (AbilityType type in abilities.Stored)
                        snapshot.AbilityStored.Add((int)type);
                }

                snapshot.Translator = PlayerTranslator.Owned;
                if (DialogueMemory.Instance)
                    snapshot.HeardDialogues.AddRange(DialogueMemory.Instance.Heard);
            }

            PlayerWallet wallet = PlayerWallet.Instance;
            if (wallet)
            {
                snapshot.Cronitas = wallet.Cronitas;
                snapshot.RerollTokens = wallet.RerollTokens;
            }

            if (RunStats.Instance)
                snapshot.Stats = RunStats.Instance.Save();
            return snapshot;
        }

        // Fichas pelo nome do asset: nos catálogos e, se faltar, em qualquer ficha já carregada
        static T Find<T>(string name, IEnumerable<T> catalog) where T : ScriptableObject
        {
            if (string.IsNullOrEmpty(name))
                return null;
            if (catalog != null)
            {
                foreach (T asset in catalog)
                {
                    if (asset && asset.name == name)
                        return asset;
                }
            }

            foreach (T asset in Resources.FindObjectsOfTypeAll<T>())
            {
                if (asset && asset.name == name)
                    return asset;
            }

            Debug.LogWarning($"[Ícaro] Save: não achei a ficha {typeof(T).Name} \"{name}\" (renomeada ou apagada?).");
            return null;
        }

        static void Restore(SaveData snapshot)
        {
            if (snapshot == null)
                return;

            // A carteira primeiro: as melhorias da loja entram no cálculo dos itens
            PlayerWallet wallet = PlayerWallet.Instance;
            if (wallet)
                wallet.Restore(snapshot.Cronitas, snapshot.RerollTokens);

            PlayerStats stats = PlayerStats.Instance;
            if (stats)
            {
                IEnumerable<ItemDefinition> catalog = stats.Catalog ? stats.Catalog.Items : null;
                for (int n = 0; n < snapshot.Items.Count; n++)
                {
                    ItemDefinition item = Find(snapshot.Items[n], catalog);
                    int count = n < snapshot.ItemCounts.Count ? snapshot.ItemCounts[n] : 1;
                    for (int i = 0; item && i < count; i++)
                        stats.AddItem(item);
                }

                stats.Recalculate();
                RestoreWeapons(stats.GetComponent<PlayerWeaponsManager>(), snapshot);

                var health = stats.GetComponent<Health>();
                if (health)
                    health.CurrentHealth = Mathf.Max(1f, health.MaxHealth * snapshot.HealthRatio);

                var abilities = stats.GetComponent<PlayerAbilities>();
                if (abilities && (snapshot.AbilitySlots.Count > 0 || snapshot.AbilityStored.Count > 0))
                    abilities.Restore(snapshot.AbilitySlots.ConvertAll(a => (AbilityType)a),
                        snapshot.AbilityStored.ConvertAll(a => (AbilityType)a));

                var translator = stats.GetComponent<PlayerTranslator>();
                if (translator && snapshot.Translator)
                    translator.Set(true);

                var memory = stats.GetComponent<DialogueMemory>();
                if (memory)
                    memory.Restore(snapshot.HeardDialogues);
            }

            if (RunStats.Instance && snapshot.Stats != null)
                RunStats.Instance.Load(snapshot.Stats);
        }

        static void RestoreWeapons(PlayerWeaponsManager weapons, SaveData snapshot)
        {
            PlayerArsenal arsenal = PlayerArsenal.Instance;
            if (!weapons || !arsenal || snapshot.Weapons.Count == 0)
                return;

            IEnumerable<WeaponDefinition> catalog = arsenal.Catalog ? arsenal.Catalog.Weapons : null;
            var carried = new List<WeaponDefinition>();
            foreach (string name in snapshot.Weapons)
            {
                WeaponDefinition definition = Find(name, catalog);
                if (definition)
                    carried.Add(definition);
            }
            if (carried.Count == 0)
                return;
            WeaponDefinition activeWeapon = Find(snapshot.ActiveWeapon, catalog);

            // Tira as iniciais que o jogador não carregava mais (trocadas na loja) e dá as compradas
            for (int i = 0; i < 9; i++)
            {
                WeaponController weapon = weapons.GetWeaponAtSlotIndex(i);
                var icaro = weapon ? weapon.GetComponent<IcaroWeapon>() : null;
                if (weapon && (!icaro || !carried.Contains(icaro.Definition)))
                    weapons.RemoveWeapon(weapon);
            }

            foreach (WeaponDefinition definition in carried)
            {
                if (!arsenal.Owns(definition))
                    arsenal.Give(definition);
            }

            for (int i = 0; activeWeapon && i < 9; i++)
            {
                WeaponController weapon = weapons.GetWeaponAtSlotIndex(i);
                var icaro = weapon ? weapon.GetComponent<IcaroWeapon>() : null;
                if (icaro && icaro.Definition == activeWeapon)
                {
                    weapons.SwitchToWeaponIndex(i);
                    break;
                }
            }
        }
    }
}
