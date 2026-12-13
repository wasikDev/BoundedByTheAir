"""M05.31 — zamknięcie bryły kokpitu PBM-3D wokół tablicy przyrządów (lista „do Blendera”, 2026-12-07).
Nowe elementy wnętrza (Interior Green, kolekcja WNETRZE, cechy "wnetrze" i "kokpit"), dopasowane do poszycia
METAL i osłony kabiny promieniami (nic nie wychodzi na zewnątrz, odstęp LUZ); zewnętrze kadłuba bez zmian:
 1. COCKPIT_COAMING — półka pod przednią szybą: od górnej krawędzi tablicy (st. 2,675) do podstawy szyby,
    środek 3,405, skrzydła 3,315 (tuż nad skrzynią przyrządów v1.1, lico wystaje ponad półkę); tam, gdzie poszycie jest niżej, półka leży na nim;
    z tyłu fartuch 8 cm w dół (krawędź nad niższymi skrzydłami tablicy);
 2. COCKPIT_FILL_L/R — ścianki między bokami tablicy (|x| 0,628) a burtą, w płaszczyźnie lica (st. 2,74, góra
    pochylona 8° jak tablica), od podestu (przy pedałach od 2,87 nad podestem) do półki;
 3. COCKPIT_BHD_5_GORA — grodź (st. 2,595, dawniej wr. 5 na 2,845) nad podestem, h 2,555–2,955, z niskim przejściem do dziobu
    pod tablicą między pedałami: otwór 0,56 × 0,31 otwarty od podestu (obrys C/U), zaokrąglone górne naroża;
 4. QUAD_BEAM — belka sufitowa pod szybą dachu, nad kwadrantem K15 (st. 3,12–3,66): dolna półka 24 cm na h 4,125
    (góra kwadrantu v1.1 po obniżeniu o 9 cm, bo z przodu wchodził w osłonę), górą zwężona do 8 cm i dociągnięta do osłony;
 5. COCKPIT_SILL_L/R — pas obłożenia nad panelami bocznymi: od 3,285 do brzegu otworu osłony (parapet okna),
    st. 2,68–4,12; COCKPIT_KICK_L/R — listwa przypodłogowa 2,545–2,60 (szczelina między podestem a obłożeniem).
 0. Stanowisko pilotów przesunięte o DS = 25 cm do przodu (decyzja użytkownika 2026-12-09, zdjęcie kabiny: za dużo
    miejsca między szybą a tablicą): fotele z pancerzem, kolumny, wolanty, pedały, pulpit, tablica, bryła paneli bocznych
    (dociśnięta do zwężającej się burty), punkty SEAT_/ST_; podest wydłużony do st. 2,60. Kwadrant sufitowy zostaje.
    Wszystkie stacje w opisach niżej są już po przesunięciu.
Uruchomienie: blender -b --python m05_31_zamkniecie_kokpitu.py -- M05_30.blend M05_31.blend   (po m05_30)
Sprawdzenie: test_wnetrze_w_kadlubie.py.
Układ: s = metry od nosa do tyłu (świat y = −s), h = nad stępką (świat z), x w prawo.
"""
import sys
import json
import math
import bpy
import bmesh
from mathutils import Vector
from mathutils.bvhtree import BVHTree

argv = sys.argv[sys.argv.index("--") + 1:]
WEJ, WYJ = argv[0], argv[1]
bpy.ops.wm.open_mainfile(filepath=WEJ)

LUZ = 0.012                     # odstęp od wewnętrznej strony poszycia (jak m05_30)
H_PODEST = 2.55
DS = 0.25                       # przesunięcie stanowiska pilotów do przodu
S_LICO, TILT = 2.99 - DS, math.radians(8)      # lico tablicy u dołu (v1.1: 2,99–3,00) i pochylenie
H_LICO_DOL = 2.89
S_GRODZ = 2.845 - DS
SZYBY_KABINY = ("L01", "L02", "L03", "R01", "R02", "R03", "U01", "U02", "U03", "RU01", "RU02", "RU03",
                "FU01", "FU02", "S-L", "S-R")
