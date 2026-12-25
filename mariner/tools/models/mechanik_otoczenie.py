"""Otoczenie stanowiska mechanika z modelu GPT RC6A: drzwiczki pod tablicami, wręgi, przewody, mata, gaśnica i fotel. Tablice, zegary i napisy zostają nasze.

Wybór usera 2026-12-25: „Otoczenie GPT, nasze tablice”.

Wejście:  moduł załogi GPT (Podglad/moduly/Zaloga.glb z PBM3D_RC6A_Godot.zip) i katalog game/assets.
Wyjście:  stanowiska/OTOCZENIE_MECHANIKA.glb (nowy, z konstrukcją nad stanowiskiem, zastępuje KONSTRUKCJA_MECHANIK.glb),
          stanowiska/STATION_FE.glb bez starego fotela i gładkich płyt pod tablicami, samolot/PBM3D_gra.glb bez zastępczej gaśnicy.
Po ponownym zrobieniu STATION_FE.glb (mechanik_v2.py) uruchomić ten skrypt jeszcze raz. Na gotowych plikach powtórka nic nie zmienia.

Co nie wchodzi z modelu GPT:
 1. wszystko, co leży na czterech tablicach (tarcze, tabliczki, listwy, ramki, dźwignie),
 2. lampa z kloszem przy burcie (w grze świeci nasza LAMPA_FE) i skrzynka przy burcie w miejscu gaśnicy mechanika (GASNICA_2),
 3. świecenie: rurki pod daszkami i tabliczki świeciły bez prądu.
Farby mają nazwy KP_* bez tekstur: gra podstawia materiały z KOKPIT_1_0.glb (te same mapy i rzut UV), więc nic się nie powtarza w pamięci.
Rodzina, której w kokpicie nie ma, zostaje z liczbami z modelu GPT.

Użycie: python mechanik_otoczenie.py <Zaloga.glb> <katalog game/assets>
"""
import io
import json
import os
import struct
import sys

import numpy as np
from PIL import Image

from kokpit_1_0 import Glb, Pisarz, czesci_spojne, macierz, uv_farby, zwin

# tablice: środek, obrót wokół Y (stopnie), szerokość, wysokość (układ samolotu); przyrządy, elektryczna, kwadrant, paliwo
TABLICE = [((.132, 3.35, 6.86), -30, .240, .675), ((.421, 3.32, 6.951), -9, .298, .675), ((.691, 3.24, 6.935), 8, .216, .464), ((.91, 3.13, 6.845), 32, .208, .412)]
FOTEL = ((.20, 2.20, 6.20), (.84, 3.20, 6.80))
LAMPA_GPT = ((.74, 3.38, 6.42), (1.00, 3.62, 6.70))
SKRZYNKA_BURTA = ((1.02, 2.40, 6.12), (1.17, 2.92, 6.47))   # „junction box” i jej przewód: tu wisi GASNICA_2
# materiały GPT → rodziny kokpitu 1.0 (te same liczby i mapy)
RODZINY = {
    "CAB_10_steel": "KP_steel", "CAB_10_gun": "KP_gun", "CAB_10_bakelite": "KP_bakelite", "CAB_10_brass": "KP_brass", "CAB_10_ivory": "KP_ivory", "CAB_10_belt": "KP_belt",
    "MAT_FE_V13_door": "KP_rail", "MAT_FE_V13_skin": "KP_liner", "MAT_FE_V13_edge": "KP_ox", "MAT_FE_V13_fastener": "KP_alloy", "MAT_FE_V16_green": "KP_rail",
    "MAT_FE_V16_steel": "KP_satin", "MAT_FE_Seat_baresteel": "KP_satin", "MAT_FE_Seat_canvas": "KP_seat", "MAT_FE_Seat_canvas_seam": "KP_fibre",
    "MAT_FE_Seat_leather": "KP_grip", "MAT_FE_Seat_steelpaint": "KP_rail", "MAT_FE_Seat_welt": "KP_rubber",
}
WLASNE = {"FEO_guma": ([.050, .053, .048, 1], 0, .80), "FEO_rurka": ([.60, .58, .52, 1], 0, .35)}   # guma maty i zgaszone rurki świetlówek
DETAL = {"KP_rivet", "KP_alloy", "KP_hose", "KP_brass", "KP_steel", "KP_fibre", "KP_ivory", "FEO_NAPISY", "FEO_rurka"}   # nity, przewody, śruby, tabliczki: bez cienia
BEZ = {"MAT_FE_V13_label"}   # puste białe tabliczki


