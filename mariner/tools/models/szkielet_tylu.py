# Szkielet kadłuba od środka: wręgi, podłużnice, nity, rurki instalacji w tyle samolotu i w przedziale koi (Claude, 2026-12-22).
#   python3 szkielet_tylu.py [WYJSCIE.glb]     (tylko numpy; układ modelu gry: x w prawo, y w górę od stępki, z od nosa do tyłu)
#
# Położenie lica (poszycie albo wykładzina GPT) bierze się promieniami z siatek gry, więc po zmianie kadłuba wystarczy uruchomić ponownie.
# Źródła: A = AN 01-35ED-1 rys. 64 (przedział strzelca burtowego: wręgi z kołnierzem i nitami, gęste podłużnice, rurki i kable
#   pod sufitem, szyna nad włazem), rys. 2; B = przekrój prasowy (PBM_cutaway): gęste wręgi w tunelu do wieżyczki ogonowej.
# WYPOSAZENIE_TYL: pomost i prowadnice amunicji w tunelu, skrzynka elektryczna przy włazie, pościel na kojach, drobiazgi w kuchni.
# C = założenia: rozstaw wręg 0,40/0,46 m, przekroje blach, liczba podłużnic, przebieg rurek.
import json, os, struct, sys
import numpy as np
from siatka_glb import Siatka, zapisz

TU = os.path.dirname(os.path.abspath(__file__))
GRA = os.path.join(TU, "../../game/assets")
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(GRA, "stanowiska/SZKIELET_TYL.glb")


def siatki(plik, materialy, zmin, zmax):
    b = open(plik, "rb").read(); n = struct.unpack("<I", b[12:16])[0]; j = json.loads(b[20:20 + n]); d = b[28 + n:]

    def acc(i, k):
        a = j["accessors"][i]; v = j["bufferViews"][a["bufferView"]]
        dt = {5126: np.float32, 5125: np.uint32, 5123: np.uint16}[a["componentType"]]
        o = v.get("byteOffset", 0) + a.get("byteOffset", 0); st = v.get("byteStride", 0) or k * dt().itemsize
        ix = (np.arange(a["count"])[:, None] * st + np.arange(k * dt().itemsize)[None]).ravel() + o
        return np.frombuffer(np.frombuffer(d, np.uint8)[ix].tobytes(), dt).reshape(-1, k)
    wyn = []
    for w in j["nodes"]:
        if "mesh" not in w or w.get("name", "").startswith(("PIV_", "RIG_", "FRG_", "WIEZ_", "WLAZ_")): continue
        for pr in j["meshes"][w["mesh"]]["primitives"]:
            if j["materials"][pr["material"]]["name"] not in materialy: continue
            P = acc(pr["attributes"]["POSITION"], 3).astype(float) + np.array(w.get("translation", [0, 0, 0]))
            T = P[acc(pr["indices"], 1).reshape(-1, 3).astype(int)]
            wyn.append(T[(T[:, :, 2].max(1) > zmin) & (T[:, :, 2].min(1) < zmax)])
    return np.concatenate(wyn)


TRI = np.concatenate([
    siatki(f"{GRA}/samolot/PBM3D_gra.glb", {"MAT_Hull", "MAT_HATCH_SEAM"}, 2.9, 23.2),
    siatki(f"{GRA}/stanowiska/SRODEK_TYL_WYPOSAZENIE.glb", {"MID_V06_liner_paint", "MID08_CEILING_INNER_ONLY"}, 2.9, 23.2)])


def przekroj(z):
    """Odcinki przecięcia poszycia i wykładziny płaszczyzną z."""
    a = TRI[:, :, 2] - z
    T = TRI[(a.min(1) < 0) & (a.max(1) >= 0)]; a = T[:, :, 2] - z
    pkt = []
    for i, k in ((0, 1), (1, 2), (2, 0)):
        t = a[:, i] / np.where(a[:, i] == a[:, k], 1, a[:, i] - a[:, k])
        ok = (a[:, i] < 0) != (a[:, k] < 0)
        pkt.append(np.where(ok[:, None], T[:, i, :2] + t[:, None] * (T[:, k, :2] - T[:, i, :2]), np.nan))
    P = np.stack(pkt, 1)
    kol = np.argsort(np.isnan(P[:, :, 0]), axis=1, kind="stable")[:, :2]
    return P[np.arange(len(P))[:, None], kol]


