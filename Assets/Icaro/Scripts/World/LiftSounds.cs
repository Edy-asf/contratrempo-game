using UnityEngine;

namespace Icaro
{
    // Sons do elevador de cristal do Bosque, gerados em código (sem arquivos): o zumbido do cristal em laço (tons puros
    // que batem devagar e um brilho de vidro por cima), o pulso de quando o altar desperta, o sino de cristal, o cristal
    // falhando (gaguejando e chiando), o estalo dele rachando e o baque da plataforma no chão. Sem bits reduzidos (como os
    // baques dos inimigos, que ficavam granulados).
    public static class LiftSounds
    {
        const int k_Rate = 44100;

        static AudioClip s_Hum, s_Pulse, s_Chime, s_Falter, s_Crack, s_Thump;

        public static AudioClip Hum => s_Hum ? s_Hum : s_Hum = Make("Elevador_Zumbido", 2f, HumAt, true);
        public static AudioClip Pulse => s_Pulse ? s_Pulse : s_Pulse = Make("Elevador_Pulso", 1.8f, PulseAt, false);
        public static AudioClip Chime => s_Chime ? s_Chime : s_Chime = Make("Elevador_Sino_Cristal", 2.6f, ChimeAt, false);
        public static AudioClip Falter => s_Falter ? s_Falter : s_Falter = Make("Elevador_Falha", 1.1f, FalterAt, false);
        public static AudioClip Crack => s_Crack ? s_Crack : s_Crack = Make("Elevador_Racha", 1.6f, CrackAt, false);
        public static AudioClip Thump => s_Thump ? s_Thump : s_Thump = Make("Elevador_Baque", 2.2f, ThumpAt, false);

        delegate float Sample(float t, System.Random random);

        static AudioClip Make(string name, float seconds, Sample sample, bool loop)
        {
            int n = Mathf.RoundToInt(seconds * k_Rate);
            var data = new float[n];
            var random = new System.Random(name.GetHashCode());
            float peak = 0.0001f;
            for (int i = 0; i < n; i++)
            {
                data[i] = sample(i / (float)k_Rate, random);
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }

            float gain = 0.9f / peak;
            for (int i = 0; i < n; i++)
                data[i] *= gain;
            // O laço emenda sem estalo: as pontas se cruzam em 50 ms
            if (loop)
            {
                int fade = k_Rate / 20;
                for (int i = 0; i < fade; i++)
                {
                    float k = i / (float)fade;
                    data[i] = data[i] * k + data[n - fade + i] * (1f - k);
                }
                System.Array.Resize(ref data, n - fade);
            }

            var clip = AudioClip.Create(name, data.Length, 1, k_Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static float Noise(System.Random r) => (float)r.NextDouble() * 2f - 1f;

        static float s_Low, s_Phase;

        static float Tone(float t, float f) => Mathf.Sin(t * Mathf.PI * 2f * f);

        // Zumbido do cristal: tons puros em 110 Hz e quintas que batem devagar (frequências que fecham o laço de 2 s)
        // e um brilho agudo que respira
        static float HumAt(float t, System.Random r)
        {
            float body = Tone(t, 110f) + Tone(t, 110.5f) * 0.8f + Tone(t, 165f) * 0.45f + Tone(t, 220.5f) * 0.3f;
            float shimmer = (Tone(t, 1320f) + Tone(t, 1981f) * 0.6f) * (0.5f + 0.5f * Tone(t, 1.5f)) * 0.08f;
            s_Low += (Noise(r) - s_Low) * 0.02f;
            return body * 0.5f + shimmer + s_Low * 0.6f;
        }

        // Pulso do despertar: um grave que sobe de 50 a 170 Hz, um sopro e o sino de cristal entrando
        static float PulseAt(float t, System.Random r)
        {
            if (t <= 0f)
                s_Phase = 0f;
            float f = Mathf.Lerp(50f, 170f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.9f)));
            s_Phase += f / k_Rate;
            float env = Mathf.Clamp01(t / 0.08f) * Mathf.Exp(-Mathf.Max(0f, t - 0.6f) * 3f);
            float sweep = Mathf.Sin(s_Phase * Mathf.PI * 2f) * env;
            s_Low += (Noise(r) - s_Low) * 0.06f;
            float air = s_Low * 3f * Mathf.Exp(-t * 2.5f) * Mathf.Clamp01(t / 0.3f);
            float glass = t > 0.45f ? (Tone(t, 1568f) + Tone(t, 2349f) * 0.5f) * Mathf.Exp(-(t - 0.45f) * 2.2f) * 0.25f : 0f;
            return sweep * 0.9f + air * 0.4f + glass;
        }

