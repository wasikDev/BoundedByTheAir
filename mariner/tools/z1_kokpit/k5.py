# -*- coding: utf-8 -*-
import sys; sys.path.insert(0, __import__("os").path.dirname(__import__("os").path.abspath(__file__)))
from views import *
from sheets import OUT, note, table

PX = 10.76
def P(x, y): return ((x - 717.5) / PX, (730 - y) / PX)
def D(d): return d / PX

# nr, PL, EN, x, y, średnica px (0 = specjalny), pewność
INS = [
 (1, "Prędkościomierz", "Airspeed Indicator", 115, 350, 80, "A"),
 (2, "Sztuczny horyzont", "Gyro Horizon", 250, 350, 110, "A"),
 (3, "Wariometr", "Rate of Climb Indicator", 360, 340, 85, "A"),
 (4, "Wskaźnik wysokościomierza radiowego", "Radio Altimeter Indicator", 452, 345, 80, "B"),
 (5, "Zegar", "Clock", 595, 225, 85, "A"),
 (6, "Żyrokompas (autopilot)", "Gyro Compass", 630, 375, 110, "B"),
 (7, "Podwójny manometr ciśnienia ładowania", "Dual Manifold Pressure Gage", 690, 225, 85, "A"),
 (8, "Podwójny obrotomierz z synchroskopem", "Dual Tachometer and Syncroscope", 780, 225, 85, "A"),
 (9, "Wskaźnik położenia klap", "Wing Flap Position Indicator", 865, 225, 55, "A"),
 (10, "Wskaźnik podciśnienia", "Vacuum Gage", 855, 350, 50, "A"),
 (11, "Lampki wysokościomierza radiowego", "Radio Altimeter Indicator Lights", 950, 355, 0, "B"),
 (12, "Prędkościomierz (2. pilot)", "Airspeed Indicator", 1010, 345, 85, "A"),
 (13, "Wysokościomierz (2. pilot)", "Altimeter", 1010, 465, 85, "A"),
 (14, "Sztuczny horyzont (2. pilot)", "Gyro Horizon", 1115, 355, 100, "A"),
 (15, "Wariometr (2. pilot)", "Rate of Climb Indicator", 1230, 345, 85, "A"),
 (16, "Zakrętomierz z chyłomierzem (2. pilot)", "Turn and Bank Indicator", 1320, 400, 80, "A"),
 (17, "Lampka radiolatarni znacznikowej", "Marker Beacon Indicator", 1315, 325, 25, "B"),
 (18, "Wskaźnik lądowania bez widoczności", "Blind Landing Indicator", 110, 570, 85, "B"),
 (19, "Wysokościomierz", "Altimeter", 108, 465, 80, "A"),
 (20, "Przełącznik progu wysokościomierza radiowego", "Radio Altimeter Limit Switch", 215, 465, 80, "B"),
 (21, "Zdalny wskaźnik kompasu", "Remote Reading Compass Indicator", 315, 465, 85, "B"),
 (22, "Ręczny przełącznik drzwi komór bombowych", "Manual Bomb Bay Door Selector", 325, 685, 0, "B"),
 (23, "Zakrętomierz z chyłomierzem", "Turn and Bank Indicator", 440, 465, 85, "A"),
 (24, "Ręczny awaryjny zrzut z komór bombowych", "Manual Bomb Bay Jettison Control", 465, 700, 0, "B"),
 (25, "Wskaźnik radiokompasu", "Radio Compass Indicator", 440, 570, 85, "B"),
 (26, "Przełącznik blokady żyroskopów autopilota", "Auto Pilot Caging Switch", 632, 460, 40, "B"),
 (27, "Zawory prędkości serw autopilota (3)", "Servo Speed Control Valves", 727, 525, 0, "B"),
 (28, "Sztuczny horyzont autopilota", "Auto Pilot Artificial Horizon", 765, 375, 110, "B"),
 (29, "Gałka blokady autopilota", "Auto Pilot Caging Knob", 815, 460, 40, "B"),
 (30, "Termometr powietrza zewnętrznego", "Electric Air Temperature Indicator", 1012, 555, 75, "B"),
 (31, "Manometr oleju", "Oil Pressure Gage", 1110, 555, 75, "A"),
 (32, "Zdalny wskaźnik kompasu (2. pilot)", "Remote Reading Compass Indicator", 1120, 465, 85, "B"),
 (33, "Kompas magnetyczny Mk 9", "Mark 9 Compass", 1295, 550, 0, "B"),
]

