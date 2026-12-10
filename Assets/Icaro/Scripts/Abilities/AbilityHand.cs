using System;
using System.Collections;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

namespace Icaro
{
    // Mão das habilidades (pedido do usuário em 2026-12-07): na Singularidade e no Canhão de Plasma a arma desce
    // rápido e a mão esquerda do ÍCARO-9 entra com a palma aberta voltada para a tela, como quem lança uma magia; uma
    // esfera de energia 3D carrega atrás da palma, mais larga que ela (PlasmaChargeVisual, na camada das armas) e, ao
    // soltar, a habilidade sai da palma, a mão dá o empurrão (ou o coice do Plasma), segura um instante e sai, e a arma
    // volta. O desenho é um só (Resources/Maos/palma.png, composição 16:9 de tela inteira como as armas; sem ele, uma
    // mão provisória desenhada aqui); o movimento é todo por código, com os tempos e as poses no AbilityHandSettings.
    // Adicionado pelo PlayerAbilities. Tempo do jogador (Time.deltaTime; o multiplicador do mundo não entra).
    [DefaultExecutionOrder(200)]
    public class AbilityHand : MonoBehaviour
    {
        public const string ArtPath = "Maos/palma";
        public const string DiscHoldPath = "Maos/disco_segurando";
        public const string DiscOpenPath = "Maos/disco_soltou";
        const float k_Depth = 0.4f;           // distância da mão até a câmera de armas
        const float k_LaunchDistance = 0.6f;  // a habilidade nasce a essa distância da câmera, na direção da palma

        public static AbilityHand Instance { get; private set; }

        // No meio de um gesto (a arma está abaixada; outra habilidade espera)
        public bool Busy { get; private set; }

        // Pegando o Disco de Caça na volta: não segura as outras habilidades (elas interrompem a pegada)
        public bool Catching { get; private set; }

        // Ocupada com um gesto que as outras habilidades precisam esperar
        public bool Blocking => Busy && !Catching;

        static AbilityHandSettings S => AbilityHandSettings.Current;

        PlayerCharacterController m_Controller;
        PlayerWeaponsManager m_Weapons;
        Transform m_Quad, m_OrbAnchor;
        Mesh m_Mesh;
        MeshRenderer m_Renderer;
        Material m_Material;
        Texture2D m_Texture, m_PalmArt, m_DiscHoldArt, m_DiscOpenArt;
        Vector2 m_PointUv;                // ponto do desenho atual de onde a habilidade sai (palma, disco)
        int m_Layer;
        float m_Width, m_Height, m_ScreenHeight;
        Vector2 m_Pivot = new Vector2(-1f, -1f);
        Vector3 m_PalmLocal;              // palma no espaço da câmera de armas

        // Pose animada: deslocamento (fração da altura da tela), giro (graus) e escala
        Vector2 m_Offset;
        float m_Angle, m_Scale = 1f;
        float m_Shake, m_Glow;
        bool m_Visible;

        Coroutine m_Routine;
        PlasmaChargeVisual m_Orb;
        bool m_Holding, m_ReleaseHold, m_KickHold;
        Action<Vector3> m_HoldRelease;

        Camera WeaponCamera => m_Weapons && m_Weapons.WeaponCamera ? m_Weapons.WeaponCamera
            : m_Controller ? m_Controller.PlayerCamera : Camera.main;

        Camera PlayerCamera => m_Controller && m_Controller.PlayerCamera ? m_Controller.PlayerCamera : Camera.main;

        void Awake()
        {
            Instance = this;
            m_Controller = GetComponent<PlayerCharacterController>();
            m_Weapons = GetComponent<PlayerWeaponsManager>();
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            WeaponSpriteHUD.Raise(this);
            if (m_Orb)
                m_Orb.End();
            if (m_PreviewOrb)
                m_PreviewOrb.End();
            if (m_Quad)
                Destroy(m_Quad.gameObject);
            if (m_OrbAnchor)
                Destroy(m_OrbAnchor.gameObject);
            if (m_Material)
                Destroy(m_Material);
        }

        // ---------- gestos ----------

