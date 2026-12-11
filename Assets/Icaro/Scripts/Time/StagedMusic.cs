using System.Collections.Generic;
using Unity.FPS.Game;
using UnityEngine;

namespace Icaro
{
    // Música do bioma em etapas (pedido do usuário em 2026-12-10; StagedMusicTrack): fora da luta toca a versão calma
    // do capítulo da próxima sala, abafada (filtro passa-baixa) e mais baixa; quando a sala acorda, o filtro abre e a
    // primeira etapa entra na virada do compasso; cada etapa nova (pelo progresso da sala) entra na virada de
    // 'StageCutBars' compassos, pelo trecho de entrada e depois o laço; no último abate, o fim da sala entra na virada
    // do compasso seguinte e, depois dele, volta a calma. Os trechos são agendados com AudioSource.PlayScheduled por cima
    // da cauda do anterior, como na música do chefe (BossMusic). O mundo congelado não para esta música (a calma é a
    // música da exploração); câmera lenta e morte mexem na fita como no TimeMusic, que cria e alimenta este componente.
    public class StagedMusic : MonoBehaviour
    {
        class Segment
        {
            public AudioClip Clip;
            public StagedMusicTrack.Chapter Chapter;
            public double Length;   // fim musical (s), sem a cauda
            public bool Loop;
            public bool Calm;
        }

        class Voice
        {
            public AudioSource Source;
            public AudioLowPassFilter Filter;
            public Segment Segment;
            public double StartDsp;
            public double FadeDsp = double.MaxValue;
            public double CutFrom = -1;
            public float Fade = 1f;
        }

        const float k_Lookahead = 0.15f;
        const float k_CutFade = 0.12f;
        const float k_CalmCutoff = 900f;     // filtro da versão calma (Hz)
        const float k_CalmVolume = 0.6f;     // volume da versão calma
        const float k_OpenTime = 0.8f;       // o filtro abre neste tempo quando a luta começa
        const float k_CloseTime = 2.5f;      // e fecha neste quando a calma volta

        public MusicSettings Settings;

        StagedMusicTrack m_Track;
        readonly Dictionary<string, Segment> m_Segments = new Dictionary<string, Segment>();
        readonly List<Voice> m_Voices = new List<Voice>();
        readonly List<Segment> m_Queue = new List<Segment>();
        Voice m_Lead;
        double m_CutAt = -1;
        float m_Pitch = 1f;
        float m_Volume;
        float m_Calm = 1f;          // 1 = abafada (exploração), 0 = aberta (luta)
        float m_Master;             // sobe ao começar e desce ao sair do bioma
        bool m_Leaving;

        // Sala que a música acompanha e em que ponto dela está
        RoomManager m_Room;
        int m_LastRoom;
        int m_Stage = -1;           // etapa tocando (-1 = calma ou fim)
        bool m_Fight;

        public StagedMusicTrack Track => m_Track;

        public bool HasBeat => m_Lead != null && m_Lead.Source && m_Lead.Source.isPlaying &&
                               AudioSettings.dspTime >= m_Lead.StartDsp;

        // Posição em batidas desde o começo do trecho atual (os trechos começam na virada do compasso)
        public double BeatPosition => m_Lead == null ? 0 : Position(m_Lead) / m_Lead.Segment.Chapter.BeatSeconds;

        public float Bpm => m_Lead != null ? m_Lead.Segment.Chapter.Bpm : 120f;

        // Começa (ou retoma) a música de um bioma; a sala de partida define o capítulo da calma
        public void Begin(StagedMusicTrack track, int lastRoom)
        {
            if (track == m_Track && !m_Leaving)
                return;
            m_Leaving = false;
            if (track != m_Track)
            {
                StopAll();
                m_Track = track;
                m_LastRoom = lastRoom;
                m_Room = null;
                m_Stage = -1;
                m_Fight = false;
                Preload(track);
                QueueCalm(cut: false);
            }
        }

        // Carrega todos os trechos do bioma de uma vez, na entrada: carregar um trecho no meio da luta travava o
        // agendamento e o laço anterior acabava antes de o próximo entrar
        void Preload(StagedMusicTrack track)
        {
            if (track?.Chapters == null)
                return;
            foreach (StagedMusicTrack.Chapter chapter in track.Chapters)
            {
                // Capítulo sem sala (guardado para depois, como as faixas das salas 5 a 7): não carrega
                if (chapter == null || chapter.Rooms == null || chapter.Rooms.Length == 0)
                    continue;
                CalmOf(chapter);
                Find(chapter, chapter.Clear, false);
                if (chapter.Stages == null)
                    continue;
                foreach (StagedMusicTrack.Stage stage in chapter.Stages)
                {
                    if (stage == null)
                        continue;
                    Find(chapter, stage.Into, false);
                    Find(chapter, stage.Loop, true);
                }
            }
        }

