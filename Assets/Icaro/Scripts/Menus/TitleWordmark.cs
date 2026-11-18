using UnityEngine;
using UnityEngine.UI;

namespace Icaro
{
    // Tela de início (pedido do usuário em 2026-11-18): o título CONTRATEMPO branco de traço fino, parado, e
    // "PRESSIONE QUALQUER TECLA" pequeno e meio transparente embaixo, respirando devagar. As duas imagens são
    // desenhadas pelo TitleWordmarkArt na resolução da tela (1 pixel da imagem = 1 pixel da tela) e refeitas quando a
    // tela muda de tamanho. O último O casa com o eclipse do TitleSkyBackdrop. Leave apaga tudo em degraus e se destrói.
    public class TitleWordmark : MonoBehaviour
    {
        const float k_PromptDelay = 0.9f;
        const float k_PromptFadeIn = 0.8f;
        const float k_LeaveTime = 0.45f;

        RectTransform m_Root;
        RawImage m_Title, m_Prompt;
        Texture2D m_TitleTexture, m_PromptTexture;
        int m_Width, m_Height;
        float m_Scale;
        float m_Age;
        float m_Leave = -1f;

        public bool Leaving => m_Leave >= 0f;
        public bool Ready => m_Age >= k_PromptDelay;

        public static TitleWordmark Create(RectTransform parent)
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

        public void Leave()
        {
            if (m_Leave < 0f)
                m_Leave = 0f;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            m_Age += dt;
            if (Screen.width != m_Width || Screen.height != m_Height || !Mathf.Approximately(CanvasScale(), m_Scale))
                Rebuild();

            if (m_Leave >= 0f)
            {
                m_Leave += dt;
                float a = 1f - Mathf.Clamp01(m_Leave / k_LeaveTime);
                a = Mathf.Ceil(a * 5f) / 5f;
                m_Title.color = new Color(1f, 1f, 1f, a);
                m_Prompt.color = new Color(1f, 1f, 1f, Mathf.Min(m_Prompt.color.a, a));
                if (m_Leave >= k_LeaveTime)
                    Destroy(gameObject);
                return;
            }
            ApplyPrompt();
        }

        // Entra depois de um instante e respira entre 35% e 60%
        void ApplyPrompt()
        {
            float enter = Mathf.Clamp01((m_Age - k_PromptDelay) / k_PromptFadeIn);
            float breath = 0.475f + 0.125f * Mathf.Sin((m_Age - k_PromptDelay) * 1.6f);
            m_Prompt.color = new Color(1f, 1f, 1f, enter * breath);
        }

        void Rebuild()
        {
            m_Width = Mathf.Max(1, Screen.width);
            m_Height = Mathf.Max(1, Screen.height);
            m_Scale = CanvasScale();
            Place(m_Title, ref m_TitleTexture, TitleWordmarkArt.PaintTitle(m_Width, m_Height));
            Place(m_Prompt, ref m_PromptTexture, TitleWordmarkArt.PaintPrompt(m_Width, m_Height));
        }

        void Place(RawImage image, ref Texture2D texture, TitleWordmarkArt.Image art)
        {
            if (texture)
                Destroy(texture);
            texture = new Texture2D(art.Width, art.Height, TextureFormat.RGBA32, false)
            {
                name = image.name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp,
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
            image.texture = texture;

            // Em pixels da tela: divide pela escala do Canvas
            float scale = m_Scale;
            image.rectTransform.anchoredPosition = new Vector2(art.Left, -art.Top) / scale;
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
        }
    }
}
