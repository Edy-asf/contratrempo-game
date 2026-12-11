using UnityEngine;

namespace Icaro
{
    // Movimento da arma em sprite (WeaponSpriteHUD) num asset em Resources/WeaponMotionSettings, lido a cada frame:
    // mexer nele no Inspector durante o Play muda a arma na hora e o valor continua depois de sair do Play (e ao
    // recomeçar a run). Menu "Ícaro > Ajustes do movimento da arma" seleciona o asset (cria se não existir); no Play,
    // o botão do Inspector abaixa e levanta a arma para conferir.
    [CreateAssetMenu(menuName = "Ícaro/Ajustes do movimento da arma", fileName = "WeaponMotionSettings")]
    public class WeaponMotionSettings : ScriptableObject
    {
        public const string ResourcePath = "WeaponMotionSettings";
        public const string AssetPath = "Assets/Icaro/Resources/WeaponMotionSettings.asset";

        [Header("Abaixar e levantar (abertura, escolha de cartas)")]
        [Tooltip("Segundos para abaixar a arma (tempo sem escala: funciona com o jogo pausado)")]
        [Range(0.05f, 3f)] public float LowerTime = 0.65f;

        [Tooltip("Segundos para levantar a arma de volta")]
        [Range(0.05f, 4f)] public float LiftTime = 1.3f;

        [Tooltip("Onde a arma fica abaixada, em fração da altura do sprite (x para a direita, y para cima)")]
        public Vector2 LoweredOffset = new Vector2(0.4f, -1.2f);

        [Tooltip("Giro da arma abaixada (graus, anti-horário: o cano desce), em volta da mão")]
        [Range(-90f, 90f)] public float LoweredAngle = 32f;

        [Tooltip("Quanto o cano passa do ponto ao terminar de levantar, antes de assentar (0 = nada)")]
        [Range(0f, 4f)] public float LiftSettle = 1.8f;

        [Header("Troca e balanço")]
        [Tooltip("Segundos para a arma subir da borda ao trocar de arma")]
        [Range(0.05f, 2f)] public float RaiseTime = 0.25f;

        [Tooltip("Balanço ao andar (pixels do desenho em código, 160 de altura)")]
        [Range(0f, 30f)] public float BobAmount = 3f;

        [Tooltip("Giro do balanço correndo (graus no pico do passo; andando não gira)")]
        [Range(0f, 10f)] public float BobRoll = 2.1f;

        [Tooltip("Quanto o sprite atrasa ao virar a câmera (pixels do desenho em código por grau)")]
        [Range(0f, 8f)] public float SwayPerDegree = 0.6f;

        [Tooltip("Atraso máximo ao virar a câmera (pixels do desenho em código; x de lado, y de cima a baixo)")]
        public Vector2 SwayMax = new Vector2(28f, 18f);

        [Tooltip("Sobra da arma além do canto da tela (fração do tamanho): espaço para balançar para a esquerda e para " +
                 "cima sem abrir vão na borda; o meio da arma fica quase no mesmo lugar")]
        [Range(0f, 0.3f)] public float Overscan = 0.15f;

        [Tooltip("Giro da arma ao virar a câmera (graus por pixel de atraso de lado)")]
        [Range(0f, 1f)] public float SwayRoll = 0.15f;

        [Tooltip("Quão rápido o atraso alcança a câmera (maior = mais firme, menor = mais solto)")]
        [Range(1f, 30f)] public float SwaySmoothing = 10f;

        [Header("Correndo (a arma vem para perto, desce e tomba para dentro)")]
        [Tooltip("Tamanho correndo (1 = igual; cresce a partir do canto de baixo à direita, então avança para o meio)")]
        [Range(1f, 1.5f)] public float SprintScale = 1.1f;

        [Tooltip("Quanto desce correndo, em fração da altura do sprite")]
        [Range(0f, 0.5f)] public float SprintDrop = 0.08f;

        [Tooltip("Giro correndo (graus, anti-horário: o cano desce e vira para dentro), em volta da mão")]
        [Range(-30f, 30f)] public float SprintRoll = 7f;

        [Tooltip("Balanço ao correr, multiplicando o de andar")]
        [Range(1f, 5f)] public float SprintBobMultiplier = 2.8f;

        [Tooltip("Velocidade da transição entre a pose normal e a de correr")]
        [Range(1f, 30f)] public float SprintBlendSpeed = 8f;

        [Header("Correndo com duas armas (Ion akimbos; pedido do usuário em 2026-12-10)")]
        [Tooltip("Giro correndo com duas armas (graus; negativo = horário: o cano aponta para cima), no lugar do SprintRoll")]
        [Range(-80f, 30f)] public float AkimboSprintRoll = -38f;

        [Tooltip("Quanto desce correndo com duas armas, em fração da altura do sprite (no lugar do SprintDrop)")]
        [Range(0f, 0.5f)] public float AkimboSprintDrop = 0.14f;

        [Tooltip("Sobe e desce de cada arma correndo, preso ao vai e vem num arco de pêndulo (sobe nas pontas, desce " +
                 "no meio), em vezes o balanço de correr")]
        [Range(0f, 3f)] public float AkimboSwing = 0.5f;

