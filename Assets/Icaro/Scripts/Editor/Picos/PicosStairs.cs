using System.Collections.Generic;
using UnityEngine;
using MeshData = Icaro.EditorTools.GridSceneKit.MeshData;

namespace Icaro.EditorTools
{
    // Escadarias dos Picos (pedido do usuário em 2026-11-14: a escada de paredes retangulares nas laterais, que ficava
    // solta no ar, virou uma escadaria trabalhada). Na hora: degraus maciços sobre um corpo inclinado (o fundo segue a
    // ladeira), banzos dos lados com capa, balaústres com corrimão inclinado, pilaretes nas pontas e a rampa invisível
    // rente às quinas. No fim da geração (FinishStairSupports, quando todas as colisões já existem): o apoio embaixo,
    // achado por raios até o chão. Escada baixa sobre um piso (até 6 m de vão): corpo maciço até o chão. Sobre o vazio:
    // arcos de aduelas entre pilares de cantaria com base e imposta, os pilares descendo até o chão ou até dentro da
    // nuvem (como os pilares das trilhas); o trecho em que o chão fica perto vira maciço. Nada gasta o s_Random.
    public static partial class PicosBuilder
    {
        sealed class StairJob
        {
            public Transform Parent;
            public Vector3 Low, Dir, Right;
            public float Run, Rise, Width, Half;
        }

        static readonly List<StairJob> s_StairJobs = new List<StairJob>();

        const float k_StairCore = 1.0f;          // espessura do corpo inclinado abaixo da linha dos degraus
        const float k_StairStringer = 0.45f;     // largura do banzo de cada lado (onde ficam os balaústres)
        const float k_StairSolidGap = 6f;        // até esse vão entre o corpo e o chão, o apoio é maciço

        // A linha dos degraus de um lance que sobe de 'Low': altura em 's' metros (na horizontal) do pé
        static float StairLine(StairJob j, float s) => j.Low.y + j.Rise * s / j.Run;
        static float StairSoffit(StairJob j, float s) => StairLine(j, s) - 0.2f - k_StairCore;

        static Vector3 StairPoint(StairJob j, float s, float lateral, float y)
        {
            Vector3 p = j.Low + j.Dir * s + j.Right * lateral;
            p.y = y;
            return p;
        }

