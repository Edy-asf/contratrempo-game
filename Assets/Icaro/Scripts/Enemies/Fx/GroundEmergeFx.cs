using System.Collections.Generic;
using UnityEngine;

namespace Icaro
{
    // Chão de onde o Golem sai (pedido do usuário em 2026-11-13: o Golem não chega andando como os outros, surge do
    // chão se desenterrando). Em pixel art, como a explosão do morteiro:
    // - aviso: rachaduras abrindo do ponto, com a luz ciano do núcleo lá embaixo (EnemyFxArt.CrackGround, num disco
    //   que toma a forma do chão, GroundMarker sem a borda vermelha), luz ciano crescendo, tremor e ronco;
    // - estouro (quando o Golem começa a sair): a terra se abre, torrões e pedras espirram e tufos de poeira
    //   (EnemyFxArt.Dust) sobem em anel; no meio da subida, um segundo jorro menor;
    // - o buraco revirado fica no chão e some em degraus.
    // Anda no relógio dos inimigos; some na volta no tempo (ClearAll). Instâncias reaproveitadas.
    public class GroundEmergeFx : MonoBehaviour
    {
        const int k_Puffs = 12;
        const int k_Chunks = 18;
        const float k_SettleFps = 8f;
        const float k_Hold = 3.5f;
        const float k_Fade = 1.6f;
        const float k_Gravity = 18f;

        static readonly float[] k_FrameTimes = { 0.12f, 0.22f, 0.32f, 0.38f, 0.42f };
        static readonly Stack<GroundEmergeFx> s_Pool = new Stack<GroundEmergeFx>();
        static readonly List<GroundEmergeFx> s_Active = new List<GroundEmergeFx>();

        struct Puff
        {
            public Vector3 Position, Velocity;
            public float Start, Scale, Pace;
            public Sprite[] Frames;
            public bool Live;
        }

        struct Chunk
        {
            public Vector3 Position, Velocity;
            public float Start;
            public int Kind;
            public bool Live;
        }

        GroundMarker m_Ground;
        Sprite[] m_Frames;
        SpriteRenderer[] m_PuffRenderers;
        readonly Puff[] m_Puffs = new Puff[k_Puffs];
        SpriteRenderer[] m_ChunkRenderers;
        readonly Chunk[] m_Chunks = new Chunk[k_Chunks];
        Sprite[] m_ChunkFrames;
        Sprite[][] m_Dust;
        Light m_Light;
        Vector3 m_Center;
        float m_Radius, m_Warn, m_Emerge, m_Age, m_ShakeAt;
        bool m_Burst, m_Second, m_Small;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Pool.Clear();
            s_Active.Clear();
        }

        // warning: aviso antes do estouro; emerge: quanto o Golem leva para sair (os dois já no relógio dos inimigos)
        // small: a Flor-canhão brotando da pedra do poleiro (menos pedaços, tremor e luz, só pedra, sons próprios)
        public static void Play(Vector3 point, float radius, float warning, float emerge, bool small = false)
        {
            GroundEmergeFx fx = null;
            while (s_Pool.Count > 0 && !fx)
                fx = s_Pool.Pop();
            if (!fx)
                fx = Create();
            fx.m_Small = small;
            fx.Begin(point, Mathf.Max(small ? 0.6f : 1f, radius), Mathf.Max(0.1f, warning), Mathf.Max(0.1f, emerge));
        }

        public static void ClearAll()
        {
            for (int i = s_Active.Count - 1; i >= 0; i--)
                if (s_Active[i])
                    s_Active[i].Release();
            s_Active.Clear();
        }

        static GroundEmergeFx Create()
        {
            var go = new GameObject("Golem_Chao");
            var fx = go.AddComponent<GroundEmergeFx>();
            fx.m_Ground = GroundMarker.Create("Rachaduras");
            fx.m_Ground.ShowRim = false;
            fx.m_Ground.transform.SetParent(go.transform, false);
            fx.m_PuffRenderers = new SpriteRenderer[k_Puffs];
            for (int i = 0; i < k_Puffs; i++)
                fx.m_PuffRenderers[i] = EnemyFxSprites.CreateRenderer(go.transform, "Poeira");
            fx.m_ChunkRenderers = new SpriteRenderer[k_Chunks];
            for (int i = 0; i < k_Chunks; i++)
                fx.m_ChunkRenderers[i] = EnemyFxSprites.CreateRenderer(go.transform, "Torrao");

            var light = new GameObject("Luz_Nucleo").AddComponent<Light>();
            light.transform.SetParent(go.transform, false);
            light.type = LightType.Point;
            light.color = new Color(0.35f, 0.9f, 1f);
            light.shadows = LightShadows.None;
            light.enabled = false;
            fx.m_Light = light;
            return fx;
        }

