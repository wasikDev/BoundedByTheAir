"""Kokpit 1.0: z PBM3D_Cockpit_HD.glb (GPT, 23.12.2026) robi plik do gry i wycina stary kokpit z modelu samolotu.

Wejście:  PBM3D_Cockpit_HD.glb (wersja z rozdzielonymi zespołami), arkusz Nomenclature.jpg z paczki GPT, PBM3D_gra.glb.
Wyjście:  assets/kokpit/KOKPIT_1_0.glb (zastępuje PANEL_v1.2 i PANELE_BOCZNE_v1.1) i PBM3D_gra.glb bez starego kokpitu.

Co poprawia względem GPT:
 1. tarcze: atlas ze skalami zgodnymi ze wskazówkami gry (kokpit_1_0_tarcze.py),
 2. pedały ze sprężynami jako PIV_PEDAL_<pilot|copilot>_<L|P> (u GPT nieruchome, a stare bryły tkwiły w środku nowych),
 3. tabliczki „PBM • legend”: właściwy arkusz napisów (GPT podpiął teksturę farby),
 4. tabliczki panelu wracają na głębokość z v1.2, żeby opisy NADRUKI_PILOTOW leżały nad nimi,
 5. świecenie tabliczek i lampek bez prądu usunięte (nocą światło daje gra),
 6. boki skrzyni pulpitu i gładkie czarne bryły dostają farbę z mapami, zasłonięte tabliczki i wtopiony wlot przy burcie odsłonięte,
 7. wykładzina, która wychodziła do 2,7 cm za burtę, wraca pod poszycie,
 8. nieruchome siatki scalone według materiału w dwa węzły: KOKPIT_BAZA (bryły, zawsze) i KOKPIT_DETAL (nity, kable, śruby;
    gra pokazuje je tylko z bliska); powtórzone materiały i obrazy połączone.
Oszklenie, ramy szyb i wycieraczki zostają w PBM3D_gra.glb (shader szyb, deszcz, widok z zewnątrz); z osłony kabiny przechodzi
tylko wykładzina i listwy od środka (OSLONA_liner, OSLONA_rail). Węzły PIV_*, INST_*, PED_*, QUAD_* mają nazwy i osie bez zmian.

Potem uruchomić kokpit_1_0_ruchome.py (wydziela klikalne pokrętła i przyciski ze scalonych brył).

Użycie: python kokpit_1_0.py <PBM3D_Cockpit_HD.glb> <Nomenclature.jpg> <PBM3D_gra.glb wejściowy> <katalog assets>
PBM3D_gra.glb wejściowy = wersja sprzed kokpitu 1.0 (main c769b27). Ponowne uruchomienie na już wyciętym PBM3D_gra.glb nic w nim nie zmienia.
"""
import io, re
import json
import os
import struct
import sys
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kokpit_1_0_tarcze import atlas

CT = {5121: np.uint8, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
NC = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}
WYKLADZINA = ("OSLONA_liner", "OSLONA_rail")     # części osłony kabiny widoczne tylko od środka
PEDALY = {"pilot": -0.5, "copilot": 0.5}
ROZSTAW, OS_Y, OS_Z = 0.15, 2.583, 2.773          # oś pedału = wałek w łożysku przy podłodze


class Glb:
    """Odczyt GLB i zapis z tym, co naprawdę używane."""
    def __init__(s, plik=None):
        if plik is None: s.g, s.b = {"asset": {"version": "2.0"}, "nodes": [], "meshes": [], "materials": []}, b""; return
        d = open(plik, "rb").read(); n = struct.unpack("<I", d[12:16])[0]
        s.g, s.b = json.loads(d[20:20 + n]), d[28 + n:]

    def akc(s, i):
        a = s.g["accessors"][i]; v = s.g["bufferViews"][a["bufferView"]]
        assert "sparse" not in a
        t, n = CT[a["componentType"]], NC[a["type"]]; w = n * np.dtype(t).itemsize; k = v.get("byteStride") or w
        o = v.get("byteOffset", 0) + a.get("byteOffset", 0)
        r = np.lib.stride_tricks.as_strided(np.frombuffer(s.b, np.uint8, (a["count"] - 1) * k + w, o), (a["count"], w), (k, 1))
        return np.ascontiguousarray(r).view(t).reshape(-1, n)

    def obraz(s, i):
        v = s.g["bufferViews"][s.g["images"][i]["bufferView"]]; o = v.get("byteOffset", 0); return s.b[o:o + v["byteLength"]]


