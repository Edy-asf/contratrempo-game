using Unity.FPS.Game;
using UnityEditor;
using System.Collections.Generic;
using UnityEngine;
using MeshData = Icaro.EditorTools.GridSceneKit.MeshData;

namespace Icaro.EditorTools
{
    // Penhasco da área inicial do Bosque (etapa 2 da área inicial, 2026-11-16): a escadaria antiga que desce do platô
    // ao vale em quatro lances, a laje de rocha do mirante, o riacho do platô com a cachoeira e as rochas ao pé do
    // paredão. Tudo em metros do mundo (z = y da planta + 40).
    public static partial class BosqueBuilder
    {
        // ---------- escadaria ----------

        // Quatro lances retos ao longo do penhasco (leste-oeste), um ao norte do outro e cada um mais baixo, ligados
        // por patamares nas pontas: o primeiro corre numa vala escavada no platô e os outros descem pela face
        const float k_StairX0 = 320f, k_StairX1 = 342f;   // os degraus de cada lance
        const float k_StairLanding = 5f;                   // patamares além das pontas
        const float k_StairLane = 5f;                      // largura de cada lance (4,5 m de piso e a mureta)
        const float k_StairSouth = 232.5f;                 // beira sul do primeiro lance
        const int k_StairSegments = 8;

        static float s_StairTop = float.NaN, s_StairBottom;

        static void StairHeights()
        {
            if (!float.IsNaN(s_StairTop))
                return;
            float x = k_StairX0 - k_StairLanding * 0.5f;
            s_StairBottom = RawTerrain(x, k_StairSouth + 4f * k_StairLane + 2f) + 0.5f;
            s_StairTop = RawTerrain(x, k_StairSouth + 1.5f);
        }

        static float StairDrop => (s_StairTop - s_StairBottom) / 4f;

        // Altura do piso do lance 'lane' (0 a 3) em x: os lances pares descem para o leste, os ímpares para o oeste;
        // além das pontas, o patamar
        static float LaneHeight(int lane, float wx)
        {
            float t = Mathf.InverseLerp(k_StairX0, k_StairX1, wx);
            if (lane % 2 == 1)
                t = 1f - t;
            return s_StairTop - (lane + t) * StairDrop;
        }

        // O relevo abre espaço para a escadaria: embaixo de cada lance (e dos patamares) o chão fica logo abaixo do
        // piso dele, e nas faixas de 2,5 m ao sul e ao norte dos lances a rocha que passaria por cima é cortada (as
        // paredes da vala). A faixa de folga corta só até o lance mais alto que a toca (antes cortava até o mais baixo,
        // e a do segundo lance afundava a chegada do platô 14 m, e com ela o caminho da cratera); nada é cortado além
        // das pontas dos patamares (deixava um poço entre o platô e a escadaria)
        static float StairCut(float wx, float wz, float raw)
        {
            // A faixa ao lado vai uma célula além dos 2,5 m (2026-11-17: a média dos cantos do chão subia a rocha por cima
            // do guarda-corpo). Nas pontas, nada além dos patamares: cortar ali (tentado no mesmo dia) abriu de novo o
            // buraco na frente da escadaria e deixou as muretas das pontas no ar; a rocha da quina fica com o StairRockFill
            const float margin = 2.5f + k_Cell, endMargin = 0f;
            float west = k_StairX0 - k_StairLanding, east = k_StairX1 + k_StairLanding;
            if (wx < west - k_ArrivalExtra - endMargin || wx > east + endMargin || wz < k_StairSouth - margin ||
                wz > k_StairSouth + 4f * k_StairLane + margin)
                return raw;
            StairHeights();
            float inside = float.MaxValue, beside = float.MinValue;
            for (int lane = 0; lane < 4; lane++)
            {
                if (wx < west - endMargin && lane != 0)
                    continue;   // só o patamar da chegada (lance 0) vai além da ponta do oeste
                float south = k_StairSouth + lane * k_StairLane;
                float outside = Mathf.Max(south - wz, wz - south - k_StairLane);
                if (outside > margin)
                    continue;
                float walk = LaneHeight(lane, wx);
                // Até uma célula de distância conta como embaixo do lance: a divisa entre dois lances cai no meio de
                // uma célula, e o canto do chão (média das células) subia por cima da faixa sul do lance de baixo
                if (outside <= k_Cell)
                    inside = Mathf.Min(inside, walk);
                else
                    beside = Mathf.Max(beside, walk);
            }

            if (inside < float.MaxValue)
                return Mathf.Min(raw, inside - 0.4f);
            return beside > float.MinValue && raw - beside > 1.5f ? beside - 0.4f : raw;
        }

        // Beira do penhasco ao lado da chegada da escadaria (onde ficava a laje do mirante): faixa de chão andável ao
        // longo da beira, de x 300 até a escadaria, com o guarda-corpo na linha em que a beira fica a 2 m
        const float k_EdgeWest = 300f, k_EdgeRail = 2f, k_EdgeDepth = 13f;

