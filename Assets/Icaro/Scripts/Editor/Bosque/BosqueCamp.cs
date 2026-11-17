using System.Collections.Generic;
using UnityEngine;
using Paint = Icaro.EditorTools.GridTextureKit.Paint;

namespace Icaro.EditorTools
{
    // Acampamento da missão anterior (etapa 3 da área inicial, 2026-11-16): ao lado da trilha do vale, logo depois do
    // pé da escadaria, o que sobrou da expedição que veio antes do ÍCARO-9: barraca desabada, fogueira apagada, caixas
    // de suprimento, antena tombada, bancada e gerador, tudo apagado e com musgo. Modelos do Blender
    // (ArteFonte/Bosque/Acampamento/acampamento.py, FBX PR_Acamp_* em Models/Bosque).
    public static partial class BosqueBuilder
    {
        // Peças do acampamento: modelo, posição (x à direita de quem vem pela trilha, z para longe dela; metros), giro
        // (graus, em volta do eixo vertical, somado ao giro de frente para a trilha) e colisão
        static readonly (string Model, Vector2 Offset, float Yaw, bool Collider)[] k_CampPieces =
        {
            ("PR_Acamp_Barraca", new Vector2(3.0f, 2.0f), 200f, true),
            ("PR_Acamp_Fogueira", new Vector2(-1.5f, -0.5f), 0f, false),
            ("PR_Acamp_Caixas", new Vector2(2.8f, -3.0f), 160f, true),
            ("PR_Acamp_Antena", new Vector2(-0.8f, 3.6f), 30f, false),
            ("PR_Acamp_Bancada", new Vector2(-3.4f, 2.0f), 250f, true),
            ("PR_Acamp_Gerador", new Vector2(5.6f, -0.6f), 110f, true),
        };

        const float k_CampRadius = 8.5f;
        static Vector3? s_CampCenter;

        static void BuildCamp()
        {
            s_CampCenter = null;
            PathSpec trail = s_Paths.Find(spec => spec.Name == "Queda_1");
            if (trail?.Samples == null || trail.Samples.Count < 10)
                return;

            // ~14 m trilha adentro, 10 m para o lado de fora do penhasco (o do norte e do leste)
            int index = 0;
            float walked = 0f;
            for (; index + 1 < trail.Samples.Count && walked < 14f; index++)
                walked += Vector2.Distance(trail.Samples[index], trail.Samples[index + 1]) * k_Cell;
            Vector2 along = (trail.Samples[Mathf.Min(index + 1, trail.Samples.Count - 1)] - trail.Samples[Mathf.Max(index - 1, 0)])
                .normalized;
            var side = new Vector2(along.y, -along.x);
            if (side.x + side.y < 0f)
                side = -side;

            Vector3 center = default;
            bool found = false;
            foreach (float distance in new[] { 10f, 12f, 14f, 9f })
            {
                center = OnSurface(CellToWorld(trail.Samples[index] + side * (distance / k_Cell)));
                if (CampFits(center))
                {
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                Debug.LogWarning("[Ícaro] Bosque: o acampamento não coube ao lado da trilha Queda_1.");
                return;
            }

            s_CampCenter = center;
            var root = new GameObject("Acampamento").transform;
            root.SetParent(s_World, false);
            root.position = center;
            Dictionary<string, Material> materials = CampMaterials();
            // De frente para a trilha: o +z local das peças (a frente, -Y no Blender) olha para ela
            var toTrail = new Vector3(-side.x, 0f, -side.y);
            Quaternion facing = Quaternion.LookRotation(toTrail);
            Vector3 right = facing * Vector3.right, away = -toTrail;
            int placed = 0;
            foreach ((string model, Vector2 offset, float yaw, bool collider) in k_CampPieces)
            {
                Vector3 p = OnSurface(center + right * offset.x + away * offset.y);
                if (PathDistance(p) < 4.2f)
                    continue;
                GameObject piece = PlaceModel(model, p + Vector3.down * 0.04f, facing * Quaternion.Euler(0f, yaw, 0f), 1f, root,
                    materials, collider);
                if (!piece)
                    continue;
                ManualAdjustmentsTool.Register(piece, model);
                placed++;
            }

            BlockTrees(center, k_CampRadius + 1f);
            Debug.Log($"[Ícaro] Bosque: acampamento em {center}, {placed} peças.");
        }

        // Cabe: chão fora das salas, da água e das encostas íngremes, longe da trilha e sem desnível grande
        static bool CampFits(Vector3 center)
        {
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI / 6f;
                for (float r = 0f; r <= k_CampRadius; r += k_CampRadius * 0.5f)
                {
                    Vector3 p = center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                    int x = Mathf.FloorToInt(p.x / k_Cell), z = Mathf.FloorToInt(p.z / k_Cell);
                    if (!InMap(x, z) || s_Owner[x, z] != 0 || IsWater(s_Kind[x, z]) || Steep(x, z) || RampAt(x, z))
                        return false;
                    if (Mathf.Abs(SurfaceAt(p.x, p.z) - center.y) > 1.2f)
                        return false;
                }
            }

            return PathDistance(center) >= 7f;
        }

