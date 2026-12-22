"""Wyposażenie liczone z powierzchni ubrania i głowy: kołnierz, pas, kamizelka AN6519-1, buty, włosy, hełm AN-H-15, gogle, czapka, słuchawki.
Każda funkcja zwraca listę części: (nazwa_materiału, wierzchołki, ściany). Wymiary bez źródła są ocenione na oko (lista w README)."""
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from scipy.ndimage import gaussian_filter, gaussian_filter1d
import cialo
from ubrania import gladki, normalne, TAL
from scena import wytnij

def bvh(v, f): return BVHTree.FromPolygons([Vector(x) for x in v], [list(q) for q in f])

def siec(P, zam_u=False, zam_v=False):
    """Siatka punktów P[u,v,3] -> wierzchołki i czworokąty."""
    U, V = P.shape[:2]; f = []
    for i in range(U - (not zam_u)):
        for j in range(V - (not zam_v)):
            a, b = (i + 1) % U, (j + 1) % V
            f.append([i * V + j, a * V + j, a * V + b, i * V + b])
    return P.reshape(-1, 3), f

def bryla(P, N, gr, zam_u=False):
    """Dwustronna płachta o grubości gr (skalar lub [u,v]) z zamkniętymi brzegami: przekrój v idzie górą i wraca dołem."""
    gr = np.broadcast_to(np.asarray(gr, float), P.shape[:2])[..., None]
    v, f = siec(np.concatenate([P + N * gr, P[:, ::-1]], 1), zam_u=zam_u, zam_v=True)
    if not zam_u:      # zamknięte końce
        V = P.shape[1]; k = (P.shape[0] - 1) * 2 * V
        for j in range(V - 1): f += [[j, j + 1, 2 * V - 2 - j, 2 * V - 1 - j], [k + 2 * V - 1 - j, k + 2 * V - 2 - j, k + j + 1, k + j]]
    return v, f

def norm_sieci(P, zam_u=False):
    du = (np.roll(P, -1, 0) - np.roll(P, 1, 0)) if zam_u else np.gradient(P, axis=0); dv = np.gradient(P, axis=1)
    n = np.cross(du, dv); return n / np.maximum(np.linalg.norm(n, axis=2, keepdims=True), 1e-9)

def rura(pts, r, n=8, zam=False):
    pts = np.asarray(pts, float); T = (np.roll(pts, -1, 0) - np.roll(pts, 1, 0)) if zam else np.gradient(pts, axis=0)
    T /= np.linalg.norm(T, axis=1, keepdims=True); ref = np.array([.13, .05, 1.0]) if abs(T[:, 2]).mean() < .7 else np.array([1.0, 0, 0])
    A = np.cross(T, ref); A /= np.linalg.norm(A, axis=1, keepdims=True); B = np.cross(T, A)
    a = np.linspace(0, 2 * np.pi, n, endpoint=False)
    P = pts[:, None] + np.broadcast_to(np.asarray(r, float), (len(pts),))[:, None, None] * (np.cos(a)[None, :, None] * A[:, None] + np.sin(a)[None, :, None] * B[:, None])
    v, f = siec(P, zam, True)
    if not zam: f += [list(range(n))[::-1], list(range(len(v) - n, len(v)))]
    return v, f

def klocek(sr, wym, M=np.eye(3), faza=0.15):
    """Prostopadłościan ze ściętymi krawędziami; M = kolumny osi."""
    w = np.asarray(wym) / 2; c = min(w) * faza * 2; v = []
    for z in (-1, 1):
        for k, s in ((0, w[2] - c), (c, w[2])):
            pass
    pr = lambda dx, dy: [(-dx + c, -dy), (dx - c, -dy), (dx, -dy + c), (dx, dy - c), (dx - c, dy), (-dx + c, dy), (-dx, dy - c), (-dx, -dy + c)]
    P = np.array([[(*p, z) for p in pr(w[0] - i, w[1] - i)] for z, i in ((-w[2], c), (-w[2] + c, 0), (w[2] - c, 0), (w[2], c))])
    vv, f = siec(P, zam_v=True); f = [q[::-1] for q in f] + [list(range(8))[::-1], list(range(24, 32))]
    return vv @ np.asarray(M).T + np.asarray(sr), f

