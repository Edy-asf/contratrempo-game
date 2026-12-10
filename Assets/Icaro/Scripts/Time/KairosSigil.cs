using UnityEngine;

namespace Icaro
{
    // O símbolo do tempo de Kairós (escolhido pelo usuário em 2026-12-09 entre cinco rascunhos: o "C+A"): o eclipse do
    // título CONTRATEMPO (disco escuro com aro duplo) com a coroa de 24 raios marcando as horas, os ponteiros dentro do
    // disco e, no abate, a rachadura de cristal que corta o aro e se fecha. Pixel art de 32 x 32 desenhada em código,
    // branca com um tom suave (a cor vem do SpriteRenderer ou do Image, como os ícones das habilidades). Camadas
    // separadas para animar: o rosto (coroa + aros, inteiro ou rachado), os dois ponteiros (desenhados apontando para o
    // 12, giram em volta do centro), o halo em segmentos (sequência de abates), o anel da onda e a lasca de cristal.
    // Usado no visor (TimeMultiplierHUD), no abate (TimeRewindBurst, KairosShards, KairosKillFlash), no Retorno de
    // Kairós (AbilityFx) e no ícone da habilidade (AbilityHUD).
    public static class KairosSigil
    {
        public const int Size = 32;
        const float k_C = 15.5f;

        static readonly Px k_Full = new Px(255, 255, 255);
        static readonly Px k_Soft = new Px(255, 255, 255, 115);

        public static readonly Color Cyan = new Color(0.45f, 0.93f, 1f);
        public static readonly Color Amber = new Color(1f, 0.7f, 0.28f);

        static Sprite s_Face, s_Cracked, s_Minute, s_Hour, s_Halo, s_Ring, s_Shard;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_Face = s_Cracked = s_Minute = s_Hour = s_Halo = s_Ring = s_Shard = null;

        public static Sprite Face => s_Face ? s_Face : s_Face = ToSprite(PaintFace(false), "Kairos_Rosto");
        public static Sprite Cracked => s_Cracked ? s_Cracked : s_Cracked = ToSprite(PaintFace(true), "Kairos_Rachado");
        public static Sprite Minute => s_Minute ? s_Minute : s_Minute = ToSprite(PaintMinute(), "Kairos_Minutos");
        public static Sprite Hour => s_Hour ? s_Hour : s_Hour = ToSprite(PaintHour(), "Kairos_Horas");
        public static Sprite Halo => s_Halo ? s_Halo : s_Halo = ToSprite(PaintHalo(), "Kairos_Halo");
        public static Sprite Ring => s_Ring ? s_Ring : s_Ring = ToSprite(PaintRing(), "Kairos_Onda");
        public static Sprite Shard => s_Shard ? s_Shard : s_Shard = ToSprite(PaintShard(), "Kairos_Lasca");

        // Cor do abate: ciano; âmbar quando o multiplicador estava alto o bastante para o bônus (KillBonus > 1)
        public static Color KillColor(float bonus) => bonus > 1.01f ? Amber : Cyan;

        // ---------- desenhos ----------

        // Coroa de 24 raios (os das 12, 3, 6 e 9 longos, os pares médios, os ímpares curtos e suaves), aro duplo do
        // eclipse e um arco suave por dentro (a luz do eclipse na borda do disco). Rachado: um zigue-zague de 2 px
        // que corta a coroa e o aro de baixo à direita até perto do meio, com lascas soltando.
        static PixelCanvas PaintFace(bool cracked)
        {
            var c = new PixelCanvas(Size, Size);
            Arc(c, 8.6f, 0f, 360f, k_Full);
            Arc(c, 9.4f, 0f, 360f, k_Full);
            for (int k = 0; k < 24; k++)
            {
                float a = 90f - k * 15f;
                if (k % 6 == 0)
                    Ray(c, a, 11f, 15.3f, k_Full);
                else if (k % 2 == 0)
                    Ray(c, a, 11f, 13.2f, k_Full);
                else
                    Ray(c, a, 11.2f, 12f, k_Soft);
            }

            Arc(c, 6.6f, 120f, 240f, k_Soft);

            if (cracked)
            {
                float[] pts = { 31f, 24f, 27f, 21f, 24f, 24f, 19.5f, 19.5f };
                for (int i = 0; i + 3 < pts.Length; i += 2)
                {
                    for (int s = 0; s <= 15; s++)
                    {
                        float t = s / 15f;
                        int x = Mathf.RoundToInt(Mathf.Lerp(pts[i], pts[i + 2], t));
                        int y = Mathf.RoundToInt(Mathf.Lerp(pts[i + 1], pts[i + 3], t));
                        c.Erase(x, y);
                        c.Erase(x + 1, y);
                    }
                }

                c.Set(29, 28, k_Full);
                c.Set(30, 29, k_Full);
                c.Set(26, 29, k_Soft);
            }

            return c;
        }

        // Ponteiro dos minutos: do meio até perto do aro, apontando para o 12
        static PixelCanvas PaintMinute()
        {
            var c = new PixelCanvas(Size, Size);
            c.Line(16, 16, 16, 9, k_Full);
            return c;
        }

        // Ponteiro das horas (mais curto, apontando para o 12) com o miolo de cristal no centro
        static PixelCanvas PaintHour()
        {
            var c = new PixelCanvas(Size, Size);
            c.Line(15, 16, 15, 12, k_Full);
            c.Set(15, 15, k_Full);
            c.Set(16, 15, k_Full);
            c.Set(15, 16, k_Full);
            c.Set(16, 16, k_Full);
            c.Set(14, 16, k_Soft);
            c.Set(17, 15, k_Soft);
            return c;
        }

