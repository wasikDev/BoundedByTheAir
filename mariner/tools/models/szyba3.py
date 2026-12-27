"""Przednia szyba pilotów z trzech pól (PBM-3D, AN 01-35EE-1, rys. 6 i 10): części z pliku GPT w miejsce dawnej szyby z czterech pól.

Z PBM3D_gra.glb wypada sześć przednich tafli SZYBY i przednie ramy MAT_Canopy_*, z KOKPIT_1_0.glb wyłożenie tych ram i zielona osłona nad tablicą.
W to miejsce wchodzą części SZYBA3_* w materiałach gry (tekstury z pliku GPT są tymi samymi mapami, które kokpit już ma). Wycieraczki
PIV_WYCIER_* dostają nowe siatki, osie i położenia. Tylne szyby, włazy i kadłub zostają bez zmian. Opis: docs/SZYBA.md.

Użycie: python -I szyba3.py <PBM3D_SZYBA3.glb> <PBM3D_gra.glb> <KOKPIT_1_0.glb>   (dwa ostatnie nadpisywane, przerabia się je raz)
"""
import json, os, struct, sys
import numpy as np
from scipy.spatial import cKDTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from rc5a_przekroje import wczytaj, akcesor
from rc5d3_detale import bryly
from wykonczenie import Promienie, zageszcz

ZNAK = "SZYBA3"
TYP = {1: "SCALAR", 2: "VEC2", 3: "VEC3", 4: "VEC4"}


class Plik:
    def __init__(s, sciezka): s.sciezka = sciezka; s.g, b = wczytaj(sciezka); s.b = bytearray(b)
    def wezel(s, n): return next(x for x in s.g["nodes"] if x.get("name") == n)
    def siatka(s, n): return s.g["meshes"][s.wezel(n)["mesh"]]["primitives"]
    def mat(s, q): return s.g["materials"][q["material"]]["name"]
    def nr_mat(s, n): return next(i for i, m in enumerate(s.g["materials"]) if m["name"] == n)
    def atr(s, q): return {k: akcesor(s.g, s.b, i) for k, i in q["attributes"].items()}
    def ind(s, q): return akcesor(s.g, s.b, q["indices"]).ravel().astype(np.int64) if "indices" in q else np.arange(s.g["accessors"][q["attributes"]["POSITION"]]["count"])

    def dopisz(s, a, cel):
        a = np.ascontiguousarray(a); s.b.extend(b"\0" * (-len(s.b) % 4)); d = a.tobytes()
        s.g["bufferViews"].append({"buffer": 0, "byteOffset": len(s.b), "byteLength": len(d), "target": cel}); s.b.extend(d)
        x = {"bufferView": len(s.g["bufferViews"]) - 1, "componentType": {np.dtype(np.float32): 5126, np.dtype(np.uint8): 5121, np.dtype(np.uint16): 5123}.get(a.dtype, 5125), "count": len(a), "type": TYP[1 if a.ndim == 1 else a.shape[1]]}
        if a.dtype == np.uint8: x["normalized"] = True
        if x["type"] == "VEC3": x.update(min=a.min(0).tolist(), max=a.max(0).tolist())
        s.g["accessors"].append(x); return len(s.g["accessors"]) - 1

    def ustaw(s, q, A, I):
        """Zapisuje siatkę bez wierzchołków, których nie używa żaden trójkąt."""
        uz, I = np.unique(I, return_inverse=True)
        for k, a in A.items(): q.setdefault("attributes", {})[k] = s.dopisz(a[uz] if a.dtype == np.uint8 else a[uz].astype(np.float32), 34962)
        q["indices"] = s.dopisz(I.ravel().astype(np.uint16 if len(uz) < 65536 else np.uint32), 34963)

    def dolacz(s, wezel, material, A, I):
        """Dokleja trójkąty do powierzchni o tym materiale; bez barwy = biały."""
        q = next((q for q in s.siatka(wezel) if s.mat(q) == material), None)
        if q is None:
            q = {"material": s.nr_mat(material)}; s.siatka(wezel).append(q); s.ustaw(q, {k: A[k] for k in ("POSITION", "NORMAL")}, I); return
        B = s.atr(q); J = s.ind(q); n = len(B["POSITION"]); C = {}
        for k, b in B.items():
            a = A[k] if k in A or k != "COLOR_0" else np.ones((len(A["POSITION"]), b.shape[1]))
            C[k] = np.vstack([b, np.uint8(a * 255 + .5) if b.dtype == np.uint8 else a])
        s.ustaw(q, C, np.concatenate([J, I + n]))

    def zapisz(s):
        g, b = s.g, s.b
        def przenumeruj(lista, uzyte): kol = sorted(uzyte); return [lista[i] for i in kol], {a: n for n, a in enumerate(kol)}
        P = [q for m in g["meshes"] for q in m["primitives"]]; assert not any("targets" in q for q in P) and not g.get("animations")
        skory = [x for x in g.get("skins", []) if "inverseBindMatrices" in x]
        g["accessors"], mp = przenumeruj(g["accessors"], {i for q in P for i in [*q["attributes"].values(), *([q["indices"]] if "indices" in q else [])]} | {x["inverseBindMatrices"] for x in skory})
        for q in P:
            if "indices" in q: q["indices"] = mp[q["indices"]]
            q["attributes"] = {k: mp[i] for k, i in q["attributes"].items()}
        for x in skory: x["inverseBindMatrices"] = mp[x["inverseBindMatrices"]]
        widoki = g["accessors"] + g.get("images", []); g["bufferViews"], mp = przenumeruj(g["bufferViews"], {x["bufferView"] for x in widoki})
        for x in widoki: x["bufferView"] = mp[x["bufferView"]]
        nb = bytearray()
        for v in g["bufferViews"]:
            nb.extend(b"\0" * (-len(nb) % 4)); o = v.get("byteOffset", 0); v["byteOffset"] = len(nb); nb.extend(b[o:o + v["byteLength"]])
        nb.extend(b"\0" * (-len(nb) % 4)); g["buffers"] = [{"byteLength": len(nb)}]
        js = json.dumps(g, separators=(",", ":"), ensure_ascii=False).encode(); js += b" " * (-len(js) % 4)
        with open(s.sciezka, "wb") as f:
            f.write(struct.pack("<III", 0x46546C67, 2, 28 + len(js) + len(nb)) + struct.pack("<II", len(js), 0x4E4F534A) + js + struct.pack("<II", len(nb), 0x004E4942) + nb)


