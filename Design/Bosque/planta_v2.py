"""Planta v2 do Bosque (etapa 4): caminhos curtos (120 a 200 m entre as salas), cada um com um momento. A área inicial
(platô, cratera, escadaria, ruínas do vale, sala 1) fica como está. Metros da planta: x para leste, y para o norte, 0 no
começo da planta (40 m ao norte da borda sul do mapa). Uso: py planta_v2.py <saída.png>"""
import math
import sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont

OUT = sys.argv[1]
S = 0.62
MW, MH = 760, 1840
PAD_L, PAD_T, LEG = 30, 40, 470
IW, IH = int(MW * S) + PAD_L * 2 + LEG, int(MH * S) + PAD_T * 2


def P(x, y):
    return (PAD_L + x * S, PAD_T + (MH - 40 - y) * S)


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

# ---------- relevo ----------
rng = np.random.RandomState(7)
hm = np.zeros((MH // 10, MW // 10))
hills = [  # (x, y, raio, altura)
    (560, 820, 120, 12), (420, 790, 70, 10), (640, 980, 110, 16), (470, 1140, 90, 14), (580, 1320, 110, 20),
    (120, 1000, 150, 12), (160, 1500, 120, 14), (430, 1470, 80, 6), (640, 1600, 140, 18), (520, 960, 60, -6),
]
yy, xx = np.mgrid[0:hm.shape[0], 0:hm.shape[1]] * 10 + 5
yy = yy - 40
for hx, hy, r, h in hills:
    hm += h * np.exp(-((xx - hx) ** 2 + (yy - hy) ** 2) / (2 * r * r))
hm += np.where(yy < 195 + 8 * np.sin(xx / 40.0), 38.0, 0.0)          # platô da queda
hm += rng.rand(*hm.shape) * 1.5
for j in range(hm.shape[0]):
    for i in range(hm.shape[1]):
        g = int(np.clip(30 + hm[j, i] * 1.6, 18, 110))
        x0, y0 = P(i * 10, (j + 1) * 10 - 40)
        d.rectangle([x0, y0, x0 + 10 * S + 1, y0 + 10 * S + 1], fill=(int(g * 0.55), g, int(g * 0.8)))
for _ in range(9000):
    x, y = rng.rand() * MW, rng.rand() * MH - 40
    d.point(P(x, y), fill=(20, 60, 44, 255))

# penhasco
cliff = [(0, 172), (150, 175), (210, 192), (262, 200), (300, 202), (340, 198), (380, 205), (430, 196), (480, 185),
         (760, 170)]
d.line([P(*c) for c in cliff], fill=(10, 8, 8), width=9)
d.line([P(*c) for c in cliff], fill=(120, 90, 70), width=3)

# ---------- rios (os dois correm para o norte e se encontram antes do chefe) ----------
west = catmull([(262, 218), (250, 300), (222, 420), (180, 500), (150, 620), (140, 780), (150, 960), (170, 1150),
                (210, 1330), (270, 1460), (300, 1520)], 10)
creek = catmull([(262, 640), (215, 625), (160, 615)], 8)
east_canyon = catmull([(650, 560), (560, 600), (440, 640), (345, 700), (325, 800), (320, 900)], 10)
east_after = catmull([(320, 900), (322, 1050), (318, 1200), (312, 1350), (300, 1520)], 10)
merged = catmull([(300, 1520), (285, 1620), (265, 1720), (255, 1800)], 10)
plateau = catmull([(205, 70), (225, 105), (240, 150), (255, 182), (261, 198)], 8)
for c in east_canyon:
    x, y = P(*c)
    for r, col in ((24, (8, 6, 8, 255)), (16, (30, 22, 24, 255))):
        d.ellipse([x - r * S, y - r * S, x + r * S, y + r * S], fill=col)
for curve, w in ((west, 9), (creek, 5), (east_canyon, 6), (east_after, 9), (merged, 15), (plateau, 5)):
    d.line([P(*c) for c in curve], fill=(48, 120, 160, 255), width=int(w * S * 1.6), joint="curve")
    d.line([P(*c) for c in curve], fill=(90, 170, 210, 255), width=max(1, int(w * S * 0.5)), joint="curve")
lx, ly = P(560, 960)
d.ellipse([lx - 52 * S, ly - 40 * S, lx + 52 * S, ly + 40 * S], fill=(48, 120, 160, 255))   # lago da sala 4
x, y = P(261, 205)
d.ellipse([x - 5, y - 5, x + 5, y + 5], outline=(150, 210, 240), width=2)                   # cachoeira

# ---------- salas ----------
rooms = [
    (1, "Clareira da Queda", 380, 430, 28),
    (2, "Riacho Raso", 235, 605, 32),
    (3, "Ravina das Lajes", 430, 790, 34),
    (4, "Lago", 560, 960, 36),
    (5, "Encosta em Terraços", 460, 1140, 34),
    (6, "Templo Engolido", 570, 1310, 36),
    (7, "Portal", 430, 1470, 34),
    (8, "Clareira de Anéis (chefe)", 420, 1680, 44),
]
R = {n: (x, y, r) for n, _, x, y, r in rooms}


def edge(n, toward):
    x, y, r = R[n]
    tx, ty = toward
    a = math.atan2(ty - y, tx - x)
    return (x + math.cos(a) * r, y + math.sin(a) * r)


# caminhos: (nome, pontos do meio, sala de saída, sala de chegada, momento)
paths = [
    ("Área inicial", [(331, 109), (326, 142), (312, 176), (317, 195)], None, None, "cratera e escadaria (feito)"),
    ("Queda → 1", [(318, 212), (333, 244), (356, 288), (366, 340)], None, 1, "ruínas do vale e acampamento (feito)"),
    ("1 → 2", [(330, 480), (270, 520), (215, 570)], 1, 2, "Margem do Rio Oeste"),
    ("2 → 3", [(280, 660), (335, 705), (390, 740)], 2, 3, "Precipício e ponte de pedra"),
    ("3 → 4", [(480, 840), (520, 880)], 3, 4, "Desvio da mina (A)"),
    ("4 → 5", [(540, 1030), (500, 1080)], 4, 5, "Aqueduto partido por cima"),
    ("5 → 6", [(500, 1200), (540, 1250)], 5, 6, "Escadaria engolida pela mata"),
    ("6 → 7", [(530, 1380), (470, 1420)], 6, 7, "Mirante da confluência"),
    ("7 → 8", [(425, 1545), (418, 1600)], 7, 8, "Trilha das garras"),
    ("Saída", [(420, 1760), (410, 1810)], 8, None, "desfiladeiro da Via"),
]
lengths = {}
for name, middle, a, b, _ in paths:
    ctrl = list(middle)
    if a:
        ctrl.insert(0, edge(a, middle[0]))
    if b:
        ctrl.append(edge(b, middle[-1]))
    curve = catmull(ctrl, 12)
    lengths[name] = length(curve)
    d.line([P(*c) for c in curve], fill=(30, 22, 16, 255), width=int(7 * S) + 4, joint="curve")
    d.line([P(*c) for c in curve], fill=(214, 170, 110, 255), width=int(7 * S), joint="curve")

# pontes e vau
for bx, by, ang, ln, col in ((338, 708, 40, 44, (170, 170, 180)),):
    a = math.radians(ang)
    ux, uy = math.cos(a), math.sin(a)
    p0, p1 = P(bx - ux * ln / 2, by - uy * ln / 2), P(bx + ux * ln / 2, by + uy * ln / 2)
    d.line([p0, p1], fill=(20, 18, 20), width=int(10 * S) + 4)
    d.line([p0, p1], fill=col, width=int(10 * S))

for n, name, x, y, r in rooms:
    cx, cy = P(x, y)
    rr = r * S
    d.ellipse([cx - rr, cy - rr, cx + rr, cy + rr], fill=(150, 60, 50, 230) if n == 8 else (70, 90, 140, 230),
              outline=(230, 230, 240), width=2)
    tw = d.textlength(str(n), font=font(18, True))
    d.text((cx - tw / 2, cy - 11), str(n), fill=(255, 255, 255), font=font(18, True))
    d.text((cx + rr + 6, cy - 8), name, fill=(235, 235, 235), font=font(13, True))

cx, cy = P(331, 95)
d.ellipse([cx - 12 * S, cy - 12 * S, cx + 12 * S, cy + 12 * S], fill=(40, 32, 28), outline=(200, 140, 60), width=2)
d.text((cx + 12, cy - 6), "Cratera (início)", fill=(255, 200, 120), font=font(12, True))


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


def dashed(a, b, color):
    pa, pb = P(*a), P(*b)
    for t in range(0, 10, 2):
        u0, u1 = t / 10, (t + 1) / 10
        d.line([(pa[0] + (pb[0] - pa[0]) * u0, pa[1] + (pb[1] - pa[1]) * u0),
                (pa[0] + (pb[0] - pa[0]) * u1, pa[1] + (pb[1] - pa[1]) * u1)], fill=color, width=3)


# mina: dois candidatos
dashed((500, 860), (650, 815), (240, 180, 90))
marker(650, 815, (240, 180, 90), "Mina A (encosta leste)", "square")
dashed((360, 712), (370, 650), (240, 180, 90))
marker(372, 645, (240, 180, 90), "Mina B (parede do precipício)", "square")

marker(245, 560, (230, 80, 80), "silhueta na outra margem", "diamond")
marker(520, 1060, (230, 80, 80), "pegadas e rosnado", "diamond")
marker(422, 1570, (230, 80, 80), "marcas de garra", "diamond")
marker(455, 868, (120, 230, 160), "Méton (depois da 3)", "circle")
marker(530, 1375, (120, 230, 160), "Méton (depois da 6)", "circle")
marker(505, 1410, (240, 240, 120), None, "diamond")

for (x, y), text in (((100, 860), "Rio Oeste"), ((560, 640), "Precipício"), ((330, 1150), "Rio Leste"),
                     ((180, 1540), "Confluência"), ((150, 1790), "o rio segue para o norte")):
    d.text(P(x, y), text, fill=(150, 210, 240), font=font(12, True))
d.text(P(330, 1820), "↑ desfiladeiro e Arquipélago", fill=(220, 220, 220), font=font(13, True))
d.text(P(380, 150), "platô (+38 m)", fill=(220, 210, 180), font=font(12, True))

# ---------- legenda ----------
lx = PAD_L * 2 + MW * S + 10
d.text((lx, 30), "BOSQUE — planta v2 (proposta)", fill=(255, 255, 255), font=font(22, True))
d.text((lx, 62), "vista de cima, norte para cima", fill=(190, 190, 190), font=font(13))
y = 100
d.text((lx, y), "Caminhos e o momento de cada um", fill=(230, 230, 230), font=font(15, True))
y += 26
for name, _, _, _, moment in paths:
    ln = lengths[name]
    d.text((lx, y), name, fill=(214, 170, 110), font=font(13, True))
    d.text((lx + 105, y), f"{ln:4.0f} m", fill=(220, 220, 220), font=font(13))
    d.text((lx + 165, y), moment, fill=(205, 205, 205), font=font(13))
    y += 20
y += 20
items = [
    ((70, 90, 140), "Sala de combate", "circle"),
    ((150, 60, 50), "Sala do chefe", "circle"),
    ((214, 170, 110), "Caminho (6 m)", "line"),
    ((48, 120, 160), "Rios (os dois para o norte)", "line"),
    ((170, 170, 180), "Ponte de pedra antiga", "line"),
    ((240, 180, 90), "Portão da mina (2 candidatos)", "square"),
    ((120, 230, 160), "Méton", "circle"),
    ((230, 80, 80), "Pé-de-Musgo rondando", "diamond"),
    ((240, 240, 120), "Mirante", "diamond"),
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
y += 14
notes = [
    "O que muda:",
    "· o mapa encolhe de 2,6 km para ~1,8 km de fundo",
    "· salas 3 a 8 ficam do lado leste do Rio Leste;",
    "  atravessa-se o precipício uma vez só (2 → 3)",
    "· o relevo e as portas de cada sala continuam",
    "  os de hoje; só a posição muda",
    "",
    "Momentos:",
    "· 1→2 desce à beira do Rio Oeste (pedras,",
    "  troncos na água); uma silhueta enorme some",
    "  na outra margem",
    "· 2→3 ponte de pedra com estátuas partidas,",
    "  o Rio Leste 20 m lá embaixo",
    "· 3→4 bifurcação: trilha para a mina (A)",
    "· 4→5 aqueduto de Kairós partido passando por",
    "  cima do caminho; pegadas enormes",
    "· 5→6 escadaria antiga tomada pela mata",
    "  subindo ao templo",
    "· 6→7 mirante: os dois rios se encontrando",
    "· 7→8 árvores arranhadas, ossos, silêncio",
]
for line in notes:
    d.text((lx, y), line, fill=(205, 205, 205), font=font(13, line.endswith(":")))
    y += 19

sx, sy = PAD_L + 10, IH - 22
d.line([(sx, sy), (sx + 200 * S, sy)], fill=(255, 255, 255), width=3)
d.text((sx + 200 * S + 6, sy - 8), "200 m", fill=(255, 255, 255), font=font(12))
img.save(OUT)
print(ascii({k: round(v) for k, v in lengths.items()}))