class Pisarz:
    def __init__(s): s.b = bytearray(); s.bv = []; s.ac = []

    def bajty(s, dane, cel=None):
        s.b.extend(b"\0" * (-len(s.b) % 4)); v = {"buffer": 0, "byteOffset": len(s.b), "byteLength": len(dane)}
        if cel: v["target"] = cel
        s.b.extend(dane); s.bv.append(v); return len(s.bv) - 1

    def tab(s, a, typ, cel=34962, norm=False):
        a = np.ascontiguousarray(a); ct = next(k for k, v in CT.items() if v == a.dtype)
        r = {"bufferView": s.bajty(a.tobytes(), cel), "componentType": ct, "count": len(a), "type": typ}
        if norm: r["normalized"] = True
        if typ == "VEC3" and ct == 5126: r["min"], r["max"] = a.min(0).tolist(), a.max(0).tolist()
        s.ac.append(r); return len(s.ac) - 1

    def zapisz(s, g, plik):
        g = {k: v for k, v in g.items() if v not in ([], {})}
        s.b.extend(b"\0" * (-len(s.b) % 4)); g.update(buffers=[{"byteLength": len(s.b)}], bufferViews=s.bv, accessors=s.ac)
        j = json.dumps(g, separators=(",", ":"), ensure_ascii=False).encode(); j += b" " * (-len(j) % 4)
        with open(plik, "wb") as f:
            f.write(struct.pack("<4sII", b"glTF", 2, 28 + len(j) + len(s.b)) + struct.pack("<I4s", len(j), b"JSON") + j)
            f.write(struct.pack("<I4s", len(s.b), b"BIN\0") + s.b)


def czesci_spojne(P, I):
    """Numer spójnego kawałka dla każdego trójkąta (wierzchołki zlewane po położeniu)."""
    _, u = np.unique(np.round(P * 2e4).astype(np.int64), axis=0, return_inverse=True)
    T = u.ravel()[I]; e = np.arange(T.max() + 1)
    while True:
        m = e[T].min(1); n = e.copy()
        for k in range(3): np.minimum.at(n, T[:, k], m)
        n = n[n]
        if (n == e).all(): return e[T[:, 0]]
        e = n


def zwin(P, I, inne):
    """Tylko używane wierzchołki."""
    uz, idx = np.unique(I, return_inverse=True)
    return P[uz], idx.reshape(-1, 3), {k: v[uz] for k, v in inne.items()}


