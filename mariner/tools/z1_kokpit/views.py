# -*- coding: utf-8 -*-
"""Widoki kokpitu (funkcje rysujące na osiach w metrach)."""
import sys; sys.path.insert(0, __import__("os").path.dirname(__import__("os").path.abspath(__file__)))
from lib import *
from geom import *

PH = dict(c="#6d6d6d", lw=0.5, ls=(0, (7, 2, 1.2, 2)))   # fantom (przed płaszczyzną cięcia)
HID = dict(c="#6d6d6d", lw=0.45, ls=(0, (3, 2)))         # niewidoczne / nad cięciem
MAN = "#8f86b8"                                          # sylwetka człowieka

def level(ax, x, h, txt, left=True, fs=5.0):
    mm = 1 / ax._mm
    s = -1 if left else 1
    poly(ax, [(x, h), (x - 1.4 * mm, h + 2.0 * mm), (x + 1.4 * mm, h + 2.0 * mm)], fc=DIMC, ec=DIMC, lw=0.3, z=7)
    ax.text(x + s * 2.2 * mm, h + 1.0 * mm, txt, fontsize=fs, color=DIMC, ha="right" if left else "left", va="center", zorder=7)

def limb(ax, pts, w=0.07, z=3, c=MAN, alpha=0.55):
    """Kończyna jako gruba linia z zaokrągleniem (szer. w w metrach)."""
    lw_pt = w * ax._mm * 72 / 25.4
    ax.plot([p[0] for p in pts], [p[1] for p in pts], c=c, lw=lw_pt, solid_capstyle="round", solid_joinstyle="round", alpha=alpha, zorder=z)

def mannequin_side(ax, z=3):
    """Siedzący pilot 50 centyl (1,75 m), widok z boku. Dziób w lewo."""
    hip = (3.66, H_SRP + 0.06); sh = (3.73, H_SRP + 0.56); head = (3.70, EYE[1] - 0.01)
    elbow = (3.52, H_SRP + 0.30); hand = (Z_WHEEL + 0.03, H_WHEEL + 0.10)
    knee = (3.24, H_SRP + 0.13); ankle = (3.03, H_PODEST + 0.15); toe = (Z_PEDAL - 0.02, H_PODEST + 0.26)
    limb(ax, [hip, knee, ankle], 0.13, z); limb(ax, [ankle, toe], 0.07, z)
    limb(ax, [hip, sh], 0.26, z); limb(ax, [sh, elbow, hand], 0.08, z + 0.1)
    ax.add_patch(Ellipse(head, 0.18, 0.23, fc=MAN, ec="none", alpha=0.55, zorder=z))
    circ(ax, EYE[0], EYE[1], 0.013, fc="#c0392b", ec="none", z=9)

def roof_at(z, y):
    """Wysokość wewn. dachu (m) dla z i |y| (osłona z 2,58–4,15)."""
    y = abs(y)
    if Z_WS1 <= z <= Z_CAN1:
        r = np.interp(y, [0, 0.45, 0.70, 0.88, 1.0, 1.12], [4.27, 4.21, 4.08, 3.88, 3.66, 3.45])
    elif z < Z_WS1:
        hz = H_WS0 + (4.22 - H_WS0) * max(0, (z - Z_WS0)) / (Z_WS1 - Z_WS0) if z >= Z_WS0 else top(z)
        r = hz - (4.27 - np.interp(y, [0, 0.45, 0.70, 0.88, 1.0, 1.12], [4.27, 4.21, 4.08, 3.88, 3.66, 3.45])) * 0.6
    else:
        t0 = np.interp(y, [0, 0.45, 0.70, 0.88, 1.0, 1.12], [4.27, 4.21, 4.08, 3.88, 3.66, 3.45])
        f = min(1, (z - Z_CAN1) / 0.25)
        r = t0 * (1 - f) + (top(z) - 0.09 * (y / 0.7) ** 2) * f
    return r - 0.06

