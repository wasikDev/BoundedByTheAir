# -*- coding: utf-8 -*-
import sys; sys.path.insert(0, __import__("os").path.dirname(__import__("os").path.abspath(__file__)))
from views import *
from data import E
OUT = "/mnt/project-files/pbm3d/z1/kokpit/"
ED = {e[0]: e for e in E}

def elist(bg, x, y, ids, title="Elementy w widoku", w=(11, 86, 7), fs=4.7, rh=3.7):
    bg.text(x, y, title, fontsize=6.6, weight="bold", va="top")
    rows = [(i, ED[i][1] if len(ED[i][1]) < 46 else ED[i][1][:44] + "…", ED[i][4]) for i in ids]
    return table(bg, x, y - 3.5, ["Nr", "Element", "P."], rows, list(w), fs=fs, rh=rh, conf_col=2)

def detail_step(fig, bg, x, y):
    """D1: krawędź podestu i stopień (1:5), jednostki cm."""
    a = view(fig, x, y, (-24, 72), (-15, 36), 10, unit=0.01, title="D1  Krawędź podestu i stopień (1:10)", bg=bg)
    # pokład lotniczy (dół, prawo) i podest (góra, lewo)
    rect(a, 0, 28, -22, 2, fc=COL["wood"], ec=INK, lw=0.6)                 # płyta podestu 2 cm (z<420 w lewo)
    rect(a, -14, 18, 4, 10, fc=COL["cut"], ec=INK, lw=0.5, hatch="////")    # belka 4x10
    rect(a, -2, 0, 2, 28, fc=COL["wood"], ec=INK, lw=0.6)                  # czoło stopnia
    poly(a, [(-5, 30), (0.6, 30), (0.6, 26), (0, 26), (0, 29.4), (-5, 29.4)], fc=COL["metal"], ec=INK, lw=0.5)  # okucie kątowe
    rect(a, 0, -2, 70, 2, fc=COL["wood"], ec=INK, lw=0.6)                  # pokład lotniczy
    rect(a, 20, -12, 4, 10, fc=COL["cut"], ec=INK, lw=0.5, hatch="////")
    for xx in (-18, -8, 30, 55):
        circ(a, xx, 29 if xx < 0 else -1, 0.45, fc=INK, ec="none")
    rect(a, 3, 0, 60, 0.6, fc="#555", ec="none")                            # nakładka antypoślizgowa
    dim(a, (2, 0), (2, 30), 4, txt="30", k=1)
    dim(a, (-22, 30), (0, 30), 4, txt="← podest (+255)", k=1)
    dim(a, (0, -2), (70, -2), -5, txt="pokład lotniczy (+225) →", k=1)
    a.text(8, 18, "okucie kątowe Al 5×2,5×0,3\nnakładka antypoślizgowa (czarna)\nwkręty co 15 cm\nC — rekonstrukcja", fontsize=4.6, va="center")
    a.text(-21, 14, "belka\n4×10", fontsize=4.4, va="center")
    cbadge(bg, x + 92, y + 54.5, "C")

def detail_glass(fig, bg, x, y):
    """D2: przekrój ramy szyby przedniej (1:2), cm."""
    a = view(fig, x, y, (-8, 26), (-8, 8), 5, unit=0.01, title="D2  Rama szyby przedniej, przekrój (1:5)", bg=bg)
    poly(a, [(-6, -6), (0, -6), (0, 6), (-1.2, 6), (-1.2, -4.8), (-6, -4.8)], fc=COL["metal"], ec=INK, lw=0.6)   # profil ramy
    rect(a, 0, 1.0, 14, 0.95, fc=COL["glass"], ec=INK, lw=0.6)          # szkło 9,5 mm
    poly(a, [(0, 0.6), (2.2, 0.6), (2.2, 2.35), (0, 2.35), (0, 2.05), (1.6, 2.05), (1.6, 0.9), (0, 0.9)], fc="#333", ec=INK, lw=0.4)  # uszczelka
    rect(a, -1.2, 2.35, 3.4, 0.5, fc=COL["metal"], ec=INK, lw=0.5)        # listwa dociskowa
    for xx in (-0.2, 1.4):
        line(a, [xx, xx], [2.85, -1.0], c=INK, lw=0.6)
    a.text(15, 4.5, "szkło bezpieczne\nwarstwowe ~9,5 mm\n(s84: SAFETY PLATE GLASS)", fontsize=4.6, va="center")
    a.text(3, -3.0, "listwa dociskowa + śruby\nuszczelka gumowa U", fontsize=4.6, va="center")
    a.text(-7.5, -7.2, "rama spawana ze stopu Al (s84: ALL WELDED\nALUMINUM ALLOY ASSEMBLY), profil C — rekonstrukcja", fontsize=4.4, va="bottom")
    dim(a, (-6, -6), (0, -6), -3, txt="6", k=1)
    cbadge(bg, x + 66, y + 35.5, "B")

