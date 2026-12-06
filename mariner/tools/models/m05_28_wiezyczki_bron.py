# M05.28 — wieżyczki i karabiny w ogólnych bryłach, z osiami obrotu do gry.
#
# Typy (Navy, Aircraft Gunnery / Turrets; hangarthirteen.org — lista wieżyczek US):
#   dziób   Martin 250SH-1A — kula, 2× .50, 400 nab./km w kuli przed strzelcem, kąty: azymut ±79°, el. −33…+87°
#   grzbiet Martin 250CH-1  — 2× .50, 600 nab./km pod nogami, azymut 360°, el. −20…+80°
#   ogon    Martin 250CH-2  — 2× .50, magazyny 2×1000 nab. w kadłubie, azymut ±75°, el. −45…+65°
#   burty   2× .50 na łożach przy włazach H03 (rękojeści łopatkowe, celownik pierścieniowy)
# Celownik Navy Mk 9 między km, pancerz na wsporniku celownika (5/8″ dziób, 1/2″ grzbiet).
# Km AN/M2 .50 w bryłach: komora 0,62 m, osłona lufy 0,30 m, lufa 0,91 m (wystaje 0,53 m), razem 1,45 m.
#
# Osie: PIV_TURRET_<X> (azymut, istnieje) → PIV_TURRET_<X>_EL (elewacja, lokalna oś X = w prawo);
#       PIV_WAIST_<L|P> (azymut łoża) → PIV_WAIST_<L|P>_EL; PIV_WLAZ_H03_<L|P> (właz przesuwany przy strzelaniu).
# W pliku km burtowe są złożone (lufą do przodu wzdłuż burty), właz zamknięty; gra je rozkłada, gdy ktoś stoi przy stanowisku.
# Kula dziobowa obraca się w całości (szkło, rama, km) — szkło i rama dostają rodzica PIV_TURRET_BOW_EL.
#
# Uruchom: python -I m05_28_wiezyczki_bron.py -- WEJSCIE.blend WYJSCIE.blend
import bpy, bmesh, sys, math
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index("--") + 1:]
bpy.ops.wm.open_mainfile(filepath=argv[0])
WY = argv[1]

for ob in list(bpy.data.objects):
    if ob.get("bron"):
        bpy.data.objects.remove(ob, do_unlink=True)

swiat = bpy.data.objects.get("world")
kol = bpy.data.objects["PIV_TURRET_DORSAL"].users_collection[0]


def mat(nazwa, kolor, rough=0.5, metal=0.0, alpha=1.0):
    m = bpy.data.materials.get(nazwa) or bpy.data.materials.new(nazwa)
    m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = (*kolor, 1)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    b.inputs["Alpha"].default_value = alpha
    m.diffuse_color = (*kolor, alpha)
    return m


M_STAL = mat("MAT_KM_Stal", (0.035, 0.035, 0.037), 0.45, 0.8)          # oksydowana stal km
M_PANC = mat("MAT_Pancerz", (0.16, 0.17, 0.12), 0.6, 0.3)             # płyty pancerza (oliwkowe)
M_BG = bpy.data.materials["PBM3C | Blue Gray"]
M_LG = bpy.data.materials.get("PBM3C | Light Gray") or M_BG
M_AL = bpy.data.materials.get("MAT_INT_Aluminium") or mat("MAT_INT_Aluminium", (0.6, 0.6, 0.62), 0.4, 0.8)
M_AMUN = bpy.data.materials.get("MAT_INT_Amunicja") or mat("MAT_INT_Amunicja", (0.25, 0.28, 0.18), 0.7)
M_CEL = mat("MAT_Celownik_szybka", (0.55, 0.62, 0.55), 0.1, 0.0)   # odbłyśnik celownika (nie szyba kabiny)


def W(x, s, h):
    return Vector((x, -s, h))


