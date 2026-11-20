using UnityEngine;

namespace Icaro
{
    // Pé-de-Musgo, chefe do Bosque (substitui o Rei Fungo): caçador de emboscada coberto de líquen. Ataques:
    // - Fase 1: salto esmagador (agacha, a sombra do pouso aparece no chão, cai e solta uma onda de terra para pular),
    //   agarrão (arma o braço e passa a garra num cone à frente; quem é pego fica sem controle e é arremessado) e
    //   arremesso de torrão (de longe, arranca um torrão do chão e joga em arco; a queda é marcada e espalha pedaços).
    // - Fase 2: rugido de esporos (ergue a cabeça e os olhos piscam; depois, nuvens de esporos com dano contínuo e vista
    //   curta); os cogumelos acesos do ombro são o ponto fraco (dano extra sempre; acertá-los no aviso do rugido
    //   interrompe e o atordoa); os saltos vêm em pares.
    // - Fase 3 (caçada): salta para a borda da arena e some na névoa, só os olhos aparecem; depois de alguns segundos,
    //   rosna (a seta de ameaça mostra de onde) e dá o bote. Alterna com os outros ataques.
    [CreateAssetMenu(menuName = "Ícaro/Chefe Pé-de-Musgo", fileName = "Chefe_PeDeMusgo")]
    public class PeDeMusgoDefinition : BossDefinition
    {
        // Música da luta em trechos (chefe_trechos.py, 2026-11-20): a entrada, a virada de saída de cada fase, a ponte
        // para a fase 2, a fuga para a fase 3 (ele some e volta atacando na batida do clímax) e o fim
        public PeDeMusgoDefinition()
        {
            Music = new BossMusicTrack
            {
                Folder = "Musica/Chefes/PeDeMusgo",
                Bpm = 170f,
                BeatsPerBar = 4,
                TailBars = 3,
                Intro = "ChefeBosque_0_Entrada",
                Phases = new[]
                {
                    new BossMusicTrack.PhaseTrack { Loop = "ChefeBosque_1_Fase1", Out = "ChefeBosque_2_Saida1" },
                    new BossMusicTrack.PhaseTrack
                        { Into = "ChefeBosque_3_Ponte", Loop = "ChefeBosque_4_Fase2", Out = "ChefeBosque_5_Saida2" },
                    new BossMusicTrack.PhaseTrack { Into = "ChefeBosque_6_Fuga", Loop = "ChefeBosque_7_Fase3" },
                },
                Death = "ChefeBosque_8_Fim",
            };
        }

        [Header("Salto esmagador")]
        [Tooltip("Agachado antes de saltar (aviso, nunca abaixo de 60%)")]
        public float JumpWarning = 0.8f;
        public float JumpAirTime = 0.9f;
        public float JumpHeight = 7f;

        [Tooltip("A sombra do pouso aparece este tanto antes de cair")]
        public float ShadowLead = 1f;

        public float SlamRadius = 4.5f;
        public float SlamDamage = 30f;
        public float ShockwaveSpeed = 13f;
        public float ShockwaveDamage = 18f;

        [Tooltip("Aviso do segundo salto do par (fase 2 em diante), em fração do primeiro")]
        [Range(0.6f, 1f)] public float SecondJumpWarning = 0.75f;

        [Header("Agarrão")]
        [Tooltip("Só tenta o agarrão com o jogador até esta distância")]
        public float GrabTriggerDistance = 10f;
        public float GrabWarning = 0.8f;

        [Tooltip("Quanto avança no golpe (m)")]
        public float GrabLunge = 3.5f;
        public float GrabLungeTime = 0.22f;
        public float GrabRange = 6f;
        [Range(10f, 90f)] public float GrabHalfAngle = 50f;
        public float GrabDamage = 32f;

        [Tooltip("Sem controle depois de pego (s)")]
        public float GrabStun = 0.8f;

        [Tooltip("Velocidade do arremesso (para longe e para cima, m/s)")]
        public Vector2 GrabThrow = new Vector2(16f, 7f);

        [Header("Arremesso de torrão")]
        [Tooltip("Prefere o torrão com o jogador além desta distância")]
        public float ClodMinDistance = 12f;
        public float ClodWarning = 0.9f;
        public float ClodFlightTime = 1.3f;
        public float ClodRadius = 3f;
        public float ClodDamage = 24f;