def K1():
    fig, bg = sheet("K-1", "Kokpit — przekrój podłużny A-A w osi pilota",
                    "Widok na lewą burtę od środka kadłuba. Dziób w lewo. Wymiary w cm, poziomy h nad kilem przy redanie.", "1:15 (A3)")
    zr = (2.30, 5.05); hr = (1.95, 4.50)
    ax = view(fig, 18, 90, zr, hr, 15, title="A-A  przekrój w osi pilota (y = −50); elementy w osi kadłuba linią fantomową (— · —)", bg=bg)
    info = draw_AA(ax, zr, hr)
    dims_AA(ax, hr)
    # mini-klucz położenia
    k = view(fig, 222, 252, (0, 24.6), (-0.5, 4.6), 260)
    zz = np.linspace(0, 24.33, 50)
    poly(k, [(0.1, 1.9), (0.5, 1.23), (2, 0.52), (7.4, 0), (10.17, 0), (10.2, 0.32), (17.59, 0.8), (24.33, 2.6), (24.33, 3.2), (17, 4.1), (4.15, 4.27), (2.58, 3.6), (0.5, 2.5)], fc=COL["hull"], ec=INK, lw=0.5)
    rect(k, 2.30, 1.80, 2.75, 2.70, fc="none", ec="#c0392b", lw=0.8)
    line(k, [2.30, 5.05], [3.0 - 0.0, 3.0], c="#c0392b", lw=0.4, ls=(0, (2, 1)))
    bg.text(222, 250, "położenie widoku w kadłubie (24,33 m)", fontsize=4.6, color="#555", va="top")
    ids = ["K01", "K02", "K03", "K04", "K05", "K07", "K09", "K11", "K13", "K14", "K15", "K17", "K19", "K20", "K21", "K22", "K23", "K28", "K30"]
    yy = elist(bg, 292, 240, ids)
    note(bg, 292, yy - 4, (
        "Uwagi\n"
        "1. Podest pilotów 30 cm nad pokładem lotniczym (B): s85\n"
        "   rysuje pilotów wyżej niż radiooperatora.\n"
        "2. Przepustnice wiszą na SUFICIE między pilotami (A: AN\n"
        "   2.a.(2)(b), rys. 22/23) — nie na pulpicie (poprawka Z1 v2).\n"
        "3. Ergonomia na sylwetce 175 cm: biodro 45 nad podestem,\n"
        f"   oko 78 nad biodrem, wolant 48 przed biodrem, kąt\n"
        f"   widzenia nad osłoną {info['eye_angle']:.0f}° w dół.\n"
        "4. Tablica pochylona 8° (C), osłona przeciwodblaskowa 30 cm.\n"
        "5. Pod podestem (wys. 168 do podłogi kuchni) leży kanał\n"
        "   linek 67, autopilot 80 i wysokościomierz radiowy 79.\n"
        "6. Do gry: SEAT_pilot z 370 / y −50 / h 300 (SRP),\n"
        "   ST_pilot = strefa 60 cm przed fotelem, CAM_eye z 362/h 378."), fs=5.0)
    detail_step(fig, bg, 20, 27)
    detail_glass(fig, bg, 135, 27)
    save(fig, OUT + "K-1_przekroj_podluzny_A-A.png")

