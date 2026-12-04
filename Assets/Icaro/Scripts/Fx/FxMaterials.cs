using System.Collections.Generic;
using UnityEngine;

namespace Icaro
{
    // Materiais dos efeitos (Fx), criados em código e guardados por chave. Shaders em Resources/Fx (entram na build):
    // Icaro/FxParticle (partículas aditivas ou com mistura, alfa em degraus), Icaro/FxFresnel (cascas de energia) e
    // Icaro/FxSolid (pedaços sólidos). O URP do projeto não tem a textura de opacos nem a de profundidade, então não
    // há distorção nem partícula suave: as ondas de choque são anéis aditivos.
    public static class FxMaterials
    {
        static readonly Dictionary<string, Material> s_Cache = new Dictionary<string, Material>();
        static readonly Dictionary<string, Shader> s_Shaders = new Dictionary<string, Shader>();

        static readonly int k_BaseMap = Shader.PropertyToID("_BaseMap");
        static readonly int k_BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int k_Steps = Shader.PropertyToID("_AlphaSteps");
        static readonly int k_Src = Shader.PropertyToID("_SrcBlend");
        static readonly int k_Dst = Shader.PropertyToID("_DstBlend");
        static readonly int k_FogAdd = Shader.PropertyToID("_FogAdditive");
        static readonly int k_Cull = Shader.PropertyToID("_Cull");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Cache.Clear();
            s_Shaders.Clear();
        }

        static Shader Find(string file, string name)
        {
            if (s_Shaders.TryGetValue(name, out Shader cached) && cached)
                return cached;
            Shader shader = Resources.Load<Shader>("Fx/" + file);
            if (!shader)
                shader = Shader.Find(name);
            if (!shader)
                shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            s_Shaders[name] = shader;
            return shader;
        }

        static bool TryGet(string key, out Material material) =>
            s_Cache.TryGetValue(key, out material) && material;

        static Material Store(string key, Material material)
        {
            material.name = "Fx_" + key;
            material.hideFlags = HideFlags.DontSave;
            s_Cache[key] = material;
            return material;
        }

        // Partícula aditiva (brilho: faíscas, clarões, anéis, plasma). A cor do material multiplica a da partícula.
        // boost: brilho HDR (a cor das partículas só dá o tom)
        public static Material Additive(Texture texture, int steps = 4, float boost = 2.5f) =>
            Particle(texture, true, steps, new Color(boost, boost, boost, 1f), false);

        // Partícula com mistura normal (fumaça, poeira, terra): a névoa da cena puxa para a cor dela
        public static Material Alpha(Texture texture, int steps = 3) =>
            Particle(texture, false, steps, Color.white, false);

        // Malha aditiva dos dois lados (anéis no chão, cilindros de varredura do holograma)
        public static Material AdditiveMesh(Texture texture, int steps = 4) =>
            Particle(texture, true, steps, Color.white, true);

        static Material Particle(Texture texture, bool additive, int steps, Color color, bool twoSided)
        {
            string key = $"P_{texture.name}_{additive}_{steps}_{twoSided}_{color.r:0.##}";
            if (TryGet(key, out Material material))
                return material;
            material = new Material(Find("FxParticle", "Icaro/FxParticle"));
            material.SetTexture(k_BaseMap, texture);
            material.SetColor(k_BaseColor, color);
            material.SetFloat(k_Steps, steps);
            material.SetFloat(k_Src, (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat(k_Dst, additive
                ? (float)UnityEngine.Rendering.BlendMode.One
                : (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat(k_FogAdd, additive ? 1f : 0f);
            material.SetFloat(k_Cull, twoSided ? 0f : 2f);
            material.renderQueue = additive ? 3100 : 3050;
            return Store(key, material);
        }

        // Casca de energia: borda (HDR) em faixas, miolo; pattern rolando por cima (faixas, hexágonos)
        public static Material Fresnel(string key, Color rim, Color core, float power = 2.5f, int bands = 4,
            Texture pattern = null, float patternStrength = 0f, Vector2 scroll = default, bool additive = true,
            bool twoSided = false)
        {
            key = "F_" + key;
            if (TryGet(key, out Material material))
                return material;
            material = new Material(Find("FxFresnel", "Icaro/FxFresnel"));
            material.SetColor("_RimColor", rim);
            material.SetColor("_CoreColor", core);
            material.SetFloat("_Power", power);
            material.SetFloat("_Bands", bands);
            if (pattern)
                material.SetTexture("_Pattern", pattern);
            material.SetFloat("_PatternStrength", patternStrength);
            material.SetVector("_Scroll", new Vector4(scroll.x, scroll.y, 0f, 0f));
            material.SetFloat(k_Src, (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat(k_Dst, additive
                ? (float)UnityEngine.Rendering.BlendMode.One
                : (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat(k_Cull, twoSided ? 0f : 2f);
            material.renderQueue = 3110;
            return Store(key, material);
        }

        // Pedaço sólido: textura em pixel × cor, faces com sombreado fixo, emissão HDR pela máscara
        public static Material Solid(string key, Texture texture, Color color, Color emission = default,
            Texture emissionMap = null, float shade = 0.5f)
        {
            key = "S_" + key;
            if (TryGet(key, out Material material))
                return material;
            material = new Material(Find("FxSolid", "Icaro/FxSolid"));
            material.SetTexture(k_BaseMap, texture);
            material.SetColor(k_BaseColor, color);
            material.SetColor("_Emission", emission);
            material.SetTexture("_EmissionMap", emissionMap ? emissionMap : FxTextures.Full);
            material.SetFloat("_Shade", shade);
            return Store(key, material);
        }
    }
}
