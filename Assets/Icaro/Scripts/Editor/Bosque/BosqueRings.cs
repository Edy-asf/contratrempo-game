using System.Collections.Generic;
using UnityEngine;
using MeshData = Icaro.EditorTools.GridSceneKit.MeshData;
using Paint = Icaro.EditorTools.GridTextureKit.Paint;

namespace Icaro.EditorTools
{
    // Clareira de Anéis (sala 8, chefe), detalhe pedido pelo usuário em 2026-11-16. As células de laje continuam as
    // mesmas (alturas, rampas, poleiros, ChefeSpawn); só deixam de ser desenhadas e viram capim por baixo de:
    // - o degrau de 1,2 m em volta: um muro de arrimo curvo de cantaria (soco, duas fiadas e capa), que esconde a beira
    //   em degraus das células e abre nas portas e nas rampas;
    // - os anéis do chão: arcos de lajes curvas de verdade, com falhas, umas levantadas, e runas gastas;
    // - o meio: um relógio de sol baixo e partido (Kairós), de mostrador com as horas e o gnômon quebrado;
    // - um círculo de menires talhados com espirais em cima do degrau, três trílitos com lintel e alguns caídos (no
    //   lugar das pedras em pé de antes, que continuam sorteadas numa malha descartada);
    // - a toca do Pé-de-Musgo no degrau a noroeste, fora do caminho da luta: terra revirada, a cama de musgo amassado,
    //   ossos espalhados e marcas de garra num menir.
    // Sorteio próprio: o resto do mapa nasce igual.
    public static partial class BosqueBuilder
    {
        // Terra revirada (cor do vértice G no chão): centros no mundo e raios
        static readonly List<(Vector2 center, float radius)> s_Turned = new List<(Vector2, float)>();

        static float TurnedAt(int cx, int cz)
        {
            var p = new Vector2(cx * k_Cell, cz * k_Cell);
            float best = 0f;
            foreach ((Vector2 center, float radius) in s_Turned)
            {
                float d = Vector2.Distance(p, center) / radius;
                float noise = (Mathf.PerlinNoise(p.x * 0.3f + 11f, p.y * 0.3f + 7f) - 0.5f) * 0.6f;
                best = Mathf.Max(best, Mathf.Clamp01((1f - d + noise) * 2.5f));
            }

            return best;
        }

        const float k_LairAngle = 128f;   // graus, no sentido da elipse da sala (0 = leste, 90 = norte)

        // Ponto da elipse da sala em 'q' (fração do raio) e 'angle' (graus), na altura 'y' acima da base
        static Vector3 RingPoint(Arena a, float q, float angle, float y)
        {
            float t = angle * Mathf.Deg2Rad;
            return Spot(a, Mathf.Cos(t) * a.RadiusX * q, Mathf.Sin(t) * a.RadiusZ * q, y);
        }

        // Tangente (no sentido do ângulo) e normal para fora da elipse, no plano
        static void RingFrame(Arena a, float angle, out Vector3 tangent, out Vector3 outward)
        {
            float t = angle * Mathf.Deg2Rad;
            tangent = new Vector3(-Mathf.Sin(t) * a.RadiusX, 0f, Mathf.Cos(t) * a.RadiusZ).normalized;
            outward = new Vector3(Mathf.Cos(t) * a.RadiusZ, 0f, Mathf.Sin(t) * a.RadiusX).normalized;
        }

        // Metros por grau ao longo da elipse em 'q', e metros por unidade de q na direção para fora
        static float RingArc(Arena a, float q, float angle)
        {
            float t = angle * Mathf.Deg2Rad;
            return q * k_Cell * Mathf.Deg2Rad *
                   Mathf.Sqrt(Mathf.Pow(a.RadiusX * Mathf.Sin(t), 2f) + Mathf.Pow(a.RadiusZ * Mathf.Cos(t), 2f));
        }

