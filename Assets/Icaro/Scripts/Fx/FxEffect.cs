using System;
using System.Collections.Generic;
using UnityEngine;

namespace Icaro
{
    // Um efeito 3D montado em código (FxLibrary): sistemas de partículas (FxSystem), peças de malha animadas (FxShell)
    // e um clarão de luz (FxLights), reaproveitados por chave (pool). Play põe o efeito no lugar, virado para 'forward'
    // (+z local: cones de impacto saem pela normal; anéis deitam no plano XY), com tamanho, velocidade e forma das
    // partículas e a escala das malhas multiplicados por 'scale'. Relógio do jogador ou do mundo (World: efeitos dos
    // inimigos andam no CombatTiming, ficam lentos na câmera lenta e somem na volta no tempo). De longe (DetailDistance)
    // os sistemas marcados como detalhe não tocam.
    public class FxEffect : MonoBehaviour
    {
        const int k_MaxPerKey = 16;
        const float k_DetailDistance = 45f;

        static readonly Dictionary<string, Stack<FxEffect>> s_Pool = new Dictionary<string, Stack<FxEffect>>();
        static readonly Dictionary<string, List<FxEffect>> s_Active = new Dictionary<string, List<FxEffect>>();
        static readonly List<FxEffect> s_All = new List<FxEffect>();
        static Transform s_Root;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Pool.Clear();
            s_Active.Clear();
            s_All.Clear();
            s_Root = null;
        }

        // Duração total (segundos) até voltar para o pool; o FxLibrary calcula pelas peças
        public float Duration = 2f;

        // Clarão de luz ao tocar (intensidade 0 = sem luz)
        public Color LightColor = Color.white;
        public float LightIntensity;
        public float LightRange = 8f;
        public float LightLife = 0.25f;
        public Vector3 LightOffset;

        string m_Key;
        bool m_World;
        float m_Age;
        float m_Scale = 1f;
        bool m_Playing;
        ParticleSystem[] m_Systems;
        bool[] m_Detail;
        float[] m_BaseSpeed, m_BaseSize, m_BaseRadius, m_BaseGravity, m_BaseRate;
        Vector3[] m_BaseBox, m_BaseVelocity;
        float[] m_BaseRadial, m_BaseNoise;
        FxShell[] m_Shells;
        Transform m_Follow;

        // Prévias no Editor: toca os detalhes mesmo sem câmera do jogo perto
        public static bool ForceDetail;

        public bool Playing => m_Playing;
        public float Age => m_Age;

        // ---------- pool ----------

        public static FxEffect Play(string key, Func<Transform, FxEffect> build, Vector3 position, Vector3 forward,
            float scale = 1f, bool world = false)
        {
            FxEffect effect = Take(key, build);
            if (!effect)
                return null;
            effect.Begin(position, forward, scale, world);
            return effect;
        }

        static FxEffect Take(string key, Func<Transform, FxEffect> build)
        {
            if (!s_Root)
            {
                s_Root = new GameObject("Fx_Efeitos").transform;
            }

            if (!s_Active.TryGetValue(key, out List<FxEffect> active))
                s_Active[key] = active = new List<FxEffect>();
            active.RemoveAll(e => !e);

            FxEffect effect = null;
            if (s_Pool.TryGetValue(key, out Stack<FxEffect> pool))
                while (pool.Count > 0 && !effect)
                    effect = pool.Pop();

            if (!effect && active.Count >= k_MaxPerKey)
            {
                // Muitos ao mesmo tempo: reaproveita o mais velho
                effect = active[0];
                active.RemoveAt(0);
                effect.StopAll();
            }

            if (!effect)
            {
                var go = new GameObject("Fx_" + key);
                go.transform.SetParent(s_Root, false);
                effect = build(go.transform);
                if (!effect)
                {
                    Destroy(go);
                    return null;
                }

                effect.m_Key = key;
                effect.Cache();
                s_All.Add(effect);
            }

            active.Add(effect);
            return effect;
        }

