# M05.24 — kokpit PBM-3D w ogólnych bryłach (bez drobnych przyrządów i paneli: te będą modelowane osobno).
# Wymiary z arkuszy Z1/kokpit K-0…K-9 (mariner/tools/z1_kokpit/geom.py, docs/kokpit/), pewność A/B/C jak w K-0.
# Każdy element to osobny obiekt (nazwy z propozycji kontraktu K-0), dopisany do kolekcji WNETRZE z cechą "wnetrze",
# więc narzędzie przygotuj_do_gry.py włącza go do węzła WNETRZE.
#
# Uruchom: python -I m05_24_kokpit.py -- WEJSCIE_M05_23.blend WYJSCIE.blend
# Układ: s = metry od nosa do tyłu (świat y = −s), h = nad stępką (świat z), x w prawo.
import bpy, bmesh, sys, math
import numpy as np
from mathutils import Matrix, Vector

argv = sys.argv[sys.argv.index("--") + 1:]
bpy.ops.wm.open_mainfile(filepath=argv[0])
WY = argv[1]

# --- wymiary (K-0 / geom.py) -----------------------------------------------------
H_PODEST = 2.55                       # K01
Z_PANEL, PANEL_W, PANEL_H = 3.00, 1.27, 0.56   # K03: lico z 300, góra 345 (skrzydła 332)
PANEL_TOP_C, PANEL_TOP_W = 3.45, 3.32
PANEL_TILT = 8                        # góra do przodu (C)
Y_SEAT = 0.50                         # osie foteli (K, zmiana Z1 v2)
Z_SRP, H_SRP = 3.70, H_PODEST + 0.45  # punkt biodra
Z_COL, Z_WHEEL, H_WHEEL, R_WHEEL = 3.12, 3.22, 3.30, 0.20   # K09
Z_PEDAL = 2.96                        # K11
PED_W, PED_Z0, PED_Z1, PED_TOP = 0.45, 3.00, 3.46, 3.28    # K13 pulpit
QUAD = (3.14, 3.60)                   # K15 kwadrant na suficie
ROOF = 4.27

kol = bpy.data.collections["WNETRZE"]
for ob in list(kol.objects):
    if ob.get("kokpit"):
        bpy.data.objects.remove(ob, do_unlink=True)
rodzic = bpy.data.objects.get("world")


def mat(nazwa, hexkol, rough=0.7, metal=0.0):
    m = bpy.data.materials.get(nazwa) or bpy.data.materials.new(nazwa)
    m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    c = tuple((int(hexkol[i:i + 2], 16) / 255) ** 2.2 for i in (1, 3, 5))
    b.inputs["Base Color"].default_value = (*c, 1)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    m.diffuse_color = (*c, 1)
    return m


M_CZARNY = mat("MAT_INT_CzarnyMat", "#1c1c1b", 0.8)           # tablica, pulpit, wolanty (A/B)
M_IG = mat("MAT_INT_InteriorGreen", "#6f7a4a")                 # rama foteli, kolumny (B)
M_KHAKI = mat("MAT_INT_Khaki", "#86795a", 0.9)                 # poduszki (C)
M_AL = mat("MAT_INT_Aluminium", "#a7a9a6", 0.45, 0.8)          # pedały, dźwignie (C)
M_PANCERZ = mat("MAT_INT_Pancerz", "#6b6e70", 0.6, 0.5)        # płyty pancerne (C)
M_CZERW = mat("MAT_INT_Gasnica", "#9b1c17", 0.5)               # gaśnica (C)


def dodaj(nazwa, bm, material, opis):
    me = bpy.data.meshes.new(nazwa)
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(nazwa, me)
    kol.objects.link(ob)
    if isinstance(material, list):
        for m in material:
            me.materials.append(m)
    else:
        me.materials.append(material)
    ob["wnetrze"] = opis
    ob["kokpit"] = 1
    if rodzic is not None:
        mw = ob.matrix_world.copy()
        ob.parent = rodzic
        ob.matrix_world = mw
    return ob


def W(x, s, h):
    return Vector((x, -s, h))


def skrzynka(bm, x0, x1, s0, s1, h0, h1, mi=0):
    r = bmesh.ops.create_cube(bm, size=1.0)
    vs = r["verts"]
    bmesh.ops.scale(bm, vec=(x1 - x0, s1 - s0, h1 - h0), verts=vs)
    bmesh.ops.translate(bm, vec=((x0 + x1) / 2, -(s0 + s1) / 2, (h0 + h1) / 2), verts=vs)
    for f in {f for v in vs for f in v.link_faces}:
        f.material_index = mi
    return vs


