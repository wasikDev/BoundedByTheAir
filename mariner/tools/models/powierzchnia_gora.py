"""Mapa wysokości górnej powierzchni samolotu (kadłub, skrzydło, gondole, usterzenie) do chodzenia na zewnątrz na kotwicy.

Użycie: python3 powierzchnia_gora.py [PBM3D_gra.glb] [PBM3D_gora.bin]
Rasteryzuje z góry siatki poszycia z GLB gry (bez wnętrza, części złomu, szyb wieżyczek i śmigieł): najwyższe Y w siatce KROK.
Plik: int32 nx, nz; float32 x0, z0, krok; potem uint16[nz][nx] = wysokość w mm nad stępką (0 = nic pod spodem).
Uruchomić ponownie po każdej podmianie modelu, która zmienia bryłę."""
import json, struct, sys, os
import numpy as np

KROK = 0.10
SIATKI = ["STATYKA", "SZYBY", "RIG_WING_SKIN", "PIV_KLAPA_L", "PIV_KLAPA_R", "PIV_LOTKA_L", "PIV_LOTKA_R",
          "PIV_STER_WYS_L", "PIV_STER_WYS_R", "WIEZ_DORSAL_AZ", "SZYBY_WIEZ_DORSAL_AZ", "WIEZ_TAIL_AZ", "SZYBY_WIEZ_TAIL_AZ",
          "WIEZ_BOW_EL", "SZYBY_WIEZ_BOW_EL"]


def wczytaj(plik):
    b = open(plik, "rb").read()
    n = struct.unpack("<I", b[12:16])[0]
    j = json.loads(b[20:20 + n])
    bin0 = 20 + n + 8

    def acc(i):
        a = j["accessors"][i]; v = j["bufferViews"][a["bufferView"]]
        typ = {5126: "<f4", 5125: "<u4", 5123: "<u2", 5121: "u1"}[a["componentType"]]
        k = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}[a["type"]]
        o = bin0 + v.get("byteOffset", 0) + a.get("byteOffset", 0); dt = np.dtype(typ); st = v.get("byteStride", 0)
        if st and st != dt.itemsize * k:
            return np.ndarray((a["count"], k), dt, b, o, (st, dt.itemsize)).copy()
        return np.frombuffer(b, dt, a["count"] * k, o).reshape(-1, k)

    rodzic = {c: i for i, x in enumerate(j["nodes"]) for c in x.get("children", [])}

    def mac(i):
        x = j["nodes"][i]
        m = np.array(x["matrix"]).reshape(4, 4).T if "matrix" in x else np.eye(4)
        if "matrix" not in x:
            q = x.get("rotation", [0, 0, 0, 1]); X, Y, Z, W = q; s = x.get("scale", [1, 1, 1])
            r = np.array([[1 - 2 * (Y * Y + Z * Z), 2 * (X * Y - Z * W), 2 * (X * Z + Y * W)],
                          [2 * (X * Y + Z * W), 1 - 2 * (X * X + Z * Z), 2 * (Y * Z - X * W)],
                          [2 * (X * Z - Y * W), 2 * (Y * Z + X * W), 1 - 2 * (X * X + Y * Y)]])
            m[:3, :3] = r * s; m[:3, 3] = x.get("translation", [0, 0, 0])
        return mac(rodzic[i]) @ m if i in rodzic else m

    out = {}
    for i, x in enumerate(j["nodes"]):
        if "mesh" not in x: continue
        m = np.eye(4) if "skin" in x else mac(i)
        tr = []
        for p in j["meshes"][x["mesh"]]["primitives"]:
            v = acc(p["attributes"]["POSITION"]).astype(float)
            v = v @ m[:3, :3].T + m[:3, 3]
            tr.append(v[acc(p["indices"]).ravel()].reshape(-1, 3, 3))
        out[x["name"]] = np.concatenate(tr)
    return out


def raster(tr, x0, z0, nx, nz):
    h = np.zeros((nz, nx))
    for a, b, c in tr:
        i0 = max(0, int(np.ceil((min(a[0], b[0], c[0]) - x0) / KROK))); i1 = min(nx - 1, int((max(a[0], b[0], c[0]) - x0) / KROK))
        k0 = max(0, int(np.ceil((min(a[2], b[2], c[2]) - z0) / KROK))); k1 = min(nz - 1, int((max(a[2], b[2], c[2]) - z0) / KROK))
        if i1 < i0 or k1 < k0: continue
        d = (b[2] - c[2]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[2] - c[2])
        if abs(d) < 1e-9: continue
        X, Z = np.meshgrid(x0 + KROK * np.arange(i0, i1 + 1), z0 + KROK * np.arange(k0, k1 + 1))
        u = ((b[2] - c[2]) * (X - c[0]) + (c[0] - b[0]) * (Z - c[2])) / d
        w = ((c[2] - a[2]) * (X - c[0]) + (a[0] - c[0]) * (Z - c[2])) / d
        t = 1 - u - w; ok = (u >= -1e-6) & (w >= -1e-6) & (t >= -1e-6)
        y = np.where(ok, u * a[1] + w * b[1] + t * c[1], 0)
        s = h[k0:k1 + 1, i0:i1 + 1]; np.maximum(s, y, out=s)
    return h


if __name__ == "__main__":
    kat = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../game/assets/samolot")
    we = sys.argv[1] if len(sys.argv) > 1 else os.path.join(kat, "PBM3D_gra.glb")
    wy = sys.argv[2] if len(sys.argv) > 2 else os.path.join(kat, "PBM3D_gora.bin")
    s = wczytaj(we)
    x0, z0, nx, nz = -18.2, -0.2, 365, 250
    tr = np.concatenate([s[n] for n in SIATKI if n in s])
    print("brak siatek:", [n for n in SIATKI if n not in s], "trójkąty:", len(tr))
    h = raster(tr, x0, z0, nx, nz)
    with open(wy, "wb") as f:
        f.write(struct.pack("<iifff", nx, nz, x0, z0, KROK)); f.write(np.round(h * 1000).astype("<u2").tobytes())
    print("zapisano", wy, os.path.getsize(wy), "B; pokryte pola:", int((h > 0).sum()), "max", h.max())
