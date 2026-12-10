using UnityEngine;

namespace Icaro
{
    // Ficha de um tipo de inimigo: regras de spawn na sala e os números de combate a 1,0x na sala 1. A chance de
    // aparecer vem das tabelas de pesos do CombatBalance (SpawnTables).
    // Vida e dano são multiplicados pela escala por sala (CombatBalance); as IAs leem os valores daqui pelo EnemyStats.
    [CreateAssetMenu(menuName = "Ícaro/Inimigo", fileName = "Inimigo_")]
    public class EnemyDefinition : ScriptableObject
    {
        [Header("Spawn")]
        public GameObject Prefab;

        [Tooltip("Nome mostrado no HUD (chefes); vazio = nome da ficha")]
        public string DisplayName;

        [Tooltip("Primeira arena (1 a 20, na ordem da Via) em que pode aparecer")]
        [Min(1)] public int MinArena = 1;

        [Tooltip("Máximo deste tipo vivo ao mesmo tempo na sala (0 = sem limite)")]
        [Min(0)] public int MaxAlive;

        [Tooltip("Só nasce em pontos altos (HighSpawnPoint) válidos; sem ponto livre, não é sorteado")]
        public bool RequiresHighSpawn;

        [Tooltip("Surge em grupo: de GroupMin a GroupMax do mesmo ponto de spawn, cada um contando 1 na cota")]
        [Min(1)] public int GroupMin = 1;

        [Min(1)] public int GroupMax = 1;

        [Tooltip("Reaproveita instâncias (PrefabPool) em vez de criar e destruir; a IA do tipo precisa suportar")]
        public bool Pooled;

        // Nos biomas com entrada pela mata (CombatBalance.WalkInBiomes), surge saindo do chão em vez de chegar andando
        public virtual bool EmergesFromGround => false;

        // Tempos próprios da saída do chão (aviso e desenterrar a 1,0x; 0 = os do CombatBalance, os do Golem) e se a
        // saída é pequena (só lascas, sem o ronco do aviso, efeito e som de saída baixos)
        public virtual float EmergeWarningTime => 0f;
        public virtual float EmergeTime => 0f;
        public virtual bool EmergeSmall => false;

        [Header("Combate (a 1,0x, antes da escala por sala)")]
        [Min(1f)] public float MaxHealth = 50f;

        [Tooltip("Dano do ataque principal (contato, projétil, investida ou laser)")]
        [Min(0f)] public float Damage = 10f;

        [Tooltip("Segundos entre ataques do ataque principal")]
        [Min(0f)] public float AttackCooldown = 1f;

        [Tooltip("Velocidade do projétil a 1,0x (0 = a do prefab do projétil)")]
        [Min(0f)] public float ProjectileSpeed;

        [Header("Mira de frente (inimigos que atiram)")]
        [Tooltip("Quem atira só começa o aviso e só dispara de frente para o jogador (o sprite do aviso e do tiro só " +
                 "existe na vista de frente): giro do corpo até ele, em graus/s a 1,0x (cresce com o multiplicador)")]
        [Min(1f)] public float FaceTurnSpeed = 360f;

        [Tooltip("Diferença de ângulo (graus, no plano) em que já conta como de frente")]
        [Range(1f, 45f)] public float FaceAngle = 12f;

        [Header("Multiplicador de tempo")]
        [Tooltip("Teto do efeito do multiplicador de tempo sobre o movimento (velocidade e aceleração). 0 = igual ao " +
                 "teto geral do TimeManager. Cadência, avisos e animação seguem o multiplicador inteiro.")]
        [Min(0f)] public float MovementMultiplierCap;

        [Tooltip("Fração máxima da vida do jogador que um acerto deste inimigo pode tirar (0 = a padrão do " +
                 "CombatBalance, 20% ou 25% em chefes; 1 = sem limite)")]
        [Range(0f, 1f)] public float MaxHitFraction;

        [Tooltip("Quanto o abate deste inimigo tira do multiplicador de tempo (0 = pela vida da ficha: " +
                 "MaxHealth / TimeManager.HealthPerStep). Elites com mais vida tiram mais na mesma proporção")]
        [Min(0f)] public float TimeReduction;


        [Header("Tamanho")]
        [Tooltip("Tamanho do inimigo inteiro (sprite, colisor, NavMesh e pontos de mira), multiplicando o do prefab; " +
                 "aplicado quando ele nasce (EnemyStats). 1 = o do prefab")]
        [Min(0.1f)] public float BodyScale = 1f;

        [Header("Cronitas")]
        [Tooltip("Cronitas (moeda da run) que este inimigo solta ao morrer, antes dos bônus de sala e de elite")]
        [Min(0)] public int CronitaValue = 3;
    }
}
