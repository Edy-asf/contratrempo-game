using UnityEngine;

namespace Icaro
{
    // Corpo 3D dos tiros dos inimigos (pedido do usuário em 2026-11-27: trocar os efeitos pelos 3D com textura em
    // pixel): esfera de borda acesa com o miolo quente na cor do estilo (Mariposa âmbar com borda lilás, plasma ciano,
    // esporo âmbar com musgo) ou o torrão de pedra com musgo, girando, e o rastro de faíscas e fumaça no relógio do
    // mundo (anda e para com o multiplicador e com o mundo congelado). Usado pelo EnemyBolt e pelo EnemyMortar.
    public class EnemyProjectileVisual : MonoBehaviour
    {
        Transform m_Body;
        MeshRenderer m_Shell, m_Core, m_Rock;
        FxEffect m_Trail;
        EnemyFxStyle m_Style;
        float m_Spin;

        public static EnemyProjectileVisual Create(Transform parent)
        {
            var go = new GameObject("Corpo3D");
            go.transform.SetParent(parent, false);
            var visual = go.AddComponent<EnemyProjectileVisual>();
            visual.Build();
            return visual;
        }

        void Build()
        {
            m_Body = transform;
            m_Shell = Part("Casca", FxMeshes.Sphere, null);
            m_Core = Part("Miolo", FxMeshes.Sphere, null);
            m_Rock = Part("Torrao", FxMeshes.Rocks[0],
                FxMaterials.Solid("Torrao_Inimigo", FxTextures.Rock, new Color(0.42f, 0.36f, 0.3f), Color.black, null, 0.55f));
        }

        MeshRenderer Part(string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        public static FxPalette PaletteOf(EnemyFxStyle style) => style switch
        {
            EnemyFxStyle.Plasma => FxPalette.Cyan,
            EnemyFxStyle.Clod => FxPalette.Moss,
            EnemyFxStyle.Toxic => FxPalette.Toxic,
            _ => FxPalette.Amber,
        };

        static float SizeOf(EnemyFxStyle style) => style switch
        {
            EnemyFxStyle.Plasma => 0.3f,
            EnemyFxStyle.Moth => 0.24f,
            EnemyFxStyle.Toxic => 0.28f,
            EnemyFxStyle.Spore => 0.5f,
            _ => 0.6f,
        };

        // Liga para um tiro novo (o objeto vem do pool)
        public void Show(EnemyFxStyle style)
        {
            m_Style = style;
            bool rock = style == EnemyFxStyle.Clod;
            m_Shell.enabled = !rock;
            m_Core.enabled = !rock;
            m_Rock.enabled = rock;
            float size = SizeOf(style);
            if (!rock)
            {
                (Color rim, Color core, Color hot) = style switch
                {
                    EnemyFxStyle.Plasma => (new Color(0.4f, 2.2f, 2.6f, 1f), new Color(0.1f, 0.7f, 1f, 1f), new Color(2.2f, 2.8f, 3f, 1f)),
                    EnemyFxStyle.Moth => (new Color(1.6f, 0.8f, 2.4f, 1f), new Color(1.6f, 0.9f, 0.2f, 1f), new Color(3f, 2.4f, 1.2f, 1f)),
                    // Verde-neon fraco: borda lima acesa sem estourar, corpo verde escuro, miolo verde-claro
                    EnemyFxStyle.Toxic => (new Color(0.75f, 1.9f, 0.45f, 1f), new Color(0.12f, 0.45f, 0.08f, 1f), new Color(1.5f, 2.4f, 1.1f, 1f)),
                    _ => (new Color(1.8f, 1.3f, 0.3f, 1f), new Color(0.5f, 0.6f, 0.15f, 1f), new Color(2.6f, 2f, 0.8f, 1f)),
                };
                m_Shell.sharedMaterial = FxMaterials.Fresnel("Tiro_" + style + "_Casca", rim, core, 1.6f, 4,
                    style == EnemyFxStyle.Spore ? FxTextures.Hex : FxTextures.Bands, 0.45f, new Vector2(0f, 1.8f));
                m_Core.sharedMaterial = FxMaterials.Fresnel("Tiro_" + style + "_Miolo", hot, hot, 1f, 2);
                m_Shell.transform.localScale = Vector3.one * size;
                m_Core.transform.localScale = Vector3.one * (size * 0.5f);
            }
            else
                m_Rock.transform.localScale = Vector3.one * size;

            if (m_Trail)
                m_Trail.StopEmitting();
            m_Trail = FxEffect.Play("Tiro_Rastro_" + style, root => BuildTrail(root, style), transform.position,
                Vector3.up, size / 0.3f, true);
            if (m_Trail)
            {
                m_Trail.Duration = float.PositiveInfinity;
                m_Trail.Follow(transform);
            }

            gameObject.SetActive(true);
        }

        public void Hide()
        {
            if (m_Trail)
                m_Trail.StopEmitting();
            m_Trail = null;
        }

        static FxEffect BuildTrail(Transform root, EnemyFxStyle style)
        {
            FxPalette palette = PaletteOf(style);
            if (style == EnemyFxStyle.Clod)
            {
                // Torrão: terra caindo e poeira
                FxSystem.Create(root, "Terra", FxMaterials.Alpha(FxTextures.Dot, 2)).PerMeter(4f).Sphere(0.2f)
                    .Speed(0f, 0.5f).Gravity(1f).Life(0.4f, 0.7f).Size(0.06f, 0.12f).Max(60)
                    .Color(new Color(0.3f, 0.25f, 0.2f), new Color(0.35f, 0.45f, 0.22f)).Fade(0.7f, 2);
                FxSystem.Create(root, "Poeira", FxMaterials.Alpha(FxTextures.Smoke, 3)).PerMeter(1.5f).Sphere(0.15f)
                    .Speed(0f, 0.2f).Life(0.5f, 0.8f).Size(0.4f, 0.6f).Grow(1f, 0.4f).Sheet(4).Max(30)
                    .Color(new Color(0.4f, 0.36f, 0.3f, 0.45f)).Fade(0.5f, 2).Detail();
            }
            else
            {
                FxSystem.Create(root, "Faiscas", FxMaterials.Additive(FxTextures.Dot, 3, 2.4f)).PerMeter(6f).Sphere(0.12f)
                    .Speed(0.2f, 1f).Life(0.18f, 0.35f).Size(0.05f, 0.1f).Drag(1.5f).Max(80)
                    .Color(palette.Hot, palette.Core).Fade(0.4f, 3, palette.Hot, palette.Core, palette.Rim);
                FxSystem.Create(root, "Brilho", FxMaterials.Additive(FxTextures.Smoke, 3, 1.3f)).PerMeter(2f).Sphere(0.06f)
                    .Speed(0f, 0.2f).Life(0.18f, 0.3f).Size(0.35f, 0.5f).Grow(1f, 0.2f).Sheet(4).Max(40)
                    .Color(palette.Core).Fade(0.3f, 2, palette.Core, palette.Rim).Detail();
            }

            var effect = root.gameObject.AddComponent<FxEffect>();
            effect.Duration = float.PositiveInfinity;
            return effect;
        }

        void LateUpdate()
        {
            m_Spin += CombatTiming.DeltaTime * (m_Style == EnemyFxStyle.Clod ? 260f : 400f);
            m_Body.localRotation = Quaternion.Euler(m_Spin, m_Spin * 0.7f, 0f);
        }

        void OnDisable() => Hide();
    }
}
