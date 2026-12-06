# -*- coding: utf-8 -*-
"""Geometria kokpitu PBM-3D. Jednostki: m. z = od czubka dzioba do tyłu, y = w prawo (+P), h = nad kilem przy redanie."""
import numpy as np

# Wręgi (A: numeracja s85; B: z interpolowane równo między grodziami 5 i 11)
FR = {n: 2.85 + (n - 5) * (5.65 - 2.85) / 6 for n in range(5, 12)}
FR[4] = 2.85 - 0.467; FR[3] = 2.85 - 2 * 0.467
FR_DEPTH = 0.075      # wysokość profilu wręgi (C)

H_PODEST = 2.55       # podest pilotów (B: s85 profil)
H_DECK = 2.25         # pokład lotniczy
Z_STEP = 4.20         # stopień podest -> pokład lotniczy
H_GALLEY = 0.75
Z_PANEL = 3.00        # lico tablicy przyrządów (środek)
PANEL_W = 1.27; PANEL_H = 0.56; PANEL_TOP_C = 3.45; PANEL_TOP_W = 3.32; PANEL_BOT = PANEL_TOP_C - PANEL_H
PANEL_TILT = 8        # stopni od pionu, góra do przodu (C)
Y_SEAT = 0.50
Z_SRP = 3.70          # punkt biodra (SRP)
H_SRP = H_PODEST + 0.45
EYE = (3.62, H_SRP + 0.78)
Z_COL = 3.12; Z_WHEEL = 3.22; H_WHEEL = 3.30; R_WHEEL = 0.20
Z_PEDAL = 2.96
PED_W = 0.45; PED_Z0 = 3.00; PED_Z1 = 3.46
TRIM_Z = 3.70
ROOF_C = 4.27
Z_WS0 = 2.58; Z_WS1 = 3.00      # szyba przednia: podstawa / górna krawędź
H_WS0 = 3.55; H_SILL = 3.45
Z_CAN1 = 4.15                   # koniec osłony kabiny
CAN_COLS = [3.00, 3.40, 3.80, 4.15]   # słupki okien bocznych
H_WIN_MID = 3.85
QUAD = (3.14, 3.60)             # kwadrant sufitowy z0,z1
HATCH62 = (3.68, 4.10, 0.28)    # właz ewakuacyjny z0,z1,pół szer.

# Profil kadłuba w osi (Z1_tabela_przekrojow): z, kil, góra
PROF = np.array([
    [2.000, 0.524, 3.555], [2.500, 0.402, 3.601], [2.58, 0.39, 3.60], [3.000, 0.306, 4.200],
    [3.05, 0.30, 4.255], [3.5, 0.233, 4.270], [4.0, 0.169, 4.270], [4.15, 0.155, 4.265],
    [4.30, 0.14, 4.10], [4.5, 0.124, 4.069], [5.0, 0.088, 4.075], [5.5, 0.052, 4.089], [6.0, 0.034, 4.095]])
HB = np.array([[2.0, 1.231], [2.5, 1.320], [3.0, 1.388], [3.5, 1.437], [4.0, 1.463], [4.5, 1.476], [5.0, 1.479], [5.5, 1.478], [6.0, 1.474]])

def keel(z): return np.interp(z, PROF[:, 0], PROF[:, 1])
def top(z): return np.interp(z, PROF[:, 0], PROF[:, 2])
def hb(z): return np.interp(z, HB[:, 0], HB[:, 1])

# Przekrój poprzeczny przy z=3,70 (zewnętrzny, połówka; y>=0), B/C
XSEC = np.array([[0.0, 0.20], [0.40, 0.33], [0.90, 0.50], [1.40, 0.69], [1.46, 0.74], [1.47, 1.00],
                 [1.45, 1.60], [1.40, 2.30], [1.30, 3.00], [1.12, 3.45], [1.00, 3.66], [0.88, 3.88],
                 [0.70, 4.08], [0.45, 4.21], [0.0, 4.27]])

def xsec_full(sc=1.0):
    r = XSEC.copy(); l = XSEC[::-1].copy(); l[:, 0] *= -1
    return np.vstack([l, r[1:]])

def half_at_h(h):
    """Półszerokość zewn. przy wysokości h (z=3,70)."""
    hs = XSEC[:, 1]; ys = XSEC[:, 0]
    i = np.argsort(hs)
    return np.interp(h, hs[i], ys[i])

def inner_offset(pts, d):
    """Przesunięcie wieloboku do środka o d (prosto: skalowanie po normalnych)."""
    p = np.asarray(pts, float); n = len(p); out = []
    for i in range(n):
        a = p[i - 1] if i > 0 else p[i]; b = p[i + 1] if i < n - 1 else p[i]
        t = b - a; t = t / (np.hypot(*t) + 1e-12); nn = np.array([t[1], -t[0]])
        out.append(p[i] + nn * d)
    return np.array(out)