def odetnij_przed_skrzynka(P, I, o):
    """Poszycie z HD_01 (rail, liner) wychodziło 2 cm przed skrzynkę CABIN AIR i zasłaniało jej tabliczkę. Odejmujemy od trójkątów
    wypukłą bryłę przed płytą czołową skrzynki (cięcie płaszczyznami), po obu stronach kabiny."""
    P = P.astype(float); klucze = list(o); typy = {k: o[k].dtype for k in klucze}; o = {k: o[k].astype(float) for k in klucze}
    for znak in (1, -1):
        # wnętrze bryły: n·p > d
        pl = [((znak, 0, 0), .676), ((-znak, 0, 0), -.896), ((0, 1, 0), 2.988), ((0, -1, 0), -3.276), ((0, .143, 1), 2.733 + .143 * 3.242), ((0, 0, -1), -2.86)]
        odl = np.stack([P @ np.array(n, float) - d for n, d in pl], 1)          # wierzchołki × płaszczyzny
        rusza = (odl[I] > 1e-6).any(1).all(1)                                    # dla każdej płaszczyzny choć jeden róg w środku
        nowe_P, nowe_o, nowe_I, n0 = [], {k: [] for k in klucze}, [], len(P)
        def dodaj(w):
            for i in range(1, len(w) - 1): nowe_I.append([n0 + len(nowe_P) + j for j in (0, i, i + 1)])
            for v in w:
                nowe_P.append(v[0])
                for k, x in zip(klucze, v[1:]): nowe_o[k].append(x)
        for t in I[rusza]:
            w = [[P[i], *(o[k][i] for k in klucze)] for i in t]
            zewn = []
            for n, d in pl:
                f = [float(np.dot(v[0], n) - d) for v in w]; wew, zew = [], []
                for i in range(len(w)):
                    j = (i + 1) % len(w); (wew if f[i] > 0 else zew).append(w[i])
                    if (f[i] > 0) != (f[j] > 0):
                        u = f[i] / (f[i] - f[j]); c = [x + (y - x) * u for x, y in zip(w[i], w[j])]; wew.append(c); zew.append(c)
                if len(zew) > 2: zewn.append(zew)
                w = wew
                if len(w) < 3: break
            if len(w) < 3: dodaj([[P[i], *(o[k][i] for k in klucze)] for i in t])     # jednak nie zahacza: trójkąt bez zmian
            else:
                for q in zewn: dodaj(q)
        if nowe_P:
            P = np.concatenate([P, np.array(nowe_P)]); o = {k: np.concatenate([o[k], np.array(nowe_o[k])]) for k in klucze}
            I = np.concatenate([I[~rusza], np.array(nowe_I, I.dtype)])
        else: I = I[~rusza]
    return P.astype(np.float32), I, {k: (np.rint(v) if np.issubdtype(typy[k], np.integer) else v).astype(typy[k]) for k, v in o.items()}


def uv_farby(P):
    """Rzut UV map Paint/Tooth/Gloss, taki sam jak u GPT (surface.py: proj)."""
    return (np.c_[P[:, 0] + .74 * P[:, 2] + .103 * P[:, 1], -P[:, 1] + .65 * P[:, 2] - .28 * P[:, 0]] / .56).astype(np.float32)


def macierz(n):
    M = np.eye(4)
    if "matrix" in n: return np.array(n["matrix"], float).reshape(4, 4).T
    if "rotation" in n:
        x, y, z, w = n["rotation"]
        M[:3, :3] = [[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]]
    M[:3, :3] = M[:3, :3] * np.array(n.get("scale", [1, 1, 1]))
    M[:3, 3] = n.get("translation", [0, 0, 0])
    return M


# ================================================================== kokpit
def pod_poszycie(P, H, luz=0.008):
    """Wierzchołki, które wychodzą za burtę samolotu (H = trójkąty poszycia), wracają 8 mm pod nią. Bez tego wykładzina przebijała kadłub na zewnątrz."""
    P = P.copy(); a, b, c = H[:, 0], H[:, 1], H[:, 2]
    det = (b[:, 1] - a[:, 1]) * (c[:, 2] - a[:, 2]) - (b[:, 2] - a[:, 2]) * (c[:, 1] - a[:, 1]); ok = np.abs(det) > 1e-12
    a, b, c, det = a[ok], b[ok], c[ok], det[ok]; ile = 0
    kand = np.where((np.abs(P[:, 0]) > 0.88) & (P[:, 1] < 3.42) & (P[:, 2] > 2.5) & (P[:, 2] < 4.4))[0]
    for i in kand:
        x, y, z = P[i]; s = np.sign(x)
        u = ((y - a[:, 1]) * (c[:, 2] - a[:, 2]) - (z - a[:, 2]) * (c[:, 1] - a[:, 1])) / det
        v = ((b[:, 1] - a[:, 1]) * (z - a[:, 2]) - (b[:, 2] - a[:, 2]) * (y - a[:, 1])) / det
        m = (u >= -1e-6) & (v >= -1e-6) & (u + v <= 1 + 1e-6)
        if not m.any(): continue
        burta = (a[m, 0] + u[m] * (b[m, 0] - a[m, 0]) + v[m] * (c[m, 0] - a[m, 0])) * s; burta = burta.max() - luz
        if burta < abs(x) < burta + 0.06: P[i, 0] = s * burta; ile += 1
    return P, ile


