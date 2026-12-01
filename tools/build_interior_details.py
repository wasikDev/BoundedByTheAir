#!/usr/bin/env python3
"""Detale wnętrza kadłuba R75 (wyposażenie, którego nie ma w modelu
użytkownika): gaśnice, apteczki, butle tlenu (pary G-1 i przenośne A-4),
regulatory tlenu z wężem, skrzynki gniazd interkomu, spadochrony
naramienne, wiązki kabli i linki sterowe pod sufitem, skrzynki amunicji
w ogonie, roboczy panel mechanika (HIST-TODO: wg zdjęć) i wnętrze
wieżyczki górnej (celownik odblaskowy, rękojeści sterownicze, skrzynki
amunicji, fartuch pierścienia).

Rzeczy na ścianach są stawiane na poszyciu: promień od osi kadłuba do
siatki "Skin" (b17f_fuselage.glb, układ samolotu), więc trzymają się
kształtu R75. Tylko grafika (bez kolizji): wystają z poszycia najwyżej
ok. 15 cm, z dala od przejść.

Węzły (FuselageModel.add_details / AircraftNode):
  Det_<materiał>              - stałe, chowane w widoku z zewnątrz,
  R71_Gorna_Det_<materiał>    - obracane z wieżyczką górną (azymut),
  R71_Gorna_Celownik_<mat.>   - celownik w kołysce karabinów (podniesienie).

Uruchom z katalogu repo: python3 tools/build_interior_details.py
Wymaga: pip install trimesh rtree
Wynik: assets/models/b17g/details/interior_details.glb
Źródła: AN 01-20EF-1 (B-17F: wyposażenie tlenowe A-12, gaśnice CO2,
apteczki "First Aid Kit, Aeronautic"), zdjęcia muzealne
(/mnt/project-files/reference/b17_interior/).
"""
import math
import os

import numpy as np
import trimesh

import eng_panel_layout as EP

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
FUSELAGE = os.path.join(ROOT, "assets/models/b17g/fuselage/b17f_fuselage.glb")
OUT = os.path.join(ROOT, "assets/models/b17g/details/interior_details.glb")

# Podłogi (wierzch y, jak tools/gen_m1_data.py).
NOSE_Y, DECK_Y, LANDING_Y, RADIO_Y, WAIST_Y = -0.78, -0.25, -0.555, -0.58, -0.5
WAIST_REAR = 8.8
# Wieżyczka górna (AircraftNode.R75_TOP_TURRET): środek obrotu, lufy w spoczynku do tyłu.
TOP_CENTER = np.array([0.0, 1.92, -1.76])  # R87: 0.36 m wyżej
TOP_EYE = np.array([0.0, 0.1, 0.12])

# materiał: (kolor sRGB, metal, chropowatość, emisja); w glTF zapis liniowy.
MATS = {
    "red": ((0.58, 0.07, 0.05), 0.2, 0.5, None),
    "black": ((0.07, 0.07, 0.065), 0.2, 0.6, None),
    "steel": ((0.5, 0.51, 0.5), 0.6, 0.45, None),
    "od": ((0.27, 0.29, 0.18), 0.05, 0.75, None),
    "canvas": ((0.4, 0.38, 0.26), 0.0, 0.9, None),
    "white": ((0.82, 0.8, 0.74), 0.0, 0.6, None),
    "yellow": ((0.82, 0.64, 0.1), 0.15, 0.5, None),
    "hose": ((0.17, 0.25, 0.13), 0.0, 0.75, None),
    "brass": ((0.66, 0.52, 0.26), 0.7, 0.4, None),
    "cable": ((0.09, 0.09, 0.085), 0.0, 0.7, None),
    "wire": ((0.26, 0.27, 0.27), 0.2, 0.6, None),
    "gauge": ((0.05, 0.05, 0.05), 0.0, 0.4, None),
    "ivory": ((0.9, 0.87, 0.76), 0.0, 0.5, None),
    "reticle": ((1.0, 0.55, 0.15), 0.0, 0.4, (1.0, 0.45, 0.1)),
    "lens": ((0.7, 0.8, 0.75), 0.0, 0.05, None),
    "alu": ((0.5, 0.51, 0.49), 0.4, 0.5, None),
    "blue": ((0.12, 0.25, 0.55), 0.0, 0.6, None),
}


def to_linear(c):
    return [((v / 12.92) if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4) for v in c]


groups = {}


def add(group, mat, mesh):
    groups.setdefault(group, {}).setdefault(mat, []).append(mesh)


# --- komplet detali R75 (paczka użytkownika: B17F_Detale_wnetrza_R75) ----------
# Modele w metrach, oś +Z od płyty montażowej ku patrzącemu, +Y w górę nadruku,
# początek = punkt montażu: macierz frame() (lokalne +Z = normalna ściany)
# stawia je wprost na ścianie. Siatki łączone wg materiału modelu (Kit_<mat>).
KIT_DIR = os.path.join(ROOT, "assets/models/b17g/details/kit")
_kit_cache = {}
KIT_PBR = {}


def kit(asset, m, scale=1.0, group="Det"):
    """Wstawia model kompletu (np. "04_panels/B17F_intercom") w układzie `m`."""
    if asset not in _kit_cache:
        sc = trimesh.load(os.path.join(KIT_DIR, asset + ".glb"))
        parts = []
        for node in sc.graph.nodes_geometry:
            T, g = sc.graph[node]
            geo = sc.geometry[g].copy()
            geo.apply_transform(T)
            name = geo.visual.material.name
            KIT_PBR.setdefault(name, geo.visual.material)
            parts.append((name, geo))
        _kit_cache[asset] = parts
    S = np.diag([scale, scale, scale, 1.0])
    for name, geo in _kit_cache[asset]:
        # Normalne z pliku (krawędzie jak u autora), obracane razem z modelem.
        g = trimesh.Trimesh(vertices=geo.vertices.copy(), faces=geo.faces.copy(),
                            vertex_normals=geo.vertex_normals.copy(), process=False)
        T = m @ S
        g.vertices = trimesh.transform_points(g.vertices, T)
        n = geo.vertex_normals @ T[:3, :3].T
        g.vertex_normals = n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)
        add(group, ("kit", name), g)


# --- modele z Rodin (tools/import_rodin_props.py) -----------------------------
# Ten sam układ co komplet R75. Gdy plik jest, zastępuje bryłę danego
# przedmiotu; egzemplarze to węzły Det_Rodin_<nazwa>_<i> dzielące jedną
# siatkę i teksturę (StaticBatcher w grze łączy je jak inne detale).
RODIN_DIR = os.path.join(ROOT, "assets/models/b17g/details/rodin")
_rodin_cache = {}
RODIN = {}


