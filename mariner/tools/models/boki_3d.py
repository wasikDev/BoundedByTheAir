"""Stery, burty, otwory w grodzi, fotele, sufit i trymery pilotów według PBM-3D (instrukcja AN 01-35EE-1, rys. 6 i 8–11). Uruchamiać po tablica_3d.py.

Usuwa z KOKPIT_1_0.glb dawne części (skrzynki CABIN AIR, PANEL LIGHT i INTERPHONE, wolanty, kolumny i pedały, podłokietniki, skrzynkę TRIM TABS,
tabliczki PROPELLER i THROTTLES), przesuwa odbiorniki ARA za dźwignie, wycina okrągłe otwory w grodzi i zapisuje nowe części w BOKI.glb.
Ze zdjęć nie ma wymiarów: kształty i położenia są dobrane na oko (lista w docs/BOKI.md).

Użycie: python boki_3d.py <katalog assets/kokpit>      (drugie uruchomienie zmienia tylko BOKI.glb)
"""
import os, sys
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import pulpit_osprzet as P
from kokpit_1_0 import Glb, Pisarz, czesci_spojne, macierz, zwin
from pulpit_osprzet import Bryla, Druk, OPIS, STAN, TYTUL, galka, krzywa, nakretka, panel, prost, ruch, sruba

P.MATY.update({"WL_ziel": ((99, 116, 86), 0, .6, False), "BO_jasna": ((158, 164, 138), .05, .6, True), "BO_skrzynka": ((168, 170, 158), .1, .5, True),
               "BO_czarny": ((24, 24, 24), .1, .38, False), "BO_skora": ((34, 27, 23), 0, .55, True)})
P.PLYTY["SW"] = ((0, 0, 0), (0, 1, 0), (0, 0, 1))       # układ modelu w milimetrach: x, wysokość, od nosa do tyłu
OTWOR = (.5, 2.74, .116)                                # |x|, wysokość, promień wycięcia w grodzi
PEDAL = (.165, 2.588, 2.850)                            # odstęp od osi fotela, wysokość i położenie zawiasu

# ------------------------------------------------------------------ co usunąć: (|x| od, do, h od, do, s od, do, materiały albo None) — tylko kawałki mieszczące się w całości
USUN = [
    (.655, .98, 2.64, 3.32, 2.58, 2.86, None),                       # skrzynki CABIN AIR i PANEL LIGHT
    (.62, 1.13, 2.54, 3.33, 2.67, 2.756, ("KP_rail", "MAT_INT_InteriorGreen")),    # dawna owiewka grodzi przy tablicy
    (.80, 1.26, 2.60, 3.262, 2.70, 3.745, None),                     # wyposażenie dawnej ściany
    (.85, .98, 2.98, 3.28, 2.82, 3.06, None),                        # dawne płaskie słuchawki z wieszakiem
    (.86, 1.12, 2.56, 3.29, 2.89, 3.00, ("KP_rail",)),               # wręga przy wolancie
    (.57, .77, 2.80, 3.01, 2.66, 2.76, ("KP_rubber",)),              # wąż nawiewu do kolumny
    (.85, 1.09, 2.58, 2.74, 2.68, 3.40, ("KP_rubber", "KP_gun")),    # kable przy podłodze
    (.34, .66, 2.56, 2.93, 2.60, 2.665, ("KP_gun", "KP_green", "KP_lamp", "KP_rubber", "KP_plate", "KP_satin", "KP_steel", "KP_black", "KP_brass")),   # prowadnice pedałów i lampka
    (.28, .72, 2.54, 2.60, 2.66, 3.06, ("KP_steel", "KP_green", "KP_gun")),                                    # szyny pedałów w podłodze
    (.36, .64, 2.54, 2.62, 2.78, 2.96, None),                        # dawne podstawy kolumn
    (.24, .34, 2.98, 3.12, 3.66, 3.78, ("MAT_INT_Aluminium",)),      # wałki po dawnych podłokietnikach, wisiałyby w powietrzu
    (.72, .82, 2.88, 3.27, 3.09, 3.60, None), (.18, .28, 2.88, 3.27, 3.09, 3.60, ("KP_leather", "KP_green", "KP_steel", "KP_gun", "KP_brass", "KP_satin")),   # podłokietniki
]
ZOSTAW = [(1.05, 1.17, 2.55, 2.815, 3.30, 3.70), (1.035, 1.17, 2.86, 3.03, 3.37, 3.57)]                        # teczki; skrzynka IFF (tylko prawa)
WEZLY_PRECZ = [f"PIV_{k}_{s}" for s in "LP" for k in ("NAWIEW", "TABL_JASNOSC", "TABL_BIALE", "TABL_CZERW", "ICS_GLOSN", "ICS_RADIO", "WTYK_MIC", "WTYK_TEL")] + \
    [f"PIV_{k}_{f}" for f in ("pilot", "copilot") for k in ("WOLANT", "KOLUMNA")] + [f"PIV_PEDAL_{f}_{s}" for f in ("pilot", "copilot") for s in "LP"] + ["PIV_STATION_L_volume", "PIV_STATION_R_volume", "PIV_QUAD_prop_L", "PIV_QUAD_prop_R"]


def w_srodku(a, b, x): return a[1] >= x[2] and b[1] <= x[3] and a[2] >= x[4] and b[2] <= x[5] and min(abs(a[0]), abs(b[0])) >= x[0] and max(abs(a[0]), abs(b[0])) <= x[1] and a[0] * b[0] > 0


def przytnij(V, A, wiel):
    """trójkąty V (n,3,3) z cechami A minus wypukły wielokąt w płaszczyźnie (x, h): zwraca części poza wielokątem"""
    out = []; W = np.array(wiel)
    for t, c in zip(V, A):
        reszta = [np.c_[t, c]]
        for p, q in zip(W, np.roll(W, -1, 0)):
            n = np.array([q[1] - p[1], p[0] - q[0]]); nowe = []            # normalna na zewnątrz (wielokąt przeciwnie do zegara)
            for w in reszta:
                d = (w[:, :2] - p) @ n
                for znak, cel in ((1, out), (-1, nowe)):
                    u = []
                    for i in range(len(w)):
                        j = (i + 1) % len(w)
                        if d[i] * znak >= 0: u.append(w[i])
                        if d[i] * d[j] < 0: f = d[i] / (d[i] - d[j]); u.append(w[i] + (w[j] - w[i]) * f)
                    if len(u) > 2 and np.abs(d).max() > 0 and any((np.array(u)[:, :2] - p) @ n * znak > 1e-9): cel.append(np.array(u))
            reszta = nowe
    return np.array([[w[0], w[i], w[i + 1]] for w in out for i in range(1, len(w) - 1)])


