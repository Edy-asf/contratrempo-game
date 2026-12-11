using System.Collections.Generic;
using Unity.FPS.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Icaro
{
    // Mira do Ícaro, desenhada pelos ajustes da aba Mira das configurações (CrosshairGraphic): por padrão um ponto
    // central e dois colchetes [ ] cuja área interna é a zona da assistência de mira (AimAssistSettings.ZoneRadius x
    // intensidade, em fração da altura da tela, então colchetes e detecção nunca ficam diferentes); o jogador pode
    // trocar por cruz, cruz em T, círculo ou só o ponto. Com um alvo válido na zona, os colchetes se aproximam, a mira
    // fica âmbar (se ligado) e um losango discreto marca o inimigo escolhido. Depuração (AimAssistSettings.DebugView ou a tecla): desenha o círculo da zona e
    // marca o alvo em vermelho. Esconde a mira por sprite do Microgame (CrosshairManager), sem editá-lo.
    public class AimAssistHUD : MonoBehaviour
    {
        public AimAssist Assist;

        public Color TargetColor = new Color(1f, 0.72f, 0.2f, 1f);
        public Color DebugColor = new Color(1f, 0.25f, 0.2f, 0.9f);

        [Tooltip("Quanto os colchetes se aproximam com alvo (1 = não se mexem)")]
        public float TargetSqueeze = 0.88f;

        const int k_DebugDots = 32;

        Canvas m_Canvas;

        // Canvas da mira (o modo livre esconde o resto do HUD e deixa este)
        public Canvas Canvas => m_Canvas;
        CrosshairGraphic m_Crosshair;
        RectTransform m_Marker;
        Image m_MarkerImage;
        readonly List<RectTransform> m_DebugRing = new List<RectTransform>();
        GameObject m_HiddenCrosshair;
        float m_Squeeze = 1f;
        float m_Blend;

        void Start()
        {
            m_Canvas = ItemUI.CreateCanvas(transform, "Mira", 40);
            Transform root = m_Canvas.transform;
            var center = new Vector2(0.5f, 0.5f);

            RectTransform crosshair = ItemUI.Rect("Retícula", root, center, Vector2.zero, Vector2.one);
            crosshair.gameObject.AddComponent<RawImage>();
            m_Crosshair = crosshair.gameObject.AddComponent<CrosshairGraphic>();
            m_Crosshair.SnapToScreenCenter = true;
            m_Crosshair.ManualTick = true;

            m_MarkerImage = ItemUI.Panel("Alvo", root, new Vector2(0f, 0f), Vector2.zero, Vector2.one * 12f, TargetColor);
            m_Marker = m_MarkerImage.rectTransform;
            m_Marker.pivot = new Vector2(0.5f, 0.5f);
            m_Marker.localRotation = Quaternion.Euler(0f, 0f, 45f);
            m_Marker.gameObject.SetActive(false);

            for (int i = 0; i < k_DebugDots; i++)
            {
                Image dot = ItemUI.Panel("Zona", root, center, Vector2.zero, Vector2.one * 3f, DebugColor);
                m_DebugRing.Add(dot.rectTransform);
                dot.gameObject.SetActive(false);
            }

            HideMicrogameCrosshair();
        }

        void HideMicrogameCrosshair()
        {
            var crosshair = FindAnyObjectByType<CrosshairManager>();
            if (crosshair && crosshair.CrosshairImage)
            {
                m_HiddenCrosshair = crosshair.CrosshairImage.gameObject;
                m_HiddenCrosshair.SetActive(false);
            }
        }

        void OnDestroy()
        {
            if (m_HiddenCrosshair)
                m_HiddenCrosshair.SetActive(true);
        }

        void LateUpdate()
        {
            if (!Assist || !Assist.Settings)
                return;

            AimAssistSettings settings = Assist.Settings;
            // Raio em unidades do canvas: fração da altura da tela convertida pelo fator de escala do canvas
            // O tamanho não depende de a assistência estar ligada: desligar só tira a ajuda
            float zone = settings.Intensity > 0f ? settings.ZoneRadius * settings.Intensity : settings.ZoneRadius;
            float radius = zone * Screen.height / Mathf.Max(0.01f, m_Canvas.scaleFactor);

            bool hasTarget = Assist.PreviewTarget;
            float dt = Time.unscaledDeltaTime;
            m_Squeeze = Mathf.MoveTowards(m_Squeeze, hasTarget ? TargetSqueeze : 1f, dt * 2.5f);
            // Detecção de inimigos: âmbar com o alvo da assistência na zona ou, sem ela, só com a mira em cima dele
            bool tint = GameSettings.CrosshairTargetTint && (hasTarget || Assist.UnderCrosshair);
            m_Blend = Mathf.Lerp(m_Blend, tint ? 1f : 0f, 1f - Mathf.Exp(-14f * dt));
            m_Crosshair.BracketZone = zone * m_Squeeze;
            m_Crosshair.TargetBlend = m_Blend;
            m_Crosshair.Tick();

            UpdateMarker(hasTarget, settings.DebugView);
            UpdateDebugRing(settings.DebugView, radius);
        }

        // Losango sobre o ponto de mira do alvo (vermelho na depuração)
        void UpdateMarker(bool hasTarget, bool debug)
        {
            Camera camera = Assist.Camera;
            bool show = hasTarget && camera;
            if (show)
            {
                Vector3 screen = camera.WorldToScreenPoint(Assist.AimPointOf(Assist.PreviewTarget));
                show = screen.z > 0f;
                m_Marker.anchoredPosition = new Vector2(screen.x, screen.y) / Mathf.Max(0.01f, m_Canvas.scaleFactor);
                m_Marker.sizeDelta = Vector2.one * (debug ? 16f : 10f);
                Color color = debug ? DebugColor : TargetColor;
                color.a *= debug ? 1f : 0.7f;
                m_MarkerImage.color = color;
            }

            if (m_Marker.gameObject.activeSelf != show)
                m_Marker.gameObject.SetActive(show);
        }

        void UpdateDebugRing(bool debug, float radius)
        {
            for (int i = 0; i < m_DebugRing.Count; i++)
            {
                RectTransform dot = m_DebugRing[i];
                if (dot.gameObject.activeSelf != debug)
                    dot.gameObject.SetActive(debug);
                if (!debug)
                    continue;
                float angle = i * Mathf.PI * 2f / m_DebugRing.Count;
                dot.anchoredPosition = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            }
        }
    }
}
