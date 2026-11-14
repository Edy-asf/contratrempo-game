using System;

namespace Icaro
{
    // Sons da cutscene da cápsula e do terminal do ÍCARO-9, gerados em código (sem UnityEngine, para poderem ser
    // renderizados numa thread e conferidos fora do Unity). Cada função devolve as amostras mono a 44,1 kHz.
    // Cápsula: Hum (zumbido da órbita, em loop), Siren (um "wiiu" que emenda em loop), Roar (reentrada, em loop),
    // Riser (o crescendo da queda, que termina no auge, sem batida), Creak (casco rangendo), Jolt (tranco), GlassCrack,
    // ConsoleBeep. Terminal: Key (bip de cada letra), KeyDot (pontos de preenchimento), LineOk, Warn, TermBoot,
    // TermHum (loop), OpticBoot (a câmera do robô ligando) e Glitch (falha de sinal).
    public static class CutsceneSoundSynth
    {
        public const int Rate = 44100;
        const float Tau = 6.2831853f;

        delegate float Wave(float t, float d, State s);

        sealed class State
        {
            readonly Random m_Random;
            readonly float[] m_Low = new float[8];
            readonly float[] m_BandLow = new float[6];
            readonly float[] m_Band = new float[6];
            readonly float[] m_Phase = new float[6];
            public readonly float[] V = new float[6];

            public State(int seed)
            {
                m_Random = new Random(seed);
            }

            public float Random() => (float)m_Random.NextDouble();
            public float Noise() => (float)m_Random.NextDouble() * 2f - 1f;

            // Passa-baixa de um polo (amount de 0 a 1: quanto do sinal novo entra por amostra)
            public float Low(int i, float input, float amount)
            {
                m_Low[i] += (input - m_Low[i]) * amount;
                return m_Low[i];
            }

            // Passa-faixa (filtro de estado): damping baixo = ressonância forte
            public float Band(int i, float input, float frequency, float damping)
            {
                float f = 2f * (float)Math.Sin(Math.PI * Math.Min(frequency, Rate * 0.22f) / Rate);
                m_BandLow[i] += f * m_Band[i];
                float high = input - m_BandLow[i] - damping * m_Band[i];
                m_Band[i] += f * high;
                return m_Band[i];
            }

            // Fase acumulada (0 a 1) de um oscilador de frequência variável
            public float Phase(int i, float frequency)
            {
                m_Phase[i] += frequency / Rate;
                m_Phase[i] -= (float)Math.Floor(m_Phase[i]);
                return m_Phase[i];
            }
        }