        // Sino de cristal (dois toques): parciais de vidro, desafinados, que somem devagar
        static float ChimeAt(float t, System.Random r)
        {
            float v = 0f;
            foreach (float start in new[] { 0f, 0.38f })
            {
                float u = t - start;
                if (u < 0f)
                    continue;
                float f = start > 0f ? 1318.5f : 1046.5f;
                v += (Tone(u, f) + 0.45f * Tone(u, f * 2.76f) * Mathf.Exp(-u * 2f) + 0.25f * Tone(u, f * 5.4f) *
                      Mathf.Exp(-u * 4f)) * Mathf.Exp(-u * 1.6f) * Mathf.Clamp01(u / 0.004f);
            }
            return v;
        }

        // O cristal falhando: o zumbido gaguejando cada vez mais rápido, chiado e estalinhos
        static float FalterAt(float t, System.Random r)
        {
            float rate = Mathf.Lerp(6f, 22f, t / 1.1f);
            float gate = Mathf.Repeat(t * rate, 1f) > 0.4f ? 1f : 0.15f;
            float hum = (Tone(t, 110f) + Tone(t, 165f * (1f + 0.04f * t)) * 0.5f) * gate;
            float hiss = Noise(r) * 0.25f * t;
            float click = r.NextDouble() < 0.0016 * (1f + 4f * t) ? Noise(r) * 4f : 0f;
            return hum * 0.6f + hiss + click;
        }

        // Cristal rachando: estalo de vidro, parciais agudos curtos, estalinhos e o brilho morrendo para baixo
        static float CrackAt(float t, System.Random r)
        {
            float crack = Noise(r) * Mathf.Exp(-t * 55f) * 1.4f;
            float glass = (Tone(t, 3120f) + Tone(t, 4730f) * 0.7f + Tone(t, 6950f) * 0.4f) * Mathf.Exp(-t * 9f) * 0.5f;
            float crackle = t < 0.5f && r.NextDouble() < 0.004 ? Noise(r) * 3f * (1f - t * 2f) : 0f;
            if (t <= 0f)
                s_Phase = 0f;
            float f = Mathf.Lerp(1200f, 140f, Mathf.Clamp01(t / 1.2f));
            s_Phase += f / k_Rate;
            float fizzle = Mathf.Sin(s_Phase * Mathf.PI * 2f) * Mathf.Exp(-t * 2.4f) * 0.35f;
            return crack + glass + crackle + fizzle;
        }

        // Baque pesado: grave caindo de tom, terra e ferro rangendo
        static float ThumpAt(float t, System.Random r)
        {
            float f = Mathf.Lerp(70f, 32f, Mathf.Clamp01(t / 0.5f));
            float boom = Mathf.Sin(t * Mathf.PI * 2f * f) * Mathf.Exp(-t * 3.2f);
            s_Low += (Noise(r) - s_Low) * 0.05f;
            float dirt = s_Low * 4f * Mathf.Exp(-t * 5f);
            float metal = (Mathf.Sin(t * Mathf.PI * 2f * 143f) + 0.5f * Mathf.Sin(t * Mathf.PI * 2f * 389f)) *
                          Mathf.Exp(-t * 4f) * 0.4f;
            return boom * 1.2f + dirt * 0.6f + metal + Noise(r) * Mathf.Exp(-t * 30f) * 0.5f;
        }
    }
}
