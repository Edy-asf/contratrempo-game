using UnityEngine;

namespace Icaro
{
    // Golem: lento, grande, laser com mira e pancada no chão. Damage é o dano do feixe e AttackCooldown a recarga
    // do laser.
    [CreateAssetMenu(menuName = "Ícaro/Inimigo Golem", fileName = "Inimigo_Golem")]
    public class GolemDefinition : EnemyDefinition
    {
        [Header("Entrada")]
        [Tooltip("Nos biomas com entrada pela mata, surge do chão se desenterrando (rachaduras, depois sai) em vez de " +
                 "chegar andando; tempos no CombatBalance (EmergeWarning, EmergeDuration)")]
        public bool EmergeFromGround = true;

        public override bool EmergesFromGround => EmergeFromGround;

        [Header("Laser")]
        public float LaserRange = 45f;

        [Tooltip("Tempo mirando (linha fina acompanhando o jogador) a 1,0x")]
        public float AimDuration = 2f;

        [Tooltip("Tempo com a mira travada antes do disparo, a 1,0x")]
        public float LockDuration = 0.4f;

        [Tooltip("Tiros por rajada de laser (1 = um tiro só). Na rajada, cada tiro depois do primeiro mira de novo " +
                 "acompanhando o jogador e trava antes de sair; a recarga (AttackCooldown) só conta depois do último")]
        [Min(1)] public int LaserBurst = 1;

        [Tooltip("Segundos de um disparo ao próximo dentro da rajada, a 1,0x (encurta com o multiplicador como os " +
                 "avisos): o feixe some, a linha volta a seguir o jogador e trava (LockDuration) no fim")]
        public float LaserBurstInterval = 2f;

        [Tooltip("Raio do feixe para acertar o jogador")]
        public float BeamRadius = 0.45f;

        [Tooltip("Raio e dano da explosão no ponto de impacto")]
        public float ExplosionRadius = 3f;

        public float ExplosionDamage = 15f;

        [Header("Pancada no chão")]
        [Tooltip("Distância do jogador que dispara a pancada")]
        public float SlamTriggerRange = 5f;

        [Tooltip("Raio do dano em área")]
        public float SlamRadius = 6.5f;

        public float SlamDamage = 30f;

        [Tooltip("Duração do aviso da pancada a 1,0x")]
        public float SlamWarning = 0.9f;

        public float SlamCooldown = 3f;

        [Header("Chuva de cristais (Golem Ancião)")]
        [Tooltip("Golpe próprio do Golem Ancião: bate o punho no chão e uma fileira de agulhas de cristal brota em linha " +
                 "até onde o jogador estava (aviso: a trilha acende no chão)")]
        public bool CrystalLine;

        [Tooltip("Dano de uma fileira (um acerto por fileira; escala pela sala)")]
        public float CrystalDamage = 35f;

        [Tooltip("Distância ao jogador em que ele usa o golpe: de... até... (m)")]
        public float CrystalMinRange = 6f;

        public float CrystalMaxRange = 32f;

        [Tooltip("Erguer o punho (a 1,0x, encurta com o multiplicador)")]
        public float CrystalWindup = 0.7f;

        [Tooltip("Tempo da trilha acesa no chão antes das agulhas romperem, a 1,0x")]
        public float CrystalWarning = 0.6f;

        [Tooltip("Raio de acerto de cada agulha, distância entre elas e velocidade da fileira (m, m, m/s)")]
        public float CrystalRadius = 1.3f;

        public float CrystalSpacing = 1.6f;
        public float CrystalSpeed = 24f;

        [Tooltip("Quanto a fileira passa além do jogador (m)")]
        public float CrystalOvershoot = 6f;

        public float CrystalCooldown = 6f;

        [Header("Movimento")]
        [Tooltip("Distância que ele tenta manter do jogador")]
        public float PreferredDistance = 18f;
    }
}
