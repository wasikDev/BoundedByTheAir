"""Wieżyczka dziobowa z modelu GPT (PBM3D_WIEZ_BOW.glb, 28.12.2026) → assets/stanowiska/WIEZ_BOW.glb.

    pip install bpy==5.3.* Hershey-Fonts numpy scipy pillow embreex trimesh
    python wiezyczka_dziobowa.py <PBM3D_WIEZ_BOW.glb od GPT> <katalog game/assets>

Kształtu nie zmienia. Robi to, czego gra potrzebuje:
- zacienienie zakamarków i przetarte krawędzie w kolorach wierzchołków (jak radio_v3.py i wiezyczki_plyty.py),
- farby KP_* z liczbami z kokpitu, bez osadzonych map Paint / Tooth / Gloss (gra bierze je z KOKPIT_1_0, SamolotWizual.WiezyczkaDziobowa),
- skala ciśnieniomierza z wiezyczki_plyty.py, żeby wszystkie trzy wieżyczki miały tę samą tarczę,
- szkło ciśnieniomierza w osobnym węźle WIEZ_BOW_SZKLO (WIEZ_BOW_EL rysuje kryjący shader płatowca).
Węzły i ich położenia zostają jak w pliku GPT: docs/KOKPIT_GRA.md, „Wieżyczka dziobowa”.
"""
import io
import os
import sys

import numpy as np
from PIL import Image

_arg = sys.argv[1:]; sys.argv = sys.argv[:1]
import radio_v3 as R  # noqa: E402
import wiezyczki_plyty as W  # noqa: E402
from kokpit_1_0 import Glb, Pisarz, macierz, zwin  # noqa: E402

BEZ_CIENIA = ("MAT_Wieza_glass", "MAT_Pancerz", "MAT_Celownik_szybka", "Szklo_CISN", "WZ_lampka")   # szkło: shader szyb czyta kolor wierzchołków jako numer tafli
PROMIEN_TARCZY = .024       # tarcza w tym modelu [m]; rysunek dopasowany do jej brzegu


def tarcza():
    """obraz tarczy 0–1500 psi: ten sam rysunek co zegar w wiezyczki_plyty.py, bez wypalonych cieni"""
    W.zegar(W.rama(0, 0, 0)); W.A.TAR.uloz(); u0, v0, u1, v1, *_ = W.A.TAR.uv["T"]; im = W.A.TAR.im.convert("RGB"); w, h = im.size
    return im.crop([round(x) for x in (u0 * w, (1 - v1) * h, u1 * w, (1 - v0) * h)]).resize((512, 512), Image.LANCZOS)