        static float RingRadial(Arena a, float angle)
        {
            float t = angle * Mathf.Deg2Rad;
            return k_Cell * Mathf.Sqrt(Mathf.Pow(a.RadiusX * Mathf.Cos(t), 2f) + Mathf.Pow(a.RadiusZ * Mathf.Sin(t), 2f));
        }

        // Chamado no fim do ShapeRings (antes do terreno): as lajes viram capim e a toca ganha a terra revirada
        static void CoverRings(Arena a)
        {
            foreach (Vector2Int cell in Cells(a))
            {
                if (s_Kind[cell.x, cell.y] == Kind.Stone)
                    Cover(cell.x, cell.y, 1);
            }

            Vector3 lair = RingPoint(a, 0.94f, k_LairAngle, 0f);
            s_Turned.Add((new Vector2(lair.x, lair.z), 5.5f));
            // A entrada do chefe arrasta terra até o meio, pouca
            Vector3 center = Spot(a, 0f, 0f, 0f);
            s_Turned.Add((new Vector2(center.x, center.z), 3.2f));
        }

        // Ângulos onde nada fica em cima do degrau: portas (norte e sul), rampas (leste e oeste) e poleiros
        static bool RingBlocked(Arena a, float angle, float clearance, bool perches)
        {
            if (Mathf.Abs(Mathf.DeltaAngle(angle, 0f)) < clearance + 8f || Mathf.Abs(Mathf.DeltaAngle(angle, 180f)) < clearance + 8f)
                return true;
            if (Mathf.Abs(Mathf.DeltaAngle(angle, 90f)) < clearance + 8f || Mathf.Abs(Mathf.DeltaAngle(angle, 270f)) < clearance + 8f)
                return true;
            if (perches)
            {
                foreach (Vector2 p in new[] { new Vector2(-0.9f, 0.35f), new Vector2(0.9f, -0.35f), new Vector2(0.62f, 0.7f),
                             new Vector2(-0.62f, -0.7f) })
                {
                    float pa = Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg;
                    if (Mathf.Abs(Mathf.DeltaAngle(angle, pa)) < clearance + 10f)
                        return true;
                }
            }

            return false;
        }

        // A célula da porta (as portas do degrau são as colunas a até 2,5 células do meio)
        static bool RingDoor(Arena a, Vector3 p) =>
            Mathf.Abs(p.x / k_Cell - a.Center.x - 0.5f) <= 3.0f;

        static void DetailRings(Arena a)
        {
            System.Random saved = s_Random;
            s_Random = new System.Random(5221);
            try
            {
                Vector3 center = Spot(a, 0f, 0f, 0f);
                Piece("Aneis_Muro_Arrimo", center, () => RetainingRing(a));
                Piece("Aneis_Lajes", center, () => FloorRing(a, 0.33f, 0.07f, 3));
                Piece("Aneis_Lajes", center, () => FloorRing(a, 0.63f, 0.07f, 4));
                Piece("Aneis_Lajes", center, () => FloorRing(a, 0.105f, 0.035f, 0));
                Piece("Relogio_Sol", center, () => Sundial(a));
                Menhirs(a);
                Piece("Toca", RingPoint(a, 0.95f, k_LairAngle, k_RingStep), () => Lair(a));
            }
            finally
            {
                s_Random = saved;
            }
        }