        // O patamar da chegada avança 2,5 m para oeste além dos outros, até o chão do platô, e o guarda-corpo da beira
        // emenda no pilar da quina dele (antes sobrava um buraco entre os dois)
        const float k_ArrivalExtra = 2.5f;

        static bool OnEdgeTerrace(float wx, float wz)
        {
            if (wx < k_EdgeWest || wx > k_StairX0 - k_StairLanding || wz < 222f || wz > k_StairSouth + 6f)
                return false;
            float d = CliffSigned(wx, wz);
            return d > k_EdgeRail + 0.4f && d < k_EdgeDepth;
        }

        // Chão andável (sem a parede invisível no meio) na escadaria e na beira do penhasco
        static void CliffWalkable()
        {
            for (int x = Mathf.FloorToInt(k_EdgeWest / k_Cell) - 1; x <= (k_StairX0 - k_StairLanding) / k_Cell; x++)
            for (int z = Mathf.FloorToInt(222f / k_Cell); z <= (k_StairSouth + 6f) / k_Cell; z++)
            {
                float cx = (x + 0.5f) * k_Cell, cz = (z + 0.5f) * k_Cell;
                float d = CliffSigned(cx, cz);
                if (!InMap(x, z) || d < 0f || d > k_EdgeDepth + 1f || cx < k_EdgeWest - 2f)
                    continue;
                s_Clear[x, z] = true;
                if (OnEdgeTerrace(cx, cz))
                    SetGlade(x, z);
            }

            void Rect(float x0, float x1, float z0, float z1, float clear)
            {
                for (int x = Mathf.FloorToInt((x0 - clear) / k_Cell); x <= (x1 + clear) / k_Cell; x++)
                for (int z = Mathf.FloorToInt((z0 - clear) / k_Cell); z <= (z1 + clear) / k_Cell; z++)
                {
                    if (!InMap(x, z))
                        continue;
                    s_Clear[x, z] = true;
                    float cx = (x + 0.5f) * k_Cell, cz = (z + 0.5f) * k_Cell;
                    if (cx >= x0 && cx <= x1 && cz >= z0 && cz <= z1)
                        SetGlade(x, z);
                }
            }

            Rect(k_StairX0 - k_StairLanding, k_StairX1 + k_StairLanding, k_StairSouth,
                k_StairSouth + 4f * k_StairLane, 3f);
        }

        // Menor altura do chão num retângulo (para os corpos de pedra descerem até ele)
        static float LowestGround(float x0, float x1, float z0, float z1)
        {
            float low = float.MaxValue;
            for (int i = 0; i <= 2; i++)
            for (int j = 0; j <= 2; j++)
                low = Mathf.Min(low, SurfaceAt(Mathf.Lerp(x0, x1, i * 0.5f), Mathf.Lerp(z0, z1, j * 0.5f)));
            return low;
        }

        static void Block(float x0, float x1, float y0, float y1, float z0, float z1, float chamfer = 0.07f)
        {
            if (y1 - y0 < 0.05f)
                return;
            BlockMesh.ChamferBox(s_Ruins.Pick(), new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f),
                new Vector3(x1 - x0, y1 - y0, z1 - z0), Quaternion.identity, chamfer);
        }