def obrot(profil, sr, M, n=20):
    """Bryła obrotowa: profil [(r,h)] wokół 3. kolumny M."""
    a = np.linspace(0, 2 * np.pi, n, endpoint=False)
    P = np.array([[(r * np.cos(t), r * np.sin(t), h) for t in a] for r, h in profil]); v, f = siec(P, zam_v=True)
    return v @ np.asarray(M).T + np.asarray(sr), [q[::-1] for q in f]

def baza_osi(n, gora=(0, 0, 1)):
    n = np.asarray(n, float); n = n / np.linalg.norm(n); x = np.cross(gora, n); x /= np.linalg.norm(x); return np.stack([x, np.cross(n, x), n], 1)

# ---------------- głowa ----------------
SR = np.array([0, 0.055, 1.655])     # środek układu biegunowego głowy
def promien_glowy(twarze, nth=96, nph=40, ph0=-50):
    """R[θ,φ]: θ od przodu w lewo (−X), φ elewacja [°]; największy z podanych twarzy (nakrycia pasują na każdą)."""
    th = np.linspace(0, 360, nth, endpoint=False); ph = np.linspace(ph0, 90, nph); R = np.zeros((nth, nph))
    for t in twarze:
        v = cialo.do_metrow(cialo.ksztalt(t)); vv, f, _, _ = wytnij(v, [q for q in cialo.baza()[2]["body"] if v[q[0]][:, 2].min() > 1.455]); B = bvh(vv, f)
        for i, a in enumerate(np.radians(th)):
            for j, e in enumerate(np.radians(ph)):
                d = np.array([-np.sin(a) * np.cos(e), np.cos(a) * np.cos(e), np.sin(e)])
                h = B.ray_cast(Vector(SR + d * 0.3), Vector(-d), 0.3)
                R[i, j] = max(R[i, j], 0.3 - h[3] if h[0] else 0.05)
    return th, ph, R

class Glowa:
    def __init__(self, twarze):
        self.th, self.ph, R = promien_glowy(twarze)
        self.R0 = R; self.R = gaussian_filter(R, (2.2, 1.2), mode=("wrap", "nearest"))
    def r(self, th, ph, gladko=True):
        from scipy.ndimage import map_coordinates
        i = (np.asarray(th) % 360) / 360 * len(self.th); j = (np.asarray(ph) - self.ph[0]) / (self.ph[-1] - self.ph[0]) * (len(self.ph) - 1)
        R = self.R if gladko else self.R0
        return map_coordinates(np.concatenate([R, R[:1]], 0), [i, np.broadcast_to(j, i.shape)], order=1, mode="nearest")
    def p(self, th, ph, dr=0.0, gladko=True):
        a, e = np.radians(th), np.radians(ph); d = np.stack([-np.sin(a) * np.cos(e), np.cos(a) * np.cos(e), np.sin(e) * np.ones_like(a)], -1)
        return SR + d * (self.r(th, ph, gladko) + dr)[..., None]
    def czasza(self, dol, dr, nu=64, nv=14, zawin=0.004, gora=90):
        """Czasza od linii dol(θ) do ciemienia; dr(θ,t) odsunięcie, t=0 u dołu."""
        th = np.linspace(0, 360, nu, endpoint=False); t = np.linspace(0, 1, nv) ** 0.9
        TH, T = np.meshgrid(th, t, indexing="ij"); D = np.array([dol(x if x <= 180 else 360 - x) for x in th])[:, None]
        P = self.p(TH, D + (gora - 0.8 - D) * T, dr(np.minimum(TH, 360 - TH), T))
        w = self.p(th[:, None], D, -0.004)       # zawinięty brzeg
        P = np.concatenate([w, P], 1)
        v, f = siec(P, zam_u=True); n = P.shape[1]
        v = np.vstack([v, P[:, -1].mean(0)]); f = [q[::-1] for q in f] + [[((i + 1) % nu) * n + n - 1, i * n + n - 1, len(v) - 1][::1] for i in range(nu)]
        return v, [q[::-1] for q in f]

