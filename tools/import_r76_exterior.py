#!/usr/bin/env python3
"""Skrzydła, gondole i usterzenie użytkownika (paczka R76,
B17F_R76_Skrzydla_Usterzenie_Gondole.zip) do gry, w miejsce części modelu AI.

Paczka ma wspólny początek sceny R75 (metry, +Y w górę, -Z do nosa), więc
dostaje to samo przesunięcie co kadłub (tools/import_fuselage.py, OFFSET).
Wychodzą dwa pliki, żeby usterzenie dało się wymienić osobno:
- skrzydła z klapami i lotkami + 4 gondole ze śmigłami (Platowiec_R75.glb
  bez węzłów Statecznik_*),
- usterzenie (Zespoly/Usterzenie.glb).

Zmienia tylko JSON pliku glTF (siatki, materiały i tekstury bez zmian):
- węzeł główny dostaje przesunięcie OFFSET,
- każda ruchoma powierzchnia (lotka, klapa, ster wysokości, ster kierunku)
  wisi pod węzłem zawiasu "Zawias_<część>_<L|P>": początek na osi zawiasu,
  lokalna oś X wzdłuż zawiasu, zwrócona tak, że obrót dodatni = krawędź
  spływu w stronę przeciwną do normalnej panelu (jak wychylenie w FDM:
  + = w dół; ster kierunku: w lewo). Oś liczona z przekrojów siatki,
- puste węzły FX_<id> (punkty efektów, nodes/fx/fx_anchors.gd) policzone
  z bryły: osłony i spód gondoli, wylot turbosprężarki, spód skrzydła pod
  zbiornikami, końcówki skrzydeł, statecznik pionowy.

Użycie (po rozpakowaniu paczki do KATALOG):
  python3 tools/import_r76_exterior.py KATALOG assets/models/b17g/exterior
  python3 tools/import_r76_exterior.py --tail NOWE_USTERZENIE.glb assets/models/b17g/exterior
  python3 tools/import_r76_exterior.py --tail-full B17F_R83.glb assets/models/b17g/exterior
  python3 tools/import_r76_exterior.py --full B17F_R87.glb assets/models/b17g/exterior
Wymaga: pip install trimesh numpy
"""
import json
import math
import os
import struct
import sys

import numpy as np
import trimesh

OFFSET = np.array([0.0, -1.0, -4.95])
WINGS_OUT = "b17f_wings_r76.glb"
TAIL_OUT = "b17f_tail_r76.glb"
TAIL_PREFIX = "Statecznik"
# Części ruchome zapisane w grupie stałej (R78: poszycie steru kierunku leży
# w Statecznik_pionowy, a grupa steru jest pusta): przepinane do grupy steru.
# R83: ster kierunku pod własnym węzłem zawiasu "Zawias_kierunku" w grupie
# statecznika (z animacją modelu): cały węzeł idzie do grupy steru.
MOVE_TO_GROUP = {"Ster_kierunku": "Statecznik_pionowy__Ster_kierunku",
                 "Zawias_kierunku": "Statecznik_pionowy__Ster_kierunku"}

# Zbiorniki z danych samolotu (tools/gen_m1_data.py, układ samolotu).
TANKS = {"main_1": (-6.4, 0.4), "main_2": (-3.3, 0.4), "main_3": (3.3, 0.4), "main_4": (6.4, 0.4),
         "tokyo_L": (-11.0, 0.6), "tokyo_R": (11.0, 0.6)}
# Punkty efektów silnika względem piasty, jak FxAnchors (z: wzdłuż gondoli).
COWL_DZ = 1.35
NACELLE_DZ = 1.8
TURBO_DZ = 3.9


def read_glb(path):
    data = open(path, "rb").read()
    magic, version, _ = struct.unpack("<4sII", data[:12])
    assert magic == b"glTF" and version == 2
    jlen, jtype = struct.unpack("<I4s", data[12:20])
    assert jtype == b"JSON"
    return json.loads(data[20:20 + jlen]), data[20 + jlen:]


def write_glb(path, j, rest):
    out = json.dumps(j, separators=(",", ":")).encode()
    out += b" " * ((4 - len(out) % 4) % 4)
    with open(path, "wb") as f:
        f.write(struct.pack("<4sII", b"glTF", 2, 12 + 8 + len(out) + len(rest)))
        f.write(struct.pack("<I4s", len(out), b"JSON"))
        f.write(out)
        f.write(rest)