def rodin(name, m, scale=1.0):
    """Wstawia model Rodin `name` w układzie `m`; False, gdy go nie ma."""
    path = os.path.join(RODIN_DIR, name + ".glb")
    if not os.path.exists(path):
        return False
    if name not in _rodin_cache:
        sc = trimesh.load(path)
        geo = list(sc.geometry.values())[0] if isinstance(sc, trimesh.Scene) else sc
        _rodin_cache[name] = geo
    RODIN.setdefault(name, []).append(m @ np.diag([scale, scale, scale, 1.0]))
    return True



def standing(p, facing, yaw_deg=0.0):
    """Macierz dla modelu Rodin stojącego na blacie/podłodze w punkcie p:
    +Y w górę, przód modelu (+Z) w poziomym kierunku `facing`."""
    f = np.array([facing[0], 0.0, facing[2]], dtype=float)
    f /= np.linalg.norm(f)
    m = np.eye(4)
    m[:3, 0], m[:3, 1], m[:3, 2], m[:3, 3] = np.cross((0.0, 1.0, 0.0), f), (0.0, 1.0, 0.0), f, p
    return m @ rot((0, 1, 0), yaw_deg)


def flat(p, up_dir):
    """Macierz dla modelu leżącego na blacie w punkcie p: +Z modelu w górę,
    góra nadruku (+Y) w kierunku `up_dir` (poziomym)."""
    y = np.asarray(up_dir, dtype=float)
    y /= np.linalg.norm(y)
    z = np.array([0.0, 1.0, 0.0])
    x = np.cross(y, z)
    m = np.eye(4)
    m[:3, 0], m[:3, 1], m[:3, 2], m[:3, 3] = x, y, z, p
    return m


# --- poszycie: punkty na ścianie ---------------------------------------------
_scene = trimesh.load(FUSELAGE)
_T, _g = _scene.graph["Skin"]
SKIN = _scene.geometry[_g].copy()
SKIN.apply_transform(_T)
_ray = trimesh.ray.ray_triangle.RayMeshIntersector(SKIN)


def skin_hit(origin, direction):
    """Najbliższy punkt poszycia na promieniu i normalna do wnętrza (albo None)."""
    o = np.array([origin], dtype=float)
    d = np.array([direction], dtype=float)
    d /= np.linalg.norm(d)
    locs, idx_ray, idx_tri = _ray.intersects_location(o, d, multiple_hits=True)
    if len(locs) == 0:
        return None
    k = int(np.argmin(np.linalg.norm(locs - o[0], axis=1)))
    p = locs[k]
    n = SKIN.face_normals[idx_tri[k]].copy()
    if np.dot(n, o[0] - p) < 0.0:
        n = -n
    return p, n


def wall(z, y, side):
    """Ściana burty na wysokości y (side -1 lewa, +1 prawa): punkt, normalna."""
    h = skin_hit((0.0, y, z), (side, 0.0, 0.0))
    if h is None:
        raise SystemExit(f"brak poszycia: z={z} y={y} strona={side}")
    p, n = h
    # Na ścianę montuje się pionowo: normalna bez składowej pionowej.
    n = np.array([n[0], 0.0, n[2]])
    return p, n / np.linalg.norm(n)


def frame(p, n, standoff=0.0):
    """Macierz 4x4: +Z lokalne = normalna (do wnętrza), +Y w górę, początek na ścianie."""
    n = np.asarray(n, dtype=float)
    n /= np.linalg.norm(n)
    up = np.array([0.0, 1.0, 0.0])
    u = up - np.dot(up, n) * n
    if np.linalg.norm(u) < 1e-3:
        u = np.array([0.0, 0.0, -1.0])
    u /= np.linalg.norm(u)
    x = np.cross(u, n)
    m = np.eye(4)
    m[:3, 0], m[:3, 1], m[:3, 2] = x, u, n
    m[:3, 3] = np.asarray(p) + n * standoff
    return m


# --- bryły w układzie lokalnym -------------------------------------------------
class Kit:
    """Zbiera bryły w układzie lokalnym `m` (4x4) do grupy."""

    def __init__(self, group, m):
        self.group, self.m = group, m

    def _put(self, mat, mesh):
        mesh.apply_transform(self.m)
        add(self.group, mat, mesh)
        return mesh

    def box(self, c, s, mat, R=None):
        b = trimesh.creation.box(extents=s)
        if R is not None:
            b.apply_transform(R)
        b.apply_translation(c)
        return self._put(mat, b)

    def cyl(self, p0, p1, r, mat, seg=18):
        return self._put(mat, trimesh.creation.cylinder(radius=r, segment=np.array([p0, p1], dtype=float),
                                                        sections=seg))

    def disc(self, c, r, t, mat, seg=24):
        """Krążek na ścianie (oś wzdłuż +Z lokalnego)."""
        c = np.asarray(c, dtype=float)
        return self.cyl(c, c + (0.0, 0.0, t), r, mat, seg)

    def ring(self, c, r, tube, axis, mat, seg=28):
        t = trimesh.creation.torus(major_radius=r, minor_radius=tube, major_sections=seg, minor_sections=8)
        # torus w trimesh leży w płaszczyźnie XY (oś Z)
        if axis == "y":
            t.apply_transform(trimesh.transformations.rotation_matrix(math.pi / 2, (1, 0, 0)))
        t.apply_translation(c)
        return self._put(mat, t)

    def sphere(self, c, r, mat):
        s = trimesh.creation.icosphere(subdivisions=2, radius=r)
        s.apply_translation(c)
        return self._put(mat, s)


def rot(axis, deg):
    return trimesh.transformations.rotation_matrix(math.radians(deg), axis)


# --- wyposażenie (układ lokalny: +Z od ściany, +Y w górę) ----------------------
def extinguisher(m):
    """Gaśnica CO2: czerwona butla w dwóch obejmach, zawór, wąż i tuba."""
    if rodin("gasnica", m):
        return
    k = Kit("Det", m)
    r, h = 0.055, 0.42
    k.box((0, 0.0, 0.012), (0.06, 0.3, 0.024), "od")                     # wspornik
    k.cyl((0, -h / 2, 0.08), (0, h / 2, 0.08), r, "red")
    k.sphere((0, h / 2, 0.08), r * 0.98, "red")
    for y in (-0.1, 0.1):
        k.cyl((0, y - 0.012, 0.08), (0, y + 0.012, 0.08), r + 0.006, "steel")
    k.cyl((0, h / 2 + 0.03, 0.08), (0, h / 2 + 0.09, 0.08), 0.014, "brass")   # zawór
    k.box((0.04, h / 2 + 0.085, 0.08), (0.08, 0.012, 0.02), "black")         # dźwignia
    k.cyl((0, h / 2 + 0.07, 0.08), (-0.06, h / 2 + 0.02, 0.1), 0.009, "black")
    k.cyl((-0.06, h / 2 + 0.02, 0.1), (-0.075, -0.05, 0.12), 0.009, "black")   # wąż
    k.cyl((-0.075, -0.05, 0.12), (-0.075, -0.15, 0.12), 0.025, "black")      # tuba
    k.box((0, 0.02, 0.08 + r), (0.05, 0.07, 0.004), "white")                  # tabliczka


