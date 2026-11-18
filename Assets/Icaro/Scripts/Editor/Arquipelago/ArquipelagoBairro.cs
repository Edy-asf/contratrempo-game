using UnityEngine;
using MeshData = Icaro.EditorTools.GridSceneKit.MeshData;

namespace Icaro.EditorTools
{
    // Bairro Inclinado (sala 10): um quarteirão da cidade afundada que cedeu e ficou inclinado ~8° (a rua dele vira
    // uma rampa larga do chão até 7 m, com as casas tortas dos dois lados), uma passarela de pedra no alto saindo da
    // ponta do quarteirão por cima da rua até o terraço de um sobrado (com escada para o chão), uma casa tombada
    // cujo telhado virou rampa até o terraço da casa vizinha e casas inteiras em volta, uma fonte e fachadas partidas.
    // Detalhado em 2026-11-17 (pedido do usuário): as casas e construções são modelos do Blender
    // (ArteFonte/Arquipelago/Bairro/bairro.py: casas de 2 e 3 andares com sacadas, janelas em arco, telhados de lajes
    // e chaminés, uma casa aberta com escada por dentro e uma partida; o mercado coberto, as termas de cúpula, o
    // templo do bairro e o arco da rua; lampiões, estátua, bancos, escombros e telhas), a rua do quarteirão ganhou
    // lajes reais, bueiros e uma escadaria pública com patamar, e a pracinha da fonte um calçamento em anéis.
    // Coordenadas locais em metros a partir do meio da ilha (x para leste, z para o norte), no chão das ruas.
    public static partial class ArquipelagoBuilder
    {
        static Vector3 BairroCenter => CellToWorld(k_Islands[k_Bairro].Center, k_Islands[k_Bairro].Height);

        static Vector3 BL(float x, float y, float z) => BairroCenter + new Vector3(x, y, z);

        // Musgo: mais nas partes baixas e nas beiradas; as lajes do alto ficam mais limpas
        static float BairroMoss(Vector3 p)
        {
            float low = Mathf.InverseLerp(6f, 1.5f, p.y);
            return 0.3f + low * 0.25f + (MossNoise(p) - 0.5f) * 1.1f;
        }

        const string k_BairroFolder = "Assets/Icaro/Models/Arquipelago/Bairro/";

        // Largura (x) e fundo (z) das casas do kit, com o soco; a frente (porta) fica para +z
        static Vector2 BairroHouseSize(string model)
        {
            switch (model)
            {
                case "AR_Bairro_Casa_B": return new Vector2(8.4f, 7.4f);
                case "AR_Bairro_Casa_Estreita": return new Vector2(5f, 7.9f);
                case "AR_Bairro_Casa_Larga": return new Vector2(10.4f, 6.9f);
                case "AR_Bairro_Casa_Aberta": return new Vector2(8.4f, 7.4f);
                default: return new Vector2(7.4f, 6.4f);   // Casa_A e Casa_Partida
            }
        }

        // Parte de dentro das construções do Bairro (lado inteiro em x e z, altura), onde inimigo nenhum nasce; os
        // objetos soltos (PR_) não têm
        static Vector3 BairroInterior(string model)
        {
            switch (model)
            {
                case "AR_Bairro_Mercado": return new Vector3(16.6f, 12f, 8.6f);
                case "AR_Bairro_Termas": return new Vector3(14.6f, 16f, 14.6f);
                case "AR_Bairro_Templo": return new Vector3(8f, 14f, 13f);
                case "AR_Bairro_Arco_Rua": return Vector3.zero;
            }

            if (!model.StartsWith("AR_Bairro_Casa"))
                return Vector3.zero;
            Vector2 size = BairroHouseSize(model);
            return new Vector3(size.x, 16f, size.y);
        }

