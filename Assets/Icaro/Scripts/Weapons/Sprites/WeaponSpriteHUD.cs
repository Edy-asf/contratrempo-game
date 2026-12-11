using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

namespace Icaro
{
    // Arma em sprite 2D no canto inferior direito (estilo Doom, com a mão robótica), no lugar do modelo 3D: para cada
    // arma do Ícaro com desenho no WeaponSpritePainter (chave = nome da ficha sem "Arma_"), o modelo 3D e o clarão
    // 3D do Microgame são escondidos e o sprite toca as animações: parada (com balanço ao andar e atraso ao virar a
    // câmera), tiro (2 quadros de coice e clarão a cada disparo; a Liberdade alterna os canos e a Titan esquenta as
    // aletas atirando sem parar), recarga (8 quadros pelo progresso do IcaroWeapon) e troca de arma (sobe da borda).
    // O sprite é uma malha em grade presa à câmera de armas do Microgame (camada das armas, sem atravessar paredes).
    // Tamanho, posição e giro vêm da ficha da arma (WeaponDefinition.Sprite*; ajuste em jogo no WeaponSpriteTuner,
    // F10) e valem na tela no campo de visão de referência; o tamanho não muda com o campo de visão, mas cada vértice
    // passa por uma lente: com mais campo de visão a parte da arma perto do canto estica (como a borda de uma
    // grande-angular), com menos ela encolhe um pouco (FovStretch). O canto da tela fica sempre no lugar. O Ion akimbos tem um segundo quad espelhado no canto esquerdo, e cada lado anima no
    // próprio tiro. Os quadros são desenhados numa thread separada (o desenho não usa o Unity) e viram textura aos
    // poucos na principal; até o quadro parado ficar pronto, o modelo 3D continua aparecendo. Criado pelo PlayerStats.
    // Luz do ambiente (o sprite continua sem iluminação de verdade, para a pixel art não escurecer nem lavar): a cor é
    // tingida pela luz ambiente do momento (o BiomeZone troca com transição: roxo no Bosque, verde-escuro no
    // Arquipélago), com um piso de brilho; as luzes pontuais por perto somam a cor delas (braseiros, cristais, a
    // lanterna da cápsula) e cada disparo dá um clarão rápido (menos nas armas silenciadas). Valores no asset
    // Resources/WeaponLightSettings (menu "Ícaro > Ajustes da luz da arma").
    public class WeaponSpriteHUD : MonoBehaviour
    {
        [Tooltip("Campo de visão (graus) em que o sprite aparece exatamente como na ficha, sem distorção")]
        [Range(30f, 120f)] public float ReferenceFov = 70f;

        // Proporção em que a ficha foi ajustada. Telas mais estreitas (4:3, 5:4) só cortam as laterais: a arma fica
        // no mesmo lugar e tamanho em relação ao centro, saindo pela borda da direita, e o cano continua alinhado com
        // o tiro (pedido do usuário em 2026-11-14). Telas mais largas continuam com a arma presa no canto.
        const float k_ReferenceAspect = 16f / 9f;

        [Tooltip("Quanto a lente estica o sprite com campo de visão acima da referência (e encolhe abaixo): 0 = nunca " +
                 "muda, 1 = como uma lente de verdade")]
        [Range(0f, 1.5f)] public float FovStretch = 1f;

        [Tooltip("Distância da malha à câmera de armas (m); não muda o tamanho na tela")]
        public float SpriteDistance = 0.3f;

        [Tooltip("Sprite iluminado pelas luzes da cena (URP/Lit) em vez de cores puras (URP/Unlit). Vale ao criar")]
        public bool LitByScene;

        [Tooltip("Distância da câmera (m) em que o tiro nasce, na direção da ponta do cano desenhada")]
        public float MuzzleDistance = 0.6f;

        [Tooltip("Segundos de cada quadro de tiro (quando a ficha da arma não tem FireHoldTime)")]
        public float FireFrameTime = 0.045f;

        // Movimento da arma (abaixar e levantar, troca, balanço): no asset Resources/WeaponMotionSettings (menu
        // "Ícaro > Ajustes do movimento da arma"), para os ajustes feitos no Play ficarem salvos
        static WeaponMotionSettings M => WeaponMotionSettings.Current;

        const float k_HotHeat = 0.55f;
        const int k_GridX = 24;
        const int k_GridY = 16;

        public static WeaponSpriteHUD Instance { get; private set; }

        // Para o WeaponSpriteTuner: a ficha da arma na mão e a ponta do cano usada (tela, em pixels)
        public WeaponDefinition ActiveDefinition { get; private set; }
        public bool ActiveImported { get; private set; }
        public bool Showing { get; private set; }
        public Vector2 MuzzleScreen { get; private set; }

        class Frames
        {
            // Arte importada (Resources/Armas/<chave>/): sem quadros de tiro ou recarga, o coice e a recarga são
            // movimentos da imagem parada
            public bool Imported;
            public Texture2D Idle, HotIdle;
            public Texture2D[] Fire = new Texture2D[2];
            public readonly Texture2D[] FireAlt = new Texture2D[2];
            public readonly Texture2D[] HotFire = new Texture2D[2];
            public Texture2D[] Reload = new Texture2D[WeaponSpritePainter.ReloadFrames];
        }

        class Side
        {
            public Transform Quad;
            public Mesh Mesh;
            public Vector3[] Vertices;
            public MeshRenderer Renderer;
            public Material Material;
            public bool Left;
            public float FireTime = -1f;
            public bool Alt;
            public Matrix4x4 Layout = Matrix4x4.identity;
            // Coice: giro deste tiro (graus) e de onde o coice partiu (giro, recuo) quando o tiro chegou
            public float ShotAngle;
            public Vector2 RecoilFrom;
        }

        struct Painted
        {
            public PixelCanvas Canvas;
            public string Name;
            public Action<Texture2D> Assign;
        }

        readonly Dictionary<string, Frames> m_Frames = new Dictionary<string, Frames>();
        readonly ConcurrentQueue<Painted> m_Done = new ConcurrentQueue<Painted>();
        readonly HashSet<WeaponController> m_Prepared = new HashSet<WeaponController>();
        readonly HashSet<WeaponController> m_Hidden = new HashSet<WeaponController>();

