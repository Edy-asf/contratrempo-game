using System.Collections;
using UnityEngine;

namespace Icaro
{
    // Sala 6 do Bosque, o Templo dos Mineiros (planta v3; regras do usuário em 2026-11-23, simplificadas em 2026-11-25:
    // "só esperar o tempo acabar", sem o roubo de areia e com o Golem): ao chegar na arena, a barreira de areia sobe (o
    // domo no estilo "Areia", LockOnEnter) e ninguém passa direto; a luta só começa quando o jogador desperta a
    // ampulheta do guardião com G, perto do pedestal. A ampulheta enche junto com a música da sala
    // (TimeMusic.RoomTrack, até o fim do ápice da faixa, Track.EndAt; sem música, FallbackLength
    // segundos) e, quando a música acaba, explode: clarão lilás, cacos e tremor, e todos os inimigos da sala morrem (o
    // RoomManager corta os reforços); a barreira se estilhaça no fim da sala, como o domo. Os inimigos não param de vir;
    // entre eles, o Golem (ExtraEnemies). Posto pelo gerador do Bosque no objeto da sala.
    public class HourglassObjective : RoomObjective
    {
        [Tooltip("Centro do pedestal, no chão (onde o jogador desperta a ampulheta)")]
        public Transform Pedestal;

        [Tooltip("Vidro e areia da ampulheta (acendem enchendo e somem na explosão)")]
        public Renderer[] Glass;

        public Light Glow;

        [Tooltip("Meio da ampulheta (onde ela explode)")]
        public Transform Center;

        [Tooltip("Inimigos a mais desta sala, somados à tabela dela (o Golem)")]
        public CombatBalance.SpawnWeight[] Extra;

        [Tooltip("Distância do centro do pedestal (no plano) para poder despertar a ampulheta (m)")]
        public float Radius = 7.5f;

        [Tooltip("Duração sem música (s)")]
        public float FallbackLength = 160f;

        static readonly Color k_Lilac = new Color(0.72f, 0.5f, 1f);
        static readonly int k_Emission = Shader.PropertyToID("_EmissionColor");

        RoomManager m_Room;
        bool m_Activated;
        bool m_Combat;
        bool m_Complete;
        float m_Charge;
        float m_LastTime = -1f;
        float m_Timer;
        float m_Left = -1f;
        float m_BaseIntensity;
        float m_BaseRange;
        MaterialPropertyBlock m_Block;
        ParticleSystem m_Shards;

        public override bool Activated => m_Activated;
        public override bool Complete => m_Complete;
        public override bool LockOnEnter => true;
        public override string DomeStyle => "Areia";
        public override string StartText => "Desperte a ampulheta do guardião";
        public override string Text => "Aguente até a ampulheta encher";
        public override int Count => m_Combat && !m_Complete && m_Left >= 0f ? Mathf.CeilToInt(m_Left) : -1;
        public override CombatBalance.SpawnWeight[] ExtraEnemies => Extra;

        public bool IsRunning => m_Combat && !m_Complete;

        // De 0 (vazia) a 1 (cheia)
        public float Charge => m_Charge;

        void Awake()
        {
            m_Room = GetComponent<RoomManager>();
            m_Block = new MaterialPropertyBlock();
            if (Glow)
            {
                m_BaseIntensity = Glow.intensity;
                m_BaseRange = Glow.range;
            }
        }

        void Start()
        {
            m_Shards = BuildShards(Center ? Center.position : transform.position);
            SetGlow(0.15f);
        }

        void OnDisable() => InteractPrompt.Set(this, null);

        public override void OnCombatBegin() => m_Combat = true;

        void Update()
        {
            if (!m_Activated)
            {
                UpdateWaiting();
                return;
            }

            if (!m_Combat || m_Complete)
                return;

            UpdateCharge();
            // Nos últimos 15% a ampulheta pulsa cada vez mais rápido, avisando a explosão
            float pulse = 1f;
            if (m_Charge > 0.85f)
                pulse = 0.8f + 0.2f * Mathf.Sin(Time.time * Mathf.Lerp(4f, 22f, (m_Charge - 0.85f) / 0.15f));
            SetGlow(Mathf.Lerp(0.35f, 2.6f, m_Charge) * pulse);

            if (m_Charge >= 0.999f)
            {
                m_Charge = 1f;
                m_Complete = true;
                StartCoroutine(Explode());
            }
        }

