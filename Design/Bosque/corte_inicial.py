"""Corte de perfil da área inicial do Bosque (proposta para conversar): planalto com a cratera, o mirante na beira do
penhasco, a cachoeira, a escadaria antiga em zigue-zague e o vale até a sala 1. Embaixo, o corte da cratera ampliado.
Uso: py corte_inicial.py <saida.png>"""
import sys
import numpy as np
import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib.patches import Polygon, Ellipse

OUT = sys.argv[1] if len(sys.argv) > 1 else "corte_inicial.png"
GROUND, ROCK, CLIFF = "#3d5a4a", "#55505e", "#4a4552"
TREE, DIRT, BURNT = "#1f6f6a", "#7a5a3a", "#2b211c"
WATER, STONE, FIRE = "#5fc8e8", "#8d8a96", "#ff8a2a"

fig = plt.figure(figsize=(16, 11), facecolor="#14161c")
ax = fig.add_axes([0.04, 0.42, 0.93, 0.53])
bx = fig.add_axes([0.04, 0.05, 0.55, 0.3])
cx = fig.add_axes([0.63, 0.05, 0.34, 0.3])
for a in (ax, bx, cx):
    a.set_facecolor("#1b1e27")
    a.tick_params(colors="#9aa0ad", labelsize=8)
    for s in a.spines.values():
        s.set_color("#444a58")

# ---------------- perfil geral ----------------
PLATEAU, EDGE, FOOT = 38.0, 128.0, 134.0
x = np.linspace(0, 340, 1700)


def ground(v):
    if v < EDGE:
        h = PLATEAU + 0.8 * np.sin(v * 0.07)
        d = abs(v - 52)                          # cratera
        if d < 9:
            h = PLATEAU - 4.0 + 0.4 * (d / 9) ** 4
        elif d < 12:
            h = PLATEAU - 4.0 + 5.5 * ((d - 9) / 3) ** 1.6
        elif d < 18:
            h = PLATEAU + 1.5 * (1 - (d - 12) / 6) ** 1.5
        return h
    if v < FOOT:
        return PLATEAU * (1 - ((v - EDGE) / (FOOT - EDGE)) ** 0.7)
    return 0.6 * np.sin(v * 0.05) + (0 if v < 250 else 0.0)


h = np.array([ground(v) for v in x])
ax.fill_between(x, -6, h, color=GROUND, zorder=2)
ax.fill_between(x[(x > EDGE - 2) & (x < FOOT + 2)], -6, h[(x > EDGE - 2) & (x < FOOT + 2)], color=CLIFF, zorder=3)
ax.plot(x, h, color="#9fd0a8", lw=1.2, zorder=4)

# árvores (sprites ~12 m)
for t in list(range(4, 38, 9)) + list(range(74, 96, 10)) + list(range(150, 175, 8)) + list(range(205, 228, 9)) + \
        list(range(300, 340, 9)):
    base = ground(t)
    ax.plot([t, t], [base, base + 7], color="#3a2e3a", lw=2, zorder=3)
    ax.add_patch(Ellipse((t, base + 10), 8, 6, color=TREE, zorder=3, alpha=0.9))

# cratera: cápsula, fogo, fumaça, destroços
ax.add_patch(Polygon([[49, 34.5], [51.5, 33.6], [57, 41.5], [54.5, 42.4]], color="#9aa6b8", zorder=5))
for k, (fx, fy) in enumerate([(46, 34.4), (58.5, 39.8), (61, 39.6)]):
    ax.add_patch(Polygon([[fx - 1, fy], [fx + 1, fy], [fx, fy + 2.6]], color=FIRE, zorder=6))
for k in range(6):
    ax.add_patch(Ellipse((55 + k * 1.6, 44 + k * 3.2), 4 + k * 1.3, 2.6 + k, color="#6b6f7a", alpha=0.35, zorder=5))
for dx in (-22, -17, -14, 15, 19, 24, 30):
    ax.add_patch(Polygon([[52 + dx - 0.8, ground(52 + dx)], [52 + dx + 0.9, ground(52 + dx)],
                          [52 + dx + 0.3, ground(52 + dx) + 0.9]], color="#b9c2cf", zorder=5))
