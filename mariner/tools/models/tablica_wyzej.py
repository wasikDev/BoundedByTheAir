"""Tablica zegarów i pulpit pilotów wyżej pod szybą, niska osłona nad tablicą (AN 01-35EE-1, rys. 6).

Zegary, tablica, jej osprzęt i pulpit idą pionowo w górę o H, więc ich wzajemne położenie, opisy i napędy wskazówek się nie zmieniają.
Z wysokiej osłony z pliku GPT (szyba3.py) zostają jasne listwy; w jej miejsce wchodzi blacha w płaszczyźnie tablicy
i wąska półka wzdłuż dolnej krawędzi szyby. Pulpit dostaje cokół. Z PBM3D_gra.glb wypadają resztki owiewek dawnych wycieraczek,
które stały w kabinie za wysoką osłoną. Uruchamiać raz, po szyba3.py; opis: docs/TABLICA.md.

Użycie: python -I tablica_wyzej.py <katalog assets/kokpit> <PBM3D_gra.glb>
"""
import os, sys
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from rc5d3_detale import bryly
from szyba3 import OCZKO, Plik, usun, wezel_calosc, zakresy
from wykonczenie import Promienie, zageszcz

ZNAK = "TABLICA_WYZEJ"
H = .10                                                       # [m] ocena z rys. 6, instrukcja nie podaje wymiaru
PION = np.array([0, .99027, -.13917]); NORM = np.array([0, .13917, .99027]); ZERO = np.array([0, 2.89, 2.75])      # płaszczyzna tablicy
PARAPET = np.array([[0, 3.631, 2.522], [.305, 3.631, 2.522], [.754, 3.480, 2.740]])       # dolna krawędź ram szyby od środka kabiny
OBRYS = np.array([[0, .566], [.197, .566], [.286, .544], [.332, .507], [.366, .429], [.618, .429]])    # górny brzeg dawnej blachy (układ tablicy)
GLEB = -.0032                                                # nowa blacha leży za dawną: zakładka
STALE = ("InteriorGreen", "Deck", "liner", "Chromian", "Canopy")


def do_podniesienia(p, n):
    """Trójkąty tablicy i pulpitu w scalonych siatkach kokpitu."""
    V, T, M = wezel_calosc(p, n); nr = bryly(V.astype(np.float32), T.ravel()); nazwy = np.array([p.mat(q) for q in p.siatka(n)])[M]
    lo, hi = (a[T[:, 0]] for a in zakresy(V, nr)); pulpit = (np.abs(np.c_[lo[:, 0], hi[:, 0]]).max(1) < .235) & (lo[:, 1] > 2.53) & (hi[:, 1] < 3.03) & (lo[:, 2] > 2.68) & (hi[:, 2] < 3.23)
    W = np.c_[V[:, 0], (V - ZERO) @ PION, (V - ZERO) @ NORM]; lo, hi = (a[T[:, 0]] for a in zakresy(W, nr))
    tablica = (np.abs(np.c_[lo[:, 0], hi[:, 0]]).max(1) < .66) & (lo[:, 1] > -.012) & (hi[:, 1] < .6) & (lo[:, 2] > -.215) & (hi[:, 2] < .08)
    return (pulpit | tablica) & ~np.array([any(s in x for s in STALE) for x in nazwy])


def podnies(p, n, maska):
    od = 0
    for q in p.siatka(n):
        I = p.ind(q); m = maska[od:od + len(I) // 3]; od += len(I) // 3
        if not m.any(): continue
        A = p.atr(q); w = np.zeros(len(A["POSITION"]), bool); w[I.reshape(-1, 3)[m]] = True; assert not w[I.reshape(-1, 3)[~m]].any(), (n, p.mat(q))
        A["POSITION"] = A["POSITION"].copy(); A["POSITION"][w, 1] += H; p.ustaw(q, A, I)


def pas(wiersze):
    """Powierzchnia między kolejnymi łamanymi (każda: n punktów); normalna w stronę podanego kierunku przez kolejność wierszy."""
    T = []
    for a, b in zip(wiersze, wiersze[1:]):
        for i in range(len(a) - 1): T += [[a[i], b[i], b[i + 1]], [a[i], b[i + 1], a[i + 1]]]
    T = np.array(T, float); pole = np.linalg.norm(np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]), axis=1); return T[pole > 1e-9]


