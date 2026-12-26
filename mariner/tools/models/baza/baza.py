# Baza na Darrit (atol Majuro, luty 1944): barak odpraw z wnętrzem, molo, motorówka, biuro kapitana portu, namioty, baraki, drobiazgi.
#   python3 tekstury.py ../../../game/assets/baza && python3 druki.py ../../../game/assets/baza && python3 baza.py [katalog renderów]
# Wynik: game/assets/baza/BAZA.glb. Układ: początek = punkt bazy (Wyspy.PozBazyLadowej), x wschód, y góra nad poziomem morza, z południe, metry.
# Każdy obiekt to osobny węzeł; MAPA i TABLICA dostają w grze rysunek misji, LODZ ma początek na linii wody.
# Źródła: Building the Navy's Bases, rozdz. XXVII (Majuro: japońskie molo 400 stóp i pochylnia na Darrit, biuro kapitana portu w drewnianym domu
# między nimi, Quonsety, namioty, drogi z koralu); Quonset 20 × 48 stóp, czoła ze sklejki, podłoga z desek, wykładzina z płyty, okap 4 stopy.
# Zgadnięte: rozmieszczenie, okna boczne, meble, barwy, kształt motorówki i biura. Ściany i podłogi do zderzeń są przepisane w Sim/BazaLadowa.cs.
import math, os, sys, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from mathutils import Matrix
import siatka
from siatka import Siatka, odc, los, swiatlo_nieba

TU = os.path.dirname(os.path.abspath(__file__)); WY = os.path.normpath(TU + "/../../../game/assets/baza"); siatka.TEX = WY
bpy.ops.wm.read_factory_settings(use_empty=True)
G = 2.5                                        # grunt [m n.p.m.]
OLIW, KREM, ZIEL, SZARE, JASNE, BRAZ = (.20, .215, .13), (.72, .67, .50), (.40, .46, .34), (.50, .47, .41), (.66, .54, .36), (.33, .23, .14)
STAL, CZARNY, BIALY, NAVY = (.36, .38, .38), (.05, .05, .05), (.78, .76, .70), (.38, .42, .45)
PLOTNO = (.36, .35, .22)


def druk(x0, y0, x1, y1): a, b, c, e = x0 / 1024, 1 - y1 / 1024, x1 / 1024, 1 - y0 / 1024; return [(a, b), (c, b), (c, e), (a, e)]


def szyld(s, c, w, h, kat, obszar, slup=False):
    """Deska z napisem: środek c, przodem w −Z obrócone o kat."""
    k = s.w(c, kat)
    k.klocek((0, 0, .015), (w + .04, h + .04, .025), "drewno", SZARE)
    k.sciana([(w / 2, -h / 2, 0), (-w / 2, -h / 2, 0), (-w / 2, h / 2, 0), (w / 2, h / 2, 0)], "druk", (1, 1, 1), uv=druk(*obszar))
    if slup: k.klocek((0, -h / 2 - (c[1] - G - h / 2) / 2 - .02, .07), (.09, c[1] - G + h / 2 + .1, .09), "drewno", SZARE)


# ---------------- Quonset: oś wzdłuż X, przód w −X, podłoga na y = 0 ----------------
def czolo(s, x, R, otwory, zewn, kol, kolw):
    """Ściana czołowa ze sklejki z otworami (z0, z1, y0, y1); zewn = ±1 kierunek zewnętrzny."""
    kraw = sorted({-R, R, *[o[0] for o in otwory], *[o[1] for o in otwory], *[-R + 2 * R * i / 40 for i in range(41)]})
    H = lambda z: math.sqrt(max(0, R * R - z * z))
    for a, b in zip(kraw, kraw[1:]):
        if b - a < 1e-6: continue
        m = (a + b) / 2; ot = sorted([(o[2], o[3]) for o in otwory if o[0] <= m <= o[1]]); y = 0.
        odcinki = []
        for p, q in ot: odcinki.append((y, y, p, p)); y = q
        odcinki.append((y, y, H(a), H(b)))
        for ya, yb, qa, qb in odcinki:
            if max(qa, qb) - y < -1e-6 or max(qa - ya, qb - yb) < 1e-4: continue
            for px, zn, kk in ((x, zewn, kol), (x - zewn * .06, -zewn, kolw)):
                p = [(px, ya, a), (px, yb, b), (px, max(qb, yb), b), (px, max(qa, ya), a)]
                u = [(z / 2 + .5, yy / 2) for _, yy, z in p]
                if zn > 0: p, u = [p[1], p[0], p[3], p[2]], [u[1], u[0], u[3], u[2]]
                s.sciana(p, "farba", kk, krok=.6, uv=u)
    for z0, z1, y0, y1 in otwory:   # obramienia
        for c, r in (((x, (y0 + y1) / 2, z0 - .04), (.12, y1 - y0 + .16, .08)), ((x, (y0 + y1) / 2, z1 + .04), (.12, y1 - y0 + .16, .08)), ((x, y1 + .04, (z0 + z1) / 2), (.12, .08, z1 - z0))):
            s.klocek(c, r, "drewno", odc(ZIEL))
        if y0 > .1: s.klocek((x + zewn * .03, y0 - .03, (z0 + z1) / 2), (.2, .05, z1 - z0 + .2), "drewno", odc(ZIEL))
    # kątówki co 4 stopy na sklejce
    for z in (-2.44, -1.22, 1.22, 2.44):
        if R > 4 or abs(z) >= R: continue
        if any(o[0] - .1 < z < o[1] + .1 for o in otwory): continue
        s.klocek((x + zewn * .012, H(z) / 2, z), (.024, H(z) - .06, .07), "drewno", odc(ZIEL))