ax.text(52, 56, "CRATERA\n~24 m de borda a borda, 4 m de fundo\nborda de terra levantada, paredes íngremes",
        color="#ffd7a8", ha="center", fontsize=9)

# mirante: laje projetada sobre o vazio
ax.add_patch(Polygon([[118, PLATEAU], [EDGE + 7, PLATEAU + 0.4], [EDGE + 7, PLATEAU - 1.0], [120, PLATEAU - 1.6]],
                     color=STONE, zorder=6))
ax.plot([EDGE + 4.5, EDGE + 7], [PLATEAU + 0.4, PLATEAU + 1.4], color=STONE, lw=3, zorder=6)
eye = (EDGE + 4, PLATEAU + 1.8)
ax.annotate("", xy=(340, 8), xytext=eye, arrowprops=dict(arrowstyle="->", color="#ffe066", lw=1.2, ls="--"),
            zorder=7)
ax.text(205, 30, "vista do mirante (olho a 39,8 m):\nrio, ruínas, sala 1 e, ao fundo,\na Clareira de Anéis",
        color="#ffe066", fontsize=9)
ax.text(EDGE - 6, PLATEAU + 6.5, "MIRANTE\nlaje de rocha\nsobre o vazio", color="#e0e0ea", ha="center", fontsize=9)

# cachoeira (fica uns 30 m para o lado; desenhada atrás)
ax.fill_between([EDGE + 1.5, EDGE + 4.5], [PLATEAU - 1, PLATEAU - 1], [0, 0], color=WATER, alpha=0.35, zorder=1)
ax.text(EDGE + 9, 22, "cachoeira\n(~30 m ao lado)", color=WATER, fontsize=9)

# escadaria em zigue-zague na face (em perfil vira um vai-e-volta descendo)
levels = [PLATEAU, 28.5, 19, 9.5, 0]
xs = [FOOT + 2, FOOT + 22, FOOT + 4, FOOT + 22, FOOT + 6]
for k in range(4):
    x0, x1 = xs[k], xs[k + 1]
    ax.plot([x0, x1], [levels[k], levels[k + 1]], color=STONE, lw=3, zorder=6)
    n = 12
    for s in range(n):
        px = x0 + (x1 - x0) * s / n
        py = levels[k] + (levels[k + 1] - levels[k]) * s / n
        ax.plot([px, px + (x1 - x0) / n], [py, py], color="#c9c6d2", lw=1, zorder=7)
    ax.add_patch(Polygon([[x1 - 2.5, levels[k + 1]], [x1 + 2.5, levels[k + 1]], [x1 + 2.5, levels[k + 1] - 0.8],
                          [x1 - 2.5, levels[k + 1] - 0.8]], color=STONE, zorder=6))
ax.text(FOOT + 24, 33, "ESCADARIA ANTIGA\n4 lances escavados na face,\npatamares, mureta partida,\nnicho com estátua",
        color="#e0e0ea", fontsize=9)

# vale
ax.text(185, 4, "ruínas na base\n(acampamento da missão anterior?)", color="#cfd6e0", fontsize=8.5, ha="center")
ax.add_patch(Polygon([[238, 0.2], [292, 0.2], [292, 1.0], [238, 1.0]], color="#c07a3a", alpha=0.8, zorder=5))
ax.text(265, 2.5, "SALA 1", color="#ffb070", ha="center", fontsize=10, weight="bold")
ax.annotate("", xy=(345, -4), xytext=(0, -4), arrowprops=dict(arrowstyle="->", color="#777"))
ax.text(2, -5.6, "caminho a pé: cratera → mirante ~70 m · escadaria ~90 m · base → sala 1 ~100 m",
        color="#aab", fontsize=8.5)
ax.set_xlim(0, 345)
ax.set_ylim(-7, 70)
ax.set_aspect("equal")
ax.set_xlabel("metros ao longo do caminho", color="#9aa0ad")
ax.set_ylabel("altura (m)", color="#9aa0ad")
ax.set_title("Área inicial — corte de perfil (proposta)", color="white", fontsize=13)

# ---------------- cratera ampliada ----------------
r = np.linspace(-26, 26, 800)


