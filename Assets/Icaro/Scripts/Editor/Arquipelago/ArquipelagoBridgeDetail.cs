using System.Collections.Generic;
using UnityEngine;
using MeshData = Icaro.EditorTools.GridSceneKit.MeshData;

namespace Icaro.EditorTools
{
    // Detalhe da Ponte Colossal e do templo do portal (pedido do usuário em 2026-11-17; escolhas: estrutura mais rica,
    // desgaste e ruína, chão bem trabalhado com runas detalhadas encravadas, escadaria monumental, faces dos degraus e
    // topo do templo). Tudo com sorteios próprios (as peças de antes nascem nos mesmos lugares):
    // - estrutura: tímpanos de cantaria entre os arcos com óculos sobre os pilares, arquivolta e pedra-chave em cada
    //   arco, pingadeira na altura do fecho, cornija com mísulas sob o parapeito, quebra-mares nos pilares;
    // - desgaste: lajes levantadas e rachaduras no tabuleiro, trechos do parapeito caídos (com barreira invisível),
    //   dois trechos de cornija caídos no mar e blocos ao pé dos pilares;
    // - chão: runas gravadas (glifos de Kairós sorteados por traços) em faixas ao longo da ponte e atravessando-a,
    //   medalhões de 8,6 m a cada 40 m (mostrador parado às 11h58, ampulheta e eclipse) com anel de runas e marcas
    //   das horas, embutidos de pedra no meio-fio, losangos e rosetas;
    // - escadaria: banzos maciços em degraus dos dois lados dos lances com guardiões de Kairós nos pedestais do alto e
    //   marcos no pé, pilaretes nos parapeitos, lascas caídas nos degraus;
    // - templo: faces dos degraus com pilastras, arcadas cegas em dois níveis (o primeiro degrau, alto sobre o mar),
    //   nichos com guardiões, friso com runas gravadas e soco; no alto, ábacos e arquitraves sobre as colunas inteiras,
    //   pórticos com frontão nas pontas das colunatas, medalhões e faixas de runas nos terraços, braseiros junto do
    //   portal e tambores caídos.
    public static partial class ArquipelagoBuilder
    {
        static RuinMesh s_BridgeInlay;   // desenho do chão (runas encravadas e embutidos de pedra): sem colisão nem musgo
        static RuinMesh s_BridgeWear;    // lajes levantadas e lascas: com colisão, sem musgo
        static Transform s_BridgeBarriers;

        // ---------- gravação ----------

        // Sulco escuro de 'a' a 'b' na superfície de normal 'normal' (2 cm acima dela, 1 cm dentro)
        static void Groove(MeshData dark, Vector3 a, Vector3 b, Vector3 normal, float width)
        {
            Vector3 d = b - a;
            float length = d.magnitude;
            if (length < 0.01f)
                return;
            BlockMesh.Box(dark, (a + b) * 0.5f + normal * 0.005f, new Vector3(width, 0.03f, length + width * 0.5f),
                Quaternion.LookRotation(d / length, normal));
        }

        static void GrooveArc(MeshData dark, Vector3 center, Vector3 normal, Vector3 zero, float radius, float from,
            float to, float width, float segment = 0.6f)
        {
            Vector3 u = Vector3.ProjectOnPlane(zero, normal).normalized, w = Vector3.Cross(normal, u);
            int count = Mathf.Max(3, Mathf.CeilToInt(radius * Mathf.Abs(to - from) * Mathf.Deg2Rad / segment));
            Vector3 P(float deg)
            {
                float t = deg * Mathf.Deg2Rad;
                return center + (Mathf.Cos(t) * u + Mathf.Sin(t) * w) * radius;
            }

            for (int i = 0; i < count; i++)
                Groove(dark, P(Mathf.Lerp(from, to, i / (float)count)), P(Mathf.Lerp(from, to, (i + 1f) / count)), normal,
                    width);
        }

        // Embutido de pedra clara rente ao chão (1,2 cm acima, abaixo dos sulcos, sem faces no mesmo plano)
        static void Inlay(MeshData stone, Vector3 center, Vector2 size, Quaternion rotation)
        {
            BlockMesh.ChamferBox(stone, center + Vector3.up * 0.001f, new Vector3(size.x, 0.022f, size.y), rotation, 0.01f);
        }

        // Runa de Kairós: um traço de base e dois ou três traços sorteados pelo código, num quadro de 0,6 x 1 'h'
        static void Glyph(MeshData dark, Vector3 center, Vector3 right, Vector3 up, Vector3 normal, float h, int code)
        {
            var random = new System.Random(code * 7919 + 17);
            float w = h * 0.09f;
            void L(float u0, float v0, float u1, float v1) =>
                Groove(dark, center + (right * u0 + up * v0) * h, center + (right * u1 + up * v1) * h, normal, w);
            void O(float u, float v, float radius)
            {
                for (int i = 0; i < 8; i++)
                {
                    float a0 = i * Mathf.PI / 4f, a1 = (i + 1) * Mathf.PI / 4f;
                    L(u + Mathf.Cos(a0) * radius, v + Mathf.Sin(a0) * radius, u + Mathf.Cos(a1) * radius,
                        v + Mathf.Sin(a1) * radius);
                }
            }

            switch (random.Next(3))
            {
                case 0: L(0f, -0.5f, 0f, 0.5f); break;
                case 1: L(-0.28f, -0.5f, -0.28f, 0.5f); L(0.28f, -0.5f, 0.28f, 0.5f); break;
                default: L(-0.28f, -0.5f, -0.28f, 0.5f); break;
            }

            int extras = 2 + random.Next(2), used = 0;
            for (int guard = 0; guard < 16 && extras > 0; guard++)
            {
                int k = random.Next(12);
                if ((used & (1 << k)) != 0)
                    continue;
                used |= 1 << k;
                extras--;
                switch (k)
                {
                    case 0: L(-0.3f, 0.5f, 0.3f, 0.5f); break;
                    case 1: L(-0.3f, -0.5f, 0.3f, -0.5f); break;
                    case 2: L(-0.3f, 0f, 0.3f, 0f); break;
                    case 3: L(0f, 0f, 0.3f, 0.5f); break;
                    case 4: L(0f, 0f, -0.3f, 0.5f); break;
                    case 5: L(0f, -0.1f, 0.3f, -0.5f); break;
                    case 6: L(0f, -0.1f, -0.3f, -0.5f); break;
                    case 7: O(0f, 0.28f, 0.17f); break;
                    case 8: O(0f, -0.05f, 0.2f); break;
                    case 9: L(0f, 0.5f, 0.3f, 0.5f); L(0.3f, 0.5f, 0.3f, 0.15f); break;
                    case 10: L(0.22f, -0.14f, 0.22f, -0.02f); break;
                    default: L(-0.3f, 0.2f, 0f, 0.5f); L(0f, 0.5f, 0.3f, 0.2f); break;
                }
            }
        }

        // Linha de runas de 'start' ao longo de 'dir' por 'length'
        static void GlyphRow(MeshData dark, Vector3 start, Vector3 dir, Vector3 up, Vector3 normal, float length, float h,
            float spacing, int seed, System.Func<float, bool> skip = null)
        {
            int i = 0;
            for (float t = spacing * 0.5f; t < length - spacing * 0.3f; t += spacing, i++)
                if (skip == null || !skip(t))
                    Glyph(dark, start + dir * t, dir, up, normal, h, seed + i);
        }