def pudlo(a, b, f=.0015):
    """Prostopadłościan ze ściętymi krawędziami."""
    a, b = np.array(a, float), np.array(b, float); s, d = (a + b) / 2, (b - a) / 2; T = []
    for o in range(3):
        u, v = (o + 1) % 3, (o + 2) % 3
        for z in (-1, 1):
            def pk(i, j): k = np.zeros(3); k[o] = z * d[o]; k[u] = i * (d[u] - f); k[v] = j * (d[v] - f); return s + k
            P = [pk(-1, -1), pk(1, -1), pk(1, 1), pk(-1, 1)]; P = P if z > 0 else P[::-1]; T += [[P[0], P[1], P[2]], [P[0], P[2], P[3]]]
        for i in (-1, 1):
            for j in (-1, 1):
                def kr(w, os): k = np.zeros(3); k[o] = w * (d[o] - f); k[u] = i * (d[u] - (f if os else 0)); k[v] = j * (d[v] - (0 if os else f)); return s + k
                P = [kr(-1, 0), kr(1, 0), kr(1, 1), kr(-1, 1)]; P = P if i * j < 0 else P[::-1]; T += [[P[0], P[1], P[2]], [P[0], P[2], P[3]]]
    return np.array(T)


def nit(p, n, r=.0024):
    """Łeb nita: spłaszczona czasza."""
    n = np.asarray(n, float) / np.linalg.norm(n); u = np.cross(n, [1, 0, 0] if abs(n[0]) < .9 else [0, 1, 0]); u /= np.linalg.norm(u); v = np.cross(n, u); a = np.arange(9) * np.pi / 4
    K = lambda q, h: p + n * h + q * r * (np.cos(a)[:, None] * u + np.sin(a)[:, None] * v); return np.vstack([pas([K(1, 0), K(.75, r * .45)]), pas([K(.75, r * .45), K(.0, r * .62)])])


def oslona():
    """Blacha nad zegarami w płaszczyźnie tablicy i półka przy szybie z podwiniętym brzegiem."""
    x = np.unique(np.r_[np.linspace(0, .754, 25), PARAPET[:, 0], OBRYS[:, 0], .6985]); Y, Z = (np.interp(x, PARAPET[:, 0], PARAPET[:, i]) for i in (1, 2))
    z0 = ZERO + [0, H, 0]; plasz = lambda x, t, n=0: np.c_[x, z0[1] + t * PION[1] + n * NORM[1], z0[2] + t * PION[2] + n * NORM[2]]
    gora = (Y - .017 - z0[1]) / PION[1]; dol = np.interp(x, OBRYS[:, 0], OBRYS[:, 1]) - .03; GL = GLEB
    odch = np.maximum(0, Z + .020 - plasz(x, gora)[:, 2]); brzeg = plasz(x, gora, GL) + np.c_[x * 0, x * 0, odch]      # przy burcie szyba cofa się za płaszczyznę tablicy: blacha odchyla się do niej
    nos = brzeg[:, 2] + .0102; p = lambda dy, dz: np.c_[x, Y + dy, dz]
    wiersze = [p(-.003, Z), p(-.0108, Z + .012), p(-.0110, Z + .026), p(-.0135, nos - .0015), p(-.0150, nos), p(-.0265, nos), p(-.0280, nos - .0015), np.c_[x, Y - .028, brzeg[:, 2] - .001]]
    czarne = [pas(wiersze), pas([brzeg, plasz(x, dol, GL)])]; jasne = []
    naroznik = [np.vstack([brzeg[-1:], [[.80, 3.446, 2.785], [.835, 3.415, 2.845]]]), np.vstack([plasz(x, dol, GL)[-1:], [[.80, 3.36, 2.715], [.835, 3.36, 2.750]]])]
    k = np.array([w[-1] for w in wiersze]); czarne += [pas(naroznik), np.array([[k[0], k[i + 1], k[i]] for i in range(1, len(k) - 1)])]
    # zakładka: nity przez nową blachę tuż nad brzegiem dawnej, drugi rząd w podwinięciu półki
    S = np.c_[OBRYS[1:, 0], OBRYS[1:, 1]]; L = np.r_[0, np.cumsum(np.linalg.norm(np.diff(S, axis=0), axis=1))]
    for s in np.arange(.01, L[-1], .035):
        a = np.array([np.interp(s, L, S[:, i]) for i in (0, 1)]); i = min(np.searchsorted(L, s), len(L) - 1); t = S[i] - S[i - 1]; q = np.array([-t[1], t[0]]) / np.linalg.norm(t); a = a + q * .009
        jasne.append(nit(plasz(a[:1], a[1:], GL)[0], NORM))
    for xx in np.arange(.03, .75, .06): jasne.append(nit(np.array([xx, np.interp(xx, x, Y) - .0208, np.interp(xx, x, nos)]), [0, 0, 1], .002))
    # listwy łączące arkusze, z rzędem nitów po obu stronach
    for xs in (.43, .70):
        t0, t1 = np.interp(xs, x, dol) + .034, np.interp(xs, x, gora) - .014; u = np.linspace(t0, t1, 6); od = np.interp(xs, x, odch) * np.clip((u - np.interp(xs, x, dol)) / (np.interp(xs, x, gora) - np.interp(xs, x, dol)), 0, 1)
        L = lambda d, n: plasz(u * 0 + xs + d, u, GL + n) + np.c_[u * 0, u * 0, od]
        T = pas([L(.011, 0), L(.010, .0012), L(-.010, .0012), L(-.011, 0)]); czarne.append(T if np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0])[:, 2].sum() > 0 else T[:, ::-1])
        for k in range(6):
            for d in (-.0062, .0062): jasne.append(nit(L(d, .0012)[k], NORM, .002))
    lustro = lambda T: np.vstack([T, (T * [-1, 1, 1])[:, ::-1]])
    return lustro(np.vstack(czarne)), lustro(np.vstack(jasne))


