# Km Browning AN-M2 .50 do wieżyczek i na burty (Claude, 2026-12-22): zastępuje gładkie bryły M05.28 (materiał MAT_KM_Stal).
#   python3 km_m2.py [WYJSCIE.glb]     (tylko numpy)
# Węzły w osi elewacji stanowiska (−z = lufa, y = góra): KM_WIEZA (2 km ±0,22 m, kołyski, ładowarki, taśma),
# KM_WIEZA_CELOWNIK (korpus celownika wieżyczki grzbietowej i ogonowej),
# KM_BURTA (km z rękojeściami, celownikiem pierścieniowym, skrzynką i taśmą na łożu). Długość 1,45 m i oś luf jak w M05.28.
# Źródła: A = AN 01-35ED-1 rys. 64 (km burtowy: osłona lufy z otworami, taśma z boku, rękojeści), rozdz. V par. 5: elektryczna
#   ładowarka na wewnętrznym boku km, zasilanie taśmą przez podajnik wspomagający, osobna pokrywa km i kołyski;
#   B = ogólnie znany kształt AN-M2 (długość 57″, lufa 36″, pokrywa z zatrzaskiem, rurka zderzaka w tylcu, rączka napinacza).
# C = ocena: wymiary drobnych części, kształt skrzynki przy łożu, barwy i przetarcia krawędzi.
import os, sys
import numpy as np
from siatka_glb import Siatka, zapisz
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../game/assets/stanowiska/KM_M2.glb")


def naboje(S, sr, kier, dl=0.115, r=0.0088):
    """Nabój .50 w ogniwie: łuska, pocisk, dwa pierścienie ogniwa (dla dl łuski z pociskiem 0,138 m)."""
    k = np.asarray(kier, float); s = np.asarray(sr, float)
    S.rurka("mosiadz", [s - k * .068, s + k * .012, s + k * .028], np.array([r, r, .0068]), 8, True)
    S.rurka("pocisk", [s + k * .028, s + k * .048, s + k * .068], np.array([.0065, .0055, .0012]), 8)
    for o in (-.045, -.012): S.rurka("ogniwo", [s + k * (o - .006), s + k * (o + .006)], .0102, 8)


def tasma(S, pts):
    """Naboje co 23 mm wzdłuż łamanej; pociski do przodu (−z)."""
    pts = np.asarray(pts, float); L = np.r_[0, np.cumsum(np.linalg.norm(np.diff(pts, axis=0), axis=1))]
    for q in np.arange(0.01, L[-1], 0.0235): naboje(S, [np.interp(q, L, pts[:, i]) for i in range(3)], (0, 0, -1))


def km(S, x, z0, wew):
    """z0 = przód komory zamkowej; wew = strona (±1), po której stoi ładowarka / rączka; taśma wchodzi z drugiej."""
    K = lambda c, w, m="stal", f=.002: S.klocek(m, np.add((x, 0, z0), c), w, f, "starta")
    W = lambda a, b, r, m="stal", n=20, r2=None: S.walec(m, np.add((x, 0, z0), a), np.add((x, 0, z0), b), r, n, r2, .0015, "starta")
    # komora zamkowa: dwie płyty boczne, dno, wierzch cofnięty
    K((0, -.004, .305), (.072, .130, .600))
    for zn in (-1, 1):
        K((zn * .041, -.012, .290), (.009, .124, .570), "stal", .0015)
        for i in range(12):                                                        # nity płyt bocznych
            for h in (-.064, .040): S.nit("starta", np.array([x + zn * .0455, h, z0 + .03 + i * .047]), (zn, 0, 0), (0, 0, 1), .0045, .002)
        K((zn * .0465, -.030, .16), (.004, .030, .10), "stal", .001)
    K((0, .070, .215), (.080, .030, .330)); K((0, .087, .20), (.058, .008, .270)); K((0, .072, .400), (.050, .022, .040))   # pokrywa podajnika, żebro, zatrzask
    W((-.046, .066, .055), (.046, .066, .055), .009)                                # sworzeń zawiasu pokrywy
    K((0, .062, .50), (.070, .012, .17)); K((0, -.076, .30), (.060, .016, .34))
    K((0, 0, .612), (.084, .150, .014)); W((0, -.012, .618), (0, -.012, .648), .024); W((0, -.012, .645), (0, -.012, .655), .017, "starta")   # tylec, rurka zderzaka
    K((0, .052, .625), (.030, .022, .018))
    # czop przedni i osłona lufy z otworami
    K((0, -.004, .004), (.082, .110, .034)); W((0, 0, -.012), (0, 0, -.300), .0335, "stal", 24); W((0, 0, -.012), (0, 0, -.030), .037); W((0, 0, -.284), (0, 0, -.302), .036)
    for i in range(7):
        for k in range(8):
            f = (k + .5 * (i % 2)) * np.pi / 4; n = np.array([np.cos(f), np.sin(f), 0])
            S.tarcza("otwor", np.array([x, 0, z0 - .052 - i * .0365]) + n * .0335, n, .0095, 10, .0004)
    W((0, 0, -.300), (0, 0, -.770), .0205, "stal", 20, .0165); W((0, 0, -.755), (0, 0, -.830), .0265); S.tarcza("otwor", (x, 0, z0 - .8301), (0, 0, -1), .0075, 10, .0006)
    # strona wewnętrzna: ładowarka elektryczna na km wieżyczkowym albo rączka napinacza
    return K, W


