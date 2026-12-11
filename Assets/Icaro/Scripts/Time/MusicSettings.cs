using System;
using UnityEngine;

namespace Icaro
{
    // Música do jogo (TimeMusic): a faixa de cada bioma (arquivo de áudio), o volume e como ela reage ao tempo. Sem
    // faixa (Clip vazio), o bioma fica sem música. A música composta em código (MusicComposer) saiu em 2026-11-15.
    [CreateAssetMenu(menuName = "Ícaro/Música", fileName = "MusicSettings")]
    public class MusicSettings : ScriptableObject
    {
        [Serializable]
        public class Track
        {
            [Tooltip("Bioma desta faixa (nome do BiomeZone: Bosque, Arquipélago...). Vazio = todos os outros")]
            public string Biome;

            [Tooltip("Salas desta faixa (número global da sala, RoomManager.ArenaNumber). Vazio = o bioma todo")]
            public int[] Rooms;

            [Tooltip("Música, tocada em laço. Vazio = a do caminho em Resource; sem as duas, sem música")]
            public AudioClip Clip;

            [Tooltip("Caminho em Resources quando o Clip está vazio (ex.: Musica/Bosque/VerdantDial)")]
            public string Resource;

            [Tooltip("Andamento da faixa (para o pulso de Kairós seguir a batida dela)")]
            [Min(30f)] public float Bpm = 128f;

            [Tooltip("Segundos da faixa em que o tempo das salas com objetivo de música acaba (o fim do ápice). " +
                     "0 = o arquivo inteiro")]
            [Min(0f)] public float EndAt;

            [Tooltip("Toca em laço (desligado: toca uma vez e o resto da sala fica em silêncio)")]
            public bool Loop = true;

            public AudioClip Resolve()
            {
                if (!Clip && !string.IsNullOrEmpty(Resource))
                    Clip = Resources.Load<AudioClip>(Resource);
                return Clip;
            }

            public bool HasRoom(int room)
            {
                if (Rooms == null)
                    return false;
                foreach (int r in Rooms)
                    if (r == room)
                        return true;
                return false;
            }
        }

        public Track[] Tracks = { new Track() };

        [Tooltip("Música em etapas por bioma (StagedMusic): com uma ficha para o bioma, ela toca no lugar das faixas acima " +
                 "(calma fora da luta, etapas pelo progresso da sala, fim ao limpar a arena)")]
        public StagedMusicTrack[] Staged = Array.Empty<StagedMusicTrack>();

        // Música em etapas do bioma; nulo sem uma
        public StagedMusicTrack StagedFor(string biome)
        {
            if (Staged == null || string.IsNullOrEmpty(biome))
                return null;
            foreach (StagedMusicTrack track in Staged)
                if (track != null && track.IsSet && track.Biome == biome)
                    return track;
            return null;
        }

        [Range(0f, 1f)] public float Volume = 0.45f;

        [Tooltip("Sem uso desde 2026-11-27 (pedido do usuário: a música fica em 1,0x com qualquer multiplicador)")]
        [Range(1f, 2f)] public float PitchAtMax = 1.35f;

        [Tooltip("Volume da música com o mundo congelado fora de combate (0 = silêncio; 1 = normal)")]
        [Range(0f, 1f)] public float FrozenVolume;

        [Tooltip("Tom da música no fim da parada (a fita desacelera até ele enquanto some, e volta a rodar ao começar a luta)")]
        [Range(0.1f, 1f)] public float FrozenPitch = 0.35f;

        [Tooltip("Segundos de transição ao trocar de faixa (bioma)")]
        [Min(0f)] public float CrossfadeTime = 3f;

        [Tooltip("Sala seguinte com a mesma faixa: continua de onde parou (desligado = recomeça do início)")]
        public bool ResumeSameTrack = true;

        [Header("Música do caminho (PassageMusic: desfiladeiro do Bosque ao Arquipélago)")]
        [Tooltip("Faixa do caminho, tocada uma vez só. Vazio = Resources/Musica/ThePassageway")]
        public AudioClip PassageClip;

        [Tooltip("Volume da música do caminho (o arquivo é ~7 dB mais baixo que as outras músicas, então fica no máximo)")]
        [Range(0f, 1f)] public float PassageVolume = 1f;

        [Tooltip("Metros andados dentro do desfiladeiro até a música começar")]
        [Min(0f)] public float PassageStartAfter = 60f;

        [Tooltip("Segundos para a música chegar: sobe do silêncio abafada e o som vai abrindo")]
        [Min(0f)] public float PassageFadeIn = 7f;

        [Tooltip("Segundos para sumir ao sair do caminho ou ao começar uma luta (fecha o filtro enquanto abaixa)")]
        [Min(0f)] public float PassageFadeOut = 4f;

        [Tooltip("Frequência do filtro no começo da entrada (Hz): quanto mais baixa, mais 'de longe' ela começa")]
        [Min(50f)] public float PassageStartCutoff = 500f;

        [Tooltip("Metros além do fim do desfiladeiro em que ela continua (a praça da chegada e o Peregrino)")]
        [Min(0f)] public float PassageReach = 120f;

        // Faixa da sala (pelo número global, se alguma faixa a lista); senão a do bioma (pelo nome); sem uma específica,
        // a de bioma vazio; sem essa, a primeira. Faixas com salas só valem nas salas delas.
        public Track TrackFor(string biome, int room = 0)
        {
            if (Tracks == null || Tracks.Length == 0)
                return new Track();

            if (room > 0)
            {
                foreach (Track track in Tracks)
                {
                    if (track != null && track.HasRoom(room))
                        return track;
                }
            }

            Track fallback = null;
            foreach (Track track in Tracks)
            {
                if (track == null || (track.Rooms != null && track.Rooms.Length > 0))
                    continue;
                if (!string.IsNullOrEmpty(biome) && track.Biome == biome)
                    return track;
                if (fallback == null && string.IsNullOrEmpty(track.Biome))
                    fallback = track;
            }

            if (fallback != null)
                return fallback;
            Track first = Tracks[0];
            return first != null && (first.Rooms == null || first.Rooms.Length == 0) ? first : s_None;
        }

        static readonly Track s_None = new Track();
    }
}
