#!/usr/bin/env python3
"""Przygotowuje model komory bombowej B-17F użytkownika (Rev7, wariant
"Game_Scenery") do gry: wpasowuje go w kadłub (układ samolotu, przód -Z),
rozcina 12 bomb na osobne węzły (zrzucane w grze) i usuwa łączniki
z kokpitem i radiem z zestawu integracyjnego (u nas grodzie stoją
w z = -1.5 i 2.5, a model radia ma własną gródź).

Model jest okrągły (środek przekroju ~0.75 m nad kładką, promień 1.43 m)
i ma pod kładką wnękę do y = -0.9 m; kadłub samolotu ma przekrój
superelipsy (InteriorData.shell_*), a od kładki do spodu jest tylko ~0.45 m.
Dlatego:
  * kładka, liny, słupki środkowe i obramowania drzwi grodzi przechodzą
    sztywno (tylko przesunięcie, szerokość przejścia bez zmian),
  * poszycie, wręgi, ściany wnęki i grodzie są przenoszone promieniście
    na przekrój kadłuba (kąt od środka przekroju zachowany, promień
    w proporcji do promienia modelu w tym kierunku),
  * między tymi strefami przejście płynne (wagi), więc nic się nie rwie,
  * bomby przenoszone sztywnie (środek przez to samo odwzorowanie)
    i powiększone 1.2x do wymiarów AN-M64 (500 lb, śr. 0.36 m, dł. 1.5 m).

Użycie:
  python3 -I tools/import_bombbay.py B17_Bay_Game_Scenery.glb assets/models/b17g/bombbay/b17f_bomb_bay.glb
Wymaga: pip install trimesh scipy networkx
"""
import json
import math
import sys

import numpy as np
import trimesh

# Przekrój kadłuba wnętrza (tools/gen_m1_data.py, SHELL): z, środek y,
# półszerokość, półwysokość; superelipsa n = 2.4.
SHELL = [(-3.0, -0.15, 1.1, 1.4), (2.5, -0.05, 1.12, 1.45), (6.5, -0.05, 1.08, 1.4)]
SHELL_N = 2.4
# Model -> samolot wzdłuż osi: grodzie modelu (z = +-1.915) na grodziach
# komory (-1.5 i 2.5); tylna 2 cm przed grodzią modelu radia (z = 2.51).
Z_FRONT, Z_REAR = -1.5, 2.49
MODEL_BULK = 1.915
# Kładka modelu (y = 0) na podłodze kadłuba (y = -1.0).
FLOOR_Y = -1.0
# Środek przekroju modelu i "środek" przekroju samolotu, z którego rzutujemy:
# dobrany tak, by dolna krawędź poszycia modelu (1.186, -0.128) wypadła
# na poszyciu na wysokości podłogi.
MODEL_C = 0.75
CRAFT_C = -0.31
# Strefa sztywna: |x| < RIGID_X (pełna waga do RIGID_X0), y modelu < RIGID_Y.
RIGID_X0, RIGID_X = 0.40, 0.62
RIGID_Y0, RIGID_Y = 1.25, 1.75
BOMB_SCALE = 1.2
DROP_PREFIXES = ("R6_Join_", "90_Inert_Scenery")


def shell_sec(z):
    if z <= SHELL[0][0]:
        return SHELL[0][1:]
    for a, b in zip(SHELL, SHELL[1:]):
        if z <= b[0]:
            t = (z - a[0]) / (b[0] - a[0])
            return tuple(a[i] + (b[i] - a[i]) * t for i in (1, 2, 3))
    return SHELL[-1][1:]


def zmap(z):
    return Z_FRONT + (z + MODEL_BULK) * (Z_REAR - Z_FRONT) / (2 * MODEL_BULK)


def craft_radius(theta, z):
    """Odległość od (0, CRAFT_C) do poszycia w kierunku theta (od góry)."""
    cy, a, b = shell_sec(z)
    dx, dy = math.sin(theta), math.cos(theta)
    lo, hi = 0.0, 4.0
    for _ in range(40):
        t = 0.5 * (lo + hi)
        x, y = dx * t, CRAFT_C + dy * t - cy
        if abs(x / a) ** SHELL_N + abs(y / b) ** SHELL_N > 1.0:
            hi = t
        else:
            lo = t
    return lo


def build_model_profile(skin, lower):
    """Promień modelu (od (0, MODEL_C)) w funkcji kąta: poszycie + ściany
    wnęki + dno wnęki (y = -0.9)."""
    pts = np.vstack([skin, lower])
    pts = pts[pts[:, 0] >= 0]
    ang = np.arctan2(pts[:, 0], pts[:, 1] - MODEL_C)
    rad = np.hypot(pts[:, 0], pts[:, 1] - MODEL_C)
    order = np.argsort(ang)
    ang, rad = ang[order], rad[order]
    # Dno wnęki: od ostatniego punktu ściany do osi.
    bottom_a = np.linspace(ang[-1] + 1e-3, math.pi, 30)
    bottom_r = (MODEL_C + 0.9) / np.maximum(-np.cos(bottom_a), 1e-3)
    ang = np.concatenate([ang, bottom_a])
    rad = np.concatenate([rad, bottom_r])
    return ang, rad


