namespace Icaro
{
    // Peregrino (pedido do usuário em 2026-11-15): a arte de referência dele copiada pixel a pixel (37 x 58 px, extraída
    // da imagem ampliada) e as costas feitas a partir dela (capuz por trás com a costura, o nó da corda no lugar dos
    // pingentes e o cajado na outra mão). Manto encapuzado cinza-violeta com musgo, rosto de osso com olhos ciano,
    // cinto com três pingentes de latão, barra com a faixa ciano, botas e o cajado com o cristal lilás. Uma letra por
    // pixel ('.' = vazio), paleta em Keys/Colors; as letras de Glow acendem. 46 x 58 px a 28 px/m (~2,1 m), o corpo no
    // meio da largura.
    static class PilgrimArt
    {
        public const float PixelsPerMeter = 28f;
        const string Keys = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNO";
        const string Glow = "bcfjksO";
        static readonly Px[] Colors = { new Px(7, 6, 11), new Px(230, 212, 255), new Px(182, 140, 224), new Px(127, 118, 152), new Px(92, 81, 116), new Px(130, 86, 182), new Px(66, 57, 88), new Px(28, 26, 38), new Px(15, 12, 20), new Px(80, 48, 124), new Px(42, 24, 72), new Px(26, 21, 32), new Px(45, 38, 64), new Px(199, 190, 166), new Px(43, 39, 41), new Px(75, 69, 67), new Px(29, 24, 43), new Px(234, 227, 206), new Px(92, 223, 228), new Px(17, 14, 26), new Px(133, 96, 54), new Px(157, 147, 129), new Px(122, 174, 90), new Px(115, 107, 99), new Px(99, 69, 40), new Px(77, 138, 71), new Px(49, 106, 58), new Px(32, 77, 47), new Px(20, 50, 35), new Px(150, 106, 41), new Px(99, 64, 26), new Px(233, 201, 120), new Px(69, 48, 29), new Px(106, 75, 68), new Px(51, 35, 34), new Px(140, 102, 90), new Px(77, 53, 50), new Px(28, 20, 20), new Px(55, 34, 16), new Px(196, 152, 66), new Px(32, 166, 176) };

        static readonly string[] FrontRows =
        {
            ".......................aa............abca.....",
            ".....................aaddaa......aa..abca.....",
            "...................aadddeedaa...affaabbbfa.aa.",
            "..................adddddegeeea...aa.abbbffacca",
            ".................adddiaiiiaggga....acbcbfjkjfa",
            "................adddillllllagmga....acccfkaaa.",
            "................adddalnooplammqa....accckka...",
            "................addilnrooiolaqma.....accka....",
            "...............adddinrrrnipoaqqma....akfka....",
            "...............adddinrsnnipoaqqta....auja.....",
            "...............adddivrsnvsioaqqqa....auka.....",
            "..............awdddivnnvxploaqmtqa...auya.....",
            "..............aweeeaovxxpoooaeeema...auya.....",
            ".............awzAdddiooooooadddzega..auya.....",
            ".............azBCddealoooolaeeweeeda.auya.....",
            ".............adddddeeaaaaaaeeeeeddea.auya.....",
            "............adddeeeggdeegegggegeddeeaaDEFa....",
            "............adddeeeggeeeggegeggeddegaauya.....",
            "...........addedggmmgeeegggeggggeegggauya.....",
            "...........adeggmmmmgeeggmggggmmgeegmauya.....",
            "...........aeqtmqqttmggmqqmmgmqqmeggmauya.....",
            "..........aeqddtqqtetgmqqttmmqqtqgeggquya.....",
            "...........aadddttdeeqqqtdgtmqtmqgegmtuya.....",
            "............addeeedeeetteeggttgmmmeggmtyya....",
            "...........adddemedemeeeeeggqgmmttmgmqtyGa....",
            "...........adddemedemeeeeeemqggmttqmmqHHIa....",
            "...........adddemedeqeeegeggqgmmtttqqHJHKIa...",
            "...........adddemedemeeeeeemqggmttqtqIHKLLa...",
            "...........adddemeeeqeeegeggqgmmtttqaaILLa....",
            "...........addMemgdemeeegeemqggmtMqqa.auGa....",
            "...........addMMMMEMqeeegeegEEMMMMtma.auGa....",
            "..........addddemEDMMMDEEMMMDEggqqqqmaauGa....",
            "..........adeddmeEEgqeEEMeggEEggmttqtaauGa....",
            "..........addddmeNEgqeEEgeegNEgggtqqqaauGa....",
            "..........adeddmNFaMqeEEgegNFaMgmttqtaFEEFa...",
            "..........addddmEDaMqeNEgegEDaMggtqqtaauGa....",
            "..........adeddqeMMgqNFaMeggMMgggttqtaauGa....",
            "..........addddqeeegqMDaMeggtmgggtqqtaauGa....",
            "..........adeddqeeggqeMMmeggtmgegttqtaauGa....",
            "..........adddggeeegqeegmeggtmeegmtqtaauGa....",
            "..........adedggeeggteegmemgtmgegmtqtaauGa....",
            ".........adedeggeeggqeegmeggtmgggmtqtqauGa....",
            ".........addeemggeggtgggmemgtmggmmtqttauGa....",
            ".........adedOmmgOgmtOgmqOmmtOgggOtqttauGa....",
            ".........adeeOOmmOOmtOOmqOOqtOOmmOOqttauGa....",
            ".........adeegqqmqmqtqmqtmqqtqmmmqttttauGa....",
            ".........adgggtqtqqttqqttmttttqqqtttttaDEFa...",
            ".........aeggmmtttqttttaaqttttqqqttttaauGa....",
            "..........agmmqtttaHttLaaHttLaqttttttaauGa....",
            "..........agmqaaqtaJJKLaaJJKLamtaaqta.auGa....",
            "...........amqa.aaaHILLaaHILLamta.aa..auGa....",
            "............aa....aJJKLaaJJKLaaa......auGa....",
            "..................aJHKLaaJHKLa........auGa....",
            ".................aliiiilliiiila.......auGa....",
            ".................allllllillllla.......auGa....",
            ".................allllllallllla.......auGa....",
            "..................aaaaaaaaaaaa.........aya....",
            "........................................a.....",
        };