RAMA_KABINY = ("CANOPY_FRAME", "GLASS_RIM")

kol = bpy.data.collections["WNETRZE"]
for ob in list(bpy.data.objects):
    if ob.get("m05_31"):
        bpy.data.objects.remove(ob, do_unlink=True)
rodzic = bpy.data.objects.get("world")


def drzewo(nazwy):
    V, F = [], []
    for n in nazwy:
        o = bpy.data.objects.get(n)
        if o is None:
            continue
        k = len(V)
        V += [o.matrix_world @ v.co for v in o.data.vertices]
        F += [[i + k for i in p.vertices] for p in o.data.polygons]
    return BVHTree.FromPolygons(V, F)


BVH_M = drzewo(["METAL"])
BVH_K = drzewo(RAMA_KABINY + SZYBY_KABINY)


def W(x, s, h):
    return Vector((x, -s, h))


def sciana(s, h, zn):
    """Półszerokość wnętrza (do wewnętrznej strony poszycia lub osłony) na (s, h), strona zn = ±1, minus LUZ."""
    best = None
    for b in (BVH_M, BVH_K):
        hit = b.ray_cast(W(0.0, s, h), Vector((zn, 0, 0)), 3.0)
        if hit[0] is not None:
            d = abs(hit[0].x)
            best = d if best is None else min(best, d)
    return (best if best is not None else 1.2) - LUZ


def sufit(x, s, h0=3.0):
    """Najniższa powierzchnia nad (x, s) zaczynając od h0: poszycie albo osłona (None, gdy nic)."""
    best = None
    for b in (BVH_M, BVH_K):
        hit = b.ray_cast(W(x, s, h0), Vector((0, 0, 1)), 3.0)
        if hit[0] is not None:
            best = hit[0].z if best is None else min(best, hit[0].z)
    return best


# ---------------------------------------------------------------- 0. stanowisko pilotów do przodu
STANOWISKO = ["ARMOR_pilot", "ARMOR_copilot", "CHAIR_pilot", "CHAIR_copilot", "CHAIR_FRAME_pilot", "CHAIR_FRAME_copilot",
              "COCKPIT_PANEL", "COCKPIT_PEDESTAL", "COCKPIT_SIDE_PANELS", "COLUMN_pilot", "COLUMN_copilot",
              "WHEEL_pilot", "WHEEL_copilot", "PEDALS_pilot", "PEDALS_copilot", "SEAT_pilot", "SEAT_copilot",
              "ST_pilot", "ST_copilot"]
if not bpy.data.objects["SEAT_pilot"].get("m05_31_ds"):
    ruch = [bpy.data.objects[n] for n in STANOWISKO]
    for o in ruch:
        if o.parent in ruch:              # dziecko jedzie z rodzicem
            continue
        o.matrix_world = __import__("mathutils").Matrix.Translation((0, DS, 0)) @ o.matrix_world
    bpy.data.objects["SEAT_pilot"]["m05_31_ds"] = DS
    # bryła paneli bocznych przy burcie: burta 25 cm dalej z przodu jest węższa, więc każdy wierzchołek o różnicę do środka
    o = bpy.data.objects["COCKPIT_SIDE_PANELS"]
    mw, mi = o.matrix_world, o.matrix_world.inverted()
    for v in o.data.vertices:
        p = mw @ v.co
        s, h, zn = -p.y, min(p.z, 3.30), (1 if p.x > 0 else -1)
        d = sciana(s + DS, h, zn) - sciana(s, h, zn)
        v.co = mi @ (p - Vector((zn * d, 0, 0)))
    # podest do przodu: przednia krawędź 2,85 -> 2,60, szerokość do burty
    o = bpy.data.objects["FLOOR_podest"]
    mw, mi = o.matrix_world, o.matrix_world.inverted()
    for v in o.data.vertices:
        p = mw @ v.co
        if -p.y < 2.86:
            s = -p.y - DS
            zn = 1 if p.x > 0 else -1
            x = p.x if abs(p.x) < 0.5 else zn * sciana(s, p.z + 0.03, zn)
            v.co = mi @ Vector((x, -s, p.z))
    print("stanowisko pilotów: %d obiektów o %.0f cm do przodu, podest od st. %.2f" % (len(ruch), DS * 100, 2.85 - DS))
    # chodzenie w grze (NAV_WNETRZE): podest od 2,60, pulpit jako przeszkoda razem ze stanowiskiem
    nav = bpy.data.objects["NAV_WNETRZE"]
    d = json.loads(nav["nav"])
    for f in d["podlogi"]:
        if f["nazwa"] == "FLOOR_podest":
            f["s"][0] = round(f["s"][0] - DS, 3)
    d["przeszkody_kokpit"] = [[b[0], b[1], round(b[2] - DS, 3), round(b[3] - DS, 3), b[4], b[5]] for b in d["przeszkody_kokpit"]]
    nav["nav"] = json.dumps(d, separators=(",", ":"))

