"""Planta v1 do Arquipélago repaginado (2026-11-16): fases maiores (~110 a 140 m), travessias de 150 a 250 m, cada uma
com um momento, a cidade afundada de Kairós. Metros: x para leste, y para o norte, 0 na borda sul do mapa de hoje (a
costa e a chegada ficam onde estão). Uso: py planta_v1.py <saída.png>"""
import math
import sys
from PIL import Image, ImageDraw, ImageFont

OUT = sys.argv[1]
S = 0.34
MW, MH = 900, 2900
PAD_L, PAD_T, LEG = 30, 40, 560
IW, IH = int(MW * S) + PAD_L * 2 + LEG, int(MH * S) + PAD_T * 2


def P(x, y):
    return (PAD_L + (x + 150) * S, PAD_T + (MH - 60 - y) * S)


def font(size, bold=False):
    try:
        return ImageFont.truetype("arialbd.ttf" if bold else "arial.ttf", size)
    except OSError:
        return ImageFont.load_default()


def catmull(points, steps=16):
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


def blob(cx, cy, rx, ry, seed, n=48, wob=0.08):
    pts = []
    for i in range(n):
        a = i / n * math.tau
        r = 1 + wob * (math.sin(3 * a + seed) + 0.6 * math.sin(5 * a + 2 * seed) + 0.3 * math.sin(9 * a + seed * 3))
        pts.append(P(cx + math.cos(a) * rx * r, cy + math.sin(a) * ry * r))
    return pts


img = Image.new("RGB", (IW, IH), (10, 30, 38))
d = ImageDraw.Draw(img, "RGBA")
F, FB, FS = font(13), font(15, True), font(11)

