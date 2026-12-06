# -*- coding: utf-8 -*-
import sys; sys.path.insert(0, __import__("os").path.dirname(__import__("os").path.abspath(__file__)))
from views import *
from sheets import OUT, note, table

def frame_shape(z):
    """Zarys zewn. przekroju przy z (skalowany z przekroju z=3,70)."""
    k = hb(z) / 1.437
    kl = keel(z); tp = top(z)
    pts = []
    for y, h in XSEC:
        hh = kl + (h - 0.20) * (tp - kl) / (4.27 - 0.20)
        if z > Z_CAN1 + 0.1 and h > 3.4:       # za osłoną: dach kadłuba bez osłony
            hh = min(hh, tp - 0.20 * (y / 1.0) ** 2)
        pts.append((y * k, hh))
    p = np.array(pts); l = p[::-1].copy(); l[:, 0] *= -1
    return np.vstack([l, p[1:]])

def K8():
    fig, bg = sheet("K-8", "Kokpit — konstrukcja: wręgi, podłużnice, podłoga, przeszklenie",
                    "Wręgi 4–9 nałożone (widok do przodu), rozwinięcie osłony kabiny, wykazy paneli. Wymiary w cm.", "1:30 / 1:20 (A3)")
    ax = view(fig, 14, 56, (-1.7, 1.7), (0.0, 4.45), 30, title="Wręgi 4–9 nałożone, widok do przodu (1:30)", bg=bg)
    cols = {4: "#9e9e9e", 5: "#c0392b", 6: "#6d6d6d", 7: "#2e7d32", 8: "#1f5f8b", 9: "#8e44ad"}
    for n in (9, 8, 7, 6, 5, 4):
        sh = frame_shape(FR[n]); inn = inner_offset(sh, FR_DEPTH)
        poly(ax, np.vstack([sh, inn[::-1]]), fc=cols[n], ec="none", alpha=0.35 if n != 5 else 0.6, z=2)
        line(ax, sh[:, 0], sh[:, 1], c=cols[n], lw=0.8, z=3)
        ax.text(sh[-1, 0] + 0.03, sh[-1, 1] + 0.0, "", fontsize=1)
    for i, n in enumerate((4, 5, 6, 7, 8, 9)):
        rect(ax, -1.65, 4.35 - i * 0.12, 0.10, 0.07, fc=cols[n], ec="none", z=5)
        ax.text(-1.52, 4.385 - i * 0.12, f"wr. {n}  z {FR[n]*100:.0f}" + ("  (gródź WT)" if n == 5 else ""), fontsize=4.6, va="center")
    # gródź 5 pełna do podestu
    sh5 = frame_shape(FR[5]); m = sh5[:, 1] <= H_PODEST - 0.12
    rect(ax, -0.275, H_GALLEY, 0.55, 1.40, fc="white", ec="#c0392b", lw=0.6, z=4, r=0.08)
    ax.text(0, H_GALLEY + 0.70, "drzwi WT\n55 × 140", fontsize=4.6, ha="center", va="center", color="#c0392b", zorder=5)
    rect(ax, -1.2, H_PODEST - 0.12, 2.4, 0.10, fc="none", ec="#777", lw=0.4, z=4, ls=(0, (3, 2)))
    ax.text(0, H_PODEST - 0.07, "belki podestu 4×10 na wręgach", fontsize=4.2, ha="center", va="center", zorder=5)
    for yv in (-1.0, -0.5, 0.0, 0.5, 1.0):
        circ(ax, yv, 0.25 + abs(yv) * 0.30, 0.03, fc="white", ec=INK, lw=0.4, z=5)
    ax.text(0.05, 0.70, "otwory odciążające / przepływ zęzy (C)", fontsize=4.2, ha="center")
    dim(ax, (-1.47, 0.85), (1.47, 0.85), 0, txt="294 (wr. 9)")
    # podłużnice — rozmieszczenie
    sh = frame_shape(FR[7]); inn = inner_offset(sh, FR_DEPTH)
    seg = np.cumsum(np.r_[0, np.hypot(*np.diff(inn, axis=0).T)])
    k = 0
    for sd in np.arange(0.11, seg[-1], 0.22):
        i = np.searchsorted(seg, sd) - 1; f = (sd - seg[i]) / (seg[i + 1] - seg[i])
        p = inn[i] + f * (inn[i + 1] - inn[i])
        rect(ax, p[0] - 0.015, p[1] - 0.015, 0.03, 0.03, fc=INK, ec="none", z=6)
        k += 1
    ax.text(0.0, 3.30, f"{k} podłużnic Z\nco 22 cm obwodu\n(na wr. 7)", fontsize=4.6, ha="center")
    # rozwinięcie osłony
    ax2 = view(fig, 140, 142, (-0.30, 1.85), (-1.25, 1.25), 20, title="Rozwinięcie osłony kabiny (1:20) — dziób w lewo, oś symetrii poziomo", bg=bg)
    # oś x = długość rozwinięta od podstawy szyby; y = obwód od osi (dach) w stronę burt (rozwinięty)
    RAIL = 0.72; SILL = 1.18
    ws = [(0.00, 0.0, 0.47, 0.45, "W1", "szkło bezp. 9,5 mm"), (0.00, 0.45, 0.47, 0.98, "W2", "szkło bezp. 9,5 mm")]
    for s in (1, -1):
        for x0, y0, x1, y1, lab, m in ws:
            a, b = sorted((s * y0, s * y1))
            rect(ax2, x0, a, x1 - x0, b - a, fc=COL["glass"], ec=INK, lw=0.6, z=3)
            ax2.text((x0 + x1) / 2, (a + b) / 2, lab + ("L" if s < 0 else "P"), fontsize=4.6, ha="center", va="center", zorder=4)
        for i in range(3):
            z0, z1 = CAN_COLS[i] - Z_WS1 + 0.47, CAN_COLS[i + 1] - Z_WS1 + 0.47
            for (y0, y1, lab) in ((0.05, RAIL, "D"), (RAIL, SILL - 0.40 + 0.06, "B" if True else ""), (SILL - 0.34, SILL, "B")):
                pass
            a, b = sorted((s * 0.05, s * RAIL))
            rect(ax2, z0, a, z1 - z0, b - a, fc=COL["glass"], ec=INK, lw=0.5, z=3, alpha=0.8)
            ax2.text((z0 + z1) / 2, (a + b) / 2, f"D{i+1}" + ("L" if s < 0 else "P"), fontsize=4.4, ha="center", va="center", zorder=4)
            for j, (y0, y1) in enumerate(((RAIL, RAIL + 0.24), (RAIL + 0.24, SILL))):
                a, b = sorted((s * y0, s * y1))
                rect(ax2, z0, a, z1 - z0, b - a, fc=COL["glass"], ec=INK, lw=0.5, z=3)
                ax2.text((z0 + z1) / 2, (a + b) / 2, f"B{i+1}{'g' if j == 0 else 'd'}" + ("L" if s < 0 else "P"), fontsize=4.2, ha="center", va="center", zorder=4)
    # ramy
    for x in (0.0, 0.47, 0.47 + 0.40, 0.47 + 0.80, 0.47 + 1.15):
        rect(ax2, x - 0.02, -SILL, 0.04, 2 * SILL, fc=COL["metal"], ec=INK, lw=0.4, z=5)
    for y in (-SILL, -RAIL, -0.05, 0.05, RAIL, SILL):
        rect(ax2, 0, y - 0.015, 1.62, 0.03, fc=COL["metal"], ec=INK, lw=0.3, z=5)
    h0 = HATCH62[0] - Z_WS1 + 0.47; h1 = HATCH62[1] - Z_WS1 + 0.47
    rect(ax2, h0, -HATCH62[2], h1 - h0, 2 * HATCH62[2], fc="none", ec="#c0392b", lw=1.2, z=6)
    ax2.text((h0 + h1) / 2, HATCH62[2] + 0.04, "właz 62 (zastępuje D2/D3 w osi)", fontsize=4.2, color="#c0392b", ha="center", va="bottom", zorder=7)
    rect(ax2, 0.47, -SILL, 0.40, 0.34, fc="none", ec="#2c4b5a", lw=1.0, z=6, ls=(0, (3, 1)))
    rect(ax2, 0.47, SILL - 0.34, 0.40, 0.34, fc="none", ec="#2c4b5a", lw=1.0, z=6, ls=(0, (3, 1)))
    ax2.text(0.67, -SILL - 0.06, "okno przesuwne B1dL", fontsize=4.2, color="#2c4b5a", ha="center", va="top")
    dim(ax2, (0.0, 1.22 - 0.02), (0.47, 1.22 - 0.02), 0, txt="47 (pochyłe)")
    for x0, x1 in ((0.47, 0.87), (0.87, 1.27), (1.27, 1.62)):
        dim(ax2, (x0, 1.18), (x1, 1.18), 0, txt=f"{(x1-x0)*100:.0f}")
    dim(ax2, (1.75, 0), (1.75, RAIL), 0, txt="72 dach")
    dim(ax2, (1.75, RAIL), (1.75, SILL), 0, txt="46 bok")
    ax2.text(-0.28, 0, "oś", fontsize=4.6, va="center")
    # wykaz tafli
    rows = [("W1L/P", "szyba przednia środk.", "45 × 47", "szkło bezp. 9,5", "A"),
            ("W2L/P", "szyba narożna", "53 × 47", "szkło bezp. 9,5", "A"),
            ("D1–D3", "dach, 3 pola/strona", "67 × 40/40/35", "pleksi 6", "A"),
            ("B1g–B3g", "bok górny", "24 × 40/40/35", "pleksi 6", "A"),
            ("B1d–B3d", "bok dolny (B1d przesuwne)", "22 × 40/40/35", "pleksi 6", "A"),
            ("62", "właz ewakuacyjny", "56 × 42", "pleksi 6 w ramie", "A")]
    bg.text(140, 128, "Tafle osłony (wymiary rozwinięte, ±3 cm)", fontsize=6.4, weight="bold", va="top")
    table(bg, 140, 124.5, ["Ozn.", "Gdzie", "Wymiar", "Materiał", "P."], rows, [14, 38, 22, 24, 6], fs=4.4, rh=3.6, conf_col=4)
    # wykazy wręg / paneli podłogi
    fr_rows = [(str(n), f"{FR[n]*100:.0f}", "46,7", ("gródź WT, drzwi 55×140" if n == 5 else "nośna podestu" if n in (6, 7) else "stopień z 420 przed wr. 8" if n == 8 else "pierścień"), "B") for n in range(4, 10)]
    bg.text(300, 283, "Wręgi (P2 = wr. 5–11)", fontsize=6.4, weight="bold", va="top")
    y = table(bg, 300, 279.5, ["Wr.", "z", "rozst.", "funkcja", "P."], fr_rows, [9, 10, 11, 64, 6], fs=4.3, rh=3.5, conf_col=4)
    fp = [("FP-K1/K2", "285–332", "L/P od osi ±15 do burty", "sklejka 2, wkręty co 15"),
          ("FP-K3/K4", "332–378", "jw.", "jw."), ("FP-K5/K6", "378–420", "jw.", "jw."),
          ("FP-K7", "285–420", "30 w osi", "zdejmowana, zamki ¼ obr.")]
    bg.text(300, y - 4, "Panele podłogi podestu (C)", fontsize=6.4, weight="bold", va="top")
    y = table(bg, 300, y - 7.5, ["Panel", "z", "szerokość", "wykonanie"], fp, [16, 14, 36, 34], fs=4.2, rh=3.5)
    note(bg, 300, y - 4, (
        "Uwagi\n"
        "1. Numery wręg i grodzi 5/11 — A (s85 FRAME NO.).\n"
        "   Położenia z i rozstaw 46,7 — B (równy podział).\n"
        "   Stacje Martina (cale): wr. 11 = st 218 (A s85);\n"
        "   dla wr. 5–10 nie ma odczytu — do zdjęć.\n"
        "2. Kształt wręg: skalowany z przekroju s84 (B/C).\n"
        "3. Profil wręgi 7,5 cm, podłużnice Z 3×2 — C.\n"
        "4. Osłona: spawana konstrukcja Al (A s84),\n"
        "   szyby przednie — szkło bezpieczne (A s84),\n"
        "   reszta — pleksi (A s84 PLEXIGLAS PANELS).\n"
        "   Podział na pola wg s84 (3 kolumny × 2 rzędy\n"
        "   boku); szerokości pól dachu — C."), fs=4.8)
    save(fig, OUT + "K-8_konstrukcja_przeszklenie.png")