# fotele bez przeszkód dla chodzenia (decyzja użytkownika 2026-12-09): z list przeszkód znikają prostopadłościany,
# których środek leży w obrysie któregoś CHAIR_* (siedzisko pilota/drugiego pilota i stołki stanowisk)
nav = bpy.data.objects["NAV_WNETRZE"]
d = json.loads(nav["nav"])
fotele = []
for o in bpy.data.objects:
    if o.type == "MESH" and o.name.startswith("CHAIR_"):
        bb = [o.matrix_world @ Vector(c) for c in o.bound_box]
        fotele.append((min(p.x for p in bb), max(p.x for p in bb), min(-p.y for p in bb), max(-p.y for p in bb)))


def fotel(b):
    xc, sc_ = (b[0] + b[1]) / 2, (b[2] + b[3]) / 2
    return any(x0 - 0.02 <= xc <= x1 + 0.02 and s0 - 0.02 <= sc_ <= s1 + 0.02 for x0, x1, s0, s1 in fotele)


usun = 0
for k in [k for k in d if k.startswith("przeszkody_")]:
    zost = [b for b in d[k] if not fotel(b)]
    usun += len(d[k]) - len(zost)
    d[k] = zost
# grodź nad podestem jako ściana dla chodzenia (otwór 0,56 × 0,31 jest za niski, żeby przejść);
# dół 2,62, bo gra liczy głowę na h + 1,7, a w dziobie (podłoga 0,90) głowa sięga 2,60 i nie może się o nią zahaczać
d["grodzie"] = [g for g in d["grodzie"] if g["nazwa"] != "COCKPIT_BHD_5_GORA"] + \
    [{"nazwa": "COCKPIT_BHD_5_GORA", "s": round(S_GRODZ, 3), "h": [2.62, 2.955], "drzwi": []}]
# półszerokość wnętrza do chodzenia: w kokpicie (st. 3,0–4,0) na h 3,4+ była 0 (otwory okien w poszyciu), więc na wysokości
# bioder (podest + 0,9) wychodziło ok. 0,64 m i z boku podestu nie dało się chodzić; zera pod osłoną = odległość do
# poszycia albo osłony z szybami
ps = d["polszer"]
uzup = 0
for i, s in enumerate(ps["s"]):
    if not 2.3 <= s <= 4.25:
        continue
    for j, h in enumerate(ps["h"]):
        if ps["w"][i][j] == 0.0 and 3.3 <= h <= 4.0:
            w = min(sciana(s, h, -1), sciana(s, h, 1))
            if w > 0.3:
                ps["w"][i][j] = round(w, 3)
                uzup += 1
nav["nav"] = json.dumps(d, separators=(",", ":"))
print("chodzenie: półszerokość pod osłoną uzupełniona w %d punktach" % uzup)
print("chodzenie: usunięto %d przeszkód foteli (%d foteli w modelu), grodź nad podestem na st. %.3f" % (usun, len(fotele), S_GRODZ))