        // Antes da luta: a ampulheta pulsa fraca e o aviso aparece perto do pedestal
        void UpdateWaiting()
        {
            SetGlow(0.2f + 0.12f * Mathf.Sin(Time.unscaledTime * 2.2f));
            Vector3 c = Pedestal ? Pedestal.position : transform.position;
            bool near = m_Room && m_Room.WaitingForObjective && BossTarget.Exists &&
                        BossTarget.FlatDistance(c) <= Radius && Mathf.Abs(BossTarget.Feet.y - c.y) < 4f;
            InteractPrompt.Set(this, near ? "Despertar a ampulheta" : null);
            if (!near || !InteractPrompt.Pressed)
                return;

            m_Activated = true;
            InteractPrompt.Set(this, null);
            Vector3 at = Center ? Center.position : c;
            EnemySounds.Play(EnemySounds.PlasmaCharge, at, 0.8f, 0.55f, 0f, 30f);
            if (m_Shards)
            {
                m_Shards.transform.position = at;
                m_Shards.Emit(40);
            }
        }

        // A areia é a posição da fita da música da sala; quando a fita dá a volta (ou chega ao fim), encheu
        void UpdateCharge()
        {
            TimeMusic music = TimeMusic.Instance;
            if (music && m_Room && music.RoomTrack(m_Room.ArenaNumber, out float time, out float length, out float pitch) &&
                length > 1f)
            {
                if (m_LastTime > length * 0.8f && time < m_LastTime - 5f)
                    time = length;
                m_LastTime = time;
                m_Charge = Mathf.Max(m_Charge, Mathf.Clamp01(time / length));
                m_Left = Mathf.Max(0f, (length - time) / Mathf.Max(0.05f, pitch));
            }
            else
            {
                m_Timer += Time.deltaTime;
                m_Charge = Mathf.Clamp01(m_Timer / FallbackLength);
                m_Left = Mathf.Max(0f, FallbackLength - m_Timer);
            }
        }

        // ---------- visual ----------

        void SetGlow(float amount)
        {
            if (Glass != null)
            {
                foreach (Renderer renderer in Glass)
                {
                    if (!renderer)
                        continue;
                    renderer.GetPropertyBlock(m_Block);
                    m_Block.SetColor(k_Emission, k_Lilac * Mathf.Max(0f, amount));
                    renderer.SetPropertyBlock(m_Block);
                }
            }

            if (Glow)
            {
                Glow.intensity = m_BaseIntensity * Mathf.Max(0.2f, amount);
                Glow.range = m_BaseRange * Mathf.Lerp(1f, 1.8f, m_Charge);
            }
        }

        // Cheia: a luz incha, o vidro estoura em cacos e areia acesa, tremor e estrondo; depois a luz apaga devagar
        IEnumerator Explode()
        {
            Vector3 at = Center ? Center.position : transform.position;
            for (float t = 0f; t < 0.35f; t += Time.deltaTime)
            {
                SetGlow(Mathf.Lerp(2.6f, 8f, t / 0.35f));
                yield return null;
            }

            if (Glass != null)
                foreach (Renderer renderer in Glass)
                    if (renderer)
                        renderer.enabled = false;
            if (m_Shards)
            {
                m_Shards.transform.position = at;
                m_Shards.Emit(500);
            }

            EnemySounds.Play(EnemySounds.MortarBlast, at, 1f, 0.5f, 0f, 60f);
            EnemySounds.Play(EnemySounds.GolemEmerge, at, 0.8f, 0.8f, 0f, 60f);
            CameraShake.AddTrauma(0.85f);

            if (Glow)
            {
                Glow.range = m_BaseRange * 4f;
                for (float t = 0f; t < 1.8f; t += Time.deltaTime)
                {
                    Glow.intensity = m_BaseIntensity * Mathf.Lerp(14f, 0f, t / 1.8f);
                    yield return null;
                }

                Glow.enabled = false;
            }
        }

        // Cacos (estouro em esfera, caem com gravidade), aditivos lilás e âmbar
        ParticleSystem BuildShards(Vector3 at)
        {
            var go = new GameObject("Cacos_Ampulheta");
            go.transform.SetParent(transform, true);
            go.transform.position = at;
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.85f, 0.6f, 1f), new Color(1f, 0.8f, 0.45f));
            main.maxParticles = 900;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 16f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.45f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 1f;

            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 0f;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.6f;
            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));
            ParticleSystem.RotationOverLifetimeModule spin = system.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-4f, 4f);
            ParticleSystem.CollisionModule collision = system.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.World;
            collision.bounce = 0.25f;
            collision.dampen = 0.5f;
            collision.lifetimeLoss = 0.2f;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            var material = Resources.Load<Material>("Domo/Domo_Estilhacos");
            if (!material)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                material = shader ? new Material(shader) : null;
            }

            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            system.Play();
            return system;
        }
    }
}