        // Sai do bioma: some aos poucos
        public void Leave() => m_Leaving = true;

        public bool Silent => m_Leaving && m_Master <= 0f;

        void OnDestroy() => StopAll();

        // ---------- trechos ----------

        Segment Find(StagedMusicTrack.Chapter chapter, string name, bool loop, bool calm = false)
        {
            if (chapter == null || string.IsNullOrEmpty(name))
                return null;
            string key = $"{chapter.Folder}/{name}";
            if (m_Segments.TryGetValue(key, out Segment found))
                return found;

            var clip = Resources.Load<AudioClip>(key);
            if (!clip)
            {
                Debug.LogWarning($"Música em etapas: trecho {key} não achado");
                m_Segments[key] = null;
                return null;
            }

            // Tocado do disco, o trecho não começa na hora agendada (o MusicImporter põe os das Etapas na memória)
            if (clip.loadType == AudioClipLoadType.Streaming)
                Debug.LogWarning($"Música em etapas: {key} está em Streaming; reimporte a pasta Etapas (o corte no compasso atrasa)");
            if (clip.loadState == AudioDataLoadState.Unloaded)
                clip.LoadAudioData();
            double body = System.Math.Max(0.05, clip.length - chapter.TailSeconds);
            double bars = System.Math.Round(body / chapter.BarSeconds);
            // trechos de compassos inteiros acabam na virada; o fim da sala (até o fim do arquivo) acaba no que tem
            double length = bars >= 1 && System.Math.Abs(bars * chapter.BarSeconds - body) < 0.06 ? bars * chapter.BarSeconds : body;
            var segment = new Segment { Clip = clip, Chapter = chapter, Length = length, Loop = loop, Calm = calm };
            m_Segments[key] = segment;
            return segment;
        }

        Segment CalmOf(StagedMusicTrack.Chapter chapter)
        {
            if (chapter == null)
                return null;
            if (!string.IsNullOrEmpty(chapter.Calm))
                return Find(chapter, chapter.Calm, true, true);
            // sem versão calma: o laço da primeira etapa, abafado
            StagedMusicTrack.Stage first = chapter.Stages != null && chapter.Stages.Length > 0 ? chapter.Stages[0] : null;
            if (first == null)
                return null;
            string key = $"{chapter.Folder}/{first.Loop}#calma";
            if (m_Segments.TryGetValue(key, out Segment found))
                return found;
            Segment loop = Find(chapter, first.Loop, true);
            if (loop == null)
                return null;
            var calm = new Segment { Clip = loop.Clip, Chapter = chapter, Length = loop.Length, Loop = true, Calm = true };
            m_Segments[key] = calm;
            return calm;
        }

        // A calma do capítulo da exploração (o da próxima sala)
        void QueueCalm(bool cut, Segment before = null)
        {
            StagedMusicTrack.Chapter chapter = m_Track?.ExploreChapter(m_LastRoom);
            Segment calm = CalmOf(chapter);
            m_Queue.Clear();
            if (before != null)
                m_Queue.Add(before);
            if (calm != null)
                m_Queue.Add(calm);
            if (cut)
                CutAtNext(1);
        }

        void QueueStage(StagedMusicTrack.Chapter chapter, int stage, int cutBars)
        {
            StagedMusicTrack.Stage s = chapter.Stages[stage];
            Segment loop = Find(chapter, s.Loop, true);
            if (loop == null)
                return;
            m_Queue.Clear();
            Segment into = Find(chapter, s.Into, false);
            if (into != null)
                m_Queue.Add(into);
            m_Queue.Add(loop);
            CutAtNext(cutBars);
        }

        // ---------- a sala ----------

        void FollowRoom()
        {
            if (m_Track == null || m_Leaving)
                return;
            RoomManager active = RoomManager.Active;
            StagedMusicTrack.Chapter chapter = active ? m_Track.ChapterFor(active.ArenaNumber) : null;

            // Sala nova acordando: a primeira etapa entra
            if (active && active != m_Room && !active.FightOver)
            {
                m_Room = active;
                m_LastRoom = active.ArenaNumber;
                m_Fight = chapter != null && chapter.Stages != null && chapter.Stages.Length > 0;
                m_Stage = -1;
                if (m_Fight)
                {
                    m_Stage = chapter.StageAt(active.Progress);
                    QueueStage(chapter, m_Stage, 1);
                }
                return;
            }

            if (!m_Fight || !m_Room)
                return;

            chapter = m_Track.ChapterFor(m_Room.ArenaNumber);
            if (m_Room.FightOver || m_Room.State != RoomManager.RoomState.Active || chapter == null)
            {
                // Arena limpa: o fim da sala e a calma da próxima
                m_Fight = false;
                m_Stage = -1;
                QueueCalm(cut: true, before: chapter != null ? Find(chapter, chapter.Clear, false) : null);
                return;
            }

            int stage = chapter.StageAt(m_Room.Progress);
            if (stage > m_Stage)
            {
                m_Stage = stage;
                QueueStage(chapter, stage, Mathf.Max(1, chapter.StageCutBars));
            }
        }

