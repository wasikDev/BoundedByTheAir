"""Stanowisko nawigatora z modelu GPT RC6B (26.12.2026), przygotowane do gry.

GPT wziął nasze STATION_NAV z nawigator_v2.py i dołożył 14 zespołów detalu (NAV6_01…14); węzły PIV_*, tarcze i napisy są nasze, bez zmian.

Zmienione wobec modelu GPT:
 1. bez mapy NAV6_01 (zmyślone wyspy): zasłaniała arkusz gry z trasą i pozycją (MapaNawigatora.NaStole),
 2. bez przyborów leżących na arkuszu i na kartce z wiatrem; reszta przyborów i dziennik zostają,
 3. dziennik lotu bez wpisów ręcznych (godziny, kursy i wiatr z innej misji),
 4. nic nie świeci bez prądu: materiały bez emisji (lampy zapala gra),
 5. detal nieruchomy scalony według materiału w STATION_NAV_DETAL, wierzchołki wystające za poszycie cofnięte.

Użycie: python nawigator_gpt.py <PBM3D_RC6B_Nawigator.glb> <katalog game/assets>
"""
import io
import os
import sys

import numpy as np
from PIL import Image

from kokpit_1_0 import Glb, Pisarz, zwin
from mechanik_gpt import kawalki, obraz_jpg, poza_burta, zbierz

BEZ = "NAV6_01_Chart"
# to, co gra kładzie na blacie (x, z): arkusz i kartka z wiatrem, patrz MapaNawigatora.NaStole
ARKUSZ, KARTKA = ((-.975, 5.285), (-.625, 5.915)), ((-.855, 5.848), (-.665, 5.988))


def poszycie(z):
    st = next(n for n in z.g["nodes"] if n.get("name") == "STATYKA"); H = []
    for q in z.g["meshes"][st["mesh"]]["primitives"]:
        T = z.akc(q["attributes"]["POSITION"]).astype(float)[z.akc(q["indices"]).reshape(-1, 3).astype(int)] + np.array(st.get("translation", [0, 0, 0]))
        if z.g["materials"][q["material"]]["name"] == "MAT_Hull": H.append(T[(T[:, :, 2].max(1) > 5.0) & (T[:, :, 2].min(1) < 6.2) & (T[:, :, 0].min(1) < -.5)])
    return np.concatenate(H)


def zespoly(lo, hi, luz=.0015):
    """Numer przyboru dla każdego kawałka: kawałki o stykających się pudełkach to jeden przybór."""
    e = np.arange(len(lo)); styk = ((lo[:, None] - luz <= hi[None]) & (hi[:, None] + luz >= lo[None])).all(2)
    while True:
        n = np.where(styk, e[None], len(e)).min(1)
        if (n == e).all(): return e
        e = n


def zakryte(lo, hi, p):
    """Jaka część rzutu z góry leży na prostokącie p."""
    b = [max(0, min(hi[k], p[1][i]) - max(lo[k], p[0][i])) for i, k in enumerate((0, 2))]; return b[0] * b[1] / max((hi[0] - lo[0]) * (hi[2] - lo[2]), 1e-9)


def bez_wpisow(im):
    """Puste wiersze dziennika kopiowane na zapisane; nagłówek i uwagi zamalowane czystym papierem."""
    s = im.width / 960; k = lambda *a: tuple(round(v * s) for v in a)   # współrzędne w obrazie 960 × 1360
    im.paste(im.crop(k(40, 650, 920, 962)), k(40, 336))
    for x, w in ((152, 156), (508, 146), (828, 116)): im.paste(im.crop(k(330, 1244, 330 + w, 1286)), k(x, 180))
    im.paste(im.crop(k(120, 1246, 820, 1290)).resize(k(700, 62)), k(120, 1168)); return im


