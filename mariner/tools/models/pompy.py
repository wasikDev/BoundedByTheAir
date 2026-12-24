# Ręczna pompa zęzowa i awaryjna ręczna pompa paliwa przy dolnym kanale paliwowym (pod tablicą mechanika).
#   python3 pompy.py [WYJSCIE.glb]     (tylko numpy)
# Węzły: POMPY_STALE (układ modelu: x w prawo, y nad stępką, z od nosa); części ruchome wokół własnej osi (z = oś obrotu, y = góra):
#   ZEZA_RAMIE, ZEZA_WSKAZNIK, ZEZA_WODA (słup wody we wzierniku, od dołu w górę), PALIWO_RAMIE. Osie = stałe niżej, te same w Gra/KokpitPompy.cs.
# Źródła: AN 01-35ED-1 rys. 32 (skrzynka z zaworem, rączka z gałką, wziernik, wiązka rurek, zbiorniczek na półce), rys. 29 (kozioł z otworami,
#   wałek, dźwignia z uchem); „fuel trunk section” (rozdz. II 3i) i SAD s. 85 poz. 66 „fuel tank pump (manual)” na pokładzie pod tablicą mechanika.
# C = ocena: wszystkie wymiary, barwy, liczba rur i dokładne położenie na grodzi.
import os, sys
import numpy as np
from siatka_glb import Siatka, zapisz
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../game/assets/stanowiska/POMPY.glb")

PODL, SUFIT, SC = 0.75, 2.215, 7.075               # podłoga, strop, lico grodzi
OS_ZEZA, OS_ZAWOR = (.385, 1.80, 6.845), (.44, 1.595, 6.848)
DOL_SZKLA = (.50, 1.985, 6.93)
OS_PALIWO = (.86, 1.20, 6.66)

MAT = {
    "farba": ("MAT_POMPY_farba", (104, 117, 82), .1, .62), "plyta": ("MAT_POMPY_plyta", (66, 78, 60), .1, .7),
    "alu": ("MAT_POMPY_alu", (176, 180, 182), .85, .38), "stal": ("MAT_POMPY_stal", (128, 130, 132), .9, .34),
    "starta": ("MAT_POMPY_starta", (168, 170, 168), .9, .42), "mosiadz": ("MAT_POMPY_mosiadz", (168, 138, 78), .9, .36),
    "czarny": ("MAT_POMPY_czarny", (22, 22, 23), .1, .45), "bialy": ("MAT_POMPY_bialy", (214, 210, 192), 0., .6),
    "guma": ("MAT_POMPY_guma", (38, 37, 36), 0., .85), "otwor": ("MAT_POMPY_otwor", (12, 12, 12), 0., .9),
    "czerwony": ("MAT_POMPY_czerwony", (140, 28, 20), .0, .55), "woda": ("MAT_POMPY_woda", (92, 140, 150), .0, .1), "szklo": ("MAT_POMPY_szklo", (205, 222, 220), .0, .08),
}
a = np.asarray
S = Siatka()


def sruba(S, m, p, n, r=.006, h=.005):
    p, n = a(p, float), a(n, float); S.walec(m, p, p + n * h, r, 6, None, .001, "starta")


def kolanko(S, m, pts, r, n=10, prom=.045, ile=5):
    """Rurka z łukami w narożach łamanej."""
    pts = [a(p, float) for p in pts]; out = [pts[0]]
    for p, q, w in zip(pts[:-2], pts[1:-1], pts[2:]):
        d = min(prom, np.linalg.norm(q - p) * .48, np.linalg.norm(w - q) * .48)
        A, B = q + (p - q) / np.linalg.norm(p - q) * d, q + (w - q) / np.linalg.norm(w - q) * d
        out += [(1 - t) ** 2 * A + 2 * t * (1 - t) * q + t ** 2 * B for t in np.linspace(0, 1, ile)]
    S.rurka(m, out + [pts[-1]], r, n)


def nakretka(S, c, os, r, dl=.022, m="alu"):
    c, os = a(c, float), a(os, float); S.walec(m, c - os * dl / 2, c + os * dl / 2, r, 6, None, .0015, "starta")


