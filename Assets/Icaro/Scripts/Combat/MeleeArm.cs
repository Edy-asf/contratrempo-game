using System;
using System.Collections;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

namespace Icaro
{
    // Braço do soco na tela (PlayerMelee; pedido do usuário em 2026-12-08, movimento no espírito do soco/parry do
    // ULTRAKILL). Um desenho só, o soco esticado (Resources/Maos/soco_estendido.png, tela inteira 16:9 como as armas;
    // sem ele, um braço provisório desenhado aqui), e o movimento todo simulado por código mexendo na posição, no giro e
    // na escala em volta do ombro: a arma desce rápido, o braço entra de baixo à esquerda até a pose armada (punho
    // recolhido, perto da câmera e maior), dá a estocada até a pose do desenho passando um pouco do ponto e esticando na
    // direção do soco (o acerto sai no fim dela), segura assentando e recolhe para fora da tela. Tempos e poses no
    // MeleeSettings. Tempo do jogador (Time.deltaTime: a congelada do parry também segura o braço).
    [DefaultExecutionOrder(200)]
    public class MeleeArm : MonoBehaviour
    {
        public const string ArtPath = "Maos/soco_estendido";
        const float k_Depth = 0.38f; // um pouco mais perto que a mão das habilidades: desenha na frente dela

        static MeleeSettings S => MeleeSettings.Current;

        // No meio de um soco
        public bool Busy { get; private set; }

        PlayerCharacterController m_Controller;
        PlayerWeaponsManager m_Weapons;
        Transform m_Quad;
        Mesh m_Mesh;
        MeshRenderer m_Renderer;
        Material m_Material;
        Texture2D m_Texture;
        readonly Vector3[] m_Vertices = new Vector3[4];
        float m_Width, m_Height;
        Coroutine m_Routine;

        // Pose animada: deslocamento (fração da altura da tela), giro (graus), escala, esticamento na direção do soco
        // e tranco do acerto
        Vector2 m_Offset;
        float m_Angle, m_Scale = 1f, m_Stretch, m_Shake;
        bool m_Visible, m_Previewing;

        Camera WeaponCamera => m_Weapons && m_Weapons.WeaponCamera ? m_Weapons.WeaponCamera
            : m_Controller ? m_Controller.PlayerCamera : Camera.main;

        void Awake()
        {
            m_Controller = GetComponent<PlayerCharacterController>();
            m_Weapons = GetComponent<PlayerWeaponsManager>();
        }

        void OnDisable() => Cancel();

        void OnDestroy()
        {
            WeaponSpriteHUD.Raise(this);
            if (m_Quad)
                Destroy(m_Quad.gameObject);
            if (m_Material)
                Destroy(m_Material);
        }

        // ---------- gesto ----------

        // Dá o soco; 'strike' é chamado no fim da estocada (o momento do acerto). Falso se não puder desenhar.
        public bool Punch(Action strike)
        {
            if (!EnsureQuad())
                return false;
            EndPreview();
            if (m_Routine != null)
                StopCoroutine(m_Routine);
            m_Routine = StartCoroutine(RunPunch(strike));
            return true;
        }

        // Tranco do braço ao acertar (soco num inimigo ou parry)
        public void Impact(float strength = 1f) => m_Shake = Mathf.Max(m_Shake, strength);

        // Some na hora (uma habilidade tomou a mão, morte, troca de cena)
        public void Cancel()
        {
            if (m_Routine != null)
                StopCoroutine(m_Routine);
            m_Routine = null;
            Busy = false;
            m_Visible = false;
            m_Shake = 0f;
            if (m_Renderer)
                m_Renderer.enabled = false;
            WeaponSpriteHUD.Raise(this);
        }