def stanowisko(zrodlo, assets):
    z = Glb(zrodlo); G = z.g; wez = G["nodes"]; w = Pisarz()
    obrazy = []
    for i, o in enumerate(G["images"]):
        d = z.obraz(i)
        if o["name"] == "NAV6_Log": d = obraz_jpg(bez_wpisow(Image.open(io.BytesIO(d)).convert("RGB")))
        obrazy.append({"name": o["name"], "mimeType": o["mimeType"], "bufferView": w.bajty(d)})
    mats = [{k: v for k, v in m.items() if not k.startswith("emissive")} for m in G["materials"]]; nr = {m["name"]: i for i, m in enumerate(mats)}
    akc = {}

    def prymityw(p):   # siatki spoza detalu bez zmian
        def a(i, cel):
            if i not in akc:
                x = G["accessors"][i]; akc[i] = w.tab(z.akc(i), x["type"], cel, x.get("normalized", False))
            return akc[i]
        return {"attributes": {k: a(i, 34962) for k, i in p["attributes"].items()}, "indices": a(p["indices"], 34963), "material": p["material"]}

    detal = lambda n: n.startswith("NAV6_") and n not in ("NAV6_08_Drawer", "NAV6_09_Cabinet")   # szuflada i drzwiczki ruszają się z PIV
    wyn = []
    for i in G["scenes"][0]["nodes"]: zbierz(z, i, np.eye(4), lambda n: detal(n) and n != BEZ, wyn)
    H = poszycie(Glb(f"{assets}/samolot/PBM3D_gra.glb")); gr = {}
    przybory = []; na = [i for i, x in enumerate(wyn) if x[0] == "NAV6_02_Plotting_tools"]; k = {i: kawalki(wyn[i][2], wyn[i][3]) for i in na}
    lo, hi = (np.concatenate([k[i][j] for i in na]) for j in (1, 2)); e = zespoly(lo, hi); won = np.zeros(len(e), bool)
    for q in np.unique(e):
        m = e == q; a, b = lo[m].min(0), hi[m].max(0); u = zakryte(a, b, ARKUSZ), zakryte(a, b, KARTKA)
        won[m] = u[0] > .25 or u[1] > .02; przybory.append((won[m][0], np.round(a, 2).tolist(), np.round(b, 2).tolist()))
    print("przybory zdjęte ze stołu:", sum(x[0] for x in przybory), "z", len(przybory)); pocz = 0
    for i, (wezel, mat, P, I, o) in enumerate(wyn):
        if i in k: q = ~won[pocz:pocz + len(k[i][1])]; pocz += len(q); I = I[q[k[i][0]]]
        if not len(I): continue
        P, I, o = zwin(P, I, o); s = poza_burta(P, H); m = s > -.004
        if m.any(): print(f"pod poszycie: {wezel} {mat} {m.sum()} wierzchołków, najdalej {s.max() * 1000:+.0f} mm"); P = P.copy(); P[m, 0] -= np.sign(P[m, 0]) * np.minimum(s[m] + .004, .06)
        gr.setdefault(mat, []).append((P, I, o))

    def scal(czesci, mat):
        P = np.concatenate([c[0] for c in czesci]).astype(np.float32); b = np.cumsum([0] + [len(c[0]) for c in czesci]); I = np.concatenate([c[1] + j for c, j in zip(czesci, b)]).astype(np.uint32).ravel()
        A = {"POSITION": w.tab(P, "VEC3"), "NORMAL": w.tab(np.concatenate([c[2]["N"] for c in czesci]), "VEC3")}
        if all("UV" in c[2] for c in czesci): A["TEXCOORD_0"] = w.tab(np.concatenate([c[2]["UV"] for c in czesci]), "VEC2")
        return {"attributes": A, "indices": w.tab(I if len(P) > 65535 else I.astype(np.uint16), "SCALAR", 34963), "material": nr[mat]}

    meshes = [{"name": "STATION_NAV_DETAL", "primitives": [scal(c, m) for m, c in sorted(gr.items())]}]; nodes = []

    def kopia(i):
        n = wez[i]
        if detal(n["name"]): return None
        e = {x: n[x] for x in ("name", "translation", "rotation", "scale", "matrix") if x in n}
        if "mesh" in n: meshes.append({"name": n["name"], "primitives": [prymityw(p) for p in G["meshes"][n["mesh"]]["primitives"]]}); e["mesh"] = len(meshes) - 1
        j = len(nodes); nodes.append(e); d = [q for q in map(kopia, n.get("children", [])) if q is not None]
        if n["name"] == "STATION_NAV": nodes.append({"name": "STATION_NAV_DETAL", "mesh": 0}); d.append(len(nodes) - 1)
        if d: e["children"] = d
        return j

    korzen = [q for q in map(kopia, G["scenes"][0]["nodes"]) if q is not None]
    f = f"{assets}/stanowiska/STATION_NAV.glb"
    w.zapisz({"asset": {"version": "2.0", "generator": "nawigator_gpt.py (GPT RC6B)"}, "scene": 0, "scenes": [{"nodes": korzen}], "nodes": nodes, "meshes": meshes, "materials": mats, "images": obrazy, "samplers": G.get("samplers"), "textures": G["textures"]}, f)
    pr = [p for m in meshes for p in m["primitives"]]
    print(f, f"{os.path.getsize(f) / 1e6:.1f} MB, powierzchni {len(pr)}, trójkątów {sum(w.ac[p['indices']]['count'] // 3 for p in pr)}, węzłów {len(nodes)}")


if __name__ == "__main__":
    stanowisko(sys.argv[1], sys.argv[2])