def interp(xs, ys): return lambda x: float(np.interp(x, xs, ys))
def _sin(xs, ys):
    from scipy.interpolate import PchipInterpolator; q = PchipInterpolator(xs, ys); return lambda x: float(q(x))

def wlosy(G):
    linia = _sin([0, 30, 48, 62, 75, 88, 100, 115, 140, 180], [39, 38, 33, 14, -8, 8, 10, -14, -34, -38])
    return [("Wlosy", *G.czasza(linia, lambda th, t: 0.0025 + 0.007 * gladki(t, 0.02, 0.5) + 0.004 * gladki(t, .4, .9), 72, 14))]

def czapka(G, kolor="Czapka"):
    """Czapka z krótkim daszkiem, sześć klinów (typ używany przez obsługę i załogi)."""
    linia = _sin([0, 60, 90, 120, 180], [31, 26, 20, 14, 6])
    v, f = G.czasza(linia, lambda th, t: 0.007 + 0.013 * np.sin(np.pi * np.clip(t, 0, 1)) + 0.012 * np.exp(-(th / 50) ** 2) * np.sin(np.pi * np.clip(t * 1.1, 0, 1)) , 72, 14)
    # daszek
    u = np.linspace(-62, 62, 25); w = np.linspace(0, 1, 7); U, W = np.meshgrid(u, w, indexing="ij")
    b = G.p(u, np.array([linia(abs(x)) for x in u]) + 1.5, 0.006); dl = 0.066 * np.sqrt(np.clip(1 - (u / 63) ** 2, 0, 1)) ** 0.8
    P = b[:, None] + (W * dl[:, None])[..., None] * np.array([0, 1.0, 0]) + np.stack([0 * U, 0 * U, -0.30 * W * dl[:, None] - 0.016 * W * (U / 62) ** 2], -1)
    N = norm_sieci(P); N = N * np.sign(N[..., 2:3])
    gz = (*G.p(np.array([0.]), 89.0, 0.021)[0],)
    guz = obrot([(0.001, .004), (.005, .003), (.007, 0), (.007, -.004)], gz, np.eye(3), 10)
    return [(kolor, v, f), (kolor, *bryla(P, N, 0.003)), (kolor, *guz)]

def helm(G):
    """Letni hełm AN-H-15: khaki bawełna, skórzane wzmocnienia i pasek podbródkowy, czarne gumowe osłony słuchawek."""
    linia = _sin([0, 35, 55, 70, 82, 95, 115, 145, 180], [35, 33, 20, -4, -27, -33, -34, -36, -36])
    cz = [("Helm", *G.czasza(linia, lambda th, t: 0.005 + 0.003 * gladki(t, 0, .15), 80, 18))]
    # szew środkowy i pasy skórzane na obwodzie
    for d in (-9, 9):
        e = np.linspace(37, 143, 24); p = np.array([G.p(np.array([0. if x < 90 else 180.]), min(x, 180 - x), 0.0085)[0] + [d * .0022, 0, 0] for x in e]); cz.append(("Helm", *rura(p, 0.0016, 5)))
    for s in (1, -1):
        c = G.p(np.array([s * 88.]), -4., 0.004)[0]; M = baza_osi([-s, 0.06, 0.0])
        cz.append(("Guma", *obrot([(.040, -.012), (.043, .002), (.041, .013), (.033, .021), (.018, .025), (.016, .021), (.001, .021)], c, M, 24)))
    # pasek pod brodą
    a = np.linspace(-1, 1, 25); k = G.p(np.array([78.]), -24., 0.006)[0]; k2 = k * [-1, 1, 1]; dol = min(G.p(np.array([0.]), -50., 0)[0][2], 1.545)
    p = np.array([[k[0] * x * -1 * (1 if True else 1), k[1] - 0.028 * (1 - abs(x) ** 3) * 0 + 0.012 * (1 - x * x), dol - .004 + (k[2] - dol) * abs(x) ** 3.2] for x in a])
    szer = np.array([0, 1.0, 0]) * 0.009; P = np.stack([p - szer, p, p + szer], 1); N = norm_sieci(P); mid = p.mean(0); N *= np.sign(((P - [0, k[1], dol + .07]) * N).sum(-1, keepdims=True))
    cz.append(("Skora", *bryla(P, N, 0.002)))
    return cz