        // Direção no chão pelo ângulo do relógio (0 = norte, para o portal; sentido horário)
        static Vector3 Clock(float degrees) =>
            new Vector3(Mathf.Sin(degrees * Mathf.Deg2Rad), 0f, Mathf.Cos(degrees * Mathf.Deg2Rad));

        // Medalhão gravado de raio 'radius' (8,6 m na ponte): borda de pedra clara, anéis duplos, anel de runas, marcas
        // das horas e o motivo do meio (0 mostrador parado às 11h58, 1 ampulheta, 2 eclipse)
        static void Medallion(RuinMesh inlay, Vector3 c, float radius, int motif, int seed)
        {
            MeshData dark = inlay.Dark;
            Vector3 n = Vector3.up;
            float k = radius / 8.6f;
            int pieces = Mathf.Max(12, Mathf.RoundToInt(2f * Mathf.PI * (radius + 0.28f * k) / 1.4f));
            for (int i = 0; i < pieces; i++)
            {
                Vector3 d = Clock((i + 0.5f) * 360f / pieces);
                Inlay(inlay.Pick(), c + d * (radius + 0.28f * k),
                    new Vector2(2f * Mathf.PI * (radius + 0.28f * k) / pieces - 0.06f, 0.42f * k), Quaternion.LookRotation(d));
            }

            GrooveArc(dark, c, n, Vector3.right, radius, 0f, 360f, 0.14f * k);
            GrooveArc(dark, c, n, Vector3.right, radius - 0.32f * k, 0f, 360f, 0.08f * k);
            float runes = radius - 1.15f * k;
            int count = Mathf.RoundToInt(2f * Mathf.PI * runes / (1.05f * k));
            for (int i = 0; i < count; i++)
            {
                float a = i * 360f / count;
                Glyph(dark, c + Clock(a) * runes, Clock(a + 90f), Clock(a), n, 0.9f * k, seed + i);
            }

            GrooveArc(dark, c, n, Vector3.right, radius - 2f * k, 0f, 360f, 0.1f * k);
            for (int m = 0; m < 60; m++)
            {
                Vector3 d = Clock(m * 6f);
                bool hour = m % 5 == 0;
                Groove(dark, c + d * (radius - (hour ? 2.65f : 2.4f) * k), c + d * (radius - 2.1f * k), n,
                    (hour ? (m % 15 == 0 ? 0.3f : 0.2f) : 0.06f) * k);
            }

            float inner = radius - 2.8f * k;
            GrooveArc(dark, c, n, Vector3.right, inner, 0f, 360f, 0.1f * k);
            switch (motif)
            {
                case 0:
                {
                    // Mostrador parado às 11h58 (o 12 para o norte): ponteiros com ponta em losango e rabo, eixo escuro
                    GrooveArc(dark, c, n, Vector3.right, 0.9f * k, 0f, 360f, 0.12f * k);
                    BlockMesh.Prism(dark, c - n * 0.01f, n, 0.03f, 0.4f * k, 12);
                    foreach ((float angle, float length, float width) in new[] { (359f, 3.1f, 0.34f), (348f, 4.4f, 0.2f) })
                    {
                        Vector3 d = Clock(angle), side = Clock(angle + 90f);
                        Groove(dark, c - d * 0.7f * k, c + d * length * k, n, width * k);
                        Vector3 tip = c + d * length * k;
                        Groove(dark, tip - d * 0.6f * k + side * 0.35f * k, tip + d * 0.25f * k, n, 0.09f * k);
                        Groove(dark, tip - d * 0.6f * k - side * 0.35f * k, tip + d * 0.25f * k, n, 0.09f * k);
                    }

                    for (int i = 0; i < 12; i++)
                    {
                        float a = i * 30f;
                        Glyph(dark, c + Clock(a) * (inner - 0.75f * k), Clock(a + 90f), Clock(a), n, 0.7f * k, seed + 300 + i);
                    }

                    break;
                }
                case 1:
                {
                    // Ampulheta: moldura de duas barras e dois montantes, o vidro em X e a areia embaixo
                    Vector3 P(float x, float z) => c + new Vector3(x, 0f, z) * k;
                    Groove(dark, P(-2.7f, 4.1f), P(2.7f, 4.1f), n, 0.32f * k);
                    Groove(dark, P(-2.7f, -4.1f), P(2.7f, -4.1f), n, 0.32f * k);
                    foreach (float s in new[] { -1f, 1f })
                    {
                        Groove(dark, P(s * 2.9f, -4.1f), P(s * 2.9f, 4.1f), n, 0.18f * k);
                        Groove(dark, P(s * 2.2f, 3.85f), P(s * 0.25f, 0.25f), n, 0.12f * k);
                        Groove(dark, P(s * 0.25f, 0.25f), P(s * 0.25f, -0.25f), n, 0.12f * k);
                        Groove(dark, P(s * 0.25f, -0.25f), P(s * 2.2f, -3.85f), n, 0.12f * k);
                        Glyph(dark, P(s * 4.25f, 0f), Vector3.right, Vector3.forward, n, 0.9f * k, seed + 400 + (s > 0 ? 1 : 0));
                    }

                    for (int i = 0; i < 3; i++)
                    {
                        float z = -3.55f + i * 0.5f, half = 1.95f - i * 0.5f;
                        Inlay(inlay.Pick(), P(0f, z), new Vector2(half * 2f * k, 0.42f * k), Quaternion.identity);
                    }

                    Groove(dark, P(0f, 1.4f), P(0f, 0.3f), n, 0.06f * k);
                    break;
                }
                default:
                {
                    // Eclipse: o disco escuro, o anel da coroa e raios alternados
                    BlockMesh.Prism(dark, c - n * 0.01f, n, 0.03f, 1.7f * k, 16);
                    GrooveArc(dark, c, n, Vector3.right, 2.1f * k, 0f, 360f, 0.12f * k);
                    for (int i = 0; i < 24; i++)
                    {
                        Vector3 d = Clock(i * 15f);
                        Groove(dark, c + d * 2.5f * k, c + d * (i % 2 == 0 ? 4.6f : 3.6f) * k, n, 0.16f * k);
                    }

                    GrooveArc(dark, c, n, Vector3.right, 4.95f * k, 0f, 360f, 0.08f * k);
                    for (int i = 0; i < 16; i++)
                    {
                        float a = i * 22.5f + 11.25f;
                        Glyph(dark, c + Clock(a) * 5.3f * k, Clock(a + 90f), Clock(a), n, 0.5f * k, seed + 500 + i);
                    }

                    break;
                }
            }
        }

        // Roseta pequena: anel e cruz com pontas
        static void Rosette(MeshData dark, Vector3 c, float radius)
        {
            GrooveArc(dark, c, Vector3.up, Vector3.right, radius, 0f, 360f, 0.1f, 0.4f);
            for (int i = 0; i < 4; i++)
            {
                Vector3 d = Clock(i * 90f + 45f);
                Groove(dark, c + d * 0.2f, c + d * (radius + 0.35f), Vector3.up, 0.1f);
            }
        }