def zakresy(P, nr):
    """Skrajne punkty każdej bryły, rozłożone na jej wierzchołki."""
    n = nr.max() + 1; lo = np.full((n, 3), 9.); hi = -lo
    np.minimum.at(lo, nr, P); np.maximum.at(hi, nr, P); return lo[nr], hi[nr]


def wezel_calosc(p, n):
    """Wszystkie powierzchnie węzła razem: wierzchołki, trójkąty, numer powierzchni każdego trójkąta."""
    V, T, M, od = [], [], [], 0
    for i, q in enumerate(p.siatka(n)):
        v = akcesor(p.g, p.b, q["attributes"]["POSITION"]); t = p.ind(q).reshape(-1, 3); V.append(v); T.append(t + od); M += [i] * len(t); od += len(v)
    return np.vstack(V).astype(float), np.vstack(T), np.array(M)


class Granica:
    """Co należało do przedniej szyby: leży bliżej jej tafli niż tylnych i pod dachem nad fotelami."""
    def __init__(s, gra):
        V, T, _ = wezel_calosc(gra, "SZYBY"); nr = bryly(V.astype(np.float32), T.ravel()); lo, hi = zakresy(V, nr); lo, hi = lo[T[:, 0]], hi[T[:, 0]]
        s.przednie = (lo[:, 2] > 2.4) & (hi[:, 2] < 3.306) & (lo[:, 2] < 2.7)
        tylne = (lo[:, 1] > 3.3) & (hi[:, 1] < 4.25) & (lo[:, 2] > 2.7) & (hi[:, 2] < 4.2)
        s.ile = len(np.unique(nr[T[s.przednie, 0]])), len(np.unique(nr[T[tylne, 0]])); assert s.ile == (6, 10), s.ile
        def drzewo(m): A = V[T[m]]; return cKDTree(np.vstack([A.reshape(-1, 3), A.mean(1), ((A + A[:, [1, 2, 0]]) / 2).reshape(-1, 3)]))
        s.f, s.r = drzewo(s.przednie), drzewo(tylne)

    def przod(s, c): return (s.f.query(c)[0] - s.r.query(c)[0] < -.012) & (c[:, 2] < 3.325) & (c[:, 1] > 3.3)


