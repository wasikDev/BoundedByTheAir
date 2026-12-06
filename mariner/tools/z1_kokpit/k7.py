# -*- coding: utf-8 -*-
import sys; sys.path.insert(0, __import__("os").path.dirname(__import__("os").path.abspath(__file__)))
from views import *
from sheets import OUT, note, table

TUBE = "#4c5560"
def tube(ax, xs, ys, w=2.5):
    lw = w * ax._mm * 72 / 25.4 / 1.0
    ax.plot(xs, ys, c=TUBE, lw=lw * 0.01 * 100 / 100, solid_capstyle="round", zorder=4)

def seat_side(ax):
    # cm: x = z wstecz od przedniej krawędzi siedziska (dziób w lewo), y = h nad podestem
    rect(ax, -5, -1.5, 70, 1.5, fc=COL["wood"], ec=INK, lw=0.5, z=1)
    for xs, ys in (([3, 3], [0, 43]), ([43, 45], [0, 41]), ([0, 43, 52], [44, 41, 103]), ([3, 45], [14, 14])):
        line(ax, xs, ys, c=TUBE, lw=2.2, z=4)
    rect(ax, -2, -0.5, 52, 2, fc=COL["metal"], ec=INK, lw=0.4, z=3)            # prowadnice
    poly(ax, [(0, 41.5), (43, 38), (43, 46), (1, 49)], fc=COL["cush"], ec=INK, lw=0.6, z=5)
    poly(ax, [(43, 40), (52, 102), (59, 102), (50, 40)], fc=COL["cush"], ec=INK, lw=0.6, z=5)
    rect(ax, 61, 40, 1.0, 80, fc=COL["armor"], ec=INK, lw=0.6, z=5)
    for yy in (45, 110): line(ax, [52, 61], [yy, yy], c=TUBE, lw=1.2, z=4)
    line(ax, [44, 30, 15], [43, 46, 46], c="#8a6d3b", lw=1.4, z=6)                # pas biodrowy
    ax.text(16, 48, "pas biodrowy (C)", fontsize=4.2, color="#6b4f1d")
    circ(ax, 43, 45, 1.0, fc="#c0392b", ec="none", z=7)
    ax.text(44, 47.5, "SRP", fontsize=4.4, color="#c0392b")
    ax.annotate("", xy=(48, 30), xytext=(48, 22), arrowprops=dict(arrowstyle="<|-|>", color=DIMC, lw=0.5, mutation_scale=4))
    ax.text(49.5, 26, "±7,5\nregulacja\nwys. (C)", fontsize=4.0, color=DIMC, va="center")
    dim(ax, (0, 0), (43, 0), -5, txt="43", k=1)
    dim(ax, (43, 0), (62, 0), -5, txt="19", k=1)
    dim(ax, (-3, 0), (-3, 45), 0, txt="45", k=1)
    dim(ax, (-3, 45), (-3, 103), 0, txt="58", k=1)
    dim(ax, (66, 40), (66, 120), 0, txt="80 pancerz", k=1)
    ax.text(52, 105, "10°", fontsize=4.4, color=DIMC)

def seat_front(ax):
    rect(ax, -30, -1.5, 60, 1.5, fc=COL["wood"], ec=INK, lw=0.5, z=1)
    for x in (-21, 21): line(ax, [x, x], [0, 41], c=TUBE, lw=2.2, z=4)
    line(ax, [-21, 21], [14, 14], c=TUBE, lw=1.6, z=4)
    rect(ax, -23, 40, 46, 8, fc=COL["cush"], ec=INK, lw=0.6, z=5, r=2)
    rect(ax, -25, 48, 50, 55, fc=COL["cush"], ec=INK, lw=0.6, z=3, r=3)
    for yy in (60, 72, 84, 96): line(ax, [-23, 23], [yy, yy], c="#5f5236", lw=0.4, z=4, ls=(0, (2, 1.5)))
    rect(ax, -25, 103, 50, 17, fc=COL["armor"], ec=INK, lw=0.6, z=2)
    ax.text(0, 112, "pancerz (za oparciem)", fontsize=4.2, color="white", ha="center", zorder=3)
    dim(ax, (-23, 0), (23, 0), -5, txt="46", k=1)
    dim(ax, (-25, 122), (25, 122), 0, txt="50", k=1)