def quonset(s, R=3.05, L=14.6, wnetrze=False, okna=(), okap=1.22, drzwi=(-.48, .48, 0, 2.08), kolor=OLIW, n=28):
    """okna = środki okien bocznych (x); otwór 1,05 × 0,75 m na wysokości 0,95–1,70 z klapą wypchniętą na zewnątrz."""
    y0o, y1o = .95, 1.70; a0, a1 = math.asin(y0o / R), math.asin(y1o / R)
    katy = sorted({*[math.pi * i / n for i in range(n + 1)], *([a0, a1, math.pi - a0, math.pi - a1] if okna else [])})
    katy = [k for i, k in enumerate(katy) if i == 0 or k - katy[i - 1] > 1e-3]
    xs = sorted({*[-L / 2 + L * i / round(L / 1.22) for i in range(round(L / 1.22) + 1)], -L / 2 - okap, L / 2 + okap, *[o - .52 for o in okna], *[o + .52 for o in okna]})
    P = lambda r, k, x: (x, r * math.sin(k), r * math.cos(k))
    for xa, xb in zip(xs, xs[1:]):
        srod = abs((xa + xb) / 2) < L / 2
        for ka, kb in zip(katy, katy[1:]):
            m = (ka + kb) / 2; boczne = (a0 < m < a1 or a0 < math.pi - m < a1) and any(abs((xa + xb) / 2 - o) < .52 for o in okna)
            if boczne: continue
            szczyt = .9 < m < math.pi - .9   # blachy boczne leżą falą wzdłuż budynku, szczytowe są gięte w poprzek
            j = 1 + .05 * math.sin(xa * 7.1 + (3 if szczyt else 0)); kol = tuple(c * j for c in kolor)
            for r, kk, mt, zn in ((R, kol, "blacha", 1), (R - .11, KREM if srod else tuple(c * .8 for c in kolor), "farba" if srod else "blacha", -1)):
                if zn < 0 and srod and not wnetrze: continue
                p = [P(r, ka, xa), P(r, ka, xb), P(r, kb, xb), P(r, kb, xa)]
                ku = .54
                u = [(q[0] / ku, k * r / ku) for q, k in zip(p, (ka, ka, kb, kb))] if szczyt else [(k * r / ku, q[0] / ku) for q, k in zip(p, (ka, ka, kb, kb))]
                if mt == "farba": u = [(q[0] / 2, k * r / 2) for q, k in zip(p, (ka, ka, kb, kb))]
                if zn < 0: p, u = p[::-1], u[::-1]
                s.sciana(p, mt, kk, krok=.65, uv=u, gladka=True)
    for x in (-L / 2 - okap, L / 2 + okap):     # rant blachy
        for ka, kb in zip(katy, katy[1:]):
            q = [P(R, ka, x), P(R, kb, x), P(R - .11, kb, x), P(R - .11, ka, x)]
            s.dwustronna(q, "metal", tuple(c * .7 for c in kolor))
    if wnetrze:
        for i in range(1, round(L / 1.22)):     # listwy na stykach płyt
            x = -L / 2 + L * i / round(L / 1.22)
            for ka, kb in zip(katy, katy[1:]):
                m = (ka + kb) / 2
                if (a0 < m < a1 or a0 < math.pi - m < a1) and any(abs(x - o) < .52 for o in okna): continue
                q = [P(R - .125, ka, x - .035), P(R - .125, ka, x + .035), P(R - .125, kb, x + .035), P(R - .125, kb, x - .035)]
                s.sciana(q[::-1], "drewno", tuple(c * .82 for c in KREM), wzdluz=False, gladka=True)
    for o in okna:
        for zn in (-1, 1):
            zg, zd = zn * math.sqrt(R * R - y1o ** 2), zn * math.sqrt(R * R - y0o ** 2); r2 = R - .11
            zgw, zdw = zn * math.sqrt(r2 * r2 - y1o ** 2), zn * math.sqrt(r2 * r2 - y0o ** 2)
            # daszek od górnej krawędzi do lica wysuniętego jak dolna, policzki, parapet, uchylona klapa
            s.klocek((o, y1o + .03, (zg + zd) / 2 + zn * .05), (1.16, .05, abs(zd - zg) + .2), "drewno", odc(ZIEL))
            for x in (o - .54, o + .54):
                q = [(x, y0o, zd), (x, y1o, zd), (x, y1o, zgw)]
                s.dwustronna([q[0], q[1], q[2], q[2]], "farba", OLIW)
                s.klocek((x, (y0o + y1o) / 2, zd), (.06, y1o - y0o, .06), "drewno", odc(ZIEL))
            s.klocek((o, y0o - .03, (zd + zdw) / 2), (1.16, .05, .24), "drewno", odc(ZIEL))
            k = s.w((o, y1o + .01, zd + zn * .08), 0, Matrix.Rotation(zn * -math.radians(52), 3, "X"))
            k.klocek((0, -.38, 0), (1.06, .76, .03), "farba", ZIEL)
            for x in (o - .4, o + .4): s.belka((x, y0o, zd + zn * .02), (x, 1.24, zd + zn * .60), .025, .025, "drewno", SZARE)
    kolw = KREM if wnetrze else OLIW
    ok = [drzwi, (-2.05, -1.15, .95, 1.75), (1.15, 2.05, .95, 1.75)] if R < 4 else [drzwi]
    czolo(s, -L / 2, R, ok, -1, OLIW if R > 4 else ZIEL, kolw); czolo(s, L / 2, R, [] if wnetrze else ok[1:], 1, ZIEL, kolw)
    if not wnetrze:
        for x, zn in ((-L / 2 + .07, -1), (L / 2 - .07, 1)):
            for z0, z1, y0, y1 in ok if zn < 0 else ok[1:]:
                p = [(x, y0, z1), (x, y0, z0), (x, y1, z0), (x, y1, z1)]
                p = [p[1], p[0], p[3], p[2]] if zn < 0 else p
                s.sciana(p, "szklo" if y0 > .1 else "drewno", CZARNY if y0 > .1 else BRAZ)
    # próg: belki i bloczki pod podłogą
    for z in (-R + .1, R - .1): s.klocek((0, -.13, z), (L, .24, .14), "drewno", SZARE, krok=1.2)
    for x in (-L / 2, L / 2): s.klocek((x, -.13, 0), (.12, .24, 2 * R - .2), "drewno", SZARE, krok=1.2)


def lampa(s, x, y, z, sufit):
    s.walec((x, y + .28, z), (x, sufit, z), .008, .008, 4, "metal", CZARNY, False)
    s.walec((x, y, z), (x, y + .15, z), .20, .05, 14, "metal", (.12, .20, .14), False); s.walec((x, y + .149, z), (x, y + .001, z), .048, .198, 14, "metal", BIALY, False)
    s.walec((x, y + .15, z), (x, y + .30, z), .05, .03, 10, "metal", (.12, .20, .14)); s.walec((x, y + .02, z), (x, y + .13, z), .035, .025, 8, "lampa", (1, .8, .55))


def kubek(s, x, y, z): s.walec((x, y, z), (x, y + .09, z), .042, .042, 12, "metal", BIALY, True); s.klocek((x + .055, y + .045, z), (.03, .055, .012), "metal", BIALY)


def stol(s, x, z, L, B, h, kol, y=0.):
    """Blat z desek wzdłuż Z."""
    n = max(2, round(B / .15))
    for i in range(n): s.klocek((x - B / 2 + B * (i + .5) / n, y + h - .02, z), (B / n - .006, .04, L), "drewno", odc(kol))
    for a in (-1, 1):
        for b in (-1, 1): s.klocek((x + a * (B / 2 - .06), y + h / 2 - .02, z + b * (L / 2 - .1)), (.07, h - .04, .07), "drewno", odc(kol))
        s.klocek((x + a * (B / 2 - .06), y + h - .09, z), (.03, .1, L - .2), "drewno", odc(kol))


# ================= barak odpraw: środek (84; 40), przód ku lagunie =================
HX, HZ, HP = 84., 40., G + .25
h = Siatka("BARAK_ODPRAW", (HX, HP, HZ)); L = 14.6; OKNA = (-4.88, -1.22, 2.44)
quonset(h, wnetrze=True, okna=OKNA)
for i in range(40):     # podłoga z desek 15 cm wzdłuż baraku
    z = -2.94 + .147 * (i + .5); x = -L / 2
    while x < L / 2 - .01:
        d = min(L / 2 - x, los.choice((2.4, 3.0, 3.7))); d = L / 2 - x if L / 2 - x - d < .8 else d
        h.klocek((x + d / 2, -.015, z), (d - .004, .03, .142), "drewno", odc((.40, .32, .22), .16), krok=.6, bez="-y"); x += d
h.klocek((-L / 2 - .7, -.16, 0), (.9, .12, 1.4), "drewno", odc(SZARE))      # stopień przed wejściem
h.klocek((-L / 2 - .3, -.03, 0), (.55, .05, 1.3), "drewno", odc(SZARE))
dz = h.w((-L / 2 - .06, 0, -.48), 100)     # drzwi otwarte na zewnątrz
dz.klocek((.47, 1.03, 0), (.92, 2.03, .04), "farba", ZIEL); [dz.klocek((.47, y, 0), (.92, .1, .06), "drewno", odc(ZIEL)) for y in (.12, 1.0, 1.95)]
szyld(h, (-L / 2 - .05, 2.44, 0), 1.5, .375, 90, (0, 0, 512, 128))
for r in range(5):      # ławki po obu stronach przejścia
    x = -3.6 + 1.12 * r
    for zn in (-1, 1):
        z = zn * 1.62
        for i in range(2): h.klocek((x - .08 + .165 * i, .44, z), (.155, .035, 1.95), "drewno", odc(JASNE))
        for e in (-.75, .75): h.klocek((x, .21, z + e), (.27, .42, .04), "drewno", odc(JASNE))
        h.klocek((x, .30, z), (.03, .09, 1.5), "drewno", odc(JASNE))
