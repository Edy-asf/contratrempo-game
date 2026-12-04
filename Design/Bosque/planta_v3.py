"""Planta v3 do Bosque (2026-11-21): tudo até a sala 7 fica no alto e, ao norte dela, o chão cai ~100 m (paredão) até
o chão de baixo, com a trilha do pé do elevador de carga até a Clareira de Anéis (sala 8, 120 m mais ao norte) e a saída
para a Via. O mapa cresce 150 m para o norte. Relevo pela mesma conta do BosqueBuilder (RawTerrain, HighSigned,
LowMask), com um ruído parecido no lugar do Mathf.PerlinNoise. Metros da planta: x para leste, y para o norte.
Uso: py planta_v3.py <saída.png>"""
import math
import sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont

OUT = sys.argv[1]
S = 0.5
MW, MH = 760, 2010          # mundo: 380 x 1005 células de 2 m
SOUTH = 40.0                # a planta começa 40 m ao norte da borda sul
PAD_L, PAD_T, LEG = 30, 40, 430
IW, IH = int(MW * S) + PAD_L * 2 + LEG, int(MH * S) + PAD_T * 2
DROP = 100.0


def P(x, y):
    """Planta (x, y) -> pixel."""
    return (PAD_L + x * S, PAD_T + (MH - SOUTH - y) * S)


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


def noise(x, y, seed):
    """Ruído suave 0..1 (substituto do Mathf.PerlinNoise)."""
    return 0.5 + 0.25 * (np.sin(x * 1.7 + seed) * np.cos(y * 1.3 - seed * 0.7) +
                         np.sin(x * 0.9 - y * 1.1 + seed * 1.9))


HIGH = [(-300, 1520), (120, 1545), (230, 1556), (300, 1560), (355, 1543), (400, 1520), (430, 1513), (465, 1516),
        (530, 1530), (640, 1548), (1100, 1560)]
CLIFF = [(-300, 150), (150, 175), (210, 192), (262, 200), (300, 202), (340, 198), (380, 205), (430, 196), (480, 185),
         (1100, 165)]


def signed(line, px, py):
    best = np.full(px.shape, 1e18)
    sign = np.ones(px.shape)
    for (ax, ay), (bx, by) in zip(line, line[1:]):
        t = np.clip(((px - ax) * (bx - ax) + (py - ay) * (by - ay)) / ((bx - ax) ** 2 + (by - ay) ** 2), 0, 1)
        dd = (px - (ax + t * (bx - ax))) ** 2 + (py - (ay + t * (by - ay))) ** 2
        cross = (bx - ax) * (py - ay) - (by - ay) * (px - ax)
        closer = dd < best
        best = np.where(closer, dd, best)
        sign = np.where(closer, np.where(cross < 0, 1.0, -1.0), sign)
    return np.sqrt(best) * sign


def low_mask(px, py):
    wx, wz = px, py + SOUTH
    d = signed(HIGH, px, py) + (noise(wx * 0.04, wz * 0.04, 71.3) - 0.5) * 6 + (noise(wx * 0.15, wz * 0.15, 13.1) - 0.5) * 2
    t = np.clip(-d, 0, None)
    return np.where(d >= 0, 0.0, np.where(t >= 26, 1.0, np.where(t < 12, np.clip(t / 12, 0, 1) * 0.94,
                                                                     0.94 + 0.06 * (t - 12) / 14)))


def plateau(px, py):
    d = signed(CLIFF, px, py)
    t = np.clip(-d, 0, None)
    return np.where(d >= 0, 1.0, np.where(t >= 22, 0.0, np.clip(1 - t / 8, 0.07, 1) * np.where(t < 8, 1, 0.5)))


HILLS = [(560, 820, 120, 12), (420, 790, 70, 10), (640, 980, 110, 16), (470, 1140, 90, 14), (580, 1320, 110, 20),
         (120, 1000, 150, 12), (160, 1500, 120, 14), (430, 1470, 80, 6), (640, 1600, 140, 18), (560, 960, 60, -6),
         (380, 690, 110, 10), (520, 620, 120, 10), (330, 850, 90, 6)]


def terrain(px, py):
    h = np.zeros(px.shape)
    for hx, hy, r, a in HILLS:
        h += a * np.exp(-((px - hx) ** 2 + (py - hy) ** 2) / (2 * r * r))
    wz = py + SOUTH
    h += (noise(px * 0.009, wz * 0.009, 11.3) - 0.5) * 5
    north = MH
    k = np.clip((wz - (north - 120)) / 104, 0, 1)
    h *= 1 - k * k * (3 - 2 * k)
    return h + 38 * plateau(px, py) - DROP * low_mask(px, py)


img = Image.new("RGB", (IW, IH), (16, 20, 24))
d = ImageDraw.Draw(img, "RGBA")