        // Singularidade: entra, carrega a esfera por 'charge' segundos e solta ('release' recebe o ponto de onde a
        // habilidade sai); falso se a mão já estiver ocupada
        public bool Cast(float charge, Action<Vector3> release)
        {
            EndPreview();
            StopCatch();
            if (Busy || !EnsureQuad())
                return false;
            SetArt(HandArt.Palma);
            m_Routine = StartCoroutine(RunCast(charge, release));
            return true;
        }

        // Canhão de Plasma: entra e segura a carga até ReleaseHold (ou Cancel); devolve a esfera da carga, presa na
        // palma (null se a mão não puder: o Plasma usa a carga de sempre)
        public PlasmaChargeVisual BeginHold()
        {
            EndPreview();
            StopCatch();
            if (Busy || !EnsureQuad())
                return null;
            SetArt(HandArt.Palma);
            PlaceOrbAnchor();
            m_Orb = PlasmaChargeVisual.Begin(m_OrbAnchor, m_Layer, false, GatherScale);
            m_Holding = true;
            m_ReleaseHold = false;
            m_Routine = StartCoroutine(RunHold());
            return m_Orb;
        }

        // Carga do Plasma de 0 a 1: a mão treme e a palma acende mais
        public void SetHoldCharge(float fraction)
        {
            m_Glow = fraction;
            m_Shake = fraction >= 0.999f ? 1f : fraction * 0.4f;
        }

        // Solta o Plasma: 'release' recebe o ponto da palma; a mão dá o coice e sai
        public void ReleaseHold(Action<Vector3> release)
        {
            if (!m_Holding)
            {
                release?.Invoke(AbilityCombat.LaunchPoint());
                return;
            }

            m_HoldRelease = release;
            m_KickHold = true;
            m_ReleaseHold = true;
        }

        // Disco de Caça: a mão entra segurando o disco, puxa para trás e varre para a frente; no meio da varrida o desenho
        // troca para a mão aberta e o disco sai ('release' recebe o ponto do disco); falso sem os desenhos ou ocupada
        public bool Throw(Action<Vector3> release)
        {
            EndPreview();
            StopCatch();
            if (Busy || !EnsureQuad() || !m_DiscHoldArt || !m_DiscOpenArt)
                return false;
            m_Routine = StartCoroutine(RunThrow(release));
            return true;
        }

        // O disco está chegando de volta (CatchLead segundos antes): a mão aberta sobe para pegar
        public void PrepareCatch()
        {
            if (!S.DiscCatch || Busy || !m_DiscHoldArt || !m_DiscOpenArt || !EnsureQuad())
                return;
            EndPreview();
            Catching = true;
            m_Caught = false;
            m_Routine = StartCoroutine(RunCatch());
        }

        // O disco bateu na mão: ela fecha nele (troca para a mão segurando) com um tranco e sai
        public void Catch() => m_Caught = true;

        bool m_Caught;

        // Outra habilidade ou o tiro interrompem a pegada: some na hora, a arma volta
        void StopCatch()
        {
            if (!Catching)
                return;
            if (m_Routine != null)
                StopCoroutine(m_Routine);
            m_Routine = null;
            Catching = false;
            Busy = false;
            m_Visible = false;
            WeaponSpriteHUD.Raise(this);
        }

        void SetArt(HandArt art)
        {
            Texture2D texture = art == HandArt.DiscoSegurando ? m_DiscHoldArt
                : art == HandArt.DiscoSoltou ? m_DiscOpenArt : m_PalmArt;
            if (!texture)
                texture = m_PalmArt;
            m_PointUv = art == HandArt.DiscoSegurando ? S.DiscPoint : art == HandArt.DiscoSoltou ? S.OpenPoint : S.Palm;
            if (texture == m_Texture)
                return;
            m_Texture = texture;
            if (m_Material)
                m_Material.mainTexture = texture;
            m_Width = -1f; // tamanho do desenho pode mudar: refaz a malha
        }