def prune(j, rest):
    """Tylko to, czego używają węzły sceny: siatki, akcesory, materiały,
    tekstury, obrazy i ich dane (pełny model R87 ma ~70 MB, a zespół to
    jego część). Węzły spoza sceny tracą siatkę."""
    nodes = j["nodes"]
    scene = j["scenes"][j.get("scene", 0)]
    live = set()
    stack = list(scene["nodes"])
    while stack:
        i = stack.pop()
        if i in live:
            continue
        live.add(i)
        stack += nodes[i].get("children", [])
    used_mesh = sorted({nodes[i]["mesh"] for i in live if "mesh" in nodes[i]})
    mesh_map = {o: n for n, o in enumerate(used_mesh)}
    for i, n in enumerate(nodes):
        if "mesh" in n:
            if i in live:
                n["mesh"] = mesh_map[n["mesh"]]
            else:
                n.pop("mesh")
    meshes = [j["meshes"][o] for o in used_mesh]
    acc, mats = set(), set()
    for m in meshes:
        for pr in m["primitives"]:
            acc.update(pr["attributes"].values())
            if "indices" in pr:
                acc.add(pr["indices"])
            for t in pr.get("targets", []):
                acc.update(t.values())
            if "material" in pr:
                mats.add(pr["material"])
    acc_map = {o: n for n, o in enumerate(sorted(acc))}
    mat_list = sorted(mats)
    mat_map = {o: n for n, o in enumerate(mat_list)}
    materials = [j["materials"][o] for o in mat_list]
    tex = set()

    def walk_tex(o):
        if isinstance(o, dict):
            if "index" in o and set(o) <= {"index", "texCoord", "scale", "strength", "extensions", "extras"}:
                tex.add(o["index"])
            for v in o.values():
                walk_tex(v)
        elif isinstance(o, list):
            for v in o:
                walk_tex(v)
    walk_tex(materials)
    tex_list = sorted(tex)
    tex_map = {o: n for n, o in enumerate(tex_list)}
    textures = [dict(j["textures"][o]) for o in tex_list]
    img_list = sorted({t["source"] for t in textures if "source" in t})
    img_map = {o: n for n, o in enumerate(img_list)}
    images = [dict(j["images"][o]) for o in img_list]
    for t in textures:
        if "source" in t:
            t["source"] = img_map[t["source"]]

    def remap_tex(o):
        if isinstance(o, dict):
            if "index" in o and set(o) <= {"index", "texCoord", "scale", "strength", "extensions", "extras"}:
                o["index"] = tex_map[o["index"]]
            for v in o.values():
                remap_tex(v)
        elif isinstance(o, list):
            for v in o:
                remap_tex(v)
    remap_tex(materials)
    for m in meshes:
        for pr in m["primitives"]:
            pr["attributes"] = {k: acc_map[v] for k, v in pr["attributes"].items()}
            if "indices" in pr:
                pr["indices"] = acc_map[pr["indices"]]
            if "targets" in pr:
                pr["targets"] = [{k: acc_map[v] for k, v in t.items()} for t in pr["targets"]]
            if "material" in pr:
                pr["material"] = mat_map[pr["material"]]
    accessors = [dict(j["accessors"][o]) for o in sorted(acc)]
    bv_used = sorted({a["bufferView"] for a in accessors if "bufferView" in a}
                     | {im["bufferView"] for im in images if "bufferView" in im})
    blen = struct.unpack("<I", rest[:4])[0]
    blob = rest[8:8 + blen]
    out = bytearray()
    bv_map, views = {}, []
    for n, o in enumerate(bv_used):
        v = dict(j["bufferViews"][o])
        data = blob[v.get("byteOffset", 0):v.get("byteOffset", 0) + v["byteLength"]]
        out += b"\0" * ((4 - len(out) % 4) % 4)
        v["byteOffset"] = len(out)
        v["buffer"] = 0
        out += data
        bv_map[o] = n
        views.append(v)
    out += b"\0" * ((4 - len(out) % 4) % 4)
    for a in accessors:
        if "bufferView" in a:
            a["bufferView"] = bv_map[a["bufferView"]]
    for im in images:
        if "bufferView" in im:
            im["bufferView"] = bv_map[im["bufferView"]]
    j.update(meshes=meshes, accessors=accessors, materials=materials, textures=textures,
             images=images, bufferViews=views, buffers=[{"byteLength": len(out)}])
    for k in ("meshes", "materials", "textures", "images", "accessors"):
        if not j[k]:
            j.pop(k)
    return j, struct.pack("<I4s", len(out), b"BIN\0") + bytes(out)