def K2():
    fig, bg = sheet("K-2", "Kokpit — rzut podłogi i rzut sufitu",
                    "Rzut: cięcie h 310, widok z góry. Sufit: widok od dołu rysowany jak rzut (P u góry).", "1:20 (A3)")
    zr = (2.40, 5.00); yr = (-1.55, 1.55)
    ax = view(fig, 16, 98, zr, yr, 20, title="Rzut z góry, cięcie h = 310", bg=bg)
    draw_plan(ax, zr, yr); dims_plan(ax, yr)
    ax.text(zr[0] + 0.02, -0.02, "DZIÓB ←", fontsize=5, weight="bold", va="center")
    ax.text(zr[1] - 0.02, yr[0] + 0.30, "L (lewa burta)", fontsize=4.8, ha="right")
    ax.text(zr[1] - 0.02, yr[1] - 0.30, "P (prawa burta)", fontsize=4.8, ha="right", va="top")
    ax2 = view(fig, 156, 98, zr, yr, 20, title="Rzut sufitu (od dołu), osłona kabiny i dach do wr. 10", bg=bg)
    draw_ceiling(ax2, zr, yr)
    dim(ax2, (Z_WS0, -1.42), (Z_WS1, -1.42), 0, txt="42")
    for i in range(3):
        dim(ax2, (CAN_COLS[i], -1.42), (CAN_COLS[i + 1], -1.42), 0, txt=f"{(CAN_COLS[i+1]-CAN_COLS[i])*100:.0f}")
    dim(ax2, (HATCH62[0], 0.40), (HATCH62[1], 0.40), 0, txt="42")
    dim(ax2, (HATCH62[0] - 0.08, -HATCH62[2]), (HATCH62[0] - 0.08, HATCH62[2]), 0, txt="56")
    dim(ax2, (QUAD[0], -0.30), (QUAD[1], -0.30), 0, txt="46")
    dim(ax2, (Z_CAN1 + 0.06, -0.98), (Z_CAN1 + 0.06, 0.98), 0, txt="196 szer. osłony")
    dim(ax2, (4.36, 0.32), (4.76, 0.32), 0, txt="40")
    ids = ["K01", "K03", "K05", "K06", "K07", "K08", "K09", "K10", "K12", "K13", "K14", "K15", "K16", "K20", "K21", "K22", "K23", "K24", "K26", "K27", "K32"]
    yy = elist(bg, 296, 280, ids, w=(11, 82, 7), fs=4.5, rh=3.5)
    note(bg, 296, yy - 4, (
        "Uwagi\n"
        "1. Panele podłogi FP-K1…K6 (sklejka 2 cm) między wręgami;\n"
        "   FP-K7 w osi zdejmowany: dostęp do kanału linek 67 (A s85).\n"
        "2. Osłona kabiny: 4 tafle szyby przedniej (szkło bezpieczne)\n"
        "   + 3 pola okien na burtę + tafle pleksi w dachu (A s84).\n"
        "   Szerokości tafli dachu i szyn = C (z perspektywy s84).\n"
        "3. Właz 62 otwiera się do tyłu na zawiasach przy z 410;\n"
        "   czerwona dźwignia otwarcia z przodu (C).\n"
        "4. Właz sygnałowy 14 (zawias lewy wg legendy s85) — miejsce C.\n"
        "5. Linki przepustnic biegną z kwadrantu po grzbiecie do\n"
        "   mechanika (zdublowane dźwignie) i dalej do gondoli (A s84,\n"
        "   AN 2.b.(1)(e)). Trasa po suficie C.\n"
        "6. Dojście do foteli: ze stopnia między oparciami (40 cm\n"
        "   między płytami pancernymi), potem bokiem do fotela.\n"
        "7. Rozstaw pedałów 30 cm, środek = oś fotela."), fs=4.9)
    save(fig, OUT + "K-2_rzut_podlogi_i_sufitu.png")

def breakline(ax, x0, x1, h):
    xs = np.linspace(x0, x1, 9); ys = [h + (0.03 if i % 2 else -0.03) for i in range(9)]
    ax.fill_between([x0 - 0.1, x1 + 0.1], h - 0.6, h, color=PAPER, zorder=20)
    line(ax, xs, ys, c=INK, lw=0.6, z=21)

