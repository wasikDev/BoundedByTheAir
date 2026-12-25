"""Stanowisko mechanika z modelu GPT RC6A w całości, z tarczami przerysowanymi do skal gry.

Wybór usera 2026-12-25: „całość od gpt lepiej wygląda, jedynie popraw zegary które mają złe wartości”.

Wejście:  moduł załogi GPT (Podglad/moduly/Zaloga.glb z PBM3D_RC6A_Godot.zip).
Wyjście:  stanowiska/STATION_FE.glb: węzły ruchome PIV_FE_* bez zmian położenia, wszystko nieruchome scalone w STATION_FE_BAZA (cień) i STATION_FE_DETAL.

Zmienione wobec modelu GPT:
 1. tarcze i skale gałek: narysowane od nowa w tym samym stylu, ale ze skalami wskazówek gry (KokpitMechanik.cs, KokpitStrefy.cs).
    Zmiana skali w grze = zmiana w tarcze() poniżej,
 2. podpisy amperomierzy L GEN i AUX zamienione miejscami (AN 01-35ED-1 rys. 28: od lewej AUX, L, VOLT, R, BATT),
    kreski zamiast napisów na tabliczkach przy zegarach mają treść,
 3. nic nie świeci bez prądu: tekstury bez emisji, rurki pod daszkami (węzły RURKA_FE_A–C) zapala gra gałkami A–C skrzynki PANEL LIGHTS (PIV_FE_LAMPY_A–C),
 4. listwa i tabliczka MAIN BUS wyżej, bo zasłaniały nazwy wyłączników,
 5. bez lampy z kloszem (w grze świeci LAMPA_FE), bez skrzynki przy burcie (wisi tam GASNICA_2), bez pustych białych tabliczek.
Farby KP_* są bez tekstur: gra podstawia materiały z KOKPIT_1_0.glb (Kokpit.FarbyKokpitu).

Użycie: python mechanik_gpt.py <Zaloga.glb> <katalog game/assets>
Potem:  python zejscie.py (skraca od przodu dwie maty, które w modelu GPT leżą na otworze zejścia do kuchni)
"""
import io
import math
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFont

from kokpit_1_0 import Glb, Pisarz, czesci_spojne, macierz, uv_farby, zwin

LAMPA_GPT = ((.74, 3.38, 6.42), (1.00, 3.62, 6.70))
SKRZYNKA_BURTA = ((1.02, 2.40, 6.12), (1.17, 2.92, 6.47))   # „junction box” i jej przewód: tu wisi GASNICA_2
# materiały GPT → rodziny kokpitu 1.0 (te same liczby i mapy) albo wspólne FE_*
RODZINY = {}
for kp, nazwy in {
    "KP_steel": "CAB_10_steel MAT_INT_Sruba", "KP_gun": "CAB_10_gun", "KP_brass": "CAB_10_brass", "KP_ivory": "CAB_10_ivory", "KP_belt": "CAB_10_belt",
    "KP_bakelite": "CAB_10_bakelite MAT_FE_Quadrant_Bakelite MAT_FE_Bakelit MAT_INT_Bakelit MAT_FE_Overhead_black MAT_FE_SwitchBakelite",
    "KP_rail": "MAT_FE_V13_door FE_V23_bracket_painted MAT_FE_V16_green MAT_FE_V17_paint MAT_FE_V15_paint MAT_FE_Seat_steelpaint FE_V25_frame_olive FE_V26_guard_olive FE_V24_clip",
    "KP_liner": "MAT_FE_V13_skin MAT_FE_V14_skin", "KP_flange": "MAT_FE_V14_flange", "KP_cast": "MAT_FE_Fuel_paint MAT_FE_V04_panel MAT_FE_panel_dark",
    "KP_ox": "MAT_FE_V13_edge MAT_FE_mount MAT_FE_Ring MAT_FE_SwitchPlate",
    "KP_satin": "MAT_FE_Fuel_steel MAT_FE_BareMetal MAT_FE_Quadrant_Steel MAT_FE_Seat_baresteel MAT_FE_V16_steel MAT_FE_V15_steel FE_V26_guard_mesh",
    "KP_alloy": "MAT_FE_Overhead_alloy MAT_FE_Quadrant_Aluminium MAT_FE_V13_fastener FE_V25_fastener MAT_FE_Overhead_steel MAT_FE_Overhead_edge",
    "KP_seat": "MAT_FE_Seat_canvas", "KP_fibre": "MAT_FE_Seat_canvas_seam MAT_FE_V15_sleeve", "KP_grip": "MAT_FE_Seat_leather", "KP_rubber": "MAT_FE_Seat_welt MAT_FE_V15_rubber",
    "FE_ciemny": "FE_V24_dark MAT_FE_V16_dark MAT_FE_V15_duct MAT_FE_Fuel_dark MAT_FE_Fuel_rim MAT_FE_Fuel_handle MAT_FE_Overhead_shadow MAT_FE_Quadrant_Slot",
    "FE_kosc": "MAT_FE_BreakerIvory MAT_FE_InclinometerTube", "FE_wskazowki": "MAT_FE_Needle", "MAT_INST_Wskazowka": "MAT_INST_Wskazowka", "MAT_INST_Czerwony": "MAT_INST_Czerwony",
    "MAT_FE_SW_LAMP_28": "MAT_FE_SW_LAMP_28", "AP_szklo": "MAT_FE_Glass", "FEO_guma": "rubber", "FEO_rurka": "CAB_10_lamp",
    "FEG_TARCZE": "MAT_FE_DialAtlas MAT_FE_SwitchDialAtlas", "FEG_KWADRANT": "MAT_FE_EngineLabels", "FEG_PALIWO": "MAT_FE_Fuel_Labels", "FEG_WYLACZNIKI": "MAT_FE_SwitchLabels", "FEG_TABLICZKI": "RC6A_Labels",
}.items():
    for x in nazwy.split(): RODZINY[x] = kp
