# -*- coding: utf-8 -*-
import sys; sys.path.insert(0, __import__("os").path.dirname(__import__("os").path.abspath(__file__)))
from views import *
from sheets import OUT, note, table

PXC = 19.0       # px/cm na wycinku rys. 16
CX, BY = 467, 1330
def Q(x, y): return ((x - CX) / PXC, (BY - y) / PXC)

PED = [
 (1, "Wyłączniki zapłonu (OFF/L/R/BOTH, PULL OFF)", 465, 240, "A"),
 (2, "Sterownik ATA (radio międzyeskadrowe)", 200, 230, "A"),
 (3, "Lampki ostrzegawcze poziomu paliwa", 235, 400, "A"),
 (4, "Przełączniki świateł rozpoznawczych", 265, 510, "A"),
 (5, "Przełączniki wycieraczek", 140, 512, "A"),
 (6, "Wyłącznik zasilania radia pilota", 125, 630, "A"),
 (7, "Przełącznik trybu śmigła L", 240, 615, "A"),
 (8, "Bezpiecznik termiczny śmigła L (przycisk)", 240, 690, "A"),
 (9, "Ściemniacz oświetlenia dolnej tablicy", 150, 870, "A"),
 (10, "Gniazda użytkowe z wyłącznikiem (2)", 262, 1000, "A"),
 (11, "Przełącznik lampy UV pilota", 165, 995, "A"),
 (12, "Wyłączniki automatyczne (rząd)", 470, 1000, "A"),
 (13, "Gniazdo klucza odpalania torpedy", 160, 1135, "A"),
 (14, "Przełączniki zrzutu torpedy", 160, 1215, "A"),
 (15, "Skrzynka interkomu pilotów (ICS)", 467, 1200, "A"),
 (16, "Klucz sygnałowy świateł rozpoznawczych", 370, 515, "A"),
 (17, "Przełącznik chorągiewkowania śmigła L", 355, 650, "A"),
 (18, "Przełączniki świateł zewnętrznych (rząd)", 420, 885, "A"),
 (19, "Przelicznik torpedowy: wyłącznik i reostat", 460, 640, "A"),
 (20, "Blokada autopilota (rączka T)", 470, 470, "A"),
 (21, "Przełącznik chorągiewkowania śmigła P", 560, 650, "A"),
 (22, "Przełączniki zrzutu flar", 575, 505, "A"),
 (23, "Filtr pasma (beam filter)", 755, 190, "A"),
 (24, "Test lampek poziomu paliwa", 738, 410, "A"),
 (25, "Wyłączniki automatyczne (prawe)", 715, 515, "A"),
 (26, "Przełącznik klap UP/DOWN", 815, 630, "A"),
 (27, "Przełącznik trybu śmigła P", 675, 615, "A"),
 (28, "Bezpiecznik termiczny śmigła P (przycisk)", 690, 690, "A"),
 (29, "Wyłącznik autopilota", 590, 885, "A"),
 (30, "Ściemniacz górnej tablicy", 770, 870, "A"),
 (31, "Przełącznik lampy UV 2. pilota", 775, 995, "A"),
 (32, "Gniazdo klucza odpalania bomb", 785, 1135, "A"),
 (33, "Wyłącznik kamery torpedowej", 790, 1260, "A"),
 (34, "Wyłącznik P.D.I. (wskaźnik kierunku)", 680, 885, "A"),
 (35, "Wyłącznik celownika bombowego", 635, 885, "A"),
]

def toggle(ax, x, y, s=1.0):
    circ(ax, x, y, 0.55 * s, fc="#777", ec="#ccc", lw=0.3, z=6)
    line(ax, [x, x], [y, y + 1.3 * s], c="#e8e8e8", lw=0.9, z=7)
    circ(ax, x, y + 1.3 * s, 0.25 * s, fc="#e8e8e8", ec="none", z=7)

def knob(ax, x, y, r, fc="#3a3a3a"):
    circ(ax, x, y, r, fc=fc, ec="#bbb", lw=0.4, z=6)
    line(ax, [x, x + r * 0.7], [y, y + r * 0.5], c="#eee", lw=0.7, z=7)

def jewel(ax, x, y, r=1.1, c="#e6a23c"):
    circ(ax, x, y, r * 1.25, fc="#555", ec="#bbb", lw=0.3, z=6)
    circ(ax, x, y, r, fc=c, ec="none", z=7)

