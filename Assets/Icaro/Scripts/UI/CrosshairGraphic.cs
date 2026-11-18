using UnityEngine;
using UnityEngine.UI;

namespace Icaro
{
    // Desenha a mira configurada (GameSettings, aba Mira) numa RawImage: refaz a imagem só quando um ajuste ou o raio
    // dos colchetes muda. Cada pixel da mira vale um número inteiro de pixels da tela (1 até 1080p, 2 até 2160p...)
    // vezes o Zoom, então o traço fica nítido em qualquer resolução. Usada pela mira do jogo (AimAssistHUD) e pela
    // prévia das configurações.
    [RequireComponent(typeof(RawImage))]
    public class CrosshairGraphic : MonoBehaviour
    {
        public static readonly Color TargetColor = new Color(1f, 0.72f, 0.2f, 1f);

        [Tooltip("Pixels da tela por pixel da mira, além da escala da resolução")]
        public float Zoom = 1f;

        [Tooltip("Meia altura dos colchetes em fração da altura da tela; negativo = a da mira assistida")]
        public float BracketZone = -1f;

        [Tooltip("0 a 1: puxa a cor para o âmbar de alvo na mira")]
        public float TargetBlend;

        [Tooltip("Alinha a imagem aos pixels da tela (só para a mira no centro da tela)")]
        public bool SnapToScreenCenter;

        // Chamado pelo dono; sem ele, a própria imagem se atualiza no LateUpdate
        public bool ManualTick;

        RawImage m_Image;
        Canvas m_Canvas;
        Texture2D m_Texture;
        CrosshairParams m_Params;
        int m_Radius = -1;
        int m_Size;
        AimAssistSettings m_Assist;
        bool m_AssistSearched;

        void Awake()
        {
            m_Image = GetComponent<RawImage>();
            m_Image.raycastTarget = false;
        }

        void OnDestroy()
        {
            if (m_Texture)
                Destroy(m_Texture);
        }

        void LateUpdate()
        {
            if (!ManualTick)
                Tick();
        }

        public void Tick()
        {
            if (!m_Canvas)
                m_Canvas = GetComponentInParent<Canvas>();
            if (!m_Canvas || !m_Image)
                return;

            float scale = Mathf.Max(0.01f, m_Canvas.rootCanvas.scaleFactor);
            int pixel = PixelScale;
            float zone = BracketZone >= 0f ? BracketZone : DefaultZone();
            int radius = Mathf.RoundToInt(zone * Screen.height / pixel);
            CrosshairParams settings = GameSettings.Crosshair;
            if (!m_Texture || radius != m_Radius || !settings.Same(m_Params))
                Redraw(settings, radius);

            float texel = Zoom * pixel / scale;
            var rect = (RectTransform)transform;
            rect.sizeDelta = Vector2.one * (m_Size * texel);
            if (SnapToScreenCenter)
            {
                // Tela de largura par com imagem de lado ímpar: meio pixel para a imagem cair na grade
                float covered = m_Size * pixel * Zoom;
                float x = Mathf.Repeat(Screen.width - covered, 2f) >= 1f ? 0.5f : 0f;
                float y = Mathf.Repeat(Screen.height - covered, 2f) >= 1f ? 0.5f : 0f;
                rect.anchoredPosition = new Vector2(x, y) / scale;
            }

            Color color = GameSettings.CrosshairTint;
            Color target = TargetColor;
            target.a = color.a;
            m_Image.color = Color.Lerp(color, target, TargetBlend);
            m_Image.enabled = GameSettings.CrosshairEnabled;
        }

        public static int PixelScale => Mathf.Max(1, Mathf.FloorToInt(Screen.height / 1080f + 0.25f));

        void Redraw(CrosshairParams settings, int radius)
        {
            m_Params = settings;
            m_Radius = radius;
            byte[] pixels = CrosshairPainter.Paint(settings, radius, out int size);
            if (!m_Texture || m_Size != size)
            {
                if (m_Texture)
                    Destroy(m_Texture);
                m_Texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    name = "Mira", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp,
                };
                m_Size = size;
            }

            m_Texture.LoadRawTextureData(pixels);
            m_Texture.Apply(false);
            m_Image.texture = m_Texture;
        }

        // Zona da mira assistida da cena (ou a de fábrica, no menu do título)
        float DefaultZone()
        {
            if (!m_AssistSearched)
            {
                m_AssistSearched = true;
                AimAssist assist = FindAnyObjectByType<AimAssist>();
                m_Assist = assist ? assist.Settings : null;
            }

            float radius = m_Assist ? m_Assist.ZoneRadius : 0.08f;
            bool active = GameSettings.AimAssist && GameSettings.AimAssistIntensity > 0f;
            return active ? radius * GameSettings.AimAssistIntensity : radius;
        }
    }
}
