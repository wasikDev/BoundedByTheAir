#!/usr/bin/env python3
"""Tablica zegarów mechanika (STATION_FE.glb): porządne drobne części zamiast kilkukątnych z modelu GPT RC6A.

    python3 tablica_zegarow.py ../../game/assets

Podmienia na podstawie fotografii AN 01-35EE-1, rys. 16 (tablica PBM-3D):
 - 10 płaskich dziesięciokątnych krążków -> czarne kopułki lampek z daszkiem; mleczne soczewki w osobnym węźle FE_SZKLA_ZEGARY,
   zapala je gra pokrętłami 27-13 i 27-24 (KokpitMechanik.cs),
 - pięciokątne trzpienie -> okrągłe śruby z nacięciem,
 - ukośna ciemna kreska przez lico (normalne fazy na rogach lica) znika,
 - gołe płytki pięciu przełączników -> jasne płytki z fazą, śrubami i napisami ON / OFF, z okrągłą tuleją i sześciokątną nakrętką.
Drugi przebieg niczego nie zmienia. Kolejność: mechanik_gpt.py, tablica_el3d.py, ten skrypt.
Układ rysunku: mm, x w prawo i y w dół od (0,135; 3,35), z od lica tablicy do mechanika.
"""
import math, sys
import numpy as np
from kokpit_1_0 import Glb, Pisarz
from tablica_el3d import uv_farby

KAT = math.radians(30)
R = np.array([-math.cos(KAT), 0, -math.sin(KAT)]); D = np.array([0, -1.0, 0]); N = np.cross(D, R); OS = np.stack([R, D, N]); SRODEK = np.array([.135, 3.35, 6.8537])
JASNOSC = {"KP_satin": .72, "KP_enamel": .5, "KP_gun": .7}   # mnożnik farby: nowe części mają nie odcinać się od starych
WEZLY = ("STATION_FE_BAZA", "STATION_FE_DETAL")


def rysunek(P): return (P - SRODEK) @ OS.T * 1000


def wyspy(P, I):
    """Numer spójnej części dla każdej ściany (wierzchołki sklejone co 0,05 mm)."""
    _, inv = np.unique(np.round(P * 2e4).astype(int), axis=0, return_inverse=True); J = inv.ravel()[I]; e = np.arange(J.max() + 1)
    while True:
        m = e[J].min(1); n = e.copy(); np.minimum.at(n, J.ravel(), np.repeat(m, 3)); n = n[n]
        if (n == e).all(): return e[J[:, 0]]
        e = n


