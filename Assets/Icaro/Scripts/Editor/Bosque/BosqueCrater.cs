using UnityEngine;

namespace Icaro.EditorTools
{
    // Cratera da queda do ÍCARO-9 (pedido do usuário em 2026-11-15: uma cratera de verdade, não uma depressão suave):
    // poço no meio onde a cápsula cravou, fundo queimado, paredes íngremes de terra com sulcos e três desmoronamentos,
    // crista de terra jogada para fora, mais alta ou mais baixa conforme o lado, e a terra revirada em volta até 20 m.
    // Ao norte, um trecho da parede desabou e virou a rampa por onde se sai. Tudo é uma função da posição em metros a
    // partir do centro (x para leste, z para o norte), somada ao relevo que já existia: o gerador usa para a malha, as
    // máscaras de terra revirada e de queimado e para assentar os destroços. Só usa Mathf, para a prévia fora do Unity
    // compilar o mesmo arquivo.
    public static class BosqueCrater
    {
        public const float Rim = 12f;          // raio médio da crista
        public const float Outer = 20f;        // onde a terra revirada acaba (daí para fora, nada muda)
        public const float FloorDepth = 3.6f;  // fundo, abaixo do chão de antes
        public const float PitDepth = 4.3f;    // poço da cápsula
        public const float PitRadius = 2.8f;
        public const float RampAngle = 1.4765f; // direção da rampa (rad a partir do leste): quase norte
        public const float RampTop = 14.5f;     // onde a rampa chega ao chão de fora (m do centro)

        const float k_Floor = 0.58f;   // fração do raio da crista onde a parede começa
        const float k_Top = 0.93f;     // onde a parede vira a crista
        static readonly float[] k_Slumps = { -0.9f, 2.62f, -2.2f };   // desmoronamentos (rad)

        // Peça solta na cratera: modelo (FBX em Models/Bosque), distância e ângulo a partir do centro (graus a partir
        // do leste, anti-horário), giro em volta do eixo vertical, quanto afunda na terra e a inclinação além da do
        // chão (graus, para frente e para o lado)
        public struct Piece
        {
            public string Model;
            public float Distance, Angle, Yaw, Sink, Pitch, Roll, Scale;

            public Piece(string model, float distance, float angle, float yaw, float sink = 0f, float pitch = 0f,
                float roll = 0f, float scale = 1f)
            {
                Model = model;
                Distance = distance;
                Angle = angle;
                Yaw = yaw;
                Sink = sink;
                Pitch = pitch;
                Roll = roll;
                Scale = scale;
            }
        }

        // Cápsula: cravada de bico no poço, tombada para o noroeste (o escudo de calor para o alto)
        public const float CapsuleLean = 27f;        // graus a partir da vertical
        public const float CapsuleLeanAngle = 152f;  // para onde o escudo pende (graus a partir do leste)
        public const float CapsuleHatchAngle = 305f; // para onde a escotilha fica virada (graus a partir do leste)
        public const float CapsuleBury = 0.9f;       // quanto do bico fica dentro da terra (m ao longo do eixo)

        // Pontos da cápsula no espaço do modelo no Unity (origem na ponta do bico, Y ao longo do eixo até o escudo,
        // Z saindo pela escotilha): a lâmpada de emergência acima da escotilha, a de dentro e o rasgo que pega fogo
        public static readonly float[] CapsuleBeacon = { 0f, 2.9f, 1.95f };
        public static readonly float[] CapsuleCabinLamp = { 0f, 2.92f, 1.5f };
        public static readonly float[] CapsuleFire = { -1.0f, 2.75f, -1.45f };

