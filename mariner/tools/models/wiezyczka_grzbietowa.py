"""Wieżyczka grzbietowa Martin 250CH-1 z modelu GPT (WIEZ_DORSAL.glb, 30.12.2026) → assets/stanowiska/WIEZ_DORSAL.glb.

    pip install numpy
    python wiezyczka_grzbietowa.py <WIEZ_DORSAL.glb od GPT> <katalog game/assets>

Kształtu nie zmienia. Robi to, czego gra potrzebuje:
- łączy 43 siatki w 11 według tego, co się razem rusza i jakim shaderem jest rysowane (nazwy węzłów jak w PBM3D_gra.glb,
  więc dziury, pęknięcia szyb, krople i urwania działają jak dotąd),
- odsuwa brzegi tafli o 1,5 mm od siebie (pod ramą), bo Szyby.cs uznaje za jedną taflę wszystko, co się styka,
- farba z zewnątrz ma kolor grzbietu kadłuba, a farby KP_* liczby z kokpitu (w pliku GPT kopuła była jasnoniebieska).
"""
import json
import os
import struct
import sys

import numpy as np

CT = {5121: np.uint8, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
NC = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}
SZKLO = ("MAT_Wieza_glass", "MAT_Pancerz", "MAT_Celownik_szybka")

# węzeł w grze: (węzeł GPT, którego układ przejmuje, rodzic, części GPT)
WEZLY = {
    "GNIAZDO_GRZBIET": ("DORSAL_GNIAZDO", None, ["DORSAL_GNIAZDO"]),                         # nieruchomy kołnierz na dachu
    "WIEZ_DORSAL_AZ": ("WIEZ_DORSAL_AZ", None, ["WIEZ_DORSAL_AZ", "DORSAL_LUKI", "DORSAL_FARTUCH"]),
    "SZYBY_WIEZ_DORSAL_AZ": ("WIEZ_DORSAL_AZ", None, [f"SZYBY_DORSAL_{i:02d}" for i in range(1, 21)]),
    "WIEZ_DORSAL_EL": ("WIEZ_DORSAL_EL", None, ["WIEZ_DORSAL_EL", "WIEZ_DORSAL_REFLEKTOR", "WIEZ_DORSAL_PANCERZ"]),
    "GRZBIET_KOSZ": ("WIEZ_DORSAL_AZ", None, ["DORSAL_RAMIE_L", "DORSAL_RAMIE_P", "KORBA_L", "KORBA_P", "DORSAL_KOSZ", "DORSAL_SKRZYNKI",
                                             "DORSAL_STOPNIE", "DORSAL_OPARCIE", "DORSAL_PEDAL", "DORSAL_HYDRAULIKA"]),
    "GRZBIET_SIEDZISKO": ("DORSAL_SIEDZISKO", "WIEZ_DORSAL_AZ", ["DORSAL_SIEDZISKO"]),
    "GRZBIET_MOST": ("WIEZ_DORSAL_EL", None, ["DORSAL_MOST"]),
    "PIV_WZ_DORSAL_REKOJESCI": ("PIV_WZ_DORSAL_REKOJESCI", "WIEZ_DORSAL_EL", ["PIV_WZ_DORSAL_REKOJESCI", "PRZYCISK_DORSAL_L", "PRZYCISK_DORSAL_P"]),
    "GRZBIET_SPUST_L": ("SPUST_DORSAL_L", "PIV_WZ_DORSAL_REKOJESCI", ["SPUST_DORSAL_L"]),
    "GRZBIET_SPUST_P": ("SPUST_DORSAL_P", "PIV_WZ_DORSAL_REKOJESCI", ["SPUST_DORSAL_P"]),
}


def wczytaj(plik):
    d = open(plik, "rb").read(); n = struct.unpack("<I", d[12:16])[0]
    return json.loads(d[20:20 + n]), d[28 + n:]


def akc(g, b, i):
    a = g["accessors"][i]; v = g["bufferViews"][a["bufferView"]]; assert "byteStride" not in v and "sparse" not in a
    k = NC[a["type"]]
    return np.frombuffer(b, CT[a["componentType"]], a["count"] * k, v.get("byteOffset", 0) + a.get("byteOffset", 0)).reshape(-1, k)


def odsun_brzegi(P, I, o):
    """Brzeg tafli cofnięty o „o” [m] w głąb szkła, prostopadle do krawędzi."""
    u = np.unique(np.round(P, 5), axis=0, return_inverse=True)[1].ravel(); T = u[I]; Q = np.zeros((u.max() + 1, 3)); Q[u] = P
    kr = np.concatenate([T[:, [0, 1, 2]], T[:, [1, 2, 0]], T[:, [2, 0, 1]]])         # krawędź i róg naprzeciw
    _, k, ile = np.unique(np.sort(kr[:, :2], 1), axis=0, return_inverse=True, return_counts=True); kr = kr[ile[k.ravel()] == 1]
    e = Q[kr[:, 1]] - Q[kr[:, 0]]; e /= np.linalg.norm(e, axis=1, keepdims=True); w = Q[kr[:, 2]] - Q[kr[:, 0]]; w -= e * (w * e).sum(1, keepdims=True)
    w /= np.linalg.norm(w, axis=1, keepdims=True); d = np.zeros_like(Q)
    for j in (0, 1): np.add.at(d, kr[:, j], w)
    return P + o * (d / np.maximum(np.linalg.norm(d, axis=1, keepdims=True), 1e-9))[u]


