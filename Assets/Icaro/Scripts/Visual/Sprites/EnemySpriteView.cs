using System.Collections.Generic;
using Unity.FPS.Game;
using UnityEngine;
using UnityEngine.AI;

namespace Icaro
{
    // Inimigo desenhado como sprite animado (estilo Doom), no lugar do visual 3D: um quad que gira só no eixo vertical
    // para a câmera e mostra a célula da folha (EnemySpriteSet) do clipe e da direção atuais. A direção (4 ou 8, pela
    // folha) vem do ângulo entre a frente do inimigo e a câmera. O clipe vem da IA
    // (ISpriteActionSource: parado, andando, aviso e golpe, estes presos à duração da ação) ou, sem ela, do
    // NavMeshAgent; ao levar dano, pisca e toca o clipe "Hit" (se estiver parado ou andando); ao morrer, deixa um
    // cadáver (EnemySpriteCorpse) tocando "Death". A animação segue o multiplicador de tempo (andar pelo teto de
    // movimento da ficha). O aviso de ataque pulsa em vermelho. Fica no filho "Visual" do inimigo; colisor, hitbox e
    // ponto de mira continuam os do inimigo. O shader Icaro/EnemySprite põe o destaque (contorno, névoa mais leve;
    // EnemyHighlightSettings), e o brilho mínimo sobe com ele. Ao levar dano (2026-12-10, no lugar do piscar branco):
    // tom e contorno acesos que somem em degraus, tranco numa mola e âmbar no crítico (EnemyHitSettings).
    public class EnemySpriteView : MonoBehaviour
    {
        public EnemySpriteSet Set;

        [Tooltip("Brilho mínimo (o sprite nunca some no escuro): soma a própria cor vezes este valor; as partes que " +
                 "brilham (mapa de brilho da folha) acendem na cor cheia")]
        [Range(0f, 1f)] public float MinBrightness = 0.25f;

        [Tooltip("Sem uso desde 2026-12-10 (a reação ao dano está em EnemyHitSettings)")]
        public float FlashBrightness = 3f;
        [Tooltip("Sem uso desde 2026-12-10")]
        public float FlashDuration = 0.08f;

        [Tooltip("Cor do aviso de ataque (pulsa por cima do sprite)")]
        [ColorUsage(false, true)] public Color TelegraphColor = new Color(2.2f, 0.15f, 0.1f);

        [Tooltip("Velocidade acima da qual o inimigo conta como andando (m/s), sem IA que diga")]
        public float MoveThreshold = 0.2f;

        // Clipe imposto de fora (entrada na arena: "Move" chegando pela mata, "Emerge" do Golem saindo do chão), com
        // prioridade sobre a IA; vazio = normal. Progresso negativo = pelo relógio.
        [System.NonSerialized] public string OverrideClip;
        [System.NonSerialized] public float OverrideProgress = -1f;

        static readonly int k_BaseMapST = Shader.PropertyToID("_BaseMap_ST");
        static readonly int k_EmissionColor = Shader.PropertyToID("_EmissionColor");
        static readonly int k_PixelsPerMeter = Shader.PropertyToID("_PixelsPerMeter");
        static readonly int k_OutlineOff = Shader.PropertyToID("_OutlineOff");
        static readonly int k_HitColor = Shader.PropertyToID("_HitColor");
        static readonly int k_HitOutline = Shader.PropertyToID("_HitOutline");
        static readonly Dictionary<EnemySpriteSet, Mesh> s_Meshes = new Dictionary<EnemySpriteSet, Mesh>();

        Transform m_Root;
        Transform m_Sprite;
        MeshRenderer m_Renderer;
        MaterialPropertyBlock m_Block;
        ISpriteActionSource m_Source;
        ISpriteClipSource m_ClipSource;
        NavMeshAgent m_Agent;
        EnemyStats m_Stats;
        Health m_Health;
        EnemySpriteSet.Clip m_Clip;
        float m_ClipTime;
        float m_HitTime;
        // Reação ao dano: força acesa (0 a 1, some com o tempo), quanto dela é crítico, último acerto, e as molas do
        // tranco (deslocamento no mundo) e do achatado
        float m_HitLevel;
        float m_CritLevel;
        float m_LastHit = -10f;
        float m_LastHitFrameStrength;
        int m_LastHitFrame = -1;
        Vector3 m_Jolt, m_JoltVelocity;
        float m_Squash, m_SquashVelocity;
        int m_Direction;
        int m_Frame;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_Meshes.Clear();