# ------------------------------------------------------------------ A-A
def draw_AA(ax, zr, hr, tags=True):
    y = -Y_SEAT
    zz = np.linspace(zr[0], zr[1], 160)
    rz = np.array([roof_at(z, y) for z in zz])
    line(ax, zz, [top(z) for z in zz], c="#a0a0a0", lw=0.45, ls=(0, (9, 3)))
    ax.text(zr[0] + 0.03, top(zr[0]) + 0.04, "grzbiet w osi kadłuba", fontsize=4.6, color="#888")
    # dach w przekroju (skóra + wręga osłony)
    poly(ax, np.vstack([np.c_[zz, rz], np.c_[zz[::-1], rz[::-1] + 0.06]]), fc=COL["cut"], ec=INK, lw=0.7, z=4)
    # szyba narożna w przekroju
    a = (Z_WS0 + 0.02, roof_at(Z_WS0 + 0.02, y) + 0.005); b = (Z_WS1 - 0.03, roof_at(Z_WS1 - 0.03, y) + 0.005)
    poly(ax, [a, b, (b[0], b[1] + 0.045), (a[0], a[1] + 0.045)], fc=COL["glass"], ec=INK, lw=0.6, z=5)
    # lewa burta w tle: wręgi, podłużnice, okna, wyściółka
    for n in range(4, 12):
        z = FR[n]
        if not (zr[0] < z < zr[1]): continue
        h0 = (H_DECK if z >= Z_STEP else H_PODEST)
        hr_ = roof_at(z, -1.0) if z > Z_WS0 else 3.5
        rect(ax, z - 0.013, h0, 0.026, min(hr_, H_SILL) - h0, fc="#d9d8cf", ec="#9a9a92", lw=0.3, z=0.5)
        ax.text(z, hr[1] - 0.02, f"wr. {n}", fontsize=5, ha="center", va="top", color="#333")
        line(ax, [z, z], [hr[1] - 0.09, roof_at(z, y) + 0.07], c="#999", lw=0.3, ls=(0, (2, 2)))
    for h in (2.70, 2.93, 3.17):
        line(ax, [2.86, zr[1]], [h, h], c="#bdbdb4", lw=0.4, z=0.4)
    # pikowana wyściółka między wręgami (pod parapetem)
    for n in range(5, 8):
        z0, z1 = FR[n] + 0.02, FR[n + 1] - 0.02
        if z1 > Z_STEP: z1 = Z_STEP - 0.02
        rect(ax, z0, H_PODEST + 0.03, z1 - z0, H_SILL - H_PODEST - 0.06, fc=COL["lining"], ec="#d3c9b0", lw=0.3, z=0.45, alpha=0.35, hatch="x")
    # okna lewej burty
    for i in range(3):
        z0, z1 = CAN_COLS[i], CAN_COLS[i + 1]
        for (h0, h1) in ((H_SILL, H_WIN_MID), (H_WIN_MID, 4.06)):
            rect(ax, z0 + 0.03, h0 + 0.025, z1 - z0 - 0.06, h1 - h0 - 0.05, fc=COL["glass"], ec="#4e6a78", lw=0.45, z=1)
    poly(ax, [(Z_WS0 + 0.10, H_SILL + 0.03), (Z_WS1 - 0.03, H_SILL + 0.03), (Z_WS1 - 0.03, 4.02), (Z_WS0 + 0.30, 3.90)], fc=COL["glass"], ec="#4e6a78", lw=0.45, z=1)
    rect(ax, CAN_COLS[0], H_SILL - 0.02, CAN_COLS[3] - CAN_COLS[0], 0.03, fc=COL["metal"], ec="#555", lw=0.4, z=1)
    ax.annotate("", xy=(3.37, H_SILL + 0.10), xytext=(3.10, H_SILL + 0.10), arrowprops=dict(arrowstyle="-|>", lw=0.5, color="#4e6a78", mutation_scale=5), zorder=2)
    ax.text(3.21, H_SILL + 0.14, "przesuw", fontsize=4.2, color="#4e6a78", ha="center")
    # podest, belki, stopień, pokład lotniczy
    rect(ax, 2.85, H_PODEST - 0.02, Z_STEP - 2.85, 0.02, fc=COL["wood"], ec=INK, lw=0.7, z=4)
    for z in (FR[5] + 0.06, FR[6], FR[7], Z_STEP - 0.05):
        rect(ax, z - 0.02, H_PODEST - 0.12, 0.04, 0.10, fc=COL["cut"], ec=INK, lw=0.4, z=4)
    rect(ax, Z_STEP, H_DECK - 0.02, zr[1] - Z_STEP, 0.02, fc=COL["wood"], ec=INK, lw=0.7, z=4)
    rect(ax, Z_STEP - 0.02, H_DECK, 0.02, H_PODEST - H_DECK - 0.02, fc=COL["wood"], ec=INK, lw=0.6, z=4)
    rect(ax, Z_STEP - 0.05, H_PODEST - 0.025, 0.05, 0.025, fc=COL["metal"], ec=INK, lw=0.4, z=5)
    # gródź 5
    rect(ax, 2.835, hr[0], 0.03, H_PODEST - 0.12 - hr[0], fc=COL["zc"], ec=INK, lw=0.5, z=4, hatch="////")
    ax.text(2.82, hr[0] + 0.30, "gródź WT\nwr. 5", fontsize=4.6, ha="right", va="center")
    rect(ax, 2.87, hr[0], Z_STEP - 2.87, H_PODEST - 0.12 - hr[0], fc="#efeee8", ec="none", z=0)
    rect(ax, 3.45, H_PODEST - 0.42, 0.40, 0.28, fc="#3a3a3a", ec=INK, lw=0.4, z=3)
    ax.text(3.65, H_PODEST - 0.28, "autopilot 80", fontsize=4.2, color="white", ha="center", va="center", zorder=4)
    ax.text(3.55, hr[0] + 0.06, "pod podestem: kanał linek 67 w osi, autopilot 80, wysokościomierz radiowy 79; niżej kuchnia P2 (+75)", fontsize=4.3, ha="center", va="bottom", color="#555")
    # tablica przyrządów
    t = np.radians(PANEL_TILT)
    tilt = lambda h: Z_PANEL - (h - PANEL_BOT) * np.tan(t)
    f0 = (tilt(PANEL_BOT), PANEL_BOT); f1 = (tilt(PANEL_TOP_W), PANEL_TOP_W); fc_ = (tilt(PANEL_TOP_C), PANEL_TOP_C)
    poly(ax, [f0, f1, (f1[0] - 0.03, f1[1]), (f0[0] - 0.03, f0[1])], fc=COL["blk"], ec=INK, lw=0.7, z=5)
    poly(ax, [(f0[0] - 0.03, f0[1] + 0.05), (f1[0] - 0.03, f1[1] - 0.04), (f1[0] - 0.25, f1[1] - 0.05), (f0[0] - 0.23, f0[1] + 0.06)], fc="#5a5a5a", ec=INK, lw=0.4, z=4)
    ax.text(f1[0] - 0.14, 3.12, "obudowy\nprzyrządów", fontsize=4.0, color="white", ha="center", va="center", rotation=90, zorder=6)
    line(ax, [f1[0], fc_[0]], [f1[1], fc_[1]], **HID)
    # wsporniki tablicy (amortyzatory)
    for h in (PANEL_BOT + 0.08, PANEL_TOP_W - 0.08):
        line(ax, [tilt(h) - 0.25, 2.88], [h, h - 0.06], c="#777", lw=0.6, z=3)
    # osłona przeciwodblaskowa
    poly(ax, [(fc_[0] + 0.01, fc_[1]), (fc_[0] - 0.30, fc_[1] - 0.015), (fc_[0] - 0.30, fc_[1] + 0.02), (fc_[0] + 0.01, fc_[1] + 0.035)], fc=COL["blk"], ec=INK, lw=0.4, z=5)
    # pedał (stojący, oś pod podłogą podestu — C)
    piv = (Z_PEDAL + 0.05, H_PODEST - 0.05)
    line(ax, [piv[0], Z_PEDAL], [piv[1], H_PODEST + 0.12], c=INK, lw=1.2, z=5)
    poly(ax, [(Z_PEDAL - 0.035, H_PODEST + 0.06), (Z_PEDAL - 0.005, H_PODEST + 0.30), (Z_PEDAL + 0.02, H_PODEST + 0.295), (Z_PEDAL - 0.01, H_PODEST + 0.055)], fc=COL["metal"], ec=INK, lw=0.6, z=6)
    circ(ax, *piv, 0.014, fc=INK, z=6)
    # kolumna + wolant
    line(ax, [Z_COL, Z_COL, Z_COL + 0.03, Z_WHEEL - 0.015], [H_PODEST + 0.04, H_PODEST + 0.42, H_PODEST + 0.64, H_WHEEL], c="#3d3d3d", lw=2.4, z=5)
    rect(ax, Z_COL - 0.07, H_PODEST, 0.14, 0.05, fc=COL["metal"], ec=INK, lw=0.4, z=5)
    poly(ax, [(Z_WHEEL - 0.012, H_WHEEL - R_WHEEL), (Z_WHEEL + 0.022, H_WHEEL - R_WHEEL), (Z_WHEEL + 0.022, H_WHEEL + R_WHEEL), (Z_WHEEL - 0.012, H_WHEEL + R_WHEEL)], fc=COL["blk"], ec=INK, lw=0.5, z=6)
    circ(ax, Z_WHEEL + 0.005, H_WHEEL, 0.035, fc="#999", z=7)
    # fotel pilota
    poly(ax, [(3.27, H_SRP - 0.01), (3.70, H_SRP - 0.05), (3.70, H_SRP + 0.03), (3.27, H_SRP + 0.07)], fc=COL["cush"], ec=INK, lw=0.6, z=5)
    poly(ax, [(3.70, H_SRP - 0.04), (3.79, H_SRP + 0.62), (3.85, H_SRP + 0.62), (3.76, H_SRP - 0.04)], fc=COL["cush"], ec=INK, lw=0.6, z=5)
    line(ax, [3.30, 3.30, 3.71, 3.81], [H_PODEST + 0.01, H_SRP - 0.03, H_SRP - 0.07, H_SRP + 0.63], c="#4c5560", lw=1.3, z=4.5)
    line(ax, [3.72, 3.73], [H_PODEST + 0.01, H_SRP - 0.07], c="#4c5560", lw=1.3, z=4.5)
    line(ax, [3.24, 3.78], [H_PODEST + 0.01, H_PODEST + 0.01], c="#4c5560", lw=1.6, z=4.5)
    rect(ax, 3.885, H_PODEST + 0.40, 0.012, 0.80, fc=COL["armor"], ec=INK, lw=0.5, z=5)
    line(ax, [3.89, 3.89], [H_PODEST + 0.02, H_PODEST + 0.40], c="#4c5560", lw=1.0, z=4.5)
    mannequin_side(ax)
    # linia widzenia nad osłoną
    gs = (fc_[0] - 0.30, fc_[1] + 0.02)
    k = (EYE[1] - gs[1]) / (EYE[0] - gs[0])
    zend = zr[0] + 0.02
    line(ax, [EYE[0], zend], [EYE[1], EYE[1] + k * (zend - EYE[0])], c="#c0392b", lw=0.45, ls=(0, (4, 2)), z=3)
    ang = np.degrees(np.arctan(k))
    ax.text(zr[0] + 0.04, EYE[1] + k * (zr[0] + 0.04 - EYE[0]) - 0.03, f"linia widzenia nad osłoną: {ang:.0f}° w dół", fontsize=4.4, color="#c0392b", va="top")
    # elementy w osi (fantom)
    q0, q1 = QUAD
    poly(ax, [(q0, 4.20), (q1, 4.20), (q1, 4.02), (q0, 4.05)], fc="none", ec=PH["c"], lw=PH["lw"], ls=PH["ls"], z=6)
    for dz, hh in ((0.42, 3.86), (0.34, 3.89), (0.18, 3.98), (0.12, 3.98)):
        line(ax, [q0 + dz - 0.05, q0 + dz], [4.04, hh], **PH)
        circ(ax, q0 + dz, hh - 0.02, 0.02, ec="#6d6d6d", lw=0.45, ls=(0, (2, 1)), z=6)
    pd = [(PED_Z0, H_PODEST), (PED_Z1, H_PODEST), (PED_Z1, 2.86), (PED_Z0 + 0.20, 3.18), (PED_Z0 + 0.02, 3.20), (PED_Z0, 3.28)]
    poly(ax, pd, fc="none", ec=PH["c"], lw=PH["lw"], ls=PH["ls"], z=6)
    circ(ax, TRIM_Z, 2.86, 0.15, ec="#6d6d6d", lw=0.5, ls=PH["ls"], z=6)
    # właz 62
    rr = roof_at((HATCH62[0] + HATCH62[1]) / 2, y)
    rect(ax, HATCH62[0], rr + 0.06, HATCH62[1] - HATCH62[0], 0.05, fc=COL["glass"], ec=INK, lw=0.6, z=6)
    circ(ax, HATCH62[1], rr + 0.085, 0.012, fc=INK, z=7)
    # wyposażenie lewej ściany (tło)
    rect(ax, 3.30, 3.00, 0.55, 0.40, fc=COL["ig_l"], ec="#555", lw=0.45, z=1.2, alpha=0.6)
    rect(ax, 3.62, 3.07, 0.13, 0.11, fc=COL["blk"], ec="#333", lw=0.3, z=1.3)
    circ(ax, 3.40, 3.30, 0.035, fc="#333", ec="none", z=1.3)
    rect(ax, 3.42, H_PODEST + 0.03, 0.30, 0.25, fc=COL["ig"], ec="#555", lw=0.45, z=1.2, alpha=0.8)
    rect(ax, 3.00, 3.16, 0.20, 0.15, fc=COL["blk"], ec="#333", lw=0.3, z=1.2)
    # kontekst za stopniem
    rect(ax, 4.68, H_DECK, 0.42, 0.45, fc="none", ec="#999", lw=0.4, ls=(0, (3, 2)), z=1)
    ax.text(4.89, H_DECK + 0.50, "fotel operatora\nradaru (arkusz R)", fontsize=4.4, color="#888", ha="center")
    if tags:
        tag(ax, f1[0] - 0.01, 3.15, "K03", "A", 2.62, 3.05)
        tag(ax, fc_[0] - 0.15, fc_[1] + 0.02, "K04", "C", 2.70, 3.62)
        tag(ax, Z_PEDAL, H_PODEST + 0.20, "K11", "A", 2.62, 2.72)
        tag(ax, Z_WHEEL + 0.01, H_WHEEL + 0.16, "K09", "A", 3.18, 3.98)
        tag(ax, 3.50, H_SRP + 0.03, "K05", "B", 3.42, 2.68 + 0.0)
        tag(ax, 3.89, H_PODEST + 0.85, "K07", "A", 4.06, 3.62)
        tag(ax, (q0 + q1) / 2, 4.12, "K15", "A", 3.30, 4.38)
        tag(ax, (HATCH62[0] + HATCH62[1]) / 2, rr + 0.09, "K23", "A", 3.98, 4.38)
        tag(ax, 3.60, 3.95, "K22", "A", 3.60, 4.38 - 0.0) if False else tag(ax, 3.62, 3.95, "K22", "A", 3.58, 4.33)
        tag(ax, (a[0] + b[0]) / 2, (a[1] + b[1]) / 2 + 0.02, "K21", "A", 2.62, 4.05)
        tag(ax, 4.00, H_PODEST - 0.01, "K01", "B", 4.10, 2.30)
        tag(ax, Z_STEP - 0.01, 2.42, "K02", "B", 4.40, 2.60)
        tag(ax, 3.58, 3.22, "K17", "A", 4.30, 3.30)
        tag(ax, 3.58, H_PODEST + 0.12, "K19", "A", 4.30, 2.95)
        tag(ax, 3.10, 3.27, "K20", "B", 2.62, 3.33)
        tag(ax, PED_Z0 + 0.05, 3.10, "K13", "A", 2.42, 2.62)
        tag(ax, TRIM_Z + 0.10, 2.97, "K14", "A", 4.06, 2.86 + 0.0) if False else tag(ax, TRIM_Z + 0.11, 2.95, "K14", "A", 4.06, 2.82 + 0.0)
        tag(ax, 3.20, 2.80, "K28", "A", 2.42, 2.88)
        tag(ax, 3.65, H_PODEST - 0.15, "K30", "B", 4.10, 2.05)
    return dict(eye_angle=ang)

