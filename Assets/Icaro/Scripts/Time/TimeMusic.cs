using Unity.FPS.Game;
using UnityEngine;

namespace Icaro
{
    // Música do jogo: a faixa do bioma (MusicSettings, arquivo de áudio em laço). O pitch sobe com o multiplicador de
    // tempo (a música acelera), desacelera como uma fita e some com o mundo congelado fora de combate, e acompanha a
    // câmera lenta das habilidades. Ao entrar num bioma com outra faixa, troca com uma transição. Sem faixa, silêncio.
    // Toca pelo mixer do Microgame (o volume do menu vale). O TimeManager adiciona este componente.
    // (A música composta em código, MusicComposer, com as camadas que entravam pelo multiplicador, saiu em 2026-11-15.)
    public class TimeMusic : MonoBehaviour
    {
        public MusicSettings Settings;

        // Uma faixa tocando
        class TrackSet
        {
            public MusicSettings.Track Track;
            public AudioSource Source;
            public float Fade;
        }

        TrackSet m_Current;
        TrackSet m_Next;
        string m_Biome;
        float m_Freeze = 1f;

        // Posição musical em batidas da faixa atual (para o pulso visual); falso sem música tocando. Na luta com um
        // chefe que tem música própria (BossMusic), a dela
        public bool HasBeat => (BossMusic.Current && BossMusic.Current.HasBeat) ||
                               (m_Current?.Source && m_Current.Source.isPlaying);

        public double BeatPosition
        {
            get
            {
                if (BossMusic.Current && BossMusic.Current.HasBeat)
                    return BossMusic.Current.BeatPosition;
                AudioSource source = m_Current.Source;
                return (double)source.timeSamples / source.clip.frequency * m_Current.Track.Bpm / 60.0;
            }
        }

        void Start()
        {
            if (!Settings)
            {
                var balance = FindAnyObjectByType<PlayerBalance>();
                Settings = balance && balance.Balance ? balance.Balance.Music : null;
            }
            if (!Settings)
                Settings = ScriptableObject.CreateInstance<MusicSettings>();

            m_Biome = CurrentBiome();
            m_Current = Begin(Settings.TrackFor(m_Biome), 1f);
        }

        void OnDestroy()
        {
            Dispose(m_Current);
            Dispose(m_Next);
        }

        static string CurrentBiome() => BiomeZone.Current ? BiomeZone.Current.BiomeName : null;

        TrackSet Begin(MusicSettings.Track track, float fade)
        {
            var set = new TrackSet { Track = track, Fade = fade };
            if (!track.Clip)
                return set;

            var source = new GameObject("Musica").AddComponent<AudioSource>();
            source.transform.SetParent(transform, false);
            source.clip = track.Clip;
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.priority = 0;
            source.volume = 0f;
            source.outputAudioMixerGroup = AudioUtility.GetAudioGroup(AudioUtility.AudioGroups.HUDObjective);
            source.Play();
            set.Source = source;
            return set;
        }

        void Update()
        {
            UpdateBiome();

            float k = KairosBeat.Intensity;
            // Mundo congelado (KairosClock): a fita desacelera e some; ao começar a luta, volta a rodar
            float freeze = KairosClock.Scale;
            float pitch = Mathf.Lerp(1f, Settings.PitchAtMax, k) * Mathf.Lerp(Settings.FrozenPitch, 1f, freeze);
            // Câmera lenta e tempo voltando (habilidades): a fita desacelera junto com o mundo
            pitch *= Mathf.Lerp(0.55f, 1f, CombatTiming.WorldSpeed);
            m_Freeze = Mathf.Lerp(Settings.FrozenVolume, 1f, freeze);

            Apply(m_Current, pitch);
            Apply(m_Next, pitch);
        }

        // Troca de bioma com outra faixa: começa a nova em silêncio e faz a transição
        void UpdateBiome()
        {
            string biome = CurrentBiome();
            if (biome != m_Biome)
            {
                m_Biome = biome;
                MusicSettings.Track wanted = Settings.TrackFor(biome);
                if (wanted != m_Current.Track && (m_Next == null || m_Next.Track != wanted))
                {
                    Dispose(m_Next);
                    m_Next = Begin(wanted, 0f);
                }
            }

            if (m_Next == null)
                return;

            float step = Time.unscaledDeltaTime / Mathf.Max(0.01f, Settings.CrossfadeTime);
            m_Next.Fade = Mathf.MoveTowards(m_Next.Fade, 1f, step);
            m_Current.Fade = Mathf.MoveTowards(m_Current.Fade, 0f, step);
            if (m_Next.Fade >= 1f && m_Current.Fade <= 0f)
            {
                Dispose(m_Current);
                m_Current = m_Next;
                m_Next = null;
            }
        }

        void Apply(TrackSet set, float pitch)
        {
            if (set?.Source == null)
                return;

            float target = Settings.Volume * GameSettings.MusicVolume * set.Fade * m_Freeze;
            // Telas do título com a música do menu (MenuMusic): a do bioma fica abaixada
            target *= 1f - MenuMusic.Duck;
            // Luta com um chefe que tem música própria (BossMusic): a do bioma some
            target *= 1f - BossMusic.Duck;
            // Parando, o volume acompanha a fita; no resto, muda devagar
            float rate = m_Freeze < 0.999f && target < set.Source.volume ? 3f : 0.6f;
            set.Source.volume = Mathf.MoveTowards(set.Source.volume, target, Time.unscaledDeltaTime * rate);
            set.Source.pitch = pitch;
        }

        static void Dispose(TrackSet set)
        {
            if (set?.Source == null)
                return;
            Destroy(set.Source.gameObject);
            set.Source = null;
        }
    }
}
