# Przedział bombardiera według instrukcji PBM-3D (model GPT, 2026-12-29) zamiast okna, tablic i skrzynek z PBM-5. Opis: docs/STANOWISKO_BOMBARDIERA.md.
#   python3 bombardier_gpt.py [PBM3D_BOMBARDIER.glb]     (tylko numpy; można uruchamiać ponownie; po dziob_bombardiera.py uruchomić jeszcze raz)
#
# 1. Model od GPT → assets/stanowiska/BOMBARDIER.glb. Jedyna zmiana: szyby bez koloru wierzchołków, bo shader szyb czyta z niego numer tafli.
# 2. STATION_BOMBARDIER.glb: znikają części zastąpione przez GPT, zostają celownik z łożem, worek, nagrzewnica, prawa burta, wręgi i lampa.
# 3. Napisy z dotychczasowego atlasu leżą 0,4 mm nad licami i tarczami nowych płyt, wycięte dokładnie według ich siatek.
import json, os, sys
import numpy as np
from kokpit_1_0 import Glb, Pisarz, czesci_spojne, macierz, zwin
from lozka_gpt import GRA

NOWY, STARY = f"{GRA}/stanowiska/BOMBARDIER.glb", f"{GRA}/stanowiska/STATION_BOMBARDIER.glb"
NORDEN = ("DISPL", "DRIFT", "RATE", "OSTROSC", "POZIOM_", "SPRZEGLO_", "TARCZA", "BOM_tarcza", "BOM_trail", "TRAIL", "PIV_BOM_TURN", "PIV_BOM_GLOSNOSC")
AT_W, AT_H, PPM, NAD = 4096, 3072, 4000, .0004        # atlas z dziob_bombardiera.py (REG), piksele na metr, wysokość napisu nad licem


def rama(x, s, h, yaw, tilt=0):
    y, t = np.radians(yaw), np.radians(tilt); n = np.array([np.cos(y) * np.cos(t), np.sin(t), np.sin(y) * np.cos(t)]); r = np.array([np.sin(y), 0, -np.cos(y)])
    return np.array([x, h, s]), n, r, np.cross(n, r)


_n = np.array([0, .12, -1]) / np.hypot(.12, 1); _r = np.array([-1., 0, 0])
# płyta: (układ, szerokość, wysokość, róg w atlasie, węzeł GPT, tarcze: (x, y, promień, wysokość nad licem, skala rysunku))
PLYTY = {
    "SW": (rama(-.605, 1.195, 1.715, 28), .36, .56, (0, 0), "TABLICA_BOMB", []),
    "IP": (rama(-.5, .8, 1.905, 42, 6), .345, .285, (1460, 0), "TABLICA_PRZYRZADOW", [(-.092, .068, .040, .00192, 1), (.092, .068, .040, .00192, 1), (-.092, -.089, .028, .00192, 1)]),
    # liczby dużej tarczy interwałomierza wypadały pod obręczą GPT, więc rysunek tej tarczy jest zmniejszony do 92%
    "IV": (rama(-.425, .815, 1.590, 42, 14), .25, .125, (2860, 0), "INTERWALOMIERZ", [(-.058, -.004, .044, .003, .92), (.040, .022, .028, .003, 1)]),
    "WA": (rama(-.36, .9, 1.355, 42, 26), .25, .165, (2860, 520), "TABLICA_WARNING", []),
    "JB": ((np.array([0, 2.405, 2.745]), _n, _r, np.cross(_n, _r)), .42, .20, (1460, 1160), "SKRZYNKA_JB", []),
}


def siatki(g):
    """(węzeł, materiał, macierz, prymityw) wszystkich siatek pliku."""
    G = g.g; par = {c: i for i, n in enumerate(G["nodes"]) for c in n.get("children", [])}
    for i, n in enumerate(G["nodes"]):
        if "mesh" not in n: continue
        M, j = np.eye(4), i
        while j is not None: M = macierz(G["nodes"][j]) @ M; j = par.get(j)
        for p in G["meshes"][n["mesh"]]["primitives"]: yield n["name"], G["materials"][p["material"]]["name"], M, p


