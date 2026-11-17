namespace Icaro
{
    // O Condutor (pedido do usuário em 2026-11-15): anão operário cego da Casa de Máquinas das Vilas do Alto. Bem baixo e
    // largo, careca, venda de pano lisa, suja e gasta cobrindo os olhos, as sobrancelhas e os lados da cabeça (nó de
    // lado atrás), nariz de batata, bigode caído, barba grisalha em mechas com as pontas chamuscadas e duas tranças com
    // anéis de latão, camisa de lã vermelha, colete de couro, cinto com a tenaz, mãos enormes, botas pesadas e o martelo
    // de forja pendurado na mão. Desenhado fora do Unity com formas orgânicas (scratchpad anao/dwarf.py) e guardado como
    // texto: uma letra por pixel ('.' = vazio), paleta em Keys/Colors. Costas = o desenho de costas espelhado (o martelo
    // passa para a outra mão). 44 x 40 px a 28 px/m (~1.43 m), o corpo no meio da largura.
    static class CondutorArt
    {
        public const float PixelsPerMeter = 28f;
        const string Keys = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ01";
        static readonly Px[] Colors = { new Px(18, 13, 17), new Px(238, 186, 150), new Px(214, 148, 112), new Px(176, 106, 80), new Px(122, 66, 52), new Px(70, 36, 34), new Px(212, 194, 160), new Px(182, 160, 128), new Px(142, 120, 94), new Px(98, 80, 62), new Px(58, 44, 36), new Px(246, 170, 144), new Px(228, 128, 104), new Px(178, 172, 164), new Px(194, 88, 72), new Px(86, 82, 88), new Px(220, 214, 202), new Px(132, 126, 126), new Px(146, 56, 52), new Px(92, 32, 36), new Px(222, 100, 76), new Px(100, 28, 34), new Px(148, 42, 42), new Px(190, 66, 54), new Px(48, 46, 54), new Px(56, 18, 26), new Px(102, 64, 40), new Px(36, 22, 18), new Px(172, 124, 80), new Px(140, 92, 58), new Px(66, 40, 28), new Px(30, 20, 20), new Px(88, 58, 42), new Px(56, 36, 30), new Px(158, 116, 74), new Px(82, 54, 34), new Px(46, 30, 22), new Px(228, 190, 104), new Px(186, 134, 56), new Px(124, 82, 32), new Px(66, 40, 18), new Px(132, 142, 152), new Px(48, 44, 54), new Px(28, 26, 34), new Px(98, 90, 98), new Px(86, 96, 110), new Px(130, 100, 82), new Px(74, 52, 44), new Px(46, 32, 30), new Px(184, 192, 198), new Px(104, 76, 62), new Px(24, 18, 20), new Px(52, 58, 70), new Px(28, 30, 40) };

        static readonly string[] FrontRows =
        {
            "....................aaaa....................",
            ".................aaabbbcaaa.................",
            "................abbbbbbcccca................",
            "...............abbbbbbbccccda...............",
            "..............abdddddddeccdffa..............",
            ".............addggggggggeefggha.............",
            "............aggghhgggghhhgggghia............",
            "............agghiiiiihhiihiiijja............",
            "............ahihiijjjkkkjjiiijja............",
            "............aijjijkkklmkkkjjjjka............",
            "............aeeejkkkllmmfkkkkkfa............",
            ".............annefflllmoofffppa.............",
            "............aqnrfdfssmottfffnrna............",
            ".........aaaaqqrffqqnttqqnffrrraaaa.........",
            "........auuuvqqqqqnnrrqnnnnnrrpwuxxa........",
            ".......auuxxvqqqnrrrffffrrrrrypwuuxxa.......",
            "......auuuxwznqnqnrnprpprnnrrypwuuxwwa......",
            "......auuxxwznnnqnrrnnnnrnrrpyywuxxwva......",
            "......auuxwvzrnnqnrrnnnnrnrrpyyvxxwwva......",
            ".....auuxxwvzrnqnnrnnnnrnrrppyyvxxxwwva.....",
            ".....auuvwvvzAnnnrnnnnrrnnrpyyBxxxxzwva.....",
            ".....awvCzzzAAqnrrnnnnrnnnpyyyBBxvvCzza.....",
            ".....aCCCDDzAEnnrnnnnnrnnrpyyyBBvCCCDDa.....",
            "....aCAAEEEACDEnrrnnnnrrrrpyyEAACAAEEEAa....",
            "....aAbbccdBDDBFnrrnnrpppnrrFEAAAbbccdBa....",
            "....aEbdedeBDDABnnrFGHHFFnnrEAAEEbbcdeBa....",
            "....aEdIIfeEAAABnnrFHHHHFnprBAEEBcccdeBa....",
            "....aceJKffEDDDEyypFHHFFFyLyEDDDBccddeea....",
            "....abbbccfBAAABLLyFHHFFFLLMBBBABdbbccda....",
            "....abbccddaEEEBLMMBNOOOByMyBPPBabbbcdea....",
            "....acccdeeaaazzpyzzzzzzzzprzPPaacccdeea....",
            "....acddeefa.aQQGGzvvzzzzzGGRPPaacddeffa....",
            ".....adeeffaaSQRHHRvzzzzzRHFPTPaaddeefa.....",
            ".....aJefaa.aRUVGHWRaaaaRVGFPTPa.aaefa......",
            "...aaaJKaaaaaUUUWWVVa..aUUVVTWTaa..aa.......",
            "..aPXXXXXPTVUUUYYVVWa..aUUYYWYZVVa..........",
            "..aPXPXXPP0WYYYVVWWWa..aYYVVVVVWWa..........",
            "..aTPTPPTT1ZVVVWWZZZa..aVVVWWWWZWa..........",
            "..aTT0TT001aaWWWZZaa....aaWWWZZaa...........",
            "...aaaaaaaa..aaaaa........aaaaa.............",
        };

        static readonly string[] BackRows =
        {
            "....................aaaa....................",
            ".................aaacbbbaaa.................",
            "................accccbbbbbba................",
            "...............adccccbbbbbbba...............",
            "..............affdccedddddddba..............",
            ".............ahggfeeggggggggdda.............",
            "............aihgggghhhggggggggga............",
            "............ajjihhhghhhhhhhhhgga............",
            "............ajjihhhhjjjiiihhhiha............",
            "............akjjjhhhkkkjjjiijjia............",
            "............afkkkhhhrrrkkkkjeeea............",
            ".............aypphphpqqrrrrrqqa.............",
            ".............apyhhyhprnnnnqqnna.............",
            ".........aaaaaayiyyhyprrrrnrraaaaaa.........",
            "........axxuuuaayyyhyyppyprpaaxxuuua........",
            ".......axxuuuwuxvyyyyyyyyppwuwvxxxuua.......",
            "......awwxuuwnwuEEAAAAAAAAAAvznzwxuuua......",
            "......avwxxwrnvxEDCCCCCCCCCAvzrnzxxuua......",
            "......avwwxvrnzEDDDCCCCCCCCCAzrnzwxuua......",
            ".....avwwxxvprBDDDDDDDDCCCCCCAprzwxxuua.....",
            ".....avwzxxvpBADDDDDDDDDDDCCCCArzvwvuua.....",
            ".....azzCvvxBAAADDDDDDDDDDDCCCCAzzzCvwa.....",
            ".....aDDCCCvBEAAADDDDDDDDDDDDCCAzDDCCCa.....",
            "....aAEEEAACEEEAAAAAAAAAAAADDDDDAEEEAACa....",
            "....aBdccbbABBEEEAAAAAAAAAAAADDDBdccbbAa....",
            "....aBedcbbEBBBEEEEEEEEEEEEEAAAABededbEa....",
            "....aBedccczBBBBEEEEEEEEEEEEEAAAvefIIdEa....",
            "....aeeddccBDDDDDDDDDDDDDDDDDDDDEffKJeca....",
            "....adccbbdBAAAAAAAAAAAAAAAAAAAABfccbbba....",
            "....aedcbbbaEEEEEEEEEEEEEEEEEEEEaddccbba....",
            "....aeedcccaaazzzzzzzzzzzzzzzzaaaeedccca....",
            "....affeddca.aRRzzzzzzzvvvvvQQa.afeeddca....",
            ".....afeeddaaQRRRRRzzzzzvRRRRQSaaffeeda.....",
            "......afeaa.aRYYUUURaaaaRYYUUURa.aafeJa.....",
            ".......aa...aVYYUUUUa..aVVYYUUUa.aaaKJaaa...",
            "...........aVVVYYYUUa..aWVVYYUUUaTPXXXXXPa..",
            "..........aWWWVVVVYYa..aWWWVVYYYW0PPXXPXPa..",
            "...........aZWWWWVVVa..aZZZWWVVVa1TTPPTPTa..",
            "............aZZWWWaa....aaZZWWWaa100TT0TTa..",
            ".............aaaaa........aaaaa..aaaaaaaa...",
        };

        public static (PixelCanvas, PixelCanvas) Front() => Decode(FrontRows);

        public static (PixelCanvas, PixelCanvas) Back() => Decode(BackRows);

        static (PixelCanvas, PixelCanvas) Decode(string[] rows)
        {
            int w = rows[0].Length, h = rows.Length;
            var color = new PixelCanvas(w, h);
            var glow = new PixelCanvas(w, h);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int index = Keys.IndexOf(rows[y][x]);
                    if (index >= 0)
                        color.Set(x, y, Colors[index]);
                }
            }
            return (color, glow);
        }
    }
}