# mapa na ścianie czołowej
ms = L / 2 - .06
for i in range(8): h.klocek((ms - .02, 1.42, -1.2 + .3 * (i + .5)), (.03, 1.66, .297), "drewno", odc(JASNE, .06))
mp = Siatka("MAPA", (HX, HP, HZ)); W2, HM = 1.10, .74
mp.sciana([(ms - .037, 1.42 - HM, -W2), (ms - .037, 1.42 - HM, W2), (ms - .037, 1.42 + HM, W2), (ms - .037, 1.42 + HM, -W2)], "MAPA", (1, 1, 1), uv=[(0, 0), (1, 0), (1, 1), (0, 1)], krok=9)
for y, r in ((1.42 - .83, (.05, .06, 2.52)), (1.42 + .83, (.05, .06, 2.52))): h.klocek((ms - .035, y, 0), r, "drewno", odc(BRAZ))
for z in (-1.23, 1.23): h.klocek((ms - .035, 1.42, z), (.05, 1.66, .06), "drewno", odc(BRAZ))
h.klocek((ms - .10, 2.38, 0), (.14, .05, 1.2), "metal", (.12, .20, .14)); h.klocek((ms - .10, 2.345, 0), (.07, .015, 1.1), "lampa", (1, .8, .55))   # kinkiet nad mapą
# tablica na sztalugach po lewej stronie sali (widz patrzy na wschód: lewa = północ, −z)
tb = h.w((5.35, 0, -1.80), 125)     # przodem ku ławkom
prz = Matrix.Rotation(math.radians(-8), 3, "X")
t2 = tb.w((0, .82, 0), 0, prz); TW, TH = .70, .52
t2.klocek((0, TH, .02), (2 * TW + .1, 2 * TH + .1, .03), "drewno", odc(BRAZ))
for x in (-.55, .55): tb.belka((x, 0, -.18), (x * .8, 2.0, .12), .045, .045, "drewno", odc(JASNE)); tb.belka((x, 0, .75), (x * .75, 1.8, .10), .04, .04, "drewno", odc(JASNE))
t2.klocek((0, -.05, -.05), (1.5, .025, .09), "drewno", odc(BRAZ)); [t2.walec((x, -.03, -.05), (x + .07, -.03, -.05), .006, .006, 6, "farba", BIALY) for x in (-.3, .1, .25)]
tm = Siatka("TABLICA", (HX, HP, HZ)).w((5.35, 0, -1.80), 125).w((0, .82, 0), 0, prz)
tm.sciana([(TW, 0, .003), (-TW, 0, .003), (-TW, 2 * TH, .003), (TW, 2 * TH, .003)], "TABLICA", (1, 1, 1), uv=[(0, 0), (1, 0), (1, 1), (0, 1)], krok=9)
# stół oficera po prawej, telefon polowy, papiery, kubki, lampka
stol(h, 5.5, 1.75, 1.5, .75, .76, BRAZ)
for x, z, k, kk in ((5.5, 1.7, 5, BIALY), (5.42, 1.95, -20, (.70, .63, .42)), (5.6, 1.3, 12, (.70, .63, .42))): h.w((x, .762, z), k).klocek((0, .004, 0), (.215, .008, .28), "farba", kk, bez="-y")
h.klocek((5.66, .81, 2.3), (.16, .10, .24), "metal", (.17, .18, .10)); h.belka((5.66, .88, 2.18), (5.66, .88, 2.42), .035, .035, "metal", CZARNY); kubek(h, 5.32, .76, 1.45)
kr = h.w((6.35, 0, 1.75), 90)     # składane krzesło
for x in (-.2, .2): kr.belka((x, 0, -.2), (x, .86, .2), .03, .03, "drewno", odc(JASNE)); kr.belka((x, 0, .2), (x, .46, -.2), .03, .03, "drewno", odc(JASNE))
kr.klocek((0, .45, -.02), (.42, .025, .38), "drewno", odc(JASNE)); kr.klocek((0, .80, .175), (.42, .12, .02), "drewno", odc(JASNE))
# kącik z kawą przy wejściu (po prawej od drzwi)
stol(h, -6.55, 2.0, 1.3, .6, .8, JASNE)
h.walec((-6.6, .80, 2.15), (-6.6, 1.24, 2.15), .15, .15, 18, "metal", (.62, .63, .62)); h.walec((-6.6, 1.24, 2.15), (-6.6, 1.30, 2.15), .155, .06, 18, "metal", (.62, .63, .62)); h.walec((-6.6, 1.30, 2.15), (-6.6, 1.34, 2.15), .02, .02, 8, "metal", CZARNY)
h.klocek((-6.42, .88, 2.15), (.08, .03, .03), "metal", (.45, .40, .25))
for x, z in ((-6.45, 1.75), (-6.6, 1.68), (-6.52, 1.56), (-6.70, 1.55)): kubek(h, x, .80, z)
# kartki i zegar: przy wyjściu, na ścianie od wewnątrz
def na_scianie(s, x, y, z, w, hh, ob):
    s.klocek((x - .012, y, z), (.02, hh + .03, w + .03), "drewno", BRAZ); s.sciana([(x, y - hh / 2, z + w / 2), (x, y - hh / 2, z - w / 2), (x, y + hh / 2, z - w / 2), (x, y + hh / 2, z + w / 2)], "druk", (1, 1, 1), uv=druk(*ob))
na_scianie(h, -L / 2 + .10, 1.45, -.82, .36, .48, (512, 512, 704, 768))
h.walec((ms, 2.62, 0), (ms - .06, 2.62, 0), .17, .17, 20, "metal", CZARNY)
h.sciana([(ms - .062, 2.47, -.15), (ms - .062, 2.47, .15), (ms - .062, 2.77, .15), (ms - .062, 2.77, -.15)], "druk", (1, 1, 1), uv=druk(712, 520, 952, 760))
# boczne ściany między oknami: plakaty, wieszak z kamizelkami, mapnik i zwinięte mapy (rozmieszczenie zgadnięte)
RW = 3.05 - .135
def bok_sciany(zn, x, y0, y1, w):      # czworokąt oparty o łuk ściany, przodem do sali
    z0, z1 = zn * (math.sqrt(RW * RW - y0 * y0) - .03), zn * (math.sqrt(RW * RW - y1 * y1) - .03); a, c = (x - w / 2, x + w / 2) if zn > 0 else (x + w / 2, x - w / 2)
    return [(c, y0, z0), (a, y0, z0), (a, y1, z1), (c, y1, z1)]
for i, (zn, x) in enumerate(((-1, .62), (1, .62), (-1, -3.05), (1, 4.35))):
    q = bok_sciany(zn, x, 1.02, 1.72, .56); h.sciana(q, "plakat", (1, 1, 1), uv=[((i + a) / 4, b) for a, b in ((0, 0), (1, 0), (1, 1), (0, 1))], krok=9)
    for y in (1.02, 1.72): g = bok_sciany(zn, x, y, y + .001, .60); h.belka(g[0], g[1], .02, .03, "drewno", odc(BRAZ))
q = bok_sciany(1, -3.05, 1.55, 1.63, 1.15); h.belka(siatka.V(q[0]), siatka.V(q[1]), .03, .10, "drewno", odc(BRAZ))      # deska z kołkami
for i in range(4):
    x = -3.45 + .27 * i; z = math.sqrt(RW * RW - 1.6 * 1.6) - .10; h.belka((x, 1.60, z + .08), (x, 1.63, z - .02), .02, .02, "drewno", odc(JASNE))
    if i == 2: continue          # jeden kołek pusty
    k = h.w((x, 1.02, z - .01), los.uniform(-8, 8)); Z = (.74 * los.uniform(.9, 1.05), .52, .10)
    for e in (-1, 1): k.walec((e * .062, .06, 0), (e * .055, .50, 0), .062, .055, 9, "plotno", Z); k.walec((e * .062, .0, 0), (e * .062, .06, 0), .035, .062, 9, "plotno", Z); k.walec((e * .055, .50, 0), (e * .015, .60, 0), .05, .03, 9, "plotno", Z)
    k.klocek((0, .20, 0), (.25, .03, .135), "plotno", (.62, .58, .46))
h.walec((6.55, 0, 2.05), (6.55, .52, 2.05), .16, .16, 14, "metal", (.24, .26, .15), True)      # łuska po pocisku z rulonami map
for i in range(6): a = i * 1.05; h.walec((6.55 + .07 * math.cos(a), .1, 2.05 + .07 * math.sin(a)), (6.55 + .13 * math.cos(a), .82 + .05 * (i % 3), 2.05 + .10 * math.sin(a)), .028, .028, 8, "farba", (.86, .82, .70))
for x in (-4.3, -.6, 3.1): lampa(h, x, 2.12, 0, 2.94)
for z in (-2.2, 2.2): h.belka((-L / 2 + .1, 1.86, z), (-L / 2 + .1, 1.86, z * .62), .03, .08, "drewno", BRAZ)

# ================= molo: x 62 … −85, z 60 ± 2,2, pomost 2,6 m n.p.m. =================
MP, M0, M1, MZ = 2.6, 62., -85., 60.
m = Siatka("MOLO"); x = M0
while x > M1:
    b = los.choice((.20, .225, .25)); dl = 4.4 + los.uniform(0, .16); d2 = los.uniform(-.06, .06)
    kk = odc((.44, .41, .35), .20) if los.random() > .06 else odc((.62, .52, .36), .1)     # co któraś deska wymieniona na nową
    m.klocek((x - b / 2, MP - .03 - los.uniform(0, .006), MZ + d2), (b - .014, .06, dl), "drewno", kk, krok=1.1, bez="-y"); x -= b
for z in (-1.75, -.6, .6, 1.75):
    x = M0
    while x > M1: m.klocek((x - 2, MP - .20, MZ + z), (4, .28, .16), "drewno", odc(SZARE), krok=2, bez="+y"); x -= 4