def oczysc(plik):
    z = Glb(plik); g = z.g; N = g["nodes"]; nr = {n["name"]: i for i, n in enumerate(N)}
    if "PIV_WOLANT_pilot" not in nr: print("KOKPIT_1_0.glb: burty już w układzie PBM-3D"); return
    precz = set()
    def zbierz(i):
        precz.add(i)
        for c in N[i].get("children", []): zbierz(c)
    for k in WEZLY_PRECZ:
        if k in nr: zbierz(nr[k])
    for m in g["materials"]:       # ciemne poduszki
        if m["name"] in ("KP_seat", "KP_olive"): m["pbrMetallicRoughness"]["baseColorFactor"] = [.040, .030, .024, 1]
    w = Pisarz(); typ = {k: a["type"] for k, a in enumerate(g["accessors"])}; norm = {k: a.get("normalized", False) for k, a in enumerate(g["accessors"])}; ile = {}
    kat = np.arange(32) * 2 * np.pi / 32
    for i, n in enumerate(N):
        if i in precz or "mesh" not in n or n["name"] not in ("KOKPIT_BAZA", "KOKPIT_DETAL"): continue
        M = macierz(n); assert np.allclose(M, np.eye(4)), n["name"]; nowe = []
        for q in g["meshes"][n["mesh"]]["primitives"]:
            at = {k: z.akc(a) for k, a in q["attributes"].items()}; I = z.akc(q["indices"]).reshape(-1, 3).astype(np.int64); mat = g["materials"][q["material"]]["name"]
            V = at["POSITION"].astype(float); l = czesci_spojne(V, I); lo = np.full((l.max() + 1, 3), 9e9); hi = -lo
            for k in range(3): np.minimum.at(lo, l, V[I[:, k]]); np.maximum.at(hi, l, V[I[:, k]])
            won = np.zeros(len(lo), bool); przes = np.zeros((len(lo), 3))
            for j in range(len(lo)):
                a, b = lo[j], hi[j]
                if any(w_srodku(a, b, x) for x in ZOSTAW): continue
                for k, x in enumerate(USUN):
                    if (x[6] is None or mat in x[6]) and w_srodku(a, b, x): won[j] = True; ile[k] = ile.get(k, 0) + 1; break
                if not won[j]: sufit_i_trymery(mat, a, b, won, przes, j)
            I = I[~won[l]]; l = l[~won[l]]
            if przes.any():
                P2 = at["POSITION"].copy(); uz = np.zeros(len(P2), bool)
                for j in np.flatnonzero(np.abs(przes).sum(1)): v = np.unique(I[l == j]); assert not uz[v].any(); uz[v] = True; P2[v] += przes[j].astype(np.float32)
                at["POSITION"] = P2
            # okrągłe otwory w grodzi za pedałami
            for zn in (-1, 1):
                V = at["POSITION"].astype(float); T = V[I]; W = np.c_[zn * OTWOR[0] + OTWOR[2] * np.cos(kat), OTWOR[1] + OTWOR[2] * np.sin(kat)]
                blisko = (T[:, :, 2].min(1) > 2.56) & (T[:, :, 2].max(1) < 2.66) & (T[:, :, 0].min(1) < W[:, 0].max()) & (T[:, :, 0].max(1) > W[:, 0].min()) & (T[:, :, 1].min(1) < W[:, 1].max()) & (T[:, :, 1].max(1) > W[:, 1].min())
                if not blisko.any(): continue
                klucze = [k for k in at if k != "POSITION"]; C = np.concatenate([at[k].astype(float) for k in klucze], 1); X = przytnij(T[blisko], C[I[blisko]], W); I = I[~blisko]
                if len(X):
                    X = X.reshape(-1, X.shape[2]); n0 = len(at["POSITION"]); at["POSITION"] = np.concatenate([at["POSITION"], X[:, :3].astype(np.float32)]); o = 3
                    for k in klucze: d = at[k].shape[1]; at[k] = np.concatenate([at[k], X[:, o:o + d].astype(at[k].dtype)]); o += d
                    I = np.concatenate([I, n0 + np.arange(len(X)).reshape(-1, 3)])
            if not len(I): continue
            _, J, inne = zwin(at["POSITION"], I, at); pr = {"attributes": {k: w.tab(inne[k], typ[a], norm=norm[a]) for k, a in q["attributes"].items()}, "material": q["material"]}
            pr["indices"] = w.tab(J.ravel().astype(np.uint16 if len(inne["POSITION"]) < 65536 else np.uint32), "SCALAR", 34963); nowe.append(pr)
        g["meshes"][n["mesh"]]["primitives"] = nowe
    przesun_wezly(N, nr, zbierz)
    gotowe = {N[nr[k]]["mesh"] for k in ("KOKPIT_BAZA", "KOKPIT_DETAL")}
    uzyte = sorted({n["mesh"] for i, n in enumerate(N) if i not in precz and "mesh" in n})
    for k in uzyte:
        if k in gotowe: continue
        for q in g["meshes"][k]["primitives"]:
            q["attributes"] = {n: w.tab(z.akc(a), typ[a], norm=norm[a]) for n, a in q["attributes"].items()}; q["indices"] = w.tab(z.akc(q["indices"]).ravel(), "SCALAR", 34963)
    mapa = {}
    for i in range(len(N)):
        if i not in precz: mapa[i] = len(mapa)
    mm = {k: j for j, k in enumerate(uzyte)}; g["meshes"] = [g["meshes"][k] for k in uzyte]; g["nodes"] = [N[i] for i in mapa]
    for n in g["nodes"]:
        if "children" in n:
            n["children"] = [mapa[c] for c in n["children"] if c in mapa]
            if not n["children"]: n.pop("children")
        if "mesh" in n: n["mesh"] = mm[n["mesh"]]
    for s in g["scenes"]: s["nodes"] = [mapa[i] for i in s["nodes"] if i in mapa]
    for i, im in enumerate(g.get("images", [])): im["bufferView"] = w.bajty(z.obraz(i))
    w.zapisz(g, plik); print(f"KOKPIT_1_0.glb: usunięte węzły {len(precz)}, kawałki według pól {ile}")


ARA_S = .427                                            # o tyle odbiorniki ARA jadą w stronę ogona
def sufit_i_trymery(mat, a, b, won, przes, j):
    """jeden spójny kawałek o rogach a, b: usunąć (won[j]) czy przesunąć (przes[j])"""
    w = lambda x, h0, h1, s0, s1: max(abs(a[0]), abs(b[0])) <= x and a[1] >= h0 and b[1] <= h1 and a[2] >= s0 and b[2] <= s1
    if mat != "MAT_Deck" and w(.206, 2.548, 3.0, 3.195, 3.625): won[j] = True; return                         # skrzynka TRIM TABS, linki, bęben, podpory i podziałki
    if w(.076, 4.05, 4.128, 3.165, 3.262): przes[j, 2] = ARA_S; return                                         # odbiorniki ARA
    if mat in ("KP_hose", "KP_rail", "KP_satin", "KP_wash") and w(.045, 3.85, 4.14, 2.69, 3.14): won[j] = True; return    # przewody do szyby z klamrami
    if w(.145, 4.04, 4.16, 3.08, 3.61) and not (mat.startswith("MAT_") and a[2] > 3.31 and b[2] < 3.49) or mat == "MAT_INT_InteriorGreen" and w(.13, 4.12, 4.25, 3.1, 3.7): won[j] = True   # szyny, tabliczki, przewody i lampki
def przesun_wezly(N, nr, zbierz):
    for k in ("QUAD_ARA_1", "QUAD_ARA_2"): N[nr[k]]["translation"][1] += ARA_S       # rodzic obrócony o 90° wokół X: jego oś Y to położenie s


# ------------------------------------------------------------------ narzędzia
def obrot(b, R, o=(0, 0, 0)):
    R = np.array(R, float); n = Bryla()
    for m, l in b.cz.items(): n.cz[m] = [(T @ R.T + np.asarray(o, float), V @ R.T, uv) for T, V, uv in l]
    n.wkrety = [R @ np.asarray(p, float) + np.asarray(o, float) for p in b.wkrety]; return n
