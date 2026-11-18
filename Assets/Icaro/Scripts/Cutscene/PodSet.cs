using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Icaro
{
    // O cenário da cutscene da cápsula, montado em código longe do mapa, numa camada só dele: a câmera fixa dentro da
    // cápsula (PodInterior) e, do lado de fora da janela, o que cada cena mostra. O mundo de fora é escrito num
    // referencial com Y para cima e posto no lugar pelo inverso da pose da cápsula (ela fica parada; o mundo é que
    // gira e passa). Apply(cena, tempo) põe tudo no instante pedido sem guardar estado, então a mesma cena pode ser
    // tocada em jogo ou renderizada parada numa prévia.
    // Cena 1, órbita: Kairós embaixo com a atmosfera na borda, o gigante gasoso com anel, estrelas e o sol nascendo
    // atrás do planeta. Cena 2, reentrada: fogo de atrito na janela, fagulhas, tufos das nuvens altas passando e o mar
    // de nuvens embaixo. Cena 3, queda: a floresta chegando até um instante antes da batida, com o vidro trincando.
    public sealed class PodSet
    {
        public const int Layer = 31;
        public const int Orbit = 1, Reentry = 2, Fall = 3;

        const float k_PlanetRadius = 6000f;
        const int k_Puffs = 34;
        const int k_Sparks = 26;

        // Longe de tudo, mas com coordenadas pequenas (precisão) e abaixo de qualquer mapa
        static readonly Vector3 k_Origin = new Vector3(0f, -2000f, 0f);

        public Camera Camera { get; private set; }
        public PodInterior Interior { get; private set; }

        readonly List<Object> m_Owned = new List<Object>();
        PodCutsceneSettings m_Settings;
        GameObject m_Root;
        Transform m_Pod;
        Transform m_World;
        Transform m_CameraPivot;
        Volume m_Volume;
        ChromaticAberration m_Chromatic;
        Vignette m_Vignette;
        LensDistortion m_Lens;

        Transform m_Sky;
        Material m_SkyMaterial;
        GameObject m_Space;
        Transform m_Planet, m_Giant, m_Ring, m_Sun;
        Material m_PlanetMaterial, m_GiantMaterial, m_AtmosphereMaterial, m_SunMaterial;
        GameObject m_CloudSea, m_Ground;
        Material m_CloudSeaMaterial, m_GroundMaterial;
        readonly Transform[] m_PuffObjects = new Transform[k_Puffs];
        readonly Material[] m_PuffMaterials = new Material[6];
        GameObject m_Plasma;
        Material m_PlasmaMaterial;
        readonly Transform[] m_SparkObjects = new Transform[k_Sparks];
        float m_ScreenAt = -1f;
        int m_ScreenScene;

        public static PodSet Build(PodCutsceneSettings settings)
        {
            var set = new PodSet { m_Settings = settings };
            set.BuildAll();
            return set;
        }

        void BuildAll()
        {
            m_Root = new GameObject("Cutscene_Capsula") { hideFlags = HideFlags.DontSave };
            m_Root.transform.position = k_Origin;
            m_Pod = Child(m_Root.transform, "Capsula");
            m_World = Child(m_Root.transform, "Fora");
            Interior = PodInterior.Build(m_Pod, Layer, m_Owned);

            // câmera
            m_CameraPivot = Child(m_Pod, "Camera");
            var cameraGo = m_CameraPivot.gameObject;
            Camera = cameraGo.AddComponent<Camera>();
            Camera.enabled = false;
            Camera.cullingMask = 1 << Layer;
            Camera.clearFlags = CameraClearFlags.SolidColor;
            Camera.backgroundColor = Color.black;
            Camera.nearClipPlane = 0.04f;
            Camera.farClipPlane = 60000f;
            Camera.fieldOfView = m_Settings.FieldOfView;
            Camera.allowHDR = true;
            Camera.depth = -50f;
            UniversalAdditionalCameraData data = Camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.volumeLayerMask = 1 << Layer;
            data.renderShadows = false;
            data.antialiasing = AntialiasingMode.None;

            BuildVolume();
            BuildOutside();
        }

        static Transform Child(Transform parent, string name)
        {
            var go = new GameObject(name) { layer = Layer };
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        void BuildVolume()
        {
            Transform t = Child(m_Root.transform, "Volume");
            m_Volume = t.gameObject.AddComponent<Volume>();
            m_Volume.isGlobal = true;
            m_Volume.priority = 200f;
            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "Cutscene_Capsula";
            profile.hideFlags = HideFlags.HideAndDontSave;
            m_Owned.Add(profile);

            Bloom bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(m_Settings.Bloom);
            bloom.threshold.Override(0.95f);
            bloom.scatter.Override(0.72f);
            Tonemapping tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.Neutral);
            m_Vignette = profile.Add<Vignette>(true);
            m_Vignette.intensity.Override(0.34f);
            m_Vignette.smoothness.Override(0.45f);
            m_Chromatic = profile.Add<ChromaticAberration>(true);
            m_Chromatic.intensity.Override(0.1f);
            m_Lens = profile.Add<LensDistortion>(true);
            m_Lens.intensity.Override(0f);
            FilmGrain grain = profile.Add<FilmGrain>(true);
            grain.type.Override(FilmGrainLookup.Medium1);
            grain.intensity.Override(0.32f);
            grain.response.Override(0.7f);
            m_Volume.profile = profile;
        }

        Material Make(string shader, string name)
        {
            Shader found = Resources.Load<Shader>("Cutscene/" + shader);
            var material = new Material(found ? found : Shader.Find("Sprites/Default"))
            {
                name = name, hideFlags = HideFlags.HideAndDontSave,
            };
            m_Owned.Add(material);
            return material;
        }

        Mesh Keep(PodMeshKit kit, string name)
        {
            Mesh mesh = kit.ToMesh(name);
            m_Owned.Add(mesh);
            return mesh;
        }

        void BuildOutside()
        {
            var kit = new PodMeshKit();
            kit.Sphere(Vector3.zero, 1f, 128, 64);
            Mesh sphere = Keep(kit, "Cutscene_Esfera");
            // os limites das malhas escaladas são enormes; nada aqui deve ser cortado pela câmera
            kit = new PodMeshKit();
            kit.Quad(new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f),
                new Vector3(-0.5f, 0.5f, 0f), Vector3.back);
            Mesh quad = Keep(kit, "Cutscene_Quad");

            // céu: esfera pequena em volta da câmera, desenhada antes de tudo sem escrever profundidade
            m_SkyMaterial = Make("PodSky", "Cutscene_Ceu");
            m_Sky = PodInterior.Piece(m_World, "Ceu", sphere, m_SkyMaterial, Layer).transform;
            m_Sky.localScale = Vector3.one * 400f;

            // cena 1: espaço
            m_Space = Child(m_World, "Espaco").gameObject;
            m_PlanetMaterial = Make("PodPlanet", "Cutscene_Kairos");
            m_Planet = PodInterior.Piece(m_Space.transform, "Kairos", sphere, m_PlanetMaterial, Layer).transform;
            m_Planet.localScale = Vector3.one * k_PlanetRadius;
            m_AtmosphereMaterial = Make("PodGlow", "Cutscene_Atmosfera");
            m_AtmosphereMaterial.SetFloat("_Mode", 0f);
            m_AtmosphereMaterial.SetColor("_Color", Color.white);
            Transform atmosphere = PodInterior.Piece(m_Planet, "Atmosfera", sphere, m_AtmosphereMaterial, Layer).transform;
            atmosphere.localScale = Vector3.one * 1.03f;

            m_GiantMaterial = Make("PodPlanet", "Cutscene_Gigante");
            m_GiantMaterial.SetFloat("_Mode", 1f);
            m_Giant = PodInterior.Piece(m_Space.transform, "Gigante", sphere, m_GiantMaterial, Layer).transform;
            m_Giant.localScale = Vector3.one * 2500f;
            Material ringMaterial = Make("PodGlow", "Cutscene_Anel");
            ringMaterial.SetFloat("_Mode", 1f);
            ringMaterial.SetColor("_Color", Color.white);
            m_Ring = PodInterior.Piece(m_Space.transform, "Anel", quad, ringMaterial, Layer).transform;
            m_Ring.localScale = Vector3.one * (2500f * 2f * 2.05f);

            m_SunMaterial = Make("PodGlow", "Cutscene_Sol");
            m_SunMaterial.SetFloat("_Mode", 3f);
            m_Sun = PodInterior.Piece(m_Space.transform, "Sol", quad, m_SunMaterial, Layer).transform;

            // cenas 2 e 3: mar de nuvens e chão
            kit = new PodMeshKit();
            kit.Grid(14000f, 56);
            m_CloudSeaMaterial = Make("PodCloud", "Cutscene_MarDeNuvens");
            m_CloudSeaMaterial.SetFloat("_Mode", 1f);
            m_CloudSeaMaterial.SetFloat("_Scale", 950f);
            m_CloudSeaMaterial.SetFloat("_Cover", 0.62f);
            m_CloudSeaMaterial.SetFloat("_FogDensity", 0.00038f);
            m_CloudSea = PodInterior.Piece(m_World, "MarDeNuvens", Keep(kit, "Cutscene_MarDeNuvens"), m_CloudSeaMaterial, Layer);

            kit = new PodMeshKit();
            kit.Grid(7000f, 56);
            m_GroundMaterial = Make("PodGround", "Cutscene_Floresta");
            m_Ground = PodInterior.Piece(m_World, "Floresta", Keep(kit, "Cutscene_Floresta"), m_GroundMaterial, Layer);

            // tufos de nuvem (seis sementes)
            for (int i = 0; i < m_PuffMaterials.Length; i++)
            {
                Material puff = Make("PodCloud", "Cutscene_Tufo" + i);
                puff.SetFloat("_Mode", 0f);
                puff.SetFloat("_Seed", i * 1.37f + 0.4f);
                puff.SetFloat("_FogDensity", 0.0011f);
                m_PuffMaterials[i] = puff;
            }

            Transform puffs = Child(m_Root.transform, "Tufos");
            for (int i = 0; i < k_Puffs; i++)
                m_PuffObjects[i] = PodInterior.Piece(puffs, "Tufo", quad, m_PuffMaterials[i % m_PuffMaterials.Length], Layer).transform;

            // fogo de atrito e fagulhas, do lado de fora do vidro
            m_PlasmaMaterial = Make("PodGlow", "Cutscene_Fogo");
            m_PlasmaMaterial.SetFloat("_Mode", 2f);
            m_PlasmaMaterial.SetColor("_Color", Color.white);
            m_Plasma = PodInterior.Piece(m_Pod, "Fogo", quad, m_PlasmaMaterial, Layer);
            m_Plasma.transform.localPosition = new Vector3(0f, 0f, PodInterior.WallZ + 0.42f);
            m_Plasma.transform.localScale = new Vector3(1.9f, 1.9f, 1f);

            Material spark = Make("PodGlow", "Cutscene_Fagulha");
            spark.SetFloat("_Mode", 3f);
            spark.SetColor("_Color", new Color(1f, 0.55f, 0.18f) * 5f);
            Transform sparks = Child(m_Pod, "Fagulhas");
            for (int i = 0; i < k_Sparks; i++)
                m_SparkObjects[i] = PodInterior.Piece(sparks, "Fagulha", quad, spark, Layer).transform;

            // nada de fora deve sumir por corte de câmera: limites folgados nas malhas partilhadas
            sphere.bounds = new Bounds(Vector3.zero, Vector3.one * 4f);
        }

        static float Hash(int i, int salt)
        {
            uint h = (uint)(i * 374761393 + salt * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xFFFFFF) / (float)0x1000000;
        }

        static float Noise(float x, float seed) => Mathf.PerlinNoise(x, seed) * 2f - 1f;

        static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        // Põe o cenário no instante t (segundos desde o começo da cena) de uma cena de 'duration' segundos. 'siren' é
        // a fase da sirene (0 a 1 dentro de cada "wiiu"); 'clock' é um relógio contínuo para os ruídos.
        public void Apply(int scene, float t, float duration, float siren, float clock)
        {
            float u = Mathf.Clamp01(t / Mathf.Max(0.01f, duration));
            Camera.fieldOfView = m_Settings.FieldOfView;
            // cena 1: a parte calma (Orbit) e, no fim, a cápsula ganhando velocidade (OrbitBuildUp, b de 0 a 1)
            float calm = Mathf.Max(0.01f, m_Settings.Orbit), buildUp = m_Settings.OrbitBuildUp;
            float b = scene == Orbit && buildUp > 0.01f ? Mathf.Clamp01((t - calm) / buildUp) : 0f;

            m_Space.SetActive(scene == Orbit);
            m_CloudSea.SetActive(scene == Reentry);
            m_Ground.SetActive(scene == Fall);
            m_Plasma.SetActive(scene != Orbit || b > 0f);

            Vector3 position;
            Quaternion rotation;
            Vector2 shake;
            float shakeRate, plasma, danger, sirenLevel = 0f, crack = 0f, kick = 0f;
            Color windowColor;
            float windowLight;
            int altitude;

            if (scene == Orbit)
            {
                // a parte calma anda como antes; no fim, a velocidade sobe até 5x (a distância a mais é a integral)
                float uc = Mathf.Clamp01(t / calm);
                float b2 = b * b, extra = 4f * buildUp * b2 * b / 3f;
                rotation = Quaternion.Euler(15f - 1.2f * uc + 7f * b2 + Noise(clock * 3f, 3f) * 0.8f * b2,
                    2f * uc + Noise(clock * 2.3f, 5f) * 1.2f * b2, -14f + 3f * uc + Noise(clock * 1.7f, 7f) * 2f * b2);
                position = new Vector3(0f, 262f - 9f * (t + extra), 82f * (t + extra));
                shake = Vector2.Lerp(m_Settings.OrbitShake, m_Settings.OrbitBuildUpShake, b2);
                shakeRate = Mathf.Lerp(1.6f, 13f, b);
                // o atrito começa: fogo nas bordas da janela crescendo e tremulando
                plasma = b2 * 0.55f + Noise(clock * 7f, 9f) * 0.08f * b;
                danger = 0.25f * b;
                altitude = 41200 - (int)((t + extra) * 310f);

                // o sol sobe de trás da borda do planeta durante a parte calma
                Vector3 sun = new Vector3(0.17f, Mathf.Lerp(-0.31f, -0.235f, Smooth(uc * 1.15f)), 1f).normalized;
                float rise = Smooth((uc - 0.3f) / 0.5f);
                ApplySpace(position, sun, t, rise);
                m_SkyMaterial.SetFloat("_Atmos", 0f);
                m_SkyMaterial.SetFloat("_Brightness", 1f);
                windowColor = Color.Lerp(Color.Lerp(new Color(0.3f, 0.5f, 1f), new Color(1f, 0.72f, 0.45f), rise),
                    new Color(1f, 0.46f, 0.14f), b2 * 0.7f);
                windowLight = Mathf.Lerp(0.1f, 0.42f, rise) + 0.35f * Mathf.Max(0f, plasma);
            }
            else if (scene == Reentry)
            {
                rotation = Quaternion.Euler(35f + Noise(clock * 0.7f, 3f) * 2.5f, Noise(clock * 0.5f, 5f) * 3f,
                    7f + Mathf.Sin(t * 0.9f) * 6f);
                Vector3 velocity = Quaternion.Euler(43f, 0f, 0f) * Vector3.forward;
                position = new Vector3(0f, 1950f, 0f) + velocity * (520f * t);
                shake = m_Settings.ReentryShake;
                shakeRate = 15f;
                plasma = 0.72f + 0.3f * u + Noise(clock * 7f, 9f) * 0.14f;
                danger = 0.25f + 0.35f * u;
                sirenLevel = SirenLevel(siren);
                altitude = Mathf.RoundToInt(position.y * 6.2f);

                m_SkyMaterial.SetFloat("_Atmos", 0.78f);
                m_SkyMaterial.SetFloat("_Brightness", 1f);
                m_CloudSeaMaterial.SetFloat("_GlowAmount", 0.5f * plasma);
                // relâmpago debaixo das nuvens, de vez em quando
                float storm = Mathf.Repeat(clock * 0.9f, 1f);
                int strike = Mathf.FloorToInt(clock * 0.9f);
                var flash = new Vector4(position.x + (Hash(strike, 1) - 0.5f) * 3000f,
                    position.z + 900f + Hash(strike, 2) * 2600f, 900f,
                    storm < 0.16f ? (Mathf.Repeat(storm * 40f, 1f) < 0.6f ? 2.2f : 0.6f) : 0f);
                m_CloudSeaMaterial.SetVector("_Flash", flash);
                ApplyPuffs(position, velocity, 520f, t, k_Puffs, 1f, plasma);
                windowColor = new Color(1f, 0.46f, 0.14f);
                windowLight = 0.75f * plasma + 0.25f * Mathf.Max(0f, Noise(clock * 19f, 13f));
            }
            else
            {
                rotation = Quaternion.Euler(58f + Noise(clock * 0.8f, 3f) * 2f, Noise(clock * 0.6f, 5f) * 3f,
                    -9f + 20f * u + Mathf.Sin(t * 1.3f) * 4f);
                Vector3 velocity = Quaternion.Euler(58f, 0f, 0f) * Vector3.forward;
                float distance = Mathf.Lerp(1720f, 9f, u);
                // o ponto da batida fica no meio da janela; a cápsula vem na direção dele
                position = -velocity * distance + new Vector3(Noise(clock * 0.4f, 21f) * 6f, 0f, 0f) * (1f - u);
                position.y = Mathf.Max(position.y, 5f);
                shake = Vector2.Lerp(m_Settings.FallShake, m_Settings.FallShakeEnd, u * u);
                shakeRate = Mathf.Lerp(16f, 24f, u);
                plasma = Mathf.Lerp(0.6f, 0.22f, u) + Noise(clock * 8f, 9f) * 0.1f;
                danger = 0.6f + 0.4f * u;
                sirenLevel = SirenLevel(siren);
                altitude = Mathf.RoundToInt(position.y * 2.1f);

                // o vidro trinca em dois estalos
                float first = duration * 0.56f, second = duration * 0.82f;
                crack = t < first ? 0f : t < second ? Mathf.Lerp(0.3f, 0.5f, Mathf.Clamp01((t - first) / 0.12f))
                    : Mathf.Lerp(0.6f, 0.92f, Mathf.Clamp01((t - second) / 0.1f));
                kick = Mathf.Exp(-Mathf.Max(0f, t - first) * 9f) * (t >= first ? 1f : 0f) +
                       Mathf.Exp(-Mathf.Max(0f, t - second) * 9f) * (t >= second ? 1.4f : 0f);

                m_SkyMaterial.SetFloat("_Atmos", 1f);
                m_SkyMaterial.SetFloat("_Brightness", 1f);
                m_GroundMaterial.SetVector("_MoonDir", new Vector4(0.35f, 0.8f, 0.3f, 0f));
                ApplyPuffs(position, velocity, distance > 60f ? 285f : 0f, t, 16, 0.55f, plasma);
                windowColor = Color.Lerp(new Color(1f, 0.46f, 0.14f), new Color(0.35f, 0.75f, 0.8f), u * 0.6f);
                windowLight = 0.5f * plasma + 0.2f * Mathf.Max(0f, Noise(clock * 19f, 13f)) + 0.15f * u;
            }

            if (scene == Orbit)
            {
                for (int i = 0; i < k_Puffs; i++)
                    m_PuffObjects[i].gameObject.SetActive(false);
            }

            // o mundo de fora no lugar: o inverso da pose da cápsula
            Quaternion inverse = Quaternion.Inverse(rotation);
            m_World.localRotation = inverse;
            m_World.localPosition = inverse * -position;
            m_CloudSea.transform.localPosition = Vector3.zero;
            m_Ground.transform.localPosition = Vector3.zero;

            // câmera: pose de quem encara a janela, com o tremor da cena e os trancos
            float amount = 1f + kick * 1.6f;
            Vector3 offset = new Vector3(Noise(clock * shakeRate, 31f), Noise(clock * shakeRate, 37f), Noise(clock * shakeRate * 0.7f, 41f) * 0.5f) *
                             (shake.x * 0.01f * amount);
            Vector3 twist = new Vector3(Noise(clock * shakeRate * 0.9f, 43f), Noise(clock * shakeRate * 0.8f, 47f), Noise(clock * shakeRate * 1.1f, 53f) * 1.4f) *
                            (shake.y * amount);
            // respiração lenta do enquadramento
            Vector3 drift = new Vector3(Mathf.Sin(clock * 0.31f) * 0.006f, Mathf.Sin(clock * 0.23f + 1f) * 0.005f, 0f);
            m_CameraPivot.localPosition = new Vector3(0.025f, -0.01f, 0f) + drift + offset;
            m_CameraPivot.localRotation = Quaternion.Euler(0.4f + twist.x, 1.6f + twist.y, -1.2f + twist.z);
            m_Sky.position = m_CameraPivot.position;

            // fogo e fagulhas
            m_PlasmaMaterial.SetFloat("_PodTime", clock);
            float fire = m_Settings.Fire;
            m_PlasmaMaterial.SetFloat("_Intensity", Mathf.Max(0f, plasma) * fire);
            // na cena 1, as fagulhas aparecem uma a uma enquanto a cápsula acelera
            float sparks = scene == Orbit ? k_Sparks * 0.55f * b * b : scene == Reentry ? k_Sparks : 14;
            ApplySparks(clock, Mathf.RoundToInt(sparks * Mathf.Clamp01(fire * 1.5f)));

            // luzes de dentro
            Interior.SetSiren(sirenLevel, m_Settings.SirenLight);
            Interior.WindowLight.color = windowColor;
            Interior.WindowLight.intensity = windowLight;
            Interior.MonitorLight.color = scene == Orbit ? new Color(0.4f, 0.9f, 1f) : new Color(1f, 0.55f, 0.2f);
            Interior.MonitorLight.intensity = 0.045f;
            Interior.FillLight.intensity = scene == Orbit ? 0.16f : 0.1f;
            Interior.Glass.SetColor("_Reflect", new Color(1f, 0.1f, 0.05f) * (0.16f * sirenLevel) +
                                                (scene == Orbit ? new Color(0.03f, 0.06f, 0.08f) : Color.black));
            Interior.Glass.SetColor("_Heat", new Color(1f, 0.4f, 0.1f) * (0.55f * Mathf.Max(0f, plasma) * fire));
            Interior.Glass.SetFloat("_Crack", crack);
            Interior.ButtonsCalm.SetColor("_EmissionColor", new Color(1f, 0.6f, 0.15f) * (scene == Orbit ? 1.2f : 0.7f + 0.6f * Mathf.Max(0f, Noise(clock * 11f, 61f))));

            // a telinha (dez vezes por segundo)
            if (scene != m_ScreenScene || Mathf.Abs(clock - m_ScreenAt) >= 0.1f)
            {
                m_ScreenScene = scene;
                m_ScreenAt = clock;
                PodTextures.PaintScreen(Interior.ScreenTexture, Interior.ScreenPixels, scene, clock, altitude, danger,
                    sirenLevel > 0.45f);
            }

            // lente
            m_Chromatic.intensity.Override(scene == Orbit ? Mathf.Lerp(0.08f, 0.25f, b) : Mathf.Lerp(0.25f, 0.7f, danger) + kick * 0.3f);
            m_Vignette.intensity.Override(scene == Orbit ? 0.36f : 0.4f + 0.08f * sirenLevel);
            m_Vignette.color.Override(Color.Lerp(Color.black, new Color(0.25f, 0f, 0f), scene == Orbit ? 0f : sirenLevel * 0.6f));
            m_Lens.intensity.Override(-0.12f * kick - (scene == Fall ? 0.1f * u * u : 0f));
        }

        // O fundo do menu: a órbita calma parada com o sol quase nascido, o planeta e o gigante girando devagar pelo
        // relógio, e o olhar acompanhando um pouco o mouse ('look' de -1 a 1)
        public void ApplyMenu(float clock, Vector2 look)
        {
            float calm = Mathf.Max(0.01f, m_Settings.Orbit);
            Apply(Orbit, calm * 0.8f, calm, 0f, clock);
            m_PlanetMaterial.SetFloat("_Spin", clock * 0.0018f);
            m_PlanetMaterial.SetFloat("_PodTime", clock);
            m_GiantMaterial.SetFloat("_Spin", clock * 0.0011f + 1.3f);
            m_GiantMaterial.SetFloat("_PodTime", clock);
            m_CameraPivot.localRotation *= Quaternion.Euler(-look.y * 2.2f, look.x * 3.5f, look.x * 0.6f);
            m_Sky.position = m_CameraPivot.position;
        }

        // A luz da sirene acende e apaga junto com cada "wiiu"
        static float SirenLevel(float phase)
        {
            float s = Mathf.Sin(Mathf.PI * Mathf.Repeat(phase, 1f));
            return s * s;
        }

        void ApplySpace(Vector3 position, Vector3 sun, float t, float rise)
        {
            m_Planet.localPosition = new Vector3(0f, -k_PlanetRadius, 0f);
            // os materiais recebem a direção do sol no mundo de verdade (o de fora está girado): ver LateApply
            m_PendingSun = sun;
            m_PlanetMaterial.SetFloat("_Spin", t * 0.0035f);
            m_PlanetMaterial.SetFloat("_PodTime", t);
            m_PlanetMaterial.SetFloat("_Brightness", 1f);
            m_GiantMaterial.SetFloat("_Spin", t * 0.002f + 1.3f);
            m_GiantMaterial.SetFloat("_PodTime", t);
            m_GiantMaterial.SetFloat("_Brightness", 0.9f);
            m_AtmosphereMaterial.SetFloat("_Intensity", 1.15f);

            Vector3 giant = new Vector3(-0.2f, -0.02f, 1f).normalized;
            m_Giant.localPosition = position + giant * 24000f;
            m_Giant.localRotation = Quaternion.Euler(18f, 0f, -24f);
            m_Ring.localPosition = m_Giant.localPosition;
            m_Ring.localRotation = Quaternion.Euler(18f, 0f, -24f) * Quaternion.Euler(78f, 0f, 0f);

            m_Sun.localPosition = position + sun * 30000f;
            m_Sun.localScale = Vector3.one * Mathf.Lerp(1800f, 4200f, rise);
            m_SunMaterial.SetColor("_Color", new Color(1f, 0.86f, 0.62f) * Mathf.Lerp(2f, 9f, rise));
            m_SunMaterial.SetFloat("_Intensity", 1f);
            m_HasSun = true;
        }

        Vector3 m_PendingSun;
        bool m_HasSun;

        // Chamado depois de pôr o mundo de fora no lugar: direções que os materiais leem no espaço do mundo
        public void LateApply()
        {
            if (!m_HasSun)
                return;
            m_HasSun = false;
            Vector3 sun = m_World.TransformDirection(m_PendingSun);
            m_PlanetMaterial.SetVector("_SunDir", sun);
            m_GiantMaterial.SetVector("_SunDir", sun);
            m_AtmosphereMaterial.SetVector("_SunDir", sun);
            // o sol sempre de frente para a câmera
            m_Sun.rotation = Quaternion.LookRotation(m_Sun.position - m_CameraPivot.position, m_CameraPivot.up);
        }

        // Tufos de nuvem num tubo em volta do caminho: vêm de longe, passam pela janela e voltam para a frente
        void ApplyPuffs(Vector3 position, Vector3 velocity, float speed, float t, int count, float alpha, float glow)
        {
            const float length = 3200f, behind = 260f;
            Vector3 side = Vector3.Cross(Vector3.up, velocity).normalized;
            Vector3 up = Vector3.Cross(velocity, side);
            for (int i = 0; i < m_PuffMaterials.Length; i++)
            {
                m_PuffMaterials[i].SetFloat("_Alpha", alpha);
                m_PuffMaterials[i].SetFloat("_GlowAmount", glow);
            }

            Quaternion world = m_Root.transform.rotation;
            for (int i = 0; i < k_Puffs; i++)
            {
                Transform puff = m_PuffObjects[i];
                bool on = i < count;
                puff.gameObject.SetActive(on);
                if (!on)
                    continue;
                float along = Mathf.Repeat(Hash(i, 1) * length - speed * t, length) - behind;
                float angle = Hash(i, 2) * Mathf.PI * 2f;
                float radius = 14f + Hash(i, 3) * Hash(i, 3) * 420f;
                float size = 70f + Hash(i, 4) * 230f + radius * 0.25f;
                // mundo de fora -> espaço da cápsula (o tufo é filho da raiz, não do mundo girado)
                Vector3 local = velocity * along + (side * Mathf.Cos(angle) + up * Mathf.Sin(angle)) * radius;
                puff.localPosition = m_World.localRotation * local;
                puff.localScale = new Vector3(size * 1.5f, size, 1f);
            }
        }

        // Depois da câmera estar no lugar: os tufos de frente para ela
        void FacePuffs()
        {
            for (int i = 0; i < k_Puffs; i++)
            {
                Transform puff = m_PuffObjects[i];
                if (puff.gameObject.activeSelf)
                    puff.rotation = m_CameraPivot.rotation * Quaternion.Euler(0f, 0f, Hash(i, 5) * 40f - 20f);
            }
        }

        // Fagulhas subindo rente ao vidro, esticadas na direção em que voam
        void ApplySparks(float clock, int count)
        {
            for (int i = 0; i < k_Sparks; i++)
            {
                Transform spark = m_SparkObjects[i];
                bool on = i < count;
                spark.gameObject.SetActive(on);
                if (!on)
                    continue;
                float life = 0.25f + Hash(i, 11) * 0.3f;
                float phase = Mathf.Repeat(clock / life + Hash(i, 12), 1f);
                int cycle = Mathf.FloorToInt(clock / life + Hash(i, 12));
                float x = (Hash(i + cycle * 31, 13) - 0.5f) * 1.3f;
                float drift = (Hash(i + cycle * 31, 14) - 0.5f) * 0.5f;
                float z = PodInterior.WallZ + 0.3f + Hash(i + cycle * 31, 15) * 1.6f;
                var velocity = new Vector3(drift, 1f, -0.12f).normalized;
                Vector3 position = new Vector3(x, -0.9f, z) + velocity * (phase * 1.9f);
                spark.localPosition = position;
                float length = 0.1f + Hash(i, 16) * 0.3f;
                spark.localRotation = Quaternion.LookRotation(Vector3.forward, velocity);
                spark.localScale = new Vector3(0.012f + Hash(i, 17) * 0.012f, length, 1f);
            }
        }

        // Fecha o quadro: direções no mundo e peças viradas para a câmera (chamar depois de Apply)
        public void Finish()
        {
            LateApply();
            FacePuffs();
        }

        public void SetCamera(bool on, RenderTexture target)
        {
            Camera.targetTexture = target;
            Camera.enabled = on;
        }

        public void Dispose()
        {
            if (Camera)
                Camera.targetTexture = null;
            if (m_Root)
            {
                if (Application.isPlaying)
                    Object.Destroy(m_Root);
                else
                    Object.DestroyImmediate(m_Root);
            }

            foreach (Object asset in m_Owned)
            {
                if (!asset)
                    continue;
                if (Application.isPlaying)
                    Object.Destroy(asset);
                else
                    Object.DestroyImmediate(asset);
            }

            m_Owned.Clear();
        }
    }
}
