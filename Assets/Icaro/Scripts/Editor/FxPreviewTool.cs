using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Icaro.EditorTools
{
    // Prévia dos efeitos 3D (FxLibrary) sem entrar no jogo: monta o efeito longe da cena (3 km abaixo), num chão
    // escuro, simula as partículas em alguns instantes e salva uma tira de quadros em PNG (com o Bloom da cena).
    // Menu "Ícaro > Efeitos > Prévia (pasta Temp)" ou FxPreviewTool.Render pelo terminal.
    public static class FxPreviewTool
    {
        static readonly Vector3 k_Origin = new Vector3(0f, -3000f, 0f);

        static readonly Dictionary<string, Func<Vector3, FxEffect>> k_Effects =
            new Dictionary<string, Func<Vector3, FxEffect>>
            {
                ["explosao_plasma"] = p => FxLibrary.Explosion(p, 3f, FxPalette.Blue, true),
                ["explosao_singularidade"] = p => FxLibrary.Explosion(p + Vector3.up * 1.5f, 2.5f, FxPalette.Cyan, false),
                ["explosao_morteiro"] = p => FxLibrary.Explosion(p, 2f, FxPalette.Amber, true),
                ["impacto_pedra"] = p => FxLibrary.Impact(p + Vector3.up * 0.01f, Vector3.up, FxLibrary.Surface.Stone,
                    FxPalette.Cyan),
                ["impacto_cristal"] = p => FxLibrary.Impact(p, Vector3.up, FxLibrary.Surface.Crystal, FxPalette.Lilac),
                ["impacto_planta"] = p => FxLibrary.Impact(p + Vector3.up, Vector3.back, FxLibrary.Surface.Plant,
                    FxPalette.Moss),
                ["morte"] = p => FxLibrary.Death(p + Vector3.up * 1f, new Color(0.4f, 1f, 1f), 1f, false),
                ["morte_cristal"] = p => FxLibrary.Death(p + Vector3.up * 1f, new Color(0.8f, 0.45f, 1f), 1.5f, true),
                ["choque"] = p => FxLibrary.GroundShock(p, 6f, FxPalette.From("Pisao", new Color(1f, 0.7f, 0.3f))),
                ["faiscas"] = p => FxLibrary.Sparks(p + Vector3.up, Vector3.up, FxPalette.Cyan, 20),
                ["singularidade"] = p =>
                {
                    var go = new GameObject("Prévia_Obj");
                    go.transform.position = p + Vector3.up * 1.6f;
                    s_LookHeight = 1.6f;
                    SingularityVisual visual = SingularityVisual.Create(go.transform);
                    visual.SetCore(0.8f);
                    visual.SetPull(0.5f);
                    visual.SendMessage("LateUpdate");
                    return visual.BeginVortex(4f);
                },
                ["tiros_inimigos"] = p =>
                {
                    var go = new GameObject("Prévia_Obj");
                    s_LookHeight = 1.3f;
                    s_CameraLift = 0.2f;
                    EnemyFxStyle[] styles = { EnemyFxStyle.Moth, EnemyFxStyle.Plasma, EnemyFxStyle.Spore, EnemyFxStyle.Clod };
                    for (int i = 0; i < styles.Length; i++)
                    {
                        var holder = new GameObject("Tiro_" + i);
                        holder.transform.SetParent(go.transform, false);
                        holder.transform.position = p + new Vector3(-2.4f + i * 1.6f, 1.3f, 0f);
                        EnemyProjectileVisual.Create(holder.transform).Show(styles[i]);
                    }

                    return FxLibrary.Sparks(p + Vector3.up * 0.2f, Vector3.up, FxPalette.Amber, 4);
                },
                ["disco"] = p =>
                {
                    var disc = new GameObject("Prévia_Disco");
                    disc.transform.position = p + Vector3.up * 1.2f;
                    s_LookHeight = 1.2f;
                    s_CameraLift = 0.9f;
                    HunterDiscVisual.Create(disc.transform).SendMessage("LateUpdate");
                    disc.transform.rotation = Quaternion.Euler(-25f, 20f, 0f);
                    return FxLibrary.Sparks(p + Vector3.up * 1.2f + Vector3.right * 0.9f, Vector3.right, FxPalette.Cyan, 22);
                },
            };

        public static IEnumerable<string> Names => k_Effects.Keys;

        // Enquadramento (um efeito pode mudar ao ser montado): altura do ponto olhado e da câmera (fração da distância)
        static float s_LookHeight = 1.4f, s_CameraLift = 0.38f;

        [MenuItem("Ícaro/Efeitos/Prévia (pasta Temp)")]
        static void RenderAll()
        {
            foreach (string name in k_Effects.Keys)
                Render(name, $"Temp/FxPrevia_{name}.png");
            Debug.Log("[Ícaro] Prévias dos efeitos em Temp/FxPrevia_*.png");
        }

        // Tira de quadros (times em segundos); distance: câmera afastada do centro
        // Pelo terminal com o Editor fechado: -batchmode -executeMethod Icaro.EditorTools.FxPreviewTool.RenderBatch
        public static void RenderBatch()
        {
            ShaderUtil.allowAsyncCompilation = false;
            foreach (string name in new List<string>(k_Effects.Keys))
                Debug.Log("[FxPrevia] " + name + ": " + Render(name, $"Temp/FxPrevia_{name}.png"));
        }

        public static string Render(string name, string path, string times = "0.03,0.1,0.2,0.35,0.6,1.0",
            float distance = 0f, int width = 480, int height = 360)
        {
            if (!k_Effects.TryGetValue(name, out Func<Vector3, FxEffect> make))
                return "efeito desconhecido: " + name + " (" + string.Join(", ", k_Effects.Keys) + ")";
            return RenderWith(make, path, times, distance, width, height);
        }

        public static string RenderWith(Func<Vector3, FxEffect> make, string path, string times, float distance,
            int width, int height, Action<float> onFrame = null)
        {
            var temp = new List<Object>();
            Camera camera = null;
            RenderTexture rt = null;
            try
            {
                // Chão escuro com um pouco de relevo de fundo
                Material groundMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"))
                {
                    color = new Color(0.09f, 0.11f, 0.1f)
                };
                temp.Add(groundMaterial);
                GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
                ground.transform.position = k_Origin;
                ground.transform.localScale = Vector3.one * 8f;
                ground.GetComponent<Renderer>().sharedMaterial = groundMaterial;
                temp.Add(ground);
                GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.transform.position = k_Origin + new Vector3(0f, 4f, 14f);
                wall.transform.localScale = new Vector3(40f, 8f, 1f);
                wall.GetComponent<Renderer>().sharedMaterial = groundMaterial;
                temp.Add(wall);
                var lightGo = new GameObject("Prévia_Luz");
                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = 0.35f;
                light.color = new Color(0.6f, 0.7f, 0.8f);
                lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
                temp.Add(lightGo);
                Physics.SyncTransforms();

                FxEffect.ForceDetail = true;
                FxEffect effect = make(k_Origin);
                if (!effect)
                    return "efeito não montado";

                var cameraGo = new GameObject("Prévia_Camera");
                temp.Add(cameraGo);
                camera = cameraGo.AddComponent<Camera>();
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.03f, 0.04f, 0.05f);
                camera.fieldOfView = 55f;
                camera.allowHDR = true;
                camera.nearClipPlane = 0.05f;
                camera.farClipPlane = 300f;
                var data = cameraGo.AddComponent<UniversalAdditionalCameraData>();
                data.renderPostProcessing = true;
                float d = distance > 0f ? distance : 9f;
                cameraGo.transform.position = k_Origin + new Vector3(0f, s_LookHeight + d * (s_CameraLift - 0.15f), -d);
                cameraGo.transform.LookAt(k_Origin + Vector3.up * s_LookHeight);

                rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
                camera.targetTexture = rt;
                string[] parts = times.Split(',');
                var strip = new Texture2D(width * parts.Length, height, TextureFormat.RGB24, false);
                temp.Add(strip);
                float previous = 0f;
                for (int i = 0; i < parts.Length; i++)
                {
                    float t = float.Parse(parts[i], System.Globalization.CultureInfo.InvariantCulture);
                    effect.PreviewAt(t);
                    onFrame?.Invoke(t);
                    FxLights.Advance(t - previous);
                    previous = t;
                    camera.Render();
                    RenderTexture.active = rt;
                    strip.ReadPixels(new Rect(0, 0, width, height), width * i, 0);
                    RenderTexture.active = null;
                }

                strip.Apply();
                System.IO.File.WriteAllBytes(path, strip.EncodeToPNG());
                return "ok " + path;
            }
            catch (Exception e)
            {
                return "erro: " + e;
            }
            finally
            {
                FxEffect.ForceDetail = false;
                s_LookHeight = 1.4f;
                s_CameraLift = 0.38f;
                if (camera)
                    camera.targetTexture = null;
                if (rt)
                    Object.DestroyImmediate(rt);
                foreach (Object o in temp)
                    if (o)
                        Object.DestroyImmediate(o);
                // Os efeitos e as luzes de prévia saem da cena
                foreach (string root in new[] { "Fx_Efeitos", "Fx_Luzes", "Prévia_Disco", "Prévia_Obj", "Sons_Inimigos" })
                {
                    GameObject go = GameObject.Find(root);
                    if (go)
                        Object.DestroyImmediate(go);
                }
            }
        }
    }
}
