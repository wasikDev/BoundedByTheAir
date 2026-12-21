"""Kopuła radaru AN/APS-15 w RC5A (GPT) wchodziła do kabiny pilotów.

W PBM3D_gra.glb od GPT kopuła radaru nad kabiną (STATYKA, materiał „PBM3C | Blue Gray”, z 4,4–7,4 m) jest zamkniętą
bryłą: postument z płaskim dnem schodzi do y 3,62 m, a dach kadłuba jest tam na ok. 4,1 m. Dolne 0,5 m kopuły
stało więc w kabinie za fotelami pilotów jako ciemna bańka (zgłoszenie usera 2026-12-21). To samo dotyczy podstawy
masztu anteny tuż za kopułą (y 3,97 m).

Skrypt podnosi każdy wierzchołek tych części, który leży pod poszyciem, na poszycie + 2 cm (dach = przecięcie pionu
z trójkątami MAT_Hull), a trójkąty dna (wszystkie wierzchołki na dachu) zwija do punktu. Z zewnątrz nic się nie zmienia
(dół postumentu i tak był pod poszyciem), w kabinie znika. Liczba wierzchołków bez zmian, plik nadpisywany w miejscu;
można go uruchomić ponownie na już poprawionym pliku.

Użycie: python -I rc5a_kopula_radaru.py <PBM3D_gra.glb>
"""
import json, os, struct, sys
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from rc5a_przekroje import wczytaj, akcesor

OBSZAR_Z = (4.3, 7.5)     # od tylnej krawędzi oszklenia kabiny do masztu anteny za kopułą (kopuła do z 7,46)
OBSZAR_X = 0.95
ZAPAS = 0.02              # m nad poszyciem


def dach(T, x, z):
    """Wysokość poszycia kadłuba nad punktem (x, z): najwyższe przecięcie pionu z trójkątami MAT_Hull.
    (2026-12-21: wcześniej najwyższy wierzchołek w promieniu 10 cm — siatka ma duże trójkąty, więc dla części
    wierzchołków nie było sąsiada albo był niżej na krzywiźnie i dno kopuły zostało 12 cm pod dachem.)"""
    A, B, C = T
    v0, v1 = B[:, [0, 2]] - A[:, [0, 2]], C[:, [0, 2]] - A[:, [0, 2]]
    p = np.array([x, z]) - A[:, [0, 2]]
    den = v0[:, 0] * v1[:, 1] - v0[:, 1] * v1[:, 0]
    ok = np.abs(den) > 1e-12
    den = np.where(ok, den, 1)
    u = (p[:, 0] * v1[:, 1] - p[:, 1] * v1[:, 0]) / den
    v = (v0[:, 0] * p[:, 1] - v0[:, 1] * p[:, 0]) / den
    m = ok & (u >= -1e-6) & (v >= -1e-6) & (u + v <= 1 + 1e-6)
    if not m.any():
        return None
    y = A[m, 1] + u[m] * (B[m, 1] - A[m, 1]) + v[m] * (C[m, 1] - A[m, 1])
    y = y[y > 3.0]
    return float(y.max()) if len(y) else None


