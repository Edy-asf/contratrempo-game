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

            [Tooltip("Música do bioma, tocada em laço. Vazio = sem música")]
            public AudioClip Clip;

            [Tooltip("Andamento da faixa (para o pulso de Kairós seguir a batida dela)")]
            [Min(30f)] public float Bpm = 128f;
        }

        public Track[] Tracks = { new Track() };

        [Range(0f, 1f)] public float Volume = 0.45f;

        [Tooltip("Aceleração da música (pitch) no teto do multiplicador; 1 = não acelera")]
        [Range(1f, 2f)] public float PitchAtMax = 1.35f;

        [Tooltip("Volume da música com o mundo congelado fora de combate (0 = silêncio; 1 = normal)")]
        [Range(0f, 1f)] public float FrozenVolume;

        [Tooltip("Tom da música no fim da parada (a fita desacelera até ele enquanto some, e volta a rodar ao começar a luta)")]
        [Range(0.1f, 1f)] public float FrozenPitch = 0.35f;

        [Tooltip("Segundos de transição ao trocar de faixa (bioma)")]
        [Min(0f)] public float CrossfadeTime = 3f;

        // Faixa do bioma (pelo nome); sem uma específica, a de bioma vazio; sem essa, a primeira
        public Track TrackFor(string biome)
        {
            if (Tracks == null || Tracks.Length == 0)
                return new Track();

            Track fallback = null;
            foreach (Track track in Tracks)
            {
                if (track == null)
                    continue;
                if (!string.IsNullOrEmpty(biome) && track.Biome == biome)
                    return track;
                if (fallback == null && string.IsNullOrEmpty(track.Biome))
                    fallback = track;
            }

            return fallback ?? Tracks[0];
        }
    }
}