def rodzina(n):
    if n == "rubber": return "FEO_guma"
    if n == "CAB_10_lamp": return "FEO_rurka"
    if n == "RC6A_Labels": return "FEO_NAPISY"
    if n.startswith("PBM • "): return "KP_" + n[6:]
    return RODZINY.get(n)


def kawalki(P, I):
    """(numer kawałka dla trójkąta, dolny i górny róg pudełka kawałka dla trójkąta)."""
    _, k = np.unique(czesci_spojne(P, I), return_inverse=True); k = k.ravel(); T = P[I]
    lo = np.full((k.max() + 1, 3), 1e9); hi = -lo
    np.minimum.at(lo, k, T.min(1)); np.maximum.at(hi, k, T.max(1))
    return k, lo, hi


def w_pudle(lo, hi, p): return (lo >= np.array(p[0])).all(1) & (hi <= np.array(p[1])).all(1)


def stare_otoczenie(lo, hi):
    """Fotel i płyty pod tablicami (bez tablicy paliwa, która sięga najniżej)."""
    c = (lo + hi) / 2
    return w_pudle(lo, hi, FOTEL) | ((hi[:, 1] < 3.012) & (hi[:, 1] - lo[:, 1] < .9) & (c[:, 2] > 6.74) & (lo[:, 0] > -.1) & ~((c[:, 0] > .79) & (lo[:, 1] > 2.915) & (c[:, 2] < 6.93)))


def na_tablicy(P, I, k, ile):
    """Kawałki leżące na licu którejś tablicy. Daszki nad tablicami zostają."""
    zle = np.zeros(ile, bool); T = P[I].reshape(-1, 3); kk = np.repeat(k, 3)
    for c, kat, w, h in TABLICE:
        a = np.radians(kat + 180); R = np.array([[np.cos(a), 0, np.sin(a)], [0, 1, 0], [-np.sin(a), 0, np.cos(a)]])
        L = (T - np.array(c)) @ R; lo = np.full((ile, 3), 1e9); hi = -lo
        np.minimum.at(lo, kk, L); np.maximum.at(hi, kk, L); s = (lo + hi) / 2
        zle |= (np.abs(s[:, 0]) < w / 2 + .008) & (np.abs(s[:, 1]) < h / 2 - .003) & (lo[:, 2] > -.07) & (hi[:, 2] < .08) & (hi[:, 1] - lo[:, 1] < h + .02)
    return zle


def zbierz(z, i, M, wez, wyn):
    n = z.g["nodes"][i]; M = M @ macierz(n)
    if "mesh" in n and wez(n["name"]):
        for p in z.g["meshes"][n["mesh"]]["primitives"]:
            A = p["attributes"]; P = z.akc(A["POSITION"]).astype(float) @ M[:3, :3].T + M[:3, 3]; N = z.akc(A["NORMAL"]).astype(float) @ np.linalg.inv(M[:3, :3])
            N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9); o = {"N": N.astype(np.float32)}
            if "TEXCOORD_0" in A: o["UV"] = z.akc(A["TEXCOORD_0"]).astype(np.float32)
            if "COLOR_0" in A:
                C = z.akc(A["COLOR_0"]); C = C / 255. if C.dtype == np.uint8 else C.astype(float)
                o["C"] = np.c_[np.rint(np.clip(C[:, :3], 0, 1) * 255), np.full(len(C), 255)].astype(np.uint8)
            wyn.append((n["name"], z.g["materials"][p["material"]]["name"], P, z.akc(p["indices"]).reshape(-1, 3).astype(np.int64), o))
    for d in n.get("children", []): zbierz(z, d, M, wez, wyn)