        // Some com todos os efeitos do mundo (volta no tempo, troca de sala)
        public static void ClearWorld()
        {
            foreach (FxEffect effect in s_All)
                if (effect && effect.m_Playing && effect.m_World)
                    effect.Finish();
        }

        // ---------- tocar ----------

        void Cache()
        {
            m_Systems = GetComponentsInChildren<ParticleSystem>(true);
            int n = m_Systems.Length;
            m_Detail = new bool[n];
            m_BaseSpeed = new float[n];
            m_BaseSize = new float[n];
            m_BaseRadius = new float[n];
            m_BaseGravity = new float[n];
            m_BaseRate = new float[n];
            m_BaseBox = new Vector3[n];
            m_BaseVelocity = new Vector3[n];
            m_BaseRadial = new float[n];
            m_BaseNoise = new float[n];
            for (int i = 0; i < n; i++)
            {
                ParticleSystem system = m_Systems[i];
                m_Detail[i] = system.gameObject.name.EndsWith("~");
                var main = system.main;
                m_BaseSpeed[i] = main.startSpeedMultiplier;
                m_BaseSize[i] = main.startSizeMultiplier;
                m_BaseGravity[i] = main.gravityModifierMultiplier;
                m_BaseRadius[i] = system.shape.radius;
                m_BaseBox[i] = system.shape.scale;
                m_BaseRate[i] = system.emission.rateOverDistanceMultiplier;
                var velocity = system.velocityOverLifetime;
                m_BaseVelocity[i] = new Vector3(velocity.xMultiplier, velocity.yMultiplier, velocity.zMultiplier);
                m_BaseRadial[i] = velocity.radialMultiplier;
                m_BaseNoise[i] = system.noise.strengthMultiplier;
            }

            m_Shells = GetComponentsInChildren<FxShell>(true);
            foreach (FxShell shell in m_Shells)
                shell.Hide();
        }

        void Begin(Vector3 position, Vector3 forward, float scale, bool world)
        {
            transform.SetPositionAndRotation(position,
                forward.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(forward, Mathf.Abs(forward.normalized.y) > 0.95f ? Vector3.forward : Vector3.up) : Quaternion.identity);
            transform.localScale = Vector3.one * scale;
            m_Scale = scale;
            m_World = world;
            m_Age = 0f;
            m_Playing = true;
            gameObject.SetActive(true);

            Camera camera = Camera.main;
            bool near = ForceDetail || !camera || (camera.transform.position - position).sqrMagnitude <
                k_DetailDistance * k_DetailDistance * Mathf.Max(1f, scale);
            for (int i = 0; i < m_Systems.Length; i++)
            {
                ParticleSystem system = m_Systems[i];
                system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                bool on = near || !m_Detail[i];
                system.gameObject.SetActive(on);
                if (!on)
                    continue;
                var main = system.main;
                main.startSpeedMultiplier = m_BaseSpeed[i] * scale;
                main.startSizeMultiplier = m_BaseSize[i] * scale;
                main.gravityModifierMultiplier = m_BaseGravity[i] * scale;
                main.simulationSpeed = world ? CombatTiming.WorldSpeed : 1f;
                var shape = system.shape;
                shape.radius = m_BaseRadius[i] * scale;
                shape.scale = m_BaseBox[i] * scale;
                var velocity = system.velocityOverLifetime;
                if (velocity.enabled)
                {
                    velocity.xMultiplier = m_BaseVelocity[i].x * scale;
                    velocity.yMultiplier = m_BaseVelocity[i].y * scale;
                    velocity.zMultiplier = m_BaseVelocity[i].z * scale;
                    velocity.radialMultiplier = m_BaseRadial[i] * scale;
                }

                var noise = system.noise;
                if (noise.enabled)
                    noise.strengthMultiplier = m_BaseNoise[i] * scale;
                var emission = system.emission;
                emission.rateOverDistanceMultiplier = m_BaseRate[i] / Mathf.Max(0.1f, scale);
                system.Play(false);
            }

            foreach (FxShell shell in m_Shells)
                shell.Evaluate(0f);

            if (LightIntensity > 0f)
                FxLights.Flash(transform.TransformPoint(LightOffset), LightColor, LightIntensity,
                    LightRange * Mathf.Sqrt(scale), LightLife, world);
        }

