using System;
using UnityEngine;

namespace Icaro
{
    // Música de um bioma em etapas (pedido do usuário em 2026-12-10, no jeito da música do chefe e do ULTRAKILL):
    // cada capítulo cobre algumas salas e tem a versão calma (tocada abafada fora da luta, com o mundo congelado),
    // as etapas da luta (cada uma com um trecho de entrada tocado uma vez e o laço dela), escolhidas pelo progresso da
    // sala (RoomManager.Progress), e o fim que toca quando a arena fica limpa. As trocas caem sempre na virada do
    // compasso. Os arquivos ficam numa pasta de Resources; cada um tem o trecho e 'TailSeconds' de cauda por cima da
    // qual o próximo começa. Tocada pelo StagedMusic, que o TimeMusic cria quando o bioma tem esta ficha.
    [Serializable]
    public class StagedMusicTrack
    {
        [Tooltip("Bioma (nome do BiomeZone: Bosque, Arquipélago...)")]
        public string Biome;

        public Chapter[] Chapters = Array.Empty<Chapter>();

        [Serializable]
        public class Stage
        {
            [Tooltip("Progresso da sala (0 a 1) em que esta etapa começa")]
            [Range(0f, 1f)] public float From;

            [Tooltip("Trecho tocado uma vez antes do laço (vazio = direto no laço)")]
            public string Into;

            [Tooltip("Laço da etapa")]
            public string Loop;
        }

        [Serializable]
        public class Chapter
        {
            [Tooltip("Salas deste capítulo (número global, RoomManager.ArenaNumber)")]
            public int[] Rooms = Array.Empty<int>();

            [Tooltip("Pasta dos arquivos em Resources (ex.: Musica/Bosque/Etapas/Sala1)")]
            public string Folder;

            [Min(30f)] public float Bpm = 120f;
            [Min(1)] public int BeatsPerBar = 4;

            [Tooltip("Segundos de cauda no fim de cada arquivo (o próximo trecho começa por cima dela)")]
            [Min(0f)] public float TailSeconds = 0.15f;

            [Tooltip("Versão calma, em laço, tocada abafada fora da luta (vazio = o laço da primeira etapa)")]
            public string Calm;

            public Stage[] Stages = Array.Empty<Stage>();

            [Tooltip("Tocado uma vez quando a arena fica limpa, antes de voltar à calma (vazio = volta direto)")]
            public string Clear;

            [Tooltip("Troca de etapa na virada de quantos compassos (contados do começo do trecho)")]
            [Min(1)] public int StageCutBars = 2;

            public float BarSeconds => 60f / Bpm * BeatsPerBar;
            public float BeatSeconds => 60f / Bpm;

            public bool HasRoom(int room)
            {
                if (Rooms == null)
                    return false;
                foreach (int r in Rooms)
                    if (r == room)
                        return true;
                return false;
            }

            // Etapa do progresso (a última cujo começo já passou)
            public int StageAt(float progress)
            {
                int stage = 0;
                if (Stages == null)
                    return 0;
                for (int i = 0; i < Stages.Length; i++)
                    if (Stages[i] != null && progress >= Stages[i].From)
                        stage = i;
                return stage;
            }
        }

        public bool IsSet => !string.IsNullOrEmpty(Biome) && Chapters != null && Chapters.Length > 0;

        // Capítulo de uma sala; nulo se nenhum a lista
        public Chapter ChapterFor(int room)
        {
            if (Chapters == null)
                return null;
            foreach (Chapter chapter in Chapters)
                if (chapter != null && chapter.HasRoom(room))
                    return chapter;
            return null;
        }

        // Capítulo da exploração depois da sala 'room' (o da próxima sala; sem ele, o desta; sem nenhum, o primeiro)
        public Chapter ExploreChapter(int room)
        {
            Chapter next = ChapterFor(room + 1);
            if (next != null)
                return next;
            Chapter here = ChapterFor(room);
            if (here != null)
                return here;
            return Chapters != null && Chapters.Length > 0 && room <= 0 ? Chapters[0] : null;
        }
    }
}