def dial(ax, x, y, r, kind="std"):
    sq = r * 1.06
    rect(ax, x - sq, y - sq, 2 * sq, 2 * sq, fc="#1a1a1a", ec="#555", lw=0.4, z=4, r=r * 0.15)
    for dx, dy in ((-1, -1), (-1, 1), (1, -1), (1, 1)):
        circ(ax, x + dx * sq * 0.82, y + dy * sq * 0.82, r * 0.07, fc="#999", ec="none", z=5)
    circ(ax, x, y, r, fc="#0e0e0e", ec="#bbb", lw=0.6, z=5)
    circ(ax, x, y, r * 0.93, fc="#151515", ec="none", z=5)
    for a in np.linspace(225, -45, 11):
        t = np.radians(a)
        line(ax, [x + r * 0.78 * np.cos(t), x + r * 0.90 * np.cos(t)], [y + r * 0.78 * np.sin(t), y + r * 0.90 * np.sin(t)], c="#eee", lw=0.5, z=6)
    if kind == "hor":
        poly(ax, [(x - r * 0.8, y - 0.05 * r), (x + r * 0.8, y - 0.05 * r), (x + r * 0.6, y - r * 0.6), (x - r * 0.6, y - r * 0.6)], fc="#3a3a3a", ec="none", z=6)
        line(ax, [x - r * 0.55, x - r * 0.12, x, x + r * 0.12, x + r * 0.55], [y, y, y - r * 0.1, y, y], c="#f0f0f0", lw=0.9, z=7)
    else:
        line(ax, [x, x + r * 0.62 * np.cos(np.radians(70))], [y, y + r * 0.62 * np.sin(np.radians(70))], c="#f5f5f5", lw=0.8, z=7)
        circ(ax, x, y, r * 0.07, fc="#ddd", ec="none", z=7)