        // Acompanha um objeto (rastro de projétil, faíscas presas ao disco); sem ele, para de soltar
        public void Follow(Transform target)
        {
            m_Follow = target;
            if (target)
                transform.position = target.position;
        }

        // Para de soltar partículas (rastros que seguem um objeto) e deixa as que existem acabarem
        public void StopEmitting()
        {
            if (m_Systems == null)
                return;
            foreach (ParticleSystem system in m_Systems)
                if (system && system.gameObject.activeSelf)
                    system.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            // O resto da vida das partículas
            float longest = 0f;
            foreach (ParticleSystem system in m_Systems)
                if (system)
                    longest = Mathf.Max(longest, system.main.startLifetime.constantMax);
            Duration = Mathf.Min(Duration, m_Age + longest + 0.1f);
        }

        void StopAll()
        {
            if (m_Systems != null)
                foreach (ParticleSystem system in m_Systems)
                    if (system)
                        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (m_Shells != null)
                foreach (FxShell shell in m_Shells)
                    shell.Hide();
            m_Playing = false;
            m_Follow = null;
        }

        void Finish()
        {
            StopAll();
            gameObject.SetActive(false);
            if (s_Active.TryGetValue(m_Key, out List<FxEffect> active))
                active.Remove(this);
            if (!s_Pool.TryGetValue(m_Key, out Stack<FxEffect> pool))
                s_Pool[m_Key] = pool = new Stack<FxEffect>();
            pool.Push(this);
        }

        void Update()
        {
            if (!m_Playing)
                return;
            Step(m_World ? CombatTiming.DeltaTime : Time.deltaTime);
        }

        // Prévias no Editor: põe o efeito no instante 'age' (partículas simuladas do zero)
        public void PreviewAt(float age)
        {
            if (m_Systems == null)
                return;
            m_Age = age;
            foreach (ParticleSystem system in m_Systems)
                if (system && system.gameObject.activeSelf)
                    system.Simulate(age, false, true, true);
            foreach (FxShell shell in m_Shells)
                shell.Evaluate(age);
        }

        void Step(float dt)
        {
            m_Age += dt;
            if (m_World)
            {
                float speed = CombatTiming.WorldSpeed;
                foreach (ParticleSystem system in m_Systems)
                {
                    var main = system.main;
                    if (!Mathf.Approximately(main.simulationSpeed, speed))
                        main.simulationSpeed = speed;
                }
            }

            if (m_Follow)
                transform.position = m_Follow.position;
            else if (!ReferenceEquals(m_Follow, null))
            {
                m_Follow = null;
                StopEmitting();
            }

            foreach (FxShell shell in m_Shells)
                shell.Evaluate(m_Age);
            if (m_Age >= Duration)
                Finish();
        }

        // Duração pelo que o efeito tem: partículas (atraso + duração + vida máxima) e peças de malha
        public void ComputeDuration(float extra = 0.1f)
        {
            float longest = LightLife;
            foreach (ParticleSystem system in GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = system.main;
                var emission = system.emission;
                float emitting = main.duration;
                if (emission.rateOverTimeMultiplier <= 0f && emission.rateOverDistanceMultiplier <= 0f)
                {
                    // Só rajadas: o tempo da última
                    emitting = 0f;
                    for (int i = 0; i < emission.burstCount; i++)
                        emitting = Mathf.Max(emitting, emission.GetBurst(i).time);
                }

                longest = Mathf.Max(longest, main.startDelay.constantMax + emitting + main.startLifetime.constantMax);
            }

            foreach (FxShell shell in GetComponentsInChildren<FxShell>(true))
                longest = Mathf.Max(longest, shell.End);
            Duration = longest + extra;
        }
    }
}