        // ---------- relógio ----------

        double Position(Voice voice)
        {
            if (voice == null || !voice.Source)
                return 0;
            double dsp = AudioSettings.dspTime;
            if (dsp < voice.StartDsp)
                return -(voice.StartDsp - dsp) * m_Pitch;
            return (double)voice.Source.timeSamples / voice.Segment.Clip.frequency;
        }

        double Boundary()
        {
            double end = m_Lead.Segment.Length;
            return m_CutAt >= 0 && m_CutAt < end ? m_CutAt : end;
        }

        // Corta o trecho atual na próxima virada de 'bars' compassos (contados do começo dele). Um trecho já agendado e
        // ainda não começado (a repetição do laço ou o próximo da fila antiga) é desfeito antes
        void CutAtNext(int bars)
        {
            DropPending();
            if (m_Lead == null)
                return;
            double step = bars * (double)m_Lead.Segment.Chapter.BarSeconds;
            double pos = Position(m_Lead);
            double margin = (k_Lookahead + 0.03) * m_Pitch;
            m_CutAt = System.Math.Ceiling((System.Math.Max(0, pos) + margin) / step) * step;
        }

        void DropPending()
        {
            if (m_Lead == null || AudioSettings.dspTime >= m_Lead.StartDsp || m_Voices.Count < 2)
                return;
            Voice pending = m_Lead;
            Voice previous = m_Voices[m_Voices.Count - 2];
            if (!previous.Source)
                return;
            pending.Source.Stop();
            Destroy(pending.Source.gameObject);
            m_Voices.Remove(pending);
            m_Lead = previous;
            m_Lead.FadeDsp = double.MaxValue;
            m_Lead.Fade = 1f;
        }

        void Update()
        {
            if (m_Track == null)
                return;
            if (AudioListener.pause)
            {
                Unschedule();
                return;
            }

            FollowRoom();
            UpdateMix();
            Advance();
            Cleanup();
        }

        void UpdateMix()
        {
            m_Pitch = Mathf.Lerp(0.55f, 1f, CombatTiming.WorldSpeed);
            m_Pitch *= Mathf.Lerp(1f, 0.05f, DeathSequence.TapeStop);

            // Entrada no bioma e saída dele
            m_Master = Mathf.MoveTowards(m_Master, m_Leaving ? 0f : 1f, Time.unscaledDeltaTime / (m_Leaving ? 3f : 1.5f));
            // Cutscene da cápsula e abertura da run: em silêncio
            float hush = PodCutscene.Running || IntroSequence.Playing ? 0f : 1f;

            // Abafada só com a calma tocando fora da luta; a luta abre na hora
            bool calm = !m_Fight && m_Lead != null && m_Lead.Segment.Calm;
            m_Calm = Mathf.MoveTowards(m_Calm, calm ? 1f : 0f, Time.unscaledDeltaTime / (calm ? k_CloseTime : k_OpenTime));

            float baseVolume = Settings ? Settings.Volume : 0.45f;
            m_Volume = baseVolume * GameSettings.MusicVolume * m_Master * hush * Mathf.Lerp(1f, k_CalmVolume, m_Calm) *
                       (1f - MenuMusic.Duck) * (1f - BossMusic.Duck) * (1f - PassageMusic.Duck) *
                       (1f - DeathSequence.TapeStop);
            // Corte exponencial: 22 kHz aberto, k_CalmCutoff abafado
            float cutoff = Mathf.Exp(Mathf.Lerp(Mathf.Log(22000f), Mathf.Log(k_CalmCutoff), m_Calm));

            double dsp = AudioSettings.dspTime;
            foreach (Voice voice in m_Voices)
            {
                if (!voice.Source)
                    continue;
                if (dsp >= voice.FadeDsp)
                    voice.Fade = Mathf.MoveTowards(voice.Fade, 0f, Time.unscaledDeltaTime / k_CutFade);
                voice.Source.pitch = m_Pitch;
                voice.Source.volume = m_Volume * voice.Fade;
                voice.Filter.enabled = m_Calm > 0.001f;
                voice.Filter.cutoffFrequency = cutoff;
            }

            if (m_Leaving && m_Master <= 0f)
                StopAll();
        }

