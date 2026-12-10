using UnityEngine;

namespace Icaro
{
    // Ajustes da mão das habilidades (AbilityHand): onde a mão fica na tela, os tempos de cada parte do gesto e o
    // tamanho da esfera de energia na palma. Mexer no asset durante o Play muda na hora (menu "Ícaro > Ajustes da mão
    // das habilidades").
    public enum HandArt
    {
        Palma,
        DiscoSegurando,
        DiscoSoltou,
    }

    public class AbilityHandSettings : ScriptableObject
    {
        public const string ResourcePath = "AbilityHandSettings";
        const string AssetPath = "Assets/Icaro/Resources/AbilityHandSettings.asset";

        [Header("Ajuste")]
        [Tooltip("Com o jogo rodando, segura a mão parada na tela com a esfera cheia (a arma abaixa) para acertar posição, " +
                 "tamanho, palma e esfera; desmarcar antes de jogar")]
        public bool Preview;
        [Tooltip("Qual desenho a prévia mostra")]
        public HandArt PreviewArt = HandArt.Palma;

        [Header("Desenho (Resources/Maos/palma.png: composição 16:9 de tela inteira, fundo transparente)")]
        [Tooltip("Altura da imagem em fração da altura da tela (1 = tela inteira, como as armas; a mão fica um pouco menor)")]
        [Range(0.3f, 2f)] public float Height = 0.78f;
        [Tooltip("Deslocamento da imagem (fração da altura da tela; x para a direita, y para cima)")]
        public Vector2 Offset = new Vector2(-0.18f, -0.08f);
        [Tooltip("Centro da palma na imagem (0 a 1 a partir do canto de baixo à esquerda): a esfera nasce aí")]
        public Vector2 Palm = new Vector2(0.445f, 0.48f);
        [Tooltip("Ponto da imagem em volta do qual a mão gira (o pulso, perto da borda de baixo)")]
        public Vector2 Pivot = new Vector2(0.29f, 0f);

        [Header("Arma")]
        [Range(0.02f, 1f)] public float WeaponLowerTime = 0.18f;
        [Range(0.05f, 1.5f)] public float WeaponRaiseTime = 0.6f;

        [Header("Entrar")]
        [Range(0.02f, 1f)] public float RiseTime = 0.28f;
        [Tooltip("De onde a mão vem (fração da altura da tela) e o giro inicial")]
        public Vector2 RiseFrom = new Vector2(-0.25f, -0.9f);
        [Range(-90f, 90f)] public float RiseAngle = 25f;
        [Range(0f, 3f)] public float RiseOvershoot = 1.2f;

        [Header("Carregar")]
        [Tooltip("Segundos da esfera da Singularidade crescendo na palma antes do lançamento")]
        [Range(0.1f, 1.5f)] public float SingularityCharge = 0.7f;
        [Tooltip("A mão recua um pouco (cresce) enquanto carrega")]
        [Range(0.9f, 1.2f)] public float ChargeScale = 1.04f;
        [Tooltip("Tremor da mão com a carga cheia (fração da altura da tela)")]
        [Range(0f, 0.03f)] public float ChargeShake = 0.006f;

        [Header("Soltar")]
        [Range(0.02f, 0.5f)] public float PushTime = 0.12f;
        [Tooltip("Empurrão para a frente: deslocamento (fração da tela), escala (menor = mais longe) e giro")]
        public Vector2 PushOffset = new Vector2(0.05f, 0.07f);
        [Range(0.6f, 1.1f)] public float PushScale = 0.88f;
        [Range(-45f, 45f)] public float PushAngle = -7f;
        [Tooltip("Coice do Canhão de Plasma (para trás e para cima) no lugar do empurrão")]
        public Vector2 KickOffset = new Vector2(-0.03f, 0.1f);
        [Range(0.9f, 1.4f)] public float KickScale = 1.1f;
        [Range(-45f, 45f)] public float KickAngle = 12f;
        [Range(0.02f, 1f)] public float SettleTime = 0.26f;
        [Range(0f, 1f)] public float HoldTime = 0.15f;

        [Header("Sair")]
        [Tooltip("A mão desce para o centro, onde a mão esquerda da arma aparece segurando o guarda-mão, girando para a " +
                 "direita como o braço da arma: parece o mesmo braço voltando para a arma enquanto ela sobe")]
        [Range(0.02f, 1f)] public float ExitTime = 0.34f;
        public Vector2 ExitTo = new Vector2(0.62f, -0.8f);
        [Range(-90f, 90f)] public float ExitAngle = -30f;

