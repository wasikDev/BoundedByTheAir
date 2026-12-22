"""Ciało i twarze załogi: siatka bazowa MakeHuman (zasoby CC0) + cele kształtu. Tylko numpy; Blender dostaje gotowe tablice.

Układ wyjściowy (Blender, Z w górę): metry, stopy w z=0, przód +Y (po eksporcie glTF: przód −Z, jak w grze), lewa strona −X."""
import os, json, functools
import numpy as np

MH = os.environ.get("MH_DANE", "/tmp/net/mh")
WZROST = 1.75   # przeciętny lotnik; oczy wychodzą ok. 1,62–1,64 m (audyt skali 2026-12-14)

# twarze: (wiek 0..1 w stronę „old”, mięśnie, waga, lista celów)
def lp(n, w): g, x = n.split("/"); return [(f"{g}/l-{x}", w), (f"{g}/r-{x}", w)]
TWARZE = {
    "A": dict(wiek=0.10, miesnie=0.35, waga=0.05, cele=[("head/head-rectangular", .55), ("nose/nose-hump-incr", .35), ("chin/chin-width-incr", .35), ("chin/chin-cleft-incr", .5), ("eyebrows/eyebrows-trans-down", .35)] + lp("cheek/cheek-bones-incr", .35)),
    "B": dict(wiek=0.0, miesnie=0.10, waga=-0.30, cele=[("head/head-oval", .6), ("nose/nose-point-up", .4), ("nose/nose-curve-concave", .35), ("head/head-age-decr", .35), ("chin/chin-width-decr", .3)] + lp("ears/ear-wing-incr", .7) + lp("ears/ear-scale-incr", .25)),
    "C": dict(wiek=0.28, miesnie=0.45, waga=0.35, cele=[("head/head-square", .6), ("nose/nose-volume-incr", .4), ("nose/nose-scale-horiz-incr", .35), ("chin/chin-bones-incr", .5), ("neck/neck-scale-horiz-incr", .4), ("eyebrows/eyebrows-trans-forward", .4)] + lp("cheek/cheek-volume-incr", .3) + lp("eyes/eye-eyefold-down", .3)),
    "D": dict(wiek=0.05, miesnie=0.25, waga=-0.10, cele=[("head/head-diamond", .5), ("nose/nose-greek-incr", .4), ("nose/nose-scale-vert-incr", .35), ("chin/chin-prominent-incr", .3), ("mouth/mouth-scale-horiz-incr", .4)] + lp("cheek/cheek-volume-decr", .5) + lp("eyes/eye-scale-decr", .25)),
}

@functools.lru_cache(None)
def baza():
    v, vt, grupy = [], [], {}
    g = None
    for l in open(f"{MH}/base.obj"):
        p = l.split()
        if not p: continue
        if p[0] == "v": v.append([float(x) for x in p[1:4]])
        elif p[0] == "vt": vt.append([float(x) for x in p[1:3]])
        elif p[0] == "g": g = p[1]
        elif p[0] == "f":
            q = [x.split("/") for x in p[1:]]
            grupy.setdefault(g, []).append(([int(x[0]) - 1 for x in q], [int(x[1]) - 1 for x in q]))
    return np.array(v), np.array(vt), grupy

@functools.lru_cache(None)
def cel(nazwa):
    d = [l.split() for l in open(f"{MH}/targets/{nazwa}.target") if l.strip() and l[0] != "#"]
    return (np.array([int(x[0]) for x in d], int), np.array([[float(y) for y in x[1:4]] for x in d]).reshape(-1, 3))

def ksztalt(twarz=None, neutral=False):
    """Wierzchołki całej siatki (z pomocniczymi) w układzie MakeHuman [dm] i skala/przesunięcie do metrów."""
    v = baza()[0].copy()
    t = TWARZE[twarz] if twarz else dict(wiek=0.05, miesnie=0.25, waga=0.0, cele=[])
    def dodaj(n, w):
        i, d = cel(n); v[i] += d * w
    for wiek, a in (("young", 1 - t["wiek"]), ("old", t["wiek"])):
        if a <= 0: continue
        dodaj(f"macrodetails/caucasian-male-{wiek}", a)
        m = t["miesnie"]; w = t["waga"]
        for mn, mw in (("averagemuscle", 1 - m), ("maxmuscle", m)):
            for wn, ww in (("averageweight", 1 - abs(w)), ("maxweight" if w > 0 else "minweight", abs(w))):
                if mw * ww > 0: dodaj(f"macrodetails/universal-male-{wiek}-{mn}-{wn}", a * mw * ww)
    for n, w in t["cele"]: dodaj(n, w)
    return v

def do_metrow(v):
    cialo = np.unique([i for f, _ in baza()[2]["body"] for i in f])
    y0, y1 = v[cialo, 1].min(), v[cialo, 1].max()
    s = WZROST / (y1 - y0)
    return np.stack([-v[:, 0] * s, v[:, 2] * s, (v[:, 1] - y0) * s], 1)

@functools.lru_cache(None)
def stawy_def():
    r = json.load(open(f"{MH}/rigs/default.mhskel"))
    return r

def staw(v, nazwa_kosci, koniec="head"):
    r = stawy_def(); b = r["bones"][nazwa_kosci]
    return v[r["joints"][b[koniec]]].mean(0)

@functools.lru_cache(None)
def wagi_mh():
    return json.load(open(f"{MH}/rigs/default_weights.mhw"))["weights"]

if __name__ == "__main__":
    for t in (None, *TWARZE):
        v = do_metrow(ksztalt(t))
        print(t, {k: np.round(staw(v, k), 3).tolist() for k in ("head", "eye.L", "neck01", "upperarm01.L", "lowerarm01.L", "wrist.L", "upperleg01.L", "lowerleg01.L", "foot.L", "spine05", "root", "clavicle.L")})