def K3():
    fig, bg = sheet("K-3", "Kokpit — przekroje poprzeczne: ściana przednia i tylna",
                    "B-B patrzy do przodu (L po lewej), C-C patrzy do tyłu (P po lewej). Dół kadłuba urwany na h 160.", "1:20 (A3)")
    yr = (-1.62, 1.62); hr = (1.55, 4.50)
    ax = view(fig, 16, 98, yr, hr, 20, title="B-B  z = 370, widok do przodu (ściana przednia: tablica, szyba)", bg=bg)
    yw, yk = draw_BB(ax); dims_BB(ax, yw, yk, low=False); breakline(ax, yr[0], yr[1], 1.60); clipall(ax)
    ax.text(-1.55, 1.70, "L", fontsize=8, weight="bold"); ax.text(1.50, 1.70, "P", fontsize=8, weight="bold")
    ax2 = view(fig, 190, 98, yr, hr, 20, title="C-C  z = 325, widok do tyłu (ściana tylna: oparcia, pancerz, stopień)", bg=bg)
    draw_CC(ax2); breakline(ax2, yr[0], yr[1], 1.60)
    ax2.text(-1.55, 1.70, "P", fontsize=8, weight="bold"); ax2.text(1.50, 1.70, "L", fontsize=8, weight="bold")
    dim(ax2, (-0.75, H_PODEST + 0.40), (-0.75, H_PODEST + 1.20), 0, txt="80")
    dim(ax2, (-Y_SEAT - 0.25, H_PODEST + 1.27), (-Y_SEAT + 0.25, H_PODEST + 1.27), 0, txt="50")
    dim(ax2, (-Y_SEAT + 0.25, 3.50), (Y_SEAT - 0.25, 3.50), 0, txt="50  przejście")
    dim(ax2, (1.10, H_DECK), (1.10, H_PODEST), 0, txt="30")
    level(ax2, 1.60, H_DECK, "+225", True); clipall(ax2)
    # klucze położenia
    k = view(fig, 362, 250, (0, 6.5), (-0.2, 4.6), 160)
    zz = np.linspace(0, 6.5, 40)
    poly(k, [(0.1, 1.9), (0.5, 1.23), (2, 0.52), (6.5, 0.03), (6.5, 4.1), (4.15, 4.27), (2.58, 3.6), (0.5, 2.5)], fc=COL["hull"], ec=INK, lw=0.5)
    for z, l in ((3.70, "B"), (3.25, "C")):
        line(k, [z, z], [0, 4.4], c="#c0392b", lw=0.7)
        k.text(z, 4.45, l, fontsize=5, color="#c0392b", ha="center")
    ids = ["K01", "K02", "K03", "K05", "K06", "K07", "K08", "K09", "K11", "K13", "K14", "K15", "K17", "K18", "K22", "K23", "K28", "K29", "K30"]
    rows = [(i, ED[i][1][:40], ED[i][4]) for i in ids]
    bg.text(16, 90, "Elementy w widokach", fontsize=6.6, weight="bold", va="top")
    half = (len(rows) + 1) // 2
    table(bg, 16, 86.5, ["Nr", "Element", "P."], rows[:half], [10, 66, 7], fs=4.4, rh=3.3, conf_col=2)
    table(bg, 102, 86.5, ["Nr", "Element", "P."], rows[half:], [10, 66, 7], fs=4.4, rh=3.3, conf_col=2)
    note(bg, 190, 92, (
        "Uwagi\n"
        "1. Przekrój kadłuba przy z 370: rysunek s84 TYPICAL HULL CROSS SECTIONS (kształt),\n"
        "   szer. maks. 294 (Z1), dach 427 (A s84). Pochylenie burt do środka = C.\n"
        "2. Wręga: profil 7,5 cm (C); podłużnice co 22 cm obwodu (C) — czarne kropki.\n"
        "3. Wyściółka dźwiękochłonna od podestu do parapetu (A istnienie, s85 notka).\n"
        "4. Płyty pancerne 50 × 80 za oparciami, między nimi przejście 50 cm (C).\n"
        "5. Pod podestem: 67 kanał linek (A), 80 autopilot Sperry, 79 wysokościomierz radiowy (B).\n"
        "6. Kuchnia P2 i drzwi w grodzi 5 — osobny arkusz G (kolejny etap)."), fs=4.9)
    save(fig, OUT + "K-3_przekroje_poprzeczne.png")

