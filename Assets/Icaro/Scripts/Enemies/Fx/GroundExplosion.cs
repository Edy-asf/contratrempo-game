using System.Collections.Generic;
using UnityEngine;

namespace Icaro
{
    // Explosão do morteiro de esporos no chão (pedido do usuário em 2026-11-13: a explosão antiga era um sprite só,
    // virado para a câmera e centrado no ar acima do ponto de queda). Três partes, em pixel art:
    // - deitada no terreno: um disco que toma a forma do chão (GroundMarker, sem a borda vermelha) com o clarão, a onda
    //   de choque abrindo até o raio do dano e o queimado que fica e some em degraus (EnemyFxArt.BlastGround);
    // - a nuvem com volume: tufos (EnemyFxArt.Billow) espalhados em 3D de verdade em volta do impacto, cada um virado para
    //   a câmera: três sobem do ponto (a coluna) e os outros abrem em cúpula para os lados e sobem devagar, com atrito;
    // - pedaços de terra, pedra e esporos acesos espirrando em arco, e uma luz âmbar rápida.
    // Anda no relógio dos inimigos (CombatTiming, até 2x com o multiplicador), para na volta no tempo (ClearAll).
    // Instâncias reaproveitadas.
    public class GroundExplosion : MonoBehaviour
    {
        const int k_Column = 3;
        const int k_Puffs = 13;
        const int k_Chunks = 12;
        const float k_GroundFps = 14f;
        const float k_ScorchHold = 3.5f;
        const float k_ScorchFade = 1.6f;
        const float k_LightTime = 0.4f;
        const float k_ChunkGravity = 18f;

        static readonly float[] k_FrameTimes = { 0.05f, 0.08f, 0.13f, 0.22f, 0.28f, 0.3f };
        static readonly Stack<GroundExplosion> s_Pool = new Stack<GroundExplosion>();
        static readonly List<GroundExplosion> s_Active = new List<GroundExplosion>();

        struct Puff
        {
            public Vector3 Position;
            public Vector3 Velocity;
            public float Delay;
            public float Scale;
            public float Pace;
            public float Buoyancy;
            public Sprite[] Frames;
        }

        struct Chunk
        {
            public Vector3 Position;
            public Vector3 Velocity;
            public int Kind;
            public float Delay;
            public bool Done;
        }

        GroundMarker m_Ground;
        Sprite[] m_GroundFrames;
        SpriteRenderer[] m_PuffRenderers;
        readonly Puff[] m_Puffs = new Puff[k_Puffs];
        SpriteRenderer[] m_ChunkRenderers;
        readonly Chunk[] m_Chunks = new Chunk[k_Chunks];
        Sprite[] m_ChunkFrames;
        Light m_Light;
        Vector3 m_Center;
        float m_Radius;
        float m_Age;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Pool.Clear();
            s_Active.Clear();
        }

        public static void Play(Vector3 point, Vector3 normal, float radius)
        {
            GroundExplosion blast = null;
            while (s_Pool.Count > 0 && !blast)
                blast = s_Pool.Pop();
            if (!blast)
                blast = Create();
            blast.Begin(point, normal, Mathf.Max(0.5f, radius));
        }

        // Some com todas (volta no tempo)
        public static void ClearAll()
        {
            for (int i = s_Active.Count - 1; i >= 0; i--)
                if (s_Active[i])
                    s_Active[i].Release();
            s_Active.Clear();
        }

