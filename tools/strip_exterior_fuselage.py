#!/usr/bin/env python3
"""Usuwa kadłub z modelu zewnętrznego (assets/models/b17g/b17g_exterior.glb):
kadłubem jest teraz model użytkownika (R75, tools/import_fuselage.py), a z modelu
zewnętrznego zostają skrzydła, gondole silników, śmigła i usterzenie
(z grzbietowym płetwą przed statecznikiem).

Usuwane są trójkąty bryły "body" w pasie szerokości poszycia R75 (z zapasem
MARGIN) poza płetwą i statecznikiem nad poszyciem, oraz resztki nosa i ogona
AI przed i za R75. Śmigła (prop_1..4) bez zmian.

Użycie: python3 tools/strip_exterior_fuselage.py assets/models/b17g/b17g_exterior.glb \
            assets/models/b17g/fuselage/b17f_fuselage.glb assets/models/b17g/b17g_wings.glb
Wymaga: pip install trimesh scipy networkx
"""
import sys
import numpy as np
import trimesh

MARGIN = 1.08
# Grzbietowa płetwa i statecznik pionowy nad poszyciem R75 zostają.
FIN_Z = 5.5
FIN_HALF_X = 0.35
BIN = 0.1


def skin_sections(path):
    s = trimesh.load(path, force="scene")
    for name in s.graph.nodes_geometry:
        if name == "Skin":
            T, g = s.graph[name]
            v = trimesh.transformations.transform_points(s.geometry[g].vertices, T)
            break
    z0, z1 = v[:, 2].min(), v[:, 2].max()
    zs = np.arange(z0, z1 + BIN, BIN)
    sec = []
    for z in zs:
        sel = np.abs(v[:, 2] - z) < BIN
        if sel.sum() < 4:
            sec.append(sec[-1] if sec else (0, 0.1, 0.1, 0.1))
            continue
        vv = v[sel]
        ymin, ymax, hw = vv[:, 1].min(), vv[:, 1].max(), np.abs(vv[:, 0]).max()
        sec.append((0.5 * (ymin + ymax), hw, 0.5 * (ymax - ymin), ymax))
    return zs, np.array(sec)


def main(src, fus, dst):
    zs, sec = skin_sections(fus)
    scene = trimesh.load(src, force="scene")
    out = trimesh.Scene()
    for name in scene.graph.nodes_geometry:
        T, g = scene.graph[name]
        m = scene.geometry[g].copy()
        if name == "body":
            c = m.triangles_center
            i = np.clip(np.round((c[:, 2] - zs[0]) / BIN).astype(int), 0, len(zs) - 1)
            inz = (c[:, 2] > zs[0] - 0.05) & (c[:, 2] < zs[-1] + 0.3)
            yc, hw, hh, ytop = sec[i, 0], sec[i, 1], sec[i, 2], sec[i, 3]
            # Wszystko w pasie szerokości kadłuba R75 (z zapasem) to kadłub AI;
            # skrzydła, gondole i statecznik poziomy leżą dalej na boki.
            cut = inz & (np.abs(c[:, 0]) < hw * MARGIN)
            # Przed nosem i za ogonem R75: resztki nosa i stożka ogonowego AI.
            cut |= ~inz & (np.abs(c[:, 0]) < 1.0)
            # Płetwa grzbietowa, statecznik pionowy i ster nad poszyciem zostają.
            fin = (c[:, 2] > FIN_Z) & (np.abs(c[:, 0]) < FIN_HALF_X) & (c[:, 1] > ytop - 0.08)
            cut &= ~fin
            print("body: removed", int(cut.sum()), "of", len(c))
            m.update_faces(~cut)
            m.remove_unreferenced_vertices()
        out.add_geometry(m, node_name=name, geom_name=name, transform=T)
    out.export(dst)
    print("->", dst)


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2], sys.argv[3])