def przetarcia():
    """Farba zdarta do blachy na podwiniętym brzegu półki, gęściej tam, gdzie opierają się ręce."""
    r = np.random.default_rng(6); x = np.linspace(-.75, .75, 301); X = PARAPET[:, 0]; Y, Z = (np.interp(np.abs(x), X, PARAPET[:, i]) for i in (1, 2))
    zt = ZERO[2] + (Y - .017 - ZERO[1] - H) / PION[1] * PION[2] + GLEB * NORM[2]; nos = np.maximum(zt, Z + .020) + .0102 + GLEB * 0; T = []
    for _ in range(150):
        s = r.choice([-1, 1]) * np.clip(abs(r.normal(.45, .12)) if r.random() < .7 else r.random() * .74, .02, .73); d = r.exponential(.007) + .0015; h = r.uniform(.0004, .0013); n = 5
        u = np.linspace(s - d / 2, s + d / 2, n); y, z = np.interp(u, x, Y), np.interp(u, x, nos); g = h * np.r_[.1, r.uniform(.5, 1.2, n - 2), .1]; dol = r.random() < .35
        yk = y - (.0265 if dol else .0150); T.append(pas([np.c_[u, yk + g * (1 if dol else .3), z + .0002], np.c_[u, yk - g * (.3 if dol else 1), z + .0002]]))
    return np.vstack(T)


def cokol():
    """Podstawa pod podniesionym pulpitem: cofnięta skrzynka z kątownikiem i śrubami przy podłodze."""
    g = 2.55 + H + .004; T = [pudlo((-.214, 2.545, 2.752), (.214, g, 3.194)), pudlo((-.218, 2.545, 3.194), (.218, 2.574, 3.198)), pudlo((-.218, 2.545, 3.198), (.218, 2.5535, 3.216))]
    T += [pudlo((s * .216 - .002, 2.545, 2.752), (s * .216 + .002, 2.574, 3.198)) for s in (-1, 1)] + [pudlo((min(s * .218, s * .236), 2.545, 2.752), (max(s * .218, s * .236), 2.5535, 3.198)) for s in (-1, 1)]
    N = [nit(np.array([x, 2.5535, 3.208]), [0, 1, 0], .0035) for x in np.linspace(-.19, .19, 5)] + [nit(np.array([s * .228, 2.5535, z]), [0, 1, 0], .0035) for s in (-1, 1) for z in np.linspace(2.79, 3.17, 4)]
    N += [nit(np.array([x, 2.564, 3.198]), [0, 0, 1], .0022) for x in np.linspace(-.2, .2, 11)] + [nit(np.array([s * .218, 2.564, z]), [s, 0, 0], .0022) for s in (-1, 1) for z in np.linspace(2.78, 3.17, 9)]
    return np.vstack(T), np.vstack(N)


def owiewki(gra):
    V, T, M = wezel_calosc(gra, "STATYKA"); lo, hi = (a[T[:, 0]] for a in zakresy(V, bryly(V.astype(np.float32), T.ravel()))); s = np.abs(lo + hi) / 2
    m = (np.abs(s - [.44, 3.555, 2.648]).max(1) < .02) & ((hi - lo).max(1) < .1) & (np.array(["Blue Gray" in gra.mat(q) for q in gra.siatka("STATYKA")])[M])
    print("usunięte owiewki dawnych wycieraczek, trójkątów:", usun(gra, "STATYKA", m)); gra.zapisz()


