"""Detale zewnętrzne z RC5D.3 (GPT) na modelu gry: lampy rozpoznawcze, okucia, uchwyty, anteny pomocnicze, zawiasy, włazy.

Bryły gry w paczce RC5D.3 są identyczne z naszymi (sprawdzone 2026-12-27 co do pozycji, normalnych i UV), więc skrypt dokłada
tylko nowe siatki RC5D* do istniejących węzłów. Pomija:
  - światła formacyjne RC5D3_FORM_* (rozmieszczenie bez źródła),
  - właz ogonowy (w paczce przed statecznikiem; AN 01-35EE-1, rys. 39 pokazuje wyjście za nim),
  - zmianę szyby kabiny (szkło pod włazami i tak wycina szyby.gdshader).
Z 15 materiałów zostają 3 (DETAL_Lakier, DETAL_Okucia, DETAL_Porcelana) i 4 klosze RC5D3_ID_*. Spody detali schodziły do 12 mm
pod poszycie i było je widać z kadłuba jako ciemne krążki: podnosimy je do poszycia, a ściany leżące w całości pod nim wypadają.

Użycie: python -I rc5d3_detale.py <GLB gry> <ten sam GLB z paczki RC5D.3>   (PBM3D_gra.glb albo WLAZY.glb; pierwszy plik nadpisywany,
można powtórzyć)
"""
import json, os, struct, sys
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from rc5a_przekroje import wczytaj, akcesor

ATR = ("POSITION", "NORMAL", "COLOR_0")
NOWE = ("DETAL_", "RC5D3_ID_")


def cel_materialu(n):
    if n.startswith("RC5D3_ID_"): return n
    if n.startswith("RC5D3_FORM_") or not n.startswith("RC5D"): return None
    return "DETAL_" + n.split("_")[1]


def bryly(P, I):
    """Numer spójnej bryły dla każdego wierzchołka (wierzchołki w tym samym miejscu są sklejone)."""
    u, inv = np.unique(P.round(4), axis=0, return_inverse=True); inv = inv.ravel()
    T = inv[I].reshape(-1, 3); p = np.arange(len(u))
    while True:
        m = p[T].min(1); q = p.copy()
        for k in range(3): np.minimum.at(q, T[:, k], m)
        q = q[q]
        if (q == p).all(): return p[inv]
        p = q


class Poszycie:
    def __init__(self, tr): self.a, self.b, self.c = tr[:, 0], tr[:, 1], tr[:, 2]

    def y(self, x, z, gora):
        a, b, c = self.a, self.b, self.c
        with np.errstate(all="ignore"):
            d = (b[:, 2] - c[:, 2]) * (a[:, 0] - c[:, 0]) + (c[:, 0] - b[:, 0]) * (a[:, 2] - c[:, 2])
            u = ((b[:, 2] - c[:, 2]) * (x - c[:, 0]) + (c[:, 0] - b[:, 0]) * (z - c[:, 2])) / d
            v = ((c[:, 2] - a[:, 2]) * (x - c[:, 0]) + (a[:, 0] - c[:, 0]) * (z - c[:, 2])) / d
            k = (u >= -1e-6) & (v >= -1e-6) & (u + v <= 1 + 1e-6)
        y = u[k] * a[k, 1] + v[k] * b[k, 1] + (1 - u[k] - v[k]) * c[k, 1]
        return (y.max() if gora else y.min()) if len(y) else None


def dopasuj_do_poszycia(P, I, sk):
    """Grzbiet i dno kadłuba: nic nie wystaje do środka."""
    nr = bryly(P, I); pod = np.zeros(len(P), bool)
    for r in np.unique(nr):
        w = np.flatnonzero(nr == r); s = (P[w].min(0) + P[w].max(0)) / 2
        if abs(s[0]) > 0.9 or s[2] < 7.5: continue          # przód: kabina i kopuła radaru, nie samo poszycie
        gora = s[1] > 3
        for i in w:
            y = sk.y(P[i, 0], P[i, 2], gora)
            if y is None: continue
            g = (y - P[i, 1]) if gora else (P[i, 1] - y)
            if 0 < g < 0.03: pod[i] = True; P[i, 1] = y + (0.0005 if gora else -0.0005)
    T = I.reshape(-1, 3)
    return T[~pod[T].all(1)].ravel(), int(pod.sum())