x = M0 - 2
while x > M1 + .5:
    m.klocek((x, MP - .46, MZ), (.26, .24, 4.7), "drewno", odc(SZARE), krok=1.6)
    for z in (-1.85, 1.85):
        m.walec((x, -1.5, MZ + z), (x, MP - .34, MZ + z), .17, .155, 9, "drewno", odc((.30, .26, .20)), False, krok=1.3)
    if x < 30: m.belka((x + .2, .5, MZ - 1.85), (x + .2, MP - .5, MZ + 1.85), .06, .18, "drewno", odc(SZARE), 2); m.belka((x - .2, .5, MZ + 1.85), (x - .2, MP - .5, MZ - 1.85), .06, .18, "drewno", odc(SZARE), 2)
    x -= 4
for z in (-2.12, 2.12):     # odbojnica z przerwą na schody (x −14 … −20, południowa strona)
    x = M0 - 3
    while x > M1:
        if not (z > 0 and -20.3 < x - 2.2 < -11.6):
            m.klocek((x - 2.2, MP + .20, MZ + z), (4.35, .18, .18), "drewno", odc(SZARE), krok=1.5); [m.klocek((x - e, MP + .055, MZ + z), (.35, .11, .18), "drewno", odc(SZARE)) for e in (.4, 2.2, 4.0)]
        x -= 4.4
for x in (-10.5, -21.5, -48, -72, -84):     # pachołki
    m.walec((x, MP, MZ + 1.8), (x, MP + .42, MZ + 1.8), .11, .10, 10, "metal", (.10, .10, .09)); m.walec((x, MP + .42, MZ + 1.8), (x, MP + .50, MZ + 1.8), .16, .15, 10, "metal", (.10, .10, .09))
for x in (40, 14, -12, -38, -64, -83):     # lampy na słupach od północy
    m.klocek((x, MP + 1.7, MZ - 2.05), (.12, 4.0, .12), "drewno", odc(SZARE), krok=1.3); m.belka((x, MP + 3.55, MZ - 2.05), (x, MP + 3.75, MZ - 1.2), .06, .06, "drewno", odc(SZARE))
    m.walec((x, MP + 3.45, MZ - 1.2), (x, MP + 3.60, MZ - 1.2), .20, .05, 14, "metal", (.12, .20, .14), False); m.walec((x, MP + 3.599, MZ - 1.2), (x, MP + 3.451, MZ - 1.2), .048, .198, 14, "metal", BIALY, False); m.walec((x, MP + 3.46, MZ - 1.2), (x, MP + 3.57, MZ - 1.2), .035, .025, 8, "lampa", (1, .8, .55))
for a, b in zip((40, 14, -12, -38, -64), (14, -12, -38, -64, -83)):
    for i in range(6):
        y = lambda t: MP + 3.66 - 4 * .45 * t * (1 - t)
        m.belka((a + (b - a) * i / 6, y(i / 6), MZ - 2.05), (a + (b - a) * (i + 1) / 6, y((i + 1) / 6), MZ - 2.05), .014, .014, "metal", CZARNY, 9)
# schody (x −12 → −16) i pomost dla łodzi (x −16 … −22), 0,95 m nad wodą, wzdłuż południowej strony
SZ0, SZ1, PY = MZ + 2.25, MZ + 3.75, .95
for i in range(8): m.klocek((-12.25 - .5 * i, MP - (MP - PY) * (i + 1) / 9 - .03, (SZ0 + SZ1) / 2), (.42, .05, 1.42), "drewno", odc(SZARE))
for z in (SZ0 + .02, SZ1 - .02): m.belka((-11.9, MP - .1, z), (-16.1, PY - .02, z), .07, .26, "drewno", odc(SZARE))
m.belka((-11.9, MP + .85, SZ1), (-16.1, PY + .95, SZ1), .06, .09, "drewno", odc(SZARE)); [m.klocek((x, y / 2 + yd / 2, SZ1), (.08, y - yd, .08), "drewno", odc(SZARE)) for x, y, yd in ((-12, MP + .85, 0), (-16.1, PY + .95, -1.4))]
for i in range(27): m.klocek((-16.1 - .225 * (i + .5), PY - .03, (SZ0 + SZ1) / 2), (.21, .06, 1.56), "drewno", odc((.44, .41, .35), .18), bez="-y")
for z in (SZ0 + .1, SZ1 - .1): m.klocek((-19.1, PY - .15, z), (6.1, .18, .12), "drewno", odc(SZARE), krok=2)
for x in (-16.3, -19.1, -21.9): m.walec((x, -1.5, SZ1 + .05), (x, PY + .75, SZ1 + .05), .13, .125, 9, "drewno", odc((.30, .26, .20)))
szyld(m, (-11.2, MP + 1.35, MZ + 2.0), 1.3, .325, -90, (0, 128, 512, 256)); m.klocek((-11.27, MP + .75, MZ + 2.0), (.09, 1.6, .09), "drewno", odc(SZARE))

# ================= motorówka do wożenia załóg (ok. 9 m); przodem w −X, początek na linii wody =================
b = Siatka("LODZ"); NS = 18
def zebro(t):   # t 0 dziób … 1 rufa: x, szerokość i wysokość burty, obło, stępka
    x = -4.6 + 9.1 * t; sz = 1.32 * (1 - (1 - min(1, t / .55)) ** 2.3) ** .75 * (1 - .10 * max(0, t - .6) / .4); bu = 1.02 + .42 * (1 - t) ** 2.2
    ob = sz * (.62 + .30 * min(1, t / .5)); ho = .02 + .55 * (1 - min(1, t / .45)) ** 2; ki = -.52 + 1.15 * (1 - min(1, t / .16)) ** 2 + .18 * t
    return x, [(0, ki), (ob * .55, ki + (ho - ki) * .55), (ob, ho), (ob + (sz - ob) * .55, (ho + bu) / 2 - .02), (sz, bu)]
Z = [zebro(i / NS) for i in range(NS + 1)]
for (xa, pa), (xb, pb) in zip(Z, Z[1:]):
    for j in range(4):
        for zn in (-1, 1):
            q = [(xa, pa[j][1], zn * pa[j][0]), (xb, pb[j][1], zn * pb[j][0]), (xb, pb[j + 1][1], zn * pb[j + 1][0]), (xa, pa[j + 1][1], zn * pa[j + 1][0])]
            if zn < 0: q = [q[1], q[0], q[3], q[2]]
            b.sciana(q, "farba", NAVY if j > 1 else (.32, .12, .09), krok=1, gladka=True)
    if xa < -1.75:       # pokład dziobowy
        q = [(xa, pa[4][1], -pa[4][0]), (xa, pa[4][1], pa[4][0]), (xb, pb[4][1], pb[4][0]), (xb, pb[4][1], -pb[4][0])]; b.sciana(q, "farba", (.30, .34, .37), krok=1)
    else:
        for zn in (-1, 1):   # półpokład i wnętrze burty
            w = .20
            q = [(xa, pa[4][1], zn * (pa[4][0] - w)), (xa, pa[4][1], zn * pa[4][0]), (xb, pb[4][1], zn * pb[4][0]), (xb, pb[4][1], zn * (pb[4][0] - w))]
            b.sciana(q if zn > 0 else [q[1], q[0], q[3], q[2]], "drewno", odc((.45, .33, .20)), krok=1)
            q = [(xa, .14, zn * (pa[4][0] - w)), (xb, .14, zn * (pb[4][0] - w)), (xb, pb[4][1], zn * (pb[4][0] - w)), (xa, pa[4][1], zn * (pa[4][0] - w))]
            b.sciana([q[1], q[0], q[3], q[2]] if zn > 0 else q, "farba", BIALY, krok=1)
        b.sciana([(xa, .14, -1.1), (xa, .14, 1.1), (xb, .14, 1.1), (xb, .14, -1.1)], "drewno", odc((.40, .34, .26)), krok=1)
    for zn in (-1, 1): b.belka((xa, pa[4][1] - .06, zn * (pa[4][0] + .02)), (xb, pb[4][1] - .06, zn * (pb[4][0] + .02)), .06, .10, "drewno", odc((.45, .33, .20)))   # listwa odbojowa
