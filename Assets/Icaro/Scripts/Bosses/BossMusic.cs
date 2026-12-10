using System.Collections.Generic;
using Unity.FPS.Game;
using UnityEngine;

namespace Icaro
{
    // Música adaptativa de um chefe (pedido do usuário em 2026-11-20, a do Pé-de-Musgo): toca os trechos de um
    // BossMusicTrack e troca sempre na virada do compasso (na morte, na batida seguinte), sem cortar a frase no meio:
    // a fase que acaba toca a virada dela (Out), depois o trecho que leva à fase nova (Into) e o laço dela. Cada trecho
    // é agendado com AudioSource.PlayScheduled por cima da cauda do anterior; o laço se repete numa segunda fonte. O
    // chefe pergunta quanto falta para o laço da fase começar (SecondsUntilPhaseLoop) e acerta o ataque nessa batida.
    // O pitch acompanha o multiplicador e a câmera lenta como a música do bioma (TimeMusic), que fica abaixada (Duck)
    // enquanto esta toca. Criado pelo BossAI quando a ficha do chefe tem música; some sozinho depois do trecho da morte.
    public class BossMusic : MonoBehaviour
    {
        public static BossMusic Current { get; private set; }

        // Quanto a música do bioma fica abaixada (0 a 1)
        public static float Duck => Current ? Current.m_Duck : 0f;

        class Segment
        {
            public AudioClip Clip;
            public int Bars;
            public bool Loop;
        }

        class Voice
        {
            public AudioSource Source;
            public Segment Segment;
            public double StartDsp;
            public double FadeDsp = double.MaxValue;   // começa a sumir neste instante (corte no meio do laço)
            public double CutFrom = -1;                 // corte do trecho anterior que agendou este (-1 = no fim dele)
            public float Fade = 1f;
        }

        const float k_Lookahead = 0.15f;   // agenda o próximo trecho com esta antecedência (s)
        const float k_CutFade = 0.1f;      // o trecho cortado some neste tempo

        BossMusicTrack m_Track;
        BossAI m_Owner;
        MusicSettings m_Settings;
        readonly Dictionary<string, Segment> m_Segments = new Dictionary<string, Segment>();
        readonly List<Voice> m_Voices = new List<Voice>();
        readonly List<Segment> m_Queue = new List<Segment>();
        Voice m_Lead;            // o trecho que está (ou vai estar) tocando agora
        Segment m_PhaseLoop;     // laço da fase em que a luta está (ou para onde vai)
        double m_CutAt = -1;     // posição no trecho atual onde ele é cortado (-1 = toca até o fim)
        int m_Phase = 1;
        bool m_Dying;
        float m_Duck;
        float m_Master = 1f;
        float m_Pitch = 1f;
        float m_Volume;

        public float BarSeconds => m_Track.BarSeconds;

        // Andamento para o pulso de Kairós (TimeMusic)
        public bool HasBeat => m_Lead != null && m_Lead.Source && m_Lead.Source.isPlaying &&
                               AudioSettings.dspTime >= m_Lead.StartDsp;

        public float Bpm => m_Track.Bpm;

        // Posição em batidas desde o começo do trecho atual
        public double BeatPosition => Position(m_Lead) / m_Track.BeatSeconds;

        // Começa a música do chefe (uma por vez); nulo sem os arquivos
        public static BossMusic Play(BossMusicTrack track, BossAI owner)
        {
            if (track == null || !track.IsSet)
                return null;
            if (Current)
                Destroy(Current.gameObject);

            var music = new GameObject("Musica_Chefe").AddComponent<BossMusic>();
            if (!music.Load(track, owner))
            {
                Destroy(music.gameObject);
                return null;
            }

            Current = music;
            return music;
        }

