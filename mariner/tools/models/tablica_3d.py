"""Tablica pilotów w układzie PBM-3D (instrukcja AN 01-35EE-1, rys. 6). Uruchamiać po pulpit_osprzet.py.

Do 2026-12-27 tablica miała układ PBM-5 (AN 01-35ED-1, rys. 15). Skrypt nie rysuje zegarów od nowa: w KOKPIT_1_0.glb zbiera kawałki każdego
zegara (obudowa, szkło, śruby, nity) i przestawia je razem z ich węzłami INST_* i PIV_*, więc wygląd i wskazówki zostają bez zmian.
Usuwa to, czego w PBM-3D nie ma (horyzont 2. pilota, wskaźnik ślepego lądowania, lampka markera, zaślepka, stare tabliczki, skrajne lampy UV),
i dokłada z istniejących części drugi obrotomierz oraz synchroskop. Nowe części (tabliczki, boczne pola, lampy fluorescencyjne, blokada
wyrzutników, gniazdo celownika torpedowego, skale zaworów) trafiają do TABLICA.glb.

Numery węzłów INST_01…33 zostają z PBM-5, żeby nie ruszać kodu gry; odpowiedniki z rys. 6 PBM-3D są w tabeli MIEJSCA i w docs/TABLICA.md.
Położenia odczytane ze zdjęcia (0,93 mm na piksel skanu, skala z wielkości zegarów) i zaokrąglone tak, żeby obudowy na siebie nie nachodziły.

Użycie: python tablica_3d.py <katalog assets/kokpit>      (drugie uruchomienie zmienia tylko TABLICA.glb)
"""
import copy, io, os, sys
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import pulpit_osprzet as P
from kokpit_1_0 import Glb, Pisarz, czesci_spojne, macierz, zwin
from kokpit_1_0_tarcze import KOM, atlas
from pulpit_osprzet import Bryla, Druk, OPIS, STAN, TYTUL, krzywa, nakretka, panel, prost, ruch, sruba, szesciokat

# węzeł: ((x, y) nowe [m, układ PANEL_TILT], promień zbierania kawałków, numer z rys. 6 PBM-3D)
MIEJSCA = {
    "INST_01": ((-.562, .353), .050, 1), "INST_23": ((-.470, .353), .050, 2), "INST_03": ((-.366, .361), .050, 3), "INST_11": ((-.236, .327), .030, 4),
    "INST_07": ((-.124, .470), .050, 5), "INST_06": ((-.081, .330), .064, 6), "INST_08": ((-.037, .470), .050, 7), "INST_10": ((.128, .353), .034, 11),
    "INST_12": ((.272, .358), .050, 12), "INST_13": ((.272, .249), .050, 13), "INST_16": ((.374, .358), .050, 14), "INST_15": ((.476, .358), .050, 15),
    "INST_20": ((.573, .353), .050, 16), "INST_04": ((.573, .249), .050, 17), "INST_19": ((-.562, .249), .050, 20), "INST_21": ((-.470, .249), .050, 21),
    "INST_02": ((-.366, .251), .064, 23), "INST_05": ((-.262, .152), .050, 25), "INST_28": ((.044, .330), .064, 28), "INST_09": ((.272, .158), .034, 30),
    "INST_30": ((.362, .152), .050, 31), "INST_32": ((.374, .249), .050, 32), "INST_31": ((.453, .152), .050, 33), "INST_33": ((.565, .146), .050, 34),
}
ZOSTAJA = ("INST_26", "INST_27", "INST_29")
PRECZ = {"INST_14": .064, "INST_17": .024, "INST_18": .050, "INST_25": .050}
OBR_P, SYNCHRO = (.050, .470), (.132, .470)            # 9: prawy obrotomierz (z części INST_08), 10: synchroskop (z części INST_09)
MALE = 0.86                                            # 31 i 33 są na zdjęciu mniejsze od zegarów 3 1/8 cala
SKALA = {"INST_30": MALE, "INST_31": MALE}
STARE_TABLICZKI = [(-.531, -.412, .411, .432), (-.079, .079, .399, .418), (-.077, .077, .526, .557), (.412, .531, .411, .432), (-.623, -.513, .014, .070),
                   (-.502, -.402, .014, .070), (-.491, -.397, .132, .170), (-.380, -.312, .120, .181), (-.602, -.518, .284, .312), (.106, .152, .264, .312),
                   (.230, .314, .281, .303), (.344, .446, .098, .124)]                                  # x0, x1, y0, y1
