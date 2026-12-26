"""Zejście 53 z pokładu lotniczego: schodki w poprzek kadłuba z lewego przejścia, ścianka i drzwi → assets/stanowiska/ZEJSCIE.glb.

  python3 zejscie.py [KATALOG assets/stanowiska]     (tylko numpy)

Węzły: ZEJSCIE_STALE (układ modelu: x w prawo, y nad stępką, z od nosa), ZEJSCIE_DRZWI (początek = ZAWIAS, zamknięte).

Źródła układu:
- AN 01-35ED-1 I-1a: przejście biegnie lewą stroną do kuchni; „a flight of steps leading to a door in the right-hand side
  of the passageway provides access to the flight deck just forward of the flight engineer's station”.
- SAD s. 85 (PBM-3C, rzut z góry): za stołem nawigatora nie ma pokładu lotniczego, widać z góry podłogę przejścia; schodki 53
  wznoszą się w prawo i kończą na krawędzi pokładu; z rysunku: st. ok. 6,06–6,45, x −0,38…−0,14.
- rysunek przekrojowy PBM: ta sama drabinka, policzki z okrągłymi otworami, płaskie stopnie.
Drzwi są w AN, na rzucie PBM-3C ich nie widać. C = ocena: ścianka, wszystkie wymiary, okucia i barwy. Schodki są szersze (0,44 m)
i mniej strome niż na rysunku, bo pokład jest w grze 1,5 m nad podłogą przejścia, a gracz ma promień 0,2 m.

Do 2026-12-26 schodki szły przez klapę w podłodze między radiem a mechanikiem; otwór po niej zamyka tu płyta z desek (lata).
Pokład w lewym tylnym rogu wycina samolot.gdshader (dziob_stary), dane chodzenia: PBM3D_geometria.json → wnetrze (m05_23_wnetrze.py).
"""
import os, sys
import numpy as np
from siatka_glb import Siatka, zapisz

KAT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../game/assets/stanowiska")
H, KUCH = 2.25, .75                                # pokład lotniczy, podłoga przejścia
XK, S0, S1 = -.265, 6.10, 7.10                     # otwór w pokładzie: od lewej burty do XK, st. S0–S1
XS = -.235                                         # prawa strona ścianki (od pokładu)
D0, D1, DG = 6.12, 6.68, 3.72                      # światło drzwi: stacje i góra
GORA = 3.78                                        # spód kanału nad mechanikiem (KONSTRUKCJA_PRZEDZIAL)
ZAWIAS = (-.250, 2.262, 6.126)                     # ta sama stała w Gra/KokpitZejscie.cs
XD = -.765                                         # dół schodków (profil LADDER_53 w geometrii: XD → XK)
STARY = (.18, .72, 5.72, 6.32)                     # dawny otwór klapy: x0, x1, s0, s1
# półszerokość wnętrza na st. 6,07 (geometria.wnetrze.polszer) od pokładu do góry
OBRYS = [(2.25, 1.197), (2.8, 1.198), (3.0, 1.183), (3.2, 1.137), (3.4, 1.057), (3.6, .936), (3.78, .775)]

MAT = {"ziel": ("WL_ziel", (104, 117, 82), .1, .7),        # farba z mapami jak ramy włazów (Kokpit.FarbaWlazow)
       "deska": ("ZE_deska", (120, 84, 56), .05, .6),      # tekstura desek pokładu (Kokpit.ZbudujZejscie)
       "alu": ("ZE_alu", (150, 153, 152), .85, .45), "starta": ("ZE_starta", (178, 180, 178), .9, .38),
       "guma": ("ZE_guma", (34, 34, 33), 0., .85), "stal": ("ZE_stal", (120, 122, 124), .9, .4)}
a = np.asarray
UP, EX, EZ = (0, 1, 0), (1, 0, 0), (0, 0, 1)


def nity(S, p, q, n, t, ile, r=.0045):
    for k in np.linspace(0, 1, ile): S.nit("alu", a(p, float) * (1 - k) + a(q, float) * k, n, t, r, .0018)


def pudlo(S, m, x0, x1, y0, y1, z0, z1, faz=.0012, kr=None):
    S.klocek(m, ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), (x1 - x0, y1 - y0, z1 - z0), faz, kr)


def krawedz_pokladu(S):
    """Kątownik na brzegu pokładu przy studni i czoło (deski i belka pod nimi) od strony przejścia."""
    pudlo(S, "ziel", XK - .004, XK, 2.16, H + .002, S0, S1 - .012)
    pudlo(S, "ziel", -1.19, XK, 2.16, H + .002, S0 - .004, S0)
    pudlo(S, "alu", XK - .006, XS + .012, H - .001, H + .003, D0, D1, kr="starta")            # próg pod drzwiami
    nity(S, (XK + .004, H + .003, D0 + .03), (XK + .004, H + .003, D1 - .03), UP, EZ, 8)
    nity(S, (XK - .004, 2.19, S0 + .05), (XK - .004, 2.19, S1 - .06), (-1, 0, 0), EZ, 14)