        // Muro de arrimo do degrau: soco no chão, duas fiadas curvas de blocos e a capa; abre nas portas e nas rampas
        static void RetainingRing(Arena a)
        {
            float angle = 0f;
            while (angle < 360f)
            {
                float length = R(1.5f, 2.3f);
                float step = length / RingArc(a, 0.8f, angle);
                float mid = angle + step * 0.5f;
                angle += step;
                Vector3 probe = RingPoint(a, 0.84f, mid, 0f);
                bool ramp = Mathf.Abs(Mathf.DeltaAngle(mid, 0f)) < 9f || Mathf.Abs(Mathf.DeltaAngle(mid, 180f)) < 9f;
                if (ramp || RingDoor(a, probe))
                    continue;
                RingFrame(a, mid, out Vector3 tangent, out Vector3 outward);
                Quaternion yaw = Quaternion.LookRotation(tangent) * Quaternion.Euler(0f, R(-1.2f, 1.2f), 0f);
                float radial = RingRadial(a, mid);

                // Soco: de q 0,775 a 0,83, topo a 0,35 m
                Vector3 socle = RingPoint(a, 0.8025f, mid, 0.35f * 0.5f - 0.3f);
                BlockMesh.ChamferBox(s_Ruins.Pick(), socle, new Vector3(0.055f * radial, 0.65f, length - 0.05f),
                    yaw * Quaternion.Euler(0f, 90f, 0f), 0.06f);
                // Duas fiadas de q 0,797 a 0,89 (a beira das células fica atrás delas)
                float bottom = 0.35f, joint = 0.35f + (k_RingStep - 0.35f) * R(0.45f, 0.55f);
                foreach ((float y0, float y1, float inset) in new[] { (bottom, joint, 0f), (joint, k_RingStep + 0.02f, 0.004f) })
                {
                    float q0 = 0.797f + inset, q1 = 0.89f;
                    Vector3 c = RingPoint(a, (q0 + q1) * 0.5f, mid, (y0 + y1) * 0.5f) + outward * R(-0.02f, 0.02f);
                    BlockMesh.ChamferBox(s_Ruins.Pick(), c, new Vector3((q1 - q0) * radial, y1 - y0 - 0.02f, length - 0.05f),
                        yaw * Quaternion.Euler(0f, 90f, 0f), 0.05f);
                }

                // Capa saliente (às vezes caída no chão, na frente)
                Vector3 cap = RingPoint(a, 0.835f, mid, k_RingStep + 0.1f);
                if (s_Random.NextDouble() < 0.12)
                {
                    Vector3 fallen = RingPoint(a, R(0.73f, 0.76f), mid, 0.18f);
                    BlockMesh.ChamferBox(s_Ruins.Pick(), fallen, new Vector3(0.09f * radial * 0.6f, 0.22f, length * 0.9f),
                        yaw * Quaternion.Euler(R(-8f, 8f), 90f + R(-25f, 25f), R(-8f, 8f)), 0.05f);
                }
                else
                    BlockMesh.ChamferBox(s_Ruins.Pick(), cap, new Vector3(0.075f * radial, 0.18f, length - 0.04f),
                        yaw * Quaternion.Euler(0f, 90f, 0f), 0.05f);

                if (s_Random.NextDouble() < 0.18)
                    ArquipelagoRuinKit.HangVine(RingPoint(a, 0.795f, mid, k_RingStep + 0.15f) - outward * 0.06f, -outward,
                        s_Random, R(0.6f, 0.9f));
            }
        }

        // Um anel de lajes curvas no chão em 'q', 'width' em fração do raio; uma runa gasta a cada 'runes' lajes
        static void FloorRing(Arena a, float q, float width, int runes)
        {
            float angle = R(0f, 20f), end = angle + 360f;
            int n = 0;
            while (angle < end)
            {
                float length = R(1.4f, 2.2f);
                float step = length / RingArc(a, q, angle);
                float mid = angle + step * 0.5f;
                angle += step;
                n++;
                if (s_Random.NextDouble() < 0.13)
                    continue;
                RingFrame(a, mid, out Vector3 tangent, out _);
                float radial = RingRadial(a, mid);
                float lift = s_Random.NextDouble() < 0.1 ? R(0.06f, 0.14f) : R(0f, 0.025f);
                float tilt = lift > 0.05f ? 7f : 1.2f;
                Quaternion yaw = Quaternion.LookRotation(tangent) * Quaternion.Euler(R(-tilt, tilt), 90f + R(-2f, 2f), R(-tilt, tilt));
                float top = 0.07f + lift;
                Vector3 c = RingPoint(a, q + R(-0.004f, 0.004f), mid, top - 0.18f);
                BlockMesh.ChamferBox(s_Ruins.Pick(), c, new Vector3(width * radial - 0.08f, 0.36f, length - 0.07f), yaw, 0.05f);

                if (runes > 0 && n % runes == 0 && lift < 0.05f)
                    Rune(c + Vector3.up * 0.18f, yaw, Mathf.Min(width * radial, length) * 0.55f);
            }
        }