        void Awake()
        {
            m_Health = GetComponentInParent<Health>();
            m_Root = m_Health ? m_Health.transform : transform.root;
            m_Source = m_Root.GetComponent<ISpriteActionSource>();
            m_ClipSource = m_Root.GetComponent<ISpriteClipSource>();
            m_Agent = m_Root.GetComponent<NavMeshAgent>();
            m_Stats = m_Root.GetComponent<EnemyStats>();
            m_Block = new MaterialPropertyBlock();
            if (!Set)
                return;

            m_Sprite = new GameObject("Sprite").transform;
            m_Sprite.SetParent(transform, false);
            m_Sprite.gameObject.AddComponent<MeshFilter>().sharedMesh = MeshFor(Set);
            m_Renderer = m_Sprite.gameObject.AddComponent<MeshRenderer>();
            m_Renderer.sharedMaterial = Set.Material;
            m_Renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            m_Renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;

            if (m_Health)
            {
                m_Health.OnDamaged += OnDamaged;
                m_Health.OnDie += OnDie;
            }
        }

        void OnEnable()
        {
            // Inimigos do pool voltam a nascer: sprite visível e sem piscar
            if (m_Renderer)
                m_Renderer.enabled = true;
            m_HitTime = 0f;
            ResetHit();
            m_Clip = null;
            CombatEvents.OnDamage += OnCombatDamage;
        }

        void OnDisable() => CombatEvents.OnDamage -= OnCombatDamage;

        void ResetHit()
        {
            m_HitLevel = m_CritLevel = 0f;
            m_LastHit = -10f;
            m_Jolt = m_JoltVelocity = Vector3.zero;
            m_Squash = m_SquashVelocity = 0f;
            if (m_Sprite)
            {
                m_Sprite.localPosition = Vector3.zero;
                m_Sprite.localScale = Vector3.one;
            }
        }

        void OnDestroy()
        {
            if (m_Health)
            {
                m_Health.OnDamaged -= OnDamaged;
                m_Health.OnDie -= OnDie;
            }
        }

        // Quad do tamanho da célula com o pivô no chão; a frente olha para -Z, como o Quad do Unity
        public static Mesh MeshFor(EnemySpriteSet set)
        {
            if (s_Meshes.TryGetValue(set, out Mesh cached) && cached)
                return cached;

            float ppm = set.PixelsPerMeter;
            float x0 = -set.Pivot.x / ppm, x1 = (set.CellWidth - set.Pivot.x) / ppm;
            float y0 = -set.Pivot.y / ppm, y1 = (set.CellHeight - set.Pivot.y) / ppm;
            var mesh = new Mesh { name = set.name + "_Quad" };
            mesh.vertices = new[]
            {
                new Vector3(x0, y0, 0f), new Vector3(x1, y0, 0f), new Vector3(x0, y1, 0f), new Vector3(x1, y1, 0f),
            };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            mesh.tangents = new[]
            {
                new Vector4(1f, 0f, 0f, -1f), new Vector4(1f, 0f, 0f, -1f), new Vector4(1f, 0f, 0f, -1f),
                new Vector4(1f, 0f, 0f, -1f),
            };
            mesh.triangles = new[] { 0, 3, 1, 3, 0, 2 };
            mesh.RecalculateBounds();
            s_Meshes[set] = mesh;
            return mesh;
        }

        void OnDamaged(float damage, GameObject source)
        {
            if (!isActiveAndEnabled)
                return;
            React(damage);
            EnemySpriteSet.Clip hit = Set ? Set.Find("Hit") : null;
            if (hit != null)
                m_HitTime = hit.Duration / Mathf.Max(0.01f, CombatTiming.Multiplier);
        }

        // Força pela fração da vida máxima; tiros seguidos reagem menos; o tranco empurra para longe do jogador
        void React(float damage)
        {
            EnemyHitSettings s = EnemyHitSettings.Current;
            float max = m_Health ? Mathf.Max(1f, m_Health.MaxHealth) : 100f;
            float strength = Mathf.Lerp(s.MinStrength, 1f, Mathf.Clamp01(damage / max / s.HeavyFraction));
            float now = CombatTiming.Now;
            if (now - m_LastHit < s.RapidWindow)
                strength *= s.RapidScale;
            m_LastHit = now;
            m_LastHitFrame = Time.frameCount;
            m_LastHitFrameStrength = strength;
            m_HitLevel = Mathf.Max(m_HitLevel, strength);
            Kick(strength);
        }

