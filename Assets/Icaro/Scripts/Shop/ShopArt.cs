using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using static Icaro.PixelCanvas;

namespace Icaro
{
    // Artes em pixel da loja do Méton, feitas em código: o cristal de Cronita, os ícones dos serviços (Reparo de Casco,
    // Ficha de Rerrolagem, tradutor), o retrato do Méton (a folha do NpcArt, com as partes acesas numa camada à parte,
    // para piscarem) e a miniatura de cada arma (o quadro parado do WeaponSpritePainter, recortado; pintado numa thread
    // para não travar a abertura). Os sprites ficam guardados; no Play sem recarregar o domínio as texturas somem e são
    // refeitas.
    public static class ShopArt
    {
        static Sprite s_Cronita, s_Heal, s_Reroll, s_Translator, s_Meton, s_MetonGlow;
        static readonly Dictionary<string, Sprite> s_Weapons = new Dictionary<string, Sprite>();
        static readonly ConcurrentDictionary<string, PixelCanvas> s_Painted = new ConcurrentDictionary<string, PixelCanvas>();
        static readonly HashSet<string> s_Painting = new HashSet<string>();

        public const float PortraitScale = 9f;

        // Cristal de Cronita (10 x 14)
        public static Sprite Cronita => s_Cronita ? s_Cronita : s_Cronita = Make(PaintCronita(), "Loja_Cronita");

        public static Sprite ServiceIcon(ShopOffer.OfferKind kind) => kind switch
        {
            ShopOffer.OfferKind.Heal => s_Heal ? s_Heal : s_Heal = Make(PaintHeal(), "Loja_Reparo"),
            ShopOffer.OfferKind.Translator => s_Translator ? s_Translator : s_Translator = Make(PaintTranslator(), "Loja_Tradutor"),
            _ => s_Reroll ? s_Reroll : s_Reroll = Make(PaintReroll(), "Loja_Ficha"),
        };

        // Corpo do Méton (32 x 44, pivô no pé) e a camada só com as partes acesas
        public static Sprite Meton
        {
            get
            {
                if (!s_Meton || !s_MetonGlow)
                    BuildMeton();
                return s_Meton;
            }
        }

        public static Sprite MetonGlow
        {
            get
            {
                if (!s_Meton || !s_MetonGlow)
                    BuildMeton();
                return s_MetonGlow;
            }
        }

        static void BuildMeton()
        {
            (PixelCanvas color, PixelCanvas glow) = NpcArt.Paint("Meton");
            // Só o que acende de verdade (o resto da folha de brilho é escuro)
            var lit = new PixelCanvas(glow.Width, glow.Height);
            for (int i = 0; i < glow.Pixels.Length; i++)
            {
                Px p = glow.Pixels[i];
                int bright = System.Math.Max(p.R, System.Math.Max(p.G, p.B));
                if (p.A > 0 && bright > 140)
                    lit.Pixels[i] = p;
            }

            s_Meton = Make(color, "Loja_Meton", new Vector2(0.5f, 0f));
            s_MetonGlow = Make(lit, "Loja_Meton_Brilho", new Vector2(0.5f, 0f));
        }

        // Miniatura da arma; null enquanto a pintura não terminou (quem pede tenta de novo no próximo quadro)
        public static Sprite WeaponThumb(WeaponDefinition weapon)
        {
            if (!weapon)
                return null;
            string key = weapon.name.StartsWith("Arma_") ? weapon.name.Substring(5) : weapon.name;
            if (s_Weapons.TryGetValue(key, out Sprite sprite) && sprite)
                return sprite;

            if (s_Painted.TryRemove(key, out PixelCanvas canvas))
            {
                s_Painting.Remove(key);
                sprite = canvas != null ? Make(canvas, "Loja_Arma_" + key) : null;
                s_Weapons[key] = sprite;
                return sprite;
            }

            if (s_Painting.Add(key))
                Task.Run(() => s_Painted[key] = Crop(WeaponSpritePainter.Paint(key, WeaponSpritePainter.IdlePose())));
            return null;
        }

        // A arma inteira para a miniatura sem saber se ela existe: o desenho em código não tem quem não está na lista
        public static bool HasWeaponArt(WeaponDefinition weapon)
        {
            if (!weapon)
                return false;
            string key = weapon.name.StartsWith("Arma_") ? weapon.name.Substring(5) : weapon.name;
            return System.Array.IndexOf(WeaponSpritePainter.Keys, key) >= 0;
        }

