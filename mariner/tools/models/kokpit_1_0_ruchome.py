"""Wyjmuje z KOKPIT_1_0.glb pokrętła, wtyczki i przyciski, które kokpit_1_0.py scalił z nieruchomymi bryłami, i daje im własne osie PIV_*.

Bez tego gra ich nie widziała: nie dało się ich kliknąć (uwaga z lotu 23.12.2026). Każda strona (L = pilot, P = drugi pilot) dostaje:
 PIV_NAWIEW_<s>        wkład kratki CABIN AIR            PIV_TABL_JASNOSC_<s>  pokrętło pod PANEL LIGHTS
 PIV_TABL_BIALE_<s>, PIV_TABL_CZERW_<s>                  dwa przełączniki pod PANEL LIGHTS
 PIV_ICS_GLOSN_<s>, PIV_ICS_RADIO_<s>                    pokrętła skrzynki INTERPHONE (bliżej fotela i dalej od niego)
 PIV_WTYK_MIC_<s>, PIV_WTYK_TEL_<s>                      wtyczki skrzynki INTERPHONE
 PIV_WOLANT_PRZYCISK_<s>                                 czerwony przycisk na wolancie (dziecko wolantu)
Lokalna oś Z = od płyty do pilota, X = poziomo. Wygląd się nie zmienia. Drugie uruchomienie na tym samym pliku nic nie robi.

Użycie: python kokpit_1_0_ruchome.py <KOKPIT_1_0.glb>      (po każdym uruchomieniu kokpit_1_0.py)
"""
import sys
import numpy as np
from kokpit_1_0 import Glb, Pisarz, czesci_spojne, macierz, zwin

# nazwa: (węzeł źródłowy, [(materiał, środek, promień)], punkt przy płycie, punkt bliżej pilota); współrzędne lewej strony
OPIS = {
    "NAWIEW": ("KOKPIT_BAZA", [("KP_gun", (-0.786, 3.170, 2.765), 0.032)], (-0.786, 3.168, 2.751), (-0.786, 3.170, 2.765)),
    "TABL_JASNOSC": ("KOKPIT_BAZA", [("KP_bakelite", (-0.822, 3.049, 2.777), 0.03), ("KP_ivory", (-0.816, 3.060, 2.785), 0.03), ("KP_black", (-0.822, 3.049, 2.777), 0.03)],
                     (-0.822, 3.048, 2.767), (-0.822, 3.049, 2.777)),
    "TABL_BIALE": ("KOKPIT_BAZA", [("KP_bakelite", (-0.764, 3.064, 2.787), 0.004), ("KP_gun", (-0.764, 3.058, 2.778), 0.004)], (-0.764, 3.049, 2.764), (-0.764, 3.051, 2.778)),
    "TABL_CZERW": ("KOKPIT_BAZA", [("KP_bakelite", (-0.726, 3.064, 2.787), 0.004), ("KP_gun", (-0.726, 3.058, 2.778), 0.004)], (-0.726, 3.049, 2.764), (-0.726, 3.051, 2.778)),
    "ICS_GLOSN": ("KOKPIT_BAZA", [("KP_bakelite", (-0.981, 3.103, 3.205), 0.01), ("KP_ivory", (-0.971, 3.107, 3.203), 0.01), ("KP_black", (-0.981, 3.103, 3.205), 0.024)],
                  (-0.995, 3.105, 3.204), (-0.981, 3.103, 3.205)),
    "ICS_RADIO": ("KOKPIT_BAZA", [("KP_bakelite", (-0.968, 3.103, 3.106), 0.01), ("KP_ivory", (-0.958, 3.107, 3.112), 0.01), ("KP_black", (-0.968, 3.103, 3.106), 0.024)],
                  (-0.982, 3.105, 3.105), (-0.968, 3.103, 3.106)),
    "WTYK_MIC": ("KOKPIT_BAZA", [("KP_bakelite", (-0.968, 3.100, 3.171), 0.004), ("KP_brass", (-0.983, 3.103, 3.169), 0.004), ("KP_gun", (-0.954, 3.098, 3.173), 0.004)],
                 (-0.983, 3.103, 3.169), (-0.968, 3.100, 3.171)),
    "WTYK_TEL": ("KOKPIT_BAZA", [("KP_bakelite", (-0.965, 3.100, 3.144), 0.004), ("KP_brass", (-0.979, 3.103, 3.142), 0.004), ("KP_gun", (-0.950, 3.098, 3.146), 0.004)],
                 (-0.979, 3.103, 3.142), (-0.965, 3.100, 3.144)),
}