        // Runa gasta: três traços escuros 3 cm acima da laje, numa das formas de Kairós (ampulheta, ponteiros, espiral)
        static void Rune(Vector3 top, Quaternion yaw, float size)
        {
            MeshData dark = s_Ruins.Dark;
            Vector3 right = yaw * Vector3.right, fwd = yaw * Vector3.forward;
            void Stroke(Vector2 from, Vector2 to)
            {
                Vector3 p0 = top + (right * from.x + fwd * from.y) * size * 0.5f;
                Vector3 p1 = top + (right * to.x + fwd * to.y) * size * 0.5f;
                Vector3 along = p1 - p0;
                if (along.sqrMagnitude < 1e-4f)
                    return;
                BlockMesh.Box(dark, (p0 + p1) * 0.5f + Vector3.up * 0.01f, new Vector3(0.06f, 0.04f, along.magnitude + 0.06f),
                    Quaternion.LookRotation(along.normalized));
            }

            switch (s_Random.Next(3))
            {
                case 0:
                    Stroke(new Vector2(-0.6f, 0.8f), new Vector2(0.6f, -0.8f));
                    Stroke(new Vector2(0.6f, 0.8f), new Vector2(-0.6f, -0.8f));
                    Stroke(new Vector2(-0.6f, 0.8f), new Vector2(0.6f, 0.8f));
                    Stroke(new Vector2(-0.6f, -0.8f), new Vector2(0.6f, -0.8f));
                    break;
                case 1:
                    for (int k = 0; k < 8; k++)
                    {
                        float t0 = k * 45f * Mathf.Deg2Rad, t1 = (k + 1) * 45f * Mathf.Deg2Rad;
                        Stroke(new Vector2(Mathf.Cos(t0), Mathf.Sin(t0)) * 0.85f, new Vector2(Mathf.Cos(t1), Mathf.Sin(t1)) * 0.85f);
                    }

                    Stroke(Vector2.zero, new Vector2(0f, 0.65f));
                    Stroke(Vector2.zero, new Vector2(0.45f, -0.1f));
                    break;
                default:
                    Vector2 last = Vector2.zero;
                    for (int k = 1; k <= 10; k++)
                    {
                        float t = k * 0.7f, r = k * 0.09f;
                        var p = new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * r;
                        Stroke(last, p);
                        last = p;
                    }

                    break;
            }
        }

        // Relógio de sol no meio: plataforma oitavada baixa (0,55 m), mostrador com as doze marcas e o gnômon partido
        static void Sundial(Arena a)
        {
            Vector3 c = Spot(a, 0f, 0f, 0f);
            float ground = SurfaceAt(c.x, c.z);
            c.y = ground;
            BlockMesh.Prism(s_Ruins.Pick(), c + Vector3.down * 0.3f, Vector3.up, 0.62f, 2.9f, 8, 22.5f);
            BlockMesh.Prism(s_Ruins.Pick(), c + Vector3.up * 0.32f, Vector3.up, 0.22f, 2.4f, 8, 22.5f);
            float dial = 0.54f;
            for (int k = 0; k < 12; k++)
            {
                float t = k * 30f * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Sin(t), 0f, Mathf.Cos(t));
                float length = k % 3 == 0 ? 0.6f : 0.35f;
                BlockMesh.Box(s_Ruins.Dark, c + dir * (1.85f - length * 0.5f) + Vector3.up * (dial + 0.01f),
                    new Vector3(k % 3 == 0 ? 0.12f : 0.07f, 0.04f, length), Quaternion.LookRotation(dir));
            }

