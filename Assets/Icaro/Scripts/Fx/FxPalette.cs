using UnityEngine;

namespace Icaro
{
    // Cores de um efeito em HDR (o Bloom faz o brilho): Hot (o miolo, quase branco), Core, Rim (a borda) e Smoke (a
    // fumaça, sem brilho). As partículas passam de Hot a Rim em degraus.
    public struct FxPalette
    {
        public Color Hot, Core, Rim, Smoke;
        public string Name;

        public FxPalette(string name, Color hot, Color core, Color rim, Color smoke)
        {
            Name = name;
            Hot = hot;
            Core = core;
            Rim = rim;
            Smoke = smoke;
        }

        static Color H(float r, float g, float b, float intensity) => new Color(r * intensity, g * intensity, b * intensity, 1f);

        // Singularidade: ciano frio
        public static readonly FxPalette Cyan = new FxPalette("Ciano", H(0.85f, 1f, 1f, 4f), H(0.3f, 0.95f, 1f, 3f),
            H(0.1f, 0.45f, 0.9f, 2.2f), new Color(0.22f, 0.26f, 0.3f, 0.45f));

        // Canhão de Plasma: azul elétrico
        public static readonly FxPalette Blue = new FxPalette("Azul", H(0.85f, 0.92f, 1f, 5f), H(0.35f, 0.55f, 1f, 3.5f),
            H(0.25f, 0.2f, 0.9f, 2.4f), new Color(0.2f, 0.21f, 0.28f, 0.5f));

        // Fogo e terra (morteiro, torrão): âmbar quente
        public static readonly FxPalette Amber = new FxPalette("Ambar", H(1f, 0.92f, 0.7f, 4f), H(1f, 0.55f, 0.15f, 3f),
            H(0.8f, 0.22f, 0.05f, 2f), new Color(0.26f, 0.23f, 0.2f, 0.5f));

        // Cristal lilás (o Golem, o Carrapato, os inimigos tomados pelo cristal)
        public static readonly FxPalette Lilac = new FxPalette("Lilas", H(1f, 0.9f, 1f, 4f), H(0.8f, 0.45f, 1f, 3f),
            H(0.45f, 0.2f, 0.85f, 2.2f), new Color(0.26f, 0.22f, 0.3f, 0.45f));

        // Musgo e esporos (Pé-de-Musgo, Flor-canhão)
        public static readonly FxPalette Moss = new FxPalette("Musgo", H(0.85f, 1f, 0.6f, 3f), H(0.45f, 0.9f, 0.25f, 2.2f),
            H(0.2f, 0.5f, 0.12f, 1.6f), new Color(0.24f, 0.26f, 0.2f, 0.5f));

        // Veneno (tiro da Flor-canhão): verde-neon fraco, puxado para o lima pálido
        public static readonly FxPalette Toxic = new FxPalette("Toxico", H(0.85f, 1f, 0.7f, 3.2f), H(0.5f, 1f, 0.35f, 2.4f),
            H(0.18f, 0.6f, 0.12f, 1.6f), new Color(0.22f, 0.28f, 0.2f, 0.5f));

        // Uma cor qualquer (a da habilidade, a do inimigo)
        public static FxPalette From(string name, Color color)
        {
            Color c = color.maxColorComponent > 0.001f ? color / color.maxColorComponent : Color.white;
            Color hot = Color.Lerp(c, Color.white, 0.7f);
            return new FxPalette(name, H(hot.r, hot.g, hot.b, 4f), H(c.r, c.g, c.b, 3f), H(c.r, c.g, c.b, 1.8f),
                new Color(0.2f + c.r * 0.1f, 0.2f + c.g * 0.1f, 0.2f + c.b * 0.1f, 0.45f));
        }
    }
}