def os_na(kier, gora=(0, 1, 0)):
    """obrót: lokalne Z na kierunek kier, Y możliwie w stronę gora"""
    z = np.array(kier, float); z /= np.linalg.norm(z); y = np.array(gora, float); y -= z * (y @ z); y /= np.linalg.norm(y); return np.c_[np.cross(y, z), y, z]
def siatka(b, mat, S, do, otwor=None, kat=38):
    """powierzchnia z tablicy punktów S[i][j]; normalne w stronę punktu do; otwor(i, j) = pomiń pole"""
    S = np.asarray(S, float); T = []
    for i in range(S.shape[0] - 1):
        for j in range(S.shape[1] - 1):
            if otwor and otwor(i, j): continue
            p, q, r, s = S[i, j], S[i, j + 1], S[i + 1, j + 1], S[i + 1, j]; T += [[p, q, r], [p, r, s]]
    T = np.array(T); n = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]); z = np.einsum("ij,ij->i", n, np.asarray(do, float) - T.mean(1)) < 0; T[z] = T[z][:, ::-1]; b.tr(mat, T, kat)
def rura_zm(b, mat, pkt, prom, seg=20):
    """rura o zmiennym promieniu z zaokrąglonymi końcami; prom(i, kąt przekroju) albo lista"""
    Q = np.asarray(pkt, float); t = np.gradient(Q, axis=0); t /= np.linalg.norm(t, axis=1)[:, None]; u = np.cross(t[0], [.13, .4, .9]); R = []; a = np.arange(seg) * 2 * np.pi / seg
    for i, (p, k) in enumerate(zip(Q, t)):
        u = u - k * (u @ k); u /= np.linalg.norm(u); v = np.cross(k, u); d = np.cos(a)[:, None] * u + np.sin(a)[:, None] * v; r = np.array([prom(i, x) for x in d]) if callable(prom) else np.full(seg, prom[i]); R.append(p + r[:, None] * d)
    def czapka(p, k, o): m = np.linalg.norm(o - p, axis=1).max(); return [p + k * np.sin(x) * m * .9 + (o - p) * np.cos(x) for x in (.5, 1.0, 1.35)]
    R = czapka(Q[0], -t[0], R[0])[::-1] + R + czapka(Q[-1], t[-1], R[-1]); T = []
    for p, q in zip(R, R[1:]): p1, q1 = np.roll(p, -1, 0), np.roll(q, -1, 0); T += [np.stack([p, p1, q1], 1), np.stack([p, q1, q], 1)]
    for g in (R[0][::-1], R[-1]): T.append(np.stack([np.repeat(g[:1], seg - 2, 0), g[1:-1], g[2:]], 1))
    return b.tr(mat, np.concatenate(T))
def nit(b, p, n, r=4.6, mat="WL_ziel"): b.dodaj(obrot(Bryla().toczony(mat, [(r, 0), (r * .92, r * .28), (r * .6, r * .52), (0, r * .6)], 12), os_na(n, (0, 1, .2)), p))


# ------------------------------------------------------------------ wolant, kolumna, pedały
def wolant():
    """oś w zerze, płaszczyzna koła z = 0, Z do pilota; wieniec otwarty u góry, trzy ramiona, wcięcia na palce po wewnętrznej stronie"""
    b = Bryla(); R = 200.; k0, k1 = np.radians(52), np.radians(-232); kk = np.linspace(k0, k1, 150); S = np.c_[R * np.cos(kk), R * np.sin(kk), np.zeros(len(kk))]
    def prom(i, d):
        s = np.array([np.cos(kk[i]), np.sin(kk[i]), 0]); do_osi = max(0, -(d @ s)); st = np.degrees(kk[i]); st = st if st > -90 else -180 - st; r = 15.5 - 1.5 * abs(d[2])
        return r - (2.6 * do_osi ** 1.5 * (.5 - .5 * np.cos(np.radians((st + 47) * 360 / 11.5))) if -47 < st < 33.5 else 0)
    rura_zm(b, "BO_czarny", S, prom, 22)
    for k in (40, 140, 270):
        c, s = np.cos(np.radians(k)), np.sin(np.radians(k)); t = np.linspace(0, 1, 14); q = np.c_[c * (34 + 160 * t), s * (34 + 160 * t), -16 * (1 - t) ** 2 * 1.0]
        rura_zm(b, "BO_czarny", q, [15 - 4.5 * np.sin(np.pi * x * .5) + 3.5 * max(0, x - .82) / .18 for x in t], 18)
    b.toczony("BO_czarny", [(30, -62), (30, -34), (46, -30), (50, -24), (50, 6), (47, 12), (38, 16), (20, 18), (0, 18.4)], 48); b.toczony("PU_stal", [(19, -120), (19, -62)], 28)
    return b
def kolumna():
    """rura od podłogi do piasty wolantu; początek = zawias przy podłodze, wolant 750 mm wyżej i 55 mm bliżej pilota"""
    b = Bryla(); up = np.array([0, 740, 6.]); R = os_na(up, (0, 0, -1)); c = Bryla().toczony("BO_czarny", [(37, 8), (37, 660), (39, 664), (39, 690), (37, 694)], 36)
    c.toczony("PU_stal", [(37.3, 285), (40.5, 285.5), (40.5, 308.5), (37.3, 309)], 36); b.dodaj(obrot(c, R)); b.dodaj(obrot(Bryla().toczony("PU_nikiel", [(6, 0), (6, 9), (3.4, 9), (3.4, 14), (0, 14)], 16), os_na((1, 0, .2)), (40, 296, 9)))
    g = Bryla(); g.wyciag("BO_czarny", prost(92, 112, 26, 8), -46, 40, 9, True); g.toczony("BO_czarny", [(36, 38), (36, 50), (30, 54)], 36); b.dodaj(g, (0, 750, -28))
    for x in (-36, 36):
        for y in (-44, 44): sruba(b, x * .82, 750 + y * .82, 11.4, 3.4, 30 + x)
    b.toczony("PU_guma", [(62, -6), (60, 6), (50, 16), (46, 30), (41, 40), (37, 44)], 36, (0, 0, 0), "y"); b.toczony("PU_stal", [(66, -28), (66, -5), (60, -4)], 36, (0, 0, 0), "y")
    return b
def pedal():
    """długa płaska płyta zwężająca się ku górze, zawias przy podłodze; w położeniu z modelu opiera się o gródź"""
    b = Bryla(); L = 318; k = np.radians(37); w = [(-62, 0), (62, 0), (46, L - 14), (36, L), (-36, L), (-46, L - 14)]
    p = Bryla(); p.wyciag("PU_plyta", w, -5, 5, 2.4, True); m = [(x * .86, 16 + y * .9) for x, y in w]; p.wyciag("PU_guma", m, 4, 6.4, 1)
    for i in range(11): y = 34 + i * 24; p.wyciag("PU_guma", prost(2 * (52 - y * .048) * .92, 7, 2, 3, 0, y), 6, 8.2, 1)
    for x in (-52, 52): sruba(p, x * .93, 8, 5, 2.6, 20 + x)
    b.dodaj(obrot(p, os_na((0, np.sin(k), np.cos(k)), (0, np.cos(k), -np.sin(k))))); b.toczony("PU_stal", [(0, -70), (8, -70), (8, 70), (0, 70)], 20, (0, 0, 0), "x")
    for x in (-66, 66): b.dodaj(obrot(Bryla().wyciag("PU_skrzynka", [(-24, -36), (24, -36), (11, 8), (-11, 8)], -5, 5, 1, True), [[0, 0, 1], [0, 1, 0], [-1, 0, 0]], (x, 0, 0)))
    return b


