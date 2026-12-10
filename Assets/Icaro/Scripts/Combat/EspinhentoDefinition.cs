using UnityEngine;

namespace Icaro
{
    // Espinhento: torre fixa num ponto alto; atira em qualquer ponto da arena com linha de visão, sem aviso de mira.
    // Damage é o dano de cada tiro de veneno, ProjectileSpeed a velocidade dele a 1,0x e AttackCooldown o intervalo
    // entre rajadas a 1,0x (encurta com o multiplicador até MinShotInterval).
    [CreateAssetMenu(menuName = "Ícaro/Inimigo Espinhento", fileName = "Inimigo_Espinhento")]
    public class EspinhentoDefinition : EnemyDefinition
    {
        [Header("Cadência")]
        [Tooltip("Intervalo mínimo entre rajadas, com qualquer multiplicador")]
        public float MinShotInterval = 1.4f;

        [Header("Rajada de veneno")]
        [Tooltip("Tiros por rajada, em leque com o do meio no jogador")]
        [Min(1)] public int ShotsPerBurst = 3;

        [Tooltip("Abertura entre os tiros do leque, em graus")]
        public float SpreadAngle = 4f;

        [Tooltip("Segundos de vida de cada tiro (o bastante para cruzar a arena)")]
        public float ProjectileLifetime = 5f;
    }
}
