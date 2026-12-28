#!/usr/bin/env python3
"""Tablica zegarów mechanika PBM-3D (AN 01-35EE-1, rys. 16) z modelu GPT PBM3D_ZEGARY_MECH.glb.

    python3 tablica_zeg3d.py PBM3D_ZEGARY_MECH.glb ../../game/assets

1. Ze STATION_FE.glb wycina starą tablicę (układ PBM-5, węzły PIV_FE_INST_*) z daszkiem i świetlówką C, na których miejscu stoi garb,
   oraz gałkę C skrzynki PANEL LIGHTS (garb ją zasłania). Drugi przebieg niczego już nie wycina.
2. Zapisuje assets/stanowiska/TABLICA_ZEG3D.glb. Względem pliku GPT:
   - układ samolotu; osie ruchomych części jak w reszcie stanowiska: lokalne X w lewo patrzącego, Y w górę, Z w głąb tablicy;
   - tarcze z podziałkami. Zakresy i kąty = SkaleZeg w KokpitMechanik.cs, zmieniać razem;
   - głowice: dwie osie po bokach tarczy i łuki zwrócone do środka, obrotomierze: druga, krótka wskazówka tysięcy (obie rzeczy widać na rys. 16);
   - dwa pokrętła PANEL LIGHT w kształcie płetwy (między 3 i 19 oraz nr 26) z tabliczkami; u GPT pusta płytka i przełącznik z gałką;
   - znika falista „obudowa” lampek 11 i długa listwa nad nimi: to klamra i kreska odnośnika z rysunku instrukcji, nie części tablicy;
     lampki i próbnik schodzą na blachę, nad lampkami stoi tabliczka z nazwami zbiorników;
   - dźwigienki w modelu stoją prosto, wychyla je gra;
   - bez map farby: materiały KP_* daje Kokpit.FarbyKokpitu.
Po mechanik_gpt.py i tablica_el3d.py trzeba puścić ten skrypt jeszcze raz.
Układ rysunku: mm, x w prawo, y w górę od środka korpusu, z od lica do mechanika (jak w pliku GPT); lico na z = −2.
"""
import io, math, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont
from kokpit_1_0 import Glb, Pisarz, czesci_spojne
from tablica_el3d import uv_farby, wytnij

KAT = math.radians(30)
OS = np.array([[-math.cos(KAT), 0, -math.sin(KAT)], [0, 1.0, 0], [math.sin(KAT), 0, -math.cos(KAT)]])   # x, y, z rysunku w układzie samolotu
SRODEK = np.array([.135, 3.35, 6.8537]); LICO = -2.0
LOK = OS * [[-1], [1], [-1]]                                       # wiersze = osie lokalne ruchomych części
KWAT = [0.0, math.sin(-KAT / 2), 0.0, math.cos(-KAT / 2)]
FONT = "/usr/share/fonts/truetype/dejavu/DejaVuSansCondensed-Bold.ttf"
KREM, TLO = (232, 226, 203), (14, 16, 15)
def swiat(p): return SRODEK + np.asarray(p, float) @ OS * .001


# ------------------------------------------------------------------ tarcze
BOK, S = 512, 3

class Tarcza:
    """Kwadrat o boku średnicy tarczy; promienie w mm, kąty od godz. 12 zgodnie z zegarem."""
    def __init__(s, r): s.r = r; s.k = BOK * S / (2 * r); s.im = Image.new("RGB", (BOK * S, BOK * S), TLO); s.d = ImageDraw.Draw(s.im)
    def p(s, a, r, o=(0, 0)): a = math.radians(a); return (s.r + o[0] + r * math.sin(a)) * s.k, (s.r - o[1] - r * math.cos(a)) * s.k
    def kres(s, a, r0, r1, g, o=(0, 0)): s.d.line([s.p(a, r0, o), s.p(a, r1, o)], fill=KREM, width=round(g * s.k))
    def txt(s, x, y, t, h, o=(0, 0)): s.d.text(((s.r + o[0] + x) * s.k, (s.r - o[1] - y) * s.k), t, fill=KREM, font=ImageFont.truetype(FONT, round(h * 1.37 * s.k)), anchor="mm")   # h = wysokość dużej litery
    def nak(s, a, r, t, h, o=(0, 0)): a = math.radians(a); s.txt(r * math.sin(a), r * math.cos(a), str(t), h, o)
    def luk(s, a0, a1, r, g, o=(0, 0)): q = [s.p(a, r, o) for a in np.linspace(a0, a1, 60)]; s.d.line(q, fill=KREM, width=round(g * s.k), joint="curve")
    def skala(s, v0, v1, k0, k1, cyfry, drobne, r, rc, h, napis=str, o=(0, 0), dl=(.13, .07)):
        kat = lambda v: k0 + (k1 - k0) * (v - v0) / (v1 - v0)
        for i in range(round((v1 - v0) / drobne) + 1): s.kres(kat(v0 + i * drobne), r - dl[1] * s.r, r, .012 * s.r, o)
        for v in cyfry: s.kres(kat(v), r - dl[0] * s.r, r, .026 * s.r, o); s.nak(kat(v), rc, napis(v), h, o)
    def gotowe(s): return s.im.resize((BOK, BOK), Image.LANCZOS)


