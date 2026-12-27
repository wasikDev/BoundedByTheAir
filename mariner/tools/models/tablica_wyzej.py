"""Tablica zegarów i pulpit pilotów wyżej pod szybą, nowa obudowa tablicy (AN 01-35EE-1, rys. 6).

Zegary, tablica, jej osprzęt i pulpit idą pionowo w górę o H, więc ich wzajemne położenie, opisy i napędy wskazówek się nie zmieniają.
Wysoka osłona z szyba3.py, daszek i dawne obrzeża tablicy wypadają, w ich miejsce wchodzą części OBUD3_* z pliku GPT: osłona pod szybą, zakończenia
przy burtach, dolne wzmocnienie i podstawa pulpitu. Z PBM3D_gra.glb wypadają resztki owiewek dawnych wycieraczek, które stały w kabinie za osłoną.
Uruchamiać raz, po szyba3.py; opis: docs/TABLICA.md.

Użycie: python -I tablica_wyzej.py <katalog assets/kokpit> <PBM3D_gra.glb> <PBM3D_OBUDOWA3.glb>
"""
import os, sys
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from rc5d3_detale import bryly
from szyba3 import Plik, usun, wezel_calosc, zakresy
from wykonczenie import Promienie, zageszcz

ZNAK = "TABLICA_WYZEJ"
H = .10                                                       # [m] ocena z rys. 6, instrukcja nie podaje wymiaru
PION = np.array([0, .99027, -.13917]); NORM = np.array([0, .13917, .99027]); ZERO = np.array([0, 2.89, 2.75])      # płaszczyzna tablicy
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


def stare_obrzeza(p, n):
    """Co zastępuje obudowa z pliku GPT: wysoka osłona i listwy z szyba3.py, daszek, łuki przewodów, boczne listwy dawnej tablicy (stan przed podniesieniem)."""
    V, T, M = wezel_calosc(p, n); nr = bryly(V.astype(np.float32), T.ravel()); mat = np.array([p.mat(q) for q in p.siatka(n)])[M]
    W = np.c_[V[:, 0], (V - ZERO) @ PION, (V - ZERO) @ NORM]; lo, hi = (a[T[:, 0]] for a in zakresy(W, nr)); szer = hi[:, 0] - lo[:, 0]
    oslona = (mat == "KP_black") & (szer > 1.5) & (lo[:, 1] > .4); listwy = (mat == "KP_satin") & (lo[:, 1] > .55) & (hi[:, 1] > .75) & (szer > .4)
    w_tablicy = (np.abs(np.c_[lo[:, 0], hi[:, 0]]).max(1) < .66) & (hi[:, 1] < .6) & (lo[:, 2] > -.01) & (hi[:, 2] < .08)
    luki = np.isin(mat, ("KP_ox", "KP_rubber", "KP_gun", "KP_shade")) & (lo[:, 1] > .42) & (szer > .12); boki = (mat == "KP_cast") & (np.abs(lo[:, 0] + hi[:, 0]) / 2 > .61) & (hi[:, 1] - lo[:, 1] > .25)
    assert oslona.any() and listwy.any() and luki.any() and boki.any(); return oslona | listwy | w_tablicy & (luki | boki)


def wstaw_obudowe(z, kok):
    """Części OBUD3_* do KOKPIT_DETAL jako osobne powierzchnie z farbami kokpitu; cienie w kolorze wierzchołków, jak w reszcie kabiny."""
    czesci = {}
    for w in z.g["nodes"]:
        assert w["name"].startswith("OBUD3_") and not {"matrix", "translation", "rotation", "scale"} & set(w)
        for q in z.siatka(w["name"]):
            A, I = z.atr(q), z.ind(q).reshape(-1, 3); czesci.setdefault(z.mat(q), []).append(np.concatenate([A["POSITION"], A["NORMAL"], A["TEXCOORD_0"]], 1)[I].astype(float))
    czesci = {m: np.vstack(c) for m, c in czesci.items()}; tlo = [c[..., :3] for c in czesci.values()]
    for w in ("KOKPIT_BAZA", "KOKPIT_DETAL"): V, T, _ = wezel_calosc(kok, w); T = V[T]; tlo.append(T[(T[:, :, 2].min(1) < 3.6) & (np.abs(T[:, :, 0]).min(1) < 1)])
    pr = Promienie(np.vstack(tlo))
    for m, c in czesci.items():
        T, V = zageszcz(c[..., :3], c[..., 3:], .12); P, N = T.reshape(-1, 3), V[..., :3].reshape(-1, 3); N = N / np.linalg.norm(N, axis=1, keepdims=True); s = .22 + .78 * np.clip(pr.zacienienie(P, N) * 1.08, 0, 1) ** 1.35
        X, I = np.unique(np.c_[P, N, V[..., 3:].reshape(-1, 2), s[:, None] * ODCIEN.get(m, (1, 1, 1)), s * 0 + 1].astype(np.float32), axis=0, return_inverse=True)
        A = {"POSITION": X[:, :3], "NORMAL": X[:, 3:6], "TEXCOORD_0": X[:, 6:8], "COLOR_0": np.uint8(X[:, 8:] * 255 + .5)}
        if "baseColorTexture" not in kok.g["materials"][kok.nr_mat(m)]["pbrMetallicRoughness"]: del A["TEXCOORD_0"]
        q = {"material": kok.nr_mat(m)}; kok.siatka("KOKPIT_DETAL").append(q); kok.ustaw(q, A, I.ravel()); print(m, "trójkątów", len(T))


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


def main(kat, gra, obudowa):
    kok, pul, tab = (Plik(os.path.join(kat, n + ".glb")) for n in ("KOKPIT_1_0", "PULPIT", "TABLICA")); przed = kok.g["asset"].get("extras", {})
    assert ZNAK not in przed, "tablica jest już podniesiona; przywróć pliki sprzed skryptu"
    for n in ("COCKPIT_PANEL", "COCKPIT_PEDESTAL"):
        w = kok.wezel(n); assert "matrix" not in w; t = w.get("translation", [0, 0, 0]); w["translation"] = [t[0], t[1] + H, t[2]]
    for p in (pul, tab):
        for i in p.g["scenes"][p.g.get("scene", 0)]["nodes"]:
            w = p.g["nodes"][i]
            if "matrix" in w: w["matrix"][13] += H
            else: t = w.get("translation", [0, 0, 0]); w["translation"] = [t[0], t[1] + H, t[2]]
    print("usunięte dawne obrzeża, trójkątów:", usun(kok, "KOKPIT_DETAL", stare_obrzeza(kok, "KOKPIT_DETAL")))
    for n in ("KOKPIT_BAZA", "KOKPIT_DETAL"): m = do_podniesienia(kok, n); podnies(kok, n, m); print(n, "podniesione trójkąty:", int(m.sum()))
    wstaw_obudowe(Plik(obudowa), kok)
    owiewki(Plik(gra)); podlokietniki(Plik(os.path.join(kat, "BOKI.glb"))); kok.g["asset"]["extras"] = {**przed, ZNAK: H}
    for p in (kok, pul, tab): p.zapisz(); print(p.sciezka, round(os.path.getsize(p.sciezka) / 1e6, 1), "MB")


ODCIEN = {"KP_black": (.82, .75, .73)}                        # do odcienia dawnej blachy tablicy, która jest cieplejsza i ciemniejsza


if __name__ == "__main__":
    main(*sys.argv[1:4])
