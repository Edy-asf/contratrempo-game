using UnityEngine;
using MeshData = Icaro.EditorTools.GridSceneKit.MeshData;

namespace Icaro.EditorTools
{
    // O que cresceu no Anel Partido e no Farol na repaginação do Arquipélago:
    // - Anel Partido: a segunda ponte do canal, ao norte do anel (as duas metades têm agora três níveis: o chão a
    //   3 m e os terraços de 5,5 e 8 m, com escadas)
    // - Farol: a vila do faroleiro na praia oeste (casinhas de pedra com telhado, poço, varais de rede, um barco
    //   de pedra puxado para a areia e muretas), uma segunda torre partida no platô ligada à varanda do farol por
    //   uma passarela de pedra a 22 m, e grutas escuras no paredão entre a praia e o platô
    public static partial class ArquipelagoBuilder
    {
        const float k_FarolTowerDistance = 20f;
        static float s_FarolTowerAngle = float.NaN;   // escolhido em BuildLighthouse (graus, 0 = norte)

        static void BuildAnelExtras(RuinMesh mesh)
        {
            (Vector3 a, Vector3 b) = EdgePoints(new Vector2(k_ChannelX - 14f, k_BridgeZ2),
                new Vector2(k_ChannelX + 14f, k_BridgeZ2));
            Bridge(mesh, a, b, 0f, 32);
            s_ConnectionPoints.AddRange(new[] { a, b });
        }