        // Escada reta de 'bottom' até 'top' (qualquer um dos dois pode ser o de cima)
        static void StairsBody(Vector3 bottom, Vector3 top, float width)
        {
            Vector3 low = bottom.y <= top.y ? bottom : top, high = bottom.y <= top.y ? top : bottom;
            Vector3 flat = high - low;
            flat.y = 0f;
            Vector3 dir = flat.normalized;
            Quaternion rotation = Quaternion.LookRotation(dir);
            var job = new StairJob
            {
                Parent = CurrentPiece?.Root, Low = low, Dir = dir, Right = rotation * Vector3.right, Run = flat.magnitude,
                Rise = high.y - low.y, Width = width, Half = width * 0.5f + k_StairStringer,
            };
            s_StairJobs.Add(job);
            float rise = job.Rise, run = job.Run, half = width * 0.5f;
            int steps = Mathf.Max(2, Mathf.RoundToInt(rise / 0.3f));
            float stepRise = rise / steps, stepRun = run / steps;

            // Degraus (blocos com um pouco de focinho) e o corpo inclinado embaixo deles
            for (int k = 0; k < steps; k++)
            {
                float y = low.y + (k + 1) * stepRise, height = stepRise + 0.3f;
                Vector3 c = low + dir * (stepRun * (k + 0.5f));
                BlockMesh.ChamferBox(s_Ruins.Pick(), new Vector3(c.x, y - height * 0.5f, c.z), new Vector3(width, height, stepRun + 0.02f),
                    rotation, 0.03f);
            }
            MeshData stone = s_Ruins.Pick();
            Slab(stone, job, 0f, run, -half, half, StairSoffit(job, 0f), StairSoffit(job, run), StairLine(job, 0f) - 0.2f,
                StairLine(job, run) - 0.2f);

            // Banzos com capa, balaústres, corrimão e pilaretes; a linha das quinas sobe 'stepRise' acima da dos degraus
            float Nose(float s) => StairLine(job, s) + stepRise;
            int posts = Mathf.Max(2, Mathf.CeilToInt(run / 5f) + 1);
            foreach (float side in new[] { -1f, 1f })
            {
                float inner = side * half, outer = side * job.Half, mid = side * (half + k_StairStringer * 0.5f);
                Slab(stone, job, 0f, run, Mathf.Min(inner, outer), Mathf.Max(inner, outer), StairSoffit(job, 0f), StairSoffit(job, run),
                    Nose(0f) + 0.3f, Nose(run) + 0.3f);
                float c0 = side * (half - 0.06f), c1 = side * (job.Half + 0.06f);
                Slab(s_Ruins.Pick(), job, -0.06f, run + 0.06f, Mathf.Min(c0, c1), Mathf.Max(c0, c1), Nose(-0.06f) + 0.28f,
                    Nose(run + 0.06f) + 0.28f, Nose(-0.06f) + 0.42f, Nose(run + 0.06f) + 0.42f);
                float r0 = side * (half + 0.03f), r1 = side * (job.Half - 0.03f);
                Slab(s_Ruins.Pick(), job, 0f, run, Mathf.Min(r0, r1), Mathf.Max(r0, r1), Nose(0f) + 1.02f, Nose(run) + 1.02f,
                    Nose(0f) + 1.16f, Nose(run) + 1.16f);

                var postAt = new List<float>();
                for (int i = 0; i < posts; i++)
                    postAt.Add(run * i / (posts - 1));
                MeshData balusters = s_Ruins.Pick();
                int count = Mathf.Max(1, Mathf.RoundToInt(run / 0.42f));
                for (int i = 0; i <= count; i++)
                {
                    float s = run * i / count;
                    bool nearPost = false;
                    foreach (float p in postAt)
                        nearPost |= Mathf.Abs(s - p) < 0.5f;
                    if (nearPost)
                        continue;
                    Vector3 foot = StairPoint(job, s, mid, Nose(s) + 0.42f);
                    Prism(balusters, foot, 0.12f, 0.075f, 6, foot.y + 0.24f, foot.y, false);
                    Prism(balusters, foot, 0.065f, 0.12f, 6, foot.y + 0.6f, foot.y + 0.24f, false);
                }

                MeshData newels = s_Ruins.Pick();
                foreach (float s in postAt)
                {
                    bool end = s <= 0.01f || s >= run - 0.01f;
                    float postTop = Nose(s) + 1.3f;
                    float postBottom = s <= 0.01f ? low.y - 0.3f : s >= run - 0.01f ? high.y - 0.3f : Nose(s) + 0.3f;
                    float along = Mathf.Clamp(s, 0.32f, run - 0.32f);
                    Vector3 c = StairPoint(job, along, mid, (postTop + postBottom) * 0.5f);
                    BlockMesh.ChamferBox(newels, c, new Vector3(0.64f, postTop - postBottom, 0.64f), rotation, 0.05f);
                    BlockMesh.ChamferBox(newels, StairPoint(job, along, mid, postTop + 0.07f), new Vector3(0.8f, 0.14f, 0.8f), rotation, 0.04f);
                    if (end)
                    {
                        Vector3 foot = StairPoint(job, along, mid, postTop + 0.14f);
                        Prism(newels, foot, 0.05f, 0.24f, 8, foot.y + 0.5f, foot.y, true);
                    }
                }
            }

            // Rampa invisível rente às quinas dos degraus: subindo, o degrau k ocupa de k a k+1 passos com o topo na altura
            // k+1, então a linha das quinas começa um passo antes do pé da escada
            var ramp = new GameObject("Rampa_Escada");
            ramp.transform.SetParent(s_World, false);
            Vector3 alongRamp = high - low;
            ramp.transform.SetPositionAndRotation((high + low) * 0.5f - dir * stepRun + Quaternion.LookRotation(alongRamp) * Vector3.up * -0.12f,
                Quaternion.LookRotation(alongRamp));
            ramp.AddComponent<BoxCollider>().size = new Vector3(width, 0.2f, alongRamp.magnitude);
        }