        // ---------- chão da ponte ----------

        static void BridgeFloor(float x0, float z0, float z2, float deck)
        {
            var random = new System.Random(1630);
            float R(float min, float max) => min + (float)random.NextDouble() * (max - min);
            MeshData dark = s_BridgeInlay.Dark;
            Vector3 up = Vector3.up;
            Vector3 F(float x, float z) => new Vector3(x0 + x, deck, z);
            float start = z0 + 2f, end = z2 - 1f;

            var medallions = new List<float>();
            for (float z = z0 + 30f; z < z2 - 15f; z += 40f)
                medallions.Add(z);
            var bands = new List<float> { z0 + 10f };
            for (float z = z0 + 50f; z < z2 - 8f; z += 40f)
                bands.Add(z);
            bool NearBand(float z, float range)
            {
                foreach (float b in bands)
                    if (Mathf.Abs(z - b) < range)
                        return true;
                return false;
            }

            foreach (float s in new[] { -1f, 1f })
            {
                // Sulcos ao longo da ponte: meio-fio, as bordas da faixa central e a faixa de runas
                Groove(dark, F(s * 17.3f, start), F(s * 17.3f, end), up, 0.12f);
                Groove(dark, F(s * 9.4f, start), F(s * 9.4f, end), up, 0.14f);
                Groove(dark, F(s * 9.75f, start), F(s * 9.75f, end), up, 0.08f);
                Groove(dark, F(s * 11.55f, start), F(s * 11.55f, end), up, 0.1f);
                // Embutido claro do meio-fio
                for (float z = start; z < end - 0.5f; z += 1.95f)
                    Inlay(s_BridgeInlay.Pick(), F(s * 18.2f, z + 0.975f), new Vector2(1.2f, Mathf.Min(1.9f, end - z)),
                        Quaternion.identity);
                // A faixa de runas (de frente para quem olha do meio da ponte), sem passar pelas faixas transversais
                Vector3 glyphUp = -s * Vector3.right, glyphRight = Vector3.Cross(Vector3.up, glyphUp);
                Vector3 rowStart = glyphRight.z > 0f ? F(s * 10.65f, start) : F(s * 10.65f, end);
                GlyphRow(dark, rowStart, glyphRight, glyphUp, up, end - start, 0.95f, 1.05f, s > 0 ? 1000 : 3000,
                    t => NearBand(rowStart.z + glyphRight.z * t, 1.2f));
                // Corrente de losangos claros com um ponto gravado
                for (float z = start + 1.5f; z < end - 1f; z += 3f)
                {
                    if (NearBand(z, 1.4f))
                        continue;
                    Inlay(s_BridgeInlay.Pick(), F(s * 14.45f, z), new Vector2(0.8f, 0.8f), Quaternion.Euler(0f, 45f, 0f));
                    Groove(dark, F(s * 14.45f, z - 0.08f), F(s * 14.45f, z + 0.08f), up, 0.16f);
                }
            }

            // Medalhões a cada 40 m
            for (int i = 0; i < medallions.Count; i++)
                Medallion(s_BridgeInlay, F(0f, medallions[i]), 8.6f, i % 3, 5000 + i * 100);

            // Faixas transversais com uma linha de runas, roseta no meio e quadrados claros onde cruzam as faixas
            for (int i = 0; i < bands.Count; i++)
            {
                float z = bands[i];
                Groove(dark, F(-17.3f, z - 0.8f), F(17.3f, z - 0.8f), up, 0.12f);
                Groove(dark, F(-17.3f, z + 0.8f), F(17.3f, z + 0.8f), up, 0.12f);
                GlyphRow(dark, F(-16.9f, z), Vector3.right, Vector3.forward, up, 33.8f, 0.95f, 1f, 8000 + i * 50,
                    t =>
                    {
                        float x = Mathf.Abs(-16.9f + t);
                        return x < 1.6f || (x > 8.9f && x < 12.1f);
                    });
                Rosette(dark, F(0f, z), 0.55f);
                foreach (float s in new[] { -1f, 1f })
                    Inlay(s_BridgeInlay.Pick(), F(s * 10.5f, z), new Vector2(2.2f, 1.2f), Quaternion.identity);
            }

            // Losangos no eixo entre os medalhões e as faixas
            for (float z = start; z < end; z += 2.4f)
            {
                bool clear = !NearBand(z, 1.8f);
                foreach (float m in medallions)
                    if (Mathf.Abs(z - m) < 10.2f)
                        clear = false;
                if (!clear)
                    continue;
                Inlay(s_BridgeInlay.Pick(), F(0f, z), new Vector2(1.1f, 1.1f), Quaternion.Euler(0f, 45f, 0f));
                Rosette(dark, F(0f, z), 0.25f);
            }

            // Rachaduras em zigue-zague
            for (float z = start + R(2f, 8f); z < end - 3f; z += R(6f, 13f))
            {
                Vector3 p = F(R(-18f, 18f), z);
                float heading = R(0f, 360f);
                int pieces = 3 + random.Next(4);
                for (int k = 0; k < pieces; k++)
                {
                    heading += R(-45f, 45f);
                    Vector3 q = p + Clock(heading) * R(0.4f, 1.1f);
                    q.x = Mathf.Clamp(q.x, x0 - 18.9f, x0 + 18.9f);
                    Groove(dark, p, q, up, R(0.04f, 0.07f));
                    p = q;
                }
            }
        }

        // ---------- estrutura e desgaste da ponte ----------

        // Lajes levantadas (com colisão) e o vão escuro por baixo da beira que subiu
        static void BridgeWear(float x0, float z0, float z2, float deck)
        {
            var random = new System.Random(1633);
            float R(float min, float max) => min + (float)random.NextDouble() * (max - min);
            for (float z = z0 + R(6f, 12f); z < z2 - 6f; z += R(11f, 19f))
            {
                float x = x0 + (random.NextDouble() < 0.5 ? -1f : 1f) * (3f + 2f * random.Next(3));
                float cz = Mathf.Floor(z / 2f) * 2f + 1f;
                float local = cz - z0;
                if (local < 13f || Mathf.Abs(Mathf.Repeat(local - 30f + 20f, 40f) - 20f) < 10.5f ||
                    Mathf.Abs(Mathf.Repeat(local - 10f + 20f, 40f) - 20f) < 2.5f)
                    continue;
                var center = new Vector3(x, deck - 0.11f, cz);
                Quaternion tilt = Quaternion.Euler(R(2f, 4.5f) * (random.NextDouble() < 0.5 ? -1f : 1f), R(-4f, 4f),
                    R(-2.5f, 2.5f));
                BlockMesh.ChamferBox(s_BridgeWear.Pick(), center, new Vector3(1.94f, 0.3f, 1.94f), tilt, 0.04f);
                BlockMesh.Box(s_BridgeWear.Dark, new Vector3(x, deck + 0.004f, cz), new Vector3(2.04f, 0.02f, 2.04f),
                    Quaternion.identity);
                if (random.NextDouble() < 0.5)
                    BlockMesh.ChamferBox(s_BridgeWear.Pick(), new Vector3(x + R(-2f, 2f), deck + 0.08f, cz + R(1.4f, 2f)),
                        new Vector3(R(0.3f, 0.6f), 0.2f, R(0.3f, 0.6f)), Quaternion.Euler(R(-8f, 8f), R(0f, 90f), 0f), 0.04f);
            }
        }