def lata(S):
    """Pokład w miejscu dawnej klapy."""
    x0, x1, z0, z1 = STARY; e = .0005
    pudlo(S, "deska", x0 - e, x1 + e, 2.219, H, z0 - e, z1 + e, .0002)


def scianka(S):
    """Blacha 1,5 cm z ramą z ceowników. Część poprzeczna za stołem nawigatora i podłużna od drzwi do grodzi za mechanikiem."""
    z0, z1 = 6.062, 6.076
    # poprzeczna: od burty (obrys kadłuba) do słupka drzwi
    for (y0, w0), (y1, w1) in zip(OBRYS[:-1], OBRYS[1:]):
        w0, w1 = w0 - .004, w1 - .004
        for z, n in ((z0, (0, 0, -1)), (z1, (0, 0, 1))): S.quad("ziel", (-w0, y0, z), (XS, y0, z), (XS, y1, z), (-w1, y1, z), [n] * 4)
        c0, c1 = a((-w0, y0, 0)), a((-w1, y1, 0))                         # kątownik przy burcie, po obu stronach
        for z, n, dz in ((z0, (0, 0, -1), -.003), (z1, (0, 0, 1), .003)):
            S.quad("ziel", c0 + (0, 0, z + dz), c0 + (.03, 0, z + dz), c1 + (.03, 0, z + dz), c1 + (0, 0, z + dz), [n] * 4)
            S.quad("ziel", c0 + (.03, 0, z + dz), c0 + (.03, 0, z), c1 + (.03, 0, z), c1 + (.03, 0, z + dz), [EX] * 4)
        nity(S, c0 + (.015, .02, z1 + .003), c1 + (.015, -.02, z1 + .003), EZ, UP, max(2, int((y1 - y0) / .07)))
        nity(S, c0 + (.015, .02, z0 - .003), c1 + (.015, -.02, z0 - .003), (0, 0, -1), UP, max(2, int((y1 - y0) / .07)))
    for x in (-.93, -.66, -.40):                                           # usztywnienia od strony przejścia
        g = GORA if x > -.77 else 3.58
        pudlo(S, "ziel", x - .011, x + .011, H + .01, g - .01, z1, z1 + .012)
        nity(S, (x - .02, H + .06, z0), (x - .02, g - .06, z0), (0, 0, -1), UP, 14)
    for z, dz, n in ((z0, -.004, -1), (z1, .004, 1)):                      # listwa przy podłodze i pod kanałem
        for y0, y1, x0 in ((H, H + .035, -1.19), (GORA - .03, GORA, -.77)):
            pudlo(S, "ziel", x0, XS, y0, y1, *sorted((z, z + dz)))
            nity(S, (x0 + .04, (y0 + y1) / 2, z + dz), (XS - .04, (y0 + y1) / 2, z + dz), (0, 0, n), EX, int((XS - x0) / .075))
    # słupki i nadproże drzwi, z przylgą
    for p0, p1 in ((z0 - .004, D0), (D1, D1 + .045)): pudlo(S, "ziel", XK, XS, H, GORA, p0, p1, .003)
    pudlo(S, "ziel", XK, XS, DG, GORA, D0, D1, .002)
    pudlo(S, "guma", XS - .010, XS - .004, H + .004, DG, D1 - .010, D1, .001)     # odbój: drzwi zamykają się na niego od strony schodków
    pudlo(S, "guma", XS - .010, XS - .004, DG - .010, DG, D0, D1, .001)
    # podłużna za drzwiami
    x0, x1, p0, p1 = -.258, -.242, D1 + .04, S1 - .014
    pudlo(S, "ziel", x0, x1, H, GORA, p0, p1, .001)
    for x, dx, n in ((x0, -.004, -1), (x1, .004, 1)):
        for y0, y1 in ((H, H + .035), (GORA - .03, GORA)):
            pudlo(S, "ziel", *sorted((x, x + dx)), y0, y1, p0, p1)
            nity(S, (x + dx, (y0 + y1) / 2, p0 + .03), (x + dx, (y0 + y1) / 2, p1 - .03), (n, 0, 0), EZ, 5)
        pudlo(S, "ziel", *sorted((x, x + 3 * dx)), H + .035, GORA - .03, 6.895, 6.917)
        nity(S, (x, H + .07, 6.93), (x, GORA - .07, 6.93), (n, 0, 0), UP, 18)


