using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Icaro
{
    // O tempo saindo do inimigo e voltando ao visor (pedido do usuário em 2026-12-09): em cada abate (redução do
    // multiplicador), o símbolo de Kairós no lugar (TimeRewindBurst), uma onda curta na tela no ponto do abate e lascas
    // de cristal que voam em arco do inimigo até o símbolo do visor (TimeMultiplierHUD); quanto mais o abate tirou, mais
    // lascas. Quando a primeira chega, o evento Arrived avisa o visor (ele pulsa, racha e se fecha, os ponteiros voltam
    // e o número desce). Abates seguidos (menos de 2,5 s entre eles) contam a sequência (Streak, até 3): o símbolo ganha
    // um anel por abate e o som sobe. Com o bônus do multiplicador alto (KillBonus > 1) tudo sai em âmbar. O último
    // abate da sala ganha o símbolo grande no meio da tela (CenterFlash). Criado sozinho pelo primeiro abate; tempo sem
    // escala, parado com o jogo pausado.
    public class KairosShards : MonoBehaviour
    {
        // Segundos até a primeira lasca chegar ao visor
        public const float Travel = 0.5f;
        const float k_StreakWindow = 2.5f;
        const int k_MaxFragments = 64;

        // Primeira lasca de um abate chegou ao visor: quanto o multiplicador caiu e a cor do abate
        public static event System.Action<float, Color> Arrived;

        public static int Streak { get; private set; }
        public static float LastKillTime { get; private set; } = -10f;
        public static Color LastColor { get; private set; } = KairosSigil.Cyan;

        static KairosShards s_Instance;

        class Fragment
        {
            public Image Head, Tail1, Tail2;
            public Vector2 From, Control, To;
            public float Start, Duration;
            public Shot Shot;
            public bool Live;
            public float Spin;
        }

        class Shot
        {
            public float Amount;
            public Color Color;
            public bool Fired;
            public float FireAt;
        }

        RectTransform m_Root;
        readonly List<Fragment> m_Fragments = new List<Fragment>();
        readonly List<Shot> m_Shots = new List<Shot>();
        readonly List<(Image Image, float Start)> m_Waves = new List<(Image, float)>();
        float m_Clock;
        float m_LastChime;

        // Abate grande no meio da tela
        Image m_CenterFace, m_CenterMinute, m_CenterHour, m_CenterRing;
        float m_CenterAge = 99f;
        Color m_CenterColor;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Instance = null;
            Arrived = null;
            Streak = 0;
            LastKillTime = -10f;
        }

        static KairosShards Instance
        {
            get
            {
                if (!s_Instance)
                    s_Instance = new GameObject("Kairos_Lascas").AddComponent<KairosShards>();
                return s_Instance;
            }
        }

        // Um abate (ou fatia de chefe): símbolo no mundo, onda, lascas para o visor. bonus: o KillBonus do abate.
        public static void Kill(Vector3 position, float amount, float bonus)
        {
            float now = Time.unscaledTime;
            Streak = now - LastKillTime < k_StreakWindow ? Mathf.Min(3, Streak + 1) : 0;
            LastKillTime = now;
            Color color = KairosSigil.KillColor(bonus);
            LastColor = color;
            TimeRewindBurst.Spawn(position, amount, color, Streak, TimeRewindBurst.Mode.Kill);
            Instance.Launch(position, amount, color);
        }

        // O símbolo grande no meio da tela (último abate da sala)
        public static void CenterFlash(Color color)
        {
            KairosShards shards = Instance;
            shards.m_CenterAge = 0f;
            shards.m_CenterColor = color;
            UiSounds.Play(TimeSounds.MilestoneDown, 0.4f, 0.75f);
        }

        void Awake()
        {
            Canvas canvas = ItemUI.CreateCanvas(transform, "Kairos_LascasTela", 45);
            m_Root = (RectTransform)canvas.transform;
            m_CenterRing = MakeImage("Centro_Onda", KairosSigil.Ring);
            m_CenterFace = MakeImage("Centro_Rosto", KairosSigil.Face);
            m_CenterHour = MakeImage("Centro_Horas", KairosSigil.Hour);
            m_CenterMinute = MakeImage("Centro_Minutos", KairosSigil.Minute);
            SetCenter(false);
        }

        void OnDestroy()
        {
            if (s_Instance == this)
                s_Instance = null;
        }

        Image MakeImage(string name, Sprite sprite)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(m_Root, false);
            var image = go.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            var rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            return image;
        }

        // ---------- lançar ----------

        void Launch(Vector3 world, float amount, Color color)
        {
            var shot = new Shot { Amount = amount, Color = color, FireAt = m_Clock + Travel };
            m_Shots.Add(shot);

            Camera camera = Camera.main;
            if (!camera || !TimeMultiplierHUD.TrySigilScreenPoint(out Vector2 targetScreen))
                return;

            // De onde sai: o inimigo na tela; atrás da câmera, da borda de baixo
            Vector3 screen = camera.WorldToScreenPoint(world);
            Vector2 fromScreen = screen.z > 0f
                ? new Vector2(screen.x, screen.y)
                : new Vector2(Screen.width * 0.5f - Mathf.Sign(screen.x - Screen.width * 0.5f) * Screen.width * 0.3f, 0f);
            if (!ToLocal(fromScreen, out Vector2 from) || !ToLocal(targetScreen, out Vector2 to))
                return;

            if (screen.z > 0f)
                Wave(from);

            float k = Mathf.Clamp01(amount / 0.4f);
            int count = Mathf.RoundToInt(Mathf.Lerp(4f, 14f, k)) + Streak * 2;
            for (int i = 0; i < count; i++)
            {
                Fragment f = Take();
                if (f == null)
                    break;
                Vector2 mid = (from + to) * 0.5f;
                Vector2 dir = (to - from).normalized;
                var side = new Vector2(-dir.y, dir.x);
                f.From = from + Random.insideUnitCircle * 26f;
                f.To = to + Random.insideUnitCircle * 6f;
                f.Control = mid + side * Random.Range(-320f, 320f) + Vector2.down * Random.Range(-60f, 180f);
                f.Start = m_Clock + i * 0.022f;
                f.Duration = Travel * Random.Range(0.85f, 1.25f);
                if (i == 0)
                    f.Duration = Travel;
                f.Shot = shot;
                f.Spin = Random.Range(-900f, 900f);
                Color c = Color.Lerp(color, Color.white, 0.3f);
                f.Head.color = c;
                f.Tail1.color = new Color(color.r, color.g, color.b, 0.55f);
                f.Tail2.color = new Color(color.r, color.g, color.b, 0.25f);
                f.Live = true;
                SetFragment(f, false);
            }
        }

        bool ToLocal(Vector2 screen, out Vector2 local) =>
            RectTransformUtility.ScreenPointToLocalPointInRectangle(m_Root, screen, null, out local);

        Fragment Take()
        {
            foreach (Fragment f in m_Fragments)
                if (!f.Live)
                    return f;
            if (m_Fragments.Count >= k_MaxFragments)
                return null;
            var fragment = new Fragment
            {
                Tail2 = MakeImage("Lasca_Rastro2", KairosSigil.Shard),
                Tail1 = MakeImage("Lasca_Rastro1", KairosSigil.Shard),
                Head = MakeImage("Lasca", KairosSigil.Shard),
            };
            fragment.Head.rectTransform.sizeDelta = new Vector2(15f, 21f);
            fragment.Tail1.rectTransform.sizeDelta = new Vector2(10f, 14f);
            fragment.Tail2.rectTransform.sizeDelta = new Vector2(7f, 10f);
            m_Fragments.Add(fragment);
            return fragment;
        }

        static void SetFragment(Fragment f, bool on)
        {
            f.Head.enabled = on;
            f.Tail1.enabled = on;
            f.Tail2.enabled = on;
        }

        void Wave(Vector2 at)
        {
            Image image = null;
            for (int i = 0; i < m_Waves.Count; i++)
            {
                if (!m_Waves[i].Image.enabled)
                {
                    image = m_Waves[i].Image;
                    m_Waves.RemoveAt(i);
                    break;
                }
            }

            if (!image)
                image = MakeImage("Onda_Abate", KairosSigil.Ring);
            image.rectTransform.anchoredPosition = at;
            image.enabled = true;
            m_Waves.Add((image, m_Clock));
        }

        // ---------- quadro a quadro ----------

        void Update()
        {
            if (Time.timeScale <= 0f)
                return;
            m_Clock += Time.unscaledDeltaTime;

            // Avisa o visor (também quando nenhuma lasca pôde ser lançada)
            for (int i = m_Shots.Count - 1; i >= 0; i--)
            {
                Shot shot = m_Shots[i];
                if (m_Clock >= shot.FireAt)
                {
                    if (!shot.Fired)
                        Arrived?.Invoke(shot.Amount, shot.Color);
                    m_Shots.RemoveAt(i);
                }
            }

            foreach (Fragment f in m_Fragments)
            {
                if (!f.Live)
                    continue;
                float u = (m_Clock - f.Start) / f.Duration;
                if (u < 0f)
                    continue;
                if (u >= 1f)
                {
                    f.Live = false;
                    SetFragment(f, false);
                    if (m_Clock - m_LastChime > 0.03f)
                    {
                        m_LastChime = m_Clock;
                        UiSounds.Play(UiSounds.Hover, 0.14f, Mathf.Min(2.6f, Random.Range(1.9f, 2.4f) + Streak * 0.15f));
                    }

                    continue;
                }

                SetFragment(f, true);
                // acelera chegando (sugado pelo visor)
                float e = u * u * (1.6f - 0.6f * u);
                Place(f.Head, f, e);
                Place(f.Tail1, f, Mathf.Max(0f, e - 0.05f));
                Place(f.Tail2, f, Mathf.Max(0f, e - 0.1f));
                f.Head.rectTransform.localRotation = Quaternion.Euler(0f, 0f, f.Spin * (m_Clock - f.Start));
            }

            for (int i = 0; i < m_Waves.Count; i++)
            {
                (Image image, float start) = m_Waves[i];
                if (!image.enabled)
                    continue;
                float u = (m_Clock - start) / 0.4f;
                if (u >= 1f)
                {
                    image.enabled = false;
                    continue;
                }

                float size = Mathf.Lerp(40f, 300f, 1f - (1f - u) * (1f - u));
                image.rectTransform.sizeDelta = new Vector2(size, size);
                Color c = LastColor;
                c.a = (1f - u) * 0.7f * GameSettings.ScreenEffects;
                image.color = c;
            }

            UpdateCenter(Time.unscaledDeltaTime);
        }

        static void Place(Image image, Fragment f, float t)
        {
            Vector2 a = Vector2.Lerp(f.From, f.Control, t), b = Vector2.Lerp(f.Control, f.To, t);
            image.rectTransform.anchoredPosition = Vector2.Lerp(a, b, t);
        }

        // ---------- símbolo grande (último abate) ----------

        void SetCenter(bool on)
        {
            m_CenterFace.enabled = m_CenterMinute.enabled = m_CenterHour.enabled = m_CenterRing.enabled = on;
        }

        void UpdateCenter(float dt)
        {
            const float duration = 1.1f;
            if (m_CenterAge >= duration)
            {
                if (m_CenterFace.enabled)
                    SetCenter(false);
                return;
            }

            m_CenterAge += dt;
            float u = Mathf.Clamp01(m_CenterAge / duration);
            SetCenter(u < 1f);
            m_CenterFace.sprite = u < 0.35f ? KairosSigil.Cracked : KairosSigil.Face;

            float size = u < 0.15f ? Mathf.Lerp(1.35f, 1f, VisorUI.EaseOutBack(u / 0.15f))
                : u < 0.7f ? 1f + (u >= 0.35f ? 0.08f * Mathf.Max(0f, 1f - (u - 0.35f) / 0.1f) : 0f)
                : Mathf.Pow(1f - (u - 0.7f) / 0.3f, 1.5f);
            size *= 380f;
            var sizeDelta = new Vector2(size, size);
            m_CenterFace.rectTransform.sizeDelta = m_CenterMinute.rectTransform.sizeDelta =
                m_CenterHour.rectTransform.sizeDelta = sizeDelta;

            float sweep = 1f - Mathf.Pow(1f - Mathf.Clamp01(u / 0.65f), 3f);
            m_CenterFace.rectTransform.localRotation = Quaternion.Euler(0f, 0f, sweep * 120f);
            m_CenterMinute.rectTransform.localRotation = Quaternion.Euler(0f, 0f, sweep * 720f);
            m_CenterHour.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 60f + sweep * 60f);

            Color c = Color.Lerp(m_CenterColor, Color.white, u > 0.7f ? (u - 0.7f) / 0.3f : 0f);
            c.a = 0.85f * Mathf.Clamp01(u / 0.04f);
            m_CenterFace.color = m_CenterMinute.color = m_CenterHour.color = c;

            float ring = Mathf.Clamp01((u - 0.3f) / 0.7f);
            float ringSize = Mathf.Lerp(380f, 1400f, 1f - (1f - ring) * (1f - ring));
            m_CenterRing.rectTransform.sizeDelta = new Vector2(ringSize, ringSize);
            Color r = m_CenterColor;
            r.a = ring > 0f ? (1f - ring) * 0.6f : 0f;
            m_CenterRing.color = r;
        }
    }
}
