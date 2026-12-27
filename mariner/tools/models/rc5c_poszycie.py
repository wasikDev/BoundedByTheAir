"""Wykończenie poszycia z RC5C (GPT) na modelu gry: mapy PBR i napisy eksploatacyjne, bez ruszania brył.

Paczka RC5C powstała z RC5A sprzed kokpitu 1.0 i poprawek kopuły radaru, a jej bryły zewnętrzne są identyczne z naszymi
(sprawdzone 2026-12-25: pozycje, normalne i UV 257 siatek). Podmiana całego GLB cofnęłaby więc nasze zmiany i nic nie dała.
Skrypt przenosi tylko to, co nowe na zewnątrz:
  - 7 zestawów map (kadłub, góra i spód skrzydła, osłony, pływaki, usterzenie, śmigła) razem z metalicznością przetarć,
  - siatki napisów RC5C_Stencil (węzeł STATYKA) i ich atlas; atlas zmniejszony do 1024 px.
Kabina i wolanty z RC5C są pomijane (gra ma własny kokpit 1.0). Nieużywane obrazy wypadają z pliku.

RC5E (GPT, 2026-12-27) weszło tym samym skryptem z pliku PBM3D_RC5E_FULL.glb: bryły i UV dalej identyczne, osobne mapy góry i spodu
statecznika poziomego. Po podmianie map przebudować PBM-y na bojach (flota/pbm_boja.py) i sprawdzić nazwy tekstur w FlotaWizual.cs.

Użycie: python -I rc5c_poszycie.py <PBM3D_gra.glb> <GLB z paczki RC5C/RC5E>   (pierwszy plik nadpisywany; można powtórzyć)
"""
import io, json, os, struct, sys
import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from rc5a_przekroje import wczytaj, akcesor

NAPISY = "RC5C_Stencil"
MATERIALY = ("MAT_Hull", "MAT_Upper", "MAT_Lower", "MAT_Cowl", "MAT_RC5A_Float", "MAT_Usterzenie_Fin", "MAT_Usterzenie_Top",
             "MAT_Usterzenie_Lower", "MAT_Prop")


def sloty(m):
    p = m.get("pbrMetallicRoughness", {})
    return [t for t in (p.get("baseColorTexture"), p.get("metallicRoughnessTexture"), m.get("normalTexture"),
                        m.get("occlusionTexture"), m.get("emissiveTexture")) if t]