# klucz: zakres, kąty (= SkaleZeg w KokpitMechanik.cs), liczby, drobna kreska, nazwa, jednostka, dwie wskazówki, dzielnik liczb
OKRAGLE = {
    "03": (10, 75, -135, 135, range(10, 71, 10), 2.5, "MANIFOLD", "IN. HG", True, 1), "19": (0, 25, -135, 135, range(0, 26, 5), 1, "FUEL PRESS", "PSI", True, 1),
    "22": (0, 200, -160, 160, range(0, 201, 20), 10, "OIL PRESS", "PSI", True, 1), "06": (0, 300, -135, 135, range(0, 301, 50), 10, "B.M.E.P.", "PSI", True, 1),
    "23": (0, 2000, -135, 135, range(0, 2001, 500), 100, "FUEL FLOW", "100 LB/HR", True, 100), "08": (0, 80, -135, 135, range(0, 81, 20), 4, "OIL QTY", "GAL", False, 1),
    "25": (0, 20, -135, 135, range(0, 21, 5), 1, "DE-ICER", "PSI", False, 1), "27": (0, 100, -135, 135, range(0, 101, 20), 5, "OIL", "PSI", False, 1)}
LUKOWE = {
    "05": (0, 120, -60, 60, (0, 40, 80, 120), 10, "OIL", "°C"), "20": (0, 120, -60, 60, (0, 40, 80, 120), 10, "OIL", "°C"), "15": (0, 120, -60, 60, (0, 40, 80, 120), 10, "OIL", "°C"),
    "13": (-50, 50, -60, 60, (-50, 0, 50), 10, "AIR", "°C"), "28": (0, 300, -60, 60, (0, 100, 200, 300), 25, "CYL. HEAD", "°C"), "24": (0, 600, -70, 70, (0, 200, 400, 600), 50, "FUEL", "GAL")}
OS_GLOWIC, LUK_GLOWIC = 13.0, 11.3     # [mm] osie wskazówek ± od środka tarczy, promień łuku