def pusty(nazwa, poz, rodzic, rot=None):
    e = bpy.data.objects.new(nazwa, None)
    kol.objects.link(e)
    e.empty_display_type = "ARROWS"
    e.empty_display_size = 0.3
    e.matrix_world = Matrix.Translation(poz) @ (rot.to_4x4() if rot else Matrix())
    if rodzic is not None:
        mw = e.matrix_world.copy()
        e.parent = rodzic
        e.matrix_world = mw
    e["bron"] = 1
    return e


def obiekt(nazwa, bm, mats, rodzic, opis):
    me = bpy.data.meshes.new(nazwa)
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    for m in mats:
        me.materials.append(m)
    for p in me.polygons:
        p.use_smooth = True
    ob = bpy.data.objects.new(nazwa, me)
    kol.objects.link(ob)
    ob["bron"] = 1
    ob["opis"] = opis
    if rodzic is not None:
        mw = ob.matrix_world.copy()
        ob.parent = rodzic
        ob.matrix_world = mw
    return ob


def _mi(bm, vs, mi):
    for f in {f for v in vs for f in v.link_faces}:
        f.material_index = mi


def walec(bm, a, b, r, seg=12, mi=0, r2=None, dno=True):
    a, b = Vector(a), Vector(b)
    d = b - a
    vs = bmesh.ops.create_cone(bm, cap_ends=dno, segments=seg, radius1=r, radius2=r if r2 is None else r2, depth=d.length)["verts"]
    bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=Vector((0, 0, 1)).rotation_difference(d.normalized()).to_matrix(), verts=vs)
    bmesh.ops.translate(bm, vec=(a + b) / 2, verts=vs)
    _mi(bm, vs, mi)


def klocek(bm, srodek, rozm, osie=None, mi=0):
    """Prostopadłościan: rozm = (wzdłuż osi f, r, u); osie = (f, r, u) jako wektory świata."""
    vs = bmesh.ops.create_cube(bm, size=1.0)["verts"]
    bmesh.ops.scale(bm, vec=(rozm[1], rozm[0], rozm[2]), verts=vs)      # lokalnie: x = r, y = f, z = u
    if osie is not None:
        f, r, u = osie
        R = Matrix((r, f, u)).transposed()
        bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=R, verts=vs)
    bmesh.ops.translate(bm, vec=Vector(srodek), verts=vs)
    _mi(bm, vs, mi)


def km(bm, zero, f, u, burtowy=False, mi_stal=0, mi_amun=1):
    """Km AN/M2 .50: punkt `zero` = przód komory zamkowej… tu: początek osłony lufy. f = kierunek lufy, u = góra."""
    f = Vector(f).normalized()
    u = Vector(u).normalized()
    r = f.cross(u).normalized()
    u = r.cross(f).normalized()
    z = Vector(zero)
    klocek(bm, z - f * 0.31, (0.62, 0.10, 0.17), (f, r, u), mi_stal)                 # komora zamkowa
    klocek(bm, z - f * 0.30 + u * 0.10, (0.40, 0.09, 0.03), (f, r, u), mi_stal)      # pokrywa podajnika
    walec(bm, z, z + f * 0.30, 0.034, 12, mi_stal)                                    # osłona lufy (dziurkowana)
    walec(bm, z + f * 0.30, z + f * 0.80, 0.020, 10, mi_stal)                         # lufa
    walec(bm, z + f * 0.76, z + f * 0.83, 0.027, 10, mi_stal)                         # wzmacniacz odrzutu (wylot)
    if burtowy:
        tyl = z - f * 0.62
        for zn in (-1, 1):                                                            # rękojeści łopatkowe
            walec(bm, tyl + r * 0.06 * zn - u * 0.02, tyl - f * 0.12 + r * 0.06 * zn - u * 0.06, 0.016, 8, mi_stal)
        walec(bm, z + f * 0.55 + u * 0.03, z + f * 0.55 + u * 0.12, 0.006, 6, mi_stal)  # słupek celownika
        bmesh_ring(bm, z - f * 0.15 + u * 0.20, f, 0.055, 0.006, mi_stal)               # celownik pierścieniowy
        walec(bm, z - f * 0.20 + u * 0.09, z - f * 0.15 + u * 0.17, 0.008, 6, mi_stal)  # wspornik celownika
        klocek(bm, z - f * 0.30 - r * 0.15 - u * 0.02, (0.26, 0.12, 0.18), (f, r, u), mi_amun)   # skrzynka amunicji
    return f, r, u