def dims_AA(ax, hr):
    dim(ax, (Z_PANEL, PANEL_BOT - 0.02), (Z_SRP, PANEL_BOT - 0.02), -3.5, txt="70")
    dim(ax, (Z_PEDAL, H_PODEST + 0.02), (Z_SRP, H_PODEST + 0.02), -11, txt="74")
    dim(ax, (Z_SRP, H_PODEST), (Z_STEP, H_PODEST), -11, txt="50")
    dim(ax, (Z_COL, H_PODEST), (Z_SRP, H_PODEST), -17, txt="58")
    dim(ax, (2.85, hr[0] + 0.20), (Z_STEP, hr[0] + 0.20), 0, txt="135  podest pilotów")
    dim(ax, (FR[5], hr[1] - 0.12), (FR[6], hr[1] - 0.12), 0, txt="46,7")
    dim(ax, (FR[6], hr[1] - 0.12), (FR[7], hr[1] - 0.12), 0, txt="46,7")
    dim(ax, (4.56, H_DECK), (4.56, H_PODEST), 0, txt="30")
    dim(ax, (4.60, H_PODEST), (4.60, roof_at(4.0, -0.5)), 0, txt=f"{(roof_at(4.0,-0.5)-H_PODEST)*100:.0f}")
    dim(ax, (2.47, H_PODEST), (2.47, PANEL_BOT), 0, txt=f"{(PANEL_BOT-H_PODEST)*100:.0f}")
    dim(ax, (2.47, PANEL_BOT), (2.47, PANEL_TOP_W), 0, txt=f"{(PANEL_TOP_W-PANEL_BOT)*100:.0f}")
    dim(ax, (3.97, H_PODEST), (3.97, H_SRP), 0, txt="45")
    dim(ax, (3.97, H_SRP), (3.97, EYE[1]), 0, txt="78")
    dim(ax, (3.97, EYE[1]), (3.97, roof_at(EYE[0], -0.5)), 0, txt=f"{(roof_at(EYE[0],-0.5)-EYE[1])*100:.0f}")
    dim(ax, (Z_WHEEL + 0.06, H_WHEEL - R_WHEEL), (Z_WHEEL + 0.06, H_WHEEL + R_WHEEL), 0, txt="Ø40")
    dim(ax, (Z_WS0, 4.44), (Z_WS1, 4.44), 0, txt="42")
    dim(ax, (Z_WS1, 4.44), (Z_CAN1, 4.44), 0, txt="115  dach osłony")
    for i in range(3):
        dim(ax, (CAN_COLS[i], H_SILL - 0.06), (CAN_COLS[i + 1], H_SILL - 0.06), 0, txt=f"{(CAN_COLS[i+1]-CAN_COLS[i])*100:.0f}")
    dim(ax, (4.22, H_SILL), (4.22, H_WIN_MID), 0, txt="40")
    level(ax, 2.33, H_PODEST, "+255", False); level(ax, 4.98, H_DECK, "+225", True)
    level(ax, 2.33, H_SILL, "+345 parapet", False)
    ax.text(EYE[0] - 0.02, EYE[1] + 0.05, "oko z 362 / h 378", fontsize=4.4, color="#c0392b", ha="right")

# ------------------------------------------------------------------ rzut z góry
def wall_hb(z, h):
    k = half_at_h(h) / 1.437
    w = hb(z) * k
    if z < Z_WS0: w -= (Z_WS0 - z) * 0.55
    return w