def main(plik, assets):
    z = Glb(plik); g = z.g; w = Pisarz(); mats, nr, im, meshes, nodes = [], {}, [], [], []
    kok = {m["name"]: m["pbrMetallicRoughness"] for m in Glb(f"{assets}/kokpit/KOKPIT_1_0.glb").g["materials"]}
    czesci = []                                  # (węzeł, macierz, [(materiał, P, I, {N, UV})])
    for n in g["nodes"]:
        pp = []
        for p in g["meshes"][n["mesh"]]["primitives"] if "mesh" in n else []:
            a = p["attributes"]; pp.append((g["materials"][p["material"]]["name"], z.akc(a["POSITION"]).astype(float), z.akc(p["indices"]).reshape(-1, 3).astype(int),
                                            {"N": z.akc(a["NORMAL"]).astype(float), "UV": z.akc(a["TEXCOORD_0"]).astype(float)}))
        czesci.append((n, macierz(n), pp))
    swiat = lambda M, P: P @ M[:3, :3].T + M[:3, 3]
    km = Glb(f"{assets}/stanowiska/KM_M2.glb")
    zaslony = [swiat(M, P)[I] for _, M, pp in czesci for m, P, I, _ in pp if m not in BEZ_CIENIA and m != "WZ_NAPISY"]
    zaslony += [km.akc(p["attributes"]["POSITION"]).astype(float)[km.akc(p["indices"]).reshape(-1, 3).astype(int)] for n in km.g["nodes"] if n["name"] == "KM_WIEZA" for p in km.g["meshes"][n["mesh"]]["primitives"]]
    pr = R.Promienie(np.concatenate(zaslony))

    def tekstura(nz, dane, mime):
        im.append({"name": nz, "mimeType": mime, "bufferView": w.bajty(dane)}); return {"index": len(im) - 1}

    def material(m):
        if m in nr: return nr[m]
        q0 = next(x for x in g["materials"] if x["name"] == m) if m != "WZ_TARCZA" else {}; p0 = q0.get("pbrMetallicRoughness", {})
        wz = kok.get(m, p0); d = {"name": m, "pbrMetallicRoughness": {k: wz[k] for k in ("baseColorFactor", "metallicFactor", "roughnessFactor") if k in wz}}
        if m == "WZ_TARCZA":
            b = io.BytesIO(); tarcza().save(b, "JPEG", quality=93, subsampling=0)
            d["pbrMetallicRoughness"] = {"baseColorTexture": tekstura(m, b.getvalue(), "image/jpeg"), "metallicFactor": 0, "roughnessFactor": .5}
        if m == "WZ_NAPISY":
            i = g["textures"][p0["baseColorTexture"]["index"]]["source"]; d["pbrMetallicRoughness"]["baseColorTexture"] = tekstura(m, z.obraz(i), g["images"][i]["mimeType"])
        for k in ("alphaMode", "doubleSided"):
            if k in q0: d[k] = q0[k]
        nr[m] = len(mats); mats.append(d); return nr[m]

    def siatka(nz, M, pp):
        wy = []
        for m, P, I, o in pp:
            if nz == "DIAL_WZ_BOW_CISN":
                m = "WZ_TARCZA"; s = P[:, :2] / PROMIEN_TARCZY; o["UV"] = np.c_[.5 + s[:, 0] / 2, .5 - s[:, 1] / 2]; assert np.abs(s).max() < 1.02
            if m not in BEZ_CIENIA and m not in ("WZ_NAPISY", "WZ_TARCZA"): P, I, o = R.zageszcz(P, I, o, .045)
            at = {"POSITION": P.astype(np.float32), "NORMAL": o["N"].astype(np.float32), "TEXCOORD_0": o["UV"].astype(np.float32)}
            if m not in BEZ_CIENIA:
                Q, N = swiat(M, P), o["N"] @ M[:3, :3].T
                c = .30 + .70 * np.clip(pr.zacienienie(Q, N, 48, .10) * 1.06, 0, 1) ** 1.3
                if m.startswith("KP_") or m == "MAT_Wieza_paint": c *= .80 + .20 * R.krawedzie(P, I, o["N"])
                at["COLOR_0"] = np.c_[np.repeat(np.rint(np.clip(c, 0, 1) * 255)[:, None], 3, 1), np.full(len(P), 255)].astype(np.uint8)
            P, I, at = zwin(at.pop("POSITION"), I, at); I = I.astype(np.uint32).ravel()
            a = {"POSITION": w.tab(P, "VEC3"), **{k: w.tab(v, {"NORMAL": "VEC3", "TEXCOORD_0": "VEC2", "COLOR_0": "VEC4"}[k], norm=k == "COLOR_0") for k, v in at.items()}}
            wy.append({"attributes": a, "indices": w.tab(I if len(P) > 65535 else I.astype(np.uint16), "SCALAR", 34963), "material": material(m)})
        meshes.append({"name": nz, "primitives": wy}); return len(meshes) - 1

    for n, M, pp in czesci:
        szkla = [p for p in pp if p[0] == "Szklo_CISN"]; q = {k: v for k, v in n.items() if k != "mesh"}
        if pp: q["mesh"] = siatka(n["name"], M, [p for p in pp if p[0] != "Szklo_CISN"])
        nodes.append(q)
        if szkla: nodes.append({"name": "WIEZ_BOW_SZKLO", "mesh": siatka("WIEZ_BOW_SZKLO", M, szkla)})
    wyj = f"{assets}/stanowiska/WIEZ_BOW.glb"
    w.zapisz({"asset": {"version": "2.0", "generator": "wiezyczka_dziobowa.py"}, "scene": 0, "scenes": [{"nodes": list(range(len(nodes)))}], "nodes": nodes, "meshes": meshes, "materials": mats, "images": im,
              "samplers": [{"magFilter": 9729, "minFilter": 9987}], "textures": [{"source": i, "sampler": 0} for i in range(len(im))]}, wyj)
    print(wyj, f"{os.path.getsize(wyj) / 1e6:.2f} MB, trójkątów {sum(w.ac[p['indices']]['count'] // 3 for m in meshes for p in m['primitives'])}")


if __name__ == "__main__":
    main(*_arg)
