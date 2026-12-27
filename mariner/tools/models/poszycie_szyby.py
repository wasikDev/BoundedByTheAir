"""Poszycie nosa podniesione do dolnej ramy przedniej szyby (docs/SZYBA.md). Uruchamiać raz, po szyba3.py.

Dolna rama nowej szyby jest prosta i przy słupkach stoi do 7,5 cm nad dawnym, okrągłym grzbietem nosa. Skrypt unosi blachę wzdłuż ramy
i wygasza to na 0,7 m do przodu. Zmienia tylko położenia, normalne i styczne; UV zostają, więc pasują te same mapy poszycia.

Użycie: python -I poszycie_szyby.py <PBM3D_gra.glb>   (nadpisywany)
"""
import os, sys
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from szyba3 import Plik
from wykonczenie import zageszcz

ZNAK = "POSZYCIE_SZYBY"
# dolna przednia krawędź czoła ramy, zmierzona na modelu: |x|, wysokość y, położenie z, podniesienie blachy (wszystko w metrach)
RAMA = np.array([(0, 3.623, 2.487, .014), (.1, 3.623, 2.487, .024), (.2, 3.623, 2.487, .048), (.26, 3.625, 2.488, .062), (.305, 3.625, 2.488, .074), (.33, 3.619, 2.496, .072),
                 (.4, 3.591, 2.533, .057), (.45, 3.574, 2.557, .049), (.5, 3.558, 2.581, .045), (.55, 3.541, 2.607, .036), (.6, 3.523, 2.631, .024), (.64, 3.509, 2.650, .016),
                 (.68, 3.497, 2.669, .013), (.74, 3.482, 2.698, .016), (.77, 3.472, 2.708, .013), (.80, 3.45, 2.727, 0)])
PRZOD, OCZKO, GRUBOSC, ZAPAS = .70, .022, .03, .004       # droga wygaszania, najdłuższa krawędź siatki, grubość ramy (tam blacha już się chowa), zapas przycinany do ramy
# podniesienie rozmyte na boki tym mocniej, im dalej od ramy: przy słupku ostre załamanie, z przodu gładki garb
XS, SIG = np.linspace(-1, 1, 801), np.array([.008, .03, .06, .10, .15])
_g = np.exp(-(XS[:, None] - XS) ** 2 / 2 / SIG[:, None, None] ** 2); ROZM = (_g / _g.sum(2, keepdims=True)) @ np.interp(np.abs(XS), RAMA[:, 0], RAMA[:, 3] + ZAPAS * (RAMA[:, 0] < .75))


def podniesienie(P):
    odl = np.interp(np.abs(P[:, 0]), RAMA[:, 0], RAMA[:, 2]) - P[:, 2]; t = np.clip(1 - odl / PRZOD, 0, 1)
    k = np.clip(np.interp(odl, [0, .05, .15, .30, .50], range(5)), 0, 3.9999); i = k.astype(int); w = k - i
    d = np.stack([np.interp(P[:, 0], XS, r) for r in ROZM]); n = np.arange(len(P)); brzeg = np.clip((.80 - np.abs(P[:, 0])) / .06, 0, 1)
    return (d[i, n] * (1 - w) + d[i + 1, n] * w) * t * t * (3 - 2 * t) * np.where(odl > .05, brzeg, 1)


def unies(P):
    """Nowa wysokość punktów poszycia: blacha dochodzi do ramy, wchodzi w jej grubość i dalej schodzi pod nią."""
    y, z = (np.interp(np.abs(P[:, 0]), RAMA[:, 0], RAMA[:, k]) for k in (1, 2)); n = P[:, 1] + podniesienie(P); za = P[:, 2] - z
    return np.where(za > -.04, np.maximum(np.minimum(n, y - .35 * np.maximum(za - GRUBOSC, 0)), P[:, 1]), n)


def pole(P): return (np.abs(P[..., 0]) < .80) & (P[..., 1] > 3.25) & (P[..., 2] > 1.75) & (P[..., 2] < 2.80)


def przerob(A, I, gesto):
    P, N = A["POSITION"].astype(float), A["NORMAL"].astype(float); T = I.reshape(-1, 3); m = pole(P)[T].any(1)
    if not m.any(): return None
    klucze = [k for k in A if k not in ("POSITION", "NORMAL")]
    if gesto:            # dzieli tylko trójkąty w polu; na jego brzegu przesunięcie jest zerowe, więc nie powstają szczeliny
        W = np.concatenate([N] + [A[k].astype(float) for k in klucze], 1)[T[m]]; Q, W = zageszcz(P[T[m]], W, OCZKO); X, J = np.unique(np.c_[Q.reshape(-1, 3), W.reshape(-1, W.shape[2])].round(7), axis=0, return_inverse=True)
        od = len(P); P = np.vstack([P, X[:, :3]]); N = np.vstack([N, X[:, 3:6]]); k0 = 6; A = dict(A)
        for k in klucze: s = A[k].shape[1]; A[k] = np.vstack([A[k], X[:, k0:k0 + s]]); k0 += s
        T = np.vstack([T[~m], J.reshape(-1, 3) + od])
    w = pole(P); q = P[w]; h = .002; nowe = unies(q); g = [(podniesienie(q + [h * (k == 0), 0, h * (k == 2)]) - podniesienie(q - [h * (k == 0), 0, h * (k == 2)])) / (2 * h) for k in (0, 2)]
    n = N[w]; n = np.c_[n[:, 0] - n[:, 1] * g[0], n[:, 1], n[:, 2] - n[:, 1] * g[1]]; N[w] = n / np.linalg.norm(n, axis=1, keepdims=True)
    if "TANGENT" in A:
        S = A["TANGENT"].astype(float); t = S[w, :3]; t[:, 1] += t[:, 0] * g[0] + t[:, 2] * g[1]; S[w, :3] = t / np.linalg.norm(t, axis=1, keepdims=True); A["TANGENT"] = S
    P[w, 1] = nowe
    return {**A, "POSITION": P, "NORMAL": N}, T.ravel()


def main(plik):
    p = Plik(plik); e = p.g["asset"].setdefault("extras", {}); assert "SZYBA3" in e and ZNAK not in e, "najpierw szyba3.py; ten skrypt tylko raz"
    for q in p.siatka("STATYKA"):
        m = p.mat(q)
        if m.startswith("MAT_Canopy") or not (w := przerob(p.atr(q), p.ind(q), m == "MAT_Hull")): continue
        print(m, "trójkątów", len(p.ind(q)) // 3, "→", len(w[1]) // 3); p.ustaw(q, *w)
    e[ZNAK] = True; p.zapisz()


if __name__ == "__main__":
    main(sys.argv[1])
