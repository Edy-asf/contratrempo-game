using UnityEngine;

namespace Icaro
{
    // Pássaros de ambiente (área inicial do Bosque, 2026-11-16: os únicos animais de ambiente): bandos pequenos voando
    // em curvas largas por cima da copa, em volta do jogador. Silhueta escura em pixel art desenhada em código (4 quadros
    // batendo as asas e um planando), sempre de frente para a câmera. Seguem o relógio do mundo (KairosClock): com o
    // tempo congelado, ficam parados no ar no meio da batida. Só voam enquanto o jogador está dentro de 'Area' (o
    // Bosque; na Via, o Arquipélago fica de fora). Só visual.
    public class AmbientBirds : MonoBehaviour
    {
        [Tooltip("Área onde há pássaros (o jogador dentro dela), no mundo")]
        public Bounds Area = new Bounds(Vector3.zero, Vector3.one * 2000f);

        [Min(0)] public int Flocks = 3;
        public Vector2Int FlockSize = new Vector2Int(3, 7);

        [Tooltip("Distância do bando ao jogador (m)")]
        public Vector2 Distance = new Vector2(35f, 90f);

        [Tooltip("Altura do voo acima do jogador (m)")]
        public Vector2 Height = new Vector2(20f, 34f);

        [Tooltip("Velocidade do bando (m/s)")]
        public float Speed = 9f;

        [Tooltip("Envergadura (m)")]
        public float Wingspan = 0.9f;

        const int k_W = 14, k_H = 8, k_Frames = 5;
        const float k_FlapRate = 9f;

        static Sprite[] s_Frames;
        static Material s_Material;

        class Flock
        {
            public Vector3 Center, Velocity;
            public float Turn, TurnTimer, Altitude;
            public Transform[] Birds;
            public Vector3[] Offsets;
            public float[] Phases;
            public SpriteRenderer[] Renderers;
        }

        Flock[] m_Flocks;
        Transform m_Player, m_Camera;

        void Start()
        {
            if (s_Frames == null || s_Frames[0] == null)
                s_Frames = BuildFrames();
            m_Flocks = new Flock[Flocks];
            for (int i = 0; i < Flocks; i++)
                m_Flocks[i] = MakeFlock(i);
        }

        Flock MakeFlock(int index)
        {
            int count = Random.Range(FlockSize.x, FlockSize.y + 1);
            var flock = new Flock
            {
                Birds = new Transform[count],
                Offsets = new Vector3[count],
                Phases = new float[count],
                Renderers = new SpriteRenderer[count],
            };
            var root = new GameObject($"Bando_{index}").transform;
            root.SetParent(transform, false);
            for (int b = 0; b < count; b++)
            {
                var bird = new GameObject("Passaro");
                bird.transform.SetParent(root, false);
                var renderer = bird.AddComponent<SpriteRenderer>();
                if (s_Material)
                    renderer.sharedMaterial = s_Material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                bird.transform.localScale = Vector3.one * (Wingspan / (k_W / 16f)) * Random.Range(0.85f, 1.15f);
                flock.Birds[b] = bird.transform;
                flock.Renderers[b] = renderer;
                // Formação solta em V, um pouco espalhada na altura
                int side = b % 2 == 0 ? 1 : -1, rank = (b + 1) / 2;
                flock.Offsets[b] = new Vector3(side * rank * 1.6f + Random.Range(-0.6f, 0.6f),
                    Random.Range(-0.8f, 0.8f), -rank * 1.4f + Random.Range(-0.5f, 0.5f));
                flock.Phases[b] = Random.value * k_Frames;
            }

            flock.Altitude = Random.Range(Height.x, Height.y);
            return flock;
        }

        void Rehome(Flock flock, Vector3 player)
        {
            float angle = Random.value * Mathf.PI * 2f, distance = Random.Range(Distance.x, Distance.y);
            flock.Center = player + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
            flock.Altitude = Random.Range(Height.x, Height.y);
            flock.Center.y = player.y + flock.Altitude;
            float heading = angle + Mathf.PI * 0.5f * (Random.value < 0.5f ? 1f : -1f);
            flock.Velocity = new Vector3(Mathf.Cos(heading), 0f, Mathf.Sin(heading)) * Speed;
            flock.TurnTimer = 0f;
        }