def draw_plan(ax, zr, yr, tags=True, hcut=3.10):
    zz = np.linspace(zr[0], zr[1], 160)
    wall = np.array([wall_hb(z, hcut) for z in zz])
    outer = np.array([hb(z) for z in zz])
    for s in (1, -1):
        line(ax, zz, s * outer, c="#a0a0a0", lw=0.45, ls=(0, (9, 3)))
        poly(ax, np.vstack([np.c_[zz, s * wall], np.c_[zz[::-1], s * (wall[::-1] - 0.075)]]), fc=COL["cut"], ec=INK, lw=0.7, z=4)
        poly(ax, np.vstack([np.c_[zz, s * (wall - 0.075)], np.c_[zz[::-1], s * (wall[::-1] - 0.095)]]), fc=COL["lining"], ec="none", z=4)
    ax.text(zr[0] + 0.03, yr[1] - 0.06, "obrys maks. kadłuba (h ≈ 100), kreskowany", fontsize=4.6, color="#888", va="top")
    wl = lambda z: wall_hb(z, H_PODEST) - 0.095
    pan = [(2.85, FR[6]), (FR[6], FR[7]), (FR[7], Z_STEP)]
    pn = 1
    for (a, b) in pan:
        for s in (-1, 1):
            y0, y1 = (0.15, wl(b)) if s > 0 else (-wl(b), -0.15)
            rect(ax, a + 0.006, y0, b - a - 0.012, y1 - y0, fc=COL["wood"], ec="#8a6d3b", lw=0.45, z=1, alpha=0.55)
            ax.text((a + b) / 2, s * 0.95, f"FP-K{pn}", fontsize=4.4, color="#6b4f1d", ha="center", va="center", zorder=2)
            pn += 1
    rect(ax, 2.86, -0.15, Z_STEP - 2.87, 0.30, fc=COL["wood"], ec="#8a6d3b", lw=0.5, z=1, alpha=0.85, hatch="..")
    ax.text(3.98, 0.0, "FP-K7\nzdejm.", fontsize=4.0, ha="center", va="center", color="#6b4f1d", zorder=2)
    rect(ax, Z_STEP, -wl(4.6), zr[1] - Z_STEP, 2 * wl(4.6), fc=COL["wood"], ec="none", z=0, alpha=0.3)
    line(ax, [Z_STEP, Z_STEP], [-wl(4.2), wl(4.2)], c=INK, lw=1.0, z=3)
    ax.text(Z_STEP + 0.03, -wl(4.4) + 0.05, "stopień ↓30\npokład lotn. +225", fontsize=4.5, va="bottom")
    for n in range(4, 12):
        z = FR[n]
        if not (zr[0] < z < zr[1]): continue
        line(ax, [z, z], [yr[0] + 0.05, yr[1] - 0.12], c="#999", lw=0.3, ls=(0, (2, 2)), z=1)
        ax.text(z, yr[1] - 0.10, f"wr. {n}", fontsize=4.8, ha="center", va="bottom")
    # tablica
    rect(ax, Z_PANEL - 0.03, -0.635, 0.03, 1.27, fc=COL["blk"], ec=INK, lw=0.7, z=5)
    rect(ax, Z_PANEL - 0.25, -0.60, 0.22, 1.20, fc="#bdbdbd", ec="#666", lw=0.3, z=4)
    rect(ax, Z_PANEL - 0.33, -0.66, 0.31, 1.32, fc="none", ec="#6d6d6d", lw=0.45, z=5, ls=(0, (3, 2)))
    ax.text(Z_PANEL - 0.14, 0.0, "obudowy przyrządów", fontsize=4.2, rotation=90, ha="center", va="center", zorder=6)
    # szyba (nad cięciem)
    for s in (1, -1):
        line(ax, [Z_WS0, Z_WS0 + 0.10, Z_WS1, Z_CAN1], [s * 0.0, s * 0.62, s * 0.98, s * 0.98], **HID)
    for s, lab in ((-1, "PILOT"), (1, "2. PILOT")):
        yc = s * Y_SEAT
        rect(ax, 3.27, yc - 0.23, 0.43, 0.46, fc=COL["cush"], ec=INK, lw=0.6, z=5, r=0.03)
        rect(ax, 3.70, yc - 0.25, 0.12, 0.50, fc=COL["cush"], ec=INK, lw=0.6, z=5)
        rect(ax, 3.885, yc - 0.25, 0.012, 0.50, fc=COL["armor"], ec=INK, lw=0.5, z=5)
        ax.text(3.49, yc, lab, fontsize=5, ha="center", va="center", color="white", weight="bold", zorder=6)
        circ(ax, Z_COL, yc, 0.03, fc="#444", z=6)
        rect(ax, Z_WHEEL - 0.015, yc - R_WHEEL, 0.03, 2 * R_WHEEL, fc=COL["blk"], ec=INK, lw=0.5, z=6)
        line(ax, [Z_COL, Z_WHEEL], [yc, yc], c="#444", lw=1.5, z=6)
        for dy in (-0.15, 0.15):
            rect(ax, Z_PEDAL - 0.045, yc + dy - 0.12, 0.09, 0.24, fc=COL["metal"], ec=INK, lw=0.5, z=5)
        circ(ax, Z_SRP, yc, 0.02, fc="#c0392b", ec="none", z=7)
    ax.text(Z_SRP + 0.03, -Y_SEAT - 0.30, "SRP = SEAT_pilot", fontsize=4.4, color="#c0392b")
    rect(ax, PED_Z0, -PED_W / 2, PED_Z1 - PED_Z0, PED_W, fc=COL["blk"], ec=INK, lw=0.6, z=5)
    ax.text((PED_Z0 + PED_Z1) / 2, 0, "PULPIT", fontsize=4.6, color="white", ha="center", va="center", rotation=90, zorder=6)
    rect(ax, TRIM_Z - 0.10, -0.21, 0.20, 0.40, fc="#6a6a6a", ec=INK, lw=0.4, z=5)
    for yv, d in ((-0.15, 0.30), (-0.085, 0.22), (0.13, 0.30)):
        rect(ax, TRIM_Z - d / 2, yv - 0.013, d, 0.026, fc=COL["blk"], ec=INK, lw=0.4, z=6)
    rect(ax, QUAD[0], -0.11, QUAD[1] - QUAD[0], 0.22, fc="none", ec="#6d6d6d", lw=0.5, z=7, ls=(0, (3, 2)))
    rect(ax, HATCH62[0], -HATCH62[2], HATCH62[1] - HATCH62[0], 2 * HATCH62[2], fc="none", ec="#6d6d6d", lw=0.5, z=7, ls=(0, (3, 2)))
    ax.text(HATCH62[0] + 0.02, HATCH62[2] - 0.04, "właz 62 (dach)", fontsize=4.2, color="#666", va="top")
    for s in (-1, 1):
        w0 = wall_hb(3.55, hcut) - 0.095
        rect(ax, 3.30, s * w0 - (0.06 if s > 0 else 0), 0.55, 0.06, fc=COL["ig"], ec=INK, lw=0.45, z=5)
        w1 = wl(3.55)
        rect(ax, 3.42, s * w1 - (0.08 if s > 0 else 0), 0.30, 0.08, fc=COL["ig_l"], ec=INK, lw=0.45, z=4.8)
    w2 = wall_hb(3.10, hcut) - 0.095
    rect(ax, 3.00, -w2, 0.20, 0.15, fc=COL["blk"], ec=INK, lw=0.4, z=5)
    circ(ax, 4.08, wl(4.08) - 0.08, 0.055, fc="#b22", ec=INK, lw=0.4, z=5)
    ax.annotate("", xy=(3.96, 0.0), xytext=(4.80, 0.0), arrowprops=dict(arrowstyle="-|>", color="#7b3fa0", lw=1.0, mutation_scale=6), zorder=9)
    for s in (-1, 1):
        ax.annotate("", xy=(3.95, s * 0.40), xytext=(3.99, s * 0.04), arrowprops=dict(arrowstyle="-|>", color="#7b3fa0", lw=0.8, mutation_scale=5), zorder=9)
    ax.text(4.55, 0.05, "dojście z pokładu lotniczego", fontsize=4.4, color="#7b3fa0", ha="center", va="bottom", zorder=9)
    if tags:
        tag(ax, Z_PANEL - 0.02, 0.45, "K03", "A", 2.62, 0.45)
        tag(ax, PED_Z0 + 0.10, -0.18, "K13", "A", 2.62, -0.25)
        tag(ax, TRIM_Z + 0.05, 0.13, "K14", "A", 3.95, 0.42 - 0.0) if False else tag(ax, TRIM_Z + 0.06, 0.13, "K14", "A", 4.05, 0.28)
        tag(ax, 3.40, 0.62, "K06", "B", 3.40, 1.05)
        tag(ax, 3.885, 0.70, "K08", "A", 3.98, 1.05)
        tag(ax, Z_WHEEL, 0.66, "K10", "A", 3.12, 1.05)
        tag(ax, Z_PEDAL, 0.72, "K12", "A", 2.78, 1.05)
        tag(ax, 3.10, -w2 + 0.07, "K20", "B", 2.78, -1.05)
        tag(ax, 4.08, wl(4.08) - 0.08, "K32", "C", 4.40, 0.95)
        tag(ax, 3.40, -0.62, "K05", "B", 3.40, -1.05)
        tag(ax, 3.885, -0.70, "K07", "A", 3.98, -1.05)
        tag(ax, Z_WHEEL, -0.66, "K09", "A", 3.12, -1.05) if False else tag(ax, Z_WHEEL, -0.66, "K09", "A", 3.18, -1.05)

def dims_plan(ax, yr):
    dim(ax, (3.27, -Y_SEAT - 0.23), (3.27, -Y_SEAT + 0.23), 4.0, txt="46")
    dim(ax, (4.02, -Y_SEAT), (4.02, Y_SEAT), 0, txt="100  osie foteli")
    dim(ax, (Z_PANEL + 0.02, -0.635), (Z_PANEL + 0.02, 0.635), 0, txt="127")
    dim(ax, (3.27, yr[0] + 0.18), (3.70, yr[0] + 0.18), 0, txt="43")
    dim(ax, (Z_PANEL, yr[0] + 0.10), (Z_SRP, yr[0] + 0.10), 0, txt="70")
    dim(ax, (2.85, yr[0] + 0.02), (FR[6], yr[0] + 0.02), 0, txt="46,7")
    dim(ax, (FR[6], yr[0] + 0.02), (FR[7], yr[0] + 0.02), 0, txt="46,7")
    dim(ax, (PED_Z0, 0.30), (PED_Z1, 0.30), 0, txt="46")
    dim(ax, (Z_PEDAL - 0.08, -Y_SEAT - 0.15), (Z_PEDAL - 0.08, -Y_SEAT + 0.15), 0, txt="30")