        static float Sin(float x) => (float)Math.Sin(x);
        static float Exp(float x) => (float)Math.Exp(x);
        static float Clamp01(float x) => x < 0f ? 0f : x > 1f ? 1f : x;
        static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
        static float Smooth(float t)
        {
            t = Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        static float Saw(float phase) => phase * 2f - 1f;
        static float Square(float phase) => phase < 0.5f ? 1f : -1f;
        static float Drive(float x, float gain) => (float)Math.Tanh(x * gain);

        static float[] Render(float duration, int seed, Wave wave)
        {
            int count = Math.Max(1, (int)(duration * Rate));
            var data = new float[count];
            var state = new State(seed);
            for (int i = 0; i < count; i++)
                data[i] = wave(i / (float)Rate, duration, state);
            // sem estalo nas pontas
            int fade = Math.Min(count / 2, Rate / 500);
            for (int i = 0; i < fade; i++)
            {
                data[i] *= i / (float)fade;
                data[count - 1 - i] *= i / (float)fade;
            }

            return data;
        }

        // Loop sem emenda: renderiza um pedaço a mais e funde o fim no começo
        static float[] Loop(float duration, float cross, int seed, Wave wave)
        {
            int count = (int)(duration * Rate), extra = (int)(cross * Rate);
            var data = new float[count + extra];
            var state = new State(seed);
            for (int i = 0; i < data.Length; i++)
                data[i] = wave(i / (float)Rate, duration, state);
            var loop = new float[count];
            Array.Copy(data, loop, count);
            for (int i = 0; i < extra; i++)
            {
                float k = i / (float)extra;
                loop[i] = data[i] * k + data[count + i] * (1f - k);
            }

            return loop;
        }

        // ---------- cápsula ----------

        // Zumbido baixo dos sistemas na órbita (loop de 4 s; frequências múltiplas de 0,25 Hz para emendar)
        public static float[] Hum() => Loop(4f, 0.5f, 11, (t, d, s) =>
        {
            float beat = 0.8f + 0.2f * Sin(Tau * 0.5f * t);
            float body = Sin(Tau * 48f * t) * 0.42f + Sin(Tau * 48.5f * t) * 0.3f + Sin(Tau * 96f * t) * 0.14f +
                         Sin(Tau * 144.25f * t) * 0.05f;
            float air = s.Low(1, s.Low(0, s.Noise(), 0.03f), 0.03f) * 2.2f;
            float fan = s.Band(0, s.Noise(), 620f, 0.25f) * 0.035f;
            return (body * beat + air * 0.35f + fan) * 0.6f;
        });

        // Um "wiiu" da sirene: sobe e desce. A fase fecha num número inteiro de ciclos, então emenda em loop.
        public static float[] Siren(float period)
        {
            int count = Math.Max(64, (int)(period * Rate));
            float Frequency(float phi) => phi < 0.5f
                ? Lerp(560f, 1180f, Smooth(phi / 0.5f))
                : Lerp(1180f, 600f, Smooth((phi - 0.5f) / 0.5f));

            double total = 0.0;
            for (int i = 0; i < count; i++)
                total += Frequency(i / (float)count) / Rate;
            float scale = (float)(Math.Round(total) / total);

            // Duas voltas: a primeira só aquece o filtro, para o fim emendar no começo sem estalo
            var data = new float[count];
            double phase = 0.0;
            float low = 0f;
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < count; i++)
                {
                    float phi = i / (float)count;
                    phase += Frequency(phi) * scale / Rate;
                    float x = (float)(phase * Tau);
                    float tone = Drive(Sin(x), 2.6f) * 0.5f + Sin(x * 2f) * 0.1f + Sin(x * 3f) * 0.05f;
                    low += (tone - low) * 0.45f;
                    float env = 0.7f + 0.3f * Sin((float)Math.PI * phi);
                    data[i] = low * env * 0.6f;
                }
            }

            return data;
        }

        // Rugido da reentrada (loop de 4 s): ronco grave do ar, chiado do plasma tremulando e estalos
        public static float[] Roar() => Loop(4f, 0.6f, 23, (t, d, s) =>
        {
            float rumble = s.Low(1, s.Low(0, s.Noise(), 0.016f), 0.016f) * 13f *
                           (0.75f + 0.25f * Sin(Tau * 5.25f * t));
            float sub = Sin(Tau * 36f * t) * 0.28f * (0.7f + 0.3f * Sin(Tau * 0.75f * t));
            float hiss = s.Band(0, s.Noise(), 850f + 250f * Sin(Tau * 0.5f * t), 0.6f) * 0.28f *
                         (0.6f + 0.4f * Sin(Tau * 11.25f * t));
            float pop = s.Random() < 0.0012f ? s.Noise() * 2.5f : 0f;
            float crackle = s.Low(2, pop, 0.35f) * 0.9f;
            float rattle = s.Band(1, s.Noise(), 240f, 0.12f) * 0.05f * (0.5f + 0.5f * Square(t * 17f - (float)Math.Floor(t * 17f)));
            return Drive(rumble + sub + hiss + crackle + rattle, 1.1f) * 0.8f;
        });

