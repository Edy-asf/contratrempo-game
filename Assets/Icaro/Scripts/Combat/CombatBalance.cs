using System;
using UnityEngine;

namespace Icaro
{
    // Balanceamento do combate: cota de inimigos por sala, composição (pesos por faixa de salas), escala dos inimigos
    // por sala, justiça e jogador.
    // Cada sala de combate tem uma cota total de inimigos e um limite de vivos ao mesmo tempo, que crescem pelo
    // índice global da sala (1 a 20, sem zerar entre biomas). Enquanto houver vaga e cota, surge o próximo
    // inimigo, sorteado pelos pesos da faixa de salas (SpawnTables) entre os tipos que ainda não atingiram o
    // próprio MaxAlive.
    [CreateAssetMenu(menuName = "Ícaro/Balanceamento de combate", fileName = "CombatBalance")]
    public class CombatBalance : ScriptableObject
    {
        [Serializable]
        public class SpawnWeight
        {
            public EnemyDefinition Enemy;
            [Min(0f)] public float Weight = 1f;
        }

        // Pesos de sorteio de uma faixa de salas (ex.: "Bosque 1-3"); a primeira faixa que contém a sala vale
        [Serializable]
        public class SpawnTable
        {
            public string Name = "Faixa";
            [Min(1)] public int FromRoom = 1;
            [Min(1)] public int ToRoom = 20;
            public SpawnWeight[] Weights;
        }

        [Header("Cota de inimigos por sala (índice global 1 a 20)")]
        [Tooltip("Inimigos que surgem ao todo na sala 1")]
        [Min(0f)] public float QuotaBase = 12f;

        [Tooltip("Inimigos a mais na cota a cada sala seguinte")]
        [Min(0f)] public float QuotaPerRoom = 2.5f;

        [Tooltip("Limite de inimigos vivos ao mesmo tempo na sala 1")]
        [Min(1f)] public float AliveBase = 4f;

        [Tooltip("Vivos ao mesmo tempo a mais a cada sala seguinte")]
        [Min(0f)] public float AlivePerRoom = 0.4f;

        [Header("Vivos ao mesmo tempo pelo tamanho da sala")]
        [Tooltip("Ajusta o limite de vivos pela área de chão andável da arena (NavMesh dentro do domo)")]
        public bool AliveByRoomSize = true;

        [Tooltip("Área (m²) em que o limite de vivos fica igual ao da fórmula por sala")]
        [Min(100f)] public float ReferenceArea = 1500f;

        [Tooltip("Quanto o tamanho pesa: 1 = proporcional à área, 0,5 = pela raiz (o dobro da área dá 1,41x)")]
        [Range(0.1f, 1f)] public float AreaExponent = 0.5f;

        [Tooltip("Fator do tamanho entre estes limites (menor e maior)")]
        public Vector2 AreaFactorRange = new Vector2(0.5f, 3f);

        [Tooltip("Mínimo de vivos ao mesmo tempo em qualquer sala de combate")]
        [Min(1)] public int AliveMin = 3;

        [Tooltip("Teto absoluto de inimigos vivos ao mesmo tempo (desempenho)")]
        [Min(1)] public int AliveCeiling = 20;

        [Tooltip("Multiplica a cota, o limite de vivos e o MaxAlive de cada tipo (o teto absoluto continua valendo)")]
        [Min(0.1f)] public float EnemyCountMultiplier = 1f;

        [Tooltip("Segundos entre um inimigo começar a surgir e o próximo (sorteado entre mínimo e máximo)")]
        [Min(0f)] public float SpawnIntervalMin = 0.5f;

        [Min(0f)] public float SpawnIntervalMax = 1f;

        [Tooltip("Segundos entre trancar as portas e o primeiro inimigo surgir")]
        [Min(0f)] public float FirstSpawnDelay = 2f;

        [Header("Salas de chefe")]
        [Tooltip("Reforços que surgem junto com o chefe (antes do EnemyCountMultiplier)")]
        [Min(0)] public int BossQuota = 8;

        [Tooltip("Reforços vivos ao mesmo tempo na sala do chefe (antes do EnemyCountMultiplier)")]
        [Min(1)] public int BossAliveLimit = 3;

        [Header("Composição (pesos por bioma e faixa de salas)")]
        public SpawnTable[] SpawnTables;

        [Header("Spawn")]
        [Tooltip("Aviso no ponto antes do inimigo aparecer, a 1,0x (encurta com o multiplicador até 60%)")]
        public float SpawnWarningDuration = 1f;

