using System;
using System.Collections;
using UnityEngine;

namespace Icaro
{
    // Um plano do trailer (lista em TrailerShots): a cena, a âncora (objeto da cena achado pelo nome; vazio = mundo), a
    // duração e a câmera indo de From até To com aceleração e freada suaves. Sem sobrevoos (pedido do usuário em
    // 2026-12-07): só pontos escolhidos, câmera parada ou com movimento curto e lento.
    public class TrailerShot
    {
        public string Id;
        public string Title;
        public string Scene;
        public string Anchor;
        public float Duration = 6f;
        public float Warmup = 2.5f;     // segundos de jogo rodando antes do primeiro quadro (sprites, céu, partículas)
        public TrailerKey From;
        public TrailerKey To;

        // Plano de gameplay: o roteiro do jogador (TrailerPlay). A câmera é a do jogador, com a arma; a gravação começa
        // quando o roteiro chama StartRecording e dura Duration segundos.
        public Func<TrailerPlay, IEnumerator> Play;

        // Abertura: grava a abertura completa do jogo (a queda da cápsula, o terminal e o despertar, IntroSequence) com
        // a interface por cima; com Play, o roteiro começa quando a abertura termina (olhar a cápsula etc.)
        public bool Opening;

        // Com Opening: grava a tela de título (o eclipse e o nome CONTRATEMPO, sem o "pressione") no lugar da abertura
        public bool TitleScreen;

        // Gameplay com as salas de verdade (o jogador entra, o domo sobe, os inimigos e o chefe surgem como no jogo)
        public bool LiveRooms;

        // Com o visor do capacete (vida, multiplicador, barra do chefe)
        public bool ShowHud;

        public TrailerKey At(float t)
        {
            t = Mathf.Clamp01(t);
            return TrailerKey.Lerp(From, To, t * t * (3f - 2f * t));
        }
    }
}