def plate(ax, a, b, fc="#e9e4d2"):
    rect(ax, a[0], a[1], b[0] - a[0], b[1] - a[1], fc=fc, ec="#555", lw=0.35, z=5.5)

def draw_ped_face(ax):
    # obrys: dolny panel, szyna, górny panel, skrzynki
    rect(ax, *Q(65, 1400), 870 / PXC - 65 / PXC + 805 / PXC - 805 / PXC + 0, 0, fc="none", ec="none")
    rect(ax, Q(60, 0)[0], -8, (870 - 60) / PXC, 8, fc="#1f1f1f", ec=INK, lw=0.7, z=2)                       # cokół
    rect(ax, Q(60, 0)[0], 0, (870 - 60) / PXC, (1330 - 760) / PXC, fc="#262626", ec=INK, lw=0.8, z=2)        # dolna tablica
    rect(ax, Q(55, 0)[0], Q(0, 760)[1], (875 - 55) / PXC, 0.9, fc="#9a9a9a", ec=INK, lw=0.4, z=3)             # szyna
    rect(ax, Q(65, 0)[0], Q(0, 745)[1], (870 - 65) / PXC, (745 - 355) / PXC, fc="#262626", ec=INK, lw=0.8, z=2)  # górny (pochyły)
    # skrzynki na górze
    for (x0, y0, x1, y1, fc_) in ((85, 110, 315, 355, "#2d2d2d"), (330, 115, 590, 355, "#3a3a3a"), (650, 45, 860, 330, "#2d2d2d")):
        a = Q(x0, y1); b = Q(x1, y0)
        rect(ax, a[0], a[1], b[0] - a[0], b[1] - a[1], fc=fc_, ec=INK, lw=0.7, z=3)
    # podpanele górne
    for (x0, y0, x1, y1) in ((120, 455, 395, 575), (85, 580, 395, 715), (535, 455, 820, 560), (535, 575, 860, 715), (400, 575, 525, 715), (120, 370, 395, 440), (555, 370, 790, 440)):
        a = Q(x0, y1); b = Q(x1, y0)
        rect(ax, a[0], a[1], b[0] - a[0], b[1] - a[1], fc="#303030", ec="#888", lw=0.4, z=3.5)
    for (x0, y0, x1, y1) in ((85, 805, 855, 935), (85, 945, 855, 1050), (110, 1080, 220, 1300), (715, 1080, 845, 1300)):
        a = Q(x0, y1); b = Q(x1, y0)
        rect(ax, a[0], a[1], b[0] - a[0], b[1] - a[1], fc="#303030", ec="#888", lw=0.4, z=3.5)
    # zapłon
    c = Q(465, 240); circ(ax, *c, 75 / PXC, fc="#1a1a1a", ec="#ccc", lw=0.6, z=5)
    ax.text(c[0], c[1] + 1.2, "IGNITION", fontsize=3.6, color="white", ha="center", zorder=7, weight="bold")
    circ(ax, c[0], c[1] - 0.8, 1.0, fc="#ddd", ec=INK, lw=0.3, z=7)
    for dx in (-1.8, 1.8):
        line(ax, [c[0] + dx, c[0] + dx], [c[1] - 2.0, c[1] - 0.2], c="#eee", lw=1.2, z=7)
    for dx in (-5.5, 5.5):
        jewel(ax, c[0] + dx, c[1] + 0.5, 0.8, "#c0392b")
    # ATA i filtr
    knob(ax, *Q(130, 220), 1.2); knob(ax, *Q(190, 245), 0.9); rect(ax, *Q(215, 250), 3.5, 2.3, fc="#d6d0bb", ec="#555", lw=0.3, z=6)
    knob(ax, *Q(805, 110), 1.1); rect(ax, *Q(690, 160), 5, 3.5, fc="#3a3a3a", ec="#aaa", lw=0.3, z=6)
    line(ax, [Q(630, 330)[0], Q(690, 60)[0]], [Q(630, 330)[1], Q(690, 60)[1]], c="#bbb", lw=1.6, z=6)   # lampka na gęsiej szyi
    # lampki paliwa
    for x in (150, 205, 265, 320, 580, 635, 685):
        jewel(ax, *Q(x, 400), 1.0)
    toggle(ax, *Q(738, 410))
    # przełączniki
    for x in (120, 160, 205, 250, 290, 330): toggle(ax, *Q(x, 510))
    circ(ax, *Q(372, 512), 0.9, fc="#bbb", ec=INK, lw=0.3, z=6)
    for x, y in ((125, 630), (240, 615), (675, 615), (815, 630), (560, 500), (600, 500)): toggle(ax, *Q(x, y), 1.2)
    for x in (630, 670, 710, 755, 800): circ(ax, *Q(x, 515), 0.8, fc="#bbb", ec=INK, lw=0.3, z=6)
    for x, y in ((240, 690), (690, 690)): circ(ax, *Q(x, y), 0.8, fc="#c0392b", ec="#ddd", lw=0.3, z=6)
    for x in (355, 555):
        a = Q(x - 25, 690); rect(ax, a[0], a[1], 50 / PXC, 85 / PXC, fc="#3a3a3a", ec="#bbb", lw=0.4, z=6)
        rect(ax, a[0] + 0.6, a[1] + 2.8, 50 / PXC - 1.2, 1.2, fc="#c0392b", ec="none", z=7)
    rect(ax, *Q(445, 570), 1.6, 3.5, fc="#444", ec="#bbb", lw=0.3, z=6)
    knob(ax, *Q(460, 610), 1.6); toggle(ax, *Q(455, 690))
    line(ax, [Q(420, 470)[0], Q(520, 470)[0]], [Q(420, 470)[1], Q(520, 470)[1]], c="#ddd", lw=2.0, z=7)
    line(ax, [Q(470, 470)[0], Q(470, 540)[0]], [Q(470, 470)[1], Q(470, 540)[1]], c="#ddd", lw=1.6, z=7)
    # dolny panel
    for x in (240, 290, 330, 375, 415, 460, 505, 550, 590, 635, 680): toggle(ax, *Q(x, 885))
    knob(ax, *Q(150, 870), 1.6); knob(ax, *Q(770, 870), 1.6)
    for x in (180, 460, 720): jewel(ax, *Q(x, 820), 0.9, "#7d6aa3")
    for x in (340, 380, 425, 465, 505, 550, 595): toggle(ax, *Q(x, 1000))
    knob(ax, *Q(165, 995), 1.6); knob(ax, *Q(775, 995), 1.6)
    for x in (262, 665): circ(ax, *Q(x, 1000), 1.4, fc="#222", ec="#bbb", lw=0.5, z=6);
    circ(ax, *Q(160, 1135), 1.3, fc="#222", ec="#bbb", lw=0.5, z=6); circ(ax, *Q(785, 1135), 1.3, fc="#222", ec="#bbb", lw=0.5, z=6)
    a = Q(130, 1270); rect(ax, a[0], a[1], 2.5, 3.5, fc="#ddd", ec=INK, lw=0.3, z=6)
    toggle(ax, *Q(790, 1260))
    # interkom
    plate(ax, Q(232, 1205), Q(415, 1085)); plate(ax, Q(518, 1205), Q(700, 1085))
    knob(ax, *Q(290, 1255), 1.8); knob(ax, *Q(645, 1255), 1.8); circ(ax, *Q(545, 1255), 0.8, fc="#bbb", ec=INK, lw=0.3, z=6)
    a = Q(445, 1310); rect(ax, a[0], a[1], 2.2, 9.5, fc="#ccc", ec=INK, lw=0.3, z=6)
    rect(ax, a[0] - 0.2, a[1] - 0.2, 2.6, 2.0, fc="#ddd", ec=INK, lw=0.4, z=7)
    ax.text(a[0] + 1.1, a[1] + 0.8, "PULL", fontsize=2.8, ha="center", va="center", zorder=8, weight="bold")
    # tabliczki opisowe (paski)
    for (x0, x1, y) in ((120, 395, 455), (535, 820, 455), (85, 855, 805), (85, 855, 945), (120, 395, 575), (535, 860, 575)):
        a = Q(x0, y); line(ax, [a[0] + 0.5, Q(x1, y)[0] - 0.5], [a[1] - 0.6, a[1] - 0.6], c="#bbb", lw=0.35, ls=(0, (1, 1)), z=6)
    for x in np.linspace(80, 850, 9):
        circ(ax, *Q(x, 1365), 0.3, fc="#999", ec="none", z=4)