def main(sciezka):
    d = bytearray(open(sciezka, "rb").read())
    g, b = wczytaj(sciezka)
    n = 20 + struct.unpack("<I", d[12:16])[0] + 8          # początek bloku BIN
    wezel = next(x for x in g["nodes"] if x.get("name") == "STATYKA")
    prims = g["meshes"][wezel["mesh"]]["primitives"]
    nazwa = lambda p: g["materials"][p["material"]]["name"] if "material" in p else ""
    tr = []
    for p in prims:
        if nazwa(p) != "MAT_Hull":
            continue
        V = akcesor(g, b, p["attributes"]["POSITION"])
        I = akcesor(g, b, p["indices"]).reshape(-1, 3)
        tr.append((V[I[:, 0]], V[I[:, 1]], V[I[:, 2]]))
    T = tuple(np.vstack([t[i] for t in tr]) for i in range(3))
    sr = (T[0] + T[1] + T[2]) / 3   # tylko trójkąty nad kabiną (szybciej)
    m = (sr[:, 2] > OBSZAR_Z[0] - 1) & (sr[:, 2] < OBSZAR_Z[1] + 1) & (np.abs(sr[:, 0]) < 1.4) & (sr[:, 1] > 3.0)
    T = tuple(t[m] for t in T)
    razem = 0
    for k, p in enumerate(prims):
        if nazwa(p) in ("MAT_Hull", "MAT_Canopy_paint") or nazwa(p).startswith("MAT_Canopy"):
            continue
        a = g["accessors"][p["attributes"]["POSITION"]]
        bv = g["bufferViews"][a["bufferView"]]
        if bv.get("byteStride", 12) != 12 or a["componentType"] != 5126:
            continue
        V = akcesor(g, b, p["attributes"]["POSITION"]).astype(np.float32)
        w = (V[:, 2] > OBSZAR_Z[0]) & (V[:, 2] < OBSZAR_Z[1]) & (np.abs(V[:, 0]) < OBSZAR_X) & (V[:, 1] > 3.3)
        zm = 0
        na_dachu = np.zeros(len(V), bool)
        for i in np.nonzero(w)[0]:
            h = dach(T, V[i, 0], V[i, 2])
            if h is None or h - V[i, 1] >= 0.8:
                continue
            if V[i, 1] < h + ZAPAS:
                V[i, 1] = h + ZAPAS
                zm += 1
            na_dachu[i] = V[i, 1] <= h + 0.10   # na dachu albo tuż nad nim (wcześniejsze przybliżenie dachu)
        # tylko części, które sterczą ponad dach (kopuła, maszt) — nie ruszamy żeber i wnętrza pod poszyciem
        if not na_dachu.any() or V[w, 1].max() < 4.15:
            continue
        off = n + bv.get("byteOffset", 0) + a.get("byteOffset", 0)
        d[off:off + V.nbytes] = V.tobytes()
        a["min"] = [float(v) for v in V.min(0)]
        a["max"] = [float(v) for v in V.max(0)]
        # dno postumentu: trójkąty, których wszystkie wierzchołki leżą na dachu. Płaski trójkąt między nimi to cięciwa pod
        # wypukłym dachem — z kabiny był widać jako czarny sufit nad pokładem lotniczym. Zwijamy je do punktu.
        ia = g["accessors"][p["indices"]]
        ibv = g["bufferViews"][ia["bufferView"]]
        I = akcesor(g, b, p["indices"]).reshape(-1, 3)
        P = V[I]
        ny = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0])
        ny = ny[:, 1] / (np.linalg.norm(ny, axis=1) + 1e-12)
        dno = na_dachu[I].all(1) & (ny < -0.5)   # tylko ściany skierowane w dół (dno), nie blachy leżące na dachu
        if dno.any():
            I = I.copy()
            I[dno] = I[dno][:, :1]
            ioff = n + ibv.get("byteOffset", 0) + ia.get("byteOffset", 0)
            raw = I.astype(I.dtype).tobytes()
            d[ioff:ioff + len(raw)] = raw
        print(f"prymityw {k} ({nazwa(p)}): podniesiono {zm} wierzchołków, usunięto {int(dno.sum())} trójkątów dna")
        razem += zm
    js = json.dumps(g, separators=(",", ":")).encode()
    js += b" " * ((4 - len(js) % 4) % 4)
    stary = struct.unpack("<I", d[12:16])[0]
    d = d[:12] + struct.pack("<I", len(js)) + b"JSON" + js + d[20 + stary:]
    d[8:12] = struct.pack("<I", len(d))
    open(sciezka, "wb").write(bytes(d))
    print("razem", razem)


if __name__ == "__main__":
    main(sys.argv[1])
