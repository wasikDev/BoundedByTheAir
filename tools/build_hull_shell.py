#!/usr/bin/env python3
"""Nowa skorupa kadłuba B-17F (sama blacha z otworami i szybami w linii
poszycia): assets/models/b17g/hull/b17f_hull.glb.

Kadłub to powierzchnia rozpięta na przekrojach (superelipsy: półszerokość,
wysokość osi, wysokość górnej i dolnej połowy, wykładniki obu połówek)
w funkcji z. Przekroje dopasowane do poszycia R101 (autor: „według
schematów”, zgodne z rzutem trzech widoków do ok. 10 cm), wygładzone, z
poprawkami według rzutu trzech widoków B-17F (tools/capture_ortho.gd,
docs/ZLECENIE_NOS.md):
- spód nosa: linia brzucha prawie prosta do ramy kopuły (R101: podnosiła
  się o ok. 0,55 m),
- wiatrochron pochylony (R101: prawie pionowy, ok. 20 cm w z na 60 cm
  wysokości), dach kabiny zaczyna się wcześniej,
- kopuła nosa: stożek od ramy do zaokrąglonego czubka (R101: „bańka”).

Okna, wieżyczki i luki w tych samych miejscach co otwory poszycia R101
(wnętrze, stanowiska i karabiny gry są do nich ustawione). Szyby leżą na
powierzchni kadłuba (zakrzywione razem z nim), nie są pionowymi płytami
wstawionymi w poszycie. Krawędzie otworów leżą dokładnie na konturze okna (komórki siatki
przycięte w przestrzeni parametrów powierzchni, shapely), blacha ma
grubość z obrzeżem.

Siatki: "Skin" (poszycie: jedna powierzchnia, obrzeża otworów do środka;
w grze fuselage_skin.gdshader), "Hull_Glass" (wszystkie szyby, w grze
plexi.gdshader). Układ samolotu (metry, +Y w górę, przód -Z), jak R101.

Wymaga: pip install numpy scipy trimesh shapely (>= 2.1).
Użycie: python3 tools/build_hull_shell.py [assets/models/b17g/r101/b17f_r101.glb] [assets/models/b17g/hull/b17f_hull.glb]
"""
import os
import sys

import numpy as np
import trimesh
from scipy.interpolate import LSQUnivariateSpline
from scipy.ndimage import gaussian_filter1d
from scipy.optimize import least_squares

R101 = "assets/models/b17g/r101/b17f_r101.glb"
OUT = "assets/models/b17g/hull/b17f_hull.glb"

Z_FRAME = -5.95          # rama kopuły nosa (koniec blachy z przodu)
Z_TIP = -7.0             # czubek kopuły
Z_TAIL = 15.61           # koniec kadłuba (otwarte stanowisko ogonowe)
TIP_Y = 0.05             # oś czubka (gniazdo karabinu)
DZ = 0.07                # odstęp przekrojów
N_AROUND = 112           # punktów na obwodzie
THICK = 0.022            # grubość blachy
GLASS_INSET = 0.003      # szyba tuż pod powierzchnią zewnętrzną
# Kopuła nosa: połowa przekroju (ułamek ramy) przy u = i/(n-1), u = 0 rama, 1 czubek.
NOSE_PROFILE = [1.0, 1.0, 0.99, 0.98, 0.96, 0.94, 0.9, 0.85, 0.8, 0.75, 0.69,
                0.64, 0.59, 0.53, 0.48, 0.43, 0.38, 0.33, 0.28, 0.22, 0.0]

# Grzbiet kadłuba (z, y) od ramy kopuły do dachu kabiny (plan 1:72 po
# dopasowaniu wieżyczek, wiatrochronu i ogona; nos bez wieżyczki G).
RIDGE = [(-5.95, 0.95), (-5.8, 1.03), (-5.6, 1.10), (-5.3, 1.17), (-4.8, 1.23),
         (-4.3, 1.28), (-4.03, 1.31), (-3.95, 1.36), (-3.50, 1.68), (-3.30, 1.73),
         (-3.00, 1.73)]

