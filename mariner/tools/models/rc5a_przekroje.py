"""Przekroje kadłuba (PBM3D_geometria.json -> kadlub.stacje) dla modelu GPT RC5A bez pliku .blend.

Paczka RC5A ma tylko GLB do gry (statyka scalona w jedną siatkę STATYKA), więc nie da się odciąć samego
poszycia METAL jak w przygotuj_do_gry.py. Liczymy te same przekroje z części statyki |x| < 1,3 m (kadłub ma
półszerokość ≤ 1,23 m) dla starego i nowego GLB i do dotychczasowych stacji dodajemy różnicę. Elementy, które
się nie zmieniły (wieżyczki, wnęki, osłony), znoszą się, zostaje zmiana kształtu dna i burt.

Użycie: python -I rc5a_przekroje.py <stary.glb> <nowy.glb> <PBM3D_geometria.json>   (zapis w miejscu)
"""
import json, struct, sys
import numpy as np

CT = {5126: np.float32, 5125: np.uint32, 5123: np.uint16, 5121: np.uint8}
NC = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}


def wczytaj(p):
    d = open(p, "rb").read()
    n = struct.unpack("<I", d[12:16])[0]
    g = json.loads(d[20:20 + n])
    o = 20 + n
    return g, d[o + 8:o + 8 + struct.unpack("<I", d[o:o + 4])[0]]


def akcesor(g, b, i):
    a = g["accessors"][i]
    bv = g["bufferViews"][a["bufferView"]]
    n, dt = NC[a["type"]], np.dtype(CT[a["componentType"]])
    st = bv.get("byteStride", 0) or dt.itemsize * n
    off = bv.get("byteOffset", 0) + a.get("byteOffset", 0)
    raw = np.frombuffer(b, np.uint8, st * (a["count"] - 1) + dt.itemsize * n, off)
    return np.lib.stride_tricks.as_strided(raw, (a["count"], dt.itemsize * n), (st, 1)).copy().view(dt).reshape(a["count"], n)


def statyka(p):
    g, b = wczytaj(p)
    n = next(x for x in g["nodes"] if x.get("name") == "STATYKA")   # węzeł bez przesunięcia: układ modelu
    V = np.vstack([akcesor(g, b, pr["attributes"]["POSITION"]) for pr in g["meshes"][n["mesh"]]["primitives"]])
    V = V[np.abs(V[:, 0]) < 1.3]
    # kopuła radaru APS-15 i maszt anteny nad kabiną (RC5A) nie są kadłubem: bez nich „gora” skakała z 4,1 do 5,5 m
    kopula = (V[:, 2] > 4.3) & (V[:, 2] < 7.5) & (np.abs(V[:, 0]) < 0.95) & (V[:, 1] > 4.15)
    return V[~kopula]


def przekroje(V, zs, poziomy):
    wyn = []
    for z in zs:
        s = V[np.abs(V[:, 2] - z) < 0.25]
        kil = s[:, 1].min()
        sz = []
        for h in poziomy:
            w = s[np.abs(s[:, 1] - (kil + h)) < 0.12]
            sz.append(float(np.abs(w[:, 0]).max()) if len(w) else (sz[-1] if sz else 0.0))
        wyn.append((float(kil), float(s[:, 1].max()), sz))
    return wyn


if __name__ == "__main__":
    stary, nowy, sciezka = sys.argv[1:4]
    geo = json.load(open(sciezka))
    k = geo["kadlub"]
    zs = [s["z"] for s in k["stacje"]]
    a = przekroje(statyka(stary), zs, k["poziomy_nad_kilem"])
    b = przekroje(statyka(nowy), zs, k["poziomy_nad_kilem"])
    for s, (ka, ga, sa), (kb, gb, sb) in zip(k["stacje"], a, b):
        s["kil"] = round(s["kil"] + kb - ka, 3)
        s["gora"] = round(s["gora"] + gb - ga, 3)
        s["polszerokosc"] = [round(max(0.0, v + y - x), 3) for v, x, y in zip(s["polszerokosc"], sa, sb)]
    json.dump(geo, open(sciezka, "w"), ensure_ascii=False, indent=1)