def kokpit(zrodlo, nomenklatura, wyj, model):
    z = Glb(zrodlo); g = z.g; mat = g["materials"]
    # ---- obrazy i materiały
    obrazy, wspolne, indeks = [], {}, {}
    def obraz(nazwa, dane, mime):
        k = hash(dane)
        if k not in wspolne: wspolne[k] = len(obrazy); obrazy.append((nazwa, dane, mime))
        return wspolne[k]
    for i, im in enumerate(g["images"]):
        n = im.get("name") or f"obraz_{i}"
        if "Scales" in n:
            b = io.BytesIO(); atlas().save(b, "PNG"); indeks[i] = obraz("tarcze", b.getvalue(), "image/png")
        else: indeks[i] = obraz(n.replace("Cabin1_", ""), z.obraz(i), im["mimeType"])
    napisy = obraz("Nomenclature", open(nomenklatura, "rb").read(), "image/jpeg")
    def tex(t): return {**{k: v for k, v in t.items() if k != "index"}, "index": indeks[g["textures"][t["index"]]["source"]]}
    materialy, nr_mat, klucz = [], {}, {}
    for i, m in enumerate(mat):
        m = json.loads(json.dumps(m)); p = m["pbrMetallicRoughness"]
        for q, k in ((p, "baseColorTexture"), (p, "metallicRoughnessTexture"), (m, "normalTexture"), (m, "occlusionTexture")):
            if k in q: q[k] = tex(q[k])
        if m["name"] == "PBM • legend": p["baseColorTexture"] = {"index": napisy}
        m.pop("emissiveTexture", None); m.pop("emissiveFactor", None)
        m["name"] = m["name"].replace("PBM • ", "KP_").replace("CAB_10_", "KP_")
        k = json.dumps({**m, "doubleSided": True}, sort_keys=True)
        if k not in klucz:
            klucz[k] = len(materialy)
            if any(x["name"] == m["name"] for x in materialy): m["name"] += "_b"
            m["doubleSided"] = True; materialy.append(m)
        nr_mat[i] = klucz[k]
    w = Pisarz()

    def prymityw(q, M=None):
        a = q["attributes"]; P = z.akc(a["POSITION"]).astype(np.float64); N = z.akc(a["NORMAL"]).astype(np.float64)
        if M is not None: P = P @ M[:3, :3].T + M[:3, 3]; N = N @ np.linalg.inv(M[:3, :3])
        N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9)
        UV = z.akc(a["TEXCOORD_0"]) if "TEXCOORD_0" in a else np.zeros((len(P), 2), np.float32)
        K = z.akc(a["COLOR_0"]) if "COLOR_0" in a else np.full((len(P), 4), 255, np.uint8)
        if K.dtype == np.uint16: K = (K // 257).astype(np.uint8)
        if K.dtype == np.float32: K = np.round(np.clip(K, 0, 1) * 255).astype(np.uint8)
        if K.shape[1] == 3: K = np.c_[K, np.full(len(K), 255, np.uint8)]
        I = z.akc(q["indices"]).reshape(-1, 3).astype(np.int64) if "indices" in q else np.arange(len(P)).reshape(-1, 3)
        return P, I, {"N": N, "UV": UV, "K": K}

    def zapis_prym(zbior):
        """{materiał: [(P, I, inne)]} → prymitywy."""
        wy = []
        for m, lista in sorted(zbior.items()):
            P, I, o, pocz = [], [], {"N": [], "UV": [], "K": []}, 0
            for p, i, inne in lista:
                p, i, inne = zwin(p, i, inne)
                P.append(p); I.append(i + pocz); pocz += len(p)
                for k in o: o[k].append(inne[k])
            P, I = np.concatenate(P), np.concatenate(I); o = {k: np.concatenate(v) for k, v in o.items()}
            at = {"POSITION": w.tab(P.astype(np.float32), "VEC3"), "NORMAL": w.tab(o["N"].astype(np.float32), "VEC3")}
            pm = materialy[m]
            if "Texture" in json.dumps(pm): at["TEXCOORD_0"] = w.tab(o["UV"].astype(np.float32), "VEC2")
            if (o["K"] != 255).any(): at["COLOR_0"] = w.tab(o["K"], "VEC4", norm=True)
            wy.append({"attributes": at, "material": m, "indices": w.tab(I.ravel().astype(np.uint16 if len(P) < 65536 else np.uint32), "SCALAR", 34963)})
        return wy

    wezly, siatki, korzenie = [], [], []
    def siatka(nazwa, zbior): siatki.append({"name": nazwa, "primitives": zapis_prym(zbior)}); return len(siatki) - 1
    baza, detal = {}, {}
    pedal = {(f, s): {} for f in PEDALY for s in "LP"}

    def rozdziel_pedaly(m, P, I, o, cel, tylko=None):
        l = czesci_spojne(P, I); zostaje = np.ones(len(I), bool)
        for k in np.unique(l):
            t = l == k; Q = P[I[t]].reshape(-1, 3); a, b = Q.min(0), Q.max(0); c = (a + b) / 2
            for f, xc in PEDALY.items():
                for s, zn in (("L", -1), ("P", 1)):
                    x = xc + zn * ROZSTAW
                    if abs(c[0] - x) < 0.06 and 2.578 < c[1] < 2.88 and 2.63 < c[2] < 2.80 and b[2] < 2.82 and (b - a)[0] < 0.13:
                        pedal[f, s].setdefault(m, []).append((P - [x, OS_Y, OS_Z], I[t], o)); zostaje[t] = False
        if zostaje.any(): cel.setdefault(m, []).append((P, I[zostaje], o))

    def wez(i, M):
        """Węzeł z panelu/ściany: hierarchia bez zmian, siatki „_static_” do bazy."""
        n = g["nodes"][i]; Mn = M @ macierz(n); nowy = {k: v for k, v in n.items() if k not in ("mesh", "children")}
        nr = len(wezly); wezly.append(nowy)
        if "mesh" in n:
            pr = g["meshes"][n["mesh"]]["primitives"]
            if "_static_" in n["name"]:
                for q in pr:
                    P, I, o = prymityw(q, Mn); m = nr_mat[q["material"]]
                    if "Tabliczka" in materialy[m]["name"]:      # GPT wysunął tabliczki przed opisy z gry
                        P = P - o["N"] * (0.00058 if n["name"].startswith("COCKPIT_PANEL") else 0.00045)
                    if re.match(r"SIDE_PANEL_[LR]_static_MAT_INT_(Aluminium|CzarnyMat|Szczelina)$", n["name"]):   # okrągły wlot był wtopiony w nową wręgę
                        wlot = (np.abs(P[:, 0]) > 1.055) & (P[:, 1] > 2.68) & (P[:, 1] < 2.79) & (P[:, 2] > 2.873) & (P[:, 2] < 2.978)
                        P[wlot, 0] -= np.sign(P[wlot, 0]) * 0.022
                    baza.setdefault(m, []).append((P, I, o))
            else:
                zb = {}
                for q in pr: zb.setdefault(nr_mat[q["material"]], []).append(prymityw(q))
                nowy["mesh"] = siatka(n["name"], zb)
        dz = [wez(c, Mn) for c in n.get("children", [])]
        if dz: nowy["children"] = dz
        return nr

    for i in g["scenes"][g.get("scene", 0)]["nodes"]:
        n = g["nodes"][i]; nm = n["name"]
        if nm.startswith("PIV_WYCIER") or nm.startswith("OSLONA") and nm not in WYKLADZINA: continue
        if nm.startswith(("MOD_", "PIV_")): korzenie.append(wez(i, np.eye(4))); continue
        cel = detal if nm.startswith("HD_") else baza
        for q in g["meshes"][n["mesh"]]["primitives"]:
            P, I, o = prymityw(q, macierz(n)); m = nr_mat[q["material"]]
            if nm == "OSLONA_rail": m = nr_mat[next(i for i, x in enumerate(mat) if x["name"] == "PBM • rail")]; o["UV"] = uv_farby(P)
            if nm.startswith("HD_01_"): P, I, o = odetnij_przed_skrzynka(P, I, o)
            if nm == "WNETRZE" and len(I) == 128 and P[:, 1].max() < 2.84: continue      # stare bryły pedałów
            if "PEDALY" in nm or nm == "HD_06_Podloga_i_grodz": rozdziel_pedaly(m, P, I, o, cel)
            else: cel.setdefault(m, []).append((P, I, o))
    # boki skrzyni pulpitu: czarna farba w cieniu przy podłodze była czystą czernią (wyglądała jak otwór), dostają zieleń wnętrza (przypuszczenie)
    zielen = next(i for i, x in enumerate(materialy) if x["name"] == "KP_green")
    for m in [m for m in baza if materialy[m]["name"].startswith("MAT_INT_CzarnyMat")]:
        nowa = []
        for P, I, o in baza[m]:
            T = P[I]; c = T.mean(1); n = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]); pole = np.linalg.norm(n, axis=1)
            bok = (np.abs(n[:, 0]) > 0.9 * pole) & (np.abs(np.abs(c[:, 0]) - 0.222) < 0.02) & (c[:, 1] < 3.35) & (c[:, 2] > 2.6) & (c[:, 2] < 3.4) & (pole > 0.002)
            if bok.any(): print("boki pulpitu, trójkątów", bok.sum()); baza.setdefault(zielen, []).append((P, I[bok], {**o, "UV": uv_farby(P)}))
            if not bok.all(): nowa.append((P, I[~bok], o))
        baza[m] = nowa
    # gładka czerń bez map (skrzynia pulpitu, obudowy) wyglądała jak dziura: dostaje odlew KP_cast
    odlew = next(i for i, x in enumerate(materialy) if x["name"] == "KP_cast")
    for m in [m for m in baza if materialy[m]["name"].startswith("MAT_INT_CzarnyMat") and "baseColorTexture" not in materialy[m]["pbrMetallicRoughness"]]:
        for P, I, o in baza.pop(m): baza.setdefault(odlew, []).append((P, I, {**o, "UV": uv_farby(P)}))
    zs = Glb(model); st = next(n for n in zs.g["nodes"] if n["name"] == "STATYKA"); H = []
    for q in zs.g["meshes"][st["mesh"]]["primitives"]:
        if zs.g["materials"][q["material"]]["name"] == "MAT_Hull":
            T = zs.akc(q["attributes"]["POSITION"]).astype(float)[zs.akc(q["indices"]).reshape(-1, 3).astype(int)] + np.array(st.get("translation", [0, 0, 0]))
            H.append(T[(T[:, :, 2].max(1) > 2.4) & (T[:, :, 2].min(1) < 4.5) & (np.abs(T[:, :, 0]).max(1) > 0.8)])
    H = np.concatenate(H)
    for zb in (baza, detal):
        for m, lista in zb.items():
            if materialy[m]["name"] in ("KP_liner", "KP_rail", "KP_shade", "KP_rubber", "MAT_INT_InteriorGreen"):
                for j, (P, I, o) in enumerate(lista):
                    P, ile = pod_poszycie(P, H); lista[j] = (P, I, o)
                    if ile: print("pod poszycie:", materialy[m]["name"], ile)
    for (f, s), zb in pedal.items():
        korzenie.append(len(wezly)); nm = f"PIV_PEDAL_{f}_{s}"
        print(nm, "trójkątów", sum(len(x[1]) for v in zb.values() for x in v))
        wezly.append({"name": nm, "mesh": siatka(nm, zb), "translation": [PEDALY[f] + (-ROZSTAW if s == "L" else ROZSTAW), OS_Y, OS_Z]})
    for nm, zb in (("KOKPIT_BAZA", baza), ("KOKPIT_DETAL", detal)):
        korzenie.append(len(wezly)); wezly.append({"name": nm, "mesh": siatka(nm, zb)})
        print(nm, "prymitywów", len(zb), "trójkątów", sum(len(x[1]) for v in zb.values() for x in v))
    # ---- tylko używane materiały i obrazy
    uz = sorted({p["material"] for s in siatki for p in s["primitives"]}); mapa = {m: k for k, m in enumerate(uz)}
    for s in siatki:
        for p in s["primitives"]: p["material"] = mapa[p["material"]]
    materialy = [materialy[m] for m in uz]; uo = []
    for m in materialy:
        p = m["pbrMetallicRoughness"]
        for q, k in ((p, "baseColorTexture"), (p, "metallicRoughnessTexture"), (m, "normalTexture"), (m, "occlusionTexture")):
            if k in q:
                if q[k]["index"] not in uo: uo.append(q[k]["index"])
                q[k]["index"] = uo.index(q[k]["index"])
    im = [{"name": obrazy[i][0], "mimeType": obrazy[i][2], "bufferView": w.bajty(obrazy[i][1])} for i in uo]
    for a in im:                                                       # nazwy obrazów = nazwy plików po imporcie w Godocie
        while sum(x["name"] == a["name"] for x in im) > 1: a["name"] += "_b"
    w.zapisz({"asset": {"version": "2.0", "generator": "kokpit_1_0.py"}, "scene": 0, "scenes": [{"name": "KOKPIT_1.0", "nodes": korzenie}], "nodes": wezly,
              "meshes": siatki, "materials": materialy, "images": im, "samplers": [{"magFilter": 9729, "minFilter": 9987, "wrapS": 10497, "wrapT": 10497}],
              "textures": [{"source": i, "sampler": 0} for i in range(len(im))]}, wyj)
    print(wyj, f"{os.path.getsize(wyj) / 1e6:.1f} MB, węzłów {len(wezly)}, materiałów {len(materialy)}, prymitywów {sum(len(s['primitives']) for s in siatki)}, "
          f"trójkątów {sum(w.ac[p['indices']]['count'] // 3 for s in siatki for p in s['primitives'])}")