xr, pr = Z[-1]
for zn in (-1, 1): b.sciana([(xr, pr[0][1], 0), (xr, pr[2][1], zn * -pr[2][0]), (xr, pr[4][1], zn * -pr[4][0]), (xr, pr[4][1], 0)][::zn], "farba", NAVY); b.sciana([(xr - .05, .14, 0), (xr - .05, .14, zn * pr[4][0]), (xr - .05, pr[4][1], zn * pr[4][0]), (xr - .05, pr[4][1], 0)][::zn], "farba", BIALY)
b.klocek((xr - .02, pr[4][1] + .02, 0), (.12, .05, 2 * pr[4][0]), "drewno", odc((.45, .33, .20)))
xg = -1.75; bg = 1.10
b.dwustronna([(xg, .14, 1.2), (xg, .14, -1.2), (xg, bg + .03, -1.2), (xg, bg + .03, 1.2)], "farba", BIALY)     # gródź kabiny
for z in (-1.12, -.38, .38, 1.12): b.belka((xg - .05, bg, z), (xg + .18, 1.80, z * .92), .045, .045, "drewno", odc((.45, .33, .20)))       # wiatrochron
for y in (0, 1): b.belka((xg - .05 + .23 * y, bg + .70 * y, -1.14 + .09 * y), (xg - .05 + .23 * y, bg + .70 * y, 1.14 - .09 * y), .05, .05, "drewno", odc((.45, .33, .20)))
b.klocek((1.0, .42, 0), (1.5, .56, .72), "farba", (.30, .34, .37)); [b.klocek((.6 + .4 * i, .71, 0), (.05, .02, .6), "metal", CZARNY) for i in range(3)]          # skrzynia silnika
for zn in (-1, 1):
    b.klocek((1.35, .52, zn * .87), (4.6, .05, .38), "drewno", odc((.45, .33, .20))); b.klocek((1.35, .32, zn * .70), (4.6, .36, .03), "farba", BIALY)
b.klocek((-1.1, .62, .55), (.25, .95, .42), "farba", (.30, .34, .37)); k = b.w((-.92, 1.05, .55), 0, Matrix.Rotation(math.radians(70), 3, "Z"))      # sterówka
for i in range(16): a0, a1 = i * math.pi / 8, (i + 1) * math.pi / 8; k.belka((.19 * math.cos(a0), 0, .19 * math.sin(a0)), (.19 * math.cos(a1), 0, .19 * math.sin(a1)), .022, .022, "drewno", BRAZ)
for a in (0, 1.05, 2.09): k.belka((.18 * math.cos(a), 0, .18 * math.sin(a)), (-.18 * math.cos(a), 0, -.18 * math.sin(a)), .015, .015, "metal", STAL)
for x in (-.5, 2.2, 3.6): b.walec((x, .35, -1.42), (x, .80, -1.42), .09, .09, 10, "plotno", (.45, .40, .30))      # odbijacze od strony pomostu
b.walec((-3.7, 1.32, 0), (-3.7, 1.50, 0), .05, .06, 10, "metal", STAL); b.walec((4.35, 1.05, 0), (4.35, 2.1, 0), .018, .012, 6, "drewno", BIALY)
b.dwustronna([(4.36, 1.72, 0), (4.95, 1.68, .05), (4.95, 2.02, .06), (4.36, 2.06, 0)], "druk", (1, 1, 1), uv=druk(512, 256, 998, 512))

# ================= biuro kapitana portu: drewniany dom po Japończykach =================
o = Siatka("BIURO", (44, G, 32), 90); BX, BZ, BH, PD = 5., 3.2, 2.9, .45      # przód (weranda) w lokalne −Z → świat −X (laguna)
D = (.56, .55, .47)
def szalunek(p, q, otw):   # ściana z poziomych desek od p do q (x, z), otwory (u0, u1, y0, y1)
    L_ = math.dist(p, q); ex, ez = (q[0] - p[0]) / L_, (q[1] - p[1]) / L_; nx, nz = -ez, ex; y = 0
    while y < BH - .01:
        u = [0.]; [u.extend((a, c)) for a, c, y0, y1 in sorted(otw) if y0 - .01 <= y + .09 <= y1]; u.append(L_)
        for a, c in zip(u[::2], u[1::2]):
            if c - a > .02: P0 = lambda t, yy, w: (p[0] + ex * t + nx * w, PD + yy, p[1] + ez * t + nz * w); o.sciana([P0(a, y, .03), P0(c, y, .03), P0(c, y + .185, 0), P0(a, y + .185, 0)][::1], "drewno", odc(D, .10), krok=1.2, wzdluz=True)
        y += .18
    for a, c, y0, y1 in otw:
        P0 = lambda t, yy, w: (p[0] + ex * t + nx * w, PD + yy, p[1] + ez * t + nz * w)
        o.sciana([P0(a, y0, -.05), P0(c, y0, -.05), P0(c, y1, -.05), P0(a, y1, -.05)], "szklo" if y0 > .1 else "drewno", CZARNY if y0 > .1 else BRAZ)
        for A, B_ in ((P0(a, y0, .03), P0(a, y1, .03)), (P0(c, y0, .03), P0(c, y1, .03)), (P0(a - .06, y1, .03), P0(c + .06, y1, .03)), (P0(a - .06, y0, .03), P0(c + .06, y0, .03))): o.belka(A, B_, .10, .06, "drewno", odc(BIALY))
        if y0 > .1: o.belka(P0((a + c) / 2, y0, -.02), P0((a + c) / 2, y1, -.02), .04, .04, "drewno", BIALY); o.belka(P0(a, (y0 + y1) / 2, -.02), P0(c, (y0 + y1) / 2, -.02), .04, .04, "drewno", BIALY)
szalunek((BX, -BZ), (-BX, -BZ), [(1.0, 2.3, .9, 2.1), (4.5, 5.5, 0, 2.1), (7.4, 8.7, .9, 2.1)]); szalunek((-BX, BZ), (BX, BZ), [(1.2, 2.4, .9, 2.1), (7.2, 8.4, .9, 2.1)])
szalunek((-BX, -BZ), (-BX, BZ), [(2.5, 3.9, .9, 2.1)]); szalunek((BX, BZ), (BX, -BZ), [(2.5, 3.9, .9, 2.1)])
KAL = 2.1       # wysokość kalenicy nad ścianą
for zn in (-1, 1):
    a, c = (-BX - .5, PD + BH - .22, zn * (BZ + .55)), (BX + .5, PD + BH - .22, zn * (BZ + .55)); g0, g1 = (c[0], PD + BH + KAL, 0), (a[0], PD + BH + KAL, 0)
    q = [c, a, g1, g0] if zn < 0 else [a, c, g0, g1]; U = [(0, 0), (20.4, 0), (20.4, 8.2), (0, 8.2)]
    o.sciana(q, "blacha", (.46, .36, .28), uv=U, krok=.8); o.sciana([(x, y - .05, z) for x, y, z in (q[1], q[0], q[3], q[2])], "drewno", (.30, .25, .19), krok=.8)
    x = zn * BX; KH = KAL - .1
    for i in range(12):     # szczyt z desek
        y0, y1 = KH * i / 12, KH * (i + 1) / 12; w0, w1 = BZ * (1 - y0 / KH), BZ * (1 - y1 / KH)
        o.sciana([(x + zn * .03, PD + BH + y0, zn * w0), (x + zn * .03, PD + BH + y0, -zn * w0), (x, PD + BH + y1, -zn * w1), (x, PD + BH + y1, zn * w1)], "drewno", odc(D, .10), krok=1.2, wzdluz=True)
o.klocek((0, PD - .06, 0), (2 * BX, .12, 2 * BZ), "drewno", SZARE); wz = -BZ - 1.0
for i in range(13): o.klocek((0, PD - .03, -BZ - .15 * (i + .5)), (2 * BX, .05, .144), "drewno", odc(SZARE), krok=1.2, bez="-y")
for x in (-4.9, -1.7, 1.7, 4.9): o.klocek((x, PD + 1.2, -BZ - 1.85), (.11, 2.4, .11), "drewno", odc(BIALY)); o.klocek((x, .2, -BZ - 1.85), (.2, .42, .2), "beton", (1, 1, 1)); o.klocek((x, .2, BZ - .2), (.2, .42, .2), "beton", (1, 1, 1)); o.klocek((x, .2, 0), (.2, .42, .2), "beton", (1, 1, 1))
o.klocek((0, PD + 2.42, -BZ - 1.85), (10, .14, .10), "drewno", odc(BIALY), krok=1.2)
q = [(5.4, PD + 2.46, -BZ - 2.1), (-5.4, PD + 2.46, -BZ - 2.1), (-5.4, PD + BH + .02, -BZ), (5.4, PD + BH + .02, -BZ)]; o.sciana(q, "blacha", (.46, .36, .28), uv=[(0, 0), (20, 0), (20, 4), (0, 4)], krok=.8); o.sciana([(x, y - .04, z) for x, y, z in (q[1], q[0], q[3], q[2])], "drewno", (.30, .25, .19), krok=.8)
for x0, x1 in ((-4.9, -1.7), (1.7, 4.9)): o.belka((x0, PD + .9, -BZ - 1.85), (x1, PD + .9, -BZ - 1.85), .08, .06, "drewno", odc(BIALY)); [o.klocek((x0 + (x1 - x0) * (i + 1) / 9, PD + .45, -BZ - 1.85), (.035, .9, .035), "drewno", odc(BIALY)) for i in range(8)]
for i in range(2): o.klocek((0, .14 + .16 * i, -BZ - 2.45 + .28 * i), (1.6, .05, .30), "drewno", odc(SZARE))
szyld(o, (0, PD + 2.62, -BZ - 1.93), 2.3, .5, 0, (512, 0, 1024, 128))

