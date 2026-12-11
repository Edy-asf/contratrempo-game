using UnityEngine;

namespace Icaro
{
    // Pose do braço mostrada na prévia do ajuste
    public enum MeleePose
    {
        Armado,
        Estendido,
    }

    // Ficha do soco e do parry (PlayerMelee, MeleeArm; pedido do usuário em 2026-12-08): dano, alcance, janela do parry,
    // o tiro rebatido e os tempos e poses do braço na tela. Asset em Resources/MeleeSettings (criado sozinho no Editor),
    // lido a cada uso: mexer no Inspector durante o Play muda na hora.
    public class MeleeSettings : ScriptableObject
    {
        public const string ResourcePath = "MeleeSettings";
        const string AssetPath = "Assets/Icaro/Resources/MeleeSettings.asset";

        [Header("Soco")]
        [Tooltip("Dano do soco (base; o multiplicador de dano do jogador entra por cima). Para comparar: um tiro da Agulha " +
                 "tira 30 e o Cascudo tem 420 na sala 1")]
        public float Damage = 200f;
        [Tooltip("Alcance do soco a partir dos olhos, em metros (até a borda do inimigo)")]
        [Range(1f, 6f)] public float Range = 3f;
        [Tooltip("Meio ângulo do cone do soco, em graus")]
        [Range(10f, 90f)] public float Angle = 50f;
        [Tooltip("Segundos entre um soco e o próximo (contados do aperto)")]
        [Range(0.1f, 2f)] public float Cooldown = 0.5f;
        [Tooltip("Knockback: quantos metros o soco joga o inimigo para trás (sai rápido e freia até parar). Chefes, Golems " +
                 "e a Flor-canhão não se mexem")]
        [Range(0f, 15f)] public float KnockbackDistance = 4.5f;
        [Tooltip("Quanto tempo o inimigo leva deslizando até parar (segundos)")]
        [Range(0.05f, 1.5f)] public float KnockbackTime = 0.4f;
        [Tooltip("Quanto do knockback vai para cima nos voadores (0 = reto; os que andam no chão ficam sempre no chão)")]
        [Range(0f, 1f)] public float KnockbackLift = 0.3f;
        [Tooltip("Segundos de atordoamento depois do soco: o inimigo para de andar, mirar e atacar (o aviso em curso " +
                 "continua de onde parou). Mesmos que não se mexem com o knockback não são atordoados. 0 desliga")]
        [Range(0f, 3f)] public float StunTime = 0.9f;
        [Tooltip("Congelada da tela ao acertar um inimigo (segundos reais; 0 desliga)")]
        [Range(0f, 0.2f)] public float HitStop = 0.04f;
        [Tooltip("Tremor da câmera ao acertar (0 a 1)")]
        [Range(0f, 1f)] public float HitShake = 0.18f;

        [Header("Parry (rebater tiros)")]
        [Tooltip("Segundos, a partir do aperto, em que um tiro inimigo perto e na frente é rebatido")]
        [Range(0.05f, 0.5f)] public float ParryWindow = 0.2f;
        [Tooltip("Distância máxima do tiro até os olhos para rebater, em metros")]
        [Range(1f, 8f)] public float ParryRange = 3.5f;
        [Tooltip("Meio ângulo do cone do parry, em graus (mais largo que o do soco: perdoa tiros chegando de lado)")]
        [Range(10f, 120f)] public float ParryAngle = 75f;
        [Tooltip("Velocidade do tiro rebatido (m/s, tempo do jogador)")]
        public float ReflectSpeed = 55f;
        [Tooltip("Dano do tiro rebatido no inimigo que ele acerta (base; o multiplicador de dano do jogador entra por cima)")]
        public float ParryDamage = 220f;
        [Tooltip("Raio da explosão do tiro rebatido (m) e o dano nos outros inimigos dentro dele")]
        [Range(0f, 8f)] public float ParryBlastRadius = 3f;
        public float ParryBlastDamage = 80f;
        [Tooltip("Vida devolvida ao jogador por parry (0 desliga)")]
        public float ParryHeal = 15f;
        [Tooltip("Congelada da tela no parry (segundos reais; 0 desliga)")]
        [Range(0f, 0.4f)] public float ParryStop = 0.12f;
        [Range(0f, 1f)] public float ParryShake = 0.35f;

        [Header("Ajuste do braço")]
        [Tooltip("Com o jogo rodando, segura o braço parado na tela numa das poses (a arma abaixa) para acertar posição e " +
                 "tamanho; desmarcar antes de jogar")]
        public bool Preview;
        public MeleePose PreviewPose = MeleePose.Estendido;