def first_aid(m):
    """Apteczka lotnicza: oliwkowa skrzynka z krzyżem na białym polu."""
    if rodin("apteczka", m, 1.0):
        return
    k = Kit("Det", m)
    w, h, d = 0.24, 0.17, 0.075
    k.box((0, 0, d / 2 + 0.01), (w, h, d), "od")
    k.box((0, 0, d + 0.012), (w - 0.02, h - 0.02, 0.004), "canvas")
    k.disc((0, 0, d + 0.013), 0.05, 0.003, "white")
    k.box((0, 0, d + 0.0175), (0.06, 0.018, 0.003), "red")
    k.box((0, 0, d + 0.0175), (0.018, 0.06, 0.003), "red")
    for x in (-0.07, 0.07):
        k.box((x, h / 2 - 0.02, d + 0.014), (0.02, 0.03, 0.006), "steel")    # zatrzaski


def oxygen_pair(m, n=2, r=0.075, h=0.55):
    """Butle tlenu G-1 (żółte) w obejmach, ze złączem i przewodem."""
    xs = [(i - (n - 1) / 2) * (2 * r + 0.02) for i in range(n)]
    if os.path.exists(os.path.join(RODIN_DIR, "butla_g1.glb")):
        # model Rodin ma obejmy; wysokość modelu 0.70 m = h + 2r dla (0.075, 0.55)
        s = (h + 2 * r) / 0.70
        rodin("butla_g1", m, s)
        step = (_rodin_cache["butla_g1"].extents[0] * s + 0.01)
        RODIN["butla_g1"].pop()
        for i in range(n):
            x = (i - (n - 1) / 2) * step
            rodin("butla_g1", m @ trimesh.transformations.translation_matrix((x, 0.0, 0.0)), s)
        return
    k = Kit("Det", m)
    for x in xs:
        k.cyl((x, -h / 2, r + 0.02), (x, h / 2, r + 0.02), r, "yellow")
        k.sphere((x, h / 2, r + 0.02), r * 0.97, "yellow")
        k.sphere((x, -h / 2, r + 0.02), r * 0.97, "yellow")
        k.cyl((x, h / 2 + r * 0.8, r + 0.02), (x, h / 2 + r * 0.8 + 0.05, r + 0.02), 0.012, "brass")
    for y in (-h / 4, h / 4):
        k.box((0, y, 0.01), (2 * r * n + 0.04, 0.03, 0.02), "od")
        for x in xs:
            k.ring((x, y, r + 0.02), r + 0.004, 0.006, "y", "steel")
    if n > 1:
        k.cyl((xs[0], h / 2 + r * 0.8 + 0.05, r + 0.02), (xs[-1], h / 2 + r * 0.8 + 0.05, r + 0.02), 0.008, "brass")
    k.cyl((xs[-1], h / 2 + r * 0.8 + 0.05, r + 0.02), (xs[-1] + 0.08, h / 2 + 0.25, 0.03), 0.008, "brass")


def walkaround(m):
    """Przenośna butla tlenu A-4 (mała, żółta) w uchwycie, z regulatorem."""
    if rodin("butla_a4", m):
        return
    k = Kit("Det", m)
    k.box((0, 0, 0.01), (0.1, 0.22, 0.02), "od")
    k.cyl((0, -0.14, 0.07), (0, 0.12, 0.07), 0.05, "yellow")
    k.sphere((0, 0.12, 0.07), 0.049, "yellow")
    k.sphere((0, -0.14, 0.07), 0.049, "yellow")
    k.cyl((0, 0.16, 0.07), (0, 0.2, 0.07), 0.018, "black")
    k.disc((0, 0.2, 0.088), 0.02, 0.004, "gauge")
    k.ring((0, 0.0, 0.07), 0.053, 0.005, "y", "steel")


def regulator(m):
    """Regulator tlenu A-12: skrzynka z manometrem, wskaźnikiem przepływu
    i dźwignią, wąż karbowany w pętli do maski."""
    # Model Rodin: 0.5 m razem z wężem, skrzynka w górnej części; środek
    # skrzynki tam, gdzie środek bryły (rury tlenu dochodzą do tego punktu).
    if rodin("regulator_a12", m @ trimesh.transformations.translation_matrix((0.0, -0.12, 0.0))):
        return
    k = Kit("Det", m)
    k.box((0, 0, 0.035), (0.15, 0.22, 0.07), "od")
    for y, r in ((0.05, 0.03), (-0.035, 0.022)):
        k.disc((0, y, 0.07), r + 0.005, 0.006, "steel")
        k.disc((0, y, 0.071), r, 0.006, "gauge")
        k.box((0.006, y + 0.008, 0.078), (0.003, r * 0.9, 0.002), "ivory", R=rot((0, 0, 1), -35))
    k.box((0.05, -0.085, 0.08), (0.03, 0.016, 0.02), "red")               # dźwignia awaryjna
    k.cyl((0, -0.11, 0.035), (0, -0.16, 0.06), 0.016, "hose")
    pts = [(0, -0.16, 0.06), (0.03, -0.28, 0.09), (0.05, -0.38, 0.1), (0.02, -0.46, 0.09)]
    for a, b in zip(pts, pts[1:]):
        k.cyl(a, b, 0.015, "hose", seg=12)
        for t in np.linspace(0.15, 0.85, 3):
            c = np.asarray(a) + (np.asarray(b) - np.asarray(a)) * t
            k.cyl(c - (0, 0.004, 0), c + (0, 0.004, 0), 0.018, "hose", seg=12)
    k.box((0.02, -0.48, 0.09), (0.03, 0.03, 0.03), "black")               # złącze maski


def jack_box(m, headset=True, hook_z=1.0):
    """Skrzynka interkomu (model kompletu: przełącznik stanowisk, gniazda),
    obok wieszak ze słuchawkami (hook_z: +1 za skrzynką, -1 przed nią)."""
    kit("04_panels/B17F_intercom", m)
    if headset:
        dx = 0.13 * hook_z * (1.0 if m[2, 0] >= 0.0 else -1.0)
        hook = m @ trimesh.transformations.translation_matrix((dx, 0.03, 0.0))
        kit("07_fittings/B17F_phonehook", hook)
        kit("05_equipment/B17F_headset", hook @ trimesh.transformations.translation_matrix((0.0, -0.1, 0.03)))


