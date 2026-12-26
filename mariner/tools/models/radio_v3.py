"""Stanowisko radiooperatora PBM-3D v3: wygląd jak stanowisko mechanika z modelu GPT RC6A, układ i ruchome części z radio_v2.py.

Użycie (pip install bpy==5.3.* Hershey-Fonts numpy scipy pillow embreex trimesh):
    python radio_v2.py -- STARY_STATION_RADIO.glb <roboczy> --czyste
    python radio_v3.py <roboczy>/STATION_RADIO.glb <KONSTRUKCJA_PRZEDZIAL.glb sprzed v3> <katalog game/assets> <PBM3D_RC6C_R_Radio.glb>
KONSTRUKCJA_PRZEDZIAL.glb sprzed v3: commit 25775dc. PBM3D_RC6C_R_Radio.glb: model GPT z 2026-12-26 (pliki projektu,
pbm3d/radio_porownanie_RC6C/), z niego są słuchawki, klucz, zawiasy i ramki GO-9 oraz wiązka z obejmami.

 1. Aparatura (RAX, DZ, LM-7, RL-24, GO-9, klucz): bryły, napisy, skale i węzły PIV_* bez zmian; siatki pod jednym węzłem scalone.
 2. Stół, półki, wsporniki, szafka, przetwornica, fotel, wręga ściany i przewody: nowe, wzór AN 01-35ED-1 rys. 53 (krzesło z rurek
    z poduszkami na poręczach i pasem, szafka z uchwytem, opancerzone przewody w obejmach).
 3. Farby KP_* bez tekstur: gra podstawia mapy z KOKPIT_1_0.glb (Kokpit.FarbyKokpitu). Lakier krepowany ma własne mapy.
 4. Zacienienie zakamarków policzone promieniami: w kolorze wierzchołków, a na płytach z napisami w teksturze (brud, przetarcia, tłuste ślady przy gałkach).
Zgadnięte: barwa szafy GO-9 (szara), odcień jasnego blatu, tabliczki z nazwami urządzeń, mata, przebieg przewodów, miejsca przetarć.
"""
import io
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector
from PIL import Image, ImageDraw, ImageFont
from scipy import ndimage

from kokpit_1_0 import Glb, Pisarz, czesci_spojne, macierz, uv_farby, zwin

sys.argv, ARG = sys.argv[:1], sys.argv[1:]
import aparatura_lib as A  # noqa: E402
from aparatura_lib import B, Cw, T, box, plyta, pros, rad, rama, rurka, toc  # noqa: E402

RNG = np.random.default_rng(1944)
PODLOGA = 2.250

# ================================================================ farby
# materiał radio_v2 / starego modelu → farba; KP_* gra bierze z kokpitu (nieznane tam nazwy: własny kolor, te same mapy)
FARBY = {
    "RADIO_szary": "KP_go9", "RADIO_bakelit": "KP_bakelite", "RADIO_guma": "KP_rubber", "RADIO_rubber": "KP_rubber", "V09_rubber": "KP_rubber", "RADIO_kabel": "KP_rubber",
    "RADIO_nikiel": "KP_steel", "RADIO_kadm": "KP_kadm", "RADIO_stal": "KP_steel", "RADIO_goly": "KP_steel", "RADIO_alu": "KP_alloy", "RADIO_ciemnystal": "KP_gun", "RADIO_mosiadz": "KP_brass",
    "RADIO_skora": "KP_leather", "RADIO_ciemny": "RADIO_ciemny", "RADIO_paint": "KP_rail", "RADIO_metal": "KP_satin", "RADIO_darkmetal": "KP_gun", "RADIO_black": "KP_ox", "V07_WIRE": "RADIO_linka",
}
KOLORY = {   # kolor liniowy, metal, szorstkość
    "KP_go9": ([.215, .222, .200, 1], .15, .62), "KP_kadm": ([.33, .31, .235, 1], .7, .45), "KP_skora": ([.050, .032, .022, 1], 0, .50), "KP_blat": ([.40, .385, .30, 1], .02, .60), "KP_brass": ([.40, .27, .10, 1], .7, .42),
    "RADIO_linka": ([.23, .17, .10, 1], .6, .5), "RADIO_ciemny": ([.012, .012, .011, 1], 0, .8),
}
DETAL = {"KP_rivet", "KP_brass", "KP_alloy", "RADIO_ciemny", "RADIO_miedz", "RADIO_wlos", "RADIO_olowek", "RADIO_papier", "RADIO_zielen_l", "RADIO_czerwien", "RADIO_biel", "RADIO_szklo", "RADIO_NAPISY", "RADIO_NAPISY_TABL",
         "RADIO_TARCZE", "KP_fibre"}
KREPA = .064   # kafelek lakieru krepowanego [m]

# ================================================================ warsztat (układ Blendera: B(x, y, z))
X = lambda x, y, z: Matrix.Translation(B(x, y, z))
WZ = Matrix.Rotation(-math.pi / 2, 4, 'Y')            # oś brył toczonych (n) → do góry
IDZ = Matrix.Identity(4)


