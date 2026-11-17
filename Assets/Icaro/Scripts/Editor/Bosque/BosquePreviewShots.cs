using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Icaro.EditorTools
{
    // Fotos de conferência da área inicial do Bosque (cratera e platô), gravadas em Prints/Bosque_*.png. Também roda
    // com o Editor fechado: -executeMethod Icaro.EditorTools.BosquePreviewShots.GenerateAndShoot (gera a cena antes)
    // ou .Shoot (só fotografa a cena já gerada).
    public static class BosquePreviewShots
    {
        public static void GenerateAndShoot()
        {
            BosqueBuilder.Generate("Bosque", "Bosque", false, null);
            Shoot();
        }

        [MenuItem("Ícaro/Bosque/Fotos da área inicial", priority = 44)]
        public static void Shoot()
        {
            if (Application.isBatchMode)
                EditorSceneManager.OpenScene(IcaroAssetUtility.ScenesFolder + "/Bosque.unity");
            ShaderUtil.allowAsyncCompilation = false;
            Physics.SyncTransforms();
            string folder = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Prints");
            Directory.CreateDirectory(folder);

            // Centro da cratera: (330, 135) no mundo
            var center = new Vector3(330f, 0f, 135f);
            s_Fallback = Ground(center + new Vector3(0f, 0f, 16f)).y;
            (string Name, Vector3 Offset, float Height, Vector3 LookOffset, float LookHeight, float Fov)[] shots =
            {
                ("Jogador", new Vector3(4f, 0f, -4f), 1.8f, new Vector3(0.5f, 0f, 4f), 2.2f, 75f),
                ("Jogador_Capsula", new Vector3(4f, 0f, -4f), 1.8f, new Vector3(-0.5f, 0f, 0f), 2.6f, 75f),
                ("Rampa", new Vector3(1f, 0f, 6f), 1.8f, new Vector3(1.4f, 0f, 16f), 3f, 75f),
                ("Beira_Norte", new Vector3(2f, 0f, 16.5f), 1.8f, new Vector3(0f, 0f, 0f), -2.5f, 75f),
                ("Beira_Leste", new Vector3(15f, 0f, -3f), 1.8f, new Vector3(0f, 0f, 0f), -2.5f, 75f),
                ("Alto", new Vector3(10f, 0f, -26f), 22f, new Vector3(0f, 0f, 0f), -2f, 60f),
                ("Trilha_Plato", new Vector3(-4f, 0f, 34f), 1.8f, new Vector3(-16f, 0f, 60f), 1.2f, 75f),
                ("Penhasco_De_Cima", new Vector3(-26f, 0f, 96f), 1.8f, new Vector3(-10f, 0f, 150f), -30f, 75f),
                ("Penhasco_De_Baixo", new Vector3(6f, 0f, 150f), 1.8f, new Vector3(-20f, 0f, 104f), 26f, 75f),
                ("Vale_Ruinas", new Vector3(12f, 0f, 160f), 1.8f, new Vector3(30f, 0f, 195f), 1.5f, 75f),
            };

            var go = new GameObject("Camera_Fotos") { hideFlags = HideFlags.HideAndDontSave };
            var camera = go.AddComponent<Camera>();
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 1500f;
            var target = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
            var image = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            camera.targetTexture = target;
            foreach (var shot in shots)
            {
                Vector3 eye = Ground(center + shot.Offset) + Vector3.up * shot.Height;
                Vector3 look = Ground(center + shot.LookOffset) + Vector3.up * shot.LookHeight;
                if (shot.LookHeight < -20f || shot.LookHeight > 20f)
                    look = eye + (center + shot.LookOffset - (center + shot.Offset)) + Vector3.up * shot.LookHeight;
                camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye));
                camera.fieldOfView = shot.Fov;
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                image.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(folder, $"Bosque_{shot.Name}.png"), image.EncodeToPNG());
            }

            // Penhasco (posições no mundo): olho 1,8 m acima do chão, olhando para um ponto 'Rise' metros acima dele
            (string Name, float X, float Z, float LookX, float LookZ, float Rise)[] cliff =
            {
                ("Beira_Penhasco", 303f, 243f, 300f, 300f, -14f),
                ("Beira_Cachoeira", 299f, 251f, 262f, 248f, -12f),
                ("Chegada_Escada", 310f, 229f, 317f, 236f, -1f),
                ("Escada_Topo", 316.5f, 235f, 340f, 235f, -9f),
                ("Escada_Patamar_A", 345f, 237f, 322f, 240f, -9f),
                ("Escada_Patamar_B", 317f, 242f, 262f, 250f, -6f),
                ("Escada_Lance_3", 338f, 245f, 322f, 245f, -6f),
                ("Escada_De_Baixo", 319f, 262f, 334f, 240f, 22f),
                ("Vale_Cachoeira", 322f, 266f, 262f, 246f, 14f),
                ("Acampamento", 319f, 256f, 333f, 264f, -2f),
                ("Acampamento_Trilha", 320f, 272f, 330f, 260f, -1f),
            };
            foreach (var shot in cliff)
            {
                Vector3 eye = Ground(new Vector3(shot.X, 0f, shot.Z)) + Vector3.up * 1.8f;
                var look = new Vector3(shot.LookX, eye.y + shot.Rise, shot.LookZ);
                camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye));
                camera.fieldOfView = 75f;
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                image.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(folder, $"Bosque_{shot.Name}.png"), image.EncodeToPNG());
            }

            camera.targetTexture = null;
            Object.DestroyImmediate(go);
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(image);
            Debug.Log($"[Ícaro] Fotos da área inicial do Bosque em {folder}");
        }

        static Vector3 Ground(Vector3 p) =>
            Physics.Raycast(new Vector3(p.x, 200f, p.z), Vector3.down, out RaycastHit hit, 400f, ~0,
                QueryTriggerInteraction.Ignore)
                ? hit.point
                : new Vector3(p.x, s_Fallback, p.z);   // chão sem colisão (longe do caminho): a altura do platô

        static float s_Fallback;
    }
}
