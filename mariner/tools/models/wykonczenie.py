"""Wykończenie osprzętu kokpitu: cienie w zakamarkach, wytarte krawędzie, brud, zarysowania i faktura farby (uwaga usera z 2026-12-27:
skrzynki pulpitu odstają jakością od reszty). Ta sama metoda co przy stanowisku radia (radio_v3.py), bez Blendera.

- zacienienie liczone promieniami z całego osprzętu i kokpitu: w kolorze wierzchołków, a na panelach z napisami w samej teksturze,
- farba wytarta tylko na wypukłych fazach blach (nierówno, według szumu), na panelach przy brzegach, wkrętach i gałkach,
- jeden kafelek 120 mm: kolor (plamy, rysy), szorstkość i normalne marszczonej farby.
Siła efektów jest dobrana na oko. Potrzebny pakiet embreex (pip install embreex).
"""
import numpy as np
from PIL import Image

KAFEL, NK = 120., 1024      # kafelek farby [mm], [px]


# ------------------------------------------------------------------ szum
def szum(n, okres, ziarno, m=None):
    """bezszwowy szum 0…1 o równym rozkładzie; okres w pikselach"""
    m = m or n; q = np.random.default_rng(ziarno).standard_normal((n, m)); fy, fx = np.fft.fftfreq(n)[:, None], np.fft.fftfreq(m)[None]
    q = np.real(np.fft.ifft2(np.fft.fft2(q) * np.exp(-(fy ** 2 + fx ** 2) * (okres * 1.6) ** 2))); return (np.argsort(np.argsort(q.ravel())) / (n * m)).reshape(n, m)

def szum3(P, okres, ziarno=0):
    """gładki szum 0…1 w punktach przestrzeni (okres w tych samych jednostkach co P)"""
    r = np.random.default_rng(ziarno); w = np.zeros(len(P))
    for _ in range(14): k = r.normal(size=3); k *= 2 * np.pi / okres * r.uniform(.6, 1.7) / np.linalg.norm(k); w += np.sin(P @ k + r.uniform(0, 6.28))
    return np.clip(.5 + w / 9.5, 0, 1)


# ------------------------------------------------------------------ promienie
class Promienie:
    def __init__(s, tr):
        from embreex import rtcore_scene as rs
        from embreex.mesh_construction import TriangleMesh
        s.sc = rs.EmbreeScene(); s.m = TriangleMesh(s.sc, tr.astype(np.float32))

    def zacienienie(s, P, N, ile=48, zasieg=.07, odsun=.0004):
        """udział odsłoniętej półkuli (waga cos), z zanikiem na odległość zasieg [m]"""
        w = np.zeros(len(P)); i = np.arange(ile) + .5; r = np.sqrt(i / ile); f = i * 2.399963; h = np.c_[r * np.cos(f), r * np.sin(f), np.sqrt(1 - r * r)]
        a = np.where(np.abs(N[:, :1]) < .8, [[1., 0, 0]], [[0, 1., 0]]); t = np.cross(N, a); t /= np.maximum(np.linalg.norm(t, axis=1, keepdims=True), 1e-9); b = np.cross(N, t)
        o = (P + N * odsun).astype(np.float32)
        for q in h:
            k = s.sc.run(o, (t * q[0] + b * q[1] + N * q[2]).astype(np.float32), query="DISTANCE"); w += np.where((k > 0) & (k < zasieg), (np.clip(k, 0, zasieg) / zasieg) ** .7, 1.)
        return w / ile