def klocek(mat, x0, x1, y0, y1, z0, z1, bev=.0015, par=None): box(par, mat, IDZ, B((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), (abs(x1 - x0), abs(z1 - z0), abs(y1 - y0)), bev)


def os_(a, b):
    """rama z osią n od a do b"""
    a, b = B(*a), B(*b); q = Vector((1, 0, 0)).rotation_difference((b - a).normalized()).to_matrix().to_4x4(); q.translation = a; return q, (b - a).length


def walec(mat, a, b, r, n=16, par=None, faz=.001):
    M, L = os_(a, b); toc(par, mat, M, [(0, r - faz), (faz, r), (L - faz, r), (L, r - faz)], n, cap0=True)


def nit(p, n, r=.0036, mat="KP_rivet"):
    """nit z łbem kulistym; p, n w układzie modelu"""
    M, _ = os_(p, tuple(a + b * .01 for a, b in zip(p, n))); toc(None, mat, M, [(-.0004, r), (r * .42, r * .74), (r * .60, 0)], 6)


def sruba(p, n, r=.0055, mat="KP_steel", par=None):
    M, _ = os_(p, tuple(a + b * .01 for a, b in zip(p, n))); toc(par, mat, M, [(0, r * 1.5), (.0012, r * 1.5)], 14); toc(par, mat, M, [(.0012, r), (.0044, r), (.005, r * .8)], 6)


def rura(mat, pts, r, n=12, gl=6, par=None): return rurka(par, mat, [B(*p) for p in pts], r, n, gl)


def obejma(p, kier, r, mat="KP_alloy", sz=.012):
    """obejma przewodu: opaska wokół przewodu w p (kierunek kier), łapka ze śrubą"""
    M, _ = os_(p, tuple(a + b for a, b in zip(p, kier))); toc(None, "KP_rubber", M, [(-sz * .62, r + .0010), (sz * .62, r + .0010)], 12, cap0=True); toc(None, mat, M, [(-sz / 2, r + .0004), (-sz / 2, r + .0024), (sz / 2, r + .0024), (sz / 2, r + .0004)], 18, cap1=False)


def blacha_trojkat(mat, x0, x1, y0, y1, z, gr=.0026):
    """wspornik z blachy w płaszczyźnie z: prosta góra (y1) od x0 do x1, schodzi do słupka x1; otwór ulżeniowy z rantem, półka z nitami"""
    M = Matrix(((0, 1, 0, 0), (1, 0, 0, -z), (0, 0, 1, 0), (0, 0, 0, 1)))                    # n = −z modelu (Blender +y), u = x, v = góra
    h = y1 - y0; ob = [(x1 - .03, y0), (x1, y0), (x1, y1), (x0, y1), (x0, y1 - .022)]
    cx, cy, r = x1 - (x1 - x0) * .27, y1 - h * .34, min(h, (x1 - x0)) * .17; kolo = [(cx + r * math.cos(t * math.pi / 12), cy + r * math.sin(t * math.pi / 12)) for t in range(24)]
    for q in (M, M @ Matrix.Diagonal((-1, 1, 1, 1))): plyta(None, mat, q, ob, -gr / 2, gr / 2, [kolo])
    k = M @ T(0, cx, cy); toc(None, "KP_flange", k, [(-gr / 2 - .0022, r - .0010), (-gr / 2 - .0022, r + .0030), (gr / 2 + .0022, r + .0030), (gr / 2 + .0022, r - .0010), (-gr / 2 - .0022, r - .0010)], 24, cap1=False)
    klocek(mat, x0, x1, y1 - .0026, y1, z - .001, z + .014, .0006); klocek(mat, x1 - .0026, x1, y0, y1, z - .001, z + .014, .0006)
    a, b = np.array([x0, y1 - .022]), np.array([x1 - .03, y0]); L = math.hypot(*(b - a)); q, _ = os_((a[0], a[1], z + .006), (b[0], b[1], z + .006)); box(None, mat, q, (L / 2, 0, 0), (L, .013, .0026), .0006)
    for t in np.arange(x0 + .02, x1 - .01, .036): nit((t, y1 - .0026, z + .008), (0, -1, 0), .0030)
    for t in np.arange(y0 + .02, y1 - .02, .036): nit((x1 - .0026, t, z + .008), (-1, 0, 0), .0030)


def polka(x0, x1, z0, z1, y, h=.030, tabl=None):
    """półka pod odbiornik: blacha z wywiniętym w dół rantem i nitami"""
    klocek("KP_rail", x0, x1, y - .003, y, z0, z1, .0012); klocek("KP_rail", x0, x0 + .0026, y - h, y - .0006, z0, z1, .0009)
    for z in (z0, z1 - .0026): klocek("KP_rail", x0, x1, y - h, y - .0006, z, z + .0026, .0009)
    klocek("KP_flange", x0 - .0010, x0 + .0036, y - h - .0016, y - h + .0014, z0, z1, .0009)
    n = max(3, round((z1 - z0) / .05))
    for i in range(n + 1): nit((x0, y - .007, z0 + .010 + (z1 - z0 - .020) * i / n), (-1, 0, 0), .0028)
    if tabl: tabliczka(rama(x0, y - h * .56, (z0 + z1) / 2 + tabl[3]), tabl[0], tabl[1], tabl[2])


# ================================================================ tabliczki z nazwami (jak u mechanika: czarne, jasna ramka)
TABL = []


def tabliczka(M, tekst, w, h):
    """emaliowana tabliczka na blasze (rama M: n na zewnątrz)"""
    plyta(None, "KP_ox", M, pros(w, h, .002), 0, .0014, faz=.0005); TABL.append((M @ T(.0017, 0, 0), tekst, w - .002, h - .002))
    for q in (-1, 1): toc(None, "KP_steel", M @ T(.0014, q * (w / 2 - .0052), 0), [(0, .0021), (.0008, .0019), (.0013, .0009)], 10)


# ================================================================ poszycie i wnętrze
def siatka(z, nazwy, war=lambda T: np.ones(len(T), bool)):
    w = []

    def idz(i, M):
        n = z.g["nodes"][i]; M = M @ macierz(n)
        if "mesh" in n:
            for p in z.g["meshes"][n["mesh"]]["primitives"]:
                if z.g["materials"][p["material"]]["name"] in nazwy:
                    P = z.akc(p["attributes"]["POSITION"]).astype(float) @ M[:3, :3].T + M[:3, 3]; t = P[z.akc(p["indices"]).reshape(-1, 3).astype(int)]; w.append(t[war(t)])
        for d in n.get("children", []): idz(d, M)
    for i in z.g["scenes"][0]["nodes"]: idz(i, np.eye(4))
    return np.concatenate(w)


class Promienie:
    def __init__(s, tr):
        from embreex import rtcore_scene as rs
        from embreex.mesh_construction import TriangleMesh
        s.sc = rs.EmbreeScene(); s.m = TriangleMesh(s.sc, tr.astype(np.float32))

    def odl(s, o, d): return s.sc.run(o.astype(np.float32), d.astype(np.float32), query="DISTANCE")

    def zacienienie(s, P, N, ile=64, zasieg=.22, odsun=.0008):
        """udział odsłoniętej półkuli (waga cos), z zanikiem na odległość zasieg"""
        w = np.zeros(len(P)); i = np.arange(ile) + .5; r = np.sqrt(i / ile); f = i * 2.399963; h = np.c_[r * np.cos(f), r * np.sin(f), np.sqrt(1 - r * r)]
        a = np.where(np.abs(N[:, :1]) < .8, [[1., 0, 0]], [[0, 1., 0]]); t = np.cross(N, a); t /= np.maximum(np.linalg.norm(t, axis=1, keepdims=True), 1e-9); b = np.cross(N, t)
        kat = RNG.random(len(P)) * 6.283; c, z = np.cos(kat)[:, None], np.sin(kat)[:, None]; t, b = t * c + b * z, b * c - t * z; o = P + N * odsun
        for q in h:
            k = s.odl(o, t * q[0] + b * q[1] + N * q[2]); w += np.where((k > 0) & (k < zasieg), (np.clip(k, 0, zasieg) / zasieg) ** .7, 1.)
        return w / ile


# ================================================================ nowe części
def sciana(H, zebra):
    """podłużnice, nity i przewody na prawej burcie między wręgami (poszycie zostaje: widać na nim przestrzeliny)"""
    pr = Promienie(H)

    def burta(y, z, odst=.0):
        """punkt na poszyciu od środka i normalna do wnętrza"""
        o = np.array([[.35, y, z], [.35, y + .02, z], [.35, y, z + .02]]); d = pr.odl(o, np.tile([[1., 0, 0]], (3, 1)))
        x = .35 + d; n = np.cross([x[1] - x[0], .02, 0], [x[2] - x[0], 0, .02]); n /= np.linalg.norm(n); n = -n if n[0] > 0 else n; return np.array([x[0], y, z]) + n * odst, n, d[0] < 2

    for y, z0 in ((3.62, 4.93), (3.46, 4.92), (3.30, 4.92), (3.12, 4.92), (2.94, 4.46), (2.74, 4.46), (2.52, 4.46), (2.34, 4.46)):   # między 3,15 a 3,45 przed 4,8 jest okrągłe okno
        zs = np.linspace(z0, 6.05, 11); pk = [burta(y, z, .0040) for z in zs]
        if not all(q[2] for q in pk): continue
        for (a, n, _), (b, m, _) in zip(pk, pk[1:]):                                          # profil kapeluszowy: stopka + grzbiet
            M, L = os_(a, b); g = Vector(B(*n)); u = M.to_3x3().col[0]; g = (g - u * g.dot(u)).normalized(); M = Matrix((u, u.cross(g), g)).transposed().to_4x4(); M.translation = B(*a)
            box(None, "KP_rail", M, (L / 2, 0, .0010), (L + .0006, .034, .0020), 0); box(None, "KP_rail", M, (L / 2, 0, .0075), (L + .0006, .015, .0130), 0)
        for z in np.arange(z0 + .02, 6.04, .042):
            for s in (-.0125, .0125): p, n, _ = burta(y + s, z, .0058); nit(p, n, .0026)
    for z in zebra:                                                                               # nity wzdłuż wręg
        for y in np.arange(2.32, 3.72, .045):
            for s in (-.030, .030):
                p, n, ok = burta(y, z + s, .0016)
                if ok and not (3.10 < y < 3.50 and z < 4.85): nit(p, n, .0026)
    # przewody: dwa wzdłuż burty, jeden w górę przy wrędze 5,31, puszka rozgałęźna
    def tor(y, dy=0): return [tuple(burta(y + dy * i / 9, z, .030)[0]) for i, z in enumerate(np.linspace(4.98, 6.03, 10))]
    for y, r, m in ((3.215, .0105, "KP_hose"), (3.245, .0075, "KP_satin")):
        t = tor(y); rura(m, t, r)
        for q in (1, 3, 5, 7): obejma(t[q], np.subtract(t[q + 1], t[q - 1]), r)
    t = [tuple(burta(y, 5.375, .028)[0]) for y in (3.215, 3.30, 3.42, 3.54, 3.66)]; rura("KP_hose", t, .0095)
    for q in (1, 2, 3): obejma(t[q], np.subtract(t[q + 1], t[q - 1]), .0095)
    t = [(.720, 3.655, 5.03), (.722, 3.70, 5.055), (.700, 3.75, 5.088), (.698, 3.79, 5.095), (.728, 3.800, 5.18)] + [tuple(burta(y, z, .026)[0]) for y, z in ((3.70, 5.36), (3.60, 5.49), (3.50, 5.558), (3.425, 5.565))]; rura("KP_hose", t, .0090)      # od namiernika do puszki
    for q in (5, 6): obejma(t[q], np.subtract(t[q + 1], t[q - 1]), .0090)
    for z in (5.331, 5.490, 5.623): p, _, _ = burta(3.539, z, .002); walec("KP_rail", (.936, 3.539, z), tuple(p), .0050, 12)                  # wsporniki obejm wiązki GPT
    p, n, _ = burta(3.365, 5.565, .004); M, _ = os_(p, tuple(p + n)); g = M.to_3x3().inverted() @ Vector((0, 0, 1)); M = M @ Matrix.Rotation(math.atan2(-g.y, g.z), 4, 'X')
    box(None, "KP_green", M, (.024, 0, 0), (.048, .135, .105), .004); plyta(None, "KP_rail", M, pros(.141, .111, .005), .048, .0505, faz=.0012); tabliczka(M @ T(.0505, 0, .026), "JUNCTION BOX", .092, .019)
    for a in (-1, 1):
        for b in (-1, 1): m = M @ T(.0505, a * .062, b * .047); toc(None, "KP_steel", m, [(0, .0042), (.0016, .004), (.0024, .002)], 12)
    for u in (-.038, 0, .038): m = M @ T(.024, u, -.0525) @ Matrix.Rotation(math.pi / 2, 4, 'Y'); toc(None, "KP_kadm", m, [(0, .0115), (.010, .0115), (.011, .009), (.020, .009)], 20, fl=lambda i: 1 if i % 2 else .95)


def stol():
    x0, x1, z0, z1, y = .632, 1.192, 4.450, 5.300, 2.989
    G = Matrix(((0, 0, 1, (x0 + x1) / 2), (0, -1, 0, -(z0 + z1) / 2), (1, 0, 0, 0), (0, 0, 0, 1))); w, d = z1 - z0, x1 - x0
    plyta(None, "KP_blat", G, pros(w - .004, d - .004, .038, 8), y - .006, y, faz=.0010); plyta(None, "KP_rail", G, pros(w - .004, d - .004, .038, 8), y - .030, y - .006)
    ob = pros(w, d, .040, 8); ob = ob + ob[:1]                                                 # listwa aluminiowa wokół blatu, wkręty co 9 cm
    V = []; F = []
    for (u, v) in ob:
        s = math.hypot(u, v); e = (u / s * .0018, v / s * .0018); V += [G @ Vector((q, u + k * e[0], v + k * e[1])) for q, k in ((y - .031, -2), (y - .031, 0), (y - .0012, 0), (y + .0004, -.8), (y + .0004, -2.2))]
    for i in range(len(ob) - 1):
        for k in range(4): a = i * 5 + k; F.append([a, a + 5, a + 6, a + 1])
    A.dodaj(None, "KP_alloy", V, F)
    for z in np.arange(z0 + .06, z1 - .03, .09): A.wkret(rama(x0, y - .015, z), 0, 0, .0030, "KP_steel")
    for z in (z0 + .035, z1 - .045): klocek("KP_rail", x0 + .03, x1 - .03, y - .060, y - .030, z - .012, z + .012, .002)
    klocek("KP_rail", x0 + .028, x0 + .052, y - .062, y - .030, z0 + .04, z1 - .05, .002); klocek("KP_rail", 1.107, 1.153, y - .111, y - .046, 4.48, 5.27, .002)
    for x in (.676, 1.125):
        for z in (4.5, 5.25):
            walec("KP_rail", (x, PODLOGA + .012, z), (x, y - .030, z), .0150, 20); walec("KP_flange", (x, PODLOGA + .010, z), (x, PODLOGA + .050, z), .0185, 20); walec("KP_gun", (x, 2.688, z), (x, 2.712, z), .0205, 20)
            klocek("KP_gun", x - .034, x + .034, PODLOGA, PODLOGA + .010, z - .031, z + .031, .003); klocek("KP_gun", x - .003, x + .003, PODLOGA + .008, PODLOGA + .040, z - .029, z + .029, .001)
            for a in (-.024, .024):
                for b in (-.021, .021): sruba((x + a, PODLOGA + .010, z + b), (0, 1, 0), .0042)
            zk = z + (.128 if z < 5 else -.128); walec("KP_satin", (x + .012 * (1 if x < 1 else -1), 2.700, z), (x + .012 * (1 if x < 1 else -1), y - .040, zk), .0068, 12); sruba((x - .0205, 2.700, z), (-1, 0, 0), .0050)
    # wiązka pod blatem do gniazd RL-24 i klucza
    for k, r in enumerate((.0065, .0050, .0050)): rura("KP_hose", [(.70 + .012 * k, y - .040, 4.56), (.705 + .012 * k, y - .046, 4.80), (.700 + .012 * k, y - .042, 5.05), (.72 + .012 * k, y - .048, 5.24), (.80, y - .16, 5.285), (.84, 2.45, 5.29)], r, 8)
    for z in (4.68, 4.92, 5.14): klocek("KP_alloy", .688, .742, y - .054, y - .0525, z - .007, z + .007, .0004); klocek("KP_alloy", .686, .6885, y - .054, y - .030, z - .007, z + .007, .0004); klocek("KP_alloy", .7415, .744, y - .054, y - .030, z - .007, z + .007, .0004)


def szafka():
    """szafka z szufladą pod blatem, jak na rys. 53 (uchwyt z drutu)"""
    klocek("KP_green", .715, 1.169, 2.264, 2.925, 5.004, 5.256, .003); F = rama(.715, 2.600, 5.130)
    for v, h in ((.155, .300), (-.165, .308)):
        plyta(None, "KP_green", F, pros(.236, h, .006, 4, 0, v), 0, .0062, faz=.0022); plyta(None, "KP_rail", F, pros(.196, h - .042, .005, 4, 0, v), .0062, .0078, faz=.0012)
        for a in (-1, 1):
            for b in (-1, 0, 1): A.wkret(F, a * .1085, v + b * (h / 2 - .012), .0030, "KP_steel", .0062)
        k = [(.715 - .0078 - q, 2.600 + v + .055 + s, 5.130 + u) for q, s, u in ((0, 0, -.050), (.020, 0, -.050), (.027, -.004, -.040), (.027, -.004, .040), (.020, 0, .050), (0, 0, .050))]; rura("KP_satin", k, .0042, 10, 5)
        for u in (-.050, .050): toc(None, "KP_gun", F @ T(.0078, u, v + .055), [(0, .0098), (.0022, .0092)], 16)
    tabliczka(F @ T(.0078, 0, .155 - .045), "SPARE  TUBES", .098, .024); tabliczka(F @ T(.0078, 0, -.165 - .045), "PUBLICATIONS", .098, .024)
    klocek("KP_gun", .700, 1.169, PODLOGA, 2.264, 5.012, 5.248, .002)


def przetwornica():
    """przetwornica (dynamotor) odbiorników na podstawie pod stołem"""
    klocek("KP_ox", .862, 1.072, 2.262, 2.306, 4.838, 4.982, .004); y = 2.362; z = 4.910
    M, L = os_((.872, y, z), (1.064, y, z)); toc(None, "RADIO_kreda", M, [(0, .020), (.003, .038), (.012, .048), (.030, .050), (.032, .053), (L - .032, .053), (L - .030, .050), (L - .012, .048), (L - .003, .038), (L, .020)], 36, cap0=True)
    for q in (.036, L - .036): toc(None, "KP_alloy", M @ T(q, 0, 0), [(-.005, .0535), (-.005, .0555), (.005, .0555), (.005, .0535)], 36, cap1=False)
    toc(None, "KP_steel", M @ T(-.001, 0, 0), [(-.004, .010), (0, .012)], 16, cap0=True); klocek("RADIO_kreda", .925, 1.010, 2.408, 2.428, 4.880, 4.940, .003)
    for x in (.880, 1.054):
        for w in (4.848, 4.972): toc(None, "KP_rubber", X(x, PODLOGA, w) @ WZ, [(0, .013), (.012, .010)], 14); sruba((x, 2.306, w), (0, 1, 0), .0045)
    tabliczka(rama(.862, 2.284, 4.910), "DYNAMOTOR", .086, .020); rura("RADIO_oplot", [(.94, 2.42, 4.94), (.93, 2.47, 4.965), (.90, 2.60, 4.985), (.885, 2.78, 4.99), (.88, 2.93, 4.985)], .0068, 12)


def polki():
    polka(.441, .965, 4.545, 4.765, 3.294, .032, ("RECEIVERS", .112, .021, 0)); polka(.441, .965, 4.545, 4.765, 3.540, .026); polka(.365, .965, 4.767, 5.092, 3.336, .018, ("DIRECTION  FINDER", .112, .0148, -.030))   # niska listwa: spod półki ma być widać klucz
    polka(.598, .990, 5.096, 5.314, 3.461, .026, ("FREQUENCY  METER", .126, .017, 0)); polka(.676, .886, 4.893, 5.057, 3.116, .012)
    for z in (4.540, 4.756): blacha_trojkat("KP_rail", .50, .957, 3.040, 3.262, z)
    for z in (4.778, 5.074): blacha_trojkat("KP_rail", .44, .957, 3.120, 3.304, z)
    for z in (5.104, 5.294): blacha_trojkat("KP_rail", .645, .985, 3.290, 3.435, z)
    for z in (4.899, 5.037): klocek("KP_rail", .80, .886, 3.112, 3.306, z, z + .012, .001)
    for z in (4.543, 4.769):                                                                    # słupki z ceownika, stoją na blacie
        klocek("KP_rail", .951, .954, 2.989, 3.540, z - .011, z + .011, .0008)
        for a in (-.011, .0084): klocek("KP_rail", .951, .976, 2.989, 3.540, z + a, z + a + .0026, .0008)
        klocek("KP_gun", .925, .999, 2.989, 2.996, z - .019, z + .019, .0015)
        for x in (.936, .989): sruba((x, 2.996, z), (0, 1, 0), .0040)
        for y in np.arange(3.02, 3.53, .05): nit((.951, y, z), (-1, 0, 0), .0028)
    for z in (5.110, 5.300):                                                                    # tylna półka: zastrzały do wręgi
        walec("KP_rail", (.985, 3.440, z), (1.085, 3.405, z), .0075); klocek("KP_gun", 1.074, 1.090, 3.385, 3.425, z - .013, z + .013, .002)
    # słupek od półki namiernika do stropu, z obejmami przewodów (rys. 53)
    walec("KP_rail", (.672, 3.336, 5.0865), (.672, 3.846, 5.0865), .0105, 18); toc(None, "KP_gun", X(.672, 3.336, 5.0850) @ WZ, [(0, .0150), (.004, .0150), (.005, .0125), (.022, .0125)], 18)
    toc(None, "KP_gun", X(.672, 3.824, 5.0865) @ WZ, [(0, .0125), (.018, .0125), (.019, .020), (.024, .020)], 18, cap0=True)
    obejma((.699, 3.765, 5.0895), (0, 1, 0), .0090)
    toc(None, "KP_kadm", X(.720, 3.643, 5.03) @ WZ, [(0, .015), (.012, .015), (.013, .0115), (.026, .0115)], 24, fl=lambda i: 1 if i % 2 else .95)


def nadajnik():
    """szafa GO-9: listwy narożne, daszek z tabliczką, przyłącza z tyłu i przewody do burty"""
    klocek("KP_rail", .690, 1.160, 2.253, 2.307, 5.316, 6.046, .003); F = rama(.690, 2.280, 5.681)
    for u in np.linspace(-.34, .34, 9): sruba((.690, 2.280, 5.681 + u), (-1, 0, 0), .0040)
    F = rama(.7035, 3.2255, 5.681); klocek("KP_rail", .7035, .7065, 3.2105, 3.2405, 5.324, 6.038, .001); klocek("KP_rail", .7035, .728, 3.2110, 3.2140, 5.324, 6.038, .001); klocek("KP_flange", .7025, .7085, 3.2392, 3.2420, 5.324, 6.038, .001)
    for u in np.linspace(-.345, .345, 12): toc(None, "KP_steel", F @ T(0, u, -.0105), [(0, .0028), (.0009, .0026), (.0015, .0012)], 10)
    tabliczka(F @ T(0, 0, .0022), "TRANSMITTER   MODEL  GO-9", .235, .0215)
    for z, x, c in ((5.700, 1.015, 5.660), (5.905, 1.030, 5.900), (5.480, 1.015, 5.500)):
        toc(None, "KP_kadm", X(x, 3.2135, z) @ WZ, [(0, .022), (.004, .022), (.005, .017), (.018, .017), (.019, .014), (.034, .014)], 28, fl=lambda i: 1 if i % 2 else .96)
        rura("RADIO_oplot", [(x, 3.243, z), (x, 3.275, z), (x + .014, 3.305, (z + c) / 2), (x + .045, 3.285, c), (x + .085, 3.235, c)], .0095, 14)
    for q in (-1, 1): klocek("KP_gun", 1.128, 1.146, 2.7, 2.76, 5.681 + q * .20 - .02, 5.681 + q * .20 + .02, .002)   # odciągi do burty
    # gałęźniki przy bębnie anteny
    for x in (.645, .795):
        for z in (5.755, 5.805): sruba((x, 3.740, z), (0, -1, 0), .0040)


def mata():
    y = PODLOGA + .0005; klocek("KP_rubber", -.055, .640, y, y + .0045, 4.60, 5.300, .002)
    for z in np.arange(4.612, 5.295, .0175):
        if min(abs(z - 4.770), abs(z - 5.130)) > .030: klocek("KP_rubber", -.047, .632, y + .0045, y + .0080, z - .0042, z + .0042, .0016)
    for z in (4.770, 5.130):
        for x in (.180, .710): sruba((x, 2.302, z), (0, 1, 0), .0046)


# ---------------------------------------------------------------- fotel z rysunku 53
def poduszka(par, mat, M, w, d, h, r=.055, wkl=.010, n=26, szwy=2, sp=.35):
    """poduszka: oś n w górę (M), w wzdłuż u, d wzdłuż v; wklęsła pośrodku, marszczenia przy lamówce, przeszycia"""
    V = []; F = []
    g = np.sin(np.linspace(-1, 1, n) * math.pi / 2)
    for s in (1, -1):
        o = len(V)
        for a in g:
            for b in g:
                k = max(abs(a), abs(b)); u, v = a * w / 2, b * d / 2; cu, cv = max(0, abs(u) - (w / 2 - r)), max(0, abs(v) - (d / 2 - r)); q = math.hypot(cu, cv)
                if q > r * min(1, k): e = r * min(1, k) / q if k > .999 else 1; u, v = math.copysign(min(abs(u), w / 2 - r) + cu * e, u), math.copysign(min(abs(v), d / 2 - r) + cv * e, v)
                z = max(0, 1 - k ** 5) ** .5 * h * (1 - sp if s > 0 else sp)
                if s > 0 and k < .999:
                    f = math.atan2(b, a); z += .0022 * math.sin(f * 17 + 2 * math.sin(3 * f)) * k ** 3 * (1 - k ** 8) - wkl * math.exp(-(a * a + b * b) * 2.6)
                    for j in range(szwy): c = (j + 1) / (szwy + 1) * 2 - 1; z -= .0050 * math.exp(-((a - c) * w / 2 / .0055) ** 2) * (1 - k ** 6)
                V.append(M @ Vector((s * z, u, v)))
        for i in range(n - 1):
            for j in range(n - 1): q = [o + i * n + j, o + (i + 1) * n + j, o + (i + 1) * n + j + 1, o + i * n + j + 1]; F.append(q if s > 0 else q[::-1])
    A.dodaj(par, mat, V, F); ob = pros(w, d, r, 6); ob += ob[:1]; rurka(par, "KP_grip", [M @ Vector((0, *p)) for p in ob], .0042, 8, 2)


def fotel():
    P = "PIV_RADIO_CHAIR_SWIVEL"; S = "PIV_RADIO_CHAIR_SLIDE"; zs = 4.950; R = .0118
    for q in (-1, 1):
        z = zs + q * .200
        # rama: tylna noga oparcia → poręcz → przednia noga poręczy; rura siedziska
        rura("KP_satin", [(.170, 3.000, z - q * .055), (.176, 2.960, z - q * .012), (.200, 2.860, z), (.232, 2.720, z), (.262, 2.632, z), (.300, 2.618, z), (.430, 2.618, z), (.560, 2.622, z)], R, 14, 7, P)
        rura("KP_satin", [(.206, 2.838, z), (.260, 2.853, z), (.360, 2.862, z), (.500, 2.862, z), (.560, 2.845, z), (.588, 2.800, z), (.590, 2.720, z), (.575, 2.640, z), (.560, 2.622, z)], R, 14, 7, P)
        for a in ((.206, 2.838), (.560, 2.624)): sruba((a[0], a[1], z + q * .0115), (0, 0, q), .0055, "KP_steel", P)
        # poduszka poręczy
        M, L = os_((.300, 2.872, z), (.525, 2.874, z)); toc(P, "KP_skora", M, [(0, .006), (.003, .017), (.012, .0225), (.030, .0245), (L / 2, .0238), (L - .030, .0245), (L - .012, .0225), (L - .003, .017), (L, .006)], 24, cap0=True, fl=lambda i: 1 if i % 12 else .955)
        for t in (.012, L - .012): toc(P, "KP_grip", M @ T(t, 0, 0), [(-.0022, .0226), (0, .0246), (.0022, .0226)], 24, cap0=True)
    rura("KP_satin", [(.170, 3.000, zs - .145), (.166, 3.022, zs - .110), (.163, 3.034, zs - .05), (.162, 3.037, zs), (.163, 3.034, zs + .05), (.166, 3.022, zs + .110), (.170, 3.000, zs + .145)], R, 14, 6, P)
    rura("KP_satin", [(.560, 2.622, zs - .200), (.584, 2.620, zs - .185), (.602, 2.619, zs - .10), (.606, 2.619, zs), (.602, 2.619, zs + .10), (.584, 2.620, zs + .185), (.560, 2.622, zs + .200)], R, 14, 6, P)
    for x in (.300, .500): walec("KP_satin", (x, 2.618, zs - .195), (x, 2.618, zs + .195), .0085, 12, P)
    klocek("KP_gun", .275, .588, 2.628, 2.6325, zs - .186, zs + .186, .001, P)
    G = Matrix(((0, 0, 1, .432), (0, -1, 0, -zs), (1, 0, 0, 2.654), (0, 0, 0, 1))); poduszka(P, "KP_skora", G, .372, .340, .078, .075)
    # oparcie: płat skóry na rurach, pochylony jak one
    N = Matrix.Translation(B(.206, 2.918, zs)) @ Matrix.Rotation(-math.atan(.032 / .15), 4, 'Y'); poduszka(P, "KP_skora", N, .330, .205, .046, .045, .006, 24, 2)
    # pas biodrowy pilota (AN s. 61): taśmy zwisające po bokach, klamry
    for q in (-1, 1):
        z = zs + q * .216; pas = [(.330, 2.640, z), (.352, 2.655, z + q * .004), (.385, 2.640, z + q * .010), (.402, 2.580, z + q * .010), (.408, 2.500, z + q * .006), (.404, 2.430, z + q * .004)]; tasma(P, "KP_belt", pas, .044)
        x, y = .404, 2.424; rura("KP_steel", [(x - .026, y + .008, z + q * .004), (x + .026, y + .008, z + q * .004), (x + .027, y - .028, z + q * .004), (x - .027, y - .028, z + q * .004), (x - .026, y + .008, z + q * .004)], .0028, 8, 3, P)
        klocek("KP_steel", .386, .428, 2.532, 2.572, z + q * .006, z + q * .0125, .002, P); klocek("KP_gun", .393, .421, 2.545, 2.559, z + q * .0125, z + q * .0150, .001, P)
    toc(P, "KP_gun", X(.430, 2.616, zs) @ WZ, [(0, .052), (.006, .052), (.0115, .046)], 28, cap0=True)
    # słupek i wózek na szynach
    toc(S, "KP_satin", X(.430, 2.338, zs) @ WZ, [(0, .046), (.010, .044), (.020, .034), (.030, .031), (.225, .031), (.226, .035), (.252, .035), (.254, .031), (.268, .031), (.270, .046), (.279, .046)], 32, cap0=True)
    klocek("KP_gun", .368, .492, 2.3265, 2.3385, zs - .062, zs + .062, .003, S)
    for x in (.385, .475):
        walec("KP_satin", (x, 2.316, zs - .180), (x, 2.316, zs + .180), .0110, 14, S)
        for q in (-1, 1): klocek("KP_gun", x - .017, x + .017, 2.2885, 2.330, zs + q * .180 - .012, zs + q * .180 + .012, .002, S)
    for q in (-1, 1):
        klocek("KP_alloy", .350, .510, 2.2890, 2.3020, zs + q * .180 - .028, zs + q * .180 + .028, .002, S); klocek("KP_gun", .350, .510, 2.2690, 2.2885, zs + q * .180 - .014, zs + q * .180 + .014, .001, S)
        for x in (.362, .498): sruba((x, 2.302, zs + q * .180 + .020), (0, 1, 0), .0036, "KP_steel", S)
    for x in (.380, .480):
        for z in (-.050, .050): sruba((x, 2.3385, zs + z), (0, 1, 0), .0042, "KP_steel", S)
    rura("KP_gun", [(.470, 2.352, zs + .040), (.500, 2.366, zs + .075), (.520, 2.372, zs + .120)], .0050, 10, 5, S); toc(S, "KP_red", os_((.516, 2.371, zs + .112), (.530, 2.376, zs + .150))[0], [(0, .007), (.006, .0095), (.028, .0095), (.034, .006), (.036, 0)], 16, cap0=True)


def tasma(par, mat, pts, sz, gr=.0024):
    """taśma parciana w płaszczyźnie x–y, szerokość wzdłuż x (pion) z lekkim skrętem"""
    P = [Vector(B(*p)) for p in pts]; Q = []
    for i in range(len(P) - 1):
        a, b, c, d = P[max(0, i - 1)], P[i], P[i + 1], P[min(len(P) - 1, i + 2)]
        for k in range(6): t = k / 6; Q.append(.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    Q.append(P[-1]); V = []; F = []
    for i, q in enumerate(Q):
        t = (Q[min(i + 1, len(Q) - 1)] - Q[max(0, i - 1)]).normalized(); n = Vector((0, 1, 0)); s = t.cross(n).normalized(); n = s.cross(t)
        V += [q + s * a * sz / 2 + n * b * gr / 2 for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    for i in range(len(Q) - 1):
        for k in range(4): j = (k + 1) % 4; F.append([i * 4 + k, i * 4 + j, (i + 1) * 4 + j, (i + 1) * 4 + k])
    F += [[3, 2, 1, 0], [len(V) - 4 + k for k in range(4)]]; A.dodaj(par, mat, V, F)


# ================================================================ siatki
def z_buforow():
    """bufory aparatura_lib → części (węzeł, materiał, P, I, atrybuty) w układzie modelu, z ostrymi krawędziami powyżej 38°"""
    w = []
    for (par, mat), (V, F, U) in A.BUF.items():
        me = bpy.data.meshes.new("x"); me.from_pydata(V, [], F); me.validate(); me.set_sharp_from_angle(angle=rad(38))
        for p in me.polygons: p.use_smooth = True
        me.calc_loop_triangles(); n = len(me.loops); li = np.empty(n, int); me.loops.foreach_get("vertex_index", li); co = np.empty(len(me.vertices) * 3); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
        N = np.empty(n * 3); me.corner_normals.foreach_get("vector", N); N = N.reshape(-1, 3); tl = np.empty(len(me.loop_triangles) * 3, int); me.loop_triangles.foreach_get("loops", tl)
        na = lambda q: np.c_[q[:, 0], q[:, 2], -q[:, 1]]; P, N = na(co[li]), na(N); _, a, b = np.unique(np.round(np.c_[P * 1e5, N * 200]).astype(np.int64), axis=0, return_index=True, return_inverse=True)
        w.append((par, mat.replace("AP_", "RADIO_"), P[a], b.ravel()[tl].reshape(-1, 3), {"N": N[a]})); bpy.data.meshes.remove(me)
    return w


def zageszcz(P, I, o, dl):
    """dzieli trójkąty o krawędziach dłuższych niż dl, bez dziur na wspólnych krawędziach"""
    P = P.copy(); o = {k: v.astype(float) for k, v in o.items()}
    for _ in range(7):
        e = np.stack([I, np.roll(I, -1, 1)], 2); d = np.linalg.norm(P[e[:, :, 0]] - P[e[:, :, 1]], axis=2) > dl
        # krawędź tnie się według długości, więc sąsiad z tymi samymi punktami dzieli się tak samo
        if not d.any(): break
        k = np.sort(e.reshape(-1, 2), 1); u, inv = np.unique(k, axis=0, return_inverse=True); inv = inv.reshape(-1, 3); t = np.zeros(len(u), bool); t[inv[d]] = True; nr = np.full(len(u), -1); nr[t] = len(P) + np.arange(t.sum())
        P = np.concatenate([P, P[u[t]].mean(1)]); o = {q: np.concatenate([v, v[u[t]].mean(1)]) for q, v in o.items()}; m = nr[inv]; ile = (m >= 0).sum(1); wy = [I[ile == 0]]
        q = ile == 3; a, b, c = I[q].T; x, y, z = m[q].T; wy += [np.c_[a, x, z], np.c_[x, b, y], np.c_[z, y, c], np.c_[x, y, z]]
        for s in range(3):
            J, M = np.roll(I, -s, 1), np.roll(m, -s, 1); q = (ile == 1) & (M[:, 0] >= 0); a, b, c = J[q].T; x = M[q, 0]; wy += [np.c_[a, x, c], np.c_[x, b, c]]
            q = (ile == 2) & (M[:, 2] < 0); a, b, c = J[q].T; x, y = M[q, 0], M[q, 1]; wy += [np.c_[a, x, c], np.c_[x, y, c], np.c_[x, b, y]]
        I = np.concatenate(wy)
    o["N"] /= np.maximum(np.linalg.norm(o["N"], axis=1, keepdims=True), 1e-9); return P, I, o


def krawedzie(P, I, N):
    """0…1: wypukła krawędź (tam farba jest wytarta i jaśniejsza)"""
    _, u = np.unique(np.round(P * 2e4).astype(np.int64), axis=0, return_inverse=True); u = u.ravel(); k = np.zeros(u.max() + 1); NN = np.zeros((u.max() + 1, 3)); np.add.at(NN, u, N); NN /= np.maximum(np.linalg.norm(NN, axis=1, keepdims=True), 1e-9)
    PP = np.zeros((u.max() + 1, 3)); PP[u] = P; e = np.concatenate([I[:, [0, 1]], I[:, [1, 2]], I[:, [2, 0]]]); e = u[e]; d = PP[e[:, 1]] - PP[e[:, 0]]; d /= np.maximum(np.linalg.norm(d, axis=1, keepdims=True), 1e-9)
    np.maximum.at(k, e[:, 0], -(d * NN[e[:, 0]]).sum(1)); np.maximum.at(k, e[:, 1], (d * NN[e[:, 1]]).sum(1)); return np.clip((k[u] - .22) / .35, 0, 1)


def szum(n, okres, ziarno):
    """szum 0…1 na kafelku n × n (okres w pikselach)"""
    q = np.random.default_rng(ziarno).standard_normal((n, n)); q = ndimage.gaussian_filter(q, okres / 3, mode="wrap"); r = np.argsort(np.argsort(q.ravel())).reshape(n, n) / (n * n); return r


# ================================================================ napisy i tarcze: brud, zacienienie i przetarcia z geometrii
def plaskie(P, I, U):
    """płaskie kawałki z afinicznym UV: (początek, wektory dP/du i dP/dv, zakres UV)"""
    k = czesci_spojne(P, I)
    for q in np.unique(k):
        v = np.unique(I[k == q]); M = np.linalg.lstsq(np.c_[U[v], np.ones(len(v))], P[v], rcond=None)[0]; yield M[2], M[0], M[1], U[v].min(0), U[v].max(0), v


def pola(im, czesci, pr, krok=4):
    """dla każdego kawałka: wycinek obrazu, siatka punktów na płycie i ich zacienienie (co krok pikseli)"""
    W, H = im
    for P, I, o in czesci:
        for p0, du, dv, a, b, v in plaskie(P, I, o["UV"]):
            x0, y0, x1, y1 = [int(round(q)) for q in (a[0] * W, a[1] * H, b[0] * W, b[1] * H)]; w, h = x1 - x0, y1 - y0
            if min(w, h) < 24: continue
            u, t = np.meshgrid((np.arange(0, w, krok) + krok / 2 + x0) / W, (np.arange(0, h, krok) + krok / 2 + y0) / H); Q = p0 + u[..., None] * du + t[..., None] * dv; n = o["N"][v].mean(0); n /= np.linalg.norm(n)
            s = pr.zacienienie(Q.reshape(-1, 3), np.tile(n, (u.size, 1)), 40, .10, .0012).reshape(u.shape); s = ndimage.gaussian_filter(s, .8)
            yield (x0, y0, x1, y1), Q, s, n, np.linalg.norm(du) / W


def na(q, w, h): return np.asarray(Image.fromarray(q.astype(np.float32)).resize((w, h), Image.BILINEAR))


def brud_napisow(im, czesci, pr, galki, sruby):
    """atlas nadruków: pod literami brud w zakamarkach, tłuste ślady wokół gałek, zacieki; po krawędziach i przy śrubach goły metal. Zwraca (RGBA, ORM)."""
    a = np.asarray(im.convert("RGBA")).copy(); H, W = a.shape[:2]; orm = np.zeros((H, W, 3), np.uint8); orm[...] = (255, 150, 0); N = 2048
    s1, s2, s3, s4 = szum(N, 90, 1), szum(N, 26, 2), szum(N, 7, 3), szum(N, 300, 4)
    for (x0, y0, x1, y1), Q, ao, n, mpp in pola((W, H), czesci, pr):
        w, h = x1 - x0, y1 - y0; ao = na(ao, w, h); q = {k: na(Q[..., i], w, h) for i, k in enumerate("xyz")}; szary = abs(q["x"].mean() - .705) < .004 and min(w, h) * mpp > .15
        ix = (np.arange(w) + int(q["z"].min() * 7e3)) % N; iy = (np.arange(h) + int(q["y"].min() * 9e3)) % N; g1, g2, g3, g4 = (s[np.ix_(iy, ix)] for s in (s1, s2, s3, s4))
        zak = np.clip(1.08 - ao, 0, 1); brud = np.clip(zak ** 1.15 * (.75 + .5 * g2), 0, .9 if szary else .8)
        # zacieki pod śrubami i rantami: zakamarki rozmyte w dół (y w obrazie rośnie do dołu)
        zc = ndimage.uniform_filter1d(np.clip(zak - .25, 0, 1), max(3, int(.045 / mpp)), axis=0, origin=-int(.018 / mpp)) * (g3 * .5 + na(s2[iy[0]:iy[0] + 1, ix], w, h) * .9); brud = np.clip(brud + (.55 if szary else .2) * zc, 0, .92)
        brud = np.clip(brud + (.16 if szary else .05) * np.clip(g1 * 1.4 - .5, 0, 1), 0, .92); tl = np.zeros((h, w))
        for c, r in galki:
            if abs(c[0] - q["x"].mean()) < .03: d = np.hypot(q["y"] - c[1] + .004, q["z"] - c[2] - .002); tl = np.maximum(tl, np.exp(-(np.maximum(0, d - r) / .013) ** 2) * (.35 + .65 * g2))
        kol = np.array([26, 23, 17.]) if szary else np.array([6, 6, 6.]); al = 1 - (1 - brud) * (1 - (.20 if szary else .0) * tl)
        kurz = np.zeros((h, w)) if szary else np.clip(g1 * 1.3 - .35, 0, 1) * (.035 + .015 * g3) * np.clip(ao * 1.4 - .35, 0, 1)       # czarne płyty: jasny kurz na otwartej powierzchni
        rgb = np.ones((h, w, 3)) * kol; al2 = 1 - (1 - al) * (1 - kurz); rgb = (rgb * (al * (1 - kurz))[..., None] + np.array([84, 82, 74.]) * kurz[..., None]) / np.maximum(al2, 1e-3)[..., None]
        ro = np.where(szary, 165, 175) + 45 * brud - 70 * tl - 10 * g3; me = np.zeros((h, w))
        # litery z atlasu na wierzch, miejscami starte
        L = a[y0:y1, x0:x1].astype(float); la = L[..., 3] / 255 * (1 - .40 * np.clip((g3 - .90) * 9, 0, 1) * np.clip(g2 * 2 - .7, 0, 1)); o = la + al2 * (1 - la); rgb = (L[..., :3] * la[..., None] * (1 - .22 * brud)[..., None] + rgb * (al2 * (1 - la))[..., None]) / np.maximum(o, 1e-3)[..., None]
        # przetarcia: krawędź płyty, otoczenie śrub i krawędzie przy gałkach
        yy, xx = np.mgrid[0:h, 0:w]; d = np.minimum.reduce([xx, w - 1 - xx, yy, h - 1 - yy]) * mpp; rog = np.exp(-np.minimum(xx, w - 1 - xx) * mpp / .03) * np.exp(-np.minimum(yy, h - 1 - yy) * mpp / .03)
        prog = 1.32 - (.30 + .34 * rog) * np.exp(-d / .0013) - .16 * np.exp(-d / .006) * rog
        for c in sruby:
            if abs(c[0] - q["x"].mean()) < .006: r = np.hypot(q["y"] - c[1], q["z"] - c[2]); prog = prog - .27 * np.exp(-((r - .0048) / .0009) ** 2)
        for c, r in galki:
            if abs(c[0] - q["x"].mean()) < .03: r2 = np.hypot(q["y"] - c[1], q["z"] - c[2]); prog = prog - .16 * np.exp(-((r2 - r - .002) / .004) ** 2)
        z = .52 * g2 + .30 * g3 + .18 * g1; m = np.clip((z - prog + .22) * 14, 0, 1) * (min(w, h) * mpp > .02); jas = (140 if szary else 92) + 30 * g3
        rgb = rgb * (1 - m[..., None]) + np.stack([jas, jas * .99, jas * .93], -1) * m[..., None]; o = np.maximum(o, m); ro = ro * (1 - m) + 105 * m; me = 215 * m
        a[y0:y1, x0:x1, :3] = np.clip(rgb, 0, 255); a[y0:y1, x0:x1, 3] = np.clip(o * 255, 0, 255); orm[y0:y1, x0:x1, 1] = np.clip(ro, 60, 250); orm[y0:y1, x0:x1, 2] = me
    a = np.minimum(a.astype(int) + 2, 255) // 5 * 5; return a.astype(np.uint8), orm                      # mniej odcieni: plik o połowę mniejszy


def cien_tarcz(im, czesci, pr):
    a = np.asarray(im.convert("RGB")).astype(float).copy(); H, W = a.shape[:2]; s2, s3 = szum(1024, 60, 7), szum(1024, 9, 8); byl = set()
    for (x0, y0, x1, y1), Q, ao, n, mpp in pola((W, H), czesci, pr):
        if (x0, y0) in byl: continue
        byl.add((x0, y0)); w, h = x1 - x0, y1 - y0; f = np.clip(.30 + .78 * na(ao, w, h), .3, 1); g = s2[np.ix_(np.arange(h) % 1024, np.arange(w) % 1024)]; p = s3[np.ix_(np.arange(h) % 1024, np.arange(w) % 1024)]
        f = f * (.86 + .14 * g) * (.97 + .03 * p); a[y0:y1, x0:x1] *= np.stack([f, f * (.985 + .015 * g), f * (.93 + .07 * g)], -1)
    return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))


def krepa(n=1024):
    """lakier krepowany (wrinkle): gęsta sieć zmarszczek ok. 1,2 mm z połyskiem na grzbietach; kolor z kurzem w dolinach"""
    f = np.fft.fftfreq(n) * n; q = np.hypot(*np.meshgrid(f, f)); okr = KREPA / .00125
    def pasmo(k, s, z): h = np.fft.ifft2(np.fft.fft2(np.random.default_rng(z).standard_normal((n, n))) * np.exp(-((q - k) / s) ** 2)).real; return h / h.std()
    h = pasmo(okr, okr * .22, 11)
    for _ in range(3): h = np.tanh(1.7 * np.fft.ifft2(np.fft.fft2(h) * np.exp(-((q - okr) / (okr * .30)) ** 2)).real / h.std())   # labirynt zamiast plam
    h = .5 + .5 * h; duze = szum(n, 170, 12); sr = szum(n, 40, 13); gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 1.5; gy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 1.5; N = np.stack([-gx, gy, np.ones_like(gx)], -1); N /= np.linalg.norm(N, axis=-1, keepdims=True)
    j = 15 + 6 * h + 3 * duze + 2 * sr; kol = np.stack([j, j, j * .98], -1) + (np.clip(1 - h * 1.8, 0, 1) * np.clip(sr * 1.6 - .7, 0, 1))[..., None] * np.array([7, 7, 6.])
    ro = np.clip(.74 - .24 * h + .12 * (duze - .5), .3, .95); orm = np.stack([np.ones_like(ro), ro, .05 * np.ones_like(ro)], -1)
    return [Image.fromarray(np.clip(z, 0, 255).astype(np.uint8)) for z in (kol, (N * .5 + .5) * 255, orm * 255)]


def atlas_tabliczek():
    """czarne tabliczki z jasną ramką i pogrubionym pismem, krój jak u mechanika; zwraca obraz i siatkę"""
    W, ppm, S = 1024, 4200, 2; x = y = hw = 0; im = Image.new("RGB", (W * S, 512 * S), (17, 17, 16)); d = ImageDraw.Draw(im); P = []; I = []; U = []; N = []
    for M, t, w, h in TABL:
        pw, ph = round(w * ppm), round(h * ppm)
        if x + pw > W: x, y, hw = 0, y + hw + 6, 0
        b = [q * S for q in (x, y, x + pw, y + ph)]; m = round(ph * .09) * S; d.rectangle([b[0] + m, b[1] + m, b[2] - m, b[3] - m], outline=(206, 198, 168), width=round(ph * .035 * S) + 1); z = round(ph * .56 * S)
        while True:
            f = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", z)
            if d.textlength(t, font=f) < (pw - ph * .75) * S: break
            z -= 1
        d.text(((b[0] + b[2]) / 2, (b[1] + b[3]) / 2), t, font=f, fill=(222, 214, 184), anchor="mm"); o = len(P)
        for a, c in ((-1, -1), (1, -1), (1, 1), (-1, 1)): q = M @ Vector((0, a * w / 2, c * h / 2)); P.append((q.x, q.z, -q.y)); U.append(((x + pw * (a + 1) / 2) / W, (y + ph * (1 - c) / 2) / 512)); n = M.to_3x3() @ Vector((1, 0, 0)); N.append((n.x, n.z, -n.y))
        I += [(o, o + 1, o + 2), (o, o + 2, o + 3)]; x += pw + 6; hw = max(hw, ph)
    im = im.resize((W, 512), Image.LANCZOS); a = np.asarray(im).astype(float); s = np.tile(szum(512, 40, 21), (1, 2)); g = np.tile(szum(512, 5, 22), (1, 2)); a *= (.80 + .25 * s - .35 * np.clip((g - .9) * 10, 0, 1) * (s > .5))[..., None]
    return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)), (np.array(P), np.array(I), {"N": np.array(N), "UV": np.array(U)})


