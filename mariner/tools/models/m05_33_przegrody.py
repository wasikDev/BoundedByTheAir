# M05.33 — brakujące przegrody przedziałów (pokoje v1.0).
# Porównanie z AN 01-35ED-1 (rys. 2, opis przejścia) i planem PBM-3C (s85) wykazało trzy luki:
#  1. BHD_DZWIGAR_SRODEK  s 7,10, h 2,22–3,10: tył pokładu lotniczego (pas między BHD_DZWIGAR i BHD_DZWIGAR_GORA
#     był otwarty — z pokładu lotniczego dało się zejść 1,2 m w dół na przedział toalety). Bez drzwi:
#     wejście na pokład lotniczy jest schodkami 53 z przejścia pod pokładem (AN: "flight of steps … door").
#  2. BHD_FS  s 8,015, h 1,05–3,10: ścianka za toaletą/przy dźwigarze, drzwi w osi 0,60×1,80 (B miejsce, C wymiar).
#  3. BHD_RS  s 10,00, h 1,05–3,10: uzupełnienie częściowych ścianek BUNKS_DIVIDER do pełnej przegrody
#     z drzwiami w osi 0,60×1,80 i nadprożem do sufitu P3 (B miejsce, C wymiar).
# Liczone z przekrojów METAL jak M05.23, więc po zmianie kadłuba wystarczy uruchomić ponownie.
# Uruchom: python -I m05_33_przegrody.py -- WE.blend WY.blend   (po m05_32)
import bpy, bmesh, sys, math, json
import numpy as np
from mathutils import Matrix

argv = sys.argv[sys.argv.index("--") + 1:]
WE, WY = argv[0], argv[1]
bpy.ops.wm.open_mainfile(filepath=WE)
ODSUN, GR = 0.03, 0.02

o = bpy.data.objects["METAL"]
me = o.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
me.calc_loop_triangles()
V = np.array([(o.matrix_world @ v.co)[:] for v in me.vertices])
P = V[np.array([t.vertices[:] for t in me.loop_triangles])]


def pol_szer(s, h):
    """Półszerokość wnętrza (do poszycia minus ODSUN) na stacji s i wysokości h."""
    d = P[:, :, 1] + s + 1.3e-5
    sg = np.sign(d)
    m = (sg.min(1) < 0) & (sg.max(1) > 0)
    best = 0.0
    for tri, dd in zip(P[m], d[m]):
        pts = []
        for i, j in ((0, 1), (1, 2), (2, 0)):
            if dd[i] * dd[j] < 0:
                t = dd[i] / (dd[i] - dd[j])
                pts.append((tri[i] + (tri[j] - tri[i]) * t)[[0, 2]])
        if len(pts) != 2:
            continue
        (x0, z0), (x1, z1) = pts
        if (z0 - h) * (z1 - h) > 0 or abs(z1 - z0) < 1e-9:
            continue
        x = abs(x0 + (x1 - x0) * (h - z0) / (z1 - z0))
        if x < 1.3:
            best = max(best, x)
    return max(0.01, best - ODSUN)


def mesh_z_obrysu(nazwa, obrys, s):
    cu = bpy.data.curves.new(nazwa + "_cu", "CURVE")
    cu.dimensions, cu.fill_mode, cu.extrude, cu.resolution_u = "2D", "BOTH", GR / 2, 1
    sp = cu.splines.new("POLY")
    sp.points.add(len(obrys) - 1)
    for p, (x, y) in zip(sp.points, obrys):
        p.co = (x, y, 0, 1)
    sp.use_cyclic_u = True
    tmp = bpy.data.objects.new(nazwa + "_tmp", cu)
    bpy.context.scene.collection.objects.link(tmp)
    mesh = bpy.data.meshes.new_from_object(tmp.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(tmp, do_unlink=True)
    bpy.data.curves.remove(cu)
    bm = bmesh.new(); bm.from_mesh(mesh)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bm.to_mesh(mesh); bm.free()
    mesh.transform(Matrix.Rotation(math.pi / 2, 4, "X"))
    mesh.transform(Matrix.Translation((0, -s, 0)))
    mesh.name = nazwa
    return mesh


def przegroda(nazwa, s, h0, h1, drzwi=None, r=0.10):
    """Pas przegrody od h0 do h1 dopasowany do poszycia; drzwi = (szer, wys) w osi, od podłogi."""
    H = np.arange(h0, h1, 0.04).tolist() + [h1]
    pr = [(pol_szer(s, h), h) for h in H]
    lewa = [(-x, h) for x, h in pr]                    # dół → góra po lewej
    prawa = [(x, h) for x, h in reversed(pr)]          # góra → dół po prawej
    dol = []
    if drzwi:
        w, wys = drzwi
        a, b = w / 2, h0 + wys
        dol.append((a, h0))
        for k in range(7):                             # zaokrąglone górne narożniki otworu
            t = math.radians(90 * k / 6)
            dol.append((a - r + r * math.cos(t), b - r + r * math.sin(t)))
        for k in range(7):
            t = math.radians(90 + 90 * k / 6)
            dol.append((-a + r + r * math.cos(t), b - r + r * math.sin(t)))
        dol.append((-a, h0))
    return mesh_z_obrysu(nazwa, lewa + prawa + dol, s)


M_IG = bpy.data.materials["MAT_INT_InteriorGreen"]
kol = bpy.data.collections["WNETRZE"]
rodzic = bpy.data.objects.get("world")
H_GLOWNY, SUFIT = 1.05, 3.10
DEF = [
    ("BHD_DZWIGAR_SRODEK", 7.10, 2.22, SUFIT, None,
     "tył pokładu lotniczego nad przedziałem toalety (h 2,22–3,10), domyka gródź przedniego dźwigara (B)"),
    ("BHD_FS", 8.015, H_GLOWNY, SUFIT, (0.60, 1.80),
     "ścianka za toaletą przed kojami, drzwi w osi 0,60×1,80 (B miejsce wg s85, C wymiar)"),
    ("BHD_RS", 10.00, H_GLOWNY, SUFIT, (0.60, 1.80),
     "ścianka tylnego dźwigara między kojami, drzwi w osi 0,60×1,80, nadproże do sufitu P3 (B miejsce wg s85, C wymiar)"),
]
nav_e = bpy.data.objects["NAV_WNETRZE"]
nav = json.loads(nav_e["nav"])
nav["grodzie"] = [g for g in nav["grodzie"] if g["nazwa"] not in {d[0] for d in DEF}]
for nazwa, s, h0, h1, drz, opis in DEF:
    if nazwa in bpy.data.objects:
        bpy.data.objects.remove(bpy.data.objects[nazwa], do_unlink=True)
    mesh = przegroda(nazwa, s, h0, h1, drz)
    mesh.materials.append(M_IG)
    for p in mesh.polygons:
        p.use_smooth = False
    ob = bpy.data.objects.new(nazwa, mesh)
    kol.objects.link(ob)
    ob["wnetrze"] = opis
    if rodzic is not None:
        mw = ob.matrix_world.copy(); ob.parent = rodzic; ob.matrix_world = mw
    nav["grodzie"].append({"nazwa": nazwa, "s": s, "h": [h0, h1],
                           "drzwi": [[0.0, drz[0], h0, drz[1]]] if drz else []})
    print(f"{nazwa}: s {s} h {h0}–{h1} drzwi {drz} tr {sum(len(p.vertices) - 2 for p in mesh.polygons)}")
nav_e["nav"] = json.dumps(nav, separators=(",", ":"))
bpy.ops.wm.save_as_mainfile(filepath=WY, compress=True)