# Ondas do mar
for y in range(0, MH, 40):
    for x in range(-150, MW - 150, 60):
        px, py = P(x + (y // 40 % 2) * 30, y)
        d.line([(px, py), (px + 8, py)], fill=(30, 70, 80), width=1)

# Costa (continente ao sul), praça, escadarias e a chegada
d.polygon([P(-150, -60), P(750, -60), P(750, 60), P(500, 70), P(300, 85), P(150, 75), P(0, 70), P(-150, 80)],
          fill=(52, 62, 50))
d.rectangle([P(70, 70), P(130, 40)], fill=(120, 120, 112))
d.text(P(140, 30), "costa: praça e escadarias (iguais)", fill=(200, 200, 190), font=FS)

GRASS, STONE, WATER = (58, 82, 62), (128, 128, 122), (44, 96, 104)

phases = []


def phase(num, name, cx, cy, rx, ry, color, seed, note):
    d.polygon(blob(cx, cy, rx, ry, seed), fill=color, outline=(20, 24, 22))
    phases.append((num, name, cx, cy, rx, ry, note))


# Chegada (fica)
phase(0, "Chegada", 104, 150, 16, 13, GRASS, 1, "")

# 9 Anel Partido, maior: duas metades de ~110 x 90 m e o canal no meio
phase(9, "Anel Partido", 92, 250, 55, 45, GRASS, 2, "cresce: metades de ~110 x 90 m, 3 níveis, 2 pontes")
phase(9, "", 214, 250, 55, 45, GRASS, 3, "")
d.rectangle([P(147, 300), P(159, 200)], fill=(10, 30, 38))
d.arc([P(110, 330), P(196, 170)], 0, 360, fill=(150, 150, 140), width=4)

# 10 Bairro Inclinado
phase(10, "Bairro Inclinado", 380, 520, 62, 55, STONE, 4,
      "quarteirão afundado torto (~10°): telhados-rampa, andares de cima viram passarelas")
for i in range(4):
    for j in range(3):
        x0, y0 = 340 + i * 22, 485 + j * 25
        d.polygon([P(x0, y0), P(x0 + 16, y0 + 3), P(x0 + 16, y0 + 19), P(x0, y0 + 16)], fill=(95, 92, 88))

# 11 Ilha Rachada: três pedaços inclinados
phase(11, "Ilha Rachada", 300, 850, 66, 56, GRASS, 5, "três pedaços inclinados, fendas, pontes de rocha e torre caída")
d.line([P(300, 906), P(290, 860), P(305, 830), P(298, 792)], fill=(10, 30, 38), width=5)
d.line([P(290, 860), P(240, 850)], fill=(10, 30, 38), width=5)
d.line([P(305, 830), P(362, 822)], fill=(10, 30, 38), width=5)

# 12 Farol, maior: vilarejo do faroleiro, segunda torre e grutas
phase(12, "Farol", 420, 1180, 66, 56, GRASS, 6, "cresce: vila do faroleiro na praia, 2ª torre com passarela, grutas")
d.ellipse([P(415, 1195), P(431, 1179)], fill=(220, 210, 160))
d.ellipse([P(372, 1150), P(382, 1140)], fill=(150, 150, 140))

# 13 Palácio afogado
phase(13, "Palácio Afogado", 300, 1520, 72, 62, STONE, 7,
      "pátio de honra alagado, galerias de 2 andares, escadaria até o trono, torres partidas")
d.rectangle([P(268, 1545), P(332, 1495)], fill=WATER)
d.rectangle([P(282, 1580), P(318, 1555)], fill=(150, 146, 138))

# 14 Santuário dos Guardiões
phase(14, "Santuário dos Guardiões", 360, 1840, 66, 66, STONE, 8,
      "claustro em volta da bacia alagada, anéis pequenos girando (ensaio do portal)")
d.rectangle([P(320, 1880), P(400, 1800)], outline=(200, 196, 186), width=3)
d.rectangle([P(336, 1864), P(384, 1816)], fill=WATER)
for ax, ay in ((360, 1885), (360, 1795), (315, 1840), (405, 1840)):
    d.ellipse([P(ax - 5, ay + 5), P(ax + 5, ay - 5)], outline=(140, 220, 220), width=2)

# 15 Cemitério de Anéis (fica, + cobertura)
CX, CY = 340, 2190
for r, w in ((88, 18), (60, 14), (35, 12)):
    d.ellipse([P(CX - r, CY + r), P(CX + r, CY - r)], outline=(128, 128, 122), width=max(2, int(w * S)))
d.ellipse([P(CX - 22, CY + 22), P(CX + 22, CY - 22)], fill=GRASS)
phases.append((15, "Cemitério de Anéis", CX, CY, 88, 88, "fica; + cobertura nas passarelas e na ilha central"))

# 16 Ponte Colossal, templo e portal
d.rectangle([P(CX - 20, CY + 538), P(CX + 20, CY + 88)], fill=(140, 138, 130))
d.rectangle([P(CX - 50, CY + 590), P(CX + 50, CY + 540)], fill=(150, 146, 138))
for r in (28, 44, 62, 82):
    d.arc([P(CX - r, CY + 600 + r), P(CX + r, CY + 600 - r)], 180, 360, fill=(150, 210, 210), width=2)
phases.append((16, "Ponte Colossal (chefe)", CX, CY + 313, 20, 225, "450 m, igual; o portal fica ~1,5 km mais longe"))

# ---------- travessias ----------
routes = [
    ("1", "Anel → Bairro", [(214, 295), (250, 340), (300, 380), (345, 420), (370, 465)],
     "ilhota com mirante e uma estátua afundada até o peito"),
    ("2", "Bairro → Rachada", [(360, 575), (330, 640), (345, 700), (315, 760), (305, 794)],
     "a travessia passa por dentro de um arco de anel em pé; a próxima fase aparece no vão"),
    ("3", "Rachada → Farol", [(320, 906), (345, 960), (350, 1020), (385, 1075), (405, 1124)],
     "recife raso com barcos de pedra encalhados (pular de casco em casco)"),
    ("4", "Farol → Palácio", [(400, 1236), (380, 1300), (370, 1360), (330, 1420), (310, 1458)],
     "ponte comprida e partida; o feixe do farol varre a névoa"),
    ("5", "Palácio → Santuário", [(320, 1582), (300, 1640), (345, 1700), (330, 1740), (350, 1774)],
     "rua submersa: calçada rente à água entre fachadas afundadas até o 2º andar"),
    ("6", "Santuário → Cemitério", [(360, 1906), (330, 1960), (360, 2030), (345, 2080), (340, 2102)],
     "calçada de blocos rente à água chegando aos anéis gigantes"),
    ("0", "Chegada → Anel", [(104, 163), (100, 205)], ""),
]
for key, name, pts, note in routes:
    curve = catmull(pts)
    d.line([P(*p) for p in curve], fill=(235, 205, 130), width=3)
    if key != "0":
        mx, my = curve[len(curve) // 2]
        cx, cy = P(mx, my)
        d.ellipse([cx - 11, cy - 11, cx + 11, cy + 11], fill=(235, 205, 130), outline=(30, 30, 30))
        d.text((cx - 4, cy - 8), key, fill=(20, 20, 20), font=FB)
        d.text((cx + 14, cy - 7), f"{length(curve):.0f} m", fill=(235, 205, 130), font=FS)

for num, name, cx, cy, rx, ry, note in phases:
    if name:
        x, y = P(cx - rx, cy)
        label = f"{num} {name}" if num else name
        d.text((P(cx + rx, cy)[0] + 6, y - 8), label, fill=(240, 240, 230), font=FB)

# Escala e norte
x0, y0 = P(-120, 120)
d.line([(x0, y0), (x0 + 200 * S, y0)], fill=(230, 230, 230), width=3)
d.text((x0, y0 + 4), "200 m", fill=(230, 230, 230), font=FS)
nx, ny = P(-110, 2700)
d.polygon([(nx, ny - 18), (nx - 8, ny), (nx + 8, ny)], fill=(230, 230, 230))
d.text((nx - 4, ny + 2), "N", fill=(230, 230, 230), font=FB)

# ---------- legenda ----------
lx = int(MW * S) + PAD_L * 2 + 10
d.text((lx, 30), "Arquipélago — planta v1 (a cidade afundada)", fill=(240, 240, 230), font=font(18, True))
y = 64
d.text((lx, y), "Fases", fill=(235, 205, 130), font=FB)
y += 22
for num, name, cx, cy, rx, ry, note in phases:
    if not name or not num:
        continue
    d.text((lx, y), f"{num}  {name}  (~{rx * 2:.0f} x {ry * 2:.0f} m)", fill=(240, 240, 230), font=F)
    y += 17
    if note:
        d.text((lx + 22, y), note, fill=(190, 196, 190), font=FS)
        y += 20
y += 10
d.text((lx, y), "Travessias (sem inimigos, com risco de cair)", fill=(235, 205, 130), font=FB)
y += 22
for key, name, pts, note in routes:
    if key == "0":
        continue
    d.text((lx, y), f"{key}  {name}  ({length(catmull(pts)):.0f} m)", fill=(240, 240, 230), font=F)
    y += 17
    d.text((lx + 22, y), note, fill=(190, 196, 190), font=FS)
    y += 20
y += 10
for line in ["Mapa: de ~1,3 km para ~2,9 km para o norte; o mar,",
             "as ruínas de fundo, o corte da câmera e a oclusão crescem junto.",
             "A costa, a praça, as escadarias e a chegada ficam como estão.",
             "Travessias com curvas leves, sem zigue-zague."]:
    d.text((lx, y), line, fill=(190, 196, 190), font=FS)
    y += 16

img.save(OUT)
print(IW, IH)