def drzwi(S):
    """W układzie zawiasu: skrzydło w płaszczyźnie x = 0, od zawiasu do tyłu (+z). Otwierają się nad schodki, na ściankę poprzeczną."""
    ox, oy, oz = ZAWIAS; b, h, g = D1 - .008 - oz, DG - .008 - oy, .009            # szerokość, wysokość, pół grubości
    rm = .055
    pudlo(S, "ziel", -.004, .004, 0, h, 0, b, .001)
    for y0, y1, z0, z1 in ((0, h, 0, rm), (0, h, b - rm, b), (0, rm + .02, rm, b - rm), (h - rm, h, rm, b - rm), (.70, .745, rm, b - rm)):
        pudlo(S, "ziel", -g, g, y0, y1, z0, z1, .003)
    for n in (-1, 1):
        x = n * g
        for z in (.02, b - .02): nity(S, (x, .04, z), (x, h - .04, z), (n, 0, 0), UP, 19, .004)
        for y in (.04, .7225, h - .025): nity(S, (x, y, rm + .03), (x, y, b - rm - .03), (n, 0, 0), EZ, 6, .004)
        # wytłoczenia w dolnym polu i blacha odbojowa na dole
        for y in (.22, .37, .52): S.walec("ziel", (n * .002, y, rm + .06), (n * .002, y, b - rm - .06), .009, 10, None, .003)
        pudlo(S, "starta", *sorted((x, x + n * .0015)), .012, .066, .03, b - .03, .0005)
        # klamka: szyld i dźwignia
        zk, yk = b - .030, .84
        pudlo(S, "alu", *sorted((x, x + n * .004)), yk - .07, yk + .05, zk - .02, zk + .02, .0015, "starta")
        S.walec("stal", (x, yk, zk), (x + n * .036, yk, zk), .009, 14, None, .001, "starta")
        S.rurka("starta", [(x + n * .034, yk, zk + .008), (x + n * .036, yk, zk - .03), (x + n * .036, yk - .004, zk - .075), (x + n * .034, yk - .010, zk - .115)], [.0085, .0085, .0075, .0065], 12, True)
    pudlo(S, "stal", -.005, .005, .815, .865, b, b + .006, .001)                    # rygiel


def zawiasy(S, K):
    ox, oy, oz = ZAWIAS
    for y in (.16, .72, 1.28):
        for i, y0 in enumerate(np.arange(5) * .018 + y - .045):
            T, o = (S, a(ZAWIAS)) if i % 2 == 0 else (K, np.zeros(3))
            T.walec("stal", o + (-.014, y0 + .0008, -.002), o + (-.014, y0 + .0172, -.002), .0055, 10, None, .0008, "starta")
        pudlo(K, "stal", -.0115, -.009, y - .043, y + .043, 0, .032, .0005)


sc = lambda y: XK - .055 - (H - y) / (H - KUCH) * .41                       # oś schodków: x na wysokości y


def policzek(S, z, w, gora):
    """Blacha z okrągłymi otworami, przycięta poziomo u góry i przy podłodze; ściany w płaszczyźnie z, nachylone jak schodki."""
    gr = .007; P = lambda x, y, zz: a((x, y, zz))
    dx = sc(gora) - sc(KUCH); pol = w * np.hypot(dx, gora - KUCH) / (gora - KUCH)      # pół szerokości mierzone poziomo
    n = 11; ys = np.linspace(KUCH, gora, n + 1); r = w * .56
    for y0, y1 in zip(ys[:-1], ys[1:]):
        ym = (y0 + y1) / 2; c = a((sc(ym), ym))
        rog = [a((sc(y0) - pol, y0)), a((sc(y0) + pol, y0)), a((sc(y1) + pol, y1)), a((sc(y1) - pol, y1))]
        pelny = y0 < KUCH + .05 or y1 > gora - .05
        if pelny:
            for zn in (-1, 1): S.quad("ziel", *[P(*q, z + zn * gr / 2) for q in rog], [(0, 0, zn)] * 4)
            continue
        kat = np.linspace(0, 2 * np.pi, 25); kolo = c + r * np.stack([np.cos(kat), np.sin(kat)], 1); obw = []
        for d in kolo - c:                                                  # punkt brzegu pola w tym samym kierunku co punkt koła
            t = 1e9
            for p, q in zip(rog, rog[1:] + rog[:1]):
                e = q - p; m = d[0] * e[1] - d[1] * e[0]
                if abs(m) > 1e-12:
                    u = ((p - c)[0] * e[1] - (p - c)[1] * e[0]) / m
                    if u > 0: t = min(t, u)
            obw.append(c + d * t)
        for i in range(24):
            for zn in (-1, 1): S.quad("ziel", P(*kolo[i], z + zn * gr / 2), P(*kolo[i + 1], z + zn * gr / 2), P(*obw[i + 1], z + zn * gr / 2), P(*obw[i], z + zn * gr / 2), [(0, 0, zn)] * 4)
            m0, m1 = [a((*(-(kolo[k] - c) / r), 0)) for k in (i, i + 1)]
            S.quad("alu", P(*kolo[i], z - gr / 2), P(*kolo[i], z + gr / 2), P(*kolo[i + 1], z + gr / 2), P(*kolo[i + 1], z - gr / 2), [m0, m0, m1, m1])
    for s in (-1, 1):                                                       # wywinięte brzegi
        q0, q1 = a((sc(KUCH) + s * pol, KUCH)), a((sc(gora) + s * pol, gora)); t = (q1 - q0) / np.linalg.norm(q1 - q0); nn = s * a((t[1], -t[0])) * .003
        for zn in (-1, 1):
            f = [P(*(q0 + zn * nn), z - .012), P(*(q0 + zn * nn), z + .012), P(*(q1 + zn * nn), z + .012), P(*(q1 + zn * nn), z - .012)]
            S.quad("ziel", *f, [(*(zn * nn / .003), 0)] * 4)
        for zz in (z - .012, z + .012): S.quad("alu", P(*(q0 - nn), zz), P(*(q0 + nn), zz), P(*(q1 + nn), zz), P(*(q1 - nn), zz))