WLASNE = {"FEO_guma": ([.050, .053, .048, 1], 0, .80), "FEO_rurka": ([.60, .58, .52, 1], 0, .35), "FE_ciemny": ([.035, .037, .034, 1], 0, .78), "FE_kosc": ([.76, .745, .667, 1], 0, .65),
          "FE_wskazowki": ([.882, .863, .78, 1], 0, .62), "MAT_INST_Wskazowka": ([.878, .859, .749, 1], 0, .6), "MAT_INST_Czerwony": ([.502, .035, .024, 1], 0, .35),
          "MAT_FE_SW_LAMP_28": ([.329, .082, .067, 1], 0, .48), "AP_szklo": ([.05, .06, .06, .06], 0, .1)}
OBRAZY = {"FEG_KWADRANT": ("Image_11", 1), "FEG_PALIWO": ("Image_12", 1), "FEG_WYLACZNIKI": ("Image_9", 1), "FEG_TABLICZKI": ("RC6A_Plates", .5)}   # nazwa w modelu, skala
DETAL = {"KP_rivet", "KP_alloy", "KP_hose", "KP_brass", "KP_steel", "KP_fibre", "KP_ivory", "KP_satin", "KP_ox", "FEO_rurka", "AP_szklo", "FE_kosc", "MAT_INST_Czerwony", "MAT_FE_SW_LAMP_28"} | set(OBRAZY) | {"FEG_TARCZE"}
RUCHOME = {"KP_steel": "KP_satin", "KP_alloy": "KP_satin", "KP_wash": "KP_gun", "KP_ox": "KP_gun", "FE_ciemny": "KP_bakelite"}   # drobne części ruchome: podobne farby razem, mniej powierzchni
GALKI_X, GALKI_Y, GALKI_Z = {"A": .1938, "B": .1400, "C": .0862}, 3.8408, 6.9535
BEZ = {"MAT_FE_V13_label"}   # puste białe tabliczki


def rodzina(n):
    return "KP_" + n[6:] if n.startswith("PBM • ") else RODZINY.get(n)


# ---------------------------------------------------------------- tarcze
# osie wskazówek w polach atlasu (piksele od środka pola, zmierzone z siatki i węzłów PIV): u GPT wypadają ok. 0,5 mm obok środka tarczy
OSIE = {**{i: (-6, -5.5) for i in (0, 1, 2, 3, 4, 5, 7, 10, 11, 12, 14, 18)}, **{i: (-9, -8) for i in (6, 8, 9, 15, 16, 17)}, **{i: (-1, -2) for i in (37, 38, 39, 40)}}
OS_AMP, OS_AKU, OS_VOLT = (-3, 95), (-3, 106), (56, 92)
KREM, CYFRY, CIEN, TLO, POLE = (228, 224, 196), (232, 226, 176), (156, 157, 143), (22, 24, 23), 512
S = 2   # rysowane 2× większe i zmniejszane
FONT = "/usr/share/fonts/truetype/dejavu/DejaVuSans%s.ttf"


