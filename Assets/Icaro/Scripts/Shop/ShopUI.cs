using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.FPS.Game;
using Unity.FPS.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Icaro
{
    // Loja do Méton (refeita em 2026-11-13, pedido do usuário: "melhorar consideravelmente"). Pausa o jogo
    // (Time.timeScale = 0) com a cena desfocada atrás (MenuBackdropFx) e mostra:
    // - (o retrato do Méton com o balão de fala saiu em 2026-11-14, pedido do usuário; o código continua, desligado
    //   por k_HideMerchant);
    // - no meio, as ofertas: os itens como as cartas colecionáveis da escolha de cartas (ItemCardView) e as armas, a
    //   habilidade, o tradutor e os serviços em blocos com a arte em pixel (miniatura da arma, ícone da habilidade,
    //   ícones dos serviços), cada um com a placa do preço (cristal de Cronita; vermelho sem dinheiro) e a tecla;
    // - à direita, o painel de detalhes da oferta em foco (tipo, nome, descrição, barras da arma, onde entra, preço e
    //   o que falta);
    // - no alto, a carteira (o número desce contando nas compras e pisca em vermelho na falta) e, embaixo, o rodapé
    //   com as teclas.
    // Foco por setas/WASD (vai para a oferta mais perto naquela direção) ou pelo mouse; Enter, Espaço ou clique compram;
    // 1 a 9 e 0 compram direto; G, Esc ou "Sair" fecham. As ofertas entram em cascata de baixo; a compra pisca a
    // carta, carimba "VENDIDO" e manda cristais da carteira até ela; a recusa sacode a oferta. Tempo sem escala.
    // Também mostra o aviso "[G] Abrir loja" perto de um terminal (ShopTerminal com Interactive). O ShopDirector cria
    // este componente.
    public class ShopUI : MonoBehaviour
    {
        public static ShopUI Instance { get; private set; }

        public bool IsOpen { get; private set; }

        // ---------- medidas (tela de referência 1920 x 1080) ----------

        // Sem o Méton à esquerda (pedido do usuário em 2026-11-14), as ofertas ocupam a tela até o painel de detalhes
        const float k_OffersX = -230f;
        const float k_OffersWidth = 1340f;
        const float k_SectionTop = 372f;
        const float k_TileWidth = 136f;
        const float k_TileHeight = 200f;
        const float k_TileGap = 8f;
        const float k_CardGap = 26f;
        const float k_MaxCardScale = 0.9f;
        const float k_MaxTileScale = 1.25f;
        const float k_GroupGap = 48f;
        const float k_MinGroupWidth = 200f;
        const float k_PlateHeight = 38f;

        const float k_DealStart = 0.2f;
        const float k_DealStep = 0.055f;
        const float k_DealTime = 0.38f;
        const float k_OutroTime = 0.22f;

        const bool k_HideMerchant = true;

        static readonly Color k_Overlay = new Color(0.015f, 0.025f, 0.04f, 0.6f);
        static readonly Color k_TileBack = new Color(0.05f, 0.065f, 0.09f, 0.97f);
        static readonly Color k_PlateBack = new Color(0.02f, 0.03f, 0.045f, 0.95f);
        static readonly Color k_ServiceColor = new Color(0.4f, 0.85f, 1f);
        static readonly Color k_Cronita = new Color(0.55f, 0.9f, 1f);
        static readonly Color k_TooExpensive = new Color(1f, 0.35f, 0.3f);
        static readonly Color k_Sold = new Color(0.42f, 0.44f, 0.48f);
        static readonly Color k_Amber = new Color(1f, 0.74f, 0.35f);
        static readonly Color k_Stamp = new Color(0.95f, 0.32f, 0.3f);

        // ---------- falas do Méton ----------

        static readonly string[] k_Greet =
        {
            "Instantes frescos, colhidos agora mesmo. Escolha com calma: aqui o relógio não anda.",
            "Ah, o robô de novo! Tudo tem preço. O tempo, mais ainda.",
            "Mochila cheia, bolsos vazios. Vamos resolver as duas coisas?",
            "Cada gaveta guarda um instante. Abra os olhos, não as gavetas.",
        };

        static readonly string[] k_Bought =
        {
            "Bom negócio. Para mim, claro.",
            "Que te sirva bem, pequeno.",
            "Mais um instante bem gasto.",
            "Embrulhado no tempo. Não precisa agradecer.",
            "Escolha de quem sabe o que faz. Ou de quem tem sorte.",
        };

        static readonly string[] k_Poor =
        {
            "Cronitas, pequeno. Sem Cronitas, sem instantes.",
            "Volte com os bolsos mais pesados.",
            "Fiado eu não vendo. Nem ao tempo.",
        };

        static readonly string[] k_Owned =
        {
            "Você já tem isso. Não vendo o mesmo instante duas vezes.",
            "Esse já é seu, robô. Olhe de novo.",
        };

        static readonly string[] k_Leave =
        {
            "Até o próximo instante.",
            "O relógio volta a andar. Cuide-se.",
        };

        const string k_SoldOut = "Levou tudo! Volto a encher a mochila depois.";
        const string k_FullHealth = "Seu casco está inteiro. Guarde as Cronitas.";
        const string k_TranslatorBought =
            "Ah, excelente! Consegue processar o que eu digo agora? Méton, mercador de instantes.";

        // ---------- peças ----------

        class Slot
        {
            public ShopOffer Offer;
            public int Index;
            public RectTransform Root;
            public RectTransform Body;
            public CanvasGroup Group;
            public Vector2 FocusSize;
            public Vector2 FocusOffset;
            public ItemCardView Card;
            public Image Frame;
            public Image Band;
            public Image Flash;
            public Image Icon;
            public TextMeshProUGUI Letter;
            public TextMeshProUGUI Price;
            public Image PlateEdge;
            public Image Wash;
            public RectTransform Stamp;
            public CanvasGroup StampGroup;
            public float Delay;
            public bool Dealt;
            public float Focus;
            public float Shake;
            public float Punch;
            public float FlashAlpha;
            public float StampAge = -1f;
        }

        class Coin
        {
            public RectTransform Rect;
            public Vector2 From, To;
            public float Delay, Age, Arc, Spin;
        }

        Canvas m_PromptCanvas;
        TextMeshProUGUI m_Prompt;
        ShopTerminal m_PromptTerminal;

        Canvas m_Canvas;
        RectTransform m_CanvasRect;
        CanvasGroup m_All;
        Image m_OverlayImage;
        readonly List<Slot> m_Slots = new List<Slot>();
        readonly List<Coin> m_Coins = new List<Coin>();
        ShopTerminal m_Terminal;
        bool m_Merchant;
        bool m_Translated;
        float m_Clock;
        int m_Focused = -1;
        int m_LastFocused = -1;
        Vector2 m_LastMouse;
        bool m_Closing;
        float m_Outro;

        // Méton
        CanvasGroup m_Left;
        RectTransform m_Portrait;
        Image m_PortraitGlow;
        Image m_Halo;
        TextMeshProUGUI m_Name;
        TextMeshProUGUI m_Role;
        TextMeshProUGUI m_Speaker;
        DialogueText m_Line;
        CanvasGroup m_Speech;
        float m_LastBlip;
        float m_Hop = -1f;
        float m_LastRemark = -10f;
        string m_LastLine;

        // Carteira
        RectTransform m_Wallet;
        Image m_WalletCrystal;
        TextMeshProUGUI m_WalletValue;
        TextMeshProUGUI m_WalletTokens;
        float m_ShownCronitas;
        float m_WalletFlash;
        float m_WalletPulse;

        // Detalhes
        CanvasGroup m_Detail;
        TextMeshProUGUI m_DetailKind;
        TextMeshProUGUI m_DetailName;
        Image m_DetailLine;
        TextMeshProUGUI m_DetailBody;
        RectTransform m_Stats;
        TextMeshProUGUI[] m_StatLabels;
        Image[][] m_StatCells;
        TextMeshProUGUI m_DetailPrice;
        float m_TileScale = k_MaxTileScale;
        Slot m_Choosing;
        TextMeshProUGUI m_DetailStatus;
        int m_DetailFor = -2;
        int m_DetailVersion = -1;
        int m_Version;

        // Foco e botão de sair
        RectTransform m_Brackets;
        Image[] m_BracketParts;
        Vector2 m_BracketPos, m_BracketSize;
        RectTransform m_Close;
        Image m_CloseEdge;
        TextMeshProUGUI m_CloseText;

        void Awake()
        {
            Instance = this;
            m_PromptCanvas = ItemUI.CreateCanvas(transform, "AvisoLoja", 45);
            m_Prompt = ItemUI.Text("Aviso", m_PromptCanvas.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -120f),
                new Vector2(600f, 40f), 28f, TextAlignmentOptions.Center, k_Cronita);
            m_Prompt.fontStyle = FontStyles.Bold;
            m_Prompt.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            RestoreHud();
            if (Instance == this)
                Instance = null;
        }

        // ---------- aviso perto do terminal ----------

        public void SetPrompt(ShopTerminal terminal, bool near)
        {
            if (near)
                m_PromptTerminal = terminal;
            else if (m_PromptTerminal == terminal)
                m_PromptTerminal = null;

            bool show = m_PromptTerminal && !IsOpen;
            if (m_Prompt.gameObject.activeSelf != show)
                m_Prompt.gameObject.SetActive(show);
            if (show)
                m_Prompt.text = $"[{GameSettings.KeyName(GameSettings.ShopKey)}] " +
                                $"Abrir {m_PromptTerminal.Title.ToLowerInvariant()}";
        }

        // ---------- loja aberta ----------

        public void Open(ShopTerminal terminal)
        {
            if (IsOpen)
                return;
            m_Terminal = terminal;
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            float previousTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            var menu = FindAnyObjectByType<InGameMenuManager>();
            if (menu)
            {
                if (menu.MenuRoot)
                    menu.MenuRoot.SetActive(false);
                menu.enabled = false;
            }

            IsOpen = true;
            Pause();
            HideHud();
            WeaponSpriteHUD.Lower(this);
            MenuBackdropFx.Target = 1f;
            Build();
            UiSounds.Play(UiSounds.Whoosh, 0.45f, 0.9f);
            Say(Pick(k_Greet));

            // Espera soltar a tecla que abriu, para ela não fechar na hora
            while (AnyKeyHeld())
            {
                Pause();
                Tick(false);
                yield return null;
            }

            while (!m_Closing)
            {
                Pause();
                Tick(true);
                yield return null;
            }

            MenuBackdropFx.Target = 0f;
            UiSounds.Play(UiSounds.Whoosh, 0.35f, 1.2f);
            while (m_Outro < k_OutroTime || AnyKeyHeld())
            {
                Pause();
                m_Outro += Time.unscaledDeltaTime;
                m_All.alpha = Mathf.Ceil((1f - Mathf.Clamp01(m_Outro / k_OutroTime)) * 5f) / 5f;
                yield return null;
            }

            WeaponSpriteHUD.Raise(this);
            Clear();
            RestoreHud();
            IsOpen = false;
            Time.timeScale = previousTimeScale;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            if (menu)
                menu.enabled = true;
        }

        // O HUD do jogo (visor, mira, barras) some com a loja aberta (pedido do usuário em 2026-11-14): os Canvas
        // raiz ligados, fora os da loja e dos menus, são desligados e só esses voltam ao fechar
        readonly List<Canvas> m_HiddenHud = new List<Canvas>();

        void HideHud()
        {
            m_HiddenHud.Clear();
            foreach (Canvas canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!canvas.isRootCanvas || !canvas.enabled || canvas.transform.IsChildOf(transform) ||
                    canvas.GetComponentInParent<GameMenus>())
                    continue;
                canvas.enabled = false;
                m_HiddenHud.Add(canvas);
            }
        }

        void RestoreHud()
        {
            foreach (Canvas canvas in m_HiddenHud)
            {
                if (canvas)
                    canvas.enabled = true;
            }

            m_HiddenHud.Clear();
        }

        static void Pause()
        {
            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void Tick(bool input)
        {
            float dt = Time.unscaledDeltaTime;
            m_Clock += dt;
            if (input && m_Clock > k_DealStart)
                ReadInput();
            Animate(dt);
        }

        // ---------- entrada ----------

        void ReadInput()
        {
            Keyboard keyboard = Keyboard.current;
            if (m_Choosing != null && ReadChoice(keyboard))
                return;
            if (keyboard != null)
            {
                if (keyboard[GameSettings.ShopKey].wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame)
                {
                    Close();
                    return;
                }

                for (int i = 0; i < m_Slots.Count && i < 10; i++)
                {
                    // 1 a 9 e o 0 para a décima oferta
                    Key digit = i == 9 ? Key.Digit0 : Key.Digit1 + i, numpad = i == 9 ? Key.Numpad0 : Key.Numpad1 + i;
                    if (keyboard[digit].wasPressedThisFrame || keyboard[numpad].wasPressedThisFrame)
                    {
                        SetFocus(i);
                        Buy(m_Slots[i]);
                    }
                }

                if (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame)
                    Move(Vector2.left);
                if (keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame)
                    Move(Vector2.right);
                if (keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame)
                    Move(Vector2.up);
                if (keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame)
                    Move(Vector2.down);
                if ((keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame ||
                     keyboard.spaceKey.wasPressedThisFrame) && m_Focused >= 0)
                    Buy(m_Slots[m_Focused]);
            }

            Mouse mouse = Mouse.current;
            if (mouse == null)
                return;
            Vector2 position = mouse.position.ReadValue();
            bool moved = (position - m_LastMouse).sqrMagnitude > 4f;
            m_LastMouse = position;
            int under = -1;
            for (int i = 0; i < m_Slots.Count; i++)
            {
                if (ItemUI.MouseOver(m_Slots[i].Root))
                    under = i;
            }

            if (moved && under >= 0)
                SetFocus(under);
            if (!mouse.leftButton.wasPressedThisFrame)
                return;
            if (ItemUI.MouseOver(m_Close))
                Close();
            else if (under >= 0)
                Buy(m_Slots[under]);
            else if (m_Line && ItemUI.MouseOver((RectTransform)m_Speech.transform))
                m_Line.Complete();
        }

        // Escolha da tecla para a habilidade comprada com os dois espaços cheios: a tecla da habilidade (ou 1/2) troca;
        // Esc, G ou Backspace desistem; qualquer outra ação também desiste. Verdadeiro quando a tecla foi usada aqui.
        bool ReadChoice(Keyboard keyboard)
        {
            if (keyboard == null)
                return false;
            for (int i = 0; i < PlayerAbilities.SlotCount; i++)
            {
                if (keyboard[PlayerAbilities.KeyFor(i)].wasPressedThisFrame || keyboard[Key.Digit1 + i].wasPressedThisFrame ||
                    keyboard[Key.Numpad1 + i].wasPressedThisFrame)
                {
                    Slot slot = m_Choosing;
                    m_Choosing = null;
                    m_Version++;
                    Buy(slot, i);
                    return true;
                }
            }

            if (keyboard.escapeKey.wasPressedThisFrame || keyboard[GameSettings.ShopKey].wasPressedThisFrame ||
                keyboard.backspaceKey.wasPressedThisFrame)
            {
                CancelChoice();
                return true;
            }

            if (keyboard.anyKey.wasPressedThisFrame || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame))
                CancelChoice();
            return false;
        }

        void CancelChoice()
        {
            if (m_Choosing == null)
                return;
            m_Choosing = null;
            m_Version++;
            UiSounds.Play(UiSounds.Unclick, 0.5f);
        }

        void Close()
        {
            if (m_Closing)
                return;
            m_Closing = true;
            m_Outro = 0f;
            UiSounds.Play(UiSounds.Unclick, 0.6f);
        }

        void SetFocus(int index)
        {
            if (m_Choosing != null && index != m_Choosing.Index)
                CancelChoice();
            if (index == m_Focused || index < 0 || index >= m_Slots.Count)
                return;
            m_Focused = index;
            UiSounds.Play(UiSounds.Hover, 0.45f);
            Remark(m_Slots[index]);
        }

        // Vai para a oferta mais perto na direção pedida (o desvio para o lado pesa mais que a distância)
        void Move(Vector2 direction)
        {
            if (m_Slots.Count == 0)
                return;
            if (m_Focused < 0)
            {
                SetFocus(0);
                return;
            }

            Vector2 from = Center(m_Slots[m_Focused]);
            int best = -1;
            float bestScore = float.MaxValue;
            for (int i = 0; i < m_Slots.Count; i++)
            {
                if (i == m_Focused)
                    continue;
                Vector2 delta = Center(m_Slots[i]) - from;
                float along = Vector2.Dot(delta, direction);
                if (along < 10f)
                    continue;
                float side = Mathf.Abs(delta.x * direction.y - delta.y * direction.x);
                float score = along + side * 2.5f;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = i;
                }
            }

            if (best >= 0)
                SetFocus(best);
        }

        static Vector2 Center(Slot slot) => slot.Root.anchoredPosition + slot.FocusOffset;

        static bool AnyKeyHeld()
        {
            Mouse mouse = Mouse.current;
            Keyboard keyboard = Keyboard.current;
            if (mouse != null && mouse.leftButton.isPressed)
                return true;
            if (keyboard == null)
                return false;
            if (keyboard[GameSettings.ShopKey].isPressed || keyboard.escapeKey.isPressed ||
                keyboard.enterKey.isPressed || keyboard.spaceKey.isPressed)
                return true;
            for (int i = 0; i < 10; i++)
            {
                Key digit = i == 9 ? Key.Digit0 : Key.Digit1 + i, numpad = i == 9 ? Key.Numpad0 : Key.Numpad1 + i;
                if (keyboard[digit].isPressed || keyboard[numpad].isPressed)
                    return true;
            }

            return false;
        }

        // ---------- compras ----------

        static int PriceOf(ShopOffer offer)
        {
            ShopSettings s = ShopDirector.Settings;
            int basePrice = offer.Kind switch
            {
                ShopOffer.OfferKind.Item => offer.Item ? s.ItemPrice(offer.Item.Rarity) : 0,
                ShopOffer.OfferKind.Weapon => offer.Weapon ? offer.Weapon.Price : 0,
                ShopOffer.OfferKind.Ability => AbilitySettings.Current.PriceOf(offer.Ability),
                ShopOffer.OfferKind.Translator => DialogueSettings.Current.TranslatorPrice,
                ShopOffer.OfferKind.Heal => s.HealPrice,
                ShopOffer.OfferKind.Reroll => s.RerollPrice,
                _ => 0,
            };
            return s.Inflate(basePrice);
        }

        // Motivo de não poder comprar (sem contar o dinheiro), ou null
        static string Blocked(ShopOffer offer)
        {
            switch (offer.Kind)
            {
                case ShopOffer.OfferKind.Heal:
                    var health = PlayerStats.Instance ? PlayerStats.Instance.GetComponent<Health>() : null;
                    return health && health.CurrentHealth >= health.MaxHealth ? "Vida já está cheia" : null;
                case ShopOffer.OfferKind.Weapon:
                    PlayerArsenal arsenal = PlayerArsenal.Instance;
                    return !arsenal || arsenal.Owns(offer.Weapon) ? "Você já carrega esta arma" : null;
                case ShopOffer.OfferKind.Ability:
                    PlayerAbilities abilities = PlayerAbilities.Instance;
                    return !abilities || abilities.Owns(offer.Ability) ? "Você já tem esta habilidade" : null;
                case ShopOffer.OfferKind.Translator:
                    return !PlayerTranslator.Instance || PlayerTranslator.Owned ? "Você já tem a Matriz" : null;
                default:
                    return null;
            }
        }

        // abilitySlot: com os dois espaços de habilidade cheios, a tecla que a habilidade comprada ocupa (-1 = perguntar)
        void Buy(Slot slot, int abilitySlot = -1)
        {
            ShopOffer offer = slot.Offer;
            PlayerWallet wallet = PlayerWallet.Instance;
            if (offer.Sold || !wallet || !slot.Dealt)
            {
                if (offer.Sold)
                    UiSounds.Play(UiSounds.Deny, 0.4f, 1.2f);
                return;
            }

            string blocked = Blocked(offer);
            if (blocked != null)
            {
                Refuse(slot);
                Say(offer.Kind == ShopOffer.OfferKind.Heal ? k_FullHealth : Pick(k_Owned));
                return;
            }

            int price = PriceOf(offer);
            if (wallet.Cronitas < price)
            {
                Refuse(slot);
                m_WalletFlash = 1f;
                Say(Pick(k_Poor));
                return;
            }

            // Habilidade com as duas teclas ocupadas: antes de cobrar, pergunta qual delas ela substitui
            if (offer.Kind == ShopOffer.OfferKind.Ability && abilitySlot < 0 && !HasFreeAbilitySlot())
            {
                m_Choosing = slot;
                m_Version++;
                slot.Punch = 0.5f;
                UiSounds.Play(UiSounds.Click, 0.5f);
                Say("Suas duas mãos já estão ocupadas. Qual truque você larga?");
                return;
            }

            if (!wallet.TrySpend(price))
            {
                Refuse(slot);
                return;
            }

            ShopSettings s = ShopDirector.Settings;
            bool stored = false;
            AbilityType replaced = AbilityType.None;
            switch (offer.Kind)
            {
                case ShopOffer.OfferKind.Item:
                    PlayerStats.Instance.AddItem(offer.Item);
                    break;
                case ShopOffer.OfferKind.Weapon:
                    if (!PlayerArsenal.Instance.Give(offer.Weapon))
                    {
                        wallet.Add(price);
                        Refuse(slot);
                        return;
                    }

                    // Comprada uma vez em qualquer run: desbloqueada no Arsenal do menu principal
                    if (offer.Weapon)
                        PlayerProfile.UnlockWeapon(offer.Weapon.name);
                    break;
                case ShopOffer.OfferKind.Ability:
                    if (abilitySlot >= 0)
                        replaced = PlayerAbilities.Instance.Replace(abilitySlot, offer.Ability);
                    else
                        PlayerAbilities.Instance.Give(offer.Ability, out stored);
                    break;
                case ShopOffer.OfferKind.Translator:
                    PlayerTranslator.Instance.Set(true);
                    break;
                case ShopOffer.OfferKind.Heal:
                    var health = PlayerStats.Instance.GetComponent<Health>();
                    health.Heal(health.MaxHealth * s.HealFraction);
                    break;
                case ShopOffer.OfferKind.Reroll:
                    wallet.AddRerollToken();
                    break;
            }

            if (!offer.Repeatable)
            {
                offer.Sold = true;
                slot.StampAge = 0f;
            }

            m_Version++;
            slot.Punch = 1f;
            slot.FlashAlpha = 1f;
            if (slot.Card)
                slot.Card.Flash();
            SendCoins(slot, price);
            UiSounds.Play(UiSounds.Confirm, 0.7f);
            UiSounds.Play(UiSounds.Click, 0.5f, 1.4f);
            m_Hop = 0f;

            if (offer.Kind == ShopOffer.OfferKind.Translator && m_Merchant)
            {
                m_Translated = true;
                if (m_Terminal)
                    m_Terminal.Title = "Méton, mercador de instantes";
                RefreshName();
                Say(k_TranslatorBought);
            }
            else if (stored)
                Say("Espaços cheios: guardei a habilidade no seu inventário.");
            else if (replaced != AbilityType.None)
                Say($"Fico com a {AbilitySettings.Current.NameOf(replaced)}. Se sentir falta, volte a comprar.");
            else if (AllSold())
                Say(k_SoldOut);
            else
                Say(Pick(k_Bought));
        }

        void Refuse(Slot slot)
        {
            slot.Shake = 1f;
            UiSounds.Play(UiSounds.Deny, 0.7f);
        }

        bool AllSold()
        {
            foreach (Slot slot in m_Slots)
            {
                if (!slot.Offer.Sold && !slot.Offer.Repeatable)
                    return false;
            }

            return true;
        }

        // Cristais saindo da carteira até a oferta comprada (um por ~15 Cronitas, de 4 a 12)
        void SendCoins(Slot slot, int price)
        {
            if (!m_Wallet || !m_WalletCrystal)
                return;
            Vector2 from = LocalOf(m_WalletCrystal.rectTransform);
            Vector2 to = LocalOf(slot.Root) + slot.FocusOffset;
            int count = Mathf.Clamp(price / 15, 4, 12);
            for (int i = 0; i < count; i++)
            {
                Image image = MenuKit.Sprite("Cristal", m_CanvasRect, ShopArt.Cronita, new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f), from, new Vector2(20f, 28f), Color.white);
                image.raycastTarget = false;
                m_Coins.Add(new Coin
                {
                    Rect = image.rectTransform, From = from, To = to + Random.insideUnitCircle * 40f,
                    Delay = i * 0.035f, Arc = Random.Range(60f, 160f), Spin = Random.Range(-1f, 1f),
                });
            }
        }

        Vector2 LocalOf(RectTransform rect)
        {
            Vector3 world = rect.TransformPoint(rect.rect.center);
            return (Vector2)m_CanvasRect.InverseTransformPoint(world);
        }

        // ---------- textos ----------

        static string NameOf(ShopOffer offer) => offer.Kind switch
        {
            ShopOffer.OfferKind.Item => offer.Item ? offer.Item.DisplayName : "Item",
            ShopOffer.OfferKind.Weapon => offer.Weapon ? offer.Weapon.DisplayName : "Arma",
            ShopOffer.OfferKind.Ability => AbilitySettings.Current.NameOf(offer.Ability),
            ShopOffer.OfferKind.Translator => DialogueSettings.Current.TranslatorName,
            ShopOffer.OfferKind.Heal => "Reparo de Casco",
            ShopOffer.OfferKind.Reroll => "Ficha de Rerrolagem",
            _ => "",
        };

        static string KindOf(ShopOffer offer) => offer.Kind switch
        {
            ShopOffer.OfferKind.Item => offer.Item && offer.Item.Rarity == ItemRarity.Raro ? "Carta rara"
                : offer.Item && offer.Item.Rarity == ItemRarity.Incomum ? "Carta incomum" : "Carta comum",
            ShopOffer.OfferKind.Weapon => "Arma",
            ShopOffer.OfferKind.Ability => "Habilidade ativa",
            ShopOffer.OfferKind.Translator => "Dispositivo",
            _ => "Serviço",
        };

        static string Describe(ShopOffer offer)
        {
            ShopSettings s = ShopDirector.Settings;
            PlayerWallet wallet = PlayerWallet.Instance;
            switch (offer.Kind)
            {
                case ShopOffer.OfferKind.Item:
                    return offer.Item ? ItemUI.Describe(offer.Item, PlayerStats.Instance ?
                        PlayerStats.Instance.CountOf(offer.Item) : 0) : "";
                case ShopOffer.OfferKind.Weapon:
                    if (!offer.Weapon)
                        return "";
                    string role = string.IsNullOrEmpty(offer.Weapon.Role) ? "" : offer.Weapon.Role + "\n";
                    string aim = offer.Weapon.AimMode == WeaponAimMode.None ? "\nSem mira assistida." : "";
                    return role + $"<color=#9AA4AE><size=85%>{WeaponSlotHint(offer.Weapon)}{aim}</size></color>";
                case ShopOffer.OfferKind.Ability:
                    return AbilitySettings.Current.DescriptionOf(offer.Ability) +
                           $"\n<size=85%><color=#9AA4AE>Recarga de {AbilitySettings.Current.CooldownOf(offer.Ability):0} s. " +
                           $"{AbilitySlotHint()}</color></size>";
                case ShopOffer.OfferKind.Translator:
                    return DialogueSettings.Current.TranslatorDescription +
                           "\n<size=85%><color=#9AA4AE>Vale a run inteira.</color></size>";
                case ShopOffer.OfferKind.Heal:
                    var health = PlayerStats.Instance ? PlayerStats.Instance.GetComponent<Health>() : null;
                    string now = health ? $"\n<size=85%><color=#9AA4AE>Vida agora: {health.CurrentHealth:0}/{health.MaxHealth:0}</color></size>" : "";
                    return $"Recupera {s.HealFraction:P0} da vida máxima." + now;
                case ShopOffer.OfferKind.Reroll:
                    return "Na escolha de cartas, troca as 4 cartas por outras (tecla R). Pode comprar quantas quiser." +
                           $"\n<size=85%><color=#9AA4AE>Você tem: {(wallet ? wallet.RerollTokens : 0)}</color></size>";
                default:
                    return "";
            }
        }

        // Onde a arma comprada entra: no espaço livre ou no lugar da arma na mão
        static string WeaponSlotHint(WeaponDefinition weapon)
        {
            PlayerArsenal arsenal = PlayerArsenal.Instance;
            if (!arsenal)
                return "";
            if (arsenal.Owns(weapon))
                return "Você já carrega esta arma.";
            return arsenal.IsFull && arsenal.Active
                ? $"Substitui a arma na mão: {arsenal.Active.WeaponName}."
                : $"Vai para o espaço livre ({arsenal.MaxCarried} armas; Q/E trocam).";
        }

        static bool HasFreeAbilitySlot()
        {
            PlayerAbilities abilities = PlayerAbilities.Instance;
            if (!abilities)
                return true;
            for (int i = 0; i < PlayerAbilities.SlotCount; i++)
                if (abilities.SlotAt(i) == AbilityType.None)
                    return true;
            return false;
        }

        // As duas teclas e o que cada uma tem agora (escolha da troca)
        static string AbilityChoiceText()
        {
            PlayerAbilities abilities = PlayerAbilities.Instance;
            if (!abilities)
                return "";
            var text = new System.Text.StringBuilder("\n\n<color=#FFBD59>ESCOLHA A TECLA QUE ELA OCUPA:</color>");
            for (int i = 0; i < PlayerAbilities.SlotCount; i++)
            {
                AbilityType current = abilities.SlotAt(i);
                string hex = ColorUtility.ToHtmlStringRGB(AbilitySettings.ColorOf(current));
                text.Append($"\n<color=#FFFFFF>[{GameSettings.KeyName(PlayerAbilities.KeyFor(i))}]</color> no lugar de " +
                            $"<color=#{hex}>{AbilitySettings.Current.NameOf(current)}</color>");
            }

            return text.Append("\n<size=85%><color=#9AA4AE>A que sair volta para as lojas. ESC desiste.</color></size>")
                .ToString();
        }

        // Onde a habilidade comprada entra
        static string AbilitySlotHint()
        {
            PlayerAbilities abilities = PlayerAbilities.Instance;
            if (!abilities)
                return "";
            for (int i = 0; i < PlayerAbilities.SlotCount; i++)
            {
                if (abilities.SlotAt(i) == AbilityType.None)
                    return $"Entra na tecla {GameSettings.KeyName(PlayerAbilities.KeyFor(i))}.";
            }

            return "Teclas cheias: você escolhe qual trocar.";
        }

        static Color ColorOf(ShopOffer offer)
        {
            if (offer.Kind == ShopOffer.OfferKind.Ability)
                return AbilitySettings.ColorOf(offer.Ability);
            if (offer.Kind == ShopOffer.OfferKind.Weapon && offer.Weapon)
                return offer.Weapon.Color;
            if (offer.Kind == ShopOffer.OfferKind.Translator)
                return new Color(0.78f, 0.62f, 1f);
            if (offer.Kind == ShopOffer.OfferKind.Heal)
                return new Color(0.5f, 0.95f, 0.6f);
            if (offer.Kind == ShopOffer.OfferKind.Reroll)
                return k_Amber;

            ItemCatalog catalog = PlayerStats.Instance ? PlayerStats.Instance.Catalog : null;
            return offer.Item && catalog ? catalog.ColorOf(offer.Item.Rarity) : k_ServiceColor;
        }

        // ---------- falas ----------

        string Pick(string[] lines)
        {
            string line = lines[Random.Range(0, lines.Length)];
            if (line == m_LastLine && lines.Length > 1)
                line = lines[(System.Array.IndexOf(lines, line) + 1) % lines.Length];
            return line;
        }

        void Say(string line)
        {
            if (!m_Merchant || !m_Line)
                return;
            m_LastLine = line;
            m_LastBlip = 0f;
            m_Line.Show(line, m_Translated);
            m_LastRemark = Time.unscaledTime;
        }

        // Comentário sobre o que o jogador olha (às vezes, no máximo a cada 4 s, e só com a fala anterior terminada)
        void Remark(Slot slot)
        {
            if (!m_Line || !m_Line.Done || Time.unscaledTime - m_LastRemark < 4f || slot.Offer.Sold ||
                Random.value > 0.45f)
                return;
            ShopOffer offer = slot.Offer;
            string line = offer.Kind switch
            {
                ShopOffer.OfferKind.Item when offer.Item && offer.Item.Rarity == ItemRarity.Raro =>
                    "Essa aí me custou três eclipses. Olhe sem babar no balcão.",
                ShopOffer.OfferKind.Item when offer.Item && offer.Item.Rarity == ItemRarity.Incomum =>
                    "Peça boa. Não se acha em qualquer gaveta.",
                ShopOffer.OfferKind.Item => "Simples, mas honesto. Como eu.",
                ShopOffer.OfferKind.Weapon => "Arma boa. O dono anterior não precisa mais dela.",
                ShopOffer.OfferKind.Ability => "Um truque com o tempo. Use com respeito.",
                ShopOffer.OfferKind.Translator => "Com isso, talvez a gente converse de verdade.",
                ShopOffer.OfferKind.Heal => "Remendos de primeira. Quase não range.",
                _ => "Para quando o destino não agradar.",
            };
            Say(line);
        }

        void RefreshName()
        {
            if (!m_Name)
                return;
            m_Name.text = m_Translated ? "MÉTON" : "???";
            m_Role.text = m_Translated ? "MERCADOR DE INSTANTES" : "MERCADOR";
            m_Speaker.text = m_Translated ? "MÉTON" : "???";
        }

        // ---------- montagem ----------

        void Build()
        {
            Clear();
            m_Clock = 0f;
            m_Closing = false;
            m_Outro = 0f;
            m_Focused = -1;
            m_LastFocused = -1;
            m_DetailFor = -2;
            m_Version++;
            m_Merchant = m_Terminal && m_Terminal.GetComponent<MerchantNpc>();
            m_Translated = !m_Merchant || PlayerTranslator.Owned;
            m_ShownCronitas = PlayerWallet.Instance ? PlayerWallet.Instance.Cronitas : 0;
            if (Mouse.current != null)
                m_LastMouse = Mouse.current.position.ReadValue();

            m_Canvas = ItemUI.CreateCanvas(transform, "Loja", 100);
            m_CanvasRect = (RectTransform)m_Canvas.transform;
            m_All = m_Canvas.gameObject.AddComponent<CanvasGroup>();
            Transform root = m_Canvas.transform;
            m_OverlayImage = ItemUI.Fill("Escurecer", root, 0f, new Color(k_Overlay.r, k_Overlay.g, k_Overlay.b, 0f));

            BuildMerchant(root);
            BuildHeader(root);
            BuildOffers(root);
            BuildDetail(root);
            BuildBrackets(root);

            string key = GameSettings.KeyName(GameSettings.ShopKey);
            MenuKit.Footer(root, new[]
            {
                ("SETAS", "Escolher"), ("ENTER", "Comprar"), ("1 - 0", "Compra rápida"), ($"{key} / ESC", "Sair"),
            }, InflationText());
            BuildClose(root, key);
            RefreshName();
            if (m_Slots.Count > 0)
                m_Focused = 0;
        }

        static string InflationText()
        {
            float multiplier = TimeManager.CurrentMultiplier;
            int percent = Mathf.RoundToInt(ShopDirector.Settings.Inflation * Mathf.Max(0f, multiplier - 1f) * 100f);
            return percent > 0
                ? $"Preços +{percent}% pelo tempo de Kairós ({multiplier:0.0}x)"
                : "Tempo parado: preços sem inflação";
        }

        // Méton à esquerda: halo, sombra, corpo, partes acesas, nome e o balão de fala
        void BuildMerchant(Transform root)
        {
            RectTransform column = ItemUI.Rect("Meton", root, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(620f, 1080f));
            column.pivot = new Vector2(0f, 0.5f);
            m_Left = column.gameObject.AddComponent<CanvasGroup>();
            m_Left.alpha = 0f;
            // O retrato e o balão do Méton saíram da loja (pedido do usuário em 2026-11-14): ficam só as ofertas
            if (k_HideMerchant || !m_Merchant)
            {
                column.gameObject.SetActive(false);
                return;
            }

            var left = new Vector2(0f, 0.5f);
            const float feetY = -322f, x = 300f;
            Vector2 size = new Vector2(32f, 44f) * ShopArt.PortraitScale;
            m_Halo = ItemUI.Panel("Halo", column, left, new Vector2(x, feetY + size.y * 0.5f), new Vector2(560f, 640f),
                new Color(k_Amber.r, k_Amber.g, k_Amber.b, 0.16f));
            m_Halo.sprite = ItemArt.Glow;
            m_Halo.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            Image shadow = ItemUI.Panel("Sombra", column, left, new Vector2(x, feetY + 4f), new Vector2(320f, 56f),
                new Color(0f, 0f, 0f, 0.7f));
            shadow.sprite = ItemArt.Glow;
            shadow.rectTransform.pivot = new Vector2(0.5f, 0.5f);

            Image body = MenuKit.Sprite("Corpo", column, ShopArt.Meton, left, new Vector2(0.5f, 0f), new Vector2(x, feetY),
                size, new Color(0.84f, 0.84f, 0.9f));
            m_Portrait = body.rectTransform;
            m_PortraitGlow = MenuKit.Sprite("Brilho", m_Portrait, ShopArt.MetonGlow, new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f), Vector2.zero, size, Color.white);

            m_Name = MenuKit.Label("Nome", column, left, new Vector2(x, feetY - 40f), new Vector2(520f, 46f), 38f,
                TextAlignmentOptions.Center, Color.white, ItemFonts.VisorWide);
            m_Name.characterSpacing = 8f;
            m_Name.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            m_Role = MenuKit.Label("Oficio", column, left, new Vector2(x, feetY - 80f), new Vector2(520f, 30f), 20f,
                TextAlignmentOptions.Center, k_Amber, ItemFonts.Visor);
            m_Role.characterSpacing = 4f;
            m_Role.rectTransform.pivot = new Vector2(0.5f, 0.5f);

            // Balão de fala acima da cabeça, com três pontos descendo até ela
            RectTransform speech = MenuKit.Glass(column, "Fala", new Vector2(40f, -200f), new Vector2(520f, 196f));
            m_Speech = speech.gameObject.AddComponent<CanvasGroup>();
            var topLeft = new Vector2(0f, 1f);
            m_Speaker = MenuKit.Label("Quem", speech, topLeft, new Vector2(26f, -14f), new Vector2(300f, 28f), 20f,
                TextAlignmentOptions.TopLeft, k_Amber, ItemFonts.VisorWide);
            m_Speaker.rectTransform.pivot = topLeft;
            TextMeshProUGUI line = ItemUI.Text("Fala", speech, topLeft, new Vector2(26f, -50f), new Vector2(468f, 132f),
                24f, TextAlignmentOptions.TopLeft, new Color(0.92f, 0.95f, 0.98f));
            line.rectTransform.pivot = topLeft;
            line.font = ItemFonts.Regular;
            line.textWrappingMode = TextWrappingModes.Normal;
            m_Line = line.gameObject.AddComponent<DialogueText>();
            for (int i = 0; i < 3; i++)
            {
                float s = 14f - i * 3f;
                Image dot = ItemUI.Panel("Ponto", speech, new Vector2(0.5f, 0f),
                    new Vector2(-8f + i * 6f, -16f - i * 22f), new Vector2(s, s),
                    new Color(MenuKit.Accent.r, MenuKit.Accent.g, MenuKit.Accent.b, 0.55f - i * 0.12f));
                dot.raycastTarget = false;
            }
        }

        void BuildHeader(Transform root)
        {
            var top = new Vector2(0.5f, 1f);
            TextMeshProUGUI title = MenuKit.Label("Titulo", root, top, new Vector2(k_OffersX, -46f),
                new Vector2(1000f, 50f), 40f, TextAlignmentOptions.Center, new Color(0.88f, 0.96f, 1f), ItemFonts.VisorWide);
            title.characterSpacing = 6f;
            title.text = m_Merchant ? "INSTANTES À VENDA" : (m_Terminal ? m_Terminal.Title.ToUpperInvariant() : "LOJA");
            TextMeshProUGUI subtitle = MenuKit.Label("Subtitulo", root, top, new Vector2(k_OffersX, -92f),
                new Vector2(1000f, 30f), 20f, TextAlignmentOptions.Center, MenuKit.Muted, ItemFonts.Visor);
            subtitle.text = "Cada compra é um instante a mais para o ÍCARO-9";

            // Carteira no canto de cima à direita
            m_Wallet = ItemUI.Rect("Carteira", root, new Vector2(1f, 1f), new Vector2(-40f, -26f), new Vector2(380f, 88f));
            m_Wallet.pivot = new Vector2(1f, 1f);
            MenuKit.Glass(m_Wallet, "Vidro", Vector2.zero, new Vector2(380f, 88f));
            var left = new Vector2(0f, 0.5f);
            m_WalletCrystal = MenuKit.Sprite("Cristal", m_Wallet, ShopArt.Cronita, left, new Vector2(0.5f, 0.5f),
                new Vector2(44f, -2f), new Vector2(30f, 42f), Color.white);
            m_WalletValue = MenuKit.Label("Total", m_Wallet, left, new Vector2(82f, 4f), new Vector2(200f, 50f), 44f,
                TextAlignmentOptions.MidlineLeft, k_Cronita, ItemFonts.VisorWide);
            m_WalletValue.rectTransform.pivot = left;
            TextMeshProUGUI label = MenuKit.Label("Rotulo", m_Wallet, new Vector2(1f, 0.5f), new Vector2(-22f, 12f),
                new Vector2(140f, 24f), 17f, TextAlignmentOptions.MidlineRight, MenuKit.Muted, ItemFonts.Visor);
            label.rectTransform.pivot = new Vector2(1f, 0.5f);
            label.text = "CRONITAS";
            m_WalletTokens = MenuKit.Label("Fichas", m_Wallet, new Vector2(1f, 0.5f), new Vector2(-22f, -14f),
                new Vector2(140f, 24f), 17f, TextAlignmentOptions.MidlineRight, k_Amber, ItemFonts.Visor);
            m_WalletTokens.rectTransform.pivot = new Vector2(1f, 0.5f);
        }

        // Ofertas: as cartas dos itens numa linha e, embaixo, armas, habilidades e serviços em blocos, um grupo ao lado do outro
        void BuildOffers(Transform root)
        {
            List<ShopOffer> offers = m_Terminal ? m_Terminal.Offers : new List<ShopOffer>();
            var items = new List<ShopOffer>();
            var others = new List<ShopOffer>();
            foreach (ShopOffer offer in offers)
                (offer.Kind == ShopOffer.OfferKind.Item && offer.Item ? items : others).Add(offer);

            float y = k_SectionTop;
            int index = 0;
            if (items.Count > 0)
            {
                SectionHeader(root, "CARTAS", y);
                float scale = Mathf.Min(k_MaxCardScale,
                    (k_OffersWidth - (items.Count - 1) * k_CardGap) / (items.Count * ItemCardView.Width));
                float width = ItemCardView.Width * scale, height = ItemCardView.Height * scale;
                float top = y - 28f;
                for (int i = 0; i < items.Count; i++)
                {
                    float x = k_OffersX + (i - (items.Count - 1) * 0.5f) * (width + k_CardGap);
                    m_Slots.Add(BuildCardSlot(root, items[i], index++, new Vector2(x, top), scale));
                }

                y = top - height - k_PlateHeight - 52f;
            }

            // Embaixo, três grupos lado a lado, cada um com o seu título (pedido do usuário em 2026-11-27: "deixe o
            // layout da loja bem organizado"): armas, habilidades e serviços (tradutor, reparo, ficha). Os blocos
            // encolhem juntos até caber todos na largura das ofertas.
            var groups = new List<(string title, List<ShopOffer> offers)>
            {
                ("ARMAS", new List<ShopOffer>()), ("HABILIDADES", new List<ShopOffer>()), ("SERVIÇOS", new List<ShopOffer>()),
            };
            foreach (ShopOffer offer in others)
                groups[offer.Kind == ShopOffer.OfferKind.Weapon ? 0 : offer.Kind == ShopOffer.OfferKind.Ability ? 1 : 2]
                    .offers.Add(offer);
            groups.RemoveAll(g => g.offers.Count == 0);
            if (groups.Count == 0)
                return;

            float tileScale = k_MaxTileScale;
            for (int pass = 0; pass < 30 && GroupsWidth(groups, tileScale) > k_OffersWidth; pass++)
                tileScale *= 0.97f;
            m_TileScale = tileScale;
            float step = k_TileWidth * tileScale + k_TileGap;
            float left = k_OffersX - GroupsWidth(groups, tileScale) * 0.5f;
            float rowTop = y - 28f;
            foreach ((string title, List<ShopOffer> group) in groups)
            {
                float width = GroupWidth(group.Count, tileScale);
                SectionHeader(root, title, y, left, width);
                float tiles = group.Count * step - k_TileGap;
                float first = left + (width - tiles) * 0.5f + k_TileWidth * tileScale * 0.5f;
                for (int j = 0; j < group.Count; j++)
                    m_Slots.Add(BuildTileSlot(root, group[j], index++, new Vector2(first + j * step, rowTop)));
                left += width + k_GroupGap;
            }
        }

        static float GroupWidth(int count, float scale) =>
            Mathf.Max(k_MinGroupWidth, count * (k_TileWidth * scale + k_TileGap) - k_TileGap);

        static float GroupsWidth(List<(string title, List<ShopOffer> offers)> groups, float scale)
        {
            float width = (groups.Count - 1) * k_GroupGap;
            foreach ((string _, List<ShopOffer> offers) in groups)
                width += GroupWidth(offers.Count, scale);
            return width;
        }

        void SectionHeader(Transform root, string text, float y) =>
            SectionHeader(root, text, y, k_OffersX - k_OffersWidth * 0.5f, k_OffersWidth);

        void SectionHeader(Transform root, string text, float y, float left, float width)
        {
            var center = new Vector2(0.5f, 0.5f);
            TextMeshProUGUI label = MenuKit.Label("Secao", root, center, new Vector2(left, y), new Vector2(width, 24f), 18f,
                TextAlignmentOptions.MidlineLeft, MenuKit.Accent, ItemFonts.VisorWide);
            label.rectTransform.pivot = new Vector2(0f, 0.5f);
            label.characterSpacing = 4f;
            label.text = text;
            label.ForceMeshUpdate();
            float start = left + label.preferredWidth + 18f;
            Image line = ItemUI.Panel("Linha", root, center, new Vector2(start, y),
                new Vector2(Mathf.Max(0f, left + width - start), 2f),
                new Color(MenuKit.Accent.r, MenuKit.Accent.g, MenuKit.Accent.b, 0.25f));
            line.rectTransform.pivot = new Vector2(0f, 0.5f);
            line.raycastTarget = false;
        }

        // Base de uma oferta: raiz (posição e área do clique), corpo (que anima), véu, carimbo e tecla
        Slot NewSlot(Transform root, ShopOffer offer, int index, Vector2 topCenter, Vector2 size)
        {
            RectTransform slotRoot = ItemUI.Rect("Oferta" + (index + 1), root, new Vector2(0.5f, 0.5f),
                topCenter + new Vector2(0f, -size.y * 0.5f), size);
            Image hit = slotRoot.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            RectTransform body = ItemUI.Rect("Corpo", slotRoot, new Vector2(0.5f, 0.5f), Vector2.zero, size);
            var group = body.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            return new Slot
            {
                Offer = offer, Index = index, Root = slotRoot, Body = body, Group = group, FocusSize = size,
                Delay = k_DealStart + index * k_DealStep,
            };
        }

        void FinishSlot(Slot slot, Vector2 size, float plateCenterY, float plateWidth)
        {
            RectTransform body = slot.Body;
            var center = new Vector2(0.5f, 0.5f);

            // Placa do preço
            Image plate = ItemUI.Panel("Preco", body, center, new Vector2(0f, plateCenterY),
                new Vector2(plateWidth, k_PlateHeight - 4f), k_PlateBack);
            slot.PlateEdge = MenuKit.Sprite("Contorno", plate.transform, MenuArt.Outline, center, center, Vector2.zero,
                new Vector2(plateWidth, k_PlateHeight - 4f), ColorOf(slot.Offer), true);
            MenuKit.Sprite("Cristal", plate.transform, ShopArt.Cronita, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(20f, 0f), new Vector2(15f, 21f), Color.white);
            slot.Price = MenuKit.Label("Valor", plate.transform, center, new Vector2(10f, 1f),
                new Vector2(plateWidth - 40f, k_PlateHeight), 22f, TextAlignmentOptions.Center, k_Cronita, ItemFonts.VisorWide);

            // Tecla no canto de cima à esquerda
            if (slot.Index < 10)
            {
                Image cap = ItemUI.Panel("Tecla", body, new Vector2(0f, 1f), new Vector2(-6f, 6f), new Vector2(28f, 28f),
                    new Color(0.1f, 0.13f, 0.17f, 1f));
                cap.rectTransform.pivot = new Vector2(0f, 1f);
                MenuKit.Sprite("Contorno", cap.transform, MenuArt.Outline, center, center, Vector2.zero,
                    new Vector2(28f, 28f), MenuKit.Muted, true);
                MenuKit.Label("Numero", cap.transform, center, new Vector2(0f, 1f), new Vector2(28f, 28f), 16f,
                    TextAlignmentOptions.Center, MenuKit.Text, ItemFonts.VisorWide).text = ((slot.Index + 1) % 10).ToString();
            }

            // Véu e carimbo de vendido
            slot.Wash = ItemUI.Panel("Veu", body, center, Vector2.zero, size, new Color(0.02f, 0.025f, 0.035f, 0.62f));
            slot.Wash.raycastTarget = false;
            slot.Wash.gameObject.SetActive(slot.Offer.Sold);
            Image stamp = ItemUI.Panel("Vendido", body, center, new Vector2(0f, 8f), new Vector2(170f, 50f),
                new Color(0.08f, 0.02f, 0.03f, 0.85f));
            stamp.raycastTarget = false;
            MenuKit.Sprite("Contorno", stamp.transform, MenuArt.Outline, center, center, Vector2.zero,
                new Vector2(170f, 50f), k_Stamp, true);
            TextMeshProUGUI stampText = MenuKit.Label("Texto", stamp.transform, center, new Vector2(0f, 1f),
                new Vector2(170f, 50f), 26f, TextAlignmentOptions.Center, k_Stamp, ItemFonts.VisorWide);
            stampText.text = "VENDIDO";
            stampText.characterSpacing = 3f;
            slot.Stamp = stamp.rectTransform;
            slot.Stamp.localRotation = Quaternion.Euler(0f, 0f, 12f);
            slot.StampGroup = stamp.gameObject.AddComponent<CanvasGroup>();
            slot.StampGroup.alpha = slot.Offer.Sold ? 1f : 0f;
            if (slot.Offer.Sold)
                slot.StampAge = 10f;

            slot.Flash = ItemUI.Panel("Clarao", body, center, Vector2.zero, size, new Color(1f, 1f, 1f, 0f));
            slot.Flash.raycastTarget = false;
        }

        Slot BuildCardSlot(Transform root, ShopOffer offer, int index, Vector2 topCenter, float scale)
        {
            float width = ItemCardView.Width * scale, height = ItemCardView.Height * scale;
            var size = new Vector2(width, height + k_PlateHeight + 8f);
            Slot slot = NewSlot(root, offer, index, topCenter, size);
            int owned = PlayerStats.Instance ? PlayerStats.Instance.CountOf(offer.Item) : 0;
            slot.Card = ItemCardView.Create(slot.Body, offer.Item, PlayerStats.Instance ? PlayerStats.Instance.Catalog : null,
                index, owned, new Vector2(0f, (k_PlateHeight + 8f) * 0.5f));
            slot.Card.Root.localScale = Vector3.one * scale;
            FinishSlot(slot, size, -size.y * 0.5f + k_PlateHeight * 0.5f, width * 0.78f);
            // O véu e o carimbo cobrem só a carta
            slot.Wash.rectTransform.sizeDelta = new Vector2(width, height);
            slot.Wash.rectTransform.anchoredPosition = slot.Card.Root.anchoredPosition;
            slot.Flash.rectTransform.sizeDelta = Vector2.zero;
            slot.Stamp.anchoredPosition = slot.Card.Root.anchoredPosition;
            return slot;
        }

        Slot BuildTileSlot(Transform root, ShopOffer offer, int index, Vector2 topCenter)
        {
            var size = new Vector2(k_TileWidth, k_TileHeight);
            Slot slot = NewSlot(root, offer, index, topCenter, size);
            Color color = ColorOf(offer);
            var center = new Vector2(0.5f, 0.5f);
            var top = new Vector2(0.5f, 1f);

            slot.Frame = ItemUI.Panel("Moldura", slot.Body, center, Vector2.zero, size, color);
            ItemUI.Fill("Fundo", slot.Frame.transform, 3f, k_TileBack);
            slot.Band = ItemUI.Panel("Faixa", slot.Body, top, new Vector2(0f, -3f), new Vector2(k_TileWidth - 6f, 24f),
                Color.Lerp(color, Color.black, 0.6f));
            slot.Band.rectTransform.pivot = top;
            TextMeshProUGUI kind = MenuKit.Label("Tipo", slot.Band.transform, center, new Vector2(8f, 0f),
                new Vector2(k_TileWidth - 30f, 24f), 12f, TextAlignmentOptions.Center, color, ItemFonts.VisorWide);
            kind.text = KindOf(offer).ToUpperInvariant();
            kind.enableAutoSizing = true;
            kind.fontSizeMin = 9f;
            kind.fontSizeMax = 12f;

            // Brilho atrás da arte e a arte
            Image glow = ItemUI.Panel("Brilho", slot.Body, top, new Vector2(0f, -76f), new Vector2(150f, 110f),
                new Color(color.r, color.g, color.b, 0.22f));
            glow.sprite = ItemArt.Glow;
            glow.rectTransform.pivot = center;
            Vector2 iconSize;
            Sprite sprite = null;
            switch (offer.Kind)
            {
                case ShopOffer.OfferKind.Weapon:
                    iconSize = new Vector2(124f, 80f);
                    sprite = ShopArt.WeaponThumb(offer.Weapon);
                    break;
                case ShopOffer.OfferKind.Ability:
                    iconSize = new Vector2(64f, 64f);
                    sprite = AbilityHUD.IconFor(offer.Ability);
                    break;
                default:
                    iconSize = new Vector2(72f, 72f);
                    sprite = ShopArt.ServiceIcon(offer.Kind);
                    break;
            }

            slot.Icon = MenuKit.Sprite("Arte", slot.Body, sprite, top, center, new Vector2(0f, -76f), iconSize,
                offer.Kind == ShopOffer.OfferKind.Ability ? color : Color.white);
            slot.Icon.preserveAspect = true;
            slot.Icon.enabled = sprite;
            if (offer.Kind == ShopOffer.OfferKind.Weapon && !sprite)
            {
                slot.Letter = MenuKit.Label("Letra", slot.Body, top, new Vector2(0f, -76f), new Vector2(80f, 80f), 50f,
                    TextAlignmentOptions.Center, color, ItemFonts.VisorWide);
                slot.Letter.rectTransform.pivot = center;
                slot.Letter.text = offer.Weapon ? offer.Weapon.Letter : "A";
                if (!ShopArt.HasWeaponArt(offer.Weapon))
                    slot.Icon = null;
            }

            TextMeshProUGUI name = MenuKit.Label("Nome", slot.Body, top, new Vector2(0f, -119f),
                new Vector2(k_TileWidth - 12f, 36f), 15f, TextAlignmentOptions.Center, color, ItemFonts.VisorWide);
            name.rectTransform.pivot = top;
            name.textWrappingMode = TextWrappingModes.Normal;
            name.enableAutoSizing = true;
            name.fontSizeMin = 10f;
            name.fontSizeMax = 15f;
            name.text = NameOf(offer).ToUpperInvariant();

            FinishSlot(slot, size, -size.y * 0.5f + k_PlateHeight * 0.5f + 6f, k_TileWidth - 16f);
            // O bloco inteiro ampliado (a área do clique e os colchetes acompanham)
            slot.Root.localScale = Vector3.one * m_TileScale;
            slot.Root.anchoredPosition = topCenter + new Vector2(0f, -size.y * m_TileScale * 0.5f);
            slot.FocusSize = size * m_TileScale;
            return slot;
        }

        // Painel de detalhes à direita
        void BuildDetail(Transform root)
        {
            const float width = 420f, height = 700f;
            RectTransform panel = ItemUI.Rect("Detalhes", root, new Vector2(1f, 0.5f), new Vector2(-40f, -10f),
                new Vector2(width, height));
            panel.pivot = new Vector2(1f, 0.5f);
            m_Detail = panel.gameObject.AddComponent<CanvasGroup>();
            m_Detail.alpha = 0f;
            MenuKit.Glass(panel, "Vidro", Vector2.zero, new Vector2(width, height));
            var topLeft = new Vector2(0f, 1f);
            const float inner = width - 48f;

            m_DetailKind = Label(panel, new Vector2(24f, -26f), new Vector2(inner, 24f), 18f, MenuKit.Accent, ItemFonts.VisorWide);
            m_DetailKind.characterSpacing = 3f;
            m_DetailName = Label(panel, new Vector2(24f, -56f), new Vector2(inner, 80f), 30f, Color.white, ItemFonts.VisorWide);
            m_DetailName.textWrappingMode = TextWrappingModes.Normal;
            m_DetailName.enableAutoSizing = true;
            m_DetailName.fontSizeMin = 20f;
            m_DetailName.fontSizeMax = 30f;
            m_DetailLine = ItemUI.Panel("Linha", panel, topLeft, new Vector2(24f, -146f), new Vector2(inner, 2f), MenuKit.Accent);
            m_DetailLine.rectTransform.pivot = topLeft;
            m_DetailBody = Label(panel, new Vector2(24f, -164f), new Vector2(inner, 230f), 22f,
                new Color(0.9f, 0.93f, 0.96f), ItemFonts.Regular);
            m_DetailBody.textWrappingMode = TextWrappingModes.Normal;
            m_DetailBody.enableAutoSizing = true;
            m_DetailBody.fontSizeMin = 15f;
            m_DetailBody.fontSizeMax = 22f;

            // Barras da arma (dano, cadência, pente, recarga) em 10 blocos
            m_Stats = ItemUI.Rect("Barras", panel, topLeft, new Vector2(24f, -404f), new Vector2(inner, 140f));
            m_Stats.pivot = topLeft;
            string[] names = { "DANO", "CADÊNCIA", "PENTE", "RECARGA" };
            m_StatLabels = new TextMeshProUGUI[names.Length];
            m_StatCells = new Image[names.Length][];
            for (int i = 0; i < names.Length; i++)
            {
                float y = -i * 32f;
                TextMeshProUGUI label = Label(m_Stats, new Vector2(0f, y), new Vector2(150f, 26f), 16f, MenuKit.Muted,
                    ItemFonts.Visor);
                label.text = names[i];
                m_StatLabels[i] = Label(m_Stats, new Vector2(inner - 70f, y), new Vector2(70f, 26f), 16f, MenuKit.Text,
                    ItemFonts.VisorWide);
                m_StatLabels[i].alignment = TextAlignmentOptions.TopRight;
                m_StatCells[i] = new Image[10];
                for (int c = 0; c < 10; c++)
                {
                    Image cell = ItemUI.Panel("Bloco", m_Stats, topLeft, new Vector2(110f + c * 16f, y - 6f),
                        new Vector2(13f, 13f), MenuKit.Slot);
                    cell.rectTransform.pivot = topLeft;
                    m_StatCells[i][c] = cell;
                }
            }

            // Preço e situação no pé
            Image crystal = MenuKit.Sprite("Cristal", panel, ShopArt.Cronita, new Vector2(0f, 0f), new Vector2(0.5f, 0.5f),
                new Vector2(40f, 104f), new Vector2(26f, 36f), Color.white);
            crystal.raycastTarget = false;
            m_DetailPrice = MenuKit.Label("Preco", panel, new Vector2(0f, 0f), new Vector2(66f, 106f), new Vector2(300f, 50f),
                40f, TextAlignmentOptions.MidlineLeft, k_Cronita, ItemFonts.VisorWide);
            m_DetailPrice.rectTransform.pivot = new Vector2(0f, 0.5f);
            m_DetailStatus = MenuKit.Label("Situacao", panel, new Vector2(0f, 0f), new Vector2(24f, 52f),
                new Vector2(inner, 30f), 20f, TextAlignmentOptions.MidlineLeft, MenuKit.Accent, ItemFonts.VisorWide);
            m_DetailStatus.rectTransform.pivot = new Vector2(0f, 0.5f);
        }

        static TextMeshProUGUI Label(Transform parent, Vector2 position, Vector2 size, float fontSize, Color color,
            TMP_FontAsset font)
        {
            var topLeft = new Vector2(0f, 1f);
            TextMeshProUGUI text = MenuKit.Label("Texto", parent, topLeft, position, size, fontSize,
                TextAlignmentOptions.TopLeft, color, font);
            text.rectTransform.pivot = topLeft;
            return text;
        }

        // Colchetes do foco (quatro cantos em L) que deslizam até a oferta em foco
        void BuildBrackets(Transform root)
        {
            m_Brackets = ItemUI.Rect("Foco", root, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * 100f);
            var parts = new List<Image>();
            Vector2[] corners = { new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 0f), new Vector2(1f, 0f) };
            foreach (Vector2 corner in corners)
            {
                Image h = ItemUI.Panel("H", m_Brackets, corner, Vector2.zero, new Vector2(26f, 4f), Color.white);
                Image v = ItemUI.Panel("V", m_Brackets, corner, Vector2.zero, new Vector2(4f, 26f), Color.white);
                h.rectTransform.pivot = v.rectTransform.pivot = corner;
                h.raycastTarget = v.raycastTarget = false;
                parts.Add(h);
                parts.Add(v);
            }

            m_BracketParts = parts.ToArray();
            m_Brackets.gameObject.SetActive(false);
        }

        void BuildClose(Transform root, string key)
        {
            var bottomRight = new Vector2(1f, 0f);
            m_Close = ItemUI.Rect("Sair", root, bottomRight, new Vector2(-40f, 72f), new Vector2(200f, 46f));
            m_Close.pivot = bottomRight;
            Image fill = m_Close.gameObject.AddComponent<Image>();
            fill.color = new Color(1f, 1f, 1f, 0.06f);
            var center = new Vector2(0.5f, 0.5f);
            m_CloseEdge = MenuKit.Sprite("Contorno", m_Close, MenuArt.Outline, center, center, Vector2.zero,
                new Vector2(200f, 46f), MenuKit.Muted, true);
            m_CloseText = MenuKit.Label("Texto", m_Close, center, new Vector2(0f, 1f), new Vector2(200f, 46f), 18f,
                TextAlignmentOptions.Center, MenuKit.Text, ItemFonts.VisorWide);
            m_CloseText.text = $"SAIR  [{key}]";
        }

        // ---------- animação ----------

        void Animate(float dt)
        {
            PlayerWallet wallet = PlayerWallet.Instance;
            int cronitas = wallet ? wallet.Cronitas : 0;

            // Entrada: fundo, Méton deslizando, painéis
            float intro = Smooth(m_Clock / 0.35f);
            m_OverlayImage.color = new Color(k_Overlay.r, k_Overlay.g, k_Overlay.b, k_Overlay.a * intro);
            if (m_Left)
            {
                m_Left.alpha = Mathf.Ceil(Smooth((m_Clock - 0.05f) / 0.35f) * 5f) / 5f;
                ((RectTransform)m_Left.transform).anchoredPosition =
                    new Vector2(-140f * (1f - Smooth((m_Clock - 0.05f) / 0.4f)), 0f);
            }

            m_Detail.alpha = Mathf.Ceil(Smooth((m_Clock - 0.25f) / 0.3f) * 5f) / 5f;

            AnimateMerchant(dt);
            AnimateWallet(dt, wallet, cronitas);
            AnimateSlots(dt, cronitas);
            AnimateCoins(dt);
            AnimateBrackets(dt);
            RefreshDetail(cronitas);

            bool overClose = ItemUI.MouseOver(m_Close);
            m_CloseEdge.color = overClose ? MenuKit.Accent : MenuKit.Muted;
            m_CloseText.color = overClose ? Color.white : MenuKit.Text;
        }

        void AnimateMerchant(float dt)
        {
            if (!m_Portrait)
                return;
            float t = Time.unscaledTime;
            bool talking = m_Line && !m_Line.Done;

            // Respira um pixel da arte (mais rápido falando) e dá um pulinho nas compras
            float period = talking ? 0.13f : 0.75f;
            float breath = Mathf.FloorToInt(t / period) % 2 == 0 ? 0f : 1f;
            m_Portrait.localScale = new Vector3(1f, 1f + breath / 44f, 1f);
            float hop = 0f;
            if (m_Hop >= 0f)
            {
                m_Hop += dt;
                float u = Mathf.Clamp01(m_Hop / 0.32f);
                hop = Mathf.Sin(u * Mathf.PI) * 22f;
                if (u >= 1f)
                    m_Hop = -1f;
            }

            m_Portrait.anchoredPosition = new Vector2(m_Portrait.anchoredPosition.x,
                -322f + Mathf.Round(hop / ShopArt.PortraitScale) * ShopArt.PortraitScale);

            // Lanterna e olhos piscando como chama
            float flicker = Mathf.PerlinNoise(t * 3.1f, 0.37f);
            m_PortraitGlow.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.55f, 1f, flicker));
            m_Halo.color = new Color(k_Amber.r, k_Amber.g, k_Amber.b, Mathf.Lerp(0.1f, 0.2f, flicker));

            // Tique da fala (agudo com o tradutor, grave e áspero nos hieróglifos)
            if (talking && m_Line.Revealed - m_LastBlip >= 2f)
            {
                m_LastBlip = m_Line.Revealed;
                UiSounds.Play(UiSounds.Hover, 0.2f, m_Translated ? Random.Range(1.05f, 1.25f) : Random.Range(0.55f, 0.7f));
            }
        }

        void AnimateWallet(float dt, PlayerWallet wallet, int cronitas)
        {
            // O número desce (ou sobe) contando
            float diff = cronitas - m_ShownCronitas;
            if (Mathf.Abs(diff) > 0.01f)
            {
                float step = Mathf.Max(30f, Mathf.Abs(diff) * 5f) * dt;
                m_ShownCronitas = Mathf.Abs(diff) <= step ? cronitas : m_ShownCronitas + Mathf.Sign(diff) * step;
                m_WalletPulse = 1f;
            }

            m_WalletPulse = Mathf.MoveTowards(m_WalletPulse, 0f, dt * 4f);
            m_WalletFlash = Mathf.MoveTowards(m_WalletFlash, 0f, dt * 2.2f);
            string value = Mathf.RoundToInt(m_ShownCronitas).ToString();
            if (m_WalletValue.text != value)
                m_WalletValue.text = value;
            bool blink = m_WalletFlash > 0f && Mathf.FloorToInt(m_WalletFlash * 10f) % 2 == 0;
            m_WalletValue.color = blink ? k_TooExpensive : Color.Lerp(k_Cronita, Color.white, m_WalletPulse * 0.6f);
            m_WalletCrystal.rectTransform.localScale = Vector3.one * (1f + 0.15f * m_WalletPulse);
            float shake = m_WalletFlash > 0.5f ? Mathf.Sin(Time.unscaledTime * 70f) * 6f * (m_WalletFlash - 0.5f) : 0f;
            m_Wallet.anchoredPosition = new Vector2(-40f + shake, -26f);

            int tokens = wallet ? wallet.RerollTokens : 0;
            string tokenText = tokens > 0 ? $"FICHAS x{tokens}" : "";
            if (m_WalletTokens.text != tokenText)
                m_WalletTokens.text = tokenText;
        }

        void AnimateSlots(float dt, int cronitas)
        {
            for (int i = 0; i < m_Slots.Count; i++)
            {
                Slot slot = m_Slots[i];
                ShopOffer offer = slot.Offer;
                bool focused = i == m_Focused && !m_Closing;

                // Entrada de baixo, com o passo de alfa em degraus
                float deal = (m_Clock - slot.Delay) / k_DealTime;
                if (!slot.Dealt && deal >= 0f && slot.Group.alpha <= 0f)
                    UiSounds.Play(UiSounds.Deal, 0.45f, Random.Range(0.92f, 1.08f));
                if (deal >= 1f)
                    slot.Dealt = true;
                float rise = deal <= 0f ? 0f : VisorUI.EaseOutBack(Mathf.Clamp01(deal));
                slot.Group.alpha = Mathf.Ceil(Mathf.Clamp01(deal * 1.6f) * 4f) / 4f;

                slot.Focus = Mathf.MoveTowards(slot.Focus, focused ? 1f : 0f, dt * 8f);
                slot.Shake = Mathf.MoveTowards(slot.Shake, 0f, dt * 2.5f);
                slot.Punch = Mathf.MoveTowards(slot.Punch, 0f, dt * 3.5f);
                float shake = slot.Shake > 0f ? Mathf.Sin(m_Clock * 75f) * 9f * slot.Shake : 0f;
                float lift = slot.Focus * 8f;
                slot.Body.anchoredPosition = new Vector2(shake, -140f * (1f - rise) + lift);
                float punch = slot.Punch > 0f ? Mathf.Sin(slot.Punch * Mathf.PI) * 0.08f : 0f;
                slot.Body.localScale = Vector3.one * (1f + slot.Focus * 0.04f + punch);

                // Arte da arma que acabou de ficar pronta
                if (slot.Icon && !slot.Icon.enabled && offer.Kind == ShopOffer.OfferKind.Weapon)
                {
                    Sprite thumb = ShopArt.WeaponThumb(offer.Weapon);
                    if (thumb)
                    {
                        slot.Icon.sprite = thumb;
                        slot.Icon.enabled = true;
                        if (slot.Letter)
                            slot.Letter.gameObject.SetActive(false);
                    }
                }

                if (slot.Card)
                    slot.Card.Hovered = focused;

                int price = PriceOf(offer);
                bool canBuy = cronitas >= price;
                Color color = offer.Sold ? k_Sold : ColorOf(offer);
                string priceText = offer.Sold ? "—" : price.ToString();
                if (slot.Price.text != priceText)
                    slot.Price.text = priceText;
                slot.Price.color = offer.Sold ? k_Sold : canBuy ? k_Cronita : k_TooExpensive;
                slot.PlateEdge.color = offer.Sold ? k_Sold
                    : Color.Lerp(canBuy ? color : k_TooExpensive * 0.8f, Color.white, slot.Focus * 0.35f);
                if (slot.Frame)
                    slot.Frame.color = Color.Lerp(color, Color.white, slot.Focus * 0.4f);

                // Clarão e carimbo
                slot.FlashAlpha = Mathf.MoveTowards(slot.FlashAlpha, 0f, dt * 3.5f);
                if (slot.Flash)
                    slot.Flash.color = new Color(1f, 1f, 1f, slot.FlashAlpha * 0.7f);
                if (offer.Sold && !slot.Wash.gameObject.activeSelf)
                    slot.Wash.gameObject.SetActive(true);
                if (slot.StampAge >= 0f)
                {
                    slot.StampAge += dt;
                    float u = Mathf.Clamp01(slot.StampAge / 0.16f);
                    slot.StampGroup.alpha = Mathf.Ceil(u * 3f) / 3f;
                    slot.Stamp.localScale = Vector3.one * Mathf.Lerp(2.3f, 1f, u * u);
                    if (slot.StampAge - dt < 0.16f && slot.StampAge >= 0.16f)
                        UiSounds.Play(UiSounds.Flip, 0.7f, 0.6f);
                }
            }
        }

        void AnimateCoins(float dt)
        {
            for (int i = m_Coins.Count - 1; i >= 0; i--)
            {
                Coin coin = m_Coins[i];
                coin.Age += dt;
                float u = Mathf.Clamp01((coin.Age - coin.Delay) / 0.42f);
                float e = u * u * (3f - 2f * u);
                coin.Rect.anchoredPosition = Vector2.Lerp(coin.From, coin.To, e) + Vector2.up * Mathf.Sin(u * Mathf.PI) * coin.Arc;
                coin.Rect.localRotation = Quaternion.Euler(0f, 0f, coin.Spin * 360f * u);
                coin.Rect.localScale = Vector3.one * Mathf.Lerp(1f, 0.6f, u);
                if (u < 1f)
                    continue;
                UiSounds.Play(UiSounds.Click, 0.18f, Random.Range(1.6f, 1.9f));
                Destroy(coin.Rect.gameObject);
                m_Coins.RemoveAt(i);
            }
        }

        void AnimateBrackets(float dt)
        {
            bool show = m_Focused >= 0 && m_Focused < m_Slots.Count && m_Slots[m_Focused].Dealt && !m_Closing;
            if (m_Brackets.gameObject.activeSelf != show)
                m_Brackets.gameObject.SetActive(show);
            if (!show)
                return;
            Slot slot = m_Slots[m_Focused];
            float breathe = 6f + Mathf.Sin(Time.unscaledTime * 5f) * 3f;
            Vector2 target = Center(slot) + new Vector2(0f, 8f);
            Vector2 size = slot.FocusSize * 1.04f + Vector2.one * (14f + breathe);
            bool jump = m_LastFocused < 0;
            m_LastFocused = m_Focused;
            float k = jump ? 1f : 1f - Mathf.Exp(-dt * 18f);
            m_BracketPos = Vector2.Lerp(m_BracketPos, target, k);
            m_BracketSize = Vector2.Lerp(m_BracketSize, size, k);
            m_Brackets.anchoredPosition = m_BracketPos;
            m_Brackets.sizeDelta = m_BracketSize;
            Color color = slot.Offer.Sold ? k_Sold : Color.Lerp(ColorOf(slot.Offer), Color.white, 0.5f);
            foreach (Image part in m_BracketParts)
                part.color = color;
        }

        // Painel de detalhes: monta quando o foco ou uma compra muda; preço e situação a cada quadro
        void RefreshDetail(int cronitas)
        {
            Slot slot = m_Focused >= 0 && m_Focused < m_Slots.Count ? m_Slots[m_Focused] : null;
            if (slot == null)
            {
                m_DetailKind.text = "";
                m_DetailName.text = m_Slots.Count == 0 ? "Mochila vazia" : "";
                m_DetailBody.text = "";
                m_Stats.gameObject.SetActive(false);
                m_DetailPrice.text = "";
                m_DetailStatus.text = "";
                return;
            }

            ShopOffer offer = slot.Offer;
            Color color = ColorOf(offer);
            if (m_DetailFor != m_Focused || m_DetailVersion != m_Version)
            {
                m_DetailFor = m_Focused;
                m_DetailVersion = m_Version;
                m_DetailKind.text = KindOf(offer).ToUpperInvariant();
                m_DetailKind.color = color;
                m_DetailName.text = NameOf(offer);
                m_DetailLine.color = new Color(color.r, color.g, color.b, 0.6f);
                m_DetailBody.text = Describe(offer) + (m_Choosing == slot ? AbilityChoiceText() : "");
                bool weapon = offer.Kind == ShopOffer.OfferKind.Weapon && offer.Weapon;
                m_DetailBody.rectTransform.sizeDelta = new Vector2(m_DetailBody.rectTransform.sizeDelta.x, weapon ? 230f : 360f);
                m_Stats.gameObject.SetActive(weapon);
                if (weapon)
                    FillStats(offer.Weapon, color);
            }

            int price = PriceOf(offer);
            string blocked = offer.Sold ? null : Blocked(offer);
            m_DetailPrice.text = offer.Sold ? "—" : price.ToString();
            m_DetailPrice.color = offer.Sold ? k_Sold : cronitas >= price ? k_Cronita : k_TooExpensive;
            if (m_Choosing == slot)
            {
                m_DetailStatus.text = "ESCOLHA A TECLA";
                m_DetailStatus.color = Color.Lerp(k_Amber, Color.white, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4f));
            }
            else if (offer.Sold)
            {
                m_DetailStatus.text = "VENDIDO";
                m_DetailStatus.color = k_Sold;
            }
            else if (blocked != null)
            {
                m_DetailStatus.text = blocked.ToUpperInvariant();
                m_DetailStatus.color = k_Amber;
            }
            else if (cronitas < price)
            {
                m_DetailStatus.text = $"FALTAM {price - cronitas} CRONITAS";
                m_DetailStatus.color = k_TooExpensive;
            }
            else
            {
                m_DetailStatus.text = "[ENTER] COMPRAR";
                m_DetailStatus.color = Color.Lerp(MenuKit.Accent, Color.white, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4f));
            }
        }

        void FillStats(WeaponDefinition weapon, Color color)
        {
            float[] values =
            {
                Mathf.Clamp01(weapon.DamagePerShot / 260f), Mathf.Clamp01(weapon.RoundsPerMinute / 1000f),
                Mathf.Clamp01(weapon.MagazineSize / 60f), Mathf.Clamp01(1f - weapon.ReloadTime / 3f),
            };
            string damage = weapon.PelletsPerShot > 1
                ? $"{weapon.Damage:0}x{weapon.PelletsPerShot}"
                : weapon.Damage.ToString("0");
            string[] texts =
            {
                damage, weapon.RoundsPerMinute.ToString("0"), weapon.MagazineSize.ToString(), $"{weapon.ReloadTime:0.0} s",
            };
            for (int i = 0; i < values.Length; i++)
            {
                m_StatLabels[i].text = texts[i];
                int lit = Mathf.Max(1, Mathf.RoundToInt(values[i] * 10f));
                for (int c = 0; c < 10; c++)
                    m_StatCells[i][c].color = c < lit ? color : MenuKit.Slot;
            }
        }

        static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        void Clear()
        {
            m_Slots.Clear();
            m_Choosing = null;
            m_Coins.Clear();
            if (m_Canvas)
                Destroy(m_Canvas.gameObject);
            m_Canvas = null;
            m_Portrait = null;
            m_Line = null;
            m_Left = null;
        }
    }
}