def klocki(P, I):
    """Pudełko otaczające kawałka, do którego należy każdy trójkąt (wierzchołki zlewane co 0,1 mm)."""
    _, o = np.unique(np.round(P * 1e4).astype(int), axis=0, return_inverse=True); o = o.ravel(); J = o[I]; U = np.zeros((o.max() + 1, 3)); U[o] = P
    c = czesci_spojne(U, J); T = U[J]; a = np.full((c.max() + 1, 3), 9e9); b = -a
    np.minimum.at(a, c, T.min(1)); np.maximum.at(b, c, T.max(1)); return a[c], b[c]


def zostaje(w, m, a, b):
    """Które trójkąty starego modelu zostają (ten sam podział co w paczce dla GPT: D1 znika, D2 zostaje)."""
    c = (a + b) / 2; roz = (b - a).max(1); x = np.abs(c[:, 0])
    if w.startswith(("PIV", "BOM_")): return np.full(len(a), any(k in w for k in NORDEN))
    if w.startswith("LAMPA_BOM"): return np.ones(len(a), bool)
    if w.startswith("LAMPKA") or w == "SZYBY_BOM": return np.zeros(len(a), bool)
    if m == "BOM_panele":                                                                        # napisy nowych płyt powstają na nowo
        z = np.ones(len(a), bool)
        for (o, n, r, u), sz, wy, *_ in PLYTY.values(): z &= ~((abs((c - o) @ n) < .005) & (abs((c - o) @ r) < sz / 2) & (abs((c - o) @ u) < wy / 2))
        return z & ~((c[:, 0] < -.4) & (c[:, 2] < 1.1)) & ~(c[:, 2] < .6)                       # blokada zamków, inklinometr, tabliczka zdejmowanej pokrywy
    w = (x < .30) & (a[:, 1] > .88) & (b[:, 1] < 1.62) & (a[:, 2] > .93) & (b[:, 2] < 1.36)        # celownik z łożem
    w |= (c[:, 1] > 2.12) & ~((c[:, 2] < .30) & (c[:, 1] < 2.3)) & ~((c[:, 2] > 2.6) & (c[:, 1] < 2.62))   # worek, nagrzewnica, strop
    w |= (c[:, 0] > .60) & (c[:, 2] > .62)                                                          # prawa burta
    w |= (m in ("BOM_poduszka", "BOM_rura_plotno", "BOM_lina")) | ((c[:, 2] > 1.40) & (c[:, 2] < 2.6))
    if m == "BOM_kabel": w &= (c[:, 0] > 0) | (x < .30) & (b[:, 1] < 1.62)
    if m == "BOM_zielen":                                                                          # wręgi i podłużnice
        okno = (c[:, 2] < .64) & (c[:, 1] > 1.2) & (c[:, 1] < 2.3) | (x < .30) & (c[:, 2] < .9) & (c[:, 1] > 1.05) & (c[:, 1] < 2.2)
        wsp = (c[:, 0] < -.27) & (c[:, 2] > .6) & (c[:, 2] < 1.4) & (c[:, 1] > 1.2) & (c[:, 1] < 2.1) & (roz > .03) & (roz < .42)
        zawias = (c[:, 2] > 2.6) & (c[:, 1] > 2.25) & (c[:, 1] < 2.55) & (x < .3) & (roz > .03)
        w |= ~(okno | wsp | zawias)
    return w


