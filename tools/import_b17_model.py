#!/usr/bin/env python3
"""Przygotowuje model zewnętrzny B-17 wygenerowany przez AI (image-to-3D)
do gry: skaluje do rozpiętości 31.62 m, obraca nosem na -Z (Godot),
ustawia w układzie samolotu (1/4 cięciwy skrzydła ~ z=0, oś kadłuba ~ y=0),
wycina 4 śmigła jako osobne węzły (obrót wokół osi piasty) i upraszcza
siatkę do budżetu trójkątów.

Użycie: python3 tools/import_b17_model.py ŹRÓDŁO.glb assets/models/b17g/b17g_exterior.glb
Wymaga: pip install trimesh fast-simplification scipy networkx
"""
import sys
import numpy as np
import trimesh
import fast_simplification

WINGSPAN_M = 31.62
# Przesunięcie po skalowaniu i obrocie (zmierzone na base.glb, 2026-11-23).
OFFSET = np.array([0.0, -2.3, 4.7])
# Piasty śmigieł w układzie samolotu (x, y) i czubek kołpaka (z), nr 1..4 od lewej.
HUBS = [(-6.60, -0.18, -3.87), (-3.16, -0.61, -4.40), (3.16, -0.61, -4.40), (6.60, -0.18, -3.87)]
PROP_RADIUS = 1.85
PROP_DEPTH = 0.70      # od czubka kołpaka w tył
SPINNER_DEPTH = 0.45   # bliżej osi bierzemy wszystko (kołpak)
COWL_RADIUS = 0.78     # dalej w tył tylko łopaty, nie osłona silnika
BODY_TRIS = 150000
# Wnętrze kadłuba, w którym chodzi załoga (patrz Z_MAP w gen_m1_data.py).
# Siatka AI ma tu wewnętrzne ścianki i odwrócone trójkąty, które przebijały
# się przez ściany wnętrza; usuwamy trójkąty o środku w tej bryle.
CABIN_MIN = np.array([-0.93, -1.0, -4.5])
CABIN_MAX = np.array([0.93, 0.95, 9.8])
PROP_TRIS = 6000


def simplify(mesh, target):
    if len(mesh.faces) <= target:
        return mesh
    ratio = 1.0 - target / len(mesh.faces)
    v, f = fast_simplification.simplify(mesh.vertices.astype(np.float32), mesh.faces.astype(np.int32), ratio)
    return trimesh.Trimesh(v, f, process=True)


def main(src, dst):
    m = trimesh.load(src, force="mesh")
    span = np.ptp(m.vertices[:, 0])
    s = WINGSPAN_M / span
    v = m.vertices * s
    v[:, 2] = -v[:, 2]          # nos na -Z
    v[:, 0] = -v[:, 0]          # obrót 180° wokół Y (zachowuje skrętność)
    v = v + OFFSET
    m = trimesh.Trimesh(v, m.faces, process=False)
    c = m.triangles_center
    prop_mask = np.zeros(len(m.faces), dtype=bool)
    props = []
    for i, (hx, hy, hz) in enumerate(HUBS):
        r = np.hypot(c[:, 0] - hx, c[:, 1] - hy)
        dz = c[:, 2] - hz
        sel = (dz >= -0.05) & (r < PROP_RADIUS) & (((dz < SPINNER_DEPTH)) | ((dz < PROP_DEPTH) & (r > COWL_RADIUS)))
        sel &= ~prop_mask
        prop_mask |= sel
        pm = m.submesh([np.where(sel)[0]], append=True)
        pm.vertices -= np.array([hx, hy, hz + 0.3])
        props.append(simplify(pm, PROP_TRIS))
    body = m.submesh([np.where(~prop_mask)[0]], append=True)
    body = simplify(body, BODY_TRIS)
    c = body.triangles_center
    inside = np.all((c > CABIN_MIN) & (c < CABIN_MAX), axis=1)
    print("cabin faces removed", int(inside.sum()))
    body.update_faces(~inside)
    body.remove_unreferenced_vertices()
    # UWAGA: w nosie siatka AI ma wewnętrzne ścianki, które z kokpitu widać
    # przez wiatrochron jako "odłamki" (odwracanie normalnych nie pomaga).
    scene = trimesh.Scene()
    mat = trimesh.visual.material.PBRMaterial(baseColorFactor=[160, 163, 158, 255], metallicFactor=0.7, roughnessFactor=0.45)
    body.visual = trimesh.visual.TextureVisuals(material=mat)
    scene.add_geometry(body, node_name="body", geom_name="body")
    for i, pm in enumerate(props):
        hx, hy, hz = HUBS[i]
        pm.visual = trimesh.visual.TextureVisuals(material=mat)
        tf = trimesh.transformations.translation_matrix([hx, hy, hz + 0.3])
        scene.add_geometry(pm, node_name="prop_%d" % (i + 1), geom_name="prop_%d" % (i + 1), transform=tf)
    scene.export(dst)
    print("body tris", len(body.faces), "props", [len(p.faces) for p in props],
          "bounds", np.round(body.bounds, 2).tolist())


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