        IEnumerator RunPunch(Action strike)
        {
            MeleeSettings s = S;
            Busy = true;
            m_Visible = true;
            m_Shake = 0f;
            m_Stretch = 0f;
            WeaponSpriteHUD.Lower(this, s.WeaponLowerTime, s.WeaponRaiseTime);

            // Entrada: sobe de fora da tela até a pose armada, chegando rápido e freando
            float time = Mathf.Max(0.01f, s.WindupTime);
            for (float t = 0f; t < time; t += Time.deltaTime)
            {
                float e = EaseOut(t / time);
                SetPose(Vector2.Lerp(s.EnterFrom, s.CockOffset, e), Mathf.Lerp(s.EnterAngle, s.CockAngle, e),
                    Mathf.Lerp(s.EnterScale, s.CockScale, e));
                yield return null;
            }

            SetPose(s.CockOffset, s.CockAngle, s.CockScale);
            for (float t = 0f; t < s.CockHold; t += Time.deltaTime)
                yield return null;

            // Estocada: sai disparada e freia no fim, passando um pouco do desenho (encolhe, indo para longe); estica
            // na direção do soco no meio do caminho, quando está mais rápida
            time = Mathf.Max(0.01f, s.ThrustTime);
            for (float t = 0f; t < time; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / time);
                float e = 1f - (1f - u) * (1f - u);
                SetPose(Vector2.Lerp(s.CockOffset, s.ThrustOffset, e), Mathf.Lerp(s.CockAngle, 0f, e),
                    Mathf.Lerp(s.CockScale, s.ThrustScale, e));
                m_Stretch = s.ThrustStretch * Mathf.Sin(u * Mathf.PI) * (1f - u * 0.5f);
                yield return null;
            }

            SetPose(s.ThrustOffset, 0f, s.ThrustScale);
            m_Stretch = 0f;
            strike?.Invoke();

            // Segura esticado, voltando para a pose do desenho e assentando
            time = s.HoldTime;
            for (float t = 0f; t < time; t += Time.deltaTime)
            {
                float e = EaseOutBack(t / time, 1.6f);
                SetPose(Vector2.LerpUnclamped(s.ThrustOffset, Vector2.zero, e), 0f,
                    Mathf.LerpUnclamped(s.ThrustScale, 1f, e));
                yield return null;
            }

            // Recolhe para fora da tela, acelerando (o peso do braço puxa para baixo)
            Vector2 from = m_Offset;
            float fromScale = m_Scale, fromAngle = m_Angle;
            time = Mathf.Max(0.02f, s.RetractTime);
            for (float t = 0f; t < time; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / time);
                float side = u * u * (3f - 2f * u);
                float down = u * u;
                SetPose(new Vector2(Mathf.Lerp(from.x, s.ExitTo.x, side), Mathf.Lerp(from.y, s.ExitTo.y, down)),
                    Mathf.Lerp(fromAngle, s.ExitAngle, side), Mathf.Lerp(fromScale, s.ExitScale, side));
                yield return null;
            }