def lad(S, x, z0, wew):
    K = lambda c, w, m="czarny", f=.003: S.klocek(m, np.add((x, 0, z0), c), w, f, "starta")
    K((wew * .068, -.022, .33), (.040, .062, .260)); S.walec("czarny", (x + wew * .068, .030, z0 + .24), (x + wew * .068, .030, z0 + .41), .021, 18, None, .002, "starta")
    K((wew * .068, .030, .435), (.030, .036, .040)); K((wew * .090, -.022, .27), (.004, .030, .055), "tabliczka", .001)
    for a in (-.09, 0, .09): S.walec("starta", (x + wew * .088, -.044, z0 + .33 + a), (x + wew * .0915, -.044, z0 + .33 + a), .005, 8, None, .001)
    S.rurka("kabel", [(x + wew * .068, .030, z0 + .455), (x + wew * .066, .020, z0 + .50), (x + wew * .060, -.05, z0 + .53), (x + wew * .05, -.12, z0 + .50), (x + wew * .04, -.17, z0 + .40)], .006, 8)


V = Siatka()
for zn in (-1, 1):
    x = .22 * zn; km(V, x, -.22, -zn); lad(V, x, -.22, -zn)
    # kołyska, czop elewacji, podajnik wspomagający z taśmą z zewnątrz
    V.klocek("oliwka", (x, -.108, .02), (.060, .030, .36), .003, "starta"); V.klocek("oliwka", (x, -.112, -.02), (.090, .060, .070), .004, "starta")
    V.walec("stal", (.30 * zn, -.10, -.02), (.255 * zn, -.10, -.02), .030, 24, None, .003, "starta")
    for z in (-.12, .16): V.walec("starta", (x - .034, -.10, z), (x + .034, -.10, z), .007, 10)
    V.klocek("oliwka", (x + zn * .072, .030, -.10), (.050, .075, .165), .004, "starta")
    tasma(V, [(x + zn * .040, .052, -.10), (x + zn * .075, .062, -.10), (x + zn * .100, .040, -.10), (x + zn * .108, -.02, -.10), (x + zn * .108, -.24, -.10)])
    for z in (-.176, -.022): V.klocek("oliwka", (x + zn * .108, -.14, z), (.034, .20, .003), .0005)   # rynna taśmy
# korpus celownika Mk 9 pod szybką odbłyśnika (szybka zostaje z modelu: środek y +0,04, z −0,12); dziobowa ma własny (WIEZ_BOW.glb)
KM, V = V, Siatka()
V.klocek("czarny", (0, -.030, -.100), (.064, .050, .105), .006, "starta"); V.walec("czarny", (0, -.004, -.115), (0, .004, -.115), .024, 24, None, .001, "starta")
V.walec("czarny", (.032, -.030, -.085), (.050, -.030, -.085), .011, 16, None, .002, "starta"); V.klocek("czarny", (0, -.034, -.040), (.040, .030, .020), .003, "starta")
for zn in (-1, 1): V.klocek("czarny", (.0425 * zn, .036, -.120), (.004, .084, .010), .001, "starta")
V.klocek("oliwka", (0, -.075, -.110), (.030, .050, .040), .003, "starta"); V.klocek("oliwka", (0, -.098, -.060), (.34, .012, .030), .002, "starta")
V.rurka("kabel", [(-.02, -.045, -.040), (-.03, -.07, -.01), (-.06, -.10, -.02), (-.12, -.11, -.03)], .005, 8)

