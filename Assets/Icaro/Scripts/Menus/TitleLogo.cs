using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Icaro
{
    // O logotipo CONTRATEMPO no título (arte do TitleLogoArt, sem fonte), a 2 px de tela por pixel. Cada letra é
    // cortada em quatro faixas (pedaços da mesma imagem), o que deixa animar:
    // - Entrada (primeira vez de cada Play): os pedaços começam espalhados e girados e voltam ao lugar como uma fita
    //   rebobinando (em quadros de 1/15 s, com tremida de fita), letra por letra; ao travar a última, o brilho lilás
    //   acende num clarão e a linha do compasso aparece.
    // - Depois, no contratempo da música (o pulso de Kairós; sem música, 128 BPM próprios): as letras sobem um pouco
    //   numa onda da esquerda para a direita, o brilho lilás pulsa e o marcador da linha do compasso anda uma marca.
    // - Falhas de vez em quando: uma letra salta para o lado por um instante com um eco lilás.
    // Tempo sem escala (os menus pausam o jogo).
    public class TitleLogo : MonoBehaviour
    {
        public const string Word = "CONTRATEMPO";
        const int k_Pixel = 2;              // pixels de tela por pixel do logotipo (a 1080p)
        const int k_Bands = 4;
        const float k_Step = 1f / 15f;      // quadros da fita
        const float k_LetterDelay = 0.07f;
        const float k_Assemble = 0.95f;
        const float k_PulseLift = 4f;
        const int k_Ticks = 16;

        static TitleLogoArt.Result s_Art;
        static Texture2D s_Logo, s_Glow;

        class Piece
        {
            public RectTransform Rect;
            public RawImage Image;
            public int Letter, Band;
            public Vector2 Home;
            public Vector2 From;
            public float Spin;
        }

        readonly List<Piece> m_Pieces = new List<Piece>();
        RawImage m_GlowImage;
        RawImage[] m_Ghosts;
        RectTransform m_Timeline;
        CanvasGroup m_TimelineGroup;
        Image m_Playhead;
        readonly List<Image> m_TickImages = new List<Image>();
        int m_Letters;
        bool m_Intro;
        float m_Age;
        bool m_Locked;
        float m_Flash;
        float m_Pulse;
        double m_LastPhase = -1;
        float m_OwnPhase;
        float m_LastOffBeat = 1f;
        int m_TickIndex;
        float m_PlayheadX;
        float m_NextGlitch;
        int m_GlitchLetter = -1;
        float m_GlitchEnd;
        Vector2 m_GlitchShift;

        public float Height => s_Art != null ? s_Art.Height * k_Pixel + 30f : 150f;

        // Cria o logotipo com o canto de cima à esquerda em 'position' (âncora no alto à esquerda de 'parent')
        public static TitleLogo Create(Transform parent, Vector2 position, bool intro)
        {
            EnsureArt();
            var go = new GameObject("Logotipo", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(s_Art.Width * k_Pixel, s_Art.Height * k_Pixel);
            var logo = go.AddComponent<TitleLogo>();
            logo.Build(intro);
            return logo;
        }

        static void EnsureArt()
        {
            if (s_Art != null && s_Logo && s_Glow)
                return;
            s_Art = TitleLogoArt.Paint(Word);
            s_Logo = MakeTexture("Titulo_Logotipo", s_Art.Pixels);
            s_Glow = MakeTexture("Titulo_Brilho", s_Art.Glow);
        }

        static Texture2D MakeTexture(string name, byte[] pixels)
        {
            var texture = new Texture2D(s_Art.Width, s_Art.Height, TextureFormat.RGBA32, false)
            {
                name = name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };
            texture.LoadRawTextureData(pixels);
            texture.Apply(false, true);
            return texture;
        }

        RawImage Layer(string name, Texture texture, Rect uv, Vector2 center, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = center;
            rect.sizeDelta = size;
            var image = go.AddComponent<RawImage>();
            image.texture = texture;
            image.uvRect = uv;
            image.raycastTarget = false;
            return image;
        }

        void Build(bool intro)
        {
            int w = s_Art.Width, h = s_Art.Height;
            var full = new Rect(0f, 0f, 1f, 1f);
            var size = new Vector2(w * k_Pixel, h * k_Pixel);
            Vector2 middle = new Vector2(size.x * 0.5f, -size.y * 0.5f);
            m_GlowImage = Layer("Brilho", s_Glow, full, middle, size);

            // Ecos das falhas (atrás das letras)
            m_Ghosts = new RawImage[2];
            for (int i = 0; i < m_Ghosts.Length; i++)
            {
                m_Ghosts[i] = Layer("Eco", s_Logo, full, middle, size);
                m_Ghosts[i].color = i == 0 ? new Color(0.8f, 0.55f, 1f, 0.55f) : new Color(0.45f, 0.9f, 1f, 0.4f);
                m_Ghosts[i].enabled = false;
            }

            // Pedaços: cada letra de meio a meio do vão até a vizinha, em faixas de altura
            m_Letters = s_Art.LetterStart.Length;
            int[] bandEdges = new int[k_Bands + 1];
            bandEdges[0] = 0;
            bandEdges[k_Bands] = h;
            for (int b = 1; b < k_Bands; b++)
                bandEdges[b] = s_Art.Top + (s_Art.Bottom - s_Art.Top) * b / k_Bands;
            var random = new System.Random(4021);
            for (int i = 0; i < m_Letters; i++)
            {
                int x0 = i == 0 ? 0 : (s_Art.LetterStart[i] + s_Art.LetterEnd[i - 1]) / 2;
                int x1 = i == m_Letters - 1 ? w : (s_Art.LetterEnd[i] + s_Art.LetterStart[i + 1]) / 2;
                for (int b = 0; b < k_Bands; b++)
                {
                    int y0 = bandEdges[b], y1 = bandEdges[b + 1];
                    var uv = new Rect(x0 / (float)w, 1f - y1 / (float)h, (x1 - x0) / (float)w, (y1 - y0) / (float)h);
                    var home = new Vector2((x0 + x1) * 0.5f * k_Pixel, -(y0 + y1) * 0.5f * k_Pixel);
                    RawImage image = Layer("Pedaco", s_Logo, uv, home, new Vector2((x1 - x0) * k_Pixel, (y1 - y0) * k_Pixel));
                    float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                    float distance = 160f + (float)random.NextDouble() * 420f;
                    m_Pieces.Add(new Piece
                    {
                        Rect = image.rectTransform, Image = image, Letter = i, Band = b, Home = home,
                        From = new Vector2(Mathf.Cos(angle) * distance * 1.4f, Mathf.Sin(angle) * distance * 0.6f),
                        Spin = ((float)random.NextDouble() * 2f - 1f) * 70f,
                    });
                }
            }

            BuildTimeline(size);

            m_Intro = intro;
            m_Locked = !intro;
            m_NextGlitch = Random.Range(2.5f, 5f);
            if (intro)
                UiSounds.Play(TimeSounds.Tape, 0.45f, 1.1f);
            Apply(0f);
        }

        // Linha do compasso embaixo do logotipo: marcas a cada tempo, maiores a cada quatro, e o marcador que anda uma
        // marca a cada contratempo
        void BuildTimeline(Vector2 size)
        {
            var go = new GameObject("Compasso", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            m_Timeline = (RectTransform)go.transform;
            m_Timeline.anchorMin = m_Timeline.anchorMax = m_Timeline.pivot = new Vector2(0f, 1f);
            float left = TitleLogoArt.Scale * 4f * k_Pixel, width = size.x - left * 2f;
            m_Timeline.anchoredPosition = new Vector2(left, -size.y + 2f);
            m_Timeline.sizeDelta = new Vector2(width, 20f);
            m_TimelineGroup = go.AddComponent<CanvasGroup>();

            var lilac = new Color(0.8f, 0.6f, 1f, 0.45f);
            Bar(m_Timeline, new Vector2(0f, -9f), new Vector2(width, 2f), lilac);
            for (int i = 0; i <= k_Ticks; i++)
            {
                bool major = i % 4 == 0;
                Image tick = Bar(m_Timeline, new Vector2(Mathf.Round(width * i / k_Ticks) - 1f, major ? -3f : -6f),
                    new Vector2(2f, major ? 14f : 6f), new Color(lilac.r, lilac.g, lilac.b, major ? 0.7f : 0.45f));
                m_TickImages.Add(tick);
            }
            m_Playhead = Bar(m_Timeline, new Vector2(0f, -1f), new Vector2(6f, 18f), new Color(0.97f, 0.9f, 1f, 1f));
        }

        static Image Bar(Transform parent, Vector2 topLeft, Vector2 size, Color color)
        {
            var go = new GameObject("Traco", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = topLeft;
            rect.sizeDelta = size;
            var image = go.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            m_Age += dt;
            Apply(dt);
        }

        float IntroEnd => (m_Letters - 1) * k_LetterDelay + (k_Bands - 1) * 0.03f + k_Assemble;

        void Apply(float dt)
        {
            // Contratempo: fase da música (pulso de Kairós) se ela anda; senão, 128 BPM próprios
            double phase = KairosBeat.Phase;
            float beat;
            if (m_LastPhase >= 0 && phase != m_LastPhase)
                beat = (float)(phase - System.Math.Floor(phase));
            else
            {
                m_OwnPhase = Mathf.Repeat(m_OwnPhase + dt * KairosBeat.BaseBpm / 60f, 1f);
                beat = m_OwnPhase;
            }
            m_LastPhase = phase;
            float offBeat = Mathf.Repeat(beat - 0.5f, 1f);
            if (m_Locked && offBeat < m_LastOffBeat)
            {
                m_Pulse = 1f;
                m_TickIndex = (m_TickIndex + 1) % k_Ticks;
            }
            m_LastOffBeat = offBeat;
            m_Pulse = Mathf.Max(0f, m_Pulse - dt * 4.5f);

            // Entrada: tempo em quadros de fita
            float stepped = Mathf.Floor(m_Age / k_Step) * k_Step;
            if (m_Intro && !m_Locked && m_Age >= IntroEnd)
            {
                m_Locked = true;
                m_Flash = 1f;
                UiSounds.Play(TimeSounds.Unfreeze, 0.5f);
            }
            m_Flash = Mathf.Max(0f, m_Flash - dt * 2.2f);

            // Falhas: uma letra salta para o lado por um instante, com dois ecos coloridos
            if (m_Locked)
            {
                m_NextGlitch -= dt;
                if (m_NextGlitch <= 0f)
                {
                    m_NextGlitch = Random.Range(2.5f, 5.5f);
                    m_GlitchLetter = Random.Range(0, m_Letters);
                    m_GlitchEnd = m_Age + Random.Range(0.08f, 0.16f);
                    m_GlitchShift = new Vector2(Random.Range(3, 7) * k_Pixel * (Random.value < 0.5f ? -1f : 1f), 0f);
                }
                if (m_GlitchLetter >= 0 && m_Age >= m_GlitchEnd)
                    m_GlitchLetter = -1;
            }

            foreach (Piece piece in m_Pieces)
            {
                Vector2 position = piece.Home;
                float angle = 0f;
                float alpha = 1f;
                if (!m_Locked)
                {
                    float start = piece.Letter * k_LetterDelay + piece.Band * 0.03f;
                    float u = Mathf.Clamp01((stepped - start) / k_Assemble);
                    float back = 1f - u;
                    float ease = back * back * back;
                    // fita: tremida de lado que some ao chegar
                    float wobble = Mathf.Sin(stepped * 37f + piece.Letter * 1.7f + piece.Band) * 10f * back;
                    position += piece.From * ease + new Vector2(wobble, 0f);
                    angle = piece.Spin * ease;
                    alpha = Mathf.Ceil(Mathf.Clamp01(0.25f + u * 3f) * 4f) / 4f;
                }
                else
                {
                    // onda curta da esquerda para a direita a cada contratempo, em degraus de 2 px
                    float t = offBeat - piece.Letter * 0.014f;
                    float lift = t >= 0f ? Mathf.Exp(-t * 14f) : 0f;
                    position.y += Mathf.Round(lift * k_PulseLift / k_Pixel) * k_Pixel;
                    if (piece.Letter == m_GlitchLetter)
                        position += piece.Band % 2 == 0 ? m_GlitchShift : -m_GlitchShift * 0.5f;
                }

                piece.Rect.anchoredPosition = new Vector2(Mathf.Round(position.x), Mathf.Round(position.y));
                piece.Rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Round(angle / 3f) * 3f);
                piece.Image.color = new Color(1f, 1f, 1f, alpha);
            }

            // Brilho lilás: aparece ao travar, com clarão, e pulsa no contratempo
            float glow = m_Locked ? 0.55f + 0.35f * m_Pulse + 0.45f * m_Flash : 0f;
            m_GlowImage.color = new Color(1f, 1f, 1f, Mathf.Clamp01(Mathf.Ceil(glow * 8f) / 8f));

            for (int i = 0; i < m_Ghosts.Length; i++)
            {
                bool on = m_GlitchLetter >= 0;
                m_Ghosts[i].enabled = on;
                if (on)
                {
                    RectTransform rect = m_Ghosts[i].rectTransform;
                    Vector2 middle = new Vector2(rect.sizeDelta.x * 0.5f, -rect.sizeDelta.y * 0.5f);
                    rect.anchoredPosition = middle + (i == 0 ? m_GlitchShift * 1.5f : -m_GlitchShift);
                }
            }

            // Linha do compasso: entra depois da montagem; o marcador corre até a marca nova
            float timelineAlpha = m_Locked ? Mathf.Clamp01(m_Intro ? (m_Age - IntroEnd) * 3f : 1f) : 0f;
            float width = m_Timeline.sizeDelta.x;
            float target = width * m_TickIndex / k_Ticks - 2f;
            m_PlayheadX = m_TickIndex == 0 ? target : Mathf.Lerp(m_PlayheadX, target, 1f - Mathf.Exp(-dt * 30f));
            if (Mathf.Abs(m_PlayheadX - target) < 0.5f)
                m_PlayheadX = target;
            m_Playhead.rectTransform.anchoredPosition = new Vector2(Mathf.Round(m_PlayheadX), -1f);
            m_Playhead.color = new Color(0.97f, 0.9f, 1f, timelineAlpha * (0.7f + 0.3f * m_Pulse));
            m_TimelineGroup.alpha = Mathf.Ceil(timelineAlpha * 4f) / 4f;
        }
    }
}