def napisy(gpt):
    """Trójkąty napisów (położenia, normalne, UV) nad licami i tarczami płyt GPT."""
    V, N, U = [], [], []
    def dodaj(uk, L, uv, z):                        # L: trójkąty w układzie płyty (prawo, góra)
        o, n, r, u = uk; V.append(o + L[..., :1] * r + L[..., 1:2] * u + z * n); N.append(np.broadcast_to(n, V[-1].shape)); U.append(uv / [AT_W, AT_H])
    def kwadrat(w, h): return np.array([[[-w, -h], [w, -h], [w, h]], [[-w, -h], [w, h], [-w, h]]]) / 2
    for reg, (uk, w, h, rog, wezel, tarcze) in PLYTY.items():
        o, n, r, u = uk; ile = 0
        def uv(L): return np.stack([rog[0] + (L[..., 0] + w / 2) * PPM, rog[1] + (h / 2 - L[..., 1]) * PPM], -1)
        for nz, m, M, p in siatki(gpt):
            if nz != wezel: continue
            P = gpt.akc(p["attributes"]["POSITION"]).astype(float) - o; Q = np.stack([P @ r, P @ u, P @ n], 1)[gpt.akc(p["indices"]).ravel().reshape(-1, 3)]
            k = np.cross(Q[:, 1] - Q[:, 0], Q[:, 2] - Q[:, 0]); przod = k[:, 2] > .999 * np.linalg.norm(k, axis=1); przod &= k[:, 2] > 0
            for x, y, R, z, s in [(0, 0, None, 0, 1)] + tarcze:
                f = przod & (abs(Q[..., 2] - z).max(1) < .0001)
                if R: f &= np.hypot(Q[..., 0] - x, Q[..., 1] - y).max(1) < R + .0005
                if not f.any(): continue
                L = np.clip(Q[f][..., :2], [-w / 2, -h / 2], [w / 2, h / 2]); ile += f.sum(); dodaj(uk, L, uv((L - [x, y]) / s + [x, y]), z + NAD)
        if reg == "IV":                             # gładki pasek dookoła dużej tarczy zakrywa liczby narysowane na licu w starej wielkości
            t = np.linspace(0, 2 * np.pi, 65); K = np.stack([np.cos(t), np.sin(t)], 1); a, b = K * .0430 + [-.058, -.004], K * .0475 + [-.058, -.004]
            L = np.concatenate([np.stack([a[:-1], b[:-1], b[1:]], 1), np.stack([a[:-1], b[1:], a[1:]], 1)]); dodaj(uk, L, np.broadcast_to([3000., 2900.], L.shape), .0008)
        print(f"  napisy {reg}: {ile} trójkątów"); assert ile
    # tabliczka blokady zamków: mała czarna płytka przy bębnie; podziałka na płytce inklinometru
    for wezel, mat, n, w, h, (x, y), (rw, rh) in (("BLOKADA_ZAMKOW", "KP_black", None, .036, .019, (3640, 1200), (.085, .045)), ("INKLINOMETR", "KP_alloy", (0, 0, 1), .089, .040, (3640, 1740), (.10, .045))):
        g = [q for q in siatki(gpt) if q[0] == wezel and q[1] == mat][0][3]; T = gpt.akc(g["attributes"]["POSITION"]).astype(float)[gpt.akc(g["indices"]).ravel().reshape(-1, 3)]
        n = np.array(n if n else (np.cos(np.radians(30)), 0, .5), float); k = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]); l = np.linalg.norm(k, axis=1); T = T[k @ n > .999 * l]
        r = np.cross([0, 1., 0], n); r /= np.linalg.norm(r); u = np.cross(n, r); d = T @ n; A = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]) @ n
        z = np.round(d.mean(1), 4); najw = max(np.unique(z), key=lambda q: A[z == q].sum()); T = T[z == najw].reshape(-1, 3); sr = (T.min(0) + T.max(0)) / 2; sr += (najw - sr @ n) * n
        L = kwadrat(w, h); print(f"  tabliczka {wezel}: środek {sr.round(3)}, lico {np.ptp(T @ r):.3f} × {np.ptp(T @ u):.3f}")
        dodaj((sr, n, r, u), L, np.stack([x + (L[..., 0] / w + .5) * rw * PPM, y + (.5 - L[..., 1] / h) * rh * PPM], -1), NAD)
    return tuple(np.concatenate(q).reshape(-1, k).astype(np.float32) for q, k in ((V, 3), (N, 3), (U, 2)))


