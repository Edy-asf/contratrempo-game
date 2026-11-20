using UnityEngine;

namespace Icaro
{
    // Ficha comum dos chefes (os campos de EnemyDefinition valem: vida, dano de contato, MaxHitFraction...). Cada
    // chefe tem a própria subclasse com os números dos ataques. Fases: abaixo de PhaseTwoAt da vida entra na fase 2 e,
    // se PhaseThreeAt > 0, abaixo dela entra na fase 3; a cada fase o intervalo entre ataques encolhe por
    // PhaseGapFactor e os padrões ficam mais densos.
    public enum BossTimeRewind
    {
        DamageSlices,
        KillsOnly,
    }

    public abstract class BossDefinition : EnemyDefinition
    {
        [Header("Chefe")]
        [Tooltip("Velocidade de deslocamento a 1,0x (m/s)")]
        public float MoveSpeed = 3.5f;

        [Tooltip("Distância que tenta manter do jogador entre os ataques")]
        public float PreferredDistance = 14f;

        [Tooltip("Segundos entre um ataque e o próximo, a 1,0x")]
        public float AttackGap = 1.6f;

        [Range(0f, 1f)] public float PhaseTwoAt = 0.5f;
        [Range(0f, 1f)] public float PhaseThreeAt;

        [Tooltip("Multiplica o intervalo entre ataques a cada fase (0,75 = 25% mais rápido)")]
        [Range(0.3f, 1f)] public float PhaseGapFactor = 0.75f;

        [Tooltip("Cor principal dos ataques")]
        public Color AttackColor = new Color(0.4f, 1f, 0.6f, 0.9f);

        [Tooltip("Efeitos compartilhados dos ataques")]
        public BossKit Kit;

        [Header("Multiplicador de tempo")]
        [Tooltip("Como o chefe baixa o multiplicador: por fatias de vida tirada (DamageSlices) ou só pelos abates " +
                 "dos inimigos que vêm com ele (KillsOnly, para chefes que invocam)")]
        public BossTimeRewind TimeRewind = BossTimeRewind.DamageSlices;

        [Tooltip("Fração da vida de cada fatia (0,1 = a cada 10% da vida tirada)")]
        [Range(0.02f, 0.5f)] public float TimeSlice = 0.1f;

        [Tooltip("Quanto cada fatia tira do multiplicador")]
        [Min(0f)] public float TimeSliceReduction = 0.15f;

        [Header("Luta (pedido do usuário em 2026-11-14, Pé-de-Musgo)")]
        [Tooltip("Sem faixas no meio do visor durante a luta (entrada, fases, atordoado); a de chefe derrotado fica")]
        public bool QuietFight;

        [Tooltip("Entrada: nasce em silêncio fora da arena e longe da vista do jogador, ruge (a tela treme) e salta " +
                 "até o meio da arena, já armando o primeiro ataque")]
        public bool LeapEntrance;

        [Tooltip("Distância além da borda do domo onde ele nasce (m)")]
        [Min(5f)] public float EntranceDistance = 35f;

        [Tooltip("Segundos escondido antes do rugido")]
        [Min(0f)] public float EntranceWait = 1.5f;

        [Tooltip("Segundos do rugido (a tela treme)")]
        [Min(0.2f)] public float EntranceRoarTime = 1.8f;

        [Tooltip("Tempo no ar do salto de entrada (s) e altura do arco (m)")]
        [Min(0.3f)] public float EntranceAirTime = 1.6f;

        [Min(1f)] public float EntranceJumpHeight = 24f;

        [Tooltip("Segundos por +1,0x na luta (0 = o do TimeManager)")]
        [Min(0f)] public float FightSecondsPerStep;

        [Tooltip("Teto do multiplicador em cada fase (x = fase 1, y = 2, z = 3; 0 = o teto geral)")]
        public Vector3 PhaseCeilings;

        [Header("Reforços")]
        [Tooltip("Inimigos que surgem junto com o chefe (sorteados por igual, com o MaxAlive de cada um). Vazio = a " +
                 "tabela normal da sala")]
        public EnemyDefinition[] Reinforcements;

        [Tooltip("Total de reforços na luta (-1 = o BossQuota do CombatBalance; 0 = sem reforços)")]
        [Min(-1)] public int ReinforcementQuota = -1;

        [Tooltip("Reforços vivos ao mesmo tempo (-1 = o BossAliveLimit do CombatBalance)")]
        [Min(-1)] public int ReinforcementAlive = -1;

        [Tooltip("Ao morrer o chefe, os reforços vivos morrem juntos e os que faltam surgir não surgem mais")]
        public bool ReinforcementsDieWithBoss = true;

        [Tooltip("Reforços sem fim enquanto o chefe vive (a cota se renova)")]
        public bool InfiniteReinforcements;

        [Tooltip("Segundos até um ponto alto voltar a receber reforço depois que o ocupante morre (0 = na hora)")]
        [Min(0f)] public float ReinforcementRespawn;

        [Header("Música (BossMusic)")]
        [Tooltip("Música adaptativa em trechos; vazia = a música do bioma continua")]
        public BossMusicTrack Music = new BossMusicTrack();

        // Teto do multiplicador na fase (0 = o geral)
        public float CeilingFor(int phase) => phase >= 3 ? PhaseCeilings.z : phase == 2 ? PhaseCeilings.y : PhaseCeilings.x;
    }
}