        // O crescendo da queda: tom subindo, vento, batidas cada vez mais juntas; termina no auge (o corte é seco)
        public static float[] Riser(float duration) => Render(duration, 31, (t, d, s) =>
        {
            float u = t / d;
            float f = 50f * (float)Math.Pow(9.0, u * u);
            float tone = s.Low(0, Saw(s.Phase(0, f)) * 0.5f + Saw(s.Phase(1, f * 1.008f)) * 0.5f, 0.02f + 0.25f * u);
            float whine = Sin(s.Phase(2, 900f + 1900f * u * u) * Tau) * 0.12f * u;
            float wind = s.Band(0, s.Noise(), 300f + 2600f * u, 0.4f) * (0.12f + 0.88f * u * u) * 0.5f;
            float rumble = s.Low(2, s.Low(1, s.Noise(), 0.02f), 0.02f) * 9f * (0.4f + 0.6f * u);

            // batidas: o intervalo encolhe de 0,7 s para 0,09 s
            if (t >= s.V[0])
            {
                s.V[1] = t;
                s.V[0] = t + Lerp(0.7f, 0.09f, u);
            }

            float k = t - s.V[1];
            float thump = Sin(Tau * (45f + 60f * Exp(-k * 30f)) * k) * Exp(-k * 14f) * (0.5f + 0.5f * u);

            float env = 0.22f + 0.78f * (float)Math.Pow(u, 1.5);
            float surge = 1f + 0.6f * Smooth((t - (d - 0.5f)) / 0.5f);
            return Drive((tone * 0.9f + whine + wind + rumble * 0.5f + thump * 0.9f) * env * surge, 1.5f) * 0.9f;
        });

        // Casco rangendo (metal sob esforço); a variação muda o tom e o balanço
        public static float[] Creak(int variant) => Render(1.1f, 41 + variant, (t, d, s) =>
        {
            float u = t / d;
            float f = 58f + variant * 14f + 26f * Sin(Tau * (1.3f + variant * 0.4f) * t) + s.Low(0, s.Noise(), 0.002f) * 300f;
            float saw = Saw(s.Phase(0, f));
            float body = s.Band(0, saw, 420f + variant * 90f, 0.12f) * 0.25f + s.Band(1, saw, 1150f, 0.08f) * 0.12f;
            float slip = 0.45f + 0.55f * Square(s.Phase(1, 21f + 9f * Sin(Tau * 0.7f * t)));
            float env = (float)Math.Sqrt(Sin((float)Math.PI * u));
            return Drive(body * slip * env, 1.4f) * 0.7f;
        });

        // Tranco seco (algo batendo no casco)
        public static float[] Jolt() => Render(0.5f, 53, (t, d, s) =>
        {
            float sub = Sin(Tau * (34f + 60f * Exp(-t * 22f)) * t) * Exp(-t * 9f) * 0.9f;
            float hit = s.Low(1, s.Low(0, s.Noise(), 0.2f), 0.2f) * Exp(-t * 26f) * 2.2f;
            float ring = s.Band(0, s.Noise(), 310f, 0.05f) * Exp(-t * 8f) * 0.06f;
            return Drive(sub + hit + ring, 1.3f) * 0.9f;
        });

        // Vidro trincando: estalo agudo, dois tinidos e estalinhos caindo
        public static float[] GlassCrack() => Render(0.6f, 61, (t, d, s) =>
        {
            float n = s.Noise();
            float snap = (n - s.Low(0, n, 0.3f)) * Exp(-t * 260f) * 1.2f;
            float ping = Sin(Tau * 3400f * t) * Exp(-t * 38f) * 0.28f + Sin(Tau * 5230f * t) * Exp(-t * 55f) * 0.18f;
            float pop = s.Random() < 0.012f * Exp(-t * 5f) ? s.Noise() : 0f;
            float tail = pop - s.Low(1, pop, 0.4f);
            return (snap + ping + tail * 0.8f) * 0.8f;
        });

        // Bipe suave do painel (órbita)
        public static float[] ConsoleBeep() => Render(0.11f, 67, (t, d, s) =>
            Sin(Tau * 1760f * t) * Exp(-t * 28f) * Clamp01(t / 0.004f) * 0.35f);

        // ---------- terminal ----------

        // Bip de uma letra: quadrada curta que cai de tom, com um clique na frente
        public static float[] Key() => Render(0.045f, 71, (t, d, s) =>
        {
            float f = 980f * (1f + 0.5f * Exp(-t * 260f));
            float body = s.Low(0, Square(s.Phase(0, f)), 0.45f) * Exp(-t * 95f) * 0.5f;
            float click = t < 0.002f ? (1f - t / 0.002f) * 0.5f : 0f;
            return body + click;
        });

        // Os pontos de preenchimento: mais agudo, curto e baixo
        public static float[] KeyDot() => Render(0.022f, 73, (t, d, s) =>
            s.Low(0, Square(s.Phase(0, 1500f)), 0.5f) * Exp(-t * 170f) * 0.3f);

