using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Icaro
{
    // Toma a cena do jogo para um cenário montado à parte (a cápsula da cutscene e do fundo do menu): a câmera
    // principal para de desenhar, as luzes da cena (menos as de 'keep') são desligadas e a névoa e o ambiente são
    // trocados pelos de dentro da cápsula. Restore devolve tudo como estava. Os sistemas do bioma mexem na névoa e no
    // ambiente no Update deles, então quem toma a cena chama ApplyEnvironment todo quadro (no Update e no LateUpdate).
    public sealed class SceneTakeover
    {
        Camera m_MainCamera;
        int m_MainMask;
        CameraClearFlags m_MainClear;
        Color m_MainBackground;
        readonly List<Light> m_Lights = new List<Light>();
        bool m_Fog;
        AmbientMode m_AmbientMode;
        Color m_AmbientSky, m_AmbientEquator, m_AmbientGround;
        float m_AmbientIntensity;

        public bool Active { get; private set; }

        public void Take(Transform keep)
        {
            if (Active)
                return;
            Active = true;
            m_MainCamera = Camera.main;
            if (m_MainCamera)
            {
                m_MainMask = m_MainCamera.cullingMask;
                m_MainClear = m_MainCamera.clearFlags;
                m_MainBackground = m_MainCamera.backgroundColor;
                m_MainCamera.cullingMask = 0;
                m_MainCamera.clearFlags = CameraClearFlags.SolidColor;
                m_MainCamera.backgroundColor = Color.black;
            }

            foreach (Light light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (!light.enabled || keep && light.transform.IsChildOf(keep))
                    continue;
                light.enabled = false;
                m_Lights.Add(light);
            }

            m_Fog = RenderSettings.fog;
            m_AmbientMode = RenderSettings.ambientMode;
            m_AmbientSky = RenderSettings.ambientSkyColor;
            m_AmbientEquator = RenderSettings.ambientEquatorColor;
            m_AmbientGround = RenderSettings.ambientGroundColor;
            m_AmbientIntensity = RenderSettings.ambientIntensity;
            ApplyEnvironment();
        }

        // A névoa e o ambiente de dentro da cápsula
        public static void ApplyEnvironment()
        {
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.05f, 0.055f, 0.08f);
            RenderSettings.ambientEquatorColor = new Color(0.035f, 0.035f, 0.05f);
            RenderSettings.ambientGroundColor = new Color(0.02f, 0.02f, 0.025f);
            RenderSettings.ambientIntensity = 1f;
        }

        public void Restore()
        {
            if (!Active)
                return;
            Active = false;
            if (m_MainCamera)
            {
                m_MainCamera.cullingMask = m_MainMask;
                m_MainCamera.clearFlags = m_MainClear;
                m_MainCamera.backgroundColor = m_MainBackground;
            }

            foreach (Light light in m_Lights)
            {
                if (light)
                    light.enabled = true;
            }

            m_Lights.Clear();
            RenderSettings.fog = m_Fog;
            RenderSettings.ambientMode = m_AmbientMode;
            RenderSettings.ambientSkyColor = m_AmbientSky;
            RenderSettings.ambientEquatorColor = m_AmbientEquator;
            RenderSettings.ambientGroundColor = m_AmbientGround;
            RenderSettings.ambientIntensity = m_AmbientIntensity;
        }
    }
}
