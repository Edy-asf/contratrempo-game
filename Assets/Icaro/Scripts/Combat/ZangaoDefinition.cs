using UnityEngine;

namespace Icaro
{
    // Zangão: inseto voador pequeno que atira, com vida mínima, em grupos. Damage é o dano de cada projétil e
    // ProjectileSpeed a velocidade dele a 1,0x; MaxAlive, GroupMin/GroupMax e Pooled vêm da ficha base.
    [CreateAssetMenu(menuName = "Ícaro/Inimigo Zangão", fileName = "Inimigo_Zangao")]
    public class ZangaoDefinition : EnemyDefinition
    {
        [Header("Voo (a 1,0x)")]
        [Tooltip("Velocidade máxima de voo, em m/s (para chegar à órbita ou voltar a ela)")]
        public float FlySpeed = 5f;

        [Tooltip("Quão rápido muda de direção (m/s²); baixo deixa o voo pesado e fácil de acompanhar")]
        public float Acceleration = 6f;

        [Tooltip("Altura acima do chão (mínima e máxima)")]
        public float HeightMin = 3f;
        public float HeightMax = 6f;

        [Tooltip("Distância horizontal até o jogador em que circula (mínima e máxima). Longe, ele se aproxima até essa " +
                 "faixa; nunca vem encostar como os inimigos corpo a corpo")]
        public float OrbitMin = 18f;
        public float OrbitMax = 24f;

        [Tooltip("Velocidade com que contorna o jogador, em m/s (sempre no mesmo sentido até a próxima virada)")]
        public float OrbitSpeed = 3.5f;

        [Tooltip("Segundos entre viradas (mínimo e máximo): a cada uma pode inverter o sentido da volta e escolhe " +
                 "outra distância e altura, para onde desliza devagar")]
        public float TurnIntervalMin = 5f;
        public float TurnIntervalMax = 9f;

        [Tooltip("Chance de inverter o sentido da volta a cada virada")]
        [Range(0f, 1f)] public float ReverseChance = 0.4f;

        [Tooltip("Velocidade com que a distância e a altura mudam até as novas, em m/s")]
        public float DriftSpeed = 1.5f;

        [Tooltip("Fração da velocidade que sobra enquanto carrega o tiro (quase parada no ar: a janela para acertá-la)")]
        [Range(0f, 1f)] public float HoverFactor = 0.1f;

        [Tooltip("Segundos que continua pairando depois do tiro, a 1,0x")]
        public float HoverAfterShot = 0.5f;

        [Tooltip("Balanço suave somado ao voo, em m/s")]
        public float NoiseStrength = 0.4f;

        [Tooltip("Distância à frente em que procura parede ou obstáculo para desviar")]
        public float AvoidDistance = 3f;

        [Tooltip("Distância mínima desejada entre Zangões")]
        public float SeparationRadius = 2.5f;

        [Header("Tiro")]
        [Tooltip("Alcance do tiro, com linha de visão")]
        public float AttackRange = 40f;

        [Tooltip("Segundos entre tiros a 1,0x (mínimo e máximo)")]
        public float ShotIntervalMin = 2f;
        public float ShotIntervalMax = 3f;

        [Tooltip("Brilho de aviso no ferrão antes do tiro, a 1,0x (nunca abaixo de 60%)")]
        public float MuzzleWarning = 0.3f;

        [Tooltip("Zangões que podem estar atirando (aviso + tiro) ao mesmo tempo; os outros esperam circulando")]
        [Min(1)] public int MaxShooters = 4;

        [Tooltip("Segundos de vida do projétil")]
        public float ProjectileLifetime = 2.5f;
    }
}