        [Tooltip("Torrões por rajada (fase 1, 2, 3); arma o braço só no primeiro")]
        public Vector3Int ClodCount = new Vector3Int(3, 5, 7);

        [Tooltip("Segundos entre um torrão e o próximo da rajada (seguem o multiplicador)")]
        public float ClodChainInterval = 0.4f;

        [Tooltip("Os do meio caem à frente e dos lados do jogador, a esta distância (m), encurralando")]
        public float ClodBoxIn = 6f;

        [Tooltip("O último da rajada (de 3 ou mais) é maior: raio e dano multiplicados")]
        public float ClodFinalRadius = 1.6f;
        public float ClodFinalDamage = 1.3f;

        [Tooltip("Pedaços que espalham pelo chão na queda")]
        public int ClodShards = 6;
        public float ShardSpeed = 11f;
        public float ShardDamage = 8f;

        [Header("Chuva de pedras (fase 2 em diante)")]
        [Tooltip("Chance de escolher a chuva a cada ataque (fase 2+)")]
        [Range(0f, 1f)] public float RainChance = 0.22f;
        public float RainWarning = 1.1f;

        [Tooltip("O bloco sobe até o alto em (s)")]
        public float RainRise = 0.7f;
        public float RainHeight = 18f;
        public float RainBlockScale = 4f;

        [Tooltip("Torrões da chuva (fase 2, fase 3)")]
        public Vector2Int RainCount = new Vector2Int(9, 12);

        [Tooltip("Raio da área em volta do jogador onde caem (m)")]
        public float RainArea = 11f;
        public float RainRadius = 2.4f;
        public float RainDamage = 20f;

        [Tooltip("Distância mínima entre as quedas, em raios (acima de 2 sobram brechas)")]
        public float RainSpacing = 1.8f;

        [Tooltip("Voo dos torrões, do primeiro ao último (s)")]
        public Vector2 RainFlight = new Vector2(0.9f, 1.6f);

        [Header("Arremesso andando (fase 3)")]
        [Range(0f, 1f)] public float StalkChance = 0.2f;

        [Tooltip("Quanto tempo ronda arremessando (s)")]
        public float StalkTime = 5f;

        [Tooltip("Segundos entre os torrões")]
        public float StalkInterval = 0.9f;

        [Header("Castigo para quem foge")]
        [Tooltip("Com o jogador além desta distância por FarTime segundos, o próximo ataque é a rajada")]
        public float FarDistance = 25f;
        public float FarTime = 4f;

        [Header("Rugido de esporos (fase 2)")]
        public float RoarWarning = 1f;
        public float RoarTime = 1.2f;
        public int SporeClouds = 3;
        public float CloudRadius = 4f;
        public float CloudDuration = 8f;

        [Tooltip("Dano por segundo dentro da nuvem")]
        public float CloudDps = 9f;

        [Header("Ponto fraco (cogumelos do ombro)")]
        [Tooltip("Posição em relação aos pés (x para a direita dele, y altura); a frente vem do corpo")]
        public Vector2 WeakPointOffset = new Vector2(1.6f, 8.6f);
        public float WeakPointRadius = 0.9f;

        [Tooltip("Multiplica o dano de tiros nos cogumelos")]
        public float WeakPointMultiplier = 2f;

        [Tooltip("Atordoado ao ser acertado no aviso do rugido (s)")]
        public float StunTime = 2f;

        [Header("Caçada (fase 3)")]
        [Tooltip("Pulo até a borda da arena, em fração do raio do domo")]
        [Range(0.4f, 0.95f)] public float HuntEdge = 0.8f;
        public float HuntJumpAirTime = 0.9f;

        [Tooltip("Escondido antes do bote (s, sorteado)")]
        public Vector2 HuntHide = new Vector2(2f, 3f);

        [Tooltip("Rosnado e seta de ameaça antes do bote")]
        public float PounceWarning = 0.8f;
        public float PounceAirTime = 0.65f;
        public float PounceRadius = 3.8f;
        public float PounceDamage = 34f;
    }
}