        bool Load(BossMusicTrack track, BossAI owner)
        {
            m_Track = track;
            m_Owner = owner;
            var balance = FindAnyObjectByType<PlayerBalance>();
            m_Settings = balance && balance.Balance ? balance.Balance.Music : null;
            if (!m_Settings)
                m_Settings = ScriptableObject.CreateInstance<MusicSettings>();

            Segment intro = Find(track.Intro, false);
            for (int i = 0; i < track.Phases.Length; i++)
            {
                BossMusicTrack.PhaseTrack phase = track.Phases[i];
                Find(phase.Into, false);
                Find(phase.Loop, true);
                Find(phase.Out, false);
            }
            Find(track.Death, false);

            m_PhaseLoop = Find(track.Phases[0].Loop, true);
            if (m_PhaseLoop == null)
            {
                Debug.LogWarning($"Música do chefe: o laço da fase 1 ({track.Folder}/{track.Phases[0].Loop}) não foi achado");
                return false;
            }

            if (intro != null)
                m_Queue.Add(intro);
            Segment into = Find(track.Phases[0].Into, false);
            if (into != null)
                m_Queue.Add(into);
            m_Queue.Add(m_PhaseLoop);
            return true;
        }

        // Trecho pelo nome (carregado uma vez); nulo sem nome ou sem arquivo
        Segment Find(string name, bool loop)
        {
            if (string.IsNullOrEmpty(name))
                return null;
            if (m_Segments.TryGetValue(name, out Segment found))
                return found;

            var clip = Resources.Load<AudioClip>($"{m_Track.Folder}/{name}");
            if (!clip)
            {
                Debug.LogWarning($"Música do chefe: trecho {m_Track.Folder}/{name} não achado");
                m_Segments[name] = null;
                return null;
            }

            if (clip.loadState == AudioDataLoadState.Unloaded)
                clip.LoadAudioData();
            int bars = Mathf.Max(1, Mathf.RoundToInt(clip.length / m_Track.BarSeconds) - m_Track.TailBars);
            var segment = new Segment { Clip = clip, Bars = bars, Loop = loop };
            m_Segments[name] = segment;
            return segment;
        }

        void OnDestroy()
        {
            if (Current == this)
                Current = null;
        }

        // ---------- pedidos do chefe ----------

        // A luta entrou na fase 'phase' (2, 3...): fecha a frase na próxima virada de compasso, toca a virada da fase
        // que acaba, o trecho que leva à nova e o laço dela
        public void EnterPhase(int phase)
        {
            if (m_Dying || phase <= m_Phase || m_Track.Phases.Length == 0)
                return;
            BossMusicTrack.PhaseTrack from = m_Track.Phases[Mathf.Clamp(m_Phase - 1, 0, m_Track.Phases.Length - 1)];
            BossMusicTrack.PhaseTrack to = m_Track.Phases[Mathf.Clamp(phase - 1, 0, m_Track.Phases.Length - 1)];
            m_Phase = phase;

            Segment loop = Find(to.Loop, true);
            if (loop == null)
                return;

            m_Queue.Clear();
            // a virada só fecha o laço da fase que acaba (no meio de outro trecho, ele segue direto)
            Segment fill = m_Lead != null && m_Lead.Segment == m_PhaseLoop ? Find(from.Out, false) : null;
            if (fill != null)
                m_Queue.Add(fill);
            Segment into = Find(to.Into, false);
            if (into != null)
                m_Queue.Add(into);
            m_Queue.Add(loop);
            m_PhaseLoop = loop;
            CutAtNext(m_Track.BarSeconds);
        }

        // O chefe morreu: o trecho da morte entra na batida seguinte e, depois dele, a música acaba
        public void Die()
        {
            if (m_Dying)
                return;
            m_Dying = true;
            m_Queue.Clear();
            Segment death = Find(m_Track.Death, false);
            if (death == null)
            {
                m_Master = Mathf.Min(m_Master, 0.999f);   // sem o trecho, some aos poucos
                return;
            }

            m_Queue.Add(death);
            CutAtNext(m_Track.BeatSeconds);
        }

        // Para tudo aos poucos (o chefe sumiu sem morrer)
        public void Stop()
        {
            m_Dying = true;
            m_Queue.Clear();
            m_Master = Mathf.Min(m_Master, 0.999f);
        }