        // Prisma de seção retangular ao longo do lance: de 's0' a 's1' e de 'l0' a 'l1' na largura, com o fundo e o topo
        // inclinados (alturas em cada ponta). A textura é projetada pelo mundo (sem costura entre pedaços vizinhos)
        static void Slab(MeshData mesh, StairJob j, float s0, float s1, float l0, float l1, float bottom0, float bottom1,
            float top0, float top1)
        {
            if (s1 - s0 < 0.01f || l1 - l0 < 0.01f || (top0 - bottom0 < 0.02f && top1 - bottom1 < 0.02f))
                return;
            Vector3 P(float s, float l, float y) => StairPoint(j, s, l, y);
            Vector3 a0 = P(s0, l0, bottom0), b0 = P(s1, l0, bottom1), c0 = P(s1, l0, top1), d0 = P(s0, l0, top0);
            Vector3 a1 = P(s0, l1, bottom0), b1 = P(s1, l1, bottom1), c1 = P(s1, l1, top1), d1 = P(s0, l1, top0);
            Vector3 center = (a0 + b0 + c0 + d0 + a1 + b1 + c1 + d1) / 8f;
            Face(mesh, a0, b0, c0, d0, center);
            Face(mesh, a1, b1, c1, d1, center);
            Face(mesh, d0, c0, c1, d1, center);
            Face(mesh, a0, b0, b1, a1, center);
            Face(mesh, a0, a1, d1, d0, center);
            Face(mesh, b0, b1, c1, c0, center);
        }

        static void Face(MeshData mesh, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 inside)
        {
            Vector3 normal = Vector3.Cross(c - a, d - b);
            if (normal.sqrMagnitude < 1e-8f)
                return;
            if (Vector3.Dot(normal, (a + b + c + d) * 0.25f - inside) < 0f)
                normal = -normal;
            normal.Normalize();
            mesh.AddTriangleAuto(a, b, c, normal, BlockMesh.Tile);
            mesh.AddTriangleAuto(a, c, d, normal, BlockMesh.Tile);
        }

        // ---------- apoio (no fim da geração) ----------

        static readonly RaycastHit[] s_StairHits = new RaycastHit[32];

        // Chão visível abaixo de 'from' (o primeiro de cima para baixo); dentro de rocha ou cantaria, o próprio ponto;
        // sem nada embaixo, o fundo da nuvem
        static float StairGround(Vector3 from)
        {
            bool backfaces = Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = true;
            try
            {
                // Dentro de um sólido, o primeiro raio para cima bate no lado de dentro de uma face virada para cima
                int up = Physics.RaycastNonAlloc(from, Vector3.up, s_StairHits, 12f, ~0, QueryTriggerInteraction.Ignore);
                float nearest = float.MaxValue;
                bool inside = false;
                for (int i = 0; i < up; i++)
                {
                    RaycastHit hit = s_StairHits[i];
                    if (!Visible(hit.collider) || hit.distance >= nearest)
                        continue;
                    nearest = hit.distance;
                    inside = Vector3.Dot(hit.normal, Vector3.up) > 0.2f;
                }
                if (inside)
                    return from.y;

                Physics.queriesHitBackfaces = false;
                float length = from.y - PicosMountainKit.Bottom;
                if (length <= 0f)
                    return from.y;
                int down = Physics.RaycastNonAlloc(from, Vector3.down, s_StairHits, length, ~0, QueryTriggerInteraction.Ignore);
                float best = float.MaxValue;
                for (int i = 0; i < down; i++)
                    if (Visible(s_StairHits[i].collider) && s_StairHits[i].distance < best)
                        best = s_StairHits[i].distance;
                return best < float.MaxValue ? from.y - best : PicosMountainKit.Bottom;
            }
            finally
            {
                Physics.queriesHitBackfaces = backfaces;
            }
        }