# ================================================================ części z modelu GPT RC6C
FARBY_GPT = {"R6R_black": "KP_bakelite", "R6R_steel": "KP_steel", "R6R_satin": "KP_satin", "R6R_dark": "KP_gun", "R6R_brass": "KP_brass", "R6R_cord": "KP_rubber", "R6R_web": "KP_rubber", "R6R_hide": "KP_skora", "R6R_linen": "KP_linen"}
CZESCI_GPT = ("R6R_01_Headphones", "R6R_02_Key_base", "R6R_03_Key_arm", "R6R_06_Harnesses", "R6R_11_GO9_Cases", "R6R_12_Antenna_terminals")


def czesci_gpt(plik):
    """dokładki GPT leżą na bryłach radio_v2, więc pasują bez przesuwania; bez podstaw i tabliczek (są własne) i bez wiązki pod stołem"""
    z = Glb(plik); w = []

    def idz(i, M):
        n = z.g["nodes"][i]; M = M @ macierz(n); nm = n["name"]
        for p in z.g["meshes"][n["mesh"]]["primitives"] if nm in CZESCI_GPT else ():
            m = FARBY_GPT.get(z.g["materials"][p["material"]]["name"])
            if not m: continue
            if "Harness" in nm and m == "KP_satin": m = "KP_kadm"
            P = z.akc(p["attributes"]["POSITION"]).astype(float) @ M[:3, :3].T + M[:3, 3]; N = z.akc(p["attributes"]["NORMAL"]).astype(float) @ M[:3, :3].T; I = z.akc(p["indices"]).reshape(-1, 3).astype(np.int64); k = czesci_spojne(P, I); zost = np.ones(len(I), bool)
            for q in np.unique(k):
                t = P[I[k == q]]; lo, hi = t.min((0, 1)), t.max((0, 1))
                if "Harness" in nm and lo[1] < 3.1 or "GO9" in nm and hi[1] < 2.32 or (hi - lo).max() < .004 and (k == q).sum() > 100: zost[k == q] = False      # ostatni warunek: nacięcia wkrętów po 124 trójkąty
            if zost.any(): P, I, o = zwin(P, I[zost], {"N": N}); w.append(["PIV_RADIO_KEY_26003A" if "Key_arm" in nm else None, "", m, P, I, o])
        for d in n.get("children", []): idz(d, M)
    for i in z.g["scenes"][0]["nodes"]: idz(i, np.eye(4))
    return w


