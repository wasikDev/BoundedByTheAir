# Dwa łóżka i zbiornik 225 gal PBM-3D zamiast ośmiu koi z PBM-3C oraz nowa kuchnia (modele GPT, 2026-12-29). Opis: docs/WNETRZE_TYLU.md, KUCHNIA.md.
#   python3 lozka_gpt.py [PBM3D_LOZKA.glb] [PBM3D_KUCHNIA.glb]     (tylko numpy; bez plików robi same kroki 1 i 2; można uruchamiać ponownie)
#
# 1. PBM3D_gra.glb, węzeł WNETRZE: usuwa półki, słupki, materace i klamry ośmiu koi oraz bryły zastępcze kuchni
#    (szafka i blat po lewej, akumulator, szafka z żaluzjami). Trójkąty znikają z list indeksów w miejscu,
#    reszta pliku jest bajt w bajt ta sama. Grodzie 8,02 i 10,00 oraz drabinka 85 zostają.
# 2. PBM3D_geometria.json: przeszkody ośmiu półek zastępują dwa łóżka i zbiornik.
#    Kuchnia stoi na starych miejscach, więc jej przeszkody się nie zmieniły.
# 3. Kopiuje modele do assets/stanowiska/LOZKA.glb i KUCHNIA.glb bez zmian (pościel starych koi usunięta ze szkielet_tylu.py).
import json, os, shutil, struct, sys
import numpy as np

GRA = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../game/assets")
PLIK, GEO = f"{GRA}/samolot/PBM3D_gra.glb", f"{GRA}/samolot/PBM3D_geometria.json"


def spojne(P, I):
    """Numer części spójnej dla każdego trójkąta (wierzchołki sklejone co 1 mm)."""
    _, o = np.unique(np.round(P * 1000).astype(int), axis=0, return_inverse=True)
    J = o.ravel()[I]; e = np.arange(J.max() + 1)
    while True:
        m = e[J].min(1); n = e.copy(); np.minimum.at(n, J.ravel(), np.repeat(m, 3)); n = n[n]
        if (n == e).all(): return e[J[:, 0]]
        e = n


def usun(plik, wybierz):
    """Usuwa z GLB części spójne, dla których wybierz(węzeł, materiał, lo, hi) jest prawdą. Trójkąty znikają z list indeksów w miejscu. Używa też tunel_gpt.py."""
    b = bytearray(open(plik, "rb").read()); n = struct.unpack("<I", b[12:16])[0]; j = json.loads(b[20:20 + n]); baza = 28 + n; ile = 0
    for w in j["nodes"]:
        if "mesh" not in w: continue
        T = np.array(w.get("translation", [0, 0, 0]), float); M = j["meshes"][w["mesh"]]; puste = []
        for pr in M["primitives"]:
            mat = j["materials"][pr["material"]]["name"]
            ap, ai = j["accessors"][pr["attributes"]["POSITION"]], j["accessors"][pr["indices"]]
            vp, vi = j["bufferViews"][ap["bufferView"]], j["bufferViews"][ai["bufferView"]]; kr = vp.get("byteStride", 12)
            P = np.ndarray((ap["count"], 3), np.float32, b, baza + vp.get("byteOffset", 0) + ap.get("byteOffset", 0), (kr, 4)) + T
            dt = {5125: np.uint32, 5123: np.uint16}[ai["componentType"]]; oi = baza + vi.get("byteOffset", 0) + ai.get("byteOffset", 0)
            I = np.frombuffer(b, dt, ai["count"], oi).reshape(-1, 3).copy()
            c = spojne(P, I); lo, hi = np.full((c.max() + 1, 3), 9e9), np.full((c.max() + 1, 3), -9e9)
            np.minimum.at(lo, c, P[I].min(1)); np.maximum.at(hi, c, P[I].max(1))
            zle = wybierz(w["name"], mat, lo, hi)[c]
            if not zle.any(): continue
            assert not {"rotation", "scale", "matrix"} & set(w), w["name"]
            print(f"  {w['name']} {mat}: {zle.sum()} z {len(I)} trójkątów, z {P[I[zle]][..., 2].min():.2f}–{P[I[zle]][..., 2].max():.2f}, y {P[I[zle]][..., 1].min():.2f}–{P[I[zle]][..., 1].max():.2f}")
            if zle.all(): puste.append(pr); ile += len(I); continue        # cały materiał tej siatki znika
            r = I[~zle]; b[oi:oi + r.nbytes] = r.tobytes(); ai["count"] = int(r.size); ile += int(zle.sum())   # końcówka listy zostaje nieużywana
            for k in ("min", "max"):
                if k in ai: ai[k] = [int(getattr(r, k)())]
        if len(puste) == len(M["primitives"]): del w["mesh"]            # węzeł zostaje pusty
        else: M["primitives"] = [p for p in M["primitives"] if not any(p is q for q in puste)]
    if ile:
        # siatki bez węzła wypadają z pliku (glTF nie pozwala na siatkę bez materiałów)
        uz = sorted({w["mesh"] for w in j["nodes"] if "mesh" in w}); j["meshes"] = [j["meshes"][i] for i in uz]
        for w in j["nodes"]:
            if "mesh" in w: w["mesh"] = uz.index(w["mesh"])
        t = json.dumps(j, ensure_ascii=False, separators=(",", ":")).encode(); assert len(t) <= n, (len(t), n)
        b[20:20 + n] = t.ljust(n); open(plik, "wb").write(b)
    print(os.path.basename(plik), "usunięte trójkąty", ile)


