"""Zejście 53 z pokładu lotniczego do kuchni: rama otworu, klapa, drabinka z poręczami → assets/stanowiska/ZEJSCIE.glb.

  python3 zejscie.py [KATALOG assets/stanowiska]     (tylko numpy)

Węzły: ZEJSCIE_STALE (układ modelu: x w prawo, y nad stępką, z od nosa), ZEJSCIE_KLAPA (początek = zawias ZAWIAS, zamknięta).
Drabinka wznosi się DO DZIOBU: na górze wychodzi się na wolny pokład, na dole staje się przed pompami, przy drzwiach dźwigara.
Do 2026-12-25 wznosiła się do tyłu: góra kończyła się pod fotelem mechanika, a dół 7 cm od grodzi 11. Ten sam kierunek ma profil
LADDER_53 w PBM3D_geometria.json (m05_23_wnetrze.py). Stare bryły z siatki WNETRZE ukrywa samolot.gdshader (dziob_stary).

Skrypt skraca też od przodu dwie maty w STATION_FE.glb (GPT RC6A), które leżały na otworze; po mechanik_gpt.py uruchomić ponownie.

Źródła: AN 01-35ED-1 I-1b(2) „flight of steps”, SAD s. 85 poz. 53 STEPS. Oba pokazują schodki z LEWEGO przejścia, bez klapy
w podłodze; miejsce otworu i klapa to układ gry. C = ocena: wszystkie wymiary, profile, barwy.
"""
import json, os, struct, sys
import numpy as np
from siatka_glb import Siatka, zapisz

KAT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../game/assets/stanowiska")
X0, X1, S0, S1, H = .18, .72, 5.72, 6.32, 2.25     # otwór w pokładzie (geometria.wnetrze.otwory_podlog)
XP = .672                                          # prawa krawędź światła: dalej stoi już szafa GO-9 (od x 0,695)
KUCH = .75
ZAWIAS = (.180, 2.262, 6.02)                       # ta sama stała w Gra/KokpitAwarie.cs
PRZOD_MAT = 6.336                                  # nowa przednia krawędź mat mechanika (płyta fotela zaczyna się na 6,343)

MAT = {"ziel": ("WL_ziel", (104, 117, 82), .1, .7),        # farba z mapami jak ramy włazów (Kokpit.FarbaWlazow)
       "deska": ("ZE_deska", (120, 84, 56), .05, .6),      # tekstura desek pokładu (Kokpit.ZbudujZejscie)
       "alu": ("ZE_alu", (150, 153, 152), .85, .45), "starta": ("ZE_starta", (178, 180, 178), .9, .38),
       "guma": ("ZE_guma", (34, 34, 33), 0., .85), "stal": ("ZE_stal", (120, 122, 124), .9, .4)}
a = np.asarray


def nity(S, p, q, n, t, ile, r=.0045):
    for k in np.linspace(0, 1, ile): S.nit("alu", a(p, float) * (1 - k) + a(q, float) * k, n, t, r, .0018)


def pudlo(S, m, x0, x1, y0, y1, z0, z1, faz=.0012, kr=None):
    S.klocek(m, ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), (x1 - x0, y1 - y0, z1 - z0), faz, kr)


def rama(S):
    """Kątownik wokół otworu: półka na deskach, ścianka zakrywająca ich brzeg, niżej listwa, na której leży klapa."""
    g, d, w = H + .003, 2.205, .026
    pudlo(S, "alu", X0 - w, XP + .02, H - .001, g, S0 - w, S0, kr="starta")
    pudlo(S, "alu", X0 - w, XP + .02, H - .001, g, S1, S1 + .012, kr="starta")
    pudlo(S, "alu", X0 - w, X0, H - .001, g, S0, S1, kr="starta")
    pudlo(S, "alu", XP, X1, H - .012, g, S0, S1, kr="starta")               # zaślepka pod przodem szafy GO-9
    for z0, z1 in ((S0, S0 + .004), (S1 - .004, S1)): pudlo(S, "ziel", X0, XP, d, H, z0, z1)
    for x0, x1 in ((X0, X0 + .004), (XP - .004, XP)): pudlo(S, "ziel", x0, x1, d, H, S0, S1)
    for z0, z1 in ((S0 + .004, S0 + .018), (S1 - .018, S1 - .004)): pudlo(S, "ziel", X0 + .004, XP - .004, 2.222, 2.230, z0, z1)
    up, ex, ez = (0, 1, 0), (1, 0, 0), (0, 0, 1)
    nity(S, (X0 - w / 2, g, S0 - w / 2), (XP, g, S0 - w / 2), up, ex, 9)
    nity(S, (X0 - w * .62, g, S0 + .04), (X0 - w * .62, g, S1 - .04), up, ez, 9)