            // Anel de dentro do mostrador e uma rachadura atravessando
            for (int k = 0; k < 16; k++)
            {
                float t0 = k * 22.5f * Mathf.Deg2Rad, t1 = (k + 1) * 22.5f * Mathf.Deg2Rad;
                Vector3 p0 = c + new Vector3(Mathf.Sin(t0), 0f, Mathf.Cos(t0)) * 0.9f, p1 = c + new Vector3(Mathf.Sin(t1), 0f, Mathf.Cos(t1)) * 0.9f;
                BlockMesh.Box(s_Ruins.Dark, (p0 + p1) * 0.5f + Vector3.up * (dial + 0.01f), new Vector3(0.05f, 0.04f, Vector3.Distance(p0, p1) + 0.04f),
                    Quaternion.LookRotation((p1 - p0).normalized));
            }

            Vector3 crack = c;
            for (int k = 0; k < 5; k++)
            {
                Vector3 next = crack + new Vector3(R(0.2f, 0.5f), 0f, R(-0.35f, 0.35f));
                BlockMesh.Box(s_Ruins.Dark, (crack + next) * 0.5f + Vector3.up * (dial + 0.008f),
                    new Vector3(0.04f, 0.035f, Vector3.Distance(crack, next) + 0.03f), Quaternion.LookRotation((next - crack).normalized));
                crack = next;
            }

            // Gnômon: o toco em pé no meio, apontando para o norte, e a ponta caída sobre o mostrador
            Vector2[] stub = { new Vector2(-0.7f, 0f), new Vector2(0.7f, 0f), new Vector2(0.15f, 1.05f), new Vector2(-0.7f, 0.55f) };
            BlockMesh.Extrude(s_Ruins.Pick(), c + Vector3.up * dial, Quaternion.Euler(0f, 90f, 0f), stub, 0.18f);
            Vector2[] tip = { new Vector2(0f, 0f), new Vector2(1.3f, 0f), new Vector2(0.1f, 0.85f) };
            BlockMesh.Extrude(s_Ruins.Pick(), c + new Vector3(0.9f, dial + 0.09f, -1.1f), Quaternion.Euler(0f, 35f, 0f) * Quaternion.Euler(90f, 0f, 0f),
                tip, 0.18f);
        }

        // Círculo de menires em cima do degrau (q 0,94): talhados com espirais na face de dentro, três trílitos e alguns
        // caídos ao comprido sobre o degrau
        static void Menhirs(Arena a)
        {
            float[] angles = { 20f, 38f, 62f, 113f, 140f, 205f, 245f, 296f, 318f, 340f };
            var trilithons = new HashSet<int> { 1, 6, 8 };
            var fallen = new HashSet<int> { 3, 9 };
            for (int i = 0; i < angles.Length; i++)
            {
                float angle = angles[i] + R(-2f, 2f);
                if (RingBlocked(a, angle, 4f, true))
                    continue;
                RingFrame(a, angle, out Vector3 tangent, out Vector3 outward);
                Vector3 foot = RingPoint(a, 0.94f, angle, k_RingStep);
                foot.y = SurfaceAt(foot.x, foot.z);
                Quaternion face = Quaternion.LookRotation(-outward);

                if (fallen.Contains(i))
                {
                    Piece("Menir_Caido", foot, () =>
                    {
                    float length = R(3.8f, 4.6f);
                    BlockMesh.ChamferBox(s_Rocks.Pick(), foot + Vector3.up * 0.45f, new Vector3(1.5f, 0.9f, length),
                        Quaternion.LookRotation(tangent) * Quaternion.Euler(R(-3f, 3f), R(-8f, 8f), R(-6f, 6f)), 0.2f);
                    ArquipelagoRuinKit.HangVine(foot + Vector3.up * 0.92f - outward * 0.76f, -outward, s_Random, R(0.5f, 0.7f));
                    });
                    continue;
                }

                if (trilithons.Contains(i))
                {
                    Piece("Trilito", foot, () =>
                    {
                    float height = R(4.2f, 4.8f);
                    foreach (float s in new[] { -1f, 1f })
                        Menhir(foot + tangent * (s * 1.6f), face, height, 1.25f, 0.95f, false);
                    BlockMesh.ChamferBox(s_Rocks.Pick(), foot + Vector3.up * (height + 0.38f), new Vector3(4.6f, 0.8f, 1.05f),
                        face * Quaternion.Euler(0f, 0f, R(-2f, 2f)), 0.14f);
                    ArquipelagoRuinKit.HangVine(foot + Vector3.up * (height + 0.7f) - outward * 0.55f, -outward, s_Random, R(0.9f, 1.3f));
                    });
                    continue;
                }

                Piece("Menir", foot, () => Menhir(foot, face * Quaternion.Euler(R(-3f, 3f), R(-6f, 6f), R(-3f, 3f)),
                    R(3.6f, 5.6f), R(1.4f, 1.8f), R(0.9f, 1.15f), true));
            }
        }