def rura(bm, a, b, r, seg=10, mi=0):
    a, b = Vector(a), Vector(b)
    d = b - a
    rr = bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r, radius2=r, depth=d.length)
    vs = rr["verts"]
    q = Vector((0, 0, 1)).rotation_difference(d.normalized())
    bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=q.to_matrix(), verts=vs)
    bmesh.ops.translate(bm, vec=(a + b) / 2, verts=vs)
    for f in {f for v in vs for f in v.link_faces}:
        f.material_index = mi
    return vs


def obrot(bm, vs, os, kat, srodek):
    bmesh.ops.rotate(bm, cent=srodek, matrix=Matrix.Rotation(kat, 3, os), verts=vs)


# --- K03 tablica przyrządów z obudową, K04 osłona przeciwodblaskowa -----------------
bm = bmesh.new()
x2, xs = PANEL_W / 2, 0.30          # środkowa część wyższa (do 3,45), skrzydła do 3,32
dol = PANEL_TOP_C - PANEL_H
obrys = [(-x2, dol), (x2, dol), (x2, PANEL_TOP_W), (xs + 0.04, PANEL_TOP_W), (xs, PANEL_TOP_C), (-xs, PANEL_TOP_C),
         (-xs - 0.04, PANEL_TOP_W), (-x2, PANEL_TOP_W)]
gl = 0.06
v_przod = [bm.verts.new(W(x, Z_PANEL - gl, h)) for x, h in obrys]
v_tyl = [bm.verts.new(W(x, Z_PANEL, h)) for x, h in obrys]
bm.faces.new(v_tyl[::-1])
bm.faces.new(v_przod)
n = len(obrys)
for i in range(n):
    j = (i + 1) % n
    bm.faces.new((v_przod[i], v_przod[j], v_tyl[j], v_tyl[i]))
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
vs = list(bm.verts)
# obudowa przyrządów za licem (do szyby), węższa
vs += skrzynka(bm, -x2 + 0.05, x2 - 0.05, 2.66, Z_PANEL - gl, dol + 0.04, PANEL_TOP_W - 0.02)
obrot(bm, vs, "X", -math.radians(PANEL_TILT), W(0, Z_PANEL, dol))   # góra do przodu (+y świata)
# osłona przeciwodblaskowa (daszek) nad środkiem i skrzydłami
skrzynka(bm, -x2, x2, Z_PANEL - 0.30, Z_PANEL + 0.02, PANEL_TOP_W + 0.0, PANEL_TOP_W + 0.04)
skrzynka(bm, -xs - 0.04, xs + 0.04, Z_PANEL - 0.30, Z_PANEL + 0.0, PANEL_TOP_C - 0.01, PANEL_TOP_C + 0.03)
dodaj("COCKPIT_PANEL", bm, M_CZARNY, "K03/K04 tablica przyrządów 127×56 (lico st. 3,00, góra 3,45/3,32), pochylona 8°, osłona przeciwodblaskowa; przyrządy osobno (A/B)")

# --- K13 pulpit środkowy, K14 trymery -------------------------------------------------
bm = bmesh.new()
skrzynka(bm, -PED_W / 2, PED_W / 2, PED_Z0, PED_Z1, H_PODEST, PED_TOP - 0.08)
v = skrzynka(bm, -PED_W / 2, PED_W / 2, PED_Z0, PED_Z1 - 0.12, PED_TOP - 0.08, PED_TOP)
# skrzynka trymerów za pulpitem, niższa
skrzynka(bm, -0.16, 0.16, PED_Z1, 3.88, H_PODEST, 2.92)
for x, r in ((-0.10, 0.15), (0.0, 0.11), (0.10, 0.15)):   # koła SW, lotki, SK (osie poprzeczne)
    rura(bm, (x - 0.012, -3.70, 2.92), (x + 0.012, -3.70, 2.92), r, seg=20)
dodaj("COCKPIT_PEDESTAL", bm, M_CZARNY, "K13 pulpit środkowy 45 cm (st. 3,00–3,46, góra 3,28) + K14 koła trymerów Ø30/22/30 (A/B)")

