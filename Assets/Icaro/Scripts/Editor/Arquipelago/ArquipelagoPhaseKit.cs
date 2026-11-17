using System.Collections.Generic;
using MeshData = Icaro.EditorTools.GridSceneKit.MeshData;
using UnityEditor;
using UnityEngine;

namespace Icaro.EditorTools
{
    // Peças comuns das fases novas do Arquipélago (Bairro Inclinado, Ilha Rachada, Palácio Afogado, Santuário dos
    // Guardiões) e das travessias: áreas reservadas (a cobertura sorteada e os tufos não entram nelas), pontos de
    // spawn extras, escadas retas em qualquer direção, guarda-corpos e anéis em pé que giram devagar
    public static partial class ArquipelagoBuilder
    {
        // Retângulos girados (centro em metros, meia largura e meio comprimento, giro em graus) ocupados por peças das
        // fases: BuildCover e PlaceDecor não põem nada dentro
        static readonly List<(Vector2 center, Vector2 half, float yaw)> s_Reserved =
            new List<(Vector2, Vector2, float)>();

        // Pontos de spawn extras por arena (em cima de telhados, galerias, terraços), testados antes das células
        static readonly Dictionary<int, List<Vector3>> s_ExtraSpawns = new Dictionary<int, List<Vector3>>();

        static void ResetPhaseKit()
        {
            s_Reserved.Clear();
            s_ExtraSpawns.Clear();
            RuinMesh.ClearNoMoss();
        }

        static void Reserve(Vector3 center, Vector2 half, float yaw) =>
            s_Reserved.Add((new Vector2(center.x, center.z), half, yaw));

        static bool IsReserved(Vector3 p, float margin)
        {
            foreach ((Vector2 center, Vector2 half, float yaw) in s_Reserved)
            {
                Vector3 local = Quaternion.Euler(0f, -yaw, 0f) * new Vector3(p.x - center.x, 0f, p.z - center.y);
                if (Mathf.Abs(local.x) < half.x + margin && Mathf.Abs(local.z) < half.y + margin)
                    return true;
            }

            return false;
        }

        static void AddSpawn(int arena, Vector3 p)
        {
            if (!s_ExtraSpawns.TryGetValue(arena, out List<Vector3> list))
                s_ExtraSpawns[arena] = list = new List<Vector3>();
            list.Add(p);
        }

        static List<Vector3> ExtraSpawns(int arena) =>
            s_ExtraSpawns.TryGetValue(arena, out List<Vector3> list) ? list : null;

        // Escada reta: 'top' é o meio da beira de cima (na altura 'high'), 'down' a direção em que ela desce até
        // 'low'. Degraus maciços até 0,3 m abaixo do pé, muretas inclinadas dos lados (opcionais) e a rampa invisível
        // rente às quinas. Devolve o pé da escada (meio da beira de baixo).
        static Vector3 Stairs(RuinMesh mesh, Vector3 top, Vector3 down, float low, float high, float width,
            bool walls = true, float bottom = float.NaN)
        {
            Vector3 result = default;
            AutoPiece("Escada", top, () => result = StairsBody(mesh, top, down, low, high, width, walls, bottom));
            return result;
        }

        static Vector3 StairsBody(RuinMesh mesh, Vector3 top, Vector3 down, float low, float high, float width,
            bool walls = true, float bottom = float.NaN)
        {
            down.y = 0f;
            down.Normalize();
            int steps = Mathf.Max(2, Mathf.RoundToInt((high - low) / k_StairRise));
            float rise = (high - low) / steps, depth = k_StairDepth;
            Vector3 start = new Vector3(top.x, high, top.z);
            Vector3 right = Vector3.Cross(Vector3.up, down);
            Quaternion rotation = Quaternion.LookRotation(right, Vector3.up);
            float floor = float.IsNaN(bottom) ? low - 0.3f : bottom;
            for (int k = 0; k < steps; k++)
            {
                float y = high - (k + 1) * rise;
                if (k == steps - 1)
                    break;   // o último degrau é o chão de baixo
                Vector3 c = start + down * (depth * (k + 0.5f));
                BlockMesh.ChamferBox(mesh.Pick(), new Vector3(c.x, (y + floor) * 0.5f, c.z),
                    new Vector3(depth, y - floor, width), rotation, 0.06f);
            }

            Vector3 foot = start + down * (depth * steps) + Vector3.up * (low - high);
            StairRamp(start, foot, width);
            if (walls)
            {
                Vector3 last = start + down * (depth * (steps - 1)) + Vector3.up * (low - high);
                foreach (float s in new[] { -1f, 1f })
                {
                    Vector3 offset = right * s * (width * 0.5f + 0.25f) + Vector3.up * 0.5f;
                    Slope(mesh.Pick(), last + offset, start + offset, 0.5f);
                    ArquipelagoRuinKit.Pillar(mesh.Pick(), last + right * s * (width * 0.5f + 0.25f) + Vector3.up * 0.45f,
                        new Vector2(0.7f, 0.7f), 0.9f, rotation, 0.1f);
                }
            }

            s_ConnectionPoints.AddRange(new[] { start, foot });
            return foot;
        }

        // Guarda-corpo de balaústres entre dois pontos (no chão onde ele fica): meio-fio, balaústres a cada ~0,75 m e
        // corrimão; 'broken' (0 a 1) é a chance de faltar um trecho de 3 m
        static void Railing(RuinMesh mesh, Vector3 a, Vector3 b, System.Random random, float broken = 0.15f) =>
            AutoPiece("Balaustrada", (a + b) * 0.5f, () => RailingBody(mesh, a, b, random, broken));