def draw_ped_side(ax):
    """Bok pulpitu, z poziomo (dziób w lewo), h pionowo, cm względem podestu."""
    z1 = 46; base = 15; low = 30; sl = 20.5
    a = (z1, base + low); b = (z1 - sl / np.sqrt(2), base + low + sl / np.sqrt(2))
    poly(ax, [(0, 0), (z1, 0), (z1, base), (z1, base + low), b, (0, b[1]), (0, 0)], fc="#2a2a2a", ec=INK, lw=0.8, z=2)
    rect(ax, z1 - 1, 0, 1, base, fc="#1a1a1a", ec=INK, lw=0.4, z=3)
    for (x0, w, hh) in ((2, 10, 12), (13, 14, 11), (28, 3, 0)):
        if hh: rect(ax, x0, b[1], w, hh, fc="#333", ec=INK, lw=0.6, z=3)
    rect(ax, 14, b[1] + 11, 12, 1.0, fc="#888", ec=INK, lw=0.3, z=3)
    line(ax, [0, 0], [-2, b[1] + 15], c="#888", lw=0.4, ls=(0, (3, 2)), z=1)
    ax.text(-1, b[1] + 13, "lico tablicy\nz 300", fontsize=4.2, ha="right", va="top", color="#555")
    dim(ax, (0, -2), (z1, -2), -3, txt="46", k=1)
    dim(ax, (z1 + 2, 0), (z1 + 2, base), -0.01 + 3, txt="15", k=1)
    dim(ax, (z1 + 2, base), (z1 + 2, base + low), 3, txt="30", k=1)
    dim(ax, a, b, 3, txt="20,5", k=1)
    dim(ax, (-3, 0), (-3, b[1] + 12), 0, txt=f"{b[1]+12:.0f}", k=1)
    ax.text(z1 - 12, base + low + 4, "45°", fontsize=4.6, color=DIMC)