def do_usuniecia(gra, kok):
    gr = Granica(gra); wyn = {(id(gra), "SZYBY"): gr.przednie}
    V, T, M = wezel_calosc(gra, "STATYKA"); can = np.array([gra.mat(q).startswith("MAT_Canopy") for q in gra.siatka("STATYKA")])
    wyn[id(gra), "STATYKA"] = can[M] & gr.przod(V[T].mean(1))
    for n in ("KOKPIT_BAZA", "KOKPIT_DETAL"):
        V, T, M = wezel_calosc(kok, n); nr = bryly(V.astype(np.float32), T.ravel()); lo, hi = zakresy(V, nr); lo, hi, nr = lo[T[:, 0]], hi[T[:, 0]], nr[T[:, 0]]; s = (lo + hi) / 2
        narozniki = (lo[:, 1] > 3.74) & (hi[:, 1] < 3.95) & (np.abs(s[:, 0]) < .45)
        if n == "KOKPIT_BAZA":
            osl = (hi[:, 2] < 2.75) & (hi[:, 1] > 3.4) & (lo[:, 1] > 3.2) & ((hi - lo).max(1) > .12) | narozniki & (hi[:, 2] < 2.85)
            wyl = np.isin(nr, nr[np.array([kok.mat(q) == "MAT_Canopy_liner" for q in kok.siatka(n)])[M]])
            wyn[id(kok), n] = osl | wyl & gr.przod(V[T].mean(1))
        else:
            wyn[id(kok), n] = narozniki & (hi[:, 2] < 2.8) | (lo[:, 1] > 3.225) & (s[:, 2] < 2.74) & (lo[:, 2] > 2.4) & (s[:, 1] > 3.30) & ~((np.abs(s[:, 0]) < .36) & (lo[:, 2] > 2.665))
    return wyn


def usun(p, n, maska):
    od = 0; zostaly = []
    for q in p.siatka(n):
        I = p.ind(q).reshape(-1, 3); m = maska[od:od + len(I)]; od += len(I)
        if m.all(): continue
        if m.any(): p.ustaw(q, p.atr(q), I[~m].ravel())
        zostaly.append(q)
    p.siatka(n)[:] = zostaly; return int(maska.sum())


# materiały pliku GPT → materiały gry
GRA = {"MAT_Canopy_paint": "MAT_Canopy_paint", "MAT_Canopy_edge": "MAT_Canopy_edge", "MAT_Canopy_seal": "MAT_Canopy_seal", "KP_satin": "MAT_Canopy_fastener"}
KOK = {"KP_rail": "KP_rail", "KP_black": "KP_black", "KP_satin": "KP_satin", "MAT_Canopy_edge": "KP_rail", "MAT_Canopy_seal": "KP_rubber"}
WYC = {"MAT_Canopy_edge": "MAT_Gunmetal", "KP_satin": "MAT_Brushed_alloy", "MAT_Canopy_seal": "MAT_Rubber"}
OCZKO = .035        # [m] najdłuższa krawędź trójkąta w kabinie: cienie są w wierzchołkach


def na_zewnatrz(P, I, szklo):
    """Dla każdego trójkąta detalu: czy jego bryła leży po zewnętrznej stronie najbliższej szyby."""
    nr = bryly(P, I); lo, hi = zakresy(P, nr); c = ((lo + hi) / 2)[I[::3]]
    n = np.cross(szklo[:, 1] - szklo[:, 0], szklo[:, 2] - szklo[:, 0]); n /= np.linalg.norm(n, axis=1, keepdims=True); s = szklo.mean(1)
    n *= np.sign((n * (s - [0, 3.5, 3.4])).sum(1))[:, None]          # normalne od środka kabiny
    # gęste próbki szkła: najbliższy środek dużego trójkąta bywa na innej szybie
    k = np.random.default_rng(0).dirichlet((1, 1, 1), 400); G = np.einsum("kj,tjx->tkx", k, szklo); t = cKDTree(G.reshape(-1, 3)).query(c)[1] // len(k)
    return ((c - s[t]) * n[t]).sum(1) > 0