        static bool Visible(Collider collider) => collider.TryGetComponent(out MeshRenderer renderer) && renderer.enabled;

        static void FinishStairSupports()
        {
            Physics.SyncTransforms();
            int built = 0, arcades = 0;
            for (int n = 0; n < s_StairJobs.Count; n++)
            {
                StairJob j = s_StairJobs[n];
                const float step = 0.5f;
                int samples = Mathf.Max(2, Mathf.CeilToInt(j.Run / step) + 1);
                var at = new float[samples];
                var ground = new float[samples];
                float maxGap = 0f;
                for (int i = 0; i < samples; i++)
                {
                    float s = j.Run * i / (samples - 1), soffit = StairSoffit(j, s);
                    float g = float.MaxValue;
                    foreach (float lateral in new[] { -j.Half + 0.15f, 0f, j.Half - 0.15f })
                        g = Mathf.Min(g, StairGround(StairPoint(j, s, lateral, soffit - 0.1f)));
                    at[i] = s;
                    ground[i] = g;
                    maxGap = Mathf.Max(maxGap, soffit - g);
                }
                if (maxGap < 0.1f)
                    continue;

                var mesh = new RuinMesh(31000 + n);
                float GroundUnder(float s0, float s1, bool lowest)
                {
                    float value = lowest ? float.MaxValue : float.MinValue;
                    for (int i = 0; i < samples; i++)
                    {
                        bool inRange = at[i] >= s0 - step * 0.5f && at[i] <= s1 + step * 0.5f;
                        if (inRange)
                            value = lowest ? Mathf.Min(value, ground[i]) : Mathf.Max(value, ground[i]);
                    }
                    return value;
                }

                // Maciço até o chão de 's0' a 's1', em fatias de meio metro (o fundo de cada uma no chão mais baixo dela)
                void Fill(float s0, float s1)
                {
                    int slices = Mathf.Max(1, Mathf.CeilToInt((s1 - s0) / step));
                    for (int i = 0; i < slices; i++)
                    {
                        float a = Mathf.Lerp(s0, s1, i / (float)slices), b = Mathf.Lerp(s0, s1, (i + 1f) / slices);
                        float floor = GroundUnder(a, b, true);
                        floor = floor <= PicosMountainKit.Bottom + 0.5f ? PicosMountainKit.Bottom : floor - 0.4f;
                        Slab(mesh.Pick(), j, a, b, -j.Half, j.Half, floor, floor, StairSoffit(j, a), StairSoffit(j, b));
                    }
                }

                if (maxGap <= k_StairSolidGap)
                    Fill(0f, j.Run);
                else
                {
                    arcades++;
                    BuildStairArcade(j, mesh, GroundUnder, Fill);
                }

                Transform support = CreateRuin($"Peca_EscadaApoio{n:000}", mesh, true);
                support.name = "Apoio_Escada";
                Transform parent = j.Parent ? j.Parent : s_World;
                support.SetParent(parent, true);
                built++;
            }
            Debug.Log($"[Ícaro] Picos: {s_StairJobs.Count} escadarias, {built} com apoio até o chão ({arcades} em arcos sobre pilares).");
            s_StairJobs.Clear();
        }