        PlayerWeaponsManager m_Weapons;
        PlayerCharacterController m_Controller;
        PlayerSlide m_Slide;
        Health m_Health;
        Side m_Right;
        Side m_Left;
        WeaponController m_Active;
        float m_RaiseStart = -10f;
        float m_Heat;
        int m_Shots;
        float m_BobPhase;
        Vector2 m_Sway;
        float m_SprintBlend;
        float m_SlideBlend;
        float m_GuardBlend;
        float m_MotionRoll;
        float m_MotionScale = 1f;
        // Correndo com duas armas: quanto da pose (0 a 1), o balanço comum que cada lado troca pelo seu e o tamanho dele
        float m_SprintAmount;
        Vector2 m_SharedBob;
        float m_SharedBobRoll;
        float m_BobSize;
        // Giro feito na tela, depois da lente (só durante a montagem da malha de um lado)
        float m_ScreenRoll;
        Vector2 m_ScreenPivot;
        float m_LastYaw;
        float m_LastPitch;
        float m_FlashTime = -10f;
        Color m_Glow = Color.black;
        readonly List<Light> m_Lights = new List<Light>();
        float m_LightsRefresh;

        // Sprite da direita como um quad num espaço de câmera virtual com o campo de visão de referência (canto
        // inferior direito no pivô, x de -1 a 0 e y de 0 a 1), e as tangentes da metade do campo de visão
        Matrix4x4 m_Layout = Matrix4x4.identity;
        float m_TanRef = 1f;
        float m_TanCurrent = 1f;
        float m_Distance = 0.3f;
        float m_EdgeRadius = 1f;

        Camera WeaponCamera => m_Weapons && m_Weapons.WeaponCamera ? m_Weapons.WeaponCamera
            : m_Controller ? m_Controller.PlayerCamera : Camera.main;

        Camera PlayerCamera => m_Controller && m_Controller.PlayerCamera ? m_Controller.PlayerCamera : Camera.main;

        // ---------- arma abaixada ----------
        // Quem pede a arma abaixada (a abertura, a escolha de cartas). Enquanto houver alguém, ela abaixa; quando o
        // último solta, ela levanta. Estático para valer mesmo antes de o HUD existir; dono destruído conta como solto.
        static readonly HashSet<object> s_Lowerers = new HashSet<object>();
        static bool s_LowerInstant;
        // Donos com tempos próprios (x = abaixar, y = levantar; a mão das habilidades abaixa e levanta rápido)
        static readonly Dictionary<object, Vector2> s_QuickTimes = new Dictionary<object, Vector2>();
        static Vector2 s_LastRaiseTimes = new Vector2(-1f, -1f);

        // Cor que a luz do ambiente dá ao sprite agora (a mão das habilidades usa a mesma)
        public static Color CurrentTint { get; private set; } = Color.white;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetLowerers()
        {
            s_Lowerers.Clear();
            s_QuickTimes.Clear();
            s_LastRaiseTimes = new Vector2(-1f, -1f);
            CurrentTint = Color.white;
            s_Guards.Clear();
            s_LowerInstant = false;
            s_TestRaiseAt = -1f;
            FireHeld = false;
            PoseAway = 0f;
        }

        // ---------- pronta para atirar (WeaponReadyGate) ----------
        // O jogador segura o tiro (posto pelo WeaponReadyGate, que roda antes deste HUD)
        public static bool FireHeld { get; set; }
        // Quanto a arma ainda está fora da pose parada pela corrida ou pelo deslize (0 = pronta); o tiro espera
        public static float PoseAway { get; private set; }
        // O tiro já levantou a arma neste deslize: ela não desce de novo até o deslize acabar
        bool m_SlideRaised;
        float m_LastShotTime = -10f;

        // Mola do pulo e do pouso (fração da altura do sprite; positivo = para cima)
        float m_JumpOffset;
        float m_JumpVelocity;
        bool m_WasGrounded = true;
        float m_FallSpeed;

        // Teste pelo Inspector do WeaponMotionSettings: abaixa (e levanta) a arma para conferir o movimento
        static readonly object s_TestOwner = new object();
        static float s_TestRaiseAt = -1f;

        public static bool TestLowered
        {
            get => s_Lowerers.Contains(s_TestOwner);
            set
            {
                s_TestRaiseAt = -1f;
                if (value)
                    Lower(s_TestOwner);
                else
                    Raise(s_TestOwner);
            }
        }

        // Abaixa e, logo depois de ficar abaixada, levanta
        public static void TestCycle()
        {
            Lower(s_TestOwner);
            s_TestRaiseAt = Time.unscaledTime + M.LowerTime + 0.35f;
        }

        // Abaixa a arma (instant: já começa abaixada, sem animação, como na abertura)
        public static void Lower(object owner, bool instant = false)
        {
            if (owner == null)
                return;
            s_Lowerers.Add(owner);
            if (instant)
                s_LowerInstant = true;
        }

        // Abaixa com tempos próprios (segundos para abaixar e para levantar quando este dono soltar)
        public static void Lower(object owner, float lowerTime, float liftTime)
        {
            if (owner == null)
                return;
            s_QuickTimes[owner] = new Vector2(lowerTime, liftTime);
            s_Lowerers.Add(owner);
        }

        // Guarda baixa (perto de NPCs, NpcGuard; pedido do usuário em 2026-11-14): a arma desce só um pouco e tomba,
        // sem sair da tela (Guard* do WeaponMotionSettings). Mesmo esquema de donos do Lower.
        static readonly HashSet<object> s_Guards = new HashSet<object>();

        public static void Guard(object owner)
        {
            if (owner != null)
                s_Guards.Add(owner);
        }

        public static void Unguard(object owner)
        {
            if (owner != null)
                s_Guards.Remove(owner);
        }

        static bool Guarded
        {
            get
            {
                s_Guards.RemoveWhere(o => o is UnityEngine.Object unity && !unity);
                return s_Guards.Count > 0;
            }
        }

        // Solta o pedido; sem mais ninguém pedindo, a arma levanta
        public static void Raise(object owner)
        {
            if (owner == null)
                return;
            s_Lowerers.Remove(owner);
            if (s_QuickTimes.TryGetValue(owner, out Vector2 times))
            {
                s_QuickTimes.Remove(owner);
                s_LastRaiseTimes = times;
            }
            else
                s_LastRaiseTimes = new Vector2(-1f, -1f);
        }

        // Tempo do movimento em curso: o de um dono com tempos próprios (só se todos os que pedem tiverem) ou o padrão
        float m_PoseDuration = 0.65f;

        float PoseDuration(bool down)
        {
            if (down)
            {
                float quick = -1f;
                foreach (object owner in s_Lowerers)
                {
                    if (!s_QuickTimes.TryGetValue(owner, out Vector2 times))
                        return M.LowerTime;
                    quick = Mathf.Max(quick, times.x);
                }

                return quick > 0f ? quick : M.LowerTime;
            }

            return s_LastRaiseTimes.y > 0f ? s_LastRaiseTimes.y : M.LiftTime;
        }