def mat(nazwa, hexkol, rough=0.7, metal=0.0):
    m = bpy.data.materials.get(nazwa) or bpy.data.materials.new(nazwa)
    m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    c = tuple((int(hexkol[i:i + 2], 16) / 255) ** 2.2 for i in (1, 3, 5))
    b.inputs["Base Color"].default_value = (*c, 1)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    m.diffuse_color = (*c, 1)
    return m


M_IG = mat("MAT_INT_InteriorGreen", "#6f7a4a")


def dodaj(nazwa, bm, opis, gladko=False):
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(nazwa)
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    if gladko:
        for p in me.polygons:
            p.use_smooth = True
    ob = bpy.data.objects.new(nazwa, me)
    kol.objects.link(ob)
    me.materials.append(M_IG)
    ob["wnetrze"] = opis
    ob["kokpit"] = 1
    ob["m05_31"] = 1
    if rodzic is not None:
        mw = ob.matrix_world.copy()
        ob.parent = rodzic
        ob.matrix_world = mw
    n = sum(len(p.vertices) - 2 for p in me.polygons)
    print("%-22s %5d tr  %s" % (nazwa, n, opis[:70]))
    return ob


def siatka(bm, rzedy, zamknij=False):
    """Powierzchnia z rzędów punktów (każdy rząd ta sama liczba punktów)."""
    vv = [[bm.verts.new(p) for p in r] for r in rzedy]
    for i in range(len(vv) - 1):
        for j in range(len(vv[i]) - 1):
            bm.faces.new((vv[i][j], vv[i][j + 1], vv[i + 1][j + 1], vv[i + 1][j]))
        if zamknij:
            bm.faces.new((vv[i][-1], vv[i][0], vv[i + 1][0], vv[i + 1][-1]))
    return vv


def pogrub(bm, gr):
    """Jednostronna powierzchnia -> płyta o grubości gr (wyciągnięcie wzdłuż normalnych)."""
    bm.normal_update()
    geom = bmesh.ops.solidify(bm, geom=list(bm.faces), thickness=gr)
    return geom


# ---------------------------------------------------------------- 1. półka pod szybą
S_TYL = 2.925 - DS
H_SRODEK, H_SKRZ, X_SRODEK = 3.405, 3.315, 0.31   # tuż nad skrzynią przyrządów v1.1 (3,39 / 3,29)


S_GARB = (2.60 - DS, 2.66 - DS)     # garb nad skrzynią przyrządów (do st. 2,69 - DS)


def gladko01(t):
    t = min(1.0, max(0.0, t))
    return 0.5 - 0.5 * math.cos(math.pi * t)


def h_polki(x, s):
    a = abs(x)
    fx = 1.0 - gladko01((a - X_SRODEK) / 0.06)
    fs = gladko01((s - S_GARB[0]) / (S_GARB[1] - S_GARB[0]))
    baza = H_SKRZ + (H_SRODEK - H_SKRZ) * fx * fs
    zr, sr = rama_szyby(x)
    sr = min(sr, S_TYL - 0.02)
    cel = zr - LUZ - 0.012                        # tuż pod dolną ramą przedniej szyby
    if s >= sr:                                   # osłona: łagodny skos od górnej krawędzi tablicy do ramy szyby
        u = (S_TYL - s) / (S_TYL - sr)
        return baza + max(0.0, cel - baza) * gladko01(u)
    return max(H_SKRZ, cel - (sr - s) * 0.8)      # przed ramą w dół pod poszycie


def _tabela_ramy():
    """Dolna krawędź ramy przedniej szyby: dla pasm x co 2 cm najniższy wierzchołek CANOPY_FRAME przed st. 3,0."""
    o = bpy.data.objects["CANOPY_FRAME"]
    t = {}
    for v in o.data.vertices:
        p = o.matrix_world @ v.co
        if -p.y > 3.0:
            continue
        k = round(p.x / 0.02)
        if k not in t or p.z < t[k][0]:
            t[k] = (p.z, -p.y)
    return t