def main(plik, assets):
    g, b = wczytaj(plik); nr = {n["name"]: i for i, n in enumerate(g["nodes"])}
    rodzic = {c: i for i, n in enumerate(g["nodes"]) for c in n.get("children", [])}
    assert not any(k in n for n in g["nodes"] for k in ("rotation", "scale", "matrix"))

    def poz(nazwa):
        i = nr[nazwa]; p = np.zeros(3)
        while i is not None: p += g["nodes"][i].get("translation", [0, 0, 0]); i = rodzic.get(i)
        return p

    uzyte = [c for *_, cz in WEZLY.values() for c in cz]
    assert sorted(uzyte) == sorted(nr), set(uzyte) ^ set(nr)
    farby = {m["name"]: m["pbrMetallicRoughness"] for p in ("kokpit/KOKPIT_1_0.glb", "stanowiska/WIEZ_BOW.glb") for m in wczytaj(f"{assets}/{p}")[0]["materials"]}
    bufor, bv, ac, mats, nrm = bytearray(), [], [], [], {}

    def tab(a, typ, norm=False):
        a = np.ascontiguousarray(a); bufor.extend(b"\0" * (-len(bufor) % 4))
        bv.append({"buffer": 0, "byteOffset": len(bufor), "byteLength": a.nbytes, "target": 34963 if typ == "SCALAR" else 34962}); bufor.extend(a.tobytes())
        r = {"bufferView": len(bv) - 1, "componentType": next(k for k, v in CT.items() if v == a.dtype), "count": len(a), "type": typ}
        if norm: r["normalized"] = True
        if typ == "VEC3": r["min"], r["max"] = a.min(0).tolist(), a.max(0).tolist()
        ac.append(r); return len(ac) - 1

    def material(m):
        n = m["name"]
        if n not in nrm:
            wz = farby.get(n, m["pbrMetallicRoughness"]); nrm[n] = len(mats)
            mats.append({**m, "pbrMetallicRoughness": {k: wz[k] for k in ("baseColorFactor", "metallicFactor", "roughnessFactor") if k in wz}})
        return nrm[n]

    nodes, meshes = [], []
    for nazwa, (uklad, _, czesci) in WEZLY.items():
        zb = {}
        for c in czesci:
            n = g["nodes"][nr[c]]
            for p in g["meshes"][n["mesh"]]["primitives"]:
                a = p["attributes"]; m = g["materials"][p["material"]]
                P, N, U = (akc(g, b, a[k]).astype(float) for k in ("POSITION", "NORMAL", "TEXCOORD_0")); I = akc(g, b, p["indices"]).astype(np.int64)
                if c.startswith("SZYBY"):
                    P = odsun_brzegi(P, I.reshape(-1, 3), .0015)
                K = None if m["name"] in SZKLO else akc(g, b, a["COLOR_0"])[:, :3].astype(float)
                zb.setdefault(m["name"], (m, []))[1].append((P + poz(c) - poz(uklad), N, U, K, I))
        prym = []
        for m, l in zb.values():
            od = np.cumsum([0] + [len(x[0]) for x in l[:-1]]); P = np.concatenate([x[0] for x in l]); I = np.concatenate([x[4] + o for x, o in zip(l, od)])
            at = {"POSITION": tab(P.astype(np.float32), "VEC3"), "NORMAL": tab(np.concatenate([x[1] for x in l]).astype(np.float32), "VEC3"),
                  "TEXCOORD_0": tab(np.concatenate([x[2] for x in l]).astype(np.float32), "VEC2")}
            if l[0][3] is not None:
                k = np.rint(np.clip(np.concatenate([x[3] for x in l]), 0, 1) * 255); at["COLOR_0"] = tab(np.c_[k, np.full(len(k), 255)].astype(np.uint8), "VEC4", True)
            prym.append({"attributes": at, "indices": tab(I.ravel().astype(np.uint32 if len(P) > 65535 else np.uint16), "SCALAR"), "material": material(m)})
        meshes.append({"name": nazwa, "primitives": prym}); nodes.append({"name": nazwa, "mesh": len(meshes) - 1})
    kolej = list(WEZLY); korzenie = []
    for i, (nazwa, (uklad, r, _)) in enumerate(WEZLY.items()):
        if r: nodes[i]["translation"] = np.round(poz(uklad) - poz(r), 6).tolist()
        if r in kolej and r.startswith("PIV_"): nodes[kolej.index(r)].setdefault("children", []).append(i)
        else: korzenie.append(i)                                                    # układ osi AZ albo EL: wiesza je WiezyczkaGrzbietowa.cs
    bufor.extend(b"\0" * (-len(bufor) % 4))
    j = json.dumps({"asset": {"version": "2.0", "generator": "wiezyczka_grzbietowa.py"}, "scene": 0, "scenes": [{"nodes": korzenie}], "nodes": nodes, "meshes": meshes,
                    "materials": mats, "buffers": [{"byteLength": len(bufor)}], "bufferViews": bv, "accessors": ac}, separators=(",", ":")).encode()
    j += b" " * (-len(j) % 4); wyj = f"{assets}/stanowiska/WIEZ_DORSAL.glb"
    with open(wyj, "wb") as f:
        f.write(struct.pack("<4sII", b"glTF", 2, 28 + len(j) + len(bufor)) + struct.pack("<I4s", len(j), b"JSON") + j + struct.pack("<I4s", len(bufor), b"BIN\0") + bufor)
    print(wyj, f"{os.path.getsize(wyj) / 1e6:.2f} MB, trójkątów {sum(ac[p['indices']]['count'] // 3 for m in meshes for p in m['primitives'])}, osie AZ {poz('WIEZ_DORSAL_AZ')}, EL {poz('WIEZ_DORSAL_EL')}")


if __name__ == "__main__":
    main(*sys.argv[1:])