def blacha_z_otworami(S, m, z, gr, naroza, otwory, rant=.006):
    """Trapez (x lewy/prawy na dole i górze) w płaszczyźnie z, podzielony na piętra po jednym okrągłym otworze z wywiniętym rantem."""
    (xd0, xd1, y0), (xg0, xg1, y1) = naroza; L = lambda y: [np.interp(y, (y0, y1), k) for k in ((xd0, xg0), (xd1, xg1))]
    for ya, yb, cy, r in otwory:
        cx = sum(L(cy)) / 2; (a0, a1), (b0, b1) = L(ya), L(yb); R = [a([a0, ya]), a([a1, ya]), a([b1, yb]), a([b0, yb])]
        kat = sorted(set(np.linspace(0, 2 * np.pi, 25)[:-1]) | {np.arctan2(p[1] - cy, p[0] - cx) % (2 * np.pi) for p in R})
        brzeg, kolo = [], []
        for f in kat + [kat[0]]:
            d = a([np.cos(f), np.sin(f)]); t = 9
            for p, q in zip(R, R[1:] + R[:1]):
                e = q - p; det = d[0] * -e[1] + d[1] * e[0]
                if abs(det) < 1e-9: continue
                w = p - (cx, cy); u = (w[0] * -e[1] + w[1] * e[0]) / det; v = (d[0] * w[1] - d[1] * w[0]) / det
                if u > 0 and -1e-6 <= v <= 1 + 1e-6: t = min(t, u)
            brzeg.append(a([cx, cy]) + d * t); kolo.append(a([cx, cy]) + d * r)
        for i in range(len(kat)):
            for zz, n in ((z - gr / 2, -1), (z + gr / 2, 1)):
                S.quad(m, *[(*p, zz) for p in (kolo[i], brzeg[i], brzeg[i + 1], kolo[i + 1])], [(0, 0, n)] * 4)
        S.rurka("starta", [(*p, z) for p in kolo], rant / 2, 6)
    for k0, k1 in ((xd0, xg0), (xd1, xg1)):                  # wywinięte boki kozła
        zn = 1 if k0 > (xd0 + xd1) / 2 else -1
        S.quad(m, (k0, y0, z - .004), (k0, y0, z + .024), (k1, y1, z + .024), (k1, y1, z - .004), [(zn, 0, 0)] * 4)


def szyna(S, x, w=.045):
    """Kątownik od podłogi do stropu z nitami."""
    S.klocek("farba", (x, (PODL + SUFIT) / 2, SC - .003), (w, SUFIT - PODL, .006), .001); S.klocek("farba", (x, (PODL + SUFIT) / 2, SC - .022), (.005, SUFIT - PODL, .040), .001)
    for y in np.arange(PODL + .05, SUFIT, .075): S.nit("alu", a((x - w * .3, y, SC - .0065)), (0, 0, -1), (1, 0, 0), .005, .003)


# ---- tło: osłona kanału paliwowego na grodzi, kątowniki, rury zbiorników kadłubowych ----
S.klocek("plyta", (.52, (PODL + SUFIT) / 2, SC), (.92, SUFIT - PODL - .02, .008), .002)
for x in (.075, .965): szyna(S, x)
for y in (.80, 1.42, 2.17): S.klocek("farba", (.52, y, SC - .012), (.86, .030, .016), .002)
for i, x in enumerate((.70, .775, .85, .915)):
    r = (.025, .025, .025, .016)[i]; z = SC - .055
    if i == 2: kolanko(S, "alu", [(x, SUFIT, z), (x, 1.60, z), (x, 1.36, z), (x, OS_PALIWO[1], z)], r, 16)     # do pompy paliwa
    else: S.rurka("alu", [(x, PODL, z), (x, SUFIT, z)], r, 16)
    for y in (1.02, 1.50, 1.98):
        if i == 2 and y < 1.3: continue
        S.rurka("guma", [(x, y - .045, z), (x, y + .045, z)], r + .005, 16)                                          # łącznik gumowy i dwie opaski
        for d in (-.030, .030): S.rurka("stal", [(x, y + d - .006, z), (x, y + d + .006, z)], r + .0075, 16); S.klocek("stal", (x, y + d, z - r - .011), (.010, .012, .012), .001)
    for y in (1.25, 1.78): S.klocek("farba", (x, y, SC - .030), (2 * r + .022, .018, .055), .002)

# ---- skrzynka pompy zęzowej (rys. 32) ----
X, Y, ZP = .44, 1.70, 6.86                                    # środek skrzynki, przód
S.klocek("farba", (X, Y, ZP + .065), (.25, .46, .13), .006, "farba")
S.klocek("farba", (X, Y, ZP - .002), (.236, .446, .006), .002, "starta")
for sx in (-1, 1):
    for y in (-.205, 0, .205): sruba(S, "alu", (X + sx * .108, Y + y, ZP - .005), (0, 0, -1), .0055, .004)
for y in (1.52, 1.88): S.klocek("farba", (X, y, SC - .042), (.20, .03, .07), .002)
# tarcza zaworu: czarna z białymi kreskami co 60 stopni; napisy dokłada gra
c = a(OS_ZAWOR)
S.walec("czarny", c + (0, 0, .012), c + (0, 0, .001), .098, 40, None, .002); S.rurka("alu", [c + (.099 * np.cos(f), .099 * np.sin(f), .008) for f in np.linspace(0, 2 * np.pi, 41)], .004, 6)
for k in range(6):
    f = np.radians(60 * k); u = a((-np.sin(f), np.cos(f), 0)); v = a((np.cos(f), np.sin(f), 0))
    S.klocek("bialy", c + u * .043 + (0, 0, .0005), (.004, .022, .002), .0003, None, [v, u, (0, 0, 1)])
