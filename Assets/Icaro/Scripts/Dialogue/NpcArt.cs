using static Icaro.PixelCanvas;

namespace Icaro
{
    // Desenho dos NPCs em pixel art (16 px/m, a escala dos inimigos e das árvores), feito em código. Cada NPC tem a
    // folha de cor e a de brilho (as partes que brilham na cor cheia; o resto escuro), do mesmo tamanho. Pivô no chão,
    // no meio da largura. A chave vem do DialogueNpc.Art.
    public static class NpcArt
    {
        public const float PixelsPerMeter = 16f;

        public static (PixelCanvas Color, PixelCanvas Glow) Paint(string key)
        {
            switch (key)
            {
                case "Meton":
                    return Meton();
                case "Condutor":
                    return CondutorArt.Front();
                default:
                    return PilgrimArt.Front();
            }
        }

        // Vista de costas (null quando o NPC só tem a de frente)
        public static (PixelCanvas Color, PixelCanvas Glow)? PaintBack(string key)
        {
            switch (key)
            {
                case "Meton":
                    return null;
                case "Condutor":
                    return CondutorArt.Back();
                default:
                    return PilgrimArt.Back();
            }
        }

        // Pixels por metro de cada desenho (o Peregrino e o Condutor são mais detalhados)
        public static float Density(string key) => key switch
        {
            "Meton" => PixelsPerMeter,
            "Condutor" => CondutorArt.PixelsPerMeter,
            _ => PilgrimArt.PixelsPerMeter
        };

        static readonly Px Outline = new Px(16, 14, 24);

