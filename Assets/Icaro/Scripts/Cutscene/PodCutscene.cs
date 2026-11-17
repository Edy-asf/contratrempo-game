using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Icaro
{
    // A cutscene da queda da cápsula, antes do terminal da abertura (IntroSequence, versão completa). Pula segurando Espaço, Enter ou o clique (Skip,
    // chamado pela IntroSequence; pedido do usuário em 2026-11-14).
    // Linha do tempo (PodCutsceneSettings): preto, cena 1 (órbita), preto, cena 2 (reentrada), preto, cena 3 (queda,
    // cortada um instante antes da batida) e preto em silêncio. Os cortes são secos: imagem e som somem no mesmo
    // quadro. A cena é desenhada pela câmera do PodSet numa imagem em baixa resolução (pixels grandes, sem filtro),
    // mostrada num RawImage dentro da tela da abertura; nos trechos pretos o RawImage some e fica o preto da abertura.
    // Enquanto toca, a câmera principal não desenha nada, as luzes da cena ficam desligadas, a névoa e o ambiente são
    // trocados, e o áudio do jogo fica pausado (os sons daqui ignoram a pausa). Tudo volta ao fim. Tempo sem escala.
    public class PodCutscene : MonoBehaviour
    {
        public static bool Running => s_Instance;

        static PodCutscene s_Instance;

        public bool Done { get; private set; }

        PodCutsceneSettings m_Settings;
        PodSet m_Set;
        RenderTexture m_Target;
        RawImage m_Image;
        float m_Time;
        float m_Clock;
        int m_Scene = -1;

        AudioSource m_Hum, m_Siren, m_Roar, m_Shots;
        readonly HashSet<int> m_Fired = new HashSet<int>();

        // O que é trocado na cena do jogo e devolvido no fim
        Camera m_MainCamera;
        int m_MainMask;
        CameraClearFlags m_MainClear;
        Color m_MainBackground;
        readonly List<Light> m_Lights = new List<Light>();
        bool m_Fog;
        UnityEngine.Rendering.AmbientMode m_AmbientMode;
        Color m_AmbientSky, m_AmbientEquator, m_AmbientGround;
        float m_AmbientIntensity;
        bool m_Restored;

        // Começa a cutscene com a imagem dentro de 'parent' (a tela da abertura, que cobre tudo)
        public static PodCutscene Play(Transform parent)
        {
            if (s_Instance)
                Destroy(s_Instance.gameObject);
            var go = new GameObject("Cutscene_Queda");
            s_Instance = go.AddComponent<PodCutscene>();
            s_Instance.Setup(parent);
            return s_Instance;
        }

        void Setup(Transform parent)
        {
            m_Settings = PodCutsceneSettings.Current;
            CutsceneSounds.Prepare(m_Settings);
            m_Set = PodSet.Build(m_Settings);

            int scale = Mathf.Max(1, m_Settings.PixelScale);
            m_Target = new RenderTexture(Mathf.Max(64, Screen.width / scale), Mathf.Max(36, Screen.height / scale), 24,
                RenderTextureFormat.DefaultHDR)
            {
                name = "Cutscene_Imagem", filterMode = FilterMode.Point, antiAliasing = 1,
            };
            m_Target.Create();
            m_Set.SetCamera(false, m_Target);

            var imageGo = new GameObject("Cutscene", typeof(RectTransform));
            imageGo.transform.SetParent(parent, false);
            imageGo.transform.SetAsLastSibling();
            var rect = (RectTransform)imageGo.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
            m_Image = imageGo.AddComponent<RawImage>();
            m_Image.texture = m_Target;
            m_Image.raycastTarget = false;
            m_Image.enabled = false;

            m_Hum = CutsceneSounds.CreateSource(gameObject, true);
            m_Siren = CutsceneSounds.CreateSource(gameObject, true);
            m_Roar = CutsceneSounds.CreateSource(gameObject, true);
            m_Shots = CutsceneSounds.CreateSource(gameObject, false);

            TakeOverScene();
        }

        void TakeOverScene()
        {
            AudioListener.pause = true;
            m_MainCamera = Camera.main;
            if (m_MainCamera)
            {
                m_MainMask = m_MainCamera.cullingMask;
                m_MainClear = m_MainCamera.clearFlags;
                m_MainBackground = m_MainCamera.backgroundColor;
                m_MainCamera.cullingMask = 0;
                m_MainCamera.clearFlags = CameraClearFlags.SolidColor;
                m_MainCamera.backgroundColor = Color.black;
            }

            foreach (Light light in FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (!light.enabled || light.transform.IsChildOf(m_Set.Interior.Root))
                    continue;
                light.enabled = false;
                m_Lights.Add(light);
            }

            m_Fog = RenderSettings.fog;
            m_AmbientMode = RenderSettings.ambientMode;
            m_AmbientSky = RenderSettings.ambientSkyColor;
            m_AmbientEquator = RenderSettings.ambientEquatorColor;
            m_AmbientGround = RenderSettings.ambientGroundColor;
            m_AmbientIntensity = RenderSettings.ambientIntensity;
            ApplyEnvironment();
        }

        // A névoa e o ambiente de dentro da cápsula (repostos todo quadro: os sistemas do bioma mexem neles)
        static void ApplyEnvironment()
        {
            RenderSettings.fog = false;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.05f, 0.055f, 0.08f);
            RenderSettings.ambientEquatorColor = new Color(0.035f, 0.035f, 0.05f);
            RenderSettings.ambientGroundColor = new Color(0.02f, 0.02f, 0.025f);
            RenderSettings.ambientIntensity = 1f;
        }

        void RestoreScene()
        {
            if (m_Restored)
                return;
            m_Restored = true;
            if (m_MainCamera)
            {
                m_MainCamera.cullingMask = m_MainMask;
                m_MainCamera.clearFlags = m_MainClear;
                m_MainCamera.backgroundColor = m_MainBackground;
            }

            foreach (Light light in m_Lights)
            {
                if (light)
                    light.enabled = true;
            }

            m_Lights.Clear();
            RenderSettings.fog = m_Fog;
            RenderSettings.ambientMode = m_AmbientMode;
            RenderSettings.ambientSkyColor = m_AmbientSky;
            RenderSettings.ambientEquatorColor = m_AmbientEquator;
            RenderSettings.ambientGroundColor = m_AmbientGround;
            RenderSettings.ambientIntensity = m_AmbientIntensity;
        }

        void OnDestroy()
        {
            if (s_Instance == this)
                s_Instance = null;
            StopAll();
            RestoreScene();
            m_Set?.Dispose();
            m_Set = null;
            if (m_Image)
                Destroy(m_Image.gameObject);
            if (m_Target)
            {
                m_Target.Release();
                Destroy(m_Target);
            }
        }

        // Cena e tempo dentro dela no instante t (0 = preto)
        int SceneAt(float t, out float local, out float duration)
        {
            PodCutsceneSettings s = m_Settings;
            float[] parts = { s.BlackStart, s.OrbitTotal, s.BlackBetween, s.Reentry, s.BlackBetween, s.Fall, s.BlackEnd };
            int[] scenes = { 0, PodSet.Orbit, 0, PodSet.Reentry, 0, PodSet.Fall, 0 };
            for (int i = 0; i < parts.Length; i++)
            {
                if (t < parts[i])
                {
                    local = t;
                    duration = parts[i];
                    return i == parts.Length - 1 ? -2 : scenes[i];
                }

                t -= parts[i];
            }

            local = 0f;
            duration = 0f;
            return -1;
        }

        void Update()
        {
            if (Done)
                return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            m_Time += dt;
            m_Clock += dt;
            ApplyEnvironment();
            // a pausa não deve abrir no meio (o GameMenus não abre com a abertura tocando), mas o áudio do jogo pode
            // ser despausado por outro sistema: mantém pausado
            AudioListener.pause = true;

            int scene = SceneAt(m_Time, out float local, out float duration);
            if (scene == -1)
            {
                End();
                return;
            }

            int shown = scene > 0 ? scene : 0;
            if (shown != m_Scene)
            {
                m_Scene = shown;
                EnterScene(shown);
            }

            if (shown == 0)
                return;

            float siren = m_Siren.isPlaying && m_Siren.clip ? m_Siren.timeSamples / (float)m_Siren.clip.samples : 0f;
            m_Set.Apply(shown, local, duration, siren, m_Clock);
            m_Set.Finish();
            UpdateSounds(shown, local, duration);
        }

        // Acaba agora (pular) ou no fim da última cena: para os sons, apaga a imagem e devolve a cena
        public void Skip()
        {
            if (!Done)
                End();
        }

        void End()
        {
            Done = true;
            StopAll();
            m_Image.enabled = false;
            m_Set.SetCamera(false, m_Target);
            RestoreScene();
        }

        // Os sistemas do bioma mexem na névoa e no ambiente no Update deles; a câmera desenha depois do LateUpdate
        void LateUpdate()
        {
            if (!Done && !m_Restored)
                ApplyEnvironment();
        }

        // Corte seco: para tudo e começa os sons da cena nova no mesmo quadro
        void EnterScene(int scene)
        {
            StopAll();
            m_Fired.Clear();
            bool on = scene > 0;
            m_Image.enabled = on;
            m_Set.SetCamera(on, m_Target);
            if (!on)
                return;

            float master = m_Settings.Master;
            if (scene == PodSet.Orbit)
            {
                Loop(m_Hum, CutsceneSounds.Hum, m_Settings.Hum * 0.6f * master);
            }
            else
            {
                Loop(m_Hum, CutsceneSounds.Hum, m_Settings.Hum * master);
                Loop(m_Siren, CutsceneSounds.Siren, m_Settings.Siren * master);
                Loop(m_Roar, CutsceneSounds.Roar, m_Settings.Roar * (scene == PodSet.Fall ? 1f : 0.75f) * master);
                Shot(CutsceneSounds.Jolt, 0.8f * master);
                if (scene == PodSet.Fall)
                    Shot(CutsceneSounds.Riser, m_Settings.Riser * master);
            }
        }

        void UpdateSounds(int scene, float t, float duration)
        {
            float master = m_Settings.Master;
            if (scene == PodSet.Orbit)
            {
                At(0, t, 1.1f, CutsceneSounds.ConsoleBeep, 0.5f * master);
                At(1, t, 2.6f, CutsceneSounds.Creak(0), 0.18f * master);
                At(2, t, 3.4f, CutsceneSounds.ConsoleBeep, 0.4f * master, 1.2f);

                // fim da cena: a cápsula ganha velocidade, o ruído do atrito entra baixo e cresce, o zumbido sobe e a
                // estrutura range; o corte seco para tudo
                float calm = m_Settings.Orbit, buildUp = m_Settings.OrbitBuildUp;
                if (buildUp <= 0.01f || t < calm)
                    return;
                float b = Mathf.Clamp01((t - calm) / buildUp);
                if (!m_Roar.isPlaying)
                    Loop(m_Roar, CutsceneSounds.Roar, 0f);
                m_Roar.volume = m_Settings.Roar * master * 0.5f * b * b;
                m_Roar.pitch = Mathf.Lerp(0.8f, 1f, b);
                m_Hum.volume = m_Settings.Hum * master * Mathf.Lerp(0.6f, 0.9f, b);
                m_Hum.pitch = 1f + 0.15f * b * b;
                At(3, t, calm + buildUp * 0.25f, CutsceneSounds.Creak(1), 0.25f * master, 0.9f);
                At(4, t, calm + buildUp * 0.55f, CutsceneSounds.Creak(2), 0.35f * master);
                At(5, t, calm + buildUp * 0.8f, CutsceneSounds.Jolt, 0.4f * master);
                return;
            }

            if (scene == PodSet.Reentry)
            {
                At(0, t, 1.3f, CutsceneSounds.Creak(1), 0.45f * master);
                At(1, t, 2.4f, CutsceneSounds.Jolt, 0.6f * master);
                At(2, t, 3.3f, CutsceneSounds.Creak(2), 0.5f * master, 0.9f);
                // o rugido cresce com a cena
                m_Roar.volume = m_Settings.Roar * master * Mathf.Lerp(0.75f, 1f, t / duration);
                return;
            }

            // queda: os trancos e o vidro trincando junto com o PodSet (56% e 82% da cena), o resto crescendo
            At(0, t, duration * 0.18f, CutsceneSounds.Creak(0), 0.55f * master, 0.85f);
            At(1, t, duration * 0.38f, CutsceneSounds.Creak(2), 0.6f * master);
            At(2, t, duration * 0.56f, CutsceneSounds.GlassCrack, 0.75f * master);
            At(3, t, duration * 0.56f, CutsceneSounds.Jolt, 0.7f * master);
            At(4, t, duration * 0.82f, CutsceneSounds.GlassCrack, 0.9f * master, 0.85f);
            At(5, t, duration * 0.82f, CutsceneSounds.Jolt, 0.9f * master, 0.9f);
            float u = t / duration;
            m_Hum.volume = m_Settings.Hum * master * (1f + 0.6f * u);
            m_Hum.pitch = 1f + 0.35f * u * u;
            m_Siren.volume = m_Settings.Siren * master * (1f + 0.3f * u);
            m_Roar.volume = m_Settings.Roar * master * (1f + 0.4f * u);
        }

        // Um som de uma vez no instante 'at' da cena
        void At(int id, float t, float at, string clip, float volume, float pitch = 1f)
        {
            if (t < at || !m_Fired.Add(id))
                return;
            Shot(clip, volume, pitch);
        }

        void Shot(string clip, float volume, float pitch = 1f)
        {
            // cada som de uma vez numa fonte própria, para o tom não afetar os outros
            AudioSource source = pitch == 1f ? m_Shots : CutsceneSounds.CreateSource(gameObject, false);
            source.pitch = pitch;
            source.PlayOneShot(CutsceneSounds.Clip(clip), volume);
            if (source != m_Shots)
                m_Extra.Add(source);
        }

        readonly List<AudioSource> m_Extra = new List<AudioSource>();

        static void Loop(AudioSource source, string clip, float volume)
        {
            source.clip = CutsceneSounds.Clip(clip);
            source.volume = volume;
            source.pitch = 1f;
            source.timeSamples = 0;
            source.Play();
        }

        void StopAll()
        {
            if (m_Hum)
                m_Hum.Stop();
            if (m_Siren)
                m_Siren.Stop();
            if (m_Roar)
                m_Roar.Stop();
            if (m_Shots)
                m_Shots.Stop();
            foreach (AudioSource source in m_Extra)
            {
                if (source)
                    Destroy(source);
            }

            m_Extra.Clear();
        }
    }
}
