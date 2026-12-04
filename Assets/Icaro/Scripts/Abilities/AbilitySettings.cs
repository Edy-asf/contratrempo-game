using UnityEngine;

namespace Icaro
{
    // Ajustes das habilidades ativas num asset em Resources/AbilitySettings, lido a cada uso: mexer nele no Inspector
    // durante o Play muda na hora e o valor fica. Menu "Ícaro > Ajustes das habilidades" seleciona o asset (cria se não
    // existir).
    [CreateAssetMenu(menuName = "Ícaro/Ajustes das habilidades", fileName = "AbilitySettings")]
    public class AbilitySettings : ScriptableObject
    {
        public const string ResourcePath = "AbilitySettings";
        public const string AssetPath = "Assets/Icaro/Resources/AbilitySettings.asset";

        [Header("Teste")]
        [Tooltip("O jogador já começa com as duas habilidades de tempo (para mostrar sem passar pela loja)")]
        public bool StartWithAll;

        [Header("Voltar no tempo")]
        public string RewindName = "Retorno de Kairós";
        [TextArea] public string RewindDescription =
            "Volta {0} segundos no tempo: sua vida, o multiplicador, os inimigos e os tiros voltam a como estavam. " +
            "Quem morreu nesse trecho volta à vida. Só durante a luta.";
        [Tooltip("Segundos que o tempo volta")] [Min(0.5f)] public float RewindSeconds = 4f;
        [Tooltip("Duração da volta na tela (segundos reais; tudo corre de trás para frente)")]
        [Min(0.2f)] public float RewindPlayback = 0.9f;
        [Min(1f)] public float RewindCooldown = 40f;
        [Tooltip("Intervalo da gravação (segundos)")] [Range(0.02f, 0.2f)] public float RecordInterval = 0.05f;
        public int RewindPrice = 140;
        [Tooltip("Aviso de dano rápido (RewindHint): dano levado nos últimos RewindSeconds, em fração da vida máxima, que " +
                 "fecha a borda vermelha na tela")]
        [Range(0.05f, 1f)] public float RewindHintDamage = 0.3f;
        [Tooltip("Segundos mínimos entre dois avisos")] [Min(1f)] public float RewindHintCooldown = 8f;
        [Tooltip("Força da borda vermelha na tela (0 desliga)")] [Range(0f, 1f)] public float RewindHintVignette = 0.6f;

        [Header("Câmera lenta")]
        public string SlowName = "Fôlego de Kairós";
        [TextArea] public string SlowDescription =
            "Por {0} segundos o mundo fica {1}x mais lento e você não: inimigos, tiros e o multiplicador quase param. " +
            "Só durante a luta.";
        [Tooltip("Segundos com o mundo lento (sem contar as rampas)")] [Min(0.5f)] public float SlowDuration = 4f;
        [Tooltip("Velocidade do mundo durante a habilidade (1 = normal)")] [Range(0.05f, 0.9f)] public float SlowSpeed = 0.2f;
        [Min(0.01f)] public float SlowRampIn = 0.25f;
        [Min(0.01f)] public float SlowRampOut = 0.6f;
        [Min(1f)] public float SlowCooldown = 35f;
        public int SlowPrice = 120;

        // Dano das habilidades abaixo: o valor base vezes o multiplicador de dano dos tiros (itens de dano e Coração
        // Aeônida; PlayerStats.DamageMultiplier). Para comparar: um tiro da Agulha tira 30 e o Cascudo tem 420 na sala 1.

        [Header("Singularidade (granada de energia)")]
        public string SingularityName = "Singularidade";
        [TextArea] public string SingularityDescription =
            "Lança uma esfera de energia que para onde cair e puxa os inimigos a até {0} m, inclusive os voadores, e " +
            "depois explode.";
        [Tooltip("Velocidade do arremesso (m/s) e quanto sobe no começo")] public float SingularityThrowSpeed = 20f;
        public float SingularityThrowLift = 5f;
        [Tooltip("Altura em que flutua depois de parar (m)")] public float SingularityHover = 1.2f;
        [Tooltip("Raio e duração do puxão")] public float SingularityPullRadius = 10f;
        public float SingularityPullTime = 1.2f;
        [Tooltip("Velocidade do puxão no centro e na borda (m/s)")] public float SingularityPullSpeed = 11f;
        public float SingularityPullEdgeSpeed = 4f;
        [Tooltip("Raio e dano da explosão")] public float SingularityBlastRadius = 3.5f;
        public float SingularityDamage = 160f;
        [Min(1f)] public float SingularityCooldown = 18f;
        public int SingularityPrice = 110;

