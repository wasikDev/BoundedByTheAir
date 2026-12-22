"""Pedały pilotów w RC5A jako osobne węzły.

W PBM3D_gra.glb od GPT pedały (nakładka 9 × 24 cm + pręt do podestu, razem 4 sztuki) są wtopione w siatkę WNETRZE,
materiał MAT_INT_Aluminium, więc nie mogą się ruszać. Skrypt wycina je do węzłów PIV_PEDAL_<pilot|copilot>_<L|P>
z początkiem w stopie pręta (oś obrotu = X), a w WNETRZE zwija ich trójkąty do punktu. Kształt i położenie bez zmian.
Plik nadpisywany w miejscu; ponowne uruchomienie nic nie robi. Uruchamiać na każdym nowym GLB od GPT.

Użycie: python -I rc5a_pedaly.py <PBM3D_gra.glb>
"""
import json, os, struct, sys
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from rc5a_przekroje import wczytaj, akcesor

MATERIAL = "MAT_INT_Aluminium"
FOTELE = {"pilot": -0.5, "copilot": 0.5}
ROZSTAW = 0.15            # m od osi fotela
Y = (2.50, 2.90)          # od podestu do góry nakładki
Z = (2.55, 2.80)
OS_Y, OS_Z = 2.55, 2.77   # stopa pręta przy podeście


def main(sciezka):
    g, b = wczytaj(sciezka)
    if any(x.get("name", "").startswith("PIV_PEDAL_") for x in g["nodes"]):
        print("pedały już są osobno")
        return
    b = bytearray(b)
    wezel = next(x for x in g["nodes"] if x.get("name") == "WNETRZE")
    assert not any(k in wezel for k in ("translation", "rotation", "scale", "matrix")), "WNETRZE powinno być w układzie modelu"
    p = next(p for p in g["meshes"][wezel["mesh"]]["primitives"] if g["materials"][p["material"]]["name"] == MATERIAL)
    P = akcesor(g, b, p["attributes"]["POSITION"])
    N = akcesor(g, b, p["attributes"]["NORMAL"])
    I = akcesor(g, b, p["indices"]).reshape(-1, 3)
    ia = g["accessors"][p["indices"]]
    ioff = g["bufferViews"][ia["bufferView"]].get("byteOffset", 0) + ia.get("byteOffset", 0)

    def dodaj(dane, cel, **akc):
        b.extend(b"\0" * (-len(b) % 4))
        g["bufferViews"].append({"buffer": 0, "byteOffset": len(b), "byteLength": dane.nbytes, "target": cel})
        b.extend(dane.tobytes())
        g["accessors"].append({"bufferView": len(g["bufferViews"]) - 1, "count": len(dane), **akc})
        return len(g["accessors"]) - 1

    nowe = I.copy()
    for fotel, xc in FOTELE.items():
        for strona, dx in (("L", -ROZSTAW), ("P", ROZSTAW)):
            os_ = np.array([xc + dx, OS_Y, OS_Z], np.float32)
            w = (np.abs(P[:, 0] - os_[0]) < 0.06) & (P[:, 1] > Y[0]) & (P[:, 1] < Y[1]) & (P[:, 2] > Z[0]) & (P[:, 2] < Z[1])
            tr = w[I].all(1)
            assert tr.sum() == 32 and not (w[I].any(1) & ~tr).any(), f"{fotel} {strona}: {int(tr.sum())} trójkątów zamiast 32 — inny model?"
            uzyte, idx = np.unique(I[tr], return_inverse=True)
            V = (P[uzyte] - os_).astype("<f4")
            pos = dodaj(V, 34962, componentType=5126, type="VEC3", min=V.min(0).tolist(), max=V.max(0).tolist())
            nor = dodaj(N[uzyte].astype("<f4"), 34962, componentType=5126, type="VEC3")
            ind = dodaj(idx.reshape(-1).astype("<u2"), 34963, componentType=5123, type="SCALAR")
            nazwa = f"PIV_PEDAL_{fotel}_{strona}"
            g["meshes"].append({"name": nazwa, "primitives": [{"attributes": {"POSITION": pos, "NORMAL": nor}, "indices": ind, "material": p["material"]}]})
            g["nodes"].append({"name": nazwa, "mesh": len(g["meshes"]) - 1, "translation": [float(v) for v in os_]})
            g["scenes"][g.get("scene", 0)]["nodes"].append(len(g["nodes"]) - 1)
            nowe[tr] = nowe[tr][:, :1]
            print(nazwa, V.min(0).round(3), V.max(0).round(3))
    raw = nowe.tobytes()
    b[ioff:ioff + len(raw)] = raw
    b.extend(b"\0" * (-len(b) % 4))
    g["buffers"][0]["byteLength"] = len(b)
    js = json.dumps(g, separators=(",", ":"), ensure_ascii=False).encode()
    js += b" " * (-len(js) % 4)
    with open(sciezka, "wb") as f:
        f.write(struct.pack("<4sII", b"glTF", 2, 28 + len(js) + len(b)))
        f.write(struct.pack("<I4s", len(js), b"JSON") + js + struct.pack("<I4s", len(b), b"BIN\0") + b)


if __name__ == "__main__":
    main(sys.argv[1])