        static GroundExplosion Create()
        {
            var go = new GameObject("Explosao_Chao");
            var blast = go.AddComponent<GroundExplosion>();
            blast.m_Ground = GroundMarker.Create("Queimado");
            blast.m_Ground.ShowRim = false;
            blast.m_Ground.transform.SetParent(go.transform, false);

            blast.m_PuffRenderers = new SpriteRenderer[k_Puffs];
            for (int i = 0; i < k_Puffs; i++)
                blast.m_PuffRenderers[i] = EnemyFxSprites.CreateRenderer(go.transform, "Tufo");
            blast.m_ChunkRenderers = new SpriteRenderer[k_Chunks];
            for (int i = 0; i < k_Chunks; i++)
                blast.m_ChunkRenderers[i] = EnemyFxSprites.CreateRenderer(go.transform, "Pedaco");

            var light = new GameObject("Clarao").AddComponent<Light>();
            light.transform.SetParent(go.transform, false);
            light.type = LightType.Point;
            light.color = new Color(1f, 0.62f, 0.25f);
            light.shadows = LightShadows.None;
            light.enabled = false;
            blast.m_Light = light;
            return blast;
        }

        void Begin(Vector3 point, Vector3 normal, float radius)
        {
            m_Center = point;
            m_Radius = radius;
            m_Age = 0f;
            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            gameObject.SetActive(true);
            s_Active.Add(this);

            m_GroundFrames = EnemyFxSprites.GroundBlast(radius);
            m_Ground.Place(point, radius, m_GroundFrames[0]);

            Sprite[][] billows = { EnemyFxSprites.Billow(0), EnemyFxSprites.Billow(1), EnemyFxSprites.Billow(2) };
            Vector3 up = normal.sqrMagnitude > 0.01f ? Vector3.Slerp(Vector3.up, normal.normalized, 0.4f) : Vector3.up;
            // tamanho do quadro do tufo, em metros (32 px a 24 px/m)
            float frameMeters = 32f / EnemyFxArt.PixelsPerMeter;
            for (int i = 0; i < k_Puffs; i++)
            {
                Puff p;
                p.Frames = billows[i % billows.Length];
                p.Pace = Random.Range(0.85f, 1.2f);
                if (i < k_Column)
                {
                    // a coluna: sobe do ponto, cada uma mais alto e maior
                    Vector2 jitter = Random.insideUnitCircle * radius * 0.08f;
                    p.Position = point + up * (0.25f + i * 0.35f) + new Vector3(jitter.x, 0f, jitter.y);
                    p.Velocity = up * radius * (0.9f + i * 0.45f) + new Vector3(jitter.x, 0f, jitter.y);
                    p.Scale = radius * (0.62f + i * 0.1f) / frameMeters;
                    p.Delay = i * 0.035f;
                    p.Buoyancy = 1.2f + i * 0.4f;
                }
                else
                {
                    // a cúpula: abre para os lados rente ao chão e sobe devagar
                    float angle = (i - k_Column) / (float)(k_Puffs - k_Column) * Mathf.PI * 2f + Random.Range(-0.25f, 0.25f);
                    var dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    p.Position = point + dir * radius * 0.15f + up * 0.3f;
                    p.Velocity = dir * radius * Random.Range(2.3f, 3.1f) + up * radius * Random.Range(0.15f, 0.6f);
                    p.Scale = radius * Random.Range(0.4f, 0.58f) / frameMeters;
                    p.Delay = Random.Range(0f, 0.07f);
                    p.Buoyancy = Random.Range(0.5f, 1.1f);
                }

                m_Puffs[i] = p;
                SpriteRenderer renderer = m_PuffRenderers[i];
                renderer.sprite = p.Frames[0];
                renderer.flipX = Random.value < 0.5f;
                renderer.enabled = false;
                renderer.transform.position = p.Position;
                renderer.transform.localScale = Vector3.one * p.Scale;
            }

            m_ChunkFrames = EnemyFxSprites.Debris();
            for (int i = 0; i < k_Chunks; i++)
            {
                float angle = Random.Range(0f, Mathf.PI * 2f);
                var dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                m_Chunks[i] = new Chunk
                {
                    Position = point + up * 0.2f,
                    Velocity = dir * Random.Range(2.5f, 6.5f) * Mathf.Sqrt(radius / 3f) + up * Random.Range(4f, 8.5f),
                    Kind = i % 3,
                    Delay = Random.Range(0f, 0.05f),
                    Done = false,
                };
                m_ChunkRenderers[i].enabled = false;
                m_ChunkRenderers[i].transform.localScale = Vector3.one;
            }

            m_Light.transform.position = point + up * 1.2f;
            m_Light.range = radius * 3.2f;
            m_Light.intensity = 0f;
            m_Light.enabled = true;
        }