        // Segundos (reais, no pitch de agora) até o laço da fase atual começar; 0 se já começou
        public float SecondsUntilPhaseLoop
        {
            get
            {
                if (m_Lead == null)
                    return Sum(0, Mathf.Max(0, m_Queue.IndexOf(m_PhaseLoop))) + k_Lookahead;
                double pos = Position(m_Lead);
                if (m_Lead.Segment == m_PhaseLoop)
                    return pos < 0 ? (float)(-pos / m_Pitch) : 0f;

                double left = (Boundary() - pos) / m_Pitch;
                int until = m_Queue.IndexOf(m_PhaseLoop);
                if (until < 0)
                    return 0f;
                // o próximo pode já estar agendado (a fila andou): ele é o 'lead' novo só quando começa
                return (float)(left + Sum(0, until));
            }
        }

        float Sum(int from, int to)
        {
            float total = 0f;
            for (int i = from; i < to && i < m_Queue.Count; i++)
                total += m_Queue[i].Bars * m_Track.BarSeconds / m_Pitch;
            return total;
        }

        // ---------- relógio ----------

        // Posição do trecho em segundos do arquivo (negativa antes de ele começar)
        double Position(Voice voice)
        {
            if (voice == null || !voice.Source)
                return 0;
            double dsp = AudioSettings.dspTime;
            if (dsp < voice.StartDsp)
                return -(voice.StartDsp - dsp) * m_Pitch;
            return (double)voice.Source.timeSamples / voice.Segment.Clip.frequency;
        }

        // Onde o trecho atual dá lugar ao próximo: no corte pedido ou no fim musical dele
        double Boundary()
        {
            double end = m_Lead.Segment.Bars * (double)m_Track.BarSeconds;
            return m_CutAt >= 0 && m_CutAt < end ? m_CutAt : end;
        }

        // Corta o trecho atual na próxima virada de 'step' segundos (compasso ou batida) com tempo para agendar
        void CutAtNext(double step)
        {
            if (m_Lead == null)
                return;
            // (se a repetição do laço já estava agendada, o corte cai na primeira virada dela)
            double pos = Position(m_Lead);
            double margin = (k_Lookahead + 0.03) * m_Pitch;
            m_CutAt = System.Math.Ceiling((System.Math.Max(0, pos) + margin) / step) * step;
        }

        void Update()
        {
            if (m_Track == null)
                return;
            // Pausa (menus): as fontes param no lugar; um trecho agendado e ainda não começado é desfeito
            if (AudioListener.pause)
            {
                Unschedule();
                return;
            }

            UpdatePitchAndVolume();
            Advance();
            Cleanup();

            if (!m_Owner && !m_Dying)
                Stop();
            if (m_Dying && m_Lead == null && m_Queue.Count == 0 && m_Voices.Count == 0)
                Destroy(gameObject);
        }

        void UpdatePitchAndVolume()
        {
            // O mesmo tempo da música do bioma: 1,0x com qualquer multiplicador (2026-11-27), desacelera na câmera lenta
            m_Pitch = Mathf.Lerp(0.55f, 1f, CombatTiming.WorldSpeed);
            m_Duck = Mathf.MoveTowards(m_Duck, m_Dying && m_Lead == null ? 0f : 1f, Time.unscaledDeltaTime * 2f);
            if (m_Master < 1f)
                m_Master = Mathf.MoveTowards(m_Master, 0f, Time.unscaledDeltaTime / 2f);

            // Morte do ÍCARO-9: a fita para de vez (DeathSequence)
            m_Pitch *= Mathf.Lerp(1f, 0.05f, DeathSequence.TapeStop);
            float volume = m_Volume = m_Settings.Volume * GameSettings.MusicVolume * (1f - MenuMusic.Duck) * m_Master *
                                      (1f - DeathSequence.TapeStop);
            double dsp = AudioSettings.dspTime;
            foreach (Voice voice in m_Voices)
            {
                if (!voice.Source)
                    continue;
                if (dsp >= voice.FadeDsp)
                    voice.Fade = Mathf.MoveTowards(voice.Fade, 0f, Time.unscaledDeltaTime / k_CutFade);
                voice.Source.pitch = m_Pitch;
                voice.Source.volume = volume * voice.Fade;
            }

            if (m_Master <= 0f)
            {
                foreach (Voice voice in m_Voices)
                    if (voice.Source)
                        Destroy(voice.Source.gameObject);
                m_Voices.Clear();
                m_Lead = null;
                m_Queue.Clear();
            }
        }