        // Menir: pedra em pé que afina para cima, com a espiral entalhada na face (escura, 3 cm à frente)
        static void Menhir(Vector3 foot, Quaternion face, float height, float width, float depth, bool carve)
        {
            ArquipelagoRuinKit.Pillar(s_Rocks.Pick(), foot + Vector3.up * (height * 0.3f - 0.3f), new Vector2(width, depth),
                height * 0.6f + 0.6f, face, 0.16f);
            ArquipelagoRuinKit.Pillar(s_Rocks.Pick(), foot + Vector3.up * (height * 0.78f - 0.1f),
                new Vector2(width * 0.78f, depth * 0.82f), height * 0.44f, face * Quaternion.Euler(0f, R(-4f, 4f), 0f), 0.2f);
            if (!carve)
                return;
            Vector3 right = face * Vector3.right, front = face * Vector3.forward;
            Vector3 center = foot + Vector3.up * (height * 0.42f) + front * (depth * 0.5f + 0.02f);
            Vector3 last = center;
            for (int k = 1; k <= 14; k++)
            {
                float t = k * 0.75f, r = k * 0.032f * width;
                Vector3 p = center + (right * Mathf.Cos(t) + Vector3.up * Mathf.Sin(t)) * r;
                Vector3 along = p - last;
                BlockMesh.Box(s_Rocks.Dark, (p + last) * 0.5f, new Vector3(0.07f, along.magnitude + 0.05f, 0.05f),
                    Quaternion.LookRotation(front, along.normalized));
                last = p;
            }
        }

