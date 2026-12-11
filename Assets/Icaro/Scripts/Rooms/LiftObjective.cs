using System.Collections.Generic;
using Unity.FPS.Game;
using UnityEngine;

namespace Icaro
{
    // Sala 7 do Bosque, o elevador de cristal (planta v3, pedido do usuário em 2026-11-21; sequência refeita em
    // 2026-12-09, pedido do usuário):
    // 1. o jogador desperta o cristal do altar e a plataforma sobe do pé do paredão, 100 m abaixo, em
    //    CombatBalance.LiftWaitTime segundos (90) de luta, com os inimigos surgindo sem parar;
    // 2. a plataforma chega ao alto e nenhum inimigo novo surge (os vivos continuam): "Vá até o elevador";
    // 3. o jogador chega à ponte e passa um pouco da linha do paredão (CombatBalance.LiftWallPass, 2026-12-10): o
    //    paredão de cristal rompe do chão debaixo dele, atravessado no caminho (CrystalWall, maior e mais alto:
    //    LiftWallWidth, LiftWallScale), joga o jogador para trás, por cima da linha, com 10 de dano fixo, e ele cai no
    //    chão (PlayerKnockdown); o paredão fica de pé bloqueando a ponte;
    // 4. o Golem Ancião (MiniBoss) sai do chão com barra de chefe; enquanto ele vive, só surgem o Zangão e a
    //    Flor-canhão (GolemEnemies), no máximo CombatBalance.GolemAliveLimit (3) vivos de uma vez; a cada 5% da vida dele tirada o tempo volta como num abate (MiniBossTimeSlice, BossTimeSlices);
    // 5. o Golem morre: o paredão racha e afunda e a sala é limpa como as outras.
    // Posto pelo gerador do Bosque no objeto da sala, ligado ao CargoLift da torre.
    public class LiftObjective : RoomObjective
    {
        enum Stage { Rising, Arrived, Golem, Done }

        public CargoLift Lift;

        [Tooltip("Altar do cristal (onde o jogador aperta G)")]
        public Transform Lever;

        [Tooltip("Começo da ponte do elevador, virado para a torre (vazio = acha pelo guarda-corpo da ponte)")]
        public Transform Bridge;

        [Tooltip("Distância do altar para poder despertar o cristal (m)")]
        public float Radius = 3.4f;

        [Tooltip("Mini-chefe que sai do chão depois do paredão (o Golem Ancião); vazio = sem mini-chefe")]
        public EnemyDefinition MiniBoss;

        [Tooltip("Os únicos inimigos que surgem com o Golem Ancião vivo (vazio = o Zangão e a Flor-canhão da tabela)")]
        public EnemyDefinition[] GolemEnemies;

        [Tooltip("Sem uso desde 2026-12-10: o paredão rompe quando o jogador passa da linha dele (CombatBalance.LiftWallPass)")]
        public float WallTrigger = 9f;

        [Tooltip("Largura do paredão (m) quando a ficha não tem LiftWallWidth")]
        public float WallWidth = 12f;

        RoomManager m_Room;
        bool m_Activated;
        bool m_Combat;
        Stage m_Stage;
        float m_Timer;
        float m_Progress;
        bool m_MiniBossDone;
        Health m_MiniBoss;
        CrystalWall m_Wall;
        Vector3 m_WallPoint, m_WallPush;
        bool m_WallPlanned;
        float m_GolemAt = -1f;
        EnemyDefinition[] m_GolemEnemies;

        public override bool Activated => m_Activated;
        public override bool Complete => m_Stage == Stage.Done;
        public override string StartText => "Desperte o cristal do elevador";
        public override string Text => m_Stage switch
        {
            Stage.Arrived => "Vá até o elevador",
            Stage.Golem => $"Derrote o {(MiniBoss && !string.IsNullOrEmpty(MiniBoss.DisplayName) ? MiniBoss.DisplayName : "mini-chefe")}",
            _ => "Aguente até o elevador chegar",
        };
        public override int Count => m_Combat && m_Stage == Stage.Rising ? Mathf.CeilToInt(Mathf.Max(0f, WaitTime - m_Timer)) : -1;

        // Elevador no alto, esperando o jogador ir até a ponte: ninguém novo surge
        public override bool SpawnsPaused => m_Stage == Stage.Arrived || m_Stage == Stage.Golem && m_GolemAt < 0f;

        // Com o Golem Ancião vivo: só o Zangão e a Flor-canhão, e poucos de cada vez
        public override EnemyDefinition[] OnlyEnemies => m_Stage == Stage.Golem ? m_GolemEnemies : null;

        public override int AliveCap => m_Stage == Stage.Golem
            ? (m_Room && m_Room.Balance ? m_Room.Balance.GolemAliveLimit : 5)
            : 0;