def poza_burta(P, H):
    """O ile wierzchołki wystają w bok za poszycie (H = trójkąty kadłuba); ujemne = pod poszyciem."""
    a, b, c = H[:, 0], H[:, 1], H[:, 2]; w = np.full(len(P), -9.)
    det = (b[:, 1] - a[:, 1]) * (c[:, 2] - a[:, 2]) - (b[:, 2] - a[:, 2]) * (c[:, 1] - a[:, 1]); ok = np.abs(det) > 1e-12; a, b, c, det = a[ok], b[ok], c[ok], det[ok]
    for i in np.where(np.abs(P[:, 0]) > .6)[0]:
        _, y, z = P[i]; s = np.sign(P[i, 0])
        u = ((y - a[:, 1]) * (c[:, 2] - a[:, 2]) - (z - a[:, 2]) * (c[:, 1] - a[:, 1])) / det; v = ((b[:, 1] - a[:, 1]) * (z - a[:, 2]) - (b[:, 2] - a[:, 2]) * (y - a[:, 1])) / det
        m = (u >= -1e-6) & (v >= -1e-6) & (u + v <= 1 + 1e-6)
        if m.any(): w[i] = abs(P[i, 0]) - ((a[m, 0] + u[m] * (b[m, 0] - a[m, 0]) + v[m] * (c[m, 0] - a[m, 0])) * s).max()
    return w


def poszycie(z):
    st = next(n for n in z.g["nodes"] if n.get("name") == "STATYKA"); H = []
    for q in z.g["meshes"][st["mesh"]]["primitives"]:
        T = z.akc(q["attributes"]["POSITION"]).astype(float)[z.akc(q["indices"]).reshape(-1, 3).astype(int)] + np.array(st.get("translation", [0, 0, 0]))
        if z.g["materials"][q["material"]]["name"] == "MAT_Hull": H.append(T[(T[:, :, 2].max(1) > 5.9) & (T[:, :, 2].min(1) < 7.3) & (np.abs(T[:, :, 0]).max(1) > .5)])
    return np.concatenate(H)


