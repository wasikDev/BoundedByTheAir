"""Otwierane włazy i boczne szybki pilotów → assets/samolot/WLAZY.glb (Claude, 2026-12-22).

Kadłub RC5A ma włazy tylko narysowane (pasek MAT_HATCH_SEAM), a oszklenie kabiny jest jedną siatką. Skrypt bierze z modelu gry
prawdziwe trójkąty (poszycie z UV, tafle szkła) i robi z nich ruchome części z grubością, ramą i okuciami. PBM3D_gra.glb się
nie zmienia: otwór wycinają shadery (samolot.gdshader: w_wlazie, szyby: w_szybce), granice wypisuje ten skrypt.

Źródła: SAD s. 84 (PILOT'S CANOPY: SLIDING SASH, ESCAPE HATCH CLOSED/OPEN po obu stronach; BOW BOARDING HATCH),
AN 01-35ED-1 (właz wejściowy P i kotwiczny L w dziobie, "pilot and co-pilot's escape hatches").
ZGADNIĘTE: przesuwa się przednia połowa szybki do tyłu (uchwyt modelu jest przy przedniej krawędzi), zawias włazu dachowego
na zewnętrznej krawędzi (odczyt z rysunku), włazy dziobu otwierane na zewnątrz na przednim zawiasie (okucia modelu), kąty, grubości.

Użycie: python -I wlazy.py <PBM3D_gra.glb> <WLAZY.glb>
"""
import json, os, struct, sys
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from rc5a_przekroje import wczytaj, akcesor

SZ_S = 3.68          # słupek dzielący szybkę boczną (s)
MATY = {"MAT_Hull": ([.5, .5, .5, 1], .3, .6), "WL_ziel": ([.156, .195, .068, 1], .1, .7), "WL_farba": ([.09, .12, .15, 1], .1, .6),
        "WL_alu": ([.55, .56, .57, 1], .8, .4), "WL_guma": ([.02, .02, .02, 1], 0, .9), "WL_szklo": ([.8, .9, .9, .2], 0, .05)}