# ------------------------------------------------------------------ burty
# wykładzina kadłuba |x| [mm] odczytana z modelu: wiersze = wysokość 3,28 … 2,56, kolumny = położenie
WYKL_H = np.array([3.28, 3.20, 3.12, 3.04, 2.96, 2.88, 2.80, 2.72, 2.64, 2.56]); WYKL_S = np.array([2.775, 2.925, 3.075, 3.225, 3.375, 3.525, 3.675, 3.825])
WYKL = np.array([[818, 935, 986, 1016, 1043, 1072, 1099, 1123], [914, 973, 1020, 1049, 1075, 1101, 1126, 1148], [954, 1008, 1053, 1081, 1104, 1129, 1151, 1171], [989, 1041, 1082, 1108, 1130, 1152, 1173, 1190],
                 [1021, 1068, 1107, 1132, 1152, 1172, 1188, 1200], [1048, 1092, 1127, 1148, 1166, 1182, 1193, 1202], [1071, 1110, 1139, 1157, 1172, 1185, 1195, 1203], [1091, 1125, 1145, 1161, 1175, 1186, 1195, 1203],
                 [1108, 1132, 1148, 1163, 1176, 1187, 1195, 1202], [1118, 1135, 1150, 1164, 1176, 1186, 1195, 1202]], float)
def _baza(h, s): h, s = (np.asarray(h, float) - 2.92) / .36, (np.asarray(s, float) - 3.3) / .52; return np.stack([h ** i * s ** j for i in range(5) for j in range(4)], -1)
WSP = np.linalg.lstsq(_baza(*[a.ravel() for a in np.meshgrid(WYKL_H, WYKL_S, indexing="ij")]), WYKL.ravel(), rcond=None)[0]
def odsun(h): return np.interp(h, [2.56, 2.765, 2.80, 2.90, 3.12, 3.20, 3.262], [24, 28, 50, 64, 66, 66, 60])      # nowa ściana przed wykładziną; załamanie na h = 2,78
def scx(h, s): return _baza(h, s) @ WSP - odsun(h)
def tylx(h, s): return _baza(h, s) @ WSP - 13                                                                        # dno wnęki
WN = (2.868, 3.205, 3.040, 3.605)                                                                                    # otwór wnęki: h od, do, s od, do

def scianka(zn):
    B = P.STALE["SW"]; pt = lambda f, h, s, d=0: np.array([zn * (float(f(h, s)) - d), h * 1000, s * 1000]); do = np.array([0, 2950, 3300.])
    def pasy(gr, krok): r = [gr[0]]; [r.extend(np.linspace(a, b, max(1, round((b - a) / krok)) + 1)[1:]) for a, b in zip(gr, gr[1:])]; return np.array(r)
    H, S = pasy([2.565, 2.765, 2.80, WN[0], WN[1], 3.255], .03), pasy([2.762, WN[2], WN[3], 3.70], .04)
    wsr = lambda i, j, h=H, s=S: WN[0] - 1e-6 <= h[i] and h[i + 1] <= WN[1] + 1e-6 and WN[2] - 1e-6 <= s[j] and s[j + 1] <= WN[3] + 1e-6
    siatka(B, "WL_ziel", [[pt(scx, h, s) for s in S] for h in H], do, wsr, 25)
    # przedni skraj: od ściany do skrzydła tablicy
    siatka(B, "WL_ziel", [[pt(scx, h, S[0]) * (1 - t) + np.array([zn * 700, h * 1000, 2690.]) * t + np.array([-zn * 9, 0, 7.]) * 4 * t * (1 - t) for t in (0, .25, .5, .75, 1)] for h in H], do, None, 25)       # lekkie wybrzuszenie zakrywa brzeg dawnej grodzi
    # zamknięcie nad ścianą aż pod listwę okien; zasłania koniec dawnej wykładziny
    dol = [pt(scx, H[-1], s) for s in (3.00, 2.95, 2.90, 2.86, 2.82, 2.79, S[0])] + [np.array([zn * x, H[-1] * 1000, s]) for x, s in ((757, 2738), (728, 2714), (700, 2690))]
    gora = [np.array([zn * x, h, s]) for x, h, s in ((908, 3256, 3000), (884, 3272, 2950), (864, 3286, 2902), (846, 3300, 2862), (826, 3313, 2822), (806, 3322, 2792), (792, 3330, 2766), (764, 3336, 2740), (716, 3338, 2714), (640, 3340, 2690))]
    siatka(B, "WL_ziel", [dol, gora], do + [0, 200, 0], None, 40)
    for a, b in zip(dol[1:-1:2], gora[1:-1:2]): nit(B, a * .8 + b * .2, [-zn, 0, .6])
    # kołnierz wokół wnęki i nity
    f = .024; h2, s2 = pasy([WN[0] - f, WN[0], WN[1], WN[1] + f], .03), pasy([WN[2] - f, WN[2], WN[3], WN[3] + f], .04); G = np.array([[pt(scx, h, s, 1.6) for s in s2] for h in h2])
    siatka(B, "WL_ziel", G, do, lambda i, j: wsr(i, j, h2, s2), 25)
    for e, k in ((G[0], (0, -1)), (G[-1], (0, 1)), (G[:, 0], (-1, 0)), (G[:, -1], (1, 0))): siatka(B, "WL_ziel", [e, e + [zn * 3, 0, 0]], e.mean(0) + np.array([0, k[1] * 100, k[0] * 100]))
    norm = lambda h, s: (lambda n: n * np.sign(n @ [-zn, 0, 0]))(np.cross(pt(scx, h + .01, s) - pt(scx, h, s), pt(scx, h, s + .01) - pt(scx, h, s)))
    for s in np.linspace(WN[2] - .012, WN[3] + .012, 9):
        for h in (WN[0] - .012, WN[1] + .012): nit(B, pt(scx, h, s, 1.6), norm(h, s))
    for h in np.linspace(WN[0] - .012, WN[1] + .012, 6)[1:-1]:
        for s in (WN[2] - .012, WN[3] + .012): nit(B, pt(scx, h, s, 1.6), norm(h, s))
    for s in np.arange(2.80, 3.69, .075): nit(B, pt(scx, 2.792, s, 0), norm(2.81, s)); nit(B, pt(scx, 3.243, s, 0), norm(3.23, s))
    for h in np.arange(2.62, 2.77, .07): nit(B, pt(scx, h, 3.085, 0), norm(h, 3.085))
    # wnęka: jasne dno i skośne boki
    m = .012; hb, sb = pasy([WN[0] + m, WN[1] - m], .03), pasy([WN[2] + m, WN[3] - m], .04); D = np.array([[pt(tylx, h, s) for s in sb] for h in hb]); siatka(B, "BO_jasna", D, do, None, 25)
    ho, so = np.linspace(WN[0], WN[1], len(hb)), np.linspace(WN[2], WN[3], len(sb)); O = lambda h, s: pt(scx, h, s, 1.6); sr = D.mean(axis=(0, 1)) - [zn * 20, 0, 0]
    for a, b in (([O(WN[0], s) for s in so], D[0]), ([O(WN[1], s) for s in so], D[-1]), ([O(h, WN[2]) for h in ho], D[:, 0]), ([O(h, WN[3]) for h in ho], D[:, -1])): siatka(B, "BO_jasna", [a, b], sr)
    for j, s in ((0, sb[0]), (-1, sb[-1])):        # przelotki w bokach wnęki
        a, b = O(3.10, WN[2] if j == 0 else WN[3]), D[int(np.argmin(abs(hb - 3.10))), j]; c = (a + b) / 2; n = np.array([0, 0, 1. if j == 0 else -1.]); B.dodaj(obrot(Bryla().toczony("PU_guma", [(17, 0), (17, 2), (14, 3), (13, 1), (0, 1)], 28), np.diag([.62, 1, 1]) @ os_na(n), c + n * 1))

