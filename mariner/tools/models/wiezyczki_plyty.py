"""Skrzynki z przełącznikami w wieżyczkach PBM-3D: PLYTY_WIEZ.glb, metoda i farby jak w radio_v3.py.

    pip install bpy==5.3.* Hershey-Fonts numpy scipy pillow embreex trimesh
    python wiezyczki_plyty.py <katalog game/assets> [podgląd atlasu.png]

Układ: AN 01-35EE-1 rys. 61 (wieżyczka grzbietowa): z lewej skrzynka z wyłącznikiem pompy, z prawej czarna płyta z rzędem przełączników,
czerwoną lampką i przyciskami bezpieczników, nad nią ciśnieniomierz; opancerzone przewody wchodzą od góry na nakrętkach.
Napisy płyty: AN 01-35EE-1 s. 67 i AN 01-35ED-1 rys. 58. Pliki instrukcji nie są w repo.
Zgadnięte: wymiary, głębokość skrzynek, dźwignia blokady na lewej skrzynce (instrukcja: na lewej piaście), jej tabliczka ostrzegawcza,
osłona przełącznika GUN, wspornik zegara i belka, trasy przewodów, tarcza 0–1500 psi.

KOMORA_L/P: okno w wewnętrznej ścianie komory zamkowej (zamek PIV_WZ_X_ZAMEK_*, łuska, niewypał), ZAWOR_KM: zawór napinania z gałką
(s. 67: „nad lewym kolanem strzelca”, położenie SAFE; brak rysunku, więc kształt zaworu i okna zgadnięte).

Węzły: PLYTA_L, PLYTA_P, ZEGAR (stoi na prawej skrzynce), OSPRZET (przewody i belka, tylko grzbiet i ogon); ruchome PIV_WZ_X_*, gra zamienia X na nazwę wieżyczki.
Oś +Z węzła = normalna płyty (do strzelca), X w prawo, Y w górę. Farby KP_* i lakier RADIO_kreda podstawia gra (Kokpit.FarbyKokpitu, KokpitWieze.cs).
"""
import io
import math
import os
import sys

import bpy  # noqa: F401  (przed mathutils)
import numpy as np
from mathutils import Matrix, Vector
from PIL import Image

_arg = sys.argv[1:]; sys.argv = sys.argv[:1]
import aparatura_lib as A  # noqa: E402
import radio_v3 as R  # noqa: E402
from aparatura_lib import T, Cw, box, plyta, pros, rama, rurka, toc  # noqa: E402
from kokpit_1_0 import Glb, Pisarz, uv_farby, zwin  # noqa: E402

ROZSTAW = .128                       # środki skrzynek od osi wieżyczki
SW, SH, SD = .170, .124, .058        # skrzynka [m]
PPM = 6200
PSI_SKALA, KAT_SKALI = 1500, 270     # jak w KokpitWieze.cs
A.NADR = A.Atlas("WZ_NAPISY", 2048, 1536, (0, 0, 0, 0))
A.TAR = A.Atlas("WZ_TARCZA", 1024, 1024, (20, 20, 19, 255))
KART = []                            # (materiał, arkusz, rama, szer, wys, promień koła albo 0)
FARBY = {**R.FARBY, "RADIO_czerwien": "WZ_lampka", "RADIO_szklo": "WZ_Szklo", "RADIO_igla": "RADIO_igla", "RADIO_biel": "RADIO_igla"}
LITERY, CZERW = (226, 220, 200, 255), (150, 34, 22, 255)


def skrzynka(M, wieko=True):
    """korpus z blachy: zaokrąglone krawędzie, uszczelka, wieko na sześciu wkrętach, nity zakładki na bokach"""
    box(None, "KP_green", M, (-SD / 2 - .004, 0, 0), (SD, SW, SH), .006, 4)
    plyta(None, "KP_rubber", M, pros(SW + .001, SH + .001, .007), -.0042, -.0028)
    plyta(None, "KP_green" if wieko else "KP_flange", M, pros(SW + .006, SH + .006, .009, 5), -.0028, 0, faz=.0009)
    for a in (-1, 1):
        for v in (-.040, 0, .040):                                    # zakładka blachy na boku
            m = M @ T(-.030, a * SW / 2, v) @ Matrix.Rotation(-a * math.pi / 2, 4, 'Z'); toc(None, "KP_rivet", m, [(-.0004, .0032), (.0013, .0024), (.0019, 0)], 8)
    for a in (-1, 0, 1):
        for b in (-1, 1): sruba_wieka(M, a * (SW / 2 - .0055), b * (SH / 2 - .0055))


def sruba_wieka(M, u, v, r=.0039, n=0.0):
    toc(None, "KP_satin", M @ T(n, u, v), [(0, r * 1.45), (.0007, r * 1.45), (.0008, r * 1.1)], 16); A.wkret(M, u, v, r, "AP_stal", n + .0007)


