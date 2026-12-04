using Unity.FPS.Game;
using UnityEngine;
using UnityEngine.UI;

namespace Icaro
{
    // Visual da Égide (pedido do usuário em 2026-11-27): um escudo de hexágonos na borda da tela, na cor da habilidade,
    // que sobe com um pulso ("vuum"), respira enquanto dura, pisca no último segundo e se desfaz. Cada golpe barrado
    // (CombatEvents.OnPlayerBlocked) acende o escudo, solta uma onda na borda do lado de onde veio o golpe, faíscas
    // no ponto do golpe e o baque abafado (Egide_Bloqueio). Relógio do jogador.
    public class AegisVisual : MonoBehaviour
    {
        static AegisVisual s_Instance;
        static Texture2D s_Texture;

        RawImage m_Shield, m_Ripple;
        Color m_Color;
        float m_Start, m_End;
        float m_Flash;
        float m_RippleAge = 99f;
        float m_LastBlock = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Instance = null;
            s_Texture = null;
        }

        public static void Begin(float duration)
        {
            if (!s_Instance)
            {
                var go = new GameObject("Egide_Visual");
                s_Instance = go.AddComponent<AegisVisual>();
                s_Instance.Build();
            }

            s_Instance.m_Color = AbilitySettings.ColorOf(AbilityType.Aegis);
            s_Instance.m_Start = Time.time;
            s_Instance.m_End = Time.time + duration;
            s_Instance.enabled = true;
        }

        void Build()
        {
            Canvas canvas = ItemUI.CreateCanvas(transform, "Egide_Tela", 40);
            m_Shield = Image(canvas.transform, "Escudo", ShieldTexture());
            m_Ripple = Image(canvas.transform, "Onda", FxTextures.Ring);
            var rect = (RectTransform)m_Ripple.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(300f, 300f);
            m_Shield.color = Color.clear;
            m_Ripple.color = Color.clear;
        }

        static RawImage Image(Transform parent, string name, Texture texture)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return image;
        }

        // Hexágonos só na borda (elipse), em degraus com pontilhado, como o resto da arte
        static Texture2D ShieldTexture()
        {
            if (s_Texture)
                return s_Texture;
            const int w = 320, h = 180;
            Texture2D hex = FxTextures.Hex;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "Egide_Hexagonos", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };
            var pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w * 2f - 1f, v = (y + 0.5f) / h * 2f - 1f;
                float d = Mathf.Sqrt(u * u * 0.85f + v * v * 1.1f);
                float edge = FxTextures.Dither(Mathf.InverseLerp(0.62f, 1.18f, d), 4, x, y);
                float line = hex.GetPixel(x % hex.width, y % hex.height).r;
                float a = edge * (0.18f + 0.82f * line);
                pixels[y * w + x] = new Color(1f, 1f, 1f, a);
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return s_Texture = tex;
        }

        void OnEnable() => CombatEvents.OnPlayerBlocked += OnBlocked;
        void OnDisable() => CombatEvents.OnPlayerBlocked -= OnBlocked;

        void OnBlocked(Vector3 point, GameObject attacker)
        {
            if (Time.time >= m_End)
                return;
            m_Flash = 1f;
            Camera camera = AbilityCombat.ViewCamera;
            Vector3 from = point;
            if (from == Vector3.zero && attacker)
                from = attacker.transform.position + Vector3.up;
            if (camera)
            {
                // Onda na borda da tela, do lado do golpe
                Vector3 local = camera.transform.InverseTransformDirection(from - camera.transform.position);
                var dir = new Vector2(local.x, local.y + (local.z < 0f ? 0f : 0f));
                if (dir.sqrMagnitude < 0.0001f)
                    dir = local.z < 0f ? Vector2.down : Vector2.up;
                dir.Normalize();
                var canvas = (RectTransform)m_Ripple.canvas.transform;
                Vector2 half = canvas.rect.size * 0.5f;
                ((RectTransform)m_Ripple.transform).anchoredPosition = new Vector2(dir.x * half.x * 0.85f, dir.y * half.y * 0.85f);
                m_RippleAge = 0f;
            }

            if (Time.time - m_LastBlock > 0.08f)
            {
                FxAudio.Play2D("Habilidades/Egide_Bloqueio", 0.8f);
                Vector3 sparkAt = from != Vector3.zero ? from : AbilityCombat.LaunchPoint();
                FxLibrary.Sparks(sparkAt, Vector3.up, FxPalette.From("Egide", m_Color), 12, 0.7f);
                CameraShake.AddTrauma(0.08f);
            }

            m_LastBlock = Time.time;
        }

        void Update()
        {
            float now = Time.time;
            float since = now - m_Start, left = m_End - now;
            float effects = Mathf.Max(0.35f, GameSettings.ScreenEffects);
            float alpha;
            if (left <= -0.3f)
            {
                m_Shield.color = Color.clear;
                m_Ripple.color = Color.clear;
                enabled = false;
                return;
            }

            if (left <= 0f)
                alpha = 1f + left / 0.3f;                                   // desfaz
            else if (since < 0.25f)
                alpha = Mathf.Lerp(1.6f, 0.75f, since / 0.25f);           // pulso de subida
            else
                alpha = 0.6f + 0.15f * Mathf.Sin(now * 5f);                // respira
            if (left > 0f && left < 1f && Mathf.Repeat(now * 8f, 1f) < 0.4f)
                alpha *= 0.35f;                                             // pisca no fim
            m_Flash = Mathf.MoveTowards(m_Flash, 0f, Time.deltaTime * 4f);
            alpha = Mathf.Clamp01(alpha * 0.8f + m_Flash * 0.6f) * effects;
            Color c = m_Color;
            c.a = alpha;
            m_Shield.color = c;
            float scale = since < 0.25f ? Mathf.Lerp(1.08f, 1f, since / 0.25f) : 1f;
            m_Shield.rectTransform.localScale = new Vector3(scale, scale, 1f);

            m_RippleAge += Time.deltaTime;
            float r = m_RippleAge / 0.35f;
            if (r < 1f)
            {
                Color rc = Color.Lerp(Color.white, m_Color, 0.4f);
                rc.a = (1f - Mathf.Floor(r * 4f) / 4f) * effects;
                m_Ripple.color = rc;
                m_Ripple.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.3f, 1.6f, 1f - (1f - r) * (1f - r));
            }
            else
                m_Ripple.color = Color.clear;
        }
    }
}