class Czesci:
    """Trójkąty w układzie rysunku, zbierane w pary (węzeł, materiał)."""
    def __init__(s): s.t = {}
    def dodaj(s, wezel, mat, P, Nn, I):
        # układ rysunku jest lewoskrętny, więc przodem do patrzącego ma być obieg przeciwny do normalnej
        P = np.asarray(P, float); Nn = np.asarray(Nn, float); Nn = Nn / np.linalg.norm(Nn, axis=1, keepdims=True); I = np.asarray(I).reshape(-1, 3).copy()
        pole = np.cross(P[I[:, 1]] - P[I[:, 0]], P[I[:, 2]] - P[I[:, 0]]); I = I[np.linalg.norm(pole, axis=1) > 1e-9]; pole = np.cross(P[I[:, 1]] - P[I[:, 0]], P[I[:, 2]] - P[I[:, 0]])
        zle = (pole * Nn[I].mean(1)).sum(1) > 0; I[zle] = I[zle][:, ::-1]
        s.t.setdefault((wezel, mat), []).append((SRODEK + P @ OS * .001, Nn @ OS, I))
    def obrot(s, wezel, mat, x, y, profil, k=20, a0=0.0, a1=2 * math.pi, gladki=False, srodek=1):
        """Bryła obrotowa o osi z; profil [(z, r), …]; gladki = wspólne normalne sąsiednich odcinków; srodek = −1 dla wnętrza."""
        a = np.linspace(a0, a1, k + 1); kier = np.c_[np.cos(a), np.sin(a), 0 * a]; j = np.arange(k); p = np.array(profil, float)
        nn = np.c_[np.diff(p[:, 0]), -np.diff(p[:, 1])]; nn /= np.linalg.norm(nn, axis=1, keepdims=True)
        for i in range(len(p) - 1):
            n0 = nn[i] + nn[i - 1] if gladki and i else nn[i]; n1 = nn[i] + nn[i + 1] if gladki and i + 2 < len(p) else nn[i]
            s.dodaj(wezel, mat, np.vstack([kier * r + [x, y, z] for z, r in p[i:i + 2]]), srodek * np.vstack([kier * n[0] + [0, 0, n[1]] for n in (n0, n1)]), np.c_[j, j + 1, j + k + 2, j, j + k + 2, j + k + 1])
    def plyta(s, wezel, mat, x, y, w, h, z0, z1, faza=.5, rog=1.6, k=5):
        """Płytka z zaokrąglonymi rogami i fazą."""
        a = np.concatenate([np.linspace(q, q + math.pi / 2, k + 1) for q in np.arange(4) * math.pi / 2]); c = np.repeat([[1, 1], [-1, 1], [-1, -1], [1, -1]], k + 1, axis=0); kier = np.c_[np.cos(a), np.sin(a)]; n = len(a); j = np.arange(n); jj = (j + 1) % n
        def obrys(r, z): return np.c_[c * [w / 2 - rog, h / 2 - rog] + kier * r + [x, y], np.full(n, z)]
        A, B, C = obrys(rog, z0), obrys(rog, z1 - faza), obrys(rog - faza, z1); bok = np.c_[kier, 0 * a]
        for P, Q, nz in ((A, B, 0), (B, C, 1)): s.dodaj(wezel, mat, np.vstack([P, Q]), np.vstack([bok + [0, 0, nz]] * 2), np.c_[j, jj, jj + n, j, jj + n, j + n])
        s.dodaj(wezel, mat, np.vstack([C, [[x, y, z1]]]), np.tile([0, 0, 1.0], (n + 1, 1)), np.c_[j, jj, np.full(n, n)])
    def kreska(s, wezel, mat, p, q, gr, z):
        p, q = np.array(p, float), np.array(q, float); u = (q - p) / np.linalg.norm(q - p); v = np.array([-u[1], u[0]]) * gr / 2
        s.dodaj(wezel, mat, [[*t, z] for t in (p - v, q - v, q + v, p + v)], np.tile([0, 0, 1.0], (4, 1)), [0, 1, 2, 0, 2, 3])


def sruba(c, x, y, z, r):
    c.obrot(WEZLY[1], "KP_alloy", x, y, [(z, r), (z + r * .22, r), (z + r * .40, r * .82), (z + r * .47, r * .45), (z + r * .48, 0)], 14, gladki=True)
    a = math.radians((x * 47 + y * 31) % 180); k = np.array([math.cos(a), math.sin(a)]) * r * .80; c.kreska(WEZLY[0], "FEO_guma", np.array([x, y]) - k, np.array([x, y]) + k, r * .24, z + r * .52)


def lampka(c, x, y):
    """Czarna kopułka otwarta w dół, na kołnierzu z dwiema śrubkami (rys. 16)."""
    c.obrot(WEZLY[0], "KP_gun", x, y, [(0, 11.4), (1.0, 11.4), (1.6, 10.7), (1.6, 0)], 26)
    kula = [(1.6, 9.6), (5.0, 9.6)] + [(5.0 + 9.0 * math.sin(t), 9.6 * math.cos(t)) for t in np.linspace(.18, math.pi / 2, 6)]; wn = [(z - .5 * (z > 5), max(0, r - .6)) for z, r in kula]
    a0, a1 = math.pi - .35, 2 * math.pi + .35
    c.obrot(WEZLY[0], "KP_enamel", x, y, kula, 24, a0, a1, gladki=True); c.obrot(WEZLY[0], "FEO_guma", x, y, wn[::2] + wn[-1:], 18, a0, a1, gladki=True, srodek=-1)
    c.obrot("FE_SZKLA_ZEGARY", "FE_kosc", x, y + .6, [(1.6, 6.2), (4.5, 6.1), (6.6, 5.2), (7.9, 3.4), (8.4, 0)], 16, gladki=True)


