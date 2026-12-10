using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.FPS.Game;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using Object = UnityEngine.Object;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Icaro
{
    // Sala de testes (cena Sala_Testes, menu "Ícaro > Sala de testes"; pedido do usuário em 2026-12-03: "uma sala de
    // testes em que eu consiga usar todas as habilidades e testar outras coisas como os efeitos [...] futuramente
    // [...] bosses e tudo mais"). Entra direto no jogo (sem título) e o painel abre com F12 (ou a tecla ` / '), pausando
    // o jogo. O que é chamado (inimigo, chefe, efeito) aparece onde a mira apontava quando o painel abriu.
    // - Habilidades: clique põe na tecla Z, botão direito na X.
    // - Jogador: invulnerável, sem recarga, vida cheia, Cronitas, todas as armas (modo de teste das armas), carta
    //   aleatória, tradutor, chamar o Méton, voltar ao começo.
    // - Inimigos: clique chama vivo (a luta começa sozinha), botão direito chama parado como alvo de treino (vida
    //   enorme que volta cheia); elite escolhido no botão de cima; matar todos e tirar os alvos.
    // - Chefes: entram no ponto do chefe (fundo da sala) com a barra de chefe (BossHealthBar lê TestRoom.Boss).
    // - Tempo: começar/encerrar a luta (mundo andando e multiplicador crescendo), multiplicador fixo, relógio parado.
    // - Efeitos: explosões, impactos por superfície, mortes, onda de choque e faíscas do FxLibrary.
    // No Editor, as listas de inimigos e chefes se completam sozinhas com todas as fichas do projeto (as novas entram
    // sem gerar a cena de novo); fora do Editor, valem as listas gravadas na cena.
    public class TestRoom : MonoBehaviour
    {
        public static TestRoom Instance { get; private set; }
        public static bool PanelOpen => Instance && Instance.m_Open;

        // Chefe chamado aqui (a barra do chefe o mostra)
        public static Health Boss { get; private set; }
        public static string BossName { get; private set; }

        [Header("Fichas (no Editor, completadas sozinhas com todas as do projeto ao dar Play)")]
        public List<EnemyDefinition> Enemies = new List<EnemyDefinition>();
        public List<EnemyDefinition> Bosses = new List<EnemyDefinition>();

        [Tooltip("Fichas que não aparecem no painel (inimigos e chefes removidos do jogo)")]
        public List<string> Hidden = new List<string> { "Inimigo_Broto", "Chefe_ReiFungo" };

        public CombatBalance Balance;
        public WeaponCatalog Weapons;

        [Tooltip("Onde os chefes entram")]
        public Transform BossPoint;

        [Tooltip("Onde o jogador volta com \"Voltar ao começo\"")]
        public Transform PlayerStart;

        [Tooltip("Vida dos alvos de treino")]
        public float DummyHealth = 100000f;

        [Tooltip("Segundos sem levar dano para o alvo voltar com a vida cheia")]
        public float DummyReset = 3f;

        static readonly Color k_Back = new Color(0.02f, 0.03f, 0.045f, 0.88f);
        static readonly Color k_Button = new Color(0.08f, 0.1f, 0.14f, 0.95f);
        static readonly Color k_ButtonHover = new Color(0.14f, 0.2f, 0.27f, 1f);
        static readonly Color k_On = new Color(0.45f, 1f, 0.6f);
        static readonly Color k_Off = new Color(0.62f, 0.66f, 0.7f);
        const float k_ColumnWidth = 290f;
        const float k_ButtonHeight = 32f;
        const float k_ButtonGap = 5f;

        class Dummy
        {
            public GameObject Root;
            public Health Health;
            public float LastHit;
        }

        readonly List<GameObject> m_Spawned = new List<GameObject>();
        readonly List<Dummy> m_Dummies = new List<Dummy>();
        readonly List<Action> m_Refreshers = new List<Action>();

        bool m_Open;
        bool m_God;
        EliteModifier m_Elite = EliteModifier.None;
        float m_SavedTimeScale = 1f;
        Vector3 m_AimPoint;
        Vector3 m_AimNormal = Vector3.up;
        Canvas m_Canvas;
        GameObject m_Panel;
        TextMeshProUGUI m_Status;
        TextMeshProUGUI m_Hint;
        TextMeshProUGUI m_Message;
        float m_MessageAge = 99f;

        static PlayerAbilities Abilities => PlayerAbilities.Instance;

        void Awake()
        {
            Instance = this;
#if UNITY_EDITOR
            FillFromProject();
#endif
        }

        void OnDestroy()
        {
            CombatEvents.OnDamage -= OnDamage;
            PlayerAbilities.NoCooldowns = false;
            if (m_Open)
                Time.timeScale = m_SavedTimeScale;
            foreach (Dummy dummy in m_Dummies)
                if (dummy.Health)
                    AimAssist.ExtraTargets.Remove(dummy.Health);
            if (Instance == this)
            {
                Instance = null;
                Boss = null;
            }
        }

#if UNITY_EDITOR
        // Todas as fichas de inimigo e chefe do projeto, em ordem de nome (as removidas ficam de fora)
        void FillFromProject()
        {
            var enemies = new List<EnemyDefinition>();
            var bosses = new List<EnemyDefinition>();
            foreach (string guid in AssetDatabase.FindAssets("t:EnemyDefinition"))
            {
                var definition = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (!definition || !definition.Prefab || Hidden.Contains(definition.name))
                    continue;
                bool boss = definition is BossDefinition || definition.name.StartsWith("Chefe_");
                (boss ? bosses : enemies).Add(definition);
            }

            if (enemies.Count > 0)
                Enemies = enemies;
            if (bosses.Count > 0)
                Bosses = bosses;
            Enemies.Sort((a, b) => string.CompareOrdinal(NameOf(a), NameOf(b)));
            Bosses.Sort((a, b) => string.CompareOrdinal(NameOf(a), NameOf(b)));
        }
#endif

        IEnumerator Start()
        {
            while (!PlayerStats.Instance)
                yield return null;
            CombatEvents.OnDamage += OnDamage;
            BuildHud();
            Say("Sala de testes: F12 abre o painel");
        }

        // ---------- quadro a quadro ----------

        void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                bool toggle = keyboard.f12Key.wasPressedThisFrame || keyboard.backquoteKey.wasPressedThisFrame ||
                              keyboard.quoteKey.wasPressedThisFrame;
                if (m_Open && (toggle || keyboard.escapeKey.wasPressedThisFrame))
                    Close();
                else if (!m_Open && toggle && CanOpen())
                    Open();
            }

            // Invulnerável: a vida não cai
            Health player = PlayerStats.Instance ? PlayerStats.Instance.GetComponent<Health>() : null;
            if (player)
                player.Invincible = m_God;

            m_Spawned.RemoveAll(go => !go || !go.activeInHierarchy);
            if (Boss && Boss.CurrentHealth <= 0f)
                Boss = null;

            // Alvos de treino voltam cheios depois de um tempo sem apanhar
            for (int i = m_Dummies.Count - 1; i >= 0; i--)
            {
                Dummy dummy = m_Dummies[i];
                if (!dummy.Root || !dummy.Health)
                {
                    m_Dummies.RemoveAt(i);
                    continue;
                }

                if (dummy.Health.CurrentHealth < dummy.Health.MaxHealth && Time.time - dummy.LastHit > DummyReset)
                    dummy.Health.CurrentHealth = dummy.Health.MaxHealth;
            }

            if (m_Open && m_Status)
                m_Status.text = StatusText();
            if (m_Message)
            {
                m_MessageAge += Time.unscaledDeltaTime;
                Color c = m_Message.color;
                c.a = Mathf.Clamp01((3f - m_MessageAge) / 0.6f);
                m_Message.color = c;
            }
        }

        static bool CanOpen() =>
            Cursor.lockState == CursorLockMode.Locked && !(ShopUI.Instance && ShopUI.Instance.IsOpen) &&
            !(ItemDraft.Instance && ItemDraft.Instance.IsOpen) && !(GameMenus.Instance && GameMenus.Instance.IsOpen) &&
            !DialogueUI.Talking && !WeaponSpriteTuner.IsOpen;

        void OnDamage(DamageInfo info)
        {
            foreach (Dummy dummy in m_Dummies)
                if (dummy.Health == info.VictimHealth)
                    dummy.LastHit = Time.time;
        }

        // ---------- painel ----------

        void Open()
        {
            if (!m_Canvas)
                BuildHud();
            if (!m_Panel)
                BuildPanel();
            ReadAim();
            m_Open = true;
            m_SavedTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            m_Panel.SetActive(true);
            Refresh();
            UiSounds.Play(UiSounds.Click, 0.6f);
        }

        void Close()
        {
            if (!m_Open)
                return;
            m_Open = false;
            Time.timeScale = m_SavedTimeScale;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            if (m_Panel)
                m_Panel.SetActive(false);
            UiSounds.Play(UiSounds.Unclick, 0.6f);
        }

        void Refresh()
        {
            foreach (Action refresh in m_Refreshers)
                refresh();
        }

        // Ponto para onde a mira aponta (o primeiro acerto que não seja o próprio jogador)
        void ReadAim()
        {
            Camera camera = Camera.main;
            Transform player = PlayerStats.Instance ? PlayerStats.Instance.transform : null;
            if (!camera)
            {
                m_AimPoint = player ? player.position + player.forward * 8f : Vector3.zero;
                m_AimNormal = Vector3.up;
                return;
            }

            var ray = new Ray(camera.transform.position, camera.transform.forward);
            RaycastHit[] hits = Physics.RaycastAll(ray, 300f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (RaycastHit hit in hits)
            {
                if (player && hit.collider.transform.IsChildOf(player))
                    continue;
                m_AimPoint = hit.point;
                m_AimNormal = hit.normal;
                return;
            }

            m_AimPoint = ray.GetPoint(15f);
            m_AimNormal = -ray.direction;
        }

        // Chão andável perto do ponto (sai da parede e desce até o NavMesh)
        static Vector3 GroundPoint(Vector3 point, Vector3 normal)
        {
            if (Vector3.Dot(normal, Vector3.up) < 0.6f)
                point += new Vector3(normal.x, 0f, normal.z).normalized * 1.5f;
            if (Physics.Raycast(point + Vector3.up * 2f, Vector3.down, out RaycastHit floor, 60f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                point = floor.point;
            if (NavMesh.SamplePosition(point, out NavMeshHit hit, 10f, NavMesh.AllAreas))
                point = hit.position;
            return point;
        }

        void Say(string text)
        {
            if (!m_Message)
                return;
            m_Message.text = text;
            m_MessageAge = 0f;
        }

        string StatusText()
        {
            int alive = 0;
            foreach (GameObject go in m_Spawned)
                if (go && !IsDummy(go))
                    alive++;
            TimeManager time = TimeManager.Instance;
            string fight = time && time.Running ? "<color=#73FF99>luta correndo</color>" : "mundo parado";
            return $"Multiplicador {TimeManager.CurrentMultiplier:0.0}x  ·  {fight}  ·  {alive} inimigos vivos  ·  " +
                   $"{m_Dummies.Count} alvos";
        }

        bool IsDummy(GameObject go)
        {
            foreach (Dummy dummy in m_Dummies)
                if (dummy.Root == go)
                    return true;
            return false;
        }

        // ---------- montagem ----------

        void BuildHud()
        {
            if (m_Canvas)
                return;
            m_Canvas = ItemUI.CreateCanvas(transform, "SalaDeTestes", 120);
            // Os botões do painel recebem o clique pelo EventSystem (as outras telas do jogo leem o mouse à mão e não
            // têm o GraphicRaycaster; sem ele nenhum botão daqui respondia)
            m_Canvas.gameObject.AddComponent<GraphicRaycaster>();
            if (!EventSystem.current && !FindAnyObjectByType<EventSystem>())
                new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            m_Hint = ItemUI.Text("Dica", m_Canvas.transform, new Vector2(0f, 0f), new Vector2(24f, 18f),
                new Vector2(600f, 26f), 18f, TextAlignmentOptions.BottomLeft, new Color(0.6f, 0.9f, 1f, 0.75f));
            m_Hint.font = ItemFonts.Visor;
            m_Hint.text = "SALA DE TESTES  ·  [F12] PAINEL";
            m_Message = ItemUI.Text("Aviso", m_Canvas.transform, new Vector2(0.5f, 0f), new Vector2(0f, 150f),
                new Vector2(900f, 30f), 22f, TextAlignmentOptions.Center, new Color(0.85f, 0.95f, 1f, 0f));
            m_Message.font = ItemFonts.Visor;
        }

        void BuildPanel()
        {
            m_Panel = new GameObject("Painel", typeof(RectTransform));
            m_Panel.transform.SetParent(m_Canvas.transform, false);
            var rect = (RectTransform)m_Panel.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            Image back = ItemUI.Fill("Fundo", m_Panel.transform, 0f, k_Back);
            back.raycastTarget = true;

            var top = new Vector2(0.5f, 1f);
            TextMeshProUGUI title = ItemUI.Text("Titulo", m_Panel.transform, top, new Vector2(0f, -30f),
                new Vector2(1200f, 50f), 40f, TextAlignmentOptions.Center, new Color(0.88f, 0.96f, 1f));
            title.font = ItemFonts.VisorWide;
            title.characterSpacing = 6f;
            title.text = "SALA DE TESTES";
            m_Status = ItemUI.Text("Situacao", m_Panel.transform, top, new Vector2(0f, -84f), new Vector2(1600f, 28f),
                19f, TextAlignmentOptions.Center, MenuKit.Muted);
            m_Status.font = ItemFonts.Visor;
            m_Status.richText = true;
            TextMeshProUGUI footer = ItemUI.Text("Rodape", m_Panel.transform, new Vector2(0.5f, 0f),
                new Vector2(0f, 26f), new Vector2(1800f, 26f), 17f, TextAlignmentOptions.Center, MenuKit.Muted);
            footer.font = ItemFonts.Visor;
            footer.text = "Clique: tecla Z · inimigo vivo     Botão direito: tecla X · alvo parado     " +
                          "Inimigos, chefes e efeitos aparecem onde a mira apontava     [F12] ou [ESC] fecha";

            float left = -(k_ColumnWidth + 16f) * 2.5f;
            int column = 0;
            Transform AddColumn(string heading)
            {
                RectTransform col = ItemUI.Rect(heading, m_Panel.transform, top,
                    new Vector2(left + column++ * (k_ColumnWidth + 16f), -130f), new Vector2(k_ColumnWidth, 880f));
                TextMeshProUGUI label = ItemUI.Text("Titulo", col, top, Vector2.zero, new Vector2(k_ColumnWidth, 30f), 20f,
                    TextAlignmentOptions.Left, MenuKit.Accent);
                label.font = ItemFonts.VisorWide;
                label.characterSpacing = 3f;
                label.text = heading;
                Image line = ItemUI.Panel("Linha", col, top, new Vector2(0f, -32f), new Vector2(k_ColumnWidth, 2f),
                    new Color(MenuKit.Accent.r, MenuKit.Accent.g, MenuKit.Accent.b, 0.3f));
                line.raycastTarget = false;
                return col;
            }

            BuildAbilities(AddColumn("HABILIDADES"));
            BuildPlayer(AddColumn("JOGADOR"));
            BuildEnemies(AddColumn("INIMIGOS"));
            BuildBosses(AddColumn("CHEFES"));
            BuildTime(AddColumn("TEMPO"));
            BuildEffects(AddColumn("EFEITOS"));
            m_Panel.SetActive(false);
        }

        // Botão na coluna (linha 'row'); 'label' é lida de novo a cada vez que o painel abre ou algo muda
        void AddButton(Transform column, int row, Func<string> label, Action left, Action right = null,
            Func<Color> color = null)
        {
            var top = new Vector2(0.5f, 1f);
            RectTransform rect = ItemUI.Rect("Botao" + row, column, top,
                new Vector2(0f, -44f - row * (k_ButtonHeight + k_ButtonGap)), new Vector2(k_ColumnWidth, k_ButtonHeight));
            var image = rect.gameObject.AddComponent<Image>();
            image.color = k_Button;
            image.raycastTarget = true;
            TextMeshProUGUI text = ItemUI.Text("Texto", rect, new Vector2(0f, 0.5f), new Vector2(12f, 0f),
                new Vector2(k_ColumnWidth - 20f, k_ButtonHeight), 17f, TextAlignmentOptions.MidlineLeft, MenuKit.Text);
            text.font = ItemFonts.Visor;
            text.richText = true;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            var button = rect.gameObject.AddComponent<TestRoomButton>();
            button.Background = image;
            button.Normal = k_Button;
            button.Hover = k_ButtonHover;
            button.Left = () =>
            {
                left?.Invoke();
                Refresh();
            };
            if (right != null)
                button.Right = () =>
                {
                    right();
                    Refresh();
                };
            void Update()
            {
                text.text = label();
                text.color = color != null ? color() : MenuKit.Text;
            }

            m_Refreshers.Add(Update);
            Update();
        }

        static string Toggle(string name, bool on) => $"{name}: {(on ? "LIGADO" : "desligado")}";

        // ---------- habilidades ----------

        void BuildAbilities(Transform column)
        {
            int row = 0;
            foreach (AbilityType type in AbilitySettings.All)
            {
                AbilityType t = type;
                AddButton(column, row++, () => AbilityLabel(t), () => Equip(t, 0), () => Equip(t, 1),
                    () => AbilitySettings.ColorOf(t));
            }

            row++;
            AddButton(column, row++, () => Toggle("Sem recarga", PlayerAbilities.NoCooldowns),
                () => PlayerAbilities.NoCooldowns = !PlayerAbilities.NoCooldowns, null,
                () => PlayerAbilities.NoCooldowns ? k_On : k_Off);
        }

        static string AbilityLabel(AbilityType type)
        {
            string key = "";
            PlayerAbilities abilities = Abilities;
            if (abilities)
                for (int i = 0; i < PlayerAbilities.SlotCount; i++)
                    if (abilities.SlotAt(i) == type)
                        key = $"<color=#FFFFFF>[{GameSettings.KeyName(PlayerAbilities.KeyFor(i))}]</color> ";
            return key + AbilitySettings.Current.NameOf(type);
        }

        void Equip(AbilityType type, int slot)
        {
            if (!Abilities)
                return;
            Abilities.Equip(type, slot);
            Say($"{AbilitySettings.Current.NameOf(type)} na tecla {GameSettings.KeyName(PlayerAbilities.KeyFor(slot))}");
        }

        // ---------- jogador ----------

        void BuildPlayer(Transform column)
        {
            int row = 0;
            AddButton(column, row++, () => Toggle("Invulnerável", m_God), () => m_God = !m_God, null,
                () => m_God ? k_On : k_Off);
            AddButton(column, row++, () => "Vida cheia", () =>
            {
                Health health = PlayerStats.Instance ? PlayerStats.Instance.GetComponent<Health>() : null;
                if (health)
                    health.Heal(health.MaxHealth);
            });
            AddButton(column, row++, () => "+500 Cronitas", () =>
            {
                if (PlayerWallet.Instance)
                    PlayerWallet.Instance.Add(500);
            });
            AddButton(column, row++, () => Toggle("Todas as armas (teste)", FindAnyObjectByType<WeaponTestMode>()),
                ToggleWeaponTest, null, () => FindAnyObjectByType<WeaponTestMode>() ? k_On : k_Off);
            AddButton(column, row++, () => "Carta aleatória", GiveRandomItem);
            AddButton(column, row++, () => PlayerTranslator.Owned ? "Tradutor: já tem" : "Dar o tradutor", () =>
            {
                if (PlayerTranslator.Instance)
                    PlayerTranslator.Instance.Set(true);
            });
            AddButton(column, row++, () => "Chamar o Méton (loja)", () =>
            {
                Close();
                if (!MerchantNpc.SpawnNearPlayer())
                    Say("O Méton não conseguiu aparecer aqui");
            });
            AddButton(column, row++, () => "Voltar ao começo", () =>
            {
                Close();
                TeleportPlayer(PlayerStart ? PlayerStart : transform);
            });
        }

        void ToggleWeaponTest()
        {
            var existing = FindAnyObjectByType<WeaponTestMode>();
            if (existing)
            {
                Destroy(existing.gameObject);
                return;
            }

            var test = new GameObject("TesteDeArmas").AddComponent<WeaponTestMode>();
            test.Catalog = Weapons;
            test.Targets = Array.Empty<WeaponTestMode.Target>();
            Say("Todas as armas: 1 a 5 trocam; F1 mostra o painel de dano");
        }

        void GiveRandomItem()
        {
            PlayerStats stats = PlayerStats.Instance;
            if (!stats || !stats.Catalog)
                return;
            List<ItemDefinition> items = stats.Catalog.Roll(1);
            if (items.Count == 0 || !items[0])
                return;
            stats.AddItem(items[0]);
            Say("Carta: " + items[0].DisplayName);
        }

        static void TeleportPlayer(Transform target)
        {
            if (!PlayerStats.Instance || !target)
                return;
            Transform player = PlayerStats.Instance.transform;
            var controller = player.GetComponent<CharacterController>();
            if (controller)
                controller.enabled = false;
            player.SetPositionAndRotation(target.position + Vector3.up * 0.2f, target.rotation);
            if (controller)
                controller.enabled = true;
        }

        // ---------- inimigos ----------

        void BuildEnemies(Transform column)
        {
            int row = 0;
            AddButton(column, row++, () => "Elite: " + (m_Elite == EliteModifier.None ? "nenhum" : m_Elite.ToString()),
                () => m_Elite = (EliteModifier)(((int)m_Elite + 1) % 4), null,
                () => m_Elite == EliteModifier.None ? k_Off : EliteAffix.ColorOf(m_Elite));
            AddButton(column, row++, () => "Matar todos", KillAll, null, () => new Color(1f, 0.55f, 0.5f));
            AddButton(column, row++, () => "Tirar os alvos", ClearDummies);
            row++;
            foreach (EnemyDefinition definition in Enemies)
            {
                if (!definition)
                    continue;
                EnemyDefinition d = definition;
                AddButton(column, row++, () => NameOf(d), () => Spawn(d, false, false), () => Spawn(d, false, true));
            }
        }

        void BuildBosses(Transform column)
        {
            int row = 0;
            foreach (EnemyDefinition definition in Bosses)
            {
                if (!definition)
                    continue;
                EnemyDefinition d = definition;
                AddButton(column, row++, () => NameOf(d), () => Spawn(d, true, false), null, () => new Color(1f, 0.7f, 0.55f));
            }

            if (row == 0)
                AddButton(column, row, () => "(nenhum chefe no projeto)", null);
        }

        static string NameOf(EnemyDefinition definition) =>
            !definition ? "" :
            !string.IsNullOrEmpty(definition.DisplayName) ? definition.DisplayName :
            definition.name.Replace("Inimigo_", "").Replace("Chefe_", "");

        void Spawn(EnemyDefinition definition, bool boss, bool dummy)
        {
            if (!definition || !definition.Prefab)
                return;
            Close();

            Vector3 position = boss && BossPoint ? GroundPoint(BossPoint.position, Vector3.up)
                : GroundPoint(m_AimPoint, m_AimNormal);
            Transform player = PlayerStats.Instance ? PlayerStats.Instance.transform : null;
            Vector3 toPlayer = player ? player.position - position : -Vector3.forward;
            toPlayer.y = 0f;
            Quaternion rotation = toPlayer.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toPlayer) : Quaternion.identity;

            GameObject enemy = definition.Pooled && !dummy
                ? PrefabPool.Get(definition.Prefab, position, rotation)
                : Instantiate(definition.Prefab, position, rotation);
            if (boss && Balance)
                enemy.transform.localScale *= Balance.BossScale;

            var stats = enemy.GetComponent<EnemyStats>();
            if (!stats)
                stats = enemy.AddComponent<EnemyStats>();
            if (!stats.Definition)
                stats.Definition = definition;
            stats.Configure(1f, 1f, boss, 1);
            if (!boss && !definition.Pooled && m_Elite != EliteModifier.None && Balance)
                EliteAffix.Apply(enemy, m_Elite, Balance);

            var health = enemy.GetComponent<Health>();
            m_Spawned.Add(enemy);
            if (dummy)
            {
                MakeDummy(enemy, health);
                Say(NameOf(definition) + " parado como alvo");
                return;
            }

            BeginFight();
            Say(NameOf(definition) + (boss ? " entrou no fundo da sala" : " chamado onde a mira apontava"));
            if (boss && health)
            {
                Boss = health;
                BossName = NameOf(definition);
                if (definition is BossDefinition data && data.TimeRewind == BossTimeRewind.DamageSlices)
                    BossTimeSlices.Attach(health, data.TimeSlice, data.TimeSliceReduction);
                VisorBanner.Show(BossName, "Sala de testes", BannerTone.Danger);
            }

            if (health)
            {
                // Fora de uma sala, as habilidades e a mira assistida só enxergam os alvos extras (sem isso a
                // Singularidade, o Disco, o Pisão etc. não pegavam os inimigos vivos da sala de testes)
                AimAssist.ExtraTargets.Add(health);

                // Abate como numa sala: baixa o multiplicador e solta Cronitas
                UnityEngine.Events.UnityAction onDie = null;
                onDie = () =>
                {
                    health.OnDie -= onDie;
                    AimAssist.ExtraTargets.Remove(health);
                    float baseHealth = health.MaxHealth / Mathf.Max(0.01f, stats.HealthMultiplier);
                    Vector3 center = enemy ? enemy.transform.position + Vector3.up : position;
                    TimeManager.RewardKill(definition, baseHealth, center);
                    ShopDirector.DropFor(definition, center, 1, stats.Elite != EliteModifier.None, boss);
                };
                health.OnDie += onDie;
            }
        }

        // Parado: só ficam vida, dano, ficha e ator (como os alvos do WeaponTestMode)
        void MakeDummy(GameObject root, Health health)
        {
            foreach (NavMeshAgent agent in root.GetComponentsInChildren<NavMeshAgent>(true))
                agent.enabled = false;
            foreach (Rigidbody body in root.GetComponentsInChildren<Rigidbody>(true))
                body.isKinematic = true;
            foreach (MonoBehaviour behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (!(behaviour is Health || behaviour is Damageable || behaviour is EnemyStats ||
                      behaviour is DamageReporter || behaviour is Actor || behaviour is EnemySpriteView ||
                      behaviour is HitReaction))
                    behaviour.enabled = false;
            }

            if (health)
            {
                health.MaxHealth = DummyHealth;
                health.CurrentHealth = DummyHealth;
                AimAssist.ExtraTargets.Add(health);
            }

            root.name = "Alvo_" + root.name.Replace("(Clone)", "");
            m_Dummies.Add(new Dummy { Root = root, Health = health, LastHit = -999f });
        }

        void KillAll()
        {
            foreach (GameObject go in m_Spawned.ToArray())
            {
                if (!go || IsDummy(go))
                    continue;
                var health = go.GetComponent<Health>();
                if (health && health.CurrentHealth > 0f)
                    health.Kill();
            }
        }

        void ClearDummies()
        {
            foreach (Dummy dummy in m_Dummies)
            {
                if (dummy.Health)
                    AimAssist.ExtraTargets.Remove(dummy.Health);
                if (dummy.Root)
                    Destroy(dummy.Root);
            }

            m_Dummies.Clear();
        }

        // ---------- tempo ----------

        static void BeginFight()
        {
            TimeManager time = TimeManager.Instance;
            if (time && !time.Running)
                time.BeginCombat();
        }

        static void EndFight()
        {
            TimeManager time = TimeManager.Instance;
            if (!time)
                return;
            time.EndCombat();
            time.FreezeWorld();
        }

        void BuildTime(Transform column)
        {
            int row = 0;
            AddButton(column, row++, () =>
                {
                    TimeManager time = TimeManager.Instance;
                    return time && time.Running ? "Encerrar a luta (congela)" : "Começar a luta";
                },
                () =>
                {
                    TimeManager time = TimeManager.Instance;
                    if (time && time.Running)
                        EndFight();
                    else
                        BeginFight();
                }, null, () => TimeManager.Instance && TimeManager.Instance.Running ? k_On : k_Off);
            foreach (float multiplier in new[] { 1f, 2f, 3f, 4f, 5f, 6f })
            {
                float m = multiplier;
                AddButton(column, row++, () => $"Multiplicador {m:0}x", () =>
                {
                    BeginFight();
                    if (TimeManager.Instance)
                        TimeManager.Instance.SetMultiplier(m);
                }, null, () => Mathf.Abs(TimeManager.CurrentMultiplier - m) < 0.05f ? k_On : MenuKit.Text);
            }

            AddButton(column, row++, () => Toggle("Relógio parado", TimeManager.Instance && TimeManager.Instance.DebugPaused),
                () =>
                {
                    if (TimeManager.Instance)
                        TimeManager.Instance.DebugPaused = !TimeManager.Instance.DebugPaused;
                }, null, () => TimeManager.Instance && TimeManager.Instance.DebugPaused ? k_On : k_Off);
        }

        // ---------- efeitos ----------

        void BuildEffects(Transform column)
        {
            int row = 0;
            void Effect(string name, Action<Vector3, Vector3> play)
            {
                AddButton(column, row++, () => name, () =>
                {
                    Close();
                    play(m_AimPoint, m_AimNormal);
                });
            }

            Effect("Explosão ciano", (p, n) => FxLibrary.Explosion(p, 3f, FxPalette.Cyan, true, false, n));
            Effect("Explosão azul (plasma)", (p, n) => FxLibrary.Explosion(p, 5f, FxPalette.Blue, true, false, n));
            Effect("Explosão âmbar", (p, n) => FxLibrary.Explosion(p, 3f, FxPalette.Amber, true, false, n));
            Effect("Explosão lilás", (p, n) => FxLibrary.Explosion(p, 3f, FxPalette.Lilac, true, false, n));
            Effect("Explosão musgo", (p, n) => FxLibrary.Explosion(p, 3f, FxPalette.Moss, true, false, n));
            Effect("Explosão no ar", (p, n) => FxLibrary.Explosion(p + n * 2.5f, 3f, FxPalette.Cyan, false));
            Effect("Impacto: pedra", (p, n) => FxLibrary.Impact(p, n, FxLibrary.Surface.Stone, FxPalette.Amber));
            Effect("Impacto: cristal", (p, n) => FxLibrary.Impact(p, n, FxLibrary.Surface.Crystal, FxPalette.Lilac));
            Effect("Impacto: planta", (p, n) => FxLibrary.Impact(p, n, FxLibrary.Surface.Plant, FxPalette.Moss));
            Effect("Impacto: metal", (p, n) => FxLibrary.Impact(p, n, FxLibrary.Surface.Metal, FxPalette.Amber));
            Effect("Impacto: energia", (p, n) => FxLibrary.Impact(p, n, FxLibrary.Surface.Energy, FxPalette.Cyan));
            Effect("Morte", (p, n) => FxLibrary.Death(p + Vector3.up, new Color(0.4f, 0.9f, 1f), 1f, false));
            Effect("Morte de cristal", (p, n) => FxLibrary.Death(p + Vector3.up, new Color(0.8f, 0.5f, 1f), 1.2f, true));
            Effect("Morte grande", (p, n) => FxLibrary.Death(p + Vector3.up * 2f, new Color(1f, 0.6f, 0.3f), 2.5f, false));
            Effect("Onda de choque", (p, n) => FxLibrary.GroundShock(p, 6f, FxPalette.Amber));
            Effect("Faíscas", (p, n) => FxLibrary.Sparks(p, n, FxPalette.Cyan, 24));
        }
    }
}
