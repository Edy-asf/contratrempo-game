using System.Collections.Generic;
using UnityEngine;

namespace Icaro
{
    // O que o Retorno de Kairós (TimeRewind) precisa de quem controla a luta: a sala (RoomManager) ou, fora de uma
    // sala, os planos de gameplay do trailer (TrailerPlay, pelo TimeRewind.ExtraArena)
    public interface IRewindArena
    {
        bool Fighting { get; }
        IReadOnlyList<GameObject> AliveEnemies { get; }
        GameObject BossObject { get; }
        GameObject RewindRevive(EnemyDefinition definition, EliteModifier elite, Vector3 position, Quaternion rotation,
            float health);
        void RewindUnspawn(GameObject enemy);
    }
}
