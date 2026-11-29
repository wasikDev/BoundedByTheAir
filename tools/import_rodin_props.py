#!/usr/bin/env python3
"""Import wyposażenia wnętrza wygenerowanego w Rodin (Hyper3D) do gry.

Rodin daje pojedynczy obiekt GLB z teksturami PBR, ale w dowolnej skali,
z początkiem w środku bryły i zwykle z teksturami 2048 px. Tu każdy model:
  - łączy się w jedną siatkę z jednym materiałem (jedno wywołanie rysowania
    na wszystkie egzemplarze w samolocie, patrz build_interior_details.py),
  - obraca się wg PROPS (oś długa -> +Y, tył przy ścianie -> -Z),
  - skaluje do rzeczywistej wysokości w metrach,
  - dostaje początek w punkcie montażu: środek X, tył Z = 0, a Y = 0 w
    środku wysokości ("center") albo przy podłodze ("floor"),
  - ma tekstury zmniejszone do TEX px (bazowa, metal/chropowatość, normalne).

Układ wyniku jak modele kompletu R75 (build_interior_details.kit): +Z od
ściany ku patrzącemu, +Y w górę, metry.

Uruchom z katalogu repo:
  python3 tools/import_rodin_props.py [katalog_z_glb]   (domyślnie /mnt/project-files/rodin)
Wymaga: pip install trimesh pillow
Wynik: assets/models/b17g/details/rodin/<nazwa>.glb (+ wypisane wymiary i liczba trójkątów).
Potem: python3 tools/build_interior_details.py (wstawia je w miejsca brył).
"""
import math
import os
import sys

import numpy as np
import trimesh
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = sys.argv[1] if len(sys.argv) > 1 else "/mnt/project-files/rodin"
OUT = os.path.join(ROOT, "assets/models/b17g/details/rodin")
TEX = 512
MAX_TRIS = 12000  # więcej: wygeneruj w Rodin z mniejszą liczbą ścian

# nazwa: wysokość (m, po obrocie wzdłuż +Y), zakotwiczenie, obroty [(oś, stopnie)]
# stosowane po kolei do modelu Rodin (Y w górę). Obroty poprawia się po
# obejrzeniu modelu, jeśli Rodin położył go inaczej.
PROPS = {
    "gasnica": dict(height=0.50, anchor="center", rot=[]),
    "butla_g1": dict(height=0.70, anchor="center", rot=[]),
    "butla_a4": dict(height=0.36, anchor="center", rot=[]),
    "skrzynka_amunicji": dict(height=0.28, anchor="floor", rot=[]),
    "apteczka": dict(height=0.17, anchor="center", rot=[]),
    "spadochron": dict(height=0.22, anchor="center", rot=[]),
    "odbiornik_bc348": dict(height=0.27, anchor="floor", rot=[]),
    "nadajnik_bc375": dict(height=0.58, anchor="floor", rot=[]),
}
AXES = {"x": (1, 0, 0), "y": (0, 1, 0), "z": (0, 0, 1)}


def merged(scene):
    """Jedna siatka z całej sceny (z uv), materiał pierwszej siatki."""
    if isinstance(scene, trimesh.Trimesh):
        return scene, scene.visual.material
    parts = []
    mat = None
    for node in scene.graph.nodes_geometry:
        T, g = scene.graph[node]
        geo = scene.geometry[g].copy()
        geo.apply_transform(T)
        parts.append(geo)
        if mat is None and hasattr(geo.visual, "material"):
            mat = geo.visual.material
    if len(parts) > 1:
        print(f"  uwaga: {len(parts)} siatek, materiał z pierwszej")
    v, f, uv, n, off = [], [], [], [], 0
    for p in parts:
        v.append(p.vertices)
        n.append(p.vertex_normals)
        f.append(p.faces + off)
        has_uv = getattr(p.visual, "uv", None) is not None
        uv.append(p.visual.uv if has_uv else np.zeros((len(p.vertices), 2)))
        off += len(p.vertices)
    m = trimesh.Trimesh(np.vstack(v), np.vstack(f), vertex_normals=np.vstack(n), process=False)
    m.visual = trimesh.visual.TextureVisuals(uv=np.vstack(uv), material=mat)
    return m, mat


def small(img, mode=None):
    if img is None:
        return None
    if mode:
        img = img.convert(mode)
    if max(img.size) > TEX:
        img = img.resize((TEX, TEX), Image.LANCZOS)
    return img


def material(src, name):
    pbr = trimesh.visual.material.PBRMaterial(name="Rodin_" + name)
    if isinstance(src, trimesh.visual.material.PBRMaterial):
        pbr.baseColorTexture = small(src.baseColorTexture, "RGB")
        pbr.metallicRoughnessTexture = small(src.metallicRoughnessTexture, "RGB")
        pbr.normalTexture = small(src.normalTexture, "RGB")
        pbr.baseColorFactor = src.baseColorFactor
        pbr.metallicFactor = 1.0 if src.metallicRoughnessTexture is not None else (src.metallicFactor or 0.0)
        pbr.roughnessFactor = 1.0 if src.metallicRoughnessTexture is not None else (src.roughnessFactor or 0.7)
        if src.metallicFactor is not None and src.metallicRoughnessTexture is not None:
            pbr.metallicFactor = src.metallicFactor
        if src.roughnessFactor is not None and src.metallicRoughnessTexture is not None:
            pbr.roughnessFactor = src.roughnessFactor
    elif src is not None and getattr(src, "image", None) is not None:  # SimpleMaterial
        pbr.baseColorTexture = small(src.image, "RGB")
        pbr.metallicFactor, pbr.roughnessFactor = 0.0, 0.7
    return pbr


def convert(name, path, spec):
    mesh, src = merged(trimesh.load(path))
    for axis, deg in spec["rot"]:
        mesh.apply_transform(trimesh.transformations.rotation_matrix(math.radians(deg), AXES[axis]))
    lo, hi = mesh.bounds
    s = spec["height"] / (hi[1] - lo[1])
    mesh.apply_scale(s)
    lo, hi = mesh.bounds
    y0 = lo[1] if spec["anchor"] == "floor" else (lo[1] + hi[1]) / 2
    mesh.apply_translation((-(lo[0] + hi[0]) / 2, -y0, -lo[2]))
    mesh.visual = trimesh.visual.TextureVisuals(uv=mesh.visual.uv, material=material(src, name))
    tris = len(mesh.faces)
    ext = mesh.extents
    print(f"{name}: {tris} trójkątów, {ext[0]:.3f} x {ext[1]:.3f} x {ext[2]:.3f} m (szer. x wys. x głęb.)")
    if tris > MAX_TRIS:
        raise SystemExit(f"{name}: za dużo trójkątów ({tris} > {MAX_TRIS}); wygeneruj z mniejszą liczbą ścian")
    os.makedirs(OUT, exist_ok=True)
    out = os.path.join(OUT, name + ".glb")
    trimesh.Scene({name: mesh}).export(out, include_normals=True)
    return out


def main():
    found = 0
    for name, spec in PROPS.items():
        path = os.path.join(SRC, name + ".glb")
        if os.path.exists(path):
            convert(name, path, spec)
            found += 1
        else:
            print(f"{name}: brak {path}, zostaje bryła z build_interior_details.py")
    if not found:
        raise SystemExit("nie znaleziono żadnego modelu")


if __name__ == "__main__":
    main()