# ------------------------------------------------------------------ rzut sufitu
def draw_ceiling(ax, zr, yr, tags=True):
    """Rzut sufitu (widok w górę, rysowany jak rzut z góry: L u dołu, P u góry)."""
    zz = np.linspace(zr[0], zr[1], 160)
    sill = np.array([wall_hb(z, H_SILL) for z in zz])
    for s in (1, -1):
        poly(ax, np.vstack([np.c_[zz, s * sill], np.c_[zz[::-1], s * (sill[::-1] - 0.075)]]), fc=COL["cut"], ec=INK, lw=0.7, z=4)
    ax.text(zr[0] + 0.03, yr[1] - 0.06, "obrys = parapet okien h 345", fontsize=4.6, color="#888", va="top")
    RAIL = 0.70; SIDE = 0.98
    # szyba przednia (4 tafle)
    for s in (1, -1):
        poly(ax, [(Z_WS0, 0), (Z_WS0 + 0.05, s * 0.45), (Z_WS1, s * 0.45), (Z_WS1, 0)], fc=COL["glass"], ec=INK, lw=0.6, z=3)
        poly(ax, [(Z_WS0 + 0.05, s * 0.45), (Z_WS0 + 0.16, s * SIDE), (Z_WS1, s * SIDE), (Z_WS1, s * 0.45)], fc=COL["glass"], ec=INK, lw=0.6, z=3)
    # okna boczne (rzut) i tafle dachu
    for i in range(3):
        z0, z1 = CAN_COLS[i], CAN_COLS[i + 1]
        for s in (1, -1):
            rect(ax, z0, s * RAIL if s > 0 else -SIDE, z1 - z0, SIDE - RAIL, fc=COL["glass"], ec=INK, lw=0.5, z=3)
            rect(ax, z0, 0.05 if s > 0 else -RAIL, z1 - z0, RAIL - 0.05, fc=COL["glass"], ec=INK, lw=0.5, z=3, alpha=0.75)
    # łuki ramy, belka środkowa, szyny
    for zc in [Z_WS1] + CAN_COLS[1:]:
        rect(ax, zc - 0.02, -SIDE, 0.04, 2 * SIDE, fc=COL["metal"], ec=INK, lw=0.5, z=5)
    for yv in (-RAIL, RAIL):
        rect(ax, Z_WS1, yv - 0.02, Z_CAN1 - Z_WS1, 0.04, fc=COL["metal"], ec=INK, lw=0.5, z=5)
    rect(ax, Z_WS1, -0.05, Z_CAN1 - Z_WS1, 0.10, fc=COL["metal"], ec=INK, lw=0.5, z=5)
    rect(ax, Z_WS0 - 0.01, -0.02, Z_WS1 - Z_WS0 + 0.01, 0.04, fc=COL["metal"], ec=INK, lw=0.4, z=5)
    # właz 62
    h0, h1, hw = HATCH62
    rect(ax, h0 - 0.03, -hw - 0.03, h1 - h0 + 0.06, 2 * hw + 0.06, fc=COL["metal"], ec=INK, lw=0.7, z=6)
    rect(ax, h0, -hw, h1 - h0, 2 * hw, fc=COL["glass"], ec=INK, lw=0.6, z=7, hatch="///")
    for yv in (-hw + 0.06, hw - 0.06):
        rect(ax, h1 - 0.02, yv - 0.04, 0.05, 0.08, fc="#555", ec=INK, lw=0.4, z=8)
    rect(ax, h0 + 0.02, -0.08, 0.05, 0.16, fc="#c0392b", ec=INK, lw=0.4, z=8)
    ax.text((h0 + h1) / 2, 0.0, "62", fontsize=5.5, ha="center", va="center", weight="bold", zorder=9, bbox=dict(fc="white", ec="none", pad=0.4))
    # kwadrant i sterowniki radia
    q0, q1 = QUAD
    rect(ax, q0, -0.11, q1 - q0, 0.22, fc="#2a2a2a", ec=INK, lw=0.6, z=8)
    for yv in (-0.05, 0.05):
        rect(ax, q1 - 0.03, yv - 0.012, 0.10, 0.024, fc="#888", ec=INK, lw=0.4, z=9)
        circ(ax, q1 + 0.08, yv, 0.025, fc=INK, z=9)
        rect(ax, q0 + 0.05, yv - 0.01, 0.12, 0.02, fc="#777", ec=INK, lw=0.3, z=9)
        circ(ax, q0 + 0.18, yv, 0.02, fc="#ddd", ec=INK, lw=0.3, z=9)
    circ(ax, q0 + 0.28, -0.135, 0.022, fc="#555", z=9); circ(ax, q0 + 0.28, 0.135, 0.028, fc="#555", z=9)
    rect(ax, Z_WS1 + 0.02, -0.11, 0.10, 0.22, fc="#333", ec=INK, lw=0.5, z=8)
    for yv in (-0.055, 0.055):
        circ(ax, Z_WS1 + 0.07, yv, 0.03, fc="#666", ec="#ddd", lw=0.3, z=9)
    # wycieraczki
    for s in (1, -1):
        rect(ax, Z_WS1 - 0.07, s * 0.22 - 0.04, 0.06, 0.08, fc="#333", ec=INK, lw=0.4, z=8)
        line(ax, [Z_WS1 - 0.04, Z_WS0 + 0.10], [s * 0.22, s * 0.22], c="#333", lw=1.0, z=8)
    # dach za osłoną: wręgi i podłużnice
    hz = np.linspace(Z_CAN1, zr[1], 50)
    for n in range(8, 12):
        z = FR[n]
        if z < zr[1]:
            line(ax, [z, z], [-wall_hb(z, H_SILL) + 0.075, wall_hb(z, H_SILL) - 0.075], c="#8f8f88", lw=1.4, z=2)
            ax.text(z, yr[1] - 0.10, f"wr. {n}", fontsize=4.8, ha="center", va="bottom")
    for yv in np.arange(-1.1, 1.11, 0.22):
        line(ax, [Z_CAN1 + 0.03, zr[1]], [yv, yv], c="#b0b0a8", lw=0.4, z=1)
    rect(ax, Z_CAN1, -1.2, zr[1] - Z_CAN1, 2.4, fc=COL["lining"], ec="none", z=0, alpha=0.35)
    # właz sygnałowy 14 (C), lampy, przepusty
    rect(ax, 4.36, -0.22, 0.40, 0.44, fc="#d8d6cc", ec=INK, lw=0.6, z=5)
    line(ax, [4.36, 4.36], [-0.22, 0.22], c=INK, lw=1.6, z=6)
    ax.text(4.56, 0.0, "14", fontsize=5.2, ha="center", va="center", weight="bold", zorder=7)
    for yv in (-0.45, 0.45):
        circ(ax, 4.30, yv, 0.06, fc="#f3e8a6", ec=INK, lw=0.5, z=5)
    circ(ax, 4.98, 0.0, 0.04, fc="#888", ec=INK, lw=0.4, z=5)
    ax.text(4.98, -0.07, "100", fontsize=4.2, ha="center", va="top")
    ax.add_patch(Ellipse((4.62, 0.0), 0.36, 0.06, fc="none", ec="#777", lw=0.5, ls=(0, (3, 2)), zorder=5))
    ax.text(4.62, 0.06, "antena ramowa 21 (na zewn.)", fontsize=4.0, color="#777", ha="center", va="bottom")
    for s in (1, -1):
        rect(ax, 3.20, s * (RAIL + 0.03) - 0.015, 0.40, 0.03, fc="#444", ec=INK, lw=0.4, z=6)
    # przewody na suficie
    line(ax, [Z_WS1 + 0.12, q0], [0.0, 0.0], c="#d35400", lw=1.0, z=7)
    line(ax, [q1 + 0.12, Z_CAN1, zr[1]], [0.08, 0.08, 0.08], c="#2c3e50", lw=1.1, z=7)
    line(ax, [q1 + 0.12, Z_CAN1, zr[1]], [-0.08, -0.08, -0.08], c="#2c3e50", lw=1.1, z=7)
    ax.text(4.80, 0.12, "linki przepustnic/śmigieł → mechanik, gondole", fontsize=4.0, color="#2c3e50", ha="center", va="bottom", zorder=8)
    if tags:
        tag(ax, (q0 + q1) / 2, -0.11, "K15", "A", 3.30, -1.25)
        tag(ax, Z_WS1 + 0.07, 0.11, "K16", "B", 3.05, 1.25)
        tag(ax, h0 + 0.2, hw, "K23", "A", 3.90, 1.25)
        tag(ax, Z_WS1 - 0.04, -0.22, "K24", "A", 2.80, -1.25)
        tag(ax, 2.80, 0.30, "K21", "A", 2.62, 1.25)
        tag(ax, 3.60, -0.85, "K22", "A", 3.75, -1.25)
        tag(ax, FR[8], 0.9, "K26", "B", 4.40, 1.25)
        tag(ax, 4.80, -0.66, "K27", "C", 4.75, -1.25)

# ------------------------------------------------------------------ przekroje poprzeczne
def hull_section(ax, lining_from=H_PODEST):
    out = xsec_full(); inn = inner_offset(out, 0.075)
    poly(ax, out, fc=COL["hull"], ec=INK, lw=1.0, z=1)
    poly(ax, np.vstack([out, inn[::-1]]), fc=COL["cut"], ec="none", z=2)
    line(ax, inn[:, 0], inn[:, 1], c=INK, lw=0.5, z=3)
    for s in (1, -1):
        g = [(s * 1.12, 3.45), (s * 1.00, 3.66), (s * 0.88, 3.88), (s * 0.70, 4.08)]
        gi = [(s * (abs(x) - 0.075), y - 0.02) for x, y in g]
        poly(ax, g + gi[::-1], fc=COL["glass"], ec=INK, lw=0.5, z=4)
        hh = np.linspace(lining_from, H_SILL, 12)
        yy_ = np.array([half_at_h(h) - 0.075 for h in hh])
        poly(ax, np.vstack([np.c_[s * yy_, hh], np.c_[s * (yy_[::-1] - 0.02), hh[::-1]]]), fc=COL["lining"], ec="none", z=4)
    seg = np.cumsum(np.r_[0, np.hypot(*np.diff(out, axis=0).T)])
    for sd in np.arange(0.11, seg[-1], 0.22):
        i = np.searchsorted(seg, sd) - 1
        f = (sd - seg[i]) / (seg[i + 1] - seg[i])
        p = inn[i] + f * (inn[i + 1] - inn[i])
        circ(ax, p[0], p[1], 0.013, fc=INK, ec="none", z=5)
    return out, inn

def floors_section(ax):
    yw = half_at_h(H_PODEST) - 0.075
    rect(ax, -yw, H_PODEST - 0.02, 2 * yw, 0.02, fc=COL["wood"], ec=INK, lw=0.7, z=5)
    rect(ax, -yw, H_PODEST - 0.12, 2 * yw, 0.10, fc="none", ec="#777", lw=0.4, z=5, ls=(0, (3, 2)))
    rect(ax, -0.15, H_PODEST - 0.37, 0.30, 0.25, fc=COL["metal"], ec=INK, lw=0.5, z=5)
    ax.text(0, H_PODEST - 0.245, "67", fontsize=4.6, ha="center", va="center", zorder=6)
    for yv, lab in ((-0.58, "80"), (0.56, "79")):
        rect(ax, yv - 0.20, H_PODEST - 0.42, 0.40, 0.28, fc="#3a3a3a", ec=INK, lw=0.4, z=5)
        ax.text(yv, H_PODEST - 0.28, lab, fontsize=4.6, color="white", ha="center", va="center", zorder=6)
    yk = half_at_h(H_GALLEY) - 0.075
    rect(ax, -yk, H_GALLEY - 0.02, 2 * yk, 0.02, fc=COL["wood"], ec=INK, lw=0.6, z=5)
    rect(ax, -yk, H_GALLEY - 0.10, 2 * yk, 0.08, fc="none", ec="#999", lw=0.3, z=5, ls=(0, (3, 2)))
    return yw, yk

