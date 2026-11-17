"""Planta da área inicial do Bosque vista de cima (proposta para conversar): planalto com a cratera, o riacho que vira a
cachoeira, o mirante, a escadaria antiga, o acampamento da missão anterior e a sala 1 mais perto.
Coordenadas em metros da planta (x para leste, y para o norte). Uso: py planta_inicial.py <saida.png>"""
import sys
import numpy as np
import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib.patches import Polygon, Circle, Ellipse, FancyArrowPatch

OUT = sys.argv[1] if len(sys.argv) > 1 else "planta_inicial.png"
rng = np.random.default_rng(7)


def catmull(pts, steps=20):
    pts = [pts[0]] + pts + [pts[-1]]
    out = []
    for i in range(1, len(pts) - 2):
        p0, p1, p2, p3 = (np.array(p, float) for p in pts[i - 1:i + 3])
        for k in range(steps):
            t = k / steps
            out.append(0.5 * (2 * p1 + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t +
                              (3 * p1 - p0 - 3 * p2 + p3) * t ** 3))
    out.append(np.array(pts[-1], float))
    return np.array(out)


fig = plt.figure(figsize=(14, 15), facecolor="#14161c")
ax = fig.add_axes([0.05, 0.04, 0.62, 0.92])
lx = fig.add_axes([0.69, 0.04, 0.3, 0.92])
ax.set_facecolor("#16251f")
lx.axis("off")

# ---------- planalto (38 m) e vale (0 m) ----------
cliff = catmull([(150, 175), (210, 192), (262, 200), (300, 202), (340, 198), (380, 205), (430, 196), (480, 185)])
plateau = np.vstack([cliff, [[480, 0], [150, 0]]])
ax.add_patch(Polygon(plateau, color="#2f4a3c", zorder=1))
ax.plot(cliff[:, 0], cliff[:, 1], color="#c8b6e0", lw=3, zorder=5)
ax.plot(cliff[:, 0], cliff[:, 1] + 3, color="#6e6080", lw=6, alpha=0.6, zorder=4)   # face do penhasco
ax.text(175, 120, "PLANALTO\n+38 m", color="#a9d4b8", fontsize=12, weight="bold")
ax.text(175, 260, "VALE\n0 m", color="#7fb0a0", fontsize=12, weight="bold")
ax.text(400, 192, "penhasco ~38 m (face de rocha\ncom trepadeiras)", color="#c8b6e0", fontsize=8.5, ha="center",
        va="top")

# ---------- mato nas bordas (muito) e no meio (pouco) ----------
def bushes(n, xr, yr, inside, size):
    for _ in range(n):
        x, y = rng.uniform(*xr), rng.uniform(*yr)
        if inside(x, y):
            s = rng.uniform(*size)
            ax.add_patch(Ellipse((x, y), s, s * 0.7, color="#3f8a5a", alpha=0.75, zorder=2))


def border(x, y):
    return x < 185 or x > 450 or y < 22 or (y > 205 and (x < 240 or x > 430))


bushes(900, (150, 480), (0, 420), border, (2, 6))
bushes(110, (185, 450), (22, 400), lambda x, y: not border(x, y), (1.5, 3.5))

# ---------- riacho do planalto → cachoeira → Rio Oeste ----------
stream = catmull([(205, 70), (225, 105), (240, 150), (255, 182), (262, 199)])
ax.plot(stream[:, 0], stream[:, 1], color="#5fc8e8", lw=4, zorder=3)
ax.add_patch(Circle((205, 70), 6, color="#5fc8e8", alpha=0.6, zorder=3))
ax.text(170, 58, "nascente\n(pedras com musgo)", color="#9fe0f0", fontsize=8.5)
river = catmull([(262, 214), (258, 250), (250, 300), (238, 360), (222, 420)])
ax.plot(river[:, 0], river[:, 1], color="#5fc8e8", lw=9, zorder=3)
ax.add_patch(Ellipse((262, 216), 22, 14, color="#5fc8e8", zorder=3))
ax.text(198, 222, "CACHOEIRA\n+ poço", color="#9fe0f0", fontsize=10, weight="bold")
ax.text(205, 380, "Rio Oeste\n(segue para o norte)", color="#9fe0f0", fontsize=8.5)

