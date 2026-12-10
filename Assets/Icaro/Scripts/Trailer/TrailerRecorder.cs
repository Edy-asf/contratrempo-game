using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Icaro
{
    // Gravador dos planos do trailer (só no Editor). O menu "Ícaro > Trailer" (ou o modo batch, TrailerBatch) escreve o
    // pedido em Trailer/pedido.txt na raiz do projeto, abre a cena e entra em Play; ao carregar a cena este componente
    // lê o pedido, pula a tela de título, tira o jogador do caminho (imortal, parado, sem HUD, visor nem arma) e renderiza
    // a câmera do jogador quadro a quadro numa textura própria, com o tempo do jogo andando em passos fixos
    // (Time.captureFramerate): o vídeo nunca perde quadro, por mais pesada que esteja a cena.
    // Modos: "video" grava todos os quadros em Trailer/Capturas/<plano>/; "stills" grava só os instantes pedidos e os
    // candidatos (cand=nome|ox,oy,oz|pitch,yaw,roll|fov, posições alternativas para escolher o enquadramento) em
    // Trailer/Previas/. No fim escreve Trailer/feito.txt e sai do Play (no batch, fecha a Unity).
    [DefaultExecutionOrder(32000)]
    public class TrailerRecorder : MonoBehaviour
    {
        public static bool Active { get; private set; }

        // Tamanho da imagem: o da gravação durante um plano (a abertura desenha nele), senão o da tela
        static Vector2Int s_FrameSize;
        public static int ScreenWidth => Active && s_FrameSize.x > 0 ? s_FrameSize.x : Screen.width;
        public static int ScreenHeight => Active && s_FrameSize.y > 0 ? s_FrameSize.y : Screen.height;

        const float k_EyeHeight = 1.8f;
        const int k_MaxPending = 12;

        TrailerShot m_Shot;
        string m_Mode = "stills";
        int m_Fps = 60, m_Width = 1920, m_Height = 1080;
        bool m_Quit;
        readonly List<float> m_Times = new List<float>();
        readonly List<(string name, TrailerKey key)> m_Candidates = new List<(string, TrailerKey)>();

        Camera m_Camera;
        Transform m_Player;
        Transform m_Anchor;
        Vector3 m_AnchorPosition;
        float m_AnchorYaw;
        string m_AnchorName;
        TrailerPlay m_Play;
        bool m_Gameplay;
        int m_RecordFrame, m_CandidateFrames;
        string m_CandidateFile;
        RenderTexture m_Target;
        Texture2D m_Readback;
        int m_Frame = -1, m_WarmFrames, m_ShotFrames, m_Written, m_Candidate = -1;
        static int s_Pending;
        string m_Folder;
        bool m_Done;

        public static string Root => Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", "Trailer");
        public static string RequestPath => Path.Combine(Root, "pedido.txt");
        public static string DonePath => Path.Combine(Root, "feito.txt");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
#if UNITY_EDITOR
            Active = false;
            if (!File.Exists(RequestPath))
                return;
            string[] lines = File.ReadAllLines(RequestPath);
            File.Delete(RequestPath);
            var recorder = new GameObject("GravadorDoTrailer").AddComponent<TrailerRecorder>();
            DontDestroyOnLoad(recorder.gameObject);
            if (!recorder.Read(lines))
                recorder.Finish(2, "pedido inválido");
            else
                Active = true;
#endif
        }

        bool Read(string[] lines)
        {
            var c = CultureInfo.InvariantCulture;
            foreach (string raw in lines)
            {
                int eq = raw.IndexOf('=');
                if (eq <= 0)
                    continue;
                string key = raw.Substring(0, eq).Trim(), value = raw.Substring(eq + 1).Trim();
                switch (key)
                {
                    case "shot": m_Shot = TrailerShots.Find(value); break;
                    case "mode": m_Mode = value; break;
                    case "fps": m_Fps = int.Parse(value, c); break;
                    case "size":
                        string[] wh = value.Split('x');
                        m_Width = int.Parse(wh[0], c);
                        m_Height = int.Parse(wh[1], c);
                        break;
                    case "quit": m_Quit = value == "1"; break;
                    case "anchor": m_AnchorName = value; break;
                    case "times":
                        foreach (string t in value.Split(','))
                            m_Times.Add(float.Parse(t, c));
                        break;
                    case "cand":
                        int bar = value.IndexOf('|');
                        if (bar > 0 && TrailerKey.TryParse(value.Substring(bar + 1), out TrailerKey k))
                            m_Candidates.Add((value.Substring(0, bar), k));
                        break;
                }
            }

            if (m_Shot == null)
                Debug.LogError("[Ícaro] Trailer: plano não encontrado no pedido.");
            return m_Shot != null;
        }

        void Start()
        {
            if (m_Done)
                return;
            Time.captureFramerate = m_Fps;
            // Sem o contador de FPS (só nesta sessão; não grava a configuração)
            GameSettings.ShowFps = false;
            m_WarmFrames = Mathf.CeilToInt(m_Shot.Warmup * m_Fps);
            m_ShotFrames = Mathf.Max(1, Mathf.RoundToInt(m_Shot.Duration * m_Fps));
            m_Folder = Path.Combine(Root, m_Mode == "video" ? Path.Combine("Capturas", m_Shot.Id) : "Previas");
            Directory.CreateDirectory(m_Folder);
            if (m_Mode == "video")
            {
                foreach (string old in Directory.GetFiles(m_Folder, "*.png"))
                    File.Delete(old);
            }

            m_Target = new RenderTexture(m_Width, m_Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            m_Target.Create();
            m_Readback = new Texture2D(m_Width, m_Height, TextureFormat.RGBA32, false, false);
            s_FrameSize = new Vector2Int(m_Width, m_Height);
            Debug.Log($"[Ícaro] Trailer: plano {m_Shot.Id} ({m_Mode}), {m_Width}x{m_Height} a {m_Fps} fps.");
        }

        void LateUpdate()
        {
            if (m_Done)
                return;
            if (m_Shot == null)
            {
                Finish(8, "scripts recarregados no meio da gravação; grave de novo");
                return;
            }

            m_Frame++;
            if (m_Frame == 1 && !Setup())
                return;
            if (m_Frame < 1)
                return;
            if (m_Opening)
            {
                OpeningFrame();
                return;
            }

            if (m_Gameplay)
            {
                GameplayFrame();
                return;
            }

            int f = m_Frame - 1 - m_WarmFrames;
            if (f < 0)
            {
                // As primeiras renderizações da sessão saem sem parte da cena (vista em 2026-12-07): os últimos quadros
                // do aquecimento já renderizam, descartados
                Place(m_Shot.At(0f));
                if (f >= -5)
                    Render();
                return;
            }

            if (f < m_ShotFrames)
            {
                float time = f / (float)m_Fps;
                float t = m_ShotFrames > 1 ? f / (float)(m_ShotFrames - 1) : 0f;
                Place(m_Shot.At(t));
                if (m_Mode == "video")
                    Capture(Path.Combine(m_Folder, $"f_{f:D5}.png"));
                else if (WantsStill(f))
                    Capture(Path.Combine(m_Folder, $"{m_Shot.Id}_t{time.ToString("0.0", CultureInfo.InvariantCulture)}.png"));
                return;
            }

            // Candidatos: um quadro de cada, depois de meio segundo no lugar (o que depende da posição do jogador
            // acorda); o mundo segue andando entre eles
            if (m_CandidateFrames > 0)
            {
                m_CandidateFrames--;
                Place(m_Candidates[m_Candidate].key);
                if (m_CandidateFrames == 0)
                    Capture(Path.Combine(m_Folder, m_CandidateFile));
                return;
            }

            m_Candidate++;
            if (m_Candidate < m_Candidates.Count)
            {
                // "nome@Âncora": o candidato usa outra âncora (para comparar lugares numa sessão só)
                string name = m_Candidates[m_Candidate].name;
                int at = name.IndexOf('@');
                GameObject other = at > 0 ? GameObject.Find(name.Substring(at + 1)) : null;
                if (other)
                {
                    m_Anchor = other.transform;
                    m_AnchorPosition = AnchorPoint(m_Anchor);
                    m_AnchorYaw = m_Anchor.eulerAngles.y;
                    name = name.Substring(0, at) + "_" + name.Substring(at + 1);
                }

                Place(m_Candidates[m_Candidate].key);
                m_CandidateFile = $"{m_Shot.Id}_{name}.png";
                m_CandidateFrames = m_Fps / 2;
                return;
            }

            while (Volatile.Read(ref s_Pending) > 0)
                Thread.Sleep(5);
            Finish(0, $"{m_Written} quadros em {m_Folder}");
        }

        bool WantsStill(int frame)
        {
            foreach (float time in m_Times)
            {
                if (Mathf.RoundToInt(time * m_Fps) == frame || (frame == m_ShotFrames - 1 && time >= m_Shot.Duration))
                    return true;
            }

            return false;
        }

        // O jogador sai do caminho: imortal, sem controle nem colisão, sem nada preso à câmera (visor, arma)
        bool Setup()
        {
            var controller = FindAnyObjectByType<PlayerCharacterController>();
            if (!controller || !controller.PlayerCamera)
            {
                Finish(3, "jogador não encontrado");
                return false;
            }

            if (string.IsNullOrEmpty(m_AnchorName))
                m_AnchorName = m_Shot.Anchor;
            if (!string.IsNullOrEmpty(m_AnchorName))
            {
                GameObject anchor = GameObject.Find(m_AnchorName);
                if (!anchor)
                {
                    Finish(4, $"âncora '{m_AnchorName}' não encontrada");
                    return false;
                }

                m_Anchor = anchor.transform;
                m_AnchorPosition = AnchorPoint(m_Anchor);
                m_AnchorYaw = m_Anchor.eulerAngles.y;
            }

            m_Gameplay = m_Shot.Play != null;
            m_Camera = controller.PlayerCamera;
            m_Player = controller.transform;
            if (m_Shot.Opening)
                return SetupOpening();
            if (controller.TryGetComponent(out Health health))
                health.Invincible = true;
            if (controller.TryGetComponent(out CharacterController body))
                body.enabled = false;
            controller.enabled = false;
            foreach (Canvas canvas in m_Camera.GetComponentsInChildren<Canvas>(true))
            {
                // O visor do capacete sai (menos nos planos que pedem o HUD); a arma (desenhada pela câmera da arma)
                // fica nos planos de gameplay
                if (!m_Shot.ShowHud)
                    canvas.enabled = false;
            }

            if (m_Gameplay)
            {
                // A pilha de câmeras inteira (o mundo e a arma) renderiza na textura no fim de cada quadro
                m_Camera.targetTexture = m_Target;
                if (m_Shot.ShowHud)
                    SplitWeaponCamera(controller);
                // As salas não começam sozinhas: o roteiro chama os inimigos e a luta (menos com LiveRooms)
                foreach (RoomManager room in FindObjectsByType<RoomManager>(FindObjectsSortMode.None))
                {
                    foreach (Collider trigger in room.GetComponents<Collider>())
                        trigger.enabled = m_Shot.LiveRooms;
                }

                m_Play = gameObject.AddComponent<TrailerPlay>();
                m_Play.Init(m_Player, m_Camera, m_AnchorPosition, m_AnchorYaw);
            }
            else
            {
                foreach (Renderer renderer in m_Camera.GetComponentsInChildren<Renderer>(true))
                    renderer.enabled = false;
            }

            Vector3 a = m_AnchorPosition;
            Debug.Log($"[Ícaro] Trailer: âncora {m_AnchorName} em {a.x:0.0} {a.y:0.0} {a.z:0.0}, giro {m_AnchorYaw:0}.");
            return true;
        }

        // ---------- abertura ----------

        bool m_Opening, m_IntroStarted, m_IntroEnded;
        Camera m_UiCamera;
        RenderTexture m_UiTarget;
        Texture2D m_UiReadback;
        readonly HashSet<Canvas> m_Converted = new HashSet<Canvas>();

        // A abertura do jogo como ela é: o jogador fica onde nasceu, com o visor; a câmera do jogador desenha na textura
        // e uma câmera só da interface desenha por cima as telas da abertura (que no jogo cobrem a tela inteira)
        bool SetupOpening()
        {
            m_Opening = true;
            m_Camera.targetTexture = m_Target;
            m_Camera.aspect = m_Width / (float)m_Height;
            var go = new GameObject("Trailer_CameraInterface");
            DontDestroyOnLoad(go);
            // A interface numa textura própria, com fundo transparente; cada quadro junta as duas por cima (Capture)
            m_UiTarget = new RenderTexture(m_Width, m_Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            m_UiTarget.Create();
            m_UiReadback = new Texture2D(m_Width, m_Height, TextureFormat.RGBA32, false, false);
            m_UiCamera = go.AddComponent<Camera>();
            m_UiCamera.clearFlags = CameraClearFlags.SolidColor;
            m_UiCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);
            m_UiCamera.cullingMask = 1 << 5;
            m_UiCamera.depth = 100f;
            m_UiCamera.nearClipPlane = 0.1f;
            m_UiCamera.farClipPlane = 10f;
            m_UiCamera.allowHDR = false;
            m_UiCamera.targetTexture = m_UiTarget;
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = false;
            m_UiCamera.transform.position = new Vector3(0f, -5000f, 0f);
            if (m_Shot.Play != null)
            {
                foreach (RoomManager room in FindObjectsByType<RoomManager>(FindObjectsSortMode.None))
                {
                    foreach (Collider trigger in room.GetComponents<Collider>())
                        trigger.enabled = false;
                }
            }

            Debug.Log("[Ícaro] Trailer: gravando a abertura completa.");
            return true;
        }

        // Com o HUD: a câmera da arma (a arma e o visor do capacete, que é um canvas no espaço do mundo e não aparece
        // quando ela é só uma câmera da pilha renderizando numa textura) vira uma câmera própria numa textura
        // transparente, juntada por cima do mundo a cada quadro (Capture/Compose), como a interface da abertura
        void SplitWeaponCamera(PlayerCharacterController controller)
        {
            var weapons = controller.GetComponent<PlayerWeaponsManager>();
            Camera weapon = weapons ? weapons.WeaponCamera : null;
            if (!weapon)
                return;
            m_UiTarget = new RenderTexture(m_Width, m_Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            m_UiTarget.Create();
            m_UiReadback = new Texture2D(m_Width, m_Height, TextureFormat.RGBA32, false, false);
            if (m_Camera.TryGetComponent(out UniversalAdditionalCameraData main))
                main.cameraStack.Remove(weapon);
            UniversalAdditionalCameraData data = weapon.GetUniversalAdditionalCameraData();
            data.renderType = CameraRenderType.Base;
            data.renderPostProcessing = false;
            weapon.clearFlags = CameraClearFlags.SolidColor;
            weapon.backgroundColor = new Color(0f, 0f, 0f, 0f);
            weapon.allowHDR = false;
            weapon.depth = m_Camera.depth + 1f;
            weapon.targetTexture = m_UiTarget;
            weapon.aspect = m_Width / (float)m_Height;
            Debug.Log("[Ícaro] Trailer: câmera da arma separada (HUD por cima).");
        }

        // Telas da interface por cima da tela inteira passam a ser desenhadas pela câmera da interface
        void ConvertCanvases()
        {
            foreach (Canvas canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!canvas.isRootCanvas || canvas.renderMode != RenderMode.ScreenSpaceOverlay || m_Converted.Contains(canvas))
                    continue;
                m_Converted.Add(canvas);
                int order = canvas.sortingOrder;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = m_UiCamera;
                canvas.planeDistance = 1f + 0.001f * (1000 - Mathf.Clamp(order, 0, 999));
                canvas.sortingOrder = order;
                foreach (Transform child in canvas.GetComponentsInChildren<Transform>(true))
                    child.gameObject.layer = 5;
            }
        }

        void OpeningFrame()
        {
            ConvertCanvases();
            // O diagnóstico da abertura usa a câmera numa textura própria e a solta no fim
            if (!m_Camera.targetTexture)
                m_Camera.targetTexture = m_Target;
            int f = m_Frame - 1 - m_WarmFrames;
            if (f < 0)
                return;
            if (f == 0 && m_Shot.TitleScreen)
            {
                TitleWordmark.HidePrompt = true;
                if (GameMenus.Instance)
                    GameMenus.Instance.ShowTitleScreen();
                m_IntroEnded = true;
            }
            else if (f == 0)
            {
                IntroSequence.Play(true);
                m_IntroStarted = true;
            }

            if (m_IntroStarted && !m_IntroEnded && f > 2 && !IntroSequence.Playing)
            {
                m_IntroEnded = true;
                Debug.Log($"[Ícaro] Trailer: a abertura terminou em {f / (float)m_Fps:0.00} s.");
                if (m_Shot.Play != null)
                {
                    // O roteiro conta de onde o Ícaro ficou de pé, para onde ele olha
                    m_AnchorPosition = m_Player.position;
                    m_AnchorYaw = m_Player.eulerAngles.y;
                    m_Play = gameObject.AddComponent<TrailerPlay>();
                    m_Play.Init(m_Player, m_Camera, m_AnchorPosition, m_AnchorYaw);
                    m_Play.StartCoroutine(m_Shot.Play(m_Play));
                }
            }

            // A textura tem o quadro renderizado no fim do quadro anterior
            if (f >= 1)
            {
                int index = f - 1;
                if (index >= m_ShotFrames)
                {
                    while (Volatile.Read(ref s_Pending) > 0)
                        Thread.Sleep(5);
                    Finish(0, $"{m_Written} quadros em {m_Folder}");
                    return;
                }

                if (m_Mode == "video")
                    Capture(Path.Combine(m_Folder, $"f_{index:D5}.png"), false);
                else if (WantsStill(index))
                    Capture(Path.Combine(m_Folder, $"{m_Shot.Id}_t{(index / (float)m_Fps).ToString("0.0", CultureInfo.InvariantCulture)}.png"), false);
            }
        }

        // Ponto da âncora: o centro da arena (o gatilho da sala) no chão, ou a posição do objeto
        static Vector3 AnchorPoint(Transform anchor)
        {
            if (anchor.TryGetComponent(out RoomManager room) && room.TryGetComponent(out Collider trigger))
                return TrailerPlay.Ground(trigger.bounds.center);
            return anchor.position;
        }

        // Gameplay: o roteiro roda depois do aquecimento; a textura tem o quadro renderizado no fim do quadro anterior
        void GameplayFrame()
        {
            int f = m_Frame - 1 - m_WarmFrames;
            if (f < 0)
                return;
            if (f == 0)
                m_Play.StartCoroutine(m_Shot.Play(m_Play));
            if (!m_Play.Recording)
            {
                if (f > m_Fps * 30)
                    Finish(9, "o roteiro não começou a gravar");
                return;
            }

            if (m_RecordFrame > 0)
            {
                int index = m_RecordFrame - 1;
                if (index >= m_ShotFrames)
                {
                    while (Volatile.Read(ref s_Pending) > 0)
                        Thread.Sleep(5);
                    Finish(0, $"{m_Written} quadros em {m_Folder}");
                    return;
                }

                float time = index / (float)m_Fps;
                if (m_Mode == "video")
                    Capture(Path.Combine(m_Folder, $"f_{index:D5}.png"), false);
                else if (WantsStill(index))
                    Capture(Path.Combine(m_Folder, $"{m_Shot.Id}_t{time.ToString("0.0", CultureInfo.InvariantCulture)}.png"), false);
            }

            m_RecordFrame++;
        }

        void Place(TrailerKey key)
        {
            Quaternion yaw = Quaternion.Euler(0f, m_Anchor ? m_Anchor.eulerAngles.y : 0f, 0f);
            Vector3 origin = m_Anchor ? m_AnchorPosition : Vector3.zero;
            Vector3 position = origin + yaw * key.Offset;
            m_Player.position = position - Vector3.up * k_EyeHeight;
            m_Camera.transform.SetPositionAndRotation(position, yaw * Quaternion.Euler(key.Euler));
            m_Camera.fieldOfView = key.Fov;
            m_Camera.aspect = m_Width / (float)m_Height;
        }

        void Capture(string path, bool render = true)
        {
            if (render)
                Render();

            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = m_Target;
            m_Readback.ReadPixels(new Rect(0, 0, m_Width, m_Height), 0, 0, false);
            byte[] ui = null;
            if (m_UiTarget)
            {
                RenderTexture.active = m_UiTarget;
                m_UiReadback.ReadPixels(new Rect(0, 0, m_Width, m_Height), 0, 0, false);
                ui = m_UiReadback.GetRawTextureData();
            }

            RenderTexture.active = previous;
            byte[] pixels = m_Readback.GetRawTextureData();
            int width = m_Width, height = m_Height;
            while (Volatile.Read(ref s_Pending) >= k_MaxPending)
                Thread.Sleep(1);
            Interlocked.Increment(ref s_Pending);
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    if (ui != null)
                        Compose(pixels, ui);
                    byte[] png = ImageConversion.EncodeArrayToPNG(pixels, GraphicsFormat.R8G8B8A8_SRGB, (uint)width,
                        (uint)height);
                    File.WriteAllBytes(path, png);
                }
                finally
                {
                    Interlocked.Decrement(ref s_Pending);
                }
            });
            m_Written++;
        }

        // A interface (já multiplicada pela própria transparência) por cima do mundo
        static void Compose(byte[] world, byte[] ui)
        {
            for (int i = 0; i < world.Length; i += 4)
            {
                int a = ui[i + 3];
                if (a == 0)
                    continue;
                int keep = 255 - a;
                for (int c = 0; c < 3; c++)
                    world[i + c] = (byte)Mathf.Min(255, ui[i + c] + world[i + c] * keep / 255);
                world[i + 3] = 255;
            }
        }

        void Render()
        {
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = m_Target };
            if (RenderPipeline.SupportsRenderRequest(m_Camera, request))
                RenderPipeline.SubmitRenderRequest(m_Camera, request);
            else
            {
                RenderTexture previousTarget = m_Camera.targetTexture;
                m_Camera.targetTexture = m_Target;
                m_Camera.Render();
                m_Camera.targetTexture = previousTarget;
            }
        }

        void Finish(int code, string message)
        {
            m_Done = true;
            Active = false;
            Time.captureFramerate = 0;
            Directory.CreateDirectory(Root);
            File.WriteAllText(DonePath, $"{code} {message}");
            if (code == 0)
                Debug.Log($"[Ícaro] Trailer: pronto, {message}.");
            else
                Debug.LogError($"[Ícaro] Trailer: falhou ({code}): {message}.");
#if UNITY_EDITOR
            if (m_Quit && Application.isBatchMode)
                UnityEditor.EditorApplication.Exit(code);
            else
                UnityEditor.EditorApplication.isPlaying = false;
#endif
        }

        void OnDestroy()
        {
            if (m_Target)
                m_Target.Release();
            if (m_UiTarget)
                m_UiTarget.Release();
        }
    }
}