def bmesh_ring(bm, srodek, normalna, R, r, mi):
    vs = bmesh.ops.create_circle(bm, cap_ends=False, radius=R, segments=16)["verts"]
    # pierścień z cienkiej rurki: krąg wyciągnięty w torus przybliżony 16 walcami
    pts = [v.co.copy() for v in vs]
    bmesh.ops.delete(bm, geom=vs, context="VERTS")
    rot = Vector((0, 0, 1)).rotation_difference(Vector(normalna).normalized()).to_matrix()
    pts = [rot @ p + Vector(srodek) for p in pts]
    for i in range(len(pts)):
        walec(bm, pts[i], pts[(i + 1) % len(pts)], r, 5, mi)


def kula_czesc(bm, srodek, R, warunek, mi=0, u_seg=40, v_seg=20):
    vs = bmesh.ops.create_uvsphere(bm, u_segments=u_seg, v_segments=v_seg, radius=R)["verts"]
    bmesh.ops.translate(bm, vec=Vector(srodek), verts=vs)
    usun = [f for f in {f for v in vs for f in v.link_faces} if not warunek(f.calc_center_median() - Vector(srodek))]
    bmesh.ops.delete(bm, geom=usun, context="FACES")
    for f in bm.faces:
        f.material_index = mi


def przepnij(nazwa, rodzic):
    o = bpy.data.objects.get(nazwa)
    if o is None:
        return
    mw = o.matrix_world.copy()
    o.parent = rodzic
    o.matrix_world = mw


# ============================================================================ dziób: kula 250SH-1A
P_BOW = bpy.data.objects["PIV_TURRET_BOW"]
C = P_BOW.matrix_world.translation.copy()                 # środek kuli (s 0,58, h 2,86) = środek wnęki w kadłubie
EL_BOW = pusty("PIV_TURRET_BOW_EL", C, P_BOW)
przepnij("TURRET_BOW", EL_BOW)
# stara ramka kopuły (z poszarpanymi brzegami, widocznymi przez szybę) — zastępuje ją metalowa kula BALL_BOW
if "FRAME_TURRET_BOW" in bpy.data.objects:
    bpy.data.objects.remove(bpy.data.objects["FRAME_TURRET_BOW"])
RK = 0.535                                                # wnęka ma r 0,565
bm = bmesh.new()
# metalowa kula poza oszkleniem (szkło: góra i przód nad h −0,07 od środka, do 0,30 za środkiem)
kula_czesc(bm, C, RK, lambda d: not (d.z > -0.07 and -d.y < 0.30) and not (abs(d.x) < 0.27 and d.z > -0.13 and -d.y < -0.25), 0)
obiekt("BALL_BOW", bm, [M_BG], EL_BOW, "kula wieżyczki dziobowej Martin 250SH-1A (metal poza oszkleniem, szczeliny km)")
bm = bmesh.new()
for zn in (-1, 1):
    km(bm, C + Vector((0.20 * zn, 0, 0)) + Vector((0, 0.28, -0.01)) * 1.0, (0, 1, 0), (0, 0, 1))
    klocek(bm, C + Vector((0.13 * zn, 0.22, -0.30)), (0.22, 0.14, 0.20), None, 1)                        # magazyn 400 nab.
    klocek(bm, C + Vector((0.20 * zn, 0.05, 0.10)), (0.14, 0.04, 0.12), None, 0)                         # podstawa km