def gogle(G, th_ph=(0, 42)):
    """Gogle AN6530 podniesione na czoło: dwie metalowe oprawy na gumie, zielonkawe szkła, taśma."""
    cz = []; e0 = th_ph[1]
    for s in (1, -1):
        c = G.p(np.array([s * 16.5]), e0, 0.022)[0]; n = c - SR; n = n + np.array([0, 0.05, -0.01]); M = baza_osi(n)
        a = np.linspace(0, 2 * np.pi, 32, endpoint=False); x = 0.030 * np.cos(a); y = 0.0215 * np.sin(a) * (1 + 0.10 * np.cos(a) * s) - 0.003 * np.cos(2 * a)
        ob = np.stack([x, y], 1); L = lambda k, h: np.concatenate([ob * k, np.full((32, 1), h)], 1) @ M.T + c
        v, f = siec(np.array([L(1.18, -.016), L(1.14, -.002), L(1.04, .002)]), zam_v=True); cz.append(("Guma", v, [q[::-1] for q in f]))
        cz.append(("Metal", *rura(L(1.03, .003), 0.0030, 8, True)))
        g = np.vstack([L(1.0, .003), [M @ [0, 0, .006] + c]]); cz.append(("Szklo", g, [[i, (i + 1) % 32, 32] for i in range(32)]))
    cz.append(("Metal", *rura([G.p(np.array([4.5]), e0, .026)[0], G.p(np.array([0.]), e0, .029)[0], G.p(np.array([-4.5]), e0, .026)[0]], .003, 8)))
    th = np.linspace(33, 327, 48); el = np.interp(np.minimum(th, 360 - th), [33, 90, 180], [e0 - 2, 34, 20]); P = np.stack([G.p(th, el + d, .0105) for d in (-4.5, 0, 4.5)], 1); N = norm_sieci(P); N *= np.sign(((P - SR) * N).sum(-1, keepdims=True))
    cz.append(("Tasma", *bryla(P, N, 0.002)))
    return cz

