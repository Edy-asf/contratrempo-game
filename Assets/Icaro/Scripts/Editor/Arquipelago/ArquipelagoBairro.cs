using UnityEngine;
using MeshData = Icaro.EditorTools.GridSceneKit.MeshData;

namespace Icaro.EditorTools
{
    // Bairro Inclinado (sala 10): um quarteirão da cidade afundada que cedeu e ficou inclinado ~8° (a rua dele vira
    // uma rampa larga do chão até 7 m, com as casas tortas dos dois lados), uma passarela de pedra no alto saindo da
    // ponta do quarteirão por cima da rua até o terraço de um sobrado (com escada para o chão), uma casa tombada
    // cujo telhado virou rampa até o terraço da casa vizinha e casas inteiras em volta, uma fonte e fachadas partidas.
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

        static void BuildBairro(RuinMesh mesh)
        {
            var random = new System.Random(2020);
            float R(float min, float max) => min + (float)random.NextDouble() * (max - min);
            float ground = k_Islands[k_Bairro].Height;

            // ---- o quarteirão inclinado ----
            // Laje de 22 x 40 m, a ponta sul no chão e a norte a 7 m; as casas vão em cima, tortas com ela
            const float blockLength = 40f, blockWidth = 22f, rise = 5.6f, blockYaw = 8f;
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
            // Meio-fio das calçadas e a sarjeta escura no meio da rua
            foreach (float s in new[] { -1f, 1f })
                BlockMesh.Box(mesh.Pick(), (low + high) * 0.5f + right * s * 5.2f + up * 0.1f,
                    new Vector3(0.4f, 0.2f, slabLength - 1f), tilt);
            BlockMesh.Box(mesh.Dark, (low + high) * 0.5f + up * 0.02f, new Vector3(0.5f, 0.04f, slabLength - 2f), tilt);
            Reserve((low + high) * 0.5f, new Vector2(blockWidth * 0.5f + 1f, slabLength * 0.5f + 1f), blockYaw);

            // Casas dos dois lados (5,5 m de fundo, 4 a 6,5 m de altura acima da laje), tortas com o quarteirão,
            // portas e janelas escuras viradas para a rua; umas com o alto partido
            for (int side = -1; side <= 1; side += 2)
            {
                float s0 = 1.5f;
                int index = 0;
                // Do lado oeste a fileira para 7 m antes da ponta: ali sai a passarela
                float limit = side < 0 ? slabLength - 7f : slabLength - 1.5f;
                while (s0 < limit - 2.5f)
                {
                    float front = R(6.5f, 8.5f);
                    if (s0 + front > limit)
                        front = limit - s0;
                    if (front < 4f)
                        break;
                    float height = R(4f, 6.5f);
                    bool broken = random.NextDouble() < 0.35;
                    Vector3 foot = low + along * (s0 + front * 0.5f) + right * side * 8.25f;
                    Quaternion house = tilt * Quaternion.Euler(0f, 0f, side * R(0f, 3f));
                    Vector3 hu = house * Vector3.up;
                    float h = broken ? height * 0.6f : height;
                    BlockMesh.ChamferBox(mesh.Pick(), foot + hu * (h * 0.5f - 0.4f), new Vector3(5.5f, h + 0.8f, front - 0.2f),
                        house, 0.12f);
                    if (broken)
                    {
                        // Restos do andar de cima: dois pedaços de parede de alturas diferentes
                        BlockMesh.ChamferBox(mesh.Pick(), foot + hu * (h + 1.2f) + house * Vector3.right * (-side * 2.3f),
                            new Vector3(0.9f, 2.4f, front * 0.55f), house, 0.1f);
                        BlockMesh.ChamferBox(mesh.Pick(), foot + hu * (h + 0.6f) + house * Vector3.forward * (front * 0.3f),
                            new Vector3(5.5f, 1.2f, 0.9f), house, 0.1f);
                    }
                    else
                    {
                        // Cornija e telhado de duas águas baixo
                        BlockMesh.ChamferBox(mesh.Pick(), foot + hu * (h + 0.2f), new Vector3(6.1f, 0.4f, front + 0.2f),
                            house, 0.08f);
                        BlockMesh.Prism(mesh.Pick(), foot + hu * (h + 0.4f) - house * Vector3.forward * (front * 0.5f),
                            house * Vector3.forward, front, 3.1f, 3, 90f);
                    }

                    Vector3 face = foot + house * Vector3.right * (-side * 2.75f);
                    Vector3 outward = house * Vector3.right * -side;
                    Opening(mesh, face + hu * 1.1f, outward, new Vector2(1.3f, 2.2f));
                    if (h > 3.5f)
                        foreach (float w in new[] { -0.28f, 0.28f })
                            Opening(mesh, face + hu * 3.2f + house * Vector3.forward * (w * front), outward,
                                new Vector2(1f, 1.3f));
                    if (index % 2 == 0)
                        ArquipelagoRuinKit.HangVine(face + hu * (h - 0.2f) + outward * 0.05f, outward, random, 0.8f);
                    s0 += front + R(0.6f, 1.6f);
                    index++;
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

            // ---- casas inteiras em volta (cobertura alta) ----
            (Vector2 pos, Vector2 size, float height, float yawDeg)[] houses =
            {
                (new Vector2(36f, -30f), new Vector2(10f, 8f), 4f, 4f),
                (new Vector2(40f, 18f), new Vector2(9f, 9f), 5.5f, -6f),
                (new Vector2(6f, 38f), new Vector2(8f, 8f), 4.5f, 3f),
                (new Vector2(-40f, -6f), new Vector2(8f, 10f), 3.8f, -3f),
                (new Vector2(26f, 40f), new Vector2(7f, 9f), 6f, 10f),
            };
            foreach ((Vector2 pos, Vector2 size, float height, float yawDeg) in houses)
            {
                Vector3 foot = BL(pos.x, 0f, pos.y);
                Quaternion rot = Quaternion.Euler(R(-2f, 2f), yawDeg, R(-2f, 2f));
                bool broken = random.NextDouble() < 0.5;
                float h = broken ? height * 0.7f : height;
                BlockMesh.ChamferBox(mesh.Pick(), foot + Vector3.up * (h * 0.5f - 0.5f),
                    new Vector3(size.x, h + 1f, size.y), rot, 0.12f);
                if (broken)
                    BlockMesh.ChamferBox(mesh.Pick(), foot + rot * new Vector3(size.x * 0.3f, h + 1f, 0f),
                        new Vector3(size.x * 0.35f, 2f, size.y * 0.9f), rot, 0.1f);
                else
                    BlockMesh.Prism(mesh.Pick(), foot + Vector3.up * h - rot * Vector3.forward * (size.y * 0.5f),
                        rot * Vector3.forward, size.y, size.x * 0.56f, 3, 90f);
                foreach (Vector3 dir in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
                {
                    Vector3 outward = rot * dir;
                    float half = Mathf.Abs(dir.x) > 0f ? size.x * 0.5f : size.y * 0.5f;
                    Opening(mesh, foot + outward * half + Vector3.up * 1.2f, outward, new Vector2(1.2f, 2.1f));
                }

                ArquipelagoRuinKit.HangVine(foot + rot * new Vector3(0f, h - 0.2f, size.y * 0.5f + 0.05f),
                    rot * Vector3.forward, random, 0.9f);
                Reserve(foot, size * 0.5f + Vector2.one, yawDeg);
            }

            // ---- a pracinha: fonte partida e fachadas soltas ----
            Vector3 fountain = BL(-10f, 0f, 2f);
            BlockMesh.Tile = k_Cell * 0.75f;
            BlockMesh.SweepArc(mesh.Pick(), fountain, Vector3.up, Vector3.forward, 3.6f,
                BlockMesh.Chamfered(0.8f, 0.9f, 0.1f, new Vector2(0f, 0.45f)), 0f, 300f, 20);
            BlockMesh.Tile = k_Cell;
            BlockMesh.Prism(mesh.Pick(), fountain, Vector3.up, 2.2f, 0.7f, 8, 22.5f);
            BlockMesh.Prism(mesh.Pick(), fountain + Vector3.up * 2.2f, Vector3.up, 0.3f, 1.4f, 8, 22.5f);
            Reserve(fountain, new Vector2(4.5f, 4.5f), 0f);

            (Vector2 pos, float yawDeg, float length)[] facades =
            {
                (new Vector2(-24f, -34f), 90f, 9f), (new Vector2(22f, -42f), 10f, 7f),
                (new Vector2(-44f, 20f), 0f, 8f), (new Vector2(46f, -4f), 92f, 8f),
            };
            foreach ((Vector2 pos, float yawDeg, float length) in facades)
            {
                Vector3 foot = BL(pos.x, -0.2f, pos.y);
                Quaternion rot = Quaternion.Euler(0f, yawDeg, R(-4f, 4f));
                ArquipelagoRuinKit.AshlarWall(mesh, foot, rot, length, R(3.5f, 5.5f), 0.9f, random);
                Opening(mesh, foot + rot * new Vector3(0f, 1.3f, 0.5f), rot * Vector3.forward, new Vector2(1.2f, 2f));
                Reserve(foot, new Vector2(length * 0.5f + 0.5f, 1.5f), yawDeg);
            }
        }
    }
}
