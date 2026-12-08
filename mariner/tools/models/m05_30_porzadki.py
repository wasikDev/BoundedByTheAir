"""M05.30 — porządki po nowej siatce kadłuba (zgłoszenie usera 2026-12-07):
 1. nic z wnętrza nie wychodzi poza poszycie: wierzchołki obiektów wnętrza (właściwość "wnetrze") leżące na zewnątrz METAL
    albo bliżej niż LUZ od jego wewnętrznej strony są dosuwane do środka (meble przy burcie, schodkowe brzegi podłóg, stanowiska);
    pomijane są otwory wieżyczek (strzelec stoi w kopule) i wnęka dziobowa;
 2. szczelina pod osłoną kabiny: brzeg otworu w METAL dociągnięty do ramy osłony (nowa siatka miała tu do 4,4 cm luzu);
 3. szyby osłony kabiny i okno bombardiera mają ten sam przezroczysty materiał co kopuły wieżyczek.
Uruchomienie: blender -b --python m05_30_porzadki.py -- wejście.blend wyjście.blend   (po m05_28)
Sprawdzenie: test_wnetrze_w_kadlubie.py.
"""
import sys
import bpy
import bmesh
POD_OSLONA = lambda p: False   # podmieniane po zbudowaniu drzewa osłony
from mathutils import Vector
from mathutils.bvhtree import BVHTree

argv = sys.argv[sys.argv.index("--") + 1:]
WEJ, WYJ = argv[0], argv[1]
bpy.ops.wm.open_mainfile(filepath=WEJ)

LUZ = 0.012                     # minimalny odstęp wnętrza od poszycia (od środka)
OTWORY_WIEZ = [(14.36, 3.70, 4.60, 0.56), (23.665, 4.80, 5.20, 0.45)]   # jak w m05_27 (s, h0, h1, r)
KULA = (Vector((0, -0.577, 2.864)), 0.565)
SZYBY_KABINY = ("L01", "L02", "L03", "R01", "R02", "R03", "U01", "U02", "U03", "RU01", "RU02", "RU03",
                "FU01", "FU02", "S-L", "S-R")
RAMA_KABINY = ("CANOPY_FRAME", "GLASS_RIM")

metal = bpy.data.objects["METAL"]


def bvh_metal():
    mw = metal.matrix_world
    return BVHTree.FromPolygons([mw @ v.co for v in metal.data.vertices], [p.vertices[:] for p in metal.data.polygons])


def w_otworze(p):
    s = -p.y
    for s_o, h0, h1, r in OTWORY_WIEZ:
        if (p.x ** 2 + (s - s_o) ** 2) ** 0.5 < r + 0.05 and p.z > h0 - 0.6:
            return True
    if (p - KULA[0]).length < KULA[1] + 0.03:
        return True
    # pod osłoną kabiny (otwór w METAL) — tu sprawdza się osłonę, nie poszycie
    return 2.2 < -p.y < 5.4 and abs(p.x) < 1.2 and p.z > 3.4 and POD_OSLONA(p)


# ---------------------------------------------------------------- 2. szczelina pod osłoną kabiny
V, F = [], []
for n in RAMA_KABINY + SZYBY_KABINY:
    o = bpy.data.objects.get(n)
    if o is None:
        continue
    k = len(V)
    V += [o.matrix_world @ v.co for v in o.data.vertices]
    F += [[i + k for i in p.vertices] for p in o.data.polygons]
bvh_kab = BVHTree.FromPolygons(V, F)
POD_OSLONA = lambda p: bvh_kab.ray_cast(Vector((p.x, p.y, 6.0)), Vector((0, 0, -1)), 3.0)[0] is not None
bm = bmesh.new()
bm.from_mesh(metal.data)
mw, mi = metal.matrix_world, metal.matrix_world.inverted()
brzeg = [v for v in bm.verts if v.is_boundary and 2.2 < -(mw @ v.co).y < 5.2 and (mw @ v.co).z > 3.3]
ile, maks = 0, 0.0
for v in brzeg:
    p = mw @ v.co
    loc, nrm, fi, d = bvh_kab.find_nearest(p)
    if loc is not None and 0.004 < d < 0.08:
        v.co = mi @ (p + (loc - p) * ((d - 0.002) / d))
        ile += 1
        maks = max(maks, d)
