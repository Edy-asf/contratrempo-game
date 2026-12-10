using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Icaro
{
    // Tela de início e menu principal (pedidos do usuário em 2026-11-18 e 2026-11-19): o título CONTRATEMPO branco de
    // traço fino, parado, e "PRESSIONE QUALQUER TECLA" pequeno e meio transparente embaixo, respirando devagar. Depois
    // da tecla (OpenMenu), o "pressione" some, o título sobe devagar (o eclipse do TitleSkyBackdrop sobe junto, pelo
    // Lift) e as opções entram uma a uma embaixo dele, centradas, nas mesmas letras finas: a do foco branca com um traço
    // de cada lado, as outras a 50%. W/S ou setas movem o foco, Enter/Espaço ativam (pisca e chama a ação), o mouse que
    // se mexe leva o foco e o clique ativa. As imagens são desenhadas pelo TitleWordmarkArt na resolução da tela
    // (1 pixel da imagem = 1 pixel da tela) e refeitas quando a tela muda de tamanho.
    public class TitleWordmark : MonoBehaviour
    {
        const float k_PromptDelay = 0.9f;
        const float k_PromptFadeIn = 0.8f;
        const float k_PromptFadeOut = 0.3f;
        const float k_LiftTime = 1.0f;
        const float k_ItemsDelay = 0.45f;      // depois da tecla, quando a primeira opção começa a entrar
        const float k_ItemStagger = 0.09f;
        const float k_ItemFade = 0.25f;
        const float k_DimAlpha = 0.5f;
        const float k_PickTime = 0.32f;

        // Quanto o título já subiu (0 na tela de início, 1 com o menu); lido pelo fundo para o eclipse acompanhar
        public static float Lift { get; private set; }

        class Item
        {
            public string Text;
            public Action Action;
            public RawImage Image;
            public Texture2D Plain, Marked;
            public TitleWordmarkArt.Image PlainArt, MarkedArt;
            public bool ShowsMarked;
        }

        RectTransform m_Root;
        RawImage m_Title, m_Prompt;

        // Sem o "pressione qualquer tecla" (o final do trailer)
        public static bool HidePrompt;
        Texture2D m_TitleTexture, m_PromptTexture;
        int m_Width, m_Height;
        float m_Scale;
        float m_Age;

        Item[] m_Items;
        bool m_MenuOpen;
        float m_MenuAge;           // desde que o menu abriu
        float m_LiftFrom;
        int m_Focus;
        float m_Pick = -1f;        // piscando a opção escolhida
        Vector2 m_LastMouse;

        public bool Ready => m_Age >= k_PromptDelay;
        public bool MenuOpen => m_MenuOpen;

        // 'menu' já aberto (voltando ao título depois da tela de início): sem o "pressione", título no alto
        public static TitleWordmark Create(RectTransform parent, bool menu = false)
        {
            var go = new GameObject("TituloContratempo", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
            var mark = go.AddComponent<TitleWordmark>();
            mark.m_Root = rect;
            mark.m_Title = MakeImage("Titulo", rect);
            mark.m_Prompt = MakeImage("PressioneQualquerTecla", rect);
            Lift = menu ? 1f : 0f;
            mark.m_LiftFrom = Lift;
            mark.Rebuild();
            mark.ApplyPrompt();
            return mark;
        }

        static RawImage MakeImage(string name, RectTransform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<RawImage>();
            image.raycastTarget = false;
            var rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            return image;
        }

        // Abre as opções (texto em maiúsculas, com acentos). 'quick': sem a subida do título, entrando logo
        public void OpenMenu((string Text, Action Action)[] items, bool quick = false)
        {
            if (m_MenuOpen)
                return;
            m_MenuOpen = true;
            m_MenuAge = quick ? k_ItemsDelay - 0.1f : 0f;
            m_LiftFrom = quick ? 1f : Lift;
            m_Items = new Item[items.Length];
            for (int i = 0; i < items.Length; i++)
                m_Items[i] = new Item { Text = items[i].Text, Action = items[i].Action, Image = MakeImage("Opcao_" + i, m_Root) };
            m_Focus = 0;
            Mouse mouse = Mouse.current;
            m_LastMouse = mouse != null ? mouse.position.ReadValue() : Vector2.zero;
            PaintItems();
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            m_Age += dt;
            if (TrailerRecorder.ScreenWidth != m_Width || TrailerRecorder.ScreenHeight != m_Height ||
                !Mathf.Approximately(CanvasScale(), m_Scale))
                Rebuild();

            if (!m_MenuOpen)
            {
                ApplyPrompt();
                return;
            }

            m_MenuAge += dt;
            // O "pressione" some em degraus
            float prompt = 1f - Mathf.Clamp01(m_MenuAge / k_PromptFadeOut);
            m_Prompt.color = new Color(1f, 1f, 1f, Mathf.Min(m_Prompt.color.a, Mathf.Ceil(prompt * 4f) / 4f * 0.6f));

            // O título sobe (o eclipse vem junto pelo Lift)
            float t = Mathf.Clamp01(m_MenuAge / k_LiftTime);
            Lift = Mathf.Lerp(m_LiftFrom, 1f, t * t * (3f - 2f * t));
            PlaceTitle();

            UpdateItems(dt);
        }

        // ---------- opções ----------

        void UpdateItems(float dt)
        {
            if (m_Items == null)
                return;

            bool ready = m_MenuAge >= k_ItemsDelay + k_ItemStagger * (m_Items.Length - 1) + k_ItemFade * 0.5f;
            if (m_Pick >= 0f)
            {
                m_Pick += dt;
                if (m_Pick >= k_PickTime)
                {
                    m_Pick = -1f;
                    m_Items[m_Focus].Action?.Invoke();
                    return;
                }
            }
            else if (ready)
                ReadInput();

            for (int i = 0; i < m_Items.Length; i++)
            {
                Item item = m_Items[i];
                bool focused = i == m_Focus;
                if (item.ShowsMarked != focused)
                    Show(item, focused);
                float enter = Mathf.Clamp01((m_MenuAge - k_ItemsDelay - i * k_ItemStagger) / k_ItemFade);
                enter = Mathf.Ceil(enter * 4f) / 4f;
                float alpha = focused ? 1f : k_DimAlpha;
                if (focused && m_Pick >= 0f)
                    alpha = Mathf.Repeat(m_Pick, 0.1f) < 0.05f ? 1f : 0.25f;
                item.Image.color = new Color(1f, 1f, 1f, alpha * enter);
            }
        }

        void ReadInput()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                int move = 0;
                if (keyboard.sKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame)
                    move = 1;
                if (keyboard.wKey.wasPressedThisFrame || keyboard.upArrowKey.wasPressedThisFrame)
                    move = -1;
                if (move != 0)
                {
                    SetFocus((m_Focus + move + m_Items.Length) % m_Items.Length);
                    return;
                }
                if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame ||
                    keyboard.spaceKey.wasPressedThisFrame)
                {
                    Pick();
                    return;
                }
            }

            Mouse mouse = Mouse.current;
            if (mouse == null)
                return;
            Vector2 position = mouse.position.ReadValue();
            int under = ItemAt(position);
            if ((position - m_LastMouse).sqrMagnitude > 1f && under >= 0)
                SetFocus(under);
            m_LastMouse = position;
            if (mouse.leftButton.wasPressedThisFrame && under >= 0)
            {
                SetFocus(under);
                Pick();
            }
        }

        void SetFocus(int index)
        {
            if (index == m_Focus)
                return;
            m_Focus = index;
            UiSounds.Play(UiSounds.Hover, 0.45f);
        }

        void Pick()
        {
            m_Pick = 0f;
            UiSounds.Play(UiSounds.Click, 0.75f);
        }

        // Opção embaixo do mouse: a faixa da linha inteira, da largura do texto com folga
        int ItemAt(Vector2 mouse)
        {
            float x = mouse.x, y = Screen.height - mouse.y;
            for (int i = 0; i < m_Items.Length; i++)
            {
                TitleWordmarkArt.Image art = m_Items[i].PlainArt;
                if (art == null)
                    continue;
                float pad = 0.6f * art.Height;
                if (x >= art.Left - pad && x <= art.Left + art.Width + pad &&
                    y >= art.Top + art.Height * 0.15f && y <= art.Top + art.Height * 0.95f)
                    return i;
            }
            return -1;
        }

        void PaintItems()
        {
            if (m_Items == null)
                return;
            for (int i = 0; i < m_Items.Length; i++)
            {
                Item item = m_Items[i];
                item.PlainArt = TitleWordmarkArt.PaintItem(item.Text, i, m_Width, m_Height, false);
                item.MarkedArt = TitleWordmarkArt.PaintItem(item.Text, i, m_Width, m_Height, true);
                Replace(ref item.Plain, item.PlainArt, item.Image.name);
                Replace(ref item.Marked, item.MarkedArt, item.Image.name + "_Foco");
                Show(item, i == m_Focus);
            }
        }

        void Show(Item item, bool marked)
        {
            item.ShowsMarked = marked;
            item.Image.texture = marked ? item.Marked : item.Plain;
            Position(item.Image, marked ? item.MarkedArt : item.PlainArt, 0);
        }

        // ---------- título e "pressione" ----------

        // Entra depois de um instante e respira entre 35% e 60%
        void ApplyPrompt()
        {
            float enter = Mathf.Clamp01((m_Age - k_PromptDelay) / k_PromptFadeIn);
            float breath = 0.475f + 0.125f * Mathf.Sin((m_Age - k_PromptDelay) * 1.6f);
            m_Prompt.color = new Color(1f, 1f, 1f, HidePrompt ? 0f : enter * breath);
        }

        TitleWordmarkArt.Image m_TitleArt;

        void Rebuild()
        {
            m_Width = Mathf.Max(1, TrailerRecorder.ScreenWidth);
            m_Height = Mathf.Max(1, TrailerRecorder.ScreenHeight);
            m_Scale = CanvasScale();
            // O título é desenhado na posição de baixo e só desliza (em pixels inteiros) ao subir
            m_TitleArt = TitleWordmarkArt.PaintTitle(m_Width, m_Height);
            Replace(ref m_TitleTexture, m_TitleArt, m_Title.name);
            m_Title.texture = m_TitleTexture;
            PlaceTitle();
            TitleWordmarkArt.Image prompt = TitleWordmarkArt.PaintPrompt(m_Width, m_Height);
            Replace(ref m_PromptTexture, prompt, m_Prompt.name);
            m_Prompt.texture = m_PromptTexture;
            Position(m_Prompt, prompt, 0);
            PaintItems();
        }

        void PlaceTitle()
        {
            int rise = TitleWordmarkArt.Measure(m_Width, m_Height, Lift).TitleY - TitleWordmarkArt.Measure(m_Width, m_Height).TitleY;
            Position(m_Title, m_TitleArt, rise);
        }

        static void Replace(ref Texture2D texture, TitleWordmarkArt.Image art, string name)
        {
            if (texture)
                Destroy(texture);
            texture = new Texture2D(art.Width, art.Height, TextureFormat.RGBA32, false)
            {
                name = name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp,
            };
            var pixels = new Color32[art.Width * art.Height];
            for (int y = 0; y < art.Height; y++)
            {
                int row = (art.Height - 1 - y) * art.Width;   // a textura começa embaixo
                for (int x = 0; x < art.Width; x++)
                    pixels[y * art.Width + x] = new Color32(255, 255, 255, art.Alpha[row + x]);
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
        }

        // Em pixels da tela (y para baixo, 'dy' somado ao topo): divide pela escala do Canvas
        void Position(RawImage image, TitleWordmarkArt.Image art, int dy)
        {
            if (art == null)
                return;
            float scale = m_Scale;
            image.rectTransform.anchoredPosition = new Vector2(art.Left, -(art.Top + dy)) / scale;
            image.rectTransform.sizeDelta = new Vector2(art.Width, art.Height) / scale;
        }

        float CanvasScale()
        {
            Canvas canvas = m_Root ? m_Root.GetComponentInParent<Canvas>() : null;
            return canvas ? Mathf.Max(0.0001f, canvas.rootCanvas.scaleFactor) : 1f;
        }

        void OnDestroy()
        {
            if (m_TitleTexture)
                Destroy(m_TitleTexture);
            if (m_PromptTexture)
                Destroy(m_PromptTexture);
            if (m_Items != null)
                foreach (Item item in m_Items)
                {
                    if (item.Plain)
                        Destroy(item.Plain);
                    if (item.Marked)
                        Destroy(item.Marked);
                }
        }
    }
}
