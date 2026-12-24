# Stanowisko mechanika PBM-3D v2 (Claude, Blender 5.3 bpy, 2026-12-24): tablice w tej samej formie co radio (radio_v2.py) i radar.
#   python3 mechanik_v2.py -- STARY_STATION_FE.glb WYJSCIE.glb [KATALOG_TEKSTUR]      (stary GLB = z main 67d8e09, po tarcze_fe.py)
# Zostają: układ, pivoty PIV_FE_* z kątami spoczynku, bryły szaf, kwadrant, fotel, dźwignie pod sufitem, przewody. Nowe: płyty, zegary,
# przełączniki, gałki, lampki, śruby, napisy, lakiery, przetarcia.
# Źródła (A = dokument, B = analogia, C = założenie):
#  A  AN 01-35ED-1 rys. 24 (kwadrant), 26 (paliwo, zdjęcie: czarny krepowany lakier), 27 i 28 (jasne tablice, czarne przyrządy i tabliczki).
#  B  odcień szarego lakieru jak na szafie GO-9 z radia; wygląd zegarów, dźwigienek i gałek jak na zdjęciach RAX-1, DZ-2, LM-13.
#  C  treść napisów poza funkcjami z gry, nazwy pozycji zaworów paliwa wokół osi (kąty z gry), przetarcia.
# Skale tarcz = skale wskazówek w grze (KokpitMechanik.cs, KokpitStrefy.cs), tak samo jak w tarcze_fe.py. Zmiana skali w grze = zmiana tutaj.
import sys
import aparatura_lib as L
from aparatura_lib import *

A = sys.argv[sys.argv.index("--") + 1:]; OLD, WYJ = A[:2]; L.OUT = A[2] if len(A) > 2 else "/tmp/mechanik_v2"
SK = wczytaj(OLD)


def tablica(x, y, z, c, s):
    """rama tablicy patrzącej na fotel mechanika: n do operatora, u w prawo, v do góry"""
    return Matrix(((c, s, 0, x), (-s, c, 0, -z), (0, 0, 1, y), (0, 0, 0, 1))) @ Matrix(((0, -1, 0, 0), (1, 0, 0, 0), (0, 0, 1, 0), (0, 0, 0, 1)))


F27 = tablica(.132, 3.35, 6.86, .86603, .5); F28 = tablica(.421, 3.32, 6.951, .98769, .15643); F24 = tablica(.691, 3.24, 6.935, .99027, -.13917); F26 = tablica(.91, 3.13, 6.845, .84805, -.52992)


def os_(p, F):
    q = F.inverted() @ PM[p].translation; return q.x, q.y, q.z


def koniec(p, F, mat=None):
    """najdalszy punkt starej części ruchomej względem osi, w ramie tablicy"""
    I = F.inverted(); o = I @ PM[p].translation; return max(((I @ v) - o for s in SK if s["piv"] == p and (mat is None or mat in s["mat"]) for v in s["V"]), key=lambda q: q.y ** 2 + q.z ** 2)


# ================================================================ rys. 27: tablica przyrządów
N0 = .005; P27 = F27 @ T(N0, 0, 0); W27 = []


def tarcza_ark(n, D, ppm=10500):
    s = ark(n, D, D, ppm, TAR, (19, 19, 18, 255)); s.k512 = D / 512; return s


def skala(s, v0, v1, k0, k1, cyfry, drobne, r=214, rc=160, mm=3.0, o=(0, 0), dlug=(26, 14), napis=str):
    q = s.k512; kat = lambda v: k0 + (k1 - k0) * (v - v0) / (v1 - v0)
    for i in range(round((v1 - v0) / drobne) + 1): s.tik(o[0], o[1], (r - dlug[1]) * q, r * q, kat(v0 + i * drobne), .00042)
    for v in cyfry:
        s.tik(o[0], o[1], (r - dlug[0]) * q, r * q, kat(v), .00078); t = napis(v); a, b = kier(kat(v), (rc - 12 * (len(t) > 2 and rc < r)) * q); s.txt(o[0] + a, o[1] + b, t, mm, grub=mm * .00019)


def okragla(n, D, nazwa, jedn, v0, v1, cyfry, drobne, napis=str, lr=False, mm=3.0, r=214):
    s = tarcza_ark(n, D); q = s.k512; skala(s, v0, v1, -135, 135, cyfry, drobne, r, r - 54, mm, napis=napis)
    wpisz(s, 0, 60 * q, nazwa, 190 * q, 1.9); wpisz(s, 0, -84 * q, jedn, 150 * q, 1.9)
    if lr: s.txt(-15 * q, -138 * q, "L", 2.4); s.txt(15 * q, -138 * q, "R", 2.4)


def lukowa(n, D, nazwa, jedn, v0, v1, cyfry, drobne):
    s = tarcza_ark(n, D, 14000); q = s.k512; skala(s, v0, v1, -60, 60, cyfry, drobne, 203, 148, 2.1 if v1 < 200 else 1.8, dlug=(28, 15)); wpisz(s, 0, -79 * q, nazwa, 330 * q, 1.95); s.txt(0, -134 * q, jedn, 1.7)


def podwojna(n, D, nazwa, v0, v1, cyfry, drobne):
    s = tarcza_ark(n, D); q = s.k512
    for x, k0, k1 in ((-148, -(-132), 48), (137, -132, -48)):
        o = (x * q, 0); kat = lambda v: k0 + (k1 - k0) * (v - v0) / (v1 - v0)
        for i in range(round((v1 - v0) / drobne) + 1): s.tik(o[0], 0, 88 * q, 98 * q, kat(v0 + i * drobne), .0004)
        for v in cyfry: s.tik(o[0], 0, 80 * q, 98 * q, kat(v), .0007)
    for v in cyfry: k = 132 - 84 * (v - v0) / (v1 - v0); s.txt(-6 * q, 142 * math.cos(rad(k)) * 1.12 * q, str(v), 2.15, grub=.00042)
    wpisz(s, 0, 196 * q, nazwa, 250 * q, 2.6); s.txt(0, -190 * q, "°C", 2.4) if glify("°") else s.txt(0, -190 * q, "DEG. C", 2.2)
    s.txt(-190 * q, 88 * q, "L", 3); s.txt(178 * q, 88 * q, "R", 3)