class Pole:
    """Jedno pole atlasu 512 × 512; współrzędne od środka, y w dół, kąty od godz. 12 zgodnie z zegarem."""
    def __init__(s, nr=None, wys=1.0): s.os = OSIE.get(nr, (0, 0)); s.w = POLE * wys; s.im = Image.new("RGB", (POLE * S, round(s.w * S)), TLO); s.d = ImageDraw.Draw(s.im)
    def p(s, x, y): return ((POLE / 2 + x + s.os[0]) * S, (s.w / 2 + y + s.os[1]) * S)
    def bieg(s, a, r, o=(0, 0)): return o[0] + r * math.sin(math.radians(a)), o[1] - r * math.cos(math.radians(a))
    def lin(s, a, b, w=4, c=KREM): s.d.line([s.p(*a), s.p(*b)], fill=c, width=round(w * S))
    def kres(s, a, r0, r1, w=4, o=(0, 0), c=KREM): s.lin(s.bieg(a, r0, o), s.bieg(a, r1, o), w, c)
    def luk(s, r, a, b, w=4, o=(0, 0), c=KREM): s.d.arc([s.p(o[0] - r, o[1] - r), s.p(o[0] + r, o[1] + r)], a - 90, b - 90, fill=c, width=round(w * S))
    def txt(s, x, y, t, z=30, c=KREM, gruby=True): s.d.text(s.p(x, y), str(t), fill=c, font=ImageFont.truetype(FONT % ("-Bold" if gruby else ""), round(z * S)), anchor="mm")
    def nak(s, a, r, t, z, o=(0, 0)): s.txt(*s.bieg(a, r, o), t, z, CYFRY)
    def obrecz(s): s.luk(233, 0, 360, 3, c=(100, 102, 92))
    def gotowe(s): return s.im.resize((POLE, POLE), Image.LANCZOS)


def skala(s, v0, v1, k0, k1, cyfry, drobne, r, rc, z, o=(0, 0), dlug=(34, 19), napis=str):
    kat = lambda v: k0 + (k1 - k0) * (v - v0) / (v1 - v0)
    for i in range(round((v1 - v0) / drobne) + 1): s.kres(kat(v0 + i * drobne), r - dlug[1], r, 3.4, o)
    for v in cyfry: s.kres(kat(v), r - dlug[0], r, 6.5, o); t = str(napis(v)); s.nak(kat(v), rc - (z * .55 if len(t) > 2 and rc < r and abs(math.sin(math.radians(kat(v)))) > .6 else 0), t, z, o)


def okragla(nr, nazwa, jedn, v0, v1, cyfry, drobne, napis=str, lr=False, z=36):
    s = Pole(nr); s.obrecz(); skala(s, v0, v1, -135, 135, cyfry, drobne, 222, 158, z, napis=napis); s.txt(0, -72, nazwa, 27); s.txt(0, 98, jedn, 23, gruby=False)
    if lr: s.txt(-19, 136, "L", 25); s.txt(19, 136, "R", 25)
    return s


def lukowa(nr, nazwa, v0, v1, cyfry, drobne, z=34):
    s = Pole(nr); s.obrecz(); skala(s, v0, v1, -60, 60, cyfry, drobne, 222, 158, z); s.txt(0, 72, nazwa, 34); s.txt(0, 124, "°C", 32); return s


def podwojna(nr, nazwa, v0, v1, cyfry, drobne, z=27):
    s = Pole(nr); s.obrecz()
    for x, k0, k1 in ((-148, 132, 48), (137, -132, -48)):
        kat = lambda v: k0 + (k1 - k0) * (v - v0) / (v1 - v0)
        for i in range(round((v1 - v0) / drobne) + 1): s.kres(kat(v0 + i * drobne), 87, 99, 3.2, (x, 0))
        for v in cyfry: s.kres(kat(v), 78, 99, 5.5, (x, 0))
    for v in cyfry: s.txt(-6, -159 * math.cos(math.radians(132 - 84 * (v - v0) / (v1 - v0))), v, z, CYFRY)
    s.txt(0, -190, nazwa, 30); s.txt(0, 190, "°C", 28); s.txt(-190, -78, "L", 34); s.txt(178, -78, "R", 34); return s


def miernik(nazwa, o, k0, k1, v0, v1, cyfry, drobne, jedn):
    s = Pole(); V = jedn == "VOLTS"; skala(s, v0, v1, k0, k1, cyfry, drobne, 206, 143 if V else 246, 29, o, (34, 18)); s.luk(206, k0, k1, 3.5, o)
    if V: s.txt(100, -30, nazwa, 28); s.txt(100, 10, jedn, 26)
    else: s.txt(0, 26, nazwa, 34); s.txt(0, 70, jedn, 26, gruby=False)
    return s


def galka(nr, opisy, luk=None):
    s = Pole(nr)
    if luk: s.luk(177, *luk, 4)
    for a, t in opisy: s.kres(a, 158, 178, 7); s.nak(a, 200 + 16 * abs(math.sin(math.radians(a))), t, 26)
    return s


def tabliczka(tekst, w, h):
    """Tabliczka w × h metrów wciśnięta w kwadratowe pole atlasu."""
    ppm = 24000; im = Image.new("RGB", (round(w * ppm), round(h * ppm)), TLO); d = ImageDraw.Draw(im); wiersze = tekst.split("|"); z = h * ppm * .66 / len(wiersze)
    f = lambda z: ImageFont.truetype(FONT % "-Bold", max(8, int(z)))
    while max(f(z).getlength(t) for t in wiersze) > im.width * .92: z *= .97
    for i, t in enumerate(wiersze): d.text((im.width / 2, im.height * (i + .5) / len(wiersze) if len(wiersze) > 1 else im.height / 2), t, font=f(z), fill=KREM, anchor="mm")
    return im.resize((POLE, POLE), Image.LANCZOS)


