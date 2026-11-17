using Unity.FPS.Gameplay;
using UnityEngine;

namespace Icaro
{
    // Os primeiros segundos da run (decisão de 2026-11-16, área inicial do Bosque): o mundo começa andando, com o fogo,
    // a fumaça, a cachoeira e as plantas se mexendo, e, depois de 'Seconds' segundos com o jogador no controle, congela
    // com o efeito de sempre (TimeManager.FreezeWorld). Só quando a cena abre no começo da run: chegando por um portal ou
    // por um save (RunCarry.Arriving), ou com o jogador nascendo longe deste ponto, o mundo já começa parado. Posto pelo
    // gerador do Bosque no lugar onde o jogador nasce.
    [DefaultExecutionOrder(-50)]
    public class OpeningTimeRun : MonoBehaviour
    {
        [Tooltip("Segundos com o jogador no controle até o mundo congelar")]
        [Min(0f)] public float Seconds = 10f;

        [Tooltip("Só vale se o jogador nascer a até esta distância deste ponto (m)")]
        [Min(1f)] public float Radius = 40f;

        float m_Elapsed;
        bool m_Active;

        void Start()
        {
            TimeManager time = TimeManager.Instance;
            var player = FindAnyObjectByType<PlayerCharacterController>();
            if (!time || RunCarry.Arriving || !player ||
                (player.transform.position - transform.position).sqrMagnitude > Radius * Radius)
            {
                enabled = false;
                return;
            }

            time.WakeWorldQuiet();
            m_Active = true;
        }

        void Update()
        {
            if (!m_Active)
                return;
            TimeManager time = TimeManager.Instance;
            // Uma sala começou ou alguém já congelou o mundo: nada a fazer
            if (!time || time.Running || !time.WorldAwake)
            {
                enabled = false;
                return;
            }

            // Só conta com o jogo rodando e o jogador no controle (sem título, pausa, cutscene nem abertura)
            if (IntroSequence.Playing || PodCutscene.Running || Time.timeScale <= 0f ||
                GameMenus.Instance && GameMenus.Instance.IsOpen)
                return;
            m_Elapsed += Time.deltaTime;
            if (m_Elapsed < Seconds)
                return;
            time.FreezeWorld();
            enabled = false;
        }
    }
}