def main(plik):
    z = Glb(plik); g = z.g; w = Pisarz()
    if any(n["name"].startswith("PIV_NAWIEW") for n in g["nodes"]): print("części ruchome już wydzielone"); return
    nr = {n["name"]: i for i, n in enumerate(g["nodes"])}
    # wszystkie siatki do pamięci: [mesh][prymityw] = (atrybuty, trójkąty, materiał)
    typ = {k: g["accessors"][k]["type"] for k in range(len(g["accessors"]))}; norm = {k: g["accessors"][k].get("normalized", False) for k in typ}
    S = [[({k: (z.akc(a), typ[a], norm[a]) for k, a in q["attributes"].items()}, z.akc(q["indices"]).reshape(-1, 3).astype(np.int64), q["material"], q) for q in m["primitives"]] for m in g["meshes"]]
    nazwa_mat = [m["name"] for m in g["materials"]]

    def wyjmij(zrodlo, wzory, nazwa, os, sr, rodzic=None):
        n = g["nodes"][nr[zrodlo]]; M = macierz(n); zb = []
        ez = np.array(os, float); ez /= np.linalg.norm(ez)
        ex = np.array([1.0, 0, 0]) if abs(ez[0]) < 0.8 else np.array([0, 0, -np.sign(ez[0])])
        ex = ex - ez * (ex @ ez); ex /= np.linalg.norm(ex); R = np.c_[ex, np.cross(ez, ex), ez]; sr = np.array(sr, float); ile = 0
        for k, (at, I, m, q) in enumerate(S[n["mesh"]]):
            moje = [(c, r) for mat, c, r in wzory if mat == nazwa_mat[m]]
            if not moje: continue
            P = at["POSITION"][0].astype(float) @ M[:3, :3].T + M[:3, 3]; T = P[I]; blisko = (np.linalg.norm(T.mean(1) - sr, axis=1) < 0.12)
            l = np.full(len(I), -1); idx = np.flatnonzero(blisko); l[idx] = czesci_spojne(P, I[idx]); bierz = np.zeros(len(I), bool)
            for j in np.unique(l[idx]):
                Q = T[l == j].reshape(-1, 3); c = (Q.min(0) + Q.max(0)) / 2
                if any(np.linalg.norm(c - s) < r for s, r in moje) and (Q.max(0) - Q.min(0)).max() < 0.095: bierz |= l == j
            if not bierz.any(): continue
            _, J, inne = zwin(P, I[bierz], {a: v[0] for a, v in at.items()})
            lok = (inne["POSITION"].astype(float) @ M[:3, :3].T + M[:3, 3] - sr) @ R; N = inne["NORMAL"].astype(float) @ np.linalg.inv(M[:3, :3]) @ R
            inne["POSITION"] = lok.astype(np.float32); inne["NORMAL"] = N.astype(np.float32)
            zb.append(({a: (inne[a], at[a][1], at[a][2]) for a in at}, J, m, q)); S[n["mesh"]][k] = (at, I[~bierz], m, q); ile += int(bierz.sum())
        brak = {mat for mat, _, _ in wzory} - {nazwa_mat[x[2]] for x in zb}
        assert not brak, (nazwa, "nie znaleziono", brak)
        W = np.eye(4); W[:3, :3] = R; W[:3, 3] = sr
        if rodzic: W = np.linalg.inv(M) @ W
        S.append(zb); g["meshes"].append({"name": nazwa}); nr[nazwa] = len(g["nodes"])
        g["nodes"].append({"name": nazwa, "mesh": len(S) - 1, "matrix": W.T.ravel().tolist()})
        if rodzic: n.setdefault("children", []).append(nr[nazwa])
        else: g["scenes"][g.get("scene", 0)]["nodes"].append(nr[nazwa])
        print(f"{nazwa}: trójkątów {ile}")

    for s, zn in (("L", 1), ("P", -1)):
        for nm, (zr, wzory, a, b) in OPIS.items():
            # prawa strona: skrzynka i kratka to odbicie, a płytka PANEL LIGHTS jest przesunięta (pokrętło też z lewej)
            t = (lambda p: np.array(p) + [1.572, 0, 0]) if zn < 0 and nm.startswith("TABL_") else (lambda p: np.array(p) * [zn, 1, 1])
            wyjmij(zr, [(m, t(c), r) for m, c, r in wzory], f"PIV_{nm}_{s}", t(b) - t(a), t(a))
        x = -0.688 if s == "L" else 0.312
        wyjmij("PIV_WOLANT_pilot" if s == "L" else "PIV_WOLANT_copilot", [("KP_red", (x, 3.349, 2.999), 0.004)], f"PIV_WOLANT_PRZYCISK_{s}", (0, 0, 1), (x, 3.349, 2.997), True)

    # zapis: tylko używane dane, bez dziur po wyjętych częściach
    wspolne = {}
    for i, m in enumerate(g["meshes"]):
        m["primitives"] = []
        for at, I, mat, q in S[i]:
            if not len(I): continue
            _, J, inne = zwin(at["POSITION"][0], I, {a: v[0] for a, v in at.items()})
            pr = {"attributes": {a: w.tab(inne[a], at[a][1], norm=at[a][2]) for a in at}, "material": mat}
            pr["indices"] = w.tab(J.ravel().astype(np.uint16 if len(inne["POSITION"]) < 65536 else np.uint32), "SCALAR", 34963)
            m["primitives"].append(pr)
    for i, im in enumerate(g.get("images", [])):
        im["bufferView"] = w.bajty(z.obraz(i))
    w.zapisz(g, plik)


if __name__ == "__main__":
    main(sys.argv[1])