# Płaskie szyby wiatrochronu: strefa z (pełna między FACET_Z, płynnie na
# FACET_FADE), narożnik przednich szyb |x| i próg szyb bocznych y.
FACET_Z = (-4.03, -3.40)
FACET_FADE = 0.06
FACET_XC = 0.90
FACET_SILL = 1.08
FACET_DROP = 0.16        # narożnik szyb przednich niżej od słupka środkowego

# Otwory: (nazwa, rodzaj, rzut, strona, środek/zakres, szyba?)
#  rzut "side": (z, y) na burcie `strona` (+1 prawa, -1 lewa),
#  "top"/"bottom": (z, x) na górnej / dolnej połowie.
#  Kształt: ("box", z0, z1, a0, a1) albo ("circle", zc, ac, r).
OPENINGS = [
    # Nos (R97: Nose_*)
    ("Nose_port_mid", "side", -1, ("box", -5.88, -5.49, 0.06, 0.41), True),
    ("Nose_starboard_fore", "side", 1, ("box", -5.87, -5.45, -0.01, 0.39), True),
    ("Nose_port_aft", "side", -1, ("box", -5.35, -4.70, -0.15, 0.44), True),
    ("Nose_starboard_aft", "side", 1, ("box", -5.02, -4.46, -0.14, 0.50), True),
    ("Nose_top", "top", 0, ("box", -5.62, -5.15, -0.26, 0.26), True),
    # Kabina pilotów: wiatrochron (pochylony), okna boczne, okna dachu.
    ("Windshield_L", "top", 0, ("box", -3.98, -3.52, -0.875, -0.05), True),
    ("Windshield_R", "top", 0, ("box", -3.98, -3.52, 0.05, 0.875), True),
    # Boczne szyby wiatrochronu: od dołu poziomo, od góry wzdłuż krawędzi
    # szyby przedniej (rzut boczny, "edge": z0, z1, y dołu, x krawędzi
    # szyby przedniej, odstęp słupka).
    ("Windshield_side_L", "side", -1, ("edge", -3.97, -3.45, 1.11, 0.915, 0.02), True),
    ("Windshield_side_R", "side", 1, ("edge", -3.97, -3.45, 1.11, 0.915, 0.02), True),
    ("Side_front_L", "side", -1, ("box", -3.40, -2.90, 1.08, 1.52), True),
    ("Side_front_R", "side", 1, ("box", -3.40, -2.90, 1.08, 1.52), True),
    ("Side_rear_L", "side", -1, ("box", -2.84, -2.27, 1.08, 1.52), True),
    ("Side_rear_R", "side", 1, ("box", -2.84, -2.27, 1.08, 1.52), True),
    ("Roof_L", "top", 0, ("box", -3.40, -2.84, -0.80, -0.25), True),
    ("Roof_R", "top", 0, ("box", -3.40, -2.84, 0.25, 0.80), True),
    # Luki i wieżyczki (bez szyb).
    ("Belly_hatch", "bottom", 0, ("box", -3.28, -2.41, -0.36, 0.36), False),
    ("Top_turret", "top", 0, ("circle", -1.765, 0.0, 0.585), False),
    ("Ball_turret", "bottom", 0, ("circle", 4.61, 0.0, 0.50), False),
    ("Waist_L", "side", -1, ("box", 6.52, 7.76, -0.04, 1.03), False),
    ("Waist_R", "side", 1, ("box", 6.52, 7.76, -0.02, 1.03), False),
    ("Tail_wheel", "bottom", 0, ("box", 10.31, 11.68, -0.16, 0.16), False),
    ("Tail_top", "top", 0, ("box", 13.36, 15.59, -0.38, 0.38), False),
]