        static readonly string[] BackRows =
        {
            ".....acba............aa.......................",
            ".....acba..aa......aaddaa.....................",
            ".aa.afbbbaaffa...aadeedddaa...................",
            "accaffbbba.aa...aeeegegdddda..................",
            "afjkjfbcbca....agggeedgeeddda.................",
            ".aaakfccca....agmggeedgeedddda................",
            "...akkccca....aqmmgeedgeedddda................",
            "....akcca.....amqggeedgeedddda................",
            "....akfka....amqqggeedgeeddddda...............",
            ".....ajua....atqqggeedgeeddddda...............",
            ".....akua....aqqqggeedgeeddddda...............",
            ".....ayua...aqtmqggeedgeedddddwa..............",
            ".....ayua...ameeeggeedgeeddeeewa..............",
            ".....ayua..agezdddgeedgeeddddAzwa.............",
            ".....ayua.adeeeweegeedgeededdCBza.............",
            ".....ayua.aeddeeeeemmmmmmeeddddda.............",
            "....aFEDaaeeddegegggegeedggeeeddda............",
            ".....ayuaageddeggegeggeeeggeeeddda............",
            ".....ayuagggeeggggegggeeegmmggdedda...........",
            ".....ayuamgeegmmggggmggeegmmmmggeda...........",
            ".....ayuamggemqqmgmmqqmggmttqqmtqea...........",
            ".....ayuqggegqtqqmmttqqmgtetqqtddqea..........",
            ".....ayutmgegqmtqmtgdtqqqeedttdddaa...........",
            "....ayytmggemmmgttggeetteeedeeedda............",
            "....aGytqmgmttmmgqggeeeeemedemeddda...........",
            "....aIHHqmmqttmggqmeeeeeemedemeddda...........",
            "...aIKHJHqqtttmmgqggegeeeqedemeddda...........",
            "...aLLKHIqtqttmggqmeeeeeemedemeddda...........",
            "....aLLIaaqtttmmgqggegeeeqeeemeddda...........",
            "....aGua.aqqMtmggqmeeEDEemedgmeMdda...........",
            "....aGua.amtMMMMEEgeeDNDeqMEMMMMdda...........",
            "....aGuaamqqqqggEDMMMEDEMMMDEmedddda..........",
            "....aGuaatqttmggmtggeMgDeqggeemddeda..........",
            "....aGuaaqqqtgggmtgeeEgEeqggeemdddda..........",
            "...aFEEFatqttmggmtggeMgDeqggeemddeda..........",
            "....aGuaatqqtgggmtggEggeEqggeemdddda..........",
            "....aGuaatqttgggmtggMmgeDqggeeqddeda..........",
            "....aGuaatqqtgggmtggEmgeEqgeeeqdddda..........",
            "....aGuaatqttgegmtggemgeeqggeeqddeda..........",
            "....aGuaatqtmgeemtggemgeeqgeeeggddda..........",
            "....aGuaatqtmgegmtgmemgeetggeeggdeda..........",
            "....aGuaqtqtmgggmtggemgeeqggeeggededa.........",
            "....aGuattqtmmggmtgmemgggtggeggmeedda.........",
            "....aGuattqtOgggOtmmOqmgOtmgOgmmOdeda.........",
            "....aGuattqOOmmOOtqOOqmOOtmOOmmOOeeda.........",
            "....aGuattttqmmmqtqqmtqmqtqmqmqqgeeda.........",
            "...aFEDatttttqqqttttmttqqttqqtqtgggda.........",
            "....aGuaattttqqqttttqaattttqtttmmggea.........",
            "....aGuaattttttqaLttHaaLttHatttqmmga..........",
            "....aGua.atqaatmaLKJJaaLKJJatqaaqmga..........",
            "....aGua..aa.atmaLLIHaaLLIHaaa.aqma...........",
            "....aGua......aaaLKJJaaLKJJa....aa............",
            "....aGua........aLKHJaaLKHJa..................",
            "....aGua.......aliiiilliiiila.................",
            "....aGua.......alllllilllllla.................",
            "....aGua.......alllllalllllla.................",
            "....aya.........aaaaaaaaaaaa..................",
            ".....a........................................",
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
                    char k = rows[y][x];
                    int index = Keys.IndexOf(k);
                    if (index < 0)
                        continue;
                    color.Set(x, y, Colors[index]);
                    if (Glow.IndexOf(k) >= 0)
                        glow.Set(x, y, Colors[index]);
                }
            }
            return (color, glow);
        }
    }
}
