"""Confere a planta em células do Arquipélago repaginado (os mesmos números do ArquipelagoBuilder): vão de cada
ligação (m) e uma imagem. Uso: py layout_check.py <saída.png>"""
import math
import sys
from PIL import Image, ImageDraw

C = 2.0
# nome: (cx, cz, rx, rz, altura)   (células)
I = {
    "chegada": (52, 75, 7, 6, 2),
    "anelW": (50, 124, 26, 22, 3), "anelE": (98, 124, 26, 22, 3),
    "a1": (122, 160, 4, 3.5, 3), "a2": (138, 180, 7, 6, 3), "a3": (156, 198, 3.5, 3, 2.5),
    "a4": (171, 214, 3.5, 3.5, 2.5),
    "bairro": (190, 260, 31, 27, 1),
    "b1": (178, 302, 4, 3.5, 2.5), "b2": (166, 326, 5, 4, 2.5), "b3": (168, 352, 4, 3.5, 2.5),
    "b4": (160, 376, 3.5, 3, 2.5),
    "rachada": (150, 425, 33, 28, 3),
    "c1": (166, 470, 4, 3.5, 2.5), "c2": (180, 522, 4, 3.5, 2.5), "c3": (196, 546, 3.5, 3, 2.5),
    "farol": (210, 590, 33, 28, 2),
    "d1": (196, 634, 4, 3.5, 3), "d2": (184, 684, 4, 4, 3), "d3": (166, 708, 3.5, 3, 2.5),
    "palacio": (150, 760, 36, 31, 2),
    "e1": (156, 808, 3.5, 3, 2), "e2": (168, 850, 4, 3.5, 2),
    "santuario": (180, 920, 33, 33, 2),
    "f1": (172, 970, 3.5, 3, 2.5), "f2": (168, 994, 3.5, 3, 2.5), "f3": (172, 1022, 3, 3, 2.5),
    "cemiterio": (170, 1095, 11, 11, 2),
}
LINKS = [
    ("chegada", "anelW", "ponte"),
    ("anelE", "a1", "quebrada"), ("a1", "a2", "ponte"), ("a2", "a3", "pedras"), ("a3", "a4", "coluna"),
    ("a4", "bairro", "ponte"),
    ("bairro", "b1", "ponte"), ("b1", "b2", "cais"), ("b2", "b3", "anel"), ("b3", "b4", "pedras"),
    ("b4", "rachada", "quebrada"),
    ("rachada", "c1", "ponte"), ("c1", "c2", "barcos"), ("c2", "c3", "ponte"), ("c3", "farol", "ponte"),
    ("farol", "d1", "ponte"), ("d1", "d2", "longa"), ("d2", "d3", "coluna"), ("d3", "palacio", "ponte"),
    ("palacio", "e1", "ponte"), ("e1", "e2", "rua"), ("e2", "santuario", "rua"),
    ("santuario", "f1", "ponte"), ("f1", "f2", "pedras"), ("f2", "f3", "calcada"), ("f3", "cemiterio", "rampa"),
]


def edge(name, dx, dz):
    cx, cz, rx, rz, _ = I[name]
    if name == "cemiterio":
        return 49.0  # anel de fora (88 + 9 m)
    a = math.atan2(dz / rz, dx / rx)
    return 1 / math.sqrt((math.cos(math.atan2(dz, dx)) / rx) ** 2 + (math.sin(math.atan2(dz, dx)) / rz) ** 2)


total = 0
prev_phase = None
for a, b, kind in LINKS:
    ax, az = I[a][:2]
    bx, bz = I[b][:2]
    dx, dz = bx - ax, bz - az
    d = math.hypot(dx, dz)
    gap = (d - edge(a, dx, dz) - edge(b, -dx, -dz)) * C
    total += d * C
    print(f"{a:>10} -> {b:<10} {kind:<9} vão {gap:6.1f} m")

S = 0.35
img = Image.new("RGB", (int(560 * S * C / 2 * 2), int(1250 * C * S)), (10, 30, 38))
d = ImageDraw.Draw(img)
H = img.size[1]
P = lambda x, z: (x * C * S, H - z * C * S)
for n, (cx, cz, rx, rz, h) in I.items():
    col = (60, 90, 66) if rx < 20 else (128, 128, 122)
    x0, y0 = P(cx - rx, cz + rz)
    x1, y1 = P(cx + rx, cz - rz)
    d.ellipse([x0, y0, x1, y1], fill=col)
for a, b, k in LINKS:
    d.line([P(*I[a][:2]), P(*I[b][:2])], fill=(235, 205, 130), width=1)
img.save(sys.argv[1])