def napis(c, tekst, x, y, h, z):
    szer = {"O": .72, "N": .66, "F": .52}; odstep = .24 * h; x -= (sum(szer[t] for t in tekst) * h + odstep * (len(tekst) - 1)) / 2; g = .17 * h
    for t in tekst:
        w = szer[t] * h; k = lambda *p: c.kreska(WEZLY[0], "FE_ciemny", *p, g, z); q = g / 2
        if t == "O":
            a = np.linspace(0, 2 * math.pi, 17); r = np.c_[np.cos(a), np.sin(a)]; j = np.arange(16); m = [x + w / 2, y]
            P = np.vstack([np.c_[r * [w / 2 - d, h / 2 - d] + m, np.full(17, z)] for d in (0, g)]); c.dodaj(WEZLY[0], "FE_ciemny", P, np.tile([0, 0, 1.0], (34, 1)), np.c_[j, j + 1, j + 18, j, j + 18, j + 17])
        if t == "N": k((x + q, y + h / 2), (x + q, y - h / 2)); k((x + w - q, y + h / 2), (x + w - q, y - h / 2)); k((x + q, y - h / 2 + q), (x + w - q, y + h / 2 - q))
        if t == "F": k((x + q, y + h / 2), (x + q, y - h / 2)); k((x, y - h / 2 + q), (x + w, y - h / 2 + q)); k((x, y), (x + w * .8, y))
        x += w + odstep


def przelacznik(c, x, y, w, h, z, os):
    c.plyta(WEZLY[1], "KP_satin", x, y, w, h, z - .6, z + 1.0); z += 1.0
    if h > w:
        for t, dy in (("ON", -h * .27), ("OFF", h * .27)): napis(c, t, x, y + dy, 2.5, z + .05)
        for dy in (-1, 1): sruba(c, x, y + dy * (h / 2 - 3.0), z, 1.7)
    else:
        for t, dx in (("OFF", -w * .27), ("ON", w * .27)): napis(c, t, x + dx, y - h * .27, 2.4, z + .05)
        for dx in (-1, 1): sruba(c, x + dx * (w / 2 - 3.0), y + h * .24, z, 1.7)
    x, y = os; c.obrot(WEZLY[1], "KP_steel", x, y, [(z, 5.0), (z + .5, 5.0), (z + .7, 4.8), (z + .7, 0)], 28)
    a = np.arange(7) * math.pi / 3 + .3; r = np.c_[np.cos(a), np.sin(a)] * 4.3; j = np.arange(6)
    for i in j:
        P = [[*(r[i] + os), z + .7], [*(r[i + 1] + os), z + .7], [*(r[i + 1] + os), z + 2.4], [*(r[i] + os), z + 2.4]]; sr = (r[i] + r[i + 1]) / 2; c.dodaj(WEZLY[1], "KP_steel", P, np.tile([*sr, 0.0], (4, 1)), [0, 1, 2, 0, 2, 3])
        w2 = [[*(r[i] * .93 + os), z + 2.7], [*(r[i + 1] * .93 + os), z + 2.7]]; c.dodaj(WEZLY[1], "KP_steel", [P[3], P[2], w2[1], w2[0]], np.tile([*sr, 4.0], (4, 1)), [0, 1, 2, 0, 2, 3])
    c.dodaj(WEZLY[1], "KP_steel", np.vstack([np.c_[r[:6] * .93 + os, np.full(6, z + 2.7)], [[x, y, z + 2.7]]]), np.tile([0, 0, 1.0], (7, 1)), np.c_[j, (j + 1) % 6, np.full(6, 6)])
    c.obrot(WEZLY[1], "KP_steel", x, y, [(z + 2.7, 3.0), (z + 5.4, 3.0), (z + 5.7, 2.7), (z + 5.7, 1.9)], 16); c.obrot(WEZLY[0], "FEO_guma", x, y, [(z + 5.5, 1.95), (z + 5.5, 0)], 12)