# ================= baraki zamknięte, hangar warsztatowy =================
br = Siatka("BARAKI")
for x, z in ((106, -34), (106, -22), (106, -10), (106, 60)): quonset(br.w((x, G + .25, z)), n=20)
quonset(br.w((38, G + .05, -46), 90), R=6.1, L=24.4, okap=0, drzwi=(-2.6, 2.6, 0, 3.9), n=26)

# ================= namioty piramidowe 16 × 16 stóp z podwiniętymi bokami =================
n_ = Siatka("NAMIOTY")
def namiot(s):
    a, hs, hm = 2.44, 1.45, 3.4
    for i in range(16): s.klocek((-2.44 + .305 * (i + .5), .12, 0), (.295, .04, 4.88), "drewno", odc(SZARE), krok=1.2, bez="-y")
    s.klocek((0, .05, 0), (4.8, .1, 4.8), "drewno", (.2, .18, .15), krok=5)
    for i in range(4):
        k = s.w((0, 0, 0), 90 * i); N = 8     # dach: płótno zwisa między krokwiami
        for j in range(N):
            for l in range(5):
                def pkt(u, v): f = math.sin(math.pi * u) * .10 * math.sin(math.pi * min(1, v * 1.1)); w = a + .12; r = (1 - v) * w + v * .16; return (r * (2 * u - 1), hs + (hm - hs) * v - f, -r)
                q = [pkt((j + 1) / N, l / 5), pkt(j / N, l / 5), pkt(j / N, (l + 1) / 5), pkt((j + 1) / N, (l + 1) / 5)]; U = [(u * 3.3, v * 2.2) for u, v in (((j + 1) / N, l / 5), (j / N, l / 5), (j / N, (l + 1) / 5), ((j + 1) / N, (l + 1) / 5))]
                k.sciana(q, "plotno", PLOTNO, uv=U, gladka=True); k.sciana([q[1], q[0], q[3], q[2]], "plotno", tuple(c * .9 for c in PLOTNO), uv=[U[1], U[0], U[3], U[2]], gladka=True)
        k.walec((-a - .1, hs - .10, -a - .10), (a + .1, hs - .10, -a - .10), .085, .085, 7, "plotno", PLOTNO)     # zwinięta ściana
        k.klocek((a, hs / 2, -a), (.06, hs, .06), "drewno", odc(SZARE)); k.klocek((0, hs / 2, -a), (.05, hs, .05), "drewno", odc(SZARE))
        for u in (-1, 0, 1): k.belka((a * u, hs, -a - .1), (a * u * 1.25, .02, -a - 1.5), .012, .012, "drewno", (.55, .50, .38), 9)
    s.klocek((0, 1.7, 0), (.08, 3.3, .08), "drewno", odc(SZARE))
    for x, z in ((-1.7, -.9), (1.7, -.9), (-1.7, 1.25), (1.7, 1.25)):      # prycze
        s.klocek((x, .55, z), (.68, .03, 1.9), "plotno", (.42, .40, .27)); s.klocek((x, .61, z - .05), (.62, .06, 1.5), "plotno", (.23, .25, .20)); s.klocek((x, .62, z + .75), (.45, .10, .3), "plotno", BIALY)
        for e in (-.8, 0, .8): s.belka((x - .32, .14, z + e), (x + .32, .53, z + e), .035, .035, "drewno", odc(JASNE)); s.belka((x + .32, .14, z + e), (x - .32, .53, z + e), .035, .035, "drewno", odc(JASNE))
        s.klocek((x * .55, .30, z - .7), (.42, .32, .7), "metal", (.20, .22, .13))
for x, z, k in ((100, 78, 3), (109, 79, -4), (118, 77, 2), (101, 89, -3), (110, 90, 5), (119, 88, -2)): namiot(n_.w((x, G, z), k))

# ================= drobiazgi: beczki, skrzynie, drogowskaz, maszt, słupy, worki, ławka =================
d = Siatka("DROBIAZGI")
def beczka(s, x, y, z, kat=0, lezy=False, kol=(.23, .25, .14)):
    k = s.w((x, y, z), kat, Matrix.Rotation(math.pi / 2, 3, "X") if lezy else None)
    for i in range(3): k.walec((0, .295 * i, 0), (0, .295 * i + .295, 0), .285, .285, 18, "metal", kol, False)
    for y_ in (.01, .295, .59, .875): k.walec((0, y_ - .012, 0), (0, y_ + .012, 0), .298, .298, 18, "metal", tuple(c * .8 for c in kol), False)
    for y_, zn in ((.86, 1), (.02, -1)): k.walec((0, y_ - .005, 0), (0, y_, 0), .285, .285, 18, "metal", tuple(c * .9 for c in kol)); 
    k.walec((.17, .86, 0), (.17, .885, 0), .035, .035, 8, "metal", STAL)
def skrzynia(s, x, y, z, w, hh, g, kat=0):
    k = s.w((x, y, z), kat); n = max(2, round(hh / .12))
    for i in range(n): k.klocek((0, hh * (i + .5) / n, 0), (w - .04, hh / n - .008, g - .04), "drewno", odc(JASNE))
    for e in (-1, 1):
        for f in (-1, 1): k.klocek((e * (w / 2 - .06), hh / 2, f * (g / 2 - .01)), (.09, hh, .022), "drewno", odc(JASNE))
    if w > .8: k.sciana([(w * .32, hh * .35, -g / 2 - .023), (-w * .32, hh * .35, -g / 2 - .023), (-w * .32, hh * .35 + w * .08, -g / 2 - .023), (w * .32, hh * .35 + w * .08, -g / 2 - .023)], "druk", (.9, .85, .75), uv=druk(0, 704, 512, 768))
for i in range(4):
    for j in range(3): beczka(d, 60.5 + .62 * i, G, 66 + .63 * j + (.05 if i % 2 else 0), los.uniform(0, 360))
for i in range(3): beczka(d, 60.8 + .62 * i, G + .885, 66.3 + .5 * (i % 2), los.uniform(0, 360))
szyld(d, (59.2, G + 1.25, 66.2), 1.2, .30, 90, (512, 128, 1024, 256), slup=True)
for x, z, w, hh, g, k, y in ((-30, 58.6, 1.1, .7, .8, 4, 0), (-31.3, 58.7, .9, .6, .7, -7, 0), (-30.3, 58.7, .8, .5, .6, 12, .7), (-58, 58.5, 1.2, .8, .8, -3, 0)): skrzynia(d, x, MP + y, z, w, hh, g, k)
for i in range(3): beczka(d, -56 + .65 * i, MP, 58.4, los.uniform(0, 360), kol=(.30, .13, .09))
for x, z, w, hh, g, k, y in ((74.6, 45.4, 1.2, .75, .8, 14, 0), (74.4, 46.6, .9, .6, .7, -8, 0), (74.6, 45.5, .7, .5, .6, 30, .75)): skrzynia(d, x, G + y, z, w, hh, g, k)
dx, dzz = 70.2, 50.4      # drogowskaz przy ścieżce na molo
d.klocek((dx, G + 1.5, dzz), (.12, 3.0, .12), "drewno", odc(SZARE))
for i, (kurs, dl) in enumerate(((319, 1.25), (64, 1.6), (54, 1.7), (271, 1.15), (293, 1.5))):   # TOKIO, Pearl Harbor, San Francisco, Truk, Kwajalein: kursy ortodromy
    y = G + 2.85 - .27 * i; a = math.radians(kurs); k = d.w((dx + math.sin(a) * dl * .42, y, dzz - math.cos(a) * dl * .42), 90 - kurs)      # lokalne +X = kierunek
    k.klocek((0, 0, 0), (dl, .20, .03), "drewno", odc(SZARE))
    for zn in (-1, 1): q = [(zn * dl * .47, -.09, zn * -.017), (-zn * dl * .47, -.09, zn * -.017), (-zn * dl * .47, .09, zn * -.017), (zn * dl * .47, .09, zn * -.017)]; k.sciana(q, "druk", (1, 1, 1), uv=druk(0, 256 + 64 * i, 512, 320 + 64 * i))
    k.sciana([(dl / 2, -.10, .015), (dl / 2 + .14, 0, 0), (dl / 2 + .14, 0, 0), (dl / 2, .10, .015)], "drewno", SZARE); k.sciana([(dl / 2 + .14, 0, 0), (dl / 2, -.10, -.015), (dl / 2, .10, -.015), (dl / 2 + .14, 0, 0)], "drewno", SZARE)
