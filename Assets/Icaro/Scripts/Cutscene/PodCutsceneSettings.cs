using UnityEngine;

namespace Icaro
{
    // Ajustes da cutscene da cápsula (PodCutscene) num asset em Resources/PodCutsceneSettings (menu "Ícaro > Ajustes da
    // cutscene da cápsula"): tempos de cada trecho, resolução, tremor e volumes. Lido quando a cutscene começa.
    [CreateAssetMenu(menuName = "Ícaro/Ajustes da cutscene da cápsula", fileName = "PodCutsceneSettings")]
    public class PodCutsceneSettings : ScriptableObject
    {
        public const string ResourcePath = "PodCutsceneSettings";
        public const string AssetPath = "Assets/Icaro/Resources/PodCutsceneSettings.asset";

        [Header("Tempos (s): cenas separadas por cortes secos para o preto, sem som")]
        [Tooltip("Tela preta antes da primeira cena")]
        [Min(0f)] public float BlackStart = 2f;

        [Tooltip("Cena 1: a cápsula descendo na órbita, estrelas e zumbido baixo")]
        [Min(0.5f)] public float Orbit = 4.5f;

        [Tooltip("Fim da cena 1, antes do primeiro corte: a cápsula ganha velocidade, as primeiras fagulhas e o fogo " +
                 "de atrito surgem nas bordas da janela, o tremor cresce e o ruído sobe (0 = sem esse trecho)")]
        [Min(0f)] public float OrbitBuildUp = 4.5f;

        [Tooltip("Preto entre as cenas")]
        [Min(0f)] public float BlackBetween = 2f;

        [Tooltip("Cena 2: sirene, luz vermelha, fogo de atrito e as nuvens altas passando")]
        [Min(0.5f)] public float Reentry = 4.5f;

        [Tooltip("Cena 3: a floresta chegando, com o som crescendo; corta um instante antes da batida")]
        [Min(0.5f)] public float Fall = 6f;

        [Tooltip("Preto e silêncio depois do corte final, antes do terminal")]
        [Min(0f)] public float BlackEnd = 3f;

        [Header("Imagem")]
        [Tooltip("A cena é desenhada numa imagem menor e ampliada sem filtro (pixels grandes): 1 = resolução cheia, " +
                 "2 = metade, 3 = um terço")]
        [Range(1, 4)] public int PixelScale = 2;

        [Tooltip("Campo de visão da câmera dentro da cápsula")]
        [Range(35f, 80f)] public float FieldOfView = 52f;

        [Tooltip("Brilho (bloom) da cena")]
        [Range(0f, 3f)] public float Bloom = 1.3f;

        [Tooltip("Quantidade do fogo de atrito na janela (cenas 2 e 3), das fagulhas e do brilho quente no vidro: " +
                 "0 = sem fogo, 1 = o máximo. O fogo fica só nas bordas da janela, com o meio limpo.")]
        [Range(0f, 1.5f)] public float Fire = 0.35f;

        [Header("Tremor da câmera (posição em cm, giro em graus)")]
        public Vector2 OrbitShake = new Vector2(0.15f, 0.12f);

        [Tooltip("Cena 1: o tremor no fim do trecho em que a cápsula ganha velocidade")]
        public Vector2 OrbitBuildUpShake = new Vector2(0.7f, 0.55f);
        public Vector2 ReentryShake = new Vector2(1.1f, 0.9f);

        [Tooltip("Cena 3: o tremor cresce deste valor...")]
        public Vector2 FallShake = new Vector2(1.6f, 1.3f);

        [Tooltip("...até este, no corte final")]
        public Vector2 FallShakeEnd = new Vector2(4.2f, 3.4f);

        [Header("Sirene")]
        [Tooltip("Segundos de cada \"wiiu\" (a luz vermelha acende e apaga no mesmo ritmo)")]
        [Range(0.4f, 1.6f)] public float SirenPeriod = 0.85f;

        [Tooltip("Força da luz vermelha de emergência")]
        [Range(0f, 10f)] public float SirenLight = 1.2f;

        [Header("Volumes")]
        [Range(0f, 1f)] public float Master = 1f;
        [Range(0f, 1f)] public float Hum = 0.55f;
        [Range(0f, 1f)] public float Siren = 0.5f;
        [Range(0f, 1f)] public float Roar = 0.8f;
        [Range(0f, 1f)] public float Riser = 0.9f;

        static PodCutsceneSettings s_Current;

        // O asset de Resources; sem ele, uma cópia com os valores padrão
        public static PodCutsceneSettings Current
        {
            get
            {
                if (s_Current)
                    return s_Current;
                s_Current = Resources.Load<PodCutsceneSettings>(ResourcePath);
#if UNITY_EDITOR
                if (!s_Current)
                    s_Current = CreateAsset();
#endif
                if (!s_Current)
                    s_Current = CreateInstance<PodCutsceneSettings>();
                return s_Current;
            }
        }

        // Cena 1 inteira: a parte calma e a que ganha velocidade
        public float OrbitTotal => Orbit + OrbitBuildUp;

        public float Total => BlackStart + OrbitTotal + BlackBetween + Reentry + BlackBetween + Fall + BlackEnd;

#if UNITY_EDITOR
        public static PodCutsceneSettings CreateAsset()
        {
            var existing = UnityEditor.AssetDatabase.LoadAssetAtPath<PodCutsceneSettings>(AssetPath);
            if (existing)
                return existing;
            var settings = CreateInstance<PodCutsceneSettings>();
            UnityEditor.AssetDatabase.CreateAsset(settings, AssetPath);
            UnityEditor.AssetDatabase.SaveAssets();
            return settings;
        }
#endif
    }
}
