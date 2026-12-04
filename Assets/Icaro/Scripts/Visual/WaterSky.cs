using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Icaro
{
    // O que as águas realistas (mar, rios e cachoeiras: Icaro/Ocean, Icaro/River, Icaro/WaterfallSheet) precisam da
    // cena: as cores do céu para o reflexo (do material do céu, Icaro/NightSky, sem sonda de reflexo) e a textura de
    // profundidade na câmera principal (espuma na beira e transparência no raso). Usado pelo OceanSurface.
    public static class WaterSky
    {
        static readonly int s_Horizon = Shader.PropertyToID("_OceanSkyHorizon");
        static readonly int s_Mid = Shader.PropertyToID("_OceanSkyMid");
        static readonly int s_Top = Shader.PropertyToID("_OceanSkyTop");
        static readonly int s_Aurora = Shader.PropertyToID("_OceanAurora");
        static readonly int s_UseDepth = Shader.PropertyToID("_OceanUseDepth");

        static int s_CopiedFrame = -1;
        static Camera s_DepthCamera;

        // Uma vez por quadro, por mais componentes que chamem
        public static void Copy(float tint)
        {
            if (Application.isPlaying && s_CopiedFrame == Time.frameCount)
                return;
            s_CopiedFrame = Time.frameCount;
            Material sky = RenderSettings.skybox;
            Color horizon = new Color(0.12f, 0.28f, 0.62f), mid = new Color(0.24f, 0.07f, 0.38f), top = new Color(0.01f, 0.01f, 0.035f);
            Color aurora = Color.black;
            float bright = 1f;
            if (sky)
            {
                if (sky.HasProperty("_HorizonTint"))
                    horizon = sky.GetColor("_HorizonTint");
                if (sky.HasProperty("_HorizonColor"))
                    horizon = Color.Lerp(horizon, sky.GetColor("_HorizonColor"), 0.35f);
                if (sky.HasProperty("_MidColor"))
                    mid = sky.GetColor("_MidColor");
                if (sky.HasProperty("_TopColor"))
                    top = sky.GetColor("_TopColor");
                if (sky.HasProperty("_SkyBrightness"))
                    bright = sky.GetFloat("_SkyBrightness");
                if (sky.HasProperty("_AuroraStrength") && sky.HasProperty("_AuroraColorA"))
                    aurora = sky.GetColor("_AuroraColorA") * (sky.GetFloat("_AuroraStrength") * 0.35f);
            }

            bright *= tint;
            Shader.SetGlobalVector(s_Horizon, horizon * bright);
            Shader.SetGlobalVector(s_Mid, mid * bright);
            Shader.SetGlobalVector(s_Top, top * bright);
            Shader.SetGlobalVector(s_Aurora, aurora);
        }

        // Fora do Play a profundidade fica desligada (a Scene view nem sempre a tem)
        public static void ResetDepth()
        {
            Shader.SetGlobalFloat(s_UseDepth, 0f);
            s_DepthCamera = null;
        }

        public static void EnsureDepth()
        {
            Camera camera = Camera.main;
            if (!camera || camera == s_DepthCamera)
                return;
            s_DepthCamera = camera;
            camera.depthTextureMode |= DepthTextureMode.Depth;
            if (camera.TryGetComponent(out UniversalAdditionalCameraData data))
                data.requiresDepthOption = CameraOverrideOption.On;
            Shader.SetGlobalFloat(s_UseDepth, 1f);
        }
    }
}
