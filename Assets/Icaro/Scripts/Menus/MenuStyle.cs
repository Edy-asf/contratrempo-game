using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Icaro
{
    // Estilo comum dos menus (título, pausa, configurações e créditos): paleta azul-escura e fria, fonte RE
    // (Resources/FonteRE), placas chanfradas desenhadas em código (título da tela e botões com aba à esquerda e ponta à
    // direita) e o escurecimento do fundo. A tela de morte tem a própria paleta vermelha (DeathScreen).
    public static class MenuStyle
    {
        // Paleta
        public static readonly Color Fill = new Color(0.035f, 0.065f, 0.12f, 0.94f);
        public static readonly Color Border = new Color(0.22f, 0.38f, 0.6f, 1f);
        public static readonly Color Text = new Color(0.86f, 0.92f, 0.98f);
        public static readonly Color Muted = new Color(0.55f, 0.65f, 0.78f);
        public static readonly Color Title = new Color(0.45f, 0.85f, 1f);
        public static readonly Color SelectedFill = new Color(0.1f, 0.38f, 0.78f, 0.98f);
        public static readonly Color SelectedBorder = new Color(0.58f, 0.9f, 1f, 1f);
        public static readonly Color Shade = new Color(0.01f, 0.02f, 0.045f);

        public const float ButtonWidth = 480f;
        public const float ButtonHeight = 50f;
        public const float ButtonStep = 62f;
        public const float HeaderHeight = 70f;
        const float k_TabWidth = 18f;

        static TMP_FontAsset s_Font;
        static bool s_FontLoaded;
        static Texture2D s_Shade;
        static Texture2D s_LeftShade;

        // Fonte RE (nula se o asset não existir; aí fica a fonte padrão)
        public static TMP_FontAsset Font
        {
            get
            {
                if (!s_FontLoaded || !s_Font)
                {
                    s_Font = Resources.Load<TMP_FontAsset>("FonteRE");
                    s_FontLoaded = true;
                }

                return s_Font;
            }
        }

        // Texto na fonte RE (maiúsculas sem acento, porque a fonte só tem letras)
        public static TextMeshProUGUI REText(string name, Transform parent, Vector2 anchor, Vector2 position,
            Vector2 size, float fontSize, TextAlignmentOptions alignment, Color color, string text)
        {
            TextMeshProUGUI tmp = ItemUI.Text(name, parent, anchor, position, size, fontSize, alignment, color);
            if (Font) tmp.font = Font;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.text = DeathScreen.ForRE(text);
            return tmp;
        }

        // Retângulo que cobre o pai inteiro
        public static RectTransform FullRect(string name, Transform parent)
        {
            RectTransform rect = ItemUI.Rect(name, parent, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        // Escurecimento do fundo: leftOnly = só atrás da coluna da esquerda (menu principal, com o vídeo)
        public static Image Backdrop(Transform parent, bool leftOnly, List<UnityEngine.Object> owned)
        {
            Image shade = ItemUI.Fill("Fundo", parent, 0f, Color.white);
            Texture2D texture = leftOnly ? LeftShadeTexture() : ShadeTexture();
            Sprite sprite = ToSprite(texture);
            owned.Add(sprite);
            shade.sprite = sprite;
            return shade;
        }

        // Placa do título da tela: ponta à esquerda, lado direito inclinado e linha embaixo
        public static RectTransform Header(Transform parent, string title, Vector2 position, float width,
            List<UnityEngine.Object> owned)
        {
            float height = HeaderHeight;
            RectTransform rect = ItemUI.Rect("Cabecalho", parent, new Vector2(0f, 1f), position,
                new Vector2(width, height));
            rect.pivot = new Vector2(0f, 1f);
            Vector2[] shape =
            {
                new Vector2(14f, 0f), new Vector2(width, 0f), new Vector2(width - 26f, height),
                new Vector2(18f, height), new Vector2(0f, height * 0.6f),
            };
            PlateImages(rect, shape, width, height, 2f, owned, out Image fill, out Image border);
            fill.color = Fill;
            border.color = Border;

            ItemUI.Panel("Linha", rect, new Vector2(0f, 0f), new Vector2(10f, -8f), new Vector2(width + 10f, 2f),
                new Color(Border.r, Border.g, Border.b, 0.7f));

            TextMeshProUGUI text = REText("Titulo", rect, new Vector2(0f, 0.5f), new Vector2(36f, 2f),
                new Vector2(width - 60f, height), 42f, TextAlignmentOptions.MidlineLeft, Title, title);
            text.rectTransform.pivot = new Vector2(0f, 0.5f);
            return rect;
        }

        // Botão em placa: aba pequena à esquerda e barra com ponta à direita; o pivô fica no canto de cima à esquerda
        public static PlateButton Button(Transform parent, string label, Vector2 anchor, Vector2 position, float width,
            Action onClick, List<UnityEngine.Object> owned, float fontSize = 26f)
        {
            float w = width, h = ButtonHeight;
            RectTransform rect = ItemUI.Rect("Botao_" + label, parent, anchor, position, new Vector2(w, h));
            rect.pivot = new Vector2(0f, 1f);

            Vector2[] tab =
            {
                new Vector2(0f, 0f), new Vector2(k_TabWidth, 0f), new Vector2(k_TabWidth, h),
                new Vector2(7f, h), new Vector2(0f, h - 7f),
            };
            float x0 = k_TabWidth + 5f;
            Vector2[] bar =
            {
                new Vector2(x0 + 10f, 0f), new Vector2(w - 16f, 0f), new Vector2(w, h * 0.5f),
                new Vector2(w - 12f, h), new Vector2(w * 0.62f, h), new Vector2(w * 0.62f - 6f, h - 5f),
                new Vector2(x0, h - 5f), new Vector2(x0, 10f),
            };
            PlateImages(rect, tab, w, h, 2f, owned, out Image tabFill, out Image tabBorder);
            PlateImages(rect, bar, w, h, 2f, owned, out Image fill, out Image border);

            TextMeshProUGUI text = REText("Texto", rect, new Vector2(0f, 0.5f), new Vector2(x0 + 22f, 1f),
                new Vector2(w - x0 - 60f, h), fontSize, TextAlignmentOptions.MidlineLeft, Text, label);
            text.rectTransform.pivot = new Vector2(0f, 0.5f);

            var button = new PlateButton
            {
                Rect = rect, Fill = fill, Border = border, TabFill = tabFill, TabBorder = tabBorder, Label = text,
                OnClick = onClick, BaseX = position.x,
            };
            button.Animate(1f, 0f, false);
            return button;
        }

        // Botão em placa (controle do MenuKit): azul-marinho, azul vivo quando selecionado ou com o mouse em cima
        public class PlateButton : MenuKit.Control
        {
            public Image Fill, Border, TabFill, TabBorder;
            public TextMeshProUGUI Label;
            public Action OnClick;
            public float BaseX;
            public bool Hovered;
            // Fica aceso mesmo sem o mouse (aba atual das configurações)
            public bool Selected;
            float m_Highlight;
            float m_Enter = 1f;

            public override void Tick(MenuKit kit, bool hover, bool click, bool held, Vector2 mouse)
            {
                Hovered = hover;
                if (click && m_Enter > 0.9f) OnClick?.Invoke();
            }

            // time: tempo desde a entrada (negativo = ainda não entrou); highlighted: selecionado pelo menu
            public void Animate(float time, float dt, bool highlighted)
            {
                m_Enter = Mathf.Clamp01(time / 0.22f);
                float ease = 1f - Mathf.Pow(1f - m_Enter, 3f);
                bool lit = highlighted || Selected;
                m_Highlight = dt > 0f ? Mathf.MoveTowards(m_Highlight, lit ? 1f : 0f, dt * 10f) : (lit ? 1f : 0f);
                Vector2 pos = Rect.anchoredPosition;
                Rect.anchoredPosition = new Vector2(BaseX - 40f * (1f - ease) + 8f * m_Highlight, pos.y);

                Color fill = Color.Lerp(MenuStyle.Fill, SelectedFill, m_Highlight);
                Color border = Color.Lerp(MenuStyle.Border, SelectedBorder, m_Highlight);
                Color text = Color.Lerp(MenuStyle.Text, Color.white, m_Highlight);
                fill.a *= ease;
                border.a *= ease;
                text.a = ease;
                Fill.color = fill;
                Border.color = border;
                TabFill.color = fill;
                TabBorder.color = border;
                Label.color = text;
            }
        }

        // ---------- arte gerada em código ----------

        // Duas imagens (preenchimento e contorno) do mesmo polígono, cobrindo o retângulo do pai
        public static void PlateImages(RectTransform parent, Vector2[] shape, float width, float height, float border,
            List<UnityEngine.Object> owned, out Image fill, out Image outline)
        {
            Texture2D fillTex = PolygonTexture(shape, width, height, 0f);
            Texture2D borderTex = PolygonTexture(shape, width, height, border);
            Sprite fillSprite = ToSprite(fillTex);
            Sprite borderSprite = ToSprite(borderTex);
            owned.Add(fillTex);
            owned.Add(borderTex);
            owned.Add(fillSprite);
            owned.Add(borderSprite);
            fill = ItemUI.Fill("Fundo", parent, 0f, Color.white);
            fill.sprite = fillSprite;
            outline = ItemUI.Fill("Borda", parent, 0f, Color.white);
            outline.sprite = borderSprite;
        }

        public static Sprite ToSprite(Texture2D texture) =>
            Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f);

        // Polígono (pontos em unidades da tela, origem embaixo à esquerda) desenhado em 2x com borda suave;
        // border > 0 desenha só o contorno com essa espessura
        public static Texture2D PolygonTexture(Vector2[] shape, float width, float height, float border)
        {
            const float scale = 2f;
            int w = Mathf.CeilToInt(width * scale), h = Mathf.CeilToInt(height * scale);
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "PlacaMenu", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
            };
            var pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Vector2 p = new Vector2((x + 0.5f) / scale, (y + 0.5f) / scale);
                float d = SignedDistance(p, shape) * scale;
                float inside = Mathf.Clamp01(0.5f - d);
                float a = border > 0f ? inside - Mathf.Clamp01(0.5f - (d + border * scale)) : inside;
                pixels[y * w + x] = new Color(1f, 1f, 1f, a);
            }

            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        // Distância até a borda do polígono: negativa dentro, positiva fora
        static float SignedDistance(Vector2 p, Vector2[] v)
        {
            float best = float.MaxValue;
            bool inside = false;
            for (int i = 0, j = v.Length - 1; i < v.Length; j = i++)
            {
                Vector2 a = v[j], b = v[i];
                Vector2 ab = b - a, ap = p - a;
                float t = Mathf.Clamp01(Vector2.Dot(ap, ab) / Vector2.Dot(ab, ab));
                best = Mathf.Min(best, (ap - ab * t).sqrMagnitude);
                if ((a.y > p.y) != (b.y > p.y) && p.x < a.x + (p.y - a.y) / (b.y - a.y) * (b.x - a.x))
                    inside = !inside;
            }

            float d = Mathf.Sqrt(best);
            return inside ? -d : d;
        }

        // Escurecimento: forte à esquerda, mais leve no meio e um pouco mais forte à direita
        static Texture2D ShadeTexture()
        {
            if (s_Shade) return s_Shade;
            s_Shade = GradientTexture("SombraMenu", t =>
            {
                float a = Mathf.Lerp(0.92f, 0.6f, Mathf.SmoothStep(0f, 1f, t * 1.6f));
                return t > 0.7f ? Mathf.Lerp(a, 0.8f, (t - 0.7f) / 0.3f) : a;
            });
            return s_Shade;
        }

        // Escurecimento do menu principal: só atrás da coluna da esquerda, sumindo antes do meio da tela
        static Texture2D LeftShadeTexture()
        {
            if (s_LeftShade) return s_LeftShade;
            s_LeftShade = GradientTexture("SombraTitulo",
                t => Mathf.Lerp(0.82f, 0f, Mathf.SmoothStep(0f, 1f, t / 0.6f)));
            return s_LeftShade;
        }

        static Texture2D GradientTexture(string name, Func<float, float> alpha)
        {
            const int w = 256;
            var texture = new Texture2D(w, 1, TextureFormat.RGBA32, false)
            {
                name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
            };
            var pixels = new Color[w];
            for (int x = 0; x < w; x++)
                pixels[x] = new Color(Shade.r, Shade.g, Shade.b, alpha(x / (w - 1f)));
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }
    }
}
