"""Corte da planta v3 do Bosque (proposta de 2026-11-21): tudo até a sala 7 sobe ~100 m, a sala 7 fica na beira de um
paredão, o elevador de carga desce até o chão de baixo e uma trilha leva à Clareira de Anéis (chefe). Eixo x = metros ao
longo do caminho (sul -> norte, da planta v2), y = altura. Uso: py corte_v3.py <saída.png>"""
import sys
from PIL import Image, ImageDraw, ImageFont
OUT = sys.argv[1]
W, H = 1700, 760
X0, Y0, SX, SY = 70, 640, 0.86, 3.4          # metros -> pixels


def P(x, y):
    return (X0 + x * SX, Y0 - y * SY)


def font(s, b=False):
    try:
        return ImageFont.truetype("arialbd.ttf" if b else "arial.ttf", s)
    except OSError:
        return ImageFont.load_default()


img = Image.new("RGB", (W, H), (16, 20, 24))
d = ImageDraw.Draw(img, "RGBA")
# perfil (y da planta v2, altura nova): platô, escadaria, vale, salas 1..7 + 100 m, paredão, chão de baixo, chefe, Via
prof = [(0, 138), (180, 138), (205, 100), (430, 102), (605, 104), (790, 106), (960, 104), (1140, 110), (1310, 108),
        (1470, 104), (1525, 102), (1532, 4), (1545, 0), (1680, 0), (1800, 0)]
d.polygon([P(*p) for p in prof] + [P(1800, -12), P(0, -12)], fill=(46, 60, 44))
d.line([P(*p) for p in prof], fill=(120, 160, 110), width=3)
# paredão em rocha
d.polygon([P(1525, 102), P(1532, 4), P(1545, 0), P(1545, -12), P(1520, -12), P(1518, 100)], fill=(90, 70, 70))
# rio caindo (cachoeira) ao lado do elevador
d.line([P(1522, 102), P(1530, 2)], fill=(90, 170, 210), width=6)
# elevador: castelo no alto, cabos, plataforma
d.rectangle([P(1488, 128), P(1520, 104)], outline=(220, 190, 120), width=3)
d.line([P(1514, 128), P(1514, 0)], fill=(200, 200, 200), width=1)
d.line([P(1508, 128), P(1508, 0)], fill=(200, 200, 200), width=1)
d.rectangle([P(1500, 52), P(1520, 49)], fill=(220, 190, 120))
d.line([P(1540, 50), P(1523, 50)], fill=(255, 255, 255), width=1)
d.text(P(1545, 58), "a plataforma sobe\ndurante a música", font=font(14), fill=(230, 230, 230))
# salas
rooms = [(430, 102, "1"), (605, 104, "2"), (790, 106, "3"), (960, 104, "4"), (1140, 110, "5 Pedreira"),
         (1310, 108, "6 Templo"), (1470, 104, "7 Elevador"), (1680, 0, "8 Clareira de Anéis")]
for x, y, n in rooms:
    cx, cy = P(x, y)
    d.ellipse([cx - 7, cy - 7, cx + 7, cy + 7], fill=(230, 120, 80))
    d.text((cx - 20, cy - 34), n, font=font(16, True), fill=(255, 210, 170))
d.text(P(5, 160), "platô da queda (~138 m)", font=font(15), fill=(220, 220, 220))
d.text(P(250, 128), "vale e salas 1 a 7: tudo ~100 m mais alto, sem mudar o desenho", font=font(15), fill=(220, 220, 220))
d.text(P(1550, 30), "trilha até o chefe", font=font(15), fill=(220, 220, 220))
d.text(P(1700, 22), "→ desfiladeiro\nda Via (0 m)", font=font(14), fill=(220, 220, 220))
d.text(P(1398, 150), "paredão de ~100 m\nrio cai em cachoeira", font=font(14), fill=(170, 210, 240))
for h in (0, 50, 100, 138):
    d.line([P(-10, h), P(0, h)], fill=(160, 160, 160)); d.text((8, P(0, h)[1] - 8), f"{h}", font=font(12), fill=(160, 160, 160))
d.text((20, 15), "Bosque, planta v3 (proposta): corte do caminho de sul a norte (escala vertical exagerada ~4x)",
       font=font(20, True), fill=(240, 240, 240))
img.save(OUT)