# ------------------------------------------------------------------ bryły
def zageszcz(T, V, dl):
    """dzieli trójkąty o krawędziach dłuższych niż dl; krawędź tnie się według długości, więc sąsiad dzieli się tak samo"""
    for _ in range(8):
        e = np.linalg.norm(T - np.roll(T, -1, 1), axis=2) > dl; n = e.sum(1)
        if not n.any(): break
        wy = [(T[n == 0], V[n == 0])]
        for ile in (1, 2, 3):
            for s in range(3 if ile < 3 else 1):
                E_ = np.roll(e, -s, 1); q = (n == ile) & (E_[:, 0] if ile == 1 else ~E_[:, 2] if ile == 2 else True)
                if not q.any(): continue
                t = [np.roll(X[q], -s, 1) for X in (T, V)]; m = [(X + np.roll(X, -1, 1)) / 2 for X in t]
                for w in {1: ("a x c", "x b c"), 2: ("a x c", "x y c", "x b y"), 3: ("a x z", "x b y", "z y c", "x y z")}[ile]:
                    wy.append(tuple(np.stack([{"a": X[:, 0], "b": X[:, 1], "c": X[:, 2], "x": M[:, 0], "y": M[:, 1], "z": M[:, 2]}[k] for k in w.split()], 1) for X, M in zip(t, m)))
        T, V = (np.concatenate(x) for x in zip(*wy))
    V[..., :3] /= np.maximum(np.linalg.norm(V[..., :3], axis=2, keepdims=True), 1e-9); return T, V

def waskie(T):
    """trójkąty ścianek węższych niż 4 mm; szerokość liczy się z całej płaskiej ścianki, bo wachlarz trójkątów na dużej płycie też ma wąskie"""
    n = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]); pole = np.linalg.norm(n, axis=1); n = n / np.maximum(pole, 1e-9)[:, None]; pole = pole / 2
    _, g = np.unique(np.round(np.c_[n * 40, (n * T.mean(1)).sum(1) * 4]), axis=0, return_inverse=True); g = g.ravel(); S = np.bincount(g, pole); a, b = np.full((len(S), 3), 9e9), np.full((len(S), 3), -9e9)
    np.minimum.at(a, g, T.min(1)); np.maximum.at(b, g, T.max(1)); return (S / np.maximum(np.linalg.norm(b - a, axis=1), 1e-9) < 4)[g]

def wypukle(T):
    """rogi leżące na wypukłych krawędziach"""
    n = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]); pole = np.linalg.norm(n, axis=1); naj = np.linalg.norm(T - np.roll(T, -1, 1), axis=2).max(1)
    _, u = np.unique(np.round(T.reshape(-1, 3), 2), axis=0, return_inverse=True); u3 = u.reshape(-1, 3); w = np.zeros((u3.max() + 1, 3)); [np.add.at(w, u3[:, i], n) for i in range(3)]
    w /= np.maximum(np.linalg.norm(w, axis=1, keepdims=True), 1e-9); c = T.mean(1); s = np.zeros(len(w)); ile = np.zeros(len(w))
    for i in range(3): np.add.at(s, u3[:, i], ((T[:, i] - c) * w[u3[:, i]]).sum(1) / np.maximum(naj, 1e-6) * pole); np.add.at(ile, u3[:, i], pole)
    return (s / np.maximum(ile, 1e-9) > .015)[u3]

def zapas(farba): return float(np.clip(.42 / max(farba), 1, 7))      # ile razy krawędź może być jaśniejsza od lakieru

def wierzcholki(T, V, M, pr, farba, staly):
    """zwraca (T, V, kolor 0…1 na rogach); farba = kolor liniowy lakieru albo None dla metali, gumy i szkła"""
    V = np.concatenate([V, np.repeat(waskie(T)[:, None, None], 3, 1)], 2)
    if staly and farba is not None: T, V = zageszcz(T, V, 16 if np.ptp(T.reshape(-1, 3), 0).max() < 500 else 26)
    f = V[..., 3] > .5; V = V[..., :3]; P = T.reshape(-1, 3); _, i0, inv = np.unique(np.round(np.c_[P * 20, V.reshape(-1, 3) * 40]), axis=0, return_index=True, return_inverse=True)
    W = (P[i0] / 1000) @ M[:3, :3].T + M[:3, 3]; N = V.reshape(-1, 3)[i0] @ M[:3, :3].T; s = pr.zacienienie(W, N)[inv.ravel()].reshape(-1, 3); c = .22 + .78 * np.clip(s * 1.08, 0, 1) ** 1.35
    if farba is None: return T, V, c
    k = zapas(farba); f = f & wypukle(T); g = szum3(P, 26).reshape(-1, 3) * .6 + szum3(P, 9, 1).reshape(-1, 3) * .4; z = np.where(f, np.clip((g - .40) * 3.2, 0, 1) * .85, 0)
    return T, V, c / k * (1 - z) + z * np.minimum(1, c * 1.1)