def draw_BB(ax, tags=True):
    """Przekrój z = 370, widok do przodu (L po lewej)."""
    hull_section(ax)
    yw, yk = floors_section(ax)
    ax.text(0, 1.30, "KUCHNIA P2 (dół), podłoga +75\n→ arkusz G", fontsize=5, ha="center", va="center", color="#777")
    rect(ax, -0.275, H_GALLEY, 0.55, 1.40, fc="none", ec="#999", lw=0.45, z=3, ls=(0, (3, 2)))
    ax.text(0, H_GALLEY + 1.43, "drzwi WT w gr. 5 (w tle)", fontsize=4.4, color="#888", ha="center")
    # szyba przednia w tle (słupki)
    for yv in (-0.45, 0.0, 0.45):
        line(ax, [yv, yv * 1.05], [3.55, 4.18], c="#8a9ba5", lw=1.2, z=2.5)
    pt = [(-0.635, PANEL_BOT), (0.635, PANEL_BOT), (0.635, PANEL_TOP_W), (0.22, PANEL_TOP_W), (0.20, PANEL_TOP_C), (-0.20, PANEL_TOP_C), (-0.22, PANEL_TOP_W), (-0.635, PANEL_TOP_W)]
    poly(ax, pt, fc=COL["blk"], ec=INK, lw=0.6, z=4)
    for xi in np.linspace(-0.56, 0.56, 10):
        circ(ax, xi, 3.20, 0.037, fc="#4a4a4a", ec="#999", lw=0.25, z=5)
    for xi in (-0.10, 0.10):
        circ(ax, xi, 3.36, 0.045, fc="#4a4a4a", ec="#999", lw=0.25, z=5)
    # osłona przeciwodblaskowa
    rect(ax, -0.66, PANEL_TOP_W, 1.32, 0.02, fc=COL["blk"], ec=INK, lw=0.3, z=4)
    # pulpit
    poly(ax, [(-PED_W / 2, H_PODEST), (PED_W / 2, H_PODEST), (PED_W / 2, 3.20), (0.15, 3.28), (-0.15, 3.28), (-PED_W / 2, 3.20)], fc="#303030", ec=INK, lw=0.6, z=6)
    for yv in np.linspace(-0.17, 0.17, 7):
        rect(ax, yv - 0.01, 2.95, 0.02, 0.05, fc="#ccc", ec="none", z=7)
    for s in (-1, 1):
        yc = s * Y_SEAT
        line(ax, [yc, yc], [H_PODEST, H_WHEEL - 0.05], c="#444", lw=1.8, z=6)
        rect(ax, yc - 0.07, H_PODEST, 0.14, 0.05, fc=COL["metal"], ec=INK, lw=0.4, z=6)
        for dy in (-0.15, 0.15):
            rect(ax, yc + dy - 0.045, H_PODEST + 0.06, 0.09, 0.24, fc=COL["metal"], ec=INK, lw=0.45, z=5)
        circ(ax, yc, H_WHEEL, R_WHEEL, fc="none", ec=INK, lw=1.6, z=8)
        circ(ax, yc, H_WHEEL, R_WHEEL - 0.025, fc="none", ec="#666", lw=0.4, z=8)
        line(ax, [yc - R_WHEEL, yc - 0.04], [H_WHEEL - 0.02, H_WHEEL], c=INK, lw=1.0, z=8)
        line(ax, [yc + 0.04, yc + R_WHEEL], [H_WHEEL, H_WHEEL - 0.02], c=INK, lw=1.0, z=8)
        circ(ax, yc, H_WHEEL, 0.045, fc="#888", ec=INK, lw=0.5, z=9)
        # siedzisko (przecięte), rama
        rect(ax, yc - 0.23, H_SRP - 0.05, 0.46, 0.08, fc=COL["cush"], ec=INK, lw=0.7, z=7, hatch="////")
        for dy in (-0.21, 0.21):
            line(ax, [yc + dy, yc + dy], [H_PODEST, H_SRP - 0.05], c="#4c5560", lw=1.3, z=7)
        line(ax, [yc - 0.21, yc + 0.21], [H_PODEST + 0.15, H_PODEST + 0.15], c="#4c5560", lw=0.9, z=7)
        rect(ax, yc - 0.25, H_SRP + 0.03, 0.50, 0.60, fc="none", **{k: v for k, v in PH.items() if k != "c"}, ec=PH["c"], z=7)
        circ(ax, yc, EYE[1], 0.016, fc="#c0392b", ec="none", z=9)
    for yv, d in ((-0.15, 0.30), (-0.085, 0.22), (0.13, 0.30)):
        rect(ax, yv - 0.013, 2.86 - d / 2, 0.026, d, fc=COL["blk"], ec=INK, lw=0.5, z=8, hatch="////")
    rect(ax, -0.11, 4.00, 0.22, 0.20, fc="#2a2a2a", ec=INK, lw=0.6, z=6)
    for dy in (-0.05, 0.05):
        line(ax, [dy, dy], [4.00, 3.88], c=INK, lw=1.0, z=6)
        circ(ax, dy, 3.87, 0.026, fc=INK, z=7)
    rect(ax, -HATCH62[2], 4.205, 2 * HATCH62[2], 0.05, fc=COL["glass"], ec=INK, lw=0.6, z=7, hatch="////")
    # panele ścian
    for s in (-1, 1):
        y0 = half_at_h(3.2) - 0.095
        rect(ax, s * y0 - (0.06 if s > 0 else 0), 3.00, 0.06, 0.40, fc=COL["ig"], ec=INK, lw=0.5, z=6)
        y1 = half_at_h(2.7) - 0.095
        rect(ax, s * y1 - (0.08 if s > 0 else 0), H_PODEST, 0.08, 0.25, fc=COL["ig_l"], ec=INK, lw=0.45, z=6)
    if tags:
        tag(ax, 0.9, H_PODEST - 0.01, "K01", "B", 1.05, 2.05)
        tag(ax, -0.58, H_PODEST - 0.35, "K30", "B", -1.00, 2.00)
        tag(ax, 0.0, H_PODEST - 0.30, "K29", "A", 0.20, 1.95)
        tag(ax, 0.0, 4.10, "K15", "A", 0.40, 4.40)
        tag(ax, -0.20, 4.23, "K23", "A", -0.55, 4.40)
        tag(ax, 0.94, 3.70, "K22", "A", 1.30, 3.95)
        tag(ax, -Y_SEAT - 0.15, H_WHEEL + 0.12, "K09", "A", -1.05, 3.62)
        tag(ax, Y_SEAT + 0.12, H_SRP - 0.01, "K06", "B", 1.05, 2.95)
        tag(ax, -Y_SEAT - 0.15, H_PODEST + 0.20, "K11", "A", -1.05, 2.70)
        tag(ax, 0.13, 2.95, "K14", "A", 0.30, 2.30 + 0.0) if False else tag(ax, 0.13, 2.80, "K14", "A", 0.30, 2.18 + 0.47)
        tag(ax, -0.20, 2.80, "K13", "A", -0.35, 2.12 + 0.55)
        tag(ax, 1.20, 3.20, "K18", "A", 1.45, 3.35)
        tag(ax, -1.20, 3.25, "K17", "A", -1.42, 3.48)
        tag(ax, -1.35, 2.30, "K28", "A", -1.55, 2.55) if False else tag(ax, -1.30, 2.90, "K28", "A", -1.50, 3.05)
    return yw, yk

def dims_BB(ax, yw, yk, low=True):
    dim(ax, (-yw, H_PODEST), (yw, H_PODEST), -5, txt=f"{2*yw*100:.0f}  podest")
    if low: dim(ax, (-1.47, 0.62), (1.47, 0.62), -3, txt="294  szer. maks.")
    dim(ax, (-Y_SEAT, 3.66), (Y_SEAT, 3.66), 0, txt="100")
    dim(ax, (-PED_W / 2, 3.56), (PED_W / 2, 3.56), 0, txt="45")
    dim(ax, (-Y_SEAT - 0.23, H_SRP + 0.10), (-Y_SEAT + 0.23, H_SRP + 0.10), 0, txt="46")
    dim(ax, (0.80, H_PODEST), (0.80, 4.20), 0, txt=f"{(4.20-H_PODEST)*100:.0f}")
    if low: dim(ax, (-1.0, H_GALLEY), (-1.0, H_PODEST - 0.12), 0, txt=f"{(H_PODEST-0.12-H_GALLEY)*100:.0f}  pod podestem")
    else: ax.text(-1.0, 1.75, f"↓ {(H_PODEST-0.12-H_GALLEY)*100:.0f} do podłogi kuchni (+75)", fontsize=4.6, color=DIMC)
    dim(ax, (-0.635, PANEL_BOT - 0.04), (0.635, PANEL_BOT - 0.04), 0, txt="127")
    dim(ax, (Y_SEAT + 0.28, H_WHEEL - R_WHEEL), (Y_SEAT + 0.28, H_WHEEL + R_WHEEL), 0, txt="Ø40")
    dim(ax, (Y_SEAT + 0.38, H_PODEST), (Y_SEAT + 0.38, H_WHEEL), 0, txt="75")
    level(ax, -1.60, H_PODEST, "+255", False); level(ax, -1.60, H_GALLEY, "+75", False)
    level(ax, 1.60, 4.27, "+427", True); level(ax, 1.60, H_SILL, "+345", True)
    ax.text(0.04, 0.10, "kil +20", fontsize=4.6, color=DIMC)

