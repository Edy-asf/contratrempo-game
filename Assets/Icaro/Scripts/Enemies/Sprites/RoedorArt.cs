namespace Icaro
{
    // Roedor de Cristal (sala 6 do Bosque, o Templo dos Mineiros; escolha do usuário em 2026-11-23: "toupeira de
    // cristal"): bicho baixo e gordo de pelo violeta-escuro, focinho rosado comprido, olhinhos âmbar acesos, duas mãos
    // enormes de cavar com garras claras e lascas de cristal lilás crescendo das costas. Anda bamboleando; rói o
    // pedestal da ampulheta (Windup2: a cabeça enfiada, as garras raspando e as lascas piscando); de perto ergue as
    // garras (Windup) e dá a patada (Attack). Sai do chão cavando (Emerge, com o monte de terra). Ao morrer tomba de
    // barriga para cima e as lascas apagam. 4 direções, 20 px/m (~1,1 m de comprimento).
    public sealed class RoedorArt : EnemyArt
    {
        public override string Key => "Roedor";
        public override int Width => 40;
        public override int Height => 32;
        public override float PivotY => 4f;
        public override float PixelDensity => 20f;

        public override EnemyClipSpec[] Clips { get; } =
        {
            new EnemyClipSpec("Idle", 4, 6f, true),
            new EnemyClipSpec("Move", 6, 14f, true),
            new EnemyClipSpec("Windup", 3, 8f, false),
            new EnemyClipSpec("Attack", 3, 14f, false),
            new EnemyClipSpec("Windup2", 4, 12f, true),
            new EnemyClipSpec("Hit", 2, 12f, false),
            new EnemyClipSpec("Death", 5, 10f, false),
            new EnemyClipSpec("Emerge", 10, 9f, false),
        };

        const float k_Pitch = 12f;

        static readonly Px[] Fur = R(0x161120, 0x2a2138, 0x433656, 0x615179, 0x84739c);
        static readonly Px[] Belly = R(0x352833, 0x52404b, 0x735b64, 0x957984, 0xb89ca4);
        static readonly Px[] Claw = R(0x40372f, 0x6e5f4e, 0x9c8a70, 0xc8b895, 0xeee3c6);
        static readonly Px[] Crystal = R(0x3a1660, 0x6a2ca0, 0xa45ce0, 0xd4a4ff, 0xf6eaff);
        static readonly Px Lilac = Px.Hex(0xd8b4ff);
        static readonly Px Amber = Px.Hex(0xffc060);
        static readonly Px Nose = Px.Hex(0xe08aa8);

        // Estado do quadro
        float m_Step, m_Bob, m_Raise, m_Swipe, m_Gnaw, m_Glow, m_Curl, m_Lean, m_Sink, m_Mound;
        int m_Scratch;

        protected override void Draw(EnemyView view, string clip, float t, int frame)
        {
            m_Step = 0f;
            m_Bob = 0f;
            m_Raise = 0f;
            m_Swipe = -1f;
            m_Gnaw = 0f;
            m_Glow = 0.5f;
            m_Curl = 0f;
            m_Lean = 0f;
            m_Sink = 0f;
            m_Mound = 0f;
            m_Scratch = 0;
            float spin = 0f, dx = 0f;
            switch (clip)
            {
                case "Idle":
                    m_Bob = Sin01(t) * 0.5f;
                    m_Glow = 0.4f + 0.15f * Sin01(t);
                    break;
                case "Move":
                    m_Step = t;
                    m_Bob = System.Math.Abs(Sin01(t * 2f)) * -0.9f;
                    m_Lean = Sin01(t) * 3f;
                    break;
                case "Windup":
                    m_Raise = Ease(t);
                    m_Lean = -8f * Ease(t);
                    m_Glow = 0.5f + 0.4f * t;
                    break;
                case "Attack":
                    m_Swipe = frame / 2f;
                    m_Lean = Lerp(-8f, 10f, frame / 2f);
                    m_Glow = 0.9f;
                    break;
                case "Windup2":
                    m_Gnaw = frame % 2 == 0 ? 1.6f : 0.6f;
                    m_Scratch = frame;
                    m_Lean = 12f;
                    m_Glow = frame % 2 == 0 ? 1f : 0.6f;
                    break;
                case "Hit":
                    dx = frame == 0 ? -1.5f : -0.5f;
                    m_Glow = 0.8f;
                    break;
                case "Death":
                    float e = Ease(t);
                    spin = 180f * e;
                    m_Curl = e;
                    m_Glow = 0.5f * (1f - t);
                    m_Bob = -2f * Sin01(t * 0.5f);
                    break;
                case "Emerge":
                    EmergePose(t);
                    break;
            }

            Push(dx, m_Bob + m_Sink, view == EnemyView.Side ? m_Lean : 0f, 0f, -5f);
            if (spin > 0f)
                Push(0f, 0f, view == EnemyView.Side ? spin : 0f, 0f, -6f);
            if (view == EnemyView.Side)
                Side();
            else if (view == EnemyView.Front)
                Front(spin);
            else
                Back(spin);
            if (spin > 0f)
                Pop();
            Pop();

            // Saindo do chão: o que está abaixo da linha do chão some e o monte de terra cobre o corte
            if (m_Sink > 0f || m_Mound > 0f)
            {
                int ground = (int)CellPivotY;
                for (int y = ground; y < Height; y++)
                for (int x = 0; x < Width; x++)
                {
                    Canvas.Erase(x, y);
                    GlowMask.Erase(x, y);
                }

                DirtMound(14f, k_Pitch, m_Mound, SoilRamp, Px.Hex(0x5a5248), Px.Hex(0x48823e));
            }
        }

        // Cavando para fora (10 quadros): as garras furam a terra, a cabeça sobe, o corpo sai bamboleando e assenta
        void EmergePose(float t)
        {
            m_Mound = t < 0.8f ? 1f : Lerp(1f, 0.4f, (t - 0.8f) / 0.2f);
            m_Sink = t < 0.75f ? Lerp(16f, 0f, Ease(t / 0.75f)) : 0f;
            m_Raise = t < 0.5f ? 0.6f + 0.4f * Sin01(t * 3f) : 0f;
            m_Scratch = (int)(t * 9f);
            m_Glow = 0.7f;
            if (t >= 0.75f)
                m_Bob = -1.5f * Sin01((t - 0.75f) * 2f);
        }

        // ---------- partes ----------

        // Mão de cavar no punho (hx, hy): palma larga e três garras compridas apontando para 'dir' (graus)
        void Hand(float hx, float hy, float dirX, float dirY, float bias)
        {
            Ell(hx, hy, 1.9f, 1.4f, Fur, bias + 0.1f);
            float len = (float)System.Math.Sqrt(dirX * dirX + dirY * dirY);
            if (len < 0.001f)
                return;
            dirX /= len;
            dirY /= len;
            float px = -dirY, py = dirX;
            for (int k = -1; k <= 1; k++)
            {
                float bx = hx + dirX * 1.2f + px * k * 1.1f, by = hy + dirY * 1.2f + py * k * 1.1f;
                float l = k == 0 ? 3.6f : 3f;
                Line(bx, by, bx + dirX * l, by + dirY * l, Claw[3]);
                Dot(bx + dirX * l, by + dirY * l, Claw[4]);
            }
        }

        // Pata de trás, curta e gorda
        void Foot(float hx, float hy, float phase, float bias)
        {
            float lift = m_Step > 0f ? System.Math.Max(0f, Sin01(m_Step + phase)) * 1.6f : 0f;
            float swing = m_Step > 0f ? Cos01(m_Step + phase) * 1.6f : 0f;
            float fx = hx + swing - m_Curl * 1.5f, fy = -lift - m_Bob - m_Curl * 3f;
            Cap(hx, hy, fx, fy, 1.3f, Fur, bias);
            Ell(fx + 0.8f, fy - 0.3f, 1.4f, 0.7f, Belly, bias + 0.1f);
        }

        // Onde fica a mão da frente (lado): andando, cavando o ar; no aviso, no alto; na patada, num arco para baixo
        void FrontHand(float phase, out float hx, out float hy, out float ddx, out float ddy)
        {
            float swing = m_Step > 0f ? Cos01(m_Step + phase) * 2f : 0f;
            float lift = m_Step > 0f ? System.Math.Max(0f, Sin01(m_Step + phase)) * 1.8f : 0f;
            hx = 9f + swing;
            hy = -1.2f - lift - m_Bob;
            ddx = 1f;
            ddy = 0.35f;
            if (m_Raise > 0f)
            {
                hx = Lerp(hx, 7.5f, m_Raise);
                hy = Lerp(hy, -12f, m_Raise);
                ddx = Lerp(1f, 0.5f, m_Raise);
                ddy = Lerp(0.35f, -1f, m_Raise);
            }

            if (m_Swipe >= 0f)
            {
                hx = Lerp(8f, 13f, m_Swipe);
                hy = Lerp(-12f, -1.5f, m_Swipe);
                ddx = 1f;
                ddy = Lerp(-0.6f, 0.9f, m_Swipe);
            }

            if (m_Gnaw > 0f)
            {
                // Raspando a pedra, uma mão de cada vez
                bool up = (m_Scratch + (phase > 0.25f ? 1 : 0)) % 2 == 0;
                hx = 11.5f;
                hy = up ? -4.5f : -2f;
                ddx = 0.6f;
                ddy = 1f;
            }

            if (m_Curl > 0f)
            {
                hx = Lerp(hx, 6f, m_Curl);
                hy = Lerp(hy, -6f, m_Curl);
            }
        }

        // ---------- de lado (olhando para a direita) ----------

        void Side()
        {
            // Lado de longe, mais escuro
            Foot(-6.5f, -2.5f, 0.5f, -0.35f);
            FrontHand(0.5f, out float fx, out float fy, out float fdx, out float fdy);
            Cap(5f, -4f, fx, fy, 1.5f, Fur, -0.35f);
            Hand(fx, fy, fdx, fdy, -0.35f);

            // Corpo redondo com a barriga clara e o rabicho
            Line(-10.5f, -3.5f, -13.5f, -2.5f, Belly[2]);
            Ell(-1.5f, -6.5f, 10f, 6.2f, Fur, 0.05f);
            Ell(0.5f, -2.8f, 7.5f, 2.3f, Belly, 0.2f);
            for (int k = 0; k < 4; k++)
                Line(-8f + k * 3.5f, -11.5f + (k == 0 || k == 3 ? 1.5f : 0f), -8.5f + k * 3.5f, -9f, Fur[1]);

            // Lascas de cristal das costas
            Shards(-2f, -12f, true);

            // Cabeça baixa, focinho comprido rosado, olhinho âmbar
            float g = m_Gnaw;
            Ell(8.5f + g * 0.4f, -5.5f + g, 4.3f, 3.6f, Fur, 0.12f);
            Poly(Belly, 0.2f, 11f, -7f + g, 15f, -4.6f + g, 14.6f, -3.6f + g, 11f, -3.2f + g);
            Dot(15.2f, -4.4f + g, Nose);
            Dot(15.2f, -3.8f + g, Nose);
            Line(13f, -5.2f + g, 16f, -6.5f + g, Belly[3]);
            Line(13f, -4.2f + g, 16.2f, -4f + g, Belly[3]);
            EmitDot(9.8f, -7f + g, m_Glow > 0.8f ? PixelRamps.White : Amber);

            // Lado de perto
            Foot(-6f, -2.2f, 0f, 0.1f);
            FrontHand(0f, out fx, out fy, out fdx, out fdy);
            Cap(5.5f, -3.5f, fx, fy, 1.6f, Fur, 0.1f);
            Hand(fx, fy, fdx, fdy, 0.1f);
            if (m_Swipe > 0.3f && m_Swipe < 0.9f)
                EmitLine(fx + 1f, fy - 6f, fx + 4f, fy + 1f, PixelRamps.White);
        }

        // ---------- de frente e de costas ----------

        void Front(float spin)
        {
            bool flipped = spin > 90f;
            Foot(-5.5f, -2.5f, 0f, -0.2f);
            Foot(5.5f, -2.5f, 0.5f, -0.2f);
            Ell(0f, -6.5f, 9f, 6.2f, Fur, flipped ? -0.15f : 0.05f);
            if (flipped)
            {
                // Barriga para cima
                Ell(0f, -6.5f, 6f, 4f, Belly, 0.3f);
                Hand(-7f, -9f, -0.3f, -1f, 0f);
                Hand(7f, -9f, 0.3f, -1f, 0f);
                return;
            }

            Shards(0f, -12.5f, false);
            Ell(0f, -4f, 6f, 3.4f, Belly, 0.2f);

            // Cabeça na frente do corpo, focinho e os olhinhos
            float g = m_Gnaw;
            Ell(0f, -7f + g, 4.6f, 3.8f, Fur, 0.14f);
            Ell(0f, -5f + g, 2f, 1.7f, Belly, 0.22f);
            Dot(-0.5f, -5.4f + g, Nose);
            Dot(0.5f, -5.4f + g, Nose);
            for (int s = -1; s <= 1; s += 2)
            {
                EmitDot(s * 2.1f, -8.3f + g, m_Glow > 0.8f ? PixelRamps.White : Amber);
                Line(s * 2f, -4.8f + g, s * 5f, -5.5f + g, Belly[3]);
            }

            // As duas mãos de cavar dos lados (erguidas no aviso, descendo na patada, raspando ao roer)
            for (int s = -1; s <= 1; s += 2)
            {
                float hy = -1.5f - m_Bob;
                float hx = s * 7f;
                float dy = 0.8f;
                if (m_Raise > 0f)
                {
                    hy = Lerp(hy, -12f, m_Raise);
                    dy = Lerp(0.8f, -1f, m_Raise);
                }

                if (m_Swipe >= 0f)
                {
                    hx = s * Lerp(7f, 4f, m_Swipe);
                    hy = Lerp(-12f, -2f, m_Swipe);
                    dy = Lerp(-1f, 1f, m_Swipe);
                }

                if (m_Gnaw > 0f)
                    hy = (m_Scratch + (s > 0 ? 1 : 0)) % 2 == 0 ? -4.5f : -2f;
                if (m_Step > 0f)
                    hy -= System.Math.Max(0f, Sin01(m_Step + (s > 0 ? 0.5f : 0f))) * 1.5f;
                Cap(s * 6f, -5f, hx, hy, 1.6f, Fur, 0.08f);
                Hand(hx, hy, s * 0.6f, dy, 0.08f);
            }
        }

        void Back(float spin)
        {
            Foot(-5.5f, -2.5f, 0f, -0.1f);
            Foot(5.5f, -2.5f, 0.5f, -0.1f);
            for (int s = -1; s <= 1; s += 2)
            {
                float hy = m_Raise > 0f ? Lerp(-1.5f, -12f, m_Raise) : -1.5f - m_Bob;
                Hand(s * 8f, hy, s * 0.8f, 0.5f, -0.2f);
            }

            Ell(0f, -6.8f, 9.4f, 6.4f, Fur, spin > 90f ? -0.15f : 0f);
            if (spin > 90f)
                return;
            Line(0f, -1.5f, 0f, 1f, Belly[2]);
            for (int k = -1; k <= 1; k++)
                Line(k * 3f, -12f, k * 3.4f, -8f, Fur[1]);
            Shards(0f, -12.5f, false);
        }

        // Lascas de cristal crescendo das costas, acesas pelo m_Glow
        void Shards(float x, float y, bool side)
        {
            float g = m_Glow - 0.5f;
            if (side)
            {
                EmitPoly(Crystal, g, x - 5.5f, y + 1.5f, x - 8f, y - 3.5f, x - 3.5f, y + 1.5f);
                EmitPoly(Crystal, g + 0.15f, x - 2.5f, y + 1f, x - 2f, y - 6.5f, x + 0.5f, y + 1f);
                EmitPoly(Crystal, g + 0.05f, x + 1f, y + 1.2f, x + 3.5f, y - 4.5f, x + 3.5f, y + 1.2f);
                EmitPoly(Crystal, g - 0.05f, x + 4f, y + 2.5f, x + 6.5f, y - 1f, x + 6f, y + 2.5f);
                Line(x - 2f, y - 5.5f, x - 1.5f, y, Crystal[4]);
            }
            else
            {
                EmitPoly(Crystal, g, x - 4.5f, y + 1.5f, x - 6.5f, y - 3f, x - 2f, y + 1.5f);
                EmitPoly(Crystal, g + 0.15f, x - 1.6f, y + 1f, x, y - 6.5f, x + 1.6f, y + 1f);
                EmitPoly(Crystal, g, x + 2f, y + 1.5f, x + 6.5f, y - 3f, x + 4.5f, y + 1.5f);
                Line(x, y - 5.5f, x + 0.5f, y, Crystal[4]);
            }

            Light(x, y - 1f, 6f, Lilac, m_Glow * 0.7f);
        }

        static Px[] R(params uint[] hex)
        {
            var ramp = new Px[hex.Length];
            for (int i = 0; i < hex.Length; i++)
                ramp[i] = Px.Hex(hex[i]);
            return ramp;
        }
    }
}