klocek(bm, C + Vector((0, 0.30, 0.06)), (0.016, 0.34, 0.20), None, 2)                                     # pancerz twarzy 5/8″
klocek(bm, C + Vector((0, 0.24, 0.17)), (0.10, 0.07, 0.07), None, 0)                                      # celownik Mk 9
klocek(bm, C + Vector((0, 0.27, 0.22)), (0.006, 0.08, 0.06), None, 3)                                     # szybka celownika
klocek(bm, C + Vector((0, 0.10, -0.05)), (0.30, 0.42, 0.04), None, 0)                                     # rama kołyski
obiekt("GUNS_BOW", bm, [M_STAL, M_AMUN, M_PANC, M_CEL], EL_BOW, "2× km .50 wieżyczki dziobowej, magazyny, celownik Mk 9, pancerz")


# ============================================================================ grzbiet i ogon: 250CH-1 / 250CH-2
def wiezyczka_ch(nazwa, h_el, kier, opis):
    P = bpy.data.objects["PIV_TURRET_" + nazwa]
    A = P.matrix_world.translation.copy()
    E = Vector((A.x, A.y, h_el))
    el = pusty("PIV_TURRET_%s_EL" % nazwa, E, P)
    f = Vector((0, kier, 0))            # kier = +1 → do przodu (−s = +y), −1 → do tyłu
    bm = bmesh.new()
    for zn in (-1, 1):
        km(bm, E + f * 0.22 + Vector((0.22 * zn, 0, 0)), f, (0, 0, 1))
        klocek(bm, E + Vector((0.22 * zn, 0, -0.10)), (0.30, 0.05, 0.08), None, 0)                         # kołyska
        walec(bm, E + Vector((0.12 * zn, 0, 0)), E + Vector((0.30 * zn, 0, 0)), 0.03, 10, 0)                # czop elewacji
    klocek(bm, E + f * 0.10 + Vector((0, 0, -0.03)), (0.10, 0.07, 0.06), None, 0)                          # celownik Mk 9 (korpus pod linią oka)
    klocek(bm, E + f * 0.12 + Vector((0, 0, 0.04)), (0.006, 0.08, 0.08), None, 2)                          # szybka odbłyśnika na linii oka
    klocek(bm, E + f * 0.18 + Vector((0, 0, -0.17)), (0.013, 0.30, 0.20), None, 1)                         # pancerz 1/2″ na wsporniku (pod celownikiem)
    obiekt("GUNS_" + nazwa, bm, [M_STAL, M_PANC, M_CEL], el, opis + ": 2× km .50, kołyska, celownik Mk 9, pancerz")
    # część obrotowa w azymucie: podstawa pod kopułą, dźwignie sterowania, zespół hydrauliczny
    bm = bmesh.new()
    hd = bpy.data.objects["TURRET_" + nazwa]
    hmin = min((hd.matrix_world @ Vector(c)).z for c in hd.bound_box)
    walec(bm, Vector((A.x, A.y, hmin - 0.30)), Vector((A.x, A.y, hmin - 0.02)), 0.50, 32, 0, dno=False)       # cylinder wieżyczki (otwarty — w środku strzelec)
    klocek(bm, Vector((A.x + 0.34, A.y, hmin - 0.40)), (0.34, 0.16, 0.22), None, 1)                          # pompa i silnik hydrauliczny (z boku fotela)
    for zn in (-1, 1):                                                                                     # rękojeści sterowania
        walec(bm, E + f * 0.30 + Vector((0.10 * zn, 0, -0.32)), E + f * 0.30 + Vector((0.20 * zn, 0, -0.32)), 0.015, 8, 1)
    walec(bm, E + f * 0.30 + Vector((0, 0, -0.55)), E + f * 0.30 + Vector((0, 0, -0.32)), 0.02, 8, 1)       # kolumna rękojeści
    obiekt("BASE_" + nazwa, bm, [M_BG, M_AL], P, opis + ": cylinder wieżyczki, rękojeści, zespół hydrauliczny")