        // Pose atual de abaixar (x, y em fração da altura do sprite; z = giro em graus) e a animação em curso
        bool m_Down;
        float m_PoseStart = -10f;
        Vector3 m_PoseFrom;
        Vector3 m_Pose;

        Vector3 DownPose => new Vector3(M.LoweredOffset.x, M.LoweredOffset.y, M.LoweredAngle);

        // Totalmente abaixada (fora da tela): os quads nem desenham
        bool FullyDown => m_Down && Time.unscaledTime - m_PoseStart >= m_PoseDuration;

        void UpdateLowered()
        {
            if (s_TestRaiseAt >= 0f && Time.unscaledTime >= s_TestRaiseAt)
            {
                s_TestRaiseAt = -1f;
                Raise(s_TestOwner);
            }

            s_Lowerers.RemoveWhere(o => o is UnityEngine.Object u && !u);
            bool down = s_Lowerers.Count > 0;
            if (s_LowerInstant)
            {
                s_LowerInstant = false;
                if (down)
                {
                    m_Down = true;
                    m_Pose = m_PoseFrom = DownPose;
                    m_PoseStart = -10f;
                    return;
                }
            }

            if (down != m_Down)
            {
                m_Down = down;
                m_PoseFrom = m_Pose;
                m_PoseStart = Time.unscaledTime;
                m_PoseDuration = PoseDuration(down);
            }

            float duration = Mathf.Max(0.01f, m_PoseDuration);
            float u = Mathf.Clamp01((Time.unscaledTime - m_PoseStart) / duration);
            Vector3 to = m_Down ? DownPose : Vector3.zero;
            float x, y, angle;
            if (m_Down)
            {
                // Abaixar: o cano tomba primeiro e a arma cai para o canto, acelerando (o peso puxa)
                angle = Smooth(u / 0.65f);
                y = u * u * u;
                x = EaseIn(Mathf.Clamp01((u - 0.1f) / 0.9f));
            }
            else
            {
                // Levantar: a arma sobe rápido de baixo, entra do lado logo depois e o cano endireita por último,
                // passando um pouco do ponto e assentando. Os três em ritmos diferentes desenham um arco, não uma reta
                y = EaseOut(u / 0.8f);
                x = EaseOut(Mathf.Clamp01((u - 0.1f) / 0.75f));
                angle = EaseOutBack(Mathf.Clamp01((u - 0.2f) / 0.8f), M.LiftSettle);
            }

            m_Pose = new Vector3(Mathf.Lerp(m_PoseFrom.x, to.x, x), Mathf.Lerp(m_PoseFrom.y, to.y, y),
                Mathf.LerpUnclamped(m_PoseFrom.z, to.z, angle));
        }

        static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        static float EaseIn(float t) => t * t;

        static float EaseOut(float t)
        {
            t = 1f - Mathf.Clamp01(t);
            return 1f - t * t * t;
        }

        static float EaseOutBack(float t, float overshoot)
        {
            t = Mathf.Clamp01(t) - 1f;
            return 1f + t * t * ((overshoot + 1f) * t + overshoot);
        }

        void Awake()
        {
            Instance = this;
            if (s_Lowerers.Count > 0)
                s_LowerInstant = true;
            if (Application.isEditor || Debug.isDebugBuild)
                gameObject.AddComponent<WeaponSpriteTuner>();
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            foreach (Side side in new[] { m_Right, m_Left })
            {
                if (side == null)
                    continue;
                if (side.Quad)
                    Destroy(side.Quad.gameObject);
                Destroy(side.Material);
                Destroy(side.Mesh);
            }
        }

        // Os quads ficam presos à câmera de armas, na camada das armas do Microgame
        bool EnsureQuads()
        {
            if (m_Right != null)
                return true;
            Camera camera = WeaponCamera;
            if (!camera)
                return false;
            int layer = m_Weapons && m_Weapons.FpsWeaponLayer.value != 0
                ? Mathf.RoundToInt(Mathf.Log(m_Weapons.FpsWeaponLayer.value, 2))
                : camera.gameObject.layer;
            m_Right = NewSide("ArmaSprite_Direita", false, camera.transform, layer);
            m_Left = NewSide("ArmaSprite_Esquerda", true, camera.transform, layer);
            return true;
        }