# oś rączki: kołnierz ze śrubami i dławik
c = a(OS_ZEZA)
S.walec("stal", c + (0, 0, .013), c + (0, 0, .002), .040, 28, None, .002, "starta"); S.walec("mosiadz", c + (0, 0, .003), c + (0, 0, -.012), .021, 6, None, .002)
for k in range(4): f = np.pi / 4 + k * np.pi / 2; sruba(S, "alu", c + (.031 * np.cos(f), .031 * np.sin(f), .002), (0, 0, -1), .0045, .004)
# wziernik przepływu nad skrzynką
g = a(DOL_SZKLA); UP = a((0, 1, 0))
S.rurka("alu", [g - UP * .06, g - UP * .02], .012, 14); nakretka(S, g - UP * .035, UP, .024); nakretka(S, g - UP * .008, UP, .021, .018, "mosiadz")
S.rurka("szklo", [g, g + UP * .125], .0135, 16); nakretka(S, g + UP * .133, UP, .021, .018, "mosiadz")
for k in range(3): f = 2 * np.pi * k / 3 + .5; S.rurka("stal", [g + (.0185 * np.cos(f), 0, .0185 * np.sin(f)), g + (.0185 * np.cos(f), .13, .0185 * np.sin(f))], .0022, 6)
S.rurka("alu", [g + UP * .14, (g[0], SUFIT, g[2])], .012, 14)
# misa filtra na obejmie i zbiorniczek na półce (za skrzynką po prawej ręce stojącego)
m = a((.235, 1.965, 6.965)); S.walec("alu", m, m + UP * .055, .062, 32, None, .003); S.walec("stal", m + UP * .055, m + UP * .068, .068, 32, None, .003, "starta"); S.walec("alu", m + UP * .068, m + UP * .074, .050, 28)
for k in range(6): f = k * np.pi / 3; sruba(S, "stal", m + (.059 * np.cos(f), .068, .059 * np.sin(f)), UP, .005, .005)
S.klocek("farba", (.235, 1.99, SC - .030), (.05, .04, .06), .002)
b = a((.215, 1.20, 6.965)); r = .078
S.rurka("farba", [b + UP * h for h in (0, .02, .05, .47, .50, .525, .535)], np.array([.045, .066, r, r, .066, .040, .014]), 28)
for h in (.10, .42): S.rurka("stal", [b + UP * (h - .011), b + UP * (h + .011)], r + .003, 28); S.klocek("stal", b + (0, h, -r - .010), (.016, .020, .018), .002)
kolanko(S, "alu", [b + UP * .53, b + UP * .62, (.215, 1.83, 6.965), m + (0, .002, 0)], .010, 10, .03)
kolanko(S, "alu", [m + (.05, .03, 0), (.30, 1.995, 6.965), (.345, 1.995, 6.93), (.345, 1.92, 6.93)], .009, 10, .03)
S.klocek("farba", (.215, 1.185, SC - .10), (.20, .008, .20), .002, "starta"); S.klocek("farba", (.215, 1.165, SC - .20), (.20, .035, .005), .001)
for x in (.13, .30): S.klocek("farba", (x, 1.11, SC - .045), (.005, .15, .08), .001)
# wiązka rurek ssących: po jednej na przedział, wachlarzem w podłogę
for i in range(5):
    x0, x1 = .355 + i * .042, .36 + i * .068; z0, z1 = 6.90 + .028 * (i % 2), 6.955 + .018 * (i % 2)
    kolanko(S, "alu", [(x0, Y - .23, z0), (x0, 1.36, z0), (x1, 1.17 - .02 * abs(i - 2), z1), (x1, PODL, z1)], .0085, 10, .06)
    nakretka(S, (x0, Y - .243, z0), UP, .0145); S.walec("guma", (x1, PODL, z1), (x1, PODL + .012, z1), .019, 14)
S.klocek("farba", (.496, .98, 6.985), (.35, .022, .012), .002)
kolanko(S, "alu", [(X + .125, 1.80, 6.93), (.600, 1.80, 6.93), (.632, 1.72, 6.97), (.632, .95, 7.0), (.632, PODL, 7.0)], .013, 12, .04)   # wylot za burtę
nakretka(S, (X + .137, 1.80, 6.93), (1, 0, 0), .022)
# tabliczki (tło; napisy z gry)
S.klocek("czarny", (.44, 1.713, ZP - .006), (.17, .022, .002), .0005); S.klocek("czarny", (.514, 1.832, ZP - .006), (.080, .118, .002), .0005); S.klocek("czerwony", (.86, 1.395, SC - .100), (.17, .055, .003), .001)
S.klocek("farba", (.86, 1.395, SC - .05), (.02, .02, .10), .001)