        static bool InCamp(Vector3 p) => s_CampCenter.HasValue &&
            new Vector2(p.x - s_CampCenter.Value.x, p.z - s_CampCenter.Value.z).sqrMagnitude < k_CampRadius * k_CampRadius;

        // Os materiais da cápsula (mesma família) e os do acampamento: lona laranja desbotada, musgo, pedra, cinza e
        // carvão (64 px = 4 m, como a UV dos modelos)
        static Dictionary<string, Material> CampMaterials()
        {
            Dictionary<string, Material> materials = CapsuleMaterials();
            materials["MAT_Lona"] = GridTextureKit.Surface("Bosque_Acamp_Lona", PaintCanvas(), Color.black);
            materials["MAT_Musgo"] = GridTextureKit.Surface("Bosque_Acamp_Musgo",
                PaintMottled(911, new Color(0.11f, 0.27f, 0.25f), new Color(0.2f, 0.42f, 0.36f), 0.35f), Color.black);
            materials["MAT_Pedra"] = GridTextureKit.Surface("Bosque_Acamp_Pedra",
                PaintMottled(912, new Color(0.27f, 0.26f, 0.31f), new Color(0.38f, 0.37f, 0.42f), 0.25f), Color.black);
            materials["MAT_Cinza"] = GridTextureKit.Surface("Bosque_Acamp_Cinza",
                PaintMottled(913, new Color(0.19f, 0.18f, 0.19f), new Color(0.3f, 0.29f, 0.29f), 0.3f), Color.black);
            materials["MAT_Carvao"] = GridTextureKit.Surface("Bosque_Acamp_Carvao",
                PaintMottled(914, new Color(0.06f, 0.05f, 0.05f), new Color(0.16f, 0.12f, 0.1f), 0.2f), Color.black);
            return materials;
        }

        // Lona: trama de dois tons, costuras a cada 16 px, manchas de lama e musgo subindo da barra
        static Paint PaintCanvas()
        {
            var cloth = new Color(0.6f, 0.36f, 0.17f);
            Paint p = GridTextureKit.Tile(64, 64, 915, cloth);
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                Color c = cloth * (0.92f + 0.14f * BosqueGroundArt.Fbm(x, y, 9, 915));
                if ((x + y) % 2 == 0)
                    c *= 0.95f;
                if (x % 16 == 0 || y % 16 == 0)
                    c *= 0.72f;
                float dirt = BosqueGroundArt.Fbm(x, y, 6, 916);
                if (dirt > 0.66f)
                    c = Color.Lerp(c, new Color(0.24f, 0.2f, 0.16f), 0.55f);
                else if (dirt < 0.24f)
                    c = Color.Lerp(c, new Color(0.14f, 0.3f, 0.26f), 0.6f);
                c.a = 1f;
                p.Set(x, y, c);
            }

            return p;
        }

        static Paint PaintMottled(int seed, Color dark, Color light, float speckle)
        {
            Paint p = GridTextureKit.Tile(64, 64, seed, dark);
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                float n = BosqueGroundArt.Fbm(x, y, 7, seed);
                Color c = Color.Lerp(dark, light, Mathf.Floor(n * 4f) / 3f);
                if (BosqueGroundArt.Hash(x, y, seed + 1) < speckle * 0.25f)
                    c *= 0.8f;
                c.a = 1f;
                p.Set(x, y, c);
            }

            return p;
        }
    }
}