        // Tímpanos, arquivoltas, pedras-chave, óculos, pingadeira, cornija com mísulas e quebra-mares
        static void BridgeStructure(RuinMesh mesh, float x0, float z0, float z2, float deck)
        {
            var random = new System.Random(1631);
            float R(float min, float max) => min + (float)random.NextDouble() * (max - min);
            const float span = 26f, pier = 6f;
            float radius = (span - pier) * 0.5f, crown = deck - 4f, spring = crown - radius;
            float extrados = radius + 1.3f;
            var piers = new List<float>();
            for (float z = z0 + 14f; z < z2 + 1f; z += span)
                piers.Add(z);

            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 outward = Vector3.right * s;
                for (int i = 0; i + 1 < piers.Count; i++)
                {
                    float mid = piers[i] + span * 0.5f;
                    // Tímpano em fiadas de 1 m entre o extradorso do arco e o tabuleiro
                    for (float y = spring; y < crown - 0.01f; y += 1f)
                    {
                        float y1 = Mathf.Min(y + 1f, crown);
                        float low = y - spring;
                        float from = low < extrados ? Mathf.Sqrt(extrados * extrados - low * low) - 0.3f : 0f;
                        if (from >= span * 0.5f - 0.05f)
                            continue;
                        foreach (float side in new[] { -1f, 1f })
                        {
                            if (from <= 0f && side > 0f)
                                continue;   // fiada inteira: uma peça só
                            float a = from <= 0f ? -span * 0.5f : from, b = span * 0.5f;
                            float cz = from <= 0f ? mid : mid + side * (a + b) * 0.5f;
                            float length = from <= 0f ? span : b - a;
                            BlockMesh.Box(mesh.Pick(), new Vector3(x0 + s * 17.975f, (y + y1) * 0.5f, cz),
                                new Vector3(2.95f, y1 - y - 0.02f, length), Quaternion.identity);
                        }
                    }

                    // Arquivolta (moldura saliente por fora do arco) e pedra-chave
                    ArquipelagoRuinKit.RichRing(mesh, new Vector3(x0 + s * 19.85f, spring, mid), Vector3.left,
                        Vector3.forward, radius + 1.6f, 0.6f, 0.9f, 0f, 180f, random, false, false, 0f, 0);
                    BlockMesh.ChamferBox(mesh.Pick(), new Vector3(x0 + s * 18.1f, crown - 0.05f, mid),
                        new Vector3(4.3f, 3.1f, 1.6f), Quaternion.identity, 0.12f);
                }

                // Óculo sobre cada pilar do meio (entre os dois arcos)
                for (int i = 1; i + 1 < piers.Count; i++)
                {
                    var c = new Vector3(x0 + s * 19.45f, crown - 3.6f, piers[i]);
                    BlockMesh.Prism(mesh.Dark, c - outward * 0.01f, outward, 0.06f, 1.2f, 12);
                    ArquipelagoRuinKit.RichRing(mesh, c + outward * 0.15f, outward, Vector3.forward, 1.45f, 0.4f, 0.35f, 0f,
                        360f, random, false, false, 0f, 0);
                }

                // Pingadeira na altura do fecho e cornija com mísulas sob o parapeito (abre nos pedestais e nos dois
                // trechos caídos no mar)
                BlockMesh.ChamferBox(mesh.Pick(), new Vector3(x0 + s * 19.55f, crown, (z0 + 1f + z2) * 0.5f),
                    new Vector3(0.7f, 0.35f, z2 - z0 - 1f), Quaternion.identity, 0.06f);
                float fallen = z0 + 45f + 120f * random.Next(3) + (s > 0 ? 52f : 0f);
                var cuts = new List<(float a, float b)> { (fallen - 4f, fallen + 4f) };
                for (float p = z0 + 30f; p < z2 - 10f; p += 30f)
                    cuts.Add((p - 3.05f, p + 3.05f));
                cuts.Sort((u, v) => u.a.CompareTo(v.a));
                var runs = new List<(float a, float b)>();
                float cursor = z0 + 1f;
                foreach ((float a, float b) in cuts)
                {
                    if (a > cursor + 0.5f)
                        runs.Add((cursor, a));
                    cursor = Mathf.Max(cursor, b);
                }

                if (z2 - 0.5f > cursor + 0.5f)
                    runs.Add((cursor, z2 - 0.5f));
                foreach ((float a, float b) in runs)
                {
                    int count = Mathf.Max(1, Mathf.CeilToInt((b - a) / 4f));
                    float piece = (b - a) / count;
                    for (int k = 0; k < count; k++)
                    {
                        float za = a + k * piece, cz = za + piece * 0.5f;
                        BlockMesh.ChamferBox(mesh.Pick(), new Vector3(x0 + s * 20.35f, deck - 0.75f, cz),
                            new Vector3(0.9f, 0.6f, piece + 0.01f), Quaternion.identity, 0.06f);
                    }

                    for (float m = a + 0.6f; m < b - 0.3f; m += 2f)
                        BlockMesh.ChamferBox(mesh.Pick(), new Vector3(x0 + s * 20.15f, deck - 1.5f, m),
                            new Vector3(1.3f, 1f, 0.5f), Quaternion.identity, 0.05f);
                }

                // No trecho caído: uma mísula partida e os pedaços da cornija no mar
                BlockMesh.ChamferBox(mesh.Pick(), new Vector3(x0 + s * 19.9f, deck - 1.65f, fallen),
                    new Vector3(0.8f, 0.5f, 0.5f), Quaternion.identity, 0.05f);
                for (int k = 0; k < 2; k++)
                    BlockMesh.ChamferBox(mesh.Pick(), new Vector3(x0 + s * R(22f, 25f), R(0.1f, 0.5f), fallen + R(-3f, 3f)),
                        new Vector3(1f, 0.6f, R(2.5f, 3.6f)), Quaternion.Euler(R(-20f, 20f), R(-40f, 40f), R(10f, 30f)),
                        0.08f);
            }

            // Quebra-mares em ponta nas duas faces de cada pilar e blocos caídos ao pé de alguns
            foreach (float z in piers)
            foreach (float s in new[] { -1f, 1f })
            {
                var foot = new Vector3(x0 + s * 21.5f, 0f, z);
                BlockMesh.ChamferBox(mesh.Pick(), foot + Vector3.up * -0.2f, new Vector3(6.4f, 7.6f, 6.4f),
                    Quaternion.Euler(0f, 45f, 0f), 0.25f);
                BlockMesh.ChamferBox(mesh.Pick(), foot + Vector3.up * 3.75f, new Vector3(4.6f, 0.5f, 4.6f),
                    Quaternion.Euler(0f, 45f, 0f), 0.15f);
                BlockMesh.ChamferBox(mesh.Pick(), foot + Vector3.up * 4.2f, new Vector3(2.4f, 0.5f, 2.4f),
                    Quaternion.Euler(0f, 45f, 0f), 0.12f);
                if (random.NextDouble() < 0.35)
                    for (int k = 0; k < 2 + random.Next(2); k++)
                        BlockMesh.ChamferBox(mesh.Pick(),
                            new Vector3(x0 + s * R(24.5f, 28f), R(0f, 0.5f), z + R(-6f, 6f)),
                            new Vector3(R(1.2f, 2.2f), R(0.8f, 1.4f), R(1.2f, 2.4f)),
                            Quaternion.Euler(R(-25f, 25f), R(0f, 360f), R(-25f, 25f)), 0.12f);
            }
        }