        [Header("Esfera na palma")]
        [Tooltip("Tamanho da esfera (1 = o da carga do Plasma a 0,75 m da câmera)")]
        [Range(0.2f, 4f)] public float OrbScale = 3f;
        [Tooltip("Quanto a esfera fica na frente da mão (fração da distância até a câmera); negativo = atrás da mão, " +
                 "aparecendo pelas laterais da palma")]
        [Range(-0.6f, 0.6f)] public float OrbForward = -0.12f;

        [Header("Disco de Caça (Maos/disco_segurando.png e Maos/disco_soltou.png)")]
        [Tooltip("Centro do disco no desenho da mão segurando (0 a 1 a partir do canto de baixo à esquerda): o disco 3D " +
                 "sai daí")]
        public Vector2 DiscPoint = new Vector2(0.625f, 0.6f);
        [Tooltip("Centro da mão aberta no desenho dela (onde o disco é pego na volta)")]
        public Vector2 OpenPoint = new Vector2(0.48f, 0.56f);
        [Tooltip("O arremesso é um movimento só, como o de um frisbee: a mão aparece de baixo, mais para o centro e " +
                 "girada para a direita, e sobe deslizando para a esquerda e girando para a esquerda. Tempo total da varrida")]
        [Range(0.08f, 1f)] public float DiscSweepTime = 0.55f;
        [Tooltip("Começo: deslocamento (fração da tela; x positivo = direita) e giro (negativo = apontando para a direita)")]
        public Vector2 DiscStartOffset = new Vector2(0.26f, -0.75f);
        [Range(-90f, 90f)] public float DiscStartAngle = -40f;
        [Tooltip("Fim da varrida: para onde a mão chega e o giro (positivo = para a esquerda)")]
        public Vector2 DiscEndOffset = new Vector2(-0.2f, 0.02f);
        [Range(-90f, 90f)] public float DiscEndAngle = 22f;
        [Range(0.6f, 1.3f)] public float DiscEndScale = 0.95f;
        [Tooltip("Em que fração da varrida o disco sai (o desenho troca para a mão aberta)")]
        [Range(0.1f, 1f)] public float DiscReleaseAt = 0.68f;
        [Tooltip("Quanto a subida vai na frente do deslize: 1 = juntos; maior = sobe primeiro e varre depois")]
        [Range(1f, 4f)] public float DiscRiseLead = 2f;
        [Tooltip("A mão aberta fica no fim do arremesso antes de sair")]
        [Range(0f, 0.5f)] public float DiscFollowTime = 0.08f;
        [Tooltip("Saída depois do arremesso: a mão aberta volta para o centro e desce até onde a mão esquerda da arma " +
                 "aparece, como na saída da palma")]
        [Range(0.02f, 1f)] public float DiscExitTime = 0.36f;
        public Vector2 DiscExitTo = new Vector2(0.62f, -0.8f);
        [Range(-90f, 90f)] public float DiscExitAngle = -30f;

        [Tooltip("Na volta do disco a mão aberta sobe para pegar e fecha nele (o tiro interrompe)")]
        public bool DiscCatch = true;
        [Tooltip("Segundos antes da chegada do disco em que a mão começa a subir")]
        [Range(0.05f, 0.6f)] public float CatchLead = 0.3f;
        [Range(0.02f, 0.5f)] public float CatchRiseTime = 0.16f;
        [Tooltip("Tranco do disco batendo na mão: deslocamento, giro e quanto tempo segura antes de sair")]
        public Vector2 CatchKickOffset = new Vector2(-0.03f, -0.07f);
        [Range(-45f, 45f)] public float CatchKickAngle = 8f;
        [Range(0f, 0.6f)] public float CatchHoldTime = 0.2f;

        static AbilityHandSettings s_Current;

        public static AbilityHandSettings Current
        {
            get
            {
                if (s_Current)
                    return s_Current;
                s_Current = Resources.Load<AbilityHandSettings>(ResourcePath);
#if UNITY_EDITOR
                if (!s_Current)
                    s_Current = CreateAsset();
#endif
                if (!s_Current)
                    s_Current = CreateInstance<AbilityHandSettings>();
                return s_Current;
            }
        }

#if UNITY_EDITOR
        public static AbilityHandSettings CreateAsset()
        {
            var existing = UnityEditor.AssetDatabase.LoadAssetAtPath<AbilityHandSettings>(AssetPath);
            if (existing)
                return existing;
            var settings = CreateInstance<AbilityHandSettings>();
            UnityEditor.AssetDatabase.CreateAsset(settings, AssetPath);
            UnityEditor.AssetDatabase.SaveAssets();
            return settings;
        }
#endif
    }
}