def main(cel, zrodlo):
    g, b = wczytaj(cel); z, zb = wczytaj(zrodlo); b = bytearray(b)
    # powtórne uruchomienie: poprzednie detale wypadają
    for m in g["meshes"]:
        m["primitives"] = [q for q in m["primitives"] if not g["materials"][q["material"]]["name"].startswith(NOWE)]
    st = next((n for n in g["nodes"] if n.get("name") == "STATYKA"), None); sk = None
    if st:
        H = [q for q in g["meshes"][st["mesh"]]["primitives"] if g["materials"][q["material"]]["name"] == "MAT_Hull"]
        tr = np.vstack([akcesor(g, b, q["attributes"]["POSITION"])[akcesor(g, b, q["indices"]).ravel()].reshape(-1, 3, 3) for q in H])
        sk = Poszycie(tr[(np.abs(tr[:, :, 0]).min(1) < 1.1) & (tr[:, :, 2].max(1) > 7)])

    def tab(a, typ, ct, target):
        while len(b) % 4: b.append(0)
        d = a.tobytes(); g["bufferViews"].append({"buffer": 0, "byteOffset": len(b), "byteLength": len(d), "target": target}); b.extend(d)
        x = {"bufferView": len(g["bufferViews"]) - 1, "componentType": ct, "count": len(a), "type": typ}
        if typ == "VEC3": x.update(min=a.min(0).tolist(), max=a.max(0).tolist())
        g["accessors"].append(x); return len(g["accessors"]) - 1

    def material(nazwa, wzor):
        for i, m in enumerate(g["materials"]):
            if m["name"] == nazwa: return i
        g["materials"].append({**json.loads(json.dumps(wzor)), "name": nazwa}); return len(g["materials"]) - 1

    cele = {n["name"]: n for n in g["nodes"] if "mesh" in n}; razem = 0
    for n in z["nodes"]:
        if "mesh" not in n: continue
        grupy = {}
        for q in z["meshes"][n["mesh"]]["primitives"]:
            m = z["materials"][q["material"]]
            if k := cel_materialu(m["name"]): grupy.setdefault(k, (m, []))[1].append(q)
        if not grupy: continue
        do = cele[n["name"]]
        assert all(do.get(k) == n.get(k) for k in ("translation", "rotation", "scale", "matrix")), n["name"]
        for nazwa, (m, qs) in sorted(grupy.items()):
            A = {k: np.vstack([akcesor(z, zb, q["attributes"][k]) for q in qs]).astype("<f4") for k in ATR}
            I, od = [], 0
            for q in qs: I.append(akcesor(z, zb, q["indices"]).ravel().astype("<u4") + od); od += z["accessors"][q["attributes"]["POSITION"]]["count"]
            I = np.concatenate(I); P = A["POSITION"]
            if n["name"] == "STATYKA":
                nr = bryly(P, I); srodki = {r: (P[nr == r].min(0) + P[nr == r].max(0)) / 2 for r in np.unique(nr)}
                ogon = {r for r, s in srodki.items() if abs(s[0]) < 0.45 and 4.4 < s[1] < 5.1 and 19.25 < s[2] < 20.2}
                T = I.reshape(-1, 3); ile = len(T); I = T[~np.isin(nr[T[:, 0]], list(ogon))].ravel()
                I, pod = dopasuj_do_poszycia(P, I, sk)
                print(f"  {nazwa}: właz ogonowy {len(ogon)} brył, wierzchołków pod poszyciem {pod}, trójkątów {ile} → {len(I) // 3}")
            uz, I = np.unique(I, return_inverse=True); I = I.ravel().astype("<u4")
            g["meshes"][do["mesh"]]["primitives"].append({"material": material(nazwa, m), "indices": tab(I, "SCALAR", 5125, 34963),
                "attributes": {k: tab(a[uz], "VEC3", 5126, 34962) for k, a in A.items()}})
            razem += len(I) // 3

    # sprzątanie: tablice i widoki po poprzednim uruchomieniu
    def przenumeruj(lista, uzyte):
        kol = sorted(uzyte); return [lista[i] for i in kol], {s: n for n, s in enumerate(kol)}
    P = [q for m in g["meshes"] for q in m["primitives"]]; assert not any("targets" in q for q in P) and not g.get("animations")
    skory = [s for s in g.get("skins", []) if "inverseBindMatrices" in s]
    g["accessors"], mp = przenumeruj(g["accessors"], {i for q in P for i in [*q["attributes"].values(), *([q["indices"]] if "indices" in q else [])]} | {s["inverseBindMatrices"] for s in skory})
    for q in P:
        if "indices" in q: q["indices"] = mp[q["indices"]]
        q["attributes"] = {k: mp[i] for k, i in q["attributes"].items()}
    for s in skory: s["inverseBindMatrices"] = mp[s["inverseBindMatrices"]]
    widoki = g["accessors"] + g.get("images", [])
    g["bufferViews"], mp = przenumeruj(g["bufferViews"], {x["bufferView"] for x in widoki})
    for x in widoki: x["bufferView"] = mp[x["bufferView"]]
    nb = bytearray()
    for v in g["bufferViews"]:
        while len(nb) % 4: nb.append(0)
        o = v.get("byteOffset", 0); v["byteOffset"] = len(nb); nb.extend(b[o:o + v["byteLength"]])
    while len(nb) % 4: nb.append(0)
    g["buffers"] = [{"byteLength": len(nb)}]
    js = json.dumps(g, separators=(",", ":"), ensure_ascii=False).encode(); js += b" " * (-len(js) % 4)
    with open(cel, "wb") as f:
        f.write(struct.pack("<III", 0x46546C67, 2, 28 + len(js) + len(nb)) + struct.pack("<II", len(js), 0x4E4F534A) + js + struct.pack("<II", len(nb), 0x004E4942) + nb)
    print(f"{cel}: {os.path.getsize(cel) / 1e6:.1f} MB, detale {razem} trójkątów")


if __name__ == "__main__":
    main(*sys.argv[1:3])