        [Tooltip("Distância mínima entre o ponto de spawn e o jogador")]
        public float MinSpawnDistance = 14f;

        [Tooltip("Deslocamento aleatório em volta do ponto de spawn, para inimigos não nascerem empilhados")]
        public float SpawnJitter = 2.5f;

        public GameObject SpawnWarningPrefab;

        [Header("Entrada pela mata (inimigos chegam de fora do domo)")]
        [Tooltip("Biomas em que os inimigos surgem fora do domo e chegam andando (0 Bosque, 1 Arquipélago...). " +
                 "O Golem sai do chão e a Flor-canhão continua no poleiro")]
        public int[] WalkInBiomes = { 0 };

        [Tooltip("Distância fora da borda do domo onde eles surgem (m, mínimo e máximo)")]
        public Vector2 WalkInDistance = new Vector2(12f, 24f);

        [Tooltip("Quanto para dentro da borda vão antes de começar a lutar (m)")]
        public float WalkInInside = 5f;

        [Tooltip("Velocidade da chegada em relação à de andar do inimigo (já com o multiplicador)")]
        public float WalkInSpeedFactor = 1.3f;

        [Tooltip("Velocidade da chegada dos voadores (Mariposa), m/s a 1,0x")]
        public float WalkInFlyerSpeed = 8f;

        [Tooltip("Ângulo mínimo entre dois pontos de chegada seguidos (graus), para virem de lados diferentes")]
        public float WalkInSpread = 50f;

        [Tooltip("Tempo máximo da chegada (s); passou disso, entra direto")]
        public float WalkInTimeout = 15f;

        [Tooltip("Golem saindo do chão: aviso das rachaduras e o tempo de se desenterrar (s a 1,0x; encurtam com o " +
                 "multiplicador até 60%)")]
        public float EmergeWarning = 1.2f;

        public float EmergeDuration = 2.4f;

        [Tooltip("Flor-canhão nos biomas com entrada pela mata: a pedra do poleiro racha (aviso, segundos a 1,0x; encurta com o multiplicador até 60%)")]
        [Min(0.1f)] public float PlantEmergeWarning = 0.8f;

        [Tooltip("Quanto a Flor-canhão leva para brotar da pedra e abrir (segundos a 1,0x; encurta como o aviso)")]
        [Min(0.1f)] public float PlantEmergeDuration = 1.4f;

        [Header("Escala dos inimigos por sala (índice global 1 a 20)")]
        [Tooltip("Multiplicador da vida por sala (x = sala). Inicial: 1 + 0,07 x (sala - 1), cerca de x2,3 na sala 20")]
        public AnimationCurve HealthByRoom = LinearByRoom(0.07f);

        [Tooltip("Multiplicador do dano por sala (x = sala). Inicial: 1 + 0,035 x (sala - 1), cerca de x1,7 na sala 20")]
        public AnimationCurve DamageByRoom = LinearByRoom(0.035f);

        [Tooltip("Multiplicador da sucata dropada por sala, proporcional à vida extra (para o sistema de sucata)")]
        public AnimationCurve ScrapByRoom = LinearByRoom(0.07f);

        [Tooltip("Vida extra dos chefes sobre a escala por sala (1,25 = +25%)")]
        public float BossRoomHealthBonus = 1.25f;

        [Header("Chefes")]
        [Tooltip("Chefe de cada bioma (0 Bosque, 1 Charco, 2 Ruínas, 3 Cratera); a sala de chefe usa o do bioma dela")]
        public EnemyDefinition[] Bosses = new EnemyDefinition[4];

        [Tooltip("Efeitos dos ataques dos chefes (também usados pelas explosões dos elites)")]
        public BossKit Kit;

        [Tooltip("Vida do chefe = vida da ficha x sala x este valor x BossRoomHealthBonus (os chefes têm ficha própria)")]
        public float BossHealthMultiplier = 1f;

        public float BossDamageMultiplier = 1f;

        [Tooltip("Escala extra do modelo do chefe (o prefab já tem o tamanho dele)")]
        public float BossScale = 1f;

        [Header("Salas com objetivo (Bosque)")]
        [Tooltip("Pedreira de Cristal: dano da explosão de um veio quebrado a tiros nos inimigos em volta (a 1,0x, " +
                 "antes da escala por sala; não fere o jogador)")]
        public float VeinBlastDamage = 160f;

        [Tooltip("Raio da explosão de um veio (m); outro veio aceso dentro dele estoura em cadeia")]
        public float VeinBlastRadius = 6.5f;