        public static readonly Piece[] Debris =
        {
            new Piece("PR_Destroco_Escotilha", 4.9f, -18f, 40f, 0.05f, 6f, -4f),
            new Piece("PR_Destroco_Painel_A", 6.3f, 205f, 130f, 0.1f, -8f, 5f),
            new Piece("PR_Destroco_Painel_A", 10.8f, 232f, 250f, 0.1f, 0f, 0f, 1.3f),
            new Piece("PR_Destroco_Painel_A", 16.8f, 142f, 20f, 0.08f, 0f, -6f),
            new Piece("PR_Destroco_Painel_B", 9.6f, 48f, 300f, 0.06f),
            new Piece("PR_Destroco_Painel_B", 15.3f, 255f, 75f, 0.05f),
            new Piece("PR_Destroco_Painel_B", 2.9f, 205f, 15f, 0.04f, 0f, 0f, 1.2f),
            new Piece("PR_Destroco_Escudo_A", 5.4f, 118f, 250f, 0.12f, 10f, 0f),
            new Piece("PR_Destroco_Escudo_A", 14.8f, 62f, 100f, 0.1f, 0f, 0f, 0.8f),
            new Piece("PR_Destroco_Escudo_B", 3.9f, 262f, 20f, 0.04f),
            new Piece("PR_Destroco_Escudo_B", 13.6f, 318f, 190f, 0.05f),
            new Piece("PR_Destroco_Tanque", 7.2f, 292f, 65f, 0.14f, 0f, 9f),
            new Piece("PR_Destroco_Propulsor", 5.8f, 62f, 210f, 0.07f),
            new Piece("PR_Destroco_Viga", 8.3f, 168f, 330f),
            new Piece("PR_Destroco_Viga", 12.9f, 20f, 110f, 0f, 14f, 0f),
            new Piece("PR_Destroco_Cabos", 3.4f, 20f, 160f, 0.02f),
            new Piece("PR_Destroco_Cabos", 4.3f, 178f, 290f, 0.02f),
            new Piece("PR_Destroco_Estilhacos_A", 2.6f, 310f, 0f),
            new Piece("PR_Destroco_Estilhacos_B", 3.2f, 150f, 90f),
            new Piece("PR_Destroco_Estilhacos_A", 4.4f, 232f, 200f),
            new Piece("PR_Destroco_Estilhacos_B", 5.2f, 12f, 30f),
            new Piece("PR_Destroco_Estilhacos_A", 6.4f, 80f, 270f),
            new Piece("PR_Destroco_Estilhacos_B", 7.0f, 250f, 140f),
            new Piece("PR_Destroco_Estilhacos_A", 7.6f, 335f, 60f),
            new Piece("PR_Destroco_Estilhacos_B", 8.6f, 118f, 310f),
            new Piece("PR_Destroco_Estilhacos_A", 9.4f, 200f, 10f),
            new Piece("PR_Destroco_Estilhacos_B", 10.6f, 285f, 170f),
            new Piece("PR_Destroco_Estilhacos_A", 11.4f, 68f, 240f),
            new Piece("PR_Destroco_Estilhacos_B", 13.2f, 165f, 80f),
            new Piece("PR_Destroco_Estilhacos_A", 14.2f, 352f, 300f),
            new Piece("PR_Destroco_Estilhacos_B", 15.6f, 105f, 20f),
            new Piece("PR_Destroco_Estilhacos_A", 16.4f, 222f, 130f),
            new Piece("PR_Destroco_Estilhacos_B", 17.5f, 40f, 200f),
        };

        // Fogos no chão e nos destroços: distância, ângulo (graus), altura da chama (m), com fumaça (1) ou não (0)
        public static readonly float[] Fires =
        {
            3.3f, 232f, 1.5f, 1f,
            6.6f, 208f, 0.9f, 0f,
            5.0f, 100f, 1.1f, 1f,
            7.4f, 300f, 0.8f, 0f,
            2.9f, 60f, 0.7f, 0f,
            9.2f, -30f, 0.6f, 0f,
        };

        // ---------- ruído ----------

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }

        static float Noise(float x, float y, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float a = Mathf.Lerp(Hash(x0, y0, seed), Hash(x0 + 1, y0, seed), fx);
            float b = Mathf.Lerp(Hash(x0, y0 + 1, seed), Hash(x0 + 1, y0 + 1, seed), fx);
            return Mathf.Lerp(a, b, fy);
        }

        static float Fbm(float x, float y, int seed) =>
            Noise(x, y, seed) * 0.55f + Noise(x * 2.1f + 7.3f, y * 2.1f + 1.9f, seed + 1) * 0.3f +
            Noise(x * 4.3f + 2.7f, y * 4.3f + 5.1f, seed + 2) * 0.15f;

        // Ruído em volta do círculo (repete depois de uma volta): 'cells' divisões na volta
        static float Around(float angle, int cells, int seed)
        {
            float t = angle / (2f * Mathf.PI);
            t -= Mathf.Floor(t);
            float x = t * cells;
            int x0 = Mathf.FloorToInt(x);
            float f = x - x0;
            f = f * f * (3f - 2f * f);
            return Mathf.Lerp(Hash(x0 % cells, 3, seed), Hash((x0 + 1) % cells, 3, seed), f);
        }

        static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        static float AngleDelta(float a, float b)
        {
            float d = a - b;
            while (d > Mathf.PI) d -= 2f * Mathf.PI;
            while (d < -Mathf.PI) d += 2f * Mathf.PI;
            return d;
        }

        // ---------- forma ----------

        static float Slump(float angle)
        {
            float slump = 0f;
            foreach (float s in k_Slumps)
            {
                float d = AngleDelta(angle, s) / 0.24f;
                slump += Mathf.Exp(-d * d);
            }

            return slump;
        }

        // Raio da crista em cada direção (ondulado; nos desmoronamentos a parede recua)
        public static float RimRadius(float angle) =>
            Rim * (1f + 0.06f * Mathf.Sin(3f * angle + 0.6f) + 0.04f * Mathf.Sin(5f * angle + 2.1f) +
                   0.025f * Mathf.Sin(9f * angle + 4f)) * (1f + 0.07f * Slump(angle));