def lico(z, kat, hc):
    """Odległość od osi (0,hc) do pierwszej powierzchni; kat 0 = prawo, 90° = góra."""
    O = przekroj(z); A = O[:, 0] - (0, hc); D = O[:, 1] - O[:, 0]
    wyn = np.full(len(kat), np.nan)
    for i, f in enumerate(kat):
        c, s = np.cos(f), np.sin(f)
        m = D[:, 0] * s - D[:, 1] * c
        m = np.where(np.abs(m) < 1e-12, 1e-12, m)
        u = -(A[:, 0] * s - A[:, 1] * c) / m
        r = (A[:, 0] + u * D[:, 0]) * c + (A[:, 1] + u * D[:, 1]) * s
        ok = (u >= -1e-6) & (u <= 1 + 1e-6) & (r > 0.25)
        if ok.any(): wyn[i] = r[ok].min()
    return wyn


S = Siatka(); pasek = S.pasek; rurka = S.rurka
def nit(p, n, t): S.nit("nit", p, n, t)


# ---------------------------------------------------------------- przedziały
PODLOGA = json.load(open(f"{GRA}/samolot/PBM3D_geometria.json"))["wnetrze"]["podlogi"]
def podloga(z):
    if z < 7.1: return 0.75
    if z < 16.16: return 1.05
    pr = next(p for p in PODLOGA if p["nazwa"] == "FLOOR_pomost_76")["profil"]
    return float(np.interp(z, [a for a, _ in pr], [b for _, b in pr]))


def wolne(x, h, z, zapas=0.0):
    """False tam, gdzie szkielet nie może wejść: włazy H03 z miejscem na odsuwanie, kopuła grzbietowa, iluminatory P02 i P03."""
    if 13.90 - zapas < z < 15.45 + zapas and 1.72 < h < 2.78 and abs(x) > 0.7: return False
    if 13.62 - zapas < z < 15.10 + zapas and h > 3.72 and abs(x) < 0.74: return False
    if 11.10 - zapas < z < 11.53 + zapas and 1.50 < h < 1.94: return False
    if 4.43 - zapas < z < 4.87 + zapas and 1.47 < h < 1.94: return False
    return True


# (z0, z1, rozstaw wręg, dół nad podłogą, sufit, głębokość wręgi, rozstaw podłużnic)
STREFY = [(3.05, 5.45, 0.40, 0.35, 2.20, 0.035, 0.22), (5.90, 6.90, 0.50, 0.35, 2.20, 0.035, 0.22),
          (8.30, 9.80, 0.42, 0.02, 3.08, 0.040, 0.24), (10.20, 11.90, 0.42, 0.02, 3.08, 0.040, 0.24),
          (12.25, 15.95, 0.40, 0.03, 9.0, 0.045, 0.21), (16.45, 22.75, 0.46, -9.0, 9.0, 0.045, 0.21)]
KATY = np.radians(np.arange(-180, 180.1, 4.0))


def osrodek(z): return 1.75 if z < 7.1 else 2.45 if z < 16.2 else float(np.interp(z, [16.2, 17.5, 20.0, 22.8], [2.5, 2.75, 3.75, 4.6]))


def punkt(z, f, r, hc): return np.array([r * np.cos(f), hc + r * np.sin(f), z])


def do_srodka(a, b, p, hc):
    """Normalna poszycia do środka z sąsiednich punktów przekroju a, b (nie promień: przy obłach promień idzie skosem)."""
    t = (b - a)[:2]; n = np.array([-t[1], t[0], 0.0]); n /= np.linalg.norm(n)
    return n if n @ (np.array([0, hc, p[2]]) - p) > 0 else -n


