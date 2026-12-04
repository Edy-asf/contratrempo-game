using UnityEngine;

namespace Icaro
{
    // Sala 5 do Bosque, a Pedreira de Cristal ("veios vivos", pedido do usuário em 2026-11-21; refeita em 2026-11-25:
    // a versão que acelerava o tempo ficou desbalanceada e sem graça, escolha "veios como arma"). A sala tranca ao
    // entrar como as outras e dura a música dela. Veios de cristal brotam nas faces cortadas da pedreira e ficam acesos
    // como bombas: atirar num faz ele explodir, ferir os inimigos em volta e estourar em cadeia os acesos por perto
    // (CrystalVein). Novos veios brotam a cada SproutInterval (mais rápido com o multiplicador), até MaxLit acesos. Os
    // inimigos não param até a música acabar; entre eles, os Carrapatos e os Roedores de Cristal (ExtraEnemies), que
    // vêm caçar o jogador. No fim, os veios acesos se desfazem sem explodir.
    // Posto pelo gerador do Bosque no objeto da sala.
    public class QuarryObjective : RoomObjective
    {
        public CrystalVein[] Veins;

        [Tooltip("Inimigos a mais desta sala, somados à tabela dela (o Carrapato de Cristal)")]
        public CombatBalance.SpawnWeight[] Extra;

        [Tooltip("Veios que brotam quando a luta começa")]
        [Min(0)] public int StartLit = 4;

        [Tooltip("Máximo de veios acesos (ou brotando) ao mesmo tempo")]
        [Min(1)] public int MaxLit = 6;

        [Tooltip("Segundos entre um veio novo e o próximo, a 1,0x (encurta com o multiplicador)")]
        public float SproutInterval = 6f;

        [Tooltip("Duração sem música (s)")]
        public float FallbackLength = 150f;

        RoomManager m_Room;
        bool m_Combat;
        bool m_Complete;
        float m_Timer;
        float m_Sprout;
        float m_Left = -1f;
        float m_LastTime = -1f;
        float m_Progress;

        public override bool Activated => true;
        public override bool Complete => m_Complete;
        public override string StartText => "Atire nos veios para explodir os inimigos";
        public override string Text => "Aguente até a música acabar";
        public override int Count => m_Combat && !m_Complete && m_Left >= 0f ? Mathf.CeilToInt(m_Left) : -1;
        public override CombatBalance.SpawnWeight[] ExtraEnemies => Extra;

        // Veios acesos agora (para conferência)
        public int LitCount { get; private set; }

        void Awake() => m_Room = GetComponent<RoomManager>();

        public override void OnCombatBegin()
        {
            m_Combat = true;
            m_Sprout = 0f;
            for (int i = 0; i < StartLit; i++)
                SproutOne();
        }

        void Update()
        {
            if (!m_Combat || m_Complete)
                return;

            UpdateClock();
            if (m_Progress >= 0.999f)
            {
                m_Complete = true;
                if (Veins != null)
                    foreach (CrystalVein vein in Veins)
                        if (vein)
                            vein.Break(false);
                return;
            }

            float multiplier = TimeManager.Instance ? TimeManager.Instance.Multiplier : 1f;
            int active = 0;
            LitCount = 0;
            if (Veins != null)
                foreach (CrystalVein vein in Veins)
                {
                    if (!vein || vein.IsDormant)
                        continue;
                    active++;
                    if (vein.IsLit)
                        LitCount++;
                }

            // Veio novo de tempos em tempos
            m_Sprout += CombatTiming.DeltaTime * multiplier;
            if (m_Sprout >= SproutInterval && active < MaxLit)
            {
                m_Sprout = 0f;
                SproutOne();
            }
        }

        // Um veio apagado sorteado brota, espalhado pela pedreira (um pouco de preferência longe do jogador)
        void SproutOne()
        {
            if (Veins == null || Veins.Length == 0)
                return;
            CrystalVein best = null;
            float bestScore = float.MinValue;
            foreach (CrystalVein vein in Veins)
            {
                if (!vein || !vein.IsDormant)
                    continue;
                float distance = BossTarget.Exists ? Vector3.Distance(BossTarget.Feet, vein.transform.position) : 0f;
                float score = distance * 0.3f + Random.Range(0f, 40f);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = vein;
                }
            }

            if (best)
                best.Sprout();
        }

        // A duração é a da música da sala (TimeMusic.RoomTrack); sem música, FallbackLength
        void UpdateClock()
        {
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
        }
    }
}