def load_skin(path):
    sc = trimesh.load(path)
    t, g = sc.graph["Skin"]
    m = sc.geometry[g]
    return trimesh.Trimesh(trimesh.transform_points(m.vertices, t), m.faces, process=True)


def se_fit(pts):
    """Superelipsa (dwie połówki) dopasowana do punktów przekroju."""
    x, y = pts[:, 0], pts[:, 1]
    w0 = np.abs(x).max()
    yw0 = y[np.argmax(np.abs(x))]
    p0 = [w0, yw0, y.max() - yw0, yw0 - y.min(), 2.3, 2.3]

    def res(p):
        w, yw, hu, hl, nu, nl = p
        up = y >= yw
        n = np.where(up, nu, nl)
        h = np.where(up, hu, hl)
        r = (np.abs(x / w) ** n + np.abs((y - yw) / h) ** n) ** (1.0 / n)
        return (r - 1.0) * np.sqrt(w * h)

    lo = [0.2, -1.0, 0.2, 0.2, 1.5, 1.5]
    hi = [2.0, 1.0, 2.5, 2.5, 6.0, 6.0]
    p0 = np.clip(p0, np.array(lo) + 1e-3, np.array(hi) - 1e-3)
    return least_squares(res, p0, bounds=(lo, hi)).x


# Przedziały z (otwory), w których przekrój R101 nie daje linii kadłuba:
# wieżyczka górna (góra), luki, kula i kółko ogonowe (spód), okna burtowe.
MASK_TOP = [(-2.40, -1.10)]
MASK_BOT = [(-3.33, -2.36), (4.0, 5.2), (10.25, 11.75)]
MASK_SHAPE = [(-4.3, -2.2), (-2.40, -1.10), (4.0, 5.2), (6.45, 7.85)]
# Węzły splajnów: linie kadłuba (szerokość, góra, spód) co 1.6 m (w nosie
# gęściej), kształt przekroju (wysokość największej szerokości, wykładniki)
# co 2.8 m: kadłub B-17 nie ma fal krótszych niż kilka metrów.
KNOTS_LINES = np.concatenate([np.arange(-5.4, -3.0, 0.6), np.arange(-3.0, 15.5, 1.6)])
KNOTS_SHAPE = np.concatenate([[-5.2, -4.5], np.arange(-1.5, 15.0, 2.8)])


def _spline(zs, y, masks, knots):
    m = np.ones(len(zs), bool)
    for a, b in masks:
        m &= ~((zs > a) & (zs < b))
    zm = zs[m]
    k = [t for t in knots if zm.min() + 0.05 < t < zm.max() - 0.05 and np.sum(np.abs(zm - t) < 0.5) >= 3]
    return LSQUnivariateSpline(zm, y[m], k, k=3)(zs)


def profiles(skin):
    """Przekroje R101 co 5 cm -> gładkie linie kadłuba (splajny).

    Wcześniej parametry superelipsy z każdego przekroju osobno, tylko lekko
    wygładzone: przy otworach (wieżyczki, okna, luki) dopasowanie skakało
    (wysokość największej szerokości ±0.3 m, wykładnik 2..5) i kadłub był
    pofalowany, z wybrzuszeniami. Teraz: szerokość, góra i spód wprost
    z przekroju (max |x|, max y, min y), z pominięciem otworów; kształt
    przekroju z dopasowania, bardzo gładko."""
    zs = np.arange(Z_FRAME, Z_TAIL + 1e-6, 0.05)
    zs[0] += 0.02
    zs[-1] -= 0.02
    fit, feat = [], []
    for z in zs:
        v = skin.section(plane_origin=[0, 0, z], plane_normal=[0, 0, 1]).vertices[:, :2]
        fit.append(se_fit(v))
        feat.append([np.abs(v[:, 0]).max(), v[:, 1].max(), v[:, 1].min()])
    fit, feat = np.array(fit), np.array(feat)
    w = _spline(zs, feat[:, 0], [], KNOTS_LINES)
    top = _spline(zs, feat[:, 1], MASK_TOP, KNOTS_LINES)
    bot = _spline(zs, feat[:, 2], MASK_BOT, KNOTS_LINES)
    yw = _spline(zs, fit[:, 1], MASK_SHAPE, KNOTS_SHAPE)
    nu = _spline(zs, fit[:, 4], MASK_SHAPE, KNOTS_SHAPE)
    nl = _spline(zs, fit[:, 5], MASK_SHAPE, KNOTS_SHAPE)
    return zs, np.column_stack([w, yw, top - yw, yw - bot, nu, nl])


