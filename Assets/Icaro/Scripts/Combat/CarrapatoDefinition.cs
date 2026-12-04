using UnityEngine;

namespace Icaro
{
    // Carrapato de Cristal (sala 5 do Bosque, a Pedreira de Cristal; pedido do usuário em 2026-11-21): pequeno, rápido,
    // em bando. Corre até um veio de cristal quebrado (CrystalVein) e, grudado nele por RelightTime, o reacende; sem veio
    // apagado por perto, persegue o jogador e dá um bote curto com as pinças. Damage é o dano do bote e AttackCooldown a
    // recarga entre botes. Só surge nas salas que o pedem (QuarryObjective.ExtraEnemies), não nas tabelas.
    [CreateAssetMenu(menuName = "Ícaro/Inimigo Carrapato", fileName = "Inimigo_Carrapato")]
    public class CarrapatoDefinition : EnemyDefinition
    {
        [Header("Movimento")]
        [Tooltip("Velocidade a 1,0x (m/s)")]
        public float MoveSpeed = 6.2f;

        [Header("Veios")]
        [Tooltip("Até que distância ele vai atrás de um veio apagado (m)")]
        public float VeinSearchRadius = 70f;

        [Tooltip("Tempo grudado no veio até reacendê-lo (s a 1,0x; encurta com o multiplicador até 60%)")]
        public float RelightTime = 3f;

        [Tooltip("Quantos carrapatos no máximo vão atrás do mesmo veio")]
        [Min(1)] public int PerVein = 2;

        [Header("Bote")]
        [Tooltip("Distância ao jogador em que ele agacha para o bote")]
        public float AttackRange = 4.5f;

        [Tooltip("Aviso do bote (agacha e as lascas acendem), a 1,0x")]
        public float WindupDuration = 0.4f;

        [Tooltip("Tempo no ar do bote, a 1,0x")]
        public float LeapTime = 0.35f;

        public float LeapHeight = 1.1f;

        [Tooltip("Distância máxima do bote (m)")]
        public float LeapMaxDistance = 6f;

        [Tooltip("Raio do acerto no pouso (m)")]
        public float BiteRadius = 1.6f;
    }
}
