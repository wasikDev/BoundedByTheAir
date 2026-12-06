"""Test modelu: nic z wnętrza nie wychodzi poza poszycie i osłona kabiny przylega do kadłuba.
Uruchomienie: blender -b --python test_wnetrze_w_kadlubie.py -- model.blend   → kod wyjścia 1, jeśli coś nie przechodzi.
 - obiekty wnętrza (właściwość "wnetrze"): żaden wierzchołek nie dalej niż TOL na zewnątrz METAL (poza otworami wieżyczek);
 - brzeg otworu kabiny w METAL: do ramy/szyb osłony nie więcej niż SZCZELINA;
 - szyby osłony kabiny: materiał przezroczysty (alfa < 0,5).
"""
import sys
import bpy
import bmesh
POD_OSLONA = lambda p: False   # podmieniane po zbudowaniu drzewa osłony
from mathutils import Vector
from mathutils.bvhtree import BVHTree

argv = sys.argv[sys.argv.index("--") + 1:]
bpy.ops.wm.open_mainfile(filepath=argv[0])
TOL, SZCZELINA = 0.003, 0.010
OTWORY_WIEZ = [(14.36, 3.70, 4.60, 0.56), (23.665, 4.80, 5.20, 0.45)]
KULA = (Vector((0, -0.577, 2.864)), 0.565)
SZYBY = ("L01", "L02", "L03", "R01", "R02", "R03", "U01", "U02", "U03", "RU01", "RU02", "RU03", "FU01", "FU02", "S-L", "S-R")

m = bpy.data.objects["METAL"]
mw = m.matrix_world
bvh = BVHTree.FromPolygons([mw @ v.co for v in m.data.vertices], [p.vertices[:] for p in m.data.polygons])
bledy = []


def w_otworze(p):
    for s_o, h0, h1, r in OTWORY_WIEZ:
        if (p.x ** 2 + (-p.y - s_o) ** 2) ** 0.5 < r + 0.05 and p.z > h0 - 0.6:
            return True
    if (p - KULA[0]).length < KULA[1] + 0.03:
        return True
    # pod osłoną kabiny (otwór w METAL) — tu sprawdza się osłonę, nie poszycie
    return 2.2 < -p.y < 5.4 and abs(p.x) < 1.2 and p.z > 3.4 and POD_OSLONA(p)


V, F = [], []
for n in ("CANOPY_FRAME", "GLASS_RIM") + SZYBY:
    o = bpy.data.objects.get(n)
    if o is None:
        continue
    k = len(V)
    V += [o.matrix_world @ v.co for v in o.data.vertices]
    F += [[i + k for i in p.vertices] for p in o.data.polygons]
bk = BVHTree.FromPolygons(V, F)
POD_OSLONA = lambda p: bk.ray_cast(Vector((p.x, p.y, 6.0)), Vector((0, 0, -1)), 3.0)[0] is not None

ile_ob = 0
for o in bpy.data.objects:
    if o.type != "MESH" or "wnetrze" not in o.keys():
        continue
    ile_ob += 1
    mx, gdzie = 0.0, None
    for v in o.data.vertices:
        p = o.matrix_world @ v.co
        if w_otworze(p):
            continue
        loc, nrm, fi, d = bvh.find_nearest(p)
        if loc is None or d > 0.6:
            continue
        s = (p - loc).dot(nrm)
        if s > mx:
            mx, gdzie = s, p
    if mx > TOL:
        bledy.append("%s wystaje %.0f mm (s %.2f h %.2f x %.2f)" % (o.name, mx * 1000, -gdzie.y, gdzie.z, gdzie.x))
print("[%s] wnętrze w kadłubie: %d obiektów, wystających %d" % ("OK" if not bledy else "BŁĄD", ile_ob, len(bledy)))

bm = bmesh.new()
bm.from_mesh(m.data)
bm.transform(mw)
d = [bk.find_nearest(v.co)[3] for v in bm.verts if v.is_boundary and 2.2 < -v.co.y < 5.2 and v.co.z > 3.3]
szcz = max(d) if d else 0
ok_k = szcz <= SZCZELINA
if not ok_k:
    bledy.append("szczelina pod osłoną kabiny %.0f mm" % (szcz * 1000))
print("[%s] szczelina pod osłoną kabiny: maks %.0f mm (limit %.0f)" % ("OK" if ok_k else "BŁĄD", szcz * 1000, SZCZELINA * 1000))

# nic z wnętrza nie przebija osłony kabiny od środka
przeb = []
for o in bpy.data.objects:
    if o.type != "MESH" or "wnetrze" not in o.keys():
        continue
    for v in o.data.vertices:
        p = o.matrix_world @ v.co
        if 2.2 < -p.y < 5.4 and abs(p.x) < 1.2 and p.z > 3.4:
            hit = bk.ray_cast(Vector((p.x, p.y, 6.0)), Vector((0, 0, -1)), 3.0)
            if hit[0] is not None and p.z > hit[0].z - 0.01:
                przeb.append(o.name)
                break
if przeb:
    bledy.append("przebija osłonę kabiny: " + ", ".join(przeb))
print("[%s] nic nie przebija osłony kabiny" % ("OK" if not przeb else "BŁĄD"))

nieprz = [n for n in SZYBY if bpy.data.objects.get(n) and any(
    mt and mt.diffuse_color[3] >= 0.5 for mt in bpy.data.objects[n].data.materials)]
if nieprz:
    bledy.append("nieprzezroczyste szyby: " + ", ".join(nieprz))
print("[%s] szyby osłony kabiny przezroczyste" % ("OK" if not nieprz else "BŁĄD"))

for b in bledy:
    print("   ", b)
print("WYNIK:", "OK" if not bledy else "BŁĄD")
sys.exit(1 if bledy else 0)