        // Quanto o ponto está na rampa do desabamento (0 a 1) e a distância ao longo dela
        static float RampMask(float dx, float dz, out float along)
        {
            float ax = Mathf.Cos(RampAngle), az = Mathf.Sin(RampAngle);
            along = dx * ax + dz * az;
            float lateral = Mathf.Abs(dx * az - dz * ax);
            // Leque de terra mais largo embaixo, um corte mais estreito na crista
            float half = Mathf.Lerp(2.5f, 1.6f, Mathf.Clamp01((along - 4f) / 8f));
            float side = 1f - Smooth((lateral - half) / 1.9f);
            return side * Smooth((along - 2.6f) / 1.6f) * (1f - Smooth((along - (RampTop + 0.5f)) / 3f));
        }

        // Altura somada ao chão de antes (m): negativa dentro da cratera, positiva na crista e na terra jogada
        public static float Height(float dx, float dz)
        {
            float r = Mathf.Sqrt(dx * dx + dz * dz);
            if (r >= Outer)
                return 0f;
            float angle = Mathf.Atan2(dz, dx);
            float slump = Slump(angle);
            float rim = RimRadius(angle);
            float t = r / rim;
            float crest = 0.95f * (0.65f + 0.7f * Around(angle, 9, 11)) * (1f - 0.4f * Mathf.Min(1f, slump));
            float footHeight = -FloorDepth + 0.4f;
            float h;
            if (t < k_Floor)
            {
                // Fundo em tigela rasa, com torrões, e o poço no meio
                float bowl = t / k_Floor;
                float pit = Smooth(1f - r / PitRadius);
                h = -FloorDepth + 0.4f * bowl * bowl - (PitDepth - FloorDepth) * pit +
                    (Fbm(dx * 0.75f + 3.1f, dz * 0.75f + 8.2f, 5) - 0.5f) * 0.34f * (1f - pit);
            }
            else if (t < k_Top)
            {
                // Parede: tálus embaixo, cada vez mais íngreme para cima, com sulcos que descem
                float s = (t - k_Floor) / (k_Top - k_Floor);
                h = Mathf.Lerp(footHeight, crest * 0.5f, Mathf.Pow(s, 1.4f));
                h += (Noise(angle * 8.5f, r * 0.3f, 21) - 0.5f) * 0.55f * Mathf.Sin(Mathf.PI * s);
                h += (Fbm(dx * 1.3f, dz * 1.3f, 23) - 0.5f) * 0.22f * s;
            }
            else if (t < 1f)
            {
                float u = (t - k_Top) / (1f - k_Top);
                h = Mathf.Lerp(crest * 0.5f, crest, Mathf.Sin(u * Mathf.PI * 0.5f));
            }
            else
            {
                // Terra jogada para fora: desce até o chão de antes, com montes e raias mais compridas
                float u = Mathf.Clamp01((r - rim) / (Outer - rim));
                float ray = Mathf.Max(0f, Around(angle, 14, 41) - 0.55f) * 2.2f;
                h = crest * Mathf.Pow(1f - u, 2.3f + 1.2f * (1f - ray));
                h += (Fbm(dx * 0.5f + 1.7f, dz * 0.5f + 6.3f, 31) - 0.42f) * 0.5f * (1f - u) * Smooth(u * 4f);
            }

            // Monte de terra ao pé de cada desmoronamento
            float foot = (r - k_Floor * rim) / 1.5f;
            h += 0.7f * Mathf.Min(1f, slump) * Mathf.Exp(-foot * foot);

            // Rampa do desabamento: sobe do fundo até o chão de fora, com 24° no trecho mais inclinado
            float ramp = RampMask(dx, dz, out float along);
            if (ramp > 0f)
            {
                float u = Mathf.Clamp01((along - 3.6f) / (RampTop - 3.6f));
                float rise = Mathf.Lerp(u, Smooth(u), 0.5f);
                float rampHeight = Mathf.Lerp(footHeight - 0.25f, 0.12f, rise) +
                                   (Noise(dx * 0.7f + 4.4f, dz * 0.7f + 2.2f, 37) - 0.5f) * 0.12f;
                h = Mathf.Lerp(h, rampHeight, ramp);
            }

            // Some sem degrau na beira de fora
            return h * (1f - Smooth((r - (Outer - 2f)) / 2f));
        }

        // Máscaras do chão (0 a 1): terra revirada (a terra jogada, as paredes e a rampa) e queimado (o fundo em volta
        // da cápsula, com línguas que sobem as paredes)
        public static void Masks(float dx, float dz, out float turned, out float burnt)
        {
            float r = Mathf.Sqrt(dx * dx + dz * dz);
            turned = burnt = 0f;
            if (r >= Outer)
                return;
            float angle = Mathf.Atan2(dz, dx);
            float tongue = Around(angle, 7, 51);
            float burntRadius = 5.6f + 4.2f * tongue * tongue;
            burnt = 1f - Smooth((r - (burntRadius - 1.6f)) / 3.2f);
            float reach = Mathf.Min(Outer - 0.6f, RimRadius(angle) + 2.6f + 5f * Around(angle, 11, 61));
            turned = 1f - Smooth((r - (reach - 3f)) / 3f);
        }
    }
}