FX, FZ = 54., 45.     # maszt flagowy
d.walec((FX, G, FZ), (FX, G + 11, FZ), .07, .035, 9, "farba", BIALY, krok=1.6); d.klocek((FX, G + .1, FZ), (.9, .24, .9), "beton", (1, 1, 1))
for i in range(12):     # flaga 48 gwiazd w pasacie (wiatr z ok. 70°): powiewa na zachód-południowy zachód
    def fl(t, v): f = .16 * t * math.sin(t * 8.5 + v * .7); a = math.radians(250); c, e = math.sin(a), -math.cos(a); return (FX + c * 2.5 * t - e * f + c * .07, G + 10.8 - 1.32 * (1 - v) - .22 * t * t, FZ + e * 2.5 * t + c * f + e * .07)
    a0, a1 = i / 12, (i + 1) / 12; ob_ = druk(512, 256, 998, 512); U = lambda t: ob_[0][0] + (ob_[1][0] - ob_[0][0]) * t
    d.dwustronna([fl(a0, 0), fl(a1, 0), fl(a1, 1), fl(a0, 1)], "druk", (1, 1, 1), uv=[(U(a0), ob_[0][1]), (U(a1), ob_[0][1]), (U(a1), ob_[2][1]), (U(a0), ob_[2][1])], gladka=True)
for i in range(-3, 9):  # bielone kamienie dookoła
    a = i * math.pi / 6; d.walec((FX + 1.5 * math.cos(a), G - .05, FZ + 1.5 * math.sin(a)), (FX + 1.5 * math.cos(a), G + .16, FZ + 1.5 * math.sin(a)), .17, .10, 7, "koral", (1, 1, 1))
def slup(s, x, z): s.walec((x, G - .2, z), (x, G + 7, z), .13, .10, 8, "drewno", odc((.30, .26, .20)), krok=1.6); s.klocek((x, G + 6.6, z), (.09, .11, 1.3), "drewno", odc(SZARE)); [s.walec((x, G + 6.65, z + e), (x, G + 6.78, z + e), .03, .03, 6, "farba", (.35, .5, .42)) for e in (-.55, .55)]
SL = [(66, 57), (76.3, 33.5), (92, 31), (96, 12), (96, -14), (96, -40)]
for x, z in SL: slup(d, x, z)
d.belka((66, G + 4.0, 57), (66, G + 4.25, 58.1), .06, .06, "drewno", odc(SZARE)); lampa(d, 66, G + 3.65, 58.05, G + 4.22)      # lampa przy wejściu na molo
lampa(d, 76.1, G + 2.75, 40, G + 3.12)      # lampa nad drzwiami baraku odpraw
for (xa, za), (xb, zb) in zip(SL, SL[1:]):
    for e in (-.55, .55):
        pt = [(xa + (xb - xa) * t / 8, G + 6.78 - .8 * 4 * t / 8 * (1 - t / 8), za + (zb - za) * t / 8 + e) for t in range(9)]
        for p, q in zip(pt, pt[1:]): d.belka(p, q, .013, .013, "metal", CZARNY, 9)
def worek(s, x, y, z, kat):      # worek z piaskiem: spłaszczony, zaokrąglony klocek
    k = s.w((x, y, z), kat); kol = odc((.52, .46, .33), .12)
    for i in range(6):
        for j in range(4):
            def pt(u, v): a = v * math.pi * 2; w = math.sin(math.pi * min(.97, max(.03, u))) ** .35; return ((u - .5) * .56, .085 + .085 * math.sin(a) * w, .15 * math.cos(a) * w)
            q = [pt(i / 6, (j + 1) / 4), pt((i + 1) / 6, (j + 1) / 4), pt((i + 1) / 6, j / 4), pt(i / 6, j / 4)]; k.sciana(q, "plotno", kol, gladka=True)
for w_ in range(5):     # schron przy biurze: łuk z worków
    for i in range(15): a = math.radians(-100 + 200 * (i + .5 * (w_ % 2)) / 15); worek(d, 57.5 + 2.4 * math.cos(a), G + .15 * w_, 22 + 2.4 * math.sin(a), 90 - math.degrees(a))
for x in (72.6,):       # ławka na dworze pod barakiem
    for i in range(2): d.klocek((x, G + .44, 34.6 + .17 * i), (1.9, .04, .16), "drewno", odc(SZARE))
    for e in (-.75, .75): d.klocek((x + e, G + .21, 34.7), (.05, .42, .3), "drewno", odc(SZARE))

# ================= łazik ćwierćtonowy przy ścieżce (bryła wg proporcji Willysa MB: 3,33 × 1,57 m, rozstaw osi 2,03 m) =================
def lazik(s):
    """Przód w −X, y = 0 na gruncie."""
    F, C, Y0 = (.21, .23, .13), (.10, .10, .09), .42; B = .76
    def bok(p):       # burta z wielokąta trapezów (x0, x1, y0a, y0b, y1a, y1b)
        for x0, x1, a0, b0, a1, b1 in p:
            for zn in (-1, 1):
                q = [(x0, a0, zn * B), (x1, b0, zn * B), (x1, b1, zn * B), (x0, a1, zn * B)]; s.dwustronna(q if zn > 0 else [q[1], q[0], q[3], q[2]], "metal", F)
    bok([(-.42, -.30, .45, .45, .98, .92), (-.30, .02, .45, .45, .92, .62), (.02, .52, .45, .45, .62, .62), (.52, .70, .45, .45, .62, .90), (.70, 1.62, .88, .88, .90, .92), (.62, .70, .45, .88, .75, .90), (1.38, 1.62, .55, .55, .88, .88)])
    s.klocek((.60, .44, 0), (2.04, .04, 1.52), "metal", F); s.klocek((1.62, .72, 0), (.04, .44, 1.52), "metal", F); s.klocek((-.42, .72, 0), (.04, .54, 1.50), "metal", F)
    for zn in (-1, 1): s.klocek((1.05, .74, zn * .60), (1.12, .30, .32), "metal", F)       # nadkola tylne
    # maska i chłodnica
    q = [(-1.52, .98, -.44), (-1.52, .98, .44), (-.42, 1.0, .56), (-.42, 1.0, -.56)]; s.sciana(q, "metal", F, gladka=True)
    for zn in (-1, 1): q = [(-1.52, .56, zn * .44), (-.42, .56, zn * .56), (-.42, 1.0, zn * .56), (-1.52, .98, zn * .44)]; s.sciana(q if zn > 0 else [q[1], q[0], q[3], q[2]], "metal", F)
    s.klocek((-1.53, .77, 0), (.04, .44, .92), "metal", F)
    for i in range(9): s.klocek((-1.552, .78, -.20 + .05 * i), (.006, .32, .024), "metal", (.03, .03, .03))
    for zn in (-1, 1): s.walec((-1.54, .83, zn * .34), (-1.59, .83, zn * .34), .095, .09, 14, "farba", (.75, .75, .68)); s.klocek((-1.10, .80, zn * .62), (.80, .035, .32), "metal", F); s.sciana([(-1.50, .60, zn * .62 + .16), (-1.50, .60, zn * .62 - .16), (-1.50, .80, zn * .62 - .16), (-1.50, .80, zn * .62 + .16)][::-1], "metal", F); s.belka((-.72, .80, zn * .62), (-.44, .56, zn * .62), .30, .03, "metal", F)
    s.klocek((-1.68, .52, 0), (.07, .12, 1.45), "metal", F); s.klocek((1.70, .52, 0), (.07, .12, .5), "metal", F)
    for zn in (-1, 1): s.klocek((0, .46, zn * .34), (3.3, .10, .07), "metal", C)
    # szyba, siedzenia, kierownica
    for z in (-.70, 0, .70): s.belka((-.38, .98, z), (-.22, 1.52, z), .035, .035, "metal", F)
    for x, y in ((-.38, .99), (-.22, 1.52)): s.belka((x, y, -.72), (x, y, .72), .035, .045, "metal", F)
    for z in (-.36, .36): s.klocek((.30, .68, z), (.44, .10, .46), "plotno", (.34, .34, .22)); s.klocek((.55, .95, z), (.09, .44, .46), "plotno", (.34, .34, .22), R=Matrix.Rotation(-.15, 3, "Z"))
    s.klocek((1.32, .74, 0), (.40, .09, .84), "plotno", (.34, .34, .22)); s.belka((-.32, .72, .36), (-.02, 1.02, .36), .03, .03, "metal", C); k = s.w((-.02, 1.02, .36), 0, Matrix.Rotation(math.radians(45), 3, "Z"))
    for i in range(14): a0, a1 = i * math.pi / 7, (i + 1) * math.pi / 7; k.belka((.20 * math.cos(a0), 0, .20 * math.sin(a0)), (.20 * math.cos(a1), 0, .20 * math.sin(a1)), .022, .022, "metal", C)
    k.belka((-.19, 0, 0), (.19, 0, 0), .018, .018, "metal", C); k.belka((0, 0, -.19), (0, 0, .19), .018, .018, "metal", C)
    def kolo(x, y, z, os_x=False):
        P0 = (lambda d, r, a: (x + d, y + r * math.sin(a), z + r * math.cos(a))) if os_x else (lambda d, r, a: (x + r * math.cos(a), y + r * math.sin(a), z + d))
        prof = [(-.085, .22), (-.085, .32), (-.055, .365), (.055, .365), (.085, .32), (.085, .22)]; n = 18
        for i in range(n):
            a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
            for (d0, r0), (d1, r1) in zip(prof, prof[1:]): q = [P0(d0, r0, a0), P0(d0, r0, a1), P0(d1, r1, a1), P0(d1, r1, a0)]; s.dwustronna(q, "metal", (.045, .045, .042), gladka=True)
        for d in (-.05, .05): e = (x + d - .012 * (1 if d > 0 else -1), y, z) if os_x else (x, y, z + d - .012 * (1 if d > 0 else -1)); g = (x + d, y, z) if os_x else (x, y, z + d); s.walec(e, g, .225, .225, 14, "metal", F)
    for x in (-1.10, .93):
        for zn in (-1, 1): kolo(x, .355, zn * .625)
    kolo(1.76, .78, .22, True); s.klocek((1.76, .72, -.42), (.16, .42, .30), "metal", (.24, .26, .15))      # koło zapasowe i kanister
    s.klocek((1.05, .97, .10), (.5, .26, .7), "drewno", (.62, .50, .33))                               # skrzynia na tylnym siedzeniu