def _wygladz_rame(t):
    """Pasma bez wierzchołka uzupełnione liniowo, minimum z 7 pasm, potem dwa razy średnia z 7 pasm (bez ząbków na brzegu skosu)."""
    km = max(abs(k) for k in t)
    ks = sorted(t)
    tab = []
    for k in range(-km, km + 1):
        if k in t:
            tab.append(t[k])
            continue
        a = max(kk for kk in ks if kk < k) if any(kk < k for kk in ks) else None
        b = min(kk for kk in ks if kk > k) if any(kk > k for kk in ks) else None
        if a is None or b is None:
            tab.append(t[a if b is None else b])
        else:
            u = (k - a) / (b - a)
            tab.append(tuple(t[a][i] + (t[b][i] - t[a][i]) * u for i in (0, 1)))
    # pasma, w których trafiła tylko część ramy (słupki, luki w siatce), dają skoki w górę: najniższe z ±3 pasm
    tab = [min(tab[max(0, n - 3):n + 4]) for n in range(len(tab))]
    for _ in range(2):
        tab = [tuple(sum(tab[m][i] for m in range(max(0, n - 3), min(len(tab), n + 4))) /
                     (min(len(tab), n + 4) - max(0, n - 3)) for i in (0, 1)) for n in range(len(tab))]
    return km, tab


RAMA_KMAX, RAMA_TAB = _wygladz_rame(_tabela_ramy())


def rama_szyby(x):
    """(h, s) dolnej ramy przedniej szyby przy danym x, liniowo między pasmami co 2 cm."""
    u = max(0.0, min(2 * RAMA_KMAX, x / 0.02 + RAMA_KMAX))
    n = min(int(u), 2 * RAMA_KMAX - 1)
    f = u - n
    a, b = RAMA_TAB[n], RAMA_TAB[n + 1]
    return a[0] + (b[0] - a[0]) * f, a[1] + (b[1] - a[1]) * f


X_SR = [-0.37 + 0.74 * j / 40 for j in range(41)]          # gęsto przy garbie
NU, NF = 48, 12     # rzędy od tablicy do ramy szyby i od ramy w przód; ostatni rząd skosu leży dokładnie pod ramą


def s_rzedu(r, x):
    sr = min(rama_szyby(x)[1], S_TYL - 0.02)
    if r <= NU:
        return S_TYL - (S_TYL - sr) * r / NU
    return sr - (sr - 1.70) * (r - NU) / NF


rzedy = []
for r in range(NU + NF + 1):              # st. 2,675 -> rama szyby -> 1,70 (pod poszyciem przed szybą)
    wl, wp = sciana(s_rzedu(r, -0.9), H_SKRZ, -1), sciana(s_rzedu(r, 0.9), H_SKRZ, 1)
    for _ in range(4):                    # brzeg przy burcie na wysokości skosu (burta zwęża się ku górze)
        sl, sp = s_rzedu(r, -wl), s_rzedu(r, wp)
        wl = sciana(sl, h_polki(-wl, sl), -1)
        wp = sciana(sp, h_polki(wp, sp), 1)
    xs = [-wl + (wl - 0.37) * j / 40 for j in range(40)] + X_SR + [0.37 + (wp - 0.37) * (j + 1) / 40 for j in range(40)]
    rz = []
    for x in xs:
        s = s_rzedu(r, x)
        h = h_polki(x, s)
        g = sufit(x, s, 2.40)
        if g is not None and g - LUZ < h:
            h = g - LUZ
        rz.append(W(x, s, h))
    rzedy.append(rz)
bm = bmesh.new()
siatka(bm, rzedy)
# fartuch z tyłu (st. S_TYL): w dół 8 cm, osłania krawędź nad niższymi skrzydłami tablicy
siatka(bm, [rzedy[0], [p - Vector((0, 0, 0.08)) for p in rzedy[0]]])
dodaj("COCKPIT_COAMING", bm, "półka pod przednią szybą od górnej krawędzi tablicy (st. 2,675) do podstawy szyby, "
      "środek 3,405 / skrzydła 3,315, przy poszyciu na nim; fartuch 8 cm (C)", gladko=False)