        static void BuildCliffStairs()
        {
            StairHeights();
            var colliders = new GameObject("Escadaria_Colisao");
            colliders.transform.SetParent(s_World, false);
            colliders.AddComponent<IgnoreHitDetection>();
            float drop = StairDrop;
            int perSegment = Mathf.Max(2, Mathf.RoundToInt(drop / 0.25f / k_StairSegments));
            int steps = perSegment * k_StairSegments;
            float rise = drop / steps, depth = (k_StairX1 - k_StairX0) / steps;
            float segment = (k_StairX1 - k_StairX0) / k_StairSegments;

            for (int lane = 0; lane < 4; lane++)
            {
                float south = k_StairSouth + lane * k_StairLane, north = south + k_StairLane;
                float walkNorth = north;   // os degraus vão de lado a lado; o guarda-corpo fica em cima deles
                bool east = lane % 2 == 0;
                float startHeight = s_StairTop - lane * drop;
                for (int s = 0; s < k_StairSegments; s++)
                {
                    // Na ordem em que se desce
                    float a = east ? k_StairX0 + s * segment : k_StairX1 - s * segment;
                    float b = east ? a + segment : a - segment;
                    float x0 = Mathf.Min(a, b), x1 = Mathf.Max(a, b);
                    float high = startHeight - s * perSegment * rise;
                    float low = startHeight - (s + 1) * perSegment * rise;
                    float bodyTop = low - 0.3f;
                    float ground = LowestGround(x0, x1, south, north) - 2.5f;
                    Block(x0, x1, Mathf.Min(ground, bodyTop - 1f), bodyTop, south, north, 0.1f);
                    for (int k = 0; k < perSegment; k++)
                    {
                        float tread = high - (k + 1) * rise;
                        float sa = east ? a + k * depth : a - k * depth;
                        float sb = east ? sa + depth : sa - depth;
                        Block(Mathf.Min(sa, sb), Mathf.Max(sa, sb) + 0.01f, bodyTop, tread, south, walkNorth, 0.03f);
                    }
                }

                // Rampa invisível rente às quinas dos degraus
                float fromX = east ? k_StairX0 : k_StairX1, toX = east ? k_StairX1 : k_StairX0;
                var top = new Vector3(fromX, startHeight - rise, (south + walkNorth) * 0.5f);
                var bottom = new Vector3(toX, startHeight - drop - rise, top.z);
                Vector3 along = top - bottom;
                Vector3 normal = Vector3.Cross(along, Vector3.Cross(Vector3.up, along).normalized).normalized;
                var ramp = new GameObject("Rampa_Escadaria");
                ramp.transform.SetParent(colliders.transform, false);
                ramp.transform.SetPositionAndRotation((top + bottom) * 0.5f - normal * 0.15f,
                    Quaternion.LookRotation(along, normal));
                ramp.AddComponent<BoxCollider>().size = new Vector3(walkNorth - south, 0.3f, along.magnitude);
            }

            // Patamares: corpo até o chão (o guarda-corpo vem depois, numa linha só com o dos lances)
            void Landing(bool eastSide, int firstLane, int lanes, float height, bool wallOut, float westExtra = 0f)
            {
                float x0 = eastSide ? k_StairX1 : k_StairX0 - k_StairLanding - westExtra;
                float x1 = eastSide ? k_StairX1 + k_StairLanding : k_StairX0;
                float z0 = k_StairSouth + firstLane * k_StairLane, z1 = z0 + lanes * k_StairLane;
                float ground = LowestGround(x0, x1, z0, z1) - 2.5f;
                Block(x0, x1, Mathf.Min(ground, height - 1.5f), height, z0, z1, 0.1f);

                // Nicho no fundo dos patamares do leste: um trecho de parede mais alto, um pedestal e a estátua
                if (!eastSide || !wallOut)
                    return;
                float mid = (z0 + z1) * 0.5f;
                Block(x1 - 0.62f, x1 + 0.03f, height - 0.25f, height + 3.4f, mid - 2.2f, mid + 2.2f, 0.1f);
                Block(x1 - 0.75f, x1 + 0.1f, height + 3.4f, height + 3.75f, mid - 2.4f, mid + 2.4f, 0.08f);
                foreach (float side in new[] { -1f, 1f })
                    Block(x1 - 1f, x1 - 0.5f, height - 0.2f, height + 3.4f, mid + side * 2.2f - 0.3f, mid + side * 2.2f + 0.3f);
                Block(x1 - 1.9f, x1 - 0.7f, height - 0.2f, height + 0.9f, mid - 0.6f, mid + 0.6f, 0.1f);
                // A estátua de um guardião de Kairós (o toco de coluna de antes sai para uma malha descartada, para o
                // sorteio do resto continuar o mesmo)
                ArquipelagoRuinKit.Column(new RuinMesh(1), new Vector3(x1 - 1.3f, height + 0.9f, mid), R(1.1f, 1.7f), 0.32f,
                    s_Random, true);
                RobedStatue(new Vector3(x1 - 1.3f, height + 0.9f, mid), Quaternion.LookRotation(Vector3.left));
            }

            Landing(false, 0, 1, s_StairTop, false, k_ArrivalExtra); // chegada do platô
            Landing(true, 0, 2, s_StairTop - drop, true);
            Landing(false, 1, 2, s_StairTop - 2f * drop, true);
            Landing(true, 2, 2, s_StairTop - 3f * drop, true);
            Landing(false, 3, 1, s_StairBottom, false);              // pé da escadaria

            // Guarda-corpo de balaústres (como o da praça do Arquipélago) em quatro linhas contínuas, 0,25 m para
            // dentro da beira: (1) a beira do penhasco ao lado da chegada, a chegada e o lado norte do primeiro lance;
            // (2) o lado sul do primeiro lance, o patamar do leste e o lado norte do segundo; (3) o patamar do oeste e
            // o lado norte do terceiro; (4) o último patamar do leste e o lado norte do quarto, sobre o vale
            float h0 = s_StairTop, h1 = s_StairTop - drop, h2 = s_StairTop - 2f * drop, h3 = s_StairTop - 3f * drop;
            float hb = s_StairBottom;
            float wx = k_StairX0 - k_StairLanding, ex = k_StairX1 + k_StairLanding - 0.25f;
            float Lz(int lane, bool northSide) =>
                k_StairSouth + lane * k_StairLane + (northSide ? k_StairLane - 0.25f : 0.25f);
            List<Vector3> edge = EdgeRailLine();
            edge.Add(new Vector3(k_StairX0, h0, Lz(0, true)));
            edge.Add(new Vector3(k_StairX1, h1, Lz(0, true)));
            Railing(colliders.transform, edge.ToArray());
            Railing(colliders.transform,
                new Vector3(k_StairX0, h0, Lz(0, false)), new Vector3(k_StairX1, h1, Lz(0, false)),
                new Vector3(ex, h1, Lz(0, false)), new Vector3(ex, h1, Lz(1, true)),
                new Vector3(k_StairX1, h1, Lz(1, true)), new Vector3(k_StairX0, h2, Lz(1, true)));
            Railing(colliders.transform,
                new Vector3(wx + 0.25f, h2, k_StairSouth + k_StairLane + 0.3f), new Vector3(wx + 0.25f, h2, Lz(2, true)),
                new Vector3(k_StairX0, h2, Lz(2, true)), new Vector3(k_StairX1, h3, Lz(2, true)));
            Railing(colliders.transform,
                new Vector3(ex, h3, k_StairSouth + 2f * k_StairLane + 0.3f), new Vector3(ex, h3, Lz(3, true)),
                new Vector3(k_StairX1, h3, Lz(3, true)), new Vector3(k_StairX0, hb, Lz(3, true)));

            // Do pé, três degraus até o chão do vale, para o norte e para o oeste
            float footZ = k_StairSouth + 4f * k_StairLane, footX = k_StairX0 - k_StairLanding;
            float valley = SurfaceAt(footX + 2.5f, footZ + 2.5f);
            if (s_StairBottom - valley > 0.2f)
                StoneStairs(new Vector3(footX + 2.5f, s_StairBottom, footZ), Vector3.forward, valley,
                    s_StairBottom, 4f);

            // Uma coluna inteira na chegada do platô, do lado sul (a partida, do lado norte, saiu: o guarda-corpo da
            // beira passa ali)
            float headZ = k_StairSouth + 2.25f;
            ArquipelagoRuinKit.Column(s_Ruins, new Vector3(footX - 0.9f, s_StairTop - 0.3f, headZ - 3.1f), 5.2f, 0.6f,
                s_Random, false);

            // Sem musgo nos degraus e nos patamares (pedido do usuário em 2026-11-17)
            for (int lane = 0; lane < 4; lane++)
            {
                float mid = k_StairSouth + (lane + 0.5f) * k_StairLane;
                bool eastward = lane % 2 == 0;
                float startHeight = s_StairTop - lane * drop;
                RuinMesh.AddNoMoss(new Vector3(eastward ? k_StairX0 : k_StairX1, startHeight, mid),
                    new Vector3(eastward ? k_StairX1 : k_StairX0, startHeight - drop, mid), k_StairLane);
            }

            foreach ((float lx0, float lx1, float lz0, float lz1, float lh) in new[]
                     {
                         (k_StairX0 - k_StairLanding - k_ArrivalExtra, k_StairX0, k_StairSouth, k_StairSouth + k_StairLane, h0),
                         (k_StairX1, k_StairX1 + k_StairLanding, k_StairSouth, k_StairSouth + 2f * k_StairLane, h1),
                         (k_StairX0 - k_StairLanding, k_StairX0, k_StairSouth + k_StairLane, k_StairSouth + 3f * k_StairLane, h2),
                         (k_StairX1, k_StairX1 + k_StairLanding, k_StairSouth + 2f * k_StairLane, k_StairSouth + 4f * k_StairLane, h3),
                         (k_StairX0 - k_StairLanding, k_StairX0, k_StairSouth + 3f * k_StairLane, k_StairSouth + 4f * k_StairLane, hb),
                     })
            {
                float mz = (lz0 + lz1) * 0.5f;
                RuinMesh.AddNoMoss(new Vector3(lx0, lh, mz), new Vector3(lx1, lh, mz), lz1 - lz0);
            }

            StairFaces(rise);
            StairRockFill();
        }