# sąsiedzi brzegu: pół kroku za brzegiem, żeby nie zrobić rantu
zb = set(brzeg)
for v in {e.other_vert(b) for b in brzeg for e in b.link_edges} - zb:
    n = [e.other_vert(v).co for e in v.link_edges]
    v.co = v.co + (sum(n, Vector()) / len(n) - v.co) * 0.5
bm.to_mesh(metal.data)
bm.free()
print("kabina: dociągnięto brzeg otworu, wierzchołków %d, największa szczelina była %.0f mm" % (ile, maks * 1000))

# ---------------------------------------------------------------- 1. wnętrze w kadłubie
bvh = bvh_metal()
raport = []
for o in bpy.data.objects:
    if o.type != "MESH" or "wnetrze" not in o.keys() or o.name == "METAL":
        continue
    mo, moi = o.matrix_world, o.matrix_world.inverted()
    # ściany wystające przed docięciem zagęszczone (przy wklęsłym dnie cięciwa między dosuniętymi wierzchołkami wychodzi na zewnątrz)
    def na_zewnatrz(co):
        p = mo @ co
        if w_otworze(p):
            return False
        loc, nrm, fi, d = bvh.find_nearest(p)
        return loc is not None and d < 0.6 and (p - loc).dot(nrm) > -LUZ
    bmo = bmesh.new(); bmo.from_mesh(o.data)
    for _ in range(3):
        kr = [e for e in bmo.edges if e.calc_length() > 0.05 and (na_zewnatrz(e.verts[0].co) or na_zewnatrz(e.verts[1].co)
                                                                 or na_zewnatrz((e.verts[0].co + e.verts[1].co) / 2))]
        if not kr:
            break
        bmesh.ops.subdivide_edges(bmo, edges=kr, cuts=1, use_grid_fill=True)
    bmesh.ops.triangulate(bmo, faces=[f for f in bmo.faces if len(f.verts) > 4])
    bmo.to_mesh(o.data); bmo.free()
    n, mx = 0, 0.0
    for przebieg in range(4):           # przy załamaniach (redan) najbliższy punkt zmienia się po przesunięciu
        for v in o.data.vertices:
            p = mo @ v.co
            if w_otworze(p):
                continue
            loc, nrm, fi, d = bvh.find_nearest(p)
            if loc is None or d > 0.6:
                continue
            s = (p - loc).dot(nrm)              # > 0 na zewnątrz
            if s > -LUZ:
                v.co = moi @ (p - nrm * (s + LUZ + 0.001))
                n += przebieg == 0
                mx = max(mx, s)
    if n:
        o.data.update()
        raport.append((mx, n, o.name))
# pod osłoną kabiny (otwór w METAL): wysokość ograniczona od góry osłoną (ramy i szyby), promień z góry
SUFIT_LUZ = 0.03
for o in bpy.data.objects:
    if o.type != "MESH" or "wnetrze" not in o.keys():
        continue
    mo, moi = o.matrix_world, o.matrix_world.inverted()
    n, mx = 0, 0.0
    for v in o.data.vertices:
        p = mo @ v.co
        if not (2.2 < -p.y < 5.4 and abs(p.x) < 1.2 and p.z > 3.4):
            continue
        hit = bvh_kab.ray_cast(Vector((p.x, p.y, 6.0)), Vector((0, 0, -1)), 3.0)
        if hit[0] is not None and p.z > hit[0].z - SUFIT_LUZ:
            mx = max(mx, p.z - hit[0].z + SUFIT_LUZ)
            v.co = moi @ Vector((p.x, p.y, hit[0].z - SUFIT_LUZ))
            n += 1
    if n:
        o.data.update()
        raport.append((mx, n, o.name + " (pod osłoną)"))
for mx, n, nm in sorted(raport, reverse=True):
    print("wnętrze: %-28s dosunięto %4d wierzch. (najdalej %.0f mm na zewnątrz)" % (nm, n, mx * 1000))

# ---------------------------------------------------------------- 3. szyby jak w kopułach
wzor = bpy.data.materials.get("MAT_GLASS_TURRET")
if wzor is not None:
    for n in SZYBY_KABINY + ("GLASS_BOMBARDIER_WINDOW",):
        o = bpy.data.objects.get(n)
        if o is None:
            continue
        for i in range(len(o.data.materials)):
            o.data.materials[i] = wzor
    print("szyby: osłona kabiny i okno bombardiera = %s" % wzor.name)

bpy.ops.wm.save_as_mainfile(filepath=WYJ, compress=True)
print("M05.30: porządki zapisane")
