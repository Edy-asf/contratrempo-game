using UnityEngine;
using UnityEngine.UI;

namespace Icaro
{
    // Fundo das telas do título (pedido do usuário em 2026-11-18, no lugar da cápsula em órbita): o céu em pixels do
    // shader Icaro/TitleSky numa RawImage em tela cheia, com o eclipse alinhado ao último O do título
    // (TitleWordmarkArt.Measure, subindo com o título quando o menu abre: TitleWordmark.Lift) e Kairós à esquerda. Enquanto aparece, a câmera principal não desenha e as luzes do
    // mapa ficam desligadas (SceneTakeover), porque a imagem cobre tudo. Relógio sem escala (o menu pausa o jogo).
    public class TitleSkyBackdrop : MonoBehaviour
    {
        static readonly int k_Screen = Shader.PropertyToID("_Screen");
        static readonly int k_Eclipse = Shader.PropertyToID("_Eclipse");
        static readonly int k_Time = Shader.PropertyToID("_T");

        RawImage m_Image;
        Material m_Material;
        readonly SceneTakeover m_Takeover = new SceneTakeover();
        bool m_Shown;

        public RawImage Image => m_Image;

        public static TitleSkyBackdrop Create(Transform owner, RectTransform layer)
        {
            var go = new GameObject("FundoCeu");
            go.transform.SetParent(owner, false);
            var backdrop = go.AddComponent<TitleSkyBackdrop>();

            var imageGo = new GameObject("FundoCeu", typeof(RectTransform));
            imageGo.transform.SetParent(layer, false);
            var rect = (RectTransform)imageGo.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
            backdrop.m_Image = imageGo.AddComponent<RawImage>();
            backdrop.m_Image.raycastTarget = false;

            Shader shader = Resources.Load<Shader>("Menus/TitleSky");
            if (shader && shader.isSupported)
            {
                backdrop.m_Material = new Material(shader) { name = "Menu_Ceu" };
                backdrop.m_Image.material = backdrop.m_Material;
            }
            else
                Debug.LogWarning("[Ícaro] Fundo do título: shader Icaro/TitleSky não encontrado.");
            imageGo.SetActive(false);
            return backdrop;
        }

        public void Show(bool on)
        {
            if (on)
            {
                m_Image.gameObject.SetActive(true);
                m_Image.transform.SetAsFirstSibling();
                m_Image.color = m_Material ? Color.white : MenuKit.Dark;
                if (!m_Shown)
                    m_Takeover.Take(null);
                m_Shown = true;
                Tick();
                return;
            }
            if (!m_Shown)
                return;
            m_Shown = false;
            m_Takeover.Restore();
            m_Image.gameObject.SetActive(false);
        }

        void Update()
        {
            if (m_Shown)
                Tick();
        }

        void Tick()
        {
            if (!m_Material)
                return;
            int w = Mathf.Max(1, TrailerRecorder.ScreenWidth), h = Mathf.Max(1, TrailerRecorder.ScreenHeight);
            TitleWordmarkArt.Layout layout = TitleWordmarkArt.Measure(w, h, TitleWordmark.Lift);
            m_Material.SetVector(k_Screen, new Vector4(w, h, 0f, 0f));
            m_Material.SetVector(k_Eclipse, new Vector4(layout.EclipseX, h - layout.EclipseY, layout.RingRadius, 0f));
            m_Material.SetFloat(k_Time, Time.unscaledTime);
        }

        void OnDestroy()
        {
            if (m_Shown)
                m_Takeover.Restore();
            if (m_Image)
                Destroy(m_Image.gameObject);
            if (m_Material)
                Destroy(m_Material);
        }
    }
}