def klapa(S):
    """W układzie zawiasu. Po otwarciu (180°) leży spodem do góry na pokładzie od strony osi kadłuba, więc spód jest gładki."""
    ox, oy, oz = ZAWIAS
    x0, x1, z0, z1 = X0 + .007 - ox, XP - .007 - ox, S0 + .007 - oz, S1 - .007 - oz
    yg, yd = 2.256 - oy, 2.234 - oy
    ux0, ux1, uz = x1 - .062, x1 - .034, .058                               # szczelina uchwytu na wylot
    r = .016                                                               # okucie brzegu
    for q0, q1, p0, p1 in ((x0, x1, z0, z0 + r), (x0, x1, z1 - r, z1), (x0, x0 + r, z0 + r, z1 - r), (x1 - r, x1, z0 + r, z1 - r)):
        pudlo(S, "alu", q0, q1, yd, yg, p0, p1, kr="starta")
    # deski od góry, od spodu blacha w kolorze wnętrza
    for m, y0, y1 in (("deska", yd + .006, yg - .002), ("ziel", yd + .002, yd + .006)):
        for q0, q1, p0, p1 in ((x0 + r, ux0, z0 + r, z1 - r), (ux1, x1 - r, z0 + r, z1 - r), (ux0, ux1, z0 + r, -uz), (ux0, ux1, uz, z1 - r)):
            pudlo(S, m, q0, q1, y0, y1, p0, p1, .0003)
    for q0, q1, p0, p1 in ((ux0 - .008, ux0, -uz - .008, uz + .008), (ux1, ux1 + .008, -uz - .008, uz + .008), (ux0, ux1, -uz - .008, -uz), (ux0, ux1, uz, uz + .008)):
        pudlo(S, "starta", q0, q1, yd + .0005, yg - .0005, p0, p1, .001)
    for x in np.linspace(x0 + .07, ux0 - .06, 4):                           # paski przeciwpoślizgowe na wierzchu, żebra na spodzie
        pudlo(S, "guma", x - .014, x + .014, yg - .002, yg, z0 + .05, z1 - .05, .0006)
        pudlo(S, "ziel", x - .012, x + .012, yd - .002, yd + .003, z0 + .04, z1 - .04, .0015)
    for x in (x0 + r / 2, x1 - r / 2):
        nity(S, (x, yg, z0 + .02), (x, yg, z1 - .02), (0, 1, 0), (0, 0, 1), 9, .0035)
        nity(S, (x, yd, z0 + .02), (x, yd, z1 - .02), (0, -1, 0), (0, 0, 1), 9, .0035)


def zawias(S, K):
    """Zawias taśmowy wzdłuż lewej krawędzi: ogniwa na przemian na ramie i na klapie."""
    b = np.linspace(S0 + .03, S1 - .03, 14)
    for i, (p, q) in enumerate(zip(b[:-1], b[1:])):
        o = a(ZAWIAS) if i % 2 else np.zeros(3); T = K if i % 2 else S
        P = lambda z: a((ZAWIAS[0], ZAWIAS[1], z)) - o
        T.walec("stal", P(p + .0008), P(q - .0008), .0055, 10, None, .0008, "starta")
        if i % 2: pudlo(T, "stal", 0, .012, -.0075, -.0045, p - o[2], q - o[2], .0005)
        else: pudlo(T, "stal", X0 - .012, X0, H + .002, H + .008, p, q, .0005)


sc = lambda y: 5.775 + (H - y) / (H - KUCH) * .51                           # oś drabinki: s na wysokości y