        // A toca no degrau a noroeste: a cama de musgo amassado (lajes de rocha baixas, com o musgo das faces de cima),
        // ossos espalhados e as marcas de garra no menir mais perto
        static void Lair(Arena a)
        {
            RingFrame(a, k_LairAngle, out Vector3 tangent, out Vector3 outward);
            Vector3 center = RingPoint(a, 0.95f, k_LairAngle, k_RingStep);
            center.y = SurfaceAt(center.x, center.z);

            // Cama: pedras chatas em anel em volta de um miolo afundado
            for (int k = 0; k < 9; k++)
            {
                float t = k * 40f * Mathf.Deg2Rad + R(-0.2f, 0.2f);
                Vector3 p = center + (tangent * Mathf.Cos(t) * 2.1f + outward * Mathf.Sin(t) * 1.3f);
                p.y = SurfaceAt(p.x, p.z) + 0.1f;
                BlockMesh.ChamferBox(s_Rocks.Pick(), p, new Vector3(R(0.9f, 1.4f), R(0.3f, 0.45f), R(0.7f, 1f)),
                    Quaternion.Euler(R(-10f, 10f), R(0f, 360f), R(-10f, 10f)), 0.15f);
            }

            BlockMesh.ChamferBox(s_Rocks.Pick(), center + Vector3.up * 0.02f, new Vector3(3.2f, 0.16f, 2f),
                Quaternion.LookRotation(tangent) * Quaternion.Euler(0f, 90f, 0f), 0.08f);

            // Ossos
            var bones = new MeshData();
            for (int k = 0; k < 16; k++)
            {
                Vector3 p = center + tangent * R(-4.5f, 4.5f) + outward * R(-1.8f, 1.6f);
                if (RingDoor(a, p))
                    continue;
                p.y = SurfaceAt(p.x, p.z);
                Bone(bones, p, R(0.35f, 0.9f));
            }

            // Uma caixa torácica grande, meio enterrada
            Vector3 ribs = center + tangent * 3.2f - outward * 0.6f;
            ribs.y = SurfaceAt(ribs.x, ribs.z);
            for (int k = 0; k < 6; k++)
            {
                Vector3 along = tangent * (k * 0.32f - 0.8f);
                foreach (float s in new[] { -1f, 1f })
                    BlockMesh.Box(bones, ribs + along + outward * (s * 0.4f) + Vector3.up * 0.28f, new Vector3(0.07f, 0.65f, 0.08f),
                        Quaternion.LookRotation(tangent) * Quaternion.Euler(0f, 0f, s * 38f));
            }

            BlockMesh.Box(bones, ribs + Vector3.up * 0.06f, new Vector3(0.12f, 0.1f, 2.1f), Quaternion.LookRotation(tangent));
            GridSceneKit.CreateObject(s_Prefix + "_Toca_Ossos", "Toca_Ossos", bones, BoneMaterial(), s_World, false);

            // Garras no menir de 140° (o mais perto), 4 cm à frente da face de dentro
            float clawAngle = 140f;
            RingFrame(a, clawAngle, out Vector3 ct, out Vector3 co);
            Vector3 foot = RingPoint(a, 0.94f, clawAngle, k_RingStep);
            foot.y = SurfaceAt(foot.x, foot.z);
            Vector3 normal = -co;
            Vector3 mid = foot + Vector3.up * 1.7f + normal * 0.62f;
            var marks = new MeshData();
            Vector3 right = Vector3.Cross(Vector3.up, normal);
            foreach (Vector3 corner in new[]
                     {
                         mid - right * 0.55f - Vector3.up * 0.42f, mid + right * 0.55f - Vector3.up * 0.42f,
                         mid - right * 0.55f + Vector3.up * 0.42f, mid + right * 0.55f + Vector3.up * 0.42f
                     })
            {
                marks.Vertices.Add(corner);
                marks.Normals.Add(normal);
            }

            marks.Uvs.AddRange(new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) });
            marks.Triangles.AddRange(new[] { 0, 2, 1, 1, 2, 3 });
            GridSceneKit.CreateObject(s_Prefix + "_Toca_Garras", "Toca_Garras", marks, ClawMaterial(), s_World, false, false);
        }

        // Osso comprido com as duas cabeças
        static void Bone(MeshData mesh, Vector3 foot, float length)
        {
            Quaternion yaw = Quaternion.Euler(R(-6f, 6f), R(0f, 360f), R(-6f, 6f));
            Vector3 along = yaw * Vector3.forward;
            float r = length * 0.07f;
            BlockMesh.Box(mesh, foot + Vector3.up * r, new Vector3(r * 1.6f, r * 1.6f, length), yaw);
            foreach (float s in new[] { -0.5f, 0.5f })
                BlockMesh.ChamferBox(mesh, foot + Vector3.up * (r * 1.4f) + along * (s * length), new Vector3(r * 3.4f, r * 2.6f, r * 2.4f),
                    yaw, r * 0.6f);
        }

        static Material BoneMaterial()
        {
            Paint p = PaintMottled(941, new Color(0.62f, 0.58f, 0.5f), new Color(0.8f, 0.77f, 0.68f), 0.25f);
            return GridTextureKit.Surface("Bosque_Osso", p, Color.black);
        }
    }
}