def stare_koje(w, mat, lo, hi):
    if w != "WNETRZE": return np.zeros(len(lo), bool)
    grodz = (lo[:, 2] > 9.95) & (hi[:, 2] < 10.05) & (hi[:, 1] > 3.0)
    zle = ((lo[:, 2] > 8.02) & (hi[:, 2] < 11.98) & (lo[:, 1] > 1.04) & (hi[:, 1] < 2.6) & ~grodz) & (mat != "MAT_INT_Aluminium")   # aluminium: drabinka 85
    if mat in ("MAT_INT_Aluminium", "MAT_INT_InteriorGreen"):
        zle |= (lo[:, 2] > 3.0) & (hi[:, 2] < 5.6) & (lo[:, 1] > 1) & (hi[:, 1] < 1.85) & (np.minimum(abs(lo[:, 0]), abs(hi[:, 0])) > .75)
    return zle


def przeszkody():
    s = open(GEO, encoding="utf-8").read(); g = json.loads(s); p = g["wnetrze"]["przeszkody"]
    nowe = [[-1.133, -0.533, 8.09, 9.93, 1.05, 1.42], [0.533, 1.133, 8.09, 9.93, 1.05, 1.42],   # łóżka z materacem, bez pałąków nad nimi
            [0.361, 1.118, 10.07, 11.18, 1.05, 2.42]]                                             # zbiornik z osprzętem
    ix = [i for i, q in enumerate(p) if 8.04 < q[2] < 10.1 and q[3] > 9.9 and q[3] < 12 and q[3] - q[2] > .5]
    assert len(ix) in (3, 8), ix
    g["wnetrze"]["przeszkody"] = p[:ix[0]] + nowe + [q for i, q in enumerate(p) if i > ix[0] and i not in ix]
    open(GEO, "w", encoding="utf-8").write(json.dumps(g, indent=1, ensure_ascii=False)); print("przeszkody:", len(p), "→", len(g["wnetrze"]["przeszkody"]))


if __name__ == "__main__":
    usun(PLIK, stare_koje); przeszkody()
    for plik, nazwa in zip(sys.argv[1:], ("LOZKA", "KUCHNIA")): shutil.copyfile(plik, f"{GRA}/stanowiska/{nazwa}.glb")
