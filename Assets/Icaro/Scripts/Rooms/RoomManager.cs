using System;
using System.Collections;
using System.Collections.Generic;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace Icaro
{
    // Sala de combate: quando o jogador entra no trigger, o domo de energia (ArenaDome) sela a arena e os inimigos
    // começam a surgir de forma
    // contínua. A sala tem uma cota total e um limite de vivos ao mesmo tempo, que crescem pelo índice global da
    // sala (CombatBalance.QuotaFor e AliveLimitFor): enquanto houver vaga e cota, surge o próximo (sorteado pelo
    // SpawnDirector), a cada 0,5 a 1 s. Quando um morre, outro pode entrar no lugar. A sala termina quando toda a
    // cota surgiu e todos morreram; então o jogador escolhe 2 itens entre 4 e o domo se estilhaça. Os portões das
    // cenas geradas (Doors) ficam desligados. Uma sala limpa não
    // reativa. Cada inimigo surge num ponto de spawn longe do jogador, depois de um aviso de 1 s; o Espinhento só em
    // pontos altos válidos. Na sala do chefe, o chefe entra primeiro pelo ponto BossPoint, com uma cota pequena de
    // reforços. Vida e dano dos inimigos crescem pelo índice da sala (ArenaNumber).
    [RequireComponent(typeof(Collider))]
    public class RoomManager : MonoBehaviour, IRewindArena
    {
        public enum RoomState
        {
            Idle,
            Active,
            Cleared,
        }

        // Sala em combate agora (para o HUD); null fora de combate
        public static RoomManager Active { get; private set; }

        [Tooltip("Nome mostrado nas mensagens do HUD")]
        public string RoomName = "Sala";

        public RoomDoor[] Doors;

        [Header("Combate")]
        [Tooltip("Balanceamento do combate (cota, composição, escala por sala)")]
        public CombatBalance Balance;

        [Tooltip("0 Bosque, 1 Charco, 2 Ruínas, 3 Cratera")]
        public int BiomeIndex;

        [Tooltip("Índice global da sala na Via (1 a 20): define cota, limite de vivos, composição e escala")]
        public int ArenaNumber = 1;

        [Tooltip("Posição da arena no bioma (0 = primeira) e quantas arenas o bioma tem")]
        public int ArenaInBiome;

        public int ArenasInBiome = 1;

        public bool IsBoss;

        [Tooltip("Chefe que entra no começo da sala (opcional; o do bioma no CombatBalance.Bosses tem prioridade). " +
                 "Sem chefe, a sala usa a cota normal")]
        public EnemyDefinition BossEnemy;

        public Transform BossPoint;

        [Tooltip("Onde surge a loja depois do chefe (vazio = o meio da sala)")]
        public Transform RewardPoint;

        [Tooltip("Pontos de spawn da arena (longe da entrada e fora da visão inicial)")]
        public Transform[] SpawnPoints;

        [Tooltip("Pontos altos e visíveis, exclusivos de quem exige ponto alto (Espinhento)")]
        public HighSpawnPoint[] HighSpawnPoints;

        public RoomState State { get; private set; } = RoomState.Idle;

        // Objetivo próprio da sala (RoomObjective no mesmo objeto; ex.: o elevador de carga da sala 7 do Bosque)
        public RoomObjective Objective => m_Objective;

        // A sala foi aberta e espera o jogador começar o objetivo (o mundo ainda congelado, sem domo)
        public bool WaitingForObjective { get; private set; }

        // Sala esperando o objetivo começar (para a aba de objetivo); null sem nenhuma
        public static RoomManager Pending { get; private set; }

        // Inimigos da sala ao todo (cota + chefe) e quantos ainda faltam surgir ou estão vivos
        public int TotalEnemies { get; private set; }

        // A cota da sala já foi montada (na entrada, antes dela, ainda não há inimigos a contar)
        public bool QuotaStarted { get; private set; }
        public int RemainingEnemies => m_ToSpawn + m_Pending + CountAlive() + (m_BossPending ? 1 : 0);

        // Cota (sem o chefe) e limite de vivos desta sala
        public int Quota { get; private set; }
        public int AliveLimit { get; private set; }

        // Vagas agora: o limite da sala, ou o teto do objetivo nesta fase (RoomObjective.AliveCap), o menor
        int CurrentAliveLimit => m_Objective && !m_ReinforcementsCut && m_Objective.AliveCap > 0
            ? Mathf.Min(AliveLimit, m_Objective.AliveCap)
            : AliveLimit;

        // Chão andável da arena em m² (NavMesh dentro do domo), medido ao começar a luta
        public float FloorArea { get; private set; }

        // Inimigos vivos da sala, sem o chefe (pode ter entradas destruídas: checar null). Usado pela mira assistida.
        public IReadOnlyList<GameObject> AliveEnemies => m_Alive;

        // Vida do chefe vivo (para o HUD); null sem chefe ou depois que ele morre
        public Health Boss { get; private set; }
        public GameObject BossObject => Boss ? Boss.gameObject : null;

        // Domo de energia da sala (limite da arena para as IAs; montado no Start)
        public ArenaDome Dome => m_Dome;
        public string BossName { get; private set; }

        // Chefe desta sala: o do bioma no CombatBalance ou, sem ele, o BossEnemy da cena
        EnemyDefinition BossDefinitionForRoom =>
            IsBoss ? (Balance && Balance.BossFor(BiomeIndex) ? Balance.BossFor(BiomeIndex) : BossEnemy) : null;

        public event Action<RoomManager> OnRoomActivated;
        public event Action<RoomManager> OnRoomCleared;

        // Qualquer sala limpa (lojas depois do chefe)
        public static event Action<RoomManager> OnAnyRoomCleared;

        // Inimigos vivos (sem o chefe); a morte vem do Health.OnDie, e null cobre quem foi destruído por outro
        // motivo (ex.: caiu do mapa)
        readonly List<GameObject> m_Alive = new List<GameObject>();
        readonly Dictionary<EnemyDefinition, int> m_PendingByType = new Dictionary<EnemyDefinition, int>();
        readonly Dictionary<EnemyDefinition, int> m_Active = new Dictionary<EnemyDefinition, int>();
        int m_ToSpawn;
        int m_Pending;

        bool m_BossPending;
        EnemyDefinition[] m_Reinforcements;
        bool m_ReinforcementsCut;
        bool m_InfiniteReinforcements;
        float m_ReinforcementRespawn;
        Transform m_Player;
        ArenaDome m_Dome;
        RoomObjective m_Objective;
        int m_LastSpawnPoint = -1;

        void Awake()
        {
            GetComponent<Collider>().isTrigger = true;
        }

        // O domo de energia prende o jogador na luta (no lugar dos portões, que ficam desligados)
        void Start()
        {
            if (Doors != null)
            {
                foreach (RoomDoor door in Doors)
                {
                    if (door)
                        door.gameObject.SetActive(false);
                }
            }

            m_Dome = ArenaDome.Create(this);
            m_Objective = GetComponent<RoomObjective>();
        }

        void OnDisable()
        {
            if (Active == this)
                Active = null;
            if (Pending == this)
                Pending = null;
        }

        void OnTriggerEnter(Collider other)
        {
            if (State != RoomState.Idle)
                return;

            var player = other.GetComponentInParent<PlayerCharacterController>();
            if (!player)
                return;
            if (!Balance)
            {
                Debug.LogWarning($"[Ícaro] {name} não tem CombatBalance; a sala não tem inimigos.", this);
                return;
            }

            m_Player = player.transform;
            StartCoroutine(RunRoom());
        }

        // Segundos de cada etapa da entrada e da saída da sala (tempo sem escala)
        const float k_WakeTime = 0.75f;
        const float k_DomeTime = 1f;
        const float k_BannerTimeout = 6f;
        const float k_DrainTime = 1.5f;

        // Ordem (pedido do usuário): o mundo acorda em 1,0x (sem o multiplicador crescer), o domo sobe, a faixa da
        // sala aparece e some, e só então os inimigos começam a surgir e o multiplicador a crescer. No último abate:
        // câmera lenta com "Arena limpa", o domo se desfaz, o multiplicador desce contando até 1,0x (com as Cronitas
        // voando até o jogador), o mundo congela e vêm as cartas; depois delas, "Siga em frente".
        IEnumerator RunRoom()
        {
            State = RoomState.Active;
            // Sala com objetivo próprio: o mundo continua parado até o jogador começar a tarefa
            if (m_Objective && !m_Objective.Activated)
            {
                WaitingForObjective = true;
                Pending = this;
                // A barreira sobe já na chegada (a luta só começa com a tarefa)
                if (m_Objective.LockOnEnter && m_Dome)
                    m_Dome.Lock(m_Player);
                while (!m_Objective.Activated)
                    yield return null;
                WaitingForObjective = false;
                if (Pending == this)
                    Pending = null;
            }

            Active = this;
            TimeManager time = TimeManager.Instance;

            if (time && !time.WorldAwake)
            {
                time.WakeWorld();
                yield return Unscaled(k_WakeTime);
            }

            if (m_Dome)
                m_Dome.Lock(m_Player);
            OnRoomActivated?.Invoke(this);
            yield return Unscaled(k_DomeTime);

            EnemyDefinition bossDefinition = BossDefinitionForRoom;
            if (bossDefinition && bossDefinition.Prefab)
            {
                BossName = string.IsNullOrEmpty(bossDefinition.DisplayName)
                    ? bossDefinition.name.Replace("Inimigo_", "").Replace("Chefe_", "")
                    : bossDefinition.DisplayName;
                if (!(bossDefinition is BossDefinition quiet && quiet.QuietFight))
                    VisorBanner.Show(BossName, RoomName, BannerTone.Danger);
            }
            else
            {
                VisorBanner.Show(RoomName, "Arena selada", BannerTone.Warning);
            }

            for (float t = 0f; t < k_BannerTimeout && VisorBanner.Busy; t += Time.unscaledDeltaTime)
                yield return null;

            yield return RunQuota();
            FightOver = true;

            // Último abate: o multiplicador para de crescer e fica no valor durante a câmera lenta
            if (time)
                time.EndCombat();
            yield return RoomClearSequence.Play(this);

            if (m_Dome)
                m_Dome.Shatter();
            CronitaPickup.AttractAll();
            if (time)
                yield return time.DrainToOne(k_DrainTime);
            yield return RoomClearSequence.Collect();

            if (time)
            {
                time.FreezeWorld();
                var freeze = time.GetComponent<WorldFreeze>();
                yield return Unscaled(freeze ? freeze.FreezeTime : 1.4f);
            }

            // Escolha de 2 itens entre 4 (no chefe, Raro com o dobro da chance)
            yield return ItemDraft.Offer(IsBoss);

            State = RoomState.Cleared;
            if (Active == this)
                Active = null;
            OnRoomCleared?.Invoke(this);
            OnAnyRoomCleared?.Invoke(this);
            VisorBanner.Show("Siga em frente", "", BannerTone.Success);
        }

        // Espera em tempo sem escala (não para no menu de pausa: a pausa já para o resto)
        static IEnumerator Unscaled(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
                yield return null;
        }

        // ---------- cota contínua ----------

        IEnumerator RunQuota()
        {
            EnemyDefinition bossDefinition = BossDefinitionForRoom;
            bool bossRoom = bossDefinition && bossDefinition.Prefab;
            Quota = Balance.QuotaFor(ArenaNumber, bossRoom);
            FloorArea = ArenaFloor.AreaOf(this);
            AliveLimit = Balance.AliveLimitFor(ArenaNumber, bossRoom, FloorArea);
            // Reforços próprios do chefe (quais, quantos e quantos vivos)
            m_Reinforcements = null;
            m_ReinforcementsCut = false;
            m_InfiniteReinforcements = false;
            m_ReinforcementRespawn = 0f;
            if (bossRoom && bossDefinition is BossDefinition bossData)
            {
                if (bossData.ReinforcementQuota >= 0)
                    Quota = Mathf.RoundToInt(bossData.ReinforcementQuota * Balance.EnemyCountMultiplier);
                if (bossData.ReinforcementAlive >= 0)
                    AliveLimit = Mathf.Max(1, Mathf.RoundToInt(bossData.ReinforcementAlive * Balance.EnemyCountMultiplier));
                if (bossData.Reinforcements != null && bossData.Reinforcements.Length > 0)
                    m_Reinforcements = bossData.Reinforcements;
                // Reforços sem fim enquanto o chefe vive: a cota é só o que cabe vivo, e se renova
                m_InfiniteReinforcements = bossData.InfiniteReinforcements && Quota > 0;
                if (m_InfiniteReinforcements)
                    Quota = AliveLimit;
                m_ReinforcementRespawn = bossData.ReinforcementRespawn;
                // Ritmo e teto próprios da luta (o teto da fase muda pelo BossAI)
                if (TimeManager.Instance && (bossData.FightSecondsPerStep > 0f || bossData.CeilingFor(1) > 0f))
                    TimeManager.Instance.SetFightLimits(bossData.FightSecondsPerStep, bossData.CeilingFor(1));
            }
            // Objetivo próprio: inimigos sem fim enquanto a tarefa corre (a cota é o que cabe vivo, e se renova)
            if (m_Objective && !bossRoom)
            {
                m_InfiniteReinforcements = true;
                Quota = AliveLimit;
            }
            Debug.Log($"[Ícaro] Sala {ArenaNumber} ({RoomName}): {FloorArea:0} m² de chão, até {AliveLimit} vivos, cota {Quota}.");
            m_ToSpawn = Quota;
            QuotaStarted = true;
            m_Pending = 0;
            m_Alive.Clear();
            m_PendingByType.Clear();
            TotalEnemies = Quota + (bossRoom ? 1 : 0);

            // Os inimigos começam a surgir e o multiplicador a crescer juntos (a entrada da sala já deu o respiro
            // que o FirstSpawnDelay dava)
            if (TimeManager.Instance)
                TimeManager.Instance.BeginCombat();
            if (m_Objective)
                m_Objective.OnCombatBegin();

            if (bossRoom)
            {
                m_BossPending = true;
                StartCoroutine(SpawnBoss());
            }

            // A volta no tempo (TimeRewind) pode devolver inimigos à cota depois que todos surgiram: o laço continua
            // surgindo enquanto restar alguém
            float cutAt = -1f;
            while (RemainingEnemies > 0 || (m_Objective && !m_ReinforcementsCut))
            {
                // Objetivo cumprido: os vivos morrem e os que iam surgir saem da cota
                if (m_Objective && !m_ReinforcementsCut && m_Objective.Complete)
                {
                    CutReinforcements();
                    cutAt = Time.unscaledTime;
                }

                // Depois do corte a sala acaba de qualquer jeito (2026-12-10: a Pedreira ficava presa depois do tempo,
                // com algum inimigo ou surgimento que não saía da conta): quem ainda conta morre de novo a cada frame e,
                // passado k_CutTimeout, a conta é zerada à força
                if (m_ReinforcementsCut && cutAt >= 0f)
                {
                    if (Time.unscaledTime - cutAt < k_CutTimeout)
                        KillRemaining();
                    else
                    {
                        ForceClear();
                        break;
                    }
                }

                if (m_InfiniteReinforcements && !m_ReinforcementsCut && (Boss || m_BossPending || m_Objective))
                    m_ToSpawn = Mathf.Max(m_ToSpawn, CurrentAliveLimit - (RegularAlive() + m_Pending));

                bool paused = m_Objective && !m_ReinforcementsCut && m_Objective.SpawnsPaused;
                if (!paused && m_ToSpawn > 0 && RegularAlive() + m_Pending < CurrentAliveLimit)
                {
                    CombatBalance.SpawnWeight[] extra = m_Objective ? m_Objective.ExtraEnemies : null;
                    EnemyDefinition[] only = m_Objective ? m_Objective.OnlyEnemies : null;
                    EnemyDefinition next = m_Reinforcements != null
                        ? SpawnDirector.PickFrom(Balance, ArenaNumber, m_Reinforcements, ActiveByType(), FreeHighPoints())
                        : only != null && only.Length > 0
                            ? SpawnDirector.PickFrom(Balance, ArenaNumber, only, ActiveByType(), FreeHighPoints())
                        : extra != null && extra.Length > 0
                            ? SpawnDirector.PickWithExtra(Balance, ArenaNumber, extra, ActiveByType(), FreeHighPoints())
                            : SpawnDirector.Pick(Balance, ArenaNumber, ActiveByType(), FreeHighPoints());
                    if (next)
                    {
                        BeginSpawn(next, GroupSize(next));
                        yield return CombatTiming.Wait(Balance.NextSpawnInterval());
                        continue;
                    }
                }

                // Sem vaga (ou todos os tipos no limite): espera alguém morrer
                yield return null;
            }
        }

        // Vivos e surgindo de cada tipo (limite MaxAlive)
        Dictionary<EnemyDefinition, int> ActiveByType()
        {
            m_Active.Clear();
            foreach (KeyValuePair<EnemyDefinition, int> pair in m_PendingByType)
                m_Active[pair.Key] = pair.Value;

            RegularAlive();
            foreach (GameObject enemy in m_Alive)
            {
                var stats = enemy.GetComponent<EnemyStats>();
                if (!stats || !stats.Definition)
                    continue;
                m_Active.TryGetValue(stats.Definition, out int count);
                m_Active[stats.Definition] = count + 1;
            }

            return m_Active;
        }

        // Tamanho do grupo (Zangão: 3 a 5 do mesmo ponto), limitado pela cota, pelas vagas e pelo MaxAlive do tipo
        int GroupSize(EnemyDefinition definition)
        {
            int size = definition.GroupMax > 1
                ? Random.Range(definition.GroupMin, Mathf.Max(definition.GroupMin, definition.GroupMax) + 1)
                : 1;
            size = Mathf.Min(size, m_ToSpawn, CurrentAliveLimit - (RegularAlive() + m_Pending));

            int cap = Balance.TypeAliveCap(definition);
            if (cap > 0)
            {
                m_Active.TryGetValue(definition, out int active);
                size = Mathf.Min(size, cap - active);
            }

            return Mathf.Max(1, size);
        }

        // Cada membro do grupo conta 1 na cota
        void BeginSpawn(EnemyDefinition definition, int count)
        {
            m_ToSpawn -= count;
            m_Pending += count;
            m_PendingByType.TryGetValue(definition, out int pending);
            m_PendingByType[definition] = pending + count;

            // StartCoroutine roda até o primeiro yield: o ponto alto é reservado já agora. Nos biomas com entrada pela
            // mata, os inimigos chegam andando de fora do domo e o Golem sai do chão; a Flor-canhão fica no poleiro.
            bool walkIn = WalkInActive && !definition.RequiresHighSpawn;
            StartCoroutine(definition.RequiresHighSpawn ? SpawnOnHighPoint(definition)
                : walkIn && definition.EmergesFromGround ? SpawnEmerging(definition)
                : walkIn ? SpawnWalkingIn(definition, count)
                : SpawnWithWarning(definition, count));
        }

        // ---------- entrada pela mata ----------

        bool WalkInActive => m_Dome && Balance.WalkInBiomes != null &&
                             Array.IndexOf(Balance.WalkInBiomes, BiomeIndex) >= 0;

        readonly List<float> m_RecentApproaches = new List<float>();

        // Surge fora do domo, num ponto de onde o caminho até dentro é livre, e chega andando (ou voando); o grupo
        // (Mariposas) vem junto, um pouco espalhado. Sem caminho que sirva, surge como antes, com o aviso no ponto.
        IEnumerator SpawnWalkingIn(EnemyDefinition definition, int count)
        {
            bool flyer = !definition.Prefab || !definition.Prefab.GetComponent<NavMeshAgent>();
            if (!FindApproach(definition, flyer, out List<Vector3> path))
            {
                yield return SpawnWithWarning(definition, count);
                yield break;
            }

            Vector3 forward = path[path.Count - 1] - path[0];
            forward.y = 0f;
            Vector3 side = Vector3.Cross(Vector3.up, forward.normalized);
            for (int i = 0; i < count; i++)
            {
                if (i > 0)
                    yield return CombatTiming.Wait(0.25f);
                EndPending(definition);
                if (m_ReinforcementsCut)
                    continue;

                // Grupo: cada um num caminho deslocado para o lado (e, voando, em alturas diferentes)
                List<Vector3> own = path;
                if (i > 0)
                {
                    Vector3 shift = side * ((i % 2 == 0 ? 1f : -1f) * (1f + i * 0.5f)) +
                                    (flyer ? Vector3.up * Random.Range(-1f, 1.5f) : Vector3.zero);
                    own = new List<Vector3>(path.Count);
                    foreach (Vector3 point in path)
                        own.Add(point + shift);
                }

                // Nasce no ponto de dentro (no NavMesh, o agente é criado sem aviso) e a chegada leva ao de fora
                GameObject enemy = Spawn(definition, own[own.Count - 1], false, exact: true);
                m_Alive.Add(enemy);
                if (flyer)
                    ArenaArrival.Fly(enemy, own, m_Dome, Balance.WalkInFlyerSpeed, Balance.WalkInTimeout);
                else
                    ArenaArrival.Walk(enemy, own, m_Dome, Balance.WalkInSpeedFactor, Balance.WalkInTimeout);
            }
        }

        // Saindo do chão (Golem, Orbe e Explorador): rachaduras no ponto (o aviso), a terra estoura e ele se
        // desenterra parado no lugar; Orbe e Explorador numa versão pequena e quase sem som (EmergeSmall)
        IEnumerator SpawnEmerging(EnemyDefinition definition)
        {
            float radius = 0.5f, height = 2f;
            BodySize(definition, 1f, ref radius, ref height);
            Vector3 position = ClearGround(definition, PickSpawnPosition(), 1f);
            for (int attempt = 0; attempt < 3 && PlayerDistance(position) < radius + 4f; attempt++)
                position = ClearGround(definition, PickSpawnPosition(), 1f);

            bool small = definition.EmergeSmall;
            float baseWarning = definition.EmergeWarningTime > 0f ? definition.EmergeWarningTime : Balance.EmergeWarning;
            float baseEmerge = definition.EmergeTime > 0f ? definition.EmergeTime : Balance.EmergeDuration;
            float warning = CombatTiming.Warning(baseWarning);
            float emerge = CombatTiming.Warning(baseEmerge);
            GroundEmergeFx.Play(position, Mathf.Max(small ? 1.6f : 2.5f, radius * 2.6f), warning, emerge, small);
            yield return CombatTiming.Wait(warning);

            EndPending(definition);
            if (m_ReinforcementsCut)
                yield break;
            GameObject enemy = Spawn(definition, position, false, exact: true);
            m_Alive.Add(enemy);
            ArenaArrival.Emerge(enemy, emerge);
            if (small)
                EnemySounds.Play(EnemySounds.GolemEmerge, position, 0.25f, 1.5f * baseEmerge / emerge, 0.05f, 7f);
            else
                EnemySounds.Play(EnemySounds.GolemEmerge, position, 1f, baseEmerge / emerge, 0.03f, 10f);
        }

        // Caminho de fora do domo até alguns metros para dentro, numa direção sorteada (longe das últimas usadas):
        // andando, de metro em metro pelo chão (degrau de no máximo 0,9 m, o corpo sem encostar em nada; para no
        // primeiro obstáculo e aceita se já estiver longe o bastante da borda); voando, uma reta livre no ar.
        bool FindApproach(EnemyDefinition definition, bool flyer, out List<Vector3> path)
        {
            path = null;
            Vector3 center = m_Dome.Center;
            float domeRadius = m_Dome.Radius;
            float radius = 0.5f, height = 2f;
            BodySize(definition, 1f, ref radius, ref height);
            float inset = Balance.WalkInInside;
            float minOut = Balance.WalkInDistance.x, maxOut = Mathf.Max(minOut, Balance.WalkInDistance.y);

            for (int attempt = 0; attempt < 48; attempt++)
            {
                float angle = Random.Range(0f, 360f);
                if (attempt < 32 && m_RecentApproaches.Exists(a => Mathf.Abs(Mathf.DeltaAngle(a, angle)) < Balance.WalkInSpread))
                    continue;
                var dir = new Vector3(Mathf.Cos(angle * Mathf.Deg2Rad), 0f, Mathf.Sin(angle * Mathf.Deg2Rad));
                if (!NavMesh.SamplePosition(center + dir * (domeRadius - inset), out NavMeshHit hit, 4f, NavMesh.AllAreas))
                    continue;
                Vector3 inside = hit.position;
                if (!m_Dome.Contains(inside, inset * 0.5f) || PlayerDistance(inside) < 6f ||
                    NoSpawnZone.Blocked(inside, radius) || TouchesScenery(inside, radius, height))
                    continue;

                Vector3 flat = inside - center;
                flat.y = 0f;
                if (flat.sqrMagnitude < 1f)
                    continue;
                dir = flat.normalized;
                float toEdge = domeRadius - flat.magnitude;
                float outside = Random.Range(minOut, maxOut);

                List<Vector3> points = flyer
                    ? FlyPath(inside, dir, toEdge + outside)
                    : WalkPath(inside, dir, toEdge, toEdge + outside, toEdge + minOut * 0.6f, radius, height);
                if (points == null)
                    continue;

                m_RecentApproaches.Add(angle);
                if (m_RecentApproaches.Count > 3)
                    m_RecentApproaches.RemoveAt(0);
                path = points;
                return true;
            }

            return false;
        }

        // Do ponto de dentro para fora, metro a metro; devolve do de fora para o de dentro
        static List<Vector3> WalkPath(Vector3 inside, Vector3 dir, float toEdge, float distance, float enough,
            float radius, float height)
        {
            var points = new List<Vector3> { inside };
            Vector3 last = inside;
            float reached = 0f;
            for (float s = 1f; s <= distance; s += 1f)
            {
                Vector3 probe = inside + dir * s;
                if (!GroundBelow(new Vector3(probe.x, last.y, probe.z), out Vector3 ground) ||
                    Mathf.Abs(ground.y - last.y) > 0.9f || TouchesScenery(ground, radius, height))
                    break;
                last = ground;
                reached = s;
                if (Mathf.RoundToInt(s) % 2 == 0)
                    points.Add(ground);
            }

            if (reached < enough || reached <= toEdge + 2f)
                return null;
            if (points[points.Count - 1] != last)
                points.Add(last);
            points.Reverse();
            return points;
        }

        // Reta no ar: entra 4 a 6 m acima do chão de dentro, livre de troncos e pedras (ignora o domo)
        static List<Vector3> FlyPath(Vector3 inside, Vector3 dir, float distance)
        {
            Vector3 end = inside + Vector3.up * Random.Range(4f, 6f);
            Vector3 start = end + dir * distance + Vector3.up * Random.Range(0f, 2f);
            Vector3 offset = start - end;
            int count = Physics.SphereCastNonAlloc(end, 0.6f, offset.normalized, s_Hits, offset.magnitude, ~0,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (!s_Hits[i].collider.GetComponentInParent<ArenaDome>() && !s_Hits[i].collider.GetComponentInParent<Health>())
                    return null;
            }

            return new List<Vector3> { start, end };
        }

        static readonly RaycastHit[] s_Hits = new RaycastHit[16];

        // Chão abaixo do ponto (de 2,5 m acima até 6 m abaixo), sem contar personagens, inimigos e o domo
        static bool GroundBelow(Vector3 at, out Vector3 ground)
        {
            ground = at;
            int count = Physics.RaycastNonAlloc(at + Vector3.up * 2.5f, Vector3.down, s_Hits, 8.5f, ~0,
                QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                Collider other = s_Hits[i].collider;
                if (s_Hits[i].distance >= best || other is CharacterController ||
                    other.GetComponentInParent<Health>() || other.GetComponentInParent<ArenaDome>())
                    continue;
                best = s_Hits[i].distance;
                ground = s_Hits[i].point;
            }

            return best < float.MaxValue;
        }

        // Raio e altura do corpo (do NavMeshAgent do prefab)
        static void BodySize(EnemyDefinition definition, float scale, ref float radius, ref float height)
        {
            NavMeshAgent agent = definition && definition.Prefab ? definition.Prefab.GetComponent<NavMeshAgent>() : null;
            if (!agent)
                return;
            float size = definition.Prefab.transform.localScale.x * definition.BodyScale * scale;
            radius = Mathf.Max(0.3f, agent.radius * size);
            height = Mathf.Max(radius * 2f, agent.height * size);
        }

        void EndPending(EnemyDefinition definition)
        {
            m_Pending--;
            if (m_PendingByType.TryGetValue(definition, out int count))
            {
                if (count <= 1)
                    m_PendingByType.Remove(definition);
                else
                    m_PendingByType[definition] = count - 1;
            }
        }

        // Um aviso no ponto e o grupo inteiro surge dele, espalhado um pouco
        IEnumerator SpawnWithWarning(EnemyDefinition definition, int count)
        {
            Vector3 position = PickSpawnPosition();

            // Se o jogador chegar perto do ponto durante o aviso, o inimigo troca de ponto (nunca nasce colado nele)
            for (int attempt = 0; attempt < 3; attempt++)
            {
                float duration = ShowSpawnWarning(position);
                yield return CombatTiming.Wait(duration);

                if (PlayerDistance(position) >= Balance.MinSpawnDistance * 0.5f)
                    break;
                position = PickSpawnPosition();
            }

            for (int i = 0; i < count; i++)
            {
                Vector2 spread = count > 1 ? Random.insideUnitCircle * 1.5f : Vector2.zero;
                EndPending(definition);
                if (m_ReinforcementsCut)
                    continue;
                m_Alive.Add(Spawn(definition, position + new Vector3(spread.x, 0f, spread.y), false));
            }
        }

        // Chefe: entra primeiro, pelo ponto do chefe, depois do aviso
        IEnumerator SpawnBoss()
        {
            Vector3 position = BossPoint ? BossPoint.position : PickSpawnPosition();
            var leapData = BossDefinitionForRoom as BossDefinition;
            bool leap = leapData && leapData.LeapEntrance && m_Dome;
            GameObject boss;
            if (leap)
            {
                // Entrada em salto: nasce em silêncio fora da arena, longe da vista; o BossAI ruge e salta até o meio
                Vector3 center = m_Dome.Center;
                // O meio do domo pode cair numa peça sem chão andável: procura o NavMesh mais perto, cada vez mais longe
                foreach (float reach in new[] { 8f, 20f, Mathf.Max(20f, m_Dome.Radius * 0.6f) })
                {
                    if (NavMesh.SamplePosition(center, out NavMeshHit middle, reach, NavMesh.AllAreas))
                    {
                        center = middle.position;
                        break;
                    }
                }
                boss = Spawn(BossDefinitionForRoom, HiddenEntrance(leapData.EntranceDistance), true, exact: true);
                var ai = boss.GetComponent<BossAI>();
                if (ai)
                    ai.BeginLeapEntrance(center);
            }
            else
            {
                yield return CombatTiming.Wait(ShowSpawnWarning(position));
                boss = Spawn(BossDefinitionForRoom, position, true);
            }

            // A barra do chefe (RoomManager.Boss) só aparece quando ele chega à arena
            if (leap)
            {
                var entering = boss ? boss.GetComponent<BossAI>() : null;
                while (entering && entering.Entering)
                    yield return null;
                if (!boss)
                {
                    m_BossPending = false;
                    yield break;
                }
            }
            m_BossPending = false;
            Boss = boss.GetComponent<Health>();

            // Chefe que baixa o tempo por fatias de vida tirada (os que invocam baixam só pelos abates dos reforços)
            if (Boss && BossDefinitionForRoom is BossDefinition bossDefinition &&
                bossDefinition.TimeRewind == BossTimeRewind.DamageSlices)
                BossTimeSlices.Attach(Boss, bossDefinition.TimeSlice, bossDefinition.TimeSliceReduction);
            if (Boss)
                Boss.OnDie += () =>
                {
                    // Chefe derrotado: fragmentos garantidos, espalhados em volta dele
                    Vector3 center = Boss ? Boss.transform.position + Vector3.up : position;
                    ShopDirector.DropFor(BossDefinitionForRoom, center, ArenaNumber, false, true);
                    Boss = null;
                    if (BossDefinitionForRoom is BossDefinition data && data.ReinforcementsDieWithBoss)
                        CutReinforcements();
                };
        }

        // Mini-chefe de uma sala com objetivo (o Golem Ancião do elevador da sala 7, pedido do usuário em 2026-11-25): sai
        // do chão com o aviso grande, 'scale' vezes maior, com a ficha dele (vida e dano pela sala, golpe limitado como o
        // de um chefe) e ganha a barra de chefe (Boss, BossName). Fica fora da lista dos vivos: o fim do objetivo não o
        // mata, quem decide é o objetivo. 'spawned' recebe a vida dele (null se a sala acabou antes).
        public void SpawnMiniBoss(EnemyDefinition definition, float scale, Action<Health> spawned)
        {
            if (!definition || !definition.Prefab || State != RoomState.Active)
            {
                spawned?.Invoke(null);
                return;
            }

            StartCoroutine(MiniBossRoutine(definition, scale, spawned));
        }

        IEnumerator MiniBossRoutine(EnemyDefinition definition, float scale, Action<Health> spawned)
        {
            float radius = 0.5f, height = 2f;
            BodySize(definition, scale, ref radius, ref height);
            Vector3 position = ClearGround(definition, PickSpawnPosition(), scale);
            for (int attempt = 0; attempt < 4 && PlayerDistance(position) < radius + 8f; attempt++)
                position = ClearGround(definition, PickSpawnPosition(), scale);

            float baseWarning = definition.EmergeWarningTime > 0f ? definition.EmergeWarningTime : Balance.EmergeWarning;
            float baseEmerge = definition.EmergeTime > 0f ? definition.EmergeTime : Balance.EmergeDuration;
            float warning = CombatTiming.Warning(baseWarning * 1.5f);
            float emerge = CombatTiming.Warning(baseEmerge);
            GroundEmergeFx.Play(position, Mathf.Max(4f, radius * 2.6f), warning, emerge);
            yield return CombatTiming.Wait(warning);
            if (m_ReinforcementsCut || State != RoomState.Active)
            {
                spawned?.Invoke(null);
                yield break;
            }

            GameObject enemy = Spawn(definition, position, false, elite: EliteModifier.None, exact: true);
            enemy.transform.localScale *= scale;
            // O prefab traz a ficha do Golem comum: a do mini-chefe manda (vida, dano, nome)
            var stats = enemy.GetComponent<EnemyStats>();
            if (stats)
            {
                stats.Definition = definition;
                stats.Configure(Balance.RoomHealthMultiplier(ArenaNumber, false),
                    Balance.RoomDamageMultiplier(ArenaNumber, false), true, ArenaNumber,
                    Balance.RoomScrapMultiplier(ArenaNumber));
            }

            ArenaArrival.Emerge(enemy, emerge);
            EnemySounds.Play(EnemySounds.GolemEmerge, position, 1f, 0.75f * baseEmerge / emerge, 0.03f, 20f);
            BossName = string.IsNullOrEmpty(definition.DisplayName) ? definition.name : definition.DisplayName;
            VisorBanner.Show(BossName, RoomName, BannerTone.Danger);
            Boss = enemy.GetComponent<Health>();
            // A cada fatia da vida tirada (5%), o tempo volta como num abate: a fatia da vida da ficha
            if (Boss && TimeManager.Instance && Balance.MiniBossTimeSlice > 0f)
            {
                float slice = Balance.MiniBossTimeSlice;
                float whole = TimeManager.Instance.KillReduction(definition, definition.MaxHealth);
                BossTimeSlices.Attach(Boss, slice, whole * slice, killBonus: true);
            }
            if (Boss)
            {
                Health own = Boss;
                own.OnDie += () =>
                {
                    ShopDirector.DropFor(definition, own.transform.position + Vector3.up, ArenaNumber, false, true);
                    if (Boss == own)
                        Boss = null;
                };
            }

            spawned?.Invoke(Boss);
        }

        // Ponto fora do domo, a 'distance' da borda, de preferência atrás do jogador e fora da tela; no chão (o mais
        // baixo achado por raio, para não ficar em cima de copa ou tronco)
        Vector3 HiddenEntrance(float distance)
        {
            Vector3 center = m_Dome.Center;
            Camera camera = Camera.main;
            Vector3 look = camera ? camera.transform.forward : Vector3.forward;
            look.y = 0f;
            float lookAngle = look.sqrMagnitude > 0.01f ? Mathf.Atan2(look.z, look.x) * Mathf.Rad2Deg : 0f;
            Vector3 best = center + Vector3.back * (m_Dome.Radius + distance);
            float bestScore = float.MinValue;
            // Só chão na altura da arena (2026-12-09: com o paredão de 100 m e o rio em volta da Clareira de Anéis, o
            // "chão mais baixo" levava o chefe para fora da sala); sem chão na distância da ficha, tenta mais perto
            foreach (float extra in new[] { distance, distance * 0.6f, distance * 0.3f })
            {
                float radius = m_Dome.Radius + extra;
                for (int i = 0; i < 24; i++)
                {
                    float angle = lookAngle + 180f + Random.Range(-100f, 100f);
                    var dir = new Vector3(Mathf.Cos(angle * Mathf.Deg2Rad), 0f, Mathf.Sin(angle * Mathf.Deg2Rad));
                    if (!ArenaGround(center + dir * radius, center.y, k_ArenaGroundRange, out Vector3 ground))
                        continue;
                    float score = PlayerDistance(ground);
                    if (camera)
                    {
                        Vector3 v = camera.WorldToViewportPoint(ground + Vector3.up * 5f);
                        if (v.z > 0f && v.x > -0.1f && v.x < 1.1f && v.y > -0.1f && v.y < 1.1f)
                            score -= 1000f;   // na tela
                    }
                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = ground;
                    }
                }

                if (bestScore > float.MinValue)
                    break;
            }

            return best;
        }

        // Diferença máxima de altura entre o chão de fora usado pelos chefes e o chão da arena (m)
        const float k_ArenaGroundRange = 8f;

        // Chão em 'at' mais perto da altura 'level' (no máximo 'range' acima ou abaixo): para os saltos dos chefes para
        // fora do domo (a entrada e as fugas) caírem na beira da arena, e não no alto do paredão ou no fundo de um vale
        public static bool ArenaGround(Vector3 at, float level, float range, out Vector3 ground)
        {
            ground = at;
            ground.y = level;
            int count = Physics.RaycastNonAlloc(new Vector3(at.x, level + range + 2f, at.z), Vector3.down, s_Hits,
                range * 2f + 2f, ~0, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                Collider other = s_Hits[i].collider;
                if (other is CharacterController || other.GetComponentInParent<Health>() || other.GetComponentInParent<ArenaDome>())
                    continue;
                if (s_Hits[i].normal.y < 0.6f)
                    continue;   // parede ou barranco
                float d = Mathf.Abs(s_Hits[i].point.y - level);
                if (d < nearest)
                {
                    nearest = d;
                    ground = s_Hits[i].point;
                }
            }

            return nearest < float.MaxValue;
        }

        // Chefe derrotado: os reforços vivos morrem juntos (com a recompensa de um abate normal) e os que faltam
        // surgir saem da cota, para a sala acabar junto com o chefe
        const float k_CutTimeout = 3f;

        // Mata de novo quem ainda está na lista dos vivos depois do corte (voltou no tempo, nasceu atrasado...)
        void KillRemaining()
        {
            m_ToSpawn = 0;
            for (int i = m_Alive.Count - 1; i >= 0; i--)
            {
                GameObject enemy = m_Alive[i];
                if (!enemy)
                    continue;
                var health = enemy.GetComponent<Health>();
                if (health && health.CurrentHealth > 0f)
                {
                    health.Invincible = false;
                    health.Kill();
                }
            }
        }

        // Último recurso: tira da conta os surgimentos pendentes e os vivos que não saíram (e some com eles)
        void ForceClear()
        {
            if (RemainingEnemies > 0)
                Debug.LogWarning($"[Ícaro] Sala {ArenaNumber} ({RoomName}): fim do objetivo forçado; ainda contavam " +
                                 $"{m_ToSpawn} a surgir, {m_Pending} surgindo, {RegularAlive()} vivos" +
                                 (Boss ? ", o chefe" : "") + (m_BossPending ? ", o chefe surgindo" : "") + ".");
            foreach (GameObject enemy in new List<GameObject>(m_Alive))
            {
                if (!enemy)
                    continue;
                if (m_DieHandlers.TryGetValue(enemy, out UnityEngine.Events.UnityAction onDie))
                {
                    var health = enemy.GetComponent<Health>();
                    if (health)
                        health.OnDie -= onDie;
                    m_DieHandlers.Remove(enemy);
                }
                Debug.LogWarning($"[Ícaro]   não morreu: {enemy.name}", enemy);
                Destroy(enemy);
            }
            m_Alive.Clear();
            m_ToSpawn = 0;
            m_Pending = 0;
            m_PendingByType.Clear();
        }

        void CutReinforcements()
        {
            m_ReinforcementsCut = true;
            m_ToSpawn = 0;
            var alive = new List<GameObject>(m_Alive);
            foreach (GameObject enemy in alive)
            {
                if (!enemy)
                    continue;
                var health = enemy.GetComponent<Health>();
                if (health && health.CurrentHealth > 0f)
                {
                    health.Invincible = false;
                    health.Kill();
                }
            }
        }

        // Espinhento: só em ponto alto livre e válido; a linha de visão é conferida de novo no fim do aviso.
        // Sem ponto que sirva, o inimigo não nasce (e sai da cota).
        IEnumerator SpawnOnHighPoint(EnemyDefinition definition)
        {
            HighSpawnPoint point = ReserveHighPoint(null);
            for (int attempt = 0; point && attempt < 3; attempt++)
            {
                // Nos biomas com entrada pela mata, a pedra do poleiro racha e a flor brota de dentro dela
                bool sprout = WalkInActive;
                float emerge = CombatTiming.Warning(Balance.PlantEmergeDuration);
                float duration;
                if (sprout)
                {
                    duration = CombatTiming.Warning(Balance.PlantEmergeWarning);
                    GroundEmergeFx.Play(point.transform.position, 1f, duration, emerge, small: true);
                }
                else
                    duration = ShowSpawnWarning(point.transform.position);
                yield return CombatTiming.Wait(duration);

                if (m_ReinforcementsCut)
                    break;
                if (point.Validate() && PlayerDistance(point.transform.position) > 3f)
                {
                    EndPending(definition);
                    GameObject enemy = Spawn(definition, point.transform.position, false, highPoint: true);
                    m_Alive.Add(enemy);
                    if (sprout)
                        ArenaArrival.Emerge(enemy, emerge);
                    point.Occupant = enemy;
                    yield break;
                }

                HighSpawnPoint previous = point;
                point = ReserveHighPoint(previous);
                previous.Occupant = null;
            }

            if (point)
                point.Occupant = null;
            EndPending(definition);
        }

        // Reserva um ponto alto livre e válido (diferente de 'except'); a reserva vira o inimigo ao nascer
        HighSpawnPoint ReserveHighPoint(HighSpawnPoint except)
        {
            if (HighSpawnPoints == null)
                return null;

            var free = new List<HighSpawnPoint>();
            foreach (HighSpawnPoint point in HighSpawnPoints)
            {
                if (point && point != except && point.IsFree && point.Validate())
                    free.Add(point);
            }

            if (free.Count == 0)
                return null;
            HighSpawnPoint chosen = free[Random.Range(0, free.Count)];
            chosen.Occupant = gameObject;
            return chosen;
        }

        // Pontos altos livres e válidos agora (quantos Espinhentos ainda cabem)
        int FreeHighPoints()
        {
            int count = 0;
            if (HighSpawnPoints == null)
                return 0;
            foreach (HighSpawnPoint point in HighSpawnPoints)
            {
                if (point && point.IsFree && point.Validate())
                    count++;
            }

            return count;
        }

        float ShowSpawnWarning(Vector3 position)
        {
            float duration = CombatTiming.Warning(Balance.SpawnWarningDuration);
            if (Balance.SpawnWarningPrefab)
            {
                GameObject warning = Instantiate(Balance.SpawnWarningPrefab, position, Quaternion.identity);
                var spawnWarning = warning.GetComponent<SpawnWarning>();
                if (spawnWarning)
                    spawnWarning.Begin(duration);
                else
                    Destroy(warning, duration);
            }

            return duration;
        }

        // highPoint: nasce exatamente no ponto (só encosta no NavMesh do topo do poleiro, nunca no chão abaixo)
        GameObject Spawn(EnemyDefinition definition, Vector3 position, bool boss, bool highPoint = false,
            EliteModifier? elite = null, bool exact = false)
        {
            if (!exact && highPoint && NavMesh.SamplePosition(position, out NavMeshHit hit, 1f, NavMesh.AllAreas) &&
                Mathf.Abs(hit.position.y - position.y) < 0.6f)
                position = hit.position;
            else if (!exact && !highPoint)
                position = ClearGround(definition, position, boss ? Balance.BossScale : 1f);

            Vector3 toPlayer = m_Player ? m_Player.position - position : transform.position - position;
            toPlayer.y = 0f;
            Quaternion rotation = toPlayer.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toPlayer) : Quaternion.identity;

            // Tipos com pool (Zangão) reaproveitam instâncias mortas
            GameObject enemy = definition.Pooled
                ? PrefabPool.Get(definition.Prefab, position, rotation)
                : Instantiate(definition.Prefab, position, rotation);
            if (boss)
                enemy.transform.localScale *= Balance.BossScale;

            var stats = enemy.GetComponent<EnemyStats>();
            if (!stats)
                stats = enemy.AddComponent<EnemyStats>();
            if (!stats.Definition)
                stats.Definition = definition;

            // Vida e dano crescem pelo índice global da sala (curvas do CombatBalance); velocidade, cadência e avisos
            // não, porque já crescem pelo multiplicador de tempo
            stats.Configure(Balance.RoomHealthMultiplier(ArenaNumber, boss),
                Balance.RoomDamageMultiplier(ArenaNumber, boss), boss, ArenaNumber,
                Balance.RoomScrapMultiplier(ArenaNumber));

            // Elite: só inimigos comuns (sem chefe e sem os reaproveitados pelo pool), com a chance da sala
            // (a volta no tempo traz de volta o mesmo modificador, sem sortear)
            if (elite.HasValue)
            {
                if (elite.Value != EliteModifier.None)
                    EliteAffix.Apply(enemy, elite.Value, Balance);
            }
            else if (!boss && !definition.Pooled && Random.value < Balance.EliteChance(ArenaNumber))
                EliteAffix.Apply(enemy, (EliteModifier)Random.Range(1, 4), Balance);

            // Sai da lista ao morrer (e desinscreve, porque instâncias do pool voltam a nascer)
            var health = enemy.GetComponent<Health>();
            if (health && !boss)
            {
                UnityEngine.Events.UnityAction onDie = null;
                onDie = () =>
                {
                    m_Alive.Remove(enemy);
                    m_DieHandlers.Remove(enemy);
                    health.OnDie -= onDie;
                    // Reforço do chefe num poleiro: o poleiro descansa antes de receber outro
                    if (m_ReinforcementRespawn > 0f && HighSpawnPoints != null)
                        foreach (HighSpawnPoint point in HighSpawnPoints)
                            if (point && point.Occupant == enemy)
                                point.ReadyAt = CombatTiming.Now + m_ReinforcementRespawn;

                    // Abate: tira do multiplicador a vida da ficha (com o fator de elite, sem a escala por sala); o
                    // mini-chefe já tirou aos poucos, por fatias da vida (BossTimeSlices com o fator de abate)
                    var slices = enemy.GetComponent<BossTimeSlices>();
                    if (slices && slices.KillBonus)
                        slices.Flush();
                    else
                    {
                        float baseHealth = health.MaxHealth / Mathf.Max(0.01f, stats.HealthMultiplier);
                        TimeManager.RewardKill(definition, baseHealth, enemy.transform.position + Vector3.up);
                    }
                    ShopDirector.DropFor(definition, enemy.transform.position + Vector3.up, ArenaNumber,
                        stats.Elite != EliteModifier.None, false);
                };
                health.OnDie += onDie;
                m_DieHandlers[enemy] = onDie;
            }
            return enemy;
        }

        // ---------- volta no tempo (TimeRewind) ----------

        readonly Dictionary<GameObject, UnityEngine.Events.UnityAction> m_DieHandlers =
            new Dictionary<GameObject, UnityEngine.Events.UnityAction>();

        // A sala está em luta (inimigos surgindo ou vivos)
        public bool Fighting => State == RoomState.Active && QuotaStarted && RemainingEnemies > 0;

        // O último inimigo caiu (da câmera lenta de "Arena limpa" até o fim das cartas): a música toca o fim da sala
        public bool FightOver { get; private set; }

        // Quanto da sala já foi (0 a 1), para as etapas da música (StagedMusic): o do objetivo, se ele tem um
        // (RoomObjective.MusicProgress); senão a parte da cota já derrubada
        public float Progress
        {
            get
            {
                if (FightOver)
                    return 1f;
                if (m_Objective && m_Objective.Activated)
                {
                    float objective = m_Objective.MusicProgress;
                    if (objective >= 0f)
                        return Mathf.Clamp01(objective);
                }
                if (!QuotaStarted || TotalEnemies <= 0)
                    return 0f;
                return Mathf.Clamp01(1f - RemainingEnemies / (float)TotalEnemies);
            }
        }

        // Um inimigo que morreu no trecho voltado volta à vida no lugar, com a vida e o modificador de elite de antes
        public GameObject RewindRevive(EnemyDefinition definition, EliteModifier elite, Vector3 position,
            Quaternion rotation, float health)
        {
            if (!definition || !definition.Prefab || !Balance)
                return null;
            GameObject enemy = Spawn(definition, position, false, elite: elite, exact: true);
            enemy.transform.rotation = rotation;
            var h = enemy.GetComponent<Health>();
            if (h)
                h.CurrentHealth = Mathf.Clamp(health, 1f, h.MaxHealth);
            m_Alive.Add(enemy);

            // Espinhento: volta a ocupar o poleiro
            foreach (HighSpawnPoint point in HighSpawnPoints ?? new HighSpawnPoint[0])
            {
                if (point && !point.Occupant && Vector3.Distance(point.transform.position, position) < 1.5f)
                    point.Occupant = enemy;
            }

            return enemy;
        }

        // Um inimigo que surgiu no trecho voltado some e volta para a cota (vai surgir de novo)
        public void RewindUnspawn(GameObject enemy)
        {
            if (!enemy)
                return;
            m_Alive.Remove(enemy);
            var health = enemy.GetComponent<Health>();
            if (m_DieHandlers.TryGetValue(enemy, out UnityEngine.Events.UnityAction onDie))
            {
                if (health)
                    health.OnDie -= onDie;
                m_DieHandlers.Remove(enemy);
            }

            foreach (HighSpawnPoint point in HighSpawnPoints ?? new HighSpawnPoint[0])
            {
                if (point && point.Occupant == enemy)
                    point.Occupant = null;
            }

            m_ToSpawn++;
            var stats = enemy.GetComponent<EnemyStats>();
            if (stats && stats.Definition && stats.Definition.Pooled)
                PrefabPool.Release(enemy);
            else
                Destroy(enemy);
        }

        // Ponto de spawn aleatório entre os que estão longe do jogador (o mais longe, se nenhum estiver),
        // evitando repetir o último, com um deslocamento para os inimigos não nascerem empilhados
        Vector3 PickSpawnPosition()
        {
            if (SpawnPoints == null || SpawnPoints.Length == 0)
                return transform.position;

            var far = new List<int>();
            int farthest = 0;
            float farthestDistance = -1f;
            for (int i = 0; i < SpawnPoints.Length; i++)
            {
                // Pontos dentro de construções (NoSpawnZone) nunca servem
                if (!SpawnPoints[i] || NoSpawnZone.Blocked(SpawnPoints[i].position))
                    continue;
                float distance = PlayerDistance(SpawnPoints[i].position);
                if (distance >= Balance.MinSpawnDistance && i != m_LastSpawnPoint)
                    far.Add(i);
                if (distance > farthestDistance)
                {
                    farthestDistance = distance;
                    farthest = i;
                }
            }

            int index = far.Count > 0 ? far[Random.Range(0, far.Count)] : farthest;
            m_LastSpawnPoint = index;

            for (int attempt = 0; attempt < 6; attempt++)
            {
                Vector2 jitter = Random.insideUnitCircle * Balance.SpawnJitter;
                Vector3 position = SpawnPoints[index].position + new Vector3(jitter.x, 0f, jitter.y);
                if (NavMesh.SamplePosition(position, out NavMeshHit hit, Balance.SpawnJitter + 2f, NavMesh.AllAreas) &&
                    !NoSpawnZone.Blocked(hit.position))
                    return hit.position;
            }

            return SpawnPoints[index].position;
        }

        static readonly Collider[] s_Overlap = new Collider[16];

        // Ponto do NavMesh perto de 'desired', no mesmo nível do chão (nunca em cima de uma pedra), onde o corpo do
        // inimigo (cápsula do raio e da altura do NavMeshAgent) não encosta em nenhum cenário. Tenta em volta, cada
        // vez mais longe; sem lugar livre, fica o ponto pedido (os pontos de spawn são validados no gerador).
        Vector3 ClearGround(EnemyDefinition definition, Vector3 desired, float scale)
        {
            float radius = 0.5f, height = 2f;
            NavMeshAgent agent = definition && definition.Prefab ? definition.Prefab.GetComponent<NavMeshAgent>() : null;
            if (agent)
            {
                float size = definition.Prefab.transform.localScale.x * definition.BodyScale * scale;
                radius = Mathf.Max(0.3f, agent.radius * size);
                height = Mathf.Max(radius * 2f, agent.height * size);
            }

            for (int attempt = 0; attempt < 16; attempt++)
            {
                Vector3 candidate = desired;
                if (attempt > 0)
                {
                    Vector2 offset = Random.insideUnitCircle * (1f + attempt * 0.75f);
                    candidate += new Vector3(offset.x, 0f, offset.y);
                }

                if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 2f, NavMesh.AllAreas) ||
                    Mathf.Abs(hit.position.y - desired.y) > 1.5f || NoSpawnZone.Blocked(hit.position, radius))
                    continue;
                if (!TouchesScenery(hit.position, radius, height))
                    return hit.position;
            }

            // Sem lugar livre: fica o ponto pedido, menos dentro de uma construção (aí, o ponto de spawn mais perto
            // que esteja fora delas)
            if (NoSpawnZone.Blocked(desired) && SpawnPoints != null)
            {
                float best = float.MaxValue;
                Vector3 fallback = desired;
                foreach (Transform point in SpawnPoints)
                {
                    if (!point || NoSpawnZone.Blocked(point.position))
                        continue;
                    float distance = (point.position - desired).sqrMagnitude;
                    if (distance < best)
                    {
                        best = distance;
                        fallback = point.position;
                    }
                }

                return fallback;
            }

            return desired;
        }

        // A cápsula em pé neste ponto encosta em algum collider sólido que não é de personagem (inimigo ou jogador)?
        // Começa um pouco acima do chão (desníveis e rampas não contam) e ignora o terreno.
        static bool TouchesScenery(Vector3 feet, float radius, float height)
        {
            float lift = Mathf.Max(0.35f, radius * 0.6f);
            Vector3 bottom = feet + Vector3.up * (radius + lift);
            Vector3 top = feet + Vector3.up * Mathf.Max(radius + lift, height - radius);
            int count = Physics.OverlapCapsuleNonAlloc(bottom, top, radius, s_Overlap, ~0,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider other = s_Overlap[i];
                if (!(other is TerrainCollider) && !other.GetComponentInParent<Health>() &&
                    !other.GetComponentInParent<ArenaDome>())
                    return true;
            }

            return false;
        }

        float PlayerDistance(Vector3 position)
        {
            if (!m_Player)
                return float.MaxValue;
            Vector3 offset = position - m_Player.position;
            offset.y = 0f;
            return offset.magnitude;
        }

        // ---------- utilidades ----------

        // Vivos sem o chefe (o limite de vivos vale só para eles)
        int RegularAlive()
        {
            m_Alive.RemoveAll(enemy => !enemy);
            return m_Alive.Count;
        }

        // Vivos com o chefe
        int CountAlive() => RegularAlive() + (Boss ? 1 : 0);

        void OnDrawGizmosSelected()
        {
            if (SpawnPoints == null)
                return;

            Gizmos.color = new Color(1f, 0.35f, 0.2f, 0.9f);
            foreach (Transform point in SpawnPoints)
            {
                if (!point)
                    continue;

                Gizmos.DrawWireSphere(point.position + Vector3.up, 1f);
                Gizmos.DrawLine(point.position, point.position + point.forward * 2f + Vector3.up);
            }
        }
    }
}