# ---------------------------------------------------------------- 2. ścianki boczne tablicy
X_PANEL = 0.628


def s_lica(h):
    return S_LICO - max(0.0, h - H_LICO_DOL) * math.tan(TILT)


bm = bmesh.new()
for zn in (-1, 1):
    rz = []
    NH = 16
    for k in range(NH + 1):
        h = 2.555 + (H_SKRZ + 0.005 - 2.555) * k / NH
        s = s_lica(h)
        w = sciana(s, h, zn)
        r = []
        for j in range(9):
            a = X_PANEL + (w - X_PANEL) * j / 8
            hh = h
            if a < 0.725 and h < 2.87:     # nad pedałami (do |x| 0,69) ścianka zaczyna się od 2,87
                hh = 2.87 + (h - 2.555) * 0.0
            r.append(W(zn * a, s_lica(hh), hh))
        rz.append(r)
    siatka(bm, rz)
for f in list(bm.faces):
    if f.calc_area() < 1e-7:
        bm.faces.remove(f)
pogrub(bm, 0.012)
o = dodaj("COCKPIT_FILL", bm, "ścianki między bokami tablicy (|x| 0,628) a burtą w płaszczyźnie lica (st. 2,74, "
          "góra pochylona 8°), od podestu, przy pedałach od 2,87 nad podestem, do półki (C)")

# ---------------------------------------------------------------- 3. grodź wr. 5 nad podestem z przejściem
X_PRZ, H_PRZ, R_PRZ = 0.28, 2.865, 0.06
H_GR = 2.955                              # tuż pod skrzynią przyrządów v1.1 (od 2,96)
bm = bmesh.new()
# obrys: od burty do burty, z otworem U otwartym od podestu
wl, wp = sciana(S_GRODZ, 2.75, -1), sciana(S_GRODZ, 2.75, 1)
pts = [(-wl, 2.555), (-X_PRZ, 2.555)]
for i in range(7):                        # lewy górny róg otworu
    a = math.pi - (math.pi / 2) * i / 6
    pts.append((-X_PRZ + R_PRZ + R_PRZ * math.cos(a), H_PRZ - R_PRZ + R_PRZ * math.sin(a)))
for i in range(7):
    a = math.pi / 2 - (math.pi / 2) * i / 6
    pts.append((X_PRZ - R_PRZ + R_PRZ * math.cos(a), H_PRZ - R_PRZ + R_PRZ * math.sin(a)))
pts += [(X_PRZ, 2.555), (wp, 2.555)]
# górna krawędź przy burcie: półszerokość na wysokości H_GR
pts += [(sciana(S_GRODZ, H_GR, 1), H_GR), (-sciana(S_GRODZ, H_GR, -1), H_GR)]
vs = [bm.verts.new(W(x, S_GRODZ, h)) for x, h in pts]
f = bm.faces.new(vs)
bmesh.ops.triangulate(bm, faces=[f], quad_method="BEAUTY", ngon_method="EAR_CLIP")
pogrub(bm, 0.012)
dodaj("COCKPIT_BHD_5_GORA", bm, "grodź (st. 2,595, dawniej wr. 5 na 2,845) nad podestem 2,555–2,955 z niskim przejściem do dziobu "
      "pod tablicą między pedałami 0,56 × 0,31, obrys U (A istnienie przejścia, C wymiar)")

# ---------------------------------------------------------------- 4. belka pod kwadrantem
S0, S1, HB = 3.12, 3.66, 4.125    # kwadrant v1.1 (góra 4,22) obniżony o 9 cm: osłona przy st. 3,14 jest na 4,15
prof = []
for i in range(32):
    s = S0 + (S1 - S0) * i / 31
    tw = sufit(0.04, s, 4.0)
    tw = (tw if tw is not None else 4.26) - LUZ
    tz = sufit(0.12, s, 4.0)
    tz = (tz if tz is not None else 4.26) - LUZ
    hf = min(HB + 0.025, tz)
    prof.append([W(-0.12, s, HB), W(0.12, s, HB), W(0.12, s, hf), W(0.04, s, max(tw, hf + 0.005)),
                 W(-0.04, s, max(tw, hf + 0.005)), W(-0.12, s, hf)])