# ---------- relevo ----------
step = 4
ys = np.arange(-SOUTH + step / 2, MH - SOUTH, step)
xs = np.arange(step / 2, MW, step)
gx, gy = np.meshgrid(xs, ys)
hm = terrain(gx, gy)
# sombreado pela inclinação (o paredão fica escuro)
dy, dx = np.gradient(hm, step)
slope = np.sqrt(dx * dx + dy * dy)
for j in range(hm.shape[0]):
    for i in range(hm.shape[1]):
        h = hm[j, i]
        if h > -50:
            g = np.clip(34 + h * 1.5, 20, 120)
            col = (int(g * 0.55), int(g), int(g * 0.8))
        else:
            g = np.clip(70 + (h + DROP) * 1.6, 30, 110)
            col = (int(g * 0.45), int(g * 0.78), int(g * 0.72))
        if slope[j, i] > 1.2:
            col = (96, 74, 70)
        x0, y0 = P(gx[j, i] - step / 2, gy[j, i] + step / 2)
        d.rectangle([x0, y0, x0 + step * S + 1, y0 + step * S + 1], fill=col)

d.line([P(*c) for c in CLIFF if 0 <= c[0] <= MW], fill=(120, 90, 70), width=3)

# ---------- rios ----------
west = catmull([(262, 218), (250, 300), (222, 420), (192, 480), (170, 530), (155, 620), (142, 780), (150, 960),
                (170, 1150), (210, 1330), (270, 1460), (300, 1520), (298, 1556)], 10)
east = catmull([(660, 555), (560, 590), (450, 620), (370, 660), (332, 740), (320, 830), (320, 900), (322, 1050),
                (318, 1200), (312, 1350), (301, 1512)], 10)
low = catmull([(296, 1592), (290, 1640), (276, 1720), (262, 1820), (256, 1920), (252, 1970)], 10)
for curve, w in ((west, 9), (east, 8), (low, 10)):
    d.line([P(*c) for c in curve], fill=(48, 120, 160, 255), width=int(w * S * 1.6), joint="curve")
    d.line([P(*c) for c in curve], fill=(90, 170, 210, 255), width=max(1, int(w * S * 0.5)), joint="curve")
fx, fy = P(297, 1574)
d.line([P(298, 1556), P(296, 1592)], fill=(170, 220, 250), width=4)
d.ellipse([fx - 7, fy - 7, fx + 7, fy + 7], outline=(200, 235, 255), width=2)

# ---------- salas ----------
rooms = [(1, "Clareira da Queda", 380, 430, 28), (2, "Riacho Raso", 235, 605, 32), (3, "Ravina das Lajes", 430, 790, 34),
         (4, "Lago", 560, 960, 36), (5, "Pedreira de Cristal", 460, 1140, 34), (6, "Templo dos Mineiros", 570, 1310, 36),
         (7, "Elevador de carga", 430, 1470, 34), (8, "Clareira de Anéis (chefe)", 420, 1800, 44)]
R = {n: (x, y, r) for n, _, x, y, r in rooms}

lift = (430, 1540)
paths = [
    ("6 → 7", [(570, 1346), (545, 1382), (470, 1410), (430, 1436)]),
    ("7 → 8 (trilha de baixo)", [lift, (430, 1544), (440, 1590), (458, 1630), (452, 1680), (432, 1722), (421, 1752)]),
    ("Saída", [(421, 1846), (421, 1908), (421, 1969)]),
]
lengths = {}
for name, ctrl in paths:
    curve = catmull(ctrl, 12)
    lengths[name] = length(curve)
    d.line([P(*c) for c in curve], fill=(30, 22, 16, 255), width=6, joint="curve")
    d.line([P(*c) for c in curve], fill=(214, 170, 110, 255), width=3, joint="curve")

for n, name, x, y, r in rooms:
    cx, cy = P(x, y)
    rr = r * S
    d.ellipse([cx - rr, cy - rr, cx + rr, cy + rr], fill=(200, 110, 70, 110), outline=(240, 160, 110), width=2)
    d.text((cx - 6, cy - 9), str(n), font=font(15, True), fill=(255, 235, 210))

# elevador
ex, ey = P(430, 1508)
d.rectangle([ex - 6, ey - 6, ex + 6, ey + 6], outline=(240, 220, 150), width=2)
d.line([P(430, 1508), P(*lift)], fill=(240, 220, 150), width=1)

# ---------- legenda ----------
lx = int(MW * S) + PAD_L * 2 + 10
d.text((lx, 20), "Bosque, planta v3 (2026-11-21)", font=font(20, True), fill=(240, 240, 240))
lines = [
    "Tudo até a sala 7 continua no alto, igual;",
    "ao norte dela, o paredão de ~100 m (em marrom).",
    "",
    "· A sala 7 fica na beira: o elevador de carga",
    "  (quadrado) desce do alto até o pé do paredão.",
    "· O Rio Oeste (já com o Leste) cai do paredão",
    "  numa cachoeira e segue pelo chão de baixo.",
    "· A Clareira de Anéis foi 120 m para o norte,",
    "  e o mapa cresceu 150 m.",
    "· Chão de baixo a ~-100 m; a Via começa lá.",
    "",
    "Comprimentos:",
] + [f"  {k}: {v:.0f} m" for k, v in lengths.items()]
y = 60
for line in lines:
    d.text((lx, y), line, font=font(15), fill=(220, 220, 220))
    y += 22
for n, name, *_ in rooms:
    d.text((lx, y + 10), f"{n}  {name}", font=font(15), fill=(255, 200, 160))
    y += 22
img.save(OUT)
print(lengths)