        // Arcos de aduelas entre pilares a cada ~5,5 m; um vão em que o chão chega perto do arco vira maciço
        static void BuildStairArcade(StairJob j, RuinMesh mesh, System.Func<float, float, bool, float> groundUnder,
            System.Action<float, float> fill)
        {
            const float pier = 1.4f, voussoir = 0.6f;
            int bays = Mathf.Max(1, Mathf.RoundToInt(j.Run / 5.5f));
            var piers = new (float s0, float s1)[bays + 1];
            for (int i = 0; i <= bays; i++)
            {
                float c = j.Run * i / bays;
                float s0 = Mathf.Clamp(c - pier * 0.5f, 0f, j.Run - pier);
                piers[i] = (s0, s0 + pier);
            }

            var springs = new float[bays];
            for (int b = 0; b < bays; b++)
            {
                float sa = piers[b].s1, sb = piers[b + 1].s0, span = sb - sa;
                float r = span * 0.5f, mid = (sa + sb) * 0.5f;
                float spring = Mathf.Min(StairSoffit(j, sa), StairSoffit(j, sb)) - 0.15f - voussoir - r;
                springs[b] = float.NaN;
                if (span < 1.6f || groundUnder(sa, sb, false) > spring - 0.4f)
                {
                    fill(sa, sb);
                    continue;
                }
                springs[b] = spring;

                // Aduelas (atravessam a largura toda, um pouco salientes dos dois lados)
                int count = Mathf.Max(5, Mathf.RoundToInt(Mathf.PI * (r + voussoir * 0.5f) / 0.75f) | 1);
                for (int k = 0; k < count; k++)
                {
                    float a = Mathf.PI - (k + 0.5f) * Mathf.PI / count;
                    Vector3 radial = j.Dir * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a);
                    float rm = r + voussoir * 0.5f;
                    Vector3 c = StairPoint(j, mid + Mathf.Cos(a) * rm, 0f, spring + Mathf.Sin(a) * rm);
                    BlockMesh.ChamferBox(mesh.Pick(), c, new Vector3(Mathf.PI * rm / count - 0.04f, voussoir, j.Half * 2f + 0.12f),
                        Quaternion.LookRotation(j.Right, radial), 0.04f);
                }

                // Tímpano: do extradorso até o fundo do corpo
                float outer = r + voussoir;
                float Extrados(float s)
                {
                    float d = s - mid;
                    return spring + Mathf.Sqrt(Mathf.Max(0f, outer * outer - d * d)) - 0.02f;
                }
                int strips = Mathf.Max(4, Mathf.CeilToInt(span / 0.25f));
                for (int i = 0; i < strips; i++)
                {
                    float s0 = Mathf.Lerp(sa, sb, i / (float)strips), s1 = Mathf.Lerp(sa, sb, (i + 1f) / strips);
                    Slab(mesh.Pick(), j, s0, s1, -j.Half, j.Half, Extrados(s0), Extrados(s1), StairSoffit(j, s0), StairSoffit(j, s1));
                }
            }

            // Pilares (só os que seguram algum arco): fuste um pouco mais largo que a escada, imposta no arranque e base no chão
            for (int i = 0; i <= bays; i++)
            {
                float left = i > 0 ? springs[i - 1] : float.NaN, right = i < bays ? springs[i] : float.NaN;
                if (float.IsNaN(left) && float.IsNaN(right))
                    continue;
                (float s0, float s1) = piers[i];
                float floor = groundUnder(s0, s1, true);
                bool reaches = floor > PicosMountainKit.Bottom + 0.5f;
                float bottom = reaches ? floor - 0.6f : PicosMountainKit.Bottom;
                float w = j.Half + 0.15f;
                Slab(mesh.Pick(), j, s0, s1, -w, w, bottom, bottom, StairSoffit(j, s0), StairSoffit(j, s1));
                float impost = float.IsNaN(left) ? right : float.IsNaN(right) ? left : Mathf.Min(left, right);
                Slab(mesh.Pick(), j, s0 - 0.15f, s1 + 0.15f, -w - 0.12f, w + 0.12f, impost - 0.35f, impost - 0.35f, impost, impost);
                if (reaches)
                    Slab(mesh.Pick(), j, s0 - 0.25f, s1 + 0.25f, -w - 0.25f, w + 0.25f, bottom, bottom, floor + 0.6f, floor + 0.6f);
            }

            // Cordão na linha do fundo do corpo, dos dois lados (separa a escadaria dos arcos)
            foreach (float side in new[] { -1f, 1f })
            {
                float a = side * (j.Half - 0.05f), b = side * (j.Half + 0.12f);
                Slab(mesh.Pick(), j, 0f, j.Run, Mathf.Min(a, b), Mathf.Max(a, b), StairSoffit(j, 0f) - 0.28f, StairSoffit(j, j.Run) - 0.28f,
                    StairSoffit(j, 0f) + 0.04f, StairSoffit(j, j.Run) + 0.04f);
            }
        }
    }
}