D1, D2 = .0485, .0311; tys = lambda v: str(v // 100); DEG = "DEG. C"
for i in "abc": podwojna(f"T1{i}", D1, "CYL. HEAD", 0, 350, (0, 100, 200, 300), 25)
okragla("T3", D1, "MANIFOLD PRESS.", "IN. HG", 10, 75, range(10, 71, 10), 2.5, lr=True); okragla("T2", D1, "OIL PRESS.", "P.S.I.", 0, 150, range(0, 151, 25), 5, lr=True, mm=2.8); okragla("T16", D1, "FUEL PRESS.", "P.S.I.", 0, 25, range(0, 26, 5), 1, lr=True)
for i in (5, 18, 14): lukowa(f"T{i}", D2, "OIL TEMP.", DEG, 0, 120, (0, 40, 80, 120), 10)
okragla("T6", D1, "R.P.M.", "X 100", 0, 3500, range(0, 3501, 500), 100, napis=tys, lr=True); lukowa("T7", .0323, "AIR TEMP.", DEG, -50, 50, (-50, -25, 0, 25, 50), 5)
okragla("T8", D1, "B.M.E.P.", "P.S.I.", 0, 300, range(0, 301, 50), 10, lr=True, mm=2.8); okragla("T20", D1, "FUEL FLOW", "100 LB./HR.", 100, 1000, range(100, 1001, 100), 50, napis=tys, lr=True)
podwojna("T10", D1, "CARB. AIR", -50, 50, (-50, -25, 0, 25, 50), 10)
s = tarcza_ark("T21", D1); q = s.k512
for m in range(60): s.tik(0, 0, 202 * q, 216 * q, m * 6, .0004)
for g in range(1, 13): s.tik(0, 0, 190 * q, 216 * q, g * 30, .0008); s.nak(0, 0, 158 * q, g * 30, str(g), 3.3, g=.00062)
s.txt(0, -80 * q, "8 DAY", 1.9); s.txt(0, 72 * q, "CIVIL DATE", 1.3)
okragla("T23", D2, "DE-ICER", "P.S.I.", 0, 20, range(0, 21, 5), 1, mm=2.3); okragla("T26", D2, "OIL PRESS.", "P.S.I.", 0, 100, range(0, 101, 20), 5, mm=2.0, r=195); lukowa("T25", .0497, "HEAD TEMP.", DEG, 0, 300, (0, 100, 200, 300), 25)
ZEG = {"1a": (-.0646, .2866, D1), "1b": (.0014, .2866, D1), "1c": (.0667, .2866, D1), "3": (-.0646, .2185, D1), "2": (.0007, .2185, D1), "16": (.0653, .2185, D1), "5": (-.0646, .1553, D2), "6": (0, .1483, D1), "18": (.0660, .1553, D2), "7": (0, .0511, .0323),
       "8": (-.0660, .0094, D1), "20": (.0646, .0094, D1), "10": (-.0674, -.0816, D1), "21": (.0660, -.0830, D1), "23": (.0007, -.2143, D2), "14": (-.0667, -.2901, D2), "26": (.0007, -.2873, D2), "25": (.0625, -.2901, .0497)}
for k, (u, v, D) in ZEG.items(): zegar(P27, u, v, "T" + k, D, D / 2 + .0034, .0014, .0054, wkrety=D > .04, n_g=.0047); W27.append((u, v, D / 2 + .004))
# wskazówki: kąt i długość ze starego modelu
KAT = {**{f"PIV_FE_INST_{c}_needle_L": -132 for c in ("1a", "1b", "1c", "10")}, **{f"PIV_FE_INST_{c}_needle_R": 132 for c in ("1a", "1b", "1c", "10")}, **{f"PIV_FE_INST_{c}_needle_1": 130 for c in (2, 3, 6, 8, 16, 20, 23, 26)}, **{f"PIV_FE_INST_{c}_needle_2": -125 for c in (2, 3, 6, 8, 16, 20)},
       **{f"PIV_FE_INST_{c}_needle_1": 0 for c in (5, 7, 14, 18, 25)}, **{f"PIV_FE_SW_{c}": 0 for c in (8, 9, 24, 25)}, "PIV_FE_INST_21_needle_1": -35, "PIV_FE_INST_21_needle_2": 78, "PIV_FE_INST_22_needle_level": 135, "PIV_FE_SW_23": -65}
for p, k in KAT.items():
    F = F28 if "_SW_" in p else F27; e = koniec(p, F); d = math.hypot(e.y, e.z); a = math.degrees(math.atan2(e.y, e.z)); o = PM[p].translation
    if abs((a - k + 180) % 360 - 180) > 4: print("kąt spoczynku inny niż w kodzie:", p, round(a), k)
    n, u, v = os_(p, F); M = F @ T(n, u, v); igla(p, M, k, d, .24, .00085 if d < .013 else .00105)
    if p[-2:] not in ("_1",) or p.replace("needle_1", "needle_2") not in KAT: toc(None, "AP_bakelit", M, [(.0003, .0019), (.0008, .0017), (.0009, 0)], 14)
# poziom paliwa: owalny zegar
s = ark("T22", .0487, .0820, 10500, TAR, (19, 19, 18, 255)); s.k512 = D1 / 512; O22 = (0, os_("PIV_FE_INST_22_needle_level", F27)[2] + .0754)
wpisz(s, 0, .0325, "FUEL LEVEL", .034, 3); s.prost(-.0195, .0155, .0195, .0255, outline=WHITE, grub=.0005); wpisz(s, 0, .0205, "SELECTED|HULL TANK", .036, 1.75, odst=1.9)
skala(s, 0, 1, -70, 70, (0, .25, .5, .75, 1), .125, 178, 224, 2.3, O22, (26, 15), lambda v: {0: "E", .25: "1/4", .5: "1/2", .75: "3/4", 1: "F"}[v]); s.txt(0, -.0335, "U.S. GALS.", 1.7)
ow = lambda k, n=48: [(.0007 + (.0252 * k) * math.copysign(abs(math.sin(-a)) ** .8, math.sin(-a)), -.0754 + (.0419 * k) * math.copysign(abs(math.cos(a)) ** .8, math.cos(a))) for a in [2 * math.pi * i / n for i in range(n)]]
plyta(None, "AP_bakelit", P27, ow(1.115), -.001, .0062, [ow(.955)], faz=.0014); plyta(None, "AP_ciemny", P27, ow(1.0), 0, .0036); KW.append((None, "AP_TARCZE", TAR, "T22", P27 @ T(.0040, .0007, -.0754), ("wielokat", [(a - .0007, b + .0754) for a, b in ow(.99)], 0, 0))); plyta(None, "AP_szklo", P27, ow(.955), .0066, .0067)
W27.append((.0007, -.07, .03)); W27.append((.0007, -.085, .03))
# chyłomierz: bakelitowa oprawa, kościana rurka zostaje
dodaj_ob = [(-.0365, -.0205), (-.028, -.0245), (0, -.0262), (.028, -.0245), (.0365, -.0205), (.0375, -.008), (.034, -.0020), (.026, -.0030), (0, -.0075), (-.026, -.0030), (-.034, -.0020), (-.0375, -.008)]
plyta(None, "AP_bakelit", P27, dodaj_ob, 0, .0052, faz=.0012)
for u in (-.0336, .0336): wkret(P27, u, -.0138, .0032, n=.0052)
for s_ in SK:
    if "InclinometerTube" in s_["mat"]: zostaw(s_, "AP_kosc")
    if s_["piv"] == "PIV_FE_INST_9_ball": zostaw(s_, "AP_ciemny")
    if "INST_Czerwony" in s_["mat"]: zostaw(s_, "MAT_INST_Czerwony")
    if "SW_LAMP_28" in s_["mat"]: zostaw(s_, "MAT_FE_SW_LAMP_28")
for u in (-.0438, -.0257, -.0090, .0090, .0264, .0486, .0702): toc(None, "AP_nikiel", P27 @ T(0, u, -.1775), [(0, .0068), (.0022, .0068), (.0046, .0056), (.0054, .0046), (.0054, .0040)], 20, cap1=False)
# tabliczki nad i pod zegarami
def tab27(n, u, v, w, h, t, mm=2.5, sr=True):
    s = ark(n, w, h, 8500); wpisz(s, 0, 0, t, w - (.009 if sr else .003), mm); s.wytarcie(5, gr=.0005); tabl(None, P27, u, v, w, h, n, wk=[(-w / 2 + .0024, 0), (w / 2 - .0024, 0)] if sr else (), rw=.0012, r=.0006); W27.append((u, v, h * .6))


for i, u in enumerate((-.0618, .0014, .0646)): tab27(f"GL{i}", u, .3214, .0430, .0072, f"HEAD TEMP. {i + 1}", 2.7)
tab27("L5", -.0695, .1831, .034, .0082, "OIL TEMP. L", 2.6); tab27("L18", .0709, .1831, .034, .0082, "OIL TEMP. R", 2.6); tab27("L6", .0007, .1136, .0514, .0090, "ENGINE R.P.M.", 3.2); tab27("L20", .0862, .0629, .0424, .0150, "FUEL FLOW|PER ENGINE", 2.8)
tab27("L12", 0, -.1602, .1695, .0125, "FUEL LOW LEVEL WARNING LIGHTS", 4.4); tab27("L25", .0612, -.2560, .0389, .0082, "A.P.U. HEAD TEMP.", 2.4); tab27("L26", 0, -.2588, .0306, .0125, "A.P.U. OIL|PRESSURE", 2.5); tab27("L14", -.0674, -.2651, .0360, .0082, "A.P.U. OIL TEMP.", 2.4)
# lampki tablicy
for u, v in ((-.0341, .2519), (.0327, .2519), (-.0341, .1817), (.0327, .1817), (-.0473, .0608), (.0438, .0608), (-.0500, -.0365), (.0500, -.0365), (-.0306, -.2449), (.0299, -.2449)): lampa_oslonieta(P27, u, v)


def wylacznik27(n, u, v, w, h, gora, dol, piv, wk):
    s = ark(n, w, h, 9000); a, b = (h / 2 - .0095, -h / 2 + .0095) if h > w else (0, 0)
    if h > w: wpisz(s, 0, a, gora, w - .002, 2.0); wpisz(s, 0, b, dol, w - .002, 2.0)
    else: wpisz(s, -w * .29, 0, dol, w * .3, 1.9); wpisz(s, w * .29, 0, gora, w * .3, 1.9)
    s.wytarcie(5, gr=.0005); tabl(None, P27, u, v, w, h, n, .002, wk=wk, rw=.0015); m = os_(piv, F27); dzwignia(piv, F27 @ T(*m) @ (Matrix() if h > w else Matrix.Rotation(rad(-90), 4, 'X')), -45, .62, m[0] - N0 - .002); W27.append((u, v, h * .55))


for p, u in (("4", -.0973), ("17", .0987)): wylacznik27("W" + p, u, .1553, .018, .038, "ON", "OFF", f"PIV_FE_INST_{p}_switch", [(0, -.0163), (0, .0163)])
for p, u, v in (("19", 0, .0094), ("11", -.0674, -.1157), ("15", -.0667, -.3186)): wylacznik27("W" + p, u, v, .036, .0145, "ON", "OFF", f"PIV_FE_INST_{p}_switch", ())
tab27("L19", 0, .0218, .036, .0066, "FREE AIR TEMP.", 2.1, False); tab27("L11", -.0674, -.1318, .036, .0068, "CARB. AIR TEMP.", 2.1, False)
n, u, v = os_("PIV_FE_INST_12_test", F27); toc(None, "AP_nikiel", F27 @ T(N0, u, v), [(0, .0066), (.0008, .0066)], 6); toc(None, "AP_nikiel", F27 @ T(N0, u, v), [(.0008, .0056), (.0036, .0056), (.0036, .0043)], 18, cap1=False)
toc("PIV_FE_INST_12_test", "AP_czerwien", F27 @ T(n, u, v), [(-.002, .0040), (.0032, .0040), (.0040, .0034), (.0040, 0)], 18); tab27("LT", -.0674, -.1905, .032, .0072, "PRESS TO TEST", 2.1, False)
for p, u, nr in (("13", -.0653, 1), ("24", .0667, 2)):
    s = ark("REO" + p, .035, .035, 9000); C = (24, 24, 22, 255); wpisz(s, 0, -.0145, f"PANEL LIGHTS {nr}", .030, 1.9, C); s.luk(0, .001, .0122, 0, 270, .0004, C)
    for i in range(10): s.tik(0, .001, .0122, .0140 if i % 3 else .0148, i * 30, .0005, C)
    s.txt(-.0035, .0148, "OFF", 1.7, C); tabl(None, P27, u, -.2130, .035, .035, "REO" + p, .0016, "AP_bialatabl", [(a * .0150, b * .0150) for a in (-1, 1) for b in (-1, 1)], rw=.0014); m = os_(f"PIV_FE_INST_{p}_knob", F27); W27.append((u, -.213, .018))
    galka(f"PIV_FE_INST_{p}_knob", F27 @ T(m[0] - .0014, m[1], m[2]), .0090, .0140, 0, spod=1.12)

# ================================================================ rys. 28: tablica przełączników
P28 = F28 @ T(N0, 0, 0); W28 = []
#        środek u, v, wymiar, [(tekst, u, v, mm, szer)], śruby: 2 = góra/dół, 4 = rogi, 0
def pl(n, u, v, w, h, teksty, sr=2, mm=2.2, gr=.0014):
    s = ark(n, w, h, 9000)
    for t in teksty: wpisz(s, t[1] - u, t[2] - v, t[0], t[4] if len(t) > 4 else w - .0025, t[3] if len(t) > 3 else mm)
    s.wytarcie(6, gr=.0006); s.rysy(2, .004); wk = {0: (), 2: [(0, h / 2 - .0036), (0, -h / 2 + .0036)], 4: [(a * (w / 2 - .0036), b * (h / 2 - .0036)) for a in (-1, 1) for b in (-1, 1)]}[sr]
    tabl(None, P28, u, v, w, h, n, gr, wk=wk, rw=.0017); W28.append((u, v, min(w, h) * .55))


def dz28(p, k=.64):
    p = "PIV_FE_SW_" + p; m = os_(p, F28); e = koniec(p, F28); dzwignia(p, F28 @ T(*m), -45, k, m[0] - N0 - .0014)


V1 = .2779
pl("S3", .0048, .2824, .1141, .0528, [("OIL DIL.", -.0364, .2985, 2.4, .025), ("BOOST", -.0092, .2985, 2.4, .025), ("BOOST", .0180, .2985, 2.4, .025), ("OIL DIL.", .0443, .2985, 2.4, .025), ("L", -.0364, .2625, 2.6), ("R", .0443, .2625, 2.6), ("L", -.0092, .2625, 2.6), ("R", .0180, .2625, 2.6), ("EMER.", -.0092, .2915, 1.6), ("EMER.", .0180, .2915, 1.6), ("OFF", -.0092, .2672, 1.6), ("OFF", .0180, .2672, 1.6)], 4)
for n, u, t, d in (("1", -.1066, "START", "L"), ("2", -.0680, "PRIME", "L"), ("6", .0785, "PRIME", "R"), ("7", .1145, "START", "R")): pl("S" + n, u, V1, .0202, .0439, [(t, u, V1 + .0135, 2.5), (d, u, V1 - .0140, 2.7)])
for n, u, t in (("9", -.1014, "AUX. GENERATOR"), ("8", -.0461, "LEFT GENERATOR"), ("23", .0066, "VOLTMETER"), ("25", .0584, "RIGHT GENERATOR"), ("24", .1075, "BATTERY")): pl("M" + n, u, .1857, .0405, .0060, [(t, u, .1857, 2.5, .038)], 0)
for n, u, t, d in (("11", -.0584, "OIL", "L"), ("10", -.0312, "COWL", "L"), ("27", .0434, "COWL", "R"), ("26", .0698, "OIL", "R")): pl("S" + n, u, .1571, .0215, .0421, [(t, u, .1693, 2.6), (d, u, .1432, 2.6)])
pl("SOC", .0048, .1750, .0509, .0161, [("OIL COOLER & COWL FLAPS", .0048, .1786, 2.0), ("OPEN - OFF - CLOSE", .0048, .1722, 2.3)], 0); pl("SPO", .0039, .1490, .0281, .0107, [("POWER ON", .0039, .1490, 2.7)], 0)
for n, u, t in (("12", -.1066, "AUX. GEN."), ("14", -.0496, "GEN. L"), ("31", .0557, "GEN. R"), ("29", .1136, "BATTERY")): pl("S" + n, u, .1043, .0228, .0421, [(t, u, .1170, 2.4), ("ON", u, .1122, 1.6), ("OFF", u, .0918, 1.9)])
O32 = os_("PIV_FE_SW_32", F28)
tx = [("VOLTMETER", .0048, .0868, 2.5)] + [(t, O32[1] + kier(a, r)[0], O32[2] + kier(a, r)[1], 1.75) for a, t, r in ((-60, "BAT.", .0195), (-30, "BUS", .0163), (0, "L", .0133), (30, "R", .0150), (60, "AUX.", .0195))]
pl("S32", .0048, .1034, .0632, .0439, tx, 4)
for n, u, t in (("13", -.0785, "GEN. FLD.|L"), ("30", .0838, "GEN. FLD.|R")): pl("S" + n, u, .1114, .0219, .0564, [(t, u, .1322, 2.0)], 0)
SZYNY = ["COWL FLAP|MOTORS", "OIL COOLER|MOTORS", "FUEL|TRANSFER", "STARTERS", "PRIMER|OIL DIL.", "WING FUEL|PUMPS", "CABIN|HEATER", "COMPT.|LIGHTS", "VENT.|FANS", "RADAR", "RADIO|TRANS.", "GALLEY|STOVE"]
for i, t in enumerate(SZYNY): u = -.1154 + .02138 * i; pl(f"S15_{i}", u, .0264, .0193, .0716, [(t, u, .0509, 2.05, .0177)], 2)
pl("S33", .0031, -.0246, .0869, .0233, [("FUEL TRANSFER", .0031, -.0180, 2.7, .05), ("L", -.0276, -.0335, 2.2), ("R", .0320, -.0335, 2.2)], 0)
pl("S16", -.1250, -.0533, .0219, .0698, [("RADIO|POWER", -.1250, -.0275, 2.3)], 0)
pl("S34", .1128, -.0622, .0430, .0591, [("PROP. POWER", .1128, -.0402, 2.5), ("ON", .1040, -.0505, 1.7), ("ON", .1207, -.0505, 1.7), ("L", .1040, -.0760, 2.6), ("R", .1207, -.0760, 2.6), ("OFF", .11235, -.0815, 1.7)], 4)
pl("S35", -.0276, -.0622, .0298, .0465, [("INVERTER", -.0276, -.0478, 2.4), ("ON", -.0276, -.0528, 1.6), ("OFF", -.0276, -.0770, 1.9)], 2)
for n, u, d in (("36a", .0364, "L"), ("36b", .0654, "R")): pl("S" + n, u, -.0622, .0282, .0465, [("WING TANK", u, -.0478, 2.2), ("AUTO.", u, -.0527, 1.6), ("MAN.", u + .0080, -.0765, 1.6), (d, u - .0095, -.0628, 2.6)], 2)
pl("S18", -.0689, -.0658, .0307, .0465, [("OUTLET", -.0762, -.0498, 1.9, .0135), ("PROP.|DE-ICE", -.0608, -.0508, 1.9, .0135), ("OFF", -.0684, -.0795, 1.8)], 0); pl("S17", -.0970, -.0712, .0254, .0349, [("RECEPTACLE", -.0970, -.0573, 2.0)], 0)
pl("S20", -.0531, -.1204, .0360, .0573, [("INVERTER", -.0531, -.1005, 2.7), ("SPARE", -.0531, -.1090, 2.0), ("MAIN", -.0531, -.1370, 2.0)], 4)
pl("S38", .1224, -.2287, .0307, .0618, [("SPARE", .1224, -.2055, 2.4)], 0, gr=.0014)
for n, u, v, w, h in (("G12", .0513, -.2341, .0149, .0448), ("G13", .0671, -.2341, .0149, .0448), ("D23", -.1005, -.2860, .0316, .0474), ("D6", -.0443, -.2860, .0158, .0474)): pl("O" + n, u, v, w, h, [], 0, gr=.0008)
for p in "1 2 3 4a 4b 5 6 7 10 11 26 27 12 14 31 29 34a 34b 35 36a 36b 20".split(): dz28(p, .60)
for p in ("18a", "18b"): dz28(p, .50)
# szyny zbiorcze: wyłączniki z kościanym okienkiem
for p, vo, ho in [("13", .1203, .0147), ("30", .1203, .0147), ("16", -.0444, .0182)] + [(f"15_{i}", .0353, .0186) for i in range(1, 13)]:
    P = "PIV_FE_SW_" + p; m = os_(P, F28); w = .0088; B0 = P28 @ T(.0014, 0, 0)
    plyta(None, "AP_bakelit", B0, pros(.0132, ho + .0265, .0015, 3, m[1], (vo + ho / 2 + m[2] - .0095) / 2), 0, .0022, [pros(w, ho - .002, .0008, 2, m[1], vo)], faz=.0006); box(None, "AP_kosc", B0, (.0006, m[1], vo), (.0012, w, ho), 0)
    toc(None, "AP_nikiel", B0 @ T(.0022, m[1], m[2]), [(0, .0050), (.0008, .0050), (.0016, .0042)], 18); e = koniec(P, F28); a = rad(-32); X = Matrix(((math.cos(a), 0, -math.sin(a), 0), (0, 1, 0, 0), (math.sin(a), 0, math.cos(a), 0), (0, 0, 0, 1))); M = F28 @ T(*m) @ X
    toc(P, "AP_kosc", M, [(-.001, .0021), (.006, .0019), (.0075, .0026), (.0125, .0033), (.0140, .0029), (.0146, .0016), (.0147, 0)], 12)
# amperomierze i woltomierz: tarcza, u dołu zasłonięty mechanizm z wkrętem zera
def miernik28(n, D, ox, oy, k0, k1, v0, v1, cyfry, drobne, jedn):
    s = tarcza_ark(n, D, 13000); q = s.k512; o = ((ox - 256) * q, (256 - oy) * q); V = n == "TM23"
    skala(s, v0, v1, k0, k1, cyfry, drobne, 206, 146 if V else 244, 2.0, o, (28, 15)); s.luk(o[0], o[1], 206 * q, k0, k1, .0003); wpisz(s, *((104 * q, -120 * q) if V else (0, -66 * q)), jedn, .014, 2.0)


AMP = "D.C. AMPS."
for n, u, a in (("9", -.1014, (255, 358, -45, 45, 0, 150, (0, 50, 100, 150), 10, AMP)), ("8", -.0461, (255, 358, -45, 45, 0, 300, (0, 100, 200, 300), 20, AMP)), ("23", .0066, (313, 355, -113, -25, 0, 30, (0, 10, 20, 30), 2, "VOLTS")),
                ("25", .0584, (255, 358, -45, 45, 0, 300, (0, 100, 200, 300), 20, AMP)), ("24", .1075, (255, 368, -45, 45, -150, 150, (-150, 0, 150), 25, AMP))):
    miernik28("TM" + n, .0378, *a); zegar(P28, u, .2126, "TM" + n, .0378, .0222, .0014, .0050, wkrety=False, n_g=.0044); W28.append((u, .2126, .023)); r = .0186; g = P28 @ T(.0030, u, .2126)
    ob = [(r * math.sin(rad(t)), -r * math.cos(rad(t))) for t in range(-52, 53, 8)]; plyta(None, "AP_bakelit", g, ob if n != "23" else [(x * math.cos(-.55) - y * math.sin(-.55), x * math.sin(-.55) + y * math.cos(-.55)) for x, y in [(-p, q) for p, q in reversed(ob)]] and ob, 0, .0008); wkret(g, 0, -.0150, .0016, n=.0008)
# gałki
def tarcza28(n, p, D, teksty, r):
    m = os_("PIV_FE_SW_" + p, F28); s = ark(n, D, D, 9000); toc(None, "AP_kreda", P28 @ T(0, m[1], m[2]), [(0, D / 2), (.0020, D / 2), (.0028, D / 2 - .0008)], 44); nadruk(None, n, P28, .0031, m[1], m[2])
    for a, t in teksty: s.tik(0, 0, r - .0014, r + .0004, a, .0005); s.nak(0, 0, r + .0024, a, t, 1.7)
    W28.append((m[1], m[2], D * .55)); return s, m


s, m = tarcza28("K19", "19", .0400, [], .0128); s.luk(0, 0, .0140, 0, 270, .0004); s.nak(0, 0, .0166, 0, "OFF", 1.7); s.nak(0, 0, .0166, 270, "MAX.", 1.6)
for i in range(1, 10): s.tik(0, 0, .0132, .0152, i * 30, .0005)
tarcza28("K21", "21", .0420, [(0, "OFF"), (60, "ON")], .0155); tarcza28("K37", "37_UNKNOWN", .0420, [(0, "FULL"), (30, "DIM"), (60, "RED"), (90, "OFF")], .0150)
for p, l in (("19", .0118), ("21", .0130), ("32", .0108), ("37_UNKNOWN", .0122)): P = "PIV_FE_SW_" + p; m = os_(P, F28); wskaznik(P, F28 @ T(m[0] - .0004 if p != "32" else N0 + .0016, m[1], m[2]), l, 0, s=.62)
for n, u, v, t in (("K19L", -.1084, -.1535, "PROP. ANTI-ICER"), ("K21L", .0031, -.1585, "A.P.U. IGNITION"), ("K37L", .0829, -.1535, "LIGHT SELECTOR")): pl(n, u, v, .040, .0068, [(t, u, v, 2.3)], 0)
for u, v in ((-.0882, .3182), (.0978, .3182), (-.0777, .2475), (.0039, .2475), (.0829, .2475), (-.0908, -.0228), (.0917, -.0237), (-.0522, -.1687), (.0548, -.1687)): lampa_oslonieta(P28, u, v, .0068)
for u, v in ((.0048, .1338), (-.0276, -.0255), (.0320, -.0255)): toc(None, "AP_nikiel", P28 @ T(.0008, u, v), [(0, .0072), (.0030, .0072), (.0058, .0058), (.0064, .0048), (.0064, .0041)], 20, cap1=False)
g = P28 @ T(.0014, -.0970, -.0740); toc(None, "AP_nikiel", g, [(0, .0100), (.0014, .0100)], 6); toc(None, "AP_bakelit", g, [(.0014, .0088), (.0085, .0084), (.0095, .0072)], 24, fl=lambda i: 1 if i % 2 else .94); toc(None, "AP_mosiadz", g, [(.0095, .0030), (.0105, .0026), (.0106, 0)], 12)
rurka(None, "AP_nikiel", [g @ Vector(q) for q in ((.010, 0, 0), (.0125, .004, -.004), (.008, .009, -.010), (.002, .0105, -.013))], .0006, 6)
# wyłączniki obwodów
OBW = ["INVERTER", "COWL|FLAPS", "STARTER|RELAY", "POWER|BATTERY", "WING|FLAP", "AUX.|GEN.", "FWD. HULL|POWER", "PROP.|POWER", "FUEL|TRANSFER", "FUEL|GAGES", "PILOT|INSTR.", "RADIO|POWER", "FLARE|RELEASE", "PANEL &|FLOOD", "PILOT|PANEL", "CABIN|LIGHTS", "LANDING|LIGHTS", "L. WING|POWER", "R. WING|POWER", "AFT HULL|POWER", "NAV.|INSTR.", "SPARE", "SPARE", "SPARE"]
for i, t in enumerate(OBW):
    p = f"PIV_FE_SW_22_U{i + 1:02}" if i < 14 else f"PIV_FE_SW_22_L{i - 13:02}"; m = os_(p, F28); u, v = m[1], m[2]; pl(f"B{i}", u, v + .0145, .0150, .0080, [(t, u, v + .0145, 1.75, .0142)], 0, gr=.0010)
    g = P28 @ T(.0008 if i in (11, 12, 15, 16, 19) else 0, u, v); toc(None, "AP_nikiel", g, [(0, .0040), (.0012, .0040), (.0020, .0033)], 14); wkret(P28, u, v - .0098, .0016, n=.0008 if i in (11, 12, 15, 16, 19) else 0)
    a = rad(-32); X = Matrix(((math.cos(a), 0, -math.sin(a), 0), (0, 1, 0, 0), (math.sin(a), 0, math.cos(a), 0), (0, 0, 0, 1))); toc(p, "AP_bakelit", F28 @ T(*m) @ X, [(-.0008, .0017), (.0045, .0014), (.0062, .0021), (.0090, .0021), (.0098, .0012), (.0099, 0)], 10)
for u, v in ((.0978, -.2323), (-.0118, -.2824), (.0031, -.2824), (.0197, -.2824), (.0496, -.2824), (.0663, -.2824), (.0820, -.2824), (.0978, -.2824)): toc(None, "AP_bakelit", P28 @ T(0, u, v), [(0, .0056), (.0014, .0056), (.0030, .0044), (.0038, .0022), (.0039, 0)], 20)
for u in (.1145, .1303): box(None, "AP_kosc", P28, (.0022, u, -.2320), (.0022, .0060, .026), .0004); wkret(P28, u, -.2520, .0017, n=.0014)
for u in (-.0373, .0461): wkret(P28, u, -.3263, .0036)

# ================================================================ płyty czołowe: szwy, śruby, przetarcia
def plat(F, n0, w, h, szwy, wkr, ark_n, col=(150, 150, 146), ile=70, cienie=(), v0=0, u0=0):
    s = ark(ark_n, w, h, 2100)
    for (u, v, r) in cienie: s.cien(u - u0, v - v0 - .0022, r, .38)
    for v in szwy: s.prost(-w / 2, v - v0 - .0007, w / 2, v - v0 + .0007, fill=(16, 16, 15, 235)); s.prost(-w / 2, v - v0 - .0013, w / 2, v - v0 - .0007, fill=(205, 206, 200, 90))
    s.wytarcie(ile, col, .0022); s.rysy(46, .016, al=(25, 85)); nadruk(None, ark_n, F, n0 + .00012, u0, v0)
    for (u, v) in wkr: wkret(F, u, v, .0032, "AP_stal", n0)


WK27 = [(u, v) for v in (.3304,) for u in (-.0549, .0549)] + [(a * .1112, v) for a in (-1, 1) for v in (.2574, .1741, .0281, -.0657, -.2137)] + [(a * .0545, v) for a in (-1, 1) for v in (.1053, .0844, -.1275, -.1463, -.3318)]
wym = lambda F, mat, du: [gabaryt(s, F) for s in SK if mat in s["mat"] and abs(gabaryt(s, F)[0][1]) < du]
g = next(g for g in wym(F27, "V04_panel", .02)); plat(F27, N0, g[1][1] - .002, g[1][2] - .002, (.0928, -.1372), WK27, "PL27", cienie=W27, v0=g[0][2], u0=g[0][1])
g = next(g for g in wym(F28, "V04_panel", .02)); WK28 = [(a, v) for a, v in ((-.1310, .2609), (.1345, .2520), (-.1310, .1830), (.1335, .1803), (-.1310, .1052), (.1353, .1052), (.1345, .0273), (-.1310, .0255), (-.1310, -.0506), (.1353, -.0506), (-.1345, -.1330), (.1362, -.1481), (-.1345, -.2126), (.1170, -.3317), (-.1170, -.3325))] + [(u, .3334) for u in (-.108, -.036, .036, .108)]
plat(F28, N0, g[1][1] - .002, g[1][2] - .002, (-.1868,), WK28, "PL28", cienie=W28, v0=g[0][2], u0=g[0][1])

# ================================================================ rys. 24: kwadrant
P24 = F24 @ T(N0, 0, 0); RW = .0654
for v, tyt, lin_ in ((.161, "CARBURETOR AIR", ("ALTERNATE", "", "DIRECT")), (0, "MIXTURE CONTROL", ("IDLE CUT-OFF", "AUTO LEAN", "AUTO RICH")), (-.161, "SUPERCHARGER SPEED", ("HIGH", "", "LOW"))):
    o = v; n = tyt[:4]; s = ark("Q" + n, .142, .018, 7000); wpisz(s, 0, 0, tyt, .118, 5.4); s.wytarcie(12, gr=.0008); tabl(None, P24, 0, v + .0610, .148, .0175, "Q" + n, .0018, wk=[(-.069, 0), (.069, 0)], rw=.0022)
    h = 2 * math.asin(.045 / RW) * RW; s = ark("W" + n, .047, h, 7000); y = [math.asin(q / RW) * RW for q in (.0320, 0, -.0320)]
    for t, yy in zip(lin_, y): wpisz(s, 0, yy, t, .040, 4.2)
    s.prost(-.0222, -h / 2 + .0008, .0222, h / 2 - .0008, outline=WHITE, grub=.0007); s.wytarcie(8, gr=.0008); m = F24 @ T(-.025, 0, v); nadruk_luk("W" + n, m, RW + .0003)
    for u, t in ((-.045, "LEFT ENGINE"), (.045, "RIGHT ENGINE")):
        s = ark("E" + n + t[0], .0098, h, 7000)
        for i, c in enumerate(t):
            if c != " ": s.txt(0, (len(t) / 2 - i - .5) * .0062, c, 3.6, grub=.00062)
        nadruk_luk("E" + n + t[0], F24 @ T(-.025, u, v), RW + .0003)
for s_ in SK:
    m, p = s_["mat"], s_["piv"]
    if p and "ENGINE_" in p and "FUEL" not in p and "Bakelite" in m: zostaw(s_, "AP_bakelit")
    if p: continue
    if "EngineLabels" in m and gabaryt(s_, F24)[1][0] > .01: zostaw(s_, "AP_satyna")
    if "Quadrant_Aluminium" in m: zostaw(s_, "AP_szczotka")
    if "Quadrant_Bakelite" in m: zostaw(s_, "AP_kreda")
    if "Quadrant_Slot" in m: zostaw(s_, "AP_ciemny")
    if "Quadrant_Steel" in m: c = gabaryt(s_, F24)[0]; wkret(F24, c[1], c[2], .0034, n=.006)
# litery na gałkach dźwigni
for p in ("AIR", "MIX"):
    for q in "LR":
        P = f"PIV_FE_ENGINE_{p}_{q}"; o = F24.inverted() @ PM[P].translation
        for s_ in SK:
            if s_["piv"] == P and "EngineLabels" in s_["mat"]:
                n = "GL" + p + q; c = sum(s_["V"], Vector()) / 4; loc = [F24.inverted() @ v - F24.inverted() @ c for v in s_["V"]]; e1 = Vector((0, 1, 0)); nn = (loc[1] - loc[0]).cross(loc[2] - loc[0]).normalized(); nn = nn if nn.x > 0 else -nn; vv = nn.cross(e1).normalized()
                a = ark(n, .010, .0078, 9000); a.txt(0, 0, "A" if p == "AIR" else "M", 5); M = Matrix((nn, e1, vv)).transposed().to_4x4(); M.translation = F24.inverted() @ c; nadruk(P, n, F24 @ M, .0004)
g = next(g for g in wym(F24, "V04_panel", .02)); plat(F24, N0, g[1][1] - .002, g[1][2] - .002, (), [(a * .102, v) for a in (-1, 1) for v in (.224, .082, -.082, -.224)], "PL24", (128, 128, 124), 46, v0=g[0][2], u0=g[0][1])

# ================================================================ rys. 26: tablica paliwa
for s_ in SK:
    m, p = s_["mat"], s_["piv"]
    if "Fuel" not in m: continue
    c, d = gabaryt(s_, F26)
    if p: zostaw(s_, "AP_nikiel" if "steel" in m else "AP_szczotka"); continue
    if "paint" in m: zostaw(s_, "AP_kreda")
    elif "rim" in m: zostaw(s_, "AP_satyna")
    elif "dark" in m or "Labels" in m: zostaw(s_, "AP_ciemny" if "dark" in m else "AP_satyna")
    elif "handle" in m: zostaw(s_, "AP_szczotka")
    elif "steel" in m:
        if abs(abs(c[1]) - .096) < .002: wkret(F26, c[1], c[2], .0034, n=.02)
        else: zostaw(s_, "AP_nikiel")
s = ark("PAL_K", .137, .052, 8500, TAR, (214, 207, 184, 255)); C = (30, 30, 28, 255); s.prost(-.066, -.0238, .066, .0238, outline=C, grub=.0004); wpisz(s, 0, .0190, "FUEL VALVES - CLOCKWISE FROM OFF", .120, 3.4, C)
for i, (a, b) in enumerate((("ENGINE L. & R.", "SERVICE - HULL - BOMB BAY - DRAIN WING"), ("HULL TANKS", "FORWARD - CENTER - AFT"), ("CROSSOVER", "CROSSOVER - DEFUEL HULL"), ("A.P.U. & HEATER", "ON"), ("STRAINER", "DRAIN"))): y = .0115 - i * .0072; s.txt(-.062, y, a, 2.25, C, "l", szer=.82); s.txt(-.025, y, b, 2.25, C, "l", szer=.82); s.kreski([(-.064, y - .0036), (.064, y - .0036)], .00015, C)
s.rysy(14, .010, (120, 110, 90)); nadruk(None, "PAL_K", F26, .0274, 0, .268, TAR); plyta(None, "AP_szklo", F26, pros(.137, .052, 0, 0, 0, .268), .0277, .0279)
s = ark("PAL_C", .045, .0225, 9000, TAR, (214, 207, 184, 255)); s.prost(-.0212, -.0100, .0212, .0100, outline=C, grub=.0004); wpisz(s, 0, .0056, "CAUTION", .03, 3.2, C); wpisz(s, 0, -.0032, "SHUT OFF VALVES|OF A DEAD ENGINE", .039, 2.0, C, 1.7); nadruk(None, "PAL_C", F26, .0234, 0, .173, TAR)
s = ark("PAL_M", .0165, .0290, 9000); wpisz(s, 0, 0, "MAIN|ENGINE|SELECTOR|VALVES", .0155, 1.9, odst=2.2); nadruk(None, "PAL_M", F26, .0073, 0, .085)
for p, D, tyt, poz in (("ENGINE_L", .044, "L. ENGINE", "OFF SERV. HULL BOMB DRAIN".split()), ("ENGINE_R", .044, "R. ENGINE", "OFF SERV. HULL BOMB DRAIN".split()), ("HULL", .036, "HULL TANKS", "OFF FWD. CTR. AFT".split()), ("CROSSOVER", .036, "CROSSOVER", "OFF CROSS DEFUEL".split()), ("DRAIN", .036, "STRAINER", "OFF DRAIN".split()), ("AUX", .036, "A.P.U.", None), ("HEATER", .036, "HEATER", None)):
    P = "PIV_FE_FUEL_" + p; m = os_(P, F26); e = koniec(P, F26, "handle"); k0 = math.degrees(math.atan2(e.y, e.z)); n = "Z" + p; s = ark(n, D, D, 11000); r = D / 2; s.luk(0, 0, r - .0006, 0, 360, .0007)
    kr = [(k0 + 60 * i, t) for i, t in enumerate(poz)] if poz else [(k0, "OFF"), (k0 + 90, "ON")]
    for a, t in kr:                                                      # napis przy krawędzi, przesunięty do środka o połowę szerokości
        mm = 2.1 if D > .04 else 1.7; x, y = kier(a); q = r - .0032 - abs(x) * len(t) * mm * .00042 - abs(y) * .0012; s.txt(x * q, y * q, t, mm)
    for a, _ in kr: s.tik(0, 0, r - .0024, r - .0006, a, .0007)
    kn = (kr[0][0] + kr[-1][0]) / 2 + 180; a, b = kier(kn, r * (.50 if abs(math.sin(rad(kn))) > .5 else .62)); wpisz(s, a, b, tyt.replace(" ", "|"), D * .30, 1.7); nadruk(None, n, F26, .0110 if D > .04 else .0234, m[1], m[2])
    toc(None, "AP_nikiel", F26 @ T(.0106 if D > .04 else .023, m[1], m[2]), [(0, .0052), (.0016, .0052), (.0024, .0044)], 6)
g = max((gabaryt(s_, F26) for s_ in SK if "Fuel_paint" in s_["mat"]), key=lambda g: g[1][2]); s = ark("PL26", .206, g[1][2], 2100); s.wytarcie(70, (128, 128, 124), .0022); s.prost(-.1, .036 - g[0][2] - .0006, .1, .036 - g[0][2] + .0006, fill=(8, 8, 8, 255)); s.rysy(30, .014, al=(20, 70))
nadruk(None, "PL26", F26, .02014, 0, g[0][2])
# wycięcia w nadruku nad zagłębieniami
for (u0, v0, u1, v1) in ((-.0690, .0455, .0690, .1265), (-.1005, -.2005, -.0275, -.0055), (.0275, -.2005, .1005, -.0055)): a = s.P(u0, v1 - g[0][2]); b = s.P(u1, v0 - g[0][2]); s.d.rectangle([a, b], fill=(0, 0, 0, 0))

# ================================================================ reszta: szafy, drzwiczki, fotel, sufit, instalacje
MAPA = {"V04_panel": None, "panel_dark": "AP_szary", "V13_skin": "AP_szary", "V13_edge": "AP_szczotka", "V13_door": "AP_szary", "V13_fastener": "AP_stal", "V13_label": None, "Overhead_alloy": "AP_szczotka", "Overhead_black": "AP_bakelit", "Overhead_edge": "AP_szary", "Overhead_shadow": "AP_ciemny", "Overhead_steel": "AP_stal",
        "Seat_baresteel": "AP_stal", "Seat_canvas_seam": "AP_welt", "Seat_canvas": "AP_plotno", "Seat_leather": "AP_skoraczarna", "Seat_steelpaint": "AP_oliwka", "Seat_welt": "AP_welt", "bracket_painted": "AP_oliwka", "V24_clip": "AP_oliwka", "V16_dark": "AP_ciemnystal", "V24_dark": "AP_kabel", "V15_duct": "AP_satyna", "V25_fastener": "AP_stal",
        "frame_olive": "AP_oliwka", "V16_green": "AP_oliwka", "guard_mesh": "AP_stal", "guard_olive": "AP_oliwka", "V17_paint": "AP_satyna", "V15_paint": "AP_oliwka", "V15_rubber": "AP_guma", "V15_sleeve": "AP_oplot", "V16_steel": "AP_stal", "V15_steel": "AP_kadm"}
for s_ in SK:
    if s_["piv"] and "OH_" not in s_["piv"]: continue
    k = next((k for k in MAPA if k in s_["mat"]), None)
    if k is None: continue
    if k == "V04_panel": zostaw(s_, "AP_szary" if abs(gabaryt(s_, F27)[0][1]) < .03 or abs(gabaryt(s_, F28)[0][1]) < .03 else "AP_kreda")
    elif MAPA[k]:
        m = MAPA[k]
        if k in ("panel_dark", "V13_skin") and (abs(gabaryt(s_, F26)[0][1]) < .04 and gabaryt(s_, F26)[0][2] > -.45): m = "AP_kreda"
        zostaw(s_, m)
for s_ in SK:                                                          # drzwiczki: przetarcia i tabliczki
    if "V13_door" in s_["mat"]:
        F = min((F27, F28, F24, F26), key=lambda F: abs(gabaryt(s_, F)[0][1])); c, d = gabaryt(s_, F); n = f"DR{round(c[1] * 1e4)}{round(F[0][3] * 1e3)}"; s = ark(n, d[1] - .003, d[2] - .003, 1100); s.wytarcie(70, (156, 156, 150), .003); s.rysy(60, .03, al=(25, 80)); s.rysy(50, .05, (40, 40, 38), (30, 80), (-d[1] / 2, -d[2] / 2, d[1] / 2, -d[2] * .2)); nadruk(None, n, F, c[0] + d[0] / 2 + .0003, c[1], c[2])
    if "V13_label" in s_["mat"]:
        F = min((F27, F28, F24, F26), key=lambda F: abs(gabaryt(s_, F)[0][1])); c, d = gabaryt(s_, F); n = f"DL{round(F[0][3] * 1e3)}"; w, h = max(d[1], .058), max(d[2], .016); s = ark(n, w, h, 7000); wpisz(s, 0, 0, "MAIN JUNCTION BOX|DANGER 28 VOLTS D.C." if F is F27 else "ENGINE CONTROLS|ACCESS", w - .010, 2.7, odst=2); s.wytarcie(6, gr=.0006); tabl(None, F @ T(c[0] - d[0] / 2, 0, 0), c[1], c[2], w, h, n, .0012, wk=[(-w / 2 + .003, 0), (w / 2 - .003, 0)], rw=.0016)
TR = zbuduj("STATION_FE", "STATION_FE", WYJ)