def parachute(m):
    """Spadochron naramienny (pakunek) na wieszaku, z czerwonym uchwytem."""
    if rodin("spadochron", m):
        return
    k = Kit("Det", m)
    k.box((0, 0, 0.065), (0.32, 0.22, 0.12), "canvas")
    k.box((0, 0, 0.127), (0.3, 0.2, 0.006), "od")
    for x in (-0.13, 0.13):
        k.box((x, 0.0, 0.13), (0.03, 0.2, 0.006), "od")
        k.box((x, 0.08, 0.135), (0.035, 0.025, 0.01), "steel")
    k.box((0.07, -0.03, 0.14), (0.06, 0.03, 0.015), "red")                # uchwyt
    k.cyl((0, 0.11, 0.06), (0, 0.17, 0.02), 0.006, "steel")


def flak_vest(m):
    """Kamizelka przeciwodłamkowa M1 na haku przy burcie (tylko model Rodin)."""
    rodin("kamizelka_m1", m)


def ammo_box(m, w=0.26, h=0.3, d=0.5):
    """Skrzynka amunicji .50 przy podłodze (oliwkowa, z pokrywą i rączką)."""
    if rodin("skrzynka_amunicji", m, h / 0.28):
        return
    k = Kit("Det", m)
    k.box((0, h / 2, d / 2 + 0.02), (w, h, d), "od")
    k.box((0, h + 0.008, d / 2 + 0.02), (w + 0.01, 0.016, d + 0.01), "od")
    k.box((0, h + 0.025, d / 2 + 0.02), (0.03, 0.015, 0.12), "black")
    for z in (0.08, d - 0.04):
        k.box((0, h / 2, z), (w + 0.006, 0.02, 0.02), "steel")


def engineer_panel():
    """Panel mechanika wg panelu mechanika B-29 (tools/eng_panel_layout.py):
    szafka przy prawej burcie z pionową czarną tablicą, zegary silników
    w blokach obwiedzionych kolorem (żywe przyrządy "eng_*" z gen_cockpit.py),
    rząd mierników obciążenia prądnic, przełączniki z osłonami, lampka
    nad tablicą, pod nią pulpit z dźwigniami, bezpieczniki na froncie szafki.
    B-17F nie miał takiego panelu: dodatek na życzenie użytkownika."""
    m = np.eye(4)
    m[:3, 0], m[:3, 1], m[:3, 2], m[:3, 3] = EP.X, EP.Y, EP.Z, EP.O
    k = Kit("Det", m)
    w, h = EP.W, EP.H

    def at(x, y, z=0.0):
        return m @ trimesh.transformations.translation_matrix((x, y, z))

    # szafka: tablica, boki i daszek do poszycia
    k.box((0, 0, -0.012), (w, h, 0.024), "black")
    k.box((0, 0, -EP.DEPTH / 2 - 0.024), (w + 0.03, h + 0.03, EP.DEPTH), "od")
    k.box((0, h / 2 + 0.02, 0.02), (w + 0.04, 0.012, 0.07), "od")              # daszek
    for x in (-w / 2 - 0.01, w / 2 + 0.01):
        k.box((x, 0, 0.0), (0.012, h + 0.03, 0.03), "od")
    for x in (-w / 2 + 0.012, w / 2 - 0.012):
        for y in (-h / 2 + 0.012, h / 2 - 0.012):
            k.disc((x, y, 0.0), 0.005, 0.003, "steel", seg=10)
    # ramki bloków (kolorowe obwódki jak na tablicy B-29) i tabliczki
    t = 0.004
    for cx, col, _title in EP.BLOCKS:
        y0, y1 = EP.BLOCK_Y
        x0, x1 = cx - 0.078, cx + 0.078
        k.box((cx, y0, 0.001), (x1 - x0, t, 0.002), col)
        k.box((cx, y1, 0.001), (x1 - x0, t, 0.002), col)
        k.box((x0, (y0 + y1) / 2, 0.001), (t, y1 - y0, 0.002), col)
        k.box((x1, (y0 + y1) / 2, 0.001), (t, y1 - y0, 0.002), col)
        kit("06_hardware/B17F_plate", at(cx, y1 + 0.022), scale=0.9)
    # mierniki obciążenia prądnic: ramka i tabliczka "GENERATOR LOAD"
    gx0, gx1 = EP.GEN_X[0] - 0.03, -0.03
    k.box(((gx0 + gx1) / 2, EP.GEN_Y + 0.03, 0.001), (gx1 - gx0, t, 0.002), "white")
    kit("06_hardware/B17F_plate", at((gx0 + gx1) / 2, EP.GEN_Y - 0.042), scale=0.9)
    # z prawej rzędu prądnic: ściemniacze i selektor przelewania paliwa
    for x in (0.04, 0.1):
        kit("07_fittings/B17F_dimmer", at(x, EP.GEN_Y))
    # selektor zbiornika: żywy (EP.CONTROLS), tu tylko tarcza z podziałką
    k.disc((0.29, EP.GEN_Y - 0.01, 0.0), 0.03, 0.004, "black", seg=24)
    kit("02_controls/B17F_lamp_green", at(0.17, EP.GEN_Y + 0.01))
    kit("02_controls/B17F_lamp_red", at(0.21, EP.GEN_Y + 0.01))
    # dolny rząd: żywe przełączniki (EP.CONTROLS); tu podkładki i tabliczki
    yb = EP.SWITCH_Y
    for name, _t, kind, _b, x, y, _z, _kw in EP.CONTROLS:
        if kind == "TOGGLE":
            col = "red" if name.startswith(("eng_shutoff", "eng_tokyo")) else "steel"
            k.box((x, y, 0.002), (0.022, 0.034, 0.004), col)
        elif kind == "BUTTON":
            # osłona przycisku CO2: czerwona ramka wokół płaskiego przycisku
            k.box((x, y, 0.002), (0.026, 0.026, 0.004), "red")
    for x0, x1 in ((-0.35, -0.19), (-0.15, -0.0), (0.03, 0.18)):
        k.box(((x0 + x1) / 2, yb - 0.032, 0.001), (x1 - x0, 0.004, 0.002), "white")
    kit("02_controls/B17F_lamp_amber", at(0.3, yb))
    # lampka nad tablicą (jak na zdjęciu), z ramieniem z daszka
    kit("05_equipment/B17F_maplamp", at(-0.05, h / 2 + 0.02, 0.05) @ rot((1, 0, 0), -60))
    # pulpit pod tablicą: blat, front szafki do podłogi, dźwignie
    dy = EP.DESK_TOP
    d = EP.DESK_D
    floor = LANDING_Y - EP.O[1]
    k.box((0, dy - 0.015, d / 2 - 0.02), (w + 0.03, 0.03, d + 0.04), "od")
    k.box((0, dy - 0.031, d - 0.02), (w + 0.03, 0.006, 0.02), "steel")         # listwa
    k.box((0, (dy + floor) / 2, -0.06), (w + 0.03, dy - floor, 0.3), "od")      # szafka pod blatem
    deck = m.copy()
    deck[:3, 3] = to_ac(0.0, dy, 0.0)

    def on_desk(asset, x, z):
        p = np.array(to_ac(x, dy, z))
        # leży na blacie: góra nadruku w stronę tablicy (do burty)
        kit(asset, flat(p, (1.0, 0.0, 0.0)))

    # prowadnice żywych dźwigni klap osłon silników (EP.CONTROLS)
    for name, _t, kind, _b, x, _y, z, _kw in EP.CONTROLS:
        if kind == "LEVER":
            k.box((x, dy + 0.001, z), (0.016, 0.004, 0.075), "black")
    k.box((-0.12, dy + 0.002, 0.025), (0.26, 0.003, 0.012), "white")
    on_desk("07_fittings/B17F_penlight", 0.24, 0.07)
    # front szafki: bezpieczniki i skrzynka rozdzielcza
    front = np.eye(4)
    front[:3, 0], front[:3, 1], front[:3, 2] = EP.X, EP.Y, EP.Z
    for asset, x, y in (("04_panels/B17F_fuses", -0.18, dy - 0.2), ("04_panels/B17F_distribution", 0.15, dy - 0.2)):
        f = front.copy()
        f[:3, 3] = to_ac(x, y, 0.09)
        kit(asset, f)


