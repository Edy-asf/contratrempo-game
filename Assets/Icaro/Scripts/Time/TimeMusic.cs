using Unity.FPS.Game;
using UnityEngine;

namespace Icaro
{
    // Música do jogo: a faixa do bioma (MusicSettings, arquivo de áudio em laço, ou uma vez só com Loop desligado).
    // Fica em 1,0x com qualquer multiplicador (pedido do usuário em 2026-11-27; antes o pitch subia com ele),
    // desacelera como uma fita e some com o mundo congelado fora de combate, e acompanha a câmera lenta das habilidades. Ao entrar num bioma com outra faixa, troca com uma transição. Sem faixa, silêncio.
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
            public bool Paused;    // parada com o mundo congelado (continua de onde parou)
        }

        TrackSet m_Current;
        TrackSet m_Next;
        string m_Biome;
        int m_Room;            // última sala que começou (a faixa dela continua tocando entre as salas)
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

        public static TimeMusic Instance { get; private set; }

        void Awake() => Instance = this;

        // Posição da faixa de uma sala (segundos, duração do arquivo e velocidade da fita), se ela já é a que toca (ou a
        // que está entrando): a plataforma do elevador de carga do Bosque sobe junto com a música da sala 7
        public bool RoomTrack(int room, out float time, out float length, out float pitch)
        {
            time = length = 0f;
            pitch = 1f;
            TrackSet set = m_Next ?? m_Current;
            if (set?.Source == null || !set.Source.clip || m_Room != room || set.Track != Settings.TrackFor(m_Biome, room))
                return false;
            time = (float)set.Source.timeSamples / set.Source.clip.frequency;
            // O objetivo acaba no fim do ápice (EndAt), não no fim do arquivo
            length = set.Track.EndAt > 1f ? Mathf.Min(set.Track.EndAt, set.Source.clip.length) : set.Source.clip.length;
            pitch = set.Source.pitch;
            return true;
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

            // Música do caminho entre biomas (desfiladeiro da Via)
            gameObject.AddComponent<PassageMusic>().Settings = Settings;

            m_Biome = CurrentBiome();
            m_Room = CurrentRoom(0);
            m_Current = Begin(Settings.TrackFor(m_Biome, m_Room), 1f);
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            Dispose(m_Current);
            Dispose(m_Next);
        }

        static string CurrentBiome() => BiomeZone.Current ? BiomeZone.Current.BiomeName : null;

        static int CurrentRoom(int last) => RoomManager.Active ? RoomManager.Active.ArenaNumber : last;

        TrackSet Begin(MusicSettings.Track track, float fade)
        {
            var set = new TrackSet { Track = track, Fade = fade };
            AudioClip clip = track.Resolve();
            if (!clip)
                return set;

            var source = new GameObject("Musica").AddComponent<AudioSource>();
            source.transform.SetParent(transform, false);
            source.clip = clip;
            source.loop = track.Loop;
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

            // Mundo congelado (KairosClock): a fita desacelera e some; ao começar a luta, volta a rodar. O multiplicador
            // não mexe na música
            float freeze = KairosClock.Scale;
            float pitch = Mathf.Lerp(Settings.FrozenPitch, 1f, freeze);
            // Câmera lenta e tempo voltando (habilidades): a fita desacelera junto com o mundo
            pitch *= Mathf.Lerp(0.55f, 1f, CombatTiming.WorldSpeed);
            m_Freeze = Mathf.Lerp(Settings.FrozenVolume, 1f, freeze);
            // Morte do ÍCARO-9: a fita para de vez (DeathSequence)
            float stop = DeathSequence.TapeStop;
            if (stop > 0f)
            {
                pitch *= Mathf.Lerp(1f, 0.05f, stop);
                m_Freeze *= 1f - stop;
            }

            Apply(m_Current, pitch);
            Apply(m_Next, pitch);
        }

        // Troca de bioma ou de sala com outra faixa: começa a nova em silêncio e faz a transição. A faixa de uma sala
        // continua depois dela (o mundo congela e ela para), e a sala seguinte com a mesma faixa continua de onde ela
        // parou (MusicSettings.ResumeSameTrack; desligado, recomeça)
        void UpdateBiome()
        {
            string biome = CurrentBiome();
            int room = CurrentRoom(m_Room);
            if (biome != m_Biome || room != m_Room)
            {
                bool newRoom = room != m_Room;
                m_Biome = biome;
                m_Room = room;
                MusicSettings.Track wanted = Settings.TrackFor(biome, room);
                // Sala nova com outra faixa: corte seco (pedido do usuário em 2026-11-24). A faixa da sala anterior
                // estava pausada com o mundo congelado; com a transição, ela voltava a tocar ao acordar o mundo e
                // ouvia-se um pedaço dela antes da nova. A transição fica só para a troca de bioma andando.
                if (newRoom && wanted != m_Current.Track)
                {
                    Dispose(m_Next);
                    m_Next = null;
                    Dispose(m_Current);
                    m_Current = Begin(wanted, 1f);
                    return;
                }

                if (wanted != m_Current.Track && (m_Next == null || m_Next.Track != wanted))
                {
                    Dispose(m_Next);
                    m_Next = Begin(wanted, 0f);
                }
                else if (newRoom && !Settings.ResumeSameTrack && wanted == m_Current.Track && m_Current.Source)
                    m_Current.Source.time = 0f;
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
            // Música do caminho (PassageMusic) tocando: a do bioma dá lugar
            target *= 1f - PassageMusic.Duck;
            // Parando, o volume acompanha a fita; no resto, muda devagar
            float rate = m_Freeze < 0.999f && target < set.Source.volume ? 3f : 0.6f;
            set.Source.volume = Mathf.MoveTowards(set.Source.volume, target, Time.unscaledDeltaTime * rate);
            set.Source.pitch = pitch;

            // Mundo congelado e já em silêncio: para a fita (a próxima luta continua de onde ela parou)
            bool hold = m_Freeze <= 0.001f && set.Source.volume <= 0.001f;
            if (hold && !set.Paused)
            {
                set.Source.Pause();
                set.Paused = true;
            }
            else if (!hold && set.Paused)
            {
                set.Source.UnPause();
                set.Paused = false;
            }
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