        // Arremesso de frisbee: a mão aparece de baixo, mais para o centro e girada para a direita, e num movimento só sobe
        // deslizando e girando para a esquerda; o disco sai perto do fim da varrida e a mão aberta segue para a esquerda
        IEnumerator RunThrow(Action<Vector3> release)
        {
            AbilityHandSettings s = S;
            SetArt(HandArt.DiscoSegurando);
            Busy = true;
            WeaponSpriteHUD.Lower(this, s.WeaponLowerTime, s.WeaponRaiseTime);
            m_Visible = true;
            m_Glow = 0f;
            m_Shake = 0f;

            bool released = false;
            float time = Mathf.Max(0.02f, s.DiscSweepTime);
            for (float t = 0f; t < time || !released; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / time);
                // A subida chega antes (sai de baixo rápido e assenta); o deslize e o giro aceleram e freiam no fim
                float rise = 1f - Mathf.Pow(1f - Mathf.Clamp01(u * s.DiscRiseLead), 2f);
                float sweep = u * u * (3f - 2f * u);
                m_Offset = new Vector2(Mathf.Lerp(s.DiscStartOffset.x, s.DiscEndOffset.x, sweep),
                    Mathf.Lerp(s.DiscStartOffset.y, s.DiscEndOffset.y, rise));
                m_Angle = Mathf.Lerp(s.DiscStartAngle, s.DiscEndAngle, sweep);
                m_Scale = Mathf.Lerp(1f, s.DiscEndScale, sweep);
                if (!released && u >= s.DiscReleaseAt)
                {
                    released = true;
                    Vector3 point = LaunchPoint();
                    SetArt(HandArt.DiscoSoltou);
                    release?.Invoke(point);
                }

                yield return null;
            }

            yield return new WaitForSeconds(s.DiscFollowTime);

            yield return RunExit(s.DiscExitTime, s.DiscExitTo, s.DiscExitAngle);
        }

        IEnumerator RunCatch()
        {
            SetArt(HandArt.DiscoSoltou);
            yield return Rise(S.CatchRiseTime);
            // Espera o disco (no máximo um pouco além do previsto)
            for (float t = 0f; !m_Caught && t < S.CatchLead + 0.5f; t += Time.deltaTime)
                yield return null;

            if (m_Caught)
            {
                SetArt(HandArt.DiscoSegurando);
                const float kick = 0.07f;
                for (float t = 0f; t < kick; t += Time.deltaTime)
                {
                    float e = EaseOut(Mathf.Clamp01(t / kick));
                    m_Offset = Vector2.Lerp(Vector2.zero, S.CatchKickOffset, e);
                    m_Angle = Mathf.Lerp(0f, S.CatchKickAngle, e);
                    yield return null;
                }

                yield return new WaitForSeconds(S.CatchHoldTime);
            }

            Catching = false;
            yield return RunExit();
        }

        // Desiste do gesto (volta no tempo, fim da luta): a mão sai sem soltar nada
        public void Cancel()
        {
            if (!Busy)
                return;
            if (m_Routine != null)
                StopCoroutine(m_Routine);
            if (!isActiveAndEnabled)
            {
                // Desligando (morte, troca de cena): some na hora
                if (m_Orb)
                    m_Orb.End();
                m_Orb = null;
                m_Holding = false;
                m_HoldRelease = null;
                m_Visible = false;
                Busy = false;
                Catching = false;
                WeaponSpriteHUD.Raise(this);
                if (m_Renderer)
                    m_Renderer.enabled = false;
                return;
            }
            if (m_Orb)
                m_Orb.End();
            m_Orb = null;
            m_Holding = false;
            m_HoldRelease = null;
            m_Routine = StartCoroutine(RunExit());
        }

        // Ponto de onde a habilidade sai: na direção da palma na tela, a 0,6 m da câmera do jogador
        public Vector3 LaunchPoint()
        {
            Camera weapon = WeaponCamera, view = PlayerCamera;
            if (!m_Quad || !weapon || !view)
                return AbilityCombat.LaunchPoint();
            Vector3 viewport = weapon.WorldToViewportPoint(weapon.transform.TransformPoint(m_PalmLocal));
            return view.ViewportPointToRay(new Vector3(viewport.x, viewport.y, 0f)).GetPoint(k_LaunchDistance);
        }