        void Begin(Vector3 point, float radius, float warning, float emerge)
        {
            m_Center = point;
            m_Radius = radius;
            m_Warn = warning;
            m_Emerge = emerge;
            m_Age = 0f;
            m_ShakeAt = 0f;
            m_Burst = m_Second = false;
            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            gameObject.SetActive(true);
            s_Active.Add(this);

            m_Frames = EnemyFxSprites.CrackGround(radius);
            m_ChunkFrames = EnemyFxSprites.Debris();
            m_Dust = new[] { EnemyFxSprites.Dust(0), EnemyFxSprites.Dust(1), EnemyFxSprites.Dust(2) };
            m_Ground.Place(point, radius, m_Frames[0]);
            for (int i = 0; i < k_Puffs; i++)
            {
                m_Puffs[i].Live = false;
                m_PuffRenderers[i].enabled = false;
            }

            for (int i = 0; i < k_Chunks; i++)
            {
                m_Chunks[i].Live = false;
                m_ChunkRenderers[i].enabled = false;
            }

            m_Light.transform.position = point + Vector3.up * 0.6f;
            m_Light.range = radius * 2.5f;
            m_Light.intensity = 0f;
            m_Light.enabled = true;
            // a Flor-canhão brota sem som (pedido do usuário em 2026-11-14: poluição sonora)
            if (!m_Small)
                EnemySounds.Play(EnemySounds.GolemRumble, point, 0.9f, 1.2f / warning, 0.03f, 10f);
        }

        void LateUpdate()
        {
            float dt = CombatTiming.DeltaTime;
            m_Age += dt;
            float end = m_Warn + m_Emerge + k_Hold + k_Fade;
            if (m_Age >= end)
            {
                Release();
                return;
            }

            // disco: rachaduras pelo aviso, o estouro e o buraco assentando; depois some em degraus de 25%
            int frame;
            if (m_Age < m_Warn)
                frame = Mathf.Min(4, Mathf.FloorToInt(m_Age / m_Warn * 5f));
            else
                frame = Mathf.Min(EnemyFxArt.CrackFrames - 1, 5 + Mathf.FloorToInt((m_Age - m_Warn) * k_SettleFps));
            float alpha = 1f;
            float fadeStart = m_Warn + m_Emerge + k_Hold;
            if (m_Age > fadeStart)
                alpha = 1f - Mathf.Floor((m_Age - fadeStart) / k_Fade * 4f) / 4f;
            m_Ground.SetFrame(m_Frames[frame], 0f, alpha > 0f, alpha);

            // aviso: luz ciano crescendo e tremor perto
            if (m_Age < m_Warn)
            {
                float u = m_Age / m_Warn;
                m_Light.intensity = Mathf.Lerp(0.2f, m_Small ? 1.6f : 4f, u * u) * (0.85f + 0.15f * Mathf.Sin(m_Age * 40f));
                if (m_Age >= m_ShakeAt)
                {
                    m_ShakeAt = m_Age + 0.25f;
                    Shake(0.05f + 0.1f * u);
                }
            }
            else if (!m_Burst)
                Burst();
            else if (m_Light.enabled)
            {
                m_Light.intensity *= Mathf.Exp(-dt * 10f);
                if (m_Light.intensity < 0.05f)
                    m_Light.enabled = false;
            }

            if (m_Burst && !m_Second && m_Age >= m_Warn + m_Emerge * 0.5f)
            {
                m_Second = true;
                Throw(m_Small ? 3 : 8, m_Age, m_Small ? 0.4f : 0.6f, 1);
                Puffs(k_Puffs - 7, m_Small ? 3 : 7, m_Age, 0.45f);
                Shake(0.18f);
            }

            Camera camera = Camera.main;
            UpdatePuffs(dt, camera);
            UpdateChunks(dt, camera);
        }

        void Burst()
        {
            m_Burst = true;
            m_Light.intensity = m_Small ? 3f : 9f;
            Throw(m_Small ? 7 : k_Chunks - 8, m_Age, m_Small ? 0.55f : 1f, m_Small ? 1 : 0);
            Puffs(0, m_Small ? 5 : 7, m_Age, m_Small ? 0.9f : 0.7f);
            Shake(0.35f);
        }

        // Espirra 'count' pedaços (torrões e pedras; kind 0 terra, 1 pedra) a partir do primeiro livre
        void Throw(int count, float start, float force, int bias)
        {
            for (int i = 0, thrown = 0; i < k_Chunks && thrown < count; i++)
            {
                if (m_Chunks[i].Live)
                    continue;
                float angle = Random.Range(0f, Mathf.PI * 2f);
                var dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                m_Chunks[i] = new Chunk
                {
                    Position = m_Center + dir * m_Radius * 0.25f + Vector3.up * 0.2f,
                    Velocity = (dir * Random.Range(2f, 5.5f) + Vector3.up * Random.Range(4.5f, 9f)) * force,
                    Start = start + Random.Range(0f, 0.08f),
                    Kind = m_Small ? 1 : thrown % 3 == 2 ? 1 - bias : bias == 1 ? 1 : thrown % 2,
                    Live = true,
                };
                thrown++;
            }
        }

