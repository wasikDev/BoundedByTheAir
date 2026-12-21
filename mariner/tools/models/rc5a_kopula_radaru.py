"""Kopuła radaru AN/APS-15 w RC5A (GPT) wchodziła do kabiny pilotów.

W PBM3D_gra.glb od GPT kopuła radaru nad kabiną (STATYKA, materiał „PBM3C | Blue Gray”, z 4,4–7,4 m) jest zamkniętą
bryłą: postument z płaskim dnem schodzi do y 3,62 m, a dach kadłuba jest tam na ok. 4,1 m. Dolne 0,5 m kopuły
stało więc w kabinie za fotelami pilotów jako ciemna bańka (zgłoszenie usera 2026-12-21). To samo dotyczy podstawy
masztu anteny tuż za kopułą (y 3,97 m).

Skrypt podnosi każdy wierzchołek tych części, który leży pod poszyciem, na poszycie + 2 cm (dach liczony z siatki
MAT_Hull w tym samym miejscu x, z). Z zewnątrz nic się nie zmienia (dół postumentu i tak był pod poszyciem),
w kabinie znika. Liczba wierzchołków i trójkątów bez zmian, plik nadpisywany w miejscu.

Użycie: python -I rc5a_kopula_radaru.py <PBM3D_gra.glb>
"""
import json, os, struct, sys
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from rc5a_przekroje import wczytaj, akcesor

OBSZAR_Z = (4.3, 7.3)     # od tylnej krawędzi oszklenia kabiny do masztu anteny za kopułą
OBSZAR_X = 0.95
ZAPAS = 0.02              # m nad poszyciem


def dach(H, x, z):
    """Najwyższy punkt poszycia kadłuba w pobliżu (x, z)."""
    s = H[(np.abs(H[:, 0] - x) < 0.10) & (np.abs(H[:, 2] - z) < 0.15) & (H[:, 1] > 3.0)]
    return float(s[:, 1].max()) if len(s) else None


def main(sciezka):
    d = bytearray(open(sciezka, "rb").read())
    g, b = wczytaj(sciezka)
    n = 20 + struct.unpack("<I", d[12:16])[0] + 8          # początek bloku BIN
    wezel = next(x for x in g["nodes"] if x.get("name") == "STATYKA")
    prims = g["meshes"][wezel["mesh"]]["primitives"]
    nazwa = lambda p: g["materials"][p["material"]]["name"] if "material" in p else ""
    H = np.vstack([akcesor(g, b, p["attributes"]["POSITION"]) for p in prims if nazwa(p) == "MAT_Hull"])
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
        for i in np.nonzero(w)[0]:
            h = dach(H, V[i, 0], V[i, 2])
            if h is not None and V[i, 1] < h + ZAPAS and h - V[i, 1] < 0.8:
                V[i, 1] = h + ZAPAS
                zm += 1
        if not zm:
            continue
        # tylko części, które sterczą ponad dach (kopuła, maszt) — nie ruszamy żeber i wnętrza pod poszyciem
        if V[w, 1].max() < 4.15:
            continue
        off = n + bv.get("byteOffset", 0) + a.get("byteOffset", 0)
        d[off:off + V.nbytes] = V.tobytes()
        a["min"] = [float(v) for v in V.min(0)]
        a["max"] = [float(v) for v in V.max(0)]
        print(f"prymityw {k} ({nazwa(p)}): podniesiono {zm} wierzchołków")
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