        void Kick(float strength)
        {
            EnemyHitSettings s = EnemyHitSettings.Current;
            Camera camera = Camera.main;
            Vector3 away = camera ? m_Root.position - camera.transform.position : -m_Root.forward;
            away.y = 0f;
            away = away.sqrMagnitude > 0.0001f ? away.normalized : Vector3.forward;
            // Velocidade que leva a mola a ~JoltDistance (pico de um oscilador amortecido)
            float omega = Mathf.Sqrt(s.Stiffness);
            m_JoltVelocity += away * (s.JoltDistance * strength * omega * 1.6f);
            m_SquashVelocity += s.Squash * strength * omega * 1.6f;
        }

        // O crítico vem depois, pelo CombatEvents (no mesmo quadro): cor âmbar e força a mais
        void OnCombatDamage(DamageInfo info)
        {
            if (!info.IsCritical || !m_Health || info.VictimHealth != m_Health || !isActiveAndEnabled)
                return;
            EnemyHitSettings s = EnemyHitSettings.Current;
            float strength = m_LastHitFrame == Time.frameCount ? m_LastHitFrameStrength : s.MinStrength;
            float boosted = Mathf.Min(1f, strength * s.CritBoost);
            m_HitLevel = Mathf.Max(m_HitLevel, boosted);
            m_CritLevel = 1f;
            Kick(boosted - strength);
        }

        // Molas do tranco e do achatado e o tom/contorno sumindo; devolve a força acesa em degraus (0 a 1)
        float UpdateHit(float dt)
        {
            EnemyHitSettings s = EnemyHitSettings.Current;
            if (dt > 0f)
            {
                dt = Mathf.Min(dt, 0.05f);
                m_HitLevel = Mathf.Max(0f, m_HitLevel - dt / s.Duration);
                if (m_HitLevel <= 0f)
                    m_CritLevel = 0f;
                m_JoltVelocity += (-s.Stiffness * m_Jolt - s.Damping * m_JoltVelocity) * dt;
                m_Jolt += m_JoltVelocity * dt;
                if (m_Jolt.magnitude > s.MaxJolt)
                {
                    m_Jolt = m_Jolt.normalized * s.MaxJolt;
                    m_JoltVelocity *= 0.5f;
                }
                m_SquashVelocity += (-s.Stiffness * m_Squash - s.Damping * m_SquashVelocity) * dt;
                m_Squash = Mathf.Clamp(m_Squash + m_SquashVelocity * dt, -s.Squash, s.Squash * 1.5f);
            }

            m_Sprite.position = transform.position + m_Jolt;
            m_Sprite.localScale = new Vector3(1f + m_Squash * 0.5f, 1f - m_Squash, 1f);
            int steps = Mathf.Max(1, s.Steps);
            return m_HitLevel <= 0f ? 0f : Mathf.Ceil(m_HitLevel * steps) / steps;
        }

        void OnDie()
        {
            if (!m_Renderer || !m_Renderer.enabled)
                return;
            ResetHit();
            EnemySpriteCorpse.Spawn(Set, m_Sprite, m_Direction, MinBrightness);
            m_Renderer.enabled = false;
        }

