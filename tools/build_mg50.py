#!/usr/bin/env python3
"""Szczegółowy model karabinu Browning AN/M2 .50 (wersja lotnicza) na bazie
modelu użytkownika B17_MG50_Prop_Game.glb: te same wymiary, układ i nazwy
materiałów (wylot w -Z, rękojeści w +Z, czop mocowania pod przodem komory),
ale z prawdziwą geometrią zamiast prostych brył i otworów malowanych na
teksturze: perforowana osłona lufy (otwory wycięte), lufa w środku,
tłumik płomieni, komora z fazowanymi krawędziami i nitami, pokrywa
z zawiasem i zatrzaskiem, okna podajnika i wyrzutnika łusek, blok czopa,
rączka napinania z suwakiem, płyta tylna z buforem, rękojeści łopatkowe
i spust motylkowy.

Uruchom z katalogu repo: python3 tools/build_mg50.py
Wymaga: pip install trimesh manifold3d shapely scipy networkx
Wynik: assets/models/b17g/guns/mg50_detail.glb (oryginał użytkownika:
assets/models/b17g/guns/mg50.glb, zostaje jako źródło/porównanie).
Źródła wymiarów: FM 23-65, TM 9-225 (AN/M2: 1.45 m, lufa 36 cali).
"""
import os

import numpy as np
import trimesh
from shapely.geometry import Polygon

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "assets/models/b17g/guns/mg50_detail.glb")

# Wymiary w jednostkach modelu użytkownika (długość 1.512, FlexibleGun
# skaluje do 1.45 m). Oś: -Z wylot, +Y góra, +X prawa strona strzelca.
RX_HALF_W = 0.0625      # połowa szerokości komory
RX_BOT, RX_TOP = -0.078, 0.048
COVER_TOP = 0.088
RX_FRONT, RX_BACK = -0.17, 0.47
JACKET_R, JACKET_IN = 0.029, 0.0255
JACKET_FRONT = -0.83
BARREL_R = 0.0135
MUZZLE_Z = -0.9

SEG = 32
parts = {k: [] for k in ("steel", "dark", "edge", "hardware", "jacket", "grip")}


def add(mat, mesh):
    parts[mat].append(mesh)


def T(x, y, z):
    return trimesh.transformations.translation_matrix((x, y, z))


def rot(axis, deg):
    return trimesh.transformations.rotation_matrix(np.radians(deg), axis)


def box(c, s, mat, R=None):
    m = trimesh.creation.box(extents=s)
    if R is not None:
        m.apply_transform(R)
    m.apply_translation(c)
    add(mat, m)
    return m


def cyl_z(z0, z1, r, mat=None, x=0.0, y=0.0, seg=SEG):
    m = trimesh.creation.cylinder(radius=r, height=abs(z1 - z0), sections=seg)
    m.apply_translation((x, y, 0.5 * (z0 + z1)))
    if mat:
        add(mat, m)
    return m


def cyl_axis(p0, p1, r, mat, seg=20):
    m = trimesh.creation.cylinder(radius=r, segment=np.array([p0, p1], dtype=float), sections=seg)
    add(mat, m)
    return m


def tube_z(z0, z1, r_out, r_in, seg=SEG):
    return trimesh.creation.annulus(r_min=r_in, r_max=r_out, height=abs(z1 - z0), sections=seg).apply_translation(
        (0, 0, 0.5 * (z0 + z1)))


def extrude_xy(poly_pts, z0, z1, mat):
    m = trimesh.creation.extrude_polygon(Polygon(poly_pts), z1 - z0)
    m.apply_translation((0, 0, z0))
    add(mat, m)
    return m


def chamfer_rect(hw, y0, y1, c):
    return [(-hw + c, y0), (hw - c, y0), (hw, y0 + c), (hw, y1 - c), (hw - c, y1), (-hw + c, y1), (-hw, y1 - c), (-hw, y0 + c)]


# --- komora zamka -------------------------------------------------------------
# Korpus: profil z fazowanymi krawędziami, wzdłuż Z.
extrude_xy(chamfer_rect(RX_HALF_W, RX_BOT, RX_TOP, 0.008), RX_FRONT + 0.075, RX_BACK, "dark")
# Pokrywa górna (węższa), lekko wypukła, z listwą zawiasu z przodu i zatrzaskiem z tyłu.
cover = [(-0.056, RX_TOP - 0.002), (0.056, RX_TOP - 0.002), (0.056, COVER_TOP - 0.012),
         (0.045, COVER_TOP - 0.002), (0.0, COVER_TOP), (-0.045, COVER_TOP - 0.002), (-0.056, COVER_TOP - 0.012)]
