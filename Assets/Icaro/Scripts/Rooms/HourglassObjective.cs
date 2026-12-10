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
    // Efeitos refeitos em 2026-12-09 (pedido do usuário: a estátua ativando e enchendo): ao despertar, onda lilás no
    // pódio, clarão e o vidro acendendo num pulso; a areia da ampulheta é feita em jogo dentro do vidro (o monte de cima
    // baixa, o de baixo sobe, com o filete âmbar caindo pelo gargalo); a cada quarto cheio, um pulso (onda, faíscas e
    // sino); poeira de cristal sobe em espiral em volta da estátua, mais forte quanto mais cheia. Tudo pelo vidro como
    // está na cena (segue a estátua movida à mão).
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
        ParticleSystem m_Stream, m_Motes;
        Transform m_SandTop, m_SandBottom;
        MeshRenderer m_SandTopRenderer, m_SandBottomRenderer;
        Bounds m_GlassBounds;
        bool m_HasGlass;
        float m_Flash;
        int m_Milestone;

        static readonly Color k_Sand = new Color(1f, 0.72f, 0.32f);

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
            BuildSand();
            SetGlow(0.15f);
        }

        // ---------- areia ----------

        // A areia do modelo vira os dois montes feitos aqui (sobem e descem com a carga), dentro do vidro
        void BuildSand()
        {
            var glass = new System.Collections.Generic.List<Renderer>();
            if (Glass != null)
                foreach (Renderer renderer in Glass)
                    if (renderer && renderer.name.StartsWith("Ampulheta"))
                        glass.Add(renderer);
            if (glass.Count == 0 && Glass != null)
                foreach (Renderer renderer in Glass)
                    if (renderer)
                        glass.Add(renderer);
            if (glass.Count == 0)
                return;
            m_GlassBounds = glass[0].bounds;
            foreach (Renderer renderer in glass)
                m_GlassBounds.Encapsulate(renderer.bounds);
            m_HasGlass = m_GlassBounds.size.y > 0.2f;
            if (!m_HasGlass)
                return;

            foreach (Renderer renderer in Glass)
                if (renderer && renderer.name.StartsWith("Areia"))
                    renderer.enabled = false;

            Material sand = FxMaterials.Solid("Areia_Ampulheta", FxTextures.Rock, k_Sand, k_Sand * 0.6f, null, 0.35f);
            m_SandBottom = SandPart("Areia_Baixo", Frustum(1f, 0.32f, false), sand, out m_SandBottomRenderer);
            m_SandTop = SandPart("Areia_Cima", Frustum(0.1f, 1f, true), sand, out m_SandTopRenderer);

            // Filete caindo pelo gargalo
            Vector3 neck = m_GlassBounds.center;
            FxSystem stream = FxSystem.Create(transform, "Filete_Areia", FxMaterials.Additive(FxTextures.Dot, 3))
                .Rate(40f, 1f, true).Cone(2f, 0.02f).Speed(3f, 3.4f).Life(0.3f, 0.3f).Size(0.05f, 0.08f)
                .Color(new Color(2.2f, 1.5f, 0.6f), new Color(1.6f, 0.9f, 0.3f));
            stream.System.transform.SetPositionAndRotation(neck, Quaternion.LookRotation(Vector3.down));
            m_Stream = stream.System;

            // Poeira de cristal subindo em espiral em volta da estátua
            Vector3 c = Pedestal ? Pedestal.position : transform.position;
            FxPalette p = FxPalette.Lilac;
            FxSystem motes = FxSystem.Create(transform, "Poeira_Cristal", FxMaterials.Additive(FxTextures.Dot, 3))
                .Rate(10f, 1f, true).Ring(4.2f, 0.5f).Life(2.5f, 4f).Size(0.07f, 0.15f)
                .Color(p.Hot, p.Core).Fade(0.5f, 3, p.Hot, p.Core, p.Rim);
            motes.System.transform.SetPositionAndRotation(c + Vector3.up * 0.3f, Quaternion.LookRotation(Vector3.up));
            ParticleSystem.VelocityOverLifetimeModule spiral = motes.System.velocityOverLifetime;
            spiral.enabled = true;
            spiral.space = ParticleSystemSimulationSpace.Local;
            spiral.z = 1.6f;          // o z local aponta para cima
            spiral.orbitalZ = 0.6f;
            spiral.radial = -0.35f;
            m_Motes = motes.System;
            UpdateSand();
        }

        Transform SandPart(string name, Mesh mesh, Material material, out MeshRenderer renderer)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        // Tronco de cone de 1 m de altura (y 0 a 1) com raio 'bottom' embaixo e 'top' em cima, fechado nas pontas
        static Mesh Frustum(float bottom, float top, bool openBottom)
        {
            const int sides = 10;
            var verts = new System.Collections.Generic.List<Vector3>();
            var tris = new System.Collections.Generic.List<int>();
            var uvs = new System.Collections.Generic.List<Vector2>();
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                var d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
                var d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                int b = verts.Count;
                verts.AddRange(new[] { d0 * bottom, d1 * bottom, d1 * top + Vector3.up, d0 * top + Vector3.up });
                uvs.AddRange(new[] { new Vector2(i, 0f), new Vector2(i + 1, 0f), new Vector2(i + 1, 1f), new Vector2(i, 1f) });
                tris.AddRange(new[] { b, b + 2, b + 1, b, b + 3, b + 2 });
                // Tampas
                b = verts.Count;
                verts.AddRange(new[] { Vector3.up, d1 * top + Vector3.up, d0 * top + Vector3.up });
                uvs.AddRange(new[] { new Vector2(0.5f, 0.5f), new Vector2(1f, 0f), new Vector2(0f, 0f) });
                tris.AddRange(new[] { b, b + 1, b + 2 });
                if (openBottom)
                    continue;
                b = verts.Count;
                verts.AddRange(new[] { Vector3.zero, d0 * bottom, d1 * bottom });
                uvs.AddRange(new[] { new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(1f, 0f) });
                tris.AddRange(new[] { b, b + 1, b + 2 });
            }

            var mesh = new Mesh { name = "Areia_Monte" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // Os montes pela carga: o de cima baixa e afina até o gargalo, o de baixo sobe; o filete cai até o monte
        void UpdateSand()
        {
            if (!m_HasGlass || !m_SandTop)
                return;
            Vector3 c = m_GlassBounds.center;
            float h = m_GlassBounds.size.y;
            float r = Mathf.Min(m_GlassBounds.extents.x, m_GlassBounds.extents.z);
            float bottomFloor = m_GlassBounds.min.y + h * 0.07f;
            float neck = c.y + h * 0.03f;

            float lower = Mathf.Lerp(0.04f, 1f, m_Charge);
            float upper = 1f - m_Charge;
            m_SandBottom.position = new Vector3(c.x, bottomFloor, c.z);
            m_SandBottom.localScale = new Vector3(r * 0.6f, Mathf.Max(0.01f, h * 0.36f * lower), r * 0.6f);
            m_SandTopRenderer.enabled = upper > 0.01f;
            m_SandTop.position = new Vector3(c.x, neck, c.z);
            float width = r * 0.55f * Mathf.Lerp(0.3f, 1f, Mathf.Sqrt(upper));
            m_SandTop.localScale = new Vector3(width, Mathf.Max(0.01f, h * 0.36f * upper), width);

            if (m_Stream)
            {
                bool flowing = m_Activated && !m_Complete && upper > 0.005f;
                if (flowing && !m_Stream.isEmitting)
                    m_Stream.Play();
                else if (!flowing && m_Stream.isEmitting)
                    m_Stream.Stop(false, ParticleSystemStopBehavior.StopEmitting);
                float fall = Mathf.Max(0.1f, c.y - (bottomFloor + h * 0.36f * lower));
                ParticleSystem.MainModule main = m_Stream.main;
                main.startLifetime = fall / 3.2f;
            }

            if (m_Motes)
            {
                bool on = m_Activated && !m_Complete;
                if (on && !m_Motes.isEmitting)
                    m_Motes.Play();
                else if (!on && m_Motes.isEmitting)
                    m_Motes.Stop(false, ParticleSystemStopBehavior.StopEmitting);
                ParticleSystem.EmissionModule emission = m_Motes.emission;
                emission.rateOverTime = Mathf.Lerp(8f, 45f, m_Charge);
            }

            Color glow = k_Sand * Mathf.Lerp(0.4f, 1.6f, m_Charge);
            m_SandTopRenderer.sharedMaterial.SetColor("_Emission", glow);
        }

        // Pulso de carga: onda no pódio, faíscas no vidro e o sino do cristal, mais agudo a cada quarto
        void Pulse(float strength)
        {
            Vector3 at = Center ? Center.position : transform.position;
            Vector3 floor = Pedestal ? Pedestal.position : at;
            FxLibrary.GroundShock(floor + Vector3.up * 0.05f, 3.5f + 2f * strength, FxPalette.Lilac);
            FxLibrary.Sparks(at, Vector3.up, FxPalette.Lilac, 30, 1f + strength);
            FxLights.Flash(at, k_Lilac, 8f + 6f * strength, 16f, 0.5f);
            EnemySounds.Play(LiftSounds.Chime, at, 0.8f, 0.8f + 0.25f * m_Milestone, 0f, 30f);
            m_Flash = Mathf.Max(m_Flash, 1.2f + strength);
            CameraShake.AddTrauma(0.08f + 0.1f * strength);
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
            UpdateSand();
            // A cada quarto cheio, um pulso
            while (m_Milestone < 3 && m_Charge >= (m_Milestone + 1) * 0.25f)
            {
                m_Milestone++;
                Pulse(m_Milestone / 3f);
            }

            // Nos últimos 15% a ampulheta pulsa cada vez mais rápido, avisando a explosão
            float pulse = 1f;
            if (m_Charge > 0.85f)
            {
                float k = (m_Charge - 0.85f) / 0.15f;
                pulse = 0.8f + 0.2f * Mathf.Sin(Time.time * Mathf.Lerp(4f, 22f, k));
                if (Random.value < Time.deltaTime * Mathf.Lerp(1.5f, 6f, k) && Center)
                    FxLibrary.Sparks(Center.position + Random.insideUnitSphere * 0.6f, Random.onUnitSphere, FxPalette.Lilac,
                        10, 0.8f);
            }
            m_Flash = Mathf.MoveTowards(m_Flash, 0f, Time.deltaTime * 2.5f);
            SetGlow(Mathf.Lerp(0.35f, 2.6f, m_Charge) * pulse + m_Flash);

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
            EnemySounds.Play(LiftSounds.Pulse, at, 0.9f, 0.8f, 0f, 30f);
            // A estátua desperta: onda lilás no pódio, faíscas subindo do vidro e o vidro acende num pulso
            FxLibrary.GroundShock(c + Vector3.up * 0.05f, 6f, FxPalette.Lilac);
            FxLibrary.Sparks(at, Vector3.up, FxPalette.Lilac, 40, 1.6f);
            FxLights.Flash(at, k_Lilac, 14f, 22f, 0.7f);
            CameraShake.AddTrauma(0.2f);
            m_Flash = 3f;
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
            if (m_SandTop)
                m_SandTop.gameObject.SetActive(false);
            if (m_SandBottom)
                m_SandBottom.gameObject.SetActive(false);
            if (m_Stream)
                m_Stream.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (m_Motes)
                m_Motes.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            FxLibrary.Explosion(at, 3f, FxPalette.Lilac, false);
            if (Pedestal)
                FxLibrary.GroundShock(Pedestal.position + Vector3.up * 0.05f, 12f, FxPalette.Lilac);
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
