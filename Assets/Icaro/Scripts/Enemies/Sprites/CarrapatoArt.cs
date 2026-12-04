namespace Icaro
{
    // Carrapato de Cristal (sala 5 do Bosque, a Pedreira de Cristal; pedido do usuário em 2026-11-21): bicho pequeno e
    // rápido, em bando, de casca quitinosa escura e achatada com lascas de cristal lilás crescendo das costas, oito
    // patas finas de joelho alto, cabeça pequena com duas pinças e olhos lilás. Corre até um veio de cristal quebrado
    // e o reacende grudado nele (Windup2: a cabeça enterrada no veio e as lascas piscando); sem veio, pula no jogador
    // (Windup: agacha e as lascas acendem; Attack: o bote com as pinças abertas). Ao morrer vira de barriga para cima,
    // encolhe as patas e as lascas apagam. 4 direções, 24 px/m (~1,25 m de comprimento).
    public sealed class CarrapatoArt : EnemyArt
    {
        public override string Key => "Carrapato";
        public override int Width => 34;
        public override int Height => 26;
        public override float PixelDensity => 24f;

        public override EnemyClipSpec[] Clips { get; } =
        {
            new EnemyClipSpec("Idle", 4, 7f, true),
            new EnemyClipSpec("Move", 6, 18f, true),
            new EnemyClipSpec("Windup", 3, 8f, false),
            new EnemyClipSpec("Attack", 3, 12f, false),
            new EnemyClipSpec("Windup2", 4, 10f, true),
            new EnemyClipSpec("Hit", 2, 12f, false),
            new EnemyClipSpec("Death", 5, 10f, false),
        };

        static readonly Px[] Chitin = R(0x130d1e, 0x281d3c, 0x413060, 0x60508c, 0x8c78b8);
        static readonly Px[] Leg = R(0x0e0b16, 0x1f182e, 0x332848, 0x4c3f68, 0x6c5c90);
        static readonly Px[] Crystal = R(0x3a1660, 0x6a2ca0, 0xa45ce0, 0xd4a4ff, 0xf6eaff);
        static readonly Px Lilac = Px.Hex(0xd8b4ff);

        // Estado do quadro
        float m_Step, m_Bob, m_Crouch, m_Glow, m_Pincer, m_Curl, m_Tilt;
        bool m_Leap;

        protected override void Draw(EnemyView view, string clip, float t, int frame)
        {
            m_Step = 0f;
            m_Bob = 0f;
            m_Crouch = 0f;
            m_Glow = 0.6f;
            m_Pincer = 0.2f;
            m_Curl = 0f;
            m_Tilt = 0f;
            m_Leap = false;
            float spin = 0f, dx = 0f;
            switch (clip)
            {
                case "Idle":
                    m_Bob = Sin01(t) * 0.4f;
                    m_Glow = 0.4f + 0.15f * Sin01(t);
                    break;
                case "Move":
                    m_Step = t;
                    m_Bob = System.Math.Abs(Sin01(t * 2f)) * -0.8f;
                    break;
                case "Windup":
                    m_Crouch = Ease(t) * 1.8f;
                    m_Glow = 0.5f + 0.5f * t;
                    m_Pincer = 0.2f + 0.6f * t;
                    break;
                case "Attack":
                    m_Leap = frame < 2;
                    m_Bob = frame == 0 ? -2.5f : frame == 1 ? -1.5f : 0f;
                    m_Glow = 1f;
                    m_Pincer = frame == 2 ? 0.1f : 1f;
                    break;
                case "Windup2":
                    m_Tilt = 18f;
                    m_Crouch = 0.8f;
                    m_Glow = frame % 2 == 0 ? 1f : 0.55f;
                    m_Pincer = frame % 2 == 0 ? 0.7f : 0.3f;
                    break;
                case "Hit":
                    dx = frame == 0 ? -1.5f : -0.5f;
                    m_Glow = 0.8f;
                    m_Pincer = 0.9f;
                    break;
                case "Death":
                    float e = Ease(t);
                    spin = 180f * e;
                    m_Curl = e;
                    m_Glow = 0.5f * (1f - t);
                    m_Bob = -2f * Sin01(t * 0.5f);
                    break;
            }

            // Grudado no veio, a cabeça desce (de lado); morrendo, vira de barriga para cima (de lado gira, de frente e
            // de costas o desenho muda)
            Push(dx, m_Bob + m_Crouch, view == EnemyView.Side ? m_Tilt : 0f, 0f, -5f);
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
        }

        // ---------- patas ----------

        // Pata de quadril (hx, hy) até o pé no chão; o joelho fica alto e para fora. 'phase' anda com o passo
        void Pata(float hx, float hy, float out_, float phase, float bias)
        {
            float lift = m_Step > 0f ? System.Math.Max(0f, Sin01(m_Step + phase)) * 2.2f : 0f;
            float swing = m_Step > 0f ? Cos01(m_Step + phase) * 1.8f : 0f;
            float curl = m_Curl;
            float kx = hx + out_ * (3.2f - curl * 2f), ky = hy - 3f + m_Crouch * 0.6f - curl * 1f;
            float fx = hx + out_ * (5.5f - curl * 4.5f) + swing, fy = -lift - m_Bob - m_Crouch + curl * -3f;
            if (m_Leap)
            {
                kx = hx + out_ * 2f;
                ky = hy - 1f;
                fx = hx - 3f + out_ * 2f;
                fy = hy + 2.5f;
            }

            Cap(hx, hy, kx, ky, 0.7f, Leg, bias);
            Cap(kx, ky, fx, fy, 0.55f, Leg, bias - 0.05f);
            Dot(fx, fy, Leg[0]);
        }

        // ---------- de lado (olhando para a direita) ----------

        void Side()
        {
            // Patas de longe, mais escuras
            for (int i = 0; i < 4; i++)
                Pata(-4f + i * 2.6f, -4.5f, i < 2 ? -0.6f : 0.6f, i * 0.25f + 0.5f, -0.35f);

            // Abdômen achatado, com as placas e a beira clara
            Ell(-2f, -6.5f, 8f, 4.2f, Chitin, 0.05f);
            Ell(-2.5f, -8f, 6f, 2f, Chitin, 0.25f);
            for (int k = -1; k <= 1; k++)
                Line(-2f + k * 3f, -10f, -2f + k * 3f - 0.5f, -3.5f, Chitin[1]);
            Line(-9f, -5.5f, 4.5f, -3f, Chitin[0]);

            // Lascas de cristal das costas
            Shards(-2f, -9.5f, true);

            // Cabeça com as pinças e o olho
            Ell(6.5f, -5.5f, 2.6f, 2.2f, Chitin, 0.15f);
            float open = m_Pincer * 1.6f;
            Path(Leg[3], 1f, 8.2f, -5.5f, 10f, -5.8f - open, 11f, -4.8f - open);
            Path(Leg[3], 1f, 8.2f, -4.5f, 10f, -4.2f + open * 0.6f, 11f, -4.6f + open * 0.4f);
            EmitDot(7.2f, -6.6f, m_Glow > 0.7f ? PixelRamps.White : Lilac);

            // Patas de perto
            for (int i = 0; i < 4; i++)
                Pata(-4.5f + i * 2.6f, -4f, i < 2 ? -0.7f : 0.7f, i * 0.25f, 0.1f);
        }

        // ---------- de frente e de costas ----------

        void Front(float spin)
        {
            bool flipped = spin > 90f;
            for (int s = -1; s <= 1; s += 2)
            for (int i = 0; i < 4; i++)
                Pata(s * (2.5f + i * 0.6f), -5f + i * 0.4f, s * (1f + i * 0.15f), (i + (s > 0 ? 2 : 0)) * 0.25f, i == 3 ? -0.3f : 0f);

            Ell(0f, -6.5f, 6.4f, 4.4f, Chitin, flipped ? -0.15f : 0.05f);
            if (flipped)
            {
                // Barriga para cima: placas claras
                Ell(0f, -7f, 4.5f, 2.6f, Leg, 0.3f);
                return;
            }

            Ell(0f, -9f, 4.6f, 2f, Chitin, 0.25f);
            Shards(0f, -10f, false);

            // Cabeça na frente, pinças e os dois olhos
            Ell(0f, -4.8f, 3f, 2.3f, Chitin, 0.18f);
            float open = m_Pincer * 1.8f;
            for (int s = -1; s <= 1; s += 2)
            {
                Path(Leg[3], 1f, s * 1.2f, -3.2f, s * (1.8f + open), -1.6f, s * (1f + open * 0.5f), -0.6f);
                EmitDot(s * 1.2f, -5.6f, m_Glow > 0.7f ? PixelRamps.White : Lilac);
            }
        }

        void Back(float spin)
        {
            for (int s = -1; s <= 1; s += 2)
            for (int i = 0; i < 4; i++)
                Pata(s * (2.5f + i * 0.6f), -5f + i * 0.4f, s * (1f + i * 0.15f), (i + (s > 0 ? 2 : 0)) * 0.25f, -0.1f);
            Ell(0f, -6.8f, 6.8f, 4.6f, Chitin, spin > 90f ? -0.15f : 0f);
            if (spin > 90f)
                return;
            Ell(0f, -8.5f, 5f, 2.4f, Chitin, 0.2f);
            for (int k = -1; k <= 1; k++)
                Line(k * 2.5f, -11f, k * 2.8f, -3.5f, Chitin[1]);
            Shards(0f, -10.5f, false);
        }

        // Lascas de cristal crescendo das costas (três maiores e duas pequenas), acesas pelo m_Glow
        void Shards(float x, float y, bool side)
        {
            float g = m_Glow - 0.5f;
            if (side)
            {
                EmitPoly(Crystal, g, x - 4.5f, y + 1.5f, x - 7f, y - 5f, x - 2.5f, y + 1.5f);
                EmitPoly(Crystal, g + 0.15f, x - 1.5f, y + 1f, x - 1.5f, y - 8f, x + 1.5f, y + 1f);
                EmitPoly(Crystal, g, x + 2f, y + 1.5f, x + 4.5f, y - 4.5f, x + 4.5f, y + 1.5f);
                EmitPoly(Crystal, g - 0.05f, x - 7f, y + 2.5f, x - 9.5f, y - 1.5f, x - 5.5f, y + 2.5f);
                Line(x - 1.5f, y - 7f, x - 1f, y - 1f, Crystal[4]);
            }
            else
            {
                EmitPoly(Crystal, g, x - 4f, y + 1.5f, x - 6f, y - 4f, x - 1.8f, y + 1.5f);
                EmitPoly(Crystal, g + 0.15f, x - 1.5f, y + 1f, x, y - 8f, x + 1.5f, y + 1f);
                EmitPoly(Crystal, g, x + 1.8f, y + 1.5f, x + 6f, y - 4f, x + 4f, y + 1.5f);
                Line(x, y - 7f, x + 0.5f, y - 1f, Crystal[4]);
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