def to_ac(x, y, z):
    return np.array(EP.to_aircraft(x, y, z))


# --- wiązki kabli i linki sterowe ---------------------------------------------
def cable_run(z0, z1, angle_deg, offsets, r, mat, standoff, oy=0.05, clip_every=0.45, step=0.15, clip_mat="od",
              box_every=0.0):
    """Przewody wzdłuż poszycia pod kątem od góry (+ w prawo); `offsets`:
    przesunięcia poprzeczne [m]. Tam, gdzie promień nie trafia poszycia
    (okna, otwory) albo poszycie skacze (ramy), przewód jest przerwany."""
    a = math.radians(angle_deg)
    d = (math.sin(a), math.cos(a), 0.0)
    pts = []
    for z in np.arange(z0, z1 + 1e-6, step):
        h = skin_hit((0.0, oy, z), d)
        pts.append(None if h is None else (h[0], h[1], z))
    k = Kit("Det", np.eye(4))
    last_clip = -1e9
    last_box = z0 - 0.5 * box_every if box_every > 0 else 1e9
    for a_, b_ in zip(pts, pts[1:]):
        if a_ is None or b_ is None:
            continue
        pa, na, za = a_
        pb, nb, zb = b_
        if np.linalg.norm(pa - pb) > step * 1.6:
            continue
        for n_ in (na, nb):
            pass
        ta = np.cross(na, (0.0, 0.0, 1.0))
        tb = np.cross(nb, (0.0, 0.0, 1.0))
        ta /= np.linalg.norm(ta)
        tb /= np.linalg.norm(tb)
        for off in offsets:
            k.cyl(pa + na * standoff + ta * off, pb + nb * standoff + tb * off, r, mat, seg=8)
        if za - last_clip >= clip_every:
            last_clip = za
            span = max(offsets) - min(offsets) + 4 * r + 0.012
            c = pa + na * (standoff * 0.5) + ta * (0.5 * (max(offsets) + min(offsets)))
            m = frame(c, na)
            Kit("Det", m).box((0, 0, 0), (span, 0.01, standoff + 2 * r + 0.004), clip_mat)
        if box_every > 0 and za - last_box >= box_every:
            # puszka połączeniowa na wiązce (jak na zdjęciach 03/05)
            last_box = za
            c = pa + ta * (0.5 * (max(offsets) + min(offsets)))
            kb = Kit("Det", frame(c, na))
            kb.box((0, 0, standoff + 0.005), (0.09, 0.1, 0.05), "od")
            kb.box((0, 0, standoff + 0.031), (0.08, 0.09, 0.004), "black")
            for x in (-0.03, 0.03):
                kb.disc((x, 0.035, standoff + 0.033), 0.005, 0.003, "steel", seg=8)


def wall_path(pts, side, r, mat, standoff, bands=None, band_every=0.9, clip_every=0.5):
    """Rura po ścianie burty przez punkty (z, y): każdy punkt rzutowany
    promieniem na poszycie (poziomo, `side`), odsunięta o `standoff`.
    Opaski oznaczeniowe AN (tlen zielone, hydraulika niebieskie) co `band_every`."""
    hits = []
    for z, y in pts:
        h = skin_hit((0.0, y, z), (side, 0.0, 0.0))
        if h is None:
            hits.append(None)
            continue
        p, n = h
        n = np.array([n[0], 0.0, n[2]])
        n /= np.linalg.norm(n)
        hits.append((p + n * standoff, n))
    k = Kit("Det", np.eye(4))
    run = 0.0
    last_band = -band_every * 0.5
    last_clip = -1e9
    for a_, b_ in zip(hits, hits[1:]):
        if a_ is None or b_ is None:
            continue
        pa, na = a_
        pb, nb = b_
        seg = np.linalg.norm(pb - pa)
        if seg < 1e-4 or seg > 0.5:
            continue
        k.cyl(pa, pb, r, mat, seg=10)
        if bands and run - last_band >= band_every:
            last_band = run
            d = (pb - pa) / seg
            c = pa + d * min(0.05, seg * 0.5)
            k.cyl(c - d * 0.02, c + d * 0.02, r * 1.25, bands, seg=10)
        if run - last_clip >= clip_every:
            last_clip = run
            Kit("Det", frame(pa - na * standoff, na)).box((0, 0, standoff * 0.5), (0.02, 0.02, standoff + r), "steel")
        run += seg


# Komora bombowa R81 (o 0.5 m dłuższa niż w R75): gródź S5 i radio przesunięte
# do tyłu o RADIO_DZ; rampa radio -> pomost części burtowej jak w gen_m1_data.
RADIO_DZ = 0.5


def floor_at(z):
    if z < 3.93:
        return RADIO_Y
    if z < 4.29:
        return RADIO_Y + (WAIST_Y - RADIO_Y) * (z - 3.93) / 0.36
    if z < WAIST_REAR:
        return WAIST_Y
    return floor_tail(min(z, 14.57))


def floor_tail(z):
    # Do pomostu stanowiska ogonowego (R83: y -0.233, wcześniej -0.09).
    return WAIST_Y - 0.05 + (-0.233 - WAIST_Y + 0.05) * (z - WAIST_REAR) / (14.57 - WAIST_REAR)


