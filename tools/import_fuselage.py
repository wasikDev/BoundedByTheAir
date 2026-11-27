#!/usr/bin/env python3
"""Przygotowuje model kadłuba użytkownika (B17F_R75_Przejscie.glb, paczka R75 (R73 z poprawioną sekcją wieżyczki dolnej i strzelców bocznych):
cały kadłub ze stanowiskami, bez skrzydeł, silników i usterzenia) do gry.

Zmienia tylko JSON pliku glTF (siatki, materiały i tekstury bez zmian):
- nowy węzeł główny "Fuselage" z przesunięciem OFFSET: model -> układ samolotu
  (oś kadłuba ~ y=0, 1/4 cięciwy skrzydła ~ z=0, nos na -Z jak w modelu
  zewnętrznym assets/models/b17g/b17g_exterior.glb, dopasowane obrysem
  z boku i z góry, 2026-11-25),
- usuwa postacie załogi (R73_Postac_*: gracze i AI mają własne postacie),
- usuwa kamery podglądu; nazwy węzłów zostają jak w modelu (FuselageModel
  szuka części po prefiksach).

Od paczki R80 źródłem jest pełny model użytkownika (B17F_R80.glb: komora
ogonowa z blachy z oknami); jego płatowiec (Platowiec_R75) jest pomijany.

Od paczki R81 komora bombowa jest o 0.5 m dłuższa (gródź S5 i radio dalej
do tyłu) i ma osiem atrap bomb 500 lb (Atrapa500_*, BombBay je zrzuca); R82
to R81 z mniejszym otworem ogona. R83 (B17F_R83_Zaloga_Audio_Fw190.zip,
Modele/B17F_R83.glb): wyższy dach nad burtami (1.83 m nad podłogą), wyższa
komora strzelca ogonowego (klęczy), figury, podwozie i animacje (usuwane).
R87 (B17F_R87.zip): kadłub według schematów, wyższy o ok. 0.35 m (kokpit,
wieżyczka górna, radio i komora wyżej), skrzydła o 0.45 m bliżej nosa,
wyższy statecznik; ta sama struktura węzłów (podwozie pod Os_*).

Użycie: python3 tools/import_fuselage.py B17F_R87.glb assets/models/b17g/fuselage/b17f_fuselage.glb
"""
import json
import struct
import sys

OFFSET = [0.0, -1.0, -4.95]
# Platowiec_R75: skrzydła, gondole i usterzenie z pełnego modelu (B17F_R80.glb)
# wstawia osobno tools/import_r76_exterior.py.
# R83_Mechanizmy: figury strzelców (CrewFigures stawia własne), podwozie
# z animacją i krawędzie wnęk (podwozia w grze jeszcze nie ma).
DROP_PREFIXES = ("R73_Postac", "Platowiec_R75", "Stanowisko_Strzelec", "Golen_", "Zastrzal_", "Wneka_krawedz", "Os_podwozia", "Os_kolka")


def main(src, dst):
    data = open(src, "rb").read()
    magic, version, _ = struct.unpack("<4sII", data[:12])
    assert magic == b"glTF" and version == 2
    jlen, jtype = struct.unpack("<I4s", data[12:20])
    assert jtype == b"JSON"
    j = json.loads(data[20:20 + jlen])
    rest = data[20 + jlen:]
    nodes = j["nodes"]
    drop = {i for i, n in enumerate(nodes) if n.get("name", "").startswith(DROP_PREFIXES)}
    # Usunięte węzły: odpinamy od rodziców (indeksy zostają, węzły bez rodzica
    # i spoza sceny Godot pomija).
    for n in nodes:
        if "children" in n:
            n["children"] = [c for c in n["children"] if c not in drop]
            if not n["children"]:
                del n["children"]
    for s in j["scenes"]:
        s["nodes"] = [c for c in s["nodes"] if c not in drop]
    for n in nodes:
        n.pop("camera", None)  # kamery podglądu z Blendera
        n.pop("skin", None)
    # R83: animacje sterów i podwozia oraz szkielety figur dotyczą usuniętych
    # węzłów (stery ma model zewnętrzny).
    j.pop("animations", None)
    j.pop("skins", None)
    for i in drop:
        nodes[i].pop("mesh", None)
        nodes[i]["name"] = "unused_%d" % i
    # Kamery podglądu z Blendera (R66/R67/R73_Oczy) nie są potrzebne.
    scene = j["scenes"][j.get("scene", 0)]
    roots = [r for r in scene["nodes"] if "camera" not in nodes[r]]
    print("cameras dropped", [nodes[r]["name"] for r in scene["nodes"] if "camera" in nodes[r]])
    nodes.append({"name": "Fuselage", "translation": OFFSET, "children": roots})
    scene["nodes"] = [len(nodes) - 1]
    out = json.dumps(j, separators=(",", ":")).encode()
    out += b" " * ((4 - len(out) % 4) % 4)
    total = 12 + 8 + len(out) + len(rest)
    with open(dst, "wb") as f:
        f.write(struct.pack("<4sII", b"glTF", 2, total))
        f.write(struct.pack("<I4s", len(out), b"JSON"))
        f.write(out)
        f.write(rest)
    print("dropped nodes", len(drop), "->", dst)


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