# ------------------------------------------------------------------ kafelek farby
def rysy(n, ile, ziarno, dl=(20, 160)):
    from PIL import ImageDraw
    r = np.random.default_rng(ziarno); im = Image.new("L", (n, n)); d = ImageDraw.Draw(im)
    for _ in range(ile):
        x, y = r.uniform(0, n, 2); k = r.uniform(0, np.pi); l = r.uniform(*dl); j = int(r.uniform(60, 255)); q = np.linspace(0, 1, 6); g = r.normal(0, .05)
        w = np.c_[x + l * q * np.cos(k + g * q), y + l * q * np.sin(k + g * q)]
        for a in (-n, 0, n):
            for b in (-n, 0, n): d.line([tuple(p) for p in w + [a, b]], fill=j, width=1)
    return np.asarray(im) / 255.

def kafelek(faktura):
    """(kolor, ORM, normalne) farby marszczonej; faktura = mapa normalnych 256 px na 30 mm"""
    s1, s2, s3 = szum(NK, 170, 1), szum(NK, 40, 2), szum(NK, 5, 3); r = rysy(NK, 46, 4); odpr = np.clip((s3 - .985) * 90, 0, 1) * np.clip(s2 * 3 - 1.6, 0, 1); m = np.clip(r * .55 * (s2 > .3) + odpr, 0, 1)
    f = (.86 + .14 * np.clip(s1 * 1.2, 0, 1)) * (.95 + .05 * s2) * (.95 + .05 * s3); kol = np.stack([f, f * (.985 + .015 * s1), f * (.94 + .06 * s1)], -1); kol = kol + (1 - kol) * m[..., None]
    sz = .80 + .20 * s1 - .16 * np.clip(s2 * 1.6 - .8, 0, 1) - .25 * m; orm = np.stack([np.ones_like(sz), sz, .5 + 0 * sz], -1)
    return kol, orm, np.tile(np.asarray(faktura), (4, 4, 1))

def obraz(a): return Image.fromarray(np.uint8(np.clip(a, 0, 1) * 255 + .5))


# ------------------------------------------------------------------ panele z napisami
def na(q, w, h): return np.asarray(Image.fromarray(q.astype(np.float32)).resize((w, h), Image.BILINEAR))