def sluchawki(G, na_czapce=True):
    """Zestaw słuchawkowy marynarki: stalowy pałąk w skórze, dwa czarne odbiorniki z poduszkami."""
    cz = []; dr = 0.026 if na_czapce else 0.013; h = -3.
    e = np.concatenate([np.linspace(16, 90, 16), np.linspace(90, 16, 16)[1:]]); th = np.r_[np.full(16, 90.), np.full(15, 270.)]
    p = np.stack([G.p(th, e, dr) + [0, d, 0] for d in (-.008, 0, .008)], 1); N = norm_sieci(p); N *= np.sign(((p - SR) * N).sum(-1, keepdims=True))
    cz.append(("Skora", *bryla(p, N, 0.003)))
    for s in (1, -1):
        c = G.p(np.array([s * 90.]), h, 0.004)[0]; M = baza_osi([-s, 0.0, 0.05])
        cz.append(("Poduszka", *obrot([(.018, -.008), (.034, -.006), (.036, .002), (.032, .008)], c, M, 24)))
        cz.append(("Bakelit", *obrot([(.030, .006), (.030, .016), (.027, .019), (.012, .021), (.001, .021)], c, M, 24)))
        g = G.p(np.array([s * 90.]), 16., dr)[0]
        for d in (-.006, .006): cz.append(("Metal", *rura([g + [0, d, .004], g + [0, d, -.012], c + M[:, 2] * .016 + [0, d * 4.8, .012]], .0016, 6)))
    c = G.p(np.array([90.]), h, 0.012)[0]    # przewód na lewe ramię
    t = np.linspace(0, 1, 14)[:, None]; B = np.array([c + [0, 0, -.03], c + [-.01, .01, -.10], [-.085, .075, 1.44], [-.085, .125, 1.33]])
    cz.append(("Guma", *rura((1 - t) ** 3 * B[0] + 3 * (1 - t) ** 2 * t * B[1] + 3 * (1 - t) * t * t * B[2] + t ** 3 * B[3], .0028, 6)))
    return cz

# ---------------- tułów ----------------
class Ubranie:
    def __init__(self, v, f): self.v, self.f, self.B = v, f, bvh(v, f)
    def poziom(self, z, th, sr=(0, 0.01), mx=0.30):
        """Promień powierzchni wokół osi pionowej na wysokości z dla kątów th (0 = przód, + w lewo)."""
        o = []
        for a, zz in zip(np.radians(th), np.broadcast_to(z, np.shape(th))):
            d = np.array([-np.sin(a), np.cos(a), 0]); h = self.B.ray_cast(Vector(np.array([*sr, zz]) + d * mx), Vector(-d), mx)
            o.append(mx - h[3] if h[0] else np.nan)
        o = np.array(o); i = np.arange(len(o)); ok = ~np.isnan(o)
        return np.interp(i, i[ok], o[ok], period=len(o)) if ok.any() else np.full(len(o), 0.12)
    def blisko(self, p, odl):
        """Punkty przyklejone do powierzchni i odsunięte o odl wzdłuż normalnej od ciała."""
        q = np.array(p, float); n = np.zeros_like(q)
        for i in np.ndindex(q.shape[:-1]):
            c, m, _, _ = self.B.find_nearest(Vector(q[i])); m = np.array(m)
            if m @ (np.array(c) - [0, 0.01, c[2]]) < 0: m = -m
            q[i], n[i] = c, m
        return q + n * np.asarray(odl)[..., None], n

def pas(U, mat="Pas", klamra=True):
    th = np.linspace(0, 360, 64, endpoint=False); r = np.max([U.poziom(TAL + d, th, mx=.24) for d in (-.012, 0, .012)], 0); r = gaussian_filter1d(r, 1.5, mode="wrap") + .003
    a = np.radians(th); P = np.stack([np.stack([-np.sin(a) * r, .01 + np.cos(a) * r, np.full(64, TAL + d)], 1) for d in (-.017, 0, .017)], 1); N = norm_sieci(P, True); N *= np.sign(((P - [0, .01, TAL]) * N).sum(-1, keepdims=True))
    cz = [(mat, *bryla(P, N, .003, True))]
    if klamra: cz.append(("Metal", *klocek([0, P[0, 1, 1] + .005, TAL], [.046, .038, .005], baza_osi([0, 1, 0]))))
    return cz

