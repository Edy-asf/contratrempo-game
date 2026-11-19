using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Icaro
{
    // Arsenal do menu principal (refeito em 2026-11-18, pedido do usuário), em duas telas:
    // - Lista: as armas em faixas à esquerda (miniatura, nome, função e estado) e, à direita, o cartão da arma em foco
    //   (nome, função, barras de dano, cadência, pente e recarga, quantas skins). Bloqueada (nunca comprada numa loja):
    //   silhueta preta, "???" e os números escondidos.
    // - Vitrine (Enter numa arma liberada): a arma grande no meio sobre um fundo próprio (ArsenalBackdrop na cor da arma,
    //   ou Resources/Armas/<Chave>/fundo.png), que se mexe com o mouse em camadas (fundo, brilho, poeira e a arma, que
    //   também gira um pouco para o lado do mouse e flutua; parado, ela balança sozinha), o nome e a função no alto, os
    //   números à direita e as skins embaixo (a original e as da ficha, WeaponDefinition.Skins): com o foco numa skin a
    //   arma troca para ela, Enter equipa (PlayerProfile.EquipSkin), Esc volta para a lista.
    // Arte da arma de lado: Resources/Armas/<Chave>/lateral.png e, por skin, Resources/Armas/<Chave>/skins/<id>.png
    // (ou o WeaponSkin.Preview); sem elas, a miniatura da loja (ShopArt.WeaponThumb) tingida pela cor da skin.
    // Aberto pelo CodexMenu no modo Arsenal.
    public class ArsenalMenu
    {
        static readonly Color k_Locked = new Color(0.02f, 0.025f, 0.035f, 1f);
        static readonly Color k_Fill = new Color(0.035f, 0.05f, 0.078f, 0.82f);
        static readonly Color k_FillLit = new Color(0.08f, 0.13f, 0.17f, 0.95f);
        static readonly Vector2 k_TopLeft = new Vector2(0f, 1f);
        static readonly Vector2 k_Middle = new Vector2(0.5f, 0.5f);

        // Lista
        static readonly Vector2 k_ListOrigin = new Vector2(96f, -270f);
        const float k_RowW = 700f;
        const float k_RowH = 92f;
        const float k_RowGap = 12f;
        static readonly Vector2 k_CardPosition = new Vector2(880f, -230f);
        static readonly Vector2 k_CardSize = new Vector2(940f, 700f);

        // Vitrine (posições a partir do meio da tela; o centro da arma bate com o dos anéis do fundo)
        static readonly Vector2 k_Stage =
            new Vector2(0f, (ArsenalBackdrop.Height * 0.5f - ArsenalBackdrop.CenterY) * ArsenalBackdrop.Scale);
        static readonly Vector2 k_ArtBox = new Vector2(980f, 400f);
        const float k_SkinTileW = 176f;
        const float k_SkinTileH = 132f;
        const float k_SkinGap = 14f;
        const float k_SkinRowBottom = 150f;

        static readonly Dictionary<int, Texture2D> s_Backdrops = new Dictionary<int, Texture2D>();
        static Texture2D s_Glow;

        // Faixa de arma da lista
        class Row : MenuKit.Control
        {
            public WeaponDefinition Weapon;
            public bool Unlocked;
            public Image Fill, Border, Bar;
            public RawImage Thumb;
            public TextMeshProUGUI Name;
            public CanvasGroup Group;
            public Vector2 Home;
            public float Born, Delay;
            public Action OnClick;
            float m_Lit, m_Flash;

            public override void Tick(MenuKit kit, bool focused, bool click, bool held, Vector2 mouse)
            {
                float dt = Time.unscaledDeltaTime;
                m_Lit = Mathf.Lerp(m_Lit, focused ? 1f : 0f, 1f - Mathf.Exp(-18f * dt));
                m_Flash = Mathf.MoveTowards(m_Flash, 0f, dt * 5f);
                Color tone = Unlocked ? Weapon.Color : MenuKit.Muted;
                Fill.color = Color.Lerp(Color.Lerp(k_Fill, k_FillLit, m_Lit), Color.white, m_Flash * 0.35f);
                Border.color = Color.Lerp(new Color(MenuKit.Muted.r, MenuKit.Muted.g, MenuKit.Muted.b, 0.4f),
                    new Color(tone.r, tone.g, tone.b, 1f), m_Lit);
                Bar.rectTransform.sizeDelta = new Vector2(Mathf.Lerp(4f, 10f, m_Lit), k_RowH);
                Name.color = Color.Lerp(Unlocked ? MenuKit.Text : MenuKit.Muted, Color.white, m_Lit);

                // Entra deslizando da esquerda, em cascata; com o foco, avança um pouco
                float t = Mathf.Clamp01((Time.unscaledTime - Born - Delay) / 0.25f);
                float enter = 1f - Mathf.Pow(1f - t, 3f);
                Group.alpha = Mathf.Ceil(t * 4f) / 4f;
                Rect.anchoredPosition = Home + new Vector2(Mathf.Round(-60f * (1f - enter) + 18f * m_Lit), 0f);
                if (click)
                    Activate(kit);
            }

            public override void Activate(MenuKit kit)
            {
                m_Flash = 1f;
                OnClick?.Invoke();
            }
        }

        // Cartão de skin da vitrine (Skin nulo = a original)
        class SkinTile : MenuKit.Control
        {
            public WeaponSkin Skin;
            public bool Owned, Equipped;
            public RawImage Preview;
            public Image Fill, Border, Line;
            public TextMeshProUGUI Name;
            public CanvasGroup Group;
            public float Born, Delay;
            public Action OnClick;
            float m_Lit, m_Flash;

            public override void Tick(MenuKit kit, bool focused, bool click, bool held, Vector2 mouse)
            {
                float dt = Time.unscaledDeltaTime;
                m_Lit = Mathf.Lerp(m_Lit, focused ? 1f : 0f, 1f - Mathf.Exp(-18f * dt));
                m_Flash = Mathf.MoveTowards(m_Flash, 0f, dt * 4f);
                Color edge = Equipped ? MenuKit.Accent : Owned ? MenuKit.Text : MenuKit.Muted;
                Fill.color = Color.Lerp(Color.Lerp(k_Fill, k_FillLit, m_Lit), Color.white, m_Flash * 0.4f);
                Border.color = Color.Lerp(new Color(edge.r, edge.g, edge.b, Equipped ? 0.8f : 0.4f), Color.white, m_Lit);
                Name.color = Color.Lerp(Owned ? MenuKit.Text : MenuKit.Muted, Color.white, m_Lit);
                Rect.localScale = Vector3.one * (1f + 0.06f * m_Lit);

                float t = Mathf.Clamp01((Time.unscaledTime - Born - Delay) / 0.2f);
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

        struct Mote
        {
            public RectTransform Rect;
            public Image Image;
            public Vector2 Home;
            public float Depth, Phase, Speed;
        }

        readonly MenuKit m_Kit = new MenuKit { Spatial = true };
        readonly List<Row> m_Rows = new List<Row>();
        readonly List<SkinTile> m_SkinTiles = new List<SkinTile>();
        readonly List<Mote> m_Motes = new List<Mote>();
        Transform m_Parent;
        RectTransform m_Root;
        Action m_Back;
        float m_Born;
        WeaponDefinition m_Weapon; // na vitrine

        // Cartão da lista
        RectTransform m_Card;
        RectTransform m_CardDetail;
        Row m_CardFor;
        RawImage m_CardThumb;

        // Vitrine
        RectTransform m_Backdrop, m_Glow, m_Shadow, m_Stage;
        RawImage m_Art;
        bool m_ArtReady;
        SkinTile m_Previewed;
        TextMeshProUGUI m_SkinName, m_SkinInfo;
        Vector2 m_Look, m_LastMouse;
        float m_MouseIdle = 99f, m_Swap, m_RetryAt;
        Color m_ArtTint = Color.white;

        public void Build(Transform parent, Action back)
        {
            m_Parent = parent;
            m_Back = back;
            BuildList(null);
        }

        public void Destroy()
        {
            if (m_Root)
                UnityEngine.Object.Destroy(m_Root.gameObject);
            m_Root = null;
            m_Kit.Clear();
            m_Rows.Clear();
            m_SkinTiles.Clear();
            m_Motes.Clear();
        }

        public void Tick()
        {
            if (!m_Root)
                return;
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame && !m_Kit.Busy)
            {
                UiSounds.Play(UiSounds.Unclick, 0.7f);
                if (m_Weapon)
                    BuildList(m_Weapon);
                else
                    m_Back?.Invoke();
                return;
            }

            m_Kit.Tick();
            if (!m_Root)
                return;

            if (m_Weapon)
                TickShowcase();
            else
                TickList();
        }

        // ---------- montagem comum ----------

        RectTransform NewRoot(string name)
        {
            Destroy();
            m_Born = Time.unscaledTime;
            m_Root = ItemUI.Rect(name, m_Parent, k_Middle, Vector2.zero, Vector2.zero);
            m_Root.anchorMin = Vector2.zero;
            m_Root.anchorMax = Vector2.one;
            m_Root.sizeDelta = Vector2.zero;
            return m_Root;
        }

        static string Key(WeaponDefinition weapon) =>
            weapon.name.StartsWith("Arma_") ? weapon.name.Substring(5) : weapon.name;

        // ---------- lista ----------

        void BuildList(WeaponDefinition focus)
        {
            m_Weapon = null;
            NewRoot("Arsenal");
            ItemUI.Fill("Escurecer", m_Root, 0f, new Color(MenuKit.Dark.r, MenuKit.Dark.g, MenuKit.Dark.b, 0.4f));
            MenuKit.LeftShade(m_Root, 1150f, 0.9f);
            MenuTitle.Create(m_Root, "ARSENAL", new Vector2(96f, -70f), 112f, GameMenus.TitleBlue, false);

            CodexCatalog codex = CodexCatalog.Instance;
            m_Card = MenuKit.Glass(m_Root, "Cartao", k_CardPosition, k_CardSize);
            if (!codex)
            {
                Text(m_Card, "Aviso", new Vector2(40f, -40f), new Vector2(860f, 80f), 24f, MenuKit.Muted, ItemFonts.Visor)
                    .text = "Falta o Resources/Codex (no Editor: Ícaro > Atualizar bestiário e arsenal).";
            }
            else
            {
                int unlocked = 0;
                foreach (WeaponDefinition weapon in codex.Weapons)
                    unlocked += weapon && codex.IsUnlocked(weapon) ? 1 : 0;
                Text(m_Root, "Secao", k_ListOrigin + new Vector2(0f, 40f), new Vector2(700f, 34f), 24f, MenuKit.Accent,
                    ItemFonts.VisorWide).text = $"ARMAS  {unlocked}/{codex.Weapons.Count}";

                int index = 0;
                foreach (WeaponDefinition weapon in codex.Weapons)
                {
                    if (!weapon)
                        continue;
                    BuildRow(codex, weapon, k_ListOrigin + new Vector2(0f, -index * (k_RowH + k_RowGap)), index * 0.05f);
                    index++;
                }
            }

            m_Kit.Strip(m_Root, "Voltar", -935f, () => m_Back?.Invoke(), 0.3f, 430f, 560f);
            MenuKit.Footer(m_Root,
                new[] { ("SETAS", "NAVEGAR"), ("ENTER", "VER ARMA E SKINS"), ("ESC", "VOLTAR") },
                MenuKit.VersionText);

            Row target = m_Rows.Find(r => r.Weapon == focus);
            if (target != null)
                m_Kit.FocusOn(target);
            else
                m_Kit.FocusFirst();
            ShowCard(target ?? (m_Rows.Count > 0 ? m_Rows[0] : null));
        }

        void BuildRow(CodexCatalog codex, WeaponDefinition weapon, Vector2 position, float delay)
        {
            bool open = codex.IsUnlocked(weapon);
            RectTransform rect = ItemUI.Rect("Arma_" + weapon.name, m_Root, k_TopLeft, position,
                new Vector2(k_RowW, k_RowH));
            var group = rect.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            var row = new Row
            {
                Rect = rect, Weapon = weapon, Unlocked = open, Group = group, Home = position, Born = m_Born,
                Delay = delay,
                Fill = ItemUI.Fill("Fundo", rect, 0f, k_Fill),
                Border = MenuKit.Sprite("Contorno", rect, MenuArt.Outline, k_Middle, k_Middle, Vector2.zero,
                    new Vector2(k_RowW, k_RowH), MenuKit.Muted, true),
                Bar = ItemUI.Panel("Faixa", rect, k_TopLeft, Vector2.zero, new Vector2(4f, k_RowH),
                    open ? weapon.Color : MenuKit.Muted),
            };

            // Miniatura (silhueta preta se bloqueada)
            Image box = ItemUI.Panel("Caixa", rect, new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(150f, 72f),
                new Color(0f, 0.02f, 0.04f, 0.5f));
            row.Thumb = ItemUI.Rect("Miniatura", box.transform, k_Middle, Vector2.zero, new Vector2(140f, 64f))
                .gameObject.AddComponent<RawImage>();
            row.Thumb.raycastTarget = false;
            row.Thumb.color = open ? Color.white : k_Locked;
            row.Thumb.enabled = false;
            if (!open)
                Question(box.rectTransform, 40f);

            row.Name = Text(rect, "Nome", new Vector2(196f, -14f), new Vector2(330f, 38f), 30f, MenuKit.Text,
                ItemFonts.VisorWide);
            row.Name.text = open ? weapon.DisplayName.ToUpperInvariant() : "???";
            TextMeshProUGUI role = Text(rect, "Funcao", new Vector2(196f, -54f), new Vector2(330f, 26f), 18f,
                MenuKit.Muted, ItemFonts.Visor);
            role.textWrappingMode = TextWrappingModes.NoWrap;
            role.overflowMode = TextOverflowModes.Ellipsis;
            role.text = open ? FirstSentence(weapon.Role) : "Bloqueada";

            int skins = weapon.Skins != null ? weapon.Skins.Count : 0;
            TextMeshProUGUI state = Text(rect, "Estado", new Vector2(540f, -32f), new Vector2(140f, 28f), 17f,
                MenuKit.Muted, ItemFonts.VisorWide);
            state.alignment = TextAlignmentOptions.MidlineRight;
            bool starter = weapon == CodexCatalog.Instance.StarterWeapon;
            state.color = open ? (starter ? MenuKit.Accent : MenuKit.Text) : MenuKit.Muted;
            state.text = !open ? "BLOQUEADA" : starter ? "INICIAL" : skins > 0 ? $"{skins} SKIN" + (skins > 1 ? "S" : "") : "";

            row.OnClick = () =>
            {
                if (!open)
                {
                    UiSounds.Play(UiSounds.Deny, 0.6f);
                    return;
                }
                UiSounds.Play(UiSounds.Confirm, 0.6f);
                m_Kit.Defer(() => BuildShowcase(weapon), 0.12f);
            };
            m_Kit.Add(row);
            m_Rows.Add(row);
        }

        void TickList()
        {
            if (m_Kit.Focused is Row row && row != m_CardFor)
                ShowCard(row);

            if (Time.unscaledTime < m_RetryAt)
                return;
            m_RetryAt = Time.unscaledTime + 0.2f;
            foreach (Row r in m_Rows)
            {
                if (!r.Thumb.enabled)
                    SetThumb(r.Thumb, r.Weapon, new Vector2(140f, 64f));
            }
            if (m_CardThumb && !m_CardThumb.enabled && m_CardFor != null)
                SetThumb(m_CardThumb, m_CardFor.Weapon, new Vector2(380f, 190f));
        }

        void ShowCard(Row row)
        {
            m_CardFor = row;
            if (m_CardDetail)
                UnityEngine.Object.Destroy(m_CardDetail.gameObject);
            m_CardDetail = ItemUI.Rect("Detalhe", m_Card, k_TopLeft, Vector2.zero, k_CardSize);
            m_CardThumb = null;
            if (row == null)
                return;

            WeaponDefinition weapon = row.Weapon;
            bool open = row.Unlocked;
            m_RetryAt = 0f;
            Image frame = ItemUI.Panel("Moldura", m_CardDetail, k_TopLeft, new Vector2(40f, -40f),
                new Vector2(420f, 220f), new Color(0f, 0.02f, 0.04f, 0.55f));
            m_CardThumb = ItemUI.Rect("Miniatura", frame.transform, k_Middle, Vector2.zero, new Vector2(380f, 190f))
                .gameObject.AddComponent<RawImage>();
            m_CardThumb.raycastTarget = false;
            m_CardThumb.color = open ? Color.white : k_Locked;
            m_CardThumb.enabled = false;
            if (!open)
                Question(frame.rectTransform, 110f);

            Text(m_CardDetail, "Nome", new Vector2(490f, -44f), new Vector2(420f, 48f), 38f, MenuKit.Text,
                ItemFonts.VisorWide).text = open ? weapon.DisplayName.ToUpperInvariant() : "???";
            TextMeshProUGUI role = Text(m_CardDetail, "Funcao", new Vector2(490f, -100f), new Vector2(420f, 160f), 22f,
                MenuKit.Muted, ItemFonts.Visor);
            role.text = open
                ? (weapon == CodexCatalog.Instance.StarterWeapon ? "Arma inicial. " : "") + weapon.Role
                : "Bloqueada. Compre esta arma numa loja do Méton, em qualquer run, para liberá-la aqui.";

            Stats(m_CardDetail, new Vector2(40f, -300f), 860f, weapon, open);

            int skins = weapon.Skins != null ? weapon.Skins.Count : 0;
            TextMeshProUGUI hint = Text(m_CardDetail, "Dica", new Vector2(40f, -600f), new Vector2(860f, 34f), 22f,
                open ? MenuKit.Accent : MenuKit.Muted, ItemFonts.VisorWide);
            hint.text = open
                ? $"[ENTER] VER A ARMA  ·  {(skins == 0 ? "SÓ A ORIGINAL" : $"{skins + 1} SKINS")}"
                : "BLOQUEADA";
        }

        // ---------- vitrine ----------

        void BuildShowcase(WeaponDefinition weapon)
        {
            m_Weapon = weapon;
            NewRoot("Arsenal_Vitrine");
            m_Look = Vector2.zero;
            m_MouseIdle = 99f;
            m_Previewed = null;

            // Fundo (com folga para o movimento), brilho, poeira, sombra e a arma
            ItemUI.Fill("Preto", m_Root, 0f, Color.black);
            m_Backdrop = ItemUI.Rect("Fundo", m_Root, k_Middle, Vector2.zero,
                new Vector2(ArsenalBackdrop.Width, ArsenalBackdrop.Height) * ArsenalBackdrop.Scale);
            var back = m_Backdrop.gameObject.AddComponent<RawImage>();
            back.raycastTarget = false;
            back.texture = BackdropFor(weapon);

            m_Glow = ItemUI.Rect("Brilho", m_Root, k_Middle, k_Stage, new Vector2(1100f, 760f));
            var glow = m_Glow.gameObject.AddComponent<RawImage>();
            glow.raycastTarget = false;
            glow.texture = GlowTexture();
            glow.color = new Color(weapon.Color.r, weapon.Color.g, weapon.Color.b, 0.28f);

            BuildMotes(weapon.Color);

            m_Shadow = ItemUI.Rect("Sombra", m_Root, k_Middle, k_Stage + new Vector2(0f, -230f), new Vector2(640f, 56f));
            var shadow = m_Shadow.gameObject.AddComponent<RawImage>();
            shadow.raycastTarget = false;
            shadow.texture = GlowTexture();
            shadow.color = new Color(0f, 0f, 0f, 0.7f);

            m_Stage = ItemUI.Rect("Palco", m_Root, k_Middle, k_Stage, k_ArtBox);
            m_Art = ItemUI.Rect("Arma", m_Stage, k_Middle, Vector2.zero, k_ArtBox).gameObject.AddComponent<RawImage>();
            m_Art.raycastTarget = false;
            m_Art.enabled = false;
            m_ArtReady = false;

            // Nome e função
            Text(m_Root, "Nome", new Vector2(96f, -56f), new Vector2(1100f, 80f), 66f, MenuKit.Text, ItemFonts.VisorWide)
                .text = weapon.DisplayName.ToUpperInvariant();
            Image line = ItemUI.Panel("Linha", m_Root, k_TopLeft, new Vector2(96f, -142f), new Vector2(120f, 4f),
                weapon.Color);
            line.raycastTarget = false;
            TextMeshProUGUI role = Text(m_Root, "Funcao", new Vector2(96f, -160f), new Vector2(560f, 120f), 22f,
                MenuKit.Muted, ItemFonts.Visor);
            role.text = (weapon == CodexCatalog.Instance.StarterWeapon ? "Arma inicial. " : "") + weapon.Role;

            // Números à direita
            RectTransform stats = MenuKit.Glass(m_Root, "Numeros", new Vector2(1440f, -60f), new Vector2(420f, 270f));
            Stats(stats, new Vector2(24f, -24f), 372f, weapon, true, compact: true);

            BuildSkins(weapon);

            m_Kit.Strip(m_Root, "Voltar", -935f, () => BuildList(m_Weapon), 0.3f, 430f, 560f);
            MenuKit.Footer(m_Root,
                new[] { ("A / D", "SKINS"), ("ENTER", "EQUIPAR"), ("MOUSE", "GIRAR A ARMA"), ("ESC", "VOLTAR") },
                MenuKit.VersionText);

            SkinTile equipped = m_SkinTiles.Find(t => t.Equipped);
            if (equipped != null)
                m_Kit.FocusOn(equipped);
            else
                m_Kit.FocusFirst();
        }

        void BuildSkins(WeaponDefinition weapon)
        {
            var skins = new List<WeaponSkin> { null };
            if (weapon.Skins != null)
            {
                foreach (WeaponSkin skin in weapon.Skins)
                {
                    if (skin != null)
                        skins.Add(skin);
                }
            }

            string equippedId = PlayerProfile.EquippedSkin(weapon.name);
            bool anyEquipped = false;
            foreach (WeaponSkin skin in skins)
                anyEquipped |= skin != null && Owns(skin) && skin.Id == equippedId;

            var bottom = new Vector2(0.5f, 0f);
            float total = skins.Count * k_SkinTileW + (skins.Count - 1) * k_SkinGap;
            int owned = 0;
            foreach (WeaponSkin skin in skins)
                owned += skin == null || Owns(skin) ? 1 : 0;

            TextMeshProUGUI header = TextAt(m_Root, "Skins", bottom,
                new Vector2(-total * 0.5f + 200f, k_SkinRowBottom + k_SkinTileH + 16f), new Vector2(400f, 30f), 22f,
                MenuKit.Accent, ItemFonts.VisorWide);
            header.alignment = TextAlignmentOptions.BottomLeft;
            header.text = $"SKINS  {owned}/{skins.Count}";
            m_SkinName = TextAt(m_Root, "SkinNome", bottom, new Vector2(0f, k_SkinRowBottom + k_SkinTileH + 96f),
                new Vector2(900f, 40f), 32f, MenuKit.Text, ItemFonts.VisorWide);
            m_SkinName.alignment = TextAlignmentOptions.Bottom;
            m_SkinInfo = TextAt(m_Root, "SkinInfo", bottom, new Vector2(0f, k_SkinRowBottom + k_SkinTileH + 58f),
                new Vector2(1100f, 30f), 20f, MenuKit.Muted, ItemFonts.Visor);
            m_SkinInfo.alignment = TextAlignmentOptions.Bottom;

            for (int i = 0; i < skins.Count; i++)
            {
                WeaponSkin skin = skins[i];
                bool own = skin == null || Owns(skin);
                bool on = skin == null ? !anyEquipped : own && skin.Id == equippedId;
                float x = -total * 0.5f + k_SkinTileW * 0.5f + i * (k_SkinTileW + k_SkinGap);
                RectTransform rect = ItemUI.Rect("Skin_" + (skin != null ? skin.Id : "Original"), m_Root, bottom,
                    new Vector2(x, k_SkinRowBottom + k_SkinTileH * 0.5f), new Vector2(k_SkinTileW, k_SkinTileH));
                rect.pivot = k_Middle;
                var group = rect.gameObject.AddComponent<CanvasGroup>();
                group.alpha = 0f;
                var tile = new SkinTile
                {
                    Rect = rect, Skin = skin, Owned = own, Equipped = on, Group = group, Born = m_Born,
                    Delay = 0.2f + i * 0.05f,
                    Fill = ItemUI.Fill("Fundo", rect, 0f, k_Fill),
                    Border = MenuKit.Sprite("Contorno", rect, MenuArt.Outline, k_Middle, k_Middle, Vector2.zero,
                        new Vector2(k_SkinTileW, k_SkinTileH), MenuKit.Muted, true),
                };
                tile.Line = ItemUI.Panel("Linha", rect, Vector2.zero, Vector2.zero, new Vector2(k_SkinTileW, 3f),
                    on ? MenuKit.Accent : own ? weapon.Color : MenuKit.Muted);

                // Prévia: a da skin, ou a arma tingida
                RawImage preview = ItemUI.Rect("Previa", rect, new Vector2(0.5f, 1f), new Vector2(0f, -10f),
                    new Vector2(150f, 66f)).gameObject.AddComponent<RawImage>();
                preview.raycastTarget = false;
                tile.Preview = preview;
                if (!SetSkinArt(preview, weapon, skin, new Vector2(150f, 66f), own))
                    preview.enabled = false;
                if (!own)
                    Question((RectTransform)preview.transform, 34f);

                tile.Name = MenuKit.Label("Nome", rect, new Vector2(0.5f, 0f), new Vector2(0f, 30f),
                    new Vector2(k_SkinTileW - 12f, 24f), 16f, TextAlignmentOptions.Center, MenuKit.Text,
                    ItemFonts.VisorWide);
                tile.Name.enableAutoSizing = true;
                tile.Name.fontSizeMin = 10f;
                tile.Name.fontSizeMax = 16f;
                tile.Name.text = skin != null ? skin.DisplayName.ToUpperInvariant() : "ORIGINAL";
                TextMeshProUGUI state = MenuKit.Label("Estado", rect, new Vector2(0.5f, 0f), new Vector2(0f, 8f),
                    new Vector2(k_SkinTileW - 12f, 20f), 13f, TextAlignmentOptions.Center,
                    on ? MenuKit.Accent : MenuKit.Muted, ItemFonts.Visor);
                state.text = on ? "EQUIPADA" : own ? "OBTIDA" : "BLOQUEADA";

                tile.OnClick = () => Equip(weapon, tile);
                m_Kit.Add(tile);
                m_SkinTiles.Add(tile);
            }

            if (skins.Count == 1)
            {
                TextMeshProUGUI empty = TextAt(m_Root, "Vazio", bottom,
                    new Vector2(k_SkinTileW * 0.5f + 30f + 260f, k_SkinRowBottom + k_SkinTileH * 0.5f - 15f),
                    new Vector2(520f, 30f), 20f, MenuKit.Muted, ItemFonts.Visor);
                empty.alignment = TextAlignmentOptions.MidlineLeft;
                empty.text = "Mais skins para esta arma em breve.";
            }
        }

        void Equip(WeaponDefinition weapon, SkinTile tile)
        {
            if (!tile.Owned)
            {
                UiSounds.Play(UiSounds.Deny, 0.6f);
                return;
            }
            if (tile.Equipped)
            {
                UiSounds.Play(UiSounds.Click, 0.5f);
                return;
            }

            UiSounds.Play(UiSounds.Confirm, 0.6f);
            PlayerProfile.EquipSkin(weapon.name, tile.Skin != null ? tile.Skin.Id : "");
            // Remonta a vitrine com o foco na skin equipada (sem refazer a entrada)
            float born = m_Born;
            BuildShowcase(weapon);
            m_Born = born - 10f;
            foreach (SkinTile t in m_SkinTiles)
                t.Born = m_Born;
            m_Swap = 1f;
        }

        void TickShowcase()
        {
            float dt = Time.unscaledDeltaTime;
            float time = Time.unscaledTime - m_Born;

            // Skin em foco: a arma troca para ela
            if (m_Kit.Focused is SkinTile focused && focused != m_Previewed)
            {
                m_Previewed = focused;
                m_ArtReady = false;
                m_Swap = 1f;
                WeaponSkin skin = focused.Skin;
                m_SkinName.text = skin != null ? skin.DisplayName.ToUpperInvariant() : "ORIGINAL";
                m_SkinInfo.text = SkinInfo(skin, focused.Owned, focused.Equipped);
                m_ArtTint = ArtTint(focused);
            }
            if (!m_ArtReady && m_Previewed != null)
                m_ArtReady = SetSkinArt(m_Art, m_Weapon, m_Previewed.Skin, k_ArtBox, m_Previewed.Owned);
            if (Time.unscaledTime >= m_RetryAt)
            {
                m_RetryAt = Time.unscaledTime + 0.2f;
                foreach (SkinTile tile in m_SkinTiles)
                {
                    if (!tile.Preview.enabled)
                        SetSkinArt(tile.Preview, m_Weapon, tile.Skin, new Vector2(150f, 66f), tile.Owned);
                }
            }

            // Olhar pelo mouse; parado por um tempo (ou sem mouse), a arma balança sozinha
            Mouse mouse = Mouse.current;
            Vector2 position = mouse != null ? mouse.position.ReadValue() : Vector2.zero;
            m_MouseIdle = mouse != null && (position - m_LastMouse).sqrMagnitude > 1f ? 0f : m_MouseIdle + dt;
            m_LastMouse = position;
            Vector2 idle = new Vector2(Mathf.Sin(time * 0.45f) * 0.35f, Mathf.Sin(time * 0.31f + 1f) * 0.25f);
            Vector2 pointer = new Vector2(
                Mathf.Clamp(position.x / Mathf.Max(1, Screen.width) * 2f - 1f, -1f, 1f),
                Mathf.Clamp(position.y / Mathf.Max(1, Screen.height) * 2f - 1f, -1f, 1f));
            float useIdle = mouse == null ? 1f : Mathf.Clamp01((m_MouseIdle - 3f) / 2f);
            Vector2 target = Vector2.Lerp(pointer, idle, useIdle);
            m_Look = Vector2.Lerp(m_Look, target, 1f - Mathf.Exp(-5f * dt));

            // Camadas: o fundo vai ao contrário do mouse, o brilho e a arma a favor
            float enter = 1f - Mathf.Pow(1f - Mathf.Clamp01(time / 0.5f), 3f);
            float bob = Mathf.Sin(time * 1.4f) * 7f;
            m_Backdrop.anchoredPosition = Snap(-m_Look * 18f);
            m_Glow.anchoredPosition = k_Stage + m_Look * 10f;
            m_Stage.anchoredPosition = k_Stage + new Vector2(m_Look.x * 38f + 140f * (1f - enter), m_Look.y * 22f + bob);
            m_Stage.localRotation = Quaternion.Euler(m_Look.y * 10f, -m_Look.x * 18f, m_Look.x * 2.5f);
            m_Swap = Mathf.MoveTowards(m_Swap, 0f, dt * 3.5f);
            m_Stage.localScale = Vector3.one * (1f - 0.05f * m_Swap);
            if (m_Art.enabled)
            {
                Color tint = m_ArtTint;
                m_Art.color = new Color(Mathf.Lerp(tint.r, 1f, m_Swap * 0.6f), Mathf.Lerp(tint.g, 1f, m_Swap * 0.6f),
                    Mathf.Lerp(tint.b, 1f, m_Swap * 0.6f), enter);
            }

            m_Shadow.anchoredPosition = k_Stage + new Vector2(m_Look.x * 14f, -230f);
            m_Shadow.localScale = new Vector3(1f - bob * 0.008f, 1f, 1f);

            for (int i = 0; i < m_Motes.Count; i++)
            {
                Mote mote = m_Motes[i];
                float y = Mathf.Repeat(mote.Home.y + 540f + time * mote.Speed, 1140f) - 570f;
                Vector2 p = new Vector2(mote.Home.x + Mathf.Sin(time * 0.7f + mote.Phase) * 10f, y);
                mote.Rect.anchoredPosition = Snap(p + m_Look * (12f + 46f * mote.Depth));
                Color c = mote.Image.color;
                c.a = (0.15f + 0.35f * mote.Depth) * (0.6f + 0.4f * Mathf.Round(Mathf.Sin(time * 2f + mote.Phase) * 0.5f + 0.5f));
                mote.Image.color = c;
            }
        }

        void BuildMotes(Color color)
        {
            var random = new System.Random(Key(m_Weapon).GetHashCode());
            for (int i = 0; i < 26; i++)
            {
                float depth = (float)random.NextDouble();
                float size = depth > 0.6f ? 8f : 4f;
                var home = new Vector2((float)random.NextDouble() * 1920f - 960f, (float)random.NextDouble() * 1080f - 540f);
                Image image = ItemUI.Panel("Poeira", m_Root, k_Middle, home, new Vector2(size, size),
                    new Color(Mathf.Lerp(color.r, 1f, 0.5f), Mathf.Lerp(color.g, 1f, 0.5f), Mathf.Lerp(color.b, 1f, 0.5f), 0f));
                m_Motes.Add(new Mote
                {
                    Rect = image.rectTransform, Image = image, Home = home, Depth = depth,
                    Phase = (float)random.NextDouble() * 6.28f, Speed = 6f + depth * 16f,
                });
            }
        }

        static string SkinInfo(WeaponSkin skin, bool owned, bool equipped)
        {
            if (skin == null)
                return equipped ? "Equipada. O visual de fábrica da arma." : "O visual de fábrica da arma. [ENTER] equipa.";
            string text = string.IsNullOrEmpty(skin.Description) ? "" : skin.Description + "  ";
            if (equipped)
                return text + "Equipada.";
            if (owned)
                return text + "[ENTER] equipa.";
            if (skin.Unlock == WeaponSkin.UnlockKind.Challenge && !string.IsNullOrEmpty(skin.UnlockHint))
                return text + "Desafio: " + skin.UnlockHint;
            return text + (skin.Price > 0 ? $"Bloqueada ({skin.Price})." : "Bloqueada. Em breve.");
        }

        static bool Owns(WeaponSkin skin) => skin.Unlock == WeaponSkin.UnlockKind.Default || PlayerProfile.OwnsSkin(skin.Id);

        Color ArtTint(SkinTile tile)
        {
            if (tile == null || tile.Skin == null)
                return Color.white;
            if (!tile.Owned)
                return k_Locked;
            return HasOwnArt(m_Weapon, tile.Skin) ? Color.white : tile.Skin.Tint;
        }

        // ---------- artes ----------

        // A arte de lado da skin, da arma ou a miniatura da loja; falso enquanto a miniatura ainda está sendo pintada
        static bool SetSkinArt(RawImage image, WeaponDefinition weapon, WeaponSkin skin, Vector2 box, bool owned)
        {
            Texture texture = null;
            Rect uv = new Rect(0f, 0f, 1f, 1f);
            Vector2 pixels = Vector2.zero;
            bool own = false;
            if (skin != null && !string.IsNullOrEmpty(skin.Id))
            {
                var file = Resources.Load<Texture2D>($"Armas/{Key(weapon)}/skins/{skin.Id}");
                if (file)
                {
                    texture = file;
                    pixels = new Vector2(file.width, file.height);
                    own = true;
                }
                else if (skin.Preview)
                {
                    FromSprite(skin.Preview, out texture, out uv, out pixels);
                    own = true;
                }
            }

            if (!texture)
            {
                var side = Resources.Load<Texture2D>($"Armas/{Key(weapon)}/lateral");
                if (side)
                {
                    texture = side;
                    pixels = new Vector2(side.width, side.height);
                }
                else
                {
                    Sprite thumb = ShopArt.WeaponThumb(weapon);
                    if (!thumb)
                        return false;
                    FromSprite(thumb, out texture, out uv, out pixels);
                }
            }

            image.rectTransform.sizeDelta = Fit(pixels, box);
            image.texture = Pixelated(texture, uv, image.rectTransform.sizeDelta);
            image.uvRect = uv;
            image.color = !owned ? k_Locked : own || skin == null ? Color.white : skin.Tint;
            image.enabled = true;
            return true;
        }

        static bool HasOwnArt(WeaponDefinition weapon, WeaponSkin skin) =>
            skin != null && (skin.Preview || !string.IsNullOrEmpty(skin.Id) &&
                Resources.Load<Texture2D>($"Armas/{Key(weapon)}/skins/{skin.Id}"));

        static void SetThumb(RawImage image, WeaponDefinition weapon, Vector2 box)
        {
            var side = Resources.Load<Texture2D>($"Armas/{Key(weapon)}/lateral");
            Texture texture;
            Rect uv = new Rect(0f, 0f, 1f, 1f);
            Vector2 pixels;
            if (side)
            {
                texture = side;
                pixels = new Vector2(side.width, side.height);
            }
            else
            {
                Sprite thumb = ShopArt.WeaponThumb(weapon);
                if (!thumb)
                    return;
                FromSprite(thumb, out texture, out uv, out pixels);
            }

            image.rectTransform.sizeDelta = Fit(pixels, box);
            image.texture = Pixelated(texture, uv, image.rectTransform.sizeDelta);
            image.uvRect = uv;
            image.enabled = true;
        }

        // Arte pintada inteira (lateral, skins) vira pixel art no tamanho em que aparece (pedido do usuário em
        // 2026-11-18); o Canvas tem 1080 de altura de referência, então o tamanho já está em pixels de 1080p.
        // Recortes de sprite (miniaturas da loja, já em pixel art) ficam como estão.
        static Texture Pixelated(Texture texture, Rect uv, Vector2 size) =>
            texture is Texture2D file && uv == new Rect(0f, 0f, 1f, 1f)
                ? WeaponPixelator.Get(file, size.y / 1080f)
                : texture;

        static void FromSprite(Sprite sprite, out Texture texture, out Rect uv, out Vector2 pixels)
        {
            texture = sprite.texture;
            Rect r = sprite.textureRect;
            uv = new Rect(r.x / texture.width, r.y / texture.height, r.width / texture.width, r.height / texture.height);
            pixels = r.size;
        }

        // Cabe na caixa mantendo a proporção; pixel art pequena cresce em escala inteira
        static Vector2 Fit(Vector2 pixels, Vector2 box)
        {
            if (pixels.x <= 0f || pixels.y <= 0f)
                return box;
            float scale = Mathf.Min(box.x / pixels.x, box.y / pixels.y);
            if (scale >= 1f)
                scale = Mathf.Floor(scale);
            return pixels * scale;
        }

        static Texture2D BackdropFor(WeaponDefinition weapon)
        {
            var custom = Resources.Load<Texture2D>($"Armas/{Key(weapon)}/fundo");
            if (custom)
                return custom;
            Color color = weapon.Color;
            int key = Mathf.RoundToInt(color.r * 255f) << 16 | Mathf.RoundToInt(color.g * 255f) << 8 |
                      Mathf.RoundToInt(color.b * 255f);
            if (s_Backdrops.TryGetValue(key, out Texture2D texture) && texture)
                return texture;
            texture = MakeTexture(ArsenalBackdrop.Paint(color.r, color.g, color.b), ArsenalBackdrop.Width,
                ArsenalBackdrop.Height, "Arsenal_Fundo");
            s_Backdrops[key] = texture;
            return texture;
        }

        static Texture2D GlowTexture()
        {
            if (!s_Glow)
                s_Glow = MakeTexture(ArsenalBackdrop.Glow(96), 96, 96, "Arsenal_Brilho");
            return s_Glow;
        }

        static Texture2D MakeTexture(byte[] pixels, int width, int height, string name)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };
            texture.LoadRawTextureData(pixels);
            texture.Apply(false, true);
            return texture;
        }

        // ---------- peças ----------

        // Barras relativas às outras armas do catálogo (20 blocos)
        static void Stats(RectTransform parent, Vector2 origin, float width, WeaponDefinition weapon, bool open,
            bool compact = false)
        {
            float maxDamage = 1f, maxRpm = 1f, maxMag = 1f, maxReload = 0.1f, minReload = 99f;
            foreach (WeaponDefinition w in CodexCatalog.Instance.Weapons)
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
            string damage = weapon.PelletsPerShot > 1 ? $"{weapon.PelletsPerShot} x {weapon.Damage:0}" : $"{weapon.Damage:0}";
            float reload = maxReload > minReload
                ? Mathf.Lerp(1f, 0.25f, (weapon.ReloadTime - minReload) / (maxReload - minReload))
                : 1f;
            var rows = new (string, string, float)[]
            {
                ("Dano", damage, dps / maxDamage),
                ("Cadência", $"{weapon.RoundsPerMinute:0} RPM", weapon.RoundsPerMinute / maxRpm),
                ("Pente", weapon.MagazineSize.ToString(), weapon.MagazineSize / maxMag),
                ("Recarga", $"{weapon.ReloadTime:0.0} s", reload),
            };

            float step = compact ? 58f : 64f;
            for (int i = 0; i < rows.Length; i++)
            {
                (string label, string value, float fraction) = rows[i];
                Vector2 p = origin + new Vector2(0f, -i * step);
                Text(parent, "Rotulo", p, new Vector2(width * 0.6f, 28f), compact ? 19f : 23f, MenuKit.Muted,
                    ItemFonts.Visor).text = label;
                TextMeshProUGUI number = Text(parent, "Valor", p, new Vector2(width, 28f), compact ? 20f : 24f,
                    MenuKit.Text, ItemFonts.Bold);
                number.alignment = TextAlignmentOptions.TopRight;
                number.text = open ? value : "?";

                int blocks = open ? Mathf.RoundToInt(Mathf.Clamp01(fraction) * 20f) : 0;
                float cell = Mathf.Floor(width / 20f);
                for (int b = 0; b < 20; b++)
                {
                    Image block = ItemUI.Panel("Bloco", parent, k_TopLeft, p + new Vector2(b * cell, -32f),
                        new Vector2(cell - 3f, 10f), b < blocks
                            ? new Color(weapon.Color.r, weapon.Color.g, weapon.Color.b, 0.95f)
                            : new Color(1f, 1f, 1f, 0.08f));
                    block.raycastTarget = false;
                }
            }
        }

        static string FirstSentence(string text)
        {
            if (string.IsNullOrEmpty(text))
                return "";
            int dot = text.IndexOf('.');
            return dot > 0 ? text.Substring(0, dot) : text;
        }

        static Vector2 Snap(Vector2 v) => new Vector2(Mathf.Round(v.x / 4f) * 4f, Mathf.Round(v.y / 4f) * 4f);

        static void Question(RectTransform box, float size)
        {
            TextMeshProUGUI mark = MenuKit.Label("Interrogacao", box, k_Middle, Vector2.zero, box.sizeDelta, size,
                TextAlignmentOptions.Center, new Color(MenuKit.Accent.r, MenuKit.Accent.g, MenuKit.Accent.b, 0.55f),
                ItemFonts.VisorWide);
            mark.rectTransform.anchorMin = mark.rectTransform.anchorMax = mark.rectTransform.pivot = k_Middle;
            mark.text = "?";
        }

        static TextMeshProUGUI Text(Transform parent, string name, Vector2 position, Vector2 size, float fontSize,
            Color color, TMP_FontAsset font) =>
            TextAt(parent, name, k_TopLeft, position, size, fontSize, color, font);

        static TextMeshProUGUI TextAt(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size,
            float fontSize, Color color, TMP_FontAsset font)
        {
            TextMeshProUGUI text = MenuKit.Label(name, parent, anchor, position, size, fontSize,
                anchor == k_TopLeft ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.Center, color, font);
            text.textWrappingMode = TextWrappingModes.Normal;
            return text;
        }
    }
}