        void Advance()
        {
            if (m_Leaving && m_Master <= 0f)
                return;
            if (m_Lead == null)
            {
                if (m_Queue.Count == 0)
                    return;
                Segment first = m_Queue[0];
                if (first.Clip.loadState != AudioDataLoadState.Loaded)
                    return;
                m_Queue.RemoveAt(0);
                m_Lead = Start(first, AudioSettings.dspTime + 0.05);
                m_CutAt = -1;
                return;
            }

            Segment next = m_Queue.Count > 0 ? m_Queue[0] : m_Lead.Segment.Loop ? m_Lead.Segment : null;
            double pos = Position(m_Lead);
            double boundary = Boundary();
            double wait = (boundary - pos) / m_Pitch;
            if (next == null)
            {
                if (wait <= 0)
                    m_Lead = null;
                return;
            }

            if (wait > k_Lookahead)
                return;
            if (next.Clip.loadState != AudioDataLoadState.Loaded)
            {
                // O próximo ainda carregando: um laço que chegou ao fim volta mais uma vez em vez de deixar um buraco
                bool atEnd = boundary >= m_Lead.Segment.Length - 0.001;
                if (!(atEnd && m_Lead.Segment.Loop && m_Lead.Segment.Clip.loadState == AudioDataLoadState.Loaded))
                    return;
                next = m_Lead.Segment;
            }

            double at = AudioSettings.dspTime + System.Math.Max(0.0, wait);
            bool cut = boundary < m_Lead.Segment.Length - 0.001;
            if (cut)
                m_Lead.FadeDsp = at;
            if (m_Queue.Count > 0 && m_Queue[0] == next)
                m_Queue.RemoveAt(0);
            m_Lead = Start(next, at);
            m_Lead.CutFrom = cut ? boundary : -1;
            m_CutAt = -1;
        }

        Voice Start(Segment segment, double at)
        {
            var go = new GameObject(segment.Clip.name);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.clip = segment.Clip;
            source.loop = false;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.priority = 0;
            source.pitch = m_Pitch;
            source.volume = m_Volume;
            source.outputAudioMixerGroup = AudioUtility.GetAudioGroup(AudioUtility.AudioGroups.HUDObjective);
            var filter = go.AddComponent<AudioLowPassFilter>();
            filter.lowpassResonanceQ = 1f;
            filter.cutoffFrequency = 22000f;
            source.PlayScheduled(at);
            var voice = new Voice { Source = source, Filter = filter, Segment = segment, StartDsp = at };
            m_Voices.Add(voice);
            return voice;
        }

        // Pausa no meio de um agendamento: o trecho que ainda não começou é desfeito e o anterior volta a mandar
        void Unschedule()
        {
            if (m_Lead == null || AudioSettings.dspTime >= m_Lead.StartDsp || m_Voices.Count < 2)
                return;
            Voice pending = m_Lead;
            Voice previous = m_Voices[m_Voices.Count - 2];
            if (!previous.Source)
                return;
            if (!(pending.Segment.Loop && pending.Segment == previous.Segment))
                m_Queue.Insert(0, pending.Segment);
            pending.Source.Stop();
            Destroy(pending.Source.gameObject);
            m_Voices.Remove(pending);
            m_Lead = previous;
            m_Lead.FadeDsp = double.MaxValue;
            m_Lead.Fade = 1f;
            m_CutAt = pending.CutFrom;
        }

        void Cleanup()
        {
            double dsp = AudioSettings.dspTime;
            for (int i = m_Voices.Count - 1; i >= 0; i--)
            {
                Voice voice = m_Voices[i];
                bool done = !voice.Source || (dsp > voice.StartDsp + 0.2 && !voice.Source.isPlaying) || voice.Fade <= 0f;
                if (!done)
                    continue;
                if (voice.Source)
                    Destroy(voice.Source.gameObject);
                m_Voices.RemoveAt(i);
                if (voice == m_Lead)
                    m_Lead = null;
            }
        }

        void StopAll()
        {
            foreach (Voice voice in m_Voices)
                if (voice.Source)
                    Destroy(voice.Source.gameObject);
            m_Voices.Clear();
            m_Queue.Clear();
            m_Lead = null;
            m_CutAt = -1;
            if (m_Leaving)
            {
                m_Track = null;
                m_Leaving = false;
                m_Master = 0f;
            }
        }
    }
}
