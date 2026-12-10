using UnityEngine;

namespace Icaro
{
    // Tiro ou ataque inimigo que o soco pode rebater (PlayerMelee). Quem implementa se registra no ParryRegistry ao
    // ligar e sai ao desligar; no parry, some do jogo (volta ao pool) e o PlayerMelee lança um ParriedShot no lugar.
    public interface IParryable
    {
        // Onde está agora (no mundo)
        Vector3 ParryPosition { get; }

        // Ainda voando e perigoso (não rebater o que já explodiu ou está saindo)
        bool CanBeParried { get; }

        // Foi rebatido: some sem causar dano nem explodir
        void OnParried();
    }
}