wiezyczka_ch("DORSAL", 4.60, +1, "wieżyczka grzbietowa Martin 250CH-1")
wiezyczka_ch("TAIL", 5.28, -1, "wieżyczka ogonowa Martin 250CH-2")


# podstawy kopuł (płaskie tarcze z modelu) z wyciętym środkiem: strzelec siedzi w kopule, poszycie pod nią jest otwarte (M05.27)
for nazwa, r_in in (("FRAME_TURRET_DORSAL", 0.46), ("FRAME_TURRET_TAIL", 0.40), ("RING_TURRET_DORSAL", 0.46), ("RING_TURRET_TAIL", 0.40)):
    o = bpy.data.objects[nazwa]
    if o.get("srodek_wyciety"):
        continue
    os_ = o.parent.matrix_world.translation
    bmx = bmesh.new()
    bmx.from_mesh(o.data)
    mw = o.matrix_world
    usun = [f for f in bmx.faces if ((mw @ f.calc_center_median()) - os_).xy.length < r_in]
    bmesh.ops.delete(bmx, geom=usun, context="FACES")
    bmx.to_mesh(o.data)
    bmx.free()
    o["srodek_wyciety"] = 1


# ============================================================================ burty: km na łożach przy włazach H03
def burta(zn, lit):
    hatch = bpy.data.objects["H03_%s_HATCH" % ("L" if zn < 0 else "R")]
    s_c = -(hatch.matrix_world @ Vector(hatch.bound_box[0])).y
    bb = [hatch.matrix_world @ Vector(c) for c in hatch.bound_box]
    s0, s1 = min(-v.y for v in bb), max(-v.y for v in bb)
    h0, h1 = min(v.z for v in bb), max(v.z for v in bb)
    s_c = (s0 + s1) / 2
    piv = pusty("PIV_WAIST_%s" % lit, W(0.92 * zn, s_c, 2.28), swiat)
    el = pusty("PIV_WAIST_%s_EL" % lit, W(0.92 * zn, s_c, 2.33), piv)
    bm = bmesh.new()
    walec(bm, W(0.92 * zn, s_c, 2.20), W(0.92 * zn, s_c, 2.29), 0.025, 10, 0)                              # czop łoża
    klocek(bm, W(0.92 * zn, s_c, 2.31), (0.10, 0.16, 0.03), None, 0)                                       # widełki
    for k in (-1, 1):
        klocek(bm, W(0.92 * zn + 0.075 * k, s_c, 2.34), (0.06, 0.012, 0.08), None, 0)
    obiekt("YOKE_WAIST_%s" % lit, bm, [M_STAL], piv, "widełki łoża km burtowego")
    bm = bmesh.new()
    E = W(0.92 * zn, s_c, 2.33)
    km(bm, E + Vector((0, 0.18, 0)), (0, 1, 0), (0, 0, 1), burtowy=True)                                    # złożony: lufą do przodu
    obiekt("GUN_WAIST_%s" % lit, bm, [M_STAL, M_AMUN], el, "km .50 burtowy (złożony wzdłuż burty), celownik pierścieniowy, skrzynka amunicji")
    wl = pusty("PIV_WLAZ_H03_%s" % lit, W(1.14 * zn, s_c, (h0 + h1) / 2), swiat)
    przepnij("H03_%s_HATCH" % ("L" if zn < 0 else "R"), wl)
    przepnij("H03_%s_GLASS" % ("L" if zn < 0 else "R"), wl)


burta(-1, "L")
burta(+1, "P")

bpy.ops.wm.save_as_mainfile(filepath=WY, compress=True)
n = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in bpy.data.objects if o.get("bron") and o.type == "MESH")
print("M05.28: broń i wieżyczki, trójkątów", n)
