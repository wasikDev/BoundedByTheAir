# Dopisuje do PBM3D_geometria.json półszerokość wnętrza powyżej 4,2 m (tunel ogonowy wznosi się do 5,4 m).
# Tabela z m05_23_wnetrze.py kończy się na 4,2, więc nad pomostem gra nie znała sufitu: stojący przy wieżyczce
# ogonowej wystawał przez grzbiet kadłuba. Szerokość z poszycia MAT_Hull w PBM3D_gra.glb, minus 3 cm (jak niżej).
# Uruchom: python -I polszer_ogon.py [katalog assets/samolot]; ponowne uruchomienie daje ten sam wynik.
import json, struct, sys
from pathlib import Path
import numpy as np

KAT = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).resolve().parents[2] / "game/assets/samolot"
H_STARE, H_MAX, S_OD, POSZYCIE = 4.2, 5.6, 16.0, 0.03

b = (KAT / "PBM3D_gra.glb").read_bytes()
n = struct.unpack("<I", b[12:16])[0]
j, dane = json.loads(b[20:20 + n]), b[28 + n:]


def akcesor(i):
    a = j["accessors"][i]
    v = j["bufferViews"][a["bufferView"]]
    d = np.dtype({5121: "u1", 5123: "<u2", 5125: "<u4", 5126: "<f4"}[a["componentType"]])
    c = {"SCALAR": 1, "VEC3": 3}[a["type"]]
    return np.ndarray((a["count"], c), d, dane, v.get("byteOffset", 0) + a.get("byteOffset", 0), (v.get("byteStride") or c * d.itemsize, d.itemsize))


w = next(x for x in j["nodes"] if x.get("name") == "STATYKA")
assert not {"matrix", "translation", "rotation", "scale"} & w.keys(), "STATYKA ma przekształcenie"
T = np.concatenate([akcesor(p["attributes"]["POSITION"]).astype(float)[akcesor(p["indices"]).ravel().astype(int).reshape(-1, 3)]
                    for p in j["meshes"][w["mesh"]]["primitives"] if j["materials"][p["material"]]["name"] == "MAT_Hull"])


def pol_szer(s, h):
    """Najdalszy punkt poszycia na prostej (s, h) w poprzek kadłuba; 0 = nad grzbietem."""
    a, c, x = T[:, :, 2] - s, T[:, :, 1] - h, T[:, :, 0]
    D = (c[:, 1] - c[:, 0]) * (a[:, 2] - a[:, 0]) - (c[:, 2] - c[:, 0]) * (a[:, 1] - a[:, 0])
    ok = abs(D) > 1e-10
    D = np.where(ok, D, 1)
    u = (-c[:, 0] * (a[:, 2] - a[:, 0]) + (c[:, 2] - c[:, 0]) * a[:, 0]) / D
    v = (-(c[:, 1] - c[:, 0]) * a[:, 0] + c[:, 0] * (a[:, 1] - a[:, 0])) / D
    k = ok & (u >= -1e-6) & (v >= -1e-6) & (u + v <= 1 + 1e-6)
    return max(0.0, abs(x[:, 0] + u * (x[:, 1] - x[:, 0]) + v * (x[:, 2] - x[:, 0]))[k].max() - POSZYCIE) if k.any() else 0.0


plik = KAT / "PBM3D_geometria.json"
geo = json.loads(plik.read_text(encoding="utf-8"))
p = geo["wnetrze"]["polszer"]
ile = p["h"].index(H_STARE) + 1
nowe = [round(float(h), 2) for h in np.arange(H_STARE + 0.2, H_MAX + 0.01, 0.2)]
p["h"] = p["h"][:ile] + nowe
p["w"] = [w_[:ile] + [round(float(pol_szer(s + 0.003, h + 0.003)), 3) if s >= S_OD else 0.0 for h in nowe] for s, w_ in zip(p["s"], p["w"])]
plik.write_text(json.dumps(geo, ensure_ascii=False, indent=1), encoding="utf-8")