        static void BairroModel(RuinMesh mesh, MeshData bronze, string model, Vector3 position, Quaternion rotation) =>
            AutoPiece(model.Replace("AR_", "").Replace("PR_", ""), position, () =>
            {
                Matrix4x4 place = Matrix4x4.TRS(position, rotation, Vector3.one);
                if (!AddTowerModel(mesh, PieceBronze(bronze), model, place, k_BairroFolder))
                    return;
                Vector3 inside = BairroInterior(model);
                if (inside.x > 0f)
                    AddNoSpawnZone(model.Replace("AR_", ""), place, Vector2.zero, inside);
            });

        // Giro que deixa a frente (+z do modelo) virada para 'target' (no plano)
        static Quaternion BairroFacing(Vector3 from, Vector3 target)
        {
            Vector3 d = target - from;
            d.y = 0f;
            return Quaternion.LookRotation(d.normalized, Vector3.up);
        }

        static void BuildBairro(RuinMesh mesh, Transform world)
        {
            var bronze = new MeshData();

            var random = new System.Random(2020);
            float R(float min, float max) => min + (float)random.NextDouble() * (max - min);
            float ground = k_Islands[k_Bairro].Height;

            // ---- o quarteirão inclinado ----
            // Laje de 22 x 40 m, a ponta sul no chão e a norte a 7 m; as casas vão em cima, tortas com ela
            const float blockLength = 40f, blockWidth = 26f, rise = 5.6f, blockYaw = 8f;
            float pitch = Mathf.Atan2(rise, blockLength) * Mathf.Rad2Deg;
            Quaternion yaw = Quaternion.Euler(0f, blockYaw, 0f);
            Quaternion tilt = yaw * Quaternion.Euler(-pitch, 0f, 0f);
            Vector3 low = BL(12f, 0f, -20f), high = low + yaw * Vector3.forward * blockLength + Vector3.up * rise;
            Vector3 up = tilt * Vector3.up, right = tilt * Vector3.right, along = tilt * Vector3.forward;
            float slabLength = Vector3.Distance(low, high);
            // Corpo: do topo inclinado até bem abaixo do chão (a ponta alta vira um paredão de 7 m)
            const float body = 9f;
            BlockMesh.ChamferBox(mesh.Pick(), (low + high) * 0.5f - up * (body * 0.5f),
                new Vector3(blockWidth, body, slabLength + 0.4f), tilt, 0.25f);
            // Meio-fio das calçadas
            foreach (float s in new[] { -1f, 1f })
                BlockMesh.Box(mesh.Pick(), (low + high) * 0.5f + right * s * 5.2f + up * 0.1f,
                    new Vector3(0.4f, 0.2f, slabLength - 1f), tilt);
            Reserve((low + high) * 0.5f, new Vector2(blockWidth * 0.5f + 1f, slabLength * 0.5f + 1f), blockYaw);
            // Lajes reais da rua (fiadas desencontradas, umas faltando) com a sarjeta no meio e um bueiro a cada 10 m
            for (int row = 0; row < Mathf.FloorToInt((slabLength - 1.2f) / 1.05f); row++)
            {
                float z = 0.6f + row * 1.05f + 0.525f;
                for (float x = -4.95f - (row % 2 == 0 ? 0f : 0.7f); x < 4.9f; x += 1.4f)
                {
                    float x0 = Mathf.Max(-4.95f, x), x1 = Mathf.Min(4.95f, x + 1.4f);
                    // a sarjeta do meio (0,4 m) fica sem laje
                    if (x0 < 0.2f && x1 > -0.2f)
                    {
                        if (x0 < -0.2f)
                            x1 = -0.2f;
                        else
                            x0 = 0.2f;
                    }

                    if (x1 - x0 < 0.3f || random.NextDouble() < 0.07)
                        continue;
                    BlockMesh.ChamferBox(mesh.Pick(), low + along * z + right * ((x0 + x1) * 0.5f) + up * 0.06f,
                        new Vector3(x1 - x0 - 0.05f, 0.12f, 1f), tilt * Quaternion.Euler(R(-0.8f, 0.8f), 0f, 0f), 0.025f);
                }

                if (row % 10 == 5)
                    FloorOpening(mesh, low + along * z + up * 0.01f, tilt, new Vector2(0.9f, 0.7f), true);   // bueiro
            }

            // Casas do kit dos dois lados, tortas com o quarteirão, a frente virada para a rua (umas partidas, uma
            // aberta com a escada por dentro); do lado oeste a fileira para 7 m antes da ponta, onde sai a passarela
            string[] street =
            {
                "AR_Bairro_Casa_A", "AR_Bairro_Casa_Estreita", "AR_Bairro_Casa_B", "AR_Bairro_Casa_Partida",
                "AR_Bairro_Casa_Larga", "AR_Bairro_Casa_Aberta", "AR_Bairro_Casa_B", "AR_Bairro_Casa_A",
            };
            for (int side = -1; side <= 1; side += 2)
            {
                float s0 = 1.2f;
                int index = side < 0 ? 0 : 3;
                float limit = side < 0 ? slabLength - 7f : slabLength - 1.2f;
                for (int guard = 0; guard < 12; guard++)
                {
                    string wanted = street[index++ % street.Length];
                    string model = null;
                    foreach (string option in new[] { wanted, "AR_Bairro_Casa_A", "AR_Bairro_Casa_Estreita" })
                    {
                        float extra = option == "AR_Bairro_Casa_Estreita" ? 1.4f : 0f;
                        if (s0 + BairroHouseSize(option).x + extra <= limit)
                        {
                            model = option;
                            break;
                        }
                    }

                    if (model == null)
                        break;
                    Vector2 size = BairroHouseSize(model);
                    // A escada de fora da casa estreita fica no -x dela: no lado leste o -x é para o pé da rua
                    float stair = model == "AR_Bairro_Casa_Estreita" ? 1.4f : 0f;
                    float center = s0 + size.x * 0.5f + (side > 0 ? stair : 0f);
                    Quaternion house = Quaternion.LookRotation(-side * right, up) * Quaternion.Euler(0f, 0f, R(-1.5f, 1.5f));
                    Vector3 foot = low + along * center + right * side * (5.7f + size.y * 0.5f) - up * 0.05f;
                    BairroModel(mesh, bronze, model, foot, house);
                    s0 += size.x + stair + R(0.5f, 1.2f);
                }
            }

            // Escombros na rua do quarteirão (cobertura baixa que rola com a inclinação)
            for (int k = 0; k < 5; k++)
            {
                Vector3 p = low + along * R(6f, slabLength - 6f) + right * R(-3.5f, 3.5f);
                BlockMesh.ChamferBox(mesh.Pick(), p + up * 0.55f, new Vector3(R(1.4f, 2.4f), 1.1f, R(1.2f, 2f)),
                    tilt * Quaternion.Euler(0f, R(0f, 90f), R(-6f, 6f)), 0.15f);
            }

            AddSpawn(2, low + along * (slabLength - 4f) + up * 0.1f);
            AddSpawn(2, low + along * (slabLength * 0.55f) + up * 0.1f);

            // ---- o sobrado do oeste e a passarela por cima da rua ----
            // Sobrado de 12 x 10 m com o terraço a 7 m (parapeito com falhas), escada na face sul até o chão
            Vector3 manor = BL(-30f, 0f, 22f);
            const float manorTop = rise;   // o terraço na altura da ponta do quarteirão
            BlockMesh.ChamferBox(mesh.Pick(), manor + Vector3.up * (manorTop * 0.5f - 0.5f),
                new Vector3(12f, manorTop + 1f, 10f), Quaternion.identity, 0.15f);
            BlockMesh.ChamferBox(mesh.Pick(), manor + Vector3.up * (manorTop - 0.2f), new Vector3(12.6f, 0.4f, 10.6f),
                Quaternion.identity, 0.08f);
            for (int k = -1; k <= 1; k++)
            {
                Opening(mesh, manor + new Vector3(k * 3.5f, 1.4f, 5f), Vector3.forward, new Vector2(1.3f, 2.4f));
                Opening(mesh, manor + new Vector3(k * 3.5f, 4.6f, 5f), Vector3.forward, new Vector2(1.1f, 1.5f));
                Opening(mesh, manor + new Vector3(-6f, 4.6f, k * 3f), Vector3.left, new Vector2(1.1f, 1.5f));
            }

            Vector3 roof = manor + Vector3.up * manorTop;
            Railing(mesh, roof + new Vector3(-6f, 0f, 5f), roof + new Vector3(6f, 0f, 5f), random);
            Railing(mesh, roof + new Vector3(-6f, 0f, -5f), roof + new Vector3(-6f, 0f, 5f), random);
            Railing(mesh, roof + new Vector3(-6f, 0f, -5f), roof + new Vector3(-2.5f, 0f, -5f), random, 0f);
            Railing(mesh, roof + new Vector3(2f, 0f, -5f), roof + new Vector3(6f, 0f, -5f), random, 0f);
            Vector3 stairTop = manor + new Vector3(-0.25f, manorTop, -5f);
            Stairs(mesh, stairTop, Vector3.back, ground, ground + manorTop, 3.5f, true, ground - 0.5f);
            Reserve(manor + new Vector3(0f, 0f, -4f), new Vector2(7.5f, 10f), 0f);
            AddSpawn(2, roof + new Vector3(-3f, 0f, 2f));

            // Passarela: viga de pedra de 3 m de largura da ponta alta do quarteirão até o terraço do sobrado, com
            // guarda-corpo e um trecho do guarda-corpo caído; dois pilares no meio da rua
            // (o tabuleiro fica 6 cm acima da laje e do terraço, onde se apoia)
            Vector3 walkStart = high + right * -8.25f;
            walkStart.y = ground + rise + 0.06f;
            Vector3 walkEnd = roof + new Vector3(6f, 0f, 0f);
            walkEnd.y = ground + rise + 0.06f;
            Vector3 walk = walkEnd - walkStart;
            Quaternion walkRot = Quaternion.LookRotation(walk.normalized, Vector3.up);
            BlockMesh.ChamferBox(mesh.Pick(), (walkStart + walkEnd) * 0.5f - Vector3.up * 0.4f,
                new Vector3(3f, 0.8f, walk.magnitude + 1.2f), walkRot, 0.1f);
            Vector3 side3 = walkRot * Vector3.right;
            Railing(mesh, walkStart + side3 * 1.3f, walkEnd + side3 * 1.3f, random, 0.25f);
            Railing(mesh, walkStart - side3 * 1.3f, walkEnd - side3 * 1.3f, random, 0.25f);
            foreach (float t in new[] { 0.33f, 0.66f })
            {
                Vector3 pier = Vector3.Lerp(walkStart, walkEnd, t);
                BlockMesh.ChamferBox(mesh.Pick(), new Vector3(pier.x, (ground - 0.5f + pier.y - 0.8f) * 0.5f, pier.z),
                    new Vector3(2.2f, pier.y - 0.8f - ground + 0.5f, 2.2f), walkRot, 0.15f);
            }

            s_ConnectionPoints.AddRange(new[] { walkStart, walkEnd });

            // ---- a casa tombada (telhado-rampa) e a vizinha de terraço ----
            // A casa vizinha (8 x 8 m, terraço a 4,5 m) e a tombada encostada nela pelo oeste: o telhado da tombada
            // desce do terraço da vizinha até o chão
            Vector3 neighbor = BL(-12f, 0f, -14f);
            const float neighborTop = 4.5f;
            BlockMesh.ChamferBox(mesh.Pick(), neighbor + Vector3.up * (neighborTop * 0.5f - 0.5f),
                new Vector3(8f, neighborTop + 1f, 8f), Quaternion.identity, 0.12f);
            Opening(mesh, neighbor + new Vector3(0f, 1.2f, -4f), Vector3.back, new Vector2(1.3f, 2.2f));
            Opening(mesh, neighbor + new Vector3(4f, 3f, 1.5f), Vector3.right, new Vector2(1f, 1.3f));
            Railing(mesh, neighbor + new Vector3(-4f, neighborTop, 4f), neighbor + new Vector3(4f, neighborTop, 4f),
                random);
            Railing(mesh, neighbor + new Vector3(4f, neighborTop, -4f), neighbor + new Vector3(4f, neighborTop, 4f),
                random);
            AddSpawn(2, neighbor + new Vector3(1f, neighborTop, 0f));
            Vector3 rampHigh = neighbor + new Vector3(-4f, neighborTop, 0f);
            Vector3 rampLow = neighbor + new Vector3(-15f, 0.1f, 0f);
            Slope(mesh.Pick(), rampLow, rampHigh, 8f);
            // Corpo da casa tombada embaixo do telhado: as paredes deitadas, com as janelas viradas para o céu
            Quaternion fallen = Quaternion.LookRotation(rampHigh - rampLow, Vector3.up);
            Vector3 fu = fallen * Vector3.up;
            BlockMesh.ChamferBox(mesh.Pick(), (rampLow + rampHigh) * 0.5f - fu * 2.2f,
                new Vector3(7.4f, 3.6f, Vector3.Distance(rampLow, rampHigh) - 0.6f), fallen, 0.12f);
            Opening(mesh, (rampLow + rampHigh) * 0.5f + fallen * new Vector3(3.73f, -1.6f, 0f), fallen * Vector3.right,
                new Vector2(1.2f, 1f));
            // Cumeeira partida no meio do telhado-rampa e telhas soltas no pé
            BlockMesh.ChamferBox(mesh.Pick(), Vector3.Lerp(rampLow, rampHigh, 0.7f) + fu * 0.25f,
                new Vector3(0.6f, 0.5f, 2.5f), fallen * Quaternion.Euler(0f, 0f, 12f), 0.06f);
            for (int k = 0; k < 3; k++)
                BlockMesh.ChamferBox(mesh.Pick(), rampLow + new Vector3(R(-2f, 2f), 0.2f, R(-5f, 5f)),
                    new Vector3(R(0.8f, 1.4f), 0.4f, R(0.6f, 1f)), Quaternion.Euler(R(-10f, 10f), R(0f, 90f), 0f), 0.06f);
            Reserve(neighbor + new Vector3(-6f, 0f, 0f), new Vector2(11.5f, 5f), 0f);

            // ---- casas do kit em volta, viradas para o meio do bairro (cobertura alta) ----
            Vector3 middle = BL(0f, 0f, 0f);
            (Vector2 pos, string model)[] houses =
            {
                (new Vector2(36f, -30f), "AR_Bairro_Casa_Larga"),
                (new Vector2(40f, 18f), "AR_Bairro_Casa_B"),
                (new Vector2(-40f, -6f), "AR_Bairro_Casa_A"),
                (new Vector2(26f, 40f), "AR_Bairro_Casa_Estreita"),
                (new Vector2(20f, -42f), "AR_Bairro_Casa_Partida"),
            };
            foreach ((Vector2 pos, string model) in houses)
            {
                Vector3 foot = BL(pos.x, -0.1f, pos.y);
                Quaternion rot = BairroFacing(foot, middle) * Quaternion.Euler(0f, R(-8f, 8f), 0f);
                BairroModel(mesh, bronze, model, foot, rot);
                Vector2 size = BairroHouseSize(model);
                Reserve(foot, size * 0.5f + new Vector2(2f, 2f), rot.eulerAngles.y);
            }

            // ---- as construções ----
            // Mercado coberto a oeste, a frente aberta para o leste
            Vector3 market = BL(-38f, -0.1f, -22f);
            BairroModel(mesh, bronze, "AR_Bairro_Mercado", market, Quaternion.Euler(0f, 90f, 0f));
            Reserve(market, new Vector2(5f, 9f), 0f);
            AddSpawn(2, market + new Vector3(1f, 0.5f, 0f));
            // Termas a leste, a frente para a pracinha
            Vector3 baths = BL(42f, -0.1f, -6f);
            BairroModel(mesh, bronze, "AR_Bairro_Termas", baths, Quaternion.Euler(0f, -90f, 0f));
            Reserve(baths, new Vector2(8.5f, 8.5f), 0f);
            AddSpawn(2, baths + new Vector3(0f, 0.7f, 0f));
            // Templo do bairro ao norte, a escadaria para o sul
            Vector3 temple = BL(6f, -0.1f, 38f);
            BairroModel(mesh, bronze, "AR_Bairro_Templo", temple, Quaternion.Euler(0f, 180f, 0f));
            Reserve(temple, new Vector2(5f, 7.5f), 0f);
            AddSpawn(2, temple + new Vector3(0f, 1.5f, -2f));
            // Arco da rua no pé do quarteirão
            Vector3 gate = low - yaw * Vector3.forward * 1.6f;
            gate.y = BairroCenter.y - 0.1f;
            BairroModel(mesh, bronze, "AR_Bairro_Arco_Rua", gate, yaw);
            Reserve(gate, new Vector2(7f, 2f), blockYaw);

            // Escadaria pública da ponta alta do quarteirão até o chão do norte: dois lances com um patamar
            Vector3 north = yaw * Vector3.forward;
            float half = rise * 0.5f;
            Vector3 landingFoot = Stairs(mesh, high + north * 0.2f, north, ground + half, ground + rise, 4.5f, true,
                ground - 0.5f);
            Vector3 landing = landingFoot + north * 1.5f;
            BlockMesh.ChamferBox(mesh.Pick(), new Vector3(landing.x, (ground - 0.5f + ground + half) * 0.5f, landing.z),
                new Vector3(5.5f, half + 0.5f, 3f), yaw, 0.1f);
            Stairs(mesh, landingFoot + north * 3f, north, ground, ground + half, 4.5f, true, ground - 0.5f);
            Reserve(landing, new Vector2(3.5f, 9f), blockYaw);

            // Lampiões em volta da pracinha e no pé do quarteirão, a estátua no caminho da entrada e bancos
            foreach (Vector2 lamp in new[]
                     {
                         new Vector2(-16f, -4f), new Vector2(-4f, -4f), new Vector2(-16f, 8f), new Vector2(-4f, 8f),
                         new Vector2(2f, -24f), new Vector2(-6f, -40f), new Vector2(-24f, 30f), new Vector2(30f, 4f),
                     })
                BairroModel(mesh, bronze, "PR_Bairro_Lampiao", BL(lamp.x, -0.05f, lamp.y),
                    Quaternion.Euler(0f, R(0f, 360f), 0f));
            Vector3 statue = BL(-1f, -0.05f, -31f);
            BairroModel(mesh, bronze, "PR_Bairro_Estatua", statue, Quaternion.Euler(0f, 200f, 0f));
            Reserve(statue, new Vector2(1.5f, 1.5f), 0f);
            Vector3 fountainAt = BL(-10f, 0f, 2f);
            foreach (Vector2 seat in new[] { new Vector2(-10f, -5.4f), new Vector2(-10f, 9.4f), new Vector2(-19.4f, 2f) })
            {
                Vector3 foot = BL(seat.x, -0.05f, seat.y);
                BairroModel(mesh, bronze, "PR_Bairro_Banco", foot, BairroFacing(foot, fountainAt) * Quaternion.Euler(0f, 90f, 0f));
            }

            // Escombros soltos e encostados (o lado reto atrás, contra a parede) e telhas caídas
            BairroModel(mesh, bronze, "PR_Bairro_Escombros_A", BL(-4f, -0.1f, 24f), Quaternion.Euler(0f, 30f, 0f));
            BairroModel(mesh, bronze, "PR_Bairro_Escombros_A", BL(30f, -0.1f, -16f), Quaternion.Euler(0f, 110f, 0f));
            BairroModel(mesh, bronze, "PR_Bairro_Escombros_Encostado", BL(33.6f, -0.1f, -11f), Quaternion.Euler(0f, -90f, 0f));
            BairroModel(mesh, bronze, "PR_Bairro_Escombros_Encostado", BL(-43.6f, -0.1f, -26f), Quaternion.Euler(0f, 90f, 0f));
            foreach (Vector2 tiles in new[] { new Vector2(14f, 28f), new Vector2(-22f, 6f), new Vector2(24f, -24f),
                         new Vector2(-30f, -36f) })
                BairroModel(mesh, bronze, "PR_Bairro_Telhas", BL(tiles.x, -0.05f, tiles.y),
                    Quaternion.Euler(0f, R(0f, 360f), 0f));

            // ---- a pracinha: fonte partida e fachadas soltas ----
            Vector3 fountain = BL(-10f, 0f, 2f);
            BlockMesh.Tile = k_Cell * 0.75f;
            BlockMesh.SweepArc(mesh.Pick(), fountain, Vector3.up, Vector3.forward, 3.6f,
                BlockMesh.Chamfered(0.8f, 0.9f, 0.1f, new Vector2(0f, 0.45f)), 0f, 300f, 20);
            BlockMesh.Tile = k_Cell;
            BlockMesh.Prism(mesh.Pick(), fountain, Vector3.up, 2.2f, 0.7f, 8, 22.5f);
            BlockMesh.Prism(mesh.Pick(), fountain + Vector3.up * 2.2f, Vector3.up, 0.3f, 1.4f, 8, 22.5f);
            Reserve(fountain, new Vector2(4.5f, 4.5f), 0f);
            // Calçamento em anéis em volta da fonte (lajes curvas, umas faltando e outras levantadas)
            foreach (float ringRadius in new[] { 4.9f, 6.1f, 7.3f, 8.5f })
            {
                int count = Mathf.RoundToInt(2f * Mathf.PI * ringRadius / 1.3f);
                float offset = R(0f, 360f);
                for (int k = 0; k < count; k++)
                {
                    if (random.NextDouble() < 0.14)
                        continue;
                    float angle = offset + 360f * k / count;
                    Vector3 dirRing = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
                    float lifted = random.NextDouble() < 0.08 ? R(4f, 10f) : R(-0.6f, 0.6f);
                    BlockMesh.ChamferBox(mesh.Pick(), fountain + dirRing * ringRadius + Vector3.up * 0.06f,
                        new Vector3(2f * Mathf.PI * ringRadius / count - 0.06f, 0.12f, 1.12f),
                        Quaternion.LookRotation(dirRing) * Quaternion.Euler(lifted, 0f, 0f), 0.025f);
                }
            }

            Reserve(fountain, new Vector2(9f, 9f), 0f);

            (Vector2 pos, float yawDeg, float length)[] facades =
            {
                (new Vector2(-24f, -34f), 90f, 9f), (new Vector2(22f, -42f), 10f, 7f),
                (new Vector2(-44f, 20f), 0f, 8f),
            };
            foreach ((Vector2 pos, float yawDeg, float length) in facades)
            {
                Vector3 foot = BL(pos.x, -0.2f, pos.y);
                Quaternion rot = Quaternion.Euler(0f, yawDeg, R(-4f, 4f));
                ArquipelagoRuinKit.AshlarWall(mesh, foot, rot, length, R(3.5f, 5.5f), 0.9f, random);
                Opening(mesh, foot + rot * new Vector3(0f, 1.3f, 0.5f), rot * Vector3.forward, new Vector2(1.2f, 2f));
                Reserve(foot, new Vector2(length * 0.5f + 0.5f, 1.5f), yawDeg);
            }
        
            GridSceneKit.CreateObject(k_Prefix + "_Bairro_Bronze", "Bairro_Bronze", bronze, BronzeMaterial(), world, false);
        }
    }
}