# ================================================================ złożenie
def obraz(z, i): return Image.open(io.BytesIO(z.obraz(z.g["textures"][i]["source"])))


def zastapione(m, lo, hi):
    """bryły ze starego modelu GPT, w których miejsce są nowe"""
    c = (lo + hi) / 2
    if m.startswith(("V08_", "V09_", "V10_", "RADIO_top", "RADIO_case", "MAT_STATION_RADIO_ATLAS")): return True
    if m == "RADIO_metal": return c[1] < 2.96
    if m == "RADIO_paint": return c[1] < 2.96
    if m == "RADIO_darkmetal": return c[1] < 2.96 and not (c[1] < 2.31 and c[0] < .73)
    return False


def main(wej, konstr, assets, gpt):
    z = Glb(wej); G = z.g; mn = [m["name"] for m in G["materials"]]; staty = []; ruch = {}; pivy = {}; nad = {}; inne = []

    def idz(i, M, piv):
        n = G["nodes"][i]; M = M @ macierz(n); nm = n["name"]
        if nm.startswith("PIV_"): nad[nm] = piv; piv = nm; pivy[nm] = M[:3, 3].copy()
        elif "mesh" not in n and nm != "STATION_RADIO": inne.append((nm, M[:3, 3].copy()))
        for p in G["meshes"][n["mesh"]]["primitives"] if "mesh" in n else ():
            at = p["attributes"]; P = z.akc(at["POSITION"]).astype(float) @ M[:3, :3].T + M[:3, 3]; N = z.akc(at["NORMAL"]).astype(float) @ np.linalg.inv(M[:3, :3]); N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9)
            I = z.akc(p["indices"]).reshape(-1, 3).astype(np.int64); o = {"N": N, "UV": z.akc(at["TEXCOORD_0"]).astype(float)}; m = mn[p["material"]]
            if piv is None:
                k = czesci_spojne(P, I); zost = np.array([not zastapione(m, P[I[k == q]].min((0, 1)), P[I[k == q]].max((0, 1))) for q in np.unique(k)])[np.searchsorted(np.unique(k), k)]
                if not zost.any(): continue
                P, I, o = zwin(P, I[zost], o)
            elif "CHAIR" in piv: continue
            staty.append([piv, nm, m, P, I, o])
        for d in n.get("children", []): idz(d, M, piv)
    for i in G["scenes"][0]["nodes"]: idz(i, np.eye(4), None)

    # ---- nowe części
    H = siatka(Glb(f"{assets}/samolot/PBM3D_gra.glb"), {"MAT_Hull"}, lambda t: (t[:, :, 2].max(1) > 4.0) & (t[:, :, 2].min(1) < 6.5) & (t[:, :, 1].max(1) > 2.1)); sciana(H, (4.90, 5.31, 5.65))
    stol(); szafka(); przetwornica(); polki(); nadajnik(); mata(); fotel(); tab_im, tab = atlas_tabliczek()
    for par, mat, P, I, o in z_buforow(): staty.append([par, "", mat, P, I, o])
    staty.append([None, "", "RADIO_NAPISY_TABL", tab[0], tab[1], tab[2]])
    staty += czesci_gpt(gpt)
    # stara konstrukcja przedziału: te same bryły, farba wręg z kokpitu
    kz = Glb(konstr); kon = []
    for n in kz.g["nodes"]:
        for p in kz.g["meshes"][n["mesh"]]["primitives"]:
            m = kz.g["materials"][p["material"]]["name"]; kon.append(["KONSTRUKCJA", "", "KP_rail" if m in ("Material_164", "Material_166") else "KP_flange", kz.akc(p["attributes"]["POSITION"]).astype(float), kz.akc(p["indices"]).reshape(-1, 3).astype(np.int64), {"N": kz.akc(p["attributes"]["NORMAL"]).astype(float)}])
    pk = Promienie(H); sr = np.array([.3, 3.0, 5.2])
    for q in staty:                                                                               # narożnik odbiornika (układ v2) wystawał 28 mm przez poszycie
        if q[0] or q[2] in ("RADIO_porcelana",): continue
        if q[2] == "RADIO_kreda": q[3], q[4], q[5] = zageszcz(q[3], q[4], q[5], .07)
        d = q[3] - sr; L = np.linalg.norm(d, axis=1); k = pk.odl(np.tile(sr, (len(d), 1)), d / L[:, None]); z_ = (k > 0) & (k < L + .0005)
        if z_.any(): q[3][z_] = sr + d[z_] / L[z_, None] * (k[z_, None] - .012); print("cofnięte za poszycie:", q[2], z_.sum(), (L - k)[z_].max().round(3))
    wsz = staty + kon; przez = {"RADIO_szklo"}
    tr = [q[3][q[4]] for q in wsz if q[2] not in przez and not q[2].startswith("RADIO_NAPISY")]; pr = Promienie(np.concatenate(tr + [H]))

    # ---- atlasy
    galki = [(c, .022 if "SECTION" in n else .014) for n, c in pivy.items() if not any(q in n for q in ("METER", "DIAL", "CHAIR", "REEL", "HUNDREDS", "KEY"))]; sruby = []
    for q in staty:
        if q[2] in ("RADIO_ciemnystal", "RADIO_stal", "RADIO_nikiel") and q[0] is None:
            k = czesci_spojne(q[3], q[4]); T_ = q[3][q[4]]
            for j in np.unique(k):
                t = T_[k == j].reshape(-1, 3); r = t.max(0) - t.min(0)
                if r[1] < .0085 and r[2] < .0085 and r[1] > .004 and r[0] < .004: sruby.append(np.array([t[:, 0].max(), *((t.max(0) + t.min(0)) / 2)[1:]]))
    tex = {m["name"]: m["pbrMetallicRoughness"].get("baseColorTexture", {}).get("index") for m in G["materials"]}; cz = lambda m: [q[3:6] for q in staty if q[2] == m]
    nap, norm = brud_napisow(obraz(z, tex["RADIO_NAPISY"]), cz("RADIO_NAPISY"), pr, galki, sruby); tar = cien_tarcz(obraz(z, tex["RADIO_TARCZE"]), cz("RADIO_TARCZE_MIERNIK") + [q[3:6] for q in staty if q[2] == "RADIO_TARCZE" and q[0] is None], pr)

    # ---- farby, zacienienie wierzchołków
    grupy = {}; os_piv = pivy
    for piv, nm, m, P, I, o in wsz:
        f = FARBY.get(m, m)
        if piv and piv != "KONSTRUKCJA" and f in ("KP_gun", "RADIO_ciemny"): f = "KP_bakelite" if f == "RADIO_ciemny" else "KP_steel"    # drobiazgi na gałkach: mniej powierzchni
        ma_uv = f.startswith(("RADIO_NAPISY", "RADIO_TARCZE", "RADIO_DIAL", "RADIO_oplot")) and "UV" in o
        if not ma_uv: o = {k: v for k, v in o.items() if k != "UV"}
        if piv in (None, "KONSTRUKCJA") and not f.startswith("RADIO_"): P, I, o = zageszcz(P, I, o, .075 if f == "KP_go9" else .30 if f == "KP_rubber" else .11)
        elif piv is None and f == "RADIO_kreda": P, I, o = zageszcz(P, I, o, .07)
        if f in ("RADIO_szklo", "RADIO_NAPISY", "RADIO_NAPISY_TABL") or f.startswith(("RADIO_TARCZE", "RADIO_DIAL")): c = np.ones(len(P))
        else:
            s = pr.zacienienie(P, o["N"], 64); c = .26 + .74 * np.clip(s * 1.06, 0, 1) ** 1.25
            if f.startswith("KP_") or f == "RADIO_kreda": c *= .80 + .20 * krawedzie(P, I, o["N"])
        o["C"] = np.c_[np.repeat(np.rint(np.clip(c, 0, 1) * 255)[:, None], 3, 1), np.full(len(P), 255)].astype(np.uint8)
        if f.startswith("KP_"): o["UV"] = uv_farby(P)
        elif not ma_uv:
            a = np.abs(o["N"]).argmax(1); k = KREPA if f == "RADIO_kreda" else .0085 if f == "RADIO_oplot" else .05; o["UV"] = np.where((a == 0)[:, None], P[:, [2, 1]], np.where((a == 1)[:, None], P[:, [0, 2]], P[:, [0, 1]])) / k
        spec = f in ("RADIO_DIAL", "RADIO_TARCZE_MIERNIK") or f == "RADIO_white" and "METER" in nm      # gra szuka tych węzłów po nazwie (KokpitRadio.SzukajSwiatelRadia)
        klucz = (piv, nm if spec else "") if piv or spec else (None, "DETAL" if f in DETAL else "BAZA"); grupy.setdefault(klucz, {}).setdefault(f, []).append((P, I, o))

    zapisz(z, grupy, os_piv, nad, inne, nap, norm, tar, tab_im, assets)