def K5():
    fig, bg = sheet("K-5", "Kokpit — tablica przyrządów pilotów (widok z przodu, 33 pozycje)",
                    "Układ wg AN 01-35ED-1 rys. 15 (PBM-5, 1944). Skala z zegara 3⅛″ = Ø 7,9 cm. Wymiary w cm.", "1:5 (A3)")
    xr = (-68, 68); yr = (-9.5, 62)
    ax = view(fig, 14, 128, xr, yr, 5, unit=0.01, title="Widok z przodu (od pilotów). Wymiary w cm; współrzędne od lewej krawędzi i dolnej krawędzi paska", bg=bg)
    # obrys
    L = [P(35, 640), P(35, 285), P(50, 270), P(330, 270), P(360, 200), P(420, 150), P(515, 125), P(930, 125),
         P(1020, 150), P(1080, 200), P(1110, 270), P(1380, 270), P(1400, 290), P(1400, 640), P(930, 640), P(930, 605),
         P(515, 605), P(515, 645), P(510, 730), P(35, 730)]
    poly(ax, L, fc="#2a2a2a", ec=INK, lw=1.0, z=2)
    # podział na sekcje (szwy)
    for a, b in ((P(515, 125), P(515, 605)), (P(930, 125), P(930, 640)), (P(35, 645), P(510, 645))):
        line(ax, [a[0], b[0]], [a[1], b[1]], c="#777", lw=0.6, z=3)
    # podtablica autopilota i płytka zaworów
    a0 = P(565, 490); a1 = P(890, 310)
    rect(ax, a0[0], a0[1], a1[0] - a0[0], a1[1] - a0[1], fc="#333", ec="#888", lw=0.5, z=3, r=1.2)
    b0 = P(640, 565); b1 = P(815, 490)
    rect(ax, b0[0], b0[1], b1[0] - b0[0], b1[1] - b0[1], fc="#333", ec="#888", lw=0.5, z=3, r=0.8)
    # wkręty mocujące
    for (x, y) in [(60, 300), (290, 285), (60, 525), (500, 425), (500, 625), (60, 625), (950, 285), (1390, 300), (950, 520), (1390, 520), (950, 625), (1390, 625), (535, 140), (915, 140), (535, 590), (915, 590), (580, 290), (735, 290), (870, 290), (540, 340), (540, 460), (905, 340), (905, 460), (690, 325), (720, 325)]:
        c = P(x, y); circ(ax, c[0], c[1], 0.45, fc="#9a9a9a", ec="none", z=4)
    # lampy UV (otwory)
    for x in (465, 965):
        c = P(x, 210); circ(ax, c[0], c[1], D(45) / 2, fc="#5b4a7a", ec="#bbb", lw=0.6, z=4)
        circ(ax, c[0], c[1], D(45) / 3, fc="#7d6aa3", ec="none", z=5)
    # tabliczki
    for (x0, y0, x1, y1, t) in [(75, 395, 160, 420, ""), (175, 560, 285, 605, "WARNING"), (285, 535, 385, 605, "CAUTION"),
                                 (985, 395, 1060, 415, ""), (1115, 595, 1215, 625, ""), (50, 655, 165, 720, "CHECK-OFF"),
                                 (175, 655, 285, 720, "CHECK-OFF"), (835, 380, 880, 430, "")]:
        a = P(x0, y1); b = P(x1, y0)
        rect(ax, a[0], a[1], b[0] - a[0], b[1] - a[1], fc="#e9e4d2", ec="#555", lw=0.4, z=5)
        for k in range(1, 5):
            yy = a[1] + (b[1] - a[1]) * k / 5
            line(ax, [a[0] + 0.5, b[0] - 0.5], [yy, yy], c="#888", lw=0.3, z=5.5)
        if t: ax.text((a[0] + b[0]) / 2, b[1] - 0.8, t, fontsize=3.5, ha="center", va="top", weight="bold", zorder=6)
    for n, pl, en, x, y, d, c in INS:
        cx, cy = P(x, y)
        if d >= 45:
            dial(ax, cx, cy, D(d) / 2, "hor" if n in (2, 14, 28) else "std")
        elif d > 0:
            circ(ax, cx, cy, D(d) / 2, fc="#555", ec="#ccc", lw=0.5, z=5)
        elif n == 11:
            rect(ax, cx - 0.9, cy - 2.8, 1.8, 5.6, fc="#222", ec="#aaa", lw=0.4, z=5)
            for k in (-1.8, 0, 1.8): circ(ax, cx, cy + k, 0.6, fc=("#c0392b", "#f1c40f", "#27ae60")[int(k / 1.8) + 1], ec="none", z=6)
        elif n == 22:
            poly(ax, [P(300, 690), P(325, 655), P(360, 665), P(345, 700)], fc="#666", ec="#ccc", lw=0.4, z=5)
            line(ax, [P(325, 685)[0], P(300, 665)[0]], [P(325, 685)[1], P(300, 665)[1]], c="#ddd", lw=1.2, z=6)
            circ(ax, *P(300, 665), 1.2, fc="#ddd", ec=INK, lw=0.3, z=6)
        elif n == 24:
            ax.add_patch(Ellipse(P(465, 700), D(95), D(20), fc="#ddd", ec=INK, lw=0.4, zorder=6))
            circ(ax, *P(465, 688), 1.3, fc="#333", ec="#ddd", lw=0.3, z=6)
        elif n == 27:
            for xx in (670, 727, 785):
                circ(ax, *P(xx, 540), D(35) / 2, fc="#555", ec="#ccc", lw=0.5, z=5)
                circ(ax, *P(xx, 505), D(22) / 2, fc="#ddd", ec=INK, lw=0.3, z=5)
        elif n == 33:
            a = P(1255, 610); b = P(1340, 490)
            rect(ax, a[0], a[1], b[0] - a[0], b[1] - a[1], fc="#111", ec="#aaa", lw=0.5, z=5)
            rect(ax, a[0] + 0.8, b[1] - 4.5, b[0] - a[0] - 1.6, 3.6, fc="#c9c3a8", ec="none", z=6)
        if n in (26, 29):
            circ(ax, cx, cy, D(d) / 2 * 0.6, fc="#888", ec="none", z=6)
    # numery (kółka)
    pos_lab = {}
    for n, pl, en, x, y, d, c in INS:
        cx, cy = P(x, y)
        r = max(D(d) / 2 if d else 3.0, 2.2)
        top_ = n in (1, 2, 3, 4, 5, 7, 8, 9, 10, 12, 14, 15, 16, 17, 6)
        if n in (5, 7, 8, 9): ty = 61
        elif n in (1, 2, 3, 4, 12, 14, 15, 16, 17, 10, 6, 11): ty = 52 if n not in (6, 10) else 53.5
        else: ty = -3.2
        tx = cx
        if n == 6: tx = cx - 3
        if n == 10: tx = cx + 2
        if n == 11: tx = cx - 3; ty = 57
        if n == 13: tx = cx - 4
        if n == 16: tx = cx + 2; ty = 57
        if n == 17: ty = 52
        if n == 28: tx = cx - 1
        if n == 27: tx = cx
        if n == 19: tx = cx - 2
        if n == 18: tx = cx - 6
        if n == 20: tx = cx + 1
        if n == 25: tx = -18.5
        if n == 24: tx = -23.5
        if n == 23: tx = -28.5
        if n == 22: tx = -34.5
        if n == 21: tx = -40.0
        if n == 20: tx = -46.0
        if n == 30: tx = 27.0
        if n == 31: tx = 34.5
        if n == 32: tx = 40.5
        tag(ax, cx, cy + (r if ty > cy else -r) * 0.9 if d else cy, str(n), c, tx, ty, fs=4.6, rmm=2.4)
    # wymiary
    dim(ax, P(35, 730), P(1400, 730), -16, txt="127")
    dim(ax, P(35, 730), P(515, 730), -11, txt="44,6")
    dim(ax, P(515, 730), P(930, 730), -11, txt="38,6")
    dim(ax, P(930, 730), P(1400, 730), -11, txt="43,7")
    dim(ax, P(1400, 730), P(1400, 125), -6, txt="56,2")
    dim(ax, P(1400, 730), P(1400, 270), -2.5, txt="42,8")
    dim(ax, P(35, 730), P(35, 640), 3, txt="8,4")
    # tabela
    rows = [(str(n), pl, en, f"{D(d):.1f}" if d >= 45 else ("—" if d == 0 else f"{D(d):.1f}"), f"{P(x,y)[0]+63.5:.0f} / {P(x,y)[1]:.0f}", c) for n, pl, en, x, y, d, c in INS]
    bg.text(286, 283, "Wykaz przyrządów (AN rys. 15)", fontsize=6.8, weight="bold", va="top")
    table(bg, 286, 279.5, ["Nr", "Przyrząd", "Nazwa w AN", "Ø", "x / h", "P."], rows, [6, 50, 41, 7, 13, 6], fs=3.9, rh=3.15, conf_col=5)
    # detal przyrządu 3 1/8
    a = view(fig, 16, 54, (-6, 6), (-6, 6), 2, unit=0.01, title="D3  Przyrząd 3⅛″ (1:2)", bg=bg)
    dial(a, 0, 0, 3.97)
    dim(a, (-3.97, -5.0), (3.97, -5.0), 0, txt="Ø 7,9 (3⅛″)")
    dim(a, (-4.2, 4.6), (4.2, 4.6), 0, txt="8,4 kołnierz")
    a2 = view(fig, 80, 60, (-2, 27), (-6, 6), 4, unit=0.01, title="D4  Przyrząd w przekroju (1:4)", bg=bg)
    rect(a2, -0.3, -4.4, 0.3, 8.8, fc="#2a2a2a", ec=INK, lw=0.6)
    rect(a2, 0, -3.8, 19, 7.6, fc="#555", ec=INK, lw=0.5)
    rect(a2, -0.9, -3.97, 0.6, 7.94, fc=COL["glass"], ec=INK, lw=0.4)
    rect(a2, 19, -1.2, 3, 2.4, fc="#777", ec=INK, lw=0.4)
    line(a2, [22, 25.5], [0, 0], c="#d35400", lw=1.2)
    dim(a2, (0, -5.0), (19, -5.0), 0, txt="~19 obudowa (C)")
    a2.text(20, 2.5, "złącze: przewód\nciśn./elektr.", fontsize=4.3)
    a2.text(-1.5, 4.9, "tablica 0,3 (C)", fontsize=4.3)
    note(bg, 150, 100, (
        "Uwagi\n"
        "1. Tablica z trzech sekcji: lewa (pilot, przyrządy lotu i nawigacji), środkowa (silniki u góry, autopilot\n"
        "   Sperry pośrodku, 3 zawory serw na dole), prawa (2. pilot). Pas tabliczek pod lewą sekcją.\n"
        "2. Pozycje i średnice zdjęte z rys. 15 w skali zegara 3⅛″ (B dla wymiarów ±1 cm).\n"
        "   Pewność w tabeli dotyczy obecności przyrządu w PBM-3D: A = podstawowe przyrządy lotu i silnika,\n"
        "   B = wyposażenie radiowe, autopilot i bombowe z PBM-5 (s85 PBM-3C ma autopilot 80 i wys. radiowy 79).\n"
        "3. Kolory: tablica czarna matowa, tarcze czarne, cyfry i wskazówki białe fluoryzujące (A ze zdjęć AN);\n"
        "   łuki zakresów zielony/żółty/czerwony na przyrządach silnikowych (C). Tabliczki: kremowe z czarnym drukiem.\n"
        "4. Dwa otwory lamp UV nad sekcjami bocznymi (fioletowe) — oświetlenie fluorescencyjne, przełączniki 11/30\n"
        "   na pulpicie (rys. 16).\n"
        "5. Do gry: każdy przyrząd = osobny obiekt INST_<nr> ze wskazówką NEEDLE_<nr> (pivot w środku tarczy).\n"
        "   Tekstura tarczy z wektorowego rysunku (później)."), fs=4.7)
    save(fig, OUT + "K-5_tablica_przyrzadow.png")

if __name__ == "__main__":
    K5()