        // Face norte de cada lance (pedido do usuário em 2026-11-17: os corpos eram paredes lisas enormes): onde a face
        // fica exposta acima do lance de baixo (ou do vale, no último), pilastras a cada 5,5 m com arcos cegos de
        // aduelas entre elas e uma cornija em degraus logo abaixo dos degraus; a face do último lance, sobre o vale,
        // ganha contrafortes de verdade em talude e um soco no pé. As pilastras dos lances de cima saem só 0,22 m (o
        // lance de baixo continua andável) e a cornija só aparece acima de 2,4 m de face
        static void StairFaces(float rise)
        {
            for (int lane = 0; lane < 4; lane++)
            {
                int current = lane;
                float face = k_StairSouth + (lane + 1) * k_StairLane;
                bool valley = lane == 3;
                float west = valley ? k_StairX0 + 1f : k_StairX0 - k_StairLanding;
                float east = k_StairX1 + k_StairLanding;
                float Top(float x) =>
                    LaneHeight(current, x) - (x > k_StairX0 && x < k_StairX1 ? rise : 0f) - 0.3f;
                float Bottom(float x) => valley ? SurfaceAt(x, face + 1.2f) - 0.5f : LaneHeight(current + 1, x) - 0.6f;

                // Cornija em degraus de 2,75 m
                const float piece = 2.75f;
                for (float x = west; x < east - 0.1f; x += piece)
                {
                    float xe = Mathf.Min(east, x + piece);
                    float top = Mathf.Min(Top(x), Top(xe));
                    float bottom = Mathf.Max(Bottom(x), Bottom(xe));
                    if (top - bottom < 2.4f)
                        continue;
                    Block(x, xe + 0.01f, top - 0.5f, top - 0.05f, face - 0.1f, face + 0.28f, 0.06f);
                    Block(x, xe + 0.01f, top - 0.72f, top - 0.5f, face - 0.1f, face + 0.16f, 0.04f);
                }

                // Pilastras (ou contrafortes, no vale) e os arcos entre elas
                const float spacing = 5.5f;
                var piers = new List<float>();
                for (float x = valley ? k_StairX0 + 3f : west + 0.5f; x <= east - 0.4f; x += spacing)
                    piers.Add(x);
                float depth = valley ? 1.4f : 0.22f, half = valley ? 0.55f : 0.35f;
                foreach (float x in piers)
                {
                    float top = Top(x) - 0.75f, bottom = Bottom(x);
                    if (top - bottom < (valley ? 2f : 2.4f))
                        continue;
                    if (valley)
                    {
                        float shoulder = Mathf.Lerp(bottom, top, 0.7f);
                        Block(x - half, x + half, bottom, shoulder, face - 0.1f, face + depth, 0.08f);
                        Block(x - half * 0.85f, x + half * 0.85f, shoulder - 0.1f, top, face - 0.1f, face + depth * 0.55f, 0.08f);
                        // Capas dos dois degraus do contraforte
                        Block(x - half - 0.06f, x + half + 0.06f, shoulder - 0.05f, shoulder + 0.22f, face + depth * 0.5f,
                            face + depth + 0.06f, 0.05f);
                        Block(x - half * 0.85f - 0.06f, x + half * 0.85f + 0.06f, top - 0.05f, top + 0.2f, face - 0.1f,
                            face + depth * 0.55f + 0.06f, 0.05f);
                    }
                    else
                    {
                        Block(x - half, x + half, bottom, top, face - 0.1f, face + depth, 0.04f);
                        Block(x - half - 0.05f, x + half + 0.05f, bottom, bottom + 0.9f, face - 0.1f, face + depth + 0.05f, 0.04f);
                    }
                }

                for (int i = 0; i + 1 < piers.Count; i++)
                {
                    float xa = piers[i] + half, xb = piers[i + 1] - half;
                    float radius = (xb - xa) * 0.5f;
                    float spring = Mathf.Max(Bottom(piers[i]), Bottom(piers[i + 1])) + (valley ? 1.6f : 1.1f);
                    float roof = Mathf.Min(Top(piers[i]), Top(piers[i + 1])) - 0.9f;
                    if (radius < 1f || spring + radius + 0.45f > roof)
                        continue;
                    float cx = (xa + xb) * 0.5f;
                    const int stones = 9;
                    float tangent = Mathf.PI * radius / stones - 0.05f;
                    for (int k = 0; k < stones; k++)
                    {
                        float angle = (k + 0.5f) / stones * 180f;
                        float rad = angle * Mathf.Deg2Rad;
                        var center = new Vector3(cx + Mathf.Cos(rad) * (radius - 0.22f), spring + Mathf.Sin(rad) * (radius - 0.22f),
                            face + 0.03f);
                        BlockMesh.ChamferBox(s_Ruins.Pick(), center, new Vector3(tangent, 0.44f, 0.16f),
                            Quaternion.Euler(0f, 0f, angle - 90f), 0.04f);
                    }

                    // Impostas no nascimento do arco
                    foreach (float x in new[] { xa, xb })
                        Block(x - 0.2f, x + 0.2f, spring - 0.25f, spring, face - 0.05f, face + 0.12f, 0.03f);
                }

                // Soco no pé da face do vale
                if (valley)
                    for (float x = west; x < east - 0.1f; x += piece)
                    {
                        float xe = Mathf.Min(east, x + piece);
                        float ground = Mathf.Min(Bottom(x), Bottom(xe)) + 0.5f;
                        if (Top(x) - ground < 1.5f)
                            continue;
                        Block(x, xe + 0.01f, ground - 0.8f, ground + 0.75f, face - 0.1f, face + 0.4f, 0.06f);
                    }
            }
        }