def tarcza(klucz, r):
    t = Tarcza(r)
    if klucz.startswith("01"):
        for zn, lit in ((-1, "L"), (1, "R")):
            o = (zn * OS_GLOWIC, 0); k0, k1 = -zn * 140, -zn * 40
            t.luk(k0, k1, LUK_GLOWIC, .22, o); t.skala(0, 350, k0, k1, (0, 100, 200, 300), 50, LUK_GLOWIC, 7.7, 1.75, o=o, dl=(.085, .05)); t.txt(-zn * -1.5, 14.6, lit, 2.4, o)
        t.txt(0, 17.2, "CYL. HEAD", 1.8); t.txt(0, -17.2, "°C", 2.0)
    elif klucz in ("02", "17"):   # pełny obrót długiej wskazówki = 1000 obr/min, krótka pokazuje tysiące
        for i in range(50): t.kres(i * 7.2, .81 * r, .88 * r, .014 * r)
        for i in range(10): t.kres(i * 36, .76 * r, .88 * r, .03 * r); t.nak(i * 36, .63 * r, i, .17 * r)
        t.txt(0, .33 * r, "RPM", .10 * r); t.txt(0, -.30 * r, "LONG 100", .065 * r); t.txt(0, -.41 * r, "SHORT 1000", .065 * r)
    elif klucz == "18":
        t.luk(-75, -15, .72 * r, .5); t.luk(15, 75, .72 * r, .5); t.kres(0, .62 * r, .86 * r, .8)
        for a, zn in ((-75, 1), (75, -1)): t.d.polygon([t.p(a + zn * -9, .72 * r), t.p(a + zn * 5, .84 * r), t.p(a + zn * 5, .60 * r)], fill=KREM)
        t.txt(-.40 * r, .28 * r, "SLOW", .125 * r); t.txt(.40 * r, .28 * r, "FAST", .125 * r); t.txt(0, -.38 * r, "LEFT", .12 * r); t.txt(0, -.56 * r, "ENGINE", .12 * r)
    elif klucz == "09":
        for m in range(60): t.kres(m * 6, .86 * r, .92 * r, .014 * r)
        for h in range(1, 13): t.kres(h * 30, .80 * r, .92 * r, .03 * r); t.nak(h * 30, .66 * r, h, .15 * r)
        t.txt(0, .30 * r, "8 DAYS", .08 * r)
    elif klucz in OKRAGLE:
        v0, v1, k0, k1, cyfry, drobne, nazwa, jedn, lr, dz = OKRAGLE[klucz]
        t.skala(v0, v1, k0, k1, cyfry, drobne, .86 * r, .60 * r, (.12 if klucz == "22" else .155) * r, lambda v: str(v // dz))
        t.txt(0, .29 * r, nazwa, .085 * r); t.txt(0, -.34 * r, jedn, .085 * r)
        if lr and klucz != "22": t.txt(0, -.60 * r, "L  R", .11 * r)
    else:
        v0, v1, k0, k1, cyfry, drobne, nazwa, jedn = LUKOWE[klucz]
        t.luk(k0, k1, .84 * r, .015 * r); t.skala(v0, v1, k0, k1, cyfry, drobne, .84 * r, .57 * r, .13 * r)
        t.txt(0, -.38 * r, nazwa, .13 * r); t.txt(0, -.64 * r, jedn, .14 * r)
    return t.gotowe()


# ------------------------------------------------------------------ bryły
class Czesci:
    """Trójkąty w układzie rysunku, zbierane w pary (węzeł, materiał)."""
    def __init__(s): s.t = {}
    def dodaj(s, wezel, mat, P, Nn, I, uv=None):
        P = np.asarray(P, float); Nn = np.asarray(Nn, float); Nn = Nn / np.linalg.norm(Nn, axis=1, keepdims=True); I = np.asarray(I).reshape(-1, 3).astype(int)
        pole = np.cross(P[I[:, 1]] - P[I[:, 0]], P[I[:, 2]] - P[I[:, 0]]); ok = np.linalg.norm(pole, axis=1) > 1e-9; I, pole = I[ok], pole[ok]
        zle = (pole * Nn[I].mean(1)).sum(1) < 0; I[zle] = I[zle][:, ::-1]
        s.t.setdefault((wezel, mat), []).append((P, Nn, I, uv))
    def obrot(s, wezel, mat, x, y, profil, k=20, a0=0.0, a1=2 * math.pi):
        """Bryła obrotowa o osi z; profil [(z, r), …]."""
        a = np.linspace(a0, a1, k + 1); kier = np.c_[np.cos(a), np.sin(a), 0 * a]; j = np.arange(k); p = np.array(profil, float)
        for (z0, r0), (z1, r1) in zip(p, p[1:]):
            s.dodaj(wezel, mat, np.vstack([kier * r0 + [x, y, z0], kier * r1 + [x, y, z1]]), np.vstack([kier * (z1 - z0) + [0, 0, r0 - r1]] * 2), np.c_[j, j + 1, j + k + 2, j, j + k + 2, j + k + 1])
    def plyta(s, wezel, mat, x, y, w, h, z0, z1, faza=.4, rog=1.0, k=4):
        a = np.concatenate([np.linspace(q, q + math.pi / 2, k + 1) for q in np.arange(4) * math.pi / 2]); c = np.repeat([[1, 1], [-1, 1], [-1, -1], [1, -1]], k + 1, axis=0); kier = np.c_[np.cos(a), np.sin(a)]; n = len(a); j = np.arange(n); jj = (j + 1) % n
        def obrys(r, z): return np.c_[c * [w / 2 - rog, h / 2 - rog] + kier * r + [x, y], np.full(n, z)]
        A, B, C = obrys(rog, z0), obrys(rog, z1 - faza), obrys(rog - faza, z1); bok = np.c_[kier, 0 * a]
        for P, Q, nz in ((A, B, 0), (B, C, 1)): s.dodaj(wezel, mat, np.vstack([P, Q]), np.vstack([bok + [0, 0, nz]] * 2), np.c_[j, jj, jj + n, j, jj + n, j + n])
        s.dodaj(wezel, mat, np.vstack([C, [[x, y, z1]]]), np.tile([0, 0, 1.0], (n + 1, 1)), np.c_[j, jj, np.full(n, n)])
    def sruba(s, x, y, z, r):
        s.obrot("ZEG3D_DETAL", "KP_steel", x, y, [(z, r), (z + r * .3, r), (z + r * .45, r * .7), (z + r * .45, 0)], 12); a = (x * 47 + y * 31) % math.pi; u = np.array([math.cos(a), math.sin(a)]) * r * .75; v = np.array([-u[1], u[0]]) * .16
        s.dodaj("ZEG3D_DETAL", "KP_bakelite", [[x + d[0], y + d[1], z + r * .5] for d in (-u - v, u - v, u + v, -u + v)], np.tile([0, 0, 1.0], (4, 1)), [0, 1, 2, 0, 2, 3])


def pokretlo(c, wezel, x, y):
    """PANEL LIGHT: krążek i płetwa wskaźnika; w modelu wskaźnik stoi na godz. 12."""
    c.obrot("ZEG3D_DETAL", "KP_steel", x, y, [(LICO, 7.4), (LICO + .8, 7.4), (LICO + 1.1, 7.1), (LICO + 1.1, 0)], 28)
    c.obrot(wezel, "KP_bakelite", x, y, [(-.9, 6.6), (1.6, 6.4), (2.4, 5.6), (2.4, 0)], 28)
    obrys = np.array([[0, 9.6], [-1.3, 8.0], [-2.9, 0], [-2.5, -6.4], [2.5, -6.4], [2.9, 0], [1.3, 8.0]]); n = len(obrys); g = obrys * [.72, .95]
    for i in range(n):
        q = (i + 1) % n; d = obrys[q] - obrys[i]; nn = np.array([d[1], -d[0], 1.2]) * [1 if d[1] * (obrys[i] + d / 2)[0] - d[0] * (obrys[i] + d / 2)[1] > 0 else -1] * 2 + [1]
        c.dodaj(wezel, "KP_bakelite", [[*(obrys[i] + (x, y)), 2.0], [*(obrys[q] + (x, y)), 2.0], [*(g[q] + (x, y)), 11.0], [*(g[i] + (x, y)), 11.0]], np.tile(nn, (4, 1)), [0, 1, 2, 0, 2, 3])
    c.dodaj(wezel, "KP_bakelite", np.vstack([np.c_[g + (x, y), np.full(n, 11.0)], [[x, y, 11.0]]]), np.tile([0, 0, 1.0], (n + 1, 1)), [[i, (i + 1) % n, n] for i in range(n)])
    c.dodaj(wezel, "FEG_WSKAZOWKI", [[x + a, y + b, 11.06] for a, b in ((-.45, 0), (.45, 0), (.45, 8.4), (-.45, 8.4))], np.tile([0, 0, 1.0], (4, 1)), [0, 1, 2, 0, 2, 3])


# ------------------------------------------------------------------ napisy: czworokąty z jednego atlasu
SK = 14   # px na mm

class Napisy:
    def __init__(s, c): s.c = c; s.pola = []
    def pole(s, x, y, w, h, z, rysuj, tlo=(0, 0, 0, 0)):
        k = 2; im = Image.new("RGBA", (round(w * SK * k), round(h * SK * k)), tlo); rysuj(ImageDraw.Draw(im), SK * k); s.pola.append((im.resize((round(w * SK), round(h * SK)), Image.LANCZOS), x, y, w, h, z))
    def tekst(s, x, y, w, h, z, wiersze, hl, kolor=KREM, tlo=(0, 0, 0, 0)):
        def rys(d, k):
            r = round(hl * 1.37 * k); f = lambda: ImageFont.truetype(FONT, r)
            while max(f().getlength(t) for t in wiersze) > w * k * .96: r -= 1
            for i, t in enumerate(wiersze): d.text((w * k / 2, h * k * (.5 + (i - (len(wiersze) - 1) / 2) * min(1 / len(wiersze), hl * 1.45 / h))), t, fill=(*kolor, 255), font=f(), anchor="mm")
        s.pole(x, y, w, h, z, rys, tlo)
    def zapisz(s):
        W = 2304; x = y = wys = 0; miejsca = []
        for im, *_ in sorted(s.pola, key=lambda t: -t[0].height):
            if x + im.width > W: x, y, wys = 0, y + wys + 6, 0
            miejsca.append((x, y)); x += im.width + 6; wys = max(wys, im.height)
        H = 64 * math.ceil((y + wys) / 64); atlas = Image.new("RGBA", (W, H), (*KREM, 0))
        for (im, px, py, w, h, z), (ax, ay) in zip(sorted(s.pola, key=lambda t: -t[0].height), miejsca):
            atlas.paste(im, (ax, ay)); q = np.array([[-1, 1], [1, 1], [1, -1], [-1, -1]])
            s.c.dodaj("ZEG3D_NAPISY", "FEG_ZEG3D_NAPISY", np.c_[px + q[:, 0] * w / 2, py + q[:, 1] * h / 2, np.full(4, z)], np.tile([0, 0, 1.0], (4, 1)), [0, 1, 2, 0, 2, 3],
                      np.array([[ax + .5, ay + .5], [ax + im.width - .5, ay + .5], [ax + im.width - .5, ay + im.height - .5], [ax + .5, ay + im.height - .5]]) / [W, H])
        return atlas


CIEMNA, JASNA = (20, 22, 21, 255), (0, 0, 0, 0)
ZBIORNIKI = ["L. WING", "R. WING", "HULL|FWD", "HULL|CENTER", "HULL|AFT", "BOMB BAY|L.", "BOMB BAY|R."]       # kolejność jak Kabina.ZbiornikiZegara
KAT_WYBORU = [-130, -88, -46, 46, 88, 130, 180]                                                               # = FE_PAL_ZEG w KokpitMechanik.cs


def napisy(c):
    n = Napisy(c); czarny = (24, 24, 22); zl = LICO + .56
    for x, y, w, h, t, tlo in ((-63, 315.7, 34, 7.7, "LEFT ENGINE", 0), (-1.1, 315.7, 36.5, 7.7, "RIGHT ENGINE", 0), (-72.8, 249.8, 44.9, 7.7, "MANIFOLD PRESSURE", 1), (-64.8, 173.3, 40.2, 7.7, "LEFT ENGINE|OIL TEMP.", 1),
                               (63.4, 174.2, 40.2, 7.7, "RIGHT ENGINE|OIL TEMP.", 1), (-4.2, -250.7, 37.1, 12.4, "AUXILIARY|POWER PLANT|OIL PRESS.", 1), (54.6, -257.3, 30.9, 6.2, "CYL. HEAD TEMP.", 1), (-69.2, -257.25, 30.9, 6.2, "OIL TEMP.", 1),
                               (45.3, 408.5, 102.1, 9.3, "L. ENG.     CYLINDER HEAD TEMP.     R. ENG.", 1)):
        w1 = t.split("|"); n.tekst(x, y, w - 1.6, h - 1.4, (2.6 + .56 if y > 342 else zl), w1, {1: 2.5, 2: 2.2, 3: 2.4}[len(w1)], KREM if tlo else czarny, CIEMNA if tlo else JASNA)
    # pokrętła PANEL LIGHT: nazwa nad, OFF pod, jak na rys. 16
    for x, y, w, h, t in ((-.8, 229.1, 35, 5.6, "PANEL LIGHT"), (-10.7, 193.5, 19, 5, "OFF"), (73.2, -197.4, 35, 5.6, "PANEL LIGHT"), (63.9, -233.7, 17, 5, "OFF")):
        c.plyta("ZEG3D_DETAL", "KP_satin", x, y, w, h, LICO, LICO + .5, .2, .6); n.tekst(x, y, w - 1.2, h - 1.1, zl, [t], 2.4, KREM, CIEMNA)
    # przełączniki: pionowe ON nad OFF, poziome po bokach
    for x, y in ((-93.9, 136.2), (93.3, 136.2)):
        for t, dy in (("ON", 5.9), ("OFF", -5.9)):
            for zn in ((-1,) if t == "ON" else (1,)): n.tekst(x + zn * 4.4, y + dy, 7, 2.6, LICO + 1.56, [t], 1.7, czarny)
    for x, y, a, b in ((-72.3, -108.3, "L.|ENG.", "R.|ENG."), (-69.2, -243, "OFF", "ON"), (-69.2, -313.3, "OFF", "ON")):
        for t, dx in ((a, -9.6), (b, 9.6)): n.tekst(x + dx, y + (0 if "|" in t else 3.6), 7, 6.5 if "|" in t else 3, LICO + 1.56, t.split("|"), 2.0, czarny)
    # tabliczka lampek niskiego poziomu
    x0, x1, y0, y1 = -92.6, 65.4, -169.4, -157.0; w, h = x1 - x0, y1 - y0; gr = [x0 + 26.5, *(-56.9 + 18.26 * (i + .5) for i in range(6)), x1]
    c.plyta("ZEG3D_DETAL", "KP_satin", (x0 + x1) / 2, (y0 + y1) / 2, w, h, LICO, LICO + .5, .2, .6)
    def tab(d, k):
        fw = lambda hl: ImageFont.truetype(FONT, round(hl * 1.37 * k)); X = lambda x: (x - x0 - .5) * k; H = (h - 1) * k
        for g in gr[:-1]: d.line([X(g), .6 * k, X(g), H - .6 * k], fill=KREM, width=round(.22 * k))
        for i, t in enumerate(("FUEL LOW LEVEL", "WARNING LIGHTS")): d.text((X((x0 + gr[0]) / 2), H * (.3 + .4 * i)), t, fill=KREM, font=fw(1.75), anchor="mm")
        for i, t in enumerate(ZBIORNIKI):
            q = t.split("|")
            for j, u in enumerate(q): d.text((X((gr[i] + gr[i + 1]) / 2), H * (.5 + (j - (len(q) - 1) / 2) * .36)), u, fill=KREM, font=fw(1.9), anchor="mm")
    n.pole((x0 + x1) / 2, (y0 + y1) / 2, w - 1, h - 1, zl, tab, CIEMNA)
    n.tekst(-83.1, -184.6, 9, 2.4, LICO + .06, ["TEST"], 1.7)
    # wybór zbiornika wokół gałki 24
    def wybor(d, k):
        f = ImageFont.truetype(FONT, round(1.45 * 1.37 * k)); sx, sy = 23 * k, 10.5 * k
        for a, t in zip(KAT_WYBORU, ZBIORNIKI):
            b = math.radians(a); u = np.array([math.sin(b), -math.cos(b)]); d.line([*(np.array([sx, sy]) + u * 8.6 * k), *(np.array([sx, sy]) + u * 9.9 * k)], fill=KREM, width=round(.35 * k))
            q = t.replace("BOMB BAY", "B. BAY").replace("CENTER", "CTR").split("|"); zn = 0 if a == 180 else np.sign(a); q = [" ".join(q)] if zn == 0 else q
            for j, w in enumerate(q): d.text((sx + zn * (8.3 if abs(a) == 46 else 10.6) * k + zn * .4 * k, sy + u[1] * (12.4 if zn == 0 else 9.6) * k + (j - (len(q) - 1) / 2) * 1.9 * k), w, fill=KREM, font=f, anchor="mm" if zn == 0 else "lm" if zn > 0 else "rm")
    n.pole(67, -95.1, 46, 28 - 4, 3.26, wybor)
    return n.zapisz()


# ------------------------------------------------------------------ plik GPT
def czytaj(z):
    """[węzeł, materiał, P mm, N, I] w układzie rysunku; stałe bryły pocięte na spójne części."""
    g = z.g
    for n in g["nodes"]:
        o = np.array(n.get("translation", [0, 0, 0]), float) * 1000
        for q in g["meshes"][n["mesh"]]["primitives"]:
            P = z.akc(q["attributes"]["POSITION"]) * 1000.0 + o; Nn = z.akc(q["attributes"]["NORMAL"]).astype(float); I = z.akc(q["indices"]).reshape(-1, 3).astype(int); m = g["materials"][q["material"]]["name"]
            e = czesci_spojne(P / 1000, I) if n["name"] in ("ZEG3D_DETAL", "ZEG3D_NAPISY") else np.zeros(len(I), int)
            for k in np.unique(e):
                u, J = np.unique(I[e == k], return_inverse=True); yield n["name"], m, P[u].copy(), Nn[u], J.reshape(-1, 3), o


def w_pudle(P, x0, x1, y0, y1): c = (P.min(0) + P.max(0)) / 2; return x0 < c[0] < x1 and y0 < c[1] < y1
def pion(P, o, kat):
    """Obrót bryły o kąt (rad) wokół poziomej osi x przez o."""
    c, s = math.cos(kat), math.sin(kat); return (P - o) @ np.array([[1, 0, 0], [0, c, s], [0, -s, c]]) + o


def tablica(zrodlo, wyj):
    c = Czesci(); osie = {}; dial = {}; usun = 0
    for wz, m, P, Nn, I, o in czytaj(Glb(zrodlo)):
        d = P.max(0) - P.min(0)
        if wz.startswith("DIAL_"):
            if wz.endswith("_07"): wz = "ZEG3D_BAZA"
            else: dial[wz[11:]] = (o, np.abs(P - o)[:, 0].max()); continue
        elif wz.startswith("PIV_ZEG3D_26"): continue
        elif wz in ("ZEG3D_DETAL", "ZEG3D_NAPISY"):
            klamra = d[0] > 150 and w_pudle(P, -20, 0, -175, -160); listwa = wz == "ZEG3D_NAPISY" and (w_pudle(P, -60, -45, -135, -127) or w_pudle(P, -20, -5, -166, -159) or w_pudle(P, -10, 5, 210, 233))
            nr26 = w_pudle(P, 56, 91, -225, -202) and d.max() < 36
            probnik = w_pudle(P, -91, -75, -186, -170); plytka = probnik and (m == "KP_satin" and d[0] > 12 or w_pudle(P, -84.6, -81.6, -174.7, -171.5) or w_pudle(P, -84.6, -81.6, -183.7, -180.5))
            if klamra or listwa or nr26 or plytka: usun += 1; continue
            if probnik: P[:, 2] -= 4.9
            elif w_pudle(P, -66, 62, -187, -169) and P[:, 2].min() > 1.3: P[:, 2] -= 3.4
            if wz == "ZEG3D_NAPISY": wz = "ZEG3D_DETAL"
        elif wz.startswith("LAMP_"):
            if "_11_" in wz: P[:, 2] -= 3.4; o = o - [0, 0, 3.4]; osie[wz] = o; m = "FE_bursztyn"
            else: m = "FE_kosc"; wz = "ZEG3D_LAMPY_G" if o[1] > 94 else "ZEG3D_LAMPY_D"
        elif wz.startswith("NEEDLE_"):
            if "_01_" in wz:
                zn = -1 if wz.endswith("L") else 1; s = 10.9 / (P[:, 1].max() - o[1]); P = (P - o) * [1, s if s < 1 else 1, 1] + o; n1 = o + [zn * OS_GLOWIC, 0, 0]; P += n1 - o; o = n1
            blisko = np.linalg.norm((P[I].mean(1) - o)[:, :2], axis=1) < 2.6
            for mk, wyb in (("KP_steel", blisko), ("FEG_WSKAZOWKI", ~blisko)):
                if wyb.any(): c.dodaj(wz, mk, P, Nn, I[wyb])
            if wz[-4:] in ("02_1", "17_1"):   # krótka wskazówka tysięcy: ta sama bryła, szersza i niższa warstwa
                w2 = wz[:-1] + "2"; Q = (P - o) * [1.25, .62, .5] + o - [0, 0, .45]; osie[w2] = o - [0, 0, .45]; c.dodaj(w2, "FEG_WSKAZOWKI", Q, Nn, I)
            osie[wz] = o; continue
        elif wz.startswith("PIV_"):
            if wz[10:12] in ("04", "21", "10", "12", "14", "16"):   # dźwigienka na wprost: kąt z położenia końca
                if wz.endswith("12"): P[:, 2] -= 4.9; o = o - [0, 0, 4.9]
                k = (P[P[:, 2] > P[:, 2].max() - 3].mean(0) - o); a = math.atan2(k[1], k[2]); P = pion(P, o, a); Nn = pion(Nn, np.zeros(3), a)
            osie[wz] = o
        c.dodaj(wz, m, P, Nn, I)
    assert usun == 20, usun   # inny plik niż znany
    for wz, x, y in (("PIV_ZEG3D_SWIATLO_G", -3.6, 211.4), ("PIV_ZEG3D_SWIATLO_D", 71.6, -216.6)): osie[wz] = np.array([x, y, 0.0]); pokretlo(c, wz, x, y)
    atlas = napisy(c)
    kol = 6; klucze = sorted(dial); pas = Image.new("RGB", (BOK * kol, BOK * math.ceil(len(klucze) / kol)), TLO); a = np.linspace(0, 2 * math.pi, 41)[:-1]; kolo = np.c_[np.cos(a), np.sin(a)]; W = np.array([kol, math.ceil(len(klucze) / kol)])
    for i, k in enumerate(klucze):
        o, r = dial[k]; pas.paste(tarcza(k, r), (i % kol * BOK, i // kol * BOK))
        c.dodaj("ZEG3D_TARCZE", "FEG_ZEG3D_TARCZE", np.c_[o[:2] + kolo * r, np.full(40, o[2])], np.tile([0, 0, 1.0], (40, 1)), [[0, j, j + 1] for j in range(1, 39)], ([i % kol + .5, i // kol + .5] + kolo * [.498, -.498]) / W)

    w = Pisarz(); kolory = {m["name"]: m for m in Glb(zrodlo).g["materials"]}; mat, materialy = [], []
    def material(m):
        if m not in mat:
            mat.append(m); n = {"name": m, "pbrMetallicRoughness": {"metallicFactor": 0, "roughnessFactor": .6}}; p = n["pbrMetallicRoughness"]
            if m in kolory:
                p.update({k: v for k, v in kolory[m]["pbrMetallicRoughness"].items() if not k.endswith("Texture")})
                if "alphaMode" in kolory[m]: n["alphaMode"] = "BLEND"
            elif m == "FEG_ZEG3D_TARCZE": p["baseColorTexture"] = {"index": 1}
            elif m == "FEG_ZEG3D_NAPISY": p["baseColorTexture"] = {"index": 0}; n["alphaMode"] = "MASK"; n["alphaCutoff"] = .39
            else: p["baseColorFactor"] = {"FE_kosc": [.76, .745, .667, 1], "FE_bursztyn": [.30, .085, .012, 1], "FEG_WSKAZOWKI": [.80, .77, .66, 1]}[m]; p["roughnessFactor"] = .3 if m == "FE_bursztyn" else .56
            materialy.append(n)
        return mat.index(m)
    wezly, siatki = [], []
    for nazwa in dict.fromkeys(k[0] for k in c.t):
        o = swiat(osie[nazwa]) if nazwa in osie else np.zeros(3); L = LOK if nazwa in osie else np.eye(3); prym = []
        for (wz, m), lista in c.t.items():
            if wz != nazwa: continue
            P = swiat(np.vstack([t[0] for t in lista])); Nn = np.vstack([t[1] for t in lista]) @ OS; prz = np.cumsum([0] + [len(t[0]) for t in lista[:-1]]); I = np.vstack([t[2] + k for t, k in zip(lista, prz)])
            at = {"POSITION": w.tab(((P - o) @ L.T).astype("<f4"), "VEC3"), "NORMAL": w.tab((Nn @ L.T).astype("<f4"), "VEC3")}
            if m.startswith("KP_"): uv, st = uv_farby(P, Nn); at["TANGENT"] = w.tab(np.c_[st[:, :3] @ L.T, st[:, 3]].astype("<f4"), "VEC4"); at["TEXCOORD_0"] = w.tab(uv.astype("<f4"), "VEC2")
            elif lista[0][3] is not None: at["TEXCOORD_0"] = w.tab(np.vstack([t[3] for t in lista]).astype("<f4"), "VEC2")
            prym.append({"attributes": at, "indices": w.tab(I.reshape(-1, 1).astype("<u2" if len(P) < 65536 else "<u4"), "SCALAR", 34963), "material": material(m)})
        nn = {"name": nazwa, "mesh": len(siatki)}
        if nazwa in osie: nn.update(translation=o.tolist(), rotation=KWAT)
        siatki.append({"name": nazwa, "primitives": prym}); wezly.append(nn)
    obrazy = []
    for nazwa, im in (("ZEG3D_NAPISY", atlas), ("ZEG3D_TARCZE", pas)): b = io.BytesIO(); im.save(b, "PNG"); obrazy.append({"name": nazwa, "mimeType": "image/png", "bufferView": w.bajty(b.getvalue())})
    w.zapisz({"asset": {"version": "2.0", "generator": "tools/models/tablica_zeg3d.py"}, "scene": 0, "scenes": [{"nodes": list(range(len(wezly)))}], "nodes": wezly, "meshes": siatki, "materials": materialy, "images": obrazy,
              "samplers": [{"magFilter": 9729, "minFilter": 9987, "wrapS": 10497, "wrapT": 10497}], "textures": [{"source": i, "sampler": 0} for i in range(2)]}, wyj)
    print("tablica:", len(wezly), "węzłów,", sum(len(t[2]) for l in c.t.values() for t in l), "trójkątów,", len(mat), "materiałów, atlas napisów", atlas.size)


def wytnij_stara(plik):
    if not any(n["name"].startswith("PIV_FE_INST_") for n in Glb(plik).g["nodes"]): print("STATION_FE: stara tablica zegarów już wycięta"); return
    def maska(t, m):
        R = (t - SRODEK) @ OS.T * 1000; q = R.mean(1); w = (np.abs(q[:, 0]) <= 124.5) & (np.abs(q[:, 1]) <= 412) & (q[:, 2] <= 90)
        if m == "KP_liner": return w & (q[:, 1] < 342) & (q[:, 2] >= -9)                                                   # zielona skrzynka nad tablicą zostaje cała
        if m == "KP_cast": return (np.abs(R[..., 0]) < 128).all(1) & (np.abs(R[..., 1]) < 328).all(1) & (R[..., 2] > -31).all(1)     # pionowe listwy ramy; pudło za tablicą zostaje
        wyzej = w & (q[:, 1] >= -345) & (q[:, 1] <= (350 if m in ("KP_hose", "FEO_rurka", "KP_brass") else 412)) & (q[:, 2] >= -9)
        listwy = w & (q[:, 1] > -345) & (q[:, 2] > -19) & (m in ("KP_gun", "KP_rail"))                                      # na nich wisiała stara płyta i daszek
        return wyzej | listwy
    wytnij(plik, lambda n: n.startswith("PIV_FE_INST_") or n in ("FE_SZKLA_ZEGARY", "RURKA_FE_C", "PIV_FE_LAMPY_C"), maska)


if __name__ == "__main__":
    wytnij_stara(sys.argv[2] + "/stanowiska/STATION_FE.glb"); tablica(sys.argv[1], sys.argv[2] + "/stanowiska/TABLICA_ZEG3D.glb")
