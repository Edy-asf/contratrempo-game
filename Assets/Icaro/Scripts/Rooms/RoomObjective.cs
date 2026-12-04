using UnityEngine;

namespace Icaro
{
    // Objetivo próprio de uma sala (pedido do usuário em 2026-11-21: as salas 5, 6 e 7 do Bosque duram a música inteira,
    // cada uma com uma tarefa). Com um destes no mesmo objeto do RoomManager, a sala espera o jogador começar a tarefa
    // (Activated) antes de acordar o mundo e subir o domo; os inimigos surgem sem fim enquanto a tarefa corre, e quando
    // ela termina (Complete) os vivos morrem e a sala é limpa como as outras. A aba de objetivo do visor mostra StartText
    // antes de começar e Text (com Count à direita) durante.
    public abstract class RoomObjective : MonoBehaviour
    {
        // O jogador começou a tarefa (a sala só tranca depois disso)
        public abstract bool Activated { get; }

        // A tarefa acabou: a sala para de mandar inimigos e é limpa
        public abstract bool Complete { get; }

        // Texto da aba de objetivo antes de começar e durante
        public abstract string StartText { get; }
        public abstract string Text { get; }

        // Número à direita na aba (ex.: segundos que faltam); -1 = nenhum
        public virtual int Count => -1;

        // Inimigos a mais desta sala, sorteados junto com a tabela dela (ex.: o Carrapato de Cristal da Pedreira)
        public virtual CombatBalance.SpawnWeight[] ExtraEnemies => null;

        // O domo (ou a barreira) sobe assim que o jogador entra, antes de começar a tarefa, para ninguém passar direto
        // (a ampulheta da sala 6 do Bosque); o mundo continua congelado até Activated
        public virtual bool LockOnEnter => false;

        // Estilo do domo desta sala: null = o de hexágonos; "Areia" = a barreira de areia (material Domo/Domo_Areia)
        public virtual string DomeStyle => null;

        // A luta começou (inimigos surgindo, multiplicador crescendo)
        public virtual void OnCombatBegin() { }
    }
}