def plyta(nazwa, zn, h, s, f=tylx, d=0):
    """układ osprzętu na ścianie: X = w prawo dla patrzącego na ścianę, Y w górę, Z do środka kabiny; początek na powierzchni f"""
    p = np.array([zn * (float(f(h, s)) - d) / 1000, h, s]); e = .02; q = lambda a, c: np.array([zn * float(f(a, c)) / 1000, a, c]); n = np.cross(q(h + e, s) - q(h - e, s), q(h, s + e) - q(h, s - e)); n *= np.sign(n @ [-zn, 0, 0]); n /= np.linalg.norm(n)
    P.PLYTY[nazwa] = (tuple(p), (0, 1, 0), tuple(n)); P.STALE[nazwa] = Bryla(); return P.STALE[nazwa]

def osprzet_scian():
    for zn, s, k in ((-1, "L", "L"), (1, "P", "R")):
        scianka(zn); r = -zn        # w stronę nosa: +X na lewej ścianie, −X na prawej
        # skrzynka interkomu: jedna gałka, wtyczki od spodu
        b = plyta("ICS_" + s, zn, 2.955, 3.135); b.wyciag("BO_skrzynka", prost(104, 92, 9, 6), 0, 50, 5); b.wyciag("PU_plyta", prost(112, 24, 4, 4, 0, 0), 0, 3, .5); g = r * 24
        b.wyciag("PU_skrzynka", prost(44, 58, 2, 3, -r * 24, 2), 49.5, 51, .4); d = Druk(40, 54, nr=70 + (zn > 0)); d.ram(-18, -25, 18, 25, 1.2, .4); d.txt(0, 19, "INTERPHONE", 2.7); d.txt(0, 13.5, "STATION BOX", 2.3); d.lin(-15, 9.5, 15, 9.5, .3)
        for j, t in enumerate(("PILOT" if zn < 0 else "CO-PILOT", "VOLUME")): d.txt(0, 3 - j * 7, t, 2.7)
        d.txt(0, -17, "PHONES   MIC.", 2.2); P.panel_uv(b, d.gotowe(), -r * 24, 2, 51.02)
        for i in range(5): b.wyciag("PU_stal", prost(7, 9, 1, 3, -r * 53, 28 - i * 13), 14, 38, .8)
        d = Druk(46, 46, tlo=(168, 170, 158), nr=72 + (zn > 0))
        for w in np.arange(-135, 136, 27): a = np.radians(w); d.d.line([d.p(17.5 * np.sin(a), 17.5 * np.cos(a)), d.p(20.5 * np.sin(a), 20.5 * np.cos(a))], (30, 30, 30), 5)
        P.panel_uv(b, d.gotowe(), g, 2, 50.05); ruch("PIV_ICS_GLOSN_" + s, "ICS_" + s, g, 2, 50, galka(14, 15)); [sruba(b, i * 44, j * 38, 50, 2.3, 20 * i + 40 * j) for i in (-1, 1) for j in (-1, 1)]
        o, y, n = [np.array(x, float) for x in P.PLYTY["ICS_" + s]]; y = np.array([0, 1, 0]) - n * n[1]; y /= np.linalg.norm(y); x = np.cross(y, n)
        P.PLYTY["ICSD_" + s] = (tuple(o + (n * 27 - y * 46) / 1000), tuple(n), tuple(-y)); D = P.STALE["ICSD_" + s] = Bryla(); zx = 1 if np.cross(n, -y) @ x > 0 else -1
        for nm, px in (("TEL", -r * 26), ("MIC", r * 12)):
            X = zx * px; D.toczony("PU_nikiel", [(11, 0), (11, 2), (8.5, 3), (8.5, 8), (6.4, 8.6), (6.4, 3)], 28, (X, 0, 0)); w = Bryla(); w.toczony("PU_mosiadz", [(3, -6), (3, 4)], 16)
            w.toczony("PU_bakelit", [(5.8, 3), (7.4, 5), (7.4, 20), (6, 26), (3.4, 30), (0, 30)], 24); w.rura("PU_guma", krzywa([(0, 0, 28), (0, -2, 46), (0, -8, 66), (zx * r * 14, -14, 78), (zx * r * 44, -20, 74), (zx * r * 70, -26, 60)]), 2.8, 10); ruch(f"PIV_WTYK_{nm}_{s}", "ICSD_" + s, X, 0, 2, w)
        # reflektorek: kołnierz pod przegubem; tabliczka z wyłącznikiem
        b = plyta("REFL_" + s, zn, 3.168, 3.437 if zn < 0 else 3.447); b.toczony("PU_plyta", [(31, 0), (31, 3), (29, 4), (17, 4.6), (17, 9), (13, 12), (0, 12)], 40)
        for a in range(0, 360, 60): sruba(b, 24.5 * np.cos(np.radians(a + 20)), 24.5 * np.sin(np.radians(a + 20)), 3.8, 2, a)
        h, st = (3.006, 3.281) if zn < 0 else (3.131, 3.295); b = plyta("WYL_" + s, zn, h, st); d = Druk(24, 44, nr=74 + (zn > 0)); d.ram(-10.5, -20.5, 10.5, 20.5, 1, .4); d.txt(0, 15.5, "SPOT LIGHT", 1.9); d.txt(0, 10, "ON", STAN); d.txt(0, -11.5, "OFF", STAN); panel(b, d, 0, 0, 0, 6.5, False, r=1.5); nakretka(b, 9.5, 6.5, 2.4)
        # kabel reflektorka z klamrami i ślad po dawnym uchwycie
        b = plyta("KAB_" + s, zn, 3.09, 3.36); b.toczony("PU_stal", [(24, 0), (24, .8), (22.6, .8), (22.6, 0)], 40); [b.toczony("PU_stal", [(4, 0), (4, 1.4), (0, 1.8)], 16, (24 * np.cos(np.radians(a)), 24 * np.sin(np.radians(a)), 0)) for a in (45, 135, 225, 315)]
    # prawa burta: okrągły wywietrznik przy wolancie
    b = plyta("NAW", 1, 3.02, 2.925, scx); b.toczony("WL_ziel", [(74, -4), (74, 1.4), (72, 2.4), (54, 2.6), (52, 6), (48, 6), (47, -10)], 56); b.toczony("PU_otwor", [(47, -9), (0, -9)], 40)
    for a in range(0, 360, 45): t = np.radians(a + 22); nit(b, (63 * np.cos(t), 63 * np.sin(t), 2.5), (0, 0, 1))
    w = Bryla(); w.toczony("BO_czarny", [(46.5, -8), (46.5, 3), (42, 4), (41, -8)], 48)
    for i in range(-3, 4): q = 12 * i; l = 2 * np.sqrt(41 ** 2 - q * q); w.dodaj(obrot(Bryla().wyciag("BO_czarny", prost(l, 11, 1, 2), -.8, .8, 0, True), os_na((0, .6, .8)), (0, q, -2)))
    w.wyciag("BO_czarny", prost(9, 40, 4, 4), 0, 9, 2); w.toczony("PU_stal", [(4, 9), (4, 10.4), (0, 11)], 18); ruch("PIV_NAWIEW_P", "NAW", 0, 0, 0, w)