            m_Visible = false;
            Busy = false;
            m_Routine = null;
            WeaponSpriteHUD.Raise(this);
        }

        void SetPose(Vector2 offset, float angle, float scale)
        {
            m_Offset = offset;
            m_Angle = angle;
            m_Scale = scale;
        }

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

        // ---------- prévia do ajuste (MeleeSettings.Preview) ----------

        void UpdatePreview()
        {
            bool want = S.Preview && !Busy && isActiveAndEnabled;
            if (want && !m_Previewing && EnsureQuad())
            {
                m_Previewing = true;
                WeaponSpriteHUD.Lower(this, S.WeaponLowerTime, S.WeaponRaiseTime);
            }
            else if (!want && m_Previewing)
                EndPreview();

            if (!m_Previewing)
                return;
            m_Visible = true;
            m_Stretch = 0f;
            if (S.PreviewPose == MeleePose.Armado)
                SetPose(S.CockOffset, S.CockAngle, S.CockScale);
            else
                SetPose(Vector2.zero, 0f, 1f);
        }

        void EndPreview()
        {
            if (!m_Previewing)
                return;
            m_Previewing = false;
            if (!Busy)
            {
                m_Visible = false;
                WeaponSpriteHUD.Raise(this);
            }
        }

        // ---------- desenho na tela ----------

        void LateUpdate()
        {
            UpdatePreview();
            if (!m_Quad)
                return;
            m_Renderer.enabled = m_Visible;
            if (!m_Visible)
                return;
            m_Shake = Mathf.MoveTowards(m_Shake, 0f, Time.deltaTime * 8f);
            Layout();
            Color tint = WeaponSpriteHUD.CurrentTint;
            float peak = Mathf.Max(tint.r, Mathf.Max(tint.g, tint.b));
            if (peak > 0.92f)
                tint = new Color(tint.r * 0.92f / peak, tint.g * 0.92f / peak, tint.b * 0.92f / peak, tint.a);
            m_Material.SetColor("_BaseColor", tint);
        }

        // Quad preso à câmera de armas: a imagem centrada embaixo, com a altura da ficha, girando em volta do ombro
        void Layout()
        {
            Camera camera = WeaponCamera;
            if (!camera || !m_Texture)
                return;
            MeleeSettings s = S;
            float screen = 2f * k_Depth * Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float height = screen * s.Height;
            float width = height * m_Texture.width / Mathf.Max(1f, m_Texture.height);
            m_Width = width;
            m_Height = height;
            RebuildMesh();

            Vector2 min = new Vector2(-width * 0.5f, -screen * 0.5f) + s.Offset * screen;
            Vector2 pivot = min + new Vector2(s.Pivot.x * width, s.Pivot.y * height);
            float t = Time.unscaledTime;
            Vector2 shake = new Vector2(Mathf.PerlinNoise(t * 47f, 0.3f) - 0.5f, Mathf.PerlinNoise(0.9f, t * 43f) - 0.5f) *
                            (2f * s.ImpactShake * Mathf.Clamp01(m_Shake));
            Vector2 offset = (m_Offset + shake) * screen;
            m_Quad.localPosition = new Vector3(pivot.x + offset.x, pivot.y + offset.y, k_Depth);
            m_Quad.localRotation = Quaternion.Euler(0f, 0f, m_Angle);
            m_Quad.localScale = Vector3.one * m_Scale;
        }

        // Quatro cantos em volta do ombro; o esticamento puxa ao longo da linha do ombro até o punho (o centro da imagem)
        void RebuildMesh()
        {
            MeleeSettings s = S;
            float x0 = -s.Pivot.x * m_Width, x1 = (1f - s.Pivot.x) * m_Width;
            float y0 = -s.Pivot.y * m_Height, y1 = (1f - s.Pivot.y) * m_Height;
            m_Vertices[0] = new Vector3(x0, y0, 0f);
            m_Vertices[1] = new Vector3(x1, y0, 0f);
            m_Vertices[2] = new Vector3(x0, y1, 0f);
            m_Vertices[3] = new Vector3(x1, y1, 0f);
            if (m_Stretch > 0.0001f)
            {
                Vector3 axis = new Vector3((0.5f - s.Pivot.x) * m_Width, (0.5f - s.Pivot.y) * m_Height, 0f).normalized;
                for (int i = 0; i < 4; i++)
                    m_Vertices[i] += axis * (Vector3.Dot(m_Vertices[i], axis) * m_Stretch);
            }

            m_Mesh.vertices = m_Vertices;
            m_Mesh.RecalculateBounds();
        }

        bool EnsureQuad()
        {
            if (m_Quad)
                return true;
            Camera camera = WeaponCamera;
            if (!camera)
                return false;
            int layer = m_Weapons && m_Weapons.FpsWeaponLayer.value != 0
                ? Mathf.RoundToInt(Mathf.Log(m_Weapons.FpsWeaponLayer.value, 2))
                : camera.gameObject.layer;

            m_Texture = Resources.Load<Texture2D>(ArtPath);
            if (!m_Texture)
                m_Texture = PlaceholderArm();

            var go = new GameObject("Braco_Soco", typeof(MeshFilter), typeof(MeshRenderer)) { layer = layer };
            go.transform.SetParent(camera.transform, false);
            m_Quad = go.transform;
            m_Mesh = new Mesh { name = "Braco_Soco" };
            m_Mesh.vertices = new Vector3[4];
            m_Mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            m_Mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            m_Mesh.triangles = new[] { 0, 2, 3, 0, 3, 1 };
            go.GetComponent<MeshFilter>().sharedMesh = m_Mesh;
            m_Renderer = go.GetComponent<MeshRenderer>();
            m_Renderer.shadowCastingMode = ShadowCastingMode.Off;
            m_Renderer.receiveShadows = false;
            m_Renderer.lightProbeUsage = LightProbeUsage.Off;
            m_Renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            m_Material = NewMaterial(m_Texture);
            m_Renderer.sharedMaterial = m_Material;
            m_Renderer.enabled = false;
            m_Width = -1f;
            return true;
        }

        // Transparente, sem luz nem sombra (a cor vem da luz do ambiente, como as armas)
        static Material NewMaterial(Texture texture)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (!shader)
                shader = Shader.Find("Sprites/Default");
            var material = new Material(shader) { name = "BracoSoco" };
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = 3210; // por cima dos efeitos (até 3110) e da mão das habilidades (3200)
            material.mainTexture = texture;
            return material;
        }

        // ---------- braço provisório (até a arte chegar) ----------

        // Antebraço e punho fechado de robô, brancos com contorno escuro e a junta ciano, vindo do canto de baixo à
        // esquerda até o punho no meio da tela (a mesma composição da arte)
        static Texture2D PlaceholderArm()
        {
            const int w = 384, h = 216;
            var pixels = new Color32[w * h];
            var outline = new Color32(14, 16, 22, 255);
            var light = new Color32(222, 226, 232, 255);
            var mid = new Color32(176, 182, 192, 255);
            var dark = new Color32(118, 124, 138, 255);
            var cyan = new Color32(90, 240, 255, 255);

            Vector2 fist = new Vector2(0.5f * w, 0.5f * h);
            float r = 0.11f * h;
            Vector2 shoulder = new Vector2(0.12f * w, -0.15f * h);
            Vector2 wrist = fist + (shoulder - fist).normalized * (r * 0.9f);
            float armRadius = Mathf.Lerp(0.16f * h, 0.62f * r, 0.5f);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float arm = Capsule(p, shoulder, wrist, armRadius);
                    float hand = RoundedBox(p - fist, r);
                    float d = Mathf.Min(arm, hand);
                    if (d > 2f)
                        continue;
                    Color32 c;
                    if (d > 0f)
                        c = outline;
                    else if (hand <= 0f)
                    {
                        // Nós dos dedos: faixas horizontais no punho, luz de cima
                        float v = (p.y - (fist.y - r)) / (2f * r);
                        bool knuckle = Mathf.Repeat(v * 4f, 1f) < 0.12f && v > 0.25f;
                        c = knuckle ? dark : v > 0.6f ? light : v > 0.3f ? mid : dark;
                    }
                    else
                    {
                        // Junta ciano no meio do antebraço
                        Vector2 joint = Vector2.Lerp(shoulder, wrist, 0.55f);
                        float j = (p - joint).magnitude;
                        if (j < armRadius * 0.35f)
                            c = j < armRadius * 0.22f ? cyan : outline;
                        else
                        {
                            float shade = Mathf.Clamp01(0.5f + Vector2.Dot(p - wrist, new Vector2(0.6f, 0.8f)) / (3f * armRadius));
                            c = shade > 0.62f ? light : shade > 0.35f ? mid : dark;
                        }
                    }

                    pixels[y * w + x] = c;
                }
            }

            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "BracoSocoProvisorio", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp,
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        static float Capsule(Vector2 p, Vector2 a, Vector2 b, float radius)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
            return (p - (a + ab * t)).magnitude - radius;
        }

        // Punho: caixa de cantos redondos um pouco mais larga que alta
        static float RoundedBox(Vector2 p, float r)
        {
            Vector2 half = new Vector2(r * 1.05f, r * 0.85f);
            float round = r * 0.35f;
            Vector2 q = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - half + Vector2.one * round;
            return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - round;
        }
    }
}