def znajdz(z, g):
    """Części do wymiany: {(węzeł, prymityw): maska ścian} i ich położenia na rysunku."""
    maski, krazki, trzpienie, plytki, nakretki = {}, [], [], [], []
    for n in g["nodes"]:
        if n["name"] not in WEZLY: continue
        for iq, q in enumerate(g["meshes"][n["mesh"]]["primitives"]):
            m = g["materials"][q["material"]]["name"]
            if m not in ("KP_bakelite", "KP_satin", "KP_steel"): continue
            P = rysunek(z.akc(q["attributes"]["POSITION"]).astype(float)); I = z.akc(q["indices"]).reshape(-1, 3).astype(int); C = P[I].mean(1); maska = np.zeros(len(I), bool)
            obszar = (abs(C[:, 0]) < 118) & (abs(C[:, 1]) < 345) & (abs(C[:, 2]) < 30); nr = np.flatnonzero(obszar); w = wyspy(P, I[nr])
            for k in np.unique(w):
                f = nr[w == k]; Q = P[I[f]].reshape(-1, 3); lo, hi = Q.min(0), Q.max(0); s, sr = hi - lo, (lo + hi) / 2; ile = len(f); wym = (*sr[:2], *s[:2], lo[2], hi[2]); co = None
                if m == "KP_bakelite" and 30 <= ile <= 36 and s[1] > 20 and s[1] < 21.5: co = krazki
                elif m == "KP_bakelite" and ile == 12 and (abs(s[1] - 38) < 1 or abs(s[1] - 16) < .5): co = plytki
                elif m == "KP_steel" and 20 <= ile <= 29 and s[1] < 6.2: co = trzpienie
                elif m == "KP_steel" and (ile in (14, 20) or 48 <= ile <= 52) and 7 < s[1] < 11: co = nakretki
                elif m == "KP_satin" and 8 <= ile <= 14 and s[1] < 5.5: maska[f] = True   # czopy krążków
                if co is not None: maska[f] = True; co.append(wym)
            if maska.any(): maski[n["name"], iq] = maska
    return maski, krazki, trzpienie, plytki, nakretki


def popraw_lico(A, I):
    """Narożniki lica miały normalne pochylonej fazy, a lico było wachlarzem z przeciwnego rogu, więc wąski klin przez całą tablicę
    świecił jak faza (ukośna ciemna kreska). Lico dostaje własne wierzchołki z prostą normalną i dokładnym UV."""
    L = rysunek(A["POSITION"].astype(float)); T = L[I]; lico = (abs(T[..., 2] + 2).max(1) < .1) & (abs(T[..., 0]).max(1) < 125) & (abs(T[..., 1]).max(1) < 345)
    nr, J = np.unique(I[lico], return_inverse=True); assert lico.sum() == 10 and len(nr) <= 24, (lico.sum(), len(nr))
    n0 = len(L); nowe = {k: a[nr].copy() for k, a in A.items()}; nowe["NORMAL"][:] = N; nowe["TEXCOORD_0"][:] = uv_farby(nowe["POSITION"].astype(float), nowe["NORMAL"].astype(float))[0]
    return {k: np.vstack([a, nowe[k]]) for k, a in A.items()}, np.vstack([I[~lico], J.reshape(-1, 3) + n0])