def podlokietniki(p, skala=.65, os_=3.5):
    """Przednie łuki podłokietników cofnięte o ok. 12 cm: zasłaniały pilotom suwak interkomu na podniesionym pulpicie."""
    ile = 0
    for q in p.siatka("BOKI_SW"):
        if p.mat(q) != "BO_czarny": continue
        A, I = p.atr(q), p.ind(q); V = A["POSITION"].copy(); lo, hi = zakresy(V.astype(float), bryly(V, I)); d = hi - lo
        w = (d[:, 0] < .06) & (d[:, 2] > .3) & (np.abs(np.abs(lo + hi)[:, 0] / 2 - .5) < .3) & (lo[:, 1] > 2.9) & (hi[:, 1] < 3.3) & (lo[:, 2] > 3.1) & (lo[:, 2] < 3.2) & (hi[:, 2] < 3.6)
        ile += len(np.unique(lo[w], axis=0)); w &= V[:, 2] < os_; V[w, 2] = os_ - (os_ - V[w, 2]) * skala; A["POSITION"] = V; p.ustaw(q, A, I)
    print("skrócone rurki podłokietników:", ile); p.zapisz()


def main(kat, gra):
    kok, pul, tab = (Plik(os.path.join(kat, n + ".glb")) for n in ("KOKPIT_1_0", "PULPIT", "TABLICA")); przed = kok.g["asset"].get("extras", {})
    assert ZNAK not in przed, "tablica jest już podniesiona; przywróć pliki sprzed skryptu"
    for n in ("COCKPIT_PANEL", "COCKPIT_PEDESTAL"):
        w = kok.wezel(n); assert "matrix" not in w; t = w.get("translation", [0, 0, 0]); w["translation"] = [t[0], t[1] + H, t[2]]
    for p in (pul, tab):
        for i in p.g["scenes"][p.g.get("scene", 0)]["nodes"]:
            w = p.g["nodes"][i]
            if "matrix" in w: w["matrix"][13] += H
            else: t = w.get("translation", [0, 0, 0]); w["translation"] = [t[0], t[1] + H, t[2]]
    V, T, M = wezel_calosc(kok, "KOKPIT_DETAL"); nr = bryly(V.astype(np.float32), T.ravel()); lo, hi = (a[T[:, 0]] for a in zakresy(V, nr)); mat = np.array([kok.mat(q) for q in kok.siatka("KOKPIT_DETAL")])[M]
    gpt = (mat == "KP_black") & (hi[:, 0] - lo[:, 0] > 1.5) & (lo[:, 1] > 3.25); assert gpt.any()
    print("usunięta wysoka osłona, trójkątów:", usun(kok, "KOKPIT_DETAL", gpt))
    for n in ("KOKPIT_BAZA", "KOKPIT_DETAL"): m = do_podniesienia(kok, n); podnies(kok, n, m); print(n, "podniesione trójkąty:", int(m.sum()))
    ciemne, jasne = zip(oslona(), cokol()); czesci = {"KP_black": np.vstack(ciemne), "KP_cast": np.vstack(jasne), "KP_satin": przetarcia()}; tlo = list(czesci.values())
    for w in ("KOKPIT_BAZA", "KOKPIT_DETAL"): V, T, _ = wezel_calosc(kok, w); T = V[T]; tlo.append(T[(T[:, :, 2].min(1) < 3.6) & (np.abs(T[:, :, 0]).min(1) < 1)])
    pr = Promienie(np.vstack(tlo))
    for m, T in czesci.items():
        N = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]); N /= np.linalg.norm(N, axis=1, keepdims=True); N = np.repeat(N[:, None], 3, 1)
        T, N = zageszcz(T, N, OCZKO); N /= np.linalg.norm(N, axis=-1, keepdims=True); P, N = T.reshape(-1, 3), N.reshape(-1, 3); c = .22 + .78 * np.clip(pr.zacienienie(P, N) * 1.08, 0, 1) ** 1.35
        os_ = np.abs(N).argmax(1); uv = np.where((os_ == 0)[:, None], P[:, [2, 1]], np.where((os_ == 1)[:, None], P[:, [0, 2]], P[:, [0, 1]])) * UV
        X, I = np.unique(np.c_[P, N, uv, c[:, None] * ODCIEN.get(m, (1, 1, 1)), c * 0 + 1].astype(np.float32), axis=0, return_inverse=True)
        kok.dolacz("KOKPIT_DETAL", m, {"POSITION": X[:, :3], "NORMAL": X[:, 3:6], "TEXCOORD_0": X[:, 6:8], "COLOR_0": X[:, 8:]}, I.ravel()); print(m, "trójkątów", len(T))
    owiewki(Plik(gra)); podlokietniki(Plik(os.path.join(kat, "BOKI.glb"))); kok.g["asset"]["extras"] = {**przed, ZNAK: H}
    for p in (kok, pul, tab): p.zapisz(); print(p.sciezka, round(os.path.getsize(p.sciezka) / 1e6, 1), "MB")


ODCIEN = {"KP_black": (.82, .75, .73)}                        # do odcienia dawnej blachy tablicy, która jest cieplejsza i ciemniejsza
UV = 2.0                                                      # powtórzeń faktury farby na metr


if __name__ == "__main__":
    main(*sys.argv[1:3])