        // Rocha encostada nas faces de fora dos patamares (pedido do usuário em 2026-11-17: os corpos de pedra ficavam
        // soltos na frente do penhasco, com vãos atrás e embaixo): rochedos lascados do chão até 0,7 m abaixo do piso,
        // com o topo aparado, encostados e entrando no corpo do patamar, e um mais baixo à frente (sorteio próprio)
        static void StairRockFill()
        {
            var random = new System.Random(5263);
            float drop = StairDrop;
            float h1 = s_StairTop - drop, h2 = s_StairTop - 2f * drop, h3 = s_StairTop - 3f * drop;
            float eastX = k_StairX1 + k_StairLanding, westX = k_StairX0 - k_StairLanding;
            foreach ((float x, float dir, float z0, float z1, float height) in new[]
                     {
                         (eastX, 1f, k_StairSouth, k_StairSouth + 2f * k_StairLane, h1),
                         (eastX, 1f, k_StairSouth + 2f * k_StairLane, k_StairSouth + 4f * k_StairLane, h3),
                         (westX, -1f, k_StairSouth + k_StairLane + 0.5f, k_StairSouth + 3f * k_StairLane - 0.3f, h2),
                     })
            {
                for (float z = z0 + 1.6f; z < z1 - 0.8f; z += 3.2f)
                {
                    float reach = 1.4f + (float)random.NextDouble() * 1.2f;
                    float ground = SurfaceAt(x + dir * reach, z);
                    float top = height - 0.7f;
                    if (top - ground < 1.2f)
                        continue;
                    float width = 3.6f + (float)random.NextDouble() * 1.6f;
                    StackedRock(new Vector3(x + dir * reach, ground - 0.3f, z), width, top, random);
                    float lowTop = Mathf.Lerp(ground, top, 0.45f);
                    float ground2 = SurfaceAt(x + dir * (reach + width * 0.6f), z);
                    if (lowTop - ground2 > 1f)
                        StackedRock(new Vector3(x + dir * (reach + width * 0.6f), ground2 - 0.3f,
                            z + (float)random.NextDouble() - 0.5f), width * 0.8f, lowTop, random);
                }
            }
        }