def crater(v):
    d = abs(v)
    if d < 3.5:
        return -4.6 + 0.25 * d          # poço onde a cápsula cravou
    if d < 8:
        return -3.8 + 0.08 * (d - 3.5)
    if d < 11:
        return -3.4 + 4.9 * ((d - 8) / 3) ** 1.5    # parede íngreme
    if d < 16:
        return 1.5 * (1 - ((d - 11) / 5) ** 1.3)    # borda de terra jogada
    return 0.0


ch = np.array([crater(v) for v in r])
bx.fill_between(r, -8, ch, color=GROUND)
burn = np.abs(r) < 11
bx.fill_between(r[burn], -8, ch[burn], color=BURNT)
wall = (np.abs(r) > 7.5) & (np.abs(r) < 16)
bx.fill_between(r[wall], np.minimum(ch[wall] - 0.7, ch[wall]), ch[wall], color=DIRT)
for depth in (-1.2, -2.4, -3.6, -5):
    bx.plot(r, np.minimum(ch - 0.05, depth + 0 * r), color="#5c4632", lw=0.6, alpha=0.6)
bx.plot(r, ch, color="#e8c8a0", lw=1.3)
bx.add_patch(Polygon([[-1.6, -5.5], [0.4, -6.2], [4.2, 0.6], [2.2, 1.3]], color="#9aa6b8"))
bx.add_patch(Polygon([[-1.6, -5.5], [0.4, -6.2], [1.0, -5.0], [-1.0, -4.3]], color="#3a2a22"))
for px, py, w in [(-6, -3.8, 1.6), (-12.5, 1.2, 1.1), (-14.5, 0.6, 0.8), (6.5, -3.6, 1.2), (12, 1.3, 1.4),
                  (14, 0.8, 0.9), (19, 0.1, 0.8), (22, 0.05, 0.6), (-19, 0.05, 1.0)]:
    bx.add_patch(Polygon([[px - w / 2, py], [px + w / 2, py], [px + w / 4, py + 0.6]], color="#b9c2cf"))
for fx, fy in [(-5, -3.7), (5.5, -3.6), (-9.6, -1.6)]:
    bx.add_patch(Polygon([[fx - 0.6, fy], [fx + 0.6, fy], [fx, fy + 1.6]], color=FIRE))
for k in range(5):
    bx.add_patch(Ellipse((2.5 + k * 1.2, 2.5 + k * 1.6), 2.5 + k, 1.5 + k * 0.6, color="#6b6f7a", alpha=0.35))
notes = [(-24, 4.3, "terra jogada para fora (borda levantada 1,5 m)"),
         (-24, -6.9, "terra queimada e vidrada no fundo · camadas de solo expostas nas paredes"),
         (6, 5.5, "fumaça e fogo (param com o tempo congelado)"),
         (13, -2.5, "parede íngreme de terra\n(não é rampa: dá para descer\npor um desabamento de um lado)"),
         (-11, -5.5, "cápsula cravada\nno poço")]
for tx, ty, t in notes:
    bx.text(tx, ty, t, color="#ffd7a8", fontsize=8.5)
bx.set_xlim(-26, 26)
bx.set_ylim(-8, 8)
bx.set_aspect("equal")
bx.set_title("Cratera ampliada (corte)", color="white", fontsize=11)
bx.set_xlabel("metros", color="#9aa0ad")

# ---------------- legenda / perguntas ----------------
cx.axis("off")
lines = ["Comprimentos propostos dos caminhos:",
         "  • área inicial → sala 1: ~260 m (com a escadaria)",
         "  • entre salas: 120 a 200 m, cada um com",
         "    um 'momento' (ponte, ruína, acampamento,",
         "    cachoeira, vista) no meio",
         "",
         "Movimento (anda na luta, para congelado):",
         "  • trepadeiras e copas balançando no vento",
         "  • fogo, fumaça e faíscas da cápsula",
         "  • cachoeira e espuma",
         "  • pássaros voando que param no ar",
         "",
         "Chão: manchas orgânicas de capim, musgo,",
         "terra, pedra aflorando e folhas (como Picos",
         "e Arquipélago), sem a grade de células"]
for i, t in enumerate(lines):
    cx.text(0, 1 - i * 0.066, t, color="#dfe3ea", fontsize=9.5, transform=cx.transAxes, va="top")

fig.savefig(OUT, dpi=110, facecolor=fig.get_facecolor())
print("ok", OUT)