        void LateUpdate()
        {
            float dt = CombatTiming.DeltaTime * Mathf.Clamp(CombatTiming.Multiplier, 1f, 2f);
            m_Age += dt;

            // disco no chão: os quadros da explosão, depois o queimado parado e sumindo em degraus de 25%
            float groundTime = EnemyFxArt.GroundBlastFrames / k_GroundFps;
            if (m_Age >= groundTime + k_ScorchHold + k_ScorchFade)
            {
                Release();
                return;
            }

            int frame = Mathf.Min(Mathf.FloorToInt(m_Age * k_GroundFps), m_GroundFrames.Length - 1);
            float alpha = 1f;
            if (m_Age > groundTime + k_ScorchHold)
                alpha = 1f - Mathf.Floor((m_Age - groundTime - k_ScorchHold) / k_ScorchFade * 4f) / 4f;
            m_Ground.SetFrame(m_GroundFrames[frame], 0f, alpha > 0f, alpha);

            // clarão
            if (m_Light.enabled)
            {
                float u = m_Age / k_LightTime;
                m_Light.intensity = u < 0.12f ? Mathf.Lerp(0f, 9f, u / 0.12f) : 9f * Mathf.Exp(-(u - 0.12f) * 6f);
                if (u >= 1f)
                    m_Light.enabled = false;
            }

            Camera camera = Camera.main;
            UpdatePuffs(dt, camera);
            UpdateChunks(dt, camera);
        }

        void UpdatePuffs(float dt, Camera camera)
        {
            float drag = Mathf.Exp(-3.6f * dt);
            for (int i = 0; i < k_Puffs; i++)
            {
                ref Puff p = ref m_Puffs[i];
                SpriteRenderer renderer = m_PuffRenderers[i];
                float age = m_Age - p.Delay;
                if (age < 0f)
                    continue;

                int frame = FrameAt(age / p.Pace);
                if (frame < 0)
                {
                    renderer.enabled = false;
                    continue;
                }

                p.Velocity *= drag;
                p.Velocity += Vector3.up * (p.Buoyancy * dt);
                p.Position += p.Velocity * dt;

                renderer.enabled = true;
                renderer.sprite = p.Frames[frame];
                // cresce um pouco enquanto abre
                float grow = 0.75f + 0.35f * Mathf.Clamp01(age / 0.5f);
                renderer.transform.localScale = Vector3.one * (p.Scale * grow);
                renderer.transform.position = p.Position;
                if (camera)
                    renderer.transform.rotation = Quaternion.LookRotation(p.Position - camera.transform.position,
                        camera.transform.up);
            }
        }

        // Quadro do tufo pelo tempo (os primeiros passam rápido, a fumaça fica mais); -1 depois do último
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
                if (c.Done || m_Age < c.Delay)
                    continue;

                c.Velocity += Vector3.down * (k_ChunkGravity * dt);
                c.Position += c.Velocity * dt;
                // caiu de volta no chão (ou passou muito tempo): some
                if (c.Velocity.y < 0f && c.Position.y < m_Center.y || m_Age > 2.5f)
                {
                    c.Done = true;
                    renderer.enabled = false;
                    continue;
                }

                renderer.enabled = true;
                renderer.sprite = m_ChunkFrames[c.Kind * 2 + Mathf.FloorToInt((m_Age + i * 0.07f) * 12f) % 2];
                renderer.transform.position = c.Position;
                if (camera)
                    renderer.transform.rotation = Quaternion.LookRotation(c.Position - camera.transform.position,
                        camera.transform.up);
            }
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