        static void BuildFarolExtras(RuinMesh village, RuinMesh rocks, Transform parent)
        {
            var random = new System.Random(2424);
            float R(float min, float max) => min + (float)random.NextDouble() * (max - min);
            Island farol = k_Islands[k_FarolIsland];
            Vector3 center = CellToWorld(farol.Center, farol.Height);

            // ---- a vila do faroleiro, na praia oeste ----
            // (local em metros a partir do meio da ilha, giro em graus; cada uma só entra se o chão for a praia plana)
            (Vector2 pos, float yaw, int kind)[] spots =
            {
                (new Vector2(-50f, -18f), 80f, 0), (new Vector2(-54f, -4f), 95f, 0), (new Vector2(-48f, 26f), 100f, 0),
                (new Vector2(-52f, 38f), 70f, 0), (new Vector2(-44f, -28f), 0f, 1), (new Vector2(-58f, 16f), 0f, 2),
                (new Vector2(-40f, 34f), 15f, 3), (new Vector2(-42f, -10f), 90f, 4), (new Vector2(-46f, 6f), 0f, 4),
            };
            int houses = 0;
            foreach ((Vector2 pos, float yaw, int kind) in spots)
            {
                Vector3 p = center + new Vector3(pos.x, 0f, pos.y);
                int cx = Mathf.FloorToInt(p.x / k_Cell), cz = Mathf.FloorToInt(p.z / k_Cell);
                if (!Mathf.Approximately(HeightAt(cx, cz), farol.Height) || !Interior(cx, cz, kind == 0 ? 2 : 1) ||
                    NearConnection(p) || IsReserved(p, 1f))
                    continue;
                Quaternion rot = Quaternion.Euler(0f, yaw + R(-4f, 4f), 0f);
                switch (kind)
                {
                    case 0: KeeperHouse(village, p, rot, random); houses++; Reserve(p, new Vector2(4.5f, 4f), yaw); break;
                    case 1: // poço
                        BlockMesh.Prism(village.Pick(), p - Vector3.up * 0.2f, Vector3.up, 1.1f, 1.3f, 8, 22.5f);
                        foreach (float s in new[] { -1f, 1f })
                            BlockMesh.Box(village.Pick(), p + rot * new Vector3(s * 1.1f, 1.6f, 0f),
                                new Vector3(0.25f, 1.6f, 0.25f), rot);
                        BlockMesh.Box(village.Pick(), p + rot * new Vector3(0f, 2.45f, 0f), new Vector3(2.6f, 0.2f, 0.2f), rot);
                        Reserve(p, new Vector2(2f, 2f), 0f);
                        break;
                    case 2: // barco de pedra puxado para a areia, tombado de leve
                        StoneBoat(village, p + Vector3.up * 1.2f, rot * Quaternion.Euler(0f, 0f, 9f), 8f, random);
                        Reserve(p, new Vector2(2.5f, 5f), yaw);
                        break;
                    case 3: // varais de rede: dois postes e a travessa
                        foreach (float s in new[] { -2.5f, 2.5f })
                            BlockMesh.Box(village.Pick(), p + rot * new Vector3(s, 1.2f, 0f), new Vector3(0.3f, 2.4f, 0.3f), rot);
                        BlockMesh.Box(village.Pick(), p + rot * new Vector3(0f, 2.3f, 0f), new Vector3(5.4f, 0.18f, 0.18f), rot);
                        Reserve(p, new Vector2(3f, 1f), yaw);
                        break;
                    default: // mureta baixa de pedras
                        ArquipelagoRuinKit.AshlarWall(village, p, rot, R(5f, 7f), 1.4f, 0.7f, random);
                        Reserve(p, new Vector2(3.5f, 1f), yaw);
                        break;
                }
            }

            // ---- a segunda torre partida no platô e a passarela até a varanda do farol ----
            if (!float.IsNaN(s_FarolTowerAngle))
            {
                Terrace top = farol.Terraces[1];
                Vector3 light = CellToWorld(top.Center, top.Height);
                Quaternion around = Quaternion.Euler(0f, s_FarolTowerAngle, 0f);
                Vector3 dir = around * Vector3.forward;
                Vector3 foot = light + dir * k_FarolTowerDistance;
                int fx = Mathf.FloorToInt(foot.x / k_Cell), fz = Mathf.FloorToInt(foot.z / k_Cell);
                foot.y = HeightAt(fx, fz);
                float deck = light.y + 14f;   // a varanda do farol
                const float radius = 3.6f;
                // Fuste oitavado em três trechos com frestas, a plataforma no alto e o parapeito partido
                BlockMesh.Prism(village.Pick(), foot - Vector3.up * 0.5f, Vector3.up, 1.3f, radius + 0.7f, 8, 22.5f);
                float y = 0.8f;
                float shaftTop = deck - 0.7f - foot.y;
                for (int k = 0; k < 3; k++)
                {
                    float h = (shaftTop - 0.8f) / 3f;
                    float r = radius - k * 0.25f;
                    BlockMesh.Prism(village.Pick(), foot + Vector3.up * y, Vector3.up, h, r, 8, 22.5f);
                    float face = r * Mathf.Cos(22.5f * Mathf.Deg2Rad);
                    Quaternion slit = Quaternion.Euler(0f, k * 90f + 22.5f, 0f);
                    Opening(village, foot + Vector3.up * (y + h * 0.5f) + slit * Vector3.forward * face, slit * Vector3.forward,
                        new Vector2(0.5f, 1.4f));
                    y += h;
                }

                // Mísulas e a plataforma (mais larga que o fuste)
                for (int k = 0; k < 8; k++)
                {
                    Quaternion q = Quaternion.Euler(0f, k * 45f, 0f);
                    BlockMesh.ChamferBox(village.Pick(), foot + Vector3.up * (shaftTop - 0.4f) + q * Vector3.forward * (radius - 0.2f),
                        new Vector3(0.6f, 0.8f, 1.4f), q, 0.08f);
                }

                Vector3 platformCenter = new Vector3(foot.x, deck, foot.z);
                BlockMesh.Prism(village.Pick(), platformCenter - Vector3.up * 0.7f, Vector3.up, 0.7f, radius + 1.2f, 8, 22.5f);
                // Parapeito partido em volta, aberto do lado do farol
                for (int k = 0; k < 8; k++)
                {
                    float a = k * 45f + 22.5f;
                    if (Mathf.Abs(Mathf.DeltaAngle(a, s_FarolTowerAngle + 180f)) < 30f || random.NextDouble() < 0.3)
                        continue;
                    Quaternion q = Quaternion.Euler(0f, a, 0f);
                    float h = R(0.5f, 1.1f);
                    BlockMesh.ChamferBox(village.Pick(), platformCenter + q * Vector3.forward * (radius + 0.9f) + Vector3.up * (h * 0.5f),
                        new Vector3(3.3f, h, 0.45f), q, 0.06f);
                }

                // Passarela: viga de pedra de 2,6 m da borda da varanda (6 m do eixo) até a plataforma, 6 cm acima das
                // duas, com guarda-corpo partido; um pilar de apoio no meio, até o platô
                Vector3 a0 = light + dir * 5.6f, a1 = platformCenter - dir * (radius + 0.6f);
                a0.y = a1.y = deck + 0.06f;
                Vector3 walk = a1 - a0;
                Quaternion walkRot = Quaternion.LookRotation(walk.normalized, Vector3.up);
                BlockMesh.ChamferBox(village.Pick(), (a0 + a1) * 0.5f - Vector3.up * 0.35f,
                    new Vector3(2.6f, 0.7f, walk.magnitude + 0.8f), walkRot, 0.08f);
                Vector3 side = walkRot * Vector3.right;
                Railing(village, a0 + side * 1.15f, a1 + side * 1.15f, random, 0.3f);
                Railing(village, a0 - side * 1.15f, a1 - side * 1.15f, random, 0.3f);
                Vector3 mid = (a0 + a1) * 0.5f;
                int mx = Mathf.FloorToInt(mid.x / k_Cell), mz = Mathf.FloorToInt(mid.z / k_Cell);
                float under = HeightAt(mx, mz);
                if (under > 0f)
                    BlockMesh.ChamferBox(village.Pick(), new Vector3(mid.x, (under - 0.4f + deck - 0.7f) * 0.5f, mid.z),
                        new Vector3(1.8f, deck - 0.7f - under + 0.4f, 1.8f), walkRot, 0.12f);
                s_ConnectionPoints.AddRange(new[] { a0, a1, foot });
                Reserve(foot, new Vector2(radius + 2f, radius + 2f), 0f);
                AddSpawn(3, platformCenter + Vector3.up * 0.05f);
            }

            // ---- grutas no paredão entre a praia e o platô ----
            float low = farol.Height, high = farol.Terraces[0].Height;
            Vector2Int[] dirs = { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };
            int caves = 0;
            var used = new System.Collections.Generic.List<Vector3>();
            for (int attempt = 0; attempt < 3000 && caves < 4; attempt++)
            {
                int x = Mathf.RoundToInt(farol.Center.x + R(-30f, 30f)), z = Mathf.RoundToInt(farol.Center.y + R(-26f, 26f));
                if (!Mathf.Approximately(HeightAt(x, z), high))
                    continue;
                Vector2Int d = dirs[random.Next(4)];
                // A face: a célula alta, a da frente na praia e as vizinhas ao lado também altas (face reta de 3 células)
                var side = new Vector2Int(d.y, d.x);
                bool straight = true;
                for (int k = -1; k <= 1 && straight; k++)
                {
                    Vector2Int cell = new Vector2Int(x, z) + side * k;
                    straight = Mathf.Approximately(HeightAt(cell.x, cell.y), high) &&
                               Mathf.Approximately(HeightAt(cell.x + d.x, cell.y + d.y), low) &&
                               Mathf.Approximately(HeightAt(cell.x + 2 * d.x, cell.y + 2 * d.y), low);
                }

                if (!straight)
                    continue;
                var outward = new Vector3(d.x, 0f, d.y);
                Vector3 face = GridSceneKit.CellCenter(x, z) + outward * (k_Cell * 0.5f);
                face.y = low;
                if (NearConnection(face) || IsReserved(face, 2f) || used.Exists(u => Vector3.Distance(u, face) < 16f))
                    continue;
                // Boca escura (2,2 x 2,4 m), um pouco dentro da face, com pedras de moldura irregulares
                DarkOpening(rocks, face + Vector3.up * 1.2f, outward, new Vector2(2.2f, 2.4f));
                Vector3 across = new Vector3(side.x, 0f, side.y);
                foreach (float s in new[] { -1f, 1f })
                    ArquipelagoRuinKit.IrregularRock(rocks, face + across * (s * 1.7f) + outward * 0.4f + Vector3.up * 0.8f,
                        R(1f, 1.5f), random);
                BlockMesh.ChamferBox(rocks.Pick(), face + outward * 0.35f + Vector3.up * 2.7f, new Vector3(3.6f, 0.9f, 1f),
                    Quaternion.LookRotation(outward, Vector3.up) * Quaternion.Euler(0f, 0f, R(-6f, 6f)), 0.2f);
                Reserve(face + outward * 1.5f, new Vector2(2.5f, 2.5f), 0f);
                used.Add(face);
                caves++;
            }
        }