        static void RailingBody(RuinMesh mesh, Vector3 a, Vector3 b, System.Random random, float broken = 0.15f)
        {
            Vector3 flat = b - a;
            float length = flat.magnitude;
            if (length < 0.5f)
                return;
            Quaternion rotation = Quaternion.LookRotation(flat / length, Vector3.up);
            int pieces = Mathf.Max(1, Mathf.RoundToInt(length / 3f));
            for (int i = 0; i < pieces; i++)
            {
                if (random.NextDouble() < broken)
                    continue;
                float s0 = length * i / pieces, s1 = length * (i + 1) / pieces, size = s1 - s0;
                Vector3 m = a + flat / length * ((s0 + s1) * 0.5f);
                BlockMesh.Box(mesh.Pick(), m + Vector3.up * 0.1f, new Vector3(0.45f, 0.2f, size - 0.05f), rotation);
                int posts = Mathf.Max(2, Mathf.FloorToInt(size / 0.75f));
                for (int k = 0; k < posts; k++)
                {
                    float along = (k + 0.5f) / posts - 0.5f;
                    BlockMesh.Box(mesh.Pick(), m + rotation * Vector3.forward * (along * size) + Vector3.up * 0.55f,
                        new Vector3(0.2f, 0.7f, 0.2f), rotation);
                }

                if (random.NextDouble() < 0.85)
                    BlockMesh.ChamferBox(mesh.Pick(), m + Vector3.up * 1f, new Vector3(0.38f, 0.22f, size - 0.15f),
                        rotation, 0.06f);
            }
        }

        // Laje de piso (topo em 'top'), retângulo girado; entra na máscara das lajes quando é grande
        static void Slab(MeshData mesh, Vector3 center, float top, Vector2 size, float yaw, float thick = 0.5f)
        {
            BlockMesh.ChamferBox(mesh, new Vector3(center.x, top - thick * 0.5f, center.z),
                new Vector3(size.x, thick, size.y), Quaternion.Euler(0f, yaw, 0f), 0.08f);
        }

        // Janela ou porta escura numa face: caixa rasa 3 cm à frente da face (sem faces no mesmo plano)
        static void Opening(RuinMesh mesh, Vector3 faceCenter, Vector3 outward, Vector2 size)
        {
            outward.Normalize();
            Quaternion rotation = Quaternion.LookRotation(outward, Vector3.up);
            BlockMesh.Box(mesh.Dark, faceCenter + outward * 0.03f, new Vector3(size.x, size.y, 0.06f), rotation);
        }

        // Anel em pé que gira devagar em volta do próprio eixo ('normal'), num objeto próprio (sem marca de estático)
        // com SlowRotation: o ensaio do portal no Santuário. Sem colisão (é cenário).
        static Transform RotatingRing(Transform parent, string name, Vector3 center, Vector3 normal, float radius,
            float thickness, float width, float gap, float speed, int seed)
        {
            var random = new System.Random(seed);
            var ring = new GameObject("AnelGirando_" + name).transform;
            ring.SetParent(parent, false);
            ring.position = center;
            ring.rotation = Quaternion.LookRotation(normal, Vector3.up);
            var mesh = new RuinMesh(seed);
            float start = (float)random.NextDouble() * 360f;
            var zero = new Vector3(Mathf.Cos(start * Mathf.Deg2Rad), Mathf.Sin(start * Mathf.Deg2Rad), 0f);
            ArquipelagoRuinKit.RichRing(mesh, Vector3.zero, Vector3.forward, zero, radius, thickness, width, 0f,
                360f - gap, random, gap > 0f, gap > 0f, 1e6f, 3);
            int teeth = Mathf.Max(6, Mathf.RoundToInt(radius * 1.2f));
            for (int k = 0; k < teeth; k++)
            {
                float a = k * Mathf.PI * 2f / teeth;
                float offset = Mathf.Repeat(a * Mathf.Rad2Deg - start, 360f);
                if (gap > 0f && (offset < 6f || offset > 360f - gap - 6f))
                    continue;
                var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                BlockMesh.ChamferBox(mesh.Pick(), dir * (radius + thickness * 0.5f + 0.2f),
                    new Vector3(thickness * 0.4f, thickness * 0.4f, width * 0.7f),
                    Quaternion.LookRotation(Vector3.forward, dir), 0.05f);
            }

            CreateRuin(ring.name, mesh, s_Materials.StoneTones, ring, false, -1000f, 2f);
            foreach (Transform child in ring.GetComponentsInChildren<Transform>())
                GameObjectUtility.SetStaticEditorFlags(child.gameObject, 0);
            var spin = ring.gameObject.AddComponent<SlowRotation>();
            spin.Axis = normal.normalized;
            spin.DegreesPerSecond = speed;
            spin.Bob = 0f;
            return ring;
        }

        // Ponto de entrada de uma arena: o fim da ligação do lado dela, 1,5 m para dentro
        static void Door(Vector3 from, Vector3 to, out Vector3 door, out Vector3 forward)
        {
            forward = Vector3.ProjectOnPlane(to - from, Vector3.up).normalized;
            door = to + forward * 1.5f;
        }

        // Ponto de saída de uma arena: o começo da ligação, 1,5 m para dentro dela
        static void Exit(Vector3 from, Vector3 to, out Vector3 exit, out Vector3 forward)
        {
            forward = Vector3.ProjectOnPlane(to - from, Vector3.up).normalized;
            exit = from - forward * 1.5f;
        }
    }
}