def draw_overhead_bottom(ax):
    """Kwadrant sufitowy od dołu (dziób u góry), cm; środek kadłuba x=0."""
    rect(ax, -6, 0, 12, 50, fc="#bfc3c7", ec=INK, lw=0.6, z=1)                              # belka środkowa osłony
    rect(ax, -11, 40, 22, 10, fc="#2a2a2a", ec=INK, lw=0.7, z=3)                           # sterowniki ARA
    for x in (-5.5, 5.5): circ(ax, x, 45, 3.2, fc="#3a3a3a", ec="#ccc", lw=0.4, z=4); knob(ax, x, 45, 1.5)
    rect(ax, -9, 28, 18, 11, fc="#444", ec=INK, lw=0.6, z=3)                               # płyta P (regulatory)
    for x in (-3.5, 3.5):
        rect(ax, x - 0.6, 26, 1.2, 10, fc="#bbb", ec=INK, lw=0.3, z=5)
        circ(ax, x, 26, 1.4, fc="#111", ec="#ddd", lw=0.3, z=6); ax.text(x, 26, "P", fontsize=4, color="white", ha="center", va="center", zorder=7, weight="bold")
    rect(ax, -11, 12, 22, 14, fc="#1e1e1e", ec=INK, lw=0.7, z=3)                           # kwadrant przepustnic
    for y in np.arange(13, 26, 1.2): line(ax, [-10, 10], [y, y], c="#555", lw=0.4, z=4)
    circ(ax, -12.5, 19, 1.4, fc="#333", ec="#ccc", lw=0.4, z=5); circ(ax, 13, 19, 2.0, fc="#555", ec="#ccc", lw=0.4, z=5)
    for y in np.arange(17.5, 21, 0.8): line(ax, [11.3, 14.7], [y, y], c="#999", lw=0.3, z=6)
    for x in (-3, 3):
        rect(ax, x - 0.6, 2, 1.2, 12, fc="#ccc", ec=INK, lw=0.3, z=5)
        ax.add_patch(Ellipse((x, 1.0), 3.0, 5.0, fc="#111", ec="#ddd", lw=0.4, zorder=6))
    ax.text(0, 52, "↑ DZIÓB", fontsize=5, ha="center", weight="bold")
    dim(ax, (-11, -4), (11, -4), 0, txt="22", k=1)
    dim(ax, (16, -1.5), (16, 50), 0, txt="51,5", k=1)