B = Siatka(); z0 = -.18; km(B, 0, z0, 1)
for zn in (-1, 1):                                                                   # rękojeści łopatkowe: drewno na trzpieniu, ramiona
    B.klocek("stal", (zn * .038, -.012, z0 + .632), (.050, .018, .014), .002, "starta")
    B.rurka("drewno", [(zn * .062, .046, z0 + .672), (zn * .062, .036, z0 + .672), (zn * .062, -.010, z0 + .674), (zn * .062, -.060, z0 + .672), (zn * .062, -.070, z0 + .672)], np.array([.010, .0155, .0175, .0155, .010]), 14, True)
    for h in (.050, -.074): B.klocek("stal", (zn * .062, h, z0 + .655), (.020, .008, .050), .002, "starta")
B.klocek("stal", (0, .018, z0 + .640), (.032, .040, .006), .002, "starta")            # spust motylkowy
B.klocek("stal", (.050, .004, z0 + .22), (.008, .014, .16), .002, "starta"); B.walec("stal", (.050, .004, z0 + .16), (.098, .004, z0 + .16), .009, 14, None, .002, "starta")   # napinacz
k = np.arange(25) * 2 * np.pi / 24                                                    # celownik pierścieniowy i muszka (środek +0,20 / +0,12 jak dotąd)
B.rurka("stal", [(.055 * np.cos(a), .200 + .055 * np.sin(a), z0 + .15) for a in k], .0032, 8); B.rurka("stal", [(.018 * np.cos(a), .200 + .018 * np.sin(a), z0 + .15) for a in k], .0018, 6)
for a in (np.pi / 2, np.pi * 7 / 6, np.pi * 11 / 6): B.rurka("stal", [(.018 * np.cos(a), .2 + .018 * np.sin(a), z0 + .15), (.055 * np.cos(a), .2 + .055 * np.sin(a), z0 + .15)], .0016, 6)
B.rurka("stal", [(0, .088, z0 + .19), (0, .145, z0 + .15)], .0055, 10); B.klocek("stal", (0, .096, z0 + .19), (.030, .010, .040), .002, "starta")
B.rurka("stal", [(0, .030, z0 - .285), (0, .120, z0 - .285)], np.array([.0055, .0025]), 8); B.walec("stal", (0, .118, z0 - .285), (0, .124, z0 - .285), .004, 8, None, .001)
B.klocek("oliwka", (0, -.092, .06), (.070, .016, .34), .002, "starta")                 # sanki łoża
for zn in (-1, 1): B.walec("oliwka", (zn * .050, -.092, -.08), (zn * .050, -.092, .26), .015, 16, None, .003, "starta")   # cylindry łoża hydraulicznego Mk I
# skrzynka 300 nabojów przy łożu, po lewej stronie km; taśma łukiem do podajnika
B.klocek("oliwka", (-.150, -.055, z0 + .16), (.110, .170, .260), .004, "starta"); B.klocek("oliwka", (-.150, .034, z0 + .235), (.114, .008, .112), .002, "starta")
for h in (-.10, -.03): B.klocek("oliwka", (-.2065, h, z0 + .16), (.004, .010, .230), .001, "starta")
B.klocek("tabliczka", (-.2065, -.066, z0 + .16), (.003, .030, .070), .0005); B.klocek("stal", (-.150, .042, z0 + .235), (.040, .010, .016), .002, "starta")
B.klocek("oliwka", (-.080, -.110, z0 + .16), (.060, .012, .16), .002, "starta")
tasma(B, [(-.150, -.010, z0 + .100), (-.150, .040, z0 + .100), (-.135, .066, z0 + .100), (-.100, .074, z0 + .100), (-.060, .056, z0 + .100), (-.036, .046, z0 + .100)])

zapisz(OUT, {"KM_WIEZA": KM, "KM_WIEZA_CELOWNIK": V, "KM_BURTA": B}, {
    "stal": ("MAT_M2_stal", (50, 51, 54), .75, .46), "starta": ("MAT_M2_stal_starta", (112, 112, 110), .85, .38), "czarny": ("MAT_M2_czarny", (30, 31, 31), .15, .55),
    "otwor": ("MAT_M2_otwor", (6, 6, 6), 0, .95), "oliwka": ("MAT_M2_oliwka", (78, 84, 56), .1, .66), "mosiadz": ("MAT_M2_mosiadz", (176, 140, 72), .85, .34),
    "pocisk": ("MAT_M2_pocisk", (150, 92, 58), .8, .4), "ogniwo": ("MAT_M2_ogniwo", (64, 62, 58), .7, .5), "drewno": ("MAT_M2_drewno", (92, 60, 34), 0, .6),
    "kabel": ("MAT_M2_kabel", (24, 24, 23), 0, .75), "tabliczka": ("MAT_M2_tabliczka", (150, 146, 128), .5, .5)})
