using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;

namespace Icaro
{
    // Música do caminho entre dois biomas, tocada uma vez só (sem laço) por cena, (The Passageway, do usuário, no desfiladeiro do Bosque ao Arquipélago, e
    // continuando na praça da chegada, onde fica a conversa com o Peregrino). Fora de combate, então não para com o
    // mundo congelado como a do bioma. Entra do silêncio "de longe": abafada (filtro passa-baixa fechado) e baixa, e o
    // filtro vai abrindo enquanto o volume sobe (MusicSettings.PassageFadeIn); ao sair, faz o contrário, como quem se
    // afasta. Toca enquanto o jogador está no trecho do AtmosphereCorridor ou a até PassageReach metros das pontas
    // dele (começa depois de PassageStartAfter metros dentro do trecho), e some quando uma luta começa. O TimeMusic adiciona este componente.
    public class PassageMusic : MonoBehaviour
    {
        public MusicSettings Settings;

        AtmosphereCorridor m_Corridor;
        PlayerCharacterController m_Player;
        AudioSource m_Source;
        AudioLowPassFilter m_Filter;
        float m_Fade;          // 0 = silêncio e abafada, 1 = cheia e aberta
        float m_Search;
        bool m_Played;         // já começou nesta cena: toca uma vez só

        public static float Duck { get; private set; }

        void OnDestroy() => Duck = 0f;

        void Update()
        {
            if (!Settings)
                return;
            if (!m_Corridor || !m_Player)
            {
                // A cena pode não ter desfiladeiro; procura de vez em quando, sem pesar
                m_Search -= Time.unscaledDeltaTime;
                if (m_Search > 0f)
                    return;
                m_Search = 2f;
                if (!m_Corridor) m_Corridor = FindAnyObjectByType<AtmosphereCorridor>();
                if (!m_Player) m_Player = FindAnyObjectByType<PlayerCharacterController>();
                if (!m_Corridor || !m_Player)
                    return;
            }

            bool want = Wanted();
            if (want && !m_Source && !m_Played && !Begin())
                return;
            if (!m_Source)
                return;
            // Terminou: acabou de vez (sem laço)
            if (!m_Source.isPlaying && !AudioListener.pause)
            {
                Destroy(m_Source.gameObject);
                m_Source = null;
                Duck = 0f;
                return;
            }

            float time = want ? Settings.PassageFadeIn : Settings.PassageFadeOut;
            m_Fade = Mathf.MoveTowards(m_Fade, want ? 1f : 0f, Time.unscaledDeltaTime / Mathf.Max(0.05f, time));
            Apply();

            if (!want && m_Fade <= 0f)
            {
                Destroy(m_Source.gameObject);
                m_Source = null;
                Duck = 0f;
            }
        }

        bool Wanted()
        {
            if (TimeManager.Instance && TimeManager.Instance.Running)
                return false;
            Vector3 p = m_Player.transform.position;
            Vector3 a = m_Corridor.From, b = m_Corridor.To;
            Vector3 ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1f, ab.sqrMagnitude));
            Vector3 q = a + ab * t;
            float side = Vector3.Distance(new Vector3(p.x, 0f, p.z), new Vector3(q.x, 0f, q.z));
            // Começa só depois de andar PassageStartAfter metros dentro do trecho (enquanto toca, vale o trecho todo);
            // na ponta do Arquipélago continua pela praça
            float reach = t >= 1f ? Settings.PassageReach : 40f;
            if (side > reach)
                return false;
            float walked = t * ab.magnitude;
            return m_Source ? t > 0f : walked >= Settings.PassageStartAfter;
        }

        bool Begin()
        {
            AudioClip clip = Settings.PassageClip ? Settings.PassageClip : Resources.Load<AudioClip>("Musica/ThePassageway");
            if (!clip)
                return false;
            var go = new GameObject("Musica_Caminho");
            go.transform.SetParent(transform, false);
            m_Source = go.AddComponent<AudioSource>();
            m_Source.clip = clip;
            m_Source.loop = false;
            m_Source.playOnAwake = false;
            m_Source.spatialBlend = 0f;
            m_Source.priority = 0;
            m_Source.volume = 0f;
            m_Source.outputAudioMixerGroup = AudioUtility.GetAudioGroup(AudioUtility.AudioGroups.HUDObjective);
            m_Filter = go.AddComponent<AudioLowPassFilter>();
            m_Fade = 0f;
            Apply();
            m_Source.Play();
            m_Played = true;
            return true;
        }

        void Apply()
        {
            // O volume sobe em curva suave; o filtro abre em escala de frequência (cada oitava no mesmo tempo),
            // um pouco à frente do volume, para a música "chegar" antes de ficar alta
            float vol = Mathf.SmoothStep(0f, 1f, m_Fade);
            float open = Mathf.Clamp01(m_Fade * 1.15f);
            open = 1f - (1f - open) * (1f - open);
            float lo = Mathf.Max(50f, Settings.PassageStartCutoff);
            m_Filter.cutoffFrequency = lo * Mathf.Pow(22000f / lo, open);
            m_Filter.lowpassResonanceQ = 1f;
            float target = Settings.PassageVolume * GameSettings.MusicVolume * vol;
            target *= (1f - MenuMusic.Duck) * (1f - BossMusic.Duck);
            m_Source.volume = target;
            Duck = vol;
        }
    }
}
