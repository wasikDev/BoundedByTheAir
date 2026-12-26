# Niszczyciel typu Kagerō (Maikaze, stan z początku 1944): 118,5 × 10,8 m, zanurzenie 3,76 m. Okręt-cel z misji. Prosty model do oglądania z kilkuset metrów.
# Układ: dziób w −z, środek długości w z = 0, y = 0 na wodnicy (jak Sim/ObronaOkretu.cs); wymiary z w kodzie liczone od dziobu.
# Osobne węzły: KAGERO (kadłub), WIEZA127 i LUFY127 (wieża typu C; początek = oś obrotu na wysokości luf / oś podnoszenia luf).
# python3 kagero.py [podglad.png] (bpy 5.3) → game/assets/flota/KAGERO.glb
import bpy, os, sys, math
T = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, os.path.join(T, "../baza"))
import siatka
from siatka import Siatka
K = os.path.normpath(os.path.join(T, "../../../game/assets")); siatka.TEX = K + "/baza"
bpy.ops.wm.read_factory_settings(use_empty=True)
L, ZB = 118.5, 45.5                     # długość, koniec pokładu dziobowego
SZARY, JASNY, CIEMNY = (.135, .150, .158), (.175, .192, .200), (.050, .055, .060)
LINOLEUM, STAL, CZARNY, DNO = (.095, .048, .030), (.075, .082, .086), (.012, .012, .013), (.13, .028, .020)
OKNO, PLOTNO = (.008, .010, .012), (.42, .40, .34)
# miejsca dział w układzie gry: te same liczby co ObronaOkretu.NoweDziala (z − L/2)
WIEZE = [("A", 22.0, 0), ("X", 87.5, 180), ("Y", 99.5, 180)]


def interp(tab, t):
    for (a, x), (b, y) in zip(tab, tab[1:]):
        if t <= b: return x + (y - x) * (t - a) / (b - a)
    return tab[-1][1]


SZER = [(0, .05), (.02, .95), (.05, 1.85), (.1, 2.95), (.15, 3.75), (.2, 4.35), (.3, 5.1), (.4, 5.4), (.65, 5.4), (.8, 5.0), (.88, 4.45), (.94, 3.7), (.97, 2.9), (.99, 1.75), (1, .5)]
WODA = [(0, .03), (.02, .32), (.05, .75), (.1, 1.5), (.15, 2.35), (.2, 3.15), (.3, 4.55), (.4, 5.2), (.65, 5.25), (.8, 4.4), (.88, 3.3), (.94, 2.0), (.97, 1.15), (.99, .5), (1, .1)]
DZIOB = [(0, 7.2), (.06, 6.5), (.12, 6.0), (.2, 5.55), (.3, 5.25), (.4, 5.1)]
GLOWNY = [(0, 3.0), (.45, 2.75), (.7, 2.6), (1, 2.75)]
def yg(z): return interp(GLOWNY, z / L)
def yd(z): return interp(DZIOB, z / L)
def yp(z): return yd(z) if z < ZB else yg(z)


def nowa(nazwa): return Siatka(nazwa)


