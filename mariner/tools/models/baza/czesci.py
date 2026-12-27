# Części wspólne bazy: barwy, napisy z atlasu, Quonset, lampa, kubek, stół (baza.py i wnetrza.py).
import math
from mathutils import Matrix
from siatka import odc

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
                sr = tuple((a + b) / 2 for a, b in zip(q[0], q[2]))      # trójkąt jako czworokąt bez zdwojonego punktu (inaczej styczne są zerowe i policzek robi się czarny)
                s.dwustronna([*q, sr], "farba", tuple(c * .8 for c in KREM) if wnetrze else OLIW)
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