        // De 0 (no pé do paredão) a 1 (no alto)
        public float Progress => m_Progress;

        // Etapas da música: a subida vai até 0,74; com o elevador no alto, 0,8 (o respiro, indo até a ponte); com o
        // paredão e o Golem, 1 (o ápice)
        public override float MusicProgress => m_Stage switch
        {
            Stage.Rising => m_Progress * 0.74f,
            Stage.Arrived => 0.8f,
            _ => 1f,
        };

        float WaitTime
        {
            get
            {
                CombatBalance balance = m_Room ? m_Room.Balance : null;
                return balance && balance.LiftWaitTime > 1f ? balance.LiftWaitTime : 90f;
            }
        }

        void Awake() => m_Room = GetComponent<RoomManager>();

        void OnDisable() => InteractPrompt.Set(this, null);

        public override void OnCombatBegin() => m_Combat = true;

        void Update()
        {
            if (!m_Activated)
            {
                bool near = m_Room && m_Room.WaitingForObjective && Lever && BossTarget.Exists &&
                            Vector3.Distance(BossTarget.Feet, Lever.position) <= Radius;
                InteractPrompt.Set(this, near ? "Despertar o cristal" : null);
                if (near && InteractPrompt.Pressed)
                {
                    m_Activated = true;
                    InteractPrompt.Set(this, null);
                    if (Lift)
                        Lift.WinchStarted();
                }
                return;
            }

            if (!m_Combat || m_Stage == Stage.Done)
                return;

            switch (m_Stage)
            {
                case Stage.Rising:
                    UpdateRising();
                    break;
                case Stage.Arrived:
                    UpdateArrived();
                    break;
                case Stage.Golem:
                    UpdateGolem();
                    break;
            }
        }

        // A plataforma sobe no tempo de espera da ficha
        void UpdateRising()
        {
            m_Timer += Time.deltaTime;
            m_Progress = Mathf.Clamp01(m_Timer / WaitTime);
            if (m_Progress < 0.999f)
                return;

            m_Progress = 1f;
            m_Stage = Stage.Arrived;
            if (Lift)
                Lift.Arrived();
            PlanWall();
            VisorBanner.Show("Elevador no alto", "Vá até a ponte", BannerTone.Success);
        }

        // Esperando o jogador passar um pouco da linha do paredão (indo para a ponte); aí ele rompe debaixo dele, o
        // jogador é jogado de volta e o Golem sai do chão
        void UpdateArrived()
        {
            if (!BossTarget.Exists)
                return;
            CombatBalance balance = m_Room ? m_Room.Balance : null;
            float width = balance && balance.LiftWallWidth > 1f ? balance.LiftWallWidth : WallWidth;
            // m_WallPush aponta da linha para a sala: passar da linha é ficar do lado de lá (negativo)
            Vector3 offset = BossTarget.Feet - m_WallPoint;
            offset.y = 0f;
            float along = Vector3.Dot(offset, m_WallPush);
            float side = Vector3.Dot(offset, Vector3.Cross(Vector3.up, m_WallPush));
            float pass = balance ? balance.LiftWallPass : 1f;
            if (along > -pass || Mathf.Abs(side) > width * 0.5f + 2f)
                return;

            m_Wall = CrystalWall.Raise(m_WallPoint, m_WallPush, width, CrystalMaterial(),
                balance ? balance.LiftWallScale : 1.6f);
            m_Wall.Strike(balance ? balance.LiftWallDamage : 10f, balance ? balance.LiftWallKnockback : new Vector2(17f, 9f),
                balance ? balance.LiftWallDownTime : 1.1f, 6f);
            m_GolemEnemies = FindGolemEnemies();
            m_Stage = Stage.Golem;
            m_GolemAt = -1f;
            m_MiniBossDone = false;
            m_MiniBoss = null;

            if (!MiniBoss || !m_Room)
            {
                m_MiniBossDone = true;
                return;
            }

            m_Room.SpawnMiniBoss(MiniBoss, balance ? balance.MiniBossScale : 1.6f, health =>
            {
                m_MiniBoss = health;
                m_GolemAt = Time.time;
                if (!health)
                    m_MiniBossDone = true;
                else
                    health.OnDie += () => m_MiniBossDone = true;
            });
        }

        void UpdateGolem()
        {
            bool alive = !m_MiniBossDone && (m_MiniBoss == null || m_MiniBoss.CurrentHealth > 0f);
            if (alive)
                return;
            if (m_Wall)
                m_Wall.Shatter();
            m_Stage = Stage.Done;
        }