        // Blocos de rocha empilhados (as rochas de antes) do pé até 'top', afinando para cima
        static void StackedRock(Vector3 foot, float width, float top, System.Random random)
        {
            float R(float min, float max) => min + (float)random.NextDouble() * (max - min);
            float y = foot.y;
            int parts = top - y > 4f ? 3 : 2;
            float each = (top - y) / parts;
            for (int i = 0; i < parts; i++)
            {
                float h = i == parts - 1 ? top - y : each * R(0.9f, 1.1f) + each * 0.1f;
                if (h < 0.3f)
                    break;
                Quaternion yaw = Quaternion.Euler(0f, R(0f, 360f), 0f);
                ArquipelagoRuinKit.Pillar(s_Rocks.Pick(), new Vector3(foot.x + R(-0.3f, 0.3f), y + h * 0.5f,
                    foot.z + R(-0.3f, 0.3f)), new Vector2(width, width * R(0.75f, 1.1f)), h, yaw, width * 0.15f);
                y += h * 0.9f;
                width *= 0.8f;
            }
        }

        // Linha do guarda-corpo da beira do penhasco: de x 300 até a chegada da escadaria, onde a beira fica a 2 m,
        // no chão (a chegada e o primeiro lance continuam a linha)
        static List<Vector3> EdgeRailLine()
        {
            var line = new List<Vector3>();
            float end = k_StairX0 - k_StairLanding - k_ArrivalExtra, corner = k_StairSouth + k_StairLane - 0.25f;
            for (float x = k_EdgeWest; ; x = Mathf.Min(x + 2f, end))
            {
                if (x >= end - 0.01f)
                {
                    // Pilar da quina noroeste do patamar da chegada, na altura do piso dele
                    StairHeights();
                    line.Add(new Vector3(end, s_StairTop, corner));
                    break;
                }

                float z = 222f;
                while (z < 250f && CliffSigned(x, z) > k_EdgeRail)
                    z += 0.25f;
                z = Mathf.Min(z, corner + (end - x) * 0.6f);
                line.Add(new Vector3(x, SurfaceAt(x, z), z));
            }

            return line;
        }