def sluchawki():
    """słuchawki pilota na haku lewej burty: dwa druty pałąka, skórzana opaska, widełki i muszle z gumowymi poduszkami"""
    b = plyta("SLUCH", -1, 3.135, 2.950, scx); R, z = 78., 36.; luk = lambda r, a0, a1, zz, n=26: [(r * np.cos(a), r * np.sin(a) * 1.08, zz) for a in np.linspace(np.radians(a0), np.radians(a1), n)]
    for dz in (-9, 9): b.rura("PU_nikiel", [(R + 1, -22, z + dz * .5)] + luk(R, 0, 180, z + dz) + [(-R - 1, -22, z + dz * .5)], 1.7, 10)
    a = np.linspace(np.radians(38), np.radians(142), 22); zz = np.array([-14, -8, 0, 8, 14.]); w = 1.6 - 1.2 * (zz / 14) ** 2
    for r in (-1, 1): siatka(b, "BO_skora", [[((R - 4 + r * (1.8 + v * .5)) * np.cos(k), (R - 4 + r * (1.8 + v * .5)) * np.sin(k) * 1.08, z + c) for c, v in zip(zz, w)] for k in a], (0, 0, z) if r < 0 else (0, 900, z))
    for zn in (-1, 1):
        x = zn * (R - 6); b.wyciag("PU_nikiel", prost(9, 26, 2, 3, zn * (R + 1), -26), z - 7, z + 7, 1)
        m = Bryla().toczony("PU_bakelit", [(24, -3), (28, 0), (28, 9), (25, 14), (16, 17), (6, 18), (0, 18)], 40); m.toczony("PU_guma", [(9, -15), (12, -17), (24, -17), (29, -13), (30, -7), (28, -2), (24, -1)], 40); m.toczony("PU_otwor", [(10, -12), (0, -12)], 20)
        m.toczony("PU_nikiel", [(5, 18), (5, 21), (0, 22)], 16); b.dodaj(obrot(m, os_na((zn, -.12, 0))), (x, -52, z))
        b.rura("PU_nikiel", [(zn * (R + 1), -34, z), (zn * (R + 15), -42, z), (zn * (R + 13), -52, z)], 2, 10)
        b.rura("PU_guma", krzywa([(x + zn * 6, -78, z), (x + zn * 4, -104, z), (zn * 34, -140, z), (zn * 6, -168, z + 2), (0, -186, z + 3)]), 1.9, 8)
    b.rura("PU_guma", krzywa([(0, -182, z + 3), (2, -230, z + 6), (-14, -280, z + 6), (-40, -330, z - 4), (-58, -380, z - 30)]), 2.6, 8)
    b.toczony("PU_plyta", [(17, 0), (17, 2.4), (15, 3.4), (0, 3.4)], 32, (0, 74, 0)); [sruba(b, i * 11, 74, 3.4, 2, 30 * i) for i in (-1, 1)]
    b.rura("PU_nikiel", krzywa([(0, 74, 2), (0, 73, 28), (0, 73, 50), (0, 80, 56), (0, 86, 54)]), 3.2, 12)

# ------------------------------------------------------------------ fotele: podłokietniki z giętych rur
def podlokietniki():
    B = P.STALE["SW"]
    for x0 in (-500, 500):
        for zn in (-1, 1):
            x = x0 + zn * 262; luk = [(x, 3236 - 62 * (1 - np.cos(t)), 3232 - 62 * np.sin(t)) for t in np.linspace(0, np.pi / 2, 9)]
            B.rura("BO_czarny", [(x - zn * 4, 3262, 3560), (x, 3252, 3440), (x, 3242, 3320)] + luk + [(x, 3100, 3168), (x - zn * 10, 3010, 3172), (x - zn * 26, 2944, 3176)], 13, 18)
            B.rura("BO_czarny", [(x - zn * 8, 3078, 3540), (x - zn * 6, 3040, 3380), (x - zn * 8, 3000, 3190)], 8, 14)
            for h, s in ((3262, 3560), (3078, 3540)): B.toczony("BO_czarny", [(0, -17), (17, -17), (19, -15), (19, 15), (17, 17), (0, 17)], 28, (x - zn * 6, h, s), "x"); B.toczony("PU_stal", [(0, -21), (7, -21), (7, 21), (0, 21)], 6, (x - zn * 6, h, s), "x")

def otwory():
    B = P.STALE["SW"]; r = OTWOR[2] * 1000
    for zn in (-1, 1):
        o = (zn * OTWOR[0] * 1000, OTWOR[1] * 1000, 2600); B.toczony("WL_ziel", [(r - 1, -46), (r - 1, 24), (r + 1, 34), (r + 8, 37), (r + 24, 35), (r + 27, 30), (r + 48, 29), (r + 51, 26), (r + 51, 2)][::-1], 72, o)
        t = Bryla().toczony("WL_ziel", [(r - 1.5, 30), (r - 1.5, -46)], 72)         # wewnętrzna strona rękawa
        B.dodaj(t, o)
        for a in range(0, 360, 24): k = np.radians(a); nit(B, (o[0] + (r + 38) * np.cos(k), o[1] + (r + 38) * np.sin(k), 2629.4), (0, 0, 1))

# ------------------------------------------------------------------ sufit: belka od szyby do tyłu, tabliczka, przewody, dźwignie śmigieł
SUFIT = [(2735, 3903), (2819, 3969), (2910, 4020), (3003, 4067), (3100, 4099), (3200, 4115), (3335, 4117), (3720, 4117), (3850, 4101), (3950, 4078), (4050, 4042)]     # (położenie, wysokość) spodu belki, mm
def sufit_h(s): return np.interp(s, *zip(*SUFIT))
def belka(b, mat, x0, x1, d0, d1, s0, s1):
    """listwa wzdłuż belki: x0…x1, od d0 do d1 nad jej spodem"""
    S = [s0] + [s for s, _ in SUFIT if s0 < s < s1] + [s1]; O = np.array([[(x0, sufit_h(s) + d0, s), (x1, sufit_h(s) + d0, s), (x1, sufit_h(s) + d1, s), (x0, sufit_h(s) + d1, s)] for s in S], float); c = O.mean(1)
    for k in range(4):
        p, q = O[:, k], O[:, (k + 1) % 4]; m = (p + q) / 2
        for i in range(len(S) - 1): siatka(b, mat, [[p[i], q[i]], [p[i + 1], q[i + 1]]], 5 * (m[i] + m[i + 1]) / 2 - 4 * (c[i] + c[i + 1]) / 2)
    for i, z in ((0, -1), (-1, 1)): siatka(b, mat, [[O[i, 0], O[i, 1]], [O[i, 3], O[i, 2]]], c[i] + [0, 0, z * 1e3])