bm = bmesh.new()
vv = siatka(bm, prof, zamknij=True)
bm.faces.new(vv[0][::-1])
bm.faces.new(vv[-1])
dodaj("QUAD_BEAM", bm, "belka sufitowa nad kwadrantem K15 (st. 3,12–3,66): półka 24 cm na h 4,125 (kwadrant obniżony 9 cm), góra 8 cm "
      "dociągnięta do osłony przy osi (C)")

# ---------------------------------------------------------------- 5. pas pod oknem i listwa przy podeście
SA, SB = 2.93 - DS, 4.12
bm_s, bm_k = bmesh.new(), bmesh.new()
for zn in (-1, 1):
    rs, rk = [], []
    for i in range(31):
        s = SA + (SB - SA) * i / 30
        w = sciana(s, 3.25, zn) + LUZ
        hk = sufit(zn * (w - 0.05), s, 3.2)          # brzeg otworu osłony przy burcie (parapet)
        hg = max(3.30, (hk if hk is not None else 3.38) - LUZ)
        r = []
        for k in range(5):
            h = 3.285 + (hg - 3.285) * k / 4
            r.append(W(zn * sciana(s, h, zn), s, h))
        rs.append(r)
        rk.append([W(zn * sciana(s, h, zn), s, h) for h in (2.545, 2.575, 2.60)])
    siatka(bm_s, rs)
    siatka(bm_k, rk)
pogrub(bm_s, 0.008)
pogrub(bm_k, 0.008)
dodaj("COCKPIT_SILL", bm_s, "pas obłożenia nad panelami bocznymi 3,285 do parapetu okna (brzeg otworu osłony), "
      "st. 2,68–4,12, obie strony (C)", gladko=True)
dodaj("COCKPIT_KICK", bm_k, "listwa przy podeście 2,545–2,60 (szczelina pod obłożeniem paneli bocznych), "
      "st. 2,68–4,12, obie strony (C)", gladko=True)

# ---------------------------------------------------------------- 6. obłożenie burty za panelami bocznymi
# panele boczne (GLB, st. 3,00–4,10) jadą 25 cm do przodu razem ze stanowiskiem; od ich tylnej krawędzi do stopnia podestu
# odsłoniłoby się gołe poszycie, więc płyta obłożenia między listwą przy podeście a pasem pod oknem
ST0 = 4.10 - DS - 0.01
bm = bmesh.new()
for zn in (-1, 1):
    rz = []
    for i in range(9):
        s = ST0 + (SB - ST0) * i / 8
        rz.append([W(zn * sciana(s, h, zn), s, h) for h in [2.595 + (3.29 - 2.595) * k / 10 for k in range(11)]])
    siatka(bm, rz)
pogrub(bm, 0.008)
dodaj("COCKPIT_LINING_TYL", bm, "obłożenie burty za panelami bocznymi (st. %.2f–%.2f, h 2,595–3,29), obie strony; "
      "panele boczne przesunięte ze stanowiskiem pilotów 25 cm do przodu (C)" % (ST0, SB), gladko=True)

# ---------------------------------------------------------------- kontrola: nic na zewnątrz METAL
zle = 0
for o in bpy.data.objects:
    if not o.get("m05_31"):
        continue
    for v in o.data.vertices:
        p = o.matrix_world @ v.co
        loc, nrm, fi, d = BVH_M.find_nearest(p)
        if loc is not None and d < 0.3 and (p - loc).dot(nrm) > 0.003:
            zle += 1
print("M05.31: wierzchołków na zewnątrz poszycia:", zle)
bpy.ops.wm.save_as_mainfile(filepath=WYJ, compress=True)
print("M05.31: zapisano", WYJ)