def kolnierz(U, mat, otwarty=18):
    """Wykładany kołnierz koszulowy, rozpięty pod szyją."""
    th = np.linspace(otwarty, 360 - otwarty, 56); a = np.radians(th); d = np.stack([-np.sin(a), np.cos(a), 0 * a], 1); prz = np.exp(-(np.minimum(th, 360 - th) / 55) ** 2)
    os_ = np.array([0, 0.018, 0]); brz = U.v[(np.hypot(U.v[:, 0], U.v[:, 1] - .018) < .096) & (U.v[:, 2] > 1.36)]
    bt = np.degrees(np.arctan2(-brz[:, 0], brz[:, 1] - .018)) % 360; o = np.argsort(bt)
    rr = np.interp(th, bt[o], np.hypot(brz[:, 0], brz[:, 1] - .018)[o], period=360); zz = np.interp(th, bt[o], brz[:, 2][o], period=360)
    rr = gaussian_filter1d(rr, 3); zz = gaussian_filter1d(zz, 3)
    wys = 0.030 - 0.012 * prz; pr = [(-.002, -.012, 0), (-.002, 0, 0), (-.006, .55, 0), (-.007, 1, 0), (-.002, 1.10, 0), (.004, .95, 0)]
    P = [os_ + d * (rr + x)[:, None] + np.stack([0 * a, 0 * a, zz + (z * wys if abs(z) > .1 else z)], 1) for x, z, _ in pr]
    dl = 0.034 + 0.030 * prz; k0 = P[-1]
    for t in (.35, .7, 1.0):
        q = os_ + d * (rr + .004 + dl * t)[:, None]; q[:, 2] = k0[:, 2]
        q[:, 0] *= 1 - .10 * prz * t; q = q + np.stack([0 * a, 0 * a, -wys * t], 1)
        for i in range(len(q)):
            h = U.B.ray_cast(Vector([q[i, 0], q[i, 1], 1.62]), Vector((0, 0, -1)), .5)
            z = h[0][2] + .006 if h[0] else k0[i, 2] - .05 * t
            q[i, 2] = max(z, k0[i, 2] - dl[i] * t * 1.25) if t > .5 else (z + k0[i, 2]) / 2 + .004
        P.append(q)
    P = np.stack(P, 1); P[:, 5:] = gaussian_filter1d(P[:, 5:], 1.2, axis=0); N = norm_sieci(P)
    return [(mat, *bryla(P, N, .0022))]

def z_kolnierzem(U, cz):
    """Powierzchnia ubrania razem z kołnierzem: kamizelka leży na wierzchu."""
    v, f = U.v, list(U.f)
    for _, a, b in cz: f += [[i + len(v) for i in q] for q in b]; v = np.vstack([v, a])
    return Ubranie(v, f)