# --- K05/K06 fotele, K07/K08 pancerz ------------------------------------------------------
for nazwa, xc in (("pilot", -Y_SEAT), ("copilot", Y_SEAT)):
    bm = bmesh.new()
    s_prz, s_tyl = Z_SRP - 0.36, Z_SRP + 0.07
    # rama rurowa: 4 nogi + obręcz siedziska
    for dx in (-0.21, 0.21):
        for s in (s_prz + 0.04, s_tyl - 0.03):
            rura(bm, (xc + dx, -s, H_PODEST), (xc + dx, -s, H_SRP - 0.06), 0.0125, seg=8)
        rura(bm, (xc + dx, -s_prz, H_SRP - 0.06), (xc + dx, -s_tyl, H_SRP - 0.06), 0.0125, seg=8)
    # oparcie: rama pochylona 10° do tyłu
    k = math.radians(10)
    for dx in (-0.24, 0.24):
        rura(bm, (xc + dx, -s_tyl, H_SRP - 0.06), (xc + dx, -(s_tyl + 0.62 * math.sin(k)), H_SRP + 0.60), 0.0125, seg=8)
    dodaj(f"CHAIR_FRAME_{nazwa}", bm, M_IG, "K05/K06 rama rurowa fotela Ø2,5 (A ze zdjęć AN rys. 18/19)")
    bm = bmesh.new()
    skrzynka(bm, xc - 0.23, xc + 0.23, s_prz, s_tyl, H_SRP - 0.06, H_SRP + 0.02)   # poduszka 46×43
    vs = skrzynka(bm, xc - 0.25, xc + 0.25, s_tyl - 0.07, s_tyl + 0.01, H_SRP + 0.02, H_SRP + 0.60)   # oparcie 50×60
    obrot(bm, vs, "X", k, W(0, s_tyl, H_SRP))
    dodaj(f"CHAIR_{nazwa}", bm, M_KHAKI, "K05/K06 siedzisko 46×43 h 45 nad podestem, oparcie 50×60 pochylone 10° (B/C)")
    bm = bmesh.new()
    vs = skrzynka(bm, xc - 0.25, xc + 0.25, s_tyl + 0.06, s_tyl + 0.075, H_SRP - 0.02, H_SRP + 0.78)
    obrot(bm, vs, "X", k, W(0, s_tyl, H_SRP))
    dodaj(f"ARMOR_{nazwa}", bm, M_PANCERZ, "K07/K08 płyta pancerna 50×80 za oparciem (A istnienie [AN s.3], C wymiar)")

    # --- K09/K10 kolumna i wolant, K11/K12 pedały ---------------------------------------
    bm = bmesh.new()
    rura(bm, (xc, -Z_COL, H_PODEST), (xc, -Z_COL, H_WHEEL - 0.12), 0.03, seg=12)
    rura(bm, (xc, -Z_COL, H_WHEEL - 0.12), (xc, -Z_WHEEL, H_WHEEL), 0.025, seg=12)    # kolanko do piasty
    dodaj(f"COLUMN_{nazwa}", bm, M_IG, "K09/K10 kolumna sterowa rurowa Ø6, wał pod podestem (A)")
    bm = bmesh.new()
    # obręcz z 28 krótkich rurek, pełne koło z 2 szprychami (K-7)
    pts = [(xc + R_WHEEL * math.cos(2 * math.pi * i / 28), H_WHEEL + R_WHEEL * math.sin(2 * math.pi * i / 28)) for i in range(28)]
    for i in range(28):
        a, b = pts[i], pts[(i + 1) % 28]
        rura(bm, (a[0], -Z_WHEEL, a[1]), (b[0], -Z_WHEEL, b[1]), 0.016, seg=6)
    rura(bm, (xc - R_WHEEL, -Z_WHEEL, H_WHEEL), (xc + R_WHEEL, -Z_WHEEL, H_WHEEL), 0.012, seg=6)   # 2 szprychy
    rura(bm, (xc, -Z_WHEEL + 0.03, H_WHEEL), (xc, -Z_WHEEL - 0.03, H_WHEEL), 0.04, seg=12)       # piasta
    dodaj(f"WHEEL_{nazwa}", bm, M_CZARNY, "K09/K10 wolant Ø40, 2 szprychy, oś st. 3,22 h 3,30 (A kształt, C średnica)")
    bm = bmesh.new()
    for dx in (-0.15, 0.15):
        rura(bm, (xc + dx, -Z_PEDAL - 0.06, H_PODEST), (xc + dx, -Z_PEDAL, H_PODEST + 0.16), 0.012, seg=6)
        vs = skrzynka(bm, xc + dx - 0.045, xc + dx + 0.045, Z_PEDAL - 0.01, Z_PEDAL + 0.01, H_PODEST + 0.06, H_PODEST + 0.30)
        obrot(bm, vs, "X", math.radians(-25), W(0, Z_PEDAL, H_PODEST + 0.06))
    dodaj(f"PEDALS_{nazwa}", bm, M_AL, "K11/K12 pedały stojące, nakładki 9×24, rozstaw 30 (A nieregulowane, C kształt)")