def przytnij(gpt):
    st = Glb(STARY); G = st.g; pis = Pisarz(); zajete = {n["name"] for n in gpt.g["nodes"]}; swiat = {id(p): (w, m, M) for w, m, M, p in siatki(st)}; przed = po = 0
    mesze, bity = [], {}
    for n in G["nodes"]:
        if "mesh" not in n: continue
        pr = []
        for p in G["meshes"][n.pop("mesh")]["primitives"]:
            w, m, M = swiat[id(p)]; P = st.akc(p["attributes"]["POSITION"]); I = st.akc(p["indices"]).ravel().reshape(-1, 3); inne = {k: st.akc(a) for k, a in p["attributes"].items() if k != "POSITION"}
            z = zostaje(w, m, *klocki(P @ M[:3, :3].T + M[:3, 3], I)); przed += len(I); I = I[z]
            if m == "BOM_panele" and w.startswith("STATIC"):
                assert np.allclose(M, np.eye(4)); V, N, U = napisy(gpt); I = np.concatenate([I, np.arange(len(V)).reshape(-1, 3) + len(P)])
                P = np.concatenate([P, V]); inne["NORMAL"] = np.concatenate([inne["NORMAL"], N]); inne["TEXCOORD_0"] = np.concatenate([inne["TEXCOORD_0"], U])
            if not len(I): continue
            po += len(I); P, I, inne = zwin(P, I, inne); a = {"POSITION": pis.tab(P, "VEC3")}
            for k, v in inne.items(): a[k] = pis.tab(v, "VEC%d" % v.shape[1])
            pr.append({"attributes": a, "indices": pis.tab(I.astype(np.uint32).reshape(-1, 1), "SCALAR", 34963), "material": p["material"]})
        if pr: n["mesh"] = len(mesze); mesze.append({"name": n["name"], "primitives": pr})
    # węzły, które ma już model GPT, i puste gałęzie wypadają
    N = G["nodes"]; zyje = {}
    def ok(i):
        dz = [c for c in N[i].get("children", []) if ok(c)]; N[i]["children"] = dz
        zyje[i] = N[i]["name"] not in zajete and ("mesh" in N[i] or bool(dz) or any(k in N[i]["name"] for k in NORDEN)); return zyje[i]
    korz = [i for i in G["scenes"][0]["nodes"] if ok(i)]; nr = {}
    for i in range(len(N)):
        if zyje.get(i): nr[i] = len(nr)
    for i in nr:
        N[i]["children"] = [nr[c] for c in N[i]["children"]]
        if not N[i]["children"]: del N[i]["children"]
    G["nodes"] = [N[i] for i in nr]; G["scenes"][0]["nodes"] = [nr[i] for i in korz]; G["meshes"] = mesze
    uz = sorted({p["material"] for m in mesze for p in m["primitives"]}); G["materials"] = [G["materials"][i] for i in uz]
    for m in mesze:
        for p in m["primitives"]: p["material"] = uz.index(p["material"])
    G["images"] = [{**{k: v for k, v in im.items() if k != "bufferView"}, "bufferView": pis.bajty(st.obraz(i))} for i, im in enumerate(G.get("images", []))]
    zostaly = {n["name"] for n in G["nodes"]}; assert not zostaly & zajete, zostaly & zajete
    pis.zapisz(G, STARY); print(f"STATION_BOMBARDIER.glb: trójkąty {przed} → {po}, węzły {len(N)} → {len(nr)}")


if __name__ == "__main__":
    if len(sys.argv) > 1:
        g = Glb(sys.argv[1])
        for n in g.g["nodes"]:
            if n["name"] == "SZYBY_BOM":
                for p in g.g["meshes"][n["mesh"]]["primitives"]: p["attributes"].pop("COLOR_0", None)
        d = open(sys.argv[1], "rb").read(); n = int.from_bytes(d[12:16], "little"); j = json.dumps(g.g, ensure_ascii=False, separators=(",", ":")).encode(); assert len(j) <= n
        open(NOWY, "wb").write(d[:20] + j.ljust(n) + d[20 + n:])
    przytnij(Glb(NOWY))