REGULATORS = []


def on_wall(fn, z, y, side, standoff=0.0, **kw):
    if fn is regulator:
        REGULATORS.append((z, y, side))
    p, n = wall(z, y, side)
    fn(frame(p, n, standoff), **kw)


def on_bulkhead(fn, p, facing, **kw):
    fn(frame(np.asarray(p, dtype=float), np.asarray(facing, dtype=float)), **kw)


# --- rozmieszczenie ------------------------------------------------------------
# Nos (podłoga -0.78): apteczka i gaśnica na prawej burcie za skrzynką sprzętu.
on_wall(first_aid, -4.25, NOSE_Y + 0.62, 1, 0.02)
on_wall(regulator, -4.25, NOSE_Y + 1.35, 1, 0.02)
on_wall(jack_box, -4.0, NOSE_Y + 1.2, 1, 0.02)
on_wall(extinguisher, -3.98, NOSE_Y + 0.42, -1, 0.02)
# Pokład pilotów, podest za fotelami (wieżyczka górna, mechanik): panel
# mechanika na prawej burcie, regulator i gniazdo nad nim, gaśnica po lewej.

def engineer_stool():
    """Stołek mechanika przed panelem (stanowisko "engineer" w gen_m1_data.py):
    obrotowe siedzisko z poduszką na słupku, trójnóg na podłodze."""
    x, _, z = EP.SEAT
    top, fl = EP.SEAT_TOP, EP.SEAT_FLOOR
    # Stołek niski (siedzisko 25 cm nad podestem): model Rodin spłaszczony,
    # średnica poduszki jak w bryle (34 cm).
    sy = (top - fl) / 0.55
    sxz = 0.34 / 0.358
    if rodin("stolek_mechanika", trimesh.transformations.translation_matrix((x, fl, z)) @ np.diag([sxz, sy, sxz, 1.0])):
        return
    k = Kit("Det", np.eye(4))
    k.cyl((x, top - 0.05, z), (x, top, z), 0.17, "canvas", seg=28)        # poduszka
    k.cyl((x, top - 0.075, z), (x, top - 0.05, z), 0.155, "od", seg=28)    # miska
    k.cyl((x, fl + 0.03, z), (x, top - 0.075, z), 0.022, "steel")        # słupek
    k.cyl((x, top - 0.16, z), (x, top - 0.14, z), 0.035, "black")        # zacisk regulacji
    for a in (0.0, 2.094, 4.189):
        dx, dz = 0.2 * math.cos(a), 0.2 * math.sin(a)
        k.cyl((x, fl + 0.05, z), (x + dx, fl + 0.012, z + dz), 0.012, "steel")
        k.cyl((x + dx, fl, z + dz), (x + dx, fl + 0.015, z + dz), 0.03, "black")   # stopka
    k.ring((x, top - 0.3, z), 0.13, 0.008, "y", "steel")                   # podnóżek


engineer_panel()
engineer_stool()
on_wall(regulator, -1.25, LANDING_Y + 1.55, 1, 0.12)
on_wall(jack_box, -2.1, LANDING_Y + 1.55, 1, 0.12, headset=False)
on_wall(extinguisher, -1.75, LANDING_Y + 0.45, -1, 0.12)
on_wall(first_aid, -1.85, LANDING_Y + 1.2, -1, 0.12)
# Radio (podłoga -0.58): gaśnica na przedniej grodzi nad fotelem, butla
# przenośna nad lewym zestawem, apteczka i regulator na burtach.
on_bulkhead(extinguisher, (0.65, 0.55, 1.85 + RADIO_DZ), (0, 0, 1))
on_wall(walkaround, 3.75, RADIO_Y + 1.42, -1, 0.03)
on_wall(first_aid, 2.05 + RADIO_DZ, RADIO_Y + 1.2, 1, 0.03)
on_wall(regulator, 2.35 + RADIO_DZ, RADIO_Y + 1.05, -1, 0.03)
on_wall(jack_box, 2.15 + RADIO_DZ, RADIO_Y + 1.15, -1, 0.03)
# Część burtowa (podłoga -0.5): butle przy kuli (zdjęcie 06/07), regulatory
# i gniazda przy oknach strzelców, spadochrony, apteczka, gaśnica.
on_wall(oxygen_pair, 4.05, WAIST_Y + 0.55, -1, 0.03)
on_wall(walkaround, 4.2, WAIST_Y + 0.5, 1, 0.03)
for side in (-1, 1):
    on_wall(regulator, 6.4, WAIST_Y + 0.9, side, 0.03)
    on_wall(jack_box, 6.12, WAIST_Y + 1.05, side, 0.03, hook_z=-1.0)
    on_wall(walkaround, 8.05, WAIST_Y + 0.6, side, 0.03)
on_wall(parachute, 6.0, WAIST_Y + 0.4, 1, 0.03)
on_wall(parachute, 8.45, WAIST_Y + 0.45, -1, 0.03)
on_wall(first_aid, 8.45, WAIST_Y + 0.95, 1, 0.03)
on_wall(extinguisher, 4.25, WAIST_Y + 0.35, 1, 0.03)
# Ogon: skrzynki amunicji karabinów ogonowych przy burtach (taśmy biegną
# do tyłu), butle tlenu, regulator i gniazdo przy strzelcu, gaśnica.
for side in (-1, 1):
    z = 11.6
    fy = floor_tail(z)
    p, n = wall(z, fy + 0.2, side)
    p[1] = fy
    ammo_box(frame(p, n, 0.02), w=0.24, h=0.28, d=0.22)
    if side == -1:  # hełm M4A2 (Rodin) odłożony na skrzynkę
        hp = p + n * 0.14
        hp[1] = fy + 0.28
        rodin("helm_m4_material", standing(hp, n, -40))
    else:  # racja K na drugiej skrzynce
        kp = p + n * 0.12
        kp[1] = fy + 0.28
        rodin("racje_k", standing(kp, n, 20))
on_wall(oxygen_pair, 10.2, floor_tail(10.2) + 0.45, 1, 0.02, n=2, r=0.065, h=0.42)
on_wall(extinguisher, 9.6, floor_tail(9.6) + 0.35, -1, 0.02)
on_wall(first_aid, 10.6, floor_tail(10.6) + 0.55, -1, 0.02)
on_wall(regulator, 13.4, floor_tail(13.4) + 0.42, 1, 0.02)
# Kamizelki przeciwodłamkowe M1 (Rodin): na lewej burcie za skrzyniami
# amunicji R75 i w ogonie (w radiu prawą burtę zasłania radiostacja).
on_wall(flak_vest, 5.95, WAIST_Y + 0.45, -1, 0.02)
on_wall(flak_vest, 10.9, floor_tail(10.9) + 0.5, 1, 0.02)
on_wall(jack_box, 13.5, floor_tail(13.5) + 0.45, -1, 0.02)