# ---------- cratera ----------
C = np.array([330, 95])
ang = np.linspace(0, 2 * np.pi, 80)
rim = np.c_[C[0] + 12 * np.cos(ang) * (1 + 0.06 * np.sin(5 * ang)), C[1] + 12 * np.sin(ang) * (1 + 0.06 * np.sin(5 * ang))]
outer = np.c_[C[0] + 17 * np.cos(ang), C[1] + 17 * np.sin(ang)]
ax.add_patch(Polygon(outer, color="#6b4e32", zorder=3))                     # terra jogada (borda levantada)
ax.add_patch(Polygon(rim, color="#2a1f1a", zorder=3))                       # fundo queimado
ax.add_patch(Circle(C, 4, color="#120d0b", zorder=4))                       # poço
ax.add_patch(Polygon([[326, 93], [332, 91], [338, 102], [332, 104]], color="#a9b4c6", zorder=6))   # cápsula
ax.add_patch(Polygon([[328, 104], [336, 104], [339, 116], [325, 116]], color="#8a6a48", zorder=4))  # desabamento
ax.text(345, 112, "desabamento: rampa\nde terra para sair", color="#e8c8a0", fontsize=8)
ax.plot(334, 91, marker="*", color="#ffe066", ms=16, zorder=7)
ax.text(338, 84, "JOGADOR ACORDA\n(olhando a cápsula)", color="#ffe066", fontsize=8.5, weight="bold")
for p in [(322, 98), (337, 92), (329, 86), (318, 106)]:
    ax.plot(*p, marker="^", color="#ff8a2a", ms=8, zorder=7)
ax.add_patch(Circle((335, 103), 6, color="#8a8f9a", alpha=0.25, zorder=6))
ax.text(276, 70, "CRATERA\n24 m, 4 m de fundo\nfogo laranja ▲ e fumaça", color="#ffd7a8", fontsize=9.5, weight="bold")
# destroços (mais para o lado de onde ela veio, nordeste)
for _ in range(45):
    a, d = rng.uniform(-0.6, 1.9), rng.uniform(13, 42)
    p = C + d * np.array([np.cos(a), np.sin(a)])
    s = rng.uniform(0.8, 2.4)
    ax.add_patch(Polygon([p + [-s, -s * 0.5], p + [s, -s * 0.3], p + [s * 0.3, s * 0.6]], color="#c3ccd8", zorder=5))
for _ in range(14):
    a, d = rng.uniform(0, 2 * np.pi), rng.uniform(17, 26)
    ax.add_patch(Circle(C + d * np.array([np.cos(a), np.sin(a)]), rng.uniform(1, 2), color="#55505e", zorder=4))
ax.text(366, 128, "destroços: casco, escudo de\ncalor, painéis, cabos, tanque", color="#dfe6f0", fontsize=8)

# ---------- caminho do planalto ----------
path1 = catmull([(332, 116), (328, 140), (314, 160), (306, 180), (304, 194)])
ax.plot(path1[:, 0], path1[:, 1], color="#b08a5a", lw=7, zorder=3, solid_capstyle="round")
ax.add_patch(Polygon([[311, 150], [318, 150], [318, 157], [311, 157]], color="#8d8a96", zorder=5))
ax.text(262, 150, "marco antigo\ncom runas", color="#cfcbd8", fontsize=8)

# ---------- mirante ----------
ax.add_patch(Polygon([[294, 196], [316, 196], [313, 215], [298, 214]], color="#8d8a96", zorder=6))
ax.text(276, 228, "MIRANTE\nlaje sobre o vazio", color="#e0e0ea", fontsize=10, weight="bold")
for tgt, lab in [((235, 400), "rio"), ((360, 330), "sala 1"), ((330, 410), "Clareira de Anéis\n(longe, ao norte)")]:
    ax.add_patch(FancyArrowPatch((305, 214), tgt, arrowstyle="->", color="#ffe066", lw=1, ls="--", zorder=6,
                                 mutation_scale=12))

# ---------- escadaria antiga ----------
top = (322, 199)
zig = [(322, 199), (342, 203), (324, 207), (344, 211), (330, 217)]
for k in range(4):
    a, b = np.array(zig[k]), np.array(zig[k + 1])
    ax.plot([a[0], b[0]], [a[1], b[1]], color="#d8d4e0", lw=5, zorder=7)
ax.add_patch(Circle((344, 211), 2, color="#ffffff", zorder=8))
ax.text(350, 216, "ESCADARIA ANTIGA\n4 lances na face\n(nicho com estátua\nno patamar ●)", color="#e0e0ea",
        fontsize=8.5)

# ---------- vale: acampamento, ruínas, sala 1 ----------
path2 = catmull([(330, 219), (336, 238), (346, 262), (356, 288), (360, 306)])
ax.plot(path2[:, 0], path2[:, 1], color="#b08a5a", lw=7, zorder=3, solid_capstyle="round")
ax.add_patch(Ellipse((318, 245), 20, 14, color="#4c6a58", zorder=2))
for p in [(313, 242), (320, 248), (324, 241)]:
    ax.add_patch(Polygon([[p[0] - 2, p[1] - 1.5], [p[0] + 2, p[1] - 1.5], [p[0], p[1] + 2]], color="#d0a060",
                         zorder=4))
