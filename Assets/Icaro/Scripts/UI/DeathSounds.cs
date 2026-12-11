using UnityEngine;

namespace Icaro
{
    // Sons da morte do ÍCARO-9 (DeathSequence), sintetizados em código (pedido do usuário em 2026-12-09):
    // - Hit: o golpe final, um estalo agudo e seco com o zumbido do sistema cortando;
    // - Thump: o corpo de metal batendo no chão (grave curto com chiado de lataria);
    // - Static: rajada de estática do visor em pane (ruído recortado em pedaços);
    // - PowerDown: o desligamento, um tom grave e redondo que despenca com um crepitar leve até sumir (~1,4 s);
    // - Collapse: o monitor apagando (o "tuc" do tubo e um assobio agudo morrendo).
    // Revisto em 2026-12-09: mais baixos, sem onda quadrada, e só nos primeiros segundos da morte (o monitor apagando
    // continua no fim, como era: o usuário pediu de volta).
    public static class DeathSounds
    {
        const int k_Rate = 44100;

        static AudioClip s_Hit, s_Thump, s_Static, s_PowerDown, s_Collapse;

        public static AudioClip Hit => s_Hit ? s_Hit : s_Hit = Make("Morte_Golpe", 0.55f, HitWave);
        public static AudioClip Thump => s_Thump ? s_Thump : s_Thump = Make("Morte_Baque", 0.7f, ThumpWave);
        public static AudioClip Static => s_Static ? s_Static : s_Static = Make("Morte_Estatica", 0.45f, StaticWave);
        public static AudioClip PowerDown => s_PowerDown ? s_PowerDown : s_PowerDown = Make("Morte_Desligar", 1.4f, PowerDownWave);
        public static AudioClip Collapse => s_Collapse ? s_Collapse : s_Collapse = Make("Morte_Tela", 0.9f, CollapseWave);

        static float Noise(int i) => Hash(i) * 2f - 1f;
        static float Hash(int i)
        {
            unchecked
            {
                uint x = (uint)i * 747796405u + 2891336453u;
                x = ((x >> (int)((x >> 28) + 4u)) ^ x) * 277803737u;
                return ((x >> 22) ^ x) / (float)uint.MaxValue;
            }
        }

        static float Square(float phase) => Mathf.Repeat(phase, 1f) < 0.5f ? 1f : -1f;

        static float HitWave(float t)
        {
            int i = Mathf.RoundToInt(t * k_Rate);
            // estalo: ruído claro muito curto + tom metálico agudo que cai
            float click = Noise(i) * Mathf.Exp(-t * 90f);
            float ring = Mathf.Sin(2f * Mathf.PI * (1300f * t - 600f * t * t)) * Mathf.Exp(-t * 12f) * 0.3f;
            float body = Mathf.Sin(2f * Mathf.PI * 70f * t) * Mathf.Exp(-t * 12f) * 0.6f;
            // o zumbido do sistema cortando seco
            float hum = Square(110f * t) * 0.12f * (t < 0.08f ? 1f : 0f);
            return (click * 0.8f + ring + body + hum) * 0.8f;
        }

        static float ThumpWave(float t)
        {
            int i = Mathf.RoundToInt(t * k_Rate);
            float f = Mathf.Lerp(85f, 38f, Mathf.Clamp01(t / 0.25f));
            float low = Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-t * 7f);
            float clank = Mathf.Sin(2f * Mathf.PI * 620f * t) * Mathf.Sin(2f * Mathf.PI * 943f * t) * Mathf.Exp(-t * 16f) * 0.35f;
            float rattle = Noise(i / 3) * Mathf.Exp(-t * 18f) * 0.3f;
            return Mathf.Clamp((low + clank + rattle) * 0.95f, -1f, 1f);
        }

        static float StaticWave(float t)
        {
            int i = Mathf.RoundToInt(t * k_Rate);
            // pedaços de ruído ligando e desligando a cada ~25 ms
            int chunk = Mathf.FloorToInt(t / 0.025f);
            float gate = Hash(chunk * 31 + 7) > 0.35f ? 1f : 0.15f;
            float crush = Noise(i / (2 + chunk % 4));
            float env = Mathf.Clamp01(t / 0.01f) * (1f - Mathf.Clamp01((t - 0.3f) / 0.15f));
            return crush * gate * env * 0.45f;
        }

        static float PowerDownWave(float t)
        {
            int i = Mathf.RoundToInt(t * k_Rate);
            const float length = 1.4f;
            float u = t / length;
            // tom que despenca (fase integrada de 300 Hz até ~35 Hz), senoidal com um pouco de 2º harmônico
            float f0 = 300f, f1 = 35f;
            float k = Mathf.Log(f1 / f0);
            float phase = f0 * length / k * (Mathf.Exp(k * u) - 1f);
            float tone = Mathf.Sin(2f * Mathf.PI * phase) * 0.55f + Mathf.Sin(4f * Mathf.PI * phase) * 0.12f;
            float crackle = Hash(i / 60) > 0.97f ? Noise(i) * 0.18f * (1f - u) : 0f;
            float env = Mathf.Clamp01(t / 0.04f) * Mathf.Pow(Mathf.Clamp01(1f - u), 1.8f);
            return (tone + crackle) * env * 0.7f;
        }

        static float CollapseWave(float t)
        {
            int i = Mathf.RoundToInt(t * k_Rate);
            float thock = Mathf.Sin(2f * Mathf.PI * 55f * t) * Mathf.Exp(-t * 20f) * 0.8f + Noise(i) * Mathf.Exp(-t * 60f) * 0.4f;
            float whine = Mathf.Sin(2f * Mathf.PI * (6200f - 2500f * t) * t) * Mathf.Exp(-t * 4f) * 0.08f;
            return thock + whine;
        }

        static AudioClip Make(string name, float duration, System.Func<float, float> wave)
        {
            int count = Mathf.CeilToInt(duration * k_Rate);
            var samples = new float[count];
            for (int i = 0; i < count; i++)
                samples[i] = Mathf.Clamp(wave(i / (float)k_Rate), -1f, 1f);
            AudioClip clip = AudioClip.Create(name, count, 1, k_Rate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