        [Header("Disco de Caça")]
        public string GlaiveName = "Disco de Caça";
        [TextArea] public string GlaiveDescription =
            "Lança um disco no inimigo mais perto da mira. Ele ricocheteia em até {0} inimigos próximos, cada vez mais " +
            "forte, e volta para você.";
        [Tooltip("Zona em volta da mira para o primeiro alvo, em fração da altura da tela (fora dos cantos)")]
        [Range(0.05f, 0.5f)] public float GlaiveAimZone = 0.28f;
        [Tooltip("Alcance do primeiro alvo e dos ricochetes (m)")] public float GlaiveRange = 45f;
        public float GlaiveBounceRange = 16f;
        [Min(1)] public int GlaiveTargets = 4;
        public float GlaiveSpeed = 38f;
        public float GlaiveDamage = 90f;
        [Tooltip("Dano a mais a cada ricochete (0,1 = +10%)")] public float GlaiveBounceBonus = 0.1f;
        [Min(1f)] public float GlaiveCooldown = 9f;
        public int GlaivePrice = 100;

        [Header("Sobrecarga")]
        public string OverdriveName = "Sobrecarga";
        [TextArea] public string OverdriveDescription =
            "Por {0} segundos a mira trava em qualquer inimigo da tela, a arma causa {1}x o dano e a munição não acaba.";
        [Min(0.5f)] public float OverdriveDuration = 4f;
        public float OverdriveDamage = 2f;
        [Tooltip("Zona da mira durante a Sobrecarga (fração da altura da tela; 1 cobre a tela inteira)")]
        public float OverdriveAimZone = 1.2f;
        [Min(1f)] public float OverdriveCooldown = 45f;
        public int OverdrivePrice = 150;

        [Header("Canhão de Plasma")]
        public string PlasmaName = "Canhão de Plasma";
        [TextArea] public string PlasmaDescription =
            "Segure para carregar e solte para disparar uma esfera de plasma que explode a até {0} m do impacto.";
        [Tooltip("Segundos para a carga completa")] [Min(0.1f)] public float PlasmaChargeTime = 0.9f;
        [Tooltip("Fração do dano e do raio com a carga mínima (soltar logo)")] [Range(0.1f, 1f)]
        public float PlasmaMinCharge = 0.35f;
        public float PlasmaSpeed = 46f;
        public float PlasmaRange = 90f;
        public float PlasmaBlastRadius = 7f;
        public float PlasmaDamage = 420f;
        [Min(1f)] public float PlasmaCooldown = 14f;
        public int PlasmaPrice = 120;

        [Header("Pisão Sísmico")]
        public string StompName = "Pisão Sísmico";
        [TextArea] public string StompDescription =
            "Pisa forte no chão: dano e empurrão em quem estiver a até {0} m e os tiros inimigos perto somem. No ar, " +
            "você para e desce de uma vez.";
        public float StompRadius = 12f;
        public float StompDamage = 40f;
        [Tooltip("Velocidade inicial do empurrão (m/s) e quanto dura")] public float StompPush = 20f;
        public float StompPushTime = 0.45f;
        [Tooltip("Velocidade da investida até o chão (m/s) e o tempo máximo dela")] public float StompDiveSpeed = 45f;
        public float StompDiveMaxTime = 1.5f;
        [Min(1f)] public float StompCooldown = 15f;
        public int StompPrice = 90;

        [Header("Égide")]
        public string AegisName = "Égide";
        [TextArea] public string AegisDescription = "Fica imortal por {0} segundos: nenhum dano tira a sua vida.";
        [Min(0.5f)] public float AegisDuration = 4f;
        [Min(1f)] public float AegisCooldown = 50f;
        public int AegisPrice = 140;

        [Header("Eco Holográfico")]
        public string DecoyName = "Eco Holográfico";
        [TextArea] public string DecoyDescription =
            "Deixa um holograma seu onde você está e esquiva para o lado em que estiver andando. Os inimigos a até {0} m " +
            "dele o perseguem por {1} segundos. Chefes não caem nessa.";
        [Tooltip("Esquiva automática ao soltar o holograma: distância (m) e duração (s), na direção das teclas de " +
                 "movimento (parado: para trás)")]
        public float DecoyDodgeDistance = 6f;
        public float DecoyDodgeTime = 0.2f;
        public float DecoyRadius = 15f;
        public float DecoyDuration = 5f;
        [Tooltip("Vida do holograma (some antes se apanhar demais)")] public float DecoyHealth = 300f;
        [Tooltip("Segundos que os inimigos ficam confusos quando ele some")] public float DecoyConfusion = 0.5f;
        [Min(1f)] public float DecoyCooldown = 28f;
        public int DecoyPrice = 110;

        // Todas as habilidades à venda, na ordem da loja e do menu de teste
        public static readonly AbilityType[] All =
        {
            AbilityType.TimeRewind, AbilityType.TimeSlow, AbilityType.Singularity, AbilityType.Glaive,
            AbilityType.Overdrive, AbilityType.PlasmaCannon, AbilityType.Stomp, AbilityType.Aegis, AbilityType.Decoy,
        };