        [Header("Desenho (Resources/Maos/soco_estendido.png: soco esticado, 16:9 de tela inteira, fundo transparente)")]
        [Tooltip("Altura da imagem em fração da altura da tela (1 = tela inteira, como as armas)")]
        [Range(0.3f, 2f)] public float Height = 1f;
        [Tooltip("Deslocamento da imagem esticada (fração da altura da tela; x para a direita, y para cima)")]
        public Vector2 Offset = Vector2.zero;
        [Tooltip("Ponto da imagem em volta do qual o braço gira e cresce (0 a 1; o ombro, na borda de baixo à esquerda)")]
        public Vector2 Pivot = new Vector2(0.2f, 0f);

        [Header("Arma")]
        [Tooltip("A arma desce rápido para o braço entrar (segundos para descer e para voltar)")]
        [Range(0.02f, 0.4f)] public float WeaponLowerTime = 0.07f;
        [Range(0.05f, 0.6f)] public float WeaponRaiseTime = 0.18f;

        [Header("Movimento (um desenho só, mexido por código; segundos no tempo do jogador)")]
        [Tooltip("De onde o braço entra (fora da tela, embaixo à esquerda): deslocamento, giro e escala")]
        public Vector2 EnterFrom = new Vector2(-0.75f, -0.85f);
        [Range(-60f, 60f)] public float EnterAngle = 12f;
        [Range(0.5f, 2.5f)] public float EnterScale = 1.4f;
        [Tooltip("Entrada até a pose armada")]
        [Range(0.01f, 0.3f)] public float WindupTime = 0.06f;
        [Tooltip("Pose armada: o punho recolhido embaixo à esquerda e perto da câmera (maior), antes da estocada")]
        public Vector2 CockOffset = new Vector2(-0.5f, -0.4f);
        [Range(-60f, 60f)] public float CockAngle = -4f;
        [Range(0.5f, 2.5f)] public float CockScale = 1.35f;
        [Tooltip("Pausa armado antes de soltar (0 = direto)")]
        [Range(0f, 0.2f)] public float CockHold = 0.02f;
        [Tooltip("Estocada da pose armada até a esticada (o acerto sai no fim dela); passa um pouco do ponto, encolhendo")]
        [Range(0.01f, 0.3f)] public float ThrustTime = 0.065f;
        public Vector2 ThrustOffset = new Vector2(0.025f, 0.02f);
        [Range(0.5f, 1.2f)] public float ThrustScale = 0.93f;
        [Tooltip("Esticamento na direção do soco no meio da estocada (0 = nenhum): o braço parece mais rápido")]
        [Range(0f, 0.3f)] public float ThrustStretch = 0.08f;
        [Tooltip("Segura esticado, voltando ao desenho e assentando")]
        [Range(0f, 0.4f)] public float HoldTime = 0.08f;
        [Tooltip("Recolhe para fora da tela, embaixo à esquerda, acelerando")]
        [Range(0.02f, 0.5f)] public float RetractTime = 0.16f;
        public Vector2 ExitTo = new Vector2(-0.7f, -0.9f);
        [Range(-60f, 60f)] public float ExitAngle = 12f;
        [Range(0.5f, 2.5f)] public float ExitScale = 1.3f;
        [Tooltip("Tranco do braço ao acertar (fração da altura da tela)")]
        [Range(0f, 0.1f)] public float ImpactShake = 0.025f;

        static MeleeSettings s_Current;

        public static MeleeSettings Current
        {
            get
            {
                if (s_Current)
                    return s_Current;
                s_Current = Resources.Load<MeleeSettings>(ResourcePath);
#if UNITY_EDITOR
                if (!s_Current)
                    s_Current = CreateAsset();
#endif
                if (!s_Current)
                    s_Current = CreateInstance<MeleeSettings>();
                return s_Current;
            }
        }

#if UNITY_EDITOR
        [UnityEditor.MenuItem("Ícaro/Ajustes do soco e parry")]
        static void Select() => UnityEditor.Selection.activeObject = CreateAsset();

        public static MeleeSettings CreateAsset()
        {
            var existing = UnityEditor.AssetDatabase.LoadAssetAtPath<MeleeSettings>(AssetPath);
            if (existing)
                return existing;
            var settings = CreateInstance<MeleeSettings>();
            UnityEditor.AssetDatabase.CreateAsset(settings, AssetPath);
            UnityEditor.AssetDatabase.SaveAssets();
            return settings;
        }
#endif
    }
}
