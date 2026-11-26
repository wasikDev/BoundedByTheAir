#!/usr/bin/env python3
"""Podmienia moduł stanowiska tylnego strzelca (węzeł B17F_Stinger_R75)
w kadłubie gry (assets/models/b17g/fuselage/b17f_fuselage.glb) na moduł
z paczki użytkownika (np. Stanowisko_R82.glb z B17F_R82_Otwor_ogona).

Reszta kadłuba zostaje bez zmian (pełny B17F_R82.glb ma też komorę
bombową R81, której gra jeszcze nie używa). Zgodnie z CZYTAJ paczek
zachowuje transformację węzła modułu z poprzedniej wersji, a dzieci
węzła (grupy 01_..07_) bierze z nowego pliku. Siatki, materiały,
akcesory i widoki bufora modułu są doklejane do pliku (stare dane
zostają w buforze, nieużywane).

Użycie: python3 tools/swap_stinger.py Stanowisko_R82.glb assets/models/b17g/fuselage/b17f_fuselage.glb
"""
import json
import struct
import sys

NODE = "B17F_Stinger_R75"


def read(path):
    data = open(path, "rb").read()
    magic, version, _ = struct.unpack("<4sII", data[:12])
    assert magic == b"glTF" and version == 2
    jlen, jtype = struct.unpack("<I4s", data[12:20])
    assert jtype == b"JSON"
    j = json.loads(data[20:20 + jlen])
    off = 20 + jlen
    blen, btype = struct.unpack("<I4s", data[off:off + 8])
    assert btype == b"BIN\x00"
    return j, bytearray(data[off + 8:off + 8 + blen])


def write(path, j, bin_):
    out = json.dumps(j, separators=(",", ":")).encode()
    out += b" " * ((4 - len(out) % 4) % 4)
    bin_ += b"\x00" * ((4 - len(bin_) % 4) % 4)
    total = 12 + 8 + len(out) + 8 + len(bin_)
    with open(path, "wb") as f:
        f.write(struct.pack("<4sII", b"glTF", 2, total))
        f.write(struct.pack("<I4s", len(out), b"JSON"))
        f.write(out)
        f.write(struct.pack("<I4s", len(bin_), b"BIN\x00"))
        f.write(bin_)


def main(module_path, target_path):
    dst, dbin = read(target_path)
    src, sbin = read(module_path)
    tnode = next(i for i, n in enumerate(dst["nodes"]) if n.get("name") == NODE)
    snode = next(i for i, n in enumerate(src["nodes"]) if n.get("name") == NODE)
    # Bufor modułu na końcu (wyrównanie do 16 B).
    pad = (16 - len(dbin) % 16) % 16
    dbin += b"\x00" * pad
    base = len(dbin)
    dbin += sbin
    off = {}
    for key in ("bufferViews", "accessors", "images", "samplers", "textures", "materials", "meshes"):
        off[key] = len(dst.setdefault(key, []))
    for bv in src.get("bufferViews", []):
        bv = dict(bv)
        bv["buffer"] = 0
        bv["byteOffset"] = bv.get("byteOffset", 0) + base
        dst["bufferViews"].append(bv)
    for a in src.get("accessors", []):
        a = dict(a)
        if "bufferView" in a:
            a["bufferView"] += off["bufferViews"]
        dst["accessors"].append(a)
    for im in src.get("images", []):
        im = dict(im)
        if "bufferView" in im:
            im["bufferView"] += off["bufferViews"]
        dst["images"].append(im)
    dst["samplers"].extend(src.get("samplers", []))
    for t in src.get("textures", []):
        t = dict(t)
        if "source" in t:
            t["source"] += off["images"]
        if "sampler" in t:
            t["sampler"] += off["samplers"]
        dst["textures"].append(t)

    def fix_tex(o):
        if isinstance(o, dict):
            for k, v in o.items():
                # W materiale "index" to zawsze odwołanie do tekstury.
                if k == "index" and isinstance(v, int):
                    o[k] = v + off["textures"]
                else:
                    fix_tex(v)
        elif isinstance(o, list):
            for v in o:
                fix_tex(v)

    for m in src.get("materials", []):
        m = json.loads(json.dumps(m))
        fix_tex(m)
        dst["materials"].append(m)
    for me in src.get("meshes", []):
        me = json.loads(json.dumps(me))
        for p in me["primitives"]:
            p["attributes"] = {k: v + off["accessors"] for k, v in p["attributes"].items()}
            if "indices" in p:
                p["indices"] += off["accessors"]
            if "material" in p:
                p["material"] += off["materials"]
            for tgt in p.get("targets", []):
                for k in tgt:
                    tgt[k] += off["accessors"]
        dst["meshes"].append(me)
    # Poddrzewo modułu: kopie węzłów z nowymi indeksami.
    node_map = {}

    def copy(i):
        n = json.loads(json.dumps(src["nodes"][i]))
        n.pop("camera", None)
        if "mesh" in n:
            n["mesh"] += off["meshes"]
        kids = n.pop("children", [])
        idx = len(dst["nodes"])
        dst["nodes"].append(n)
        node_map[i] = idx
        new_kids = [copy(c) for c in kids]
        if new_kids:
            dst["nodes"][idx]["children"] = new_kids
        return idx

    old_kids = dst["nodes"][tnode].get("children", [])
    new_kids = [copy(c) for c in src["nodes"][snode].get("children", [])]
    dst["nodes"][tnode]["children"] = new_kids

    # Stare poddrzewo: odpięte (bez siatek), żeby Godot go nie budował.
    def drop(i):
        n = dst["nodes"][i]
        n.pop("mesh", None)
        for c in n.pop("children", []):
            drop(c)
        n["name"] = "unused_%d" % i

    for c in old_kids:
        drop(c)
    dst["buffers"] = [{"byteLength": len(dbin) + ((4 - len(dbin) % 4) % 4)}]
    write(target_path, dst, dbin)
    print("module nodes", len(node_map), "meshes", len(src.get("meshes", [])), "->", target_path)


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