        Side NewSide(string name, bool left, Transform parent, int layer)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)) { layer = layer };
            go.transform.SetParent(parent, false);
            Mesh mesh = GridMesh(name);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LitByScene ? LightProbeUsage.BlendProbes : LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            var material = NewMaterial(LitByScene);
            renderer.sharedMaterial = material;
            renderer.enabled = false;
            return new Side
            {
                Quad = go.transform, Mesh = mesh, Vertices = new Vector3[mesh.vertexCount], Renderer = renderer,
                Material = material, Left = left,
            };
        }

        // Grade de vértices (a lente deforma cada um); as posições são refeitas a cada frame, já no espaço da câmera
        static Mesh GridMesh(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.MarkDynamic();
            int count = (k_GridX + 1) * (k_GridY + 1);
            var uv = new Vector2[count];
            for (int j = 0; j <= k_GridY; j++)
                for (int i = 0; i <= k_GridX; i++)
                    uv[j * (k_GridX + 1) + i] = new Vector2((float)i / k_GridX, (float)j / k_GridY);
            var triangles = new int[k_GridX * k_GridY * 6];
            int t = 0;
            for (int j = 0; j < k_GridY; j++)
            {
                for (int i = 0; i < k_GridX; i++)
                {
                    int a = j * (k_GridX + 1) + i, b = a + 1, c = a + k_GridX + 1, d = c + 1;
                    triangles[t++] = a; triangles[t++] = c; triangles[t++] = d;
                    triangles[t++] = a; triangles[t++] = d; triangles[t++] = b;
                }
            }

            mesh.vertices = new Vector3[count];
            mesh.uv = uv;
            mesh.normals = Enumerable.Repeat(Vector3.back, count).ToArray();
            mesh.triangles = triangles;
            return mesh;
        }

        // Material transparente (a fumaça e os brilhos do desenho têm meia transparência), sem sombras nem brilho
        static Material NewMaterial(bool lit)
        {
            Shader shader = Shader.Find(lit ? "Universal Render Pipeline/Lit" : "Universal Render Pipeline/Unlit");
            if (!shader)
                shader = Shader.Find("Sprites/Default");
            var material = new Material(shader) { name = "ArmaSprite" };
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (lit)
            {
                material.SetFloat("_Smoothness", 0f);
                material.SetFloat("_SpecularHighlights", 0f);
                material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                material.SetFloat("_EnvironmentReflections", 0f);
                material.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
                material.SetFloat("_ReceiveShadows", 0f);
                material.EnableKeyword("_RECEIVE_SHADOWS_OFF");
            }

            material.renderQueue = (int)RenderQueue.Transparent;
            return material;
        }

        void Update()
        {
            if (!m_Weapons && PlayerStats.Instance)
            {
                m_Weapons = PlayerStats.Instance.GetComponent<PlayerWeaponsManager>();
                m_Controller = PlayerStats.Instance.GetComponent<PlayerCharacterController>();
                m_Health = PlayerStats.Instance.GetComponent<Health>();
            }

            // Quadros já desenhados na outra thread viram textura (alguns por frame)
            for (int i = 0; i < 4 && m_Done.TryDequeue(out Painted done); i++)
                done.Assign(ItemArt.ToTexture(done.Canvas, done.Name));

            m_Heat = Mathf.Max(0f, m_Heat - Time.deltaTime * 0.45f);
            UpdateLowered();

            WeaponController weapon = m_Weapons ? m_Weapons.GetActiveWeapon() : null;
            string key = KeyOf(weapon);
            if (weapon != m_Active)
            {
                m_Active = weapon;
                m_RaiseStart = Time.time;
                m_Heat = 0f;
            }

            if (key != null)
                Prepare(weapon, key);
            bool show = key != null && m_Frames[key].Idle && (!m_Health || m_Health.CurrentHealth > 0f) &&
                        EnsureQuads();
            if (show)
                Hide3D(weapon);
            var icaro = show ? weapon.GetComponent<IcaroWeapon>() : null;
            bool akimbo = icaro && icaro.Definition.Akimbo;
            Showing = show;
            ActiveDefinition = show ? icaro.Definition : null;
            if (m_Right != null)
            {
                m_Right.Renderer.enabled = show && !FullyDown;
                m_Left.Renderer.enabled = show && akimbo && !FullyDown;
            }

            if (!show)
                return;

            Frames frames = m_Frames[key];
            ActiveImported = frames.Imported;
            WeaponDefinition definition = icaro.Definition;
            Camera camera = WeaponCamera;

            // Câmera virtual a 1 m com o campo de visão de referência: a ficha mede tamanho e deslocamento em fração
            // da altura da tela ("unit") e o quad é montado nela; depois cada ponto passa pela lente (Lens)
            m_Distance = Mathf.Max(camera.nearClipPlane + 0.01f, SpriteDistance);
            m_TanRef = Mathf.Tan(ReferenceFov * 0.5f * Mathf.Deg2Rad);
            m_TanCurrent = Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float aspect = Mathf.Max(camera.aspect, k_ReferenceAspect);
            m_EdgeRadius = Mathf.Sqrt(aspect * aspect + 1f);
            float unit = 2f * m_TanRef;
            float height = definition.SpriteHeight * unit;

            var corner = new Vector2(m_TanRef * aspect, -m_TanRef);
            Vector2 anchor = corner + definition.SpriteOffset * unit;
            Vector2 motion = Motion() * height;
            // Correndo a arma cresce a partir do canto de baixo à direita (o quad tem o pivô nele): vem para perto e
            // avança para o meio sem abrir vão na borda
            height *= m_MotionScale;
            // Sobra além da borda: a arma fica um pouco maior e empurrada para fora do canto, então o balanço pode ir
            // para a esquerda e para cima até a sobra sem abrir vão (antes só balançava para a direita e para baixo)
            float overscan = M.Overscan;
            height *= 1f + overscan;
            float width = height * frames.Idle.width / Mathf.Max(1f, frames.Idle.height);
            anchor += new Vector2(width, -height) * (0.5f * overscan / (1f + overscan));
            Color tint = AmbientColor(camera.transform.position);
            CurrentTint = tint;
            foreach (Side side in akimbo ? new[] { m_Right, m_Left } : new[] { m_Right })
            {
                side.Material.mainTexture = FrameFor(frames, icaro, side);
                side.Material.SetColor("_BaseColor", tint);
                Vector2 position = anchor + motion + ImportedMotion(frames, icaro, side) * height +
                                   new Vector2(m_Pose.x, m_Pose.y) * height;
                float sideRoll = 0f, screenRoll = 0f;
                if (akimbo)
                {
                    Vector4 run = AkimboSprint(side == m_Left);
                    position += new Vector2(run.x, run.y) * height;
                    sideRoll = run.z;
                    screenRoll = run.w;
                }
                // O balanço nunca puxa o canto para dentro da tela além de onde a ficha o pôs
                position.x = Mathf.Max(position.x, Mathf.Min(anchor.x, corner.x));
                position.y = Mathf.Min(position.y, Mathf.Max(anchor.y, corner.y));
                // Giro do coice em volta da mão (RecoilPivot), no plano da tela; positivo na ficha = horário (o cano,
                // para cima e à esquerda da mão, sobe e abre)
                Vector2 recoil = Recoil(side, definition);
                var pivot = new Vector3((definition.RecoilPivot.x - 1f) * width, (1f - definition.RecoilPivot.y) * height, 0f);
                Matrix4x4 layout = Matrix4x4.TRS(new Vector3(position.x, position.y, 1f),
                                       Quaternion.Euler(0f, definition.SpriteTilt, 0f), Vector3.one) *
                                   Matrix4x4.Translate(pivot) * Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, m_Pose.z - recoil.x + m_MotionRoll + sideRoll)) *
                                   Matrix4x4.Translate(-pivot) * Matrix4x4.Scale(new Vector3(width, height, 1f));
                side.Layout = layout;
                if (side == m_Right)
                    m_Layout = layout;
                side.Quad.localPosition = Vector3.zero;
                side.Quad.localRotation = Quaternion.identity;
                side.Quad.localScale = Vector3.one;
                // O giro de correr com duas armas é feito depois da lente, em volta da mão já na tela: a arma gira
                // inteira, com o mesmo esticado da pose parada (girada antes da lente ela achatava)
                m_ScreenRoll = screenRoll;
                if (Mathf.Abs(screenRoll) > 0.01f)
                {
                    var hand = new Vector2(definition.RecoilPivot.x - 1f, 1f - definition.RecoilPivot.y);
                    Vector3 h = layout.MultiplyPoint3x4(hand);
                    m_ScreenPivot = Lens(new Vector2(h.x, h.y) / (Mathf.Max(0.01f, h.z) * m_TanRef));
                }
                for (int j = 0; j <= k_GridY; j++)
                {
                    for (int i = 0; i <= k_GridX; i++)
                    {
                        var local = new Vector2((float)i / k_GridX - 1f, (float)j / k_GridY);
                        side.Vertices[j * (k_GridX + 1) + i] = ToCamera(layout, local, side.Left);
                    }
                }
                m_ScreenRoll = 0f;

                side.Mesh.vertices = side.Vertices;
                side.Mesh.RecalculateBounds();
            }

            Vector2 uv = MuzzleUv(key, frames, definition);
            MuzzleScreen = AlignMuzzle(uv, m_Right, icaro.FirstMuzzle);
            if (akimbo)
                AlignMuzzle(uv, m_Left, icaro.SecondMuzzle);
        }

        // Ponto do quad (x de -1 a 0, y de 0 a 1) para o espaço da câmera de armas, passando pela lente; o lado
        // esquerdo é o espelho do direito
        Vector3 ToCamera(Matrix4x4 layout, Vector2 local, bool left)
        {
            Vector3 p = layout.MultiplyPoint3x4(local);
            Vector2 q = Lens(new Vector2(p.x, p.y) / (Mathf.Max(0.01f, p.z) * m_TanRef));
            if (m_ScreenRoll != 0f)
                q = m_ScreenPivot + (Vector2)(Quaternion.Euler(0f, 0f, m_ScreenRoll) * (q - m_ScreenPivot));
            float x = q.x * m_TanCurrent * m_Distance;
            return new Vector3(left ? -x : x, q.y * m_TanCurrent * m_Distance, m_Distance);
        }

        // Posição na tela (em metades da altura, a partir do centro) com o campo de visão de referência -> posição com
        // o campo de visão atual. Cada ponto mantém a fração do ângulo até o canto da tela que tinha na referência e
        // volta para a tela pela projeção da câmera: o canto fica no lugar, e com mais campo de visão a região perto
        // dele estica como a borda de uma grande-angular
        Vector2 Lens(Vector2 q)
        {
            float r = q.magnitude;
            return r < 1e-5f ? q : q * (LensRadius(r) / r);
        }

        float LensRadius(float r)
        {
            float edgeRef = Mathf.Atan(m_EdgeRadius * m_TanRef);
            float edgeCurrent = Mathf.Atan(m_EdgeRadius * m_TanCurrent);
            float angle = Mathf.Atan(r * m_TanRef) * edgeCurrent / edgeRef;
            float lens = Mathf.Tan(Mathf.Min(angle, 89f * Mathf.Deg2Rad)) / m_TanCurrent;
            return Mathf.LerpUnclamped(r, lens, FovStretch);
        }

        // Inverso da lente (busca binária; LensRadius cresce com r)
        float UnlensRadius(float r)
        {
            float low = 0f, high = 50f;
            for (int i = 0; i < 40; i++)
            {
                float mid = (low + high) * 0.5f;
                if (LensRadius(mid) < r)
                    low = mid;
                else
                    high = mid;
            }

            return (low + high) * 0.5f;
        }

        // Ponta do cano na imagem, em fração a partir do canto superior esquerdo
        public Vector2 ActiveMuzzleUv { get; private set; }

        Vector2 MuzzleUv(string key, Frames frames, WeaponDefinition definition)
        {
            Vector2 uv = definition.SpriteMuzzle;
            if (!frames.Imported && !definition.OverrideSpriteMuzzle &&
                WeaponSpritePainter.MuzzlePoint(key, WeaponSpritePainter.IdlePose(), out float mx, out float my))
                uv = new Vector2(mx / WeaponSpritePainter.Width, my / WeaponSpritePainter.Height);
            ActiveMuzzleUv = uv;
            return uv;
        }

        // Põe o cano 3D (invisível) no ponto do mundo atrás da ponta do cano desenhada, apontado para o que está no
        // centro da tela: o tiro sai de onde a arma aparece. Devolve a ponta na tela (pixels)
        Vector2 AlignMuzzle(Vector2 uv, Side side, Transform muzzle)
        {
            Vector3 local = ToCamera(side.Layout, new Vector2(uv.x - 1f, 1f - uv.y), side.Left);
            // Em fração da tela, não em pixels: a câmera da arma e a do jogador podem ter tamanhos diferentes (a do
            // jogador renderizando numa textura, como na gravação do trailer)
            Vector3 viewport = WeaponCamera.WorldToViewportPoint(side.Quad.TransformPoint(local));
            var screen = new Vector3(viewport.x * Screen.width, viewport.y * Screen.height, viewport.z);
            Camera camera = PlayerCamera;
            if (!muzzle || !camera)
                return screen;

            Ray ray = camera.ViewportPointToRay(new Vector3(viewport.x, viewport.y, 0f));
            Vector3 origin = ray.GetPoint(MuzzleDistance);
            Ray center = camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            Vector3 target = Physics.Raycast(center, out RaycastHit hit, 300f, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore)
                ? hit.point
                : center.GetPoint(300f);
            muzzle.SetPositionAndRotation(origin, Quaternion.LookRotation(target - origin));
            return screen;
        }

        // Para o ajuste: quanto o deslocamento da ficha muda por pixel de tela arrastado (a lente não entra na conta)
        public float OffsetPerPixel => 1f / Mathf.Max(1f, Screen.height);

        // Para o ajuste: o ponto da tela (pixels) cai em que lugar da imagem da direita? (fração a partir do canto
        // superior esquerdo; falso fora dela)
        public bool ScreenToUv(Vector2 screen, out Vector2 uv)
        {
            uv = default;
            if (m_Right == null || !m_Right.Renderer.enabled)
                return false;
            float half = Mathf.Max(1f, Screen.height * 0.5f);
            var q = new Vector2((screen.x - Screen.width * 0.5f) / half, (screen.y - half) / half);
            float r = q.magnitude;
            if (r > 1e-5f)
                q *= UnlensRadius(r) / r;

            // Raio da câmera virtual até o plano do quad
            Matrix4x4 inverse = m_Layout.inverse;
            Vector3 origin = inverse.MultiplyPoint3x4(Vector3.zero);
            Vector3 direction = inverse.MultiplyVector(new Vector3(q.x * m_TanRef, q.y * m_TanRef, 1f));
            if (Mathf.Abs(direction.z) < 1e-6f)
                return false;
            float t = -origin.z / direction.z;
            if (t <= 0f)
                return false;
            Vector3 local = origin + direction * t;
            uv = new Vector2(local.x + 1f, 1f - local.y);
            return uv.x >= 0f && uv.x <= 1f && uv.y >= 0f && uv.y <= 1f;
        }

        // Arte importada sem quadros próprios: coice (recua para o canto) e recarga (abaixa e volta), em fração da
        // altura do sprite. Um quadro de tiro só (a mesma pose com o clarão) ainda recua; uma animação de tiro com
        // vários quadros traz o próprio movimento
        Vector2 ImportedMotion(Frames frames, IcaroWeapon icaro, Side side)
        {
            if (!frames.Imported)
                return Vector2.zero;
            if (icaro && icaro.IsReloading && frames.Reload.Length == 0)
                return new Vector2(0f, -Mathf.Sin(icaro.ReloadProgress * Mathf.PI) * 0.35f);
            // Coice de cada lado no próprio tiro (recua para o canto)
            if (frames.Fire.Length > 1 || !icaro)
                return Vector2.zero;
            float kick = Recoil(side, icaro.Definition).y;
            return new Vector2(kick, -kick * 0.8f);
        }

        // Coice de um lado agora: (giro em graus, recuo em fração da altura do sprite). Sobe rápido de onde estava até
        // o máximo do tiro (RecoilAttack) e volta desacelerando até parar no fim do RecoilTime
        static Vector2 Recoil(Side side, WeaponDefinition definition)
        {
            if (side.FireTime < 0f || !definition)
                return Vector2.zero;
            float t = Time.time - side.FireTime;
            float total = Mathf.Max(0.01f, definition.RecoilTime);
            if (t >= total)
                return Vector2.zero;
            var peak = new Vector2(side.ShotAngle, definition.RecoilKick);
            float attack = total * definition.RecoilAttack;
            if (t < attack)
                return Vector2.Lerp(side.RecoilFrom, peak, Mathf.SmoothStep(0f, 1f, t / attack));
            float u = (t - attack) / Mathf.Max(0.001f, total - attack);
            return peak * ((1f - u) * (1f - u));
        }

        static string KeyOf(WeaponController weapon)
        {
            var icaro = weapon ? weapon.GetComponent<IcaroWeapon>() : null;
            if (!icaro || !icaro.Definition)
                return null;
            string name = icaro.Definition.name;
            string key = name.StartsWith("Arma_") ? name.Substring(5) : name;
            return Array.IndexOf(WeaponSpritePainter.Keys, key) >= 0 ? key : null;
        }

        // Esconde o modelo e o clarão 3D do Microgame (o sprite já está pronto)
        void Hide3D(WeaponController weapon)
        {
            if (!m_Hidden.Add(weapon))
                return;
            if (weapon.WeaponRoot)
            {
                foreach (Renderer renderer in weapon.WeaponRoot.GetComponentsInChildren<Renderer>(true))
                    renderer.enabled = false;
            }

            weapon.MuzzleFlashPrefab = null;
        }

        // Primeira vez que a arma aparece: escuta os tiros e manda desenhar os quadros
        void Prepare(WeaponController weapon, string key)
        {
            if (!m_Prepared.Add(weapon))
                return;
            var icaro = weapon.GetComponent<IcaroWeapon>();
            weapon.OnShootProcessed += () => OnShot(weapon, icaro);

            if (m_Frames.ContainsKey(key))
                return;
            var frames = new Frames();
            m_Frames[key] = frames;

            // Arte pronta na pasta da arma tem prioridade sobre o desenho em código
            var imported = Resources.Load<Texture2D>($"Armas/{key}/parada");
            if (imported)
            {
                frames.Imported = true;
                frames.Idle = imported;
                frames.Fire = LoadSequence(key, "tiro");
                frames.Reload = LoadSequence(key, "recarga");
                foreach (Texture2D texture in new[] { frames.Idle }.Concat(frames.Fire).Concat(frames.Reload))
                    texture.filterMode = FilterMode.Point;
                return;
            }

            Queue(key, WeaponSpritePainter.IdlePose(), "parada", t => frames.Idle = t);
            for (int i = 0; i < 2; i++)
            {
                int frame = i;
                Queue(key, WeaponSpritePainter.FirePose(frame), "tiro", t => frames.Fire[frame] = t);
            }

            for (int i = 0; i < WeaponSpritePainter.ReloadFrames; i++)
            {
                int frame = i;
                WeaponPose pose = WeaponSpritePainter.ReloadPose(key, (i + 0.5f) / WeaponSpritePainter.ReloadFrames);
                Queue(key, pose, "recarga", t => frames.Reload[frame] = t);
            }

            if (key == "Liberdade")
            {
                for (int i = 0; i < 2; i++)
                {
                    int frame = i;
                    Queue(key, WeaponSpritePainter.FirePose(frame, true), "tiro2", t => frames.FireAlt[frame] = t);
                }
            }

            if (key == "Titan")
            {
                Queue(key, new WeaponPose { Heat = 1f }, "quente", t => frames.HotIdle = t);
                for (int i = 0; i < 2; i++)
                {
                    int frame = i;
                    Queue(key, WeaponSpritePainter.FirePose(frame, false, 1f), "quente", t => frames.HotFire[frame] = t);
                }
            }
        }

        // Quadros importados em sequência: <nome>_1, <nome>_2... até faltar um
        static Texture2D[] LoadSequence(string key, string name)
        {
            var frames = new List<Texture2D>();
            for (int i = 1; i <= 64; i++)
            {
                var frame = Resources.Load<Texture2D>($"Armas/{key}/{name}_{i}");
                if (!frame)
                    break;
                frames.Add(frame);
            }

            return frames.ToArray();
        }

        // Desenha numa thread separada; a textura é criada no Update
        void Queue(string key, WeaponPose pose, string label, Action<Texture2D> assign) =>
            Task.Run(() => m_Done.Enqueue(new Painted
            {
                Canvas = WeaponSpritePainter.Paint(key, pose), Name = $"Arma_{key}_{label}", Assign = assign,
            }));

        void OnShot(WeaponController weapon, IcaroWeapon icaro)
        {
            if (weapon != m_Active || m_Right == null)
                return;
            bool left = icaro && icaro.Definition && icaro.Definition.Akimbo && icaro.LastShotSecond;
            Side side = left ? m_Left : m_Right;
            WeaponDefinition definition = icaro ? icaro.Definition : null;
            side.RecoilFrom = Recoil(side, definition);
            side.ShotAngle = definition
                ? definition.RecoilAngle + UnityEngine.Random.Range(-1f, 1f) * definition.RecoilAngleRandom
                : 0f;
            side.FireTime = Time.time;
            m_LastShotTime = Time.time;
            side.Alt = m_Shots++ % 2 == 1;
            if (!(icaro && icaro.Definition && icaro.Definition.Suppressed))
                m_FlashTime = Time.time;
            m_Heat = Mathf.Min(1f, m_Heat + 0.08f);
        }

        // Cor da arma: tom da luz ambiente (só a matiz, com o piso de brilho), mais a cor das luzes pontuais por perto
        // (suavizada, sem saltos ao passar por elas) e o clarão do disparo
        Color AmbientColor(Vector3 eye)
        {
            WeaponLightSettings settings = WeaponLightSettings.Current;
            Color ambient = RenderSettings.ambientMode == AmbientMode.Trilight
                ? (RenderSettings.ambientSkyColor + RenderSettings.ambientEquatorColor) * 0.5f
                : RenderSettings.ambientLight;
            float peak = Mathf.Max(ambient.maxColorComponent, 0.001f);
            var hue = new Color(ambient.r / peak, ambient.g / peak, ambient.b / peak);
            float bright = Mathf.Clamp(ambient.grayscale * 2.5f, settings.MinBrightness, 1f);
            Color color = Color.Lerp(Color.white, hue, settings.AmbientTint) * Mathf.Lerp(1f, bright, settings.AmbientTint);

            Color glow = Color.black;
            if (settings.NearbyLights > 0f)
            {
                if (Time.time >= m_LightsRefresh)
                {
                    m_LightsRefresh = Time.time + 1.5f;
                    m_Lights.Clear();
                    foreach (Light light in FindObjectsByType<Light>(FindObjectsSortMode.None))
                    {
                        if (light.type == LightType.Point || light.type == LightType.Spot)
                            m_Lights.Add(light);
                    }
                }

                foreach (Light light in m_Lights)
                {
                    if (!light || !light.isActiveAndEnabled || light.intensity <= 0f)
                        continue;
                    float distance = Vector3.Distance(eye, light.transform.position);
                    if (distance >= light.range)
                        continue;
                    float falloff = 1f - distance / light.range;
                    glow += light.color * (falloff * falloff * Mathf.Clamp01(light.intensity));
                }
            }

            m_Glow = Color.Lerp(m_Glow, glow * settings.NearbyLights, Time.deltaTime * settings.NearbySmoothing);
            color += m_Glow;
            float flash = settings.ShotFlash *
                          Mathf.Clamp01(1f - (Time.time - m_FlashTime) / Mathf.Max(0.01f, settings.ShotFlashTime));
            color = Color.Lerp(color, settings.ShotFlashColor * 1.3f, flash);
            color.r = Mathf.Min(color.r, 1.6f);
            color.g = Mathf.Min(color.g, 1.6f);
            color.b = Mathf.Min(color.b, 1.6f);
            color.a = 1f;
            return color;
        }

        Texture2D FrameFor(Frames frames, IcaroWeapon icaro, Side side)
        {
            int reloadCount = frames.Reload.Length;
            if (icaro && icaro.IsReloading && reloadCount > 0)
            {
                int index = Mathf.Clamp(Mathf.FloorToInt(icaro.ReloadProgress * reloadCount), 0, reloadCount - 1);
                return frames.Reload[index] ? frames.Reload[index] : frames.Idle;
            }

            bool hot = m_Heat > k_HotHeat;
            float sinceShot = Time.time - side.FireTime;
            int fireCount = frames.Fire.Length;
            float hold = icaro && icaro.Definition ? icaro.Definition.FireHoldTime : 0f;
            float frameTime = hold > 0f ? hold / Mathf.Max(1, fireCount) : FireFrameTime;
            if (fireCount > 0 && side.FireTime >= 0f && sinceShot < frameTime * fireCount)
            {
                int frame = Mathf.Min(fireCount - 1, Mathf.FloorToInt(sinceShot / frameTime));
                Texture2D fire = frame < 2 && hot && frames.HotFire[frame] ? frames.HotFire[frame]
                    : frame < 2 && side.Alt && frames.FireAlt[frame] ? frames.FireAlt[frame]
                    : frames.Fire[frame];
                if (fire)
                    return fire;
            }

            return hot && frames.HotIdle ? frames.HotIdle : frames.Idle;
        }

        // Balanço ao andar, atraso ao virar a câmera e subida ao trocar de arma, em fração da altura do sprite
        Vector2 Motion()
        {
            float dt = Time.deltaTime;
            float speed = 0f;
            bool sprinting = false;
            bool sliding = false;
            if (m_Controller && m_Controller.IsGrounded)
            {
                Vector3 velocity = m_Controller.CharacterVelocity;
                velocity.y = 0f;
                float ratio = velocity.magnitude / Mathf.Max(1f, m_Controller.MaxSpeedOnGround);
                speed = Mathf.Clamp(ratio, 0f, 1.5f);
                // Correndo: acima da velocidade de andar, em pé e sem deslizar
                if (!m_Slide && PlayerStats.Instance)
                    m_Slide = PlayerStats.Instance.GetComponent<PlayerSlide>();
                sliding = m_Slide && m_Slide.IsSliding;
                sprinting = ratio > 1.1f && !m_Controller.IsCrouching && !sliding;
                // deslizando o corpo não dá passos: sem o balanço de andar
                if (sliding)
                    speed = 0f;
            }

            // Atirando (pedido do usuário em 2026-11-14): correndo, a arma sobe para a pose parada antes do tiro e
            // volta a correr um pouco depois do último tiro; deslizando, o primeiro tiro a levanta e ela fica em cima
            // até o deslize acabar. O WeaponReadyGate segura o tiro até PoseAway chegar perto de 0.
            bool firing = FireHeld || Time.time - m_LastShotTime < M.FireSprintHold;
            if (!sliding)
                m_SlideRaised = false;
            else if (FireHeld)
                m_SlideRaised = true;
            bool sprintPose = sprinting && !firing;
            bool slidePose = sliding && !m_SlideRaised;

            // Pose de correr (pedido do usuário em 2026-11-14: a arma ficava parada e engessada)
            m_SprintBlend = Mathf.MoveTowards(m_SprintBlend, sprintPose ? 1f : 0f,
                dt * ((firing || m_SlideRaised) && !sprintPose ? M.FireRaiseSpeed : M.SprintBlendSpeed));
            float sprint = Mathf.SmoothStep(0f, 1f, m_SprintBlend);
            // Pose de deslizar (pedido do usuário em 2026-11-14: a arma ficava parada como no ar)
            m_SlideBlend = Mathf.MoveTowards(m_SlideBlend, slidePose ? 1f : 0f,
                dt * (m_SlideRaised ? M.FireRaiseSpeed : M.SlideBlendSpeed));
            float slide = Mathf.SmoothStep(0f, 1f, m_SlideBlend);
            PoseAway = Mathf.Max(m_SprintBlend, m_SlideBlend);
            m_MotionScale = Mathf.Lerp(Mathf.Lerp(1f, M.SprintScale, sprint), M.SlideScale, slide);
            float shake = 0f, shakeY = 0f;
            if (slide > 0f && m_Slide)
            {
                float run = m_Controller.MaxSpeedOnGround * m_Controller.SprintSpeedModifier;
                float amount = M.SlideShake * slide * Mathf.Clamp01(m_Slide.SlideSpeed / Mathf.Max(1f, run));
                float tt = Time.time * 38f;
                shake = (Mathf.PerlinNoise(tt, 0.3f) - 0.5f) * 2f * amount;
                shakeY = (Mathf.PerlinNoise(0.7f, tt) - 0.5f) * 2f * amount;
            }

            m_BobPhase += dt * 9f * speed;
            float bob = M.BobAmount * speed * Mathf.Lerp(1f, M.SprintBobMultiplier, sprint);
            float bobX = Mathf.Sin(m_BobPhase) * bob;
            float bobY = -Mathf.Abs(Mathf.Cos(m_BobPhase)) * bob * 0.75f;
            // andando volta ao balanço de antes (pedido do usuário em 2026-11-14); o giro só correndo
            float bobRoll = Mathf.Sin(m_BobPhase) * M.BobRoll * speed * sprint;
            m_SprintAmount = sprint * (1f - slide) * (1f - m_GuardBlend);
            m_SharedBob = new Vector2(bobX, bobY) / WeaponSpritePainter.Height;
            m_SharedBobRoll = bobRoll;
            m_BobSize = bob;

            if (m_Controller && dt > 0f)
            {
                float yaw = m_Controller.transform.eulerAngles.y;
                float pitch = m_Controller.PlayerCamera ? m_Controller.PlayerCamera.transform.localEulerAngles.x : 0f;
                float dyaw = Mathf.DeltaAngle(m_LastYaw, yaw), dpitch = Mathf.DeltaAngle(m_LastPitch, pitch);
                m_LastYaw = yaw;
                m_LastPitch = pitch;
                var target = new Vector2(Mathf.Clamp(-dyaw * M.SwayPerDegree, -M.SwayMax.x, M.SwayMax.x),
                    Mathf.Clamp(dpitch * M.SwayPerDegree, -M.SwayMax.y, M.SwayMax.y));
                m_Sway = Vector2.Lerp(m_Sway, target, 1f - Mathf.Exp(-dt * M.SwaySmoothing));
            }

            // virando para a direita a arma fica para trás (à esquerda) e tomba um pouco para o lado da curva
            m_GuardBlend = Mathf.MoveTowards(m_GuardBlend, Guarded ? 1f : 0f, dt / Mathf.Max(0.01f, M.GuardTime));
            float guard = Mathf.SmoothStep(0f, 1f, m_GuardBlend);
            m_MotionScale = Mathf.Lerp(m_MotionScale, M.GuardScale, guard);
            m_MotionRoll = Mathf.Lerp(Mathf.Lerp(sprint * M.SprintRoll, M.SlideRoll, slide), M.GuardRoll, guard) +
                           bobRoll - m_Sway.x * M.SwayRoll;
            var motion = new Vector2(bobX + m_Sway.x + shake, bobY + m_Sway.y + shakeY) / WeaponSpritePainter.Height;
            motion.y -= Mathf.Lerp(Mathf.Lerp(sprint * M.SprintDrop, M.SlideDrop, slide), M.GuardDrop, guard);

            motion.y += JumpMotion(dt);

            float raise = Mathf.Clamp01((Time.time - m_RaiseStart) / Mathf.Max(0.01f, M.RaiseTime));
            motion.y -= (1f - raise) * (1f - raise);
            return motion;
        }

        // Correndo com duas armas (pedido do usuário em 2026-12-10, ao estilo dos akimbos dos Call of Duty recentes):
        // os canos apontam para cima e cada arma vai para fora e volta (o movimento principal) num arco de pêndulo: o
        // sobe e desce e o giro saem da mesma posição de lado (sobe nas pontas, desce no meio, o cano tomba para dentro
        // na ponta de fora), então os três andam sempre juntos (antes o oito de sobe e desce não casava com o vai e
        // vem); a esquerda vai em tempo oposto (AkimboPhaseOffset). Devolve o que
        // somar à posição do lado (x, y em fração da altura), o giro no plano da arma (z, desfaz o giro e o balanço
        // comuns de correr) e o giro na tela (w, graus); o lado esquerdo é espelhado depois.
        Vector4 AkimboSprint(bool left)
        {
            float k = m_SprintAmount;
            if (k <= 0.001f)
                return Vector4.zero;
            float phase = m_BobPhase + (left ? M.AkimboPhaseOffset * Mathf.Deg2Rad : 0f);
            float unit = m_BobSize / WeaponSpritePainter.Height;
            // s: posição no arco, de -1 (ponta de dentro) a 1 (ponta de fora). Só para fora do lugar (x positivo): para
            // dentro abriria vão na borda da tela
            float s = Mathf.Cos(phase);
            var own = new Vector2((1f + s) * M.AkimboSwingSide, (2f * s * s - 1f) * M.AkimboSwing) * unit;
            Vector2 offset = (own - m_SharedBob) * k + new Vector2(0f, (M.SprintDrop - M.AkimboSprintDrop) * k);
            float plane = -(M.SprintRoll + m_SharedBobRoll) * k;
            float screen = (M.AkimboSprintRoll + s * M.AkimboSwingRoll) * k;
            return new Vector4(offset.x, offset.y, plane, screen);
        }

        // Pulo e pouso (pedido do usuário em 2026-11-14): ao pular a arma leva um impulso para cima, no ar fica um
        // pouco mais alta (AirLift) e ao pousar leva um impulso para baixo pela velocidade da queda; uma mola amortecida
        // a traz de volta. Sair de uma beira sem pular só leva ao AirLift.
        float JumpMotion(float dt)
        {
            if (!m_Controller || dt <= 0f)
                return m_JumpOffset;
            dt = Mathf.Min(dt, 0.05f);

            bool grounded = m_Controller.IsGrounded;
            float vy = m_Controller.CharacterVelocity.y;
            if (m_WasGrounded && !grounded && vy > 1f)
                m_JumpVelocity += M.JumpKick;
            else if (!m_WasGrounded && grounded)
                m_JumpVelocity -= Mathf.Min(M.LandDipMax, m_FallSpeed * M.LandDip);
            m_FallSpeed = grounded ? 0f : Mathf.Max(m_FallSpeed, -vy);
            m_WasGrounded = grounded;

            float target = grounded ? 0f : M.AirLift;
            m_JumpVelocity += (M.JumpSpring * (target - m_JumpOffset) - M.JumpDamping * m_JumpVelocity) * dt;
            m_JumpOffset += m_JumpVelocity * dt;
            return m_JumpOffset;
        }
    }
}