        [Tooltip("Atraso entre um veio e o próximo na reação em cadeia (s)")]
        public float VeinChainDelay = 0.18f;

        [Tooltip("Elevador de Cristal: sem uso desde 2026-12-09 (o Golem Ancião sai depois do paredão de cristal, " +
                 "com o elevador já no alto)")]
        [Range(0f, 1f)] public float MiniBossAt = 0.5f;

        [Tooltip("Elevador de Cristal: segundos de luta até a plataforma chegar ao alto (2026-12-09; antes seguia a " +
                 "música da sala)")]
        public float LiftWaitTime = 90f;

        [Tooltip("Elevador de Cristal: dano do paredão de cristal que rompe na frente da ponte e joga o jogador para " +
                 "trás (fixo, sem a escala da sala; 10 desde 2026-12-10)")]
        public float LiftWallDamage = 10f;

        [Tooltip("Elevador de Cristal: velocidade para trás e para cima do arremesso do paredão (m/s); forte o bastante " +
                 "para tirar o jogador de cima da linha do paredão")]
        public Vector2 LiftWallKnockback = new Vector2(17f, 9f);

        [Tooltip("Elevador de Cristal: largura do paredão (m)")]
        public float LiftWallWidth = 20f;

        [Tooltip("Elevador de Cristal: tamanho do paredão (altura e agulhas) em relação ao de 2026-12-09 (7 m de altura)")]
        public float LiftWallScale = 1.6f;

        [Tooltip("Elevador de Cristal: quanto o jogador passa da linha do paredão (m) antes de ele romper debaixo dele")]
        public float LiftWallPass = 1f;

        [Tooltip("Elevador de Cristal: máximo de inimigos vivos ao mesmo tempo com o Golem Ancião vivo (sem contar ele)")]
        [Min(1)] public int GolemAliveLimit = 3;

        [Tooltip("Mini-chefe (Golem Ancião): a cada esta fração da vida tirada, o tempo volta como num abate (a mesma " +
                 "fração do abate inteiro, com o fator x1,25/x2); 0 = só na morte, como um inimigo comum")]
        [Range(0f, 0.5f)] public float MiniBossTimeSlice = 0.05f;

        [Tooltip("Elevador de Cristal: segundos caído no chão depois do arremesso, antes de levantar")]
        public float LiftWallDownTime = 1.1f;

        [Tooltip("Tamanho do Golem Ancião em relação ao Golem comum")]
        public float MiniBossScale = 1.6f;

        [Header("Elites")]
        [Tooltip("Material aditivo do anel e do losango dos elites")]
        public Material EliteMaterial;

        [Tooltip("Chance (0 a 1) de um inimigo comum surgir elite, por sala (x = sala)")]
        public AnimationCurve EliteChanceByRoom = new AnimationCurve(new Keyframe(1f, 0f), new Keyframe(3f, 0f),
            new Keyframe(4f, 0.04f), new Keyframe(20f, 0.15f));

        [Tooltip("Blindado: multiplica a vida e o tamanho")]
        public float EliteArmoredHealth = 2.5f;
        public float EliteArmoredScale = 1.2f;

        [Tooltip("Veloz: multiplica o movimento (por cima do multiplicador de tempo)")]
        public float EliteSwiftSpeed = 1.5f;

        [Tooltip("Veloz: vida extra")]
        public float EliteSwiftHealth = 1.4f;

        [Tooltip("Explosivo: ao morrer, explode depois do aviso, acertando o jogador no raio")]
        public float EliteBlastRadius = 5f;
        public float EliteBlastDamage = 30f;
        public float EliteBlastWarning = 1.2f;
        public float EliteBlastHealth = 1.6f;

        public float EliteChance(int room) => EliteChanceByRoom != null && EliteChanceByRoom.length > 0
            ? Mathf.Clamp01(EliteChanceByRoom.Evaluate(room))
            : 0f;

        // Chefe da sala de chefe do bioma (null sem um)
        public EnemyDefinition BossFor(int biome) =>
            Bosses != null && biome >= 0 && biome < Bosses.Length ? Bosses[biome] : null;

        [Header("Loja")]
        [Tooltip("Cronitas e lojas (preços, o que vendem, cristais)")]
        public ShopSettings Shop;

        [Header("Itens")]
        [Tooltip("Catálogo dos itens oferecidos ao limpar cada sala")]
        public ItemCatalog Items;