        // Guarda-corpo de balaústres como o da praça do Arquipélago (ArquipelagoBuilder.Balusters: balaústres de
        // 0,3 m a cada ~2 m, corrimão chanfrado e soleira, mais alta na escada para cobrir os degraus) por uma linha
        // de pontos do chão, com pilares de capa moldurada nas pontas e nas quinas (o pilar cobre a junta: corrimão e
        // soleira param na face dele, nada sobreposto) e colisão em cada trecho
        static void Railing(Transform colliders, params Vector3[] line)
        {
            const float pier = 0.28f;   // meia largura do pilar
            bool Pier(int i)
            {
                if (i == 0 || i == line.Length - 1)
                    return true;
                Vector3 a = line[i] - line[i - 1], b = line[i + 1] - line[i];
                return Vector3.Angle(new Vector3(a.x, 0f, a.z), new Vector3(b.x, 0f, b.z)) > 20f ||
                       Mathf.Abs(a.y / Mathf.Max(0.01f, new Vector2(a.x, a.z).magnitude) -
                                 b.y / Mathf.Max(0.01f, new Vector2(b.x, b.z).magnitude)) > 0.08f;
            }

            for (int i = 0; i < line.Length; i++)
            {
                if (!Pier(i))
                    continue;
                Vector3 p = line[i];
                BlockMesh.ChamferBox(s_Ruins.Pick(), p + Vector3.up * 0.55f, new Vector3(2f * pier, 1.7f, 2f * pier),
                    Quaternion.identity, 0.04f);
                BlockMesh.ChamferBox(s_Ruins.Pick(), p + Vector3.up * 1.47f, new Vector3(0.72f, 0.14f, 0.72f),
                    Quaternion.identity, 0.04f);
                BlockMesh.ChamferBox(s_Ruins.Pick(), p + Vector3.up * 1.6f, new Vector3(0.46f, 0.12f, 0.46f),
                    Quaternion.identity, 0.04f);
            }

            for (int i = 0; i + 1 < line.Length; i++)
            {
                Vector3 a = line[i], b = line[i + 1], d = b - a;
                var flat = new Vector3(d.x, 0f, d.z);
                float run = flat.magnitude;
                if (run < 2f * pier + 0.1f)
                    continue;
                bool pa = Pier(i), pb = Pier(i + 1);
                // Corrimão e soleira de face a face dos pilares (sem pilar, até o ponto, emendando com o próximo)
                Vector3 a2 = pa ? a + d * (pier / run) : a, b2 = pb ? b - d * (pier / run) : b;
                Vector3 inner = b2 - a2;
                float length = inner.magnitude + (pa && pb ? 0f : 0.05f);
                Quaternion along = Quaternion.LookRotation(inner);
                Quaternion yaw = Quaternion.LookRotation(flat);
                int count = Mathf.Max(1, Mathf.RoundToInt(run / 2f));
                for (int k = pa ? 1 : 0; k < count; k++)
                    BlockMesh.Box(s_Ruins.Pick(), Vector3.Lerp(a, b, (float)k / count) + Vector3.up * 0.4f,
                        new Vector3(0.3f, 1.4f, 0.3f), yaw);
                Vector3 middle = (a2 + b2) * 0.5f;
                BlockMesh.ChamferBox(s_Ruins.Pick(), middle + Vector3.up * 1.2f, new Vector3(0.5f, 0.25f, length), along,
                    0.05f);
                bool sloped = Mathf.Abs(d.y) > 0.01f;
                BlockMesh.Box(s_Ruins.Pick(), middle + Vector3.up * (sloped ? -0.1f : 0.1f),
                    new Vector3(0.52f, sloped ? 0.6f : 0.2f, length), along);

                var box = new GameObject("Guarda_Corpo");
                box.transform.SetParent(colliders, false);
                box.transform.SetPositionAndRotation((a + b) * 0.5f + Vector3.up * 1.4f, Quaternion.LookRotation(d));
                box.AddComponent<BoxCollider>().size = new Vector3(0.5f, 3.4f, d.magnitude);
            }
        }

        // ---------- cachoeira ----------