        // Halo em 12 segmentos com um anel suave tracejado por dentro (os anéis do portal); sequência de abates
        static PixelCanvas PaintHalo()
        {
            var c = new PixelCanvas(Size, Size);
            for (int a = 0; a < 360; a += 30)
                Arc(c, 14.6f, a + 4f, a + 22f, k_Full);
            for (int a = 15; a < 375; a += 45)
                Arc(c, 13.2f, a, a + 22f, k_Soft);
            return c;
        }

        // Anel fino da onda (borda cheia por fora, suave por dentro)
        static PixelCanvas PaintRing()
        {
            var c = new PixelCanvas(Size, Size);
            Arc(c, 15f, 0f, 360f, k_Full);
            Arc(c, 14f, 0f, 360f, k_Soft);
            return c;
        }

        // Lasca de cristal: losango alto com a faceta suave por dentro
        static PixelCanvas PaintShard()
        {
            var c = new PixelCanvas(5, 7);
            c.Set(2, 0, k_Full);
            c.Set(1, 1, k_Full);
            c.Set(3, 1, k_Full);
            c.Set(0, 2, k_Full);
            c.Set(4, 2, k_Full);
            c.Set(0, 3, k_Full);
            c.Set(4, 3, k_Full);
            c.Set(1, 4, k_Full);
            c.Set(3, 4, k_Full);
            c.Set(1, 5, k_Full);
            c.Set(3, 5, k_Full);
            c.Set(2, 6, k_Full);
            c.Set(2, 1, k_Soft);
            c.Set(1, 2, k_Soft);
            c.Set(2, 2, k_Full);
            c.Set(2, 3, k_Full);
            c.Set(3, 3, k_Soft);
            c.Set(2, 4, k_Soft);
            c.Set(2, 5, k_Soft);
            return c;
        }

        // Ícone de 32 px do Retorno de Kairós: o eclipse com os ponteiros voltando e a coroa virando uma seta
        // anti-horária (aberta no alto à direita)
        public static PixelCanvas PaintRewindIcon()
        {
            var c = new PixelCanvas(Size, Size);
            Arc(c, 8.6f, 0f, 360f, k_Full);
            Arc(c, 9.4f, 0f, 360f, k_Full);
            for (int k = 0; k < 24; k++)
            {
                float a = 90f - k * 15f;
                if (a > 15f && a < 85f)
                    continue;
                if (k % 6 == 0)
                    Ray(c, a, 11f, 13.6f, k_Full);
                else if (k % 2 == 0)
                    Ray(c, a, 11f, 12.4f, k_Soft);
            }

            // seta: arco externo de 80° até 410° e a ponta no fim (sentido anti-horário)
            Arc(c, 14.6f, 80f, 405f, k_Full);
            ArrowHead(c, 45f, 14.6f, 3);
            c.Line(16, 16, 16, 10, k_Full);
            c.Line(16, 16, 12, 13, k_Full);
            Arc(c, 6.6f, 120f, 240f, k_Soft);
            return c;
        }

        // ---------- peças ----------

        static Vector2 Polar(float degrees, float r)
        {
            float t = degrees * Mathf.Deg2Rad;
            return new Vector2(k_C + Mathf.Cos(t) * r, k_C - Mathf.Sin(t) * r);
        }

        static void Arc(PixelCanvas c, float r, float a0, float a1, Px color)
        {
            for (float a = a0; a <= a1; a += 0.5f)
            {
                Vector2 p = Polar(a, r);
                c.Set(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.y), color);
            }
        }

        static void Ray(PixelCanvas c, float a, float r0, float r1, Px color)
        {
            Vector2 p0 = Polar(a, r0), p1 = Polar(a, r1);
            c.Line(Mathf.RoundToInt(p0.x), Mathf.RoundToInt(p0.y), Mathf.RoundToInt(p1.x), Mathf.RoundToInt(p1.y), color);
        }

        // Ponta de seta tangente ao círculo, apontando no sentido anti-horário
        static void ArrowHead(PixelCanvas c, float a, float r, int size)
        {
            Vector2 p = Polar(a, r);
            float t = a * Mathf.Deg2Rad;
            var tangent = new Vector2(-Mathf.Sin(t), -Mathf.Cos(t));
            var normal = new Vector2(Mathf.Cos(t), -Mathf.Sin(t));
            Vector2 tip = p + tangent * size * 0.9f;
            for (int k = 0; k <= size; k++)
            {
                Vector2 a1 = tip - tangent * k + normal * k, a2 = tip - tangent * k - normal * k;
                c.Set(Mathf.RoundToInt(a1.x), Mathf.RoundToInt(a1.y), k_Full);
                c.Set(Mathf.RoundToInt(a2.x), Mathf.RoundToInt(a2.y), k_Full);
            }

            c.Line(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.y), Mathf.RoundToInt(tip.x), Mathf.RoundToInt(tip.y), k_Full);
        }

        // O sprite inteiro mede 1 unidade (1 m no mundo; no Image o tamanho vem do RectTransform)
        static Sprite ToSprite(PixelCanvas canvas, string name)
        {
            Texture2D texture = ItemArt.ToTexture(canvas, name);
            return Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f),
                Mathf.Max(texture.width, texture.height));
        }
    }
}
