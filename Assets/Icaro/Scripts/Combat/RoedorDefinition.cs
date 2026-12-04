using UnityEngine;

namespace Icaro
{
    // Roedor de Cristal (pedido do usuário em 2026-11-23; desde 2026-11-25 na Pedreira de Cristal, sala 5, só como
    // caçador): toupeira baixa e gorda de garras de cavar, com cristais lilás nas costas. Sai do chão, persegue o
    // jogador e dá uma patada curta com as garras. Só surge nas salas que o pedem (QuarryObjective.ExtraEnemies), não
    // nas tabelas.
    [CreateAssetMenu(menuName = "Ícaro/Inimigo Roedor", fileName = "Inimigo_Roedor")]
    public class RoedorDefinition : EnemyDefinition
    {
        [Header("Entrada")]
        [Tooltip("Nos biomas com entrada pela mata, sai do chão em vez de chegar andando")]
        public bool EmergeFromGround = true;

        [Tooltip("Aviso no chão antes de sair (s a 1,0x; encurta com o multiplicador até 60%)")]
        [Min(0.1f)] public float EmergeWarning = 0.7f;

        [Tooltip("Tempo se desenterrando (s a 1,0x; o clipe Emerge do sprite acompanha)")]
        [Min(0.1f)] public float EmergeDuration = 1.1f;

        public override bool EmergesFromGround => EmergeFromGround;
        public override float EmergeWarningTime => EmergeWarning;
        public override float EmergeTime => EmergeDuration;
        public override bool EmergeSmall => true;

        [Header("Movimento")]
        [Tooltip("Velocidade a 1,0x (m/s)")]
        public float MoveSpeed = 5.2f;

        [Header("Patada")]
        [Tooltip("Distância ao jogador em que ele para e dá a patada")]
        public float AttackRange = 2.4f;

        [Tooltip("Aviso da patada (ergue as garras), a 1,0x")]
        public float WindupDuration = 0.45f;

        [Tooltip("Duração da patada, a 1,0x")]
        public float SwipeDuration = 0.25f;

        [Tooltip("Alcance do acerto da patada (m)")]
        public float SwipeRadius = 2.6f;
    }
}