        // Tufos de poeira em anel, a partir do índice 'first'
        void Puffs(int first, int count, float start, float size)
        {
            float frameMeters = 32f / EnemyFxArt.PixelsPerMeter;
            for (int k = 0; k < count && first + k < k_Puffs; k++)
            {
                int i = first + k;
                float angle = k / (float)count * Mathf.PI * 2f + Random.Range(-0.3f, 0.3f);
                var dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                m_Puffs[i] = new Puff
                {
                    Position = m_Center + dir * m_Radius * Random.Range(0.35f, 0.55f) + Vector3.up * 0.4f,
                    Velocity = dir * m_Radius * Random.Range(0.5f, 0.9f) + Vector3.up * Random.Range(1.2f, 2.4f),
                    Start = start + Random.Range(0f, 0.12f),
                    Scale = m_Radius * size * Random.Range(0.8f, 1.15f) / frameMeters,
                    Pace = Random.Range(0.85f, 1.25f),
                    Frames = m_Dust[i % m_Dust.Length],
                    Live = true,
                };
                m_PuffRenderers[i].flipX = Random.value < 0.5f;
            }
        }

        void UpdatePuffs(float dt, Camera camera)
        {
            float drag = Mathf.Exp(-2.4f * dt);
            for (int i = 0; i < k_Puffs; i++)
            {
                ref Puff p = ref m_Puffs[i];
                SpriteRenderer renderer = m_PuffRenderers[i];
                if (!p.Live || m_Age < p.Start)
                    continue;
                int frame = FrameAt((m_Age - p.Start) / p.Pace);
                if (frame < 0)
                {
                    p.Live = false;
                    renderer.enabled = false;
                    continue;
                }

                p.Velocity *= drag;
                p.Velocity += Vector3.up * (0.4f * dt);
                p.Position += p.Velocity * dt;
                renderer.enabled = true;
                renderer.sprite = p.Frames[frame];
                float grow = 0.7f + 0.4f * Mathf.Clamp01((m_Age - p.Start) / 0.8f);
                renderer.transform.localScale = Vector3.one * (p.Scale * grow);
                renderer.transform.position = p.Position;
                if (camera)
                    renderer.transform.rotation = Quaternion.LookRotation(p.Position - camera.transform.position,
                        camera.transform.up);
            }
        }

        static int FrameAt(float age)
        {
            float t = 0f;
            for (int f = 0; f < k_FrameTimes.Length; f++)
            {
                t += k_FrameTimes[f];
                if (age < t)
                    return f;
            }

            return -1;
        }

        void UpdateChunks(float dt, Camera camera)
        {
            for (int i = 0; i < k_Chunks; i++)
            {
                ref Chunk c = ref m_Chunks[i];
                SpriteRenderer renderer = m_ChunkRenderers[i];
                if (!c.Live || m_Age < c.Start)
                    continue;
                c.Velocity += Vector3.down * (k_Gravity * dt);
                c.Position += c.Velocity * dt;
                if (c.Velocity.y < 0f && c.Position.y < m_Center.y || m_Age - c.Start > 2.5f)
                {
                    c.Live = false;
                    renderer.enabled = false;
                    continue;
                }

                renderer.enabled = true;
                renderer.sprite = m_ChunkFrames[c.Kind * 2 + Mathf.FloorToInt((m_Age + i * 0.07f) * 12f) % 2];
                renderer.transform.position = c.Position;
                renderer.transform.localScale = Vector3.one * (m_Small ? 1f : 1.4f);
                if (camera)
                    renderer.transform.rotation = Quaternion.LookRotation(c.Position - camera.transform.position,
                        camera.transform.up);
            }
        }

        // Tremor da câmera pela distância do jogador (nada a mais de 25 m)
        void Shake(float amount)
        {
            Camera camera = Camera.main;
            if (!camera)
                return;
            float distance = Vector3.Distance(camera.transform.position, m_Center);
            float k = Mathf.Clamp01(1f - distance / 25f);
            if (m_Small)
                k *= 0.25f;
            if (k > 0f)
                CameraShake.AddTrauma(amount * k);
        }

        void Release()
        {
            m_Light.enabled = false;
            s_Active.Remove(this);
            gameObject.SetActive(false);
            s_Pool.Push(this);
        }
    }
}