        // Recorta a parte opaca (a arma e a mão; o braço sai pela borda de baixo à direita)
        static PixelCanvas Crop(PixelCanvas source)
        {
            if (source == null)
                return null;
            int minX = source.Width, minY = source.Height, maxX = -1, maxY = -1;
            for (int y = 0; y < source.Height; y++)
            for (int x = 0; x < source.Width; x++)
            {
                if (source.Pixels[y * source.Width + x].A < 20)
                    continue;
                minX = System.Math.Min(minX, x);
                maxX = System.Math.Max(maxX, x);
                minY = System.Math.Min(minY, y);
                maxY = System.Math.Max(maxY, y);
            }

            if (maxX < 0)
                return null;
            var crop = new PixelCanvas(maxX - minX + 1, maxY - minY + 1);
            for (int y = 0; y < crop.Height; y++)
            for (int x = 0; x < crop.Width; x++)
                crop.Pixels[y * crop.Width + x] = source.Pixels[(y + minY) * source.Width + x + minX];
            return crop;
        }

        static Sprite Make(PixelCanvas canvas, string name, Vector2? pivot = null)
        {
            Texture2D texture = ItemArt.ToTexture(canvas, name);
            return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), pivot ?? new Vector2(0.5f, 0.5f),
                16f);
        }

        // ---------- desenhos ----------

        static readonly Px k_Outline = new Px(10, 12, 20);

        static PixelCanvas PaintCronita()
        {
            var c = new PixelCanvas(10, 14);
            c.Fill(Poly(0f, 5f, 0.5f, 9.5f, 5f, 5f, 13.5f, 0.5f, 5f), PixelRamps.Cyan, 0.05f);
            // faceta clara à esquerda e brilho
            c.FillFlat(Poly(0f, 5f, 1.5f, 5f, 12f, 2f, 5f), new Px(150, 240, 248));
            c.Set(3, 4, new Px(235, 255, 255));
            c.Set(4, 3, new Px(235, 255, 255));
            c.Outline(k_Outline);
            return c;
        }

        // Placa de casco com uma chave por cima e uma cruz de reparo acesa
        static PixelCanvas PaintHeal()
        {
            var c = new PixelCanvas(24, 24);
            c.Fill(Plate(3f, 4f, 18f, 17f, 2f, 3f), PixelRamps.Steel, 0.05f);
            foreach ((int x, int y) in new[] { (5, 6), (18, 6), (5, 18), (18, 18) })
                c.Set(x, y, new Px(40, 48, 62));
            // fenda na placa
            c.Line(8, 9, 11, 13, new Px(30, 36, 48));
            c.Line(11, 13, 9, 17, new Px(30, 36, 48));
            // cruz verde-ciano
            c.Fill(Plate(12f, 8f, 4f, 11f, 0.6f), PixelRamps.Bio, 0.1f);
            c.Fill(Plate(8.5f, 11.5f, 11f, 4f, 0.6f), PixelRamps.Bio, 0.1f);
            c.Set(13, 9, new Px(220, 255, 210));
            c.Outline(k_Outline);
            return c;
        }

        // Ficha âmbar com duas setas girando
        static PixelCanvas PaintReroll()
        {
            var c = new PixelCanvas(24, 24);
            c.Fill(Circle(12f, 12f, 10f), PixelRamps.Amber, 0f);
            c.FillFlat(Ring(12f, 12f, 10f, 8.6f), new Px(143, 74, 12));
            c.FillFlat(Ring(12f, 12f, 6.4f, 4.4f, 20f, 160f), new Px(255, 246, 214));
            c.FillFlat(Ring(12f, 12f, 6.4f, 4.4f, 200f, 340f), new Px(255, 246, 214));
            // pontas das setas
            c.FillFlat(Poly(0f, 15.5f, 14.5f, 19.5f, 12.5f, 16.5f, 18f), new Px(255, 246, 214));
            c.FillFlat(Poly(0f, 8.5f, 9.5f, 4.5f, 11.5f, 7.5f, 6f), new Px(255, 246, 214));
            c.Outline(k_Outline);
            return c;
        }

        // Fone do tradutor: concha de metal com a tela lilás mostrando um hieróglifo e uma antena acesa
        static PixelCanvas PaintTranslator()
        {
            var c = new PixelCanvas(24, 24);
            c.Stroke(16f, 7f, 20f, 2.5f, 1.2f, new Px(90, 100, 120));
            c.Set(20, 2, new Px(130, 245, 255));
            c.Set(20, 3, new Px(130, 245, 255));
            c.Fill(Ellipse(11.5f, 13f, 8.5f, 9f), PixelRamps.Silver, 0f);
            c.Fill(Ellipse(11.5f, 13f, 5.5f, 6f), PixelRamps.Purple, 0.1f);
            Px glyph = new Px(240, 220, 255);
            c.Line(9, 10, 14, 10, glyph);
            c.Line(11, 10, 11, 16, glyph);
            c.Line(9, 16, 14, 13, glyph);
            c.Set(14, 16, glyph);
            c.Outline(k_Outline);
            return c;
        }
    }
}