def otoczenie(zrodlo, assets):
    z = Glb(zrodlo); wyn = []; grupy = {}; liczby = {}
    for i in z.g["scenes"][0]["nodes"]:
        if z.g["nodes"][i]["name"] in ("MOD_STATION_FE", "MOD_KONSTRUKCJA_MECHANIK"):
            zbierz(z, i, np.eye(4), lambda n: "STATIC" in n or n in ("FE6_Fixed", "STATION_FE_KONSTRUKCJA"), wyn)
    H = poszycie(Glb(f"{assets}/samolot/PBM3D_gra.glb"))
    for wezel, mat, P, I, o in wyn:
        k, lo, hi = kawalki(P, I)
        if wezel == "FE6_Fixed": zostaje = ~(na_tablicy(P, I, k, len(lo)) | w_pudle(lo, hi, LAMPA_GPT) | w_pudle(lo, hi, SKRZYNKA_BURTA))
        elif "KONSTRUKCJA" in wezel: zostaje = np.ones(len(lo), bool)
        else: zostaje = stare_otoczenie(lo, hi)
        if mat in BEZ or not zostaje.any(): continue
        kp = rodzina(mat)
        if "KONSTRUKCJA" in wezel: kp = {"flange": "KP_flange", "skin": "KP_liner", "web": "KP_rail"}[mat.rsplit("_", 1)[1]]
        if kp is None: print("bez rodziny:", wezel, mat, zostaje.sum()); continue
        q = next(m for m in z.g["materials"] if m["name"] == mat)["pbrMetallicRoughness"]
        liczby.setdefault(kp, {x: q[x] for x in ("baseColorFactor", "metallicFactor", "roughnessFactor") if x in q})
        P, I, o = zwin(P, I[zostaje[k]], o); w = poza_burta(P, H)
        if w.max() > -.008:
            s = w > -.008; print(f"pod poszycie: {kp} {s.sum()} wierzchołków, najdalej {w.max() * 1000:+.0f} mm"); P = P.copy(); P[s, 0] -= np.sign(P[s, 0]) * np.minimum(w[s] + .008, .06)
        o.setdefault("C", np.full((len(P), 4), 255, np.uint8))
        if kp != "FEO_NAPISY" and not (kp in ("KP_belt", "KP_seat")): o["UV"] = uv_farby(P)
        grupy.setdefault(kp, []).append((P, I, o))
    w = Pisarz(); mats = []; prym = {"BAZA": [], "DETAL": []}; im = []
    for kp in sorted(grupy):
        P = np.concatenate([g[0] for g in grupy[kp]]).astype(np.float32); baza = np.cumsum([0] + [len(g[0]) for g in grupy[kp]])
        I = np.concatenate([g[1] + b for g, b in zip(grupy[kp], baza)]).astype(np.uint32).ravel(); m = {"name": kp, "doubleSided": True, "pbrMetallicRoughness": dict(liczby[kp])}   # kolor zastępczy, gdy rodziny nie ma w kokpicie
        if kp in WLASNE: c, me, r = WLASNE[kp]; m["pbrMetallicRoughness"] = {"baseColorFactor": c, "metallicFactor": me, "roughnessFactor": r}
        if kp == "FEO_NAPISY":
            i = next(j for j, x in enumerate(z.g["images"]) if x["name"] == "RC6A_Plates"); b = io.BytesIO(); Image.open(io.BytesIO(z.obraz(i))).convert("RGB").resize((1024, 1024), Image.LANCZOS).save(b, "JPEG", quality=90)
            im = [{"name": "FEO_NAPISY", "mimeType": "image/jpeg", "bufferView": w.bajty(b.getvalue())}]; m["pbrMetallicRoughness"] = {"baseColorTexture": {"index": 0}, "metallicFactor": .05, "roughnessFactor": .6}
        A = {"POSITION": w.tab(P, "VEC3"), "NORMAL": w.tab(np.concatenate([g[2]["N"] for g in grupy[kp]]), "VEC3"), "TEXCOORD_0": w.tab(np.concatenate([g[2]["UV"] for g in grupy[kp]]), "VEC2"),
             "COLOR_0": w.tab(np.concatenate([g[2]["C"] for g in grupy[kp]]), "VEC4", norm=True)}
        prym["DETAL" if kp in DETAL else "BAZA"].append({"attributes": A, "indices": w.tab(I if len(P) > 65535 else I.astype(np.uint16), "SCALAR", 34963), "material": len(mats)}); mats.append(m)
        print(f"  {kp:14s} {len(I) // 3:6d} tr")
    f = f"{assets}/stanowiska/OTOCZENIE_MECHANIKA.glb"
    w.zapisz({"asset": {"version": "2.0", "generator": "mechanik_otoczenie.py (GPT RC6A)"}, "scene": 0, "scenes": [{"nodes": [0, 1]}], "nodes": [{"name": f"OTOCZENIE_MECHANIKA_{k}", "mesh": i} for i, k in enumerate(prym)],
              "meshes": [{"name": f"OTOCZENIE_MECHANIKA_{k}", "primitives": v} for k, v in prym.items()], "materials": mats, "images": im, "samplers": [{"magFilter": 9729, "minFilter": 9987}], "textures": [{"source": 0, "sampler": 0}]}, f)
    print(f, f"{os.path.getsize(f) / 1e6:.1f} MB, powierzchni {len(mats)}, trójkątów {sum(w.ac[p['indices']]['count'] // 3 for v in prym.values() for p in v)}")