def pancerz(pts, r=.0082):
    """opancerzony przewód: karbowana rurka po wygładzonej łamanej, na końcu od skrzynki nakrętka i pierścień"""
    P = [Vector(p) for p in pts]; Q = []
    for i in range(len(P) - 1):
        a, b, c, d = P[max(0, i - 1)], P[i], P[i + 1], P[min(len(P) - 1, i + 2)]; n = max(4, round((c - b).length / .0023))
        for k in range(n): t = k / n; Q.append(.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    Q.append(P[-1]); V = []; F = []; up = None; n = 14
    for i, q in enumerate(Q):
        d = (Q[min(i + 1, len(Q) - 1)] - Q[max(i - 1, 0)]).normalized(); up = up or (Vector((0, 0, 1)) if abs(d.z) < .9 else Vector((1, 0, 0)))
        s = d.cross(up).normalized(); up = s.cross(d).normalized(); w = r * (1 if i % 2 else .90)
        V += [q + (s * math.cos(2 * math.pi * k / n) + up * math.sin(2 * math.pi * k / n)) * w for k in range(n)]
    for i in range(len(Q) - 1):
        for k in range(n): j = (k + 1) % n; F.append([(i + 1) * n + k, (i + 1) * n + j, i * n + j, i * n + k])
    A.dodaj(None, "KP_gun", V, F)
    q = Vector((1, 0, 0)).rotation_difference((P[1] - P[0]).normalized()).to_matrix().to_4x4(); q.translation = P[0]
    toc(None, "KP_satin", q, [(-.001, r * 1.75), (.0012, r * 1.75)], 24, cap0=True); toc(None, "KP_steel", q, [(.0012, r * 1.62), (.0092, r * 1.62), (.0100, r * 1.45)], 6)
    toc(None, "KP_satin", q, [(.0100, r * 1.40), (.0170, r * 1.40), (.0180, r * 1.2), (.0215, r * 1.12)], 24, fl=lambda i: 1 if i % 2 else .965)


def napis(s, u, v, t, mm, szer=1.0): s.txt(u, v, t, mm, LITERY, szer=szer, grub=mm * .00021)


def przelacznik(M, u, v, co, k):
    piv = f"PIV_WZ_X_{co}"; m = M @ T(.0065 * k * .75, u, v); PIVY[piv] = m
    toc(None, "KP_satin", M @ T(0, u, v), [(0, .0100 * k), (.0008, .0100 * k)], 20)
    A.dzwignia(piv, m, 0, k, .0065 * k * .75)


def lewa(M):
    skrzynka(M)
    F = M; ark = {}
    for nz, u, w in (("POMPA", -.047, .050), ("BLOK", .030, .088)):
        plyta(None, "AP_kreda", F, pros(w, .080, .003, 4, u, .008), 0, .0016, faz=.0006); s = ark[nz] = A.ark(nz, w - .001, .079, PPM)
        for a in (-1, 1):
            for b in (-1, 1): A.wkret(F, u + a * (w / 2 - .0045), .008 + b * .0355, .0020, "AP_ciemnystal", .0016)
        s.prost(-w / 2 + .0026, -.0374, w / 2 - .0026, .0374, outline=(206, 200, 178, 200), grub=.0004); KART.append(("WZ_NAPISY", nz, F @ T(.00185, u, .008), w - .001, .079, 0))
    s = ark["POMPA"]; A.wpisz(s, 0, .0290, "PUMP", .036, 4.8, LITERY); napis(s, 0, .0205, "ON", 4.6); napis(s, 0, -.0250, "OFF", 4.6)
    przelacznik(F @ T(.0016, 0, 0), -.047, .006, "POMPA", 1.45)
    # blokada: tarcza z dwoma zapadkami, wałek i dźwignia
    s = ark["BLOK"]; c = (-.004, -.008); napis(s, 0, .0322, "LANDING LOCK", 4.6, .92); napis(s, c[0], .0248, "FREE", 4.0); napis(s, c[0] + .0355, c[1], "LOCK", 3.9, .85)
    s.luk(*c, .0245, 14, 76, .0007, LITERY)
    for k in (0, 90): s.tik(*c, .0225, .0268, k, .0011, LITERY)
    c = (.030 + c[0], .008 + c[1])
    m = F @ T(.0016, *c); toc(None, "KP_satin", m, [(0, .0205), (.0016, .0205), (.0024, .0197)], 40); toc(None, "KP_gun", m, [(.0024, .0125), (.0075, .0115)], 28)
    for k in (0, 90): toc(None, "KP_ox", m @ T(.0024, *A.kier(k, .0165)), [(0, .0021), (.0003, .0021)], 12)
    p = "PIV_WZ_X_BLOKADA"; h = m @ T(.0085, 0, 0); PIVY[p] = h
    w = .0062; g = .0235; obr = [(math.cos(t) * w * .9, g + math.sin(t) * w * .9) for t in np.linspace(0, math.pi, 9)] + [(-w * 1.5, .004), (-w * 1.5, -.004)] + [(math.cos(t) * w * .9, -g + math.sin(t) * w * .9) for t in np.linspace(math.pi, 2 * math.pi, 9)] + [(w * 1.5, -.004), (w * 1.5, .004)]
    plyta(p, "KP_red", h, obr, .0008, .0098, faz=.0022); toc(p, "KP_steel", h, [(-.001, .0098), (.0105, .0094), (.0118, .0080)], 28); toc(p, "KP_steel", h, [(.0118, .0056), (.0158, .0056), (.0166, .0046)], 6)
    toc(p, "KP_satin", h, [(.0166, .0030), (.0186, .0030), (.0192, .0022)], 12)
    # tabliczka ostrzegawcza
    t = A.ark("OSTRZ", .100, .013, PPM, bg=(118, 26, 17, 255)); t.prost(-.0485, -.0053, .0485, .0053, outline=LITERY, grub=.0004); t.txt(0, 0, "LOCK FOR TAKE-OFF AND LANDING", 4.0, LITERY, szer=.76, grub=.0008)
    plyta(None, "KP_ox", F, pros(.102, .015, .0015, 3, 0, -.0465), 0, .0012, faz=.0004); KART.append(("WZ_NAPISY", "OSTRZ", F @ T(.00145, 0, -.0465), .100, .013, 0))


def prawa(M):
    skrzynka(M, False); F = M @ T(.0022, 0, 0); s = A.ark("P", .158, .112, PPM)
    plyta(None, "AP_kreda", M, pros(.158, .112, .005, 5), 0, .0022, faz=.0009)
    for a in (-1, 1):
        for b in (-1, 1): sruba_wieka(F, a * .0740, b * .0260, .0026)
    napis(s, 0, .0505, "TURRET CONTROL", 3.0)
    v = .013
    for co, op, u, k in (("LAMPA", "DOME|LIGHT", -.054, 1.15), ("CELOWNIK", "GUN|SIGHT", -.020, 1.15), ("BRON", "GUNS", .014, 1.15), ("ZASIL", "MAIN|POWER", .052, 1.45)):
        A.wpisz(s, u, v + .0285, op, .033, 4.4, LITERY, 1.32, .21); napis(s, u, v + .0176, "ON", 3.8); napis(s, u, v - .0185, "OFF", 3.8); przelacznik(F, u, v, co, k)
    for a in (-1, 1):                                                 # pałąki chroniące GUN przed trąceniem kolanem albo rękawem
        u = .014 + a * .0115; rurka(None, "KP_red", [F @ Vector(q) for q in ((-.001, u, v + .012), (.013, u, v + .0115), (.0185, u, v + .006), (.0185, u, v - .006), (.013, u, v - .0115), (-.001, u, v - .012))], .0014, 8, 4)
        for b in (-1, 1): toc(None, "KP_steel", F @ T(0, u, v + b * .012), [(0, .0030), (.0014, .0028)], 6)
    s.kreski([(-.066, -.0118), (.066, -.0118)], .0004, (206, 200, 178, 130))
    m = F @ T(0, -.050, -.0315); toc(None, "KP_steel", m, [(0, .0118), (.0014, .0118)], 6)                             # lampka: nakrętka, radełkowany pierścień, szkiełko
    toc(None, "KP_satin", m, [(.0014, .0100), (.0068, .0098), (.0080, .0088), (.0080, .0074), (.0055, .0072)], 36, cap1=False, fl=lambda i: 1 if i % 2 else .97)
    toc("SZKLO_WZ", "AP_czerwien", m, [(.0050, .0073), (.0084, .0070), (.0112, .0050), (.0124, .0024), (.0127, 0)], 20); PIVY["SZKLO_WZ"] = m
    napis(s, -.0190, -.0275, "POWER", 4.2); napis(s, -.0190, -.0350, "ON", 4.2)
    napis(s, .036, -.0182, "CIRCUIT BREAKERS", 3.3, .86)
    for u, op in ((.020, "PUMP"), (.052, "MAIN")):
        m = F @ T(0, u, -.0335); toc(None, "KP_steel", m, [(0, .0086), (.0024, .0086), (.0028, .0078)], 6); toc(None, "KP_satin", m, [(.0028, .0062), (.0050, .0060), (.0050, .0050), (.0030, .0050)], 24, cap1=False)
        toc(None, "KP_bakelite", m, [(.003, .0048), (.0084, .0047), (.0092, .0040), (.0088, .0020), (.0086, 0)], 24); napis(s, u, -.0465, op, 3.4)
    s.txt(.036, -.0312, "PUSH", 2.4, LITERY, szer=.8); s.txt(.036, -.0358, "RESET", 2.4, LITERY, szer=.8)
    KART.append(("WZ_NAPISY", "P", F @ T(.00025, 0, 0), .158, .112, 0))


def zegar(M):
    """ciśnieniomierz 2 1/4 cala na własnym wsporniku, z rurką ciśnieniową z tyłu"""
    r, R0 = .0290, .0370; m = M
    toc(None, "KP_cast", m, [(-.046, .0230), (-.044, .0265), (-.012, .0300), (-.006, .0300)], 40, cap0=True)
    toc(None, "KP_black", m, [(-.006, R0), (-.0012, R0), (0, R0 - .0010), (.0012, R0 - .0030), (.0012, r + .0016), (.0002, r + .0004), (-.0060, r - .0004)], 56, cap1=False)
    plyta(None, "KP_rail", m, [(.0405 * math.sin(-t), .0405 * math.cos(t)) for t in np.linspace(0, 2 * math.pi, 41)[:-1]], -.0085, -.0060, faz=.0006)
    for a in (45, 135, 225, 315): A.wkret(m, *A.kier(a, .0335), .0020, "AP_ciemnystal", -.0002)
    # wspornik: blacha od obejmy zegara do wieka skrzynki
    plyta(None, "KP_rail", m, [(-.017, -.060), (.017, -.060), (.024, -.030), (-.024, -.030)], -.0085, -.0060, faz=.0006)
    for a in (-1, 1): sruba_wieka(m, a * .0105, -.0530, .0030, -.0060)
    d = A.ark("T", .058, .058, 16000, at=A.TAR, bg=(17, 17, 16, 255)); kat = lambda p: -KAT_SKALI / 2 + KAT_SKALI * p / PSI_SKALA
    d.luk(0, 0, .0262, kat(960), kat(1000), .0022, (54, 128, 62, 255))
    for p in range(0, PSI_SKALA + 1, 50):
        k = 2 if p % 500 == 0 else 1 if p % 100 == 0 else 0; d.tik(0, 0, (.0236, .0216, .0200)[k], .0272, kat(p), (.0004, .0007, .0013)[k], LITERY)
        if k == 2: d.nak(0, 0, .0140, kat(p), str(p // 100), 6.6, LITERY, .0011)
    d.txt(0, -.0070, "HYD", 2.6, LITERY); d.txt(0, -.0212, "PSI x 100", 2.4, LITERY)
    KART.append(("WZ_TARCZA", "T", m @ T(-.0050, 0, 0), .058, .058, r))
    toc(None, "AP_szklo", m, [(-.0006, r + .0006), (-.0006, 0)], 40)
    p = "PIV_WZ_X_CISN"; h = m @ T(-.0034, 0, 0); PIVY[p] = h; A.igla(p, h, 0, .0236, .30, .0015, .0005, "AP_igla"); toc(p, "KP_bakelite", h, [(0, .0036), (.0014, .0034), (.0019, .0024)], 20)
    e = m @ T(-.046, 0, 0); toc(None, "KP_steel", e @ Matrix.Rotation(math.pi, 4, 'Z'), [(0, .0085), (.009, .0085)], 6)
    rurka(None, "KP_alloy", [m @ Vector(q) for q in ((-.050, 0, 0), (-.066, 0, 0), (-.078, .010, -.012), (-.082, .018, -.045), (-.082, .020, -.110))], .0034, 10, 8)


def osprzet():
    """belka łącząca skrzynki i przewody idące ku górze za szybą; punkty w układzie nachylonym jak płyty (40°)"""
    c, s = math.cos(math.radians(40)), math.sin(math.radians(40)); O = rama(0, 0, 0)
    W = lambda x, y, z: O @ Vector((z * c + y * s, x, y * c - z * s))   # układ wieżyczki (w prawo, w górę, do strzelca) → płyty
    ob = [(-.150, -.026), (.150, -.026), (.150, .010), (-.150, .010)]; k = [[(q + .0085 * math.cos(t), -.008 + .0085 * math.sin(t)) for t in np.linspace(0, 2 * math.pi, 25)[:-1]] for q in (-.022, .022)]
    plyta(None, "KP_rail", O, ob, -.0490, -.0465, k, faz=.0005)
    for v in (.0098, -.0258): box(None, "KP_rail", O, (-.0420, 0, v), (.0140, .300, .0024), .0008)
    for q in (-.022, .022): toc(None, "KP_flange", O @ T(-.0465, q, -.008), [(0, .0112), (.0016, .0100), (.0016, .0084), (-.003, .0084)], 24, cap1=False)
    for u in np.arange(-.036, .037, .012): toc(None, "KP_rivet", O @ T(-.0465, u, .0045), [(-.0004, .0026), (.0010, .0020), (.0015, 0)], 8)
    for u0, zn, dx in ((-ROZSTAW - .034, -1, -.004), (-ROZSTAW + .020, -1, .010), (ROZSTAW - .040, 1, -.010)):
        a = O @ Vector((-.034, u0, SH / 2)); q = O.inverted() @ a; b = Vector((q.x - .001, q.y, q.z + .024)); y = b.x * s + b.z * c; z = b.x * c - b.z * s
        pancerz([a, O @ b, W(u0 + dx * .5, y + .045, z - .032), W(u0 + dx, y + .105, z - .050), W(u0 + dx, y + .190, z - .052)])


def nabij(M, p, n, u, v, nach, pion, pocisk):
    """łuska .50 (99 mm) wzdłuż osi km, dnem do strzelca; nach = odchylenie od płyty, pion = w górę [°]"""
    h = M @ T(n, u, v); PIVY[p] = h
    q = h @ Matrix.Rotation(math.radians(90 if nach >= 0 else -90), 4, 'Z') @ Matrix.Rotation(math.radians(-abs(nach) if nach >= 0 else abs(nach)), 4, 'Z') @ Matrix.Rotation(math.radians(-pion), 4, 'Y')
    toc(p, "WZ_mosiadz", q, [(-.0480, .0060), (-.0478, .0096), (-.0465, .0101), (-.0448, .0101), (-.0440, .0088), (-.0425, .0088), (-.0412, .0101), (.0270, .0094), (.0350, .0070), (.0500, .0069)] + ([] if pocisk else [(.0500, .0062), (.0400, .0060)]), 24, cap0=True, cap1=False)
    toc(p, "WZ_splonka", q @ Matrix.Rotation(math.pi, 4, 'Z'), [(.0479, .0034), (.0483, .0030)], 16)
    if pocisk: toc(p, "WZ_pocisk", q, [(.0500, .0065), (.0580, .0063), (.0720, .0046), (.0820, .0022), (.0860, .0004)], 20)


def komora(M, znak, strona, podpis):
    """okno w ścianie komory zamkowej: ramka na wkrętach, w środku zamek, wlot lufy i utkwiony nabój. znak = w którą stronę płyty jest przód km"""
    W, H, ow, oh, ov = .150, .090, .114, .044, .010
    okno = pros(ow, oh, .006, 5, 0, ov)
    plyta(None, "KP_gun", M, pros(W, H, .006, 5), -.0034, 0, [okno], faz=.0008)
    plyta(None, "KP_satin", M, pros(ow + .010, oh + .010, .009, 6, 0, ov), 0, .0022, [okno], faz=.0008)
    for a in (-1, 0, 1):
        for b in (-1, 1): sruba_wieka(M, a * (W / 2 - .0075), b * (H / 2 - .0065) if a else b * (H / 2 - .0050), .0030)
    for b in (-1, 1): box(None, "KP_gun", M, (-.0205, 0, b * (H / 2 - .003)), (.0345, W - .004, .005), .0010)
    box(None, "KP_gun", M, (-.0205, znak * (W / 2 - .004), 0), (.0345, .005, H - .006), .0010)
    plyta(None, "KP_black", M, pros(W - .004, H - .004), -.0390, -.0375)
    for v in (ov - oh / 2 - .0045, ov + oh / 2 + .0045): box(None, "KP_steel", M, (-.0200, 0, v), (.0300, W - .012, .0050), .0010)      # prowadnice zamka
    # tylna osłona: zamek cofa się do niej; żebra, wkręty i nakrętka przewodu siłownika
    t0 = -znak * (W / 2 + .0480); box(None, "KP_gun", M, (-.0195, t0, 0), (.0370, .0980, H - .004), .0045, 4)
    for v in (-.018, 0, .018): box(None, "KP_gun", M, (-.0005, t0, v), (.0030, .066, .0060), .0012, 3)
    for a in (-1, 1):
        for b in (-1, 1): sruba_wieka(M, t0 + a * .0410, b * .0350, .0026, -.0010)
    q = M @ T(-.0195, t0 - znak * .0490, -.012) @ Matrix.Rotation(math.radians(-90 * znak), 4, 'Z'); toc(None, "KP_steel", q, [(-.001, .0098), (.0080, .0098), (.0090, .0085)], 6)
    rurka(None, "KP_alloy", [q @ Vector(z) for z in ((.006, 0, 0), (.020, 0, 0), (.034, 0, -.010), (.038, 0, -.034), (.030, 0, -.075))], .0040, 10, 8)
    u = znak * .0520                                                    # przedłużka lufy z wlotem komory
    box(None, "KP_steel", M, (-.0195, u + znak * .008, ov), (.0290, .016, oh + .004), .0015)
    q = M @ T(-.0185, u - znak * .0001, ov) @ Matrix.Rotation(math.radians(-90 * znak), 4, 'Z')
    toc(None, "KP_satin", q, [(-.0010, .0175), (.0016, .0170), (.0022, .0150), (.0006, .0118)], 32, cap1=False); toc(None, "KP_black", q, [(.0005, .0118), (.0006, 0)], 28)
    p = f"PIV_WZ_X_ZAMEK_{strona}"; h = M @ T(-.0185, 0, ov); PIVY[p] = h; f = znak
    box(p, "KP_satin", h, (0, f * .0020, 0), (.0260, .092, .0375), .0022, 3)
    box(p, "KP_steel", h, (.0135, f * .0060, .0100), (.0030, .074, .0070), .0008); box(p, "KP_ox", h, (.0131, f * .0020, -.0065), (.0010, .084, .0050), .0003)
    box(p, "KP_steel", h, (.0142, f * .0360, .0030), (.0042, .022, .0100), .0012)                                                    # wyciąg
    m = h @ T(.0128, -f * .0260, -.0010); toc(p, "KP_steel", m, [(0, .0092), (.0028, .0088), (.0036, .0074)], 24); toc(p, "KP_ox", m, [(.0036, .0042), (.0038, 0)], 16)   # czop, za który ciągnie siłownik
    nabij(M, f"PIV_WZ_X_LUSKA_{strona}", -.0040, f * .0060, ov - .001, 24 * f, 0, False)
    nabij(M, f"PIV_WZ_X_NIEW_{strona}", -.0130, f * .0060, ov + .001, 7 * f, 9, True)
    t = A.ark("GUN" + strona, .070, .012, PPM, bg=(14, 14, 14, 255)); t.prost(-.0338, -.0049, .0338, .0049, outline=LITERY, grub=.0003); t.txt(0, 0, podpis, 4.2, LITERY, szer=.95, grub=.0008)
    plyta(None, "KP_ox", M, pros(.072, .014, .0015, 3, 0, -.0285), 0, .0010, faz=.0003); KART.append(("WZ_NAPISY", "GUN" + strona, M @ T(.00125, 0, -.0285), .070, .012, 0))


def zawor(M):
    """zawór napinania km: odlew na wsporniku, tarcza SAFE / FIRE, obrotowy kołnierz ze wskazówką i wciskana gałka, trzy rurki"""
    box(None, "KP_cast", M, (-.0230, 0, 0), (.0420, .066, .060), .0060, 4)
    toc(None, "KP_cast", M @ T(-.0440, 0, 0) @ Matrix.Rotation(math.pi, 4, 'Z'), [(0, .0230), (.0120, .0220), (.0140, .0200)], 32)
    plyta(None, "KP_rail", M, pros(.100, .100, .010, 6), -.0024, 0, faz=.0007); plyta(None, "AP_kreda", M, pros(.092, .092, .007, 5), 0, .0014, faz=.0006)
    for a in (-1, 1):
        for b in (-1, 1): sruba_wieka(M, a * .0385, b * .0385, .0028, .0014)
    s = A.ark("ZAWOR", .091, .091, PPM); c = -.004
    napis(s, 0, .0385, "GUN CHARGER", 4.0, .90); s.luk(0, c, .0262, -50, 50, .0007, LITERY)
    for k in (-50, 50): s.tik(0, c, .0245, .0288, k, .0012, LITERY)
    napis(s, -.0315, c + .0215, "SAFE", 4.6, .86); napis(s, .0315, c + .0215, "FIRE", 4.6, .86); napis(s, 0, -.0340, "TURN, THEN PUSH", 3.3, .86)
    KART.append(("WZ_NAPISY", "ZAWOR", M @ T(.00165, 0, 0), .091, .091, 0))
    m = M @ T(.0014, 0, c); toc(None, "KP_satin", m, [(0, .0212), (.0018, .0212), (.0026, .0204)], 40); toc(None, "KP_gun", m, [(.0026, .0135), (.0060, .0132)], 32)
    p = "PIV_WZ_X_ZAWOR"; h = m @ T(.0060, 0, 0); PIVY[p] = h
    toc(p, "KP_alloy", h, [(-.0010, .0180), (.0062, .0180), (.0072, .0170), (.0072, .0105)], 40, cap1=False, fl=lambda i: 1 if i % 2 else .965)
    plyta(p, "KP_red", h, [(-.0058, .0150), (.0058, .0150), (.0040, .0268), (0, .0300), (-.0040, .0268)], .0006, .0066, faz=.0012)
    p = "PIV_WZ_X_NAPNIJ"; h = m @ T(.0120, 0, 0); PIVY[p] = h
    toc(p, "KP_steel", h, [(-.0100, .0062), (.0130, .0062)], 24); toc(p, "KP_bakelite", h, [(.0110, .0075), (.0125, .0125), (.0150, .0158), (.0190, .0168), (.0230, .0160), (.0262, .0125), (.0276, .0070), (.0279, 0)], 40)
    for u, r in ((-.020, .0042), (0, .0034), (.020, .0042)):            # przewody ciśnieniowe do obu km i zasilanie
        a = M @ T(-.0240, u, -.0300) @ Matrix.Rotation(math.radians(90), 4, 'Y'); toc(None, "KP_steel", a, [(-.0010, r * 2.1), (.0085, r * 2.1), (.0095, r * 1.8)], 6); toc(None, "KP_satin", a, [(.0095, r * 1.5), (.0150, r * 1.35)], 18)
        rurka(None, "KP_alloy", [M @ Vector(z) for z in ((-.024, u, -.040), (-.024, u, -.070), (-.034, u * 1.15, -.100), (-.070, u * 1.3, -.128), (-.120, u * 1.3, -.140))], r, 10, 8)
    for z in (-.052,): box(None, "KP_rail", M, (-.0240, 0, z - .012), (.0130, .066, .0060), .0010)


# ================================================================ składanie
def karty():
    for mat, ar, M, w, h, r in KART:
        at = A.NADR if mat == "WZ_NAPISY" else A.TAR; u0, v0, u1, v1, *_ = at.uv[ar]
        pk = [(r * math.sin(t), r * math.cos(t)) for t in np.linspace(0, 2 * math.pi, 49)[:-1]] if r else [(-w / 2, h / 2), (w / 2, h / 2), (w / 2, -h / 2), (-w / 2, -h / 2)]
        q = [M @ Vector((0, *p)) for p in pk]; n = M.to_3x3() @ Vector((1, 0, 0)); P = np.array([(p.x, p.z, -p.y) for p in q]); N = np.tile((n.x, n.z, -n.y), (len(P), 1))
        U = np.array([(u0 + (u1 - u0) * (.5 + a / w), 1 - (v0 + (v1 - v0) * (.5 + b / h))) for a, b in pk]); I = np.array([(0, i + 1, i) for i in range(1, len(P) - 1)])
        e = np.cross(P[I[0, 1]] - P[I[0, 0]], P[I[0, 2]] - P[I[0, 0]]); yield mat, P, I if e @ N[0] > 0 else I[:, ::-1], {"N": N, "UV": U}


def modul(nazwa, fn):
    A.BUF.clear(); KART.clear(); PIVY.clear(); fn(); kl = {k: np.array([(M.translation.x, M.translation.z, -M.translation.y)])[0] for k, M in PIVY.items()}
    return nazwa, [[p, m, P, I, o] for p, m, P, I, o in R.z_buforow()], kl, list(KART)


PIVY = {}
CHOWANE = ("PIV_WZ_X_ZAMEK_", "PIV_WZ_X_LUSKA_", "PIV_WZ_X_NIEW_")    # ruszają się w komorze: nie zacieniają i nie są zacieniane


def main(assets, podglad=None):
    mod = [modul("PLYTA_L", lambda: lewa(rama(0, 0, -ROZSTAW))), modul("PLYTA_P", lambda: prawa(rama(0, 0, ROZSTAW))), modul("ZEGAR", lambda: zegar(rama(0, 0, ROZSTAW) @ T(-.004, .066, .107))), modul("OSPRZET", osprzet),
           modul("KOMORA_L", lambda: komora(rama(0, 0, -.8), 1, "L", "LEFT GUN")), modul("KOMORA_P", lambda: komora(rama(0, 0, .8), -1, "P", "RIGHT GUN")), modul("ZAWOR_KM", lambda: zawor(rama(0, 0, 1.4)))]
    A.NADR.uloz(); A.TAR.uloz(); print("atlas:", round(A.NADR.uzyte, 2))
    for q in mod:
        KART[:] = q[3]; q[1].extend([None, m, P, I, o] for m, P, I, o in karty())
    wsz = [c for q in mod for c in q[1]]; pr = R.Promienie(np.concatenate([c[2][c[3]] for c in wsz if c[1] not in ("RADIO_szklo", "WZ_NAPISY") and not (c[0] or "").startswith(CHOWANE)]))
    galki = [(k + 0, .012) for q in mod for n, k in q[2].items() if n not in ("SZKLO_WZ", "PIV_WZ_X_CISN") and not n.startswith(CHOWANE)]; sruby = []
    for c in wsz:
        if c[1] in ("RADIO_stal", "RADIO_ciemnystal") and c[0] is None:
            k = R.czesci_spojne(c[2], c[3])
            for j in np.unique(k): t = c[2][c[3][k == j]].reshape(-1, 3); sruby.append(np.array([t[:, 0].max(), *((t.max(0) + t.min(0)) / 2)[1:]]))
    cz = lambda m: [c[2:5] for c in wsz if c[1] == m]
    nap, orm = R.brud_napisow(A.NADR.im, cz("WZ_NAPISY"), pr, galki, sruby); tar = R.cien_tarcz(A.TAR.im, cz("WZ_TARCZA"), pr)
    if podglad: Image.fromarray(nap).save(podglad)

    w = Pisarz(); mats = []; nr = {}; im = []; meshes = []; nodes = []; kok = {m["name"]: m["pbrMetallicRoughness"] for m in Glb(f"{assets}/kokpit/KOKPIT_1_0.glb").g["materials"]}

    def tekstura(nz, o, png):
        b = io.BytesIO(); o.save(b, "PNG") if png else o.convert("RGB").save(b, "JPEG", quality=92, subsampling=0); im.append({"name": nz, "mimeType": "image/png" if png else "image/jpeg", "bufferView": w.bajty(b.getvalue())}); return {"index": len(im) - 1}

    def material(f):
        if f in nr: return nr[f]
        m = {"name": f, "pbrMetallicRoughness": {}}; q = m["pbrMetallicRoughness"]
        if f in R.KOLORY: c, me, r = R.KOLORY[f]; q.update(baseColorFactor=c, metallicFactor=me, roughnessFactor=r)
        elif f in kok: q.update({k: kok[f][k] for k in ("baseColorFactor", "metallicFactor", "roughnessFactor") if k in kok[f]})
        elif f in METALE: c, me, r = METALE[f]; q.update(baseColorFactor=c, metallicFactor=me, roughnessFactor=r)
        elif f == "RADIO_kreda": q.update(baseColorFactor=[.008, .008, .008, 1], metallicFactor=0, roughnessFactor=.6)
        elif f == "WZ_NAPISY": q.update(baseColorTexture=tekstura(f, Image.fromarray(nap), True), metallicRoughnessTexture=tekstura(f + "_ORM", Image.fromarray(orm), False)); m["alphaMode"] = "BLEND"
        elif f == "WZ_TARCZA": q.update(baseColorTexture=tekstura(f, tar, False), metallicFactor=0, roughnessFactor=.5)
        elif f == "WZ_lampka": q.update(baseColorFactor=[.16, .006, .003, 1], metallicFactor=0, roughnessFactor=.12)
        elif f == "WZ_Szklo": q.update(baseColorFactor=[.05, .06, .06, .06], metallicFactor=0, roughnessFactor=.08); m["alphaMode"] = "BLEND"
        elif f == "RADIO_igla": q.update(baseColorFactor=[.80, .77, .66, 1], metallicFactor=0, roughnessFactor=.55)
        else: raise SystemExit("nieznany materiał " + f)
        nr[f] = len(mats); mats.append(m); return nr[f]

    obr = lambda v: np.c_[v[:, 2], v[:, 1], -v[:, 0]]                  # płyta zwrócona w −x → normalna +z

    METALE = {"WZ_mosiadz": ([.44, .27, .075, 1], .85, .30), "WZ_splonka": ([.30, .15, .06, 1], .8, .4), "WZ_pocisk": ([.31, .12, .045, 1], .8, .36)}

    def siatka(nz, czesci, t0):
        gr = {}
        for m, P, I, o in czesci:
            f = FARBY.get(m, m); tekst = f in ("WZ_NAPISY", "WZ_TARCZA")
            if not tekst: P, I, o = R.zageszcz(P, I, {"N": o["N"]}, .014 if nz.startswith("KOMORA") else .020)
            if tekst or f in ("WZ_Szklo", "WZ_lampka", *METALE): c = np.ones(len(P))
            else:
                c = np.full(len(P), .9) if nz.startswith(CHOWANE) else .24 + .76 * np.clip(pr.zacienienie(P, o["N"], 64, .10) * 1.06, 0, 1) ** 1.3
                if f.startswith("KP_") or f == "RADIO_kreda": c *= .74 + .26 * R.krawedzie(P, I, o["N"])
            if not tekst:
                a = np.abs(o["N"]).argmax(1); k = R.KREPA
                o["UV"] = uv_farby(P) if f.startswith("KP_") else np.where((a == 0)[:, None], P[:, [2, 1]], np.where((a == 1)[:, None], P[:, [0, 2]], P[:, [0, 1]])) / k
            o["C"] = np.c_[np.repeat(np.rint(np.clip(c, 0, 1) * 255)[:, None], 3, 1), np.full(len(P), 255)].astype(np.uint8); gr.setdefault(f, []).append((P - t0, I, o))
        pp = []
        for f, q in sorted(gr.items()):
            b = np.cumsum([0] + [len(c[0]) for c in q]); P = np.concatenate([c[0] for c in q]); I = np.concatenate([c[1] + k for c, k in zip(q, b)]); at = {k: np.concatenate([c[2][k] for c in q]) for k in ("N", "UV", "C")}
            P, I, at = zwin(P, I, at); a = {"POSITION": w.tab(obr(P).astype(np.float32), "VEC3"), "NORMAL": w.tab(obr(at["N"]).astype(np.float32), "VEC3"), "TEXCOORD_0": w.tab(at["UV"].astype(np.float32), "VEC2"), "COLOR_0": w.tab(at["C"], "VEC4", norm=True)}
            I = I.astype(np.uint32).ravel(); pp.append({"attributes": a, "indices": w.tab(I if len(P) > 65535 else I.astype(np.uint16), "SCALAR", 34963), "material": material(f)})
        meshes.append({"name": nz, "primitives": pp}); return len(meshes) - 1

    def wezel(nz, mesh=None, t=None, dz=None):
        n = {"name": nz}
        if t is not None: n["translation"] = [float(q) for q in obr(np.array([t]))[0]]
        if mesh is not None: n["mesh"] = mesh
        if dz: n["children"] = dz
        nodes.append(n); return len(nodes) - 1
    kor = []
    for (nz, cz_, piv, _), x in zip(mod, (-ROZSTAW, ROZSTAW, ROZSTAW, 0, -.8, .8, 1.4)):
        t0 = np.array([0, 0, x]); dz = [wezel(nz + "_BAZA", siatka(nz + "_BAZA", [c[1:] for c in cz_ if c[0] is None], t0))]
        for p, k in piv.items(): dz.append(wezel(p, siatka(p, [c[1:] for c in cz_ if c[0] == p], k), k - t0))
        kor.append(wezel(nz, None, None, dz))
    nodes.append({"name": "PLYTY_WIEZ", "children": kor}); plik = f"{assets}/stanowiska/PLYTY_WIEZ.glb"
    w.zapisz({"asset": {"version": "2.0", "generator": "wiezyczki_plyty.py"}, "scene": 0, "scenes": [{"nodes": [len(nodes) - 1]}], "nodes": nodes, "meshes": meshes, "materials": mats, "images": im,
              "samplers": [{"magFilter": 9729, "minFilter": 9987}], "textures": [{"source": i, "sampler": 0} for i in range(len(im))]}, plik)
    pp = [p for m in meshes for p in m["primitives"]]; print(plik, f"{os.path.getsize(plik) / 1e6:.2f} MB, powierzchni {len(pp)}, trójkątów {sum(w.ac[p['indices']]['count'] // 3 for p in pp)}")


if __name__ == "__main__":
    main(*_arg)