def drabinka(S):
    gora, w, gr = 2.20, .048, .007                                         # policzki przycięte poziomo u góry i przy podłodze
    XL, XR = .214, .650
    k = a((0, H - KUCH, -.51)); k /= np.linalg.norm(k); pop = a((0, -k[2], k[1]))    # wzdłuż policzka i prostopadle, w stronę wchodzącego
    for x in (XL, XR):
        p = [a((0, KUCH, sc(KUCH) - w)), a((0, KUCH, sc(KUCH) + w)), a((0, gora, sc(gora) + w)), a((0, gora, sc(gora) - w))]
        for z in (-1, 1): S.quad("ziel", *[q + (x + z * gr, 0, 0) for q in p], [(z, 0, 0)] * 4)
        for q, r in zip(p, p[1:] + p[:1]): S.quad("ziel", q + (x - gr, 0, 0), q + (x + gr, 0, 0), r + (x + gr, 0, 0), r + (x - gr, 0, 0))
        do = 1 if x == XL else -1                                          # wywinięte brzegi ceownika do środka
        for z in (-1, 1):
            c0, c1 = a((x + do * .014, KUCH, sc(KUCH) + z * (w - .004))), a((x + do * .014, gora, sc(gora) + z * (w - .004)))
            for e in (-.003, .003): S.quad("ziel", c0 + (-.012, 0, e), c0 + (.012, 0, e), c1 + (.012, 0, e), c1 + (-.012, 0, e))
        pudlo(S, "alu", x - .03, x + .03, KUCH, KUCH + .005, sc(KUCH) - .062, sc(KUCH) + .062, kr="starta")          # stopa
        for z in (-.05, .05): S.walec("stal", (x + do * -.018, KUCH + .005, sc(KUCH) + z), (x + do * -.018, KUCH + .011, sc(KUCH) + z), .007, 6, None, .001, "starta")
        pudlo(S, "alu", x - .012, x + .012, gora - .05, H - .046, S0 + .004, sc(gora) - w + .012, kr="starta")        # wspornik do ramy otworu
        # poręcz: z policzka, równolegle do drabinki, z powrotem pod pokładem
        y0, y1, odl = 1.02, 2.02, .15
        A, B = a((x, y0, sc(y0))), a((x, y1, sc(y1))); zew = a((-do * .012, 0, 0))
        pts = [A + zew]
        for c, z in ((A, 1), (B, -1)):
            r0, r1, r2 = c + zew + pop * (odl - .05), c + zew + pop * odl, c + zew + pop * odl + k * .05 * z
            pts += [(1 - t) ** 2 * r0 + 2 * t * (1 - t) * r1 + t * t * r2 for t in (np.linspace(0, 1, 6) if z > 0 else np.linspace(1, 0, 6))]
        S.rurka("starta", pts + [B + zew], .011, 12)
        for c in (A, B): S.walec("alu", c + zew, c + zew + pop * .008, .022, 14, None, .0015, "starta")
        nity(S, A * .985 + B * .015 + (-do * gr, 0, 0), A * .015 + B * .985 + (-do * gr, 0, 0), (-do, 0, 0), k, 2)
    for y in np.arange(KUCH + .25, H - .1, .25):                           # stopnie co 25 cm: blacha z noskiem i gumowymi listwami
        z = sc(y); x0, x1, g = XL + gr, XR - gr, .076
        pudlo(S, "ziel", x0, x1, y - .008, y, z - g, z + g, kr="starta")
        pudlo(S, "ziel", x0, x1, y - .032, y - .006, z + g - .005, z + g, kr="starta")
        pudlo(S, "ziel", x0, x1, y - .026, y - .006, z - g, z - g + .004)
        for q in np.linspace(z - g + .022, z + g - .016, 5): pudlo(S, "guma", x0 + .012, x1 - .012, y - .001, y + .003, q - .008, q + .008, .001)
        for x, n in ((XL - gr, -1), (XR + gr, 1)):
            for q in (z - .022, z + .022): S.nit("alu", a((x, y - .016, q)), (n, 0, 0), (0, 1, 0), .006, .003)


def skroc_maty(plik):
    """Przednie brzegi dwóch mat (pod fotelem i od strony osi kadłuba) cofnięte za otwór; ponowne uruchomienie nic nie zmienia."""
    d = bytearray(open(plik, "rb").read()); n = struct.unpack("<I", d[12:16])[0]; j = json.loads(d[20:20 + n]); baza = 20 + n + 8; ile = 0
    for w in j["nodes"]:
        if w.get("name") not in ("STATION_FE_BAZA", "STATION_FE_DETAL"): continue
        for p in j["meshes"][w["mesh"]]["primitives"]:
            ac = j["accessors"][p["attributes"]["POSITION"]]; bv = j["bufferViews"][ac["bufferView"]]
            assert ac["componentType"] == 5126 and bv.get("byteStride", 12) == 12
            P = np.frombuffer(d, "<f4", ac["count"] * 3, baza + bv.get("byteOffset", 0) + ac.get("byteOffset", 0)).reshape(-1, 3)
            k = (P[:, 0] < .7545) & (P[:, 1] < 2.262) & (P[:, 1] > 2.24) & (P[:, 2] < 6.14); ile += k.sum()
            P[k, 2] += PRZOD_MAT - 6.09                                     # nity i żebra razem z brzegiem; min/max w nagłówku zostaje (z zapasem)
    if ile: open(plik, "wb").write(d)
    print(plik, "przesunięte wierzchołki mat:", ile)


if __name__ == "__main__":
    St, Kl = Siatka(), Siatka()
    rama(St); klapa(Kl); zawias(St, Kl); drabinka(St)
    zapisz(os.path.join(KAT, "ZEJSCIE.glb"), {"ZEJSCIE_STALE": St, "ZEJSCIE_KLAPA": Kl}, MAT)
    skroc_maty(os.path.join(KAT, "STATION_FE.glb"))