def przepisz(z, plik, zmien):
    """Zapis GLB z podmienionymi indeksami; zmien(nazwa węzła, materiał, P, I) → maska trójkątów, które zostają, albo None."""
    w = Pisarz(); g = json.loads(json.dumps(z.g)); stare = {}; ile = 0
    def kopia(i):
        if i not in stare:
            a = z.g["accessors"][i]; stare[i] = w.tab(z.akc(i), a["type"], norm=a.get("normalized", False))
        return stare[i]
    nazwy = {n["mesh"]: (n["name"], macierz(n)) for n in z.g["nodes"] if "mesh" in n}
    for j, s in enumerate(g["meshes"]):
        nowe = []
        for p in s["primitives"]:
            P = z.akc(p["attributes"]["POSITION"]).astype(float); I = z.akc(p["indices"]).reshape(-1, 3); m = zmien(nazwy[j][0], P + nazwy[j][1][:3, 3], I.astype(np.int64))
            if m is None or m.all(): p["attributes"] = {k: kopia(v) for k, v in p["attributes"].items()}; p["indices"] = w.tab(I.ravel(), "SCALAR", 34963)
            else:
                ile += (~m).sum()
                if not m.any(): continue
                uz, idx = np.unique(I[m], return_inverse=True)
                p["attributes"] = {k: w.tab(z.akc(v)[uz], z.g["accessors"][v]["type"], norm=z.g["accessors"][v].get("normalized", False)) for k, v in p["attributes"].items()}
                p["indices"] = w.tab(idx.ravel().astype(np.uint16 if len(uz) < 65536 else np.uint32), "SCALAR", 34963)
            nowe.append(p)
        s["primitives"] = nowe
    # siatka, z której zniknęło wszystko, wypada razem z odwołaniem w węźle
    mapa = {}; siatki = []
    for j, s in enumerate(g["meshes"]):
        if s["primitives"]: mapa[j] = len(siatki); siatki.append(s)
    for n in g["nodes"]:
        if "mesh" in n:
            if n["mesh"] in mapa: n["mesh"] = mapa[n["mesh"]]
            else: del n["mesh"]
    g["meshes"] = siatki
    for a, x in zip(g.get("images", []), z.g.get("images", [])): a["bufferView"] = w.bajty(z.obraz(z.g["images"].index(x)))
    if ile: w.zapisz(g, plik)
    print(plik, f"usunięto {ile} trójkątów, {os.path.getsize(plik) / 1e6:.1f} MB")


def bez_starego(assets):
    def zmien(nazwa, P, I):
        if "STATIC" not in nazwa: return None
        k, lo, hi = kawalki(P, I); return ~stare_otoczenie(lo, hi)[k]
    f = f"{assets}/stanowiska/STATION_FE.glb"; przepisz(Glb(f), f, zmien)


def bez_zastepczej_gasnicy(assets):
    """Trójkąty zerowane w miejscu: reszta pliku zostaje bajt w bajt."""
    f = f"{assets}/samolot/PBM3D_gra.glb"; z = Glb(f); d = bytearray(open(f, "rb").read()); pocz = len(d) - len(z.b); ile = 0
    for n in z.g["nodes"]:
        if n.get("name") != "WNETRZE": continue
        for p in z.g["meshes"][n["mesh"]]["primitives"]:
            if z.g["materials"][p["material"]]["name"] != "MAT_INT_Gasnica": continue
            I = z.akc(p["indices"]).reshape(-1, 3).copy(); T = z.akc(p["attributes"]["POSITION"])[I.astype(int)].mean(1)
            m = (T[:, 0] > .4) & (T[:, 0] < .8) & (T[:, 1] > 2.2) & (T[:, 2] > 6.7) & (T[:, 2] < 7.1) & (I[:, 0] != I[:, 1]); ile += m.sum(); I[m] = 0
            a = z.g["accessors"][p["indices"]]; o = pocz + z.g["bufferViews"][a["bufferView"]].get("byteOffset", 0) + a.get("byteOffset", 0); b = I.tobytes(); d[o:o + len(b)] = b
    if ile: open(f, "wb").write(d)
    print(f, "zastępcza gaśnica, trójkątów:", ile)


if __name__ == "__main__":
    otoczenie(sys.argv[1], sys.argv[2]); bez_starego(sys.argv[2]); bez_zastepczej_gasnicy(sys.argv[2])