def zapisz(z, grupy, pivy, nad, inne, nap, norm, tar, tab_im, assets):
    stare = {m["name"]: m for m in z.g["materials"]}

    def plik(sciezka, nazwa, grupy, korzen, z_tex):
        w = Pisarz(); mats = []; nr = {}; im = []; meshes = []; nodes = []

        def tekstura(nz, o, png=True):
            for i, q in enumerate(im):
                if q["name"] == nz: return {"index": i}
            b = io.BytesIO(); o.save(b, "PNG") if png else o.convert("RGB").save(b, "JPEG", quality=93, subsampling=0); im.append({"name": nz, "mimeType": "image/png" if png else "image/jpeg", "bufferView": w.bajty(b.getvalue())}); return {"index": len(im) - 1}

        def material(f):
            if f in nr: return nr[f]
            m = {"name": f, "pbrMetallicRoughness": {}}; q = m["pbrMetallicRoughness"]
            if f in KOLORY: c, me, r = KOLORY[f]; q.update(baseColorFactor=c, metallicFactor=me, roughnessFactor=r)
            elif f.startswith("KP_"): c = z_kok.get(f, {}); q.update({k: c[k] for k in ("baseColorFactor", "metallicFactor", "roughnessFactor") if k in c})
            elif f == "RADIO_kreda": k = krepa_im; q.update(baseColorTexture=tekstura("RADIO_KREPA", k[0], False), metallicRoughnessTexture=tekstura("RADIO_KREPA_ORM", k[2], False)); m["normalTexture"] = {**tekstura("RADIO_KREPA_N", k[1], True), "scale": .75}
            elif f == "RADIO_satyna": q.update(baseColorFactor=[.0075, .0076, .0074, 1], metallicFactor=0, roughnessFactor=.52); m["normalTexture"] = {**tekstura("RADIO_KREPA_N", krepa_im[1], True), "scale": .12}
            elif f == "RADIO_NAPISY": q.update(baseColorTexture=tekstura("RADIO_NAPISY", Image.fromarray(nap)), metallicRoughnessTexture=tekstura("RADIO_NAPISY_ORM", Image.fromarray(norm).resize((2048, 2048), Image.BILINEAR), False)); m["alphaMode"] = "BLEND"
            elif f == "RADIO_NAPISY_TABL": q.update(baseColorTexture=tekstura("RADIO_TABLICZKI", tab_im), metallicFactor=0, roughnessFactor=.45)
            elif f.startswith(("RADIO_TARCZE", "RADIO_DIAL")): q.update(baseColorTexture=tekstura("RADIO_TARCZE", tar), metallicFactor=0, roughnessFactor=.5)
            elif f == "RADIO_oplot": o = stare[f]; q.update(baseColorTexture=tekstura("RADIO_OPLOT", obraz(z, o["pbrMetallicRoughness"]["baseColorTexture"]["index"])), metallicFactor=.55, roughnessFactor=.55); m["normalTexture"] = tekstura("RADIO_OPLOT_N", obraz(z, o["normalTexture"]["index"]))
            else: o = stare[f]; q.update(o["pbrMetallicRoughness"]); m.update({k: o[k] for k in ("alphaMode",) if k in o})
            if f.startswith("KP_"): m["doubleSided"] = True
            nr[f] = len(mats); mats.append(m); return nr[f]

        def siatka_(gr, t):
            pp = []
            for f, cz in sorted(gr.items()):
                P = np.concatenate([c[0] for c in cz]) - t; b = np.cumsum([0] + [len(c[0]) for c in cz]); I = np.concatenate([c[1] + k for c, k in zip(cz, b)]); at = {k: np.concatenate([c[2][k] for c in cz]) for k in ("N", "UV", "C")}
                P, I, at = zwin(P, I, at); I = I.astype(np.uint32).ravel(); a = {"POSITION": w.tab(P.astype(np.float32), "VEC3"), "NORMAL": w.tab(at["N"].astype(np.float32), "VEC3"), "TEXCOORD_0": w.tab(at["UV"].astype(np.float32), "VEC2"), "COLOR_0": w.tab(at["C"], "VEC4", norm=True)}
                pp.append({"attributes": a, "indices": w.tab(I if len(P) > 65535 else I.astype(np.uint16), "SCALAR", 34963), "material": material(f)})
            return pp

        dzieci = []
        def wezel(nz, gr=None, t=(0, 0, 0), dz=None):
            t = np.array(t, float); n = {"name": nz}
            if np.abs(t).max() > 0: n["translation"] = [float(q) for q in t]
            if gr: meshes.append({"name": nz, "primitives": siatka_(gr, z_tex(nz, t))}); n["mesh"] = len(meshes) - 1
            if dz: n["children"] = dz
            nodes.append(n); return len(nodes) - 1
        korzen(wezel, dzieci); nodes.append({"name": nazwa, "children": dzieci})
        w.zapisz({"asset": {"version": "2.0", "generator": "radio_v3.py"}, "scene": 0, "scenes": [{"nodes": [len(nodes) - 1]}], "nodes": nodes, "meshes": meshes, "materials": mats, "images": im, "samplers": [{"magFilter": 9729, "minFilter": 9987}],
                  "textures": [{"source": i, "sampler": 0} for i in range(len(im))]}, sciezka)
        pr = [p for m in meshes for p in m["primitives"]]; print(sciezka, f"{os.path.getsize(sciezka) / 1e6:.1f} MB, powierzchni {len(pr)}, trójkątów {sum(w.ac[p['indices']]['count'] // 3 for p in pr)}, węzłów {len(nodes)}")

    kg = Glb(f"{assets}/kokpit/KOKPIT_1_0.glb").g; z_kok = {m["name"]: m["pbrMetallicRoughness"] for m in kg["materials"]}; krepa_im = krepa()

    def radio(wezel, dz):
        for n, t in inne: dz.append(wezel(n, None, t))
        for (piv, nz), gr in grupy.items():
            if piv is None: dz.append(wezel(nz if nz not in ("BAZA", "DETAL") else f"STATION_RADIO_{nz}", gr))
        # nieruchome bryły pod węzłem (skale) i siatki gałek: dzieci węzła, środek w osi obrotu
        def piw(p): return wezel(p, None, pivy[p] - (pivy[nad[p]] if nad[p] else 0), [wezel(nz or f"STATION_RADIO_{p[4:]}", gr) for (q, nz), gr in grupy.items() if q == p] + [piw(q) for q in pivy if nad[q] == p])
        dz += [piw(p) for p in pivy if nad[p] is None]
    srodek = {}
    for (p, nz) in grupy:
        if p in pivy: srodek[nz or f"STATION_RADIO_{p[4:]}"] = pivy[p]
    plik(f"{assets}/stanowiska/STATION_RADIO.glb", "STATION_RADIO", grupy, radio, lambda nz, t: srodek.get(nz, np.zeros(3)))
    plik(f"{assets}/stanowiska/KONSTRUKCJA_PRZEDZIAL.glb", "KONSTRUKCJA", grupy, lambda wezel, dz: dz.append(wezel("TMP_KONSTRUKCJA", grupy[("KONSTRUKCJA", "")])), lambda nz, t: np.zeros(3))


if __name__ == "__main__":
    main(*ARG)
