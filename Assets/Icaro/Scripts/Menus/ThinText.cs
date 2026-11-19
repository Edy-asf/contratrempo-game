using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Icaro
{
    // Texto dos menus nas letras finas do título (pedido do usuário em 2026-11-19: todas as telas no estilo do menu
    // principal). Fica no objeto de um TextMeshProUGUI e o substitui na tela: o TMP é desligado (o código das telas
    // continua mudando texto, cor, tamanho e alinhamento nele) e uma RawImage filha mostra o mesmo texto desenhado pelo
    // TitleWordmarkArt na resolução da tela, 1 pixel da imagem = 1 pixel da tela, alinhado à grade. Só redesenha quando
    // o texto, o tamanho ou a largura mudam; a cor vem da RawImage (com a saturação reduzida, para o branco mandar).
    // Quebra linhas quando o TMP quebra e encolhe a letra quando o texto não cabe na largura do retângulo.
    [DisallowMultipleComponent]
    public class ThinText : MonoBehaviour
    {
        const float k_SizeRatio = 0.6f;     // altura da letra pelo tamanho da fonte do TMP
        const float k_MinHeight = 9f;
        const float k_LineGap = 0.85f;      // espaço entre linhas, em alturas da letra
        const float k_Saturation = 0.45f;

        static readonly Regex s_Tags = new Regex("<[^>]*>", RegexOptions.Compiled);

        // Altura da letra a 1080p (0: pela fonte do TMP), espaçamento e meia espessura (0: pela altura)
        public float Height;
        public float Track = 0.55f;
        public float Half;

        TextMeshProUGUI m_Source;
        RawImage m_Image;
        Texture2D m_Texture;
        string m_Key;
        int m_PixelWidth, m_PixelHeight;
        float m_PixelLeft, m_PixelTop;      // da imagem em relação ao topo à esquerda do bloco de texto

        // Largura do texto na tela, em pixels (0 antes do primeiro desenho)
        public float PixelWidth { get; private set; }

        public static ThinText On(TextMeshProUGUI text, float height = 0f, float track = 0.55f)
        {
            if (!text)
                return null;
            ThinText thin = text.GetComponent<ThinText>();
            if (!thin)
                thin = text.gameObject.AddComponent<ThinText>();
            if (height > 0f)
                thin.Height = height;
            thin.Track = track;
            thin.Sync();
            return thin;
        }

        void Awake()
        {
            m_Source = GetComponent<TextMeshProUGUI>();
            var go = new GameObject("Fina", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            go.AddComponent<LayoutElement>().ignoreLayout = true;
            m_Image = go.AddComponent<RawImage>();
            m_Image.raycastTarget = false;
            RectTransform rect = m_Image.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0f, 1f);
            if (m_Source)
                m_Source.enabled = false;
        }

        void LateUpdate() => Sync();

        public void Sync()
        {
            if (!m_Source || !m_Image)
                return;
            if (m_Source.enabled)
                m_Source.enabled = false;

            Canvas canvas = m_Source.canvas;
            float scale = canvas ? canvas.rootCanvas.scaleFactor : 1f;
            Vector3[] corners = m_Corners;
            m_Source.rectTransform.GetWorldCorners(corners);
            // Tela com y para baixo (os menus são Screen Space Overlay: mundo = pixels da tela)
            float screenH = Screen.height;
            float left = corners[0].x, right = corners[2].x;
            float top = screenH - corners[1].y, bottom = screenH - corners[0].y;
            float boxW = Mathf.Max(1f, right - left), boxH = Mathf.Max(1f, bottom - top);

            string text = s_Tags.Replace(m_Source.text ?? "", "");
            float lossy = m_Source.rectTransform.lossyScale.y / Mathf.Max(0.0001f, scale);
            float h = Height > 0f ? Height * scale : m_Source.fontSize * k_SizeRatio * scale;
            h = Mathf.Max(k_MinHeight * Mathf.Min(1f, scale), Mathf.Round(h * lossy));
            bool wrap = m_Source.textWrappingMode != TextWrappingModes.NoWrap;
            int wrapWidth = wrap ? Mathf.RoundToInt(boxW) : 0;

            // Sem quebra: encolhe até caber na largura (no máximo até 70%)
            if (!wrap && text.Length > 0)
            {
                float width = TitleWordmarkArt.TextWidth(text, h, Track);
                if (width > boxW + 1f)
                    h = Mathf.Max(Mathf.Round(h * 0.7f), Mathf.Floor(h * boxW / width));
            }

            float half = Half > 0f ? Half * scale : Mathf.Clamp(0.5f + h * 0.012f, 0.55f, 1.1f);
            string key = text + "|" + h + "|" + half + "|" + wrapWidth + "|" + Track;
            if (key != m_Key)
            {
                m_Key = key;
                Repaint(text, h, half, wrapWidth);
            }

            // Cor (a saturação cai: os tons ciano e vermelho das telas viram quase branco)
            Color color = m_Source.color;
            float gray = color.r * 0.3f + color.g * 0.55f + color.b * 0.15f;
            m_Image.color = new Color(Mathf.Lerp(gray, color.r, k_Saturation), Mathf.Lerp(gray, color.g, k_Saturation),
                Mathf.Lerp(gray, color.b, k_Saturation), color.a);
            m_Image.enabled = m_PixelWidth > 0;
            if (!m_Image.enabled)
                return;

            // Bloco alinhado no retângulo do TMP, em pixels inteiros
            float blockW = PixelWidth, blockH = m_BlockHeight;
            HorizontalAlignmentOptions ha = m_Source.horizontalAlignment;
            float x = ha == HorizontalAlignmentOptions.Center || ha == HorizontalAlignmentOptions.Geometry
                ? left + (boxW - blockW) / 2f
                : ha == HorizontalAlignmentOptions.Right ? right - blockW : left;
            VerticalAlignmentOptions va = m_Source.verticalAlignment;
            float y = va == VerticalAlignmentOptions.Top ? top
                : va == VerticalAlignmentOptions.Bottom ? bottom - blockH
                : top + (boxH - blockH) / 2f;
            float px = Mathf.Round(x + m_PixelLeft), py = Mathf.Round(y + m_PixelTop);

            RectTransform rect = m_Image.rectTransform;
            rect.rotation = Quaternion.identity;
            rect.position = new Vector3(px, screenH - py, corners[1].z);
            Vector3 parentScale = transform.lossyScale;
            rect.sizeDelta = new Vector2(m_PixelWidth / Mathf.Max(0.0001f, parentScale.x),
                m_PixelHeight / Mathf.Max(0.0001f, parentScale.y));
        }

        float m_BlockHeight;
        readonly Vector3[] m_Corners = new Vector3[4];
        readonly List<string> m_Lines = new List<string>();

        void Repaint(string text, float h, float half, int wrapWidth)
        {
            SplitLines(text, h, wrapWidth);
            if (m_Lines.Count == 0 || m_Lines.Count == 1 && m_Lines[0].Length == 0)
            {
                m_PixelWidth = 0;
                PixelWidth = 0f;
                m_BlockHeight = h;
                return;
            }

            float step = Mathf.Round(h * (1f + k_LineGap));
            var images = new TitleWordmarkArt.Image[m_Lines.Count];
            float widest = 0f;
            for (int i = 0; i < m_Lines.Count; i++)
            {
                images[i] = TitleWordmarkArt.PaintText(m_Lines[i], h, Track, half);
                widest = Mathf.Max(widest, TitleWordmarkArt.TextWidth(m_Lines[i], h, Track));
            }

            // Linhas centradas ou à direita conforme o alinhamento do TMP
            HorizontalAlignmentOptions ha = m_Source.horizontalAlignment;
            var offsets = new int[m_Lines.Count];
            for (int i = 0; i < m_Lines.Count; i++)
            {
                float w = TitleWordmarkArt.TextWidth(m_Lines[i], h, Track);
                offsets[i] = ha == HorizontalAlignmentOptions.Center || ha == HorizontalAlignmentOptions.Geometry
                    ? Mathf.RoundToInt((widest - w) / 2f)
                    : ha == HorizontalAlignmentOptions.Right ? Mathf.RoundToInt(widest - w) : 0;
            }
            int minLeft = int.MaxValue, minTop = int.MaxValue, maxRight = int.MinValue, maxBottom = int.MinValue;
            for (int i = 0; i < m_Lines.Count; i++)
            {
                int top = images[i].Top + (int)(i * step);
                minLeft = Mathf.Min(minLeft, images[i].Left + offsets[i]);
                minTop = Mathf.Min(minTop, top);
                maxRight = Mathf.Max(maxRight, images[i].Left + offsets[i] + images[i].Width);
                maxBottom = Mathf.Max(maxBottom, top + images[i].Height);
            }

            int width = maxRight - minLeft, height = maxBottom - minTop;
            var pixels = new Color32[width * height];
            var clear = new Color32(255, 255, 255, 0);
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = clear;
            for (int i = 0; i < m_Lines.Count; i++)
            {
                TitleWordmarkArt.Image img = images[i];
                int ox = img.Left - minLeft + offsets[i], oy = img.Top + (int)(i * step) - minTop;
                for (int yy = 0; yy < img.Height; yy++)
                {
                    int src = yy * img.Width;
                    for (int xx = 0; xx < img.Width; xx++)
                    {
                        if (img.Alpha[src + xx] != 0 && ox + xx < width)
                            pixels[(height - 1 - oy - yy) * width + ox + xx] = new Color32(255, 255, 255, 255);
                    }
                }
            }

            if (m_Texture)
                Destroy(m_Texture);
            m_Texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "TextoFino", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp,
            };
            m_Texture.SetPixels32(pixels);
            m_Texture.Apply(false, true);
            m_Image.texture = m_Texture;

            m_PixelWidth = width;
            m_PixelHeight = height;
            m_PixelLeft = minLeft;
            m_PixelTop = minTop;
            PixelWidth = widest;
            m_BlockHeight = h + (m_Lines.Count - 1) * step;
        }

        // Linhas pelo '\n' e, com quebra, pela largura (palavra por palavra)
        void SplitLines(string text, float h, int wrapWidth)
        {
            m_Lines.Clear();
            foreach (string paragraph in text.Replace("\r", "").Split('\n'))
            {
                if (wrapWidth <= 0)
                {
                    m_Lines.Add(paragraph);
                    continue;
                }

                var line = new StringBuilder();
                foreach (string word in paragraph.Split(' '))
                {
                    string candidate = line.Length == 0 ? word : line + " " + word;
                    if (line.Length > 0 && TitleWordmarkArt.TextWidth(candidate, h, Track) > wrapWidth)
                    {
                        m_Lines.Add(line.ToString());
                        line.Clear();
                        line.Append(word);
                    }
                    else
                    {
                        line.Clear();
                        line.Append(candidate);
                    }
                }
                m_Lines.Add(line.ToString());
            }
        }

        void OnDestroy()
        {
            if (m_Texture)
                Destroy(m_Texture);
        }
    }

    // Na raiz de uma tela dos menus: todo TextMeshProUGUI que aparecer embaixo dela passa para as letras finas
    public class ThinTextScope : MonoBehaviour
    {
        readonly List<TextMeshProUGUI> m_Found = new List<TextMeshProUGUI>();

        void Start() => Scan();

        void LateUpdate() => Scan();

        void Scan()
        {
            GetComponentsInChildren(true, m_Found);
            foreach (TextMeshProUGUI text in m_Found)
            {
                if (!text.GetComponent<ThinText>())
                    text.gameObject.AddComponent<ThinText>().Sync();
            }
        }
    }
}