        [Header("Jogador")]
        [Tooltip("Vida máxima do Ícaro (o Player do Microgame tem 100)")]
        public float PlayerMaxHealth = 125f;

        [Tooltip("Velocidade de movimento do Ícaro em relação ao Player do Microgame (andar, correr, agachado, no ar e o deslize, que segue a corrida; o dash e o pulo não mudam). 0,7 = 30% mais lento (pedido do usuário em 2026-11-14)")]
        [Range(0.3f, 1.5f)] public float PlayerSpeedMultiplier = 0.7f;

        [Tooltip("Altura do Ícaro em pé, em metros (a cápsula do PlayerCharacterController; o Player do Microgame tem 1,8)")]
        [Min(1f)] public float PlayerHeight = 2f;

        [Tooltip("Altura dos olhos (câmera) em pé, em metros (o Player do Microgame tinha 1,44: 80% de 1,8); agachado, a " +
                 "mesma proporção")]
        [Min(0.5f)] public float PlayerEyeHeight = 1.8f;

        [Tooltip("Vida que o Ícaro regenera por segundo, sempre (os inimigos não deixam cura); o Soro de Biomassa soma")]
        [Min(0f)] public float PlayerBaseRegen = 1f;

        [Tooltip("Chance de cada tiro do jogador ser crítico (0 a 1)")]
        [Range(0f, 1f)] public float PlayerCritChance = 0.1f;

        [Tooltip("Multiplicador de dano do crítico")]
        public float PlayerCritMultiplier = 2f;

        [Tooltip("Multiplicador do dano dos tiros do jogador (antes do crítico). 1: o dano das fichas das armas já é o final")]
        [Min(0f)] public float PlayerDamageMultiplier = 1f;

        [Tooltip("Música do jogo (faixa por bioma e camadas dinâmicas)")]
        public MusicSettings Music;

        [Tooltip("Assistência de mira do jogador (zona, alcance, giro, intensidade)")]
        public AimAssistSettings AimAssist;

        [Header("Orbe do tempo")]
        [Tooltip("Inimigos marcados, orbes do chefe, redução pela precisão e o ritmo do anel que fecha")]
        public TimeOrbSettings TimeOrbs = new TimeOrbSettings();

        [Header("Dash do Ícaro")]
        [Tooltip("Distância do dash, em metros")]
        [Min(0f)] public float DashDistance = 7f;

        [Tooltip("Duração do dash, em segundos (a velocidade é distância / duração)")]
        [Min(0.01f)] public float DashDuration = 0.18f;

        [Tooltip("Segundos para recarregar uma carga de dash")]
        [Min(0f)] public float DashCooldown = 2.5f;

        [Tooltip("Cargas de dash sem itens")]
        [Min(1)] public int DashCharges = 1;

        [Tooltip("Invulnerável durante o dash")]
        public bool DashInvulnerable = true;

        [Header("Pulo e deslize")]
        [Tooltip("Força do pulo (o Microgame tem 9, ~2 m com a gravidade de 20; 9,8 dá ~2,4 m)")]
        [Min(0f)] public float PlayerJumpForce = 9.8f;

        [Tooltip("Velocidade de entrada do deslize em relação à corrida (no mínimo; entrando mais rápido, fica a de entrada)")]
        [Min(1f)] public float SlideSpeedBoost = 1.3f;

        [Tooltip("Segundos para o deslize sair da velocidade de corrida e cair até a de andar agachado (no plano)")]
        [Min(0.1f)] public float SlideDuration = 1.4f;

        [Tooltip("Quanto a ladeira acelera (descendo) ou freia (subindo) o deslize: fração da gravidade ao longo do chão")]
        [Min(0f)] public float SlideSlopeGravity = 1f;

        [Tooltip("Graus por segundo que o jogador consegue virar a direção do deslize")]
        [Min(0f)] public float SlideSteer = 70f;

        [Tooltip("Segundos entre o fim de um deslize e o começo do próximo")]
        [Min(0f)] public float SlideCooldown = 0.35f;

        [Tooltip("Velocidade mínima (fração da velocidade em solo, sem correr) para começar a deslizar")]
        [Range(0f, 2f)] public float SlideMinSpeedRatio = 0.75f;

        [Tooltip("Velocidade somada ao cair deslizando logo depois de pular de um deslize (encadear), em m/s")]
        [Min(0f)] public float SlideChainBonus = 1.5f;

        [Tooltip("Segundos depois de pousar em que o encadeamento ainda vale (C apertado nesse tempo)")]
        [Min(0f)] public float SlideChainWindow = 0.5f;