extrude_xy(cover, -0.04, RX_BACK - 0.03, "dark")
cyl_axis((-0.06, RX_TOP + 0.012, -0.05), (0.06, RX_TOP + 0.012, -0.05), 0.009, "hardware")  # zawias
box((0, COVER_TOP - 0.004, RX_BACK - 0.05), (0.05, 0.012, 0.03), "hardware")             # zatrzask
box((0, COVER_TOP + 0.003, RX_BACK - 0.05), (0.018, 0.01, 0.045), "edge")
# Przetłoczenia na pokrywie (żebra wzmacniające).
for x in (-0.03, 0.03):
    box((x, COVER_TOP - 0.004, 0.2), (0.006, 0.006, 0.38), "edge")
# Okna podajnika po obu stronach (taśma wchodzi z boku) i prowadnica.
for sx in (-1, 1):
    box((sx * (RX_HALF_W - 0.001), RX_TOP - 0.012, 0.02), (0.006, 0.026, 0.12), "steel")
    box((sx * (RX_HALF_W + 0.004), RX_TOP - 0.028, 0.02), (0.008, 0.006, 0.13), "hardware")
    # Płyty boczne: przetłoczenia wzdłużne i nity (rzędy jak na AN/M2).
    box((sx * (RX_HALF_W + 0.0015), 0.012, 0.25), (0.003, 0.008, 0.36), "edge")
    box((sx * (RX_HALF_W + 0.0015), -0.035, 0.2), (0.003, 0.006, 0.42), "edge")
    for k in range(9):
        z = -0.06 + k * 0.06
        cyl_axis((sx * RX_HALF_W, -0.062, z), (sx * (RX_HALF_W + 0.004), -0.062, z), 0.0045, "hardware", 10)
    for k in range(4):
        z = 0.12 + k * 0.09
        cyl_axis((sx * RX_HALF_W, 0.03, z), (sx * (RX_HALF_W + 0.004), 0.03, z), 0.004, "hardware", 10)
# Wyrzutnik łusek pod spodem (ciemne okno) i osłona.
box((0, RX_BOT - 0.001, 0.05), (0.07, 0.004, 0.1), "steel")
box((0, RX_BOT - 0.008, 0.11), (0.08, 0.012, 0.02), "edge")

# Blok czopa z przodu komory: wyższy, z gniazdem lufy i otworem czopa.
extrude_xy(chamfer_rect(RX_HALF_W + 0.004, RX_BOT - 0.014, RX_TOP + 0.004, 0.01), RX_FRONT, RX_FRONT + 0.08, "edge")
cyl_axis((-RX_HALF_W - 0.008, -0.03, RX_FRONT + 0.04), (RX_HALF_W + 0.008, -0.03, RX_FRONT + 0.04), 0.013, "hardware")
# Ucho mocowania pod blokiem (czop kołyski FlexibleGun: y -0.085, z 0).
box((0, -0.088, -0.005), (0.05, 0.022, 0.07), "edge")
cyl_axis((-0.03, -0.09, -0.005), (0.03, -0.09, -0.005), 0.008, "hardware")

# --- rączka napinania (prawa strona): prowadnica, suwak, uchwyt ---------------
box((RX_HALF_W + 0.009, -0.012, 0.21), (0.012, 0.022, 0.3), "edge")
box((RX_HALF_W + 0.016, -0.012, 0.31), (0.012, 0.03, 0.05), "hardware")
cyl_axis((RX_HALF_W + 0.02, -0.012, 0.31), (RX_HALF_W + 0.06, -0.012, 0.33), 0.006, "hardware")
cyl_axis((RX_HALF_W + 0.06, -0.03, 0.33), (RX_HALF_W + 0.06, 0.006, 0.33), 0.011, "grip")

# --- płyta tylna, bufor, rękojeści łopatkowe, spust ---------------------------
extrude_xy(chamfer_rect(RX_HALF_W + 0.003, RX_BOT - 0.004, RX_TOP + 0.008, 0.012), RX_BACK, RX_BACK + 0.025, "edge")
cyl_z(RX_BACK + 0.025, RX_BACK + 0.05, 0.022, "hardware", y=-0.012)
cyl_z(RX_BACK + 0.05, RX_BACK + 0.058, 0.016, "edge", y=-0.012)
GRIP_Z = 0.585
for sx in (-1, 1):
    x = sx * 0.05
    # Ramiona z płyty do rękojeści (górne i dolne) i rękojeść z okładziną.
    cyl_axis((x * 0.9, 0.028, RX_BACK + 0.02), (x, 0.03, GRIP_Z), 0.0075, "steel", 12)
    cyl_axis((x * 0.9, -0.064, RX_BACK + 0.02), (x, -0.07, GRIP_Z), 0.0075, "steel", 12)
    cyl_axis((x, -0.077, GRIP_Z), (x, 0.037, GRIP_Z), 0.0085, "steel", 16)
    cyl_axis((x, -0.06, GRIP_Z + 0.004), (x, 0.02, GRIP_Z + 0.004), 0.0155, "grip", 20)
    for y in (-0.064, 0.024):
        cyl_axis((x, y, GRIP_Z + 0.004), (x, y + 0.004, GRIP_Z + 0.004), 0.017, "hardware", 20)
