using System.Collections.Generic;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Icaro
{
    // Menu do modo livre (pedido do usuário em 2026-12-10; só no Editor e em builds de desenvolvimento, posto pelo
    // PlayerFreeMode). F3 abre e fecha (liga o modo livre se ele estiver desligado). No alto, o botão que troca entre
    // voar e andar no chão imortal. Em três colunas: Armas (clique dá a arma e põe na mão; com as duas mãos cheias, a da
    // mão sai, como na loja; uma que já carrega só vai para a mão), Cartas (clique esquerdo +1, direito −1, com a
    // quantidade e a descrição ao passar o mouse) e Habilidades (um botão por tecla de habilidade). Com o menu aberto o
    // cursor fica solto, e o Microgame não lê a mira nem o tiro.
    public class FreeModeMenu : MonoBehaviour
    {
        const float k_RefHeight = 1080f;

        bool m_Open;
        Vector2 m_ScrollWeapons, m_ScrollItems, m_ScrollAbilities;
        string m_Hover;
        string m_Message;
        float m_MessageUntil;

        GUIStyle m_Title, m_Button, m_Label, m_Small;
        Texture2D m_Back;

        PlayerFreeMode m_FreeMode;
        PlayerWeaponsManager m_Weapons;

        static readonly AbilityType[] s_Abilities =
        {
            AbilityType.TimeRewind, AbilityType.TimeSlow, AbilityType.Singularity, AbilityType.Glaive,
            AbilityType.Overdrive, AbilityType.PlasmaCannon, AbilityType.Stomp, AbilityType.Aegis, AbilityType.Decoy,
        };

        public bool IsOpen => m_Open;

        void Awake()
        {
            m_FreeMode = GetComponent<PlayerFreeMode>();
            m_Weapons = GetComponent<PlayerWeaponsManager>();
        }

        void OnDisable()
        {
            if (m_Open)
                SetOpen(false);
        }

        void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
                return;
            if (keyboard.f3Key.wasPressedThisFrame)
                SetOpen(!m_Open);

            // Telas do jogo que pausam (pausa, cartas, loja) têm prioridade
            if (m_Open && Time.timeScale <= 0f)
                SetOpen(false);

            if (m_Open)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        void SetOpen(bool open)
        {
            if (open == m_Open)
                return;
            if (open && Time.timeScale <= 0f)
                return;
            m_Open = open;
            if (open)
            {
                if (m_FreeMode && !m_FreeMode.Active)
                    m_FreeMode.SetActive(true);
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        void Say(string message)
        {
            m_Message = message;
            m_MessageUntil = Time.unscaledTime + 2.5f;
        }

        // ---------- dar ----------

        static WeaponCatalog Catalog()
        {
            if (PlayerArsenal.Instance && PlayerArsenal.Instance.Catalog)
                return PlayerArsenal.Instance.Catalog;
            TestRoom room = FindAnyObjectByType<TestRoom>();
            return room ? room.Weapons : null;
        }

        void GiveWeapon(WeaponDefinition weapon)
        {
            PlayerArsenal arsenal = PlayerArsenal.Instance;
            if (!arsenal || !weapon || !m_Weapons)
                return;
            if (arsenal.Owns(weapon))
            {
                WeaponController owned = m_Weapons.HasWeapon(weapon.WeaponPrefab);
                for (int i = 0; i < 9; i++)
                    if (m_Weapons.GetWeaponAtSlotIndex(i) == owned)
                    {
                        m_Weapons.SwitchToWeaponIndex(i);
                        break;
                    }
                Say($"{weapon.DisplayName} na mão");
                return;
            }

            Say(arsenal.Give(weapon) ? $"Arma: {weapon.DisplayName}" : $"Não deu para pegar {weapon.DisplayName}");
        }

        void ChangeItem(ItemDefinition item, bool add)
        {
            PlayerStats stats = PlayerStats.Instance;
            if (!stats || !item)
                return;
            if (add)
            {
                stats.AddItem(item);
                Say($"Carta: {item.DisplayName} (x{stats.CountOf(item)})");
            }
            else if (stats.RemoveItem(item))
                Say($"Tirou: {item.DisplayName} (x{stats.CountOf(item)})");
        }

        void EquipAbility(AbilityType type, int slot)
        {
            PlayerAbilities abilities = PlayerAbilities.Instance;
            if (!abilities)
                return;
            abilities.Equip(type, slot);
            string name = AbilitySettings.Current ? AbilitySettings.Current.NameOf(type) : type.ToString();
            Say($"{name} na tecla {GameSettings.KeyName(PlayerAbilities.KeyFor(slot))}");
        }

        // ---------- desenho ----------

        void Styles()
        {
            if (m_Title != null)
                return;
            m_Back = new Texture2D(1, 1);
            m_Back.SetPixel(0, 0, new Color(0.02f, 0.04f, 0.06f, 0.88f));
            m_Back.Apply();
            m_Title = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, richText = true };
            m_Label = new GUIStyle(GUI.skin.label) { fontSize = 17, richText = true, wordWrap = true };
            m_Small = new GUIStyle(GUI.skin.label) { fontSize = 15, richText = true, wordWrap = true };
            m_Button = new GUIStyle(GUI.skin.button) { fontSize = 17, richText = true, alignment = TextAnchor.MiddleLeft };
            m_Button.padding = new RectOffset(10, 10, 6, 6);
        }

        void OnGUI()
        {
            if (!m_Open)
                return;
            Styles();
            float scale = Screen.height / k_RefHeight;
            Matrix4x4 old = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float width = Screen.width / scale, height = k_RefHeight;

            var area = new Rect(40f, 40f, width - 80f, height - 80f);
            GUI.DrawTexture(area, m_Back);
            GUILayout.BeginArea(new Rect(area.x + 20f, area.y + 16f, area.width - 40f, area.height - 32f));
            m_Hover = null;

            GUILayout.BeginHorizontal();
            GUILayout.Label("<color=#7FE8FF>MODO LIVRE</color> · menu", m_Title);
            GUILayout.FlexibleSpace();
            bool grounded = m_FreeMode && m_FreeMode.Grounded;
            string mode = grounded ? "Modo: <b>no chão</b> (imortal) · trocar para voar" : "Modo: <b>voando</b> · trocar para o chão (imortal)";
            if (m_FreeMode && GUILayout.Button(mode, m_Button, GUILayout.Width(480f), GUILayout.Height(40f)))
                m_FreeMode.SetGrounded(!grounded);
            bool onlyAim = m_FreeMode && m_FreeMode.CrosshairOnly;
            if (m_FreeMode && GUILayout.Button(onlyAim ? "HUD: <b>só a mira</b> (J)" : "HUD: tudo · só a mira (J)", m_Button,
                    GUILayout.Width(270f), GUILayout.Height(40f)))
                m_FreeMode.SetCrosshairOnly(!onlyAim);
            if (GUILayout.Button("Fechar (F3)", m_Button, GUILayout.Width(150f), GUILayout.Height(40f)))
                SetOpen(false);
            GUILayout.EndHorizontal();
            GUILayout.Space(12f);

            float column = (area.width - 40f - 40f) / 3f;
            float listHeight = area.height - 32f - 60f - 90f;
            GUILayout.BeginHorizontal();
            DrawWeapons(column, listHeight);
            GUILayout.Space(20f);
            DrawItems(column, listHeight);
            GUILayout.Space(20f);
            DrawAbilities(column, listHeight);
            GUILayout.EndHorizontal();

            GUILayout.Space(8f);
            string info = m_Hover ?? (Time.unscaledTime < m_MessageUntil ? m_Message : null) ??
                          "Armas: clique dá e põe na mão · Cartas: esquerdo +1, direito −1 · Habilidades: escolha a tecla";
            GUILayout.Label(info, m_Label, GUILayout.Height(70f));
            GUILayout.EndArea();
            GUI.matrix = old;
        }

        void DrawWeapons(float width, float height)
        {
            GUILayout.BeginVertical(GUILayout.Width(width));
            GUILayout.Label("ARMAS", m_Title);
            m_ScrollWeapons = GUILayout.BeginScrollView(m_ScrollWeapons, GUILayout.Height(height));
            WeaponCatalog catalog = Catalog();
            PlayerArsenal arsenal = PlayerArsenal.Instance;
            if (catalog == null || catalog.Weapons == null)
                GUILayout.Label("Sem catálogo de armas nesta cena", m_Small);
            else
            {
                WeaponController active = arsenal ? arsenal.Active : null;
                foreach (WeaponDefinition weapon in catalog.Weapons)
                {
                    if (!weapon)
                        continue;
                    bool owned = arsenal && arsenal.Owns(weapon);
                    bool inHand = owned && active && m_Weapons && m_Weapons.HasWeapon(weapon.WeaponPrefab) == active;
                    string tag = inHand ? " <color=#7FE8FF>(na mão)</color>" : owned ? " <color=#9FD88F>(carrega)</color>" : "";
                    string hex = ColorUtility.ToHtmlStringRGB(weapon.Color);
                    if (GUILayout.Button($"<color=#{hex}>■</color> {weapon.DisplayName}{tag}", m_Button, GUILayout.Height(40f)))
                        GiveWeapon(weapon);
                    Hover($"<b>{weapon.DisplayName}</b> · {weapon.DamagePerShot:0} de dano · {weapon.RoundsPerMinute:0} RPM · " +
                          $"pente {weapon.MagazineSize}\n{weapon.Role}");
                }
            }
            GUILayout.EndScrollView();
            GUILayout.EndVertical();
        }

        void DrawItems(float width, float height)
        {
            GUILayout.BeginVertical(GUILayout.Width(width));
            GUILayout.Label("CARTAS", m_Title);
            m_ScrollItems = GUILayout.BeginScrollView(m_ScrollItems, GUILayout.Height(height));
            PlayerStats stats = PlayerStats.Instance;
            if (!stats || !stats.Catalog || stats.Catalog.Items == null)
                GUILayout.Label("Sem catálogo de cartas nesta cena", m_Small);
            else
            {
                var items = new List<ItemDefinition>();
                foreach (ItemDefinition item in stats.Catalog.Items)
                    if (item)
                        items.Add(item);
                items.Sort((a, b) => a.Rarity != b.Rarity ? a.Rarity.CompareTo(b.Rarity)
                    : string.CompareOrdinal(a.DisplayName, b.DisplayName));
                foreach (ItemDefinition item in items)
                {
                    int count = stats.CountOf(item);
                    string color = item.Rarity == ItemRarity.Raro ? "#FF8FE0" : item.Rarity == ItemRarity.Incomum ? "#8FD0FF" : "#E0E0E0";
                    string label = $"<color={color}>{item.DisplayName}</color>" + (count > 0 ? $"  <b>x{count}</b>" : "");
                    Rect rect = GUILayoutUtility.GetRect(new GUIContent(label), m_Button, GUILayout.Height(36f));
                    Event e = Event.current;
                    if (e.type == EventType.MouseDown && rect.Contains(e.mousePosition))
                    {
                        ChangeItem(item, e.button != 1);
                        e.Use();
                    }
                    GUI.Button(rect, label, m_Button);
                    if (rect.Contains(Event.current.mousePosition))
                        m_Hover = $"<b>{item.DisplayName}</b> ({item.Rarity}) · tem {count}\n{item.Description}";
                }
            }
            GUILayout.EndScrollView();
            GUILayout.EndVertical();
        }

        void DrawAbilities(float width, float height)
        {
            GUILayout.BeginVertical(GUILayout.Width(width));
            GUILayout.Label("HABILIDADES", m_Title);
            m_ScrollAbilities = GUILayout.BeginScrollView(m_ScrollAbilities, GUILayout.Height(height));
            PlayerAbilities abilities = PlayerAbilities.Instance;
            if (!abilities)
                GUILayout.Label("Sem habilidades nesta cena", m_Small);
            else
            {
                bool noCooldown = PlayerAbilities.NoCooldowns;
                if (GUILayout.Button(noCooldown ? "Sem recarga: <b>ligado</b>" : "Sem recarga: desligado", m_Button,
                        GUILayout.Height(36f)))
                    PlayerAbilities.NoCooldowns = !noCooldown;
                GUILayout.Space(6f);
                foreach (AbilityType type in s_Abilities)
                {
                    string name = AbilitySettings.Current ? AbilitySettings.Current.NameOf(type) : type.ToString();
                    GUILayout.BeginHorizontal();
                    string where = "";
                    for (int i = 0; i < PlayerAbilities.SlotCount; i++)
                        if (abilities.SlotAt(i) == type)
                            where = $" <color=#7FE8FF>[{GameSettings.KeyName(PlayerAbilities.KeyFor(i))}]</color>";
                    GUILayout.Label(name + where, m_Label, GUILayout.Height(36f));
                    for (int i = 0; i < PlayerAbilities.SlotCount; i++)
                        if (GUILayout.Button(GameSettings.KeyName(PlayerAbilities.KeyFor(i)), m_Button,
                                GUILayout.Width(56f), GUILayout.Height(36f)))
                            EquipAbility(type, i);
                    GUILayout.EndHorizontal();
                }
            }
            GUILayout.EndScrollView();
            GUILayout.EndVertical();
        }

        void Hover(string text)
        {
            if (Event.current.type == EventType.Repaint && GUILayoutUtility.GetLastRect().Contains(Event.current.mousePosition))
                m_Hover = text;
        }
    }
}