def K4():
    fig, bg = sheet("K-4", "Kokpit — ściany boczne lewa i prawa (widok od środka)",
                    "Widok prostopadły do burty z osi kadłuba. Lewa: dziób w prawo. Prawa: dziób w lewo.", "1:15 (A3)")
    zr = (2.50, 4.80); hr = (2.15, 4.35)
    ax = view(fig, 16, 122, zr, hr, 15, title="Ściana LEWA (stanowisko pilota), widok od środka — DZIÓB →", bg=bg)
    draw_wall(ax, -1, zr, hr); ax.invert_xaxis()
    ax2 = view(fig, 178, 122, zr, hr, 15, title="Ściana PRAWA (stanowisko 2. pilota), widok od środka — ← DZIÓB", bg=bg)
    draw_wall(ax2, 1, zr, hr)
    for a in (ax, ax2):
        dim(a, (3.30, 2.98), (3.85, 2.98), 0, txt="55")
        dim(a, (3.88, 3.00), (3.88, 3.40), 0, txt="40")
        dim(a, (2.62, H_PODEST), (2.62, H_SILL), 0, txt="90")
        dim(a, (FR[5], 4.30), (FR[6], 4.30), 0, txt="46,7")
        dim(a, (FR[6], 4.30), (FR[7], 4.30), 0, txt="46,7")
        dim(a, (FR[7], 4.30), (FR[8], 4.30), 0, txt="46,7")
        dim(a, (3.40, H_PODEST + 0.30), (3.70, H_PODEST + 0.30), 0, txt="30")
        level(a, 4.75, H_PODEST, "+255", a is ax2); level(a, 4.75, H_SILL, "+345", a is ax2)
    note(bg, 16, 112, (
        "Uwagi\n"
        "1. Panele stanowisk wg AN rys. 18 (lewa: reflektor, teczka danych pilota, skrzynka stanowiska) i rys. 19 (prawa: skrzynka\n"
        "   stanowiska 2. pilota, teczka map, reflektor, sterownik IFF) — samoloty 45405–45444, najbliższe PBM-3D. Panel wpuszczany\n"
        "   w ramie z zaokrąglonymi rogami, wkręty co ~7 cm (A ze zdjęcia). Wymiary skalowane do wolantu Ø40 (B).\n"
        "2. Wyściółka dźwiękochłonna (tkanina na płycie) w polach między wręgami, od podłogi do parapetu (A istnienie wg s85,\n"
        "   wygląd C). Na zdjęciach AN ściany kokpitu wyglądają jak gładkie panele na wkręty — tak modelujemy.\n"
        "3. Wiązka elektryczna w uchwytach 10 cm pod parapetem (C), tlen: zawór + regulator na ścianie za fotelem (C; s85 poz. 30\n"
        "   = butle tlenowe w P3). Przewód tlenowy znaczony na zielono (C).\n"
        "4. Okno przesuwne w 1. polu (A s84 SLIDING SASH): przesuw do tyłu po prowadnicy na parapecie, uchwyt przy słupku.\n"
        "5. Podłużnice h 270 / 293 / 317 (C) — przy modelowaniu można je zastąpić teksturą wyściółki."), fs=4.9)
    ids = ["K17", "K18", "K19", "K20", "K21", "K22", "K26", "K27", "K28", "K32"]
    elist(bg, 342, 268, ["K17", "K18", "K19", "K20", "K21", "K22", "K26", "K27", "K28", "K32"], w=(9, 53, 6), fs=4.2, rh=3.4)
    save(fig, OUT + "K-4_sciany_boczne.png")

if __name__ == "__main__":
    import sys
    for n in sys.argv[1:]:
        globals()[n]()