W_DOL = os_na((0, -1, 0), (0, 0, 1))                   # na suficie: X w prawo, Y do tyłu, Z w dół

def sufit():
    B = P.STALE["SW"]; wk = lambda x, s, r=3.6: B.dodaj(obrot((lambda q: (sruba(q, 0, 0, 0, r, 20 + x + s), q)[1])(Bryla()), W_DOL, (x, sufit_h(s) - .2, s)))
    belka(B, "WL_ziel", -72, 72, 0, 3, 2735, 3336); belka(B, "WL_ziel", -112, 112, 0, 3, 3336, 4050)
    for z in (-1, 1):
        for x0, x1, d0, d1, s0 in ((112, 126, 0, 3, 3300), (124, 128, -46, 14, 3300), (128, 141, -46, -42.5, 3300)): belka(B, "WL_ziel", *sorted((z * x0, z * x1)), d0, d1, s0, 4050)
        for s in (3372, 3520, 3700, 3868, 3985): B.toczony("PU_stal", [(0, 0), (9, 0), (9, 1.5), (7, 2), (7, 7), (5, 8.4), (0, 8.8)] if z > 0 else [(0, -8.8), (5, -8.4), (7, -7), (7, -2), (9, -1.5), (9, 0), (0, 0)], 6, (z * 128, sufit_h(s) - 22, s), "x")
        for s in (3545, 3905): wk(z * 86, s)
        wk(z * 52, 2752); wk(z * 52, 3300)
        for s in (2985, 3055): o = Bryla(); o.wyciag("PU_otwor", prost(9, 3.4, 1.6, 5), 0, .35); B.dodaj(obrot(o, os_na((0, -.92, -.38), (0, -.38, .92)), (z * 19, sufit_h(s) - .4, s)))
    wk(0, 2752)
    B.wyciag("WL_ziel", [(-72, 4117), (72, 4117), (72, 4170), (-72, 4170)], 3150, 3336, 0, True); B.wyciag("WL_ziel", [(-112, 4119), (112, 4119), (112, 4182), (-112, 4182)], 3336, 3660, 0, True)      # wspornik belki; oszklenie zaczyna się na 4,18 (przód) i 4,19 (tył), wyżej wystawałby na zewnątrz
    B.wyciag("BO_czarny", [(-77, 4058), (77, 4058), (77, 4119), (-77, 4119)], 3336, 3476, 2, True)                # korpus dźwigni pod belką
    # czarna tabliczka między dźwigniami a odbiornikami
    P.PLYTY["SUF"] = ((0, sufit_h(3540) / 1000, 3.540), (0, 0, 1), (0, -1, 0)); b = P.STALE["SUF"] = Bryla(); d = Druk(76, 88, nr=80); d.ram(-35.5, -41.5, 35.5, 41.5, 1.5, .4); d.txt(0, 35, "RADIO RANGE RECEIVERS", 3.3); d.lin(-32, 30.5, 32, 30.5, .4)
    for x, t in ((-22, "RECEIVER"), (4, "SWITCH A"), (25, "SWITCH B")): d.txt(x, 25.5, t, 2.3)
    for y, r in ((17, "RECEIVER 1"), (3, "RECEIVER 2")):
        d.txt(-22, y, r, 3); d.txt(4, y + 2, "VOICE", 2.2); d.txt(4, y - 2.4, "RANGE", 2.2); d.txt(25, y + 2, "BOTH", 2.2); d.txt(25, y - 2.4, "OFF", 2.2); d.lin(-32, y - 6.6, 32, y - 6.6, .3)
    d.txt(0, -11.5, "190 TO 550 KILOCYCLES", 3); d.txt(0, -20, "TUNE FOR MAXIMUM SIGNAL", 2.4); d.txt(0, -25, "THEN REDUCE VOLUME", 2.4); d.txt(22, -36, "PBM-3D", 2.2); panel(b, d, 0, 0, 0, 1.2)
    # wtyki i przewody za odbiornikami
    sk = lambda x, r, m, h=4096: (B.toczony(m, [(0, 3686), (r, 3686), (r, 3690), (r * .82, 3691), (r * .82, 3699), (r * .92, 3700), (r * .92, 3712), (r * .6, 3714), (r * .6, 3724), (0, 3724)], 28, (x, h, 0)))
    B.wyciag("BO_czarny", [(-72, 4084), (72, 4084), (72, 4118), (-72, 4118)], 3682, 3690, 1.5)
    for x, k, r, gr, m, c in ((-18, -30, 13, 6.5, "PU_nikiel", "PU_guma"), (54, 6, 13, 6.5, "PU_nikiel", "PU_guma"), (-60, -56, 7, 4.2, "PU_stal", "BO_skrzynka"), (-43, -45, 7, 4.2, "BO_czarny", "PU_guma"), (14, -10, 7, 4.2, "PU_stal", "BO_skrzynka"), (30, None, 7, 0, "BO_czarny", "")):
        sk(x, r, m)
        if k is not None: B.rura(c, krzywa([(x, 4096, 3712), (x, 4096, 3745), (x * .8 + k * .2, 4095, 3790), (x * .3 + k * .7, 4088, 3860), (k, 4078, 3930), (k, 4054, 4000), (k, 4034, 4062)], 6), gr, 14)
    B.wyciag("PU_stal", prost(128, 26, 3, 4, -12, 4084), 3926, 3938, 1, True)
    # dźwignie śmigieł: okrągłe gałki z literą P
    P.PLYTY["KW"] = ((0, 4.032, 3.405), (0, 1, 0), (1, 0, 0)); P.STALE["KW"] = Bryla()                         # X do nosa, Y w górę, Z w prawo
    for z, n in ((-1, "L"), (1, "R")):
        w = Bryla(); c = np.array([-36, -100, -z * 27.]); w.rura("PU_stal", krzywa([(4, 16, 0), (-4, -14, 0), (-14, -44, -z * 5), (-26, -74, -z * 20), c * [.93, .93, 1]], 5), 4.2, 12)
        w.toczony("PU_stal", [(0, -4), (9, -4), (9, 4), (0, 4)], 24); w.dodaj(obrot(Bryla().toczony("BO_czarny", [(0, -11), (8, -10), (14, -6), (16, 0), (15.4, 4.5), (13, 7.6), (0, 7.8)], 40), os_na((-.5, -.87, 0), (-.87, .5, 0)), c))
        q = Bryla(); d = Druk(17, 17, tlo=(24, 24, 24), nr=81 + (z > 0)); d.txt(0, 0, "P", 12); P.panel_uv(q, d.gotowe(), 0, 0, 7.95, 8.4); w.dodaj(obrot(q, os_na((-.5, -.87, 0), (-.87, .5, 0)), c)); ruch("PIV_QUAD_prop_" + n, "KW", 0, 0, z * 69, w)