def tarcze(wymiary):
    """Atlas 8 × 6 pól: wiersze 0–3 = tablica przyrządów (numery pól jak u GPT), 4–5 = tablica elektryczna. Skale = WskFE w KokpitMechanik.cs."""
    sto = lambda v: str(v // 100); pole = {}
    for i in range(3): pole[i] = podwojna(i, "CYL. HEAD", 0, 350, (0, 100, 200, 300), 25)
    pole[3] = okragla(3, "MAN. PRESS", "IN. HG", 10, 75, range(10, 71, 10), 2.5, lr=True); pole[4] = okragla(4, "OIL PRESS", "PSI", 0, 150, range(0, 151, 25), 5, lr=True, z=33)
    pole[5] = okragla(5, "FUEL PRESS", "PSI", 0, 25, range(0, 26, 5), 1, lr=True); pole[7] = okragla(7, "RPM", "× 100", 0, 3500, range(0, 3501, 500), 100, sto, True)
    for i in (6, 8, 16): pole[i] = lukowa(i, "OIL TEMP", 0, 120, (0, 40, 80, 120), 10)
    pole[9] = lukowa(9, "AIR TEMP", -50, 50, (-50, -25, 0, 25, 50), 5, 31); pole[10] = okragla(10, "BMEP", "PSI", 0, 300, range(0, 301, 50), 10, lr=True, z=33)
    pole[11] = okragla(11, "FUEL FLOW", "100 LB/HR", 100, 1000, range(100, 1001, 100), 50, sto, True); pole[12] = podwojna(12, "CARB. AIR", -50, 50, (-50, -25, 0, 25, 50), 10, 25)
    a = wymiary[13]; s = pole[13] = Pole(wys=a[1] / a[0]); mm = POLE / a[0] / 1000   # poziom paliwa: jedna skala E–F dla zbiornika wybranego zaworem
    o = (-8.6, 106.3 * a[1] / a[0]); s.txt(0, -35 * mm, "FUEL LEVEL", 44); s.d.rounded_rectangle([s.p(-20 * mm, -28 * mm), s.p(20 * mm, -14 * mm)], 12 * S, outline=KREM, width=4 * S)
    s.txt(0, -24 * mm, "SELECTED", 34); s.txt(0, -18 * mm, "HULL TANK", 34)
    skala(s, 0, 1, -70, 70, (0, .25, .5, .75, 1), .125, 17 * mm, 11.5 * mm, 30, o, (30, 18), lambda v: {0: "E", .25: "¼", .5: "½", .75: "¾", 1: "F"}[v])
    s = pole[14] = Pole(14); s.obrecz()
    for m in range(60): s.kres(m * 6, 208, 222, 3)
    for g in range(1, 13): s.kres(g * 30, 194, 222, 6.5); s.nak(g * 30, 162, g, 38)
    s.txt(0, -72, "8 DAYS", 24); s.txt(0, 82, "ELGIN", 22, gruby=False)
    pole[15] = okragla(15, "DE-ICER", "PSI", 0, 20, range(0, 21, 5), 1, z=40); pole[17] = okragla(17, "OIL PRESS", "PSI", 0, 100, range(0, 101, 20), 5, z=36); pole[18] = lukowa(18, "HEAD TEMP", 0, 300, (0, 100, 200, 300), 25)
    for i, t in {19: "HEAD TEMP. 1", 20: "HEAD TEMP. 2", 21: "HEAD TEMP. 3", 22: "OIL TEMP. L", 23: "OIL TEMP. R", 24: "ENGINE R.P.M.", 25: "FUEL FLOW|PER ENGINE", 26: "FUEL LOW LEVEL WARNING LIGHTS",
                 27: "A.P.U. HEAD TEMP.", 28: "A.P.U. OIL|PRESSURE", 29: "A.P.U. OIL TEMP."}.items(): pole[i] = tabliczka(t, *wymiary[i])
    pole[32] = miernik("AUX", OS_AMP, -45, 45, 0, 150, (0, 50, 100, 150), 10, "AMP"); pole[33] = miernik("L GEN", OS_AMP, -45, 45, 0, 300, (0, 100, 200, 300), 20, "AMP")
    pole[34] = miernik("D.C.", OS_VOLT, -113, -25, 0, 30, (0, 10, 20, 30), 2, "VOLTS"); pole[35] = miernik("R GEN", OS_AMP, -45, 45, 0, 300, (0, 100, 200, 300), 20, "AMP")
    pole[36] = miernik("BATT", OS_AKU, -45, 45, -150, 150, (-150, 0, 150), 25, "AMP")
    pole[37] = galka(37, [(-60, "BAT"), (-30, "BUS"), (0, "L"), (30, "R"), (60, "AUX")]); pole[38] = galka(38, [(0, "OFF"), *((a, "") for a in range(30, 270, 30)), (270, "MAX")], (0, 270)); pole[39] = galka(39, [(0, "OFF"), (60, "ON")])
    pole[40] = galka(40, [(0, "FULL"), (30, "DIM"), (60, "RED"), (90, "OFF")])
    im = Image.new("RGB", (8 * POLE, 6 * POLE), TLO)
    for i, s in pole.items(): im.paste(s if isinstance(s, Image.Image) else s.gotowe(), (i % 8 * POLE, i // 8 * POLE))
    return im


def kawalki(P, I):
    """(numer kawałka dla trójkąta, dolny i górny róg pudełka kawałka dla trójkąta)."""
    _, k = np.unique(czesci_spojne(P, I), return_inverse=True); k = k.ravel(); T = P[I]
    lo = np.full((k.max() + 1, 3), 1e9); hi = -lo
    np.minimum.at(lo, k, T.min(1)); np.maximum.at(hi, k, T.max(1))
    return k, lo, hi


def w_pudle(lo, hi, p): return (lo >= np.array(p[0])).all(1) & (hi <= np.array(p[1])).all(1)


def odslon_nazwy(P, I, k, ile):
    """Listwa i tabliczka MAIN BUS leżą u GPT na nazwach wyłączników szyny: listwa idzie 10 mm w górę, tabliczka na nią."""
    a = math.radians(-9 + 180); R = np.array([[math.cos(a), 0, math.sin(a)], [0, 1, 0], [-math.sin(a), 0, math.cos(a)]]); L = (P - np.array((.421, 3.32, 6.951))) @ R
    lo = np.full((ile, 3), 1e9); hi = -lo; kk = np.repeat(k, 3); np.minimum.at(lo, kk, L[I].reshape(-1, 3)); np.maximum.at(hi, kk, L[I].reshape(-1, 3)); c = (lo + hi) / 2; P = P.copy()
    na = (np.abs(lo[:, 0]) < .145) & (np.abs(hi[:, 0]) < .145) & (lo[:, 1] > .038) & (hi[:, 1] < .060) & (lo[:, 2] > .002) & (hi[:, 2] < .02)
    for q in np.where(na)[0]: P[np.unique(I[k == q]), 1] += .0235 if abs(c[q, 0]) < .033 and hi[q, 1] < .0515 else .010
    return P


def galka_lub_rurka(c, mat):
    """Części skrzynki PANEL LIGHTS, które dostają własny węzeł: gałki A–C (obrót) i rurki pod daszkami (świecenie). A–C od lewej dla mechanika."""
    if mat == "CAB_10_lamp":
        return next((f"RURKA_FE_{n}" for n, x in zip("ABC", (.685, .427, .152)) if abs(c[0] - x) < .01 and c[1] > 3.45), None)
    if mat in ("CAB_10_bakelite", "CAB_10_brass", "PBM • wash", "rubber") and abs(c[1] - GALKI_Y) < .002 and 6.950 < c[2] < 6.966:
        return next((f"PIV_FE_LAMPY_{n}" for n, x in GALKI_X.items() if abs(c[0] - x) < .002), None)
    return None


def zbierz(z, i, M, wez, wyn):
    n = z.g["nodes"][i]; M = M @ macierz(n)
    if "mesh" in n and wez(n["name"]):
        for p in z.g["meshes"][n["mesh"]]["primitives"]:
            A = p["attributes"]; P = z.akc(A["POSITION"]).astype(float) @ M[:3, :3].T + M[:3, 3]; N = z.akc(A["NORMAL"]).astype(float) @ np.linalg.inv(M[:3, :3])
            N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9); o = {"N": N.astype(np.float32)}
            if "TEXCOORD_0" in A: o["UV"] = z.akc(A["TEXCOORD_0"]).astype(np.float32)
            if "COLOR_0" in A:
                C = z.akc(A["COLOR_0"]); C = C / 255. if C.dtype == np.uint8 else C.astype(float)
                o["C"] = np.c_[np.rint(np.clip(C[:, :3], 0, 1) * 255), np.full(len(C), 255)].astype(np.uint8)
            wyn.append((n["name"], z.g["materials"][p["material"]]["name"], P, z.akc(p["indices"]).reshape(-1, 3).astype(np.int64), o))
    for d in n.get("children", []): zbierz(z, d, M, wez, wyn)


def poza_burta(P, H):
    """O ile wierzchołki wystają w bok za poszycie (H = trójkąty kadłuba); ujemne = pod poszyciem."""
    a, b, c = H[:, 0], H[:, 1], H[:, 2]; w = np.full(len(P), -9.)
    det = (b[:, 1] - a[:, 1]) * (c[:, 2] - a[:, 2]) - (b[:, 2] - a[:, 2]) * (c[:, 1] - a[:, 1]); ok = np.abs(det) > 1e-12; a, b, c, det = a[ok], b[ok], c[ok], det[ok]
    for i in np.where(np.abs(P[:, 0]) > .6)[0]:
        _, y, z = P[i]; s = np.sign(P[i, 0])
        u = ((y - a[:, 1]) * (c[:, 2] - a[:, 2]) - (z - a[:, 2]) * (c[:, 1] - a[:, 1])) / det; v = ((b[:, 1] - a[:, 1]) * (z - a[:, 2]) - (b[:, 2] - a[:, 2]) * (y - a[:, 1])) / det
        m = (u >= -1e-6) & (v >= -1e-6) & (u + v <= 1 + 1e-6)
        if m.any(): w[i] = abs(P[i, 0]) - ((a[m, 0] + u[m] * (b[m, 0] - a[m, 0]) + v[m] * (c[m, 0] - a[m, 0])) * s).max()
    return w


def poszycie(z):
    st = next(n for n in z.g["nodes"] if n.get("name") == "STATYKA"); H = []
    for q in z.g["meshes"][st["mesh"]]["primitives"]:
        T = z.akc(q["attributes"]["POSITION"]).astype(float)[z.akc(q["indices"]).reshape(-1, 3).astype(int)] + np.array(st.get("translation", [0, 0, 0]))
        if z.g["materials"][q["material"]]["name"] == "MAT_Hull": H.append(T[(T[:, :, 2].max(1) > 5.9) & (T[:, :, 2].min(1) < 7.3) & (np.abs(T[:, :, 0]).max(1) > .5)])
    return np.concatenate(H)


def obraz_jpg(im, jakosc=92):
    b = io.BytesIO(); im.convert("RGB").save(b, "JPEG", quality=jakosc, subsampling=0); return b.getvalue()


def stanowisko(zrodlo, assets):
    z = Glb(zrodlo); G = z.g; wez = G["nodes"]; grupy = {}; wymiary = {}; liczby = {}; obrazy = {x.get("name"): i for i, x in enumerate(G["images"])}
    nieruchomy = lambda n: "STATIC" in n or n in ("FE6_Fixed", "STATION_FE_KONSTRUKCJA")
    H = poszycie(Glb(f"{assets}/samolot/PBM3D_gra.glb")); w = Pisarz(); mats = []; nr = {}; im = []

    def rodz(i):
        m = G["materials"][i]; kp = rodzina(m["name"])
        if kp is None: raise SystemExit(f"materiał bez rodziny: {m['name']}")
        q = m["pbrMetallicRoughness"]; liczby.setdefault(kp, {x: q[x] for x in ("baseColorFactor", "metallicFactor", "roughnessFactor") if x in q}); return kp

    def material(kp):
        if kp in nr: return nr[kp]
        m = {"name": kp, "doubleSided": True, "pbrMetallicRoughness": dict(liczby[kp])}   # kolor zastępczy, gdy rodziny nie ma w kokpicie
        if kp in WLASNE: c, me, r = WLASNE[kp]; m["pbrMetallicRoughness"] = {"baseColorFactor": c, "metallicFactor": me, "roughnessFactor": r}
        if kp == "AP_szklo": m["alphaMode"] = "BLEND"
        if kp in OBRAZY or kp == "FEG_TARCZE":
            if kp == "FEG_TARCZE": o = tarcze(wymiary)
            else:
                n, s = OBRAZY[kp]; o = Image.open(io.BytesIO(z.obraz(obrazy[n]))).convert("RGB")
                if kp == "FEG_TABLICZKI":   # L GEN i AUX leżą w wierszu 8, kolumnach 0 i 1 (z 4 × 12)
                    a, b = o.width // 4, o.height // 12; l, x = o.crop((0, 8 * b, a, 9 * b)), o.crop((a, 8 * b, 2 * a, 9 * b)); o.paste(x, (0, 8 * b)); o.paste(l, (a, 8 * b))
                if s != 1: o = o.resize((round(o.width * s), round(o.height * s)), Image.LANCZOS)
            im.append({"name": kp, "mimeType": "image/jpeg", "bufferView": w.bajty(obraz_jpg(o))}); m["pbrMetallicRoughness"] = {"baseColorTexture": {"index": len(im) - 1}, "metallicFactor": 0, "roughnessFactor": .8}
        nr[kp] = len(mats); mats.append(m); return nr[kp]

    def uv_tarcz(mat, U): return np.c_[U[:, 0], (U[:, 1] * 8 + (4 if "Switch" in mat else 0)) / 6]

    def prym(czesci, kp):
        P = np.concatenate([c[0] for c in czesci]).astype(np.float32); b = np.cumsum([0] + [len(c[0]) for c in czesci]); I = np.concatenate([c[1] + k for c, k in zip(czesci, b)]).astype(np.uint32).ravel()
        A = {"POSITION": w.tab(P, "VEC3"), "NORMAL": w.tab(np.concatenate([c[2]["N"] for c in czesci]).astype(np.float32), "VEC3")}
        if kp.startswith(("KP_", "FEG_")): A["TEXCOORD_0"] = w.tab(np.concatenate([c[2]["UV"] for c in czesci]).astype(np.float32), "VEC2")
        if kp.startswith("KP_") or kp == "FEO_guma": A["COLOR_0"] = w.tab(np.concatenate([c[2]["C"] for c in czesci]), "VEC4", norm=True)
        return {"attributes": A, "indices": w.tab(I if len(P) > 65535 else I.astype(np.uint16), "SCALAR", 34963), "material": material(kp)}

    # części nieruchome
    wyn = []
    for i in G["scenes"][0]["nodes"]:
        if wez[i]["name"] in ("MOD_STATION_FE", "MOD_KONSTRUKCJA_MECHANIK"): zbierz(z, i, np.eye(4), nieruchomy, wyn)
    osobne = {}
    for wezel, mat, P, I, o in wyn:
        k, lo, hi = kawalki(P, I); zostaje = np.ones(len(lo), bool)
        if wezel == "FE6_Fixed": zostaje = ~(w_pudle(lo, hi, LAMPA_GPT) | w_pudle(lo, hi, SKRZYNKA_BURTA)); P = odslon_nazwy(P, I, k, len(lo))
        for q in np.where(zostaje)[0] if wezel == "FE6_Fixed" else ():
            n = galka_lub_rurka((lo[q] + hi[q]) / 2, mat)
            if n:
                zostaje[q] = False; p2, i2, o2 = zwin(P, I[k == q], o); kp = rodz(next(j for j, m in enumerate(G["materials"]) if m["name"] == mat)); o2.setdefault("C", np.full((len(p2), 4), 255, np.uint8)); o2["UV"] = uv_farby(p2)
                osobne.setdefault(n, {}).setdefault(RUCHOME.get(kp, kp), []).append((p2, i2, o2))
        if mat in BEZ or not zostaje.any(): continue
        if mat == "MAT_FE_DialAtlas":   # wymiary tabliczek z napisami (metry), numer pola z UV
            for q in range(len(lo)):
                v = np.unique(I[k == q]); u = o["UV"][v].mean(0) * 8; b = P[v].max(0) - P[v].min(0); wymiary[int(u[1]) * 8 + int(u[0])] = (math.hypot(b[0], b[2]), b[1])
        kp = "KP_rail" if mat == "MAT_FE_V14_web" else rodz(next(j for j, m in enumerate(G["materials"]) if m["name"] == mat))
        P, I, o = zwin(P, I[zostaje[k]], o); s = poza_burta(P, H)
        if s.max() > -.008:
            m = s > -.008; print(f"pod poszycie: {kp} {m.sum()} wierzchołków, najdalej {s.max() * 1000:+.0f} mm"); P = P.copy(); P[m, 0] -= np.sign(P[m, 0]) * np.minimum(s[m] + .008, .06)
        o.setdefault("C", np.full((len(P), 4), 255, np.uint8))
        if kp == "FEG_TARCZE": o["UV"] = uv_tarcz(mat, o["UV"])
        elif kp.startswith("KP_") and (kp not in ("KP_belt", "KP_seat") or "UV" not in o): o["UV"] = uv_farby(P)
        grupy.setdefault("DETAL" if kp in DETAL else "BAZA", {}).setdefault(kp, []).append((P, I, o))
    meshes = []; nodes = []
    for g in ("BAZA", "DETAL"):
        meshes.append({"name": f"STATION_FE_{g}", "primitives": [prym(c, kp) for kp, c in sorted(grupy[g].items())]}); nodes.append({"name": f"STATION_FE_{g}", "mesh": len(meshes) - 1})

    assert len(osobne) == 6, sorted(osobne)
    for n, gr in sorted(osobne.items()):   # gałki obracają się wokół własnej osi, więc środek węzła leży na niej
        t = [GALKI_X[n[-1]], GALKI_Y, GALKI_Z] if n.startswith("PIV_") else [float(x) for x in np.concatenate([c[0] for cz in gr.values() for c in cz]).mean(0)]
        meshes.append({"name": n, "primitives": [prym([(P - np.array(t), I, o) for P, I, o in cz], kp) for kp, cz in sorted(gr.items())]}); nodes.append({"name": n, "translation": t, "mesh": len(meshes) - 1})
    wlasne = list(range(len(nodes)))

    # węzły ruchome i kotwice: hierarchia i przekształcenia jak w modelu, siatki scalone według materiału
    def kopia(i):
        n = wez[i]; stare = n.get("mesh")
        if nieruchomy(n["name"]): return None
        e = {k: n[k] for k in ("name", "translation", "rotation", "scale", "matrix") if k in n}
        # siatki bez własnego ruchu (liście STATION_FE_… pod pivotem) wchodzą w siatkę pivota
        lisc = [x for x in n.get("children", []) if n["name"].startswith("PIV_") and "mesh" in wez[x] and wez[x]["name"].startswith("STATION_FE_") and not wez[x].get("children")]
        czesci = [(p, np.eye(4)) for p in (G["meshes"][stare]["primitives"] if stare is not None else [])] + [(p, macierz(wez[x])) for x in lisc for p in G["meshes"][wez[x]["mesh"]]["primitives"]]
        if czesci:
            gr = {}
            for p, M in czesci:
                kp = rodz(p["material"]); kp = RUCHOME.get(kp, kp); A = p["attributes"]; P = z.akc(A["POSITION"]) @ M[:3, :3].T + M[:3, 3]; N = z.akc(A["NORMAL"]) @ np.linalg.inv(M[:3, :3]); N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9); o = {"N": N, "C": np.full((len(P), 4), 255, np.uint8)}
                o["UV"] = z.akc(A["TEXCOORD_0"]) if "TEXCOORD_0" in A else uv_farby(P.astype(float))
                if "COLOR_0" in A:
                    C = z.akc(A["COLOR_0"]); C = C / 255. if C.dtype == np.uint8 else C.astype(float); o["C"][:, :3] = np.rint(np.clip(C[:, :3], 0, 1) * 255)
                gr.setdefault(kp, []).append((P, z.akc(p["indices"]).reshape(-1, 3).astype(np.int64), o))
            meshes.append({"name": n["name"], "primitives": [prym(c, kp) for kp, c in sorted(gr.items())]}); e["mesh"] = len(meshes) - 1
        j = len(nodes); nodes.append(e); d = [q for q in (kopia(x) for x in n.get("children", []) if x not in lisc) if q is not None]
        if d: e["children"] = d
        return j

    korzen = [kopia(i) for i in G["scenes"][0]["nodes"] if wez[i]["name"] == "MOD_STATION_FE"]
    f = f"{assets}/stanowiska/STATION_FE.glb"
    w.zapisz({"asset": {"version": "2.0", "generator": "mechanik_gpt.py (GPT RC6A)"}, "scene": 0, "scenes": [{"nodes": wlasne + korzen}], "nodes": nodes, "meshes": meshes, "materials": mats,
              "images": im, "samplers": [{"magFilter": 9729, "minFilter": 9987}], "textures": [{"source": i, "sampler": 0} for i in range(len(im))]}, f)
    pr = [p for m in meshes for p in m["primitives"]]; st = sum(len(m["primitives"]) for m in meshes[:2])
    print(f, f"{os.path.getsize(f) / 1e6:.1f} MB, powierzchni {len(pr)} (nieruchome {st}), trójkątów {sum(w.ac[p['indices']]['count'] // 3 for p in pr)}, węzłów {len(nodes)}")


def bez_zastepczej_gasnicy(assets):
    """Trójkąty zerowane w miejscu: reszta pliku zostaje bajt w bajt."""
    f = f"{assets}/samolot/PBM3D_gra.glb"; z = Glb(f); d = bytearray(open(f, "rb").read()); pocz = len(d) - len(z.b); ile = 0
    for n in z.g["nodes"]:
        if n.get("name") != "WNETRZE": continue
        for p in z.g["meshes"][n["mesh"]]["primitives"]:
            if z.g["materials"][p["material"]]["name"] != "MAT_INT_Gasnica": continue
            I = z.akc(p["indices"]).reshape(-1, 3).copy(); T = z.akc(p["attributes"]["POSITION"])[I.astype(int)].mean(1)
            m = (T[:, 0] > .4) & (T[:, 0] < .8) & (T[:, 1] > 2.2) & (T[:, 2] > 6.7) & (T[:, 2] < 7.1) & (I[:, 0] != I[:, 1]); ile += m.sum(); I[m] = 0
            a = z.g["accessors"][p["indices"]]; o = pocz + z.g["bufferViews"][a["bufferView"]].get("byteOffset", 0) + a.get("byteOffset", 0); b = I.tobytes(); d[o:o + len(b)] = b
    if ile: open(f, "wb").write(d)
    print(f, "zastępcza gaśnica, trójkątów:", ile)


if __name__ == "__main__":
    stanowisko(sys.argv[1], sys.argv[2]); bez_zastepczej_gasnicy(sys.argv[2])