def column_side(ax):
    rect(ax, -30, -1.5, 60, 1.5, fc=COL["wood"], ec=INK, lw=0.5, z=1)
    rect(ax, -8, -14, 16, 12, fc="#ddd", ec=INK, lw=0.4, z=1, ls=(0, (3, 2)))
    ax.text(0, -8, "wał SW pod podłogą", fontsize=4.0, ha="center", va="center")
    circ(ax, 0, -8, 1.5, fc=INK, z=2)
    for ang, c, ls in ((0, INK, "-"), (14, "#999", (0, (3, 2))), (-14, "#999", (0, (3, 2)))):
        t = np.radians(ang)
        pts = [(0, -8), (0, 50), (4, 68), (10, 75)]
        R = np.array([[np.cos(t), np.sin(t)], [-np.sin(t), np.cos(t)]])
        P_ = [tuple(R @ (np.array(p) - np.array([0, -8])) + np.array([0, -8])) for p in pts]
        line(ax, [p[0] for p in P_], [p[1] for p in P_], c=c, lw=2.4 if c == INK else 0.8, z=4, ls=ls)
        if c == INK:
            rect(ax, P_[-1][0] - 0.5, P_[-1][1] - 20, 3, 40, fc=COL["blk"], ec=INK, lw=0.5, z=5)
            circ(ax, P_[-1][0] + 1, P_[-1][1], 3.5, fc="#888", ec=INK, lw=0.5, z=6)
    rect(ax, -7, 0, 14, 5, fc=COL["metal"], ec=INK, lw=0.5, z=3)
    ax.text(-26, 70, "← do przodu: nos w dół\n   do tyłu: nos w górę", fontsize=4.2, color=DIMC)
    ax.text(-26, 62, "wychylenie ±14° (C)", fontsize=4.2, color=DIMC)
    dim(ax, (16, 0), (16, 75), 0, txt="75 do osi wolantu", k=1)
    dim(ax, (6, 55), (14, 55), 0, txt="10", k=1)

def column_front(ax):
    rect(ax, -30, -1.5, 60, 1.5, fc=COL["wood"], ec=INK, lw=0.5, z=1)
    line(ax, [0, 0], [0, 70], c="#3d3d3d", lw=2.6, z=3)
    rect(ax, -7, 0, 14, 5, fc=COL["metal"], ec=INK, lw=0.5, z=3)
    circ(ax, 0, 75, 20, fc="none", ec=INK, lw=2.4, z=4)
    circ(ax, 0, 75, 18, fc="none", ec="#666", lw=0.4, z=4)
    for a in (195, -15):
        t = np.radians(a); line(ax, [0, 19 * np.cos(t)], [75, 75 + 19 * np.sin(t)], c=INK, lw=1.4, z=4)
    circ(ax, 0, 75, 4, fc="#888", ec=INK, lw=0.5, z=5)
    rect(ax, -2.5, 72, 5, 2.4, fc="#e9e4d2", ec=INK, lw=0.3, z=6)
    for x in (-15, 15): circ(ax, x, 86, 1.2, fc="#c0392b", ec=INK, lw=0.3, z=6)
    ax.text(0, 99, "przyciski na wolancie (C): mikrofon L, zrzut bomb/torpedy P", fontsize=4.0, ha="center")
    ax.add_patch(Arc((0, 75), 50, 50, theta1=60, theta2=120, color=DIMC, lw=0.5, zorder=4))
    ax.text(0, 101.5 - 0.5 + 0.0, "", fontsize=1)
    ax.text(14, 99 - 6, "obrót ±90° (C)", fontsize=4.0, color=DIMC)
    dim(ax, (-20, 50), (20, 50), 0, txt="Ø40", k=1)
    dim(ax, (-3, -4), (3, -4), 0, txt="Ø6", k=1)

def pedals(ax):
    rect(ax, -25, -1.5, 55, 1.5, fc=COL["wood"], ec=INK, lw=0.5, z=1)
    rect(ax, -25, -12, 55, 10, fc="#efeee8", ec="#bbb", lw=0.3, z=0)
    circ(ax, 5, -5, 1.6, fc=INK, z=3)
    ax.text(12, -8, "oś pod podestem, zderzaki SK\nna belkach podestu (A, AN)", fontsize=4.0, va="center")
    for ang, c in ((0, INK), (12, "#999"), (-12, "#999")):
        t = np.radians(ang)
        e = (5 - 30 * np.sin(t) - 0.0, -5 + 30 * np.cos(t))
        line(ax, [5, e[0]], [-5, e[1]], c=c, lw=1.6 if c == INK else 0.7, z=4, ls="-" if c == INK else (0, (3, 2)))
        if c == INK:
            poly(ax, [(e[0] - 3, e[1] - 10), (e[0], e[1] + 12), (e[0] + 2.5, e[1] + 11.5), (e[0] - 0.5, e[1] - 10.5)], fc=COL["metal"], ec=INK, lw=0.6, z=5)
            for k in range(5): line(ax, [e[0] - 2.4 + k * 0.6, e[0] + 0.1 + k * 0.6], [e[1] - 8 + k * 4, e[1] - 8 + k * 4 + 0.5], c="#555", lw=0.4, z=6)
    dim(ax, (-10, 0), (-10, 37), 0, txt="37", k=1)
    dim(ax, (-3, 39), (3, 39), 0, txt="9", k=1)
    ax.text(-24, 40, "skok ±12° (C)\nnieregulowane (A)", fontsize=4.2, color=DIMC)