        // Linha conferida: duas notas subindo
        public static float[] LineOk() => Render(0.17f, 79, (t, d, s) =>
        {
            float k = t < 0.06f ? t : t - 0.06f;
            float f = t < 0.06f ? 1318.5f : 1975.5f;
            float tone = s.Low(0, Square(s.Phase(0, f)) * 0.6f + Sin(Tau * f * t) * 0.4f, 0.4f);
            return tone * Exp(-k * 26f) * Clamp01(k / 0.002f) * 0.38f;
        });

        // Alerta: zumbido áspero em duas batidas, com os degraus de um som de poucos bits
        public static float[] Warn() => Render(0.44f, 83, (t, d, s) =>
        {
            float gate = t < 0.17f ? Exp(-t * 5f) : t > 0.21f && t < 0.42f ? Exp(-(t - 0.21f) * 5f) : 0f;
            float buzz = Square(s.Phase(0, 196f)) * 0.5f + Square(s.Phase(1, 392f)) * 0.18f + Saw(s.Phase(2, 98f)) * 0.25f;
            float crushed = (float)Math.Round(buzz * 6f) / 6f;
            return s.Low(0, crushed, 0.6f) * gate * 0.6f;
        });

        // O terminal ligando: baque de energia, relé e o apito do monitor subindo
        public static float[] TermBoot() => Render(1.0f, 89, (t, d, s) =>
        {
            float thunk = Sin(Tau * (40f + 90f * Exp(-t * 30f)) * t) * Exp(-t * 9f) * 0.85f;
            float click = t < 0.003f ? s.Noise() * (1f - t / 0.003f) * 0.6f : 0f;
            float relay = t > 0.12f && t < 0.126f ? s.Noise() * 0.4f : 0f;
            float whine = Sin(s.Phase(0, 3800f + 5400f * (1f - Exp(-t * 5f))) * Tau) * 0.03f * (1f - Exp(-t * 8f));
            float hum = (Sin(Tau * 100f * t) * 0.06f + Sin(Tau * 50f * t) * 0.05f) * Clamp01(t / 0.5f);
            return thunk + click + relay + whine + hum;
        });

        // Zumbido do monitor (loop de 2 s; múltiplos de 0,5 Hz)
        public static float[] TermHum() => Loop(2f, 0.3f, 97, (t, d, s) =>
            Sin(Tau * 50f * t) * 0.05f + Sin(Tau * 100f * t) * 0.06f + Sin(Tau * 150f * t) * 0.025f +
            s.Low(0, s.Noise(), 0.05f) * 0.05f + Sin(Tau * 9200f * t) * 0.006f);

        // A câmera do robô ligando: descarga, chiado de estática que some e o servo da lente focando
        public static float[] OpticBoot() => Render(1.3f, 101, (t, d, s) =>
        {
            float zap = Sin(s.Phase(0, 2600f * Exp(-t * 30f) + 180f) * Tau) * Exp(-t * 18f) * 0.5f;
            if (s.Phase(1, 900f) < 900f / Rate)
                s.V[0] = s.Random();
            float n = s.Noise();
            float hiss = (n - s.Low(0, n, 0.5f)) * (0.3f + 0.7f * s.V[0]) * Exp(-t * 3.2f) * 0.3f;
            float window = Clamp01((t - 0.25f) * 12f) * Clamp01((0.9f - t) * 12f);
            float servo = s.Low(1, Saw(s.Phase(2, 210f + 60f * Sin(Tau * 3f * t))), 0.12f) * 0.1f * window;
            float k = t - 0.92f;
            float stop = k > 0f ? Sin(Tau * 1400f * k) * Exp(-k * 90f) * 0.25f : 0f;
            return zap + hiss + servo + stop;
        });

        // Falha de sinal: estouro de estática com um zumbido grave
        public static float[] Glitch() => Render(0.2f, 103, (t, d, s) =>
        {
            if (s.Phase(0, 1400f) < 1400f / Rate)
                s.V[0] = s.Random();
            float n = s.Noise();
            float hiss = (n - s.Low(0, n, 0.45f)) * (0.2f + 0.8f * s.V[0]) * 0.4f;
            float buzz = Square(s.Phase(1, 120f)) * 0.15f;
            return (hiss + buzz) * Clamp01((d - t) / 0.03f);
        });
    }
}