        // Começa o primeiro trecho e agenda o próximo na virada
        void Advance()
        {
            if (m_Lead == null)
            {
                if (m_Queue.Count == 0)
                    return;
                Segment first = m_Queue[0];
                if (first.Clip.loadState != AudioDataLoadState.Loaded)
                    return;   // ainda carregando
                m_Queue.RemoveAt(0);
                m_Lead = Start(first, AudioSettings.dspTime + 0.05);
                return;
            }

            Segment next = m_Queue.Count > 0 ? m_Queue[0] : m_Lead.Segment.Loop && !m_Dying ? m_Lead.Segment : null;
            double pos = Position(m_Lead);
            double boundary = Boundary();
            double wait = (boundary - pos) / m_Pitch;
            if (next == null)
            {
                // fim da música (depois do trecho da morte): o atual toca até acabar, com a cauda
                if (wait <= 0)
                    m_Lead = null;
                return;
            }

            if (wait > k_Lookahead)
                return;
            if (next.Clip.loadState != AudioDataLoadState.Loaded)
                return;

            double at = AudioSettings.dspTime + System.Math.Max(0.0, wait);
            bool cut = boundary < m_Lead.Segment.Bars * (double)m_Track.BarSeconds - 0.001;
            if (cut)
                m_Lead.FadeDsp = at;   // cortado no meio: some rápido, por baixo do próximo
            if (m_Queue.Count > 0 && m_Queue[0] == next)
                m_Queue.RemoveAt(0);
            m_Lead = Start(next, at);
            m_Lead.CutFrom = cut ? boundary : -1;
            m_CutAt = -1;
        }

        Voice Start(Segment segment, double at)
        {
            var source = new GameObject(segment.Clip.name).AddComponent<AudioSource>();
            source.transform.SetParent(transform, false);
            source.clip = segment.Clip;
            source.loop = false;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.priority = 0;
            source.pitch = m_Pitch;
            source.volume = m_Volume;
            source.outputAudioMixerGroup = AudioUtility.GetAudioGroup(AudioUtility.AudioGroups.HUDObjective);
            source.PlayScheduled(at);
            var voice = new Voice { Source = source, Segment = segment, StartDsp = at };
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
            // volta para a fila, menos a repetição do laço (que se agenda sozinha de novo)
            if (!(pending.Segment.Loop && pending.Segment == previous.Segment))
                m_Queue.Insert(0, pending.Segment);
            pending.Source.Stop();
            Destroy(pending.Source.gameObject);
            m_Voices.Remove(pending);
            m_Lead = previous;
            m_Lead.FadeDsp = double.MaxValue;
            m_Lead.Fade = 1f;
            // a virada pedida continua valendo (a fonte anterior parou antes de chegar nela)
            m_CutAt = pending.CutFrom;
        }

        // Fontes que acabaram (com a cauda) ou já sumiram
        void Cleanup()
        {
            double dsp = AudioSettings.dspTime;
            for (int i = m_Voices.Count - 1; i >= 0; i--)
            {
                Voice voice = m_Voices[i];
                bool done = !voice.Source || (dsp > voice.StartDsp + 0.2 && !voice.Source.isPlaying) ||
                            voice.Fade <= 0f;
                if (!done)
                    continue;
                if (voice.Source)
                    Destroy(voice.Source.gameObject);
                m_Voices.RemoveAt(i);
                if (voice == m_Lead)
                    m_Lead = null;
            }
        }
    }
}