def pedals_top(ax):
    for x in (-15, 15):
        rect(ax, x - 4.5, -12, 9, 24, fc=COL["metal"], ec=INK, lw=0.6, z=3)
        for k in range(6): line(ax, [x - 3.5, x + 3.5], [-9 + k * 3.6, -9 + k * 3.6], c="#555", lw=0.4, z=4)
    line(ax, [-15, 15], [-14, -14], c=INK, lw=1.2, z=2)
    dim(ax, (-15, 15), (15, 15), 0, txt="30 rozstaw", k=1)
    dim(ax, (-19.5, -17), (-10.5, -17), 0, txt="9", k=1)
    dim(ax, (22, -12), (22, 12), 0, txt="24", k=1)

def K7():
    fig, bg = sheet("K-7", "Kokpit — fotel pilota, kolumna sterowa z wolantem, pedały",
                    "Fotel 2. pilota lustrzany. Rama rurowa wg AN rys. 18/19; wymiary rekonstrukcja wg ergonomii 175 cm.", "1:10 (A3)")
    a = view(fig, 16, 140, (-8, 72), (-10, 128), 10, unit=0.01, title="Fotel — bok", bg=bg); seat_side(a)
    tag(a, 20, 45, "K05", "B", 10, 70); tag(a, 61.5, 80, "K07", "A", 68, 100) if False else tag(a, 61.5, 80, "K07", "A", 70, 90)
    b = view(fig, 104, 140, (-32, 32), (-10, 128), 10, unit=0.01, title="Fotel — od przodu", bg=bg); seat_front(b)
    c = view(fig, 180, 150, (-30, 30), (-16, 105), 10, unit=0.01, title="Kolumna sterowa — bok", bg=bg); column_side(c)
    tag(c, 0, 40, "K09", "A", -18, 40)
    d = view(fig, 250, 150, (-30, 30), (-6, 105), 10, unit=0.01, title="Wolant — od pilota", bg=bg); column_front(d)
    e = view(fig, 180, 60, (-26, 32), (-14, 46), 10, unit=0.01, title="Pedał — bok", bg=bg); pedals(e)
    tag(e, 5, 25, "K11", "A", 25, 30)
    f = view(fig, 250, 66, (-25, 28), (-20, 20), 10, unit=0.01, title="Pedały — z góry", bg=bg); pedals_top(f)
    note(bg, 16, 128, (
        "Uwagi\n"
        "1. Fotel: rama z rur Ø 2,5 (A ze zdjęć AN rys. 18/19 — widoczna rama rurowa), siedzisko kubełkowe z poduszką,\n"
        "   oparcie pochylone 10°, pancerz 50 × 80 za oparciem (A: AN s.3 „two pieces of armor plate behind the pilot's and\n"
        "   co-pilot's seats”). Wymiary, regulacja i pas — C (typowe fotele US Navy 1943–44).\n"
        "2. Kolumna: rura Ø 6, oś obrotu w wale steru wysokości pod podłogą podestu, ograniczniki regulowane pod\n"
        "   podłogą (A: AN 2.a.(1)(a)). Wolant obrotowy, ograniczniki nieregulowane (A). Kształt wolantu: koło z 2 szprychami\n"
        "   (B, zdjęcie rys. 18/19). Przyciski — C.\n"
        "3. Pedały: nieregulowane (A), zderzaki SK na belkach podestu za prawym pedałem pilota i lewym 2. pilota (A).\n"
        "   Pedały stojące na osi pod podłogą — C (Z1 v2/K-1 wcześniej: wiszące; poprawione).\n"
        "4. Kolory: rama fotela i kolumna — Interior Green (B); poduszki — tkanina khaki (C); wolant — czarny (B);\n"
        "   pedały — goły aluminium z czarną nakładką antypoślizgową (C); pancerz — nielakierowany szary (C).\n"
        "5. Do gry: wolant = WHEEL_pilot (pivot w osi kolumny, obrót wokół osi z), kolumna = COLUMN_pilot (pivot w wale,\n"
        "   obrót wokół osi x), pedały = PEDAL_L/R_pilot (pivot w osi pod podłogą)."), fs=4.8)
    save(fig, OUT + "K-7_fotel_kolumna_pedaly.png")

if __name__ == "__main__":
    K7()
