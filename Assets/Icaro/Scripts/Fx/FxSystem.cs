using UnityEngine;

namespace Icaro
{
    // Monta um ParticleSystem em código (forma encadeada: FxSystem.Create(...).Burst(30).Life(...)...). Os sistemas
    // ficam parados até o FxEffect tocar; espaço do mundo, escala local (o FxEffect multiplica tamanho, velocidade e
    // forma pela escala de cada uso). Cores ao longo da vida em degraus (GradientMode.Fixed), no estilo dos sprites.
    public class FxSystem
    {
        public readonly ParticleSystem System;
        readonly ParticleSystemRenderer m_Renderer;

        FxSystem(ParticleSystem system)
        {
            System = system;
            m_Renderer = system.GetComponent<ParticleSystemRenderer>();
        }

        public static FxSystem Create(Transform parent, string name, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Local;
            main.startSpeed = 0f;
            main.startLifetime = 1f;
            main.startSize = 1f;
            main.maxParticles = 200;
            var emission = system.emission;
            emission.rateOverTime = 0f;
            emission.rateOverDistance = 0f;
            emission.enabled = true;
            var shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.05f;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            renderer.alignment = ParticleSystemRenderSpace.View;
            renderer.maxParticleSize = 3f;
            return new FxSystem(system);
        }

        // ---------- emissão ----------

        public FxSystem Burst(int count, float time = 0f)
        {
            var emission = System.emission;
            int index = emission.burstCount;
            emission.burstCount = index + 1;
            emission.SetBurst(index, new ParticleSystem.Burst(time, (short)count));
            Max(count);
            return this;
        }

        // Emissão contínua (por segundo) durante 'duration'; loop: até o efeito parar
        public FxSystem Rate(float perSecond, float duration, bool loop = false)
        {
            var main = System.main;
            main.duration = Mathf.Max(0.05f, duration);
            main.loop = loop;
            var emission = System.emission;
            emission.rateOverTime = perSecond;
            Max(Mathf.CeilToInt(perSecond * 2.5f) + 8);
            return this;
        }

        public FxSystem PerMeter(float perMeter)
        {
            var main = System.main;
            main.loop = true;
            var emission = System.emission;
            emission.rateOverDistance = perMeter;
            return this;
        }

        // Partículas presas ao efeito (carga na mão do jogador: andam junto com a câmera)
        public FxSystem Local()
        {
            var main = System.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            return this;
        }

        public FxSystem Max(int count)
        {
            var main = System.main;
            main.maxParticles = Mathf.Max(main.maxParticles, count + 4);
            return this;
        }

        public FxSystem Delay(float seconds)
        {
            var main = System.main;
            main.startDelay = seconds;
            return this;
        }

        // ---------- partícula ----------

        public FxSystem Life(float min, float max)
        {
            var main = System.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(min, max);
            return this;
        }

        public FxSystem Speed(float min, float max)
        {
            var main = System.main;
            main.startSpeed = new ParticleSystem.MinMaxCurve(min, max);
            return this;
        }

        public FxSystem Size(float min, float max)
        {
            var main = System.main;
            main.startSize = new ParticleSystem.MinMaxCurve(min, max);
            return this;
        }

        // Tamanho ao longo da vida: de 'from' a 'to' (multiplicadores), com 'peak' no meio se > 0
        public FxSystem Grow(float from, float to, float peak = -1f, float peakAt = 0.25f)
        {
            var size = System.sizeOverLifetime;
            size.enabled = true;
            AnimationCurve curve = peak > 0f
                ? new AnimationCurve(new Keyframe(0f, from), new Keyframe(peakAt, peak), new Keyframe(1f, to))
                : new AnimationCurve(new Keyframe(0f, from), new Keyframe(1f, to));
            size.size = new ParticleSystem.MinMaxCurve(1f, curve);
            return this;
        }

        // A cor das partículas vai por vértice em 8 bits (HDR vira branco): aqui fica só o tom, e o brilho HDR vem do
        // material (FxMaterials.Additive, 'boost')
        public static Color Ldr(Color c)
        {
            float m = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            if (m > 1f)
            {
                c.r /= m;
                c.g /= m;
                c.b /= m;
            }

            c.a = Mathf.Clamp01(c.a);
            return c;
        }