def draw_CC(ax, tags=True):
    """Przekrój z = 3,25, widok do tyłu (P po lewej!)."""
    hull_section(ax)
    yw, yk = floors_section(ax)
    M = -1  # lustro: patrząc do tyłu prawa burta jest po lewej stronie rysunku
    # pokład lotniczy za stopniem (w tle) i stopień
    yd = half_at_h(H_DECK) - 0.075
    rect(ax, -yd, H_DECK - 0.02, 2 * yd, 0.02, fc=COL["wood"], ec="#555", lw=0.4, z=2.5, alpha=0.7)
    rect(ax, -yw, H_DECK, 2 * yw, H_PODEST - H_DECK, fc="none", ec="#555", lw=0.5, z=2.6)
    # stanowiska w tle: radar (L -> po prawej rysunku), radio (P -> po lewej)
    yr_ = M * -0.65
    rect(ax, yr_ - 0.22, H_DECK, 0.44, 0.45, fc="none", ec="#777", lw=0.5, z=2.6)
    rect(ax, yr_ - 0.25, H_DECK + 0.45, 0.50, 0.55, fc="none", ec="#777", lw=0.5, z=2.6)
    ax.text(yr_, H_DECK + 1.10, "operator\nradaru 73", fontsize=4.4, color="#666", ha="center")
    rect(ax, M * 1.25, H_DECK + 0.72, 0.75, 0.04, fc="#999", ec="#666", lw=0.4, z=2.6)
    rect(ax, M * 0.95, H_DECK + 0.76, 0.40, 0.55, fc="none", ec="#777", lw=0.5, z=2.6)
    ax.text(M * 0.85, H_DECK + 1.36, "stolik radia 87\n(arkusz R)", fontsize=4.4, color="#666", ha="center")
    rect(ax, M * -0.18, H_DECK, 0.36, 1.0, fc="none", ec="#999", lw=0.4, ls=(0, (3, 2)), z=2.6)
    ax.text(0, H_DECK + 1.04, "przejście do\nmechanika", fontsize=4.2, color="#777", ha="center")
    # oparcia foteli, pancerz
    for s in (-1, 1):
        yc = M * s * Y_SEAT
        rect(ax, yc - 0.25, H_SRP - 0.04, 0.50, 0.66, fc=COL["cush"], ec=INK, lw=0.7, z=6)
        rect(ax, yc - 0.23, H_SRP - 0.05, 0.46, 0.08, fc=COL["cush"], ec=INK, lw=0.6, z=6.5)
        rect(ax, yc - 0.25, H_PODEST + 0.40, 0.50, 0.80, fc="none", ec=COL["armor"], lw=1.0, z=5.5, ls=(0, (4, 2)))
        for dy in (-0.21, 0.21):
            line(ax, [yc + dy, yc + dy], [H_PODEST, H_SRP - 0.05], c="#4c5560", lw=1.3, z=6)
        ax.text(yc, H_SRP + 0.30, "PILOT" if s < 0 else "2. PILOT", fontsize=5, color="white", weight="bold", ha="center", zorder=7)
    # trymery (przecięte w tle), pulpit przecięty
    poly(ax, [(-PED_W / 2, H_PODEST), (PED_W / 2, H_PODEST), (PED_W / 2, 2.95), (-PED_W / 2, 2.95)], fc="#303030", ec=INK, lw=0.6, z=6, hatch="////")
    for yv, d in ((-0.15, 0.30), (-0.085, 0.22), (0.13, 0.30)):
        circ(ax, M * yv, 2.86, 0.0, z=1)
        rect(ax, M * yv - 0.013, 2.86 - d / 2, 0.026, d, fc=COL["blk"], ec=INK, lw=0.5, z=5.8)
    rect(ax, -0.11, 4.00, 0.22, 0.20, fc="#2a2a2a", ec=INK, lw=0.6, z=6, hatch="////")
    for dy in (-0.05, 0.05):
        line(ax, [dy, dy], [4.00, 3.88], c=INK, lw=1.0, z=6)
        circ(ax, dy, 3.87, 0.026, fc=INK, z=7)
    # wręga 8 w tle (pierścień) za osłoną
    rect(ax, -0.25, 3.98, 0.50, 0.04, fc="#999", ec="#666", lw=0.3, z=2.4)
    if tags:
        tag(ax, M * -Y_SEAT, H_SRP + 0.55, "K05", "B", 1.10, 3.95)
        tag(ax, M * Y_SEAT, H_SRP + 0.55, "K06", "B", -1.10, 3.95)
        tag(ax, M * -Y_SEAT + 0.24, H_PODEST + 1.10, "K07", "A", 1.30, 3.35)
        tag(ax, M * Y_SEAT - 0.24, H_PODEST + 1.10, "K08", "A", -1.30, 3.35)
        tag(ax, 0.0, 2.75, "K13", "A", 0.30, 2.05 + 0.6)
        tag(ax, M * -0.15, 2.95, "K14", "A", 0.40, 3.30) if False else tag(ax, M * -0.15, 2.98, "K14", "A", 0.05, 3.55 - 0.05)
        tag(ax, 0.0, 4.10, "K15", "A", 0.40, 4.40)
        tag(ax, 0.6, H_DECK + 0.15, "K02", "B", 1.05, 2.05)
    return yw, yk