def main(cel, zrodlo):
    g, b = wczytaj(cel); z, zb = wczytaj(zrodlo); b = bytearray(b)

    def widok(dane, **k):
        while len(b) % 4: b.append(0)
        g["bufferViews"].append({"buffer": 0, "byteOffset": len(b), "byteLength": len(dane), **k}); b.extend(dane)
        return len(g["bufferViews"]) - 1

    def bajty(d, buf, i):
        v = d["bufferViews"][d["images"][i]["bufferView"]]; o = v.get("byteOffset", 0)
        return bytes(buf[o:o + v["byteLength"]])

    tekstury = {}

    def przenies(t):
        """Tekstura z RC5C → numer w modelu gry (ten sam obraz tylko raz)."""
        i = z["textures"][t]["source"]
        if i not in tekstury:
            im = z["images"][i]; dane = bajty(z, zb, i); nazwa, mime = im["name"], im["mimeType"]
            if "Stencils" in nazwa:
                nazwa = "PBM_RC5C_Napisy"; f = io.BytesIO()
                Image.open(io.BytesIO(dane)).resize((1024, 1024), Image.LANCZOS).save(f, "PNG", optimize=True); dane = f.getvalue()
            g["images"].append({"name": nazwa, "mimeType": mime, "bufferView": widok(dane)})
            nowa = {"source": len(g["images"]) - 1}
            if "sampler" in g["textures"][0]: nowa["sampler"] = g["textures"][0]["sampler"]
            g["textures"].append(nowa); tekstury[i] = len(g["textures"]) - 1
        return tekstury[i]

    def material(m):
        m = json.loads(json.dumps(m))
        for s in sloty(m): s["index"] = przenies(s["index"])
        return m

    zm = {m["name"]: m for m in z["materials"]}; gm = {m["name"]: i for i, m in enumerate(g["materials"])}
    for n in MATERIALY: g["materials"][gm[n]] = material(zm[n])

    # napisy: siatki z STATYKA, w tym samym układzie modelu
    st, zst = (next(n for n in d["nodes"] if n.get("name") == "STATYKA") for d in (g, z))
    assert not {"matrix", "translation", "rotation", "scale"} & (st.keys() | zst.keys())
    if NAPISY in gm: g["materials"][gm[NAPISY]] = material(zm[NAPISY]); nr = gm[NAPISY]
    else: g["materials"].append(material(zm[NAPISY])); nr = len(g["materials"]) - 1
    prym = [q for q in g["meshes"][st["mesh"]]["primitives"] if q["material"] != nr]
    czesci = [q for q in z["meshes"][zst["mesh"]]["primitives"] if z["materials"][q["material"]]["name"] == NAPISY]
    atr = {k: np.vstack([akcesor(z, zb, q["attributes"][k]) for q in czesci]).astype("<f4") for k in ("POSITION", "NORMAL", "TEXCOORD_0")}
    od, I = 0, []
    for q in czesci: I.append(akcesor(z, zb, q["indices"]).ravel().astype("<u4") + od); od += z["accessors"][q["attributes"]["POSITION"]]["count"]
    I = np.concatenate(I)

    def tab(a, typ, ct, cel_):
        d = {"bufferView": widok(a.tobytes(), target=cel_), "componentType": ct, "count": len(a), "type": typ}
        if typ == "VEC3": d.update(min=a.min(0).tolist(), max=a.max(0).tolist())
        g["accessors"].append(d); return len(g["accessors"]) - 1

    prym.append({"material": nr, "indices": tab(I, "SCALAR", 5125, 34963),
                 "attributes": {k: tab(a, f"VEC{a.shape[1]}", 5126, 34962) for k, a in atr.items()}})
    g["meshes"][st["mesh"]]["primitives"] = prym

    # sprzątanie: tylko używane tekstury, obrazy, tablice i widoki
    def przenumeruj(lista, uzyte):
        kol = sorted(uzyte); return [lista[i] for i in kol], {s: n for n, s in enumerate(kol)}
    wszystkie = [s for m in g["materials"] for s in sloty(m)]
    g["textures"], mp = przenumeruj(g["textures"], {s["index"] for s in wszystkie})
    for s in wszystkie: s["index"] = mp[s["index"]]
    g["images"], mp = przenumeruj(g["images"], {t["source"] for t in g["textures"]})
    for t in g["textures"]: t["source"] = mp[t["source"]]
    P = [q for m in g["meshes"] for q in m["primitives"]]; assert not any("targets" in q for q in P) and not g.get("animations")
    skory = [s for s in g.get("skins", []) if "inverseBindMatrices" in s]
    uz = {i for q in P for i in [*q["attributes"].values(), q["indices"]]} | {s["inverseBindMatrices"] for s in skory}
    g["accessors"], mp = przenumeruj(g["accessors"], uz)
    for q in P: q["indices"] = mp[q["indices"]]; q["attributes"] = {k: mp[i] for k, i in q["attributes"].items()}
    for s in skory: s["inverseBindMatrices"] = mp[s["inverseBindMatrices"]]
    assert not any("sparse" in a for a in g["accessors"])
    g["bufferViews"], mp = przenumeruj(g["bufferViews"], {x["bufferView"] for x in g["accessors"] + g["images"]})
    for x in g["accessors"] + g["images"]: x["bufferView"] = mp[x["bufferView"]]
    nb = bytearray()
    for v in g["bufferViews"]:
        while len(nb) % 4: nb.append(0)
        o = v.get("byteOffset", 0); v["byteOffset"] = len(nb); nb.extend(b[o:o + v["byteLength"]])
    while len(nb) % 4: nb.append(0)
    g["buffers"] = [{"byteLength": len(nb)}]
    js = json.dumps(g, separators=(",", ":"), ensure_ascii=False).encode(); js += b" " * (-len(js) % 4)
    with open(cel, "wb") as f:
        f.write(struct.pack("<III", 0x46546C67, 2, 28 + len(js) + len(nb)) + struct.pack("<II", len(js), 0x4E4F534A) + js + struct.pack("<II", len(nb), 0x004E4942) + nb)
    print(f"{cel}: {os.path.getsize(cel) / 1e6:.1f} MB, obrazów {len(g['images'])}, napisy {len(I) // 3} trójkątów")


if __name__ == "__main__":
    main(*sys.argv[1:3])