for z0, z1, krok, dol, gora, gl, podl in STREFY:
    ile = int(round((z1 - z0) / krok)); zs = np.linspace(z0, z1, ile + 1)
    for z in zs:
        hc = osrodek(z); R = lico(z, KATY, hc); ciag = []
        for f, r in list(zip(KATY, R)) + [(0, np.nan)]:
            ok = not np.isnan(r)
            if ok:
                x, h, _ = punkt(z, f, r, hc)
                ok = max(podloga(z) + dol, -9) < h < gora and wolne(x, h, z, 0.02)
            if ok: ciag.append((f, r)); continue
            if len(ciag) > 2:                      # wręga: środnik + kołnierz do środka z zagięciem (profil Z)
                prof = []; Q = [punkt(z, f_, r_, hc) for f_, r_ in ciag]; lica = []
                for i, p in enumerate(Q):
                    nn = do_srodka(Q[max(i - 1, 0)], Q[min(i + 1, len(Q) - 1)], p, hc); lica.append(p + nn * gl)
                    w = lambda gleb, dz: p + nn * gleb + (0, 0, dz)
                    prof.append([w(0.004, -0.013), w(0.007, -0.013), w(0.007, 0.0), w(gl, 0.0), w(gl, 0.028), w(gl - 0.009, 0.028)])
                pasek("wrega", prof)
                for a, b in zip(lica[:-1], lica[1:]):
                    t = b - a; L = np.linalg.norm(t); t /= L
                    n = np.cross(t, (0, 0, 1)); n *= -np.sign(n @ (a - (0, hc, z)))
                    for q in np.arange(0.5, max(1, round(L / 0.055))) / max(1, round(L / 0.055)): nit(a + (b - a) * q + (0, 0, 0.014), n, t)
            ciag = []
    # podłużnice: stałe kąty, profil kapeluszowy; idą po licu między wręgami
    hs = [osrodek(z) for z in zs]; rs = np.nanmedian(lico(zs[len(zs) // 2], KATY, hs[len(zs) // 2]))
    katy = np.linspace(-np.pi, np.pi, int(round(2 * np.pi * rs / podl)), endpoint=False) + 0.06
    siat = np.linspace(z0, z1, ile * 2 + 1); LR = np.array([lico(z, katy, osrodek(z)) for z in siat]); dk = np.radians(1.2)
    LA, LB = (np.array([lico(z, katy + q, osrodek(z)) for z in siat]) for q in (-dk, dk))
    for i, f in enumerate(katy):
        ciag = []
        for k, z in enumerate(list(siat) + [None]):
            ok = z is not None and not np.isnan(LR[k, i] + LA[k, i] + LB[k, i])
            if ok:
                x, h, _ = punkt(z, f, LR[k, i], osrodek(z))
                ok = podloga(z) + dol + 0.02 < h < gora and wolne(x, h, z, 0.05) and not (abs(x) < 0.06 and h < osrodek(z))   # nad kilem nic
                if ok and ciag and abs(LR[k, i] - ciag[-1][1]) > 0.12: ok = False
            if ok: ciag.append((z, LR[k, i], LA[k, i], LB[k, i])); continue
            if len(ciag) > 1:
                prof = []
                for z_, r_, ra, rb in ciag:
                    hc = osrodek(z_); p = punkt(z_, f, r_, hc); nn = do_srodka(punkt(z_, f - dk, ra, hc), punkt(z_, f + dk, rb, hc), p, hc)
                    s = np.array([-nn[1], nn[0], 0]); s = s if s @ (-np.sin(f), np.cos(f), 0) > 0 else -s
                    w = lambda gleb, bok: p + nn * gleb + s * bok
                    prof.append([w(0.004, -0.022), w(0.007, -0.022), w(0.007, -0.009), w(0.021, -0.007), w(0.021, 0.007), w(0.007, 0.009), w(0.007, 0.022), w(0.004, 0.022)])
                pasek("podluznica", prof)
            ciag = []

# rurki i kable pod sufitem przedziału burtowego (rys. 64) i w tunelu: idą po kołnierzach wręg
def trasa(z0, z1, kat, gleb, krok=0.2):
    zs = np.linspace(z0, z1, int((z1 - z0) / krok) + 1); w = []
    for z in zs:
        r = lico(z, np.array([kat]), osrodek(z))[0]
        if not np.isnan(r): w.append(punkt(z, kat, r - gleb, osrodek(z)))
    return np.array(w)
for zn in (0, 1):
    for kat, r, m, g in ((38, 0.011, "aluminium", 0.058), (41.5, 0.007, "miedz", 0.054), (44, 0.009, "kabel", 0.056)):
        f = np.radians(kat if zn == 0 else 180 - kat)
        for a, b in ((12.15, 16.05), (16.40, 22.60)):
            P = trasa(a, b, f, g)
            if len(P) > 1: rurka(m, P, r)

# szyny włazów burtowych (nad i pod otworem, właz odsuwa się do tyłu) — rys. 64: listwa z nitami nad otworem
for zn in (-1, 1):
    for h in (1.735, 2.765):
        zs = np.linspace(13.80, 15.50, 9); hc = 2.45; prof = []
        for z in zs:
            f = np.arctan2(h - hc, zn * 1.1); r = lico(z, np.array([f]), hc)[0]; p = punkt(z, f, r, hc); u = np.array([0, 1, 0]); n = np.array([-zn, 0, 0])
            prof.append([p + n * 0.004 - u * 0.022, p + n * 0.030 - u * 0.022, p + n * 0.030 + u * 0.022, p + n * 0.004 + u * 0.022])
        if not np.isnan(np.array(prof)).any():
            pasek("wrega", prof)
            for a, b in zip(prof[:-1], prof[1:]):
                for q in (0.12, 0.37, 0.62, 0.87): nit((a[1] + a[2]) / 2 * (1 - q) + (b[1] + b[2]) / 2 * q, (-zn, 0, 0), (0, 0, 1))

# ---------------------------------------------------------------- drobne wyposażenie (drugi węzeł)
W = Siatka(); K = W.klocek
# skrzynka elektryczna nad włazem lewym (rys. 64: przełączniki z tabliczkami, przewody do sufitu)
for zn in (-1,):
    x = zn * (punkt(0, 0 if zn > 0 else np.pi, lico(13.62, np.array([np.arctan2(.55, zn * 1.05)]), 2.45)[0], 0)[0] * zn * np.cos(np.arctan2(.55, 1.05)))
    if zn < 0:
        K("blacha", (x + .045, 3.00, 13.62), (.075, .150, .340), .005)
        for i in range(4):
            z = 13.50 + i * .08
            W.walec("czarny", (x + .082, 2.985, z), (x + .100, 2.985, z), .013, 14); K("papier", (x + .083, 3.035, z), (.002, .016, .050), .0004)
        for z in (13.47, 13.77):
            for h in (2.94, 3.06): W.nit("nit", np.array([x + .0825, h, z]), (1, 0, 0), (0, 0, 1), .006, .003)
        for z in (13.55, 13.68): W.rurka("aluminium", [(x + .045, 3.07, z), (x + .06, 3.12, z), (x + .13, 3.22, z)], .009, 8)

def szer(z, y):
    """Połowa szerokości wnętrza kadłuba na wysokości y (dno tunelu jest w kształcie V)."""
    O = przekroj(z); a = O[:, 0, 1] - y; b = O[:, 1, 1] - y; k = (a < 0) != (b < 0)
    x = np.abs(O[k, 0, 0] + a[k] / (a[k] - b[k]) * (O[k, 1, 0] - O[k, 0, 0]))
    return float(x.max()) if len(x) else 0.0


# pomost 76 w tunelu: ryflowana blacha na dwóch ceownikach, stopnie przy stromym odcinku (poprzedni miał pokrzyżowane trójkąty)
zs = np.arange(16.20, 22.90, 0.10); hs = np.array([podloga(z) for z in zs])
polowa = np.array([np.clip(szer(z, h - .02) - .025, .06, .27) for z, h in zip(zs, hs)])                  # w wąskim dnie V pomost się zwęża
polowa = np.array([polowa[max(0, i - 1):i + 2].min() for i in range(len(zs))]); boki = np.interp(polowa, [.20, .27], [.012, .05])
prof = [[(-s, h - d, z), (-s, h + .012, z), (-s + .02, h + .012, z), (-s + .02, h + .004, z), (s - .02, h + .004, z), (s - .02, h + .012, z), (s, h + .012, z), (s, h - d, z)] for z, h, s, d in zip(zs, hs, polowa, boki)]
W.pasek("pomost", prof)
for z in np.arange(16.25, 22.85, 0.075):
    h = podloga(z); n = np.array([0, .02, podloga(z - .01) - podloga(z + .01)]); n = n / np.linalg.norm(n); T = np.cross((1, 0, 0), n)
    W.klocek("ryfel", (0, h + .007, z), (2 * float(np.interp(z, zs, polowa)) - .06, .006, .012), .002, None, [(1, 0, 0), n, T])

# prowadnice amunicji wieżyczki ogonowej po obu stronach pomostu (AN rozdz. V par. 5e: taśma ciągnięta po rolkach do wieżyczki)
for zn in (-1, 1):
    zt = np.arange(17.45, 22.75, 0.0235 * 2); tor = []
    for z in zt:
        h = podloga(z - .15) * .5 + podloga(z + .15) * .5 + float(np.interp(z, [18.3, 19.0], [.55, .17]))   # nad wąskim dnem V tor idzie wyżej, przy burcie
        tor.append((zn * min(.40, szer(z, h - .03) - .11), h, z))
    tor = np.array(tor); g = np.ones(9) / 9
    for i in (0, 1): tor[:, i] = np.convolve(np.pad(tor[:, i], 4, "edge"), g, "valid")
    pasek_ = [[p + (-.082, .035, 0), p + (-.082, -.022, 0), p + (.082, -.022, 0), p + (.082, .035, 0)] for p in tor[::3]]; W.pasek("blacha", pasek_)
    for p in tor[::12]:
        if p[2] > 19.0: K("blacha", p + (0, -.075, 0), (.020, .110, .020), .002)
        else:                                                         # wspornik do burty
            b = szer(p[2], p[1] - .035) - .012; K("blacha", (zn * (b + abs(p[0])) / 2, p[1] - .029, p[2]), (b - abs(p[0]), .012, .025), .002)
    for p, q in zip(tor[:-1], tor[1:]):
        for c in (p, (p + q) / 2):                                    # nabój w poprzek prowadnicy
            W.rurka("mosiadz", [c + (-.066, 0, 0), c + (.020, 0, 0)], .0095, 6); W.rurka("miedz", [c + (.020, 0, 0), c + (.064, 0, 0)], np.array([.0065, .0015]), 6)
            W.rurka("czarny", [c + (-.030, 0, 0), c + (-.012, 0, 0)], .0108, 6)

# koje: szwy materaca, poduszka, złożony koc, pasy podwieszenia (skromnie; docelowy model zrobi GPT)
for zn in (-1, 1):
    for z0, z1, xm in ((8.07, 9.93, .84), (10.07, 11.93, .82)):
        for h in (1.42, 2.32):
            x = zn * xm
            K("materac", (x, h + .006, (z0 + z1) / 2), (.592, .040, z1 - z0 - .01), .016)
            for z in np.arange(z0 + .19, z1 - .1, .19):
                for k in (-.18, 0, .18): W.walec("koc_ciemny", (x + k, h + .024, z), (x + k, h + .029, z), .010, 10)
            zp = z1 - .24 if z0 < 9 else z0 + .24                    # poduszka przy grodzi między kojami
            W.rurka("poduszka", [(x + k, h + .062, zp) for k in (-.245, -.22, -.12, 0, .12, .22, .245)], np.array([.012, .042, .056, .060, .056, .042, .012]), 12)
            K("poduszka", (x, h + .055, zp), (.44, .070, .28), .034)
            zk = z0 + .62 if z0 < 9 else z1 - .62
            for i in range(3): K("koc" if i % 2 == 0 else "koc_ciemny", (x, h + .042 + i * .026, zk), (.50 - i * .008, .025, .34 - i * .006), .011)
            for z in (z0 + .30, z1 - .30):                            # pas od krawędzi koi do góry (tylko dolna i górna z osobna)
                K("tasma", (x - zn * .312, h + .34, z), (.004, .74, .032), .001); K("aluminium", (x - zn * .314, h + .10, z), (.008, .036, .044), .002)

# kuchnia: fronty szafki, kuchenka z dwoma palnikami, imbryk, garnek, kubki, stojak z puszkami po prawej (B: przekrój prasowy)
for i in range(3):
    z = 3.72 + i * .33
    K("blacha", (-.778, 1.325, z), (.012, .37, .300), .004); W.rurka("aluminium", [(-.774, 1.42, z - .05), (-.748, 1.42, z - .045), (-.748, 1.42, z + .045), (-.774, 1.42, z + .05)], .005, 8)
    for h in (1.18, 1.47): K("aluminium", (-.770, h, z - .13), (.006, .040, .022), .001)
K("czarny", (-.970, 1.704, 3.30), (.250, .012, .360), .003); K("czarny", (-.812, 1.53, 3.30), (.010, .240, .340), .004)
for z in (3.215, 3.385):
    for r in (.028, .050, .070): W.rurka("zeliwo", [(-.970 + r * np.cos(a), 1.714, z + r * np.sin(a)) for a in np.linspace(0, 2 * np.pi, 25)], .0055, 8)
    W.walec("czarny", (-.806, 1.600, z), (-.784, 1.600, z), .018, 16); K("papier", (-.8065, 1.635, z), (.001, .012, .04), .0003)
W.rurka("aluminium", [(-.806, 1.480, 3.17), (-.780, 1.480, 3.18), (-.780, 1.480, 3.42), (-.806, 1.480, 3.43)], .006, 8)
W.rurka("aluminium", [(-.845, 1.71, 3.13), (-.845, 1.75, 3.13), (-.845, 1.75, 3.47), (-.845, 1.71, 3.47)], .005, 8)      # reling, żeby garnki nie zjeżdżały
def naczynie(m, c, r, h, uchwyt=True, dziob=False):
    c = np.asarray(c, float)
    W.rurka(m, [c, c + (0, .004, 0), c + (0, h * .92, 0), c + (0, h, 0)], np.array([r * .94, r, r, r * 1.03]), 20)
    W.rurka(m, [c + (0, h, 0), c + (0, h * .5, 0)], np.array([r * .98, r * .95]), 20); W.tarcza(m, c, (0, 1, 0), r * .95, 18, h * .45 if not dziob else h * .99)
    if uchwyt: W.rurka(m, [c + (0, h * .8, r), c + (0, h * .75, r + h * .32), c + (0, h * .3, r + h * .30), c + (0, h * .22, r)], .004, 8)
    if dziob: W.rurka(m, [c + (0, h * .45, -r * .9), c + (0, h * .9, -r * 1.55)], np.array([.016, .009]), 10); W.walec("czarny", c + (0, h, 0), c + (0, h + .022, 0), .011, 12)
naczynie("aluminium", (-.970, 1.720, 3.215), .062, .150, True, True); naczynie("aluminium", (-.970, 1.720, 3.385), .072, .085)
for i, z in enumerate((3.70, 3.80, 3.90)): naczynie("emalia", (-1.03 + .02 * (i % 2), 1.581, z), .038, .078)
K("sklejka", (-.96, 1.590, 4.22), (.24, .018, .30), .004); W.rurka("mosiadz", [(-.98, 1.60, 4.17), (-.98, 1.70, 4.17), (-.98, 1.715, 4.17)], np.array([.035, .035, .02]), 16)
# stojak po prawej: ramka i dwie półki z puszkami i paczkami na wierzchu skrzyni
for z in (4.58, 5.52):
    for x in (.89, 1.12): K("blacha", (x, 1.945, z), (.018, .29, .018), .002)
for h in (1.812, 2.09):
    K("blacha", (1.005, h, 5.05), (.25, .010, .96), .002); K("blacha", (.882, h + .040, 5.05), (.006, .018, .96), .002)
rng = np.random.default_rng(3); barwy = ["oliwka", "emalia", "papier", "blacha", "etykieta"]
for h in (1.817, ):
    z = 4.66
    while z < 5.44:
        r = float(rng.choice([.036, .042, .050])); wys = float(rng.choice([.10, .12, .15])); m = str(rng.choice(barwy))
        W.walec("aluminium", (.965, h, z + r), (.965, h + wys, z + r), r, 18, None, .003); W.rurka(m, [(.965, h + wys * .12, z + r), (.965, h + wys * .88, z + r)], r + .0008, 18); z += 2 * r + float(rng.uniform(.004, .02))

zapisz(OUT, {"SZKIELET_TYL": S, "WYPOSAZENIE_TYL": W}, {
    "wrega": ("MAT_SZK_wrega", (112, 125, 89), .05, .72), "podluznica": ("MAT_SZK_podluznica", (101, 114, 80), .05, .78),
    "nit": ("MAT_SZK_nit", (126, 138, 104), .15, .6), "aluminium": ("MAT_SZK_aluminium", (150, 153, 150), .75, .42),
    "miedz": ("MAT_SZK_miedz", (132, 92, 62), .7, .45), "kabel": ("MAT_SZK_kabel", (34, 34, 32), .0, .7),
    "blacha": ("MAT_WYP_blacha", (106, 119, 84), .05, .7), "pomost": ("MAT_WYP_pomost", (104, 107, 102), .25, .72), "ryfel": ("MAT_WYP_ryfel", (138, 140, 134), .4, .6),
    "czarny": ("MAT_WYP_czarny", (30, 31, 31), .1, .55), "zeliwo": ("MAT_WYP_zeliwo", (44, 42, 40), .4, .7), "papier": ("MAT_WYP_papier", (190, 182, 156), 0, .85),
    "oliwka": ("MAT_WYP_oliwka", (78, 84, 56), .05, .7), "mosiadz": ("MAT_WYP_mosiadz", (176, 140, 72), .85, .36), "materac": ("MAT_WYP_materac", (128, 120, 96), 0, .95),
    "poduszka": ("MAT_WYP_poduszka", (186, 182, 166), 0, .95), "koc": ("MAT_WYP_koc", (70, 76, 54), 0, 1.0), "koc_ciemny": ("MAT_WYP_koc_ciemny", (56, 60, 44), 0, 1.0),
    "tasma": ("MAT_WYP_tasma", (142, 134, 102), 0, .9), "emalia": ("MAT_WYP_emalia", (212, 210, 198), 0, .3), "sklejka": ("MAT_WYP_sklejka", (150, 116, 74), 0, .65),
    "etykieta": ("MAT_WYP_etykieta", (150, 62, 44), 0, .8)})

# kontrola: nic ze szkieletu ani wyposażenia nie wystaje przez poszycie na zewnątrz (środki ścianek co 2 cm stacji)
SW = list(S.G.values()) + list(W.G.values())
M = np.concatenate([a.mean(0, keepdims=True) for q in SW for a, _ in q] + [a for q in SW for a, _ in q])
naj = 0.0; zle = 0
TRI = siatki(f"{GRA}/samolot/PBM3D_gra.glb", {"MAT_Hull", "MAT_HATCH_SEAM"}, 2.9, 23.2)   # samo poszycie
for zb in np.arange(np.floor(M[:, 2].min() * 50) / 50, M[:, 2].max(), 0.02):
    w = M[(M[:, 2] >= zb) & (M[:, 2] < zb + 0.02)]
    if not len(w): continue
    hc = osrodek(zb + .01); f = np.arctan2(w[:, 1] - hc, w[:, 0]); r = lico(zb + .01, np.linspace(-np.pi, np.pi, 361), hc)
    ok = ~np.isnan(r); d = np.hypot(w[:, 0], w[:, 1] - hc) - np.interp(f, np.linspace(-np.pi, np.pi, 361)[ok], r[ok]); zle += int((d > 0).sum()); naj = max(naj, d.max())
print("wystaje przez poszycie:", zle, "punktow, najwiecej", round(naj * 1000, 1), "mm")