        [Tooltip("Vai e vem de lado de cada arma correndo (o movimento principal: para fora e de volta), em vezes o " +
                 "balanço de correr")]
        [Range(0f, 3f)] public float AkimboSwingSide = 1f;

        [Tooltip("Giro de cada arma no vai e vem (graus), preso ao arco: na ponta de fora o cano tomba para dentro")]
        [Range(0f, 20f)] public float AkimboSwingRoll = 5f;

        [Tooltip("Atraso da arma esquerda em relação à direita no balanço (graus de fase; 180 = exatamente opostas, " +
                 "0 = juntas)")]
        [Range(0f, 180f)] public float AkimboPhaseOffset = 180f;

        [Header("Guarda baixa (perto de NPCs: a arma desce um pouco e tomba, sem sair da tela)")]
        [Tooltip("Tamanho com a guarda baixa (cresce a partir do canto de baixo à direita)")]
        [Range(1f, 1.5f)] public float GuardScale = 1.06f;

        [Tooltip("Quanto desce, em fração da altura do sprite")]
        [Range(0f, 0.5f)] public float GuardDrop = 0.12f;

        [Tooltip("Giro (graus, anti-horário: o cano desce e vira para dentro), em volta da mão")]
        [Range(-45f, 45f)] public float GuardRoll = 14f;

        [Tooltip("Segundos para baixar a guarda e para levantar de volta")]
        [Range(0.05f, 2f)] public float GuardTime = 0.35f;

        [Header("Deslizando (a arma desce, tomba mais e treme com o chão)")]
        [Tooltip("Tamanho deslizando (cresce a partir do canto de baixo à direita)")]
        [Range(1f, 1.5f)] public float SlideScale = 1f;

        [Tooltip("Quanto desce deslizando, em fração da altura do sprite")]
        [Range(0f, 0.5f)] public float SlideDrop = 0f;

        [Tooltip("Giro deslizando (graus, anti-horário: o cano desce e vira para dentro), em volta da mão")]
        [Range(-30f, 30f)] public float SlideRoll = 0f;

        [Tooltip("Tremor do atrito com o chão (pixels do desenho em código, na velocidade de correr)")]
        [Range(0f, 6f)] public float SlideShake = 1.2f;

        [Tooltip("Velocidade da transição para a pose de deslizar e de volta")]
        [Range(1f, 30f)] public float SlideBlendSpeed = 12f;

        [Header("Pulo e pouso (a arma sobe no pulo, fica um pouco alta no ar e afunda ao pousar)")]
        [Tooltip("Impulso para cima ao pular (fração da altura do sprite por segundo)")]
        [Range(0f, 3f)] public float JumpKick = 0.7f;

        [Tooltip("Quanto a arma fica mais alta enquanto está no ar (fração da altura do sprite)")]
        [Range(0f, 0.2f)] public float AirLift = 0.03f;

        [Tooltip("Impulso para baixo ao pousar, por m/s de queda (fração da altura do sprite por segundo)")]
        [Range(0f, 0.3f)] public float LandDip = 0.06f;

        [Tooltip("Teto do impulso do pouso")]
        [Range(0f, 3f)] public float LandDipMax = 0.9f;

        [Tooltip("Rigidez da mola que traz a arma de volta (maior = mais rápida)")]
        [Range(10f, 400f)] public float JumpSpring = 120f;

        [Tooltip("Amortecimento da mola (menor = balança mais antes de parar)")]
        [Range(1f, 40f)] public float JumpDamping = 14f;

        [Header("Atirando correndo ou deslizando (a arma sobe para a pose parada antes do tiro)")]
        [Tooltip("Velocidade da subida para a pose parada ao apertar o tiro (o tiro espera ela chegar)")]
        [Range(2f, 40f)] public float FireRaiseSpeed = 14f;

        [Tooltip("Segundos depois do último tiro, correndo, até a arma voltar à pose de correr")]
        [Range(0f, 1.5f)] public float FireSprintHold = 0.3f;

        static WeaponMotionSettings s_Current;

        // O asset de Resources; sem ele, uma cópia com os valores padrão
        public static WeaponMotionSettings Current
        {
            get
            {
                if (s_Current)
                    return s_Current;
                s_Current = Resources.Load<WeaponMotionSettings>(ResourcePath);
#if UNITY_EDITOR
                if (!s_Current)
                    s_Current = CreateAsset();
#endif
                if (!s_Current)
                    s_Current = CreateInstance<WeaponMotionSettings>();
                return s_Current;
            }
        }

#if UNITY_EDITOR
        public static WeaponMotionSettings CreateAsset()
        {
            var existing = UnityEditor.AssetDatabase.LoadAssetAtPath<WeaponMotionSettings>(AssetPath);
            if (existing)
                return existing;
            var settings = CreateInstance<WeaponMotionSettings>();
            UnityEditor.AssetDatabase.CreateAsset(settings, AssetPath);
            UnityEditor.AssetDatabase.SaveAssets();
            return settings;
        }
#endif
    }
}