        // Onde o paredão rompe: no começo da ponte, ou na beira do domo do lado da ponte se ela começa fora dele
        void PlanWall()
        {
            if (m_WallPlanned)
                return;
            m_WallPlanned = true;
            FindBridge(out Vector3 start, out Vector3 dir);
            Vector3 point = start - dir * 1.5f;
            ArenaDome dome = m_Room ? m_Room.Dome : null;
            if (dome)
            {
                Vector3 center = dome.Center;
                Vector3 toStart = start - center;
                toStart.y = 0f;
                float limit = dome.Radius - 3f;
                if (toStart.magnitude > limit && toStart.sqrMagnitude > 0.01f)
                {
                    point = center + toStart.normalized * limit;
                    point.y = start.y;
                    dir = toStart.normalized;
                }
            }

            m_WallPoint = point;
            m_WallPush = -dir;
        }

        // Começo da ponte e a direção dela (para a torre)
        void FindBridge(out Vector3 start, out Vector3 dir)
        {
            Vector3 roomCenter = m_Room ? m_Room.transform.position : transform.position;
            if (Bridge)
            {
                start = Bridge.position;
                dir = Flat(Bridge.forward, Vector3.forward);
                return;
            }

            // O guarda-corpo da ponte (duas caixas "Ponte" ao longo dela, do gerador do Bosque)
            GameObject rails = GameObject.Find("Elevador_Guarda_Corpo");
            if (rails)
            {
                var ends = new List<Vector3>();
                foreach (BoxCollider box in rails.GetComponentsInChildren<BoxCollider>())
                {
                    if (box.name != "Ponte")
                        continue;
                    Vector3 half = new Vector3(0f, 0f, box.size.z * 0.5f);
                    ends.Add(box.transform.TransformPoint(box.center - half));
                    ends.Add(box.transform.TransformPoint(box.center + half));
                }

                if (ends.Count >= 2)
                {
                    Vector3 a = (ends[0] + (ends.Count > 2 ? ends[2] : ends[0])) * 0.5f;
                    Vector3 b = (ends[1] + (ends.Count > 3 ? ends[3] : ends[1])) * 0.5f;
                    bool aNear = Flat(a - roomCenter, Vector3.zero).sqrMagnitude <= Flat(b - roomCenter, Vector3.zero).sqrMagnitude;
                    start = aNear ? a : b;
                    dir = Flat((aNear ? b : a) - start, Vector3.forward);
                    start.y -= 0.55f;   // a caixa fica no meio da altura do guarda-corpo
                    return;
                }
            }

            // Sem a ponte: 20 m antes da plataforma, no caminho que vem da sala
            Vector3 cage = Lift && Lift.Cage ? Lift.Cage.position : roomCenter + Vector3.forward * 30f;
            dir = Flat(cage - roomCenter, Vector3.forward);
            start = cage - dir * 20f;
        }

        static Vector3 Flat(Vector3 v, Vector3 fallback)
        {
            v.y = 0f;
            return v.sqrMagnitude > 0.0001f ? v.normalized : fallback;
        }

        // O cristal do Golem Ancião (o mesmo da chuva de cristais dele)
        Material CrystalMaterial()
        {
            GolemAI golem = MiniBoss && MiniBoss.Prefab ? MiniBoss.Prefab.GetComponentInChildren<GolemAI>(true) : null;
            return golem ? golem.CrystalMaterial : null;
        }

        // Os inimigos da fase do Golem: os da ficha, ou o Zangão e a Flor-canhão achados nas tabelas do balanceamento
        EnemyDefinition[] FindGolemEnemies()
        {
            if (GolemEnemies != null && GolemEnemies.Length > 0)
                return GolemEnemies;
            CombatBalance balance = m_Room ? m_Room.Balance : null;
            EnemyDefinition flyer = null, shooter = null;
            if (balance)
            {
                int room = m_Room.ArenaNumber;
                for (int k = 0; k < 40 && (!flyer || !shooter); k++)
                {
                    // a tabela desta sala primeiro, depois as vizinhas
                    int r = room + (k % 2 == 0 ? k / 2 : -(k + 1) / 2);
                    if (r < 1)
                        continue;
                    CombatBalance.SpawnTable table = balance.TableFor(r);
                    if (table?.Weights == null)
                        continue;
                    foreach (CombatBalance.SpawnWeight weight in table.Weights)
                    {
                        if (!flyer && weight.Enemy is ZangaoDefinition)
                            flyer = weight.Enemy;
                        if (!shooter && weight.Enemy is EspinhentoDefinition)
                            shooter = weight.Enemy;
                    }
                }
            }

            var list = new List<EnemyDefinition>();
            if (flyer)
                list.Add(flyer);
            if (shooter)
                list.Add(shooter);
            if (list.Count == 0)
                Debug.LogWarning("[Ícaro] Elevador de Cristal: Zangão e Flor-canhão não achados nas tabelas; com o Golem vivo, a tabela da sala vale.");
            return list.Count > 0 ? list.ToArray() : null;
        }
    }
}