def K9():
    fig, bg = sheet("K-9", "Kokpit — instalacje, kolory, materiały, tabliczki",
                    "Schemat tras w rzucie 1:25, wzornik kolorów, wykaz napisów. Trasy = C, o ile nie podano inaczej.", "1:25 (A3)")
    zr = (2.20, 5.40); yr = (-1.55, 1.55)
    ax = view(fig, 16, 150, zr, yr, 25, title="Rzut — trasy instalacji (podłoga i sufit razem)", bg=bg)
    zz = np.linspace(zr[0], zr[1], 120)
    w = np.array([wall_hb(z, 3.1) for z in zz])
    for s in (1, -1):
        line(ax, zz, s * w, c=INK, lw=0.8)
    for n in range(5, 12):
        if FR[n] < zr[1]:
            line(ax, [FR[n], FR[n]], [-1.4, 1.4], c="#bbb", lw=0.3, ls=(0, (2, 2)))
            ax.text(FR[n], 1.45, str(n), fontsize=4.4, ha="center")
    # obiekty
    rect(ax, Z_PANEL - 0.03, -0.635, 0.03, 1.27, fc=COL["blk"], ec=INK, lw=0.4)
    rect(ax, PED_Z0, -PED_W / 2, PED_Z1 - PED_Z0, PED_W, fc="#555", ec=INK, lw=0.4)
    for s in (-1, 1):
        rect(ax, 3.27, s * Y_SEAT - 0.23, 0.55, 0.46, fc="#ddd", ec="#999", lw=0.4)
        circ(ax, Z_COL, s * Y_SEAT, 0.03, fc=INK)
    rect(ax, QUAD[0], -0.11, QUAD[1] - QUAD[0], 0.22, fc="none", ec=INK, lw=0.5, ls=(0, (3, 2)))
    L = dict(
        ster=("#111111", "linki SW/lotek/SK + wały (pod podłogą) → kanał 67 → rufa", "A trasa w kanale (s85), reszta C"),
        gaz=("#1f5f8b", "linki przepustnic i śmigieł: kwadrant → grzbiet → mechanik → gondole", "A (s84, AN), trasa C"),
        el=("#d35400", "elektryka 24 V: tablica/pulpit → wiązka pod parapetem P → szyna główna u mechanika", "A szyna u mechanika (AN), trasa C"),
        pit=("#7f8c8d", "pitot-statyka: głowica pitota (dziób, dół) → tył tablicy", "A głowica (s85 PITOT HEAD), trasa C"),
        vac=("#8e44ad", "podciśnienie: pompy silników → przez centropłat → żyroskopy tablicy", "C"),
        o2=("#2e7d32", "tlen: butle 30 (P3) → zawory przy fotelach", "A butle (s85 poz. 30), trasa C"),
        ap=("#b7950b", "autopilot Sperry 80: serwa → linki sterowe pod podestem", "B"))
    def route(k, zs, ys, lw=1.4, ls="-"):
        line(ax, zs, ys, c=L[k][0], lw=lw, ls=ls, z=6)
    for s in (-1, 1):
        route("ster", [Z_COL, Z_COL, 3.20, 4.00, zr[1]], [s * Y_SEAT, s * Y_SEAT, 0.05 * s, 0.05 * s, 0.05 * s], ls=(0, (5, 1.5)))
        route("ster", [Z_PEDAL, Z_PEDAL + 0.05, 3.30], [s * Y_SEAT, s * 0.25, s * 0.10], ls=(0, (5, 1.5)))
    route("gaz", [QUAD[1], zr[1]], [0.08, 0.08]); route("gaz", [QUAD[1], zr[1]], [-0.08, -0.08])
    route("el", [Z_PANEL - 0.10, 3.0, 3.0, zr[1]], [0.40, 0.40, 1.10, 1.10]); route("el", [PED_Z1, 3.6, 3.6], [0.10, 0.10, 1.10])
    route("pit", [zr[0], 2.70, 2.90], [-0.30, -0.30, -0.30])
    route("vac", [zr[1], 4.30, 3.10, 2.95], [-0.95, -0.95, -0.95, -0.40], lw=1.1)
    route("o2", [zr[1], 4.00, 4.00], [-1.05, -1.05, -1.05]); route("o2", [zr[1], 4.00], [1.02, 1.02])
    for s in (-1, 1): circ(ax, 4.00, s * 1.05, 0.04, fc=L["o2"][0], ec="none", z=7)
    route("ap", [3.65, 3.65, 3.30], [-0.58, -0.05, -0.05], lw=1.1)
    rect(ax, 3.45, -0.72, 0.40, 0.28, fc="none", ec=L["ap"][0], lw=0.8, z=6)
    ax.text(zr[0] + 0.02, -0.38, "pitot ←", fontsize=4.2, color=L["pit"][0])
    ax.text(zr[1] - 0.02, 1.25, "→ mechanik (z≈690)", fontsize=4.2, ha="right", color=L["el"][0])
    # legenda tras
    y0 = 140
    bg.text(16, y0, "Trasy (kolor rysunku, nie kolor w samolocie)", fontsize=6.4, weight="bold", va="top")
    rows = [(k, v[1], v[2]) for k, v in L.items()]
    yy = y0 - 4
    for k, v in L.items():
        bg.add_line(Line2D([16, 26], [yy - 1.6, yy - 1.6], c=v[0], lw=1.6))
        bg.text(28, yy - 1.6, v[1], fontsize=4.5, va="center")
        bg.text(150, yy - 1.6, v[2], fontsize=4.3, va="center", color="#555")
        yy -= 4.2
    note(bg, 16, yy - 1, (
        "Oznaczenia przewodów w samolocie (C, do weryfikacji): opaski z taśmy barwnej — paliwo czerwona, olej żółta,\n"
        "tlen zielona, podciśnienie/powietrze przyrządów pomarańczowa/niebieska, gaśnicze brązowa. Wiązki elektryczne\n"
        "w oplocie, mocowane opaskami co 25 cm; linki sterowe Ø 3–5 mm na krążkach w kanale 67."), fs=4.6)
    # wzornik kolorów
    sw = [("Interior Green", "ANA 611 (≈FS 34151)", "#6f7a4a", "ściany, wręgi, rama foteli, kolumny, skrzynki w P1–P3", "B", "ANA 611 = barwiony chromian cynku (IPMS Stockholm); odcień ścian na zdjęciach AN rys. 18/19"),
          ("Czarny matowy", "ANA 604 / „flat black”", "#262626", "tablica, pulpit, kwadrant, osłona przeciwodbl., wolanty, skrzynki radia", "A", "AN rys. 15–17, 22 (zdjęcia/rysunki)"),
          ("Goły metal (Alclad)", "—", "#c5c9cd", "ramy osłony od środka, okucia, dźwignie, pedały", "B", "s84: spawana konstrukcja Al; zdjęcie rys. 22"),
          ("Chromian cynku żółty", "zinc chromate", "#c9b94a", "dno, zęzy, gródź 5 poniżej podestu, kanał 67", "C", "praktyka US Navy dla wnętrz kadłubów łodzi"),
          ("Wyściółka", "tkanina pikowana", "#b7a98a", "burty P1–P3 od podłogi do parapetu", "B", "s85: P4/P5 bez wyściółki → P1–P3 z wyściółką; kolor C"),
          ("Sklejka podłogi", "lakier bezbarwny / IG", "#c9a874", "podest, pokład lotniczy", "B", "s85 rzut: faktura drewna na pokładzie"),
          ("Pancerz", "stal, bez farby", "#6a6d70", "płyty za fotelami", "C", "—"),
          ("Poduszki", "khaki / OD", "#7b6a48", "siedziska i oparcia", "C", "—"),
          ("Tabliczki", "kremowe, czarny druk", "#e9e4d2", "tablica, pulpit, ściany", "A", "AN rys. 15–17")]
    x0, yt = 222, 283
    bg.text(x0, yt, "Wzornik kolorów i materiałów", fontsize=6.6, weight="bold", va="top")
    yt -= 4.5
    for name, spec, c, where, conf, src in sw:
        bg.add_patch(Rectangle((x0, yt - 7), 12, 7, fc=c, ec=INK, lw=0.4))
        bg.text(x0 + 14, yt - 1.2, f"{name}  ·  {spec}", fontsize=5.0, weight="bold", va="top")
        bg.text(x0 + 14, yt - 4.0, where, fontsize=4.4, va="top")
        bg.text(x0 + 14, yt - 6.4, "źródło: " + src, fontsize=3.9, va="top", color="#666")
        cbadge(bg, x0 + 184, yt - 3.5, conf)
        yt -= 9.2
    # tabliczki
    pl = [("IGNITION / PULL OFF / OFF-L-R-BOTH", "pulpit, zapłon", "A rys. 16"),
          ("FUEL LEVEL WARNING LIGHTS", "pulpit, nad lampkami", "A rys. 16"),
          ("WINDSHIELD WIPER · RECOGNITION LIGHTS", "pulpit, górny panel", "A rys. 16"),
          ("PROPELLER: MANUAL · AUTO · INC/DEC RPM · FEATHER", "pulpit, śmigła L/P", "A rys. 16"),
          ("WING FLAPS UP / DOWN", "pulpit, prawy", "A rys. 16"),
          ("PILOTS INTERPHONE CONTROL UNIT · ICS 1–4", "pulpit, dół", "A rys. 16"),
          ("WARNING / CAUTION (treść nieczytelna)", "tablica, lewa sekcja", "A rys. 15"),
          ("CHECK-OFF LIST (2 tabliczki)", "pasek pod tablicą", "A rys. 15"),
          ("P (gałki regulatorów)", "kwadrant sufitowy", "A rys. 22"),
          ("ESCAPE HATCH — PULL", "przy dźwigni włazu 62", "C"),
          ("OXYGEN", "zawory tlenu przy fotelach", "C")]
    bg.text(222, yt - 2, "Tabliczki i napisy", fontsize=6.4, weight="bold", va="top")
    table(bg, 222, yt - 5.5, ["Treść", "Gdzie", "P./źródło"], pl, [84, 50, 22], fs=4.2, rh=3.3)
    save(fig, OUT + "K-9_instalacje_kolory_tabliczki.png")

if __name__ == "__main__":
    for n in sys.argv[1:]: globals()[n]()