# ================================================================== samolot bez starego kokpitu
FOTELE = {"MAT_INT_Khaki", "MAT_INT_InteriorGreen", "MAT_INT_Aluminium", "MAT_Seat_piping", "MAT_INT_CzarnyMat", "MAT_Webbing", "MAT_Brushed_alloy", "MAT_Rubber"}


def samolot(zrodlo, kokpit_gpt, wyj):
    z, k = Glb(zrodlo), Glb(kokpit_gpt); g = z.g
    if not any(n["name"].startswith("PIV_WOLANT_") for n in g["nodes"]): print("PBM3D_gra.glb: stary kokpit już wycięty"); return
    # trójkąty, które GPT przeniósł do modułu kokpitu
    klucze = set()
    def klucz(P, I): return [tuple(x) for x in np.round(np.sort(P[I].reshape(len(I), 9), axis=1) * 500).astype(int)]
    wn = next(n for n in k.g["nodes"] if n.get("name") == "WNETRZE")
    for q in k.g["meshes"][wn["mesh"]]["primitives"]:
        klucze.update(klucz(k.akc(q["attributes"]["POSITION"]).astype(float), k.akc(q["indices"]).reshape(-1, 3)))
    wn = next(n for n in g["nodes"] if n.get("name") == "WNETRZE"); nowe = {}
    usun = {i for i, n in enumerate(g["nodes"]) if n["name"].startswith(("PIV_WOLANT_", "PIV_KOLUMNA_", "PIV_PEDAL_"))}
    for q in g["meshes"][wn["mesh"]]["primitives"]:
        P = z.akc(q["attributes"]["POSITION"]).astype(float); I = z.akc(q["indices"]).reshape(-1, 3); nm = g["materials"][q["material"]]["name"]
        wyt = np.fromiter((x in klucze for x in klucz(P, I)), bool, len(I)); T = P[I]
        w_kab = (T[:, :, 1].min(1) > 2.54) & (T[:, :, 2].min(1) > 2.3) & (T[:, :, 2].max(1) < 4.16)
        if nm in FOTELE and len(I) < 3000 and w_kab.all(): wyt |= True          # fotele, pasy, nakładki: w nowym kokpicie są od nowa
        if nm == "MAT_INT_Gasnica": wyt |= w_kab
        if (w_kab & ~wyt).any(): print("  zostaje w kabinie:", nm, int((w_kab & ~wyt).sum()), np.round(T[w_kab & ~wyt].reshape(-1, 3).min(0), 2), np.round(T[w_kab & ~wyt].reshape(-1, 3).max(0), 2))
        print("  WNETRZE", nm, "wycięte", int(wyt.sum()), "z", len(I))
        nowe[id(q)] = I[~wyt]
    g["meshes"][wn["mesh"]]["primitives"] = [q for q in g["meshes"][wn["mesh"]]["primitives"] if len(nowe[id(q)])]
    st = g["meshes"][next(n for n in g["nodes"] if n["name"] == "STATYKA")["mesh"]]
    st["primitives"] = [q for q in st["primitives"] if g["materials"][q["material"]]["name"] not in ("MAT_Canopy_liner", "MAT_Canopy_rail")]
    # ---- przepisanie bez usuniętych węzłów
    zost = [i for i in range(len(g["nodes"])) if i not in usun]; mapa = {o: i for i, o in enumerate(zost)}
    g["nodes"] = [g["nodes"][i] for i in zost]
    for n in g["nodes"]:
        if "children" in n: n["children"] = [mapa[c] for c in n["children"] if c in mapa]
    for s in g["scenes"]: s["nodes"] = [mapa[c] for c in s["nodes"] if c in mapa]
    for s in g.get("skins", []):
        s["joints"] = [mapa[j] for j in s["joints"]]
        if "skeleton" in s: s["skeleton"] = mapa[s["skeleton"]]
    assert not g.get("animations")
    ms = sorted({n["mesh"] for n in g["nodes"] if "mesh" in n}); mm = {o: i for i, o in enumerate(ms)}
    g["meshes"] = [g["meshes"][i] for i in ms]
    for n in g["nodes"]:
        if "mesh" in n: n["mesh"] = mm[n["mesh"]]
    w = Pisarz(); juz = {}
    def przepisz(i, cel):
        if i not in juz:
            a = g["accessors"][i]; juz[i] = w.tab(z.akc(i), a["type"], cel, a.get("normalized", False))
        return juz[i]
    for m in g["meshes"]:
        for q in m["primitives"]:
            I = nowe.get(id(q)); A = q["attributes"]
            if I is None or len(I) * 3 == g["accessors"][q["indices"]]["count"]:
                q["attributes"] = {k: przepisz(v, 34962) for k, v in A.items()}; q["indices"] = przepisz(q["indices"], 34963); continue
            uz, idx = np.unique(I, return_inverse=True)
            q["attributes"] = {k: w.tab(z.akc(v)[uz], g["accessors"][v]["type"], norm=g["accessors"][v].get("normalized", False)) for k, v in A.items()}
            q["indices"] = w.tab(idx.ravel().astype(np.uint16 if len(uz) < 65536 else np.uint32), "SCALAR", 34963)
    for s in g.get("skins", []):
        if "inverseBindMatrices" in s: s["inverseBindMatrices"] = przepisz(s["inverseBindMatrices"], None)
    for i, im in enumerate(g["images"]): im["bufferView"] = w.bajty(z.obraz(i))
    w.zapisz(g, wyj)
    print(wyj, f"{os.path.getsize(wyj) / 1e6:.1f} MB")


if __name__ == "__main__":
    hd, nomen, gra, kat = sys.argv[1:5]
    kokpit(hd, nomen, os.path.join(kat, "kokpit", "KOKPIT_1_0.glb"), gra)
    samolot(gra, hd, os.path.join(kat, "samolot", "PBM3D_gra.glb"))