        void LateUpdate()
        {
            if (!m_Renderer || !m_Renderer.enabled)
                return;
            Camera camera = Camera.main;
            if (!camera)
                return;

            // Gira só no eixo vertical, de frente para a câmera
            Vector3 eye = camera.transform.position;
            Vector3 away = m_Sprite.position - eye;
            away.y = 0f;
            if (away.sqrMagnitude > 0.0001f)
                m_Sprite.rotation = Quaternion.LookRotation(away);

            m_Direction = DirectionTo(eye, Set.Directions);
            float dt = CombatTiming.DeltaTime;
            m_HitTime -= dt;
            float hitShown = UpdateHit(dt);

            // Clipe: aviso e golpe da IA; dano por cima de parado e andando; senão parado ou andando
            SpriteAction action = m_Source != null ? m_Source.SpriteAction : SpriteAction.Idle;
            float progress = m_Source != null ? m_Source.SpriteActionProgress : -1f;
            if (m_Source == null && m_Agent && m_Agent.enabled && m_Agent.velocity.sqrMagnitude > MoveThreshold * MoveThreshold)
                action = SpriteAction.Move;

            string name = action.ToString();
            bool warning = action == SpriteAction.Windup || action == SpriteAction.Windup2;
            bool busy = warning || action == SpriteAction.Attack || action == SpriteAction.Attack2;
            // Clipe pelo nome (chefes): tem prioridade enquanto existir na folha
            bool hidden = false;
            string named = m_ClipSource != null ? m_ClipSource.SpriteClip : null;
            if (!string.IsNullOrEmpty(OverrideClip) && Set.Find(OverrideClip) != null)
            {
                name = OverrideClip;
                progress = OverrideProgress;
                warning = false;
                busy = true;
                action = name == "Move" ? SpriteAction.Move : SpriteAction.Idle;
            }
            else if (!string.IsNullOrEmpty(named) && Set.Find(named) != null)
            {
                name = named;
                progress = m_ClipSource.SpriteClipProgress;
                warning = m_ClipSource.SpriteClipWarning;
                hidden = m_ClipSource.SpriteHidden;
                busy = true;
            }

            if (!busy && m_HitTime > 0f && Set.Find("Hit") != null)
            {
                name = "Hit";
                progress = -1f;
            }

            EnemySpriteSet.Clip clip = Set.Find(name) ?? Set.Find("Idle");
            if (clip == null)
                return;
            if (clip != m_Clip)
            {
                m_Clip = clip;
                m_ClipTime = 0f;
            }

            float speed = action == SpriteAction.Move && name == "Move"
                ? CombatTiming.Movement(m_Stats)
                : CombatTiming.Multiplier;
            m_ClipTime += dt * speed;
            m_Frame = FrameAt(clip, m_ClipTime, progress);

            EnemyHighlightSettings.Push();
            m_Renderer.GetPropertyBlock(m_Block);
            m_Block.SetVector(k_BaseMapST, Set.CellST(clip.Row + m_Direction, m_Frame));
            m_Block.SetFloat(k_PixelsPerMeter, Set.PixelsPerMeter);
            m_Block.SetFloat(k_OutlineOff, hidden ? 1f : 0f);
            Color emission = Color.white * EnemyHighlightSettings.Brightness(MinBrightness);
            if (warning)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(CombatTiming.Now * 22f);
                emission = Color.Lerp(emission, TelegraphColor, 0.35f + 0.65f * pulse);
            }
            EnemyHitSettings hit = EnemyHitSettings.Current;
            if (hitShown > 0f && !hidden)
            {
                emission = Color.Lerp(emission, Color.Lerp(hit.TintColor, hit.CritTintColor, m_CritLevel),
                    hitShown * hit.TintAmount);
                Color outline = Color.Lerp(hit.OutlineColor, hit.CritOutlineColor, m_CritLevel);
                outline.a = 1f;
                m_Block.SetColor(k_HitColor, outline);
                m_Block.SetFloat(k_HitOutline, Mathf.Lerp(hit.OutlinePixels.x, hit.OutlinePixels.y, hitShown));
            }
            else
            {
                m_Block.SetColor(k_HitColor, Color.clear);
                m_Block.SetFloat(k_HitOutline, 0f);
            }
            m_Block.SetColor(k_EmissionColor, emission / Mathf.Max(0.01f, Set.BodyGlow));
            m_Renderer.SetPropertyBlock(m_Block);
        }

        // De que lado do inimigo a câmera está, no sentido horário visto de cima a partir da frente: com 4 direções,
        // 0 frente, 1 direita, 2 costas, 3 esquerda; com 8, as diagonais ficam entre elas (0 frente, 2 direita...)
        int DirectionTo(Vector3 eye, int directions)
        {
            Vector3 forward = m_Root.forward;
            forward.y = 0f;
            Vector3 toEye = eye - m_Root.position;
            toEye.y = 0f;
            float angle = Vector3.SignedAngle(forward, toEye, Vector3.up);
            if (angle < 0f)
                angle += 360f;
            int n = directions == 8 ? 8 : 4;
            return Mathf.RoundToInt(angle / (360f / n)) % n;
        }

        public static int FrameAt(EnemySpriteSet.Clip clip, float time, float progress)
        {
            if (progress >= 0f)
                return Mathf.Clamp(Mathf.FloorToInt(progress * clip.Frames), 0, clip.Frames - 1);
            int frame = Mathf.FloorToInt(time * clip.Fps);
            return clip.Loop ? frame % clip.Frames : Mathf.Min(frame, clip.Frames - 1);
        }
    }
}