        // Parapeito da ponte com pilaretes a cada 6 m e, com 'wear', trechos caídos: o corrimão e os balaústres no
        // chão do lado de dentro, um toco no lugar e a barreira invisível no vão
        static void BridgeBalustrade(RuinMesh mesh, float x, float y, float from, float to, System.Random wear,
            float inward)
        {
            float R(float min, float max) => min + (float)wear.NextDouble() * (max - min);
            var gaps = new List<(float, float)>();
            if (wear != null)
                for (float z = from + 10f; z < to - 12f; z += 2f)
                    if (wear.NextDouble() < 0.035)
                    {
                        float length = 2f * (1 + wear.Next(2));
                        gaps.Add((z, z + length));
                        z += length + 8f;
                    }

            bool InGap(float z)
            {
                foreach ((float a, float b) in gaps)
                    if (z > a - 0.4f && z < b + 0.4f)
                        return true;
                return false;
            }

            for (float z = from; z < to; z += 2f)
            {
                float length = Mathf.Min(2f, to - z) + 0.05f;
                BlockMesh.Box(mesh.Pick(), new Vector3(x, y + 0.1f, z + length * 0.5f), new Vector3(0.6f, 0.2f, length),
                    Quaternion.identity);
                if (InGap(z + 1f))
                {
                    if (wear.NextDouble() < 0.6)
                        BlockMesh.ChamferBox(mesh.Pick(), new Vector3(x, y + 0.35f, z + 0.1f), new Vector3(0.3f, 0.32f, 0.3f),
                            Quaternion.Euler(R(-8f, 8f), R(0f, 40f), R(-8f, 8f)), 0.04f);
                    continue;
                }

                BlockMesh.Box(mesh.Pick(), new Vector3(x, y + 0.55f, z), new Vector3(0.3f, 1.1f, 0.3f), Quaternion.identity);
                BlockMesh.ChamferBox(mesh.Pick(), new Vector3(x, y + 1.2f, z + length * 0.5f), new Vector3(0.5f, 0.25f, length),
                    Quaternion.identity, 0.05f);
            }

            for (float z = from; z <= to + 0.01f; z += 6f)
            {
                if (InGap(z))
                    continue;
                BlockMesh.ChamferBox(mesh.Pick(), new Vector3(x, y + 0.72f, z), new Vector3(0.72f, 1.44f, 0.72f),
                    Quaternion.identity, 0.06f);
                BlockMesh.ChamferBox(mesh.Pick(), new Vector3(x, y + 1.53f, z), new Vector3(0.92f, 0.2f, 0.92f),
                    Quaternion.identity, 0.05f);
            }

            foreach ((float a, float b) in gaps)
            {
                float mid = (a + b) * 0.5f;
                // O corrimão caído e os balaústres tombados do lado de dentro
                BlockMesh.ChamferBox(mesh.Pick(), new Vector3(x + inward * R(1.1f, 1.8f), y + 0.11f, mid + R(-0.5f, 0.5f)),
                    new Vector3(0.5f, 0.25f, (b - a) * 0.85f), Quaternion.Euler(0f, R(-25f, 25f), R(-3f, 3f)), 0.05f);
                for (int k = 0; k < 2; k++)
                    BlockMesh.Box(mesh.Pick(), new Vector3(x + inward * R(0.7f, 2.4f), y + 0.14f, mid + R(-1.5f, 1.5f)),
                        new Vector3(0.3f, 0.3f, 1.1f), Quaternion.Euler(0f, R(0f, 180f), 0f));
                var barrier = new GameObject("Barreira_Parapeito").AddComponent<BoxCollider>();
                barrier.transform.SetParent(PieceParent(s_BridgeBarriers), false);
                barrier.transform.position = new Vector3(x, y + 0.9f, mid);
                barrier.size = new Vector3(0.6f, 1.8f, b - a + 0.8f);
            }
        }

        // ---------- guardião de Kairós ----------

        // Guardião de manto e capuz (2,45 m x 'scale'), as mãos juntas segurando a ampulheta, o rosto na sombra; um tom
        // só (uma peça, uma textura), pé no ponto dado, frente para 'yaw'
        static void KairosGuardian(RuinMesh mesh, Vector3 foot, Quaternion yaw, float scale) =>
            AutoPiece("Guardiao", foot, () => KairosGuardianBody(mesh, foot, yaw, scale));

        static void KairosGuardianBody(RuinMesh mesh, Vector3 foot, Quaternion yaw, float scale)
        {
            MeshData stone = mesh.Tones[0], dark = mesh.Dark;
            Vector3 up = Vector3.up * scale, fwd = yaw * Vector3.forward * scale, right = yaw * Vector3.right * scale;
            void Box(MeshData m, float x, float y, float z, Vector3 size, Quaternion turn, float chamfer) =>
                BlockMesh.ChamferBox(m, foot + right * x + up * y + fwd * z, size * scale, yaw * turn, chamfer * scale);
            Quaternion none = Quaternion.identity;
            Box(stone, 0f, 0.1f, 0f, new Vector3(1f, 0.2f, 0.7f), none, 0.04f);
            Box(stone, 0f, 0.5f, 0f, new Vector3(0.86f, 0.6f, 0.58f), none, 0.08f);
            Box(stone, 0f, 1.07f, 0.01f, new Vector3(0.78f, 0.56f, 0.52f), none, 0.08f);
            Box(stone, 0f, 1.55f, 0.01f, new Vector3(0.72f, 0.44f, 0.46f), none, 0.08f);
            Box(stone, 0f, 1.84f, 0f, new Vector3(0.84f, 0.18f, 0.5f), none, 0.07f);
            Box(stone, 0f, 2.12f, -0.03f, new Vector3(0.44f, 0.46f, 0.46f), none, 0.1f);
            Box(stone, 0f, 2.38f, -0.06f, new Vector3(0.28f, 0.14f, 0.3f), Quaternion.Euler(-12f, 0f, 0f), 0.05f);
            Box(dark, 0f, 2.08f, 0.2f, new Vector3(0.26f, 0.28f, 0.06f), none, 0.02f);
            foreach (float s in new[] { -1f, 1f })
            {
                Box(stone, s * 0.27f, 1.52f, 0.17f, new Vector3(0.2f, 0.56f, 0.24f), Quaternion.Euler(-38f, 0f, s * 24f), 0.06f);
                Box(stone, s * 0.1f, 1.3f, 0.32f, new Vector3(0.14f, 0.12f, 0.16f), none, 0.04f);
            }

            Box(stone, 0f, 1.24f, 0.36f, new Vector3(0.2f, 0.05f, 0.18f), none, 0.01f);
            Box(stone, 0f, 1.32f, 0.36f, new Vector3(0.12f, 0.12f, 0.12f), Quaternion.Euler(0f, 45f, 0f), 0.03f);
            Box(stone, 0f, 1.45f, 0.36f, new Vector3(0.12f, 0.12f, 0.12f), Quaternion.Euler(0f, 45f, 0f), 0.03f);
            Box(stone, 0f, 1.53f, 0.36f, new Vector3(0.2f, 0.05f, 0.18f), none, 0.01f);
            foreach (float x in new[] { -0.22f, 0f, 0.22f })
                Box(stone, x, 0.68f, 0.29f, new Vector3(0.07f, 0.9f, 0.06f), none, 0.02f);
        }