def draw_overhead_side(ax):
    """Bok kwadrantu: dziób w lewo, h w dół od dachu (cm, 0 = dach)."""
    rect(ax, -50, -2, 50, 2, fc="#bfc3c7", ec=INK, lw=0.6, z=1)
    rect(ax, -50, -10, 10, 8, fc="#2a2a2a", ec=INK, lw=0.6, z=3)
    rect(ax, -39, -8, 11, 6, fc="#444", ec=INK, lw=0.6, z=3)
    rect(ax, -26, -12, 14, 10, fc="#1e1e1e", ec=INK, lw=0.6, z=3)
    piv = (-19, -9)
    for ang, c, lab in ((-110, "#bbb", ""), (-70, "#bbb", ""), (-90, INK, "")):
        t = np.radians(ang)
        L_ = 28
        e = (piv[0] + L_ * np.cos(t), piv[1] + L_ * np.sin(t))
        line(ax, [piv[0], e[0]], [piv[1], e[1]], c=c, lw=1.4 if c == INK else 0.8, z=5, ls="-" if c == INK else (0, (3, 2)))
        ax.add_patch(Ellipse(e, 3.2, 5.0, angle=ang + 90, fc="#111" if c == INK else "none", ec=c, lw=0.5, zorder=6))
    ax.add_patch(Arc(piv, 2 * 31, 2 * 31, theta1=-112, theta2=-68, color=DIMC, lw=0.5, zorder=4))
    ax.text(piv[0] - 13, piv[1] - 31, "pełny gaz\n(do przodu)", fontsize=4.2, color=DIMC, ha="center")
    ax.text(piv[0] + 13, piv[1] - 31, "zamknięte\n(do tyłu)", fontsize=4.2, color=DIMC, ha="center")
    piv2 = (-33, -7)
    for ang in (-100, -80):
        t = np.radians(ang); e = (piv2[0] + 11 * np.cos(t), piv2[1] + 11 * np.sin(t))
        line(ax, [piv2[0], e[0]], [piv2[1], e[1]], c=INK, lw=1.0, z=5)
        circ(ax, *e, 1.4, fc="#111", ec="#ddd", lw=0.4, z=6)
    ax.text(-50, 1.5, "dach (h 427) — belka środkowa osłony", fontsize=4.3, va="bottom")
    dim(ax, (-55, 0), (-55, -37 - 0.0), 0, txt="39", k=1)
    ax.text(-38, -22, "regulatory\nP", fontsize=4.2, ha="center")

def draw_trim(ax):
    """Trymery z boku (od lewej, dziób w lewo), cm od podestu i od osi wolantów."""
    rect(ax, -12, 0, 24, 20, fc="#3a3a3a", ec=INK, lw=0.7, z=2, r=2)
    for r, c, lw in ((15, INK, 1.6), (11, "#555", 1.2)):
        circ(ax, 0, 31, r, fc="none", ec=c, lw=lw, z=4)
    for k in range(6):
        t = np.radians(k * 60)
        line(ax, [0, 15 * np.cos(t)], [31, 31 + 15 * np.sin(t)], c="#444", lw=0.9, z=3)
    circ(ax, 0, 31, 2.2, fc="#888", ec=INK, lw=0.5, z=5)
    for k in range(12):
        t = np.radians(k * 30)
        circ(ax, 15 * np.cos(t), 31 + 15 * np.sin(t), 0.5, fc="#eee", ec="none", z=6)
    rect(ax, 10, 18, 7, 4, fc="#e9e4d2", ec=INK, lw=0.3, z=5)
    ax.text(13.5, 20, "NOSE\nDOWN", fontsize=2.8, ha="center", va="center", zorder=6)
    ax.annotate("", xy=(-14, 38), xytext=(-8, 45), arrowprops=dict(arrowstyle="-|>", color=DIMC, lw=0.6, mutation_scale=5))
    ax.text(-29, 47, "do przodu =\nnos w dół (C)", fontsize=4.2, color=DIMC)
    dim(ax, (-15, -3), (15, -3), 0, txt="Ø30 SW", k=1)
    dim(ax, (20, 0), (20, 31), 0, txt="31", k=1)
    dim(ax, (-12, 49), (12, 49), 0, txt="24 obudowa", k=1)
    rect(ax, -30, -1.5, 60, 1.5, fc=COL["wood"], ec=INK, lw=0.5, z=1)

