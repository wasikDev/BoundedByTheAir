#!/usr/bin/env python3
"""Przygotowuje płatowiec R101 użytkownika (B17F_R101_dla_Claude.zip,
B17F_R101.glb) do gry: assets/models/b17g/r101/b17f_r101.glb.

R101 to jeden model w układzie samolotu (= układ kokpitu i kadłuba w grze,
metry, +Y w górę, -Z przód): jedno poszycie zewnętrzne "Skin" od nosa do
ogona (z dopracowanym, zwężającym się nosem), kabina pilotów R97
(wewnętrzne poszycie kabiny i nosa, żebra, pikowania, fotele, gródź S4,
14 przeszkleń nosa i kabiny z ramami) i złożony kokpit R96 (szyby
wiatrochronu, okna boczne, dach, podest). Te części stoją w grze dokładnie
tam, gdzie postawił je autor (bez przesunięć i skalowania); FuselageModel
chowa części kadłuba R87 o tych samych nazwach i stary szkielet nosa.

Usuwane, bo gra ma je już z logiką (te same siatki w tych samych miejscach,
sprawdzone porównaniem z B17F_R87.glb):
- Platowiec: skrzydła, gondole, usterzenie (b17g_wings.glb: zawiasy sterów,
  kotwice FX), wieżyczka górna i ogon (b17f_fuselage.glb), podwozie,
- Kula_brzuszna (turrets/sperry_ball_r75.glb, obraca się),
- tablica, pulpity i wyposażenie Rev2 z R96 (Cockpit: wskazówki, dźwignie,
  wolanty i pedały ruchome),
- sylwetki pilotów do przymiarki (gracz i AI mają własne postacie),
- kamery Widok_pilota / Widok_drugiego_pilota, animacje i szkielety.

Użycie: python3 tools/import_r101.py B17F_R101.glb assets/models/b17g/r101/b17f_r101.glb
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from import_r76_exterior import prune, read_glb, write_glb  # noqa: E402

ROOT = "B17F_R101"
KEEP_ROOT = ("Skin", "Zakladka_dolnej_ramy", "B17F_R97_Kabina", "B17F_R96_Zlozony_kokpit")
DROP_R96 = ("Tablica_glowna", "Pulpit_podlogowy", "Pulpit_nad_pilotami", "Wyposazenie_Rev2")


def main(src, dst):
    j, rest = read_glb(src)
    nodes = j["nodes"]
    root = next(i for i, n in enumerate(nodes) if n.get("name") == ROOT)
    kept = [c for c in nodes[root]["children"] if nodes[c].get("name") in KEEP_ROOT]
    missing = set(KEEP_ROOT) - {nodes[c]["name"] for c in kept}
    assert not missing, missing
    nodes[root]["children"] = kept
    r96 = next(c for c in kept if nodes[c]["name"] == "B17F_R96_Zlozony_kokpit")
    nodes[r96]["children"] = [c for c in nodes[r96]["children"] if nodes[c].get("name") not in DROP_R96]
    for n in nodes:
        n.pop("camera", None)
        n.pop("skin", None)
    j.pop("animations", None)
    j.pop("skins", None)
    j.pop("cameras", None)
    j["scenes"] = [{"name": "R101", "nodes": [root]}]
    j["scene"] = 0
    j, rest = prune(j, rest)
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    write_glb(dst, j, rest)
    print("R101 ->", dst, "%.1f MB" % (os.path.getsize(dst) / 1e6), "meshes", len(j.get("meshes", [])))


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