def kamizelka(U):
    """Kamizelka ratunkowa AN6519-1 nienapompowana: żółty gumowany materiał, dwa płaty z przodu schodzące się na karku, pas, butle CO2, rurki."""
    # oś płata (lewa strona): od pasa w górę piersi, przez bark, do karku; szerokość; (x, y-podpowiedź, z)
    oś = np.array([[-.082, .20, 1.045], [-.086, .20, 1.12], [-.092, .20, 1.22], [-.094, .18, 1.32], [-.090, .13, 1.40], [-.082, .06, 1.455], [-.070, -.02, 1.468], [-.050, -.090, 1.462], [0, -.112, 1.452]])
    sz = np.array([.120, .150, .158, .138, .098, .078, .076, .080, .084])
    from scipy.interpolate import CubicSpline
    s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(oś, axis=0), axis=1))]; t = np.linspace(0, s[-1], 34)
    C = CubicSpline(s, oś)(t); W = np.interp(t, s, sz); W[0] *= .72; W[1] *= .93; cz = []
    T = np.gradient(C, axis=0); T /= np.linalg.norm(T, axis=1, keepdims=True)
    q, n = U.blisko(C, np.zeros(len(C))); n = gaussian_filter1d(n, 2, axis=0); n[-1] = [0, -1, .3]; n /= np.linalg.norm(n, axis=1, keepdims=True)
    B = np.cross(n, T); B /= np.linalg.norm(B, axis=1, keepdims=True)
    w = np.linspace(-1, 1, 13); G0 = q[:, None] + (w[None, :, None] * W[:, None, None] / 2) * B[:, None]
    P, N = U.blisko(G0, np.broadcast_to(.008 + .007 * gladki(np.arange(34), 7, 12)[:, None], G0.shape[:2]))
    P = gaussian_filter(P, (1.4, 1.0, 0), mode="nearest"); N = gaussian_filter(N, (2, 2, 0), mode="nearest"); N /= np.linalg.norm(N, axis=2, keepdims=True)
    P[-1, :, 0] = 0; N[-1, :, 0] = 0
    brz = np.minimum(1, 6 * np.minimum(np.arange(34), 40)[:, None] / 34 + .1)
    rng = np.random.default_rng(3); fal = gaussian_filter(rng.normal(size=(34, 13)), (1.6, 2.2)); fal /= np.abs(fal).max()
    gr = .004 + (.015 * np.sqrt(np.clip(1 - w ** 4, 0, 1))[None] + .004 * fal) * brz
    gr[:, [0, -1]] = .002
    for zn in (1, -1):
        m = np.array([zn, 1, 1]); v, f = bryla(P * m, N * m, gr); cz.append(("Kamizelka", v, f if zn == 1 else [x[::-1] for x in f]))
        # butla CO2 z dźwigienką u dołu płata i rurka ustna przy barku
        c = (P[4, 4] + N[4, 4] * .024) * m; cz.append(("Metal", *rura([c + [-.030, 0, 0], c + [.030, 0, 0]], [.0085, .0085], 12))); cz.append(("Metal", *klocek(c + [0, 0, -.012], [.018, .014, .020])))
        p = np.array([P[k, 3] + N[k, 3] * .020 for k in range(9, 17)]) * m; cz.append(("Guma", *rura(p, .0055, 8))); cz.append(("Metal", *rura([p[-1], p[-1] + (p[-1] - p[-2]) * 1.3], .0075, 8)))
        cz.append(("Sznurek", *rura([c + [0, .004, -.02], c + [.004, .010, -.05], c + [-.003, .010, -.085]], .0018, 5)))
    # pas parciany wokół talii nad paskiem
    th = np.linspace(0, 360, 64, endpoint=False); zz = 1.12; r = gaussian_filter1d(np.max([U.poziom(zz + d, th, mx=.26) for d in (-.01, 0, .01)], 0), 2, mode="wrap") + .006 + .017 * np.interp(np.minimum(th, 360 - th), [0, 8, 14, 45, 58, 70, 180], [0.4, .7, 1, 1, .5, 0, 0])
    a = np.radians(th); Q = np.stack([np.stack([-np.sin(a) * r, .01 + np.cos(a) * r, np.full(64, zz + d)], 1) for d in (-.013, 0, .013)], 1); M_ = norm_sieci(Q, True); M_ *= np.sign(((Q - [0, .01, zz]) * M_).sum(-1, keepdims=True))
    cz.append(("Tasma", *bryla(Q, M_, .0025, True))); cz.append(("Metal", *klocek([0, Q[0, 1, 1] + .004, zz], [.034, .034, .005], baza_osi([0, 1, 0]))))
    # torebka barwnika na prawym płacie
    c = (P[11, 6] + N[11, 6] * .026) * [-1, 1, 1]; cz.append(("Tasma", *klocek(c, [.070, .085, .014], baza_osi(N[11, 6] * [-1, 1, 1]), .3)))
    return cz