        // ---------- escadaria até o templo ----------

        // Altura do piso de um lance do PortalStairs (topo em 'topZ', descendo para o sul) em 'z'
        static float TreadY(float topZ, float low, float high, float z)
        {
            int steps = Mathf.Max(2, Mathf.RoundToInt((high - low) / 0.27f));
            float rise = (high - low) / steps;
            int k = Mathf.FloorToInt((topZ - z) / 0.42f);
            return k >= steps - 1 ? low : high - (k + 1) * rise;
        }

        // Banzos maciços em degraus dos dois lados de um lance (de 'zLow' a 'zHigh'), com o guardião no pedestal do
        // alto e um marco no pé; lascas caídas nos degraus e rachaduras gravadas
        static void StairCheeks(RuinMesh mesh, float x0, float zLow, float zHigh, float low, float high,
            System.Random random)
        {
            float R(float min, float max) => min + (float)random.NextDouble() * (max - min);
            const int chunks = 5;
            float H(float z) => Mathf.Lerp(low, high, Mathf.InverseLerp(zLow, zHigh, z));
            foreach (float s in new[] { -1f, 1f })
            {
                float topLast = 0f;
                for (int i = 0; i < chunks; i++)
                {
                    float za = Mathf.Lerp(zLow, zHigh, i / (float)chunks), zb = Mathf.Lerp(zLow, zHigh, (i + 1f) / chunks);
                    float top = H(zb) + 1f;
                    BlockMesh.ChamferBox(mesh.Pick(), new Vector3(x0 + s * 17.025f, (low - 0.2f + top) * 0.5f, (za + zb) * 0.5f),
                        new Vector3(6.15f, top - low + 0.2f, zb - za + 0.02f), Quaternion.identity, 0.1f);
                    BlockMesh.ChamferBox(mesh.Pick(), new Vector3(x0 + s * 17.025f, top + 0.16f, (za + zb) * 0.5f),
                        new Vector3(6.5f, 0.34f, zb - za - 0.1f), Quaternion.identity, 0.06f);
                    // Painel gravado com uma runa na face de fora
                    Glyph(mesh.Dark, new Vector3(x0 + s * 20.105f, (low + top) * 0.5f, (za + zb) * 0.5f), Vector3.forward,
                        Vector3.up, Vector3.right * s, 1.2f, 9000 + i + (s > 0 ? 20 : 0));
                    if (i == 0)
                    {
                        // Marco no pé do lance
                        var foot = new Vector3(x0 + s * 17f, top + 0.33f, za + 1.5f);
                        BlockMesh.ChamferBox(mesh.Pick(), foot + Vector3.up * 1.1f, new Vector3(1.3f, 2.2f, 1.3f),
                            Quaternion.identity, 0.08f);
                        BlockMesh.ChamferBox(mesh.Pick(), foot + Vector3.up * 2.35f, new Vector3(1.7f, 0.3f, 1.7f),
                            Quaternion.identity, 0.06f);
                        BlockMesh.ChamferBox(mesh.Pick(), foot + Vector3.up * 2.75f, new Vector3(0.9f, 0.5f, 0.9f),
                            Quaternion.Euler(0f, 45f, 0f), 0.08f);
                    }

                    topLast = top;
                }

                // Pedestal e guardião no alto, olhando para quem sobe
                var pedestal = new Vector3(x0 + s * 17f, topLast + 0.33f, zHigh - 2.3f);
                BlockMesh.ChamferBox(mesh.Pick(), pedestal + Vector3.up * 0.7f, new Vector3(2.6f, 1.4f, 2.6f),
                    Quaternion.identity, 0.1f);
                BlockMesh.ChamferBox(mesh.Pick(), pedestal + Vector3.up * 1.5f, new Vector3(2.9f, 0.2f, 2.9f),
                    Quaternion.identity, 0.05f);
                KairosGuardian(mesh, pedestal + Vector3.up * 1.6f, Quaternion.LookRotation(Vector3.back), 1.7f);
            }

            // Lascas caídas nos degraus (assentadas no piso do degrau) e rachaduras gravadas
            for (int i = 0; i < 7; i++)
            {
                float z = R(zLow + 0.6f, zHigh - 0.6f);
                float x = x0 + R(-12f, 12f);
                float y = TreadY(zHigh, low, high, z);
                float size = R(0.35f, 0.7f);
                BlockMesh.ChamferBox(s_BridgeWear.Pick(), new Vector3(x, y + size * 0.3f, z),
                    new Vector3(size, size * 0.7f, size * R(0.8f, 1.3f)),
                    Quaternion.Euler(R(-6f, 6f), R(0f, 360f), R(-6f, 6f)), 0.05f);
                float tread = Mathf.Floor((zHigh - z) / 0.42f) * 0.42f;
                float zt = zHigh - tread - 0.21f;
                float yt = TreadY(zHigh, low, high, zt);
                Groove(s_BridgeInlay.Dark, new Vector3(x - R(0.4f, 1.2f), yt, zt - R(-0.12f, 0.12f)),
                    new Vector3(x + R(0.4f, 1.2f), yt, zt + R(-0.12f, 0.12f)), Vector3.up, 0.05f);
            }
        }

        // ---------- faces dos degraus do templo ----------