def smooth01(t):
    t = np.clip(t, 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def corrected(zs, ps):
    """Poprawki według rzutu trzech widoków (opis w nagłówku)."""
    w, yw, hu, hl, nu, nl = [ps[:, i].copy() for i in range(6)]
    yt = yw + hu
    yb = yw - hl
    # Spód nosa: od z -3.6 do ramy prawie prosto (-1.25 -> -1.08).
    zb0 = -3.6
    yb_b0 = np.interp(zb0, zs, yb)
    m = zs < zb0
    yb[m] = np.interp(zs[m], [Z_FRAME, zb0], [-1.08, yb_b0])
    yb = gaussian_filter1d(yb, 3.0, mode="nearest")
    # Szerokość nosa bez zmian: rzut z góry daje 0-10 cm węziej (1-2 px
    # rysunku), a gniazdo karabinu policzkowego i ściany nosa R97 stoją
    # przy obecnej burcie.
    # Grzbiet nosa i wiatrochron według planu 1:72 (B-17G-70-BO, arkusz 1)
    # i rysunku fabrycznego Boeinga: dolna krawędź wiatrochronu ok. 1,3 m
    # (R101: 0,93), grzbiet nosa łagodnie do ramy kopuły, szyba pochylona
    # ok. 34° do dachu kabiny. Kokpit podniesiony o Cockpit.SHIFT.y.
    m = (zs >= Z_FRAME) & (zs <= RIDGE[-1][0])
    yt[m] = np.interp(zs[m], [p[0] for p in RIDGE], [p[1] for p in RIDGE])
    j = zs > RIDGE[-1][0]
    blend = smooth01((zs - RIDGE[-1][0]) / 0.4)
    yt[j] = (1 - blend[j]) * RIDGE[-1][1] + blend[j] * yt[j]
    # Wykładnik górnej połowy: kabina pilotów bardziej „pudełkowa” (R101:
    # do ok. 5 przy oknach bocznych), płynnie od wiatrochronu do wieżyczki.
    nu_cab = 4.6
    f = np.where(zs < -3.3, smooth01((zs + 4.4) / 0.8), smooth01((-2.0 - zs) / 0.9))
    nu = nu + f * (nu_cab - nu)
    hu = yt - yw
    hl = yw - yb
    return np.column_stack([w, yw, hu, hl, nu, nl])


class Hull:
    def __init__(self, zs, ps):
        self.zs = zs
        self.ps = ps
        self.frame = ps[0]

    def params(self, z):
        z = np.asarray(z, dtype=float)
        if z.ndim == 0:
            z = z[None]
        out = np.empty((z.size, 6))
        main = z >= Z_FRAME
        for i in range(6):
            out[main, i] = np.interp(z[main], self.zs, self.ps[:, i])
        if (~main).any():
            u = np.clip((Z_FRAME - z[~main]) / (Z_FRAME - Z_TIP), 0.0, 1.0)
            f = np.interp(u, np.linspace(0, 1, len(NOSE_PROFILE)), NOSE_PROFILE)
            w, yw, hu, hl, nu, nl = self.frame
            ywc = yw + (TIP_Y - yw) * u
            out[~main] = np.column_stack([w * f, ywc, hu * f, hl * f, np.full_like(f, nu), np.full_like(f, nl)])
        return out

    def point(self, z, phi):
        z = np.asarray(z, dtype=float).ravel()
        phi = np.asarray(phi, dtype=float).ravel()
        p = self.params(z)
        w, yw, hu, hl, nu, nl = p.T
        c, s = np.cos(phi), np.sin(phi)
        up = s >= 0
        n = np.where(up, nu, nl)
        h = np.where(up, hu, hl)
        x = w * np.sign(c) * np.abs(c) ** (2.0 / n)
        y = yw + h * np.sign(s) * np.abs(s) ** (2.0 / n)
        x, y = self._facets(z, x, y, w, yw, hu, nu, up)
        return np.column_stack([x, y, z])

    @staticmethod
    def _facets(z, x, y, w, yw, hu, nu, up):
        """Wiatrochron z płaskich szyb (zdjęcia kabiny B-17): górna połowa
        przekroju w strefie FACET_Z to dwie płaszczyzny od słupka środkowego
        do narożnika |x| = FACET_XC i płaskie burty od narożnika do progu
        okien FACET_SILL, zamiast łuku superelipsy."""
        f = smooth01((z - FACET_Z[0]) / FACET_FADE) * smooth01((FACET_Z[1] - z) / FACET_FADE)
        m = up & (f > 0)
        if not m.any():
            return x, y
        x, y = x.copy(), y.copy()
        wm, ywm, hm, nm, fm = w[m], yw[m], hu[m], nu[m], f[m]
        xm, ym = x[m], y[m]
        top = ywm + hm
        xc = np.minimum(FACET_XC, 0.98 * wm)
        # Narożnik równoległy do grzbietu: prosty słupek narożny.
        yc = np.maximum(top - FACET_DROP, ywm + 0.5 * hm)
        ys = np.minimum(FACET_SILL, yc - 0.02)
        xs = wm * np.clip(1 - np.clip((ys - ywm) / hm, 0, 1) ** nm, 0, 1) ** (1 / nm)
        ax = np.abs(xm)
        # Szyby przednie: płaszczyzna od grzbietu do narożnika.
        front = ax <= xc
        y_new = np.where(front, top - (top - yc) * ax / xc, ym)
        # Burty: od narożnika prosto do progu okien.
        side = (~front) & (ym > ys)
        k = np.clip((yc - ym) / np.maximum(yc - ys, 1e-6), 0, 1)
        x_new = np.where(side, np.sign(xm) * (xc + (xs - xc) * k), xm)
        x[m] = xm + fm * (x_new - xm)
        y[m] = ym + fm * (y_new - ym)
        return x, y

    def normal(self, z, phi):
        e = 1e-4
        dz = self.point(np.asarray(z) + e, phi) - self.point(np.asarray(z) - e, phi)
        dp = self.point(z, np.asarray(phi) + e) - self.point(z, np.asarray(phi) - e)
        n = np.cross(dp, dz)
        ln = np.linalg.norm(n, axis=1, keepdims=True)
        n = n / np.maximum(ln, 1e-12)
        # Na zewnątrz (od osi przekroju).
        p = self.point(z, phi)
        yw = self.params(z)[:, 1]
        radial = np.column_stack([p[:, 0], p[:, 1] - yw, np.zeros(len(p))])
        flip = np.sum(n * radial, axis=1) < 0
        n[flip] *= -1
        return n


T0 = -np.pi / 4          # szew siatki po obwodzie (dolna prawa ćwiartka, bez otworów)


def outline(shape, step=0.004):
    """Kontur otworu w jego rzucie: punkty (z, a) co `step` m."""
    if shape[0] == "box":
        _, z0, z1, a0, a1 = shape
        cs = [(z0, a0), (z1, a0), (z1, a1), (z0, a1), (z0, a0)]
        pts = []
        for (za, aa), (zb, ab) in zip(cs[:-1], cs[1:]):
            n = max(2, int(np.ceil(np.hypot(zb - za, ab - aa) / step)))
            u = np.linspace(0, 1, n, endpoint=False)
            pts.append(np.column_stack([za + (zb - za) * u, aa + (ab - aa) * u]))
        return np.vstack(pts)
    _, zc, ac, r = shape
    n = max(96, int(np.ceil(2 * np.pi * r / step)))
    u = np.linspace(0, 2 * np.pi, n, endpoint=False)
    return np.column_stack([zc + r * np.cos(u), ac + r * np.sin(u)])


def _densify(cs, step=0.004):
    pts = []
    for (za, aa), (zb, ab) in zip(cs[:-1], cs[1:]):
        n = max(2, int(np.ceil(np.hypot(zb - za, ab - aa) / step)))
        u = np.linspace(0, 1, n, endpoint=False)
        pts.append(np.column_stack([za + (zb - za) * u, aa + (ab - aa) * u]))
    return np.vstack(pts)


def edge_outline(hull, shape):
    """Szyba boczna wiatrochronu w rzucie bocznym: góra o `gap` pod linią
    poszycia na |x| = xe (krawędź szyby przedniej)."""
    _, z0, z1, yb, xe, gap = shape
    zz = np.linspace(z1, z0, 40)
    t = solve_t(hull, ("edge", "top", 0), zz, np.full(len(zz), xe))
    ye = hull.point(zz, t)[:, 1] - gap
    cs = [(z0, yb), (z1, yb)] + list(zip(zz, ye)) + [(z0, yb)]
    return _densify(cs)


def solve_t(hull, op, z, a):
    """Kąt t na obwodzie przekroju z, dla którego rzut otworu ma współrzędną a
    (y na burcie, x na górnej/dolnej połowie): bisekcja, rzut monotoniczny."""
    kind, side = op[1], op[2]
    if kind == "side":
        lo0, hi0 = (-np.pi / 2, np.pi / 2) if side > 0 else (np.pi / 2, 1.5 * np.pi)
        coord, inc = 1, side > 0
    elif kind == "top":
        lo0, hi0, coord, inc = 0.0, np.pi, 0, False
    else:
        lo0, hi0, coord, inc = np.pi, 2 * np.pi, 0, True
    lo = np.full(len(z), lo0)
    hi = np.full(len(z), hi0)
    for _ in range(50):
        m = (lo + hi) / 2
        v = hull.point(z, m)[:, coord]
        up = (v < a) if inc else (v > a)
        lo = np.where(up, m, lo)
        hi = np.where(up, hi, m)
    t = (lo + hi) / 2
    return (t - T0) % (2 * np.pi) + T0


def opening_polygons(hull):
    """Otwory jako wielokąty w przestrzeni parametrów (z, t) powierzchni."""
    from shapely.geometry import Polygon
    out = []
    for op in OPENINGS:
        q = edge_outline(hull, op[3]) if op[3][0] == "edge" else outline(op[3])
        t = solve_t(hull, op, q[:, 0], q[:, 1])
        poly = Polygon(np.column_stack([q[:, 0], t])).buffer(0)
        out.append((op, poly))
    return out


def triangulate(geom):
    """Trójkąty (n, 3, 2) wielokąta (z otworami) w przestrzeni parametrów."""
    import shapely
    if geom.is_empty:
        return np.zeros((0, 3, 2))
    tris = [np.asarray(g.exterior.coords)[:3] for g in shapely.constrained_delaunay_triangles(geom).geoms
            if g.area > 1e-12]
    return np.array(tris) if tris else np.zeros((0, 3, 2))


def build(src, dst):
    import shapely
    from shapely.geometry import box as sbox
    from shapely.ops import unary_union

    skin = load_skin(src)
    zs, ps = profiles(skin)
    ps = corrected(zs, ps)
    hull = Hull(zs, ps)

    ops = opening_polygons(hull)
    holes_all = unary_union([pl for _, pl in ops])
    glass_all = unary_union([pl for op, pl in ops if op[4]])
    hb = holes_all.bounds

    # Siatka w przestrzeni (z, t); komórki przecinające otwór przycinane
    # dokładnie do konturu (krawędź okna leży na konturze, bez schodków).
    ring_z = np.linspace(Z_FRAME, Z_TAIL, int(round((Z_TAIL - Z_FRAME) / DZ)) + 1)
    na = N_AROUND
    ts = T0 + np.linspace(0, 2 * np.pi, na + 1)
    skin_t, glass_t = [], []
    shapely.prepare(holes_all)
    for i in range(len(ring_z) - 1):
        z0, z1 = ring_z[i], ring_z[i + 1]
        for j in range(na):
            t0, t1 = ts[j], ts[j + 1]
            a, b, c, d = (z0, t0), (z0, t1), (z1, t1), (z1, t0)
            if z1 < hb[0] or z0 > hb[2] or not shapely.intersects(holes_all, sbox(z0, t0, z1, t1)):
                skin_t += [(a, c, d), (a, b, c)]
                continue
            cell = sbox(z0, t0, z1, t1)
            st = triangulate(cell.difference(holes_all))
            gt = triangulate(cell.intersection(glass_all))
            skin_t += list(st)
            glass_t += list(gt)
    skin_t = np.array(skin_t, dtype=float)
    glass_t = np.array(glass_t, dtype=float)

    # Kopuła nosa (cała szyba): pierścienie od ramy do czubka, czubek wachlarzem.
    nose_z = np.linspace(Z_FRAME, Z_TIP + 0.012, 17)
    nose_t = []
    for i in range(len(nose_z) - 1):
        z0, z1 = nose_z[i], nose_z[i + 1]
        for j in range(na):
            t0, t1 = ts[j], ts[j + 1]
            nose_t += [((z0, t0), (z1, t1), (z1, t0)), ((z0, t0), (z0, t1), (z1, t1))]
    glass_t = np.vstack([glass_t, np.array(nose_t)])

    def surface(tri_p, inset):
        """Wierzchołki wspólne (po parametrach), normalne analityczne,
        trójkąty zwrócone na zewnątrz."""
        flat = tri_p.reshape(-1, 2).copy()
        flat[:, 1] = (flat[:, 1] - T0) % (2 * np.pi) + T0
        key = np.round(flat * 1e6).astype(np.int64)
        key[:, 1] %= int(round(2 * np.pi * 1e6))
        uk, inv = np.unique(key, axis=0, return_inverse=True)
        first = np.zeros(len(uk), int)
        first[inv[::-1]] = np.arange(len(inv))[::-1]
        prm = flat[first]
        v = hull.point(prm[:, 0], prm[:, 1])
        n = hull.normal(prm[:, 0], prm[:, 1])
        f = inv.reshape(-1, 3)
        fn = np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]])
        flip = np.sum(fn * n[f].mean(axis=1), axis=1) < 0
        f[flip] = f[flip][:, ::-1]
        area = np.linalg.norm(fn, axis=1)
        f = f[area > 1e-12]
        return v - n * inset, n, f, prm

    sv, sn, sfc, _ = surface(skin_t, 0.0)
    # Jedna warstwa blachy (strona wewnętrzna to tylna strona tej samej
    # powierzchni, fuselage_skin.gdshader rysuje obie). Druga warstwa 2 cm
    # pod spodem łapała paski cienia (bias cienia większy niż grubość).
    nv = len(sv)
    parts_v = [sv]
    parts_n = [sn]
    parts_f = [sfc]
    base = nv

    # Obrzeża blachy: kontury otworów, rama nosa, koniec ogona.
    def rim(prm, toward):
        nonlocal base
        o = hull.point(prm[:, 0], prm[:, 1])
        nn = hull.normal(prm[:, 0], prm[:, 1])
        ins = o - nn * THICK
        vs, ns, fs = [], [], []
        for k in range(len(prm) - 1):
            pa, pb, ia, ib = o[k], o[k + 1], ins[k], ins[k + 1]
            nrm = np.cross(pb - pa, ia - pa)
            ln = np.linalg.norm(nrm)
            if ln < 1e-12:
                continue
            nrm /= ln
            tw = toward(0.5 * (pa + pb))
            quad = [(0, 2, 1), (0, 3, 2)]
            if np.dot(nrm, tw) < 0:
                nrm = -nrm
                quad = [(0, 1, 2), (0, 2, 3)]
            b0 = base + len(vs)
            vs += [pa, pb, ib, ia]
            ns += [nrm] * 4
            fs += [(b0 + x, b0 + y, b0 + z) for x, y, z in quad]
        if vs:
            parts_v.append(np.array(vs))
            parts_n.append(np.array(ns))
            parts_f.append(np.array(fs))
            base += len(vs)

    for geom in getattr(holes_all, "geoms", [holes_all]):
        ring = np.asarray(geom.exterior.coords)
        cz, ct = geom.representative_point().x, geom.representative_point().y
        ctr = hull.point(np.array([cz]), np.array([ct]))[0]
        rim(ring, lambda m, c=ctr: c - m)
    for zr, sgn in ((Z_FRAME, -1.0), (Z_TAIL, 1.0)):
        prm = np.column_stack([np.full(na + 1, zr), ts])
        rim(prm, lambda m, s=sgn: np.array([0.0, 0.0, s]))

    skin_v = np.vstack(parts_v)
    skin_n = np.vstack(parts_n)
    skin_faces = np.vstack(parts_f)

    gv, gn, gl_f, gprm = surface(glass_t, GLASS_INSET)
    tip = hull.point(np.array([Z_TIP]), np.array([0.0]))[0]
    tip[0] = 0.0
    ring = np.where(np.abs(gprm[:, 0] - nose_z[-1]) < 1e-6)[0]
    ring = ring[np.argsort(gprm[ring, 1])]
    gl_tip = len(gv)
    gv = np.vstack([gv, tip])
    gn = np.vstack([gn, [[0.0, 0.0, -1.0]]])
    fan = np.array([(gl_tip, ring[(k + 1) % len(ring)], ring[k]) for k in range(len(ring))])
    fn = np.cross(gv[fan[:, 1]] - gv[fan[:, 0]], gv[fan[:, 2]] - gv[fan[:, 0]])
    if np.mean(fn[:, 2]) > 0:
        fan = fan[:, ::-1]
    glass_faces = np.vstack([gl_f, fan])

    def mesh(v, n, f):
        m = trimesh.Trimesh(vertices=v, faces=f, vertex_normals=n, process=False)
        m.remove_unreferenced_vertices()
        return m

    skin_m = mesh(skin_v, skin_n, skin_faces)
    glass_m = mesh(gv, gn, glass_faces)
    skin_m.visual = trimesh.visual.TextureVisuals(material=trimesh.visual.material.PBRMaterial(
        name="Skin", baseColorFactor=[69, 79, 46, 255], metallicFactor=0.22, roughnessFactor=0.64, doubleSided=True))
    glass_m.visual = trimesh.visual.TextureVisuals(material=trimesh.visual.material.PBRMaterial(
        name="Glass", baseColorFactor=[122, 186, 214, 64], metallicFactor=0.04, roughnessFactor=0.17,
        alphaMode="BLEND", doubleSided=True))
    sc = trimesh.Scene()
    sc.add_geometry(skin_m, node_name="Skin", geom_name="Skin")
    sc.add_geometry(glass_m, node_name="Hull_Glass", geom_name="Hull_Glass")
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    sc.export(dst)
    print("kadłub ->", dst, "skin tris", len(skin_m.faces), "glass tris", len(glass_m.faces),
          "%.1f MB" % (os.path.getsize(dst) / 1e6))


if __name__ == "__main__":
    a = sys.argv[1:]
    build(a[0] if len(a) > 0 else R101, a[1] if len(a) > 1 else OUT)