def buty():
    """Skórzane trzewiki polowe marynarki („boondockers”): zamsz na zewnątrz, gumowa podeszwa."""
    import bpy
    vb = cialo.do_metrow(cialo.ksztalt(None)); v, f, _, _ = wytnij(vb, cialo.baza()[2]["helper-tights"]); n = normalne(v, f); cz = []
    lew = [q for q in f if v[q][:, 2].max() < 0.19 and v[q][:, 0].mean() < 0]; vv, ff, st, _ = wytnij(v, [(q, q) for q in lew]); nn = n[st]
    z = vv[:, 2]; y0, y1 = vv[:, 1].min(), vv[:, 1].max(); t = (vv[:, 1] - y0) / (y1 - y0)
    vv = vv + nn * (.007 + .004 * gladki(t, .55, .9))[:, None]; vv[:, 2] = np.maximum(vv[:, 2], .002) + .012 * gladki(t, .72, 1) * gladki(.09 - z, 0, .05)
    vv[:, 1] += .012 * gladki(t, .7, 1)
    osx = np.interp(vv[:, 1], [y0, y1], [vv[vv[:, 1] < y0 + .05][:, 0].mean(), vv[vv[:, 1] > y1 - .05][:, 0].mean()]); vv[:, 0] = osx + (vv[:, 0] - osx) * np.where(z < .10, .90, .96)
    v3, f3 = _wygladz(vv, ff, 1)
    # podeszwa: obrys rzutu buta
    dol = v3[v3[:, 2] < .05]; ys = np.linspace(dol[:, 1].min() + .001, dol[:, 1].max() - .001, 22); L, Rr = [], []
    for y in ys: x = dol[np.abs(dol[:, 1] - y) < .010][:, 0]; L.append(x.min()); Rr.append(x.max())
    L, Rr = gaussian_filter1d(L, 1), gaussian_filter1d(Rr, 1); k = np.sin(np.arccos(np.clip(np.linspace(-1, 1, 22), -1, 1))) ** .45; m = (L + Rr) / 2; h = (Rr - L) / 2 * np.maximum(k, .25) + .0015
    ys = ys + np.linspace(-.005, .006, 22)
    ob = np.concatenate([np.stack([m - h, ys], 1), np.stack([m + h, ys], 1)[::-1]]); tt = (ob[:, 1] - ys[0]) / (ys[-1] - ys[0])
    gora = .014 + .012 * gladki(tt, .74, 1); dolz = -.022 + .010 * gladki(tt, .30, .36) * (1 - gladki(tt, .42, .56)) + .016 * gladki(tt, .8, 1)
    P = np.array([np.c_[ob, gora], np.c_[ob * 1.0, (gora + dolz) / 2], np.c_[ob, dolz]]); sv, sf = siec(P, zam_v=True); q = len(ob); sr_ = len(sv); sv = np.vstack([sv, [np.c_[ob, dolz].mean(0)]]); 
    for i in range(q // 2 - 1): sf.append([2 * q + i, 2 * q + i + 1, 2 * q + q - 2 - i, 2 * q + q - 1 - i])
    sf = sf; sv = sv[:sr_]
    B = bvh(v3, f3); szn = []
    for i in range(5):       # sznurowadła
        y = -.002 + .020 * i + y0 + .115; cx = m[np.argmin(abs(ys - y))]; p = []
        for x in np.linspace(-.021, .021, 6):
            hh = B.ray_cast(Vector((cx + x, y, .3)), Vector((0, 0, -1)), .4); 
            if hh[0]: p.append(np.array(hh[0]) + np.array(hh[1]) * .002)
        if len(p) > 3: szn.append(rura(p, .0019, 5))
    for zn in (1, -1):
        mm = np.array([zn, 1, 1]); od = lambda ff: ff if zn == 1 else [x[::-1] for x in ff]
        cz.append(("But", v3 * mm, od(f3))); cz.append(("Podeszwa", sv * mm, od(sf))); cz += [("Sznurek", a * mm, od(b)) for a, b in szn]
    return cz

def _wygladz(v, f, poz):
    import bpy
    from scena import siatka
    o = siatka("tmp", v, f); m = o.modifiers.new("S", "SUBSURF"); m.levels = poz
    me = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get())); co = np.empty(len(me.vertices) * 3); me.vertices.foreach_get("co", co)
    r = co.reshape(-1, 3).copy(), [list(p.vertices) for p in me.polygons]; bpy.data.objects.remove(o); return r
