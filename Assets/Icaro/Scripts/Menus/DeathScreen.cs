using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Icaro
{
    // Tela de morte (o GameMenus cria ao abrir a página Death): fundo preto com manchas vermelhas nas bordas e
    // partículas subindo, emblema do ÍCARO-9 destruído com brilho pulsando, título na fonte RE (Resources/FonteRE),
    // estatísticas da run e botões inclinados no canto inferior esquerdo com a tecla de atalho ([ENTER] recomeçar,
    // [ESC] menu principal, [Q] sair). Toda a arte é desenhada em código e anima em tempo real (o jogo fica pausado).
    // A fonte RE só tem letras (sem acentos, números nem pontuação), então os textos nela passam por ForRE.
    public class DeathScreen : MonoBehaviour
    {
        // Título (fonte RE: só letras A-Z, espaço, '-', '!' e '0')
        const string k_Title = "FIM DE JOGO";
        const string k_Subtitle = "Os itens e as Cronitas desta run se perderam";

        const float k_FadeTime = 0.7f;
        const float k_InputDelay = 0.6f;

        static readonly Color k_Red = new Color(0.86f, 0.1f, 0.07f);
        static readonly Color k_DarkRed = new Color(0.45f, 0.04f, 0.03f);
        static readonly Color k_LabelColor = new Color(0.72f, 0.42f, 0.4f);
        static readonly Color k_PlateFill = new Color(0.05f, 0.05f, 0.05f, 0.88f);
        static readonly Color k_PlateFillHover = new Color(0.24f, 0.03f, 0.02f, 0.95f);
        static readonly Color k_PlateBorder = new Color(0.48f, 0.48f, 0.4f, 1f);
        static readonly Color k_PlateBorderHover = new Color(1f, 0.22f, 0.15f, 1f);
        static readonly Color k_PlateText = new Color(0.88f, 0.88f, 0.84f);

        static Texture2D s_Background;
        static Texture2D s_Dot;
        static Texture2D s_Glow;
        static Texture2D s_Emblem;

        CanvasGroup m_Group;
        RectTransform m_Root;
        RectTransform m_Emblem;
        Image m_Halo;
        RectTransform m_Title;
        float m_Start;
        Action m_Restart, m_Menu, m_Quit;
        readonly List<Particle> m_Particles = new List<Particle>();
        readonly List<PlateButton> m_Buttons = new List<PlateButton>();
        readonly List<UnityEngine.Object> m_Owned = new List<UnityEngine.Object>();

        struct Particle
        {
            public RectTransform Rect;
            public Image Image;
            public Vector2 Velocity;
            public float Alpha;
            public float Phase;
        }

        public static DeathScreen Create(RectTransform layer, MenuKit kit, Action restart, Action menu, Action quit)
        {
            RectTransform root = ItemUI.Rect("TelaMorte", layer, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = root.offsetMax = Vector2.zero;
            var screen = root.gameObject.AddComponent<DeathScreen>();
            screen.Build(root, kit, restart, menu, quit);
            return screen;
        }

        void Build(RectTransform root, MenuKit kit, Action restart, Action menu, Action quit)
        {
            m_Root = root;
            m_Restart = restart;
            m_Menu = menu;
            m_Quit = quit;
            m_Start = Time.unscaledTime;
            m_Group = root.gameObject.AddComponent<CanvasGroup>();
            m_Group.alpha = 0f;

            TMP_FontAsset fontRE = Resources.Load<TMP_FontAsset>("FonteRE");

            // Fundo: preto com manchas e fumaça vermelhas nas bordas
            Image back = ItemUI.Fill("Fundo", root, 0f, Color.white);
            back.sprite = ToSprite(BackgroundTexture(), m_Owned);
            back.type = Image.Type.Simple;

            BuildParticles(root);

            // Conteúdo no tamanho de referência (1920 x 1080), centralizado
            RectTransform panel = ItemUI.Rect("Painel", root, new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(1920f, 1080f));

            // Emblema com halo
            m_Halo = ItemUI.Panel("Halo", panel, new Vector2(0.5f, 0.5f), new Vector2(0f, 215f),
                new Vector2(460f, 460f), new Color(1f, 0.12f, 0.06f, 0.75f));
            m_Halo.sprite = ToSprite(GlowTexture(), m_Owned);
            m_Emblem = ItemUI.Panel("Emblema", panel, new Vector2(0.5f, 0.5f), new Vector2(0f, 215f),
                new Vector2(220f, 220f), Color.white).rectTransform;
            m_Emblem.GetComponent<Image>().sprite = ToSprite(EmblemTexture(), m_Owned);

            // Título na fonte RE com brilho vermelho
            TextMeshProUGUI title = ItemUI.Text("Titulo", panel, new Vector2(0.5f, 0.5f), new Vector2(0f, 20f),
                new Vector2(1700f, 160f), 128f, TextAlignmentOptions.Center, k_Red);
            if (fontRE) title.font = fontRE;
            title.textWrappingMode = TextWrappingModes.NoWrap;
            title.characterSpacing = 6f;
            title.text = ForRE(k_Title);
            Material glow = new Material(title.fontSharedMaterial);
            m_Owned.Add(glow);
            glow.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            glow.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(1f, 0.05f, 0.02f, 0.55f));
            glow.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0f);
            glow.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, 0f);
            glow.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.35f);
            glow.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.85f);
            title.fontSharedMaterial = glow;
            m_Title = title.rectTransform;

            TextMeshProUGUI sub = ItemUI.Text("Subtitulo", panel, new Vector2(0.5f, 0.5f), new Vector2(0f, -88f),
                new Vector2(1200f, 40f), 24f, TextAlignmentOptions.Center, k_LabelColor);
            sub.text = k_Subtitle;

            BuildStats(panel, fontRE, -150f);

            // Botões no canto inferior esquerdo
            float x = 70f;
            x = AddButton(kit, root, fontRE, "ENTER", "Recomeçar", x, m_Restart);
            x = AddButton(kit, root, fontRE, "ESC", "Menu principal", x, m_Menu);
            AddButton(kit, root, fontRE, "Q", "Sair do jogo", x, m_Quit);
        }

        void OnDestroy()
        {
            foreach (UnityEngine.Object owned in m_Owned)
            {
                if (owned) Destroy(owned);
            }
        }

        void Update()
        {
            float t = Time.unscaledTime - m_Start;
            float dt = Time.unscaledDeltaTime;

            m_Group.alpha = Mathf.SmoothStep(0f, 1f, t / k_FadeTime);

            // Título: entra um pouco maior e assenta; emblema e halo pulsam
            float settle = Mathf.SmoothStep(0f, 1f, t / 0.9f);
            m_Title.localScale = Vector3.one * Mathf.Lerp(1.12f, 1f, settle);
            float pulse = 0.5f + 0.5f * Mathf.Sin(t * 2.6f);
            m_Halo.color = new Color(1f, 0.12f, 0.06f, Mathf.Lerp(0.45f, 0.85f, pulse) * settle);
            m_Halo.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.94f, 1.06f, pulse);
            m_Emblem.localScale = Vector3.one * Mathf.Lerp(0.8f, 1f, settle) * (1f + 0.015f * pulse);

            // Partículas subindo devagar, piscando, e voltando por baixo
            Vector2 size = m_Root.rect.size;
            for (int i = 0; i < m_Particles.Count; i++)
            {
                Particle p = m_Particles[i];
                Vector2 pos = p.Rect.anchoredPosition + p.Velocity * dt;
                if (pos.y > size.y * 0.5f + 40f) pos.y = -size.y * 0.5f - 40f;
                if (pos.x > size.x * 0.5f + 40f) pos.x = -size.x * 0.5f - 40f;
                if (pos.x < -size.x * 0.5f - 40f) pos.x = size.x * 0.5f + 40f;
                p.Rect.anchoredPosition = pos;
                float flicker = 0.65f + 0.35f * Mathf.Sin(t * 1.7f + p.Phase);
                float edge = EdgeFactor(pos.x / Mathf.Max(1f, size.x * 0.5f), pos.y / Mathf.Max(1f, size.y * 0.5f));
                Color c = p.Image.color;
                c.a = p.Alpha * flicker * Mathf.Lerp(0.25f, 1f, edge);
                p.Image.color = c;
            }

            // Botões deslizam da esquerda, um depois do outro
            for (int i = 0; i < m_Buttons.Count; i++)
                m_Buttons[i].Animate(t - 0.35f - i * 0.08f, dt);

            if (t < k_InputDelay) return;
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame) m_Restart?.Invoke();
            else if (keyboard.escapeKey.wasPressedThisFrame) m_Menu?.Invoke();
            else if (keyboard.qKey.wasPressedThisFrame) m_Quit?.Invoke();
        }

        // ---------- estatísticas ----------

        void BuildStats(RectTransform panel, TMP_FontAsset fontRE, float top)
        {
            RunStats stats = RunStats.Instance;
            if (!stats) return;

            (string, string)[] cells =
            {
                ("Tempo", RunStats.FormatTime(stats.PlayTime)),
                ("Salas", stats.RoomsCleared.ToString()),
                ("Chefes", stats.BossesDefeated.ToString()),
                ("Abates", stats.Kills.ToString()),
                ("Itens", stats.ItemsCollected.ToString()),
                ("Dano causado", stats.DamageDealt.ToString("0")),
                ("Dano recebido", stats.DamageTaken.ToString("0")),
                ("Cronitas", stats.CronitasEarned.ToString()),
                ("Maior mult", stats.MaxMultiplier.ToString("0.0") + "x"),
                ("Mult atual", TimeManager.CurrentMultiplier.ToString("0.0") + "x"),
            };

            const int perRow = 5;
            const float cellWidth = 230f;
            const float rowHeight = 86f;

            // Linha fina separando o título das estatísticas
            ItemUI.Panel("Linha", panel, new Vector2(0.5f, 0.5f), new Vector2(0f, top + 26f),
                new Vector2(cellWidth * perRow, 2f), new Color(k_DarkRed.r, k_DarkRed.g, k_DarkRed.b, 0.8f));

            for (int i = 0; i < cells.Length; i++)
            {
                int row = i / perRow;
                int col = i % perRow;
                Vector2 pos = new Vector2((col - (perRow - 1) * 0.5f) * cellWidth, top - row * rowHeight);

                TextMeshProUGUI label = ItemUI.Text("Rotulo", panel, new Vector2(0.5f, 0.5f), pos,
                    new Vector2(cellWidth, 30f), 20f, TextAlignmentOptions.Center, k_LabelColor);
                if (fontRE) label.font = fontRE;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.text = ForRE(cells[i].Item1);

                TextMeshProUGUI value = ItemUI.Text("Valor", panel, new Vector2(0.5f, 0.5f),
                    pos + new Vector2(0f, -34f), new Vector2(cellWidth, 40f), 32f, TextAlignmentOptions.Center,
                    new Color(0.95f, 0.92f, 0.9f));
                value.fontStyle = FontStyles.Bold;
                value.text = cells[i].Item2;
            }
        }

        // ---------- botões ----------

        float AddButton(MenuKit kit, RectTransform root, TMP_FontAsset fontRE, string key, string label, float x,
            Action action)
        {
            const float height = 54f;
            const float slant = 16f;
            const float pad = 22f;
            const float gap = 12f;

            RectTransform rect = ItemUI.Rect("Botao_" + key, root, new Vector2(0f, 0f), new Vector2(x, 56f),
                new Vector2(100f, height));
            rect.pivot = new Vector2(0f, 0f);

            Image fill = ItemUI.Fill("Fundo", rect, 0f, k_PlateFill);
            Image border = ItemUI.Fill("Borda", rect, 0f, k_PlateBorder);

            TextMeshProUGUI keyText = ItemUI.Text("Tecla", rect, new Vector2(0f, 0.5f), Vector2.zero,
                new Vector2(200f, height), 22f, TextAlignmentOptions.MidlineLeft, k_PlateText);
            keyText.fontStyle = FontStyles.Bold;
            keyText.textWrappingMode = TextWrappingModes.NoWrap;
            keyText.text = "[" + key + "]";

            TextMeshProUGUI labelText = ItemUI.Text("Texto", rect, new Vector2(0f, 0.5f), Vector2.zero,
                new Vector2(400f, height), 26f, TextAlignmentOptions.MidlineLeft, k_PlateText);
            if (fontRE) labelText.font = fontRE;
            labelText.textWrappingMode = TextWrappingModes.NoWrap;
            labelText.text = ForRE(label);

            float keyWidth = keyText.GetPreferredValues(keyText.text).x;
            float labelWidth = labelText.GetPreferredValues(labelText.text).x;
            float width = slant + pad + keyWidth + 10f + labelWidth + pad;

            rect.sizeDelta = new Vector2(width, height);
            keyText.rectTransform.pivot = labelText.rectTransform.pivot = new Vector2(0f, 0.5f);
            keyText.rectTransform.sizeDelta = new Vector2(keyWidth + 4f, height);
            labelText.rectTransform.sizeDelta = new Vector2(labelWidth + 4f, height);
            keyText.rectTransform.anchoredPosition = new Vector2(slant * 0.5f + pad, 0f);
            labelText.rectTransform.anchoredPosition = new Vector2(slant * 0.5f + pad + keyWidth + 10f, 2f);

            Texture2D fillTex = PlateTexture(width, height, slant, 0f);
            Texture2D borderTex = PlateTexture(width, height, slant, 2f);
            m_Owned.Add(fillTex);
            m_Owned.Add(borderTex);
            fill.sprite = ToSprite(fillTex, m_Owned);
            border.sprite = ToSprite(borderTex, m_Owned);

            var button = new PlateButton
            {
                Rect = rect, Fill = fill, Border = border, Key = keyText, Label = labelText, OnClick = action,
                BaseX = x,
            };
            button.Animate(-1f, 0f);
            kit.Add(button);
            m_Buttons.Add(button);
            return x + width + gap;
        }

        class PlateButton : MenuKit.Control
        {
            public Image Fill;
            public Image Border;
            public TextMeshProUGUI Key;
            public TextMeshProUGUI Label;
            public Action OnClick;
            public float BaseX;
            float m_Hover;
            float m_Enter;
            bool m_Hovered;

            public override void Tick(MenuKit kit, bool hover, bool click, bool held, Vector2 mouse)
            {
                m_Hovered = hover && m_Enter > 0.95f;
                if (click && m_Enter > 0.95f) OnClick?.Invoke();
            }

            public void Animate(float time, float dt)
            {
                m_Enter = Mathf.Clamp01(time / 0.35f);
                float ease = 1f - Mathf.Pow(1f - m_Enter, 3f);
                m_Hover = Mathf.MoveTowards(m_Hover, m_Hovered ? 1f : 0f, dt * 8f);
                Rect.anchoredPosition = new Vector2(BaseX - 60f * (1f - ease) + 6f * m_Hover, 56f);

                float alpha = ease;
                Color fill = Color.Lerp(k_PlateFill, k_PlateFillHover, m_Hover);
                fill.a *= alpha;
                Fill.color = fill;
                Color border = Color.Lerp(k_PlateBorder, k_PlateBorderHover, m_Hover);
                border.a *= alpha;
                Border.color = border;
                Color text = Color.Lerp(k_PlateText, Color.white, m_Hover);
                text.a = alpha;
                Label.color = text;
                Color key = Color.Lerp(k_PlateText, new Color(1f, 0.45f, 0.38f), m_Hover);
                key.a = alpha;
                Key.color = key;
            }
        }

        // ---------- partículas ----------

        void BuildParticles(RectTransform root)
        {
            var random = new System.Random(Environment.TickCount);
            Sprite dot = ToSprite(DotTexture(), m_Owned);
            for (int i = 0; i < 55; i++)
            {
                bool bokeh = i % 6 == 0;
                float size = bokeh ? Range(random, 26f, 54f) : Range(random, 4f, 15f);
                Image image = ItemUI.Panel("Particula", root, new Vector2(0.5f, 0.5f),
                    new Vector2(Range(random, -980f, 980f), Range(random, -560f, 560f)), new Vector2(size, size),
                    new Color(Range(random, 0.75f, 1f), Range(random, 0.08f, 0.2f), Range(random, 0.05f, 0.12f), 0f));
                image.sprite = dot;
                m_Particles.Add(new Particle
                {
                    Rect = image.rectTransform,
                    Image = image,
                    Velocity = new Vector2(Range(random, -10f, 10f), Range(random, 6f, bokeh ? 14f : 26f)),
                    Alpha = bokeh ? Range(random, 0.15f, 0.3f) : Range(random, 0.35f, 0.85f),
                    Phase = Range(random, 0f, 6.28f),
                });
            }
        }

        static float Range(System.Random random, float min, float max) =>
            min + (float)random.NextDouble() * (max - min);

        // 0 no centro da tela, 1 nas bordas (x e y de -1 a 1)
        static float EdgeFactor(float x, float y)
        {
            float d = Mathf.Sqrt(x * x * 0.8f + y * y * 1.1f);
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1.05f, d));
        }

        // ---------- texto na fonte RE ----------

        // Maiúsculas sem acentos (a fonte RE não tem acentos nem cedilha)
        public static string ForRE(string text)
        {
            const string from = "ÁÀÂÃÄÉÈÊËÍÌÎÏÓÒÔÕÖÚÙÛÜÇÑ";
            const string to = "AAAAAEEEEIIIIOOOOOUUUUCN";
            var builder = new StringBuilder(text.Length);
            foreach (char raw in text.ToUpperInvariant())
            {
                int index = from.IndexOf(raw);
                builder.Append(index >= 0 ? to[index] : raw);
            }

            return builder.ToString();
        }

        // ---------- arte gerada em código ----------

        static Sprite ToSprite(Texture2D texture, List<UnityEngine.Object> owner = null)
        {
            Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.5f), 100f);
            owner?.Add(sprite);
            return sprite;
        }

        static Texture2D NewTexture(int width, int height, string name)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            return texture;
        }

        // Preto com manchas e respingos vermelhos concentrados nas bordas
        static Texture2D BackgroundTexture()
        {
            if (s_Background) return s_Background;
            const int w = 480, h = 270;
            var color = new Color[w * h];
            var random = new System.Random(9);

            // Fumaça: manchas grandes e fracas; respingos: pequenas e mais fortes
            for (int pass = 0; pass < 2; pass++)
            {
                int count = pass == 0 ? 70 : 170;
                for (int n = 0; n < count; n++)
                {
                    float px, py, edge;
                    do
                    {
                        px = Range(random, 0f, w);
                        py = Range(random, 0f, h);
                        edge = EdgeFactor(px / w * 2f - 1f, py / h * 2f - 1f);
                    } while (random.NextDouble() > edge * edge);

                    float radius = pass == 0 ? Range(random, 22f, 60f) : Range(random, 1.5f, 9f);
                    float strength = (pass == 0 ? Range(random, 0.05f, 0.13f) : Range(random, 0.12f, 0.42f)) * edge;
                    float softness = pass == 0 ? 1f : Range(random, 0.25f, 0.7f);
                    int x0 = Mathf.Max(0, (int)(px - radius)), x1 = Mathf.Min(w - 1, (int)(px + radius));
                    int y0 = Mathf.Max(0, (int)(py - radius)), y1 = Mathf.Min(h - 1, (int)(py + radius));
                    for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float d = Mathf.Sqrt((x - px) * (x - px) + (y - py) * (y - py)) / radius;
                        if (d >= 1f) continue;
                        float a = strength * Mathf.SmoothStep(0f, 1f, (1f - d) / softness);
                        Color c = color[y * w + x];
                        c.r += a;
                        c.g += a * 0.06f;
                        c.b += a * 0.05f;
                        color[y * w + x] = c;
                    }
                }
            }

            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float edge = EdgeFactor(x / (float)w * 2f - 1f, y / (float)h * 2f - 1f);
                Color c = color[y * w + x];
                // Tom de base: quase preto no centro, vermelho escuro nas bordas
                c.r = Mathf.Min(1f, c.r + 0.015f + 0.09f * edge);
                c.g = Mathf.Min(1f, c.g + 0.005f + 0.01f * edge);
                c.b = Mathf.Min(1f, c.b + 0.008f + 0.01f * edge);
                c.a = 1f;
                color[y * w + x] = c;
            }

            s_Background = NewTexture(w, h, "FundoMorte");
            s_Background.SetPixels(color);
            s_Background.Apply();
            return s_Background;
        }

        // Ponto macio para as partículas
        static Texture2D DotTexture()
        {
            if (s_Dot) return s_Dot;
            const int size = 64;
            s_Dot = NewTexture(size, size, "PontoMorte");
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = new Vector2(x + 0.5f - size * 0.5f, y + 0.5f - size * 0.5f).magnitude / (size * 0.5f);
                float a = Mathf.Clamp01((1f - d) * 3f);
                pixels[y * size + x] = new Color(1f, 1f, 1f, a * a);
            }

            s_Dot.SetPixels(pixels);
            s_Dot.Apply();
            return s_Dot;
        }

        // Halo radial atrás do emblema
        static Texture2D GlowTexture()
        {
            if (s_Glow) return s_Glow;
            const int size = 128;
            s_Glow = NewTexture(size, size, "HaloMorte");
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = new Vector2(x + 0.5f - size * 0.5f, y + 0.5f - size * 0.5f).magnitude / (size * 0.5f);
                float a = Mathf.Clamp01(1f - d);
                pixels[y * size + x] = new Color(1f, 1f, 1f, a * a * a);
            }

            s_Glow.SetPixels(pixels);
            s_Glow.Apply();
            return s_Glow;
        }

        // Placa inclinada dos botões (paralelogramo); border > 0 desenha só o contorno
        static Texture2D PlateTexture(float width, float height, float slant, float border)
        {
            const float scale = 2f;
            int w = Mathf.CeilToInt(width * scale), h = Mathf.CeilToInt(height * scale);
            float s = slant * scale, b = border * scale;
            Texture2D texture = NewTexture(w, h, "PlacaMorte");
            var pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float fy = y + 0.5f;
                float left = s * fy / h;
                float right = w - s + s * fy / h;
                for (int x = 0; x < w; x++)
                {
                    float fx = x + 0.5f;
                    float d = Mathf.Min(Mathf.Min(fx - left, right - fx) * 0.95f, Mathf.Min(fy, h - fy));
                    float inside = Mathf.Clamp01(d + 0.5f);
                    float a = b > 0f ? inside - Mathf.Clamp01(d - b + 0.5f) : inside;
                    pixels[y * w + x] = new Color(1f, 1f, 1f, a);
                }
            }

            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        // Emblema: cabeça do ÍCARO-9 destruída (capacete com antena, visor com um olho em X, rachadura e grade)
        static Texture2D EmblemTexture()
        {
            if (s_Emblem) return s_Emblem;
            const int size = 256;
            s_Emblem = NewTexture(size, size, "EmblemaMorte");
            var pixels = new Color[size * size];
            float px = 2.2f / size;

            Color shell = new Color(0.86f, 0.12f, 0.08f);
            Color shellTop = new Color(1f, 0.32f, 0.22f);
            Color dark = new Color(0.14f, 0.01f, 0.01f);
            Color eye = new Color(1f, 0.62f, 0.5f);

            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f) * 1.08f;

                // Silhueta: crânio, mandíbula, laterais e antena
                float head = Mathf.Min(Circle(p, new Vector2(0f, 0.12f), 0.6f),
                    RoundBox(p, new Vector2(0f, -0.3f), new Vector2(0.46f, 0.36f), 0.16f));
                head = Mathf.Min(head, Circle(p, new Vector2(-0.64f, 0.02f), 0.15f));
                head = Mathf.Min(head, Circle(p, new Vector2(0.64f, 0.02f), 0.15f));
                head = Mathf.Min(head, Segment(p, new Vector2(0f, 0.7f), new Vector2(0.06f, 0.9f), 0.035f));
                head = Mathf.Min(head, Circle(p, new Vector2(0.07f, 0.93f), 0.07f));

                float shape = Coverage(head, px);
                if (shape <= 0f)
                {
                    pixels[y * size + x] = Color.clear;
                    continue;
                }

                Color c = Color.Lerp(shell, shellTop, Mathf.InverseLerp(-0.5f, 0.75f, p.y) * 0.6f);
                // Contorno interno mais escuro
                c = Color.Lerp(c, new Color(0.5f, 0.04f, 0.03f), Coverage(-(head + 0.045f), px));

                // Visor, grade da boca e rachadura
                float visor = Segment(p, new Vector2(-0.34f, 0.1f), new Vector2(0.34f, 0.1f), 0.17f);
                float grill = Mathf.Min(Segment(p, new Vector2(-0.2f, -0.34f), new Vector2(0.2f, -0.34f), 0.035f),
                    Segment(p, new Vector2(-0.2f, -0.48f), new Vector2(0.2f, -0.48f), 0.035f));
                float crack = Mathf.Min(Segment(p, new Vector2(0.12f, 0.72f), new Vector2(0.02f, 0.52f), 0.022f),
                    Mathf.Min(Segment(p, new Vector2(0.02f, 0.52f), new Vector2(0.17f, 0.36f), 0.022f),
                        Segment(p, new Vector2(0.17f, 0.36f), new Vector2(0.08f, 0.27f), 0.018f)));
                c = Color.Lerp(c, dark, Coverage(Mathf.Min(visor, Mathf.Min(grill, crack)), px));

                // Olhos: o esquerdo em X, o direito apagando
                float cross = Mathf.Min(
                    Segment(p, new Vector2(-0.26f, 0.03f), new Vector2(-0.1f, 0.17f), 0.03f),
                    Segment(p, new Vector2(-0.26f, 0.17f), new Vector2(-0.1f, 0.03f), 0.03f));
                c = Color.Lerp(c, eye, Coverage(cross, px));
                c = Color.Lerp(c, new Color(0.7f, 0.12f, 0.08f), Coverage(Circle(p, new Vector2(0.19f, 0.1f), 0.065f), px));

                c.a = shape;
                pixels[y * size + x] = c;
            }

            s_Emblem.SetPixels(pixels);
            s_Emblem.Apply();
            return s_Emblem;
        }

        static float Coverage(float distance, float pixel) => Mathf.Clamp01(0.5f - distance / pixel);

        static float Circle(Vector2 p, Vector2 center, float radius) => (p - center).magnitude - radius;

        static float RoundBox(Vector2 p, Vector2 center, Vector2 half, float radius)
        {
            Vector2 q = new Vector2(Mathf.Abs(p.x - center.x), Mathf.Abs(p.y - center.y)) - half +
                        Vector2.one * radius;
            return Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - radius;
        }

        static float Segment(Vector2 p, Vector2 a, Vector2 b, float radius)
        {
            Vector2 pa = p - a, ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
            return (pa - ba * h).magnitude - radius;
        }
    }
}