LAMPY_UV = [(-.614, .386), (.614, .386)]               # skrajne lampy sufitowe tablicy; środkowe (±0,219, 0,515) widać na rys. 6

ZBEDNE = [(.211, .301, .303), (.303, .463, .014), (.255, .463, .014)]     # listwa przez pole lampek i nakrętki po dawnych tabliczkach: |x|, y, największy wymiar


def komorka(k): return np.array([(16 + KOM * ((k - 1) % 6)) / 4096, (16 + KOM * ((k - 1) // 6)) / 4096])


def przestaw(plik):
    z = Glb(plik); g = z.g; N = g["nodes"]; nr = {n["name"]: i for i, n in enumerate(N)}
    if "INST_14" not in nr: print("KOKPIT_1_0.glb: tablica już w układzie PBM-3D"); return
    rodzic = {c: i for i, n in enumerate(N) for c in n.get("children", [])}
    def swiat(i):
        M = macierz(N[i])
        while i in rodzic: i = rodzic[i]; M = macierz(N[i]) @ M
        return M
    TILT = swiat(nr["PANEL_TILT"]); ODWR = np.linalg.inv(TILT)
    stare = {k: (ODWR @ swiat(nr[k]))[:3, 3] for k in [*MIEJSCA, *ZOSTAJA, *PRECZ]}; R = {**{k: v[1] for k, v in MIEJSCA.items()}, **PRECZ, **{k: .02 for k in ZOSTAJA}}
    klucze = list(stare); C0 = np.array([stare[k][:2] for k in klucze]); R0 = np.array([R[k] for k in klucze])

    def czyj(a, b, material):
        """węzeł zegara, do którego należy kawałek o granicach a…b; '-' = usunąć; None = zostawić"""
        c, d = (a + b) / 2, b - a
        for x, y in LAMPY_UV:
            if np.hypot(c[0] - x, c[1] - y) < .024 and max(d[:2]) < .05: return "-"
        for x0, x1, y0, y1 in STARE_TABLICZKI:
            if x0 - .004 < c[0] < x1 + .004 and y0 - .004 < c[1] < y1 + .004 and d[0] < x1 - x0 + .014 and d[1] < y1 - y0 + .014 and c[2] < .016: return "-"
        for x, y, m in ZBEDNE:
            if material.startswith("KP_") and abs(abs(c[0]) - x) < .004 and abs(c[1] - y) < .004 and max(d[:2]) < m: return "-"
        if material == "MAT_INST_Oprawa" and d[0] > .2 and c[1] > .42: return "-"      # ramka wokół dawnego rzędu czterech zegarów
        o = np.max(np.abs(C0 - c[:2]), 1) / R0; j = int(o.argmin())
        if o[j] < 1 and max(d[:2]) < 2.15 * R0[j]: return "-" if klucze[j] in PRECZ else klucze[j]

    def gdzie(k):
        """lista (przesunięcie środka, skala, przesunięcie UV tarczy) dla kawałka zegara k"""
        m = [(np.array([*MIEJSCA[k][0], 0]), SKALA.get(k, 1), 0)]
        if k == "INST_08": m.append((np.array([*OBR_P, 0]), 1, komorka(25) - komorka(8)))
        if k == "INST_09": m.append((np.array([*SYNCHRO, 0]), 1, komorka(18) - komorka(9)))
        return m

    w = Pisarz(); typ = {k: a["type"] for k, a in enumerate(g["accessors"])}; norm = {k: a.get("normalized", False) for k, a in enumerate(g["accessors"])}; stat = {}
    for m in g["meshes"]:
        zb = [n for n in N if n.get("mesh") is not None and g["meshes"][n["mesh"]] is m and n["name"] in ("KOKPIT_BAZA", "KOKPIT_DETAL")]; nowe = []
        for q in m["primitives"]:
            at = {k: z.akc(a) for k, a in q["attributes"].items()}; I = z.akc(q["indices"]).reshape(-1, 3).astype(np.int64); mat = g["materials"][q["material"]]["name"]
            if zb:
                M = ODWR @ swiat(nr[zb[0]["name"]]); W = np.linalg.inv(M); L = at["POSITION"] @ M[:3, :3].T + M[:3, 3]; C = L[I].mean(1)
                t = np.flatnonzero((np.abs(C[:, 0]) < .66) & (C[:, 1] > 0) & (C[:, 1] < .60) & (C[:, 2] > -.012) & (C[:, 2] < .075)); won = np.zeros(len(I), bool); dod = []
                if len(t):
                    l = czesci_spojne(at["POSITION"].astype(float), I[t])
                    for j in np.unique(l):
                        tj = t[l == j]; V = L[I[tj]].reshape(-1, 3); a, b = V.min(0), V.max(0)
                        if len(tj) < np.count_nonzero(np.isin(I, I[tj]).any(1)) and max((b - a)[:2]) > .12: continue
                        k = czyj(a, b, mat)
                        if k is None or k in ZOSTAJA: continue
                        won[tj] = True; stat[k] = stat.get(k, 0) + len(tj)
                        if k == "-": continue
                        s0 = stare[k]; c = (a + b) / 2
                        if k == "INST_08" and np.hypot(c[0] - s0[0], c[1] - s0[1] + .021) < .006 and max((b - a)[:2]) < .03: continue      # okienko synchroskopu w dawnym zegarze
                        uz, J = np.unique(I[tj], return_inverse=True)
                        for cel, sk, duv in gdzie(k):
                            r = {n: v[uz].copy() for n, v in at.items()}; r["POSITION"] = (((L[uz] - s0) * [sk, sk, 1] + s0 * [0, 0, 1] + cel) @ W[:3, :3].T + W[:3, 3]).astype(np.float32)
                            if "Tarcza" in mat and "TEXCOORD_0" in r: r["TEXCOORD_0"] = (r["TEXCOORD_0"] + duv).astype(r["TEXCOORD_0"].dtype)
                            dod.append((r, J.reshape(-1, 3)))
                I = I[~won]; n0 = len(at["POSITION"])
                if dod:
                    at = {n: np.concatenate([v] + [r[n] for r, _ in dod]) for n, v in at.items()}; cz = [I]
                    for r, J in dod: cz.append(J + n0); n0 += len(r["POSITION"])
                    I = np.concatenate(cz)
            if not len(I): continue
            _, J, inne = zwin(at["POSITION"], I, at); pr = {"attributes": {k: w.tab(inne[k], typ[a], norm=norm[a]) for k, a in q["attributes"].items()}, "material": q["material"]}
            pr["indices"] = w.tab(J.ravel().astype(np.uint16 if len(inne["POSITION"]) < 65536 else np.uint32), "SCALAR", 34963); nowe.append(pr)
        m["primitives"] = nowe

    # węzły: nowe miejsca, drugi obrotomierz i synchroskop z własną wskazówką
    for k, ((x, y), _, _) in MIEJSCA.items():
        n = N[nr[k]]; n["translation"] = [x, y, float(n["translation"][2])]
        if k in SKALA: n["scale"] = [SKALA[k], SKALA[k], 1]
    dzieci = N[nr["PANEL_TILT"]]["children"]
    def dodaj(n): N.append(n); return len(N) - 1
    a, b = N[nr["PIV_NEEDLE_08_a"]], nr["PIV_NEEDLE_08_b"]; N[nr["INST_08"]]["children"].remove(b)
    N[b].update(translation=a["translation"]); N[N[b]["children"][0]]["mesh"] = N[a["children"][0]]["mesh"]
    dzieci.append(dodaj({"name": "INST_35", "translation": [*OBR_P, 0], "children": [b]}))
    c = N[nr["PIV_NEEDLE_09"]]; ig = dodaj({"name": "NEEDLE_36", "mesh": N[c["children"][0]]["mesh"]}); pi = dodaj({"name": "PIV_NEEDLE_36", "translation": c["translation"], "children": [ig]})
    dzieci.append(dodaj({"name": "INST_36", "translation": [*SYNCHRO, 0], "children": [pi]}))
    precz = set()
    def zbierz(i):
        precz.add(i)
        for c in N[i].get("children", []): zbierz(c)
    for k in [*PRECZ, "PIV_INST_08_sync", "INST_08_sync_frame"]: zbierz(nr[k])
    for i, n in enumerate(N):       # puste węzły po starych tabliczkach
        if n["name"].startswith("PANEL_L_") and n["name"].rsplit("_", 1)[-1] in ("back", "rivets", "AIRSPEED", "AUTOPILOT", "CAUTION", "L", "R", "COPILOT", "RIGHT", "WARNING") or n["name"] == "PANEL_ENGINE_BANK_EDGE": zbierz(i)
    for n in N:
        if "children" in n:
            n["children"] = [c for c in n["children"] if c not in precz]
            if not n["children"]: n.pop("children")
    mapa = {}
    for i in range(len(N)):
        if i not in precz: mapa[i] = len(mapa)
    ms = sorted({N[i]["mesh"] for i in mapa if "mesh" in N[i]}); mm = {k: j for j, k in enumerate(ms)}; g["meshes"] = [g["meshes"][k] for k in ms]; g["nodes"] = [N[i] for i in mapa]
    for n in g["nodes"]:
        if "children" in n: n["children"] = [mapa[c] for c in n["children"]]
        if "mesh" in n: n["mesh"] = mm[n["mesh"]]
    for s in g["scenes"]: s["nodes"] = [mapa[i] for i in s["nodes"] if i in mapa]
    for i, im in enumerate(g["images"]):
        d = z.obraz(i)
        if im.get("name") == "tarcze": f = io.BytesIO(); atlas().save(f, "PNG", optimize=True); d = f.getvalue()
        im["bufferView"] = w.bajty(d)
    w.zapisz(g, plik); print("KOKPIT_1_0.glb: trójkąty przestawione i usunięte ('-'):", stat)


# ------------------------------------------------------------------ nowe części tablicy, układ PANEL_TILT w milimetrach
P.PLYTY.clear(); P.PLYTY["PANEL"] = ((0, 2.89, 2.75), (0, .99027, -.13917), (0, .13917, .99027)); P.STALE.clear(); P.STALE["PANEL"] = Bryla()
KARTA, ATRAMENT = (214, 208, 186), (34, 32, 28)


def tabliczka(b, x, y, w, h, wiersze, nr, tytul=None, ht=3.2, hw=2.3, z=0, sruby=True):
    """czarna tabliczka z napisem; wiersze '<tekst' do lewej"""
    d = Druk(w, h, nr=nr); d.ram(-w / 2 + 1.6, -h / 2 + 1.6, w / 2 - 1.6, h / 2 - 1.6, 1, .35); L = wiersze.split("|"); krok = hw * 1.55
    ile = len(L) * krok + (ht * 1.7 if tytul else 0); y0 = ile / 2
    if tytul: d.txt(0, y0 - ht * .6, tytul, ht); y0 -= ht * 1.7
    for i, l in enumerate(L):
        if l.strip(): d.txt(-w / 2 + 4 if l[0] == "<" else 0, y0 - krok * (i + .5), l.lstrip("<"), hw, kot="l" if l[0] == "<" else "m")
    panel(b, d, x, y, z, 1, False, r=1.2, faza=.3)
    if sruby:
        for i, j in ((-1, -1), (1, 1), (-1, 1), (1, -1)): sruba(b, x + i * (w / 2 - 2.6), y + j * (h / 2 - 2.6), z + 1, 1.2, 40 + 50 * i + 20 * j)


def karta(b, x, y, w, h, tytul, nr, kol=0):
    """papierowa karta poprawek kompasu w ramce, wypełniana ołówkiem"""
    d = Druk(w - 3, h - 3, tlo=KARTA, nr=nr); d.txt(0, h / 2 - 3.6, tytul, 1.7, ATRAMENT)
    r = np.random.default_rng(nr)
    for i in range(kol):
        xx = -(w - 5) / 2 + (i + .5) * (w - 5) / kol; d.txt(xx, h / 2 - 7.2, f"{i * 360 // kol:03d}", 1.3, ATRAMENT); d.txt(xx, h / 2 - 10.2, f"{(i * 360 // kol + r.integers(-3, 4)) % 360:03d}", 1.3, (70, 72, 92))
        if i: d.d.line([d.p(xx - (w - 5) / kol / 2, h / 2 - 5.6), d.p(xx - (w - 5) / kol / 2, -h / 2 + 2)], ATRAMENT, 1)
    b.wyciag("PU_stal", prost(w, h, 1, 3, x, y), 0, 1, .3); P.panel_uv(b, d.gotowe(), x, y, 1.04)


def swietlowka(b, zn):
    """duża lampa fluorescencyjna przy burcie (19, 35): czarna tuba z jasnym denkiem na kątowym wsporniku, szczelina świeci na tablicę"""
    t = Bryla(); f = lambda a, r, h: 1
    t.toczony("PU_bakelit", [(0, -104), (19, -104), (21.5, -101), (21.5, 96), (22.6, 97), (22.6, 104), (21.6, 105.5)], 56)
    t.toczony("PU_alu", [(21.6, 105.5), (20.6, 107), (18, 107.6), (0, 107.6)], 48); t.toczony("PU_stal", [(3, 107.6), (3, 108.6), (0, 109)], 18)
    for h in (-82, 78): t.toczony("PU_stal", [(21.5, h), (22.5, h + .5), (22.5, h + 7.5), (21.5, h + 8)], 48)
    a = np.linspace(-.42, .42, 9) - np.pi / 2; K = np.c_[21.75 * np.cos(a), 21.75 * np.sin(a)]; T = []      # szczelina w stronę tablicy
    for p, q in zip(K, K[1:]): A, B_, C, D = (*p, -66), (*q, -66), (*q, 66), (*p, 66); T += [[A, B_, C], [A, C, D]]
    t.tr("PU_szklo_ml", np.array(T))
    # tuba stoi: oś w górę tablicy (Y), szczelina patrzy na tablicę (−Z)
    o = Bryla().dodaj(t, kat=-90, os="x")
    b.dodaj(o, (zn * 668, -52, 96), 180 + 5 * zn, 'y')
    for y in (-124, 20): b.wyciag("PU_plyta", prost(46, 13, 2, 4, zn * 697, y), 90, 92.4, .5, True); sruba(b, zn * 712, y, 92.4, 2)
    b.wyciag("PU_plyta", [(zn * 716, 38), (zn * 722, 38), (zn * 722, -142), (zn * 716, -142)], 20, 100, .5, True)


def dzwignia_ryglu():
    """płaska dźwignia blokady z kulką, oś w zerze (Kokpit: wokół X)"""
    b = Bryla(); b.toczony("PU_nikiel", [(0, -4.4), (5.4, -4.4), (5.8, -4), (5.8, 4), (5.4, 4.4), (0, 4.4)], 28, os="x"); b.toczony("PU_nikiel", [(2.6, 3), (2.2, 34)], 18)
    a = np.linspace(-np.pi / 2 + .3, np.pi / 2, 12); return b.toczony("PU_bakelit", [(5.6 * np.cos(t), 38 + 5.6 * np.sin(t)) for t in a], 26)


def nowe():
    B = P.STALE["PANEL"]
    # ---- boczne pola do ścian (na rys. 6 tablica sięga burt) z listami przed startem i lądowaniem
    for zn in (-1, 1): B.wyciag("PU_plyta", prost(92, 440, 6, 6, zn * 680, 208), 0, 3, .8); [sruba(B, zn * x, y, 3, 2.6, 20 * i + 15) for i, (x, y) in enumerate(((642, 8), (642, 150), (642, 292), (642, 418), (716, 8), (716, 418)))]
    tabliczka(B, -684, 236, 74, 104, "MAX. SPEED|210 KTS TO 52000 LB.|195 KTS TO 56000 LB.|108 KTS FLAPS DOWN| |CLIMB 120 KTS|APPROACH 108 - 110 KTS|LANDING 95 - 100 KTS", 31, "AIR SPEEDS", 3.8, 2.8, 3)
    tabliczka(B, 684, 206, 74, 104, "ACROBATIC MANEUVERS|PROHIBITED| |BANKS UP TO 60 DEG|TO 48000 LB.| |ABOVE 48000 LB.|GENTLE TURNS ONLY", 33, "WARNING", 3.8, 2.8, 3)
    tabliczka(B, -581, 42, 92, 58, "<1 C.G. NOT FORWARD OF 28% M.A.C.|<2 MOORING GEAR SECURED|<3 DOORS AND HATCHES CLOSED|<4 FLYING CONTROLS UNLOCKED|<5 PROPS AUTO, FULL INC. RPM|<6 CIRCUIT BREAKERS CHECKED|<7 FLAPS 30, TABS E 4-5 UP, R 2 R.|<8 CREW AT STATIONS", 32, "TAKE-OFF CHECK LIST", 3.4, 3.0)
    tabliczka(B, -485, 42, 98, 58, "<1 BOMBSIGHT DOORS LOCKED|<2 WATERTIGHT DOORS CLOSED|<3 WING FLAPS AS DESIRED|<4 PROPS AUTO|<5 CREW AT STATIONS|<6 TRAILING ANTENNA IN|<7 DRIFTMETER RETRACTED|<8 GUNS, HATCHES, BOMB DOORS", 30, "LANDING CHECK LIST", 3.4, 3.0)
    # ---- opisy przy zegarach
    tabliczka(B, -293, 453, 62, 27, "THE RADIO CALL FOR THIS|AIRPLANE IS|NAVY 48", 34, hw=3)
    tabliczka(B, -562, 301, 78, 13, "DO NOT EXCEED 210 KNOTS", 35, hw=2.9, sruby=False)
    tabliczka(B, 272, 303.5, 78, 13, "RAISE FLAPS AT 105 KTS|CLIMB AT 120 KTS", 36, hw=2.6, sruby=False)
    tabliczka(B, 128, 288, 42, 46, "VACUUM|3.5 - 5 IN. HG|OIL 140 LB|SERVO VALVES|1 - 3 TURNS|ALIGN, ENGAGE", 37, "AUTO PILOT", 3, 2.5, 3)
    tabliczka(B, 408, 100, 118, 22, "DO NOT LOWER WING FLAPS|ABOVE 108 KNOTS I.A.S.", 38, hw=3.8)
    tabliczka(B, -490, 152, 104, 40, "DO NOT TAKE OFF WITH|CENTER OF GRAVITY FORWARD|OF 28 PERCENT M.A.C.", 39, "WARNING", 4.2, 3.6)
    tabliczka(B, -364, 156, 78, 52, "KEEP FLUORESCENT LIGHTS|OFF IN DAYLIGHT|CAGE GYROS BEFORE|MANEUVERS OVER 50 DEG", 40, "CAUTION", 4.2, 3.0)
    karta(B, -470, 196.5, 62, 15, "COMPASS CORRECTION", 41, 12); karta(B, 374, 196.5, 62, 15, "COMPASS CORRECTION", 42, 12); karta(B, 565, 96, 74, 15, "MAGNETIC COMPASS", 43, 12)
    # ---- 4: lampki progu wysokości z opisem
    d = Druk(28, 56, nr=44); d.ram(-12.5, -26.5, 12.5, 26.5, 1, .35)
    for y, t in ((16, "BELOW"), (0, "ON|LIMIT"), (-16, "ABOVE")): d.txt(0, y, t, 2.4)
    for y in (-9, 9): d.lin(-12.5, y, 12.5, y, .35)
    panel(B, d, -210, 327, 0, 1, False, r=1.2, faza=.3)
    # ---- 26, 27, 29: autopilot; nad zaworami łuki prędkości
    for x, y, t, w in ((-79, 226, "COURSE GYRO CAGE", 46), (91, 226, "BANK & CLIMB CAGE", 46)): opis(B, x, y, t, w, 45 + (x > 0), z=2.6)
    for i, t in enumerate(("AILERON", "ELEVATOR", "RUDDER")): opis(B, 9 + 51 * (i - 1), 169.5, t, 27, 47 + i, z=3)
    opis(B, 9, 155, "SERVO SPEED VALVES", 60, 50, z=3)
    for i in range(3):
        d = Druk(30, 13, nr=51 + i); d.luk(0, -7, 15, -52, 52, .5); d.kreski(0, -7, 12.4, 16, (-52, -26, 0, 26, 52), .6); d.txt(-10.6, -3.6, "S", 2); d.txt(10.6, -3.6, "F", 2); panel(B, d, 9 + 51 * (i - 1), 210.5, 3, .8, False, r=1.5, faza=.3)
    # ---- gałki zegarów
    opis(B, 573, 306, "RADIO ALT. LIMIT", 52, 54); opis(B, 573, 203, "RANGE 400 - 4000 FT", 58, 55); opis(B, -124, 423, "MANIFOLD", 34, 56); opis(B, -37, 423, "LEFT ENG.", 34, 57); opis(B, 50, 423, "RIGHT ENG.", 34, 58); opis(B, 132, 438, "SYNCHROSCOPE", 38, 59)
    # ---- 18: blokada wyrzutników bomb i torped
    d = Druk(66, 58, nr=60); d.ram(-30.5, -26.5, 30.5, 26.5, 1.5); d.txt(0, 21, "RACK LOCK", TYTUL); d.txt(-14, -21.5, "BOMB", OPIS); d.txt(14, -21.5, "TORP.", OPIS); d.txt(0, 13.5, "UNLOCK", STAN); d.txt(0, -14.5, "LOCK", STAN)
    z = panel(B, d, -684, 86, 3, 2)
    for i, x in enumerate((-14, 14)):
        for j in (-1, 1): B.wyciag("PU_stal", prost(2.4, 13, .8, 3, -684 + x + j * 6.6, 86), z, z + 13, .8)
        B.toczony("PU_stal", [(0, -9.4), (2.6, -9.4), (2.6, 9.4), (0, 9.4)], 18, (-684 + x, 86, z + 9), "x"); ruch(f"PIV_TAB_18_{i + 1}", "PANEL", -684 + x, 86, z + 9, dzwignia_ryglu())
    # ---- 8: gniazdo celownika torpedowego na wsporniku pod szybą
    b = Bryla(); b.wyciag("PU_plyta", prost(46, 44, 3, 5), 0, 14, 1, True); P.gniazdo(b, 0, 2, 14, 9.5, 3); [sruba(b, i * 18, j * 17, 14, 1.6, 60 * i + 20 * j) for i in (-1, 1) for j in (-1, 1)]
    d = Druk(40, 5, nr=61); d.txt(0, 0, "TORPEDO DIRECTOR", 1.9); P.panel_uv(b, d.gotowe(), 0, -15.5, 14.04); B.dodaj(b, (0, 632, -14)); B.wyciag("PU_plyta", prost(30, 40, 2, 4, 0, 600), -16, -13, .5, True)
    # ---- 19, 35: lampy fluorescencyjne; węzeł światła stoi przed tablicą, bo gra nie liczy odbić od szczeliny
    for zn in (-1, 1): swietlowka(B, zn); ruch(f"TABL_SWIETLOWKA_{'L' if zn < 0 else 'P'}", "PANEL", zn * 600, -60, 230)


def opis(b, x, y, t, w, nr, h=2.6, z=0): d = Druk(w, h * 2.1, nr=nr); d.txt(0, 0, t, h); panel(b, d, x, y, z, .8, False, r=.8, faza=.25)


if __name__ == "__main__":
    przestaw(os.path.join(sys.argv[1], "KOKPIT_1_0.glb")); nowe(); P.zapisz_osprzet(sys.argv[1], "TABLICA", "TABLICA")