        static void BuildWaterfall()
        {
            River stream = s_Rivers.Find(river => river.Plateau);
            if (stream == null)
                return;
            int last = stream.Points.Count - 1;
            Vector3 end = CellToWorld(stream.Points[last]);
            Vector2 flow = (stream.Points[last] - stream.Points[last - 6]).normalized;
            var dir = new Vector3(flow.x, 0f, flow.y);
            var side = new Vector3(dir.z, 0f, -dir.x);
            float pool = s_Rivers[0].Surface[0];
            const float width = 5f;
            const int columns = 5;

            Physics.SyncTransforms();
            bool Ground(Vector3 p, out Vector3 point, out Vector3 normal)
            {
                bool hit = Physics.Raycast(new Vector3(p.x, 200f, p.z), Vector3.down, out RaycastHit info, 400f, ~0,
                    QueryTriggerInteraction.Ignore);
                point = hit ? info.point : new Vector3(p.x, SurfaceAt(p.x, p.z), p.z);
                normal = hit ? info.normal : Vector3.up;
                return hit;
            }

            var mesh = new MeshData();
            float travelled = 0f;
            int rows = 0;
            var previous = Vector3.zero;
            Vector3 ledge = Vector3.zero, foot = end;
            float ledgeBest = 0f;
            for (float s = -3f; s <= 30f; s += 0.5f)
            {
                Vector3 middle = end + dir * s;
                Ground(middle, out Vector3 mid, out Vector3 midNormal);
                bool done = s > 6f && mid.y <= pool + 0.05f;
                float half = width * 0.5f * Mathf.Lerp(0.7f, 1f, Mathf.Clamp01((s + 3f) / 9f));
                if (rows > 0)
                    travelled += Vector3.Distance(mid, previous);
                previous = mid;
                for (int c = 0; c < columns; c++)
                {
                    float u = (float)c / (columns - 1);
                    Ground(middle + side * ((u - 0.5f) * 2f * half), out Vector3 point, out Vector3 normal);
                    Vector3 vertex = done ? new Vector3(point.x, pool - 0.04f, point.z) : point + normal * 0.32f;
                    mesh.Vertices.Add(vertex);
                    mesh.Normals.Add(normal);
                    mesh.Uvs.Add(new Vector2(u * width, travelled));
                }

                // Onde a água bate no ressalto do meio (o trecho mais plano da queda) e o pé
                if (s > 2f && !done && midNormal.y > ledgeBest && mid.y < end.y - 8f && mid.y > pool + 6f)
                {
                    ledgeBest = midNormal.y;
                    ledge = mid;
                }

                foot = mid;
                rows++;
                if (done)
                    break;
            }

            for (int r = 0; r + 1 < rows; r++)
            for (int c = 0; c + 1 < columns; c++)
            {
                int a = r * columns + c;
                mesh.Triangles.Add(a);
                mesh.Triangles.Add(a + columns);
                mesh.Triangles.Add(a + columns + 1);
                mesh.Triangles.Add(a);
                mesh.Triangles.Add(a + columns + 1);
                mesh.Triangles.Add(a + 1);
            }

            Material material = GridTextureKit.LoadOrCreate("Bosque_Cachoeira");
            Shader shader = Shader.Find("Icaro/Waterfall");
            if (shader)
            {
                material.shader = shader;
                material.SetFloat("_Width", width);
                EditorUtility.SetDirty(material);
            }

            GridSceneKit.CreateObject(s_Prefix + "_Cachoeira", "Cachoeira", mesh, material, s_World, false, false, false);

            var root = new GameObject("Cachoeira_Nevoa").transform;
            root.SetParent(s_World, false);
            Mist(new Vector3(foot.x, pool + 0.4f, foot.z), 1.5f, root);
            if (ledgeBest > 0f)
                Mist(ledge + Vector3.up * 0.6f, 0.9f, root);
        }

        // Névoa de água batendo: rolos claros que abrem para os lados e somem (partículas em laço: param com o mundo)
        static void Mist(Vector3 position, float scale, Transform parent)
        {
            var go = new GameObject("Nevoa_Agua");
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var system = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = system.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f * scale, 2.2f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(1.2f * scale, 2.6f * scale);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.55f, 0.8f, 0.86f, 0.5f),
                new Color(0.8f, 0.95f, 1f, 0.35f));
            main.maxParticles = 80;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 14f;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = 1.8f * scale;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 1.8f));
            ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
            color.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
            color.color = fade;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = SmokeMaterial();
            renderer.sortMode = ParticleSystemSortMode.Distance;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        // ---------- pé do paredão ----------

        // Pilhas de rocha encostadas no pé do penhasco, com trepadeiras, de ponta a ponta do trecho que se vê
        static void BuildCliffFoot()
        {
            float stairWest = k_StairX0 - k_StairLanding - 5f, stairEast = k_StairX1 + k_StairLanding + 5f;
            River stream = s_Rivers.Find(river => river.Plateau);
            float fallX = stream != null ? stream.Points[stream.Points.Count - 1].x * k_Cell : -999f;
            for (float x = 214f; x < 440f; x += R(6.5f, 10f))
            {
                if (x > stairWest && x < stairEast || Mathf.Abs(x - fallX) < 9f)
                    continue;
                // O pé: o primeiro ponto, indo para o norte, já fora da face
                float z = k_PlanSouth + 185f;
                while (z < k_PlanSouth + 232f && CliffSigned(x, z) > -8.5f)
                    z += 0.5f;
                Vector3 foot = OnSurface(new Vector3(x, 0f, z + R(-1.5f, 0.5f)));
                float px = x, pz = z;
                Piece("Pilha_Rocha", foot, () =>
                {
                    RockPile(foot, R(3f, 5f), R(4f, 9f), Vector3.forward);
                    if (s_Random.NextDouble() < 0.5)
                        RockCluster(OnSurface(new Vector3(px + R(-3f, 3f), 0f, pz + R(3f, 6f))), 2.2f, 3);
                });
            }
        }
    }
}