def atlas(A, plyty, pr, galki, wkrety, px):
    """A = atlas RGB; plyty = [(T w metrach, UV)]; galki, wkrety = [(punkt [m], promień [m])]; px = piksele na mm. Zwraca (kolor, ORM w połowie wymiaru)."""
    a = np.asarray(A).astype(float); H, W = a.shape[:2]; wy = a.copy(); orm = np.zeros((H, W, 3), np.uint8); orm[...] = (255, 185, 0); mpp = .001 / px; n = 2048; KR = 4
    s1, s2, s3 = szum(n, 260, 11), szum(n, 60, 12), szum(n, 7, 13); r_ = rysy(n, 70, 14, (30, 260)); G = np.array([g[0] for g in galki]).reshape(-1, 3); Gr = np.array([g[1] for g in galki]); S = np.array([g[0] for g in wkrety]).reshape(-1, 3)
    for nr, (T, U) in enumerate(plyty):
        P, u = T.reshape(-1, 3), U.reshape(-1, 2); K = np.linalg.lstsq(np.c_[u, np.ones(len(u))], P, rcond=None)[0]; du, dv, p0 = K; v = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]).sum(0); v /= np.linalg.norm(v)
        x0, y0, x1, y1 = np.r_[np.floor(u.min(0) * (W, H) + .01), np.ceil(u.max(0) * (W, H) - .01)].astype(int); w, h = x1 - x0, y1 - y0
        if min(w, h) < 8: continue
        X, Y = np.meshgrid((np.arange(0, w, KR) + KR / 2 + x0) / W, (np.arange(0, h, KR) + KR / 2 + y0) / H); Q = p0 + X[..., None] * du + Y[..., None] * dv
        ao = na(pr.zacienienie(Q.reshape(-1, 3), np.tile(v, (X.size, 1)), 40).reshape(X.shape), w, h); ix, iy = (np.arange(w) + nr * 397) % n, (np.arange(h) + nr * 811) % n; g1, g2, g3, ry = (s[np.ix_(iy, ix)] for s in (s1, s2, s3, r_))
        L = a[y0:y1, x0:x1]; tlo = np.median(L.reshape(-1, 3), 0); jasna = tlo.mean() > 100; q = p0 + ((np.arange(w) + .5 + x0) / W)[None, :, None] * du + ((np.arange(h) + .5 + y0) / H)[:, None, None] * dv
        lit = np.clip(np.abs(L - tlo).max(-1) / (90 if jasna else 170), 0, 1)
        yy, xx = np.mgrid[0:h, 0:w]; d = np.minimum.reduce([xx, w - 1 - xx, yy, h - 1 - yy]) * mpp; prog = 1.22 - .42 * np.exp(-d / .0008) - .10 * np.exp(-d / .004); tl = np.zeros((h, w)); sr = q[h // 2, w // 2]; zas = np.hypot(w, h) * mpp / 2 + .01
        for lista, rr in ((S, None), (G, Gr)):
            for j in np.flatnonzero(np.linalg.norm(lista - sr, axis=1) < zas):
                o = lista[j] - q; hh = o @ v
                if abs(np.median(hh)) > .012: continue
                r = np.linalg.norm(o - hh[..., None] * v, axis=2)
                if rr is None: prog = prog - .40 * np.exp(-((r - .0021) / .0006) ** 2)
                else: tl = np.maximum(tl, np.exp(-(np.maximum(0, r - rr[j]) / .006) ** 2) * (.3 + .7 * g2))
        f = (.30 + .70 * np.clip(ao * 1.10, 0, 1) ** 1.25) * (.86 + .14 * g1); kurz = np.clip(g1 * 1.5 - .5, 0, 1) * (.030 + .03 * g2) * np.clip(ao * 1.5 - .5, 0, 1)
        rgb = tlo * (1 - lit[..., None]) + L * lit[..., None]
        rgb = rgb * (1 - (lit * np.clip((g3 - .86) * 8, 0, 1) * np.clip(g2 * 2.4 - 1.1, 0, 1) * .55)[..., None])            # litery miejscami starte
        rgb = rgb * f[..., None] * np.stack([np.ones_like(f), .985 + .015 * f, .92 + .08 * f], -1); rgb = rgb * (1 - kurz[..., None]) + np.array([128, 122, 106.]) * kurz[..., None] * (0 if jasna else 1) + rgb * kurz[..., None] * (1 if jasna else 0)
        z = .52 * g2 + .30 * g3 + .18 * g1; m = np.clip((z - prog + .24) * 12, 0, 1); m = np.maximum(m, ry * .30 * (g2 > .45) * (1 - .6 * lit)); jas = (205 if jasna else 104) + 34 * (g3 - .5)
        rgb = rgb * (1 - m[..., None]) + np.stack([jas, jas * .99, jas * .94], -1) * m[..., None] * f[..., None] ** .5
        wy[y0:y1, x0:x1] = rgb; orm[y0:y1, x0:x1, 1] = np.clip((190 + 40 * g1 - 75 * tl - 12 * g3) * (1 - m) + 115 * m, 60, 250); orm[y0:y1, x0:x1, 2] = 170 * m
    return Image.fromarray(np.uint8(np.clip(wy, 0, 255) + .5)), Image.fromarray(orm).resize((W // 2, H // 2), Image.BOX)

def normalne_atlasu(W, H, faktura):
    """drobna marszczona farba pod nadrukiem, w połowie rozdzielczości atlasu"""
    k = np.asarray(faktura.resize((faktura.width // 2,) * 2, Image.BOX)); w, h = W // 2, H // 2; return Image.fromarray(np.tile(k, (-(-h // len(k)), -(-w // len(k)), 1))[:h, :w])
