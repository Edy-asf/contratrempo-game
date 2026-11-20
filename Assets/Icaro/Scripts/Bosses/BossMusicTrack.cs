using System;
using UnityEngine;

namespace Icaro
{
    // Música adaptativa de um chefe (BossMusic), em trechos: a entrada, e para cada fase o trecho que leva a ela (Into,
    // tocado uma vez), o laço da fase (Loop) e a virada que fecha a frase quando ela acaba (Out); por fim o trecho da
    // morte. Os arquivos ficam numa pasta de Resources e têm o trecho e 'TailBars' compassos de cauda (reverb e eco),
    // por cima dos quais o próximo começa. Vazio = sem música (o chefe usa os tempos de reserva nas trocas de fase).
    [Serializable]
    public class BossMusicTrack
    {
        [Serializable]
        public class PhaseTrack
        {
            [Tooltip("Tocado uma vez antes do laço (na fase 1, depois da entrada; nas outras, durante a troca de fase)")]
            public string Into;

            [Tooltip("Laço da fase")]
            public string Loop;

            [Tooltip("Virada que fecha a frase do laço quando a fase acaba")]
            public string Out;
        }

        [Tooltip("Pasta dos arquivos em Resources (ex.: Musica/Chefes/PeDeMusgo)")]
        public string Folder;

        [Min(30f)] public float Bpm = 170f;
        [Min(1)] public int BeatsPerBar = 4;

        [Tooltip("Compassos de cauda no fim de cada arquivo")]
        [Min(0)] public int TailBars = 3;

        [Tooltip("Tocado ao nascer o chefe (a entrada dele)")]
        public string Intro;

        public PhaseTrack[] Phases = Array.Empty<PhaseTrack>();

        [Tooltip("Tocado quando ele morre")]
        public string Death;

        public bool IsSet => !string.IsNullOrEmpty(Folder) && Phases != null && Phases.Length > 0 &&
                             !string.IsNullOrEmpty(Phases[0].Loop);

        public float BarSeconds => 60f / Bpm * BeatsPerBar;
        public float BeatSeconds => 60f / Bpm;
    }
}