def main(plik):
    z, w = Glb(plik), Pisarz(); g = z.g; maski, krazki, trzpienie, plytki, nakretki = znajdz(z, g)
    if not krazki: print("tablica zegarów: już wymienione"); return
    print("krążki", len(krazki), "trzpienie", len(trzpienie), "płytki", len(plytki), "nakrętki", len(nakretki), "ścian", sum(m.sum() for m in maski.values()))
    assert (len(krazki), len(plytki)) == (10, 5)
    lico = np.median([k[4] for k in krazki]); print("lico tablicy z =", round(lico, 2), "krążki", np.round([k[4] for k in krazki], 1), "płytki", np.round([p[4:] for p in plytki], 1).tolist())
    c = Czesci()
    for x, y, *_ in krazki: lampka(c, x, y)
    for x, y, _, _, z0, _ in trzpienie: sruba(c, x, y, 0, 3.0)
    for x, y, sw, sh, z0, z1 in plytki:
        os = min(nakretki, key=lambda n: math.hypot(n[0] - x, n[1] - y) + 5 * (n[2] < 8.5)); przelacznik(c, x, y, sw, sh, z1 - lico, np.array(os[:2]))
    for k, lista in c.t.items(): c.t[k] = [(P + N * lico * .001, Nn, I) for P, Nn, I in lista]
    nazwy = [m["name"] for m in g["materials"]]; zuzyte = set(); siatki = []
    def blok(m, lista, wzor):
        P = np.vstack([t[0] for t in lista]); Nn = np.vstack([t[1] for t in lista]); prz = np.cumsum([0] + [len(t[0]) for t in lista[:-1]]); at = {"POSITION": P.astype("<f4"), "NORMAL": Nn.astype("<f4")}
        if "TEXCOORD_0" in wzor: at["TEXCOORD_0"] = uv_farby(P, Nn)[0].astype("<f4")
        if "COLOR_0" in wzor: b = wzor["COLOR_0"]; at["COLOR_0"] = np.tile(np.array([JASNOSC.get(m, 1)] * 3 + [1]) * np.iinfo(b.dtype).max, (len(P), 1)).astype(b.dtype)
        return at, np.vstack([t[2] + k for t, k in zip(lista, prz)])
    for n in g["nodes"]:
        if "mesh" not in n: continue
        s = g["meshes"][n["mesh"]]; prym = []
        for iq, q in enumerate(s["primitives"]):
            A = {k: z.akc(i) for k, i in q["attributes"].items()}; I = z.akc(q["indices"]).reshape(-1, 3).astype(int); m = nazwy[q["material"]]
            if (n["name"], iq) in maski: I = I[~maski[n["name"], iq]]
            if m == "KP_cast": A, I = popraw_lico(A, I)
            u, J = np.unique(I, return_inverse=True); A = {k: a[u] for k, a in A.items()}; J = J.reshape(-1, 3)
            if (n["name"], m) in c.t:
                at, I2 = blok(m, c.t[n["name"], m], A); assert set(at) == set(A), (m, set(A)); J = np.vstack([J, I2 + len(u)]); A = {k: np.vstack([a, at[k]]) for k, a in A.items()}; zuzyte.add((n["name"], m))
            ac = {k: g["accessors"][i] for k, i in q["attributes"].items()}
            prym.append({**q, "attributes": {k: w.tab(a, ac[k]["type"], norm=ac[k].get("normalized", False)) for k, a in A.items()}, "indices": w.tab(J.reshape(-1, 1).astype("<u2" if len(A["POSITION"]) < 65536 else "<u4"), "SCALAR", 34963)})
        n["mesh"] = len(siatki); siatki.append({**s, "primitives": prym})
    at, I = blok("FE_kosc", c.t["FE_SZKLA_ZEGARY", "FE_kosc"], {}); zuzyte.add(("FE_SZKLA_ZEGARY", "FE_kosc")); assert zuzyte == set(c.t), set(c.t) - zuzyte
    g["nodes"].append({"name": "FE_SZKLA_ZEGARY", "mesh": len(siatki)}); g["scenes"][0]["nodes"].append(len(g["nodes"]) - 1)
    siatki.append({"name": "FE_SZKLA_ZEGARY", "primitives": [{"attributes": {k: w.tab(a, "VEC3") for k, a in at.items()}, "indices": w.tab(I.reshape(-1, 1).astype("<u2"), "SCALAR", 34963), "material": nazwy.index("FE_kosc")}]})
    obrazy = [{**{k: v for k, v in o.items() if k != "bufferView"}, "bufferView": w.bajty(z.obraz(i))} for i, o in enumerate(g["images"])]
    w.zapisz({**{k: v for k, v in g.items() if k not in ("accessors", "bufferViews", "buffers")}, "meshes": siatki, "images": obrazy}, plik)
    print("dodano", sum(len(t[2]) for l in c.t.values() for t in l), "trójkątów")


if __name__ == "__main__": main(sys.argv[1] + "/stanowiska/STATION_FE.glb")
