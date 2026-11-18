namespace Icaro
{
    // Formatos da mira configurável (Configurações > Mira)
    public enum CrosshairShape
    {
        Brackets, // colchetes [ ] do tamanho da zona da mira assistida
        Cross,
        CrossT,   // cruz sem o braço de cima
        Circle,
        Dot,
    }

    // Medidas da mira em pixels de 1080p (numa tela maior, cada pixel vira 2 ou 3 inteiros)
    public struct CrosshairParams
    {
        public CrosshairShape Shape;
        public int Length;
        public int Thickness;
        public int Gap;       // na cruz, espaço entre o traço do meio e o braço; no círculo, o raio
        public bool Dot;
        public int DotSize;
        public int Outline;   // 0 = sem contorno

        public bool Same(CrosshairParams other) =>
            Shape == other.Shape && Length == other.Length && Thickness == other.Thickness && Gap == other.Gap &&
            Dot == other.Dot && DotSize == other.DotSize && Outline == other.Outline;
    }

    // Desenha a mira numa imagem quadrada (sem UnityEngine, para a prévia fora do Unity compilar o mesmo arquivo): o
    // traço em branco e o contorno em preto, tingidos depois pela cor da mira. A linha 0 é a de baixo, como a
    // Texture2D. Simétrica nos quatro lados: com traço ímpar o centro cai no meio de um pixel (imagem de lado
    // ímpar), com traço par na borda entre quatro pixels (lado par); o ponto segue a mesma paridade (um ponto de
    // tamanho com a outra paridade cresce 1 pixel). As contas são em bordas de pixel: o pixel x cobre [x, x + 1).
    public static class CrosshairPainter
    {
        public const int BracketTick = 9;

        public static byte[] Paint(CrosshairParams p, int bracketRadius, out int size)
        {
            int t = Clamp(p.Thickness, 1, 12);
            int o = Clamp(p.Outline, 0, 4);
            int length = Clamp(p.Length, 0, 60);
            int gap = Clamp(p.Gap, 0, 60);
            int radius = Clamp(bracketRadius, 4, 400);
            bool dot = p.Dot || p.Shape == CrosshairShape.Dot;
            int dotSize = Clamp(p.DotSize, 1, 16);

            // Paridade do centro: a do traço, ou a do ponto quando ele é a mira inteira
            bool odd = p.Shape == CrosshairShape.Dot ? dotSize % 2 == 1 : t % 2 == 1;
            if (dotSize % 2 == 1 != odd)
                dotSize++;
            float half = t * 0.5f;

            float extent;
            switch (p.Shape)
            {
                case CrosshairShape.Cross:
                case CrosshairShape.CrossT: extent = half + gap + length; break;
                case CrosshairShape.Circle: extent = CircleRadius(gap) + half; break;
                case CrosshairShape.Brackets: extent = radius + half; break;
                default: extent = 0f; break;
            }

            if (dot)
                extent = System.Math.Max(extent, dotSize * 0.5f);
            int n = 2 * ((int)System.Math.Ceiling(extent) + o + 1) + (odd ? 1 : 0);
            size = n;
            float c = n * 0.5f;
            var mask = new bool[n * n];

            // Pinta os pixels inteiros dentro das bordas [x0, x1) x [y0, y1)
            void Box(float x0, float y0, float x1, float y1)
            {
                int ax = Clamp((int)System.Math.Round(x0), 0, n), bx = Clamp((int)System.Math.Round(x1), 0, n);
                int ay = Clamp((int)System.Math.Round(y0), 0, n), by = Clamp((int)System.Math.Round(y1), 0, n);
                for (int y = ay; y < by; y++)
                for (int x = ax; x < bx; x++)
                    mask[y * n + x] = true;
            }

            switch (p.Shape)
            {
                case CrosshairShape.Cross:
                case CrosshairShape.CrossT:
                    if (length > 0)
                    {
                        float a = half + gap, b = half + gap + length;
                        Box(c + a, c - half, c + b, c + half);
                        Box(c - b, c - half, c - a, c + half);
                        Box(c - half, c - b, c + half, c - a);
                        if (p.Shape == CrosshairShape.Cross)
                            Box(c - half, c + a, c + half, c + b);
                    }

                    break;
                case CrosshairShape.Circle:
                {
                    float r = CircleRadius(gap);
                    float band = half + 0.05f;
                    for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float dx = x + 0.5f - c, dy = y + 0.5f - c;
                        float d = (float)System.Math.Sqrt(dx * dx + dy * dy);
                        if (System.Math.Abs(d - r) <= band)
                            mask[y * n + x] = true;
                    }

                    break;
                }
                case CrosshairShape.Brackets:
                {
                    float top = c + radius + half, bottom = c - radius - half;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float bar = c + side * radius;
                        Box(bar - half, bottom, bar + half, top);
                        // As pontas apontam para dentro da zona, a partir da face de fora da barra
                        float outer = bar + side * half;
                        float inner = outer - side * BracketTick;
                        float x0 = System.Math.Min(outer, inner), x1 = System.Math.Max(outer, inner);
                        Box(x0, top - t, x1, top);
                        Box(x0, bottom, x1, bottom + t);
                    }

                    break;
                }
            }

            if (dot)
            {
                float d = dotSize * 0.5f;
                Box(c - d, c - d, c + d, c + d);
            }

            var pixels = new byte[n * n * 4];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int i = (y * n + x) * 4;
                if (mask[y * n + x])
                {
                    pixels[i] = pixels[i + 1] = pixels[i + 2] = pixels[i + 3] = 255;
                    continue;
                }

                if (o > 0 && Near(mask, n, x, y, o))
                    pixels[i + 3] = 230; // contorno preto, quase opaco
            }

            return pixels;
        }

        static float CircleRadius(int gap) => System.Math.Max(2, gap);

        static bool Near(bool[] mask, int n, int x, int y, int reach)
        {
            for (int dy = -reach; dy <= reach; dy++)
            {
                int yy = y + dy;
                if (yy < 0 || yy >= n)
                    continue;
                for (int dx = -reach; dx <= reach; dx++)
                {
                    int xx = x + dx;
                    if (xx >= 0 && xx < n && mask[yy * n + xx])
                        return true;
                }
            }

            return false;
        }

        static int Clamp(int value, int min, int max) => value < min ? min : value > max ? max : value;
    }
}