        public string NameOf(AbilityType type) => type switch
        {
            AbilityType.TimeRewind => RewindName,
            AbilityType.TimeSlow => SlowName,
            AbilityType.Singularity => SingularityName,
            AbilityType.Glaive => GlaiveName,
            AbilityType.Overdrive => OverdriveName,
            AbilityType.PlasmaCannon => PlasmaName,
            AbilityType.Stomp => StompName,
            AbilityType.Aegis => AegisName,
            AbilityType.Decoy => DecoyName,
            _ => "",
        };

        public string DescriptionOf(AbilityType type) => type switch
        {
            AbilityType.TimeRewind => string.Format(RewindDescription, RewindSeconds.ToString("0.#")),
            AbilityType.TimeSlow => string.Format(SlowDescription, SlowDuration.ToString("0.#"),
                (1f / Mathf.Max(0.01f, SlowSpeed)).ToString("0.#")),
            AbilityType.Singularity => string.Format(SingularityDescription, SingularityPullRadius.ToString("0.#")),
            AbilityType.Glaive => string.Format(GlaiveDescription, GlaiveTargets),
            AbilityType.Overdrive => string.Format(OverdriveDescription, OverdriveDuration.ToString("0.#"),
                OverdriveDamage.ToString("0.#")),
            AbilityType.PlasmaCannon => string.Format(PlasmaDescription, PlasmaBlastRadius.ToString("0.#")),
            AbilityType.Stomp => string.Format(StompDescription, StompRadius.ToString("0.#")),
            AbilityType.Aegis => string.Format(AegisDescription, AegisDuration.ToString("0.#")),
            AbilityType.Decoy => string.Format(DecoyDescription, DecoyRadius.ToString("0.#"),
                DecoyDuration.ToString("0.#")),
            _ => "",
        };

        public float CooldownOf(AbilityType type) => type switch
        {
            AbilityType.TimeRewind => RewindCooldown,
            AbilityType.TimeSlow => SlowCooldown,
            AbilityType.Singularity => SingularityCooldown,
            AbilityType.Glaive => GlaiveCooldown,
            AbilityType.Overdrive => OverdriveCooldown,
            AbilityType.PlasmaCannon => PlasmaCooldown,
            AbilityType.Stomp => StompCooldown,
            AbilityType.Aegis => AegisCooldown,
            AbilityType.Decoy => DecoyCooldown,
            _ => 1f,
        };

        public int PriceOf(AbilityType type) => type switch
        {
            AbilityType.TimeRewind => RewindPrice,
            AbilityType.TimeSlow => SlowPrice,
            AbilityType.Singularity => SingularityPrice,
            AbilityType.Glaive => GlaivePrice,
            AbilityType.Overdrive => OverdrivePrice,
            AbilityType.PlasmaCannon => PlasmaPrice,
            AbilityType.Stomp => StompPrice,
            AbilityType.Aegis => AegisPrice,
            AbilityType.Decoy => DecoyPrice,
            _ => 0,
        };

        // Cor de cada habilidade no visor e na loja
        public static Color ColorOf(AbilityType type) => type switch
        {
            AbilityType.TimeRewind => new Color(0.35f, 0.95f, 1f),
            AbilityType.TimeSlow => new Color(0.72f, 0.55f, 1f),
            AbilityType.Singularity => new Color(0.4f, 1f, 0.95f),
            AbilityType.Glaive => new Color(0.55f, 1f, 0.6f),
            AbilityType.Overdrive => new Color(1f, 0.75f, 0.25f),
            AbilityType.PlasmaCannon => new Color(0.45f, 0.75f, 1f),
            AbilityType.Stomp => new Color(1f, 0.55f, 0.3f),
            AbilityType.Aegis => new Color(1f, 0.95f, 0.7f),
            AbilityType.Decoy => new Color(0.5f, 0.9f, 1f),
            _ => Color.white,
        };

        static AbilitySettings s_Current;

        public static AbilitySettings Current
        {
            get
            {
                if (s_Current)
                    return s_Current;
                s_Current = Resources.Load<AbilitySettings>(ResourcePath);
#if UNITY_EDITOR
                if (!s_Current)
                    s_Current = CreateAsset();
#endif
                if (!s_Current)
                    s_Current = CreateInstance<AbilitySettings>();
                return s_Current;
            }
        }

#if UNITY_EDITOR
        public static AbilitySettings CreateAsset()
        {
            var existing = UnityEditor.AssetDatabase.LoadAssetAtPath<AbilitySettings>(AssetPath);
            if (existing)
                return existing;
            var settings = CreateInstance<AbilitySettings>();
            UnityEditor.AssetDatabase.CreateAsset(settings, AssetPath);
            UnityEditor.AssetDatabase.SaveAssets();
            return settings;
        }
#endif
    }
}