        // Casinha do faroleiro: corpo de pedra de 6 x 5 m, telhado de duas águas, porta e janelas escuras, uma
        // chaminé e um banco de pedra na frente
        static void KeeperHouse(RuinMesh mesh, Vector3 foot, Quaternion rot, System.Random random) =>
            AutoPiece("Casa_Faroleiro", foot, () => KeeperHouseBody(mesh, foot, rot, random));

        static void KeeperHouseBody(RuinMesh mesh, Vector3 foot, Quaternion rot, System.Random random)
        {
            const float w = 6f, d = 5f, h = 3f;
            BlockMesh.ChamferBox(mesh.Pick(), foot + Vector3.up * (h * 0.5f - 0.3f), new Vector3(w, h + 0.6f, d), rot, 0.1f);
            BlockMesh.ChamferBox(mesh.Pick(), foot + Vector3.up * (h + 0.1f), new Vector3(w + 0.4f, 0.25f, d + 0.4f), rot, 0.05f);
            BlockMesh.Prism(mesh.Pick(), foot + Vector3.up * (h + 0.15f) - rot * Vector3.right * (w * 0.5f + 0.3f),
                rot * Vector3.right, w + 0.6f, d * 0.6f, 3, 90f);
            BlockMesh.Box(mesh.Pick(), foot + rot * new Vector3(w * 0.3f, h + 1.6f, -d * 0.15f), new Vector3(0.7f, 1.8f, 0.7f), rot);
            Vector3 front = rot * Vector3.forward;
            Opening(mesh, foot + front * (d * 0.5f) + Vector3.up * 1.05f, front, new Vector2(1.1f, 2f));
            foreach (float s in new[] { -1f, 1f })
                Opening(mesh, foot + front * (d * 0.5f) + rot * Vector3.right * (s * 1.9f) + Vector3.up * 1.7f, front,
                    new Vector2(0.8f, 0.8f));
            BlockMesh.ChamferBox(mesh.Pick(), foot + front * (d * 0.5f + 1.1f) + rot * Vector3.right * 1.9f + Vector3.up * 0.25f,
                new Vector3(1.8f, 0.5f, 0.6f), rot, 0.06f);
            ArquipelagoRuinKit.HangVine(foot + front * (d * 0.5f + 0.05f) + rot * Vector3.right * -1.6f + Vector3.up * (h - 0.1f),
                front, random, 0.7f);
        }
    }
}
