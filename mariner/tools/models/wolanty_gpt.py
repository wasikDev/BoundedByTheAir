#!/usr/bin/env python3
"""Wolanty pilotów z modelu GPT (PBM3D_WOLANTY.glb) zamiast wolantów z boki_3d.py.

Usuwa z BOKI.glb dawne węzły PIV_WOLANT_* z przyciskami i zapisuje nowe w assets/kokpit/WOLANTY.glb. Osie, obrys i nazwy węzłów
są te same, więc ruch, chwyt dłoni i klikanie zostają. Kolumny są nadal w BOKI.glb. Uruchamiać po boki_3d.py; opis: docs/BOKI.md.

Użycie: python -I wolanty_gpt.py <katalog assets/kokpit> <PBM3D_WOLANTY.glb>
"""
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from szyba3 import Plik

WEZLY = {"PIV_WOLANT_pilot", "PIV_WOLANT_copilot", "PIV_WOLANT_PRZYCISK_L", "PIV_WOLANT_PRZYCISK_P"}


def polozenie(n): return n["matrix"][12:15] if "matrix" in n else n["translation"]


def usun_wezly(p, nazwy):
    g = p.g; assert not g.get("skins") and not g.get("animations")
    zostaja = [i for i, n in enumerate(g["nodes"]) if n["name"] not in nazwy]; mapa = {s: n for n, s in enumerate(zostaja)}
    g["nodes"] = [g["nodes"][i] for i in zostaja]
    for x in g["nodes"] + [{"children": s["nodes"], "scena": s} for s in g["scenes"]]:
        if "children" not in x: continue
        dzieci = [mapa[c] for c in x["children"] if c in mapa]
        if "scena" in x: x["scena"]["nodes"] = dzieci
        elif dzieci: x["children"] = dzieci
        else: del x["children"]
    siatki = sorted({n["mesh"] for n in g["nodes"] if "mesh" in n}); mapa = {s: n for n, s in enumerate(siatki)}
    g["meshes"] = [g["meshes"][i] for i in siatki]
    for n in g["nodes"]:
        if "mesh" in n: n["mesh"] = mapa[n["mesh"]]


def main(kat, zrodlo):
    boki, nowe = Plik(os.path.join(kat, "BOKI.glb")), Plik(zrodlo)
    assert {n["name"] for n in nowe.g["nodes"]} == WEZLY, "inne węzły niż w opisie modelu"
    dawne = {n["name"]: n for n in boki.g["nodes"] if n["name"] in WEZLY}
    for n in nowe.g["nodes"]:
        if n["name"] in dawne: assert np.allclose(polozenie(n), polozenie(dawne[n["name"]]), atol=1e-4), n["name"]
    if dawne: usun_wezly(boki, WEZLY); boki.zapisz()
    print("BOKI.glb: usunięte węzły:", len(dawne))
    nowe.sciezka = os.path.join(kat, "WOLANTY.glb"); nowe.zapisz()


if __name__ == "__main__":
    main(*sys.argv[1:3])