# Modele kompletu R75 poza skrzynkami interkomu:
# - za fotelami pilotów, przy tablicy elektrycznej R39 (lewa strona grodzi):
#   panel oświetlenia kabiny i skrzynka przyłączeniowa;
on_bulkhead(lambda m: kit("04_panels/B17F_lighting", m), (-0.67, 0.72, -1.245), (0, 0, 1))
on_wall(lambda m: kit("04_panels/B17F_junction", m), -1.45, LANDING_Y + 1.25, -1, 0.12)
# - stół nawigatora (blat y 0.071 w R87): linijka, klips z mapą, latarka; kieszeń
#   z notatkami na burcie nad stołem;
NAV_TOP = 0.078
kit("05_equipment/B17F_plotter", flat((-0.62, NAV_TOP, -4.22), (-1, 0, 0.25)))
kit("07_fittings/B17F_mapclip", flat((-0.9, NAV_TOP, -4.45), (-1, 0, 0)))
kit("07_fittings/B17F_penlight", flat((-0.5, NAV_TOP + 0.013, -4.52), (0.3, 0, -1)) @ rot((1, 0, 0), -90))
on_wall(lambda m: kit("05_equipment/B17F_pocket", m), -4.3, NOSE_Y + 0.95, -1, 0.02)
# - stolik radiooperatora (blat y 0.2 w R87): słuchawki, mikrofon ręczny,
#   latarka; odbiornik dowodzenia na półce nad stolikiem przy burcie;
RADIO_TOP = 0.202
kit("05_equipment/B17F_headset", flat((-0.55, RADIO_TOP, 2.62 + RADIO_DZ), (0, 0, 1)))
kit("05_equipment/B17F_mic", flat((-0.78, RADIO_TOP, 2.6 + RADIO_DZ), (0.4, 0, 1)))
on_wall(lambda m: kit("05_equipment/B17F_pocket", m), 2.45 + RADIO_DZ, RADIO_Y + 0.8, 1, 0.03)
# Modele Rodin (partia 3, wybór użytkownika 2026-11-30): miernik BC-221 na
# podłodze radia przy tylnej grodzi za fotelem radiooperatora, obok termos;
# oktant A-10 i pistolet
# sygnałowy AN-M8 na stole nawigatora, kamizelka ratunkowa Mae West na burcie,
# hełmy M4A2 przy strzelcach (na skrzynce amunicji w ogonie, na podłodze burt).
rodin("miernik_bc221", standing((-0.36, RADIO_Y, 3.8), (1, 0, -0.5)))  # za fotelem radiooperatora
rodin("termos", standing((-0.62, RADIO_Y, 3.82), (1, 0, -0.3)))
rodin("oktant_a10", standing((-0.72, NAV_TOP, -4.0), (1, 0, 0.3)))
rodin("pistolet_an_m8", standing((-0.45, NAV_TOP, -4.05), (0.2, 0, 1)))
on_wall(lambda m: rodin("mae_west", m), 8.8, WAIST_Y + 0.6, -1, 0.02)
# Partia 4 (2026-11-30): siekiera awaryjna na lewej burcie pokładu pilotów,
# skrzynka nabojów sygnałowych na stole nawigatora, łuski .50 pod karabinami
# burtowymi, teczka nawigatora na podłodze nosa przy stole.
on_wall(lambda m: rodin("siekiera", m), -1.45, LANDING_Y + 0.65, -1, 0.12)
rodin("skrzynka_rac", standing((-0.88, NAV_TOP, -3.95), (1, 0, 0.2)))
rodin("luski_50", standing((-0.42, WAIST_Y, 7.3), (1, 0, 0)))
rodin("luski_50", standing((0.42, WAIST_Y, 7.7), (-1, 0, 0.4), 70))
rodin("teczka_nawigatora", standing((-0.62, NOSE_Y, -4.75), (1, 0, 0)))
rodin("torba_b4", standing((0.38, WAIST_Y, 9.0), (-1, 0, -0.3)))  # torba lotnicza przy wejściu do ogona
_p, _n = wall(7.9, WAIST_Y + 0.15, 1)
_p = _p + _n * 0.16
_p[1] = WAIST_Y
rodin("helm_m4_material", standing(_p, -_n, 30))
# Partia 6 (2026-12-01): zapasowa taśma .50 zwinięta na podłodze przy lewym
# karabinie burtowym, worek na łuski przy prawym, teczka map na podłodze nosa
# przed teczką nawigatora, radiokompas BC-433 na podłodze radia po prawej przy tylnej grodzi.
rodin("tasma_50", flat((-0.3, WAIST_Y, 6.85), (0, 0, 1)))
rodin("worek_lusek", standing((0.42, WAIST_Y, 7.05), (-1, 0, 0)))
rodin("teczka_map", standing((-0.6, NOSE_Y, -5.1), (1, 0, -0.2)))
rodin("radiokompas", standing((0.45, RADIO_Y, 3.72), (-1, 0, -0.3)))
# - gniazdo słuchawek strzelca kulowego (wtyk w gnieździe) przy wejściu do kuli.
for z, side in ((4.9, 1),):
    p, n = wall(z, WAIST_Y + 0.8, side)
    jm = frame(p, n, 0.03)
    kit("05_equipment/B17F_jack", jm)
    kit("05_equipment/B17F_plug", jm @ trimesh.transformations.translation_matrix((0.0, -0.012, 0.006)))

# Linki sterowe (steru wysokości i kierunku) pod sufitem, po obu stronach
# środka, od komory bombowej do ogona; wiązki elektryczne wyżej na burtach.
for side in (-1, 1):
    cable_run(1.85 + RADIO_DZ, 14.2, side * 22, (-0.03, -0.01, 0.01, 0.03), 0.003, "wire", 0.05, clip_mat="black")
    cable_run(1.85 + RADIO_DZ, 12.5, side * 58, (-0.018, 0.0, 0.018), 0.008, "cable", 0.035, box_every=1.7)
    # komora bombowa: wiązka i przewody hydrauliki/paliwa wysoko na burtach
    # (zdjęcie 02), nad wspornikami bomb
    cable_run(-1.0, 1.7 + RADIO_DZ, side * 52, (-0.018, 0.0, 0.018), 0.008, "cable", 0.035, box_every=1.3)
    cable_run(-1.0, 1.7 + RADIO_DZ, side * 44, (-0.02, 0.02), 0.009, "alu", 0.04, clip_mat="steel")


