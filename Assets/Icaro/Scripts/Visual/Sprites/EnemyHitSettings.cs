using UnityEngine;

namespace Icaro
{
    // Reação dos inimigos em sprite ao levar dano (pedido do usuário em 2026-12-10: o piscar branco estourado era
    // forte demais e apagava o desenho). No EnemySpriteView, a cada acerto:
    // - tom: o corpo ganha uma cor por cima (sem perder o desenho) que some em degraus;
    // - contorno: a borda do sprite acende na mesma cor (shader Icaro/EnemySprite, _HitColor e _HitOutline);
    // - tranco: o sprite é empurrado para longe do jogador e se achata, numa mola que volta sozinha;
    // - força pelo golpe: a fração da vida máxima que o golpe tirou (golpes pesados reagem mais) e o crítico em âmbar;
    // - tiros seguidos: dentro de RapidWindow a reação de cada bala é menor, e a mola segura o tranco num teto, então
    //   armas rápidas fazem um tremor contínuo, sem pisca-pisca.
    // Asset em Resources/EnemyHitSettings (menu "Ícaro > Ajustes da reação dos inimigos ao dano"); mexer nele
    // durante o Play muda na hora.
    [CreateAssetMenu(menuName = "Ícaro/Ajustes da reação dos inimigos ao dano", fileName = "EnemyHitSettings")]
    public class EnemyHitSettings : ScriptableObject
    {
        public const string ResourcePath = "EnemyHitSettings";
        public const string AssetPath = "Assets/Icaro/Resources/EnemyHitSettings.asset";

        [Header("Força do golpe")]
        [Tooltip("Fração da vida máxima que um golpe precisa tirar para a reação mais forte (0,25 = um quarto da vida)")]
        [Range(0.01f, 1f)] public float HeavyFraction = 0.25f;
        [Tooltip("Força da reação do golpe mais fraco (0 a 1)")]
        [Range(0f, 1f)] public float MinStrength = 0.3f;
        [Tooltip("Crítico: a força vai junto por este fator (e a cor passa a ser a do crítico)")]
        [Range(1f, 3f)] public float CritBoost = 1.4f;

        [Header("Tiros seguidos")]
        [Tooltip("Segundos: um acerto até este tempo depois do anterior reage menos")]
        [Range(0f, 0.5f)] public float RapidWindow = 0.12f;
        [Tooltip("Quanto da força sobra nos acertos seguidos")]
        [Range(0f, 1f)] public float RapidScale = 0.45f;

        [Header("Tom e contorno")]
        [Tooltip("Cor que o corpo ganha (emissão por cima da cor do sprite; o desenho continua visível)")]
        [ColorUsage(false, true)] public Color TintColor = new Color(1.1f, 0.42f, 0.28f);
        [Tooltip("Cor no crítico")]
        [ColorUsage(false, true)] public Color CritTintColor = new Color(1.5f, 0.95f, 0.2f);
        [Tooltip("Quanto do tom entra no golpe mais forte (0 a 1; o fraco entra na proporção da força)")]
        [Range(0f, 1f)] public float TintAmount = 0.75f;
        [Tooltip("Cor do contorno aceso")]
        [ColorUsage(false, true)] public Color OutlineColor = new Color(2.2f, 0.75f, 0.4f);
        [Tooltip("Cor do contorno no crítico")]
        [ColorUsage(false, true)] public Color CritOutlineColor = new Color(2.6f, 1.7f, 0.3f);
        [Tooltip("Largura do contorno aceso em pixels da tela a 1080p (golpe fraco e golpe forte)")]
        public Vector2 OutlinePixels = new Vector2(1.5f, 3f);
        [Tooltip("Segundos até o tom e o contorno sumirem (no golpe mais forte)")]
        [Range(0.03f, 0.6f)] public float Duration = 0.18f;
        [Tooltip("Degraus em que o tom e o contorno somem (pixel art; 1 = liga e desliga)")]
        [Range(1, 6)] public int Steps = 3;

        [Header("Tranco")]
        [Tooltip("Quanto o sprite é empurrado para longe do jogador no golpe mais forte (m)")]
        [Range(0f, 0.6f)] public float JoltDistance = 0.14f;
        [Tooltip("Teto do empurrão somando vários acertos (m)")]
        [Range(0f, 1f)] public float MaxJolt = 0.22f;
        [Tooltip("Quanto o sprite se achata no golpe mais forte (0,12 = 12% mais baixo e 6% mais largo)")]
        [Range(0f, 0.4f)] public float Squash = 0.12f;
        [Tooltip("Firmeza da mola que traz o sprite de volta (maior = volta mais rápido)")]
        [Range(20f, 800f)] public float Stiffness = 320f;
        [Tooltip("Amortecimento da mola (maior = balança menos)")]
        [Range(1f, 60f)] public float Damping = 22f;

        static EnemyHitSettings s_Current;

        public static EnemyHitSettings Current
        {
            get
            {
                if (s_Current)
                    return s_Current;
                s_Current = Resources.Load<EnemyHitSettings>(ResourcePath);
#if UNITY_EDITOR
                if (!s_Current)
                    s_Current = CreateAsset();
#endif
                if (!s_Current)
                    s_Current = CreateInstance<EnemyHitSettings>();
                return s_Current;
            }
        }

#if UNITY_EDITOR
        public static EnemyHitSettings CreateAsset()
        {
            var existing = UnityEditor.AssetDatabase.LoadAssetAtPath<EnemyHitSettings>(AssetPath);
            if (existing)
                return existing;
            var settings = CreateInstance<EnemyHitSettings>();
            UnityEditor.AssetDatabase.CreateAsset(settings, AssetPath);
            UnityEditor.AssetDatabase.SaveAssets();
            return settings;
        }

        [UnityEditor.MenuItem("Ícaro/Ajustes da reação dos inimigos ao dano", priority = 63)]
        static void Select()
        {
            EnemyHitSettings settings = CreateAsset();
            UnityEditor.Selection.activeObject = settings;
            UnityEditor.EditorGUIUtility.PingObject(settings);
        }
#endif
    }
}