def group_meshes(path):
    """Siatki pod każdym węzłem-zespołem (dziecko korzenia), układ źródła (R75)."""
    s = trimesh.load(path, force="scene")
    par = s.graph.transforms.parents
    root = None
    out = {}
    for name in s.graph.nodes_geometry:
        chain = [name]
        while chain[-1] in par and par[chain[-1]] != s.graph.base_frame:
            chain.append(par[chain[-1]])
        root = chain[-1]
        top = chain[-2] if len(chain) > 1 else chain[-1]
        for pre, grp in MOVE_TO_GROUP.items():
            if name.startswith(pre) and top != grp:
                top = grp
        T, g = s.graph[name]
        m = s.geometry[g].copy()
        m.apply_transform(T)
        out.setdefault(top, []).append(m)
    return {k: trimesh.util.concatenate(v) for k, v in out.items()}, root


def section(mesh, origin, normal):
    p = mesh.section(plane_origin=origin, plane_normal=normal)
    return None if p is None else np.asarray(p.vertices)


def hinge_point(mesh, axis_i, t, flap):
    """Punkt zawiasu w przekroju w `t` (0..1) rozpiętości wzdłuż osi `axis_i`.
    Ster: oś w nosku (środek grubości, tuż za krawędzią natarcia). Klapa
    (krokodylowa B-17): dolna krawędź przednia."""
    lo, hi = mesh.bounds[0][axis_i], mesh.bounds[1][axis_i]
    o = np.zeros(3)
    o[axis_i] = lo + t * (hi - lo)
    n = np.zeros(3)
    n[axis_i] = 1.0
    v = section(mesh, o, n)
    le = v[:, 2].min()
    near = v[v[:, 2] < le + 0.06]
    th = 1 if axis_i == 0 else 0  # kierunek grubości: y (poziome) albo x (pionowe)
    p = o.copy()
    if flap:
        p[th] = near[:, th].min()
        p[2] = le
    else:
        p[th] = 0.5 * (near[:, th].min() + near[:, th].max())
        p[2] = le + 0.25 * (near[:, th].max() - near[:, th].min())
    return p


def quat_from_basis(x, y, z):
    m = np.array([x, y, z]).T
    tr = m[0, 0] + m[1, 1] + m[2, 2]
    if tr > 0:
        s = math.sqrt(tr + 1.0) * 2
        return [(m[2, 1] - m[1, 2]) / s, (m[0, 2] - m[2, 0]) / s, (m[1, 0] - m[0, 1]) / s, 0.25 * s]
    i = int(np.argmax([m[0, 0], m[1, 1], m[2, 2]]))
    j, k = (i + 1) % 3, (i + 2) % 3
    s = math.sqrt(1.0 + m[i, i] - m[j, j] - m[k, k]) * 2
    q = [0.0, 0.0, 0.0, 0.0]
    q[i] = 0.25 * s
    q[j] = (m[j, i] + m[i, j]) / s
    q[k] = (m[k, i] + m[i, k]) / s
    q[3] = (m[k, j] - m[j, k]) / s
    return q