def kadlub(s):
    def p(z, y, yk, strona):
        t = z / L; u = max(-.5, y / yk)
        if yk > 4: k = max(0, min(1, (z - 30) / 14)); u2 = min(1, y / (yk + (yg(z) - yk) * k))   # przy uskoku pokładu burta jak za uskokiem
        else: u2 = u
        u2 = max(-.5, u2); h = interp(WODA, t) + (interp(SZER, t) - interp(WODA, t)) * u2 ** 1.5 if y > 0 else interp(WODA, t) * (1 + y * .12)
        dz = 2.3 * (1 - u) ** 1.35 * max(0, 1 - t / .3) ** 6 if t < .3 else -1.6 * (1 - u) * max(0, (t - .94) / .06) ** 2
        return (strona * h, y, z + dz)
    Z1 = [0, .8, 1.8, 3.2, 5, 7.5, 10.5, 14, 18, 23, 29, 35, 40.5, ZB]; Z2 = [ZB, 52, 60, 70, 80, 88, 95, 101, 106, 110, 113, 115, 116.8, 117.8, L]
    for st, yk in ((Z1, yd), (Z2, yg)):
        for a, b in zip(st, st[1:]):
            for zn in (1, -1):
                pas = [(-2.6, .12, DNO), (.12, .30, CIEMNY)] + [(i / 4, (i + 1) / 4, SZARY) for i in range(4)]
                for i, (lo, hi, kol) in enumerate(pas):
                    f = (lambda q, z, i=i: q if i < 2 else .30 + q * (yk(z) - .30))
                    q = [p(a, f(lo, a), yk(a), zn), p(b, f(lo, b), yk(b), zn), p(b, f(hi, b), yk(b), zn), p(a, f(hi, a), yk(a), zn)]
                    s.sciana(q if zn < 0 else q[::-1], "farba", kol, krok=20, gladka=True)
            kol = LINOLEUM if 14 < a < 108 else STAL
            s.sciana([p(a, yk(a), yk(a), -1), p(b, yk(b), yk(b), -1), p(b, yk(b), yk(b), 1), p(a, yk(a), yk(a), 1)], "farba", kol, krok=20)
    w = interp(SZER, ZB / L); s.sciana([(-w, yg(ZB), ZB), (w, yg(ZB), ZB), (w, yd(ZB), ZB), (-w, yd(ZB), ZB)], "farba", SZARY, krok=9)
    for zn in (-1, 1):
        def bok(z, y): return zn * (abs(p(z, y, yp(z), 1)[0]) + .02)
        for z in [12 + 2.2 * i for i in range(14)]: s.walec((bok(z, yd(z) - 1.15) - zn * .1, yd(z) - 1.15, z), (bok(z, yd(z) - 1.15) + zn * .01, yd(z) - 1.15, z), .17, .17, 8, "farba", OKNO)
        # kabel demagnetyzacyjny wzdłuż burty, kotwica, osłona śruby
        Z = [7, 14, 23, 35, 45]; [s.belka((bok(a, yd(a) - .5), yd(a) - .5, a), (bok(b, yd(b) - .5), yd(b) - .5, b), .12, .16, "farba", CIEMNY, krok=30) for a, b in zip(Z, Z[1:])]
        Z = [46, 60, 75, 88, 95, 100]; [s.belka((bok(a, yg(a) - .5) + zn * .03, yg(a) - .5, a), (bok(b, yg(b) - .5) + zn * .03, yg(b) - .5, b), .12, .16, "farba", CIEMNY, krok=30) for a, b in zip(Z, Z[1:])]
        s.klocek((bok(8.2, 5.0), 5.0, 8.2), (.35, 1.5, 1.0), "farba", CZARNY, krok=9)
        s.belka((bok(104, 1.2), 1.2, 104), (zn * 4.9, 1.2, 108), .14, .14, "farba", SZARY); s.belka((zn * 4.9, 1.2, 108), (bok(112, 1.2), 1.2, 112), .14, .14, "farba", SZARY)
        # reling: słupki i dwie linki
        for z0, z1 in ((2.0, ZB - .3), (ZB + 1, 116.5)):
            n = round((z1 - z0) / 2.6)
            for i in range(n):
                a, b = z0 + (z1 - z0) * i / n, z0 + (z1 - z0) * (i + 1) / n; xa, xb = [zn * (interp(SZER, q / L) - .12) for q in (a, b)]
                s.belka((xa, yp(a), a), (xa, yp(a) + 1.0, a), .05, .05, "farba", JASNY, krok=9)
                for h in (.5, 1.0): s.belka((xa, yp(a) + h, a), (xb, yp(b) + h, b), .035, .035, "farba", JASNY, krok=9)
    # dziób: łańcuchy, kabestany, falochron
    for zn in (-1, 1):
        s.belka((zn * .75, yd(8) + .06, 8), (zn * .75, yd(13) + .06, 13.2), .16, .12, "farba", CZARNY, krok=9); s.walec((zn * .75, yd(13.4), 13.4), (zn * .75, yd(13.4) + .9, 13.4), .42, .34, 10, "farba", SZARY)
        s.sciana([(0, yd(16), 15.6), (zn * 3.3, yd(18), 17.6), (zn * 3.3, yd(18) + .8, 17.6), (0, yd(16) + 1.0, 15.6)][::-zn], "farba", SZARY, krok=9)
        s.sciana([(0, yd(16), 15.65), (zn * 3.3, yd(18), 17.65), (zn * 3.3, yd(18) + .8, 17.65), (0, yd(16) + 1.0, 15.65)][::zn], "farba", SZARY, krok=9)
    s.walec((0, yd(1), 1.3), (0, yd(1) + 3.4, 1.0), .05, .035, 6, "farba", JASNY); s.walec((0, yg(116), 116.3), (0, yg(116) + 4.0, 117), .05, .035, 6, "farba", JASNY)