        // Face de parede de 'p0' a 'p1' (no plano da face, y ignorado) virada para 'outward', de 'y0' a 'y1' (abaixo da
        // cornija). Alta (primeiro degrau, sobre o mar): soco, pilastras gigantes, arcadas cegas em dois níveis com
        // guardiões nos nichos de baixo, cordão e friso com runas. Baixa (4 m): pilastras, nichos em arco e um
        // guardião pequeno a cada três nichos.
        static void TempleFace(RuinMesh mesh, Vector3 p0, Vector3 p1, Vector3 outward, float y0, float y1, bool tall,
            System.Random random, int seed)
        {
            p0.y = 0f;
            p1.y = 0f;
            Vector3 along = (p1 - p0).normalized;
            float length = Vector3.Distance(p0, p1);
            if (length < 3f)
                return;
            int bays = Mathf.Max(1, Mathf.RoundToInt(length / (tall ? 8f : 6f)));
            float bay = length / bays;
            Quaternion rot = Quaternion.LookRotation(outward, Vector3.up);
            Vector3 zero = Vector3.Cross(Vector3.up, outward);
            Vector3 P(float t, float y, float o) => p0 + along * t + Vector3.up * y + outward * o;

            float pw = tall ? 1.6f : 0.8f;
            for (int k = 0; k <= bays; k++)
            {
                float t = Mathf.Clamp(k * bay, pw * 0.5f, length - pw * 0.5f);
                if (tall)
                {
                    BlockMesh.Box(mesh.Pick(), P(t, (y0 + y1 - 1f) * 0.5f, 0.1f), new Vector3(1.6f, y1 - 1f - y0, 1f), rot);
                    BlockMesh.ChamferBox(mesh.Pick(), P(t, y1 - 0.65f, 0.3f), new Vector3(2.2f, 0.7f, 1.4f), rot, 0.08f);
                }
                else
                {
                    BlockMesh.Box(mesh.Pick(), P(t, (y0 + y1 - 0.5f) * 0.5f, 0f), new Vector3(0.8f, y1 - 0.5f - y0, 0.7f),
                        rot);
                    BlockMesh.ChamferBox(mesh.Pick(), P(t, y1 - 0.3f, 0.12f), new Vector3(1.1f, 0.4f, 0.96f), rot, 0.05f);
                }
            }

            void Niche(float t, float bottom, float top, float width, bool statue, float statueScale)
            {
                float r = width * 0.5f;
                float spring = top - r - 0.3f;
                if (spring - bottom < 0.4f)
                    return;
                MeshData dark = mesh.Dark;
                BlockMesh.Box(dark, P(t, (bottom + spring) * 0.5f, 0.03f), new Vector3(width, spring - bottom + 0.02f, 0.06f),
                    rot);
                for (int j = 0; j < 6; j++)
                {
                    float ym = (j + 0.5f) / 6f * r;
                    float half = Mathf.Sqrt(Mathf.Max(0f, r * r - ym * ym));
                    BlockMesh.Box(dark, P(t, spring + ym, 0.03f), new Vector3(half * 2f, r / 6f + 0.01f, 0.06f), rot);
                }

                float jamb = tall ? 0.5f : 0.3f;
                foreach (float side in new[] { -1f, 1f })
                    BlockMesh.Box(mesh.Pick(), P(t + side * (r + jamb * 0.5f), (bottom + spring) * 0.5f, 0.15f),
                        new Vector3(jamb, spring - bottom, jamb + 0.3f), rot);
                ArquipelagoRuinKit.RichRing(mesh, P(t, spring, 0.15f), outward, zero, r + jamb * 0.5f, jamb, jamb + 0.3f, 0f,
                    180f, random, false, false, 0f, 0);
                BlockMesh.ChamferBox(mesh.Pick(), P(t, spring + r + jamb * 0.5f, 0.25f),
                    new Vector3(jamb * 1.4f, jamb * 1.8f, jamb + 0.5f), rot, 0.05f);
                BlockMesh.ChamferBox(mesh.Pick(), P(t, bottom - 0.12f, 0.3f), new Vector3(width + jamb * 2f + 0.3f, 0.26f, 0.8f),
                    rot, 0.04f);
                if (statue)
                    KairosGuardian(mesh, P(t, bottom + 0.01f, 0.2f), Quaternion.LookRotation(outward), statueScale);
            }

            if (tall)
            {
                // Soco na linha d'água, cordão no meio e friso de runas sob os capitéis
                BlockMesh.ChamferBox(mesh.Pick(), P(length * 0.5f, 0.6f, 0.35f), new Vector3(length, 3.2f, 0.7f), rot, 0.1f);
                float cord = y0 + (y1 - y0) * 0.5f;
                BlockMesh.ChamferBox(mesh.Pick(), P(length * 0.5f, cord, 0f), new Vector3(length, 0.5f, 0.8f), rot, 0.06f);
                BlockMesh.Box(mesh.Pick(), P(length * 0.5f, y1 - 1.75f, -0.05f), new Vector3(length, 1.1f, 0.6f), rot);
                for (int k = 0; k < bays; k++)
                {
                    float a = k * bay + pw * 0.5f + 0.6f, b = (k + 1) * bay - pw * 0.5f - 0.6f;
                    GlyphRow(mesh.Dark, P(a, y1 - 1.75f, 0.25f), along, Vector3.up, outward, b - a, 0.75f, 0.8f,
                        seed + k * 40);
                    float width = bay - pw - 1.2f;
                    Niche(k * bay + bay * 0.5f, 2.6f, cord - 0.6f, width, k % 2 == 0, 1.75f);
                    Niche(k * bay + bay * 0.5f, cord + 0.85f, y1 - 2.6f, width, false, 0f);
                }
            }
            else
            {
                for (int k = 0; k < bays; k++)
                {
                    float width = Mathf.Min(bay - pw - 0.9f, 2.8f);
                    if (width < 1.2f)
                        continue;
                    Niche(k * bay + bay * 0.5f, y0 + 0.4f, y1 - 0.4f, width, (k + seed) % 3 == 0, 0.75f);
                }
            }
        }

        // As faces de fora dos três degraus do templo (o vão do portal fica como estava)
        static void TempleFaces(RuinMesh mesh, float x0, float z2, float gapFront, float gapBack,
            (float width, float depth, float top, float front)[] tiers)
        {
            var random = new System.Random(1640);
            for (int i = 0; i < tiers.Length; i++)
            {
                (float width, float depth, float top, float front) = tiers[i];
                bool tall = i == 0;
                float y0 = tall ? -1f : top - 4f, y1 = top - 0.8f, half = width * 0.5f;
                float zf = z2 + front, zb = z2 + front + depth;
                int seed = 20000 + i * 2000;
                // Frente (sem a escadaria do meio); no primeiro degrau, alta fora do bloco da subida e baixa em cima dele
                foreach (float s in new[] { -1f, 1f })
                {
                    if (tall)
                    {
                        TempleFace(mesh, new Vector3(x0 + s * 20.8f, 0f, zf), new Vector3(x0 + s * half, 0f, zf),
                            Vector3.back, y0, y1, true, random, seed + (s > 0 ? 100 : 0));
                        TempleFace(mesh, new Vector3(x0 + s * 11.6f, 0f, zf), new Vector3(x0 + s * 20f, 0f, zf),
                            Vector3.back, k_TempleBase, y1, false, random, seed + (s > 0 ? 200 : 300));
                    }
                    else
                        TempleFace(mesh, new Vector3(x0 + s * 11.6f, 0f, zf), new Vector3(x0 + s * half, 0f, zf),
                            Vector3.back, y0, y1, false, random, seed + (s > 0 ? 100 : 0));

                    // Laterais (as duas metades) e o fundo
                    TempleFace(mesh, new Vector3(x0 + s * half, 0f, zf), new Vector3(x0 + s * half, 0f, gapFront),
                        Vector3.right * s, y0, y1, tall, random, seed + (s > 0 ? 400 : 500));
                    TempleFace(mesh, new Vector3(x0 + s * half, 0f, gapBack), new Vector3(x0 + s * half, 0f, zb),
                        Vector3.right * s, y0, y1, tall, random, seed + (s > 0 ? 600 : 700));
                }

                TempleFace(mesh, new Vector3(x0 - half, 0f, zb), new Vector3(x0 + half, 0f, zb), Vector3.forward, y0, y1,
                    tall, random, seed + 800);
            }
        }