def add_hinges(j, groups, root_i):
    nodes = j["nodes"]
    kinds = {"__Lotka": "Lotka", "__Klapa": "Klapa", "__Ster_wysokosci": "Ster_wysokosci",
             "__Ster_kierunku": "Ster_kierunku"}
    root = nodes[root_i]
    for ci in list(root["children"]):
        nm = nodes[ci].get("name", "")
        kind = next((v for k, v in kinds.items() if nm.endswith(k)), None)
        if kind is None:
            continue
        mesh = groups[nm]
        vertical = kind == "Ster_kierunku"
        ax_i = 1 if vertical else 0
        flap = kind == "Klapa"
        # Prosta przez punkty zawiasu z kilku przekrojów (najmniejsze kwadraty):
        # krawędź natarcia steru bywa nierówna (owiewki, wycięcia).
        pts = np.array([hinge_point(mesh, ax_i, t, flap) for t in np.linspace(0.15, 0.9, 8)])
        a = pts.mean(axis=0)
        x = np.linalg.svd(pts - a)[2][0]
        # Obrót dodatni: krawędź spływu w stronę -normalnej (FDM: + = w dół).
        if (vertical and x[1] > 0) or (not vertical and x[0] < 0):
            x = -x
        up = np.array([1.0, 0.0, 0.0]) if vertical else np.array([0.0, 1.0, 0.0])
        y = up - x * up.dot(x)
        y /= np.linalg.norm(y)
        z = np.cross(x, y)
        q = quat_from_basis(x, y, z)
        side = "" if vertical else ("_L" if mesh.bounds[:, 0].mean() < 0 else "_P")
        M = np.eye(4)
        M[:3, :3] = np.array([x, y, z]).T
        M[:3, 3] = a
        inv = np.linalg.inv(M)
        # Grupa może mieć własne przesunięcie (R83: ster wysokości w punkcie
        # zawiasu modelu): składane z odwrotnością zawiasu.
        L = np.eye(4)
        g = nodes[ci]
        if "matrix" in g:
            L = np.array(g["matrix"]).reshape(4, 4).T
        else:
            if "rotation" in g:
                qx, qy, qz, qw = g["rotation"]
                L[:3, :3] = trimesh.transformations.quaternion_matrix([qw, qx, qy, qz])[:3, :3]
            if "scale" in g:
                L[:3, :3] = L[:3, :3] @ np.diag(g["scale"])
            if "translation" in g:
                L[:3, 3] = g["translation"]
        for k in ("translation", "rotation", "scale"):
            g.pop(k, None)
        nodes[ci]["matrix"] = [float(v) for v in (inv @ L).T.flatten()]
        nodes.append({"name": "Zawias_%s%s" % (kind, side), "translation": [float(v) for v in a],
                      "rotation": [float(v) for v in q], "children": [ci]})
        root["children"][root["children"].index(ci)] = len(nodes) - 1
        print("hinge", nodes[-1]["name"], np.round(a + OFFSET, 3), "axis", np.round(x, 3))


def add_fx(j, root_i, fx):
    for name, p in fx.items():
        j["nodes"].append({"name": "FX_" + name, "translation": [float(v) for v in p]})
        j["nodes"][root_i]["children"].append(len(j["nodes"]) - 1)
        print("fx", name, np.round(np.asarray(p) + OFFSET, 3))


def wing_fx(groups, j):
    """Punkty efektów skrzydeł i gondoli (układ źródła)."""
    fx = {}
    nodes = j["nodes"]
    for k in range(1, 5):
        gon = groups["Gondola_%d" % k]
        hub = next(np.array(n["translation"]) for n in nodes if n.get("name") == "Smiglo_%d" % k)

        def cut(dz, top):
            v = section(gon, hub + [0, 0, dz], [0, 0, 1])
            v = v[np.abs(v[:, 0] - hub[0]) < 0.25]
            return np.array([hub[0], v[:, 1].max() if top else v[:, 1].min(), hub[2] + dz])

        fx["engine_%d_cowl" % k] = cut(COWL_DZ, True)
        fx["engine_%d_nacelle" % k] = cut(NACELLE_DZ, False) - [0, 0.03, 0]
        # Turbosprężarka pod gondolą: na końcu gondoli, jeśli krótsza.
        dz = min(TURBO_DZ, gon.bounds[1][2] - hub[2] - 0.3)
        fx["engine_%d_turbo" % k] = cut(dz, False) - [0, 0.05, 0]
    wings = {s: trimesh.util.concatenate([groups["Skrzydlo_" + s], groups["Skrzydlo_%s__Klapa" % s],
                                          groups["Skrzydlo_%s__Lotka" % s]]) for s in ("L", "P")}
    for tank, (x, z) in TANKS.items():
        w = wings["L" if x < 0 else "P"]
        v = section(w, [x, 0, 0], [1, 0, 0])
        zz = np.clip(z - OFFSET[2] + 0.3, v[:, 2].min() + 0.3, v[:, 2].max() - 0.3)
        lo = v[np.abs(v[:, 2] - zz) < 0.15][:, 1].min()
        fx["tank_" + tank] = np.array([x, lo - 0.02, zz])
    for s, sx in (("L", -1.0), ("P", 1.0)):
        w = wings[s]
        x = sx * 0.93 * np.abs(w.bounds[:, 0]).max()
        v = section(w, [x, 0, 0], [1, 0, 0])
        fx["wing_tip_" + ("left" if s == "L" else "right")] = np.array([x, v[:, 1].max(), 0.5 * (v[:, 2].min() + v[:, 2].max())])
    return fx