# Spust motylkowy między rękojeściami.
box((0, -0.015, GRIP_Z - 0.025), (0.07, 0.024, 0.006), "hardware", rot((1, 0, 0), -15))
box((0, -0.03, RX_BACK + 0.06), (0.012, 0.012, 0.06), "edge")

# --- lufa, osłona perforowana, tłumik -------------------------------------------
jacket = tube_z(JACKET_FRONT, RX_FRONT, JACKET_R, JACKET_IN)
holes = []
ROWS, COLS = 6, 15
for i in range(COLS):
    z = JACKET_FRONT + 0.05 + i * (RX_FRONT - JACKET_FRONT - 0.1) / (COLS - 1)
    for j in range(ROWS):
        a = 2 * np.pi * (j + 0.5 * (i % 2)) / ROWS
        # Owalny otwór: walec promieniowy, wydłużony wzdłuż osi lufy.
        h = trimesh.creation.cylinder(radius=0.0058, height=0.016, sections=14)
        h.apply_transform(rot((1, 0, 0), 90))
        h.apply_scale((1.0, 1.0, 1.7))
        h.apply_translation((0, JACKET_R, 0))
        h.apply_transform(rot((0, 0, 1), np.degrees(a)))
        h.apply_translation((0, 0, z))
        holes.append(h)
jacket = trimesh.boolean.difference([jacket, trimesh.util.concatenate(holes)], engine="manifold")
add("jacket", jacket)
# Lufa w osłonie (widoczna przez otwory) i pierścienie osłony.
cyl_z(MUZZLE_Z + 0.04, RX_FRONT, BARREL_R, "steel", seg=24)
cyl_z(JACKET_FRONT - 0.008, JACKET_FRONT + 0.01, JACKET_R + 0.003, "edge")
cyl_z(RX_FRONT - 0.03, RX_FRONT + 0.002, JACKET_R + 0.006, "edge")
# Tłumik płomieni / wzmacniacz odrzutu: stożek z otworem.
hider = trimesh.creation.cone(radius=0.019, height=0.04, sections=SEG)
hider.apply_transform(rot((1, 0, 0), 180))
hider.apply_translation((0, 0, MUZZLE_Z + 0.04))
bore = cyl_z(MUZZLE_Z - 0.01, MUZZLE_Z + 0.06, 0.009, seg=20)
add("hardware", trimesh.boolean.difference([trimesh.boolean.union([hider, cyl_z(MUZZLE_Z + 0.03, MUZZLE_Z + 0.075, 0.0165, seg=SEG)], engine="manifold"), bore], engine="manifold"))


# --- zapis ---------------------------------------------------------------------
MATS = {
    # nazwa: (kolor, metal, chropowatość) — parkeryzowana stal (matowa, mało
    # odbija niebo), krawędzie i okucia jaśniejsze, rękojeści z ciemnego drewna
    "steel": ((0.06, 0.061, 0.058), 0.45, 0.48),
    "dark": ((0.032, 0.033, 0.031), 0.35, 0.62),
    "edge": ((0.05, 0.051, 0.048), 0.45, 0.5),
    "hardware": ((0.11, 0.11, 0.104), 0.6, 0.42),
    "jacket": ((0.04, 0.041, 0.039), 0.4, 0.55),
    "grip": ((0.07, 0.035, 0.016), 0.0, 0.55),
}
scene = trimesh.Scene()
total = 0
for name, meshes in parts.items():
    m = trimesh.util.concatenate(meshes)
    m.merge_vertices()
    m = trimesh.graph.smooth_shade(m, angle=np.radians(35))
    col, met, rough = MATS[name]
    m.visual = trimesh.visual.TextureVisuals(material=trimesh.visual.material.PBRMaterial(
        name=name, baseColorFactor=[*col, 1.0], metallicFactor=met, roughnessFactor=rough))
    total += len(m.faces)
    scene.add_geometry(m, node_name="Prop_" + name, geom_name="Prop_" + name)
scene.export(OUT, include_normals=True)
b = scene.bounds
print(f"{OUT}: {total} trójkątów, z {b[0][2]:.3f}..{b[1][2]:.3f} (długość {b[1][2] - b[0][2]:.3f})")