        // Méton, o mercador de instantes: alto e magro, casaco comprido de remendos de várias épocas, cartola pequena justa
        // na cabeça, rosto branco liso com dois olhos escuros de 2 px e o cachecol de tricô listrado enrolado até o nariz
        // (pedido do usuário em 2026-11-15, no lugar da cartola grande e da máscara sorridente), e nas costas uma mochila
        // enorme de gavetas com relógios pendurados (cada um numa hora), um cobertor enrolado e uma lanterna no alto; na
        // mão, um relógio de bolso aceso na corrente. 32 x 44 px (2 x 2,75 m).
        static (PixelCanvas, PixelCanvas) Meton()
        {
            var c = new PixelCanvas(32, 44);
            var g = new PixelCanvas(32, 44);
            Px[] coat = { new Px(38, 28, 34), new Px(60, 44, 48), new Px(84, 62, 62), new Px(108, 84, 78) };
            Px[] wood = { new Px(42, 28, 22), new Px(66, 46, 30), new Px(94, 68, 42), new Px(122, 90, 56) };
            Px[] mask = { new Px(166, 160, 158), new Px(204, 198, 194), new Px(230, 226, 222), new Px(250, 248, 244) };
            Px[] hat = { new Px(22, 18, 28), new Px(36, 30, 44), new Px(54, 46, 62) };
            Px[] red = { new Px(90, 28, 34), new Px(130, 44, 48), new Px(164, 66, 62) };
            Px[] teal = { new Px(28, 66, 72), new Px(42, 96, 100), new Px(66, 128, 128) };
            Px[] brassRamp = { new Px(120, 84, 36), new Px(180, 136, 62), new Px(226, 186, 100) };
            var brass = new Px(196, 150, 70);
            var dark = new Px(24, 18, 24);
            var face = new Px(226, 214, 186);
            var glove = new Px(58, 48, 60);
            var amber = new Px(255, 178, 70);
            var amberLight = new Px(255, 226, 150);

            // Mochila de gavetas atrás do corpo (aparece dos lados e acima dos ombros)
            c.Fill(Plate(6f, 4f, 20f, 27f, 2f, 1.5f), wood);
            for (int y = 10; y <= 28; y += 6)
            {
                c.Line(7, y, 24, y, wood[0]);
                c.Set(8, y - 3, brass);
                c.Set(23, y - 3, brass);
            }
            // Cobertor enrolado no alto e a lanterna
            c.Fill(Capsule(8f, 3.5f, 23f, 3.5f, 1.6f), teal);
            c.Rect(24, 0, 3, 4, dark);

            // Relógios pendurados dos lados (cada um numa hora)
            Clock(c, 4.5f, 15f, 2.6f, brassRamp, face, dark, 1, -1);
            Clock(c, 27.5f, 21f, 2.3f, brassRamp, face, dark, -1, 0);
            Clock(c, 4.5f, 26f, 2f, brassRamp, face, dark, 0, 1);
            c.Line(6, 11, 5, 12, dark);
            c.Line(26, 17, 27, 18, dark);

            // Pernas finas e botas
            c.Rect(13, 36, 2, 6, new Px(34, 30, 40));
            c.Rect(17, 36, 2, 6, new Px(34, 30, 40));
            c.Rect(12, 41, 3, 3, dark);
            c.Rect(17, 41, 4, 3, dark);

            // Casaco comprido, aberto embaixo, com remendos costurados
            c.Fill(Poly(0.1f, 11f, 15f, 21f, 15f, 23.5f, 38f, 8.5f, 38f), coat, 0.1f);
            c.Line(16, 27, 16, 37, coat[0]);
            Patch(c, 12, 22, 3, 3, red);
            Patch(c, 11, 32, 2, 3, brassRamp);
            Patch(c, 13, 29, 3, 3, teal);
            // Cinto com fivela
            c.Rect(11, 26, 11, 1, new Px(46, 30, 24));
            c.Set(16, 26, brass);

            // Braços: o esquerdo solto, o direito segurando o relógio de bolso na corrente
            c.Fill(Capsule(11.5f, 16.5f, 9.5f, 28f, 1.4f), coat, 0.15f);
            c.Rect(9, 28, 2, 2, glove);
            c.Fill(Capsule(20.5f, 16.5f, 23f, 24.5f, 1.4f), coat, 0.15f);
            c.Rect(22, 25, 2, 2, glove);
            c.Line(19, 24, 23, 27, brass);
            c.Fill(Circle(24.5f, 28.5f, 1.7f), brassRamp);

            // Rosto branco liso com dois olhos escuros de 2 px (a parte de baixo fica atrás do cachecol)
            c.Fill(Ellipse(16.5f, 10f, 3.8f, 3.9f), mask, 0.1f);

            // Cachecol de tricô enrolado até o nariz
            Scarf(c);

            // Cartola pequena, justa na cabeça, com fita e um relógio miúdo
            c.Fill(Plate(13f, 2.5f, 7f, 4.5f, 1f), hat);
            c.Rect(13, 6, 7, 1, red[1]);
            c.Rect(11, 7, 11, 1, hat[2]);
            c.Rect(12, 6, 1, 1, hat[1]);
            c.Rect(20, 6, 1, 1, hat[1]);
            c.Set(18, 6, brass);

            Outlined(c);

            // Olhos (por cima do contorno, sem brilho)
            var ink = new Px(30, 22, 34);
            c.Set(15, 9, ink);
            c.Set(15, 10, ink);
            c.Set(18, 9, ink);
            c.Set(18, 10, ink);

            // Partes acesas: a lanterna e o relógio de bolso
            Glow(c, g, 25, 1, amberLight);
            Glow(c, g, 25, 2, amber);
            Glow(c, g, 24, 28, amberLight);
            Glow(c, g, 25, 29, amber);
            Glow(c, g, 24, 29, amber);
            return (c, g);
        }