def tail_fx(groups):
    fin = trimesh.util.concatenate([g for k, g in groups.items() if k.startswith("Statecznik_pionowy")])
    y = fin.bounds[0][1] + 0.55 * (fin.bounds[1][1] - fin.bounds[0][1])
    v = section(fin, [0, y, 0], [0, 1, 0])
    return {"fin": np.array([0.0, y, 0.5 * (v[:, 2].min() + v[:, 2].max())])}


def move_parts(nodes, root):
    by_name = {nodes[c]["name"]: c for c in root["children"]}
    for pre, grp in MOVE_TO_GROUP.items():
        if grp not in by_name:
            continue
        g = nodes[by_name[grp]]
        for c in root["children"]:
            n = nodes[c]
            if c == by_name[grp]:
                continue
            moving = [k for k in n.get("children", []) if nodes[k].get("name", "").startswith(pre)]
            for k in moving:
                n["children"].remove(k)
                g.setdefault("children", []).append(k)
                print("moved", nodes[k]["name"], "->", grp)


def build(src, dst, keep_tail, fx_fn):
    j, rest = read_glb(src)
    groups, root_name = group_meshes(src)
    scene = j["scenes"][j.get("scene", 0)]
    assert len(scene["nodes"]) == 1, "oczekiwany jeden węzeł główny"
    root_i = scene["nodes"][0]
    root = j["nodes"][root_i]
    nodes = j["nodes"]
    # Wybór zespołów: skrzydła/gondole albo usterzenie (odpięte węzły Godot pomija).
    root["children"] = [c for c in root["children"]
                        if nodes[c].get("name", "").startswith(TAIL_PREFIX) == keep_tail]
    kept = {nodes[c]["name"] for c in root["children"]}
    move_parts(nodes, root)
    groups = {k: v for k, v in groups.items() if k in kept}
    fx = fx_fn(groups, j) if fx_fn is wing_fx else fx_fn(groups)
    add_hinges(j, groups, root_i)
    add_fx(j, root_i, fx)
    for k in ("translation", "rotation", "scale", "matrix"):
        root.pop(k, None)
    root["translation"] = [float(v) for v in OFFSET]
    root["name"] = "Usterzenie_R76" if keep_tail else "Skrzydla_R76"
    j, rest = prune(j, rest)
    write_glb(dst, j, rest)
    print("->", dst)


def extract_airframe(full, dst):
    """Z pełnego modelu (R83: B17F_R83.glb) sam węzeł Platowiec_R75 jako
    jedyny korzeń sceny, bez animacji i szkieletów (figury, podwozie)."""
    j, rest = read_glb(full)
    idx = next(i for i, n in enumerate(j["nodes"]) if n.get("name") == "Platowiec_R75")
    j["scenes"] = [{"nodes": [idx]}]
    j["scene"] = 0
    j.pop("animations", None)
    j.pop("skins", None)
    for n in j["nodes"]:
        n.pop("skin", None)
    write_glb(dst, j, rest)


def main(argv):
    if argv[0] == "--tail-full":
        # Usterzenie z pełnego modelu (R83): python3 ... --tail-full B17F_R83.glb KATALOG
        tmp = os.path.join(argv[2], "_tail_src.glb")
        extract_airframe(argv[1], tmp)
        try:
            build(tmp, os.path.join(argv[2], TAIL_OUT), True, tail_fx)
        finally:
            os.remove(tmp)
        return
    if argv[0] == "--full":
        # Skrzydła, gondole i usterzenie z pełnego modelu (R87):
        # python3 ... --full B17F_R87.glb KATALOG
        tmp = os.path.join(argv[2], "_airframe_src.glb")
        extract_airframe(argv[1], tmp)
        try:
            build(tmp, os.path.join(argv[2], WINGS_OUT), False, wing_fx)
            build(tmp, os.path.join(argv[2], TAIL_OUT), True, tail_fx)
        finally:
            os.remove(tmp)
        return
    if argv[0] == "--tail":
        build(argv[1], os.path.join(argv[2], TAIL_OUT), True, tail_fx)
        return
    src_dir, out_dir = argv
    os.makedirs(out_dir, exist_ok=True)
    build(os.path.join(src_dir, "Platowiec_R75.glb"), os.path.join(out_dir, WINGS_OUT), False, wing_fx)
    build(os.path.join(src_dir, "Zespoly", "Usterzenie.glb"), os.path.join(out_dir, TAIL_OUT), True, tail_fx)


if __name__ == "__main__":
    main(sys.argv[1:])