jp = Siatka("LAZIK", (66.7, G, 42.6), 62); lazik(jp)

# ================= ścieżki z tłuczonego koralu, płyty placu, pochylnia =================
s = Siatka("NAWIERZCHNIA")
def falisty(t): return .09 * math.sin(t * 1.7) + .06 * math.sin(t * 4.3 + 1) + .035 * math.sin(t * 9.7 + 2)
def droga(pkt, sz):
    """Wstęga o nierównych brzegach wzdłuż łamanej."""
    P = []
    for (ax, az), (bx, bz) in zip(pkt, pkt[1:]):
        dl = math.hypot(bx - ax, bz - az); n = max(1, round(dl / .35)); P += [(ax + (bx - ax) * i / n, az + (bz - az) * i / n) for i in range(n)]
    P.append(pkt[-1]); kr = []
    for i, (x, z) in enumerate(P):
        a, b_ = P[max(0, i - 1)], P[min(len(P) - 1, i + 1)]; l = math.hypot(b_[0] - a[0], b_[1] - a[1]); nx, nz = -(b_[1] - a[1]) / l, (b_[0] - a[0]) / l; w = sz / 2
        kr.append([(x + nx * e * (w + (falisty(x * 1.3 + z * 1.1 + 9 * (e > 0)) if abs(e) >= 1 else 0)), z + nz * e * w) for e in (-1.35, -1, -.5, 0, .5, 1, 1.35)])
    WYS = (-.55, 0, .035, .05, .035, 0, -.55)     # skarpa sięga pod grunt: przy plaży teren jest niżej niż droga
    for A, B_ in zip(kr, kr[1:]):
        for j in range(6):
            q = [(A[j][0], G + WYS[j], A[j][1]), (B_[j][0], G + WYS[j], B_[j][1]), (B_[j + 1][0], G + WYS[j + 1], B_[j + 1][1]), (A[j + 1][0], G + WYS[j + 1], A[j + 1][1])][::-1]
            b0 = 1 if 0 < j < 5 else .74; s.sciana(q, "koral", (.96 * b0, .95 * b0, .92 * b0 ** 1.3), uv=[(x / 3, z / 3) for x, _, z in q], gladka=True, krok=2)
    for P0, P1 in zip(pkt, pkt[1:]):      # kamienie koralu wykruszone na pobocze
        dl = math.dist(P0, P1); ux, uz = (P1[0] - P0[0]) / dl, (P1[1] - P0[1]) / dl
        for i in range(int(dl * 2.4)):
            t, e, r = los.uniform(0, dl), los.choice((-1, 1)) * (sz / 2 + los.uniform(-.25, .35)), los.uniform(.025, .085)
            x, z = P0[0] + ux * t - uz * e, P0[1] + uz * t + ux * e; c = los.uniform(.75, 1)
            s.walec((x, G - .06, z), (x + los.uniform(-.02, .02), G + .03 + r * .6, z), r * 1.15, r * .6, 5, "koral", (c, c * .98, c * .93))
droga([(75.2, 40), (72.5, 42.5), (68.5, 52), (65.5, 58), (61.5, 60)], 2.6); droga([(68.8, 51), (63, 40), (57, 30), (50, 20)], 2.4); droga([(66, 58.5), (80, 66), (97, 68.5), (112, 68), (124, 70)], 2.6); droga([(97, 68.5), (97.5, 40), (97.5, 0), (97.5, -40)], 3.4); droga([(97.5, 8), (80, 8), (66, 6)], 3.4)
for i in range(10):
    for j in range(8): x, z = 8 + 6 * i, -22 + 6 * j; s.klocek((x + 3, G - .5, z), (5.97, 1.2, 5.97), "beton", odc((.92, .92, .92), .05), krok=6, bez="-y")
r = Matrix.Rotation(math.radians(5.4), 3, "Z")
for i in range(4): [s.klocek((5.25 - 5.5 * i, G - .5, e), (5.47, 1.2, 6.97), "beton", odc((.90, .91, .89), .05), krok=6, bez="-y") for e in (-3.5, 3.5)]
for i in range(7): c = r @ siatka.V((-20 + 6.6 * i, 0, 0)); [s.klocek((c.x - 37, c.y + .29, e), (6.57, .5, 6.97), "beton", odc((.86, .87, .84), .06), krok=3.5, R=r) for e in (-3.5, 3.5)]

t0 = time.time(); siatki = [h, mp, m, b, o, br, n_, d, s, jp]; tab = tm
ob = {}
for q in siatki + [tab]: ob[q.nazwa] = q.obiekt()
ob["LODZ"].location = (0, 0, 0)
grunt = [(15, -120, G), (160, -120, G), (160, 80, G), (15, 80, G)]     # układ Blendera: (x, −z, y)
swiatlo_nieba([v for k, v in ob.items() if k != "LODZ"], grunt); swiatlo_nieba([ob["LODZ"]], [(0, 0, -99)] * 3 + [(1, 0, -99)])
print("światło", round(time.time() - t0, 1), "s;", {k: sum(len(p.vertices) - 2 for p in v.data.polygons) for k, v in ob.items()})
for v in bpy.data.objects: v.select_set(True)
bpy.ops.wm.save_as_mainfile(filepath="/tmp/baza.blend")
# do pliku gry materiały bez obrazów: gra zakłada własne po nazwie (Gra/BazaWizual.cs)
bpy.ops.export_scene.gltf(filepath=WY + "/BAZA.glb", export_format="GLB", export_image_format="NONE", export_vertex_color="NAME", export_vertex_color_name="Col", export_all_vertex_colors=False, export_yup=True, export_animations=False, export_tangents=False)
print(os.path.getsize(WY + "/BAZA.glb") / 1e6, "MB")