def blok(s, P, y, h, kol=SZARY, dach=STAL, zwez=1.0):
    """Nadbudówka z obrysu P (x, z) idącego w prawo od lewej-przedniej; zwez = skala dachu."""
    n = len(P); c = sum(q[1] for q in P) / n; G = [(x * zwez, c + (z - c) * zwez) for x, z in P]
    for i in range(n):
        (xa, za), (xb, zb), (xc, zc), (xd, zd) = P[i], P[(i + 1) % n], G[(i + 1) % n], G[i]
        s.sciana([(xb, y, zb), (xa, y, za), (xd, y + h, zd), (xc, y + h, zc)], "farba", kol, krok=9)
    for i in range(n // 2 - (n % 2 == 0)):   # dach z czworokątów między stronami
        a, b, d, e = G[i], G[i + 1], G[n - 2 - i], G[n - 1 - i]
        s.sciana([(x, y + h, z) for x, z in (a, e, d, b)], "farba", dach, krok=9)


def prost(z0, z1, w): return [(-w / 2, z0), (w / 2, z0), (w / 2, z1), (-w / 2, z1)]


def obly(z0, z1, w, r, n=8):   # przód zaokrąglony na głębokość r; symetryczny względem osi → dach z pasków w poprzek
    P = [(-w / 2 * math.cos(math.pi * i / n), z0 + r * (1 - math.sin(math.pi * i / n))) for i in range(n + 1)]
    return P + [(w / 2, z1), (-w / 2, z1)]


def blok_obly(s, z0, z1, w, r, y, h, kol=SZARY, dach=STAL, okna=False):
    P = obly(z0, z1, w, r); n = len(P)
    for i in range(n):
        (xa, za), (xb, zb) = P[i], P[(i + 1) % n]
        s.sciana([(xb, y, zb), (xa, y, za), (xa, y + h, za), (xb, y + h, zb)], "farba", kol, krok=9)
        if okna and (i < 8 or i in (8, 10)):
            seg = 1 if i < 8 else 3
            for j in range(seg):
                u0, u1 = (j + .13) / seg * (1 if i < 8 else .75) + (.25 if i == 10 else 0), (j + .87) / seg * (1 if i < 8 else .75) + (.25 if i == 10 else 0)
                nx, nz = (zb - za), -(xb - xa); d = math.hypot(nx, nz); nx, nz = nx / d * .03, nz / d * .03
                A, B = (xa + (xb - xa) * u0 + nx, za + (zb - za) * u0 + nz), (xa + (xb - xa) * u1 + nx, za + (zb - za) * u1 + nz)
                s.sciana([(B[0], y + h * .48, B[1]), (A[0], y + h * .48, A[1]), (A[0], y + h * .82, A[1]), (B[0], y + h * .82, B[1])], "farba", OKNO, krok=9)
    m = 4   # dach: pary punktów łuku po obu stronach, potem prostokąt
    for i in range(m):
        a, b, d, e = P[i], P[i + 1], P[8 - i - 1], P[8 - i]
        s.sciana([(x, y + h, z) for x, z in (a, e, d, b)], "farba", dach, krok=9)
    s.sciana([(-w / 2, y + h, z0 + r), (-w / 2, y + h, z1), (w / 2, y + h, z1), (w / 2, y + h, z0 + r)], "farba", dach, krok=9)


def rura(s, a, b, r0, r1, kol=SZARY, n=8): s.walec(a, b, r0, r1, n, "farba", kol, krok=30)


def podest(s, x, z, y, r, dol, oslona=.95):   # okrągły podest działka z osłoną na słupie
    rura(s, (x, dol, z), (x, y, z), r * .4, r * .45, SZARY, 10); s.walec((x, y - .12, z), (x, y, z), r, r, 16, "farba", STAL)
    s.walec((x, y - .12, z), (x, y + oslona, z), r, r, 16, "farba", SZARY, dna=False, krok=9)
    K = [(x + (r - .05) * math.cos(math.pi * i / 8), z + (r - .05) * math.sin(math.pi * i / 8)) for i in range(17)]   # wnętrze osłony
    for (xa, za), (xb, zb) in zip(K, K[1:]): s.sciana([(xa, y, za), (xb, y, zb), (xb, y + oslona, zb), (xa, y + oslona, za)], "farba", CIEMNY, krok=9)


def komin(s, z, y, gora, dl, w, poch=.13):   # przekrój owalny, pochylony do tyłu, z czarną czapą i rurami
    n = 20; O = lambda yy, k: [(math.cos(2 * math.pi * i / n) * w / 2 * k, yy, z + math.sin(2 * math.pi * i / n) * dl / 2 * k + (yy - y) * poch) for i in range(n)]
    for y0, y1, k0, k1, kol in ((y, y + 1.6, 1.22, 1.04, SZARY), (y + 1.6, gora - 1.5, 1.04, 1, SZARY), (gora - 1.5, gora - 1.35, 1.05, 1.05, SZARY), (gora - 1.35, gora, 1, .97, CZARNY)):
        a, b = O(y0, k0), O(y1, k1)
        for i in range(n): j = (i + 1) % n; s.sciana([a[j], a[i], b[i], b[j]], "farba", kol, krok=20, gladka=True)
    t = O(gora - .3, .93); c = (0, gora - .3, z + (gora - .3 - y) * poch); a, b = O(gora, .97), t
    for i in range(n): j = (i + 1) % n; s.sciana([t[j], t[i], c, c], "farba", (.004, .004, .004), krok=20); s.sciana([a[j], a[i], b[i], b[j]], "farba", CZARNY, krok=20)
    for x in (-.35, .35): rura(s, (x, y + 1, z - dl * .60), (x, gora + .5, z - dl / 2 - .22 + (gora - y) * poch), .13, .13)
    for x in (-w * .56, w * .56): rura(s, (x, y + 1.2, z), (x * .96, gora - .7, z + (gora - y) * poch), .11, .11)


def wyrzutnia(s, z, y, kat):   # poczwórna 61 cm typ 92 z osłoną
    k = s.w((0, y, z), kat); k.walec((0, 0, 0), (0, .55, 0), 1.5, 1.4, 16, "farba", SZARY)
    for i in range(4): k.walec(((i - 1.5) * .83, .95, -4.6), ((i - 1.5) * .83, .95, 3.9), .36, .36, 12, "farba", SZARY, krok=9); k.walec(((i - 1.5) * .83, .95, -4.62), ((i - 1.5) * .83, .95, -4.6), .29, .29, 12, "farba", OKNO)
    P = [(-1.2, -1.6), (1.2, -1.6), (1.85, -.7), (1.85, 1.9), (-1.85, 1.9), (-1.85, -.7)]
    blok(k, P, .55, 1.75, SZARY, SZARY, .93); k.klocek((0, 1.95, -1.55), (1.1, .25, .1), "farba", OKNO)


def lodz(s, x, z, y, dl, kol, plandeka):
    k = s.w((x, y, z)); n = 8; r = lambda t: dl * .13 * math.sin(math.pi * min(1, .10 + t * .85)) ** .6; Z = lambda t: (t - .5) * dl
    for i in range(n):
        a, b = i / n, (i + 1) / n
        for q in (1, -1):
            w4 = [(q * .1, 0, Z(a)), (q * .1, 0, Z(b)), (q * r(b), 1.0, Z(b)), (q * r(a), 1.0, Z(a))]; k.sciana(w4 if q < 0 else w4[::-1], "farba", kol, krok=9, gladka=True)
            g = [(q * r(a), 1.0, Z(a)), (q * r(b), 1.0, Z(b)), (0, 1.35, Z(b)), (0, 1.35, Z(a))]; k.sciana(g if q < 0 else g[::-1], "farba", plandeka, krok=9)
    for t, q in ((0, 1), (1, -1)): w4 = [(.1, 0, Z(t)), (-.1, 0, Z(t)), (-r(t), 1.0, Z(t)), (r(t), 1.0, Z(t))]; k.sciana(w4[::q], "farba", kol, krok=9); k.sciana([(r(t), 1.0, Z(t)), (-r(t), 1.0, Z(t)), (0, 1.35, Z(t)), (0, 1.35, Z(t))][::q], "farba", plandeka, krok=9)
    zn = 1 if x > 0 else -1
    for dz in (-dl * .33, dl * .33): s.belka((x - zn * 1.0, y - 1.0, z + dz), (x - zn * .9, y + 1.9, z + dz), .16, .16, "farba", SZARY, krok=9); s.belka((x - zn * .9, y + 1.9, z + dz), (x + zn * .15, y + 2.2, z + dz), .13, .13, "farba", SZARY, krok=9)


def okret():
    s = nowa("KAGERO"); s.M = siatka.Matrix.Translation(siatka.V((0, 0, -L / 2))); kadlub(s)
    f = yd(32)
    # mostek: dwa piętra szersze, sterówka z oknami, odkryty pomost z osłoną, dalocelownik typ 94
    s.walec((0, yd(22) - .3, 22), (0, yd(22) + .25, 22), 2.6, 2.6, 24, "farba", SZARY)          # barbeta wieży A
    blok_obly(s, 27.6, 41.5, 7.2, 2.0, f - .2, 2.45); blok_obly(s, 28.0, 37.6, 6.2, 2.2, f + 2.25, 2.2); blok_obly(s, 28.3, 36.4, 5.6, 2.3, f + 4.45, 2.3, okna=True)
    blok(s, prost(36.4, 40.5, 3.6), f + 2.25, 2.3)
    m = f + 6.75; s.klocek((0, f + 4.42, 33.6), (8.4, .14, 3.0), "farba", STAL, krok=9)
    for zn in (-1, 1): s.klocek((zn * 4.15, f + 4.95, 33.6), (.08, 1.0, 3.0), "farba", SZARY, krok=9); s.klocek((zn * 3.5, f + 4.95, 32.12), (1.35, 1.0, .08), "farba", SZARY, krok=9)
    P = obly(28.3, 36.4, 5.6, 2.3)
    for (xa, za), (xb, zb) in zip(P, P[1:]): s.belka((xa, m + .5, za), (xb, m + .5, zb), .1, 1.0, "farba", SZARY, krok=9)
    s.walec((0, m, 32.6), (0, m + 1.5, 32.6), 1.35, 1.25, 16, "farba", SZARY); blok(s, [(-1.0, 30.9), (1.0, 30.9), (1.35, 31.7), (1.35, 34.0), (-1.35, 34.0), (-1.35, 31.7)], m + 1.5, 1.65, SZARY, SZARY, .92)
    s.belka((-1.9, m + 2.5, 32.5), (1.9, m + 2.5, 32.5), .42, .42, "farba", SZARY, krok=9); s.klocek((0, m + 1.0, 35.4), (2.2, .5, .5), "farba", CIEMNY, krok=9)
    # km 13,2 mm przy tylnej części mostka
    for zn in (-1, 1): podest(s, zn * 3.35, 39.4, f + 3.35, 1.15, f + 2.0)
    # maszt przedni: trójnóg z rejami i anteną radaru nr 22
    zm = 39.0
    rura(s, (0, f + 4, zm), (0, 19.5, zm + .8), .23, .17); rura(s, (0, 19.0, zm + .55), (0, 27.0, zm + 1.1), .12, .06)
    for zn in (-1, 1): rura(s, (zn * 2.0, f + 2.2, zm + 2.0), (0, 18.6, zm + .8), .15, .11)
    s.belka((-4.0, 18.9, zm + .8), (4.0, 18.9, zm + .8), .14, .14, "farba", SZARY, krok=9); s.belka((-2.4, 22.6, zm + .9), (2.4, 22.6, zm + .9), .1, .1, "farba", SZARY, krok=9)
    s.klocek((0, 15.6, zm + .1), (1.5, .1, 1.5), "farba", STAL); s.klocek((0, 16.2, zm - .1), (.9, 1.1, .6), "farba", SZARY)
    for x in (-.28, .28): rura(s, (x, 16.35, zm - .4), (x, 16.35, zm - 1.0), .1, .24, CIEMNY)
    # kominy: przedni (dwa kotły) grubszy, tylny węższy; podstawy
    blok(s, prost(41.4, 48.6, 4.6), yg(48) - .1, 3.1); komin(s, 44.6, yd(45) + .3, 14.6, 5.0, 3.0); g = yg(60)
    blok(s, prost(57.3, 66.2, 4.2), g - .1, 2.6); komin(s, 62.6, g + 2.45, 13.6, 3.7, 2.5)
    # podest 25 mm przed tylnym kominem
    s.klocek((0, g + 4.2, 57.3), (4.4, .14, 2.6), "farba", STAL, krok=9)
    for zn in (-1, 1): podest(s, zn * 2.9, 57.3, g + 4.25, 1.75, g)
    # wyrzutnie torped i zasobniki zapasowych torped
    wyrzutnia(s, 52.4, g, 0); wyrzutnia(s, 71.2, g, 180)
    for zn in (-1, 1):
        s.klocek((zn * 3.35, g + .85, 46.8), (1.5, 1.5, 4.4), "farba", SZARY, krok=9)
        s.klocek((zn * 3.45, yg(82) + .9, 81.8), (1.7, 1.6, 9.2), "farba", SZARY, krok=9)
        lodz(s, zn * 4.75, 41.0, yd(41) + 1.2, 7.4, SZARY, PLOTNO); lodz(s, zn * 4.6, 63.0, g + 1.3, 7.0, SZARY, PLOTNO)
        # tratwy, żurawiki, bomby głębinowe, wentylatory
        s.klocek((zn * 2.3, g + 3.2, 65.2), (.35, 1.2, 1.9), "farba", PLOTNO, krok=9)
        for z in (54.5, 68.0, 75.5): s.walec((zn * 3.7, g, z), (zn * 3.7, g + 1.3, z), .28, .24, 8, "farba", SZARY); s.walec((zn * 3.7, g + 1.3, z), (zn * 3.7, g + 1.55, z), .45, .3, 8, "farba", SZARY)
        s.belka((zn * 1.5, yg(110) + .55, 107.5), (zn * 1.5, yg(115) + .45, 115.4), .8, .7, "farba", CIEMNY, krok=9)
        for i in range(6): s.walec((zn * 1.5 - .42, yg(110) + 1.05, 108.2 + i * 1.2), (zn * 1.5 + .42, yg(110) + 1.05, 108.2 + i * 1.2), .4, .4, 10, "farba", CIEMNY)
    # reflektor za tylnym kominem
    s.walec((0, g, 67.0), (0, g + 5.2, 67.0), .8, .7, 12, "farba", SZARY); s.walec((0, g + 5.2, 67), (0, g + 5.35, 67), 1.4, 1.4, 14, "farba", STAL); s.walec((0, g + 6.4, 67.5), (0, g + 6.4, 66.4), .62, .68, 14, "farba", SZARY); s.walec((0, g + 6.4, 66.41), (0, g + 6.4, 66.39), .6, .6, 14, "farba", PLOTNO)
    # nadbudówka rufowa: podstawa wieży X, maszt tylny
    r = yg(84); blok(s, prost(76.2, 92.6, 4.9), r - .1, 2.55); blok(s, prost(77.4, 82.2, 3.0), r + 2.4, 2.0)
    s.walec((0, r + 2.3, 87.5), (0, r + 2.75, 87.5), 2.6, 2.6, 24, "farba", SZARY); s.walec((0, yg(99) - .2, 99.5), (0, yg(99) + .25, 99.5), 2.6, 2.6, 24, "farba", SZARY)
    rura(s, (0, r + 4, 78.4), (0, 14.5, 79.0), .17, .12); rura(s, (0, 14.2, 78.9), (0, 19.0, 79.2), .09, .05); s.belka((-2.4, 14.0, 78.9), (2.4, 14.0, 78.9), .1, .1, "farba", SZARY, krok=9)
    for zn in (-1, 1): rura(s, (zn * 1.4, r + 4, 80.6), (0, 13.6, 79.0), .1, .08)
    s.walec((0, r + 4.4, 81.0), (0, r + 5.3, 81.0), .7, .6, 12, "farba", SZARY); s.belka((-1.1, r + 5.5, 81), (1.1, r + 5.5, 81), .34, .34, "farba", SZARY)
    return s


OS = 1.75        # wysokość osi luf nad pokładem wieży
def wieza():     # wieża typu C, 2 × 127 mm/50: ścięty przód i skosy dachu; przód w −z
    s = nowa("WIEZA127"); d = -OS; s.walec((0, d, 0), (0, d + .3, 0), 2.35, 2.35, 24, "farba", CIEMNY)
    D = [(-1.45, -2.35), (1.45, -2.35), (2.1, -1.5), (2.1, 2.0), (1.5, 2.75), (-1.5, 2.75), (-2.1, 2.0), (-2.1, -1.5)]
    G = [(-1.25, -1.25), (1.25, -1.25), (1.75, -.8), (1.75, 1.8), (1.3, 2.4), (-1.3, 2.4), (-1.75, 1.8), (-1.75, -.8)]
    y0, y1 = d + .3, d + 2.75
    for i in range(8):
        j = (i + 1) % 8; s.sciana([(D[j][0], y0, D[j][1]), (D[i][0], y0, D[i][1]), (G[i][0], y1, G[i][1]), (G[j][0], y1, G[j][1])], "farba", SZARY, krok=9)
    for a, b, c, e in ((0, 7, 2, 1), (7, 6, 3, 2), (6, 5, 4, 3)): s.sciana([(G[q][0], y1, G[q][1]) for q in (a, b, c, e)], "farba", SZARY, krok=9)
    for x in (-.55, .55):   # szczeliny luf na skośnej ścianie czołowej
        F = lambda u, dx: (x + dx, y0 + (y1 - y0) * u + .02, -2.35 + 1.1 * u - .03); s.sciana([F(.3, .24), F(.3, -.24), F(1, -.24), F(1, .24)], "farba", OKNO, krok=9)
    s.klocek((-1.0, y1 + .15, .4), (.6, .3, .7), "farba", SZARY); s.klocek((1.75, d + 1.5, .5), (.35, .5, .8), "farba", SZARY)
    return s


def lufy():      # oś podnoszenia 1,2 m przed osią obrotu; długość widoczna ok. 5 m
    s = nowa("LUFY127")
    for x in (-.55, .55): s.walec((x, 0, .3), (x, 0, -2.0), .21, .17, 10, "farba", SZARY, krok=9); s.walec((x, 0, -2.0), (x, 0, -5.1), .13, .095, 10, "farba", SZARY, krok=9); s.walec((x, 0, -5.11), (x, 0, -5.09), .065, .065, 8, "farba", OKNO)
    return s


def wygladz(o, kat=40):
    """Czworokąty poszycia i kominów nie dzielą wierzchołków: wspólna normalna w tym samym miejscu, gdy ściany łączą się pod małym kątem."""
    me, W = o.data, {}; k = lambda i: tuple(round(c, 2) for c in me.vertices[i].co); g = math.cos(math.radians(kat))
    for p in me.polygons:
        if p.use_smooth: [W.setdefault(k(i), []).append(p.normal * p.area) for i in p.vertices]
    N = [None] * len(me.loops)
    for p in me.polygons:
        for li in p.loop_indices:
            n = siatka.V((0, 0, 0))
            if p.use_smooth: [n := n + q for q in W[k(me.loops[li].vertex_index)] if q.length > 1e-9 and q.normalized().dot(p.normal) > g]
            N[li] = n.normalized() if n.length > 0 else p.normal
    me.normals_split_custom_set(N); return o


ob = [wygladz(q().obiekt()) for q in (okret, wieza, lufy)]
woda = [(-400, -400, 0), (400, -400, 0), (400, 400, 0), (-400, 400, 0)]
siatka.swiatlo_nieba(ob[:1], woda, 24)
for o in ob[1:]: siatka.swiatlo_nieba([o], [(-400, -400, -1.7), (400, -400, -1.7), (400, 400, -1.7), (-400, 400, -1.7)], 24)
WYJ = os.environ.get("KAGERO_GLB", K + "/flota/KAGERO.glb")
bpy.ops.export_scene.gltf(filepath=WYJ, export_format="GLB", export_image_format="NONE", export_vertex_color="NAME", export_vertex_color_name="Col", export_all_vertex_colors=False, export_animations=False)
print([(o.name, sum(len(p.vertices) - 2 for p in o.data.polygons)) for o in ob], os.path.getsize(WYJ) / 1e6, "MB")