ax.text(276, 258, "ACAMPAMENTO da\nmissão anterior\n(barraca rasgada, caixas,\nrobô coberto de musgo,\nantena caída)",
        color="#f0d090", fontsize=8.5)
for p in [(370, 272), (376, 280), (366, 284)]:
    ax.add_patch(Circle(p, 1.6, color="#8d8a96", zorder=4))
ax.text(380, 270, "ruínas de Kairós\n(estátua tombada)", color="#cfcbd8", fontsize=8.5)
room = Ellipse((360, 334), 56, 46, color="#c07a3a", alpha=0.35, zorder=2)
ax.add_patch(room)
ax.text(360, 334, "SALA 1\n(mais perto: ~100 m\nda escadaria)", color="#ffb070", ha="center", va="center",
        fontsize=10, weight="bold")

ax.set_xlim(150, 480)
ax.set_ylim(0, 420)
ax.set_aspect("equal")
ax.tick_params(colors="#9aa0ad", labelsize=8)
for s in ax.spines.values():
    s.set_color("#444a58")
ax.set_title("Área inicial — planta vista de cima (proposta)", color="white", fontsize=13)
ax.set_xlabel("x (m, leste →)", color="#9aa0ad")
ax.set_ylabel("y (m, norte ↑)", color="#9aa0ad")

# ---------- legenda ----------
notes = [
    ("Percurso", "#ffffff", True),
    ("1. Acorda dentro da cratera, ao lado da cápsula", "#dfe3ea", False),
    ("   (cápsula refeita, cravada de bico e destruída).", "#dfe3ea", False),
    ("2. ~10 s com o tempo correndo: fogo, fumaça,", "#dfe3ea", False),
    ("   faíscas, cachoeira, pássaros, mato no vento.", "#dfe3ea", False),
    ("   Depois o efeito de congelar, como no fim de", "#dfe3ea", False),
    ("   uma sala, e tudo para no lugar.", "#dfe3ea", False),
    ("3. Sai pelo desabamento e atravessa os destroços.", "#dfe3ea", False),
    ("4. Caminho pelo planalto (~80 m), passa pelo", "#dfe3ea", False),
    ("   marco com runas, com o riacho à esquerda.", "#dfe3ea", False),
    ("5. Mirante: a vista do vale inteiro.", "#dfe3ea", False),
    ("6. Escadaria antiga em 4 lances ao lado da", "#dfe3ea", False),
    ("   cachoeira (~90 m de degraus).", "#dfe3ea", False),
    ("7. Acampamento da missão anterior na base.", "#dfe3ea", False),
    ("8. Ruínas de Kairós e a sala 1 (~100 m).", "#dfe3ea", False),
    ("", "#dfe3ea", False),
    ("Total: ~280 m com 6 momentos diferentes", "#ffe066", True),
    ("", "#dfe3ea", False),
    ("Mudanças na planta", "#ffffff", True),
    ("• O Rio Oeste nasce na cachoeira (antes", "#dfe3ea", False),
    ("  começava no sudoeste, sem motivo).", "#dfe3ea", False),
    ("• A sala 1 chega mais perto (era ~400 m", "#dfe3ea", False),
    ("  da queda); as outras salas vêm junto,", "#dfe3ea", False),
    ("  para os caminhos ficarem com 120–200 m", "#dfe3ea", False),
    ("  (planta nova do mapa todo depois desta).", "#dfe3ea", False),
    ("• O rastro da queda e o rochedo saem.", "#dfe3ea", False),
    ("", "#dfe3ea", False),
    ("Mato em sprite", "#ffffff", True),
    ("• Denso nas bordas (pé da mata, beira do", "#dfe3ea", False),
    ("  planalto, em volta do poço da cachoeira),", "#dfe3ea", False),
    ("  tamanhos de 0,5 a 2,5 m.", "#dfe3ea", False),
    ("• Pouco e em tufos no meio dos espaços.", "#dfe3ea", False),
    ("• Balança no vento na luta, para congelado.", "#dfe3ea", False),
    ("", "#dfe3ea", False),
    ("Chão", "#ffffff", True),
    ("• Um material com manchas de capim, musgo,", "#dfe3ea", False),
    ("  terra, folhas e pedra (sem a grade).", "#dfe3ea", False),
    ("• Na cratera: terra queimada e vidrada no", "#dfe3ea", False),
    ("  fundo, terra revirada na borda, passando", "#dfe3ea", False),
    ("  aos poucos para o capim.", "#dfe3ea", False),
]
for i, (t, c, b) in enumerate(notes):
    lx.text(0, 0.99 - i * 0.0245, t, color=c, fontsize=9.5, weight="bold" if b else "normal",
            transform=lx.transAxes, va="top")

fig.savefig(OUT, dpi=105, facecolor=fig.get_facecolor())
print("ok", OUT)