# --- K15 kwadrant przepustnic i śmigieł na suficie, K16 głowice radia -----------------
bm = bmesh.new()
h_dol = 4.02
skrzynka(bm, -0.11, 0.11, QUAD[0], QUAD[1], h_dol, ROOF - 0.03)
for i, x in enumerate((-0.075, -0.025, 0.025, 0.075)):   # przepustnice L/P, regulatory L/P
    s = QUAD[0] + 0.14 + 0.08 * (i // 2)
    rura(bm, (x, -s, h_dol), (x, -(s + 0.05), 3.90), 0.008, seg=6, mi=1)
    rura(bm, (x, -(s + 0.05), 3.90), (x, -(s + 0.05), 3.875), 0.018, seg=10, mi=1)
skrzynka(bm, -0.22, -0.12, QUAD[1] - 0.12, QUAD[1] - 0.02, ROOF - 0.13, ROOF - 0.03)
skrzynka(bm, 0.12, 0.22, QUAD[1] - 0.12, QUAD[1] - 0.02, ROOF - 0.13, ROOF - 0.03)
dodaj("QUAD_overhead", bm, [M_CZARNY, M_AL], "K15 kwadrant sufitowy 22×50 (st. 3,14–3,60), 4 dźwignie do h 3,88; K16 2 głowice radia (A [AN rys. 22/23])")

# --- K17/K18 panele ścian, K32 gaśnica ------------------------------------------------------
# półszerokość wnętrza przy ścianie kokpitu z danych chodzenia (NAV_WNETRZE, M05.23)
import json
nav = json.loads(bpy.data.objects["NAV_WNETRZE"]["nav"])
NS, NH, NW = np.array(nav["polszer"]["s"]), np.array(nav["polszer"]["h"]), np.array(nav["polszer"]["w"])


def pol_szer(s, h):
    i = np.clip(np.searchsorted(NS, s) - 1, 0, len(NS) - 2)
    w = [np.interp(h, NH, NW[k]) for k in (i, i + 1)]
    t = (s - NS[i]) / (NS[i + 1] - NS[i])
    return w[0] * (1 - t) + w[1] * t


bm = bmesh.new()
for zn in (-1, 1):
    xs_ = pol_szer(3.55, 3.15) - 0.01
    skrzynka(bm, zn * xs_ - 0.03 if zn > 0 else -xs_, zn * xs_ if zn > 0 else -xs_ + 0.03, 3.28, 3.83, 2.95, 3.35)
    skrzynka(bm, zn * (xs_ - 0.03) - (0.10 if zn > 0 else 0), zn * (xs_ - 0.03) + (0 if zn > 0 else 0.10), 3.40, 3.62, 3.05, 3.22)
dodaj("COCKPIT_SIDE_PANELS", bm, M_CZARNY, "K17/K18 panele ścian 55×40 ze skrzynkami (reflektor, stanowisko, IFF); przełączniki osobno (A [AN rys. 18/19])")
bm = bmesh.new()
xg = -pol_szer(4.05, 2.8) + 0.09
rura(bm, (xg, -4.05, H_PODEST + 0.02), (xg, -4.05, H_PODEST + 0.47), 0.055, seg=14)
dodaj("EXTINGUISHER_kokpit", bm, M_CZERW, "K32 gaśnica CO2 Ø11×45 za fotelem pilota (C)")

# przeszkody dla chodzenia: pulpit z trymerami, fotele (siedzisko+rama), tablica nad nogami nie przeszkadza
d = json.loads(bpy.data.objects["NAV_WNETRZE"]["nav"])
d["przeszkody_kokpit"] = [[-PED_W / 2, PED_W / 2, PED_Z0, 3.88, H_PODEST, PED_TOP]] + \
    [[xc - 0.25, xc + 0.25, Z_SRP - 0.36, Z_SRP + 0.20, H_PODEST, H_SRP + 0.78] for xc in (-Y_SEAT, Y_SEAT)]
bpy.data.objects["NAV_WNETRZE"]["nav"] = json.dumps(d, separators=(",", ":"))

# punkty siadania (SRP) — nazwy z kontraktu K-0 (SEAT_<stanowisko>)
for nazwa, xc in (("pilot", -Y_SEAT), ("copilot", Y_SEAT)):
    e = bpy.data.objects.get("SEAT_" + nazwa) or bpy.data.objects.new("SEAT_" + nazwa, None)
    if e.name not in kol.objects:
        kol.objects.link(e)
    e.location = W(xc, Z_SRP, H_SRP)
    e["kokpit"] = 1
    e["kier"] = 0

tr = 0
for ob in kol.objects:
    if ob.get("kokpit") and ob.type == "MESH":
        n = sum(len(p.vertices) - 2 for p in ob.data.polygons)
        tr += n
        print(f"{ob.name:24s} {n:6d} tr")
print("kokpit razem", tr)
bpy.ops.wm.save_as_mainfile(filepath=WY)
print("zapisano", WY)