def wstaw(z, gra, kok):
    szklo = np.vstack([z.atr(q)["POSITION"][z.ind(q).reshape(-1, 3)] for q in z.siatka("SZYBA3_SZKLO")]).astype(float); wnetrze = []
    for n in ("SZYBA3_SZKLO", "SZYBA3_RAMY_ZEWN", "SZYBA3_RAMY_WEWN", "SZYBA3_OSLONA", "SZYBA3_DETAL"):
        for q in z.siatka(n):
            A, I, m = z.atr(q), z.ind(q), z.mat(q)
            if n == "SZYBA3_SZKLO": gra.dolacz("SZYBY", m, A, I); continue
            zew = na_zewnatrz(A["POSITION"], I, szklo) if n == "SZYBA3_DETAL" else np.full(len(I) // 3, n == "SZYBA3_RAMY_ZEWN"); T = I.reshape(-1, 3)
            print(n, m, "na zewnątrz", int(zew.sum()), "w kabinie", int((~zew).sum()))
            if zew.any(): gra.dolacz("STATYKA", GRA[m], A, T[zew].ravel())
            if not zew.all(): wnetrze.append((KOK[m], A["POSITION"][T[~zew]].astype(float), np.concatenate([A["NORMAL"], A["TEXCOORD_0"]], 1)[T[~zew]].astype(float)))
    # cienie w zakamarkach, jak w reszcie kokpitu: promienie z całego otoczenia
    tlo = [T for _, T, _ in wnetrze] + [szklo[:0]]
    for p, ws in ((kok, ("KOKPIT_BAZA", "KOKPIT_DETAL")), (gra, ("STATYKA",))):
        for w in ws: V, T, _ = wezel_calosc(p, w); T = V[T]; tlo.append(T[(T[:, :, 2].min(1) < 3.6) & (T[:, :, 1].max(1) > 3.1)])
    pr = Promienie(np.vstack(tlo))
    for m, T, V in wnetrze:
        T, V = zageszcz(T, V, OCZKO); P, N = T.reshape(-1, 3), V[..., :3].reshape(-1, 3); c = .22 + .78 * np.clip(pr.zacienienie(P, N) * 1.08, 0, 1) ** 1.35
        X, I = np.unique(np.c_[P, N, V[..., 3:].reshape(-1, 2), c, c, c, c * 0 + 1].astype(np.float32), axis=0, return_inverse=True); print(m, "trójkątów po zagęszczeniu", len(T))
        kok.dolacz("KOKPIT_DETAL", m, {"POSITION": X[:, :3], "NORMAL": X[:, 3:6], "TEXCOORD_0": X[:, 6:8], "COLOR_0": X[:, 8:]}, I.ravel())
    for w in ("PIV_WYCIER_L", "PIV_WYCIER_P"):
        a, b = z.wezel(w), gra.wezel(w); b.update(translation=a["translation"], extras=a["extras"]); gra.siatka(w).clear()
        for q in z.siatka(w): A = z.atr(q); gra.dolacz(w, WYC[z.mat(q)], A, z.ind(q))


def main(zrodlo, gra, kok):
    z, gra, kok = Plik(zrodlo), Plik(gra), Plik(kok); przed = gra.g["asset"].get("extras", {})
    assert ZNAK not in przed, "szyba jest już wstawiona; przywróć pliki sprzed skryptu"
    for (i, n), m in do_usuniecia(gra, kok).items(): print("usunięte", n, usun(gra if i == id(gra) else kok, n, m))
    wstaw(z, gra, kok); gra.g["asset"]["extras"] = {**przed, ZNAK: True}
    for p in (gra, kok): p.zapisz(); print(p.sciezka, round(os.path.getsize(p.sciezka) / 1e6, 1), "MB")


if __name__ == "__main__":
    main(*sys.argv[1:4])