# ---- kozioł awaryjnej pompy paliwa (rys. 29) ----
x, y, z = OS_PALIWO; z0, z1 = z + .055, z + .155
for zz in (z0, z1): blacha_z_otworami(S, "alu", zz, .004, ((x - .125, x + .125, PODL + .012), (x - .043, x + .043, y + .055)),
                                      ((PODL + .012, .925, .845, .055), (.925, 1.075, 1.0, .042), (1.075, y + .055, y, .024)))
S.klocek("alu", (x, y + .055, (z0 + z1) / 2), (.090, .005, .125), .001, "starta")
for sx in (-1, 1):
    S.klocek("alu", (x + sx * .100, PODL + .006, (z0 + z1) / 2), (.075, .010, .20), .002, "starta")
    for d in (-.075, 0, .075): sruba(S, "stal", (x + sx * .118, PODL + .011, (z0 + z1) / 2 + d), UP, .009, .008)
S.walec("stal", (x, y, z - .010), (x, y, SC - .055), .0165, 20); 
for zz, zn in ((z0, -1), (z1, 1)): S.walec("stal", (x, y, zz), (x, y, zz + zn * .016), .032, 24, None, .002, "starta")
S.walec("farba", (x, y, SC - .115), (x, y, SC), .062, 28, None, .004, "starta"); S.walec("alu", (x, y, SC - .125), (x, y, SC - .115), .070, 28, None, .002, "starta")   # korpus pompy w kanale
for k in range(6): f = k * np.pi / 3; sruba(S, "stal", (x + .056 * np.cos(f), y + .056 * np.sin(f), SC - .125), (0, 0, -1), .006, .005)
kolanko(S, "alu", [(x + .05, y - .02, SC - .06), (.955, y - .02, SC - .06), (.955, PODL, SC - .06)], .016, 12, .05)

# ---- części ruchome ----
R = Siatka()                                                  # rączka pompy zęzowej: obsada, wygięte ramię, gałka
R.walec("stal", (0, 0, -.004), (0, 0, -.034), .017, 20, None, .002, "starta"); sruba(R, "mosiadz", (0, 0, -.034), (0, 0, -1), .008, .007)
R.rurka("stal", [(0, .010, -.022), (0, .055, -.024), (0, .11, -.040), (0, .165, -.050)], np.array([.013, .011, .010, .009]), 12, True)
_t = np.linspace(.35, np.pi - .02, 15); R.rurka("czarny", [(0, .184 - .0255 * np.cos(f), -.050) for f in _t], .0255 * np.sin(_t), 24)
W = Siatka()                                                  # wskazówka zaworu: piasta i skrzydełko
W.walec("alu", (0, 0, .002), (0, 0, -.016), .021, 24, None, .002, "starta"); sruba(W, "stal", (0, 0, -.016), (0, 0, -1), .008, .005)
W.rurka("alu", [(0, .012, -.010), (0, .040, -.013), (0, .064, -.010), (0, .072, -.008)], np.array([.010, .0085, .0055, .001]), 10); W.rurka("alu", [(0, -.012, -.010), (0, -.026, -.012), (0, -.030, -.012)], np.array([.010, .009, .002]), 10); W.rurka("bialy", [(0, .036, -.0135), (0, .062, -.0108), (0, .074, -.009)], np.array([.0092, .0068, .001]), 10)
P = Siatka()                                                  # dźwignia pompy paliwa: widełki, drążek, owalne ucho
P.walec("stal", (0, 0, .040), (0, 0, -.022), .024, 24, None, .002, "starta"); sruba(P, "starta", (0, 0, -.022), (0, 0, -1), .010, .008)
P.klocek("stal", (0, .045, 0), (.034, .085, .024), .004, "starta"); sruba(P, "starta", (0, .060, -.012), (0, 0, -1), .007, .005)
P.rurka("stal", [(0, .07, 0), (0, .37, 0)], .0105, 14, True)
P.rurka("czarny", [(.026 * np.sin(f), .445 - .078 * np.cos(f), 0) for f in np.linspace(0, 2 * np.pi, 33)], .0095, 12)
V = Siatka(); V.rurka("woda", [(0, 0, 0), (0, .124, 0)], .0118, 14, True)
zapisz(OUT, {"POMPY_STALE": S, "ZEZA_RAMIE": R, "ZEZA_WSKAZNIK": W, "ZEZA_WODA": V, "PALIWO_RAMIE": P}, MAT)