        public FxSystem Color(Color a, Color b)
        {
            a = Ldr(a);
            b = Ldr(b);
            var main = System.main;
            main.startColor = new ParticleSystem.MinMaxGradient(a, b);
            return this;
        }

        public FxSystem Color(Color a) => Color(a, a);

        // Cor e alfa ao longo da vida em degraus: as cores passam uma a uma (miolo quente → borda fria) e o alfa cai
        // em 'fadeSteps' saltos a partir de 'fadeFrom'
        public FxSystem Fade(float fadeFrom = 0.5f, int fadeSteps = 3, params Color[] tints)
        {
            var col = System.colorOverLifetime;
            col.enabled = true;
            var gradient = new Gradient { mode = GradientMode.Fixed };
            int count = Mathf.Clamp(tints.Length, 1, 7);
            var colors = new GradientColorKey[count == 0 ? 1 : count];
            if (tints.Length == 0)
                colors[0] = new GradientColorKey(UnityEngine.Color.white, 1f);
            for (int i = 0; i < count && tints.Length > 0; i++)
                colors[i] = new GradientColorKey(Ldr(tints[i]), (i + 1f) / count);
            int steps = Mathf.Clamp(fadeSteps, 1, 6);
            var alphas = new GradientAlphaKey[steps + 1];
            alphas[0] = new GradientAlphaKey(1f, Mathf.Clamp01(fadeFrom));
            for (int i = 1; i <= steps; i++)
            {
                float t = Mathf.Lerp(fadeFrom, 1f, i / (float)steps);
                alphas[i] = new GradientAlphaKey(1f - i / (steps + 1f), t);
            }

            gradient.SetKeys(colors, alphas);
            col.color = new ParticleSystem.MinMaxGradient(gradient);
            return this;
        }

        public FxSystem Gravity(float multiplier)
        {
            var main = System.main;
            main.gravityModifier = multiplier;
            return this;
        }

        // Freio do ar (0 a 1 por segundo, aprox.)
        public FxSystem Drag(float drag)
        {
            var limit = System.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.limit = 1000f;
            limit.drag = drag;
            limit.multiplyDragByParticleSize = false;
            limit.multiplyDragByParticleVelocity = true;
            return this;
        }

        public FxSystem Spin(float minDegrees, float maxDegrees)
        {
            var main = System.main;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var rotation = System.rotationOverLifetime;
            rotation.enabled = true;
            rotation.z = new ParticleSystem.MinMaxCurve(minDegrees * Mathf.Deg2Rad, maxDegrees * Mathf.Deg2Rad);
            return this;
        }

        // Giro em 3D (partículas de malha: pedras, cacos)
        public FxSystem Tumble(float maxDegrees)
        {
            var main = System.main;
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var rotation = System.rotationOverLifetime;
            rotation.enabled = true;
            rotation.separateAxes = true;
            float r = maxDegrees * Mathf.Deg2Rad;
            rotation.x = new ParticleSystem.MinMaxCurve(-r, r);
            rotation.y = new ParticleSystem.MinMaxCurve(-r, r);
            rotation.z = new ParticleSystem.MinMaxCurve(-r, r);
            return this;
        }

        // Turbulência (fumaça, poeira)
        public FxSystem Noise(float strength, float frequency = 0.6f)
        {
            var noise = System.noise;
            noise.enabled = true;
            noise.strength = strength;
            noise.frequency = frequency;
            noise.scrollSpeed = 0.4f;
            noise.quality = ParticleSystemNoiseQuality.Low;
            noise.damping = true;
            return this;
        }

        // Velocidade para fora do centro (radial > 0) ou para dentro, e giro em volta do eixo z local (o 'para cima' do efeito), ao longo da vida
        // (as velocidades x/y/z do Velocity ficam no espaço do mundo)
        public FxSystem Orbit(float radial, float orbital)
        {
            var velocity = System.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.radial = radial;
            velocity.orbitalZ = orbital;
            return this;
        }

        public FxSystem Velocity(Vector3 velocity)
        {
            var v = System.velocityOverLifetime;
            v.enabled = true;
            v.space = ParticleSystemSimulationSpace.World;
            v.x = velocity.x;
            v.y = velocity.y;
            v.z = velocity.z;
            return this;
        }