        IEnumerator RunCast(float charge, Action<Vector3> release)
        {
            yield return Rise();

            // A esfera cresce na palma; a mão recua um pouco e treme quando enche
            PlaceOrbAnchor();
            m_Orb = PlasmaChargeVisual.Begin(m_OrbAnchor, m_Layer, true, GatherScale);
            for (float t = 0f; t < charge; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / charge);
                float grow = 1f - (1f - u) * (1f - u);
                if (m_Orb)
                    m_Orb.SetCharge(grow);
                m_Glow = grow;
                m_Shake = u * u;
                m_Scale = Mathf.Lerp(1f, S.ChargeScale, grow);
                yield return null;
            }

            if (m_Orb)
                m_Orb.End();
            m_Orb = null;
            m_Shake = 0f;
            release?.Invoke(LaunchPoint());
            yield return Push(false);
            yield return RunExit();
        }

        IEnumerator RunHold()
        {
            yield return Rise();
            while (!m_ReleaseHold)
                yield return null;
            m_Holding = false;
            if (m_Orb)
                m_Orb.End();
            m_Orb = null;
            m_Shake = 0f;
            Action<Vector3> release = m_HoldRelease;
            m_HoldRelease = null;
            release?.Invoke(LaunchPoint());
            yield return Push(m_KickHold);
            yield return RunExit();
        }

        // Arma desce rápido e a mão sobe de baixo, girando para o lugar e passando um pouco do ponto
        IEnumerator Rise() => Rise(S.RiseTime);

        IEnumerator Rise(float time)
        {
            Busy = true;
            WeaponSpriteHUD.Lower(this, S.WeaponLowerTime, S.WeaponRaiseTime);
            m_Visible = true;
            m_Glow = 0f;
            m_Shake = 0f;
            Vector2 from = S.RiseFrom;
            for (float t = 0f; t < time; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / time);
                float e = EaseOutBack(u, S.RiseOvershoot);
                m_Offset = Vector2.LerpUnclamped(from, Vector2.zero, e);
                m_Angle = Mathf.LerpUnclamped(S.RiseAngle, 0f, e);
                m_Scale = 1f;
                yield return null;
            }

            m_Offset = Vector2.zero;
            m_Angle = 0f;
        }

        // Empurrão para a frente (a mão encolhe, como se fosse para longe) ou coice do Plasma, e volta assentando
        IEnumerator Push(bool kick)
        {
            Vector2 offset = kick ? S.KickOffset : S.PushOffset;
            float scale = kick ? S.KickScale : S.PushScale;
            float angle = kick ? S.KickAngle : S.PushAngle;
            float startScale = m_Scale;
            for (float t = 0f; t < S.PushTime; t += Time.deltaTime)
            {
                float u = EaseOut(Mathf.Clamp01(t / S.PushTime));
                m_Offset = Vector2.Lerp(Vector2.zero, offset, u);
                m_Scale = Mathf.Lerp(startScale, scale, u);
                m_Angle = Mathf.Lerp(0f, angle, u);
                m_Glow = 1f - u * 0.5f;
                yield return null;
            }

            for (float t = 0f; t < S.SettleTime; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / S.SettleTime);
                float e = EaseOutBack(u, 1.4f);
                m_Offset = Vector2.LerpUnclamped(offset, offset * 0.3f, e);
                m_Scale = Mathf.LerpUnclamped(scale, 1f, e);
                m_Angle = Mathf.LerpUnclamped(angle, 0f, e);
                m_Glow = 0.5f * (1f - u);
                yield return null;
            }

            m_Glow = 0f;
            yield return new WaitForSeconds(S.HoldTime);
        }

        // A mão cai para o canto e a arma volta
        IEnumerator RunExit() => RunExit(S.ExitTime, S.ExitTo, S.ExitAngle);

        // Volta para a arma: a mão vai para o centro e desce até onde a mão esquerda da arma aparece, girando como o braço
        // dela (primeiro anda para o lado, depois cai, num arco); a arma só começa a subir quando a mão já saiu da tela
        IEnumerator RunExit(float time, Vector2 to, float angle)
        {
            Vector2 from = m_Offset;
            float fromAngle = m_Angle, fromScale = m_Scale;
            time = Mathf.Max(0.02f, time);
            for (float t = 0f; t < time; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / time);
                float side = u * u * (3f - 2f * u);
                float down = u * u;
                m_Offset = new Vector2(Mathf.Lerp(from.x, to.x, side), Mathf.Lerp(from.y, to.y, down));
                m_Angle = Mathf.Lerp(fromAngle, angle, side);
                m_Scale = Mathf.Lerp(fromScale, 1f, side);
                m_Glow = 0f;
                yield return null;
            }

            WeaponSpriteHUD.Raise(this);
            m_Visible = false;
            m_Shake = 0f;
            Busy = false;
            Catching = false;
            m_Routine = null;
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

        // ---------- desenho na tela ----------

        // Prévia do ajuste (AbilityHandSettings.Preview): a mão parada na pose de carga, com a esfera cheia
        PlasmaChargeVisual m_PreviewOrb;
        bool m_Previewing;
        HandArt m_PreviewArt;

        void UpdatePreview()
        {
            bool want = S.Preview && !Busy && isActiveAndEnabled;
            if (want && m_Previewing && m_PreviewArt != S.PreviewArt)
                EndPreview(); // trocou o desenho da prévia: recomeça
            if (want && !m_Previewing && EnsureQuad())
            {
                m_Previewing = true;
                m_PreviewArt = S.PreviewArt;
                WeaponSpriteHUD.Lower(this, S.WeaponLowerTime, S.WeaponRaiseTime);
                if (m_PreviewArt == HandArt.Palma)
                {
                    PlaceOrbAnchor();
                    m_PreviewOrb = PlasmaChargeVisual.Begin(m_OrbAnchor, m_Layer, true, GatherScale);
                }
            }
            else if (!want && m_Previewing)
                EndPreview();

            if (!m_Previewing)
                return;
            SetArt(m_PreviewArt);
            m_Visible = true;
            m_Offset = Vector2.zero;
            m_Angle = 0f;
            bool palm = m_PreviewArt == HandArt.Palma;
            m_Scale = palm ? S.ChargeScale : 1f;
            m_Glow = palm ? 1f : 0f;
            m_Shake = 0f;
            if (m_PreviewOrb)
                m_PreviewOrb.SetCharge(1f);
        }

        void EndPreview()
        {
            if (!m_Previewing)
                return;
            m_Previewing = false;
            if (m_PreviewOrb)
                m_PreviewOrb.End();
            m_PreviewOrb = null;
            if (!Busy)
            {
                m_Visible = false;
                m_Glow = 0f;
                WeaponSpriteHUD.Raise(this);
            }
        }

        void Update()
        {
            // O tiro interrompe a pegada do disco
            if (Catching && WeaponSpriteHUD.FireHeld)
                StopCatch();
        }

        void LateUpdate()
        {
            UpdatePreview();
            if (!m_Quad)
                return;
            m_Renderer.enabled = m_Visible;
            if (!m_Visible)
                return;
            Layout();
            Color tint = WeaponSpriteHUD.CurrentTint;
            // A luz da própria esfera não estoura a mão em branco: no máximo a cor cheia do desenho, um pouco ciano
            float peak = Mathf.Max(tint.r, Mathf.Max(tint.g, tint.b));
            if (peak > 0.92f)
                tint = new Color(tint.r * 0.92f / peak, tint.g * 0.92f / peak, tint.b * 0.92f / peak, tint.a);
            tint = Color.Lerp(tint, new Color(0.75f, 0.95f, 1f, tint.a), m_Glow * 0.15f);
            m_Material.SetColor("_BaseColor", tint);
            PlaceOrbAnchor();
        }

        // Quad preso à câmera de armas: a imagem centrada embaixo, com a altura da ficha, girando em volta do pulso
        void Layout()
        {
            Camera camera = WeaponCamera;
            if (!camera)
                return;
            AbilityHandSettings s = S;
            float screen = 2f * k_Depth * Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float height = screen * s.Height;
            float width = height * m_Texture.width / Mathf.Max(1f, m_Texture.height);
            if (!Mathf.Approximately(width, m_Width) || !Mathf.Approximately(height, m_Height) || s.Pivot != m_Pivot)
            {
                m_Width = width;
                m_Height = height;
                m_Pivot = s.Pivot;
                RebuildMesh();
            }

            m_ScreenHeight = screen;
            Vector2 min = new Vector2(-width * 0.5f, -screen * 0.5f) + s.Offset * screen;
            Vector2 pivot = min + new Vector2(s.Pivot.x * width, s.Pivot.y * height);
            float t = Time.time;
            Vector2 shake = new Vector2(Mathf.PerlinNoise(t * 31f, 0.2f) - 0.5f, Mathf.PerlinNoise(0.7f, t * 29f) - 0.5f) *
                            (2f * s.ChargeShake * m_Shake);
            Vector2 offset = (m_Offset + shake) * screen;
            m_Quad.localPosition = new Vector3(pivot.x + offset.x, pivot.y + offset.y, k_Depth);
            m_Quad.localRotation = Quaternion.Euler(0f, 0f, m_Angle);
            m_Quad.localScale = Vector3.one * m_Scale;

            var palm = new Vector3((m_PointUv.x - s.Pivot.x) * width, (m_PointUv.y - s.Pivot.y) * height, 0f);
            m_PalmLocal = m_Quad.localPosition + m_Quad.localRotation * (palm * m_Scale);
        }

        void RebuildMesh()
        {
            AbilityHandSettings s = S;
            float x0 = -s.Pivot.x * m_Width, x1 = (1f - s.Pivot.x) * m_Width;
            float y0 = -s.Pivot.y * m_Height, y1 = (1f - s.Pivot.y) * m_Height;
            m_Mesh.vertices = new[]
            {
                new Vector3(x0, y0, 0f), new Vector3(x1, y0, 0f), new Vector3(x0, y1, 0f), new Vector3(x1, y1, 0f),
            };
            m_Mesh.RecalculateBounds();
        }

        // A esfera fica atrás da palma (OrbForward negativo) ou na frente, com a escala que mantém o tamanho na tela
        void PlaceOrbAnchor()
        {
            if (!m_OrbAnchor)
                return;
            float forward = S.OrbForward;
            Vector3 local = m_PalmLocal * (1f - forward);
            m_OrbAnchor.localPosition = local;
            m_OrbAnchor.localRotation = Quaternion.identity;
            m_OrbAnchor.localScale = Vector3.one * (S.OrbScale * Mathf.Max(0.05f, local.z) / 0.75f);
        }

        // Faíscas da carga com o tamanho de antes (sem o OrbScale), um pouco maiores para acompanhar a esfera
        float GatherScale => m_OrbAnchor ? 1.2f * m_OrbAnchor.localScale.x / Mathf.Max(0.2f, S.OrbScale) : -1f;

        bool EnsureQuad()
        {
            if (m_Quad)
                return true;
            Camera camera = WeaponCamera;
            if (!camera)
                return false;
            m_Layer = m_Weapons && m_Weapons.FpsWeaponLayer.value != 0
                ? Mathf.RoundToInt(Mathf.Log(m_Weapons.FpsWeaponLayer.value, 2))
                : camera.gameObject.layer;

            m_PalmArt = Resources.Load<Texture2D>(ArtPath);
            if (!m_PalmArt)
                m_PalmArt = PlaceholderHand();
            m_DiscHoldArt = Resources.Load<Texture2D>(DiscHoldPath);
            m_DiscOpenArt = Resources.Load<Texture2D>(DiscOpenPath);
            m_Texture = m_PalmArt;
            m_PointUv = S.Palm;

            var go = new GameObject("Mao_Habilidade", typeof(MeshFilter), typeof(MeshRenderer)) { layer = m_Layer };
            go.transform.SetParent(camera.transform, false);
            m_Quad = go.transform;
            m_Mesh = new Mesh { name = "Mao_Habilidade" };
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

            var anchor = new GameObject("Mao_Habilidade_Esfera") { layer = m_Layer };
            anchor.transform.SetParent(camera.transform, false);
            m_OrbAnchor = anchor.transform;
            Layout();
            return true;
        }

        // Transparente, sem luz nem sombra (a cor vem da luz do ambiente, como as armas)
        static Material NewMaterial(Texture texture)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (!shader)
                shader = Shader.Find("Sprites/Default");
            var material = new Material(shader) { name = "MaoHabilidade" };
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            // Depois dos efeitos transparentes: a esfera fica atrás da palma (mais longe da câmera) e a mão desenha por
            // cima dela, com a energia sobrando pelas laterais
            material.renderQueue = 3200; // os efeitos (FxMaterials) vão até 3110
            material.mainTexture = texture;
            return material;
        }

        // ---------- mão provisória (até a arte chegar) ----------

        // Braço e mão de robô brancos com contorno escuro, palma aberta para a tela e o emissor ciano no meio; mesma
        // composição esperada da arte (16:9, palma perto de 38% x 50%)
        static Texture2D PlaceholderHand()
        {
            const int w = 384, h = 216;
            var pixels = new Color32[w * h];
            var outline = new Color32(14, 16, 22, 255);
            var light = new Color32(222, 226, 232, 255);
            var mid = new Color32(176, 182, 192, 255);
            var dark = new Color32(118, 124, 138, 255);
            var cyan = new Color32(90, 240, 255, 255);
            Vector2 palm = new Vector2(0.38f * w, 0.5f * h);
            float r = 0.11f * h;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float d = HandDistance(p, palm, r, out float shade);
                    if (d > 2f)
                        continue;
                    Color32 c;
                    if (d > 0f)
                        c = outline;
                    else if ((p - palm).magnitude < r * 0.28f)
                        c = (p - palm).magnitude < r * 0.18f ? cyan : outline;
                    else
                        c = shade > 0.66f ? light : shade > 0.33f ? mid : dark;
                    pixels[y * w + x] = c;
                }
            }

            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "MaoProvisoria", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp,
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        // Distância (pixels) até a silhueta: antebraço, palma e cinco dedos em cápsulas; 'shade' = luz de 0 a 1
        static float HandDistance(Vector2 p, Vector2 palm, float r, out float shade)
        {
            float best = Capsule(p, palm + new Vector2(-1.3f * r, -3.4f * r), palm + new Vector2(-0.35f * r, -0.9f * r),
                0.62f * r);
            best = Mathf.Min(best, (p - palm).magnitude - r);
            float[] angles = { -32f, -11f, 9f, 28f };
            float[] lengths = { 1.55f, 1.85f, 1.8f, 1.45f };
            for (int i = 0; i < 4; i++)
            {
                Vector2 dir = Quaternion.Euler(0f, 0f, angles[i]) * Vector2.up;
                Vector2 root = palm + dir * (0.75f * r);
                best = Mathf.Min(best, Capsule(p, root, root + dir * (lengths[i] * r), 0.24f * r));
            }

            Vector2 thumbDir = Quaternion.Euler(0f, 0f, 62f) * Vector2.up;
            Vector2 thumbRoot = palm + new Vector2(-0.7f * r, -0.35f * r);
            best = Mathf.Min(best, Capsule(p, thumbRoot, thumbRoot + thumbDir * (1.3f * r), 0.27f * r));

            // Luz vindo de cima à direita, com faixas de juntas nos dedos
            float band = Mathf.Repeat((p - palm).magnitude / (0.5f * r), 1f) < 0.12f ? -0.35f : 0f;
            shade = Mathf.Clamp01(0.55f + (p.y - palm.y) / (4f * r) + (p.x - palm.x) / (6f * r) + band);
            return best;
        }

        static float Capsule(Vector2 p, Vector2 a, Vector2 b, float radius)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
            return (p - (a + ab * t)).magnitude - radius;
        }
    }
}
