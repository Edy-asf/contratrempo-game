"""Planta do Bosque novo vista de cima (proposta): salas, caminhos, rios, precipício, mina candidata, pontos do Méton e
do Pé-de-Musgo. Coordenadas em metros (x para leste, y para o norte, 0 na borda sul)."""
import math
import sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont

OUT = sys.argv[1]
S = 0.52                 # px por metro
MW, MH = 760, 2560       # mapa em metros
PAD_L, PAD_T, LEG = 30, 40, 420
IW, IH = int(MW * S) + PAD_L * 2 + LEG, int(MH * S) + PAD_T * 2


def P(x, y):
    return (PAD_L + x * S, PAD_T + (MH - y) * S)


def font(size, bold=False):
    try:
        return ImageFont.truetype("arialbd.ttf" if bold else "arial.ttf", size)
    except OSError:
        return ImageFont.load_default()


def catmull(points, steps=14):
    pts = [points[0]] + points + [points[-1]]
    out = []
    for i in range(1, len(pts) - 2):
        p0, p1, p2, p3 = pts[i - 1], pts[i], pts[i + 1], pts[i + 2]
        for k in range(steps):
            t = k / steps
            t2, t3 = t * t, t * t * t
            out.append(tuple(0.5 * ((2 * p1[j]) + (-p0[j] + p2[j]) * t + (2 * p0[j] - 5 * p1[j] + 4 * p2[j] - p3[j]) * t2 +
                                    (-p0[j] + 3 * p1[j] - 3 * p2[j] + p3[j]) * t3) for j in range(2)))
    out.append(points[-1])
    return out


def length(curve):
    return sum(math.dist(curve[i], curve[i + 1]) for i in range(len(curve) - 1))


img = Image.new("RGB", (IW, IH), (16, 20, 24))
d = ImageDraw.Draw(img, "RGBA")