        // Quica no cenário e perde a vida ao bater (faíscas, pedras: nada fica flutuando)
        public FxSystem Collide(float bounce, float lifetimeLoss = 0f, float dampen = 0.3f)
        {
            var collision = System.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.World;
            collision.mode = ParticleSystemCollisionMode.Collision3D;
            collision.quality = ParticleSystemCollisionQuality.Medium;
            collision.bounce = bounce;
            collision.dampen = dampen;
            collision.lifetimeLoss = lifetimeLoss;
            collision.radiusScale = 0.5f;
            collision.collidesWith = Physics.DefaultRaycastLayers & ~(1 << 2);
            collision.enableDynamicColliders = false;
            return this;
        }

        // Quadro sorteado de uma folha horizontal de 'frames' quadros (fumaça)
        public FxSystem Sheet(int frames)
        {
            var sheet = System.textureSheetAnimation;
            sheet.enabled = true;
            sheet.numTilesX = frames;
            sheet.numTilesY = 1;
            sheet.animation = ParticleSystemAnimationType.WholeSheet;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f, 0.999f);
            sheet.cycleCount = 1;
            return this;
        }

        // ---------- forma ----------

        public FxSystem Sphere(float radius, bool surface = false)
        {
            var shape = System.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = Mathf.Max(0.001f, radius);
            shape.radiusThickness = surface ? 0f : 1f;
            return this;
        }

        public FxSystem Hemisphere(float radius)
        {
            var shape = System.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = Mathf.Max(0.001f, radius);
            shape.rotation = new Vector3(-90f, 0f, 0f);
            return this;
        }

        // Cone para +z local (o FxEffect gira o efeito para a normal do impacto)
        public FxSystem Cone(float angle, float radius)
        {
            var shape = System.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = angle;
            shape.radius = Mathf.Max(0.001f, radius);
            shape.rotation = Vector3.zero;
            return this;
        }

        // Anel deitado no plano do efeito (XY local; com o efeito virado para cima vira um anel no chão)
        public FxSystem Ring(float radius, float thickness = 0f, float arc = 360f)
        {
            var shape = System.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = Mathf.Max(0.001f, radius);
            shape.radiusThickness = thickness;
            shape.arc = arc;
            shape.rotation = Vector3.zero;
            return this;
        }

        public FxSystem Point()
        {
            var shape = System.shape;
            shape.enabled = false;
            return this;
        }

        // ---------- desenho ----------

        public FxSystem Stretch(float velocityScale, float lengthScale = 1f)
        {
            m_Renderer.renderMode = ParticleSystemRenderMode.Stretch;
            m_Renderer.velocityScale = velocityScale;
            m_Renderer.lengthScale = lengthScale;
            return this;
        }

        // Plano deitado (anéis no chão): alinhado ao efeito
        public FxSystem Flat()
        {
            m_Renderer.renderMode = ParticleSystemRenderMode.Billboard;
            m_Renderer.alignment = ParticleSystemRenderSpace.Local;
            return this;
        }

        public FxSystem Mesh(Mesh mesh)
        {
            m_Renderer.renderMode = ParticleSystemRenderMode.Mesh;
            m_Renderer.mesh = mesh;
            m_Renderer.alignment = ParticleSystemRenderSpace.Local;
            m_Renderer.enableGPUInstancing = false;
            return this;
        }

        public FxSystem Meshes(Mesh[] meshes)
        {
            m_Renderer.renderMode = ParticleSystemRenderMode.Mesh;
            m_Renderer.SetMeshes(meshes);
            m_Renderer.alignment = ParticleSystemRenderSpace.Local;
            m_Renderer.enableGPUInstancing = false;
            return this;
        }

        public FxSystem Order(int sortingFudge)
        {
            m_Renderer.sortingFudge = sortingFudge;
            return this;
        }

        public FxSystem MaxScreen(float fraction)
        {
            m_Renderer.maxParticleSize = fraction;
            return this;
        }

        // Sistema que só aparece perto da câmera (pedras, fumaça miúda): o FxEffect desliga de longe (marca: '~' no nome)
        public FxSystem Detail()
        {
            System.gameObject.name += "~";
            return this;
        }
    }
}
