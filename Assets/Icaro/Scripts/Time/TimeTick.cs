using UnityEngine;

namespace Icaro
{
    // Indício de que o tempo está acelerando (pedido do usuário em 2026-11-27: a música fica em 1,0x com qualquer
    // multiplicador, então o aviso vem de fora dela): durante a luta, um tique-taque de relógio baixinho por cima da
    // música. Começa a soar em StartAt, acelera com o multiplicador (TicksPerSecondAt1 vezes o multiplicador, no
    // máximo MaxTicksPerSecond) e fica um pouco mais alto perto do teto. Anda no relógio do mundo (CombatTiming): na
    // câmera lenta ele desacelera e na volta no tempo para. O TimeManager adiciona este componente.
    public class TimeTick : MonoBehaviour
    {
        [Tooltip("Multiplicador a partir do qual o tique-taque soa")]
        public float StartAt = 1.2f;

        [Tooltip("Tiques por segundo em 1,0x (multiplicado pelo multiplicador)")]
        public float TicksPerSecondAt1 = 1f;

        public float MaxTicksPerSecond = 5f;

        [Tooltip("Volume logo acima de StartAt e no teto do multiplicador")]
        public float VolumeLow = 0.08f;

        public float VolumeHigh = 0.22f;

        float m_Phase;
        bool m_Tock;

        void Update()
        {
            TimeManager time = TimeManager.Instance;
            if (!time || !time.Running)
            {
                m_Phase = 0f;
                return;
            }

            float multiplier = time.Multiplier;
            if (multiplier < StartAt)
            {
                m_Phase = 0f;
                return;
            }

            float rate = Mathf.Min(TicksPerSecondAt1 * multiplier, MaxTicksPerSecond);
            m_Phase += CombatTiming.DeltaTime * rate;
            if (m_Phase < 1f)
                return;
            m_Phase -= Mathf.Floor(m_Phase);

            float max = Mathf.Max(StartAt + 0.01f, time.MaxMultiplier);
            float volume = Mathf.Lerp(VolumeLow, VolumeHigh, Mathf.InverseLerp(StartAt, max, multiplier));
            UiSounds.Play(m_Tock ? TimeSounds.ClockTock : TimeSounds.ClockTick, volume);
            m_Tock = !m_Tock;
        }
    }
}