        // Cachecol do Méton: duas voltas (a de cima até o nariz) com listras creme, canelado e a dobra entre elas, nó do
        // lado direito, ponta comprida listrada com franja caindo no peito e outra ponta voando sobre o ombro esquerdo
        static void Scarf(PixelCanvas c)
        {
            Px[] r = { new Px(78, 22, 30), new Px(120, 38, 44), new Px(158, 58, 56), new Px(190, 86, 74) };
            var cream = new Px(222, 200, 160);
            var creamDark = new Px(176, 150, 112);

            c.Fill(Poly(0.3f, 12.5f, 14f, 14f, 15.5f, 11f, 20f, 9.5f, 19.5f), r, 0.1f);
            c.Set(10, 20, cream);
            c.Set(11, 20, r[0]);
            c.Fill(Plate(12f, 13.5f, 9f, 2.6f, 0.8f), r, 0.1f);
            c.Fill(Plate(12.5f, 10.5f, 8f, 3.4f, 0.8f), r, 0.1f);
            c.Line(13, 12, 20, 12, creamDark);
            c.Line(13, 15, 20, 15, creamDark);
            for (int x = 13; x <= 20; x += 2)
            {
                c.Set(x, 12, cream);
                c.Set(x + 1, 15, cream);
            }
            for (int x = 14; x <= 20; x += 2)
            {
                c.Set(x, 13, r[1]);
                c.Set(x - 1, 14, r[1]);
            }
            c.Line(13, 13, 15, 13, r[3]);
            c.Line(13, 14, 15, 14, r[0]);
            c.Line(13, 11, 20, 11, r[2]);
            c.Set(16, 11, r[3]);
            c.Set(17, 11, r[3]);
            c.Fill(Circle(19.5f, 15f, 1.4f), r, 0.1f);
            c.Set(19, 14, r[3]);
            c.Fill(Plate(18f, 16f, 3f, 9f, 0.6f), r, 0.1f);
            for (int y = 18; y <= 23; y += 3)
            {
                c.Line(18, y, 20, y, creamDark);
                c.Set(19, y, cream);
            }
            c.Set(19, 16, r[0]);
            for (int x = 18; x <= 20; x++)
                c.Set(x, 25, x == 19 ? creamDark : cream);
            c.Set(18, 26, creamDark);
            c.Set(20, 26, creamDark);
        }

        // Relógio pendurado: aro de latão, mostrador claro e os ponteiros (direção do ponteiro das horas em dx, dy)
        static void Clock(PixelCanvas c, float cx, float cy, float r, Px[] brass, Px face, Px hand, int dx, int dy)
        {
            c.Fill(Circle(cx, cy, r), brass);
            c.FillFlat(Circle(cx, cy, r - 0.9f), face);
            int x = (int)cx, y = (int)cy;
            c.Set(x, y, hand);
            c.Set(x, y - 1, hand);
            c.Set(x + dx, y + dy, hand);
        }

        // Remendo costurado: retângulo sombreado com pontos claros na beira de cima
        static void Patch(PixelCanvas c, int x, int y, int w, int h, Px[] ramp)
        {
            c.Fill(Plate(x, y, w, h, 0.6f), ramp);
            for (int i = x; i < x + w; i += 2)
                c.Set(i, y, ramp[ramp.Length - 1]);
        }

        static void Glow(PixelCanvas color, PixelCanvas glow, int x, int y, Px px)
        {
            color.Set(x, y, px);
            glow.Set(x, y, px);
        }

        // Contorno escuro de 1 pixel em volta de tudo (lê melhor no escuro e de longe)
        static void Outlined(PixelCanvas c)
        {
            var mark = new bool[c.Width * c.Height];
            for (int y = 0; y < c.Height; y++)
            {
                for (int x = 0; x < c.Width; x++)
                {
                    if (c.Get(x, y).A > 0)
                        continue;
                    if (c.Get(x - 1, y).A > 0 || c.Get(x + 1, y).A > 0 || c.Get(x, y - 1).A > 0 || c.Get(x, y + 1).A > 0)
                        mark[y * c.Width + x] = true;
                }
            }

            for (int i = 0; i < mark.Length; i++)
                if (mark[i])
                    c.Set(i % c.Width, i / c.Width, Outline);
        }
    }
}