# ---------- relevo: manchas de altura (mais claro = mais alto) ----------
rng = np.random.RandomState(4)
hm = np.zeros((MH // 10, MW // 10))
hills = [  # (x, y, raio, altura)
    (330, 60, 70, -8), (300, 250, 60, 10), (560, 950, 170, 14), (300, 1560, 150, 18), (220, 1810, 110, 22),
    (130, 1700, 90, 26), (650, 1150, 120, 16), (470, 1300, 120, -6), (350, 1990, 140, -10), (420, 2360, 120, 4),
    (600, 600, 160, 8), (90, 1100, 160, 12), (650, 1900, 180, 20), (100, 2300, 160, 16),
]
yy, xx = np.mgrid[0:hm.shape[0], 0:hm.shape[1]] * 10 + 5
for hx, hy, r, h in hills:
    hm += h * np.exp(-((xx - hx) ** 2 + (yy - hy) ** 2) / (2 * r * r))
hm += rng.rand(*hm.shape) * 1.5
for j in range(hm.shape[0]):
    for i in range(hm.shape[1]):
        v = hm[j, i]
        g = int(np.clip(34 + v * 2.2, 18, 90))
        x0, y0 = P(i * 10, (j + 1) * 10)
        d.rectangle([x0, y0, x0 + 10 * S + 1, y0 + 10 * S + 1], fill=(int(g * 0.55), g, int(g * 0.8)))
# curvas de nível
for level in range(-8, 28, 4):
    for j in range(hm.shape[0] - 1):
        for i in range(hm.shape[1] - 1):
            a, b, c = hm[j, i] >= level, hm[j, i + 1] >= level, hm[j + 1, i] >= level
            if a != b or a != c:
                x0, y0 = P(i * 10 + 5, j * 10 + 5)
                d.point((x0, y0), fill=(120, 150, 130, 90))

# floresta: pontinhos de árvore
for _ in range(9000):
    x, y = rng.rand() * MW, rng.rand() * MH
    px, py = P(x, y)
    d.point((px, py), fill=(20, 60, 44, 255))

# ---------- rios ----------
west = catmull([(110, 160), (150, 330), (170, 520), (150, 700), (165, 900), (140, 1150), (120, 1400), (150, 1650),
                (190, 1850), (300, 1975), (345, 2000)], 10)
east_canyon = catmull([(560, 260), (520, 450), (470, 640), (440, 820), (450, 1000), (470, 1170), (480, 1240)], 10)
east_after = catmull([(470, 1370), (455, 1550), (470, 1750), (420, 1920), (345, 2000)], 10)
merged = catmull([(345, 2000), (310, 2120), (285, 2260), (300, 2420), (350, 2560)], 10)
creek = catmull([(260, 760), (220, 720), (175, 700)], 8)
# precipício (cânion do Rio Leste): faixa escura em volta do rio
for c in east_canyon:
    x, y = P(*c)
    r = 22 * S
    d.ellipse([x - r, y - r, x + r, y + r], fill=(10, 8, 10, 255))
for c in east_canyon:
    x, y = P(*c)
    r = 15 * S
    d.ellipse([x - r, y - r, x + r, y + r], fill=(30, 22, 24, 255))
for curve, w in ((west, 9), (east_canyon, 6), (east_after, 10), (merged, 16), (creek, 5)):
    d.line([P(*c) for c in curve], fill=(48, 120, 160, 255), width=int(w * S * 1.6), joint="curve")
    d.line([P(*c) for c in curve], fill=(90, 170, 210, 255), width=max(1, int(w * S * 0.5)), joint="curve")
# lago (sala 4)
lx, ly = P(470, 1300)
d.ellipse([lx - 52 * S, ly - 40 * S, lx + 52 * S, ly + 40 * S], fill=(48, 120, 160, 255))
# nascentes
for sx, sy in ((110, 160), (560, 260)):
    x, y = P(sx, sy)
    d.ellipse([x - 4, y - 4, x + 4, y + 4], outline=(150, 210, 240), width=2)

# ---------- salas ----------
rooms = [
    (1, "Clareira da Queda", 380, 430, 30),
    (2, "Riacho Raso", 230, 720, 32),
    (3, "Ravina das Lajes", 560, 990, 34),
    (4, "Lago", 470, 1300, 36),
    (5, "Encosta em Terraços", 300, 1560, 34),
    (6, "Templo Engolido", 225, 1800, 36),
    (7, "Portal", 380, 2160, 34),
    (8, "Clareira de Anéis (chefe)", 400, 2380, 44),
]
R = {n: (x, y, r) for n, _, x, y, r in rooms}

# ---------- caminhos (pontos de controle; começo e fim na borda das salas) ----------
start = (330, 60)
paths = [
    ("Área inicial", [(330, 60), (300, 120), (250, 170), (275, 230), (300, 255)], (214, 170, 110)),
    ("Queda → 1", [(300, 255), (340, 300), (330, 360), (370, 400)], (214, 170, 110)),
    ("1 → 2", [(360, 455), (300, 500), (205, 540), (185, 620), (215, 690)], (214, 170, 110)),
    ("2 → 3", [(258, 735), (330, 760), (380, 830), (430, 880), (480, 905), (535, 960)], (214, 170, 110)),
    ("3 → 4", [(575, 1022), (600, 1090), (570, 1160), (530, 1210), (500, 1264)], (214, 170, 110)),
    ("4 → 5", [(434, 1320), (400, 1360), (360, 1350), (380, 1400), (330, 1420), (350, 1470), (305, 1525)],
     (214, 170, 110)),
    ("5 → 6", [(285, 1592), (240, 1630), (170, 1650), (150, 1700), (185, 1740), (215, 1764)], (214, 170, 110)),
    ("6 → 7", [(250, 1828), (300, 1880), (330, 1950), (345, 2000), (360, 2060), (375, 2126)], (214, 170, 110)),
    ("7 → 8", [(380, 2194), (395, 2260), (400, 2336)], (214, 170, 110)),
    ("Saída → desfiladeiro", [(400, 2424), (390, 2490), (380, 2560)], (160, 130, 90)),
]
lengths = {}
for name, ctrl, col in paths:
    curve = catmull(ctrl, 12)
    lengths[name] = length(curve)
    d.line([P(*c) for c in curve], fill=(30, 22, 16, 255), width=int(9 * S) + 4, joint="curve")
    d.line([P(*c) for c in curve], fill=col + (255,), width=int(9 * S), joint="curve")

# ponte de pedra sobre o precipício e ponte da confluência
for bx, by, ang, ln in ((440, 875, 25, 46), (345, 2000, 70, 40)):
    a = math.radians(ang)
    ux, uy = math.cos(a), math.sin(a)
    p0, p1 = P(bx - ux * ln / 2, by - uy * ln / 2), P(bx + ux * ln / 2, by + uy * ln / 2)
    d.line([p0, p1], fill=(20, 18, 20), width=int(12 * S) + 4)
    d.line([p0, p1], fill=(170, 170, 180), width=int(12 * S))

for n, name, x, y, r in rooms:
    cx, cy = P(x, y)
    rr = r * S
    d.ellipse([cx - rr, cy - rr, cx + rr, cy + rr], fill=(150, 60, 50, 230) if n == 8 else (70, 90, 140, 230),
              outline=(230, 230, 240), width=2)
    tw = d.textlength(str(n), font=font(18, True))
    d.text((cx - tw / 2, cy - 11), str(n), fill=(255, 255, 255), font=font(18, True))
    d.text((cx + rr + 6, cy - 8), name, fill=(235, 235, 235), font=font(13, True))

# cápsula e cratera
cx, cy = P(*start)
d.ellipse([cx - 26 * S, cy - 22 * S, cx + 26 * S, cy + 22 * S], fill=(40, 32, 28), outline=(200, 140, 60), width=2)
d.text((cx + 18, cy - 4), "Cápsula (início)", fill=(255, 200, 120), font=font(13, True))
# rastro da queda (árvores quebradas)
for k in range(8):
    tx, ty = P(330 + 18 * (k + 1), 60 - 9 * (k + 1))
    d.line([(tx - 4, ty - 2), (tx + 4, ty + 2)], fill=(200, 140, 60), width=2)

# marcadores
def marker(x, y, color, label, shape="circle"):
    px, py = P(x, y)
    if shape == "diamond":
        d.polygon([(px, py - 8), (px + 8, py), (px, py + 8), (px - 8, py)], fill=color, outline=(0, 0, 0))
    elif shape == "square":
        d.rectangle([px - 7, py - 7, px + 7, py + 7], fill=color, outline=(0, 0, 0))
    else:
        d.ellipse([px - 7, py - 7, px + 7, py + 7], fill=color, outline=(0, 0, 0))
    if label:
        d.text((px + 10, py - 7), label, fill=color, font=font(12, True))


marker(300, 255, (240, 240, 120), "Mirante", "diamond")
marker(560, 1060, (120, 230, 160), "Méton", "circle")
marker(258, 1870, (120, 230, 160), "Méton", "circle")
marker(515, 860, (230, 80, 80), "Pé-de-Musgo observa", "diamond")
marker(410, 1440, (230, 80, 80), "passos na mata", "diamond")
marker(370, 2230, (230, 80, 80), "marcas de garra", "diamond")
# mina: dois candidatos com o desvio tracejado
for (x0, y0), (mx, my), label in (((590, 1120), (690, 1150), "Mina (candidato A)"),
                                  ((165, 1660), (85, 1700), "Mina (B)")):
    a, b = P(x0, y0), P(mx, my)
    for t in range(0, 10, 2):
        u0, u1 = t / 10, (t + 1) / 10
        d.line([(a[0] + (b[0] - a[0]) * u0, a[1] + (b[1] - a[1]) * u0),
                (a[0] + (b[0] - a[0]) * u1, a[1] + (b[1] - a[1]) * u1)], fill=(240, 180, 90), width=3)
    marker(mx, my, (240, 180, 90), None, "square")
    tx = b[0] + 10
    d.text((tx, b[1] - 7), label, fill=(240, 180, 90), font=font(12, True))

# rótulos dos rios e do precipício
for (x, y), text in (((105, 980), "Rio Oeste"), ((455, 640), "Precipício"), ((470, 1620), "Rio Leste"),
                     ((372, 1990), "Confluência"), ((220, 2300), "o rio segue para o mar")):
    d.text(P(x, y), text, fill=(150, 210, 240), font=font(12, True))
d.text(P(250, 2545), "↑ desfiladeiro e Arquipélago", fill=(220, 220, 220), font=font(13, True))

# ---------- legenda ----------
lx = PAD_L * 2 + MW * S + 10
d.text((lx, 30), "BOSQUE — planta proposta", fill=(255, 255, 255), font=font(22, True))
d.text((lx, 62), "vista de cima, norte para cima", fill=(190, 190, 190), font=font(13))
y = 100
d.text((lx, y), "Caminhos (comprimento aproximado)", fill=(230, 230, 230), font=font(15, True))
y += 26
total = 0
for name, _, _ in paths:
    ln = lengths[name]
    total += ln
    d.text((lx, y), f"{name}", fill=(214, 170, 110), font=font(13))
    d.text((lx + 190, y), f"{ln:4.0f} m   ~{ln / 7:2.0f} s andando", fill=(220, 220, 220), font=font(13))
    y += 20
d.text((lx, y + 4), f"Total: {total:.0f} m", fill=(255, 255, 255), font=font(14, True))
y += 40
items = [
    ((70, 90, 140), "Sala de combate (número = ordem)", "circle"),
    ((150, 60, 50), "Sala do chefe", "circle"),
    ((214, 170, 110), "Caminho (6 m de largura)", "line"),
    ((48, 120, 160), "Rios (os dois correm para o norte)", "line"),
    ((30, 22, 24), "Precipício (cânion do Rio Leste)", "line"),
    ((170, 170, 180), "Ponte de pedra", "line"),
    ((240, 180, 90), "Desvio e portão da mina (2 candidatos)", "square"),
    ((120, 230, 160), "Méton (depois das salas 3 e 6)", "circle"),
    ((230, 80, 80), "Pé-de-Musgo rondando (acontecimentos)", "diamond"),
    ((240, 240, 120), "Mirante (vista da floresta e das ruínas)", "diamond"),
]
for col, text, shape in items:
    if shape == "line":
        d.line([(lx, y + 8), (lx + 26, y + 8)], fill=col, width=7)
    elif shape == "square":
        d.rectangle([lx + 6, y + 1, lx + 20, y + 15], fill=col)
    elif shape == "diamond":
        d.polygon([(lx + 13, y), (lx + 21, y + 8), (lx + 13, y + 16), (lx + 5, y + 8)], fill=col)
    else:
        d.ellipse([lx + 5, y, lx + 21, y + 16], fill=col)
    d.text((lx + 36, y), text, fill=(225, 225, 225), font=font(13))
    y += 24
y += 10
d.text((lx, y), "Relevo: mais claro = mais alto", fill=(225, 225, 225), font=font(13))
y += 30
notes = [
    "Alturas pensadas (aprox.):",
    "· cratera da queda: -8 m; mirante: +10 m",
    "· planalto da sala 3: +14 m; cânion: -20 m",
    "· lago (4): -6 m; encosta (5): +18 m",
    "· templo (6): +22 m; confluência: -10 m",
    "· clareira do chefe (8): +4 m",
    "",
    "Sequência dos caminhos:",
    "· Área inicial: cratera, rastro da queda,",
    "  subida até o mirante",
    "· 1→2: desce ao Rio Oeste e segue a margem",
    "· 2→3: sobe ao planalto e cruza o precipício",
    "  pela ponte de pedra (Rio Leste lá embaixo)",
    "· 3→4: passagem estreita entre rochas, desce",
    "  ao lago",
    "· 4→5: subida em zigue-zague pelo barranco",
    "· 5→6: paredão com ruínas e escadaria",
    "· 6→7: desce à confluência e cruza a ponte",
    "· 7→8: avenida de colunas caídas",
]
for line in notes:
    d.text((lx, y), line, fill=(205, 205, 205), font=font(13, line.endswith(":")))
    y += 19

# escala
sx, sy = PAD_L + 10, IH - 22
d.line([(sx, sy), (sx + 200 * S, sy)], fill=(255, 255, 255), width=3)
d.text((sx + 200 * S + 6, sy - 8), "200 m", fill=(255, 255, 255), font=font(12))
img.save(OUT)
print({k: round(v) for k, v in lengths.items()}, round(total))
