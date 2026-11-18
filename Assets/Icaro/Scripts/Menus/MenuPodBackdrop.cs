using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Icaro
{
    // Fundo vivo do menu principal: a janela da cápsula de evacuação EV-09 em órbita, o mesmo cenário da cutscene da
    // queda (PodSet), desenhado em tempo real numa imagem em baixa resolução sem filtro. Kairós embaixo com a
    // atmosfera, o gigante gasoso com anel e o sol logo acima da borda do planeta, tudo girando devagar; o olhar
    // acompanha um pouco o mouse (e, com ele parado, deriva sozinho). Zumbido baixo da cápsula e um bipe do painel de
    // vez em quando. Enquanto aparece, toma a cena do jogo (SceneTakeover: a câmera principal não desenha e as luzes do
    // mapa ficam desligadas); ao esconder, devolve tudo e desmonta o cenário. Tempo sem escala (o menu pausa o jogo).
    public class MenuPodBackdrop : MonoBehaviour
    {
        const float k_HumVolume = 0.32f;

        PodCutsceneSettings m_Settings;
        PodSet m_Set;
        RenderTexture m_Target;
        RawImage m_Image;
        AudioSource m_Hum, m_Beep;
        readonly SceneTakeover m_Takeover = new SceneTakeover();
        float m_Clock;
        float m_NextBeep;
        Vector2 m_Look;
        Vector2 m_LastMouse;
        float m_MouseIdle = 99f;

        public RawImage Image => m_Image;
        public bool Shown => m_Set != null;

        // A imagem fica em 'layer' (atrás de tudo, cobrindo a tela)
        public static MenuPodBackdrop Create(Transform owner, RectTransform layer)
        {
            var go = new GameObject("FundoCapsula");
            go.transform.SetParent(owner, false);
            var backdrop = go.AddComponent<MenuPodBackdrop>();

            var imageGo = new GameObject("FundoCapsula", typeof(RectTransform));
            imageGo.transform.SetParent(layer, false);
            var rect = (RectTransform)imageGo.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
            backdrop.m_Image = imageGo.AddComponent<RawImage>();
            backdrop.m_Image.raycastTarget = false;
            backdrop.m_Image.color = Color.black;
            imageGo.SetActive(false);

            backdrop.m_Hum = CutsceneSounds.CreateSource(go, true);
            backdrop.m_Beep = CutsceneSounds.CreateSource(go, false);
            return backdrop;
        }

        public void Show(bool on)
        {
            if (on == Shown)
            {
                if (on)
                {
                    m_Image.gameObject.SetActive(true);
                    m_Image.transform.SetAsFirstSibling();
                    m_Image.color = Color.white;
                }
                return;
            }

            if (on)
                Build();
            else
                TearDown();
        }

        void Build()
        {
            m_Settings = PodCutsceneSettings.Current;
            try
            {
                m_Set = PodSet.Build(m_Settings);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[Ícaro] Fundo do menu: não deu para montar a cápsula: " + e.Message);
                m_Set = null;
                m_Image.gameObject.SetActive(true);
                m_Image.texture = null;
                m_Image.color = MenuKit.Dark;
                return;
            }

            MakeTarget();
            m_Takeover.Take(m_Set.Interior.Root);
            m_Image.gameObject.SetActive(true);
            m_Image.transform.SetAsFirstSibling();
            m_Image.color = Color.white;
            m_NextBeep = 3f;
            m_Look = Vector2.zero;

            CutsceneSounds.Prepare(m_Settings);
            m_Hum.clip = CutsceneSounds.Clip(CutsceneSounds.Hum);
            m_Hum.volume = m_Settings.Hum * m_Settings.Master * k_HumVolume;
            m_Hum.pitch = 0.92f;
            m_Hum.Play();
            Tick(0f);
        }

        void MakeTarget()
        {
            int scale = Mathf.Max(1, m_Settings.PixelScale);
            int w = Mathf.Max(64, Screen.width / scale), h = Mathf.Max(36, Screen.height / scale);
            if (m_Target && m_Target.width == w && m_Target.height == h)
                return;
            ReleaseTarget();
            m_Target = new RenderTexture(w, h, 24, RenderTextureFormat.DefaultHDR)
            {
                name = "Menu_Capsula", filterMode = FilterMode.Point, antiAliasing = 1,
            };
            m_Target.Create();
            m_Image.texture = m_Target;
            m_Set?.SetCamera(true, m_Target);
        }

        void ReleaseTarget()
        {
            if (!m_Target)
                return;
            if (m_Set != null && m_Set.Camera)
                m_Set.Camera.targetTexture = null;
            m_Target.Release();
            Destroy(m_Target);
            m_Target = null;
        }

        void TearDown()
        {
            if (m_Hum)
                m_Hum.Stop();
            m_Takeover.Restore();
            m_Set?.Dispose();
            m_Set = null;
            ReleaseTarget();
            if (m_Image)
            {
                m_Image.texture = null;
                m_Image.gameObject.SetActive(false);
            }
        }

        void Update()
        {
            if (m_Set == null)
                return;
            Tick(Mathf.Min(Time.unscaledDeltaTime, 0.1f));
        }

        void Tick(float dt)
        {
            m_Clock += dt;
            if (m_Target && (m_Target.width != Mathf.Max(64, Screen.width / Mathf.Max(1, m_Settings.PixelScale)) ||
                             m_Target.height != Mathf.Max(36, Screen.height / Mathf.Max(1, m_Settings.PixelScale))))
                MakeTarget();
            SceneTakeover.ApplyEnvironment();

            // Olhar: segue o mouse com atraso; parado por 3 s, deriva sozinho num oito lento
            Vector2 target = Vector2.zero;
            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                Vector2 position = mouse.position.ReadValue();
                if ((position - m_LastMouse).sqrMagnitude > 1f)
                    m_MouseIdle = 0f;
                m_LastMouse = position;
                m_MouseIdle += dt;
                if (m_MouseIdle < 3f)
                    target = new Vector2(position.x / Mathf.Max(1, Screen.width) * 2f - 1f,
                        position.y / Mathf.Max(1, Screen.height) * 2f - 1f);
            }
            if (m_MouseIdle >= 3f)
                target = new Vector2(Mathf.Sin(m_Clock * 0.21f) * 0.45f, Mathf.Sin(m_Clock * 0.42f) * 0.25f);
            m_Look = Vector2.Lerp(m_Look, Vector2.ClampMagnitude(target, 1.2f), 1f - Mathf.Exp(-2.2f * dt));

            m_Set.SetCamera(true, m_Target);
            m_Set.ApplyMenu(m_Clock, m_Look);
            m_Set.Finish();

            // Bipe do painel de vez em quando
            m_NextBeep -= dt;
            if (m_NextBeep <= 0f)
            {
                m_NextBeep = Random.Range(6f, 12f);
                m_Beep.pitch = Random.value < 0.5f ? 1f : 1.2f;
                m_Beep.PlayOneShot(CutsceneSounds.Clip(CutsceneSounds.ConsoleBeep),
                    0.18f * m_Settings.Master);
            }
        }

        void LateUpdate()
        {
            if (m_Takeover.Active)
                SceneTakeover.ApplyEnvironment();
        }

        void OnDestroy()
        {
            TearDown();
            if (m_Image)
                Destroy(m_Image.gameObject);
        }
    }
}