class Siatka:
    def __init__(self): self.cz = {}

    def tr(self, mat, T, N=None, UV=None, TG=None):
        T = np.asarray(T, float).reshape(-1, 3, 3)
        if N is None:
            n = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]); n /= np.maximum(np.linalg.norm(n, axis=1), 1e-12)[:, None]
            N = np.repeat(n[:, None], 3, 1)
        self.cz.setdefault(mat, []).append((T, N, UV, TG))

    def quad(self, mat, a, b, c, d): self.tr(mat, [[a, b, c], [a, c, d]])

    def pudlo(self, mat, c, u, v, w):
        """prostopadłościan: środek c i trzy półosie"""
        c, u, v, w = (np.asarray(q, float) for q in (c, u, v, w))
        if np.dot(np.cross(u, v), w) < 0: w = -w
        for a, b, n in ((u, v, w), (v, w, u), (w, u, v)):
            for z in (1, -1):
                p = [c + n * z + a * i + b * j for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
                self.quad(mat, *(p if z > 0 else p[::-1]))

    def pret(self, mat, a, b, r, n=10):
        a, b = np.asarray(a, float), np.asarray(b, float); d = (b - a) / np.linalg.norm(b - a)
        u = np.cross(d, [0, 1, 0] if abs(d[1]) < .9 else [1, 0, 0]); u /= np.linalg.norm(u); v = np.cross(d, u)
        k = [u * np.cos(t) + v * np.sin(t) for t in np.arange(n) * 2 * np.pi / n]
        for i in range(n):
            p, q = k[i], k[(i + 1) % n]
            self.tr(mat, [[a + p * r, b + q * r, b + p * r], [a + p * r, a + q * r, b + q * r]], [[p, q, p], [p, q, q]])
            self.tr(mat, [[a, a + q * r, a + p * r], [b, b + p * r, b + q * r]])

    def rama(self, mat, petla, norm, szer, g0, g1):
        """listwa wzdłuż zamkniętej pętli: szer do środka, od g0 do g1 wzdłuż normalnej"""
        P = np.asarray(petla, float); n = np.asarray(norm, float); m = len(P)
        nx, pv = np.roll(P, -1, 0), np.roll(P, 1, 0)
        t1 = nx - P; t0 = P - pv
        t1 /= np.linalg.norm(t1, axis=1)[:, None]; t0 /= np.linalg.norm(t0, axis=1)[:, None]
        sr = P.mean(0)
        w1, w0 = np.cross(n, t1), np.cross(n, t0)
        w1 /= np.linalg.norm(w1, axis=1)[:, None]; w0 /= np.linalg.norm(w0, axis=1)[:, None]
        zn = np.sign(((sr - P) * w1).sum(1).mean())
        w = zn * (w0 + w1) / np.maximum(1 + (w0 * w1).sum(1), .5)[:, None]
        A, B = P + n * g1, P + w * szer + n * g1; C, D = P + w * szer + n * g0, P + n * g0
        for i in range(m):
            j = (i + 1) % m
            for a, b in ((A, B), (B, C), (C, D), (D, A)):
                q = [a[i], a[j], b[j], b[i]]
                self.quad(mat, *(q if zn > 0 else q[::-1]))


def spoiny(P):
    _, i, u = np.unique(np.round(P, 4), axis=0, return_index=True, return_inverse=True)
    return P[i], u.ravel()


def petle(P, I):
    """pętle brzegowe siatki (lista tablic punktów)"""
    Q, u = spoiny(P); T = u[I]; T = T[(T[:, 0] != T[:, 1]) & (T[:, 1] != T[:, 2]) & (T[:, 0] != T[:, 2])]
    E = {}
    for a, b, c in T:
        for x, y in ((a, b), (b, c), (c, a)): E[(x, y)] = E.get((x, y), 0) + 1
    nast = {x: y for (x, y) in E if (y, x) not in E}
    wyn = []
    while nast:
        s = next(iter(nast)); p = [s]; k = nast.pop(s)
        while k != s and k in nast: p.append(k); k = nast.pop(k)
        wyn.append(Q[p])
    return sorted(wyn, key=len, reverse=True)


def przytnij(T, A, wiel):
    """trójkąty T (n,3,3) z atrybutami A (n,3,k) przycięte do wypukłego wielokąta (s, h)"""
    pole = sum(wiel[i][0] * wiel[(i + 1) % len(wiel)][1] - wiel[(i + 1) % len(wiel)][0] * wiel[i][1] for i in range(len(wiel)))
    if pole < 0: wiel = wiel[::-1]
    out = []
    for t, a in zip(T, A):
        W = [np.concatenate([p, q]) for p, q in zip(t, a)]
        for i in range(len(wiel)):
            a0, b0 = wiel[i], wiel[(i + 1) % len(wiel)]
            f = [(b0[0] - a0[0]) * (p[1] - a0[1]) - (b0[1] - a0[1]) * (p[2] - a0[0]) for p in W]
            N = []
            for k in range(len(W)):
                j = (k + 1) % len(W)
                if f[k] >= 0: N.append(W[k])
                if (f[k] >= 0) != (f[j] >= 0): N.append(W[k] + (W[j] - W[k]) * f[k] / (f[k] - f[j]))
            W = N
            if len(W) < 3: break
        for k in range(1, len(W) - 1): out.append([W[0], W[k], W[k + 1]])
    return np.array(out)


def otoczka(p):
    p = sorted(map(tuple, p))
    def pol(q):
        r = []
        for x in q:
            while len(r) > 1 and (r[-1][0] - r[-2][0]) * (x[1] - r[-2][1]) - (r[-1][1] - r[-2][1]) * (x[0] - r[-2][0]) <= 1e-9: r.pop()
            r.append(x)
        return r[:-1]
    return pol(p) + pol(p[::-1])


def main(wej, wyj):
    g, b = wczytaj(wej)
    def prym(wez, mat):
        n = next(x for x in g["nodes"] if x.get("name") == wez); r = []
        for p in g["meshes"][n["mesh"]]["primitives"]:
            if g["materials"][p["material"]]["name"] != mat: continue
            r.append((p, akcesor(g, b, p["indices"]).reshape(-1, 3).astype(int)))
        return r
    def A(p, n): return akcesor(g, b, p["attributes"][n]).astype(float)
    wezly = []; raport = {}

    # ---------- szkło kabiny: tafle z jednej siatki
    p, I = prym("SZYBY", "MAT_Canopy_perspex")[0]; P = A(p, "POSITION"); T = P[I]
    for st, zn in (("L", -1), ("P", 1)):
        S = T[(np.sign(T[:, :, 0].mean(1)) == zn)]; mn, mx = S.min(1), S.max(1)
        # tafla boczna: poniżej linii górnej ramy i za skośnym słupkiem
        c = S.mean(1)
        bok = (c[:, 1] < 3.782 - .148 * (c[:, 2] - 3.36)) & (c[:, 2] > 3.163 + (c[:, 1] - 3.366) * .49)
        B = S[bok]; V = B.reshape(-1, 3)
        M = np.c_[V[:, 2], V[:, 1], np.ones(len(V)), V[:, 2] ** 2, V[:, 2] * V[:, 1], V[:, 1] ** 2]
        k = np.linalg.lstsq(M, V[:, 0], rcond=None)[0]; bl = np.abs(M @ k - V[:, 0]).max()
        X = lambda s, h: float(np.dot(k, [s, h, 1, s * s, s * h, h * h]))
        raport[f"szybka_{st}_dopasowanie_mm"] = round(bl * 1000, 1)
        dol = lambda s: 3.366 + (s - 3.163) * .044 / .93; gora = lambda s: 3.768 - .148 * (s - 3.36)
        # obrys skrzydła: przód skośny jak słupek modelu, tył pionowy na SZ_S; kolejno dół, tył, góra, przód
        ob = [(s, dol(s)) for s in np.linspace(3.175, SZ_S, 6)] + [(SZ_S, h) for h in np.linspace(dol(SZ_S), gora(SZ_S), 5)[1:]] \
            + [(s, gora(s)) for s in np.linspace(SZ_S, 3.362, 5)[1:]] + [(3.175 + (h - 3.37) * .47, h) for h in np.linspace(3.765, 3.37, 5)[1:-1]]
        pt = np.array([[X(s, h), h, s] for s, h in ob])
        # normalna na zewnątrz
        e = pt.mean(0); n = np.cross(np.array([X(3.5, 3.6) - X(3.5, 3.5), .1, 0]), np.array([X(3.6, 3.55) - X(3.5, 3.55), 0, .1])); n /= np.linalg.norm(n); n *= np.sign(n[0]) * zn
        osr = np.array([X(3.45, 3.55), 3.55, 3.45]); m = Siatka()
        sr = np.array([[X(s, h), h, s] for s, h in [np.mean(ob, 0)]])[0]
        for i in range(len(pt)):
            j = (i + 1) % len(pt); q = [sr, pt[i], pt[j]]
            nn = np.cross(q[1] - q[0], q[2] - q[0]); q = q if nn @ n > 0 else [q[0], q[2], q[1]]
            m.tr("WL_szklo", [q])
        m.rama("WL_ziel", pt, n, .022, -.016, 0.001); m.rama("WL_farba", pt, n, .022, 0.001, .004)
        m.rama("WL_guma", pt - 0, n, .026, -.004, -.002)
        # uchwyt przy przedniej krawędzi (do środka kabiny), na dwóch płytkach przykręconych do ramy
        pr = lambda h: 3.175 + (h - 3.37) * .47                          # przednia krawędź skrzydła
        u1 = np.array([X(pr(3.58), 3.58) - X(pr(3.45), 3.45), .13, .13 * .47]); u1 /= np.linalg.norm(u1); u2 = np.cross(n, u1); u2 *= np.sign(u2[2])
        K = []
        for h in (3.45, 3.58):
            q = np.array([X(pr(h), h), h, pr(h)]) + u2 * .021 - n * .017; K.append(q - n * .032)
            m.pudlo("WL_ziel", q, u1 * .019, u2 * .017, n * .0015); m.pret("WL_alu", q, q - n * .032, .006); m.pret("WL_alu", q, q - n * .005, .010, 14)
            for z in (-1, 1): m.pret("WL_alu", q + u1 * .013 * z - u2 * .010, q + u1 * .013 * z - u2 * .010 - n * .003, .0032, 8)
        m.pret("WL_alu", K[0] - u1 * .006, K[1] + u1 * .006, .007, 14)
        wezly.append((f"PIV_SZYBKA_{st}", osr, m))
        ruch = np.array([X(3.87, 3.52) - X(3.47, 3.55), -.03, .40]) - n * .028
        raport[f"szybka_{st}_przesuw"] = [round(float(v), 4) for v in ruch]; raport[f"szybka_{st}_odsun"] = [round(float(v), 4) for v in -n * .028]
        # stały słupek przy tylnej połowie i prowadnice na dolnej ramie
        f = Siatka()
        s0 = np.array([X(SZ_S, dol(SZ_S)), dol(SZ_S), SZ_S]); s1 = np.array([X(SZ_S, gora(SZ_S)), gora(SZ_S), SZ_S]); d = (s1 - s0) / 2
        f.pudlo("WL_farba", (s0 + s1) / 2 + n * .003 + [0, 0, .012], d, [0, 0, .013], n * .006)
        # odbój między skośnym słupkiem oszklenia a skrzydłem: zamknięta szybka dochodzi do niego bez szpary
        q = [np.array([X(pr(h), h), h, pr(h)]) - u2 * .019 - n * .0075 for h in np.linspace(3.352, 3.785, 6)]
        for a, c_ in zip(q, q[1:]): f.pudlo("WL_ziel", (a + c_) / 2, (c_ - a) / 2, u2 * .019, n * .0085)
        for fh, dh in ((dol, -.012), (gora, .012)):
            q = [np.array([X(s, fh(s)), fh(s) + dh, s]) - n * .032 for s in np.linspace(3.40 if dh > 0 else 3.22, 4.08, 5)]
            for a, c_ in zip(q, q[1:]): f.pret("WL_alu", a, c_, .0035, 8)
        wezly.append((f"SZYBKA_SLUPEK_{st}", np.zeros(3), f))

        # ---------- właz ewakuacyjny w dachu: środkowa tafla
        D = S[(mn[:, 2] > 3.34) & (mx[:, 2] < 3.88) & (c[:, 1] > 3.782 - .148 * (c[:, 2] - 3.36))]
        pet = petle(D.reshape(-1, 3), np.arange(len(D) * 3).reshape(-1, 3))[0]
        n = np.cross(D[:, 1] - D[:, 0], D[:, 2] - D[:, 0]).sum(0); n /= np.linalg.norm(n); n = n if n[1] > 0 else -n
        zew = pet[np.abs(pet[:, 0]) > np.abs(pet[:, 0]).max() - .10]; z0, z1 = pet[:, 2].min(), pet[:, 2].max()
        k0 = min(zew, key=lambda q: q[2] - .2 * abs(q[0])); k1 = max(zew, key=lambda q: q[2] + .2 * abs(q[0]))
        os_ = (k0 + k1) / 2; kier = (k1 - k0) / np.linalg.norm(k1 - k0)
        m = Siatka(); m.tr("WL_szklo", D)
        # rama podąża za krzywizną tafli: listwa po odcinkach między sąsiednimi punktami
        cm = pet.mean(0)
        for i in range(len(pet)):
            a, c_ = pet[i], pet[(i + 1) % len(pet)]; t = c_ - a; L = np.linalg.norm(t)
            if L < 1e-4: continue
            t /= L; nl = D.mean(1); q = D[np.argmin(np.linalg.norm(nl - (a + c_) / 2, axis=1))]; ln = np.cross(q[1] - q[0], q[2] - q[0]); ln /= np.linalg.norm(ln); ln = ln if ln[1] > 0 else -ln
            w = np.cross(ln, t); w *= np.sign(w @ (cm - a))
            m.pudlo("WL_farba", (a + c_) / 2 + w * .010 + ln * .003, t * (L / 2 + .003), w * .014, ln * .004)
            m.pudlo("WL_ziel", (a + c_) / 2 + w * .010 - ln * .008, t * (L / 2 + .003), w * .012, ln * .007)
        for q in (k0 + (k1 - k0) * .2, k0 + (k1 - k0) * .8): m.pret("WL_alu", q - kier * .03, q + kier * .03, .008)
        wew = pet[np.abs(pet[:, 0]) < .05]; r = wew.mean(0) * [1, 1, 0] + [zn * .055, -.035, (z0 + z1) / 2]
        m.pudlo("WL_alu", r, [0, 0, .05], [.008, 0, 0], [0, .007, 0]); m.pret("WL_alu", r + [0, 0, .045], r + [0, .035, .045], .005); m.pret("WL_alu", r - [0, 0, .045], r + [0, .035, -.045], .005)
        wezly.append((f"PIV_WLAZ_62_{st}", os_, m)); raport[f"wlaz62_{st}"] = {"os": np.round(kier, 4).tolist(), "uchwyt": np.round(r, 3).tolist(), "s": [round(z0, 3), round(z1, 3)]}

    # ---------- włazy dziobu: płat poszycia w obrysie paska szwu
    ps, Is = prym("STATYKA", "MAT_HATCH_SEAM")[0]; Ps = A(ps, "POSITION")
    for st, zn in (("L", -1), ("P", 1)):
        w = (Ps[:, 2] < 2.2) & (np.sign(Ps[:, 0]) == zn); pw = petle(Ps, Is[w[Is].all(1)])
        def obwod(q): return np.linalg.norm(q - np.roll(q, 1, 0), axis=1).sum()
        sh = Ps[w][:, [2, 1]]; ze = np.array(otoczka(sh)); c = ze.mean(0)
        we = c + (ze - c) * (1 - .022 / np.linalg.norm(ze - c, axis=1))[:, None]
        cz, zr = [], []
        for p, I in prym("STATYKA", "MAT_Hull"):
            if "TEXCOORD_0" not in p["attributes"]: continue
            P = A(p, "POSITION"); N = A(p, "NORMAL"); U = A(p, "TEXCOORD_0")
            q = (P[I][:, :, 0] * zn > .5).all(1) & (P[I][:, :, 2].min(1) < 2.06) & (P[I][:, :, 2].max(1) > 1.38) & (P[I][:, :, 1].max(1) > 1.36) & (P[I][:, :, 1].min(1) < 2.55)
            # tylko poszycie, bez tylnej strony blachy
            q &= N[I].mean(1)[:, 0] * zn > .1
            if q.any(): cz.append(przytnij(P[I[q]], np.concatenate([N[I[q]], U[I[q]]], 2), we.tolist()))
        Z = np.concatenate([x for x in cz if len(x)])
        TP, TN, TU = Z[:, :, :3], Z[:, :, 3:6], Z[:, :, 6:8]
        pole = np.linalg.norm(np.cross(TP[:, 1] - TP[:, 0], TP[:, 2] - TP[:, 0]), axis=1).sum() / 2
        raport[f"dziob_{st}_pole"] = round(float(pole), 3)
        Q = TP.reshape(-1, 3); Mq = np.c_[Q[:, 2] ** 2, Q[:, 2] * Q[:, 1], Q[:, 1] ** 2, Q[:, 2], Q[:, 1], np.ones(len(Q))]; k = np.linalg.lstsq(Mq, Q[:, 0], rcond=None)[0]
        X = lambda s, h: float(np.dot(k, [s * s, s * h, h * h, s, h, 1]))
        n = TN.reshape(-1, 3).mean(0); n /= np.linalg.norm(n); GR = .035
        m = Siatka(); m.tr("MAT_Hull", TP, TN, TU)
        m.tr("WL_ziel", (TP - n * GR)[:, ::-1], -TN[:, ::-1])
        we3 = np.array([[X(s, h), h, s] for s, h in we])
        for i in range(len(we3)):
            a, c_ = we3[i], we3[(i + 1) % len(we3)]; q = [a, c_, c_ - n * GR, a - n * GR]
            nn = np.cross(q[1] - q[0], q[2] - q[0]); sr = we3.mean(0)
            m.quad("WL_guma", *(q if nn @ (a - sr) > 0 else q[::-1]))   # uszczelka na obwodzie
        m.rama("WL_guma", we3 - n * GR, n, .02, -.006, 0)
        for h in (1.75, 2.02, 2.29):   # żebra od środka
            a, c_ = (np.array([X(s, h), h, s]) - n * (GR + .012) for s in (1.46, 1.98)); m.pudlo("WL_ziel", (a + c_) / 2, (c_ - a) / 2, [0, .012, 0], n * .012)
        ku = np.array([X(1.945, 1.955), 1.955, 1.945])   # klamka po obu stronach
        for z, od in ((1, .012), (-1, GR + .035)):
            m.pret("WL_alu", ku, ku + n * z * (od + .008), .013); m.pudlo("WL_alu", ku + n * z * od + [0, -.06, 0], [0, .07, 0], [0, 0, .010], n * .005)
        z0 = np.array([X(1.402, 1.60), 1.60, 1.402]); z1 = np.array([X(1.402, 2.32), 2.32, 1.402]); kier = (z1 - z0) / np.linalg.norm(z1 - z0)
        for h in (1.66, 2.27):
            q = z0 + (z1 - z0) * (h - 1.6) / .72 + n * .008
            m.pret("WL_alu", q - kier * .05, q + kier * .05, .010)
            t = np.array([X(1.49, h) - X(1.402, h), 0, .088]); m.pudlo("WL_farba", q + t / 2, t / 2, kier * .028, n * .003)
        wezly.append((f"PIV_WLAZ_DZIOB_{st}", (z0 + z1) / 2, m))
        raport[f"dziob_{st}"] = {"os": np.round(kier, 4).tolist(), "obrys": np.round(ze[::4], 3).tolist()}
        f = Siatka(); zz = c + (ze - c) * (1 + .004 / np.linalg.norm(ze - c, axis=1))[:, None]
        f.rama("WL_ziel", [[X(s, h), h, s] for s, h in zz], n, .016, -.012, -.002); f.rama("WL_ziel", [[X(s, h), h, s] for s, h in zz], n, .018, -.040, -.012); f.rama("WL_guma", [[X(s, h), h, s] for s, h in zz], n, .045, -.044, -.040); f.rama("WL_ziel", [[X(s, h), h, s] for s, h in zz], n, .046, -.056, -.044)   # ościeżnica: ciemna z zewnątrz, zielona od środka
        wezly.append((f"OSCIEZNICA_DZIOB_{st}", np.zeros(3), f))

    # ---------- zapis GLB
    bin_ = bytearray(); G = {"asset": {"version": "2.0", "generator": "wlazy.py"}, "scene": 0, "scenes": [{"nodes": list(range(len(wezly)))}], "nodes": [], "meshes": [], "accessors": [], "bufferViews": [], "materials": []}
    nr = {}
    for nm, (kol, me, ro) in MATY.items():
        nr[nm] = len(nr); G["materials"].append({"name": nm, "pbrMetallicRoughness": {"baseColorFactor": kol, "metallicFactor": me, "roughnessFactor": ro}, **({"alphaMode": "BLEND", "doubleSided": True} if kol[3] < 1 else {})})
    def akc(a, typ, **kw):
        a = a.astype("<f4"); G["bufferViews"].append({"buffer": 0, "byteOffset": len(bin_), "byteLength": a.nbytes, "target": 34962}); bin_.extend(a.tobytes())
        G["accessors"].append({"bufferView": len(G["bufferViews"]) - 1, "componentType": 5126, "count": len(a), "type": typ, **kw}); return len(G["accessors"]) - 1
    ile = 0
    for nm, o, m in wezly:
        pr = []
        for mat, lst in m.cz.items():
            V = np.concatenate([x[0].reshape(-1, 3) for x in lst]) - o; N = np.concatenate([np.asarray(x[1], float).reshape(-1, 3) for x in lst]); ile += len(V) // 3
            at = {"POSITION": akc(V, "VEC3", min=V.min(0).tolist(), max=V.max(0).tolist()), "NORMAL": akc(N, "VEC3")}
            if mat == "MAT_Hull":
                U = np.concatenate([x[2].reshape(-1, 2) for x in lst]); at["TEXCOORD_0"] = akc(U, "VEC2")
                # styczne z UV (mapa normalnych kadłuba)
                v, u = V.reshape(-1, 3, 3), U.reshape(-1, 3, 2); e1, e2 = v[:, 1] - v[:, 0], v[:, 2] - v[:, 0]; d1, d2 = u[:, 1] - u[:, 0], u[:, 2] - u[:, 0]
                det = d1[:, 0] * d2[:, 1] - d2[:, 0] * d1[:, 1]; det = np.where(np.abs(det) < 1e-12, 1e-12, det)[:, None]
                t = np.repeat((e1 * d2[:, 1:] - e2 * d1[:, 1:]) / det, 3, 0); bt = np.repeat((e2 * d1[:, :1] - e1 * d2[:, :1]) / det, 3, 0)
                t -= N * (t * N).sum(1)[:, None]; t /= np.maximum(np.linalg.norm(t, axis=1), 1e-9)[:, None]
                at["TANGENT"] = akc(np.c_[t, np.where((np.cross(N, t) * bt).sum(1) < 0, -1, 1)], "VEC4")
            pr.append({"attributes": at, "material": nr[mat]})
        G["meshes"].append({"name": nm, "primitives": pr}); G["nodes"].append({"name": nm, "mesh": len(G["meshes"]) - 1, "translation": [float(v) for v in o]})
    G["buffers"] = [{"byteLength": len(bin_)}]; js = json.dumps(G).encode(); js += b" " * (-len(js) % 4)
    with open(wyj, "wb") as f:
        f.write(struct.pack("<III", 0x46546C67, 2, 28 + len(js) + len(bin_)) + struct.pack("<II", len(js), 0x4E4F534A) + js + struct.pack("<II", len(bin_), 0x004E4942) + bin_)
    print(json.dumps(raport, indent=1)); print("trójkąty:", ile)


main(*sys.argv[1:3])
