using Unity.FPS.Game;
using UnityEngine;

namespace Icaro
{
    // Música das telas do título (título, espaços de save, Bestiário, Arsenal e configurações e créditos abertos dele):
    // "Endpoint" (Resources/Musica/Endpoint, feita em 2026-11-20 no lugar da "The End of Time and Space"; fonte em
    // ArteFonte/Musica/Codigo/endpoint), em laço. Entra subindo devagar, some junto com o fundo ao clicar em Jogar e não recomeça
    // ao trocar entre as telas do título. Toca com o áudio do jogo pausado (as telas pausam o AudioListener), pelo grupo
    // HUDObjective do mixer, com o volume geral e o da música das configurações. Enquanto ela toca, a música do bioma
    // (TimeMusic) fica abaixada (Duck). O GameMenus cria e comanda este componente.
    public class MenuMusic : MonoBehaviour
    {
        public const string ClipPath = "Musica/Endpoint";

        [Range(0f, 1f)] public float Volume = 0.55f;
        [Min(0.01f)] public float FadeInTime = 2.5f;
        [Min(0.01f)] public float FadeOutTime = 0.6f;

        // 0 a 1: quanto a música do menu está tocando (a música do bioma abaixa por ela)
        public static float Duck { get; private set; }

        AudioSource m_Source;
        bool m_Wanted;
        float m_FadeOut;
        float m_Fade;

        public static MenuMusic Create(Transform owner)
        {
            var music = new GameObject("Musica_Menu").AddComponent<MenuMusic>();
            music.transform.SetParent(owner, false);
            return music;
        }

        // Liga (ao abrir uma tela do título) ou desliga com a saída normal
        public void Play(bool on)
        {
            m_Wanted = on;
            m_FadeOut = FadeOutTime;
        }

        // Desliga em 'seconds' (Jogar: junto com o fundo escurecendo)
        public void FadeOut(float seconds)
        {
            m_Wanted = false;
            m_FadeOut = Mathf.Max(0.01f, seconds);
        }

        void Update()
        {
            if (m_Wanted && !m_Source)
                Begin();
            if (!m_Source)
                return;

            float step = Time.unscaledDeltaTime / (m_Wanted ? FadeInTime : m_FadeOut);
            m_Fade = Mathf.MoveTowards(m_Fade, m_Wanted ? 1f : 0f, step);
            // Curva suave: o começo da subida e o fim da descida ficam bem baixos
            m_Source.volume = Volume * GameSettings.MusicVolume * m_Fade * m_Fade;
            Duck = m_Fade;

            if (!m_Wanted && m_Fade <= 0f)
            {
                Destroy(m_Source.gameObject);
                m_Source = null;
                Duck = 0f;
            }
        }

        void Begin()
        {
            var clip = Resources.Load<AudioClip>(ClipPath);
            if (!clip)
            {
                m_Wanted = false;
                return;
            }

            m_Source = new GameObject("Faixa").AddComponent<AudioSource>();
            m_Source.transform.SetParent(transform, false);
            m_Source.clip = clip;
            m_Source.loop = true;
            m_Source.playOnAwake = false;
            m_Source.spatialBlend = 0f;
            m_Source.priority = 0;
            m_Source.volume = 0f;
            m_Source.ignoreListenerPause = true;
            m_Source.outputAudioMixerGroup = AudioUtility.GetAudioGroup(AudioUtility.AudioGroups.HUDObjective);
            m_Source.Play();
            m_Fade = 0f;
        }

        void OnDestroy()
        {
            Duck = 0f;
        }
    }
}