        [Tooltip("Teto da velocidade do deslize e do impulso no ar, em relação à corrida")]
        [Min(1f)] public float SlideSpeedCapRatio = 1.6f;

        [Header("Justiça")]
        [Tooltip("Fração máxima da vida máxima do jogador que um golpe ou projétil comum tira de uma vez (1 = sem " +
                 "limite; desde 2026-11-25, pedido do usuário, o dano dos inimigos escala normalmente)")]
        [Range(0.01f, 1f)] public float MaxHitFraction = 1f;

        [Tooltip("Mesmo limite para ataques pesados: laser do Golem e chefes (1 = sem limite)")]
        [Range(0.01f, 1f)] public float HeavyMaxHitFraction = 1f;

        [Tooltip("Segundos de invulnerabilidade do jogador depois de levar dano (dano contínuo ignora)")]
        [Min(0f)] public float HitInvulnerability = 0.3f;

        // Curva reta de 1,0 na sala 1 até 1 + perRoom x 19 na sala 20 (depois disso fica constante)
        static AnimationCurve LinearByRoom(float perRoom) => AnimationCurve.Linear(1f, 1f, 20f, 1f + perRoom * 19f);

        public float RoomHealthMultiplier(int room, bool boss) =>
            Evaluate(HealthByRoom, room) * (boss ? BossHealthMultiplier * BossRoomHealthBonus : 1f);

        public float RoomDamageMultiplier(int room, bool boss) =>
            Evaluate(DamageByRoom, room) * (boss ? BossDamageMultiplier : 1f);

        public float RoomScrapMultiplier(int room) => Evaluate(ScrapByRoom, room);

        static float Evaluate(AnimationCurve curve, int room) =>
            curve != null && curve.length > 0 ? Mathf.Max(0f, curve.Evaluate(room)) : 1f;

        // Cota total da sala (sem o chefe)
        public int QuotaFor(int room, bool bossRoom)
        {
            float quota = bossRoom ? BossQuota : QuotaBase + QuotaPerRoom * (Mathf.Max(1, room) - 1);
            return Mathf.Max(0, Mathf.RoundToInt(quota * EnemyCountMultiplier));
        }

        // Limite de vivos ao mesmo tempo (sem o chefe), com o teto absoluto
        // area: chão andável da arena em m² (ArenaFloor); 0 = sem medida (só a fórmula por sala). Nas salas de chefe
        // o tamanho não conta.
        public int AliveLimitFor(int room, bool bossRoom, float area = 0f)
        {
            if (bossRoom)
                return Mathf.Clamp(Mathf.RoundToInt(BossAliveLimit * EnemyCountMultiplier), 1, AliveCeiling);
            float alive = (AliveBase + AlivePerRoom * (Mathf.Max(1, room) - 1)) * AreaFactor(area);
            return Mathf.Clamp(Mathf.RoundToInt(alive * EnemyCountMultiplier), Mathf.Min(AliveMin, AliveCeiling),
                AliveCeiling);
        }

        // Fator do tamanho da sala sobre o limite de vivos (1 sem medida ou com AliveByRoomSize desligado)
        public float AreaFactor(float area)
        {
            if (!AliveByRoomSize || area <= 0f)
                return 1f;
            float factor = Mathf.Pow(area / Mathf.Max(1f, ReferenceArea), AreaExponent);
            return Mathf.Clamp(factor, AreaFactorRange.x, Mathf.Max(AreaFactorRange.x, AreaFactorRange.y));
        }

        // Limite de vivos de um tipo, já com o EnemyCountMultiplier (0 = sem limite)
        public int TypeAliveCap(EnemyDefinition enemy) =>
            enemy.MaxAlive > 0 ? Mathf.Max(1, Mathf.RoundToInt(enemy.MaxAlive * EnemyCountMultiplier)) : 0;

        public float NextSpawnInterval() =>
            UnityEngine.Random.Range(SpawnIntervalMin, Mathf.Max(SpawnIntervalMin, SpawnIntervalMax));

        // Tabela de pesos da sala: a primeira faixa que a contém (ou a última, se nenhuma)
        public SpawnTable TableFor(int room)
        {
            if (SpawnTables == null || SpawnTables.Length == 0)
                return null;
            foreach (SpawnTable table in SpawnTables)
            {
                if (table != null && room >= table.FromRoom && room <= table.ToRoom)
                    return table;
            }

            return SpawnTables[SpawnTables.Length - 1];
        }
    }
}