# Instalacja tlenowa niskiego ciśnienia: rura wzdłuż obu burt nisko nad
# podłogą od radia do ogona (zdjęcia 03/05), odgałęzienia w górę do
# regulatorów; zielone opaski AN co ~1 m.
def pipe_y(z):
    return floor_at(z) + (0.22 if z < WAIST_REAR else 0.38)


for side in (-1, 1):
    zs = np.arange(1.95 + RADIO_DZ, 13.8, 0.12)
    wall_path([(z, pipe_y(z)) for z in zs], side, 0.009, "alu", 0.035, bands="hose")
for z, y_reg, side in REGULATORS:
    if z < 1.8 + RADIO_DZ:
        continue
    zb = z + 0.1
    y0 = pipe_y(zb)
    y1 = y_reg - 0.08
    ys = np.linspace(y0, y1, max(2, int((y1 - y0) / 0.08) + 1))
    wall_path([(zb, y) for y in ys], side, 0.007, "alu", 0.035, bands="hose", band_every=10.0)


# --- nos: przegroda do kokpitu --------------------------------------------------
# Celownik Norden ma model z paczki użytkownika (b17f_fuselage.glb,
# FuselageModel.NORDEN_NODE) przed fotelem bombardiera.


# Przegroda nosa (z -3.96): domyka szczelinę między grodzią / osłoną tablicy
# a dachem nosa, przez którą z nosa było widać kokpit.
BZ = -3.965
top = skin_hit((0.0, 0.3, BZ), (0.0, 1.0, 0.0))[0][1]
ys = list(np.arange(0.55, top, 0.02)) + [top]
cap = Kit("Det", np.eye(4))
for y0, y1 in zip(ys[:-1], ys[1:]):
    ws = [h[0][0] for h in (skin_hit((0.0, y, BZ), (1.0, 0.0, 0.0)) for y in (y0, y1)) if h is not None]
    if not ws:
        continue
    w = max(ws) + 0.01
    cap.box((0.0, 0.5 * (y0 + y1), BZ), (2.0 * w, y1 - y0 + 0.002, 0.012), "od")


# --- wieżyczka górna (układ lokalny: -Z = lufy, środek obrotu w (0,0,0)) -------
def turret_m(local_m=np.eye(4)):
    base = np.eye(4)
    # Basis.looking_at(+Z): lokalne -Z -> +Z samolotu, X -> -X.
    base[:3, 0] = (-1.0, 0.0, 0.0)
    base[:3, 1] = (0.0, 1.0, 0.0)
    base[:3, 2] = (0.0, 0.0, -1.0)
    base[:3, 3] = TOP_CENTER
    return base @ local_m


# Celownik odblaskowy (kołyska karabinów): obudowa pod okiem, pochylona
# szybka z pomarańczową siatką na linii oka (oko w TOP_EYE).
sight = Kit("R71_Gorna_Celownik", turret_m())
ex, ey, ez = TOP_EYE
gz = ez - 0.24
sight.box((0, ey - 0.075, gz + 0.03), (0.05, 0.045, 0.11), "black")
sight.box((0, ey - 0.05, gz + 0.0), (0.04, 0.006, 0.05), "steel")                 # okienko lampy
sight.cyl((0, ey - 0.098, gz + 0.04), (0, ey - 0.2, gz + 0.07), 0.01, "steel")    # słupek do kołyski
glass_R = rot((1, 0, 0), -35)
sight.box((0, ey - 0.002, gz), (0.06, 0.07, 0.003), "lens", R=glass_R)
sight.box((0, ey - 0.048, gz + 0.026), (0.064, 0.006, 0.006), "steel")
ret = Kit("R71_Gorna_Celownik", turret_m(trimesh.transformations.translation_matrix((0, ey, gz - 0.002))))
ret.ring((0, 0, 0), 0.016, 0.0009, "z", "reticle", seg=40)
ret.box((0, 0, 0), (0.0035, 0.0035, 0.002), "reticle")
for a in (0, 90, 180, 270):
    R = rot((0, 0, 1), a)
    ret.box((0, 0.0105, 0), (0.0012, 0.006, 0.0015), "reticle", R=R @ np.eye(4))

# Wnętrze wieżyczki (kosz, siedzisko, podnóżki, rękojeści) ma model Sperry A-1
# z paczki użytkownika (b17f_fuselage.glb, FuselageModel.SPERRY_TOP_NODE).


# --- zapis -----------------------------------------------------------------------
scene = trimesh.Scene()
total = 0
for group, mats in groups.items():
    for mat, meshes in mats.items():
        if isinstance(mat, tuple):
            # model kompletu: materiał z pliku, normalne z modelu
            m = trimesh.util.concatenate(meshes)
            src = KIT_PBR[mat[1]]
            pbr = trimesh.visual.material.PBRMaterial(
                name="Kit_" + mat[1], baseColorFactor=src.baseColorFactor, metallicFactor=src.metallicFactor,
                roughnessFactor=src.roughnessFactor, emissiveFactor=src.emissiveFactor, alphaMode=src.alphaMode,
                doubleSided=src.doubleSided)
            m.visual = trimesh.visual.TextureVisuals(material=pbr)
            total += len(m.faces)
            nm = f"{group}_Kit_{mat[1]}"
            scene.add_geometry(m, node_name=nm, geom_name=nm)
            continue
        m = trimesh.util.concatenate(meshes)
        m.merge_vertices()
        m = trimesh.graph.smooth_shade(m, angle=math.radians(35))
        col, met, rough, emis = MATS[mat]
        alpha = 0.18 if mat == "lens" else 1.0
        pbr = trimesh.visual.material.PBRMaterial(
            name="Det_" + mat, baseColorFactor=[*to_linear(col), alpha], metallicFactor=met, roughnessFactor=rough,
            emissiveFactor=list(emis) if emis else None, alphaMode="BLEND" if alpha < 1.0 else None,
            doubleSided=mat == "lens")
        m.visual = trimesh.visual.TextureVisuals(material=pbr)
        total += len(m.faces)
        nm = f"{group}_{mat}"
        scene.add_geometry(m, node_name=nm, geom_name=nm)
# Modele Rodin: jedna siatka na model, egzemplarze jako węzły z transformacją
# (glTF dzieli siatkę), żeby plik nie rósł z liczbą egzemplarzy (limit GitHuba).
for name in RODIN:
    geo = _rodin_cache[name]
    scene.geometry[f"Rodin_{name}"] = geo
    for i, T in enumerate(RODIN[name]):
        total += len(geo.faces)
        scene.graph.update(frame_from=scene.graph.base_frame, frame_to=f"Det_Rodin_{name}_{i}",
                           matrix=T, geometry=f"Rodin_{name}")
os.makedirs(os.path.dirname(OUT), exist_ok=True)
scene.export(OUT, include_normals=True)
print(f"{OUT}: {total} trójkątów, {len(scene.geometry)} siatek")