# ------------------------------------------------------------------ ściany boczne
def draw_wall(ax, side, zr, hr, tags=True):
    """Ściana burty widziana od środka. side=-1 lewa (dziób w prawo), +1 prawa (dziób w lewo). Oś x = z."""
    S = side
    sw = lambda z: roof_at(z, 0.70) + 0.06   # szyna dachu osłony (|y| = 0,70)
    zz = np.linspace(zr[0], zr[1], 120)
    # tło ściany
    floor = lambda z: H_PODEST if z < Z_STEP else H_DECK
    poly(ax, [(zr[0], H_PODEST)] + [(z, sw(z)) for z in zz] + [(zr[1], H_DECK), (Z_STEP, H_DECK), (Z_STEP, H_PODEST)], fc="#e4e2d8", ec="none", z=0)
    # wyściółka: panele między wręgami
    edges = [2.62, FR[5], FR[6], FR[7], FR[8], FR[9], zr[1]]
    for a, b in zip(edges[:-1], edges[1:]):
        a2, b2 = a + 0.02, b - 0.02
        f = floor((a + b) / 2)
        top_ = min(H_SILL - 0.04, sw(a2) - 0.05)
        if b < Z_WS0 + 0.1: continue
        rect(ax, a2, f + 0.03, b2 - a2, top_ - f - 0.03, fc=COL["lining"], ec="#8f846b", lw=0.45, z=1, alpha=0.75)
        for zz_ in np.arange(a2 + 0.03, b2 - 0.01, 0.10):
            for hh in (f + 0.06, top_ - 0.03):
                circ(ax, zz_, hh, 0.006, fc="#555", ec="none", z=1.5)
        # przeszycia (pikowanie)
        for hh in np.arange(f + 0.15, top_ - 0.05, 0.15):
            line(ax, [a2 + 0.02, b2 - 0.02], [hh, hh], c="#a39779", lw=0.3, ls=(0, (1, 1.5)), z=1.2)
    # wręgi
    for n in range(4, 11):
        z = FR[n]
        if not (zr[0] < z < zr[1]): continue
        f = floor(z)
        rect(ax, z - 0.0125, f, 0.025, sw(z) - f, fc=COL["ig"], ec=INK, lw=0.4, z=2)
        ax.text(z, hr[0] + 0.02, f"wr. {n}", fontsize=4.8, ha="center", va="bottom")
    # podłużnice
    for h in (2.70, 2.93, 3.17):
        line(ax, [zr[0], zr[1]], [h, h], c="#8d9474", lw=0.8, z=1.8, ls=(0, (6, 1.5)))
    # parapet / szyna
    rect(ax, CAN_COLS[0] - 0.42, H_SILL - 0.03, CAN_COLS[3] - CAN_COLS[0] + 0.42, 0.04, fc=COL["metal"], ec=INK, lw=0.5, z=3)
    # okna
    for i in range(3):
        z0, z1 = CAN_COLS[i], CAN_COLS[i + 1]
        for j, (h0, h1) in enumerate(((H_SILL + 0.01, H_WIN_MID), (H_WIN_MID, sw((z0 + z1) / 2) - 0.02))):
            rect(ax, z0, h0, z1 - z0, h1 - h0, fc=COL["metal"], ec=INK, lw=0.5, z=3)
            rect(ax, z0 + 0.025, h0 + 0.025, z1 - z0 - 0.05, h1 - h0 - 0.05, fc=COL["glass"], ec="#4e6a78", lw=0.4, z=3.5)
    poly(ax, [(Z_WS0 + 0.06, H_SILL + 0.01), (Z_WS1, H_SILL + 0.01), (Z_WS1, sw(Z_WS1 + 0.01) - 0.02), (Z_WS0 + 0.30, 3.88)], fc=COL["metal"], ec=INK, lw=0.5, z=3)
    poly(ax, [(Z_WS0 + 0.10, H_SILL + 0.035), (Z_WS1 - 0.025, H_SILL + 0.035), (Z_WS1 - 0.025, sw(Z_WS1) - 0.05), (Z_WS0 + 0.31, 3.84)], fc=COL["glass"], ec="#4e6a78", lw=0.4, z=3.5)
    # okno przesuwne: prowadnica i uchwyt
    rect(ax, CAN_COLS[0], H_SILL + 0.005, 0.80, 0.015, fc="#666", ec=INK, lw=0.3, z=4)
    rect(ax, CAN_COLS[1] - 0.05, H_SILL + 0.14, 0.03, 0.10, fc="#333", ec=INK, lw=0.3, z=4)
    ax.annotate("", xy=(CAN_COLS[1] + 0.25, H_SILL + 0.10), xytext=(CAN_COLS[0] + 0.12, H_SILL + 0.10), arrowprops=dict(arrowstyle="-|>", lw=0.6, color="#2c4b5a", mutation_scale=5), zorder=5)
    ax.text(CAN_COLS[0] + 0.20, H_SILL + 0.16, "okno przesuwne", fontsize=4.3, color="#2c4b5a", ha="center", zorder=5)
    # rura elektryczna (wiązka) pod parapetem
    line(ax, [2.85, Z_CAN1 + 0.4], [H_SILL - 0.10, H_SILL - 0.10], c="#2c3e50", lw=1.6, z=4)
    for zc in np.arange(2.95, Z_CAN1 + 0.4, 0.25):
        rect(ax, zc - 0.01, H_SILL - 0.125, 0.02, 0.05, fc="#999", ec=INK, lw=0.2, z=4.5)
    # panel stanowiska (wpuszczany)
    p0, p1, q0_, q1_ = 3.30, 3.85, 3.00, 3.40
    rect(ax, p0 - 0.02, q0_ - 0.02, p1 - p0 + 0.04, q1_ - q0_ + 0.04, fc=COL["ig"], ec=INK, lw=0.6, z=5, r=0.02)
    rect(ax, p0, q0_, p1 - p0, q1_ - q0_, fc=COL["ig_l"], ec=INK, lw=0.5, z=5.1, r=0.02)
    for zz_ in np.linspace(p0 + 0.02, p1 - 0.02, 8):
        for hh in (q0_ - 0.01, q1_ + 0.01):
            circ(ax, zz_, hh, 0.006, fc="#333", ec="none", z=5.2)
    if S < 0:   # lewa (rys. 18): reflektor (tył), skrzynka stanowiska (przód), przełącznik
        circ(ax, 3.42, 3.27, 0.035, fc="#333", ec=INK, lw=0.4, z=6); rect(ax, 3.42, 3.25, 0.09, 0.04, fc="#444", ec=INK, lw=0.3, z=6)
        rect(ax, 3.64, 3.06, 0.12, 0.12, fc=COL["blk"], ec=INK, lw=0.4, z=6); circ(ax, 3.70, 3.10, 0.015, fc="#bbb", z=6.5)
        rect(ax, 3.55, 3.20, 0.015, 0.04, fc="#ddd", ec=INK, lw=0.3, z=6)
        rect(ax, 3.40, H_PODEST + 0.03, 0.30, 0.25, fc=COL["ig"], ec=INK, lw=0.5, z=5)   # teczka danych
        ax.text(3.55, H_PODEST + 0.155, "teczka\ndanych", fontsize=4.2, ha="center", va="center", color="white", zorder=6)
        rect(ax, 3.00, 3.16, 0.20, 0.15, fc=COL["blk"], ec=INK, lw=0.4, z=5)          # przelicznik torpedowy
        circ(ax, 3.10, 3.235, 0.04, fc="#555", ec="#bbb", lw=0.3, z=6)
    else:       # prawa (rys. 19): skrzynka (przód), reflektor, IFF (tył)
        rect(ax, 3.36, 3.06, 0.12, 0.12, fc=COL["blk"], ec=INK, lw=0.4, z=6); circ(ax, 3.42, 3.10, 0.015, fc="#bbb", z=6.5)
        circ(ax, 3.66, 3.30, 0.035, fc="#333", ec=INK, lw=0.4, z=6); rect(ax, 3.57, 3.28, 0.09, 0.04, fc="#444", ec=INK, lw=0.3, z=6)
        rect(ax, 3.66, 3.05, 0.15, 0.13, fc=COL["blk"], ec=INK, lw=0.4, z=6)
        for zz_ in (3.69, 3.735, 3.78):
            rect(ax, zz_ - 0.008, 3.12, 0.016, 0.035, fc="#ddd", ec="none", z=6.5)
        rect(ax, 3.40, H_PODEST + 0.03, 0.30, 0.25, fc=COL["ig"], ec=INK, lw=0.5, z=5)   # teczka map
        ax.text(3.55, H_PODEST + 0.155, "teczka\nmap", fontsize=4.2, ha="center", va="center", color="white", zorder=6)
        circ(ax, 4.08, H_PODEST + 0.30, 0.055, fc="#b22", ec=INK, lw=0.4, z=5)
        rect(ax, 4.03, H_PODEST + 0.05, 0.10, 0.48, fc="#b22", ec=INK, lw=0.5, z=5, r=0.04)
        rect(ax, 4.02, H_PODEST + 0.20, 0.12, 0.03, fc="#888", ec=INK, lw=0.3, z=5.5)
        ax.text(4.08, H_PODEST + 0.58, "CO₂", fontsize=4.2, ha="center", zorder=6)
    # tlen: zawór/regulator + wąż (C)
    rect(ax, 3.95, 3.02, 0.10, 0.13, fc="#4a7a3a", ec=INK, lw=0.4, z=5)
    circ(ax, 4.00, 3.10, 0.025, fc="white", ec=INK, lw=0.3, z=5.5)
    line(ax, [4.00, 4.00, 4.05], [3.02, 2.80, 2.70], c="#3a5e2e", lw=1.4, z=5)
    line(ax, [3.98, 3.98, zr[1]], [3.15, H_SILL - 0.18, H_SILL - 0.18], c="#2e7d32", lw=1.0, z=4.2)
    ax.text(4.08, 3.17, "O₂", fontsize=4.4, color="#2e7d32", zorder=6)
    # tabliczka
    rect(ax, 3.31, 2.93, 0.14, 0.04, fc="white", ec=INK, lw=0.3, z=5.5)
    ax.text(3.38, 2.95, "PLACARD", fontsize=2.8, ha="center", va="center", zorder=6)
    # podłoga / stopień
    rect(ax, zr[0], H_PODEST - 0.03, Z_STEP - zr[0], 0.03, fc=COL["wood"], ec=INK, lw=0.6, z=4)
    rect(ax, Z_STEP, H_DECK - 0.03, zr[1] - Z_STEP, 0.03, fc=COL["wood"], ec=INK, lw=0.6, z=4)
    rect(ax, Z_STEP - 0.02, H_DECK, 0.02, H_PODEST - H_DECK, fc=COL["wood"], ec=INK, lw=0.5, z=4)
    # obrys fotela (fantom, przed ścianą)
    poly(ax, [(3.27, H_SRP + 0.06), (3.70, H_SRP + 0.03), (3.79, H_SRP + 0.62), (3.85, H_SRP + 0.62), (3.76, H_SRP - 0.04), (3.27, H_SRP - 0.01)], fc="none", ec=PH["c"], lw=PH["lw"], ls=PH["ls"], z=7)
    if tags:
        tag(ax, 3.80, 3.38, "K17" if S < 0 else "K18", "A", 3.62, 3.70)
        tag(ax, 3.55, H_PODEST + 0.25, "K19", "A", 3.15, 2.42 + 0.0) if False else tag(ax, 3.62, H_PODEST + 0.25, "K19", "A", 4.40, 2.70 - 0.0)
        tag(ax, 3.10, 2.80, "K28", "A", 2.80, 2.70)
        tag(ax, 3.30, 4.02, "K22", "A", 3.20, 4.20)
        tag(ax, 2.85, 3.70, "K21", "A", 2.68, 4.05)
        tag(ax, FR[8], 2.60, "K26", "B", 4.40, 3.10 + 0.0) if False else tag(ax, FR[8], 2.85, "K26", "B", 4.55, 3.05)
        tag(ax, 4.60, 2.93, "K27", "C", 4.70, 2.55)
        if S < 0: tag(ax, 3.10, 3.25, "K20", "B", 2.80, 3.25)
        else: tag(ax, 4.08, H_PODEST + 0.45, "K32", "C", 4.40, 3.40 - 0.0) if False else (tag(ax, 4.10, H_PODEST + 0.45, "K32", "C", 4.42, 3.32) if S > 0 else None)