class Mapper:
    def __init__(self, prof_a, prof_r):
        self.pa, self.pr = prof_a, prof_r
        self._cache = {}

    def model_radius(self, theta):
        return np.interp(np.abs(theta), self.pa, self.pr)

    def craft_r(self, theta, z):
        key = (round(float(abs(theta)), 3), round(float(z), 2))
        if key not in self._cache:
            self._cache[key] = craft_radius(abs(theta), z)
        return self._cache[key]

    def rigid(self, p):
        x, y, z = p
        return np.array([x, FLOOR_Y + y, zmap(z)])

    def radial(self, p):
        x, y, z = p
        zz = zmap(z)
        theta = math.atan2(x, y - MODEL_C)
        r = math.hypot(x, y - MODEL_C)
        rm = self.model_radius(theta)
        rc = self.craft_r(theta, zz)
        k = r * rc / rm
        return np.array([math.sin(theta) * k, CRAFT_C + math.cos(theta) * k, zz])

    @staticmethod
    def weight(p):
        x, y, _ = p
        wx = 1.0 - np.clip((abs(x) - RIGID_X0) / (RIGID_X - RIGID_X0), 0.0, 1.0)
        wy = 1.0 - np.clip((y - RIGID_Y0) / (RIGID_Y - RIGID_Y0), 0.0, 1.0)
        w = wx * wy
        return w * w * (3 - 2 * w)

    def map(self, p):
        w = self.weight(p)
        if w >= 1.0:
            return self.rigid(p)
        if w <= 0.0:
            return self.radial(p)
        return w * self.rigid(p) + (1.0 - w) * self.radial(p)


def section_points(mesh, z):
    sec = mesh.section(plane_origin=[0, 0, z], plane_normal=[0, 0, 1])
    return np.asarray(sec.vertices)[:, :2]


def main(src, dst):
    scene = trimesh.load(src, force="scene")
    geoms = {}
    for node in scene.graph.nodes_geometry:
        T, gname = scene.graph[node]
        g = scene.geometry[gname].copy()
        g.apply_transform(T)
        geoms[node] = g
    skin = section_points(geoms["01_Curved_Fuselage__olive_skin"], 0.2)
    lower = section_points(geoms["04_Open_Lower_Panels__olive_skin"], 0.2)
    mapper = Mapper(*build_model_profile(skin, lower))

    out = trimesh.Scene()
    for node, g in geoms.items():
        if node.startswith(DROP_PREFIXES):
            continue
        g.vertices = np.array([mapper.map(v) for v in g.vertices])
        out.add_geometry(g, node_name=node, geom_name=node)

    # Bomby: korpusy (prop_olive) wyznaczają środki; paski i stateczniki
    # przypisane do najbliższego korpusu.
    bodies = geoms["90_Inert_Scenery__prop_olive"].split(only_watertight=False)
    centers = np.array([b.bounds.mean(axis=0) for b in bodies])
    parts = {i: {} for i in range(len(bodies))}
    for mat in ("prop_olive", "prop_stripe", "prop_tail"):
        for c in geoms["90_Inert_Scenery__" + mat].split(only_watertight=False):
            cc = c.bounds.mean(axis=0)
            # Odległość w przekroju (stateczniki są za korpusem wzdłuż z).
            d = np.hypot(centers[:, 0] - cc[0], centers[:, 1] - cc[1]) + 0.05 * np.maximum(
                0, np.abs(centers[:, 2] - cc[2]) - 0.7)
            parts[int(np.argmin(d))].setdefault(mat, []).append(c)
    info = []
    for i, c in enumerate(centers):
        side = "L" if c[0] < 0 else "R"
        # Rząd od dołu (0) do góry (2), przód (0) / tył (1).
        level = int(round((c[1] - 0.13) / 0.34))
        col = 0 if c[2] < 0 else 1
        name = f"Bomb_{side}{level}{col}"
        pos = mapper.map(c)
        # Stos przy burcie: środek bomby nie przesuwa się w stronę kładki
        # bardziej niż w modelu (zachowujemy prześwit od lin).
        T = np.eye(4)
        T[:3, 3] = pos
        scene_node = name
        out.graph.update(frame_from=out.graph.base_frame, frame_to=scene_node, matrix=T)
        for mat, comps in parts[i].items():
            m = trimesh.util.concatenate(comps)
            m.apply_translation(-c)
            m.apply_scale(BOMB_SCALE)
            out.add_geometry(m, node_name=f"{name}__{mat}", geom_name=f"{name}__{mat}", parent_node_name=scene_node)
        info.append({"name": name, "pos": [round(float(v), 4) for v in pos],
                     "radius": round(0.145 * BOMB_SCALE, 3)})
    info.sort(key=lambda b: b["name"])
    out.export(dst)
    print(json.dumps(info, indent=1))
    for n in ("06_Catwalk__walkway", "11_Safety_Ropes__rope_olive", "01_Curved_Fuselage__olive_skin",
              "04_Open_Lower_Panels__olive_skin", "08_End_Bulkheads__olive_skin", "10_Central_Supports__olive_ribs"):
        g = out.geometry[n]
        print(n, np.round(g.bounds, 3).tolist())


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
