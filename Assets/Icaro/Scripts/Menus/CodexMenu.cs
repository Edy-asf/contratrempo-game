using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Icaro
{
    // Bestiário e Arsenal do menu principal (pedido do usuário em 2026-11-14), sobre o CodexCatalog e o perfil
    // (PlayerProfile). À esquerda uma grade de cartões (navegação em grade: setas, WASD ou mouse); à direita, o
    // painel de vidro com o cartão em foco.
    // - Bestiário: criaturas e chefes. Visto = descoberto (ProfileTracker): o retrato animado (Idle de frente, da folha
    //   de sprite), nome, bioma, vida e dano base, abates e a descrição. Não visto: silhueta preta com "?" e "???".
    // - Arsenal: as armas. Comprada alguma vez em qualquer run = desbloqueada (a inicial já vem): miniatura, função,
    //   barras de dano, cadência, pente e recarga (relativas às outras armas) e as skins dela (WeaponDefinition.Skins;
    //   obtida = Enter equipa ou volta à original). Não comprada: miniatura preta com "?" e os números escondidos.
    // Montado pelo GameMenus como uma página (como o SettingsMenu).
    public class CodexMenu
    {
        public enum Mode
        {
            Bestiary,
            Arsenal,
        }

        static readonly Vector2 k_GridOrigin = new Vector2(100f, -270f);
        static readonly Vector2 k_PanelPosition = new Vector2(840f, -230f);
        static readonly Vector2 k_PanelSize = new Vector2(980f, 700f);
        static readonly Color k_Locked = new Color(0.02f, 0.025f, 0.035f, 1f);
        static readonly Color k_TileFill = new Color(0.035f, 0.05f, 0.078f, 0.82f);
        static readonly Color k_Boss = new Color(1f, 0.42f, 0.36f);

        const float k_CreatureTile = 160f;
        const float k_CreatureLabel = 36f;
        const float k_WeaponTileW = 220f;
        const float k_WeaponTileH = 150f;
        const float k_Gap = 14f;

        // Cartão da grade (criatura, arma ou skin)
        class Tile : MenuKit.Control
        {
            public Image Fill;
            public Image Border;
            public Image Accent;
            public TextMeshProUGUI Label;
            public Image Thumb;
            public RawImage Portrait;
            public CodexCatalog.Creature Creature;
            public WeaponDefinition Weapon;
            public WeaponSkin Skin;
            public bool Unlocked;
            public Action OnClick;
            public float Delay;
            public CanvasGroup Group;
            public float Born;
            float m_Lit, m_Flash;

            public override void Tick(MenuKit kit, bool focused, bool click, bool held, Vector2 mouse)
            {
                float speed = 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime);
                m_Lit = Mathf.Lerp(m_Lit, focused ? 1f : 0f, speed);
                m_Flash = Mathf.MoveTowards(m_Flash, 0f, Time.unscaledDeltaTime * 5f);
                Color edge = Accent ? Accent.color : MenuKit.Accent;
                Border.color = Color.Lerp(new Color(MenuKit.Muted.r, MenuKit.Muted.g, MenuKit.Muted.b, 0.45f),
                    new Color(edge.r, edge.g, edge.b, 1f), m_Lit);
                Fill.color = Color.Lerp(k_TileFill, new Color(0.08f, 0.13f, 0.17f, 0.95f), m_Lit);
                Fill.color = Color.Lerp(Fill.color, Color.white, m_Flash * 0.4f);
                if (Label)
                    Label.color = Color.Lerp(Unlocked ? MenuKit.Text : MenuKit.Muted, Color.white, m_Lit);
                Rect.localScale = Vector3.one * (1f + 0.04f * m_Lit);

                // Entrada em cascata
                float t = Mathf.Clamp01((Time.unscaledTime - Born - Delay) / 0.18f);
                Group.alpha = Mathf.Ceil(t * 4f) / 4f;
                if (click)
                    Activate(kit);
            }

            public override void Activate(MenuKit kit)
            {
                m_Flash = 1f;
                OnClick?.Invoke();
            }
        }

        readonly MenuKit m_Kit = new MenuKit { Spatial = true };
        readonly List<Tile> m_Tiles = new List<Tile>();
        readonly List<Tile> m_SkinTiles = new List<Tile>();
        RectTransform m_Root;
        RectTransform m_Panel;
        RectTransform m_Detail;
        RectTransform m_Skins;
        Action m_Back;
        Mode m_Mode;
        Tile m_Shown;
        float m_Born;
        ArsenalMenu m_Arsenal;

        // Retrato animado do painel
        RawImage m_Portrait;
        EnemySpriteSet.Clip m_PortraitClip;
        EnemySpriteSet m_PortraitSet;

        // Miniatura da arma em pintura (chega depois)
        Image m_WeaponThumb;
        WeaponDefinition m_WeaponThumbFor;

        public void Build(Transform parent, Mode mode, Action back)
        {
            // O Arsenal tem tela própria (lista e vitrine das skins)
            if (mode == Mode.Arsenal)
            {
                m_Arsenal = new ArsenalMenu();
                m_Arsenal.Build(parent, back);
                return;
            }

            m_Mode = mode;
            m_Back = back;
            m_Born = Time.unscaledTime;
            m_Root = ItemUI.Rect(mode == Mode.Bestiary ? "Bestiario" : "Arsenal", parent, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);
            m_Root.anchorMin = Vector2.zero;
            m_Root.anchorMax = Vector2.one;
            m_Root.sizeDelta = Vector2.zero;

            ItemUI.Fill("Escurecer", m_Root, 0f, new Color(MenuKit.Dark.r, MenuKit.Dark.g, MenuKit.Dark.b, 0.4f));
            MenuKit.LeftShade(m_Root, 1150f, 0.9f);
            MenuTitle.Create(m_Root, mode == Mode.Bestiary ? "BESTIÁRIO" : "ARSENAL", new Vector2(96f, -70f), 112f,
                GameMenus.TitleBlue, false);

            m_Panel = MenuKit.Glass(m_Root, "Painel", k_PanelPosition, k_PanelSize);

            CodexCatalog codex = CodexCatalog.Instance;
            if (!codex)
            {
                Note(m_Panel, "Falta o Resources/Codex (no Editor: Ícaro > Atualizar bestiário e arsenal).");
            }
            else if (mode == Mode.Bestiary)
                BuildBestiary(codex);
            else
                BuildArsenal(codex);

            m_Kit.Strip(m_Root, "Voltar", -935f, Close, 0.3f, 430f, 560f);
            MenuKit.Footer(m_Root, mode == Mode.Bestiary
                ? new[] { ("SETAS", "NAVEGAR"), ("ESC", "VOLTAR") }
                : new[] { ("SETAS", "NAVEGAR"), ("ENTER", "EQUIPAR SKIN"), ("ESC", "VOLTAR") }, MenuKit.VersionText);

            m_Kit.FocusFirst();
            Show(m_Tiles.Count > 0 ? m_Tiles[0] : null);
        }

        public void Destroy()
        {
            m_Arsenal?.Destroy();
            m_Arsenal = null;
            if (m_Root)
                UnityEngine.Object.Destroy(m_Root.gameObject);
            m_Root = null;
            m_Kit.Clear();
            m_Tiles.Clear();
            m_SkinTiles.Clear();
        }

        public void Tick()
        {
            if (m_Arsenal != null)
            {
                m_Arsenal.Tick();
                return;
            }
            if (!m_Root)
                return;
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame && !m_Kit.Busy)
            {
                UiSounds.Play(UiSounds.Unclick, 0.7f);
                m_Back?.Invoke();
                return;
            }

            m_Kit.Tick();
            if (!m_Root)
                return;

            // O painel segue o cartão de criatura ou de arma em foco (nas skins, fica a arma delas)
            if (m_Kit.Focused is Tile tile && tile.Skin == null && tile != m_Shown)
                Show(tile);

            AnimatePortrait();
            RetryThumbs();
        }

        void Close()
        {
            m_Back?.Invoke();
        }

        // ---------- bestiário ----------

        void BuildBestiary(CodexCatalog codex)
        {
            var creatures = codex.Creatures.FindAll(c => c.Definition && !c.Boss);
            var bosses = codex.Creatures.FindAll(c => c.Definition && c.Boss);
            int seen = 0, seenBosses = 0;
            foreach (CodexCatalog.Creature c in creatures)
                seen += PlayerProfile.HasSeen(c.Key) ? 1 : 0;
            foreach (CodexCatalog.Creature c in bosses)
                seenBosses += PlayerProfile.HasSeen(c.Key) ? 1 : 0;

            const int columns = 4;
            float step = k_CreatureTile + k_Gap;
            float rowStep = k_CreatureTile + k_CreatureLabel + k_Gap;
            Section(m_Root, $"CRIATURAS  {seen}/{creatures.Count}", k_GridOrigin + new Vector2(0f, 40f));
            for (int i = 0; i < creatures.Count; i++)
            {
                var position = k_GridOrigin + new Vector2(i % columns * step, -(i / columns) * rowStep);
                CreatureTile(creatures[i], position, i * 0.035f);
            }

            int rows = Mathf.Max(1, Mathf.CeilToInt(creatures.Count / (float)columns));
            Vector2 bossOrigin = k_GridOrigin + new Vector2(0f, -rows * rowStep - 50f);
            Section(m_Root, $"CHEFES  {seenBosses}/{bosses.Count}", bossOrigin + new Vector2(0f, 40f));
            for (int i = 0; i < bosses.Count; i++)
            {
                var position = bossOrigin + new Vector2(i % columns * step, -(i / columns) * rowStep);
                CreatureTile(bosses[i], position, (creatures.Count + i) * 0.035f);
            }
        }

        void CreatureTile(CodexCatalog.Creature creature, Vector2 position, float delay)
        {
            bool seen = PlayerProfile.HasSeen(creature.Key);
            Tile tile = NewTile("Criatura_" + creature.Key, position, new Vector2(k_CreatureTile,
                k_CreatureTile + k_CreatureLabel), delay, creature.Boss ? k_Boss : MenuKit.Accent);
            tile.Creature = creature;
            tile.Unlocked = seen;

            RectTransform box = ItemUI.Rect("Retrato", tile.Rect, new Vector2(0.5f, 1f), new Vector2(0f, -6f),
                new Vector2(k_CreatureTile - 12f, k_CreatureTile - 12f));
            Portrait(box, creature.Sprite, seen, 0, out _);
            if (!seen)
                Question(box, 64f);

            tile.Label = MenuKit.Label("Nome", tile.Rect, new Vector2(0.5f, 0f), new Vector2(0f, 6f),
                new Vector2(k_CreatureTile - 10f, k_CreatureLabel - 6f), 17f, TextAlignmentOptions.Center, MenuKit.Text,
                ItemFonts.VisorWide);
            tile.Label.rectTransform.pivot = new Vector2(0.5f, 0f);
            tile.Label.enableAutoSizing = true;
            tile.Label.fontSizeMin = 11f;
            tile.Label.fontSizeMax = 17f;
            tile.Label.text = seen ? creature.Name.ToUpperInvariant() : "???";
            tile.OnClick = () => UiSounds.Play(seen ? UiSounds.Click : UiSounds.Deny, 0.6f);
        }

        void ShowCreature(CodexCatalog.Creature creature)
        {
            bool seen = PlayerProfile.HasSeen(creature.Key);
            RectTransform detail = ClearDetail();
            var topLeft = new Vector2(0f, 1f);

            Image frame = ItemUI.Panel("Moldura", detail, topLeft, new Vector2(40f, -40f), new Vector2(320f, 320f),
                new Color(0f, 0.02f, 0.04f, 0.55f));
            frame.rectTransform.pivot = topLeft;
            m_Portrait = Portrait(frame.rectTransform, creature.Sprite, seen, 0, out m_PortraitClip);
            m_PortraitSet = m_Portrait ? creature.Sprite : null;
            if (!seen)
                Question(frame.rectTransform, 120f);

            Color tone = creature.Boss ? k_Boss : MenuKit.Accent;
            Text(detail, "Nome", new Vector2(390f, -44f), new Vector2(560f, 48f), 38f, MenuKit.Text, ItemFonts.VisorWide)
                .text = seen ? creature.Name.ToUpperInvariant() : "???";
            string kind = creature.Boss ? "CHEFE" : "CRIATURA";
            Text(detail, "Tipo", new Vector2(390f, -100f), new Vector2(560f, 30f), 20f, tone, ItemFonts.VisorWide).text =
                seen ? $"{kind}  ·  {creature.Biome.ToUpperInvariant()}" : $"{kind}  ·  NÃO DESCOBERTO";

            EnemyDefinition definition = creature.Definition;
            var lines = new List<(string, string)>
            {
                ("Vida base", seen ? $"{definition.MaxHealth:0}" : "?"),
                ("Dano base", seen ? $"{definition.Damage:0}" : "?"),
                ("Abates", seen ? PlayerProfile.Kills(creature.Key).ToString() : "?"),
            };
            if (!creature.Boss)
                lines.Add(("Cronitas", seen ? definition.CronitaValue.ToString() : "?"));
            for (int i = 0; i < lines.Count; i++)
                Row(detail, new Vector2(390f, -160f - i * 48f), 540f, lines[i].Item1, lines[i].Item2);

            TextMeshProUGUI text = Text(detail, "Descricao", new Vector2(40f, -400f), new Vector2(900f, 260f), 25f,
                seen ? MenuKit.Text : MenuKit.Muted, ItemFonts.Visor);
            text.textWrappingMode = TextWrappingModes.Normal;
            text.lineSpacing = 12f;
            text.text = seen
                ? (string.IsNullOrEmpty(creature.Description) ? "Sem anotações." : creature.Description)
                : "Ainda não visto. Siga pela Via Aeônida para encontrá-lo.";
        }

        // ---------- arsenal ----------

        void BuildArsenal(CodexCatalog codex)
        {
            int unlocked = 0;
            foreach (WeaponDefinition weapon in codex.Weapons)
                unlocked += codex.IsUnlocked(weapon) ? 1 : 0;
            Section(m_Root, $"ARMAS  {unlocked}/{codex.Weapons.Count}", k_GridOrigin + new Vector2(0f, 40f));

            const int columns = 3;
            for (int i = 0; i < codex.Weapons.Count; i++)
            {
                WeaponDefinition weapon = codex.Weapons[i];
                if (!weapon)
                    continue;
                var position = k_GridOrigin + new Vector2(i % columns * (k_WeaponTileW + k_Gap),
                    -(i / columns) * (k_WeaponTileH + k_Gap));
                WeaponTile(codex, weapon, position, i * 0.04f);
            }
        }

        void WeaponTile(CodexCatalog codex, WeaponDefinition weapon, Vector2 position, float delay)
        {
            bool open = codex.IsUnlocked(weapon);
            Tile tile = NewTile("Arma_" + weapon.name, position, new Vector2(k_WeaponTileW, k_WeaponTileH), delay,
                open ? weapon.Color : MenuKit.Muted);
            tile.Weapon = weapon;
            tile.Unlocked = open;

            tile.Thumb = ItemUI.Panel("Miniatura", tile.Rect, new Vector2(0.5f, 1f), new Vector2(0f, -10f),
                new Vector2(k_WeaponTileW - 24f, k_WeaponTileH - 50f), open ? Color.white : k_Locked);
            tile.Thumb.preserveAspect = true;
            tile.Thumb.enabled = false;
            if (!open)
                Question(tile.Thumb.rectTransform, 56f);

            tile.Label = MenuKit.Label("Nome", tile.Rect, new Vector2(0.5f, 0f), new Vector2(0f, 8f),
                new Vector2(k_WeaponTileW - 16f, 30f), 18f, TextAlignmentOptions.Center, MenuKit.Text, ItemFonts.VisorWide);
            tile.Label.rectTransform.pivot = new Vector2(0.5f, 0f);
            tile.Label.text = open ? weapon.DisplayName.ToUpperInvariant() : "???";
            tile.OnClick = () => UiSounds.Play(open ? UiSounds.Click : UiSounds.Deny, 0.6f);
        }

        void ShowWeapon(WeaponDefinition weapon, bool open)
        {
            CodexCatalog codex = CodexCatalog.Instance;
            RectTransform detail = ClearDetail();
            var topLeft = new Vector2(0f, 1f);

            Image frame = ItemUI.Panel("Moldura", detail, topLeft, new Vector2(40f, -40f), new Vector2(420f, 220f),
                new Color(0f, 0.02f, 0.04f, 0.55f));
            frame.rectTransform.pivot = topLeft;
            m_WeaponThumb = ItemUI.Panel("Miniatura", frame.transform, new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(390f, 196f), open ? Color.white : k_Locked);
            m_WeaponThumb.preserveAspect = true;
            m_WeaponThumb.enabled = false;
            m_WeaponThumbFor = weapon;
            if (!open)
                Question(frame.rectTransform, 110f);

            Text(detail, "Nome", new Vector2(490f, -44f), new Vector2(460f, 48f), 38f, MenuKit.Text, ItemFonts.VisorWide)
                .text = open ? weapon.DisplayName.ToUpperInvariant() : "???";
            TextMeshProUGUI role = Text(detail, "Funcao", new Vector2(490f, -100f), new Vector2(450f, 160f), 22f,
                open ? MenuKit.Muted : MenuKit.Muted, ItemFonts.Visor);
            role.textWrappingMode = TextWrappingModes.Normal;
            role.text = open
                ? (weapon == codex.StarterWeapon ? "Arma inicial. " : "") + weapon.Role
                : "Bloqueada. Compre esta arma numa loja do Méton, em qualquer run, para liberá-la aqui.";

            // Barras relativas às outras armas do catálogo
            float maxDamage = 1f, maxRpm = 1f, maxMag = 1f, maxReload = 0.1f, minReload = 99f;
            foreach (WeaponDefinition w in codex.Weapons)
            {
                if (!w)
                    continue;
                maxDamage = Mathf.Max(maxDamage, w.DamagePerShot * w.RoundsPerMinute / 60f);
                maxRpm = Mathf.Max(maxRpm, w.RoundsPerMinute);
                maxMag = Mathf.Max(maxMag, w.MagazineSize);
                maxReload = Mathf.Max(maxReload, w.ReloadTime);
                minReload = Mathf.Min(minReload, w.ReloadTime);
            }

            float dps = weapon.DamagePerShot * weapon.RoundsPerMinute / 60f;
            string damage = weapon.PelletsPerShot > 1
                ? $"{weapon.PelletsPerShot} x {weapon.Damage:0}"
                : $"{weapon.Damage:0}";
            float reloadFraction = maxReload > minReload
                ? Mathf.Lerp(1f, 0.25f, (weapon.ReloadTime - minReload) / (maxReload - minReload))
                : 1f;
            Bar(detail, 0, "Dano", open ? damage : "?", open ? dps / maxDamage : 0f, weapon.Color);
            Bar(detail, 1, "Cadência", open ? $"{weapon.RoundsPerMinute:0} RPM" : "?",
                open ? weapon.RoundsPerMinute / maxRpm : 0f, weapon.Color);
            Bar(detail, 2, "Pente", open ? weapon.MagazineSize.ToString() : "?",
                open ? weapon.MagazineSize / maxMag : 0f, weapon.Color);
            Bar(detail, 3, "Recarga", open ? $"{weapon.ReloadTime:0.0} s" : "?", open ? reloadFraction : 0f,
                weapon.Color);

            BuildSkins(detail, weapon, open);
        }

        void Bar(RectTransform detail, int index, string label, string value, float fraction, Color color)
        {
            float y = -300f - index * 44f;
            Text(detail, "Rotulo", new Vector2(40f, y), new Vector2(200f, 34f), 23f, MenuKit.Muted, ItemFonts.Visor).text =
                label;
            var topLeft = new Vector2(0f, 1f);
            Image back = ItemUI.Panel("Barra", detail, topLeft, new Vector2(240f, y - 11f), new Vector2(500f, 12f),
                new Color(1f, 1f, 1f, 0.08f));
            back.rectTransform.pivot = topLeft;
            // Barra em blocos (20), como as das configurações
            int blocks = Mathf.RoundToInt(Mathf.Clamp01(fraction) * 20f);
            for (int i = 0; i < 20; i++)
            {
                Image block = ItemUI.Panel("Bloco", back.transform, new Vector2(0f, 0.5f), new Vector2(i * 25f + 1f, 0f),
                    new Vector2(22f, 12f), i < blocks ? new Color(color.r, color.g, color.b, 0.95f) : new Color(0, 0, 0, 0));
                block.rectTransform.pivot = new Vector2(0f, 0.5f);
            }
            TextMeshProUGUI number = Text(detail, "Valor", new Vector2(760f, y), new Vector2(180f, 34f), 24f,
                MenuKit.Text, ItemFonts.Bold);
            number.alignment = TextAlignmentOptions.MidlineRight;
            number.text = value;
        }

        // Skins da arma: cartões pequenos embaixo do painel (sem skins ainda, só o aviso)
        void BuildSkins(RectTransform detail, WeaponDefinition weapon, bool open)
        {
            foreach (Tile old in m_SkinTiles)
                m_Kit.Remove(old);
            m_SkinTiles.Clear();

            Text(detail, "Skins", new Vector2(40f, -490f), new Vector2(600f, 34f), 24f, MenuKit.Accent,
                ItemFonts.VisorWide).text = "SKINS";
            m_Skins = ItemUI.Rect("Skins", detail, new Vector2(0f, 1f), new Vector2(40f, -532f), new Vector2(900f, 130f));
            m_Skins.pivot = new Vector2(0f, 1f);

            if (weapon.Skins == null || weapon.Skins.Count == 0)
            {
                Text(m_Skins, "Vazio", Vector2.zero, new Vector2(900f, 34f), 22f, MenuKit.Muted, ItemFonts.Visor).text =
                    "Nenhuma skin para esta arma ainda. Em breve.";
                return;
            }
            if (!open)
            {
                Text(m_Skins, "Bloqueado", Vector2.zero, new Vector2(900f, 34f), 22f, MenuKit.Muted, ItemFonts.Visor)
                    .text = $"{weapon.Skins.Count} skin(s). Desbloqueie a arma para vê-las.";
                return;
            }

            string equipped = PlayerProfile.EquippedSkin(weapon.name);
            for (int i = 0; i < weapon.Skins.Count && i < 6; i++)
            {
                WeaponSkin skin = weapon.Skins[i];
                if (skin == null)
                    continue;
                bool owned = skin.Unlock == WeaponSkin.UnlockKind.Default || PlayerProfile.OwnsSkin(skin.Id);
                bool on = owned && equipped == skin.Id;
                Tile tile = NewTile("Skin_" + skin.Id, new Vector2(i * 150f, 0f), new Vector2(138f, 126f), i * 0.03f,
                    on ? MenuKit.Accent : owned ? MenuKit.Text : MenuKit.Muted, m_Skins);
                tile.Skin = skin;
                tile.Weapon = weapon;
                tile.Unlocked = owned;
                m_SkinTiles.Add(tile);

                Image preview = ItemUI.Panel("Previa", tile.Rect, new Vector2(0.5f, 1f), new Vector2(0f, -8f),
                    new Vector2(122f, 62f), owned ? skin.Tint : k_Locked);
                preview.rectTransform.pivot = new Vector2(0.5f, 1f);
                if (skin.Preview)
                {
                    preview.sprite = skin.Preview;
                    preview.preserveAspect = true;
                }
                if (!owned)
                    Question(preview.rectTransform, 36f);

                tile.Label = MenuKit.Label("Nome", tile.Rect, new Vector2(0.5f, 0f), new Vector2(0f, 26f),
                    new Vector2(130f, 24f), 15f, TextAlignmentOptions.Center, MenuKit.Text, ItemFonts.VisorWide);
                tile.Label.rectTransform.pivot = new Vector2(0.5f, 0f);
                tile.Label.enableAutoSizing = true;
                tile.Label.fontSizeMin = 10f;
                tile.Label.fontSizeMax = 15f;
                tile.Label.text = skin.DisplayName.ToUpperInvariant();
                TextMeshProUGUI state = MenuKit.Label("Estado", tile.Rect, new Vector2(0.5f, 0f), new Vector2(0f, 6f),
                    new Vector2(130f, 20f), 13f, TextAlignmentOptions.Center, on ? MenuKit.Accent : MenuKit.Muted,
                    ItemFonts.Visor);
                state.rectTransform.pivot = new Vector2(0.5f, 0f);
                state.text = on ? "EQUIPADA" : owned ? "OBTIDA" :
                    skin.Unlock == WeaponSkin.UnlockKind.Challenge && !string.IsNullOrEmpty(skin.UnlockHint)
                        ? skin.UnlockHint : "EM BREVE";

                tile.OnClick = () =>
                {
                    if (!owned)
                    {
                        UiSounds.Play(UiSounds.Deny, 0.6f);
                        return;
                    }
                    UiSounds.Play(UiSounds.Confirm, 0.6f);
                    PlayerProfile.EquipSkin(weapon.name, on ? "" : skin.Id);
                    Show(m_Shown, true);
                    m_Kit.FocusOn(m_SkinTiles.Find(t => t.Skin == skin));
                };
            }
        }

        // ---------- painel ----------

        void Show(Tile tile, bool force = false)
        {
            if (tile == m_Shown && !force)
                return;
            m_Shown = tile;
            m_Portrait = null;
            m_PortraitSet = null;
            m_WeaponThumb = null;
            if (tile == null)
            {
                ClearDetail();
                return;
            }
            if (tile.Creature != null)
                ShowCreature(tile.Creature);
            else if (tile.Weapon)
                ShowWeapon(tile.Weapon, tile.Unlocked);
        }

        RectTransform ClearDetail()
        {
            if (m_Detail)
                UnityEngine.Object.Destroy(m_Detail.gameObject);
            m_Detail = ItemUI.Rect("Detalhe", m_Panel, new Vector2(0f, 1f), Vector2.zero, k_PanelSize);
            m_Detail.pivot = new Vector2(0f, 1f);
            return m_Detail;
        }

        // O retrato do painel toca o Idle de frente no tempo sem escala
        void AnimatePortrait()
        {
            if (!m_Portrait || !m_PortraitSet || m_PortraitClip == null || m_PortraitClip.Frames <= 1)
                return;
            float time = Time.unscaledTime - m_Born;
            int frame = Mathf.FloorToInt(time * m_PortraitClip.Fps) % m_PortraitClip.Frames;
            Vector4 st = m_PortraitSet.CellST(m_PortraitClip.Row, frame);
            m_Portrait.uvRect = new Rect(st.z, st.w, st.x, st.y);
        }

        // As miniaturas das armas são pintadas numa thread e chegam alguns quadros depois
        void RetryThumbs()
        {
            foreach (Tile tile in m_Tiles)
            {
                if (!tile.Weapon || !tile.Thumb || tile.Thumb.enabled)
                    continue;
                Sprite sprite = ShopArt.WeaponThumb(tile.Weapon);
                if (!sprite)
                    continue;
                tile.Thumb.sprite = sprite;
                tile.Thumb.enabled = true;
            }

            if (m_WeaponThumb && !m_WeaponThumb.enabled && m_WeaponThumbFor)
            {
                Sprite sprite = ShopArt.WeaponThumb(m_WeaponThumbFor);
                if (sprite)
                {
                    m_WeaponThumb.sprite = sprite;
                    m_WeaponThumb.enabled = true;
                }
            }
        }

        // ---------- peças ----------

        Tile NewTile(string name, Vector2 position, Vector2 size, float delay, Color accent, Transform parent = null)
        {
            var topLeft = new Vector2(0f, 1f);
            RectTransform rect = ItemUI.Rect(name, parent ? parent : m_Root, topLeft, position, size);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position + new Vector2(size.x * 0.5f, -size.y * 0.5f);
            var group = rect.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            Image fill = ItemUI.Fill("Fundo", rect, 0f, k_TileFill);
            Image border = MenuKit.Sprite("Contorno", rect, MenuArt.Outline, new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), Vector2.zero, size, MenuKit.Muted, true);
            Image line = ItemUI.Panel("Linha", rect, new Vector2(0f, 0f), Vector2.zero, new Vector2(size.x, 3f), accent);
            line.rectTransform.pivot = Vector2.zero;
            var tile = new Tile
            {
                Rect = rect, Fill = fill, Border = border, Accent = line, Group = group, Delay = delay, Born = m_Born,
            };
            m_Kit.Add(tile);
            if (parent == null)
                m_Tiles.Add(tile);
            return tile;
        }

        // Quadro da folha de sprite (linha da frente) numa caixa, em escala inteira quando cabe; silhueta se trancado
        static RawImage Portrait(RectTransform box, EnemySpriteSet set, bool seen, int frame,
            out EnemySpriteSet.Clip clip)
        {
            clip = null;
            if (!set || !set.Atlas)
            {
                if (seen)
                {
                    TextMeshProUGUI none = MenuKit.Label("SemRetrato", box, new Vector2(0.5f, 0.5f), Vector2.zero,
                        box.sizeDelta, 16f, TextAlignmentOptions.Center, MenuKit.Muted, ItemFonts.Visor);
                    none.text = "SEM RETRATO";
                }
                else
                {
                    Image blank = ItemUI.Fill("Silhueta", box, box.sizeDelta.x * 0.2f, k_Locked);
                    blank.raycastTarget = false;
                }
                return null;
            }

            clip = set.Find("Idle") ?? (set.Clips.Count > 0 ? set.Clips[0] : null);
            int row = clip != null ? clip.Row : 0;
            Vector4 st = set.CellST(row, Mathf.Clamp(frame, 0, Mathf.Max(0, set.Columns - 1)));
            float scale = Mathf.Min(box.sizeDelta.x / set.CellWidth, box.sizeDelta.y / set.CellHeight);
            if (scale >= 1f)
                scale = Mathf.Floor(scale);
            var size = new Vector2(set.CellWidth, set.CellHeight) * scale;

            RectTransform rect = ItemUI.Rect("Sprite", box, new Vector2(0.5f, 0f), Vector2.zero, size);
            rect.pivot = new Vector2(0.5f, 0f);
            var image = rect.gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            image.texture = set.Atlas;
            image.uvRect = new Rect(st.z, st.w, st.x, st.y);
            image.color = seen ? Color.white : k_Locked;
            return image;
        }

        static void Question(RectTransform box, float size)
        {
            TextMeshProUGUI mark = MenuKit.Label("Interrogacao", box, new Vector2(0.5f, 0.5f), Vector2.zero,
                box.sizeDelta, size, TextAlignmentOptions.Center, new Color(MenuKit.Accent.r, MenuKit.Accent.g,
                    MenuKit.Accent.b, 0.55f), ItemFonts.VisorWide);
            mark.text = "?";
        }

        static void Section(Transform parent, string text, Vector2 position)
        {
            TextMeshProUGUI header = MenuKit.Label("Secao", parent, new Vector2(0f, 1f), position, new Vector2(700f, 34f),
                24f, TextAlignmentOptions.TopLeft, MenuKit.Accent, ItemFonts.VisorWide);
            header.rectTransform.pivot = new Vector2(0f, 1f);
            header.text = text;
        }

        static TextMeshProUGUI Text(Transform parent, string name, Vector2 position, Vector2 size, float fontSize,
            Color color, TMP_FontAsset font)
        {
            TextMeshProUGUI text = MenuKit.Label(name, parent, new Vector2(0f, 1f), position, size, fontSize,
                TextAlignmentOptions.TopLeft, color, font);
            text.rectTransform.pivot = new Vector2(0f, 1f);
            return text;
        }

        static void Row(Transform parent, Vector2 position, float width, string label, string value)
        {
            TextMeshProUGUI caption = Text(parent, "Rotulo", position, new Vector2(width, 40f), 23f, MenuKit.Muted,
                ItemFonts.Visor);
            caption.alignment = TextAlignmentOptions.MidlineLeft;
            caption.text = label;
            TextMeshProUGUI number = Text(parent, "Valor", position, new Vector2(width, 40f), 27f, MenuKit.Text,
                ItemFonts.Bold);
            number.alignment = TextAlignmentOptions.MidlineRight;
            number.text = value;
            Image line = ItemUI.Panel("Separador", parent, new Vector2(0f, 1f), position + new Vector2(0f, -42f),
                new Vector2(width, 1f), new Color(1f, 1f, 1f, 0.08f));
            line.rectTransform.pivot = new Vector2(0f, 1f);
        }

        static void Note(Transform parent, string text)
        {
            Text(parent, "Aviso", new Vector2(40f, -40f), new Vector2(900f, 80f), 24f, MenuKit.Muted, ItemFonts.Visor)
                .text = text;
        }
    }
}