def K6():
    fig, bg = sheet("K-6", "Kokpit — pulpit środkowy, kwadrant sufitowy, koła trymerów",
                    "Pulpit wg AN rys. 16 (PBM-5, 35 poz.), kwadrant wg rys. 22, trymery wg rys. 14. Wymiary w cm.", "1:5 i 1:10 (A3)")
    ax = view(fig, 16, 112, (-31, 31), (-9, 72), 5, unit=0.01, title="Pulpit — lico (widok od pilotów, rozwinięte)", bg=bg)
    draw_ped_face(ax)
    items = []
    for n, pl, x, y, c in PED:
        cx, cy = Q(x, y)
        if n in (1, 20):
            items.append((n, c, cx, cy, 8 if n == 1 else -3, 69.5)); continue
        side = -27 if (x < 467 or n in (15, 18)) and n not in (12, 19, 29) else 27
        items.append((n, c, cx, cy, side, cy))
    for side in (-27, 27):
        grp = sorted([it for it in items if it[4] == side], key=lambda t: -t[5])
        last = 1e9
        for n, c, cx, cy, tx, ty in grp:
            ty = min(ty, last - 3.0); last = ty
            tag(ax, cx, cy, str(n), c, tx, ty, fs=4.4, rmm=2.1)
    for n, c, cx, cy, tx, ty in items:
        if n in (1, 20): tag(ax, cx, cy, str(n), c, tx, ty, fs=4.4, rmm=2.1)
    dim(ax, (Q(60, 0)[0], -9), (Q(870, 0)[0], -9), 0, txt="42,6", k=1)
    dim(ax, (Q(870, 0)[0] + 2, 0), (Q(870, 0)[0] + 2, Q(0, 760)[1]), 0, txt="30 (pion)", k=1)
    dim(ax, (Q(870, 0)[0] + 2, Q(0, 760)[1]), (Q(870, 0)[0] + 2, Q(0, 355)[1]), 0, txt="21,3 (45°)", k=1)
    ax2 = view(fig, 95, 30, (-8, 56), (-8, 62), 10, unit=0.01, title="Pulpit — bok, 1:10 (dziób w lewo)", bg=bg)
    draw_ped_side(ax2)
    ax3 = view(fig, 160, 200, (-20, 20), (-8, 56), 10, unit=0.01, title="Kwadrant — od dołu, 1:10", bg=bg)
    draw_overhead_bottom(ax3)
    tag(ax3, 0, 45, "K16", "B", -16, 46); tag(ax3, 0, 19, "K15", "A", -16, 30)
    ax4 = view(fig, 212, 205, (-62, 12), (-48, 6), 10, unit=0.01, title="Kwadrant — bok, zakres dźwigni (C), 1:10", bg=bg)
    draw_overhead_side(ax4)
    ax5 = view(fig, 160, 112, (-30, 30), (-6, 54), 10, unit=0.01, title="Koło trymera SW — bok, 1:10", bg=bg)
    draw_trim(ax5)
    tag(ax5, 0, 46, "K14", "A", 25, 50)
    # tabela pulpitu
    rows = [(str(n), pl, c) for n, pl, x, y, c in PED]
    bg.text(300, 283, "Pulpit — wykaz (AN rys. 16)", fontsize=6.6, weight="bold", va="top")
    yy = table(bg, 300, 279.5, ["Nr", "Element", "P."], rows, [7, 96, 6], fs=4.0, rh=3.15, conf_col=2)
    note(bg, 228, 178, (
        "Kwadrant sufitowy (AN rys. 22, 2.a.(2)–(3))\n"
        "• 2 dźwignie przepustnic z gałkami, długość regulowana (A)\n"
        "• 2 dźwignie regulatorów obrotów „P” za przepustnicami (A)\n"
        "• sprzęgło zwalniające tarcie po lewej, pokrętło tarcia\n"
        "   po prawej (A); sterowniki ARA z przodu (B dla PBM-3D)\n"
        "• wymiary i zakres ruchu dźwigni ±20° — C\n"
        "• połączone linkami z identycznym kwadrantem nad\n"
        "   mechanikiem (A, AN 2.b.(1)(e))\n\n"
        "Trymery (AN rys. 14, 2.a.(1)(d))\n"
        "• 3 koła o osiach poprzecznych między fotelami: SW i lotki\n"
        "   przy pilocie, SK przy 2. pilocie (A). Ø i obudowa — B ze zdjęcia.\n"
        "• SW działa jako „leading tab” 0,4:1 — do modelu lotu.\n\n"
        "Kolory: pulpit, skrzynki, kwadrant — czarny matowy (A, zdjęcia);\n"
        "tabliczki białe/kremowe na czarnym; dźwignie aluminium."), fs=4.7)
    save(fig, OUT + "K-6_pulpit_kwadrant_trymery.png")

if __name__ == "__main__":
    K6()