# ------------------------------------------------------------------ trymery: osobny wspornik i skrzynka z napisem przy kołach z lewej i z prawej
def trymery():
    B = P.STALE["SW"]; os_h, os_s = 2920, 3450
    for z in (-1, 1):
        X = lambda x: z * x; w = [(X(x), h) for x, h in ((160, 2571), (242, 2571), (222, 2760), (216, 2935), (207, 2946), (193, 2946), (184, 2935), (180, 2760))]; B.wyciag("PU_plyta", w, 3447, 3453, 1.2, True)     # trójkątna blacha w poprzek kadłuba
        stopa = [(142, -14), (258, -14), (264, 0), (258, 14), (142, 14), (136, 0)]; B.dodaj(obrot(Bryla().wyciag("PU_plyta", [(X(a), c) for a, c in stopa], 0, 5, 1.4), os_na((0, 1, 0), (0, 0, -1)), (0, 2550, os_s)))
        for x in (152, 248): q = Bryla(); nakretka(q, 13, 5, 6); B.dodaj(obrot(q, os_na((0, 1, 0), (0, 0, -1)), (X(x), 2550, os_s)))
        for zz in (-1, 1): B.dodaj(obrot(Bryla().wyciag("PU_plyta", [(X(x), h) for x, h in ((160, 0), (242, 0), (236, 26), (166, 26))], 0, 4, .8), os_na((0, .25, 1)), (0, 2555, os_s + (3 if zz > 0 else -7))))
        # przekładnia: tarcza przy kole, korpus, pokrywa
        lustro = lambda pr: [(r, X(q)) for r, q in pr][::z]
        B.toczony("PU_stal", lustro([(0, 160), (40, 160), (46, 162), (46, 172), (43, 175), (0, 175)]), 48, (0, os_h, os_s), "x"); B.toczony("BO_czarny", lustro([(0, 175), (37, 175), (37, 226), (34, 230), (0, 230)]), 40, (0, os_h, os_s), "x"); B.toczony("PU_stal", lustro([(0, 230), (30, 230), (30, 246), (26, 250), (0, 251)]), 40, (0, os_h, os_s), "x")
        B.toczony("PU_stal", lustro([(8.5, 20 if z < 0 else 92), (8.5, 176)]), 24, (0, os_h, os_s), "x")
        for a in range(0, 360, 60): k = np.radians(a + 30); B.toczony("PU_nikiel", lustro([(0, 175), (4, 175), (4, 180), (0, 181)]), 6, (0, os_h + 40.5 * np.cos(k), os_s + 40.5 * np.sin(k)), "x")
        B.rura("PU_guma", krzywa([(X(236), 2896, 3440), (X(240), 2850, 3432), (X(236), 2760, 3410), (X(240), 2640, 3380), (X(238), 2552, 3360)], 6), 5.5, 12)       # linka w pancerzu do podłogi
        # skrzynka z napisem: jasna krawędź, czarna tabliczka czytana wzdłuż kadłuba
        n = np.array([0, .94, .34]); g = np.array([X(-1.), 0, 0]); K = Bryla(); K.wyciag("PU_plyta", prost(132, 56, 2, 4), -34, 0, .8); K.wyciag("PU_nikiel", prost(136, 60, 2.5, 4), -2, 1.6, .6); d = Druk(128, 52, nr=84 + (z > 0))
        if z < 0:
            d.txt(6, 14, "AILERON", 9.5); d.txt(6, 1.5, "TRIM CONTROLS", 4); d.txt(6, -13, "ELEVATOR", 9.5)
            for y, l, p in ((14, "L.WING|DOWN", "R.WING|DOWN"), (-13, "NOSE|DOWN", "NOSE|UP")): d.txt(-51, y + 3, l, 3.1); d.txt(53, y + 3, p, 3.1); strzalka(d, -44, -58, y - 9); strzalka(d, 46, 60, y - 9)
        else: d.txt(-31, 11, "NOSE RIGHT", 7); d.txt(32, 11, "NOSE LEFT", 7); strzalka(d, -14, -52, 2.2); strzalka(d, 14, 52, 2.2); d.txt(-24, -13, "RUDDER", 9.5); d.txt(30, -13, "TAB", 9.5)
        P.panel_uv(K, d.gotowe(), 0, 0, 1.65, 2); B.dodaj(obrot(K, os_na(n, g), (X(204), 3004, 3442)))
        # tarcza z podziałką obraca się razem z kołem, tylko wolniej
        T = Bryla(); T.toczony("BO_czarny", lustro([(0, 0), (41, 0), (43, 1.5), (43, 13), (0, 13)]), 60, (0, 0, 0), "x")
        for i in range(12):
            k = np.radians(i * 30); q = Bryla(); dd = Druk(21, 10.5, tlo=(24, 24, 24), nr=90 + 20 * (z > 0) + i); v = (i if i <= 6 else 12 - i) * 5
            dd.txt(0, -1.2, str(v), 5.2); [dd.lin(x, 2.6, x, 5 if x else 4.2, .5) for x in (-8.4, -4.2, 0, 4.2, 8.4)]; P.panel_uv(q, dd.gotowe(), 0, 0, 0); r = np.array([0, np.cos(k), np.sin(k)]); T.dodaj(obrot(q, os_na(r, (X(-1.), 0, 0)), r * 43.6 + [X(7.2), 0, 0]))
        ruch("PIV_SKALA_TRIM_" + ("elev" if z < 0 else "rud"), "TRW", *((0, 0, X(146.))), obrot(T, [[0, 0, -1], [0, 1, 0], [1, 0, 0]]))
        B.dodaj(obrot(Bryla().wyciag("PU_nikiel", [(-3.5, 0), (3.5, 0), (0, 12)], 0, 1.4, .3, True), os_na((0, .3, 1), (X(-1.), 0, 0)), (X(166), os_h + 47, os_s + 6)))       # wskaźnik
def strzalka(d, x0, x1, y): k = np.sign(x1 - x0); d.lin(x0, y, x1, y, .7); d.lin(x1, y, x1 - k * 3.4, y + 2, .7); d.lin(x1, y, x1 - k * 3.4, y - 2, .7)

def nowe():
    sluchawki()
    P.STALE["SW"] = Bryla(); P.RUCH.clear(); P.STALE.pop("PANEL", None)
    for f, x, s in (("pilot", -500, "L"), ("copilot", 500, "P")):
        w = wolant(); w.toczony("PU_nikiel", [(12, 6), (12, 18), (10.5, 20.5), (8.4, 20.5), (8.4, 17)], 32, (-188, 49, 0)); ruch("PIV_WOLANT_" + f, "SW", x, 3300, 2970, w); ruch("PIV_KOLUMNA_" + f, "SW", x, 2550, 2915, kolumna())
        ruch("PIV_WOLANT_PRZYCISK_" + s, "SW", x - 188, 3349, 2990, Bryla().toczony("PU_czerwony", [(8, -3), (8, 2.4), (7, 3.6), (0, 4)], 28)); P.RODZIC["PIV_WOLANT_PRZYCISK_" + s] = "PIV_WOLANT_" + f
        for k, z in (("L", -1), ("P", 1)): ruch(f"PIV_PEDAL_{f}_{k}", "SW", x + z * PEDAL[0] * 1000, PEDAL[1] * 1000, PEDAL[2] * 1000, pedal())
    osprzet_scian(); podlokietniki(); otwory(); sufit(); P.PLYTY["TRW"] = ((0, 2.920, 3.450), (0, 1, 0), (1, 0, 0)); P.STALE["TRW"] = Bryla(); trymery()


if __name__ == "__main__":
    kat = sys.argv[1]; oczysc(os.path.join(kat, "KOKPIT_1_0.glb")); nowe(); P.zapisz_osprzet(kat, "BOKI", "BOKI")
