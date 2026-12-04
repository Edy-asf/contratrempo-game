using Unity.FPS.Game;
using UnityEngine;

namespace Icaro
{
    // Sala 7 do Bosque, o elevador de cristal (planta v3, pedido do usuário em 2026-11-21): o jogador desperta o cristal
    // do altar da sala e a plataforma sobe do pé do paredão, 100 m abaixo, durante a música inteira
    // da sala; os inimigos não param de vir até ela chegar. A subida segue a fita da música (TimeMusic.RoomTrack, até o fim do ápice da
    // faixa, Track.EndAt; a música fica em 1,0x); sem música, FallbackLength segundos. Posto pelo
    // gerador do Bosque no objeto da sala, ligado ao CargoLift da torre. Na metade da subida (CombatBalance.MiniBossAt)
    // o Golem Ancião (MiniBoss) sai do chão com barra de chefe (pedido do usuário em 2026-11-25); a sala só acaba com a
    // plataforma no alto e ele morto.
    public class LiftObjective : RoomObjective
    {
        public CargoLift Lift;

        [Tooltip("Altar do cristal (onde o jogador aperta G)")]
        public Transform Lever;

        [Tooltip("Distância do altar para poder despertar o cristal (m)")]
        public float Radius = 3.4f;

        [Tooltip("Duração da subida sem música (s)")]
        public float FallbackLength = 161f;

        [Tooltip("Mini-chefe que sai do chão no meio da subida (o Golem Ancião); vazio = sem mini-chefe")]
        public EnemyDefinition MiniBoss;

        RoomManager m_Room;
        bool m_Activated;
        bool m_Combat;
        bool m_Complete;
        float m_Progress;
        float m_LastTime = -1f;
        float m_Left = -1f;
        float m_Timer;
        bool m_Arrived;
        bool m_MiniBossCalled;
        bool m_MiniBossDone;
        Health m_MiniBoss;

        public override bool Activated => m_Activated;
        public override bool Complete => m_Complete;
        public override string StartText => "Desperte o cristal do elevador";
        public override string Text => m_Arrived && MiniBossAlive
            ? $"Derrote o {(MiniBoss && !string.IsNullOrEmpty(MiniBoss.DisplayName) ? MiniBoss.DisplayName : "mini-chefe")}"
            : "Aguente até o elevador chegar";
        public override int Count => m_Combat && !m_Complete && !m_Arrived && m_Left >= 0f ? Mathf.CeilToInt(m_Left) : -1;

        // O mini-chefe já chamado e ainda vivo (ou saindo do chão)
        bool MiniBossAlive => m_MiniBossCalled && !m_MiniBossDone && (m_MiniBoss == null || m_MiniBoss.CurrentHealth > 0f);

        // De 0 (no pé do paredão) a 1 (no alto)
        public float Progress => m_Progress;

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

            if (!m_Combat || m_Complete)
                return;

            // Plataforma no alto: falta só o mini-chefe
            if (m_Arrived)
            {
                if (!MiniBossAlive)
                    m_Complete = true;
                return;
            }

            // A posição da plataforma é a da música da sala; quando a fita dá a volta (ou chega ao fim), chegou
            TimeMusic music = TimeMusic.Instance;
            if (music && m_Room && music.RoomTrack(m_Room.ArenaNumber, out float time, out float length, out float pitch) &&
                length > 1f)
            {
                if (m_LastTime > length * 0.8f && time < m_LastTime - 5f)
                    time = length;
                m_LastTime = time;
                m_Progress = Mathf.Max(m_Progress, Mathf.Clamp01(time / length));
                m_Left = Mathf.Max(0f, (length - time) / Mathf.Max(0.05f, pitch));
            }
            else
            {
                m_Timer += Time.deltaTime;
                m_Progress = Mathf.Clamp01(m_Timer / FallbackLength);
                m_Left = Mathf.Max(0f, FallbackLength - m_Timer);
            }

            // Meio da subida: o Golem Ancião sai do chão
            CombatBalance balance = m_Room ? m_Room.Balance : null;
            float at = balance ? balance.MiniBossAt : 0.5f;
            if (MiniBoss && !m_MiniBossCalled && m_Progress >= at && m_Room)
            {
                m_MiniBossCalled = true;
                m_Room.SpawnMiniBoss(MiniBoss, balance ? balance.MiniBossScale : 1.6f, health =>
                {
                    m_MiniBoss = health;
                    if (!health)
                        m_MiniBossDone = true;
                    else
                        health.OnDie += () => m_MiniBossDone = true;
                });
            }

            if (m_Progress >= 0.999f)
            {
                m_Progress = 1f;
                m_Arrived = true;
                if (Lift)
                    Lift.Arrived();
                if (!MiniBossAlive)
                    m_Complete = true;
            }
        }
    }
}