        // ---------- topo do templo ----------

        static void TempleTop(RuinMesh mesh, Transform parent, float x0, float z2, float gapFront, float gapBack,
            List<(float x, float z, bool broken)> columns, (float width, float depth, float top, float front)[] tiers)
        {
            var random = new System.Random(1650);
            float R(float min, float max) => min + (float)random.NextDouble() * (max - min);
            float foot = k_TempleBase + 4f;

            // Ábaco nas colunas inteiras e arquitrave sobre cada fileira de colunas inteiras seguidas
            foreach ((float x, float z, bool broken) in columns)
                if (!broken)
                    BlockMesh.ChamferBox(mesh.Pick(), new Vector3(x, foot + 9.05f, z), new Vector3(2.9f, 0.5f, 2.9f),
                        Quaternion.identity, 0.06f);
            for (int i = 0; i < columns.Count;)
            {
                int j = i;
                while (j + 1 < columns.Count && !columns[j].broken && !columns[j + 1].broken &&
                       Mathf.Approximately(columns[j].x, columns[j + 1].x) && columns[j + 1].z - columns[j].z < 7.5f)
                    j++;
                if (j > i)
                {
                    float x = columns[i].x, za = columns[i].z - 1.45f, zb = columns[j].z + 1.45f;
                    BlockMesh.ChamferBox(mesh.Pick(), new Vector3(x, foot + 9.85f, (za + zb) * 0.5f),
                        new Vector3(2.4f, 1.2f, zb - za), Quaternion.identity, 0.08f);
                    BlockMesh.ChamferBox(mesh.Pick(), new Vector3(x, foot + 10.64f, (za + zb) * 0.5f),
                        new Vector3(3f, 0.42f, zb - za + 0.6f), Quaternion.identity, 0.06f);
                }

                i = j + 1;
            }

            // Pórticos com frontão nas pontas de cada colunata
            foreach (float s in new[] { -1f, 1f })
            {
                float x = x0 + s * 55f;
                float first = float.MaxValue, last = float.MinValue;
                foreach ((float cx, float cz, bool _) in columns)
                    if (Mathf.Approximately(cx, x))
                    {
                        first = Mathf.Min(first, cz);
                        last = Mathf.Max(last, cz);
                    }

                if (first > last)
                    continue;
                foreach ((float z, float facing) in new[] { (first - 2.6f, -1f), (last + 2.6f, 1f) })
                {
                    foreach (float side in new[] { -1f, 1f })
                    {
                        BlockMesh.ChamferBox(mesh.Pick(), new Vector3(x + side * 3.3f, foot + 0.3f, z), new Vector3(2.6f, 0.6f, 2.6f),
                            Quaternion.identity, 0.08f);
                        BlockMesh.ChamferBox(mesh.Pick(), new Vector3(x + side * 3.3f, foot + 5.2f, z), new Vector3(1.9f, 9.2f, 1.9f),
                            Quaternion.identity, 0.1f);
                        BlockMesh.ChamferBox(mesh.Pick(), new Vector3(x + side * 3.3f, foot + 9.95f, z), new Vector3(2.5f, 0.5f, 2.5f),
                            Quaternion.identity, 0.06f);
                    }

                    BlockMesh.ChamferBox(mesh.Pick(), new Vector3(x, foot + 10.8f, z), new Vector3(9.4f, 1.2f, 2.4f),
                        Quaternion.identity, 0.08f);
                    float[] widths = { 9.8f, 7.2f, 4.6f, 2f };
                    for (int k = 0; k < widths.Length; k++)
                        BlockMesh.ChamferBox(mesh.Pick(), new Vector3(x, foot + 11.75f + k * 0.65f, z),
                            new Vector3(widths[k], 0.66f, 2.2f - k * 0.1f), Quaternion.identity, 0.06f);
                    Glyph(mesh.Dark, new Vector3(x, foot + 10.8f, z + facing * 1.205f), Vector3.right, Vector3.up,
                        Vector3.forward * facing, 0.8f, 9500 + (s > 0 ? 2 : 0) + (facing > 0 ? 1 : 0));
                }
            }

            // Medalhões e faixas de runas nos terraços dos degraus
            MeshData dark = s_BridgeInlay.Dark;
            for (int i = 0; i < tiers.Length; i++)
            {
                (float width, float depth, float top, float front) = tiers[i];
                float zf = z2 + front;
                foreach (float s in new[] { -1f, 1f })
                {
                    float inner = 12f, outer = width * 0.5f - 3f;
                    Groove(dark, new Vector3(x0 + s * inner, top, zf + 0.8f), new Vector3(x0 + s * outer, top, zf + 0.8f),
                        Vector3.up, 0.1f);
                    Groove(dark, new Vector3(x0 + s * inner, top, zf + 2f), new Vector3(x0 + s * outer, top, zf + 2f),
                        Vector3.up, 0.1f);
                    GlyphRow(dark, new Vector3(x0 + s * inner, top, zf + 1.4f), Vector3.right * s, Vector3.back, Vector3.up,
                        outer - inner, 0.8f, 0.9f, 30000 + i * 300 + (s > 0 ? 100 : 0));
                }
            }

            Medallion(s_BridgeInlay, new Vector3(x0 - 32f, tiers[0].top, z2 + 6.5f), 4f, 0, 31000);
            Medallion(s_BridgeInlay, new Vector3(x0 + 32f, tiers[0].top, z2 + 6.5f), 4f, 1, 31100);
            Medallion(s_BridgeInlay, new Vector3(x0 - 26f, tiers[1].top, z2 + tiers[1].front + 6.5f), 4f, 2, 31200);
            Medallion(s_BridgeInlay, new Vector3(x0 + 26f, tiers[1].top, z2 + tiers[1].front + 6.5f), 4f, 0, 31300);

            // Braseiros junto do portal, no degrau mais alto
            float walk = tiers[2].top;
            int index = 100;
            foreach (float z in new[] { gapFront - 5f, gapBack + 5f })
            foreach (float s in new[] { -1f, 1f })
                BridgeBrazier(mesh, parent, new Vector3(x0 + s * 18f, walk, z), index++, random);

            // Tambores e blocos caídos nos terraços, longe das escadarias e das colunas
            for (int i = 0; i < 6; i++)
            {
                float s = i % 2 == 0 ? -1f : 1f;
                var p = new Vector3(x0 + s * R(39f, 50f), tiers[0].top, z2 + R(3.5f, 9f));
                if (i >= 4)
                    p = new Vector3(x0 + s * R(33f, 45f), tiers[1].top, z2 + tiers[1].front + R(3.5f, 9f));
                if (random.NextDouble() < 0.5)
                    ArquipelagoRuinKit.FallenDrums(mesh, p, Quaternion.Euler(0f, R(0f, 360f), 0f), 0.9f, random);
                else
                    BlockMesh.ChamferBox(mesh.Pick(), p + Vector3.up * 0.35f, new Vector3(R(1.2f, 2f), 0.8f, R(1.2f, 2.4f)),
                        Quaternion.Euler(R(-5f, 5f), R(0f, 360f), R(-5f, 5f)), 0.1f);
            }
        }
    }
}