def drabinka(S):
    ZL, ZR, w, gora = 6.165, 6.635, .070, 2.20
    k = a((sc(H) - sc(KUCH), H - KUCH, 0)); k /= np.linalg.norm(k); pop = a((-k[1], k[0], 0))     # wzdłuż i prostopadle, w stronę wchodzącego
    for z in (ZL, ZR):
        do = 1 if z == ZL else -1
        policzek(S, z, w, gora)
        pudlo(S, "alu", sc(KUCH) - .09, sc(KUCH) + .09, KUCH, KUCH + .005, z - .03, z + .03, kr="starta")          # stopa
        for x in (-.07, .07): S.walec("stal", (sc(KUCH) + x, KUCH + .005, z - do * .02), (sc(KUCH) + x, KUCH + .011, z - do * .02), .007, 6, None, .001, "starta")
        pudlo(S, "alu", sc(gora) - .02, XK - .002, 2.165, 2.215, z - do * .004 - .004, z - do * .004 + .004, kr="starta")   # wspornik do krawędzi pokładu
        y0, y1, odl = 1.05, 2.05, .13                                      # poręcz równoległa do policzka
        A, B = a((sc(y0), y0, z)) + pop * w, a((sc(y1), y1, z)) + pop * w
        pts = [A]
        for c, zn in ((A, 1), (B, -1)):
            r0, r1, r2 = c + pop * (odl - .05), c + pop * odl, c + pop * odl + k * .05 * zn
            pts += [(1 - t) ** 2 * r0 + 2 * t * (1 - t) * r1 + t * t * r2 for t in (np.linspace(0, 1, 6) if zn > 0 else np.linspace(1, 0, 6))]
        S.rurka("starta", pts + [B], .011, 12)
        for c in (A, B): S.walec("alu", c, c + pop * .008, .022, 14, None, .0015, "starta")
    for y in np.arange(KUCH + .25, H - .1, .25):                           # stopnie co 25 cm: blacha z noskiem i gumowymi listwami
        x = sc(y); z0, z1, g = ZL + .0035, ZR - .0035, .078
        pudlo(S, "ziel", x - g, x + g, y - .008, y, z0, z1, kr="starta")
        pudlo(S, "ziel", x - g, x - g + .005, y - .032, y - .006, z0, z1, kr="starta")
        pudlo(S, "ziel", x + g - .004, x + g, y - .026, y - .006, z0, z1)
        for q in np.linspace(x - g + .016, x + g - .022, 5): pudlo(S, "guma", q - .008, q + .008, y - .001, y + .003, z0 + .012, z1 - .012, .001)
        for z, n in ((ZL - .0035, -1), (ZR + .0035, 1)):
            for q in (x - .055, x + .055): S.nit("alu", a((q, y - .016, z)), (0, 0, n), UP, .006, .003)


if __name__ == "__main__":
    St, Kl = Siatka(), Siatka()
    krawedz_pokladu(St); lata(St); scianka(St); drabinka(St); drzwi(Kl); zawiasy(St, Kl)
    zapisz(os.path.join(KAT, "ZEJSCIE.glb"), {"ZEJSCIE_STALE": St, "ZEJSCIE_DRZWI": Kl}, MAT)