        void Update()
        {
            if (!m_Player)
            {
                var controller = FindAnyObjectByType<Unity.FPS.Gameplay.PlayerCharacterController>();
                if (!controller)
                    return;
                m_Player = controller.transform;
                foreach (Flock flock in m_Flocks)
                    Rehome(flock, m_Player.position);
            }

            if (!m_Camera)
            {
                Camera main = Camera.main;
                if (main)
                    m_Camera = main.transform;
            }

            Vector3 player = m_Player.position;
            bool inside = Area.Contains(new Vector3(player.x, Area.center.y, player.z));
            float dt = KairosClock.DeltaTime;
            foreach (Flock flock in m_Flocks)
            {
                foreach (SpriteRenderer renderer in flock.Renderers)
                    renderer.enabled = inside;
                if (!inside)
                    continue;

                // Curvas largas: troca de vez em quando o quanto vira; puxado de volta quando se afasta demais
                flock.TurnTimer -= dt;
                if (flock.TurnTimer <= 0f)
                {
                    flock.TurnTimer = Random.Range(3f, 8f);
                    flock.Turn = Random.Range(-25f, 25f);
                }

                Vector3 toPlayer = player - flock.Center;
                toPlayer.y = 0f;
                float far = toPlayer.magnitude;
                if (far > Distance.y * 2.2f)
                {
                    Rehome(flock, player);
                    continue;
                }

                float turn = flock.Turn;
                if (far > Distance.y)
                    turn += Vector3.SignedAngle(flock.Velocity, toPlayer, Vector3.up) * 0.6f;
                flock.Velocity = Quaternion.Euler(0f, turn * dt, 0f) * flock.Velocity;
                flock.Center += flock.Velocity * dt;
                flock.Center.y = Mathf.Lerp(flock.Center.y, player.y + flock.Altitude, dt * 0.2f);

                Quaternion heading = Quaternion.LookRotation(flock.Velocity.sqrMagnitude > 0.01f
                    ? flock.Velocity
                    : Vector3.forward);
                Vector3 cameraRight = m_Camera ? m_Camera.right : Vector3.right;
                bool flip = Vector3.Dot(flock.Velocity, cameraRight) < 0f;
                for (int b = 0; b < flock.Birds.Length; b++)
                {
                    Transform bird = flock.Birds[b];
                    // Um balanço próprio de cada pássaro dentro do bando
                    float wobble = KairosClock.WorldTime * 0.8f + flock.Phases[b];
                    Vector3 offset = flock.Offsets[b] + new Vector3(Mathf.Sin(wobble) * 0.4f, Mathf.Sin(wobble * 1.3f) * 0.3f, 0f);
                    bird.position = flock.Center + heading * offset;
                    if (m_Camera)
                        bird.rotation = Quaternion.LookRotation(bird.position - m_Camera.position);
                    // Bate as asas e de vez em quando plana (o último quadro)
                    float clock = KairosClock.WorldTime * k_FlapRate + flock.Phases[b] * 7f;
                    bool glide = Mathf.Sin(KairosClock.WorldTime * 0.35f + flock.Phases[b]) > 0.55f;
                    flock.Renderers[b].sprite = s_Frames[glide ? k_Frames - 1 : (int)clock % (k_Frames - 1)];
                    flock.Renderers[b].flipX = flip;
                }
            }
        }

        // Pássaro visto de lado-baixo: corpo fusiforme, cabeça e bico à direita, cauda em leque à esquerda; asas em cima
        // (quadro 0), no meio (1), embaixo (2), no meio subindo (3) e abertas retas planando (4)
        static Sprite[] BuildFrames()
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (!s_Material && shader)
                s_Material = new Material(shader) { name = "Passaros_Sprite" };
            Color body = new Color(0.07f, 0.09f, 0.13f), wing = new Color(0.1f, 0.13f, 0.18f),
                belly = new Color(0.16f, 0.26f, 0.3f), beak = new Color(0.62f, 0.46f, 0.2f);
            int[] wingTip = { 4, 2, -3, 2, 1 };   // altura da ponta da asa em relação ao corpo
            var frames = new Sprite[k_Frames];
            for (int f = 0; f < k_Frames; f++)
            {
                var pixels = new Color[k_W * k_H];
                void Set(int x, int y, Color c)
                {
                    if (x >= 0 && x < k_W && y >= 0 && y < k_H)
                        pixels[y * k_W + x] = c;
                }

                const int cy = 3;
                // Corpo, cabeça, bico e cauda
                for (int x = 3; x <= 10; x++)
                {
                    Set(x, cy, body);
                    if (x >= 4 && x <= 9)
                        Set(x, cy - 1, belly);
                }

                Set(11, cy, body);
                Set(11, cy + 1, body);
                Set(12, cy, beak);
                Set(2, cy, body);
                Set(1, cy + 1, body);
                Set(1, cy - 1, body);
                Set(0, cy + 1, wing);
                Set(0, cy - 1, wing);

                // Asa: do ombro (x 6 e 7) até a ponta, numa linha que sobe ou desce
                int tip = wingTip[f];
                for (int s = 0; s <= 5; s++)
                {
                    float t = s / 5f;
                    int x = Mathf.RoundToInt(Mathf.Lerp(7f, f == 4 ? 4f : 5f, t));
                    int y = cy + Mathf.RoundToInt(Mathf.Lerp(0f, tip, t));
                    Set(x, y, wing);
                    Set(x - 1, y, wing);
                    if (s < 3)
                        Set(x + 1, y, wing);
                }

                var texture = new Texture2D(k_W, k_H, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp,
                    name = $"Passaro_{f}",
                };
                texture.SetPixels(pixels);
                texture.Apply(false, true);
                frames[f] = Sprite.Create(texture, new Rect(0, 0, k_W, k_H), new Vector2(0.5f, 0.5f), 16f);
            }

            return frames;
        }
    }
}
