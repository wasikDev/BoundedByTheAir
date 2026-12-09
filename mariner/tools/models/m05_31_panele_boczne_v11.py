"""M05.31 — poprawki zamrożonych paneli bocznych v1.0 (GPT, PANELE_BOCZNE_v02.glb) -> PANELE_BOCZNE_v1.1
(lista „do Blendera”, 2026-12-07):
 8. rama wnęki węższa: skośny kołnierz wokół płyty montażowej (dziś 35 mm na bokach przód/tył i 40 mm góra/dół)
    ściśnięty do 18 mm na całym obwodzie; ta sama wysokość nad obłożeniem, nity ramy przesunięte razem z nią;
 9. teczki khaki (DATA_CASE_L, MAP_CASE_R, korpus i klapa) jak płótno: lico wybrzuszone do 6 mm w środku, boki do 3 mm,
    gładkie normalne (bez cieniowania po trójkątach);
10. lewa płyta (AN rys. 18): mały owalny otwór na tylnej krawędzi płyty na wysokości reflektora (st. 3,795, h 3,13),
    22 × 44 mm, ciemne wnętrze (MAT_INT_Szczelina) i wąski kołnierz w kolorze płyty;
11. całość 25 cm do przodu razem ze stanowiskiem pilotów, obłożenie dociśnięte do węższej tam burty (METAL z .blend).
    Stacje w punktach 8–10 są sprzed przesunięcia.
Pivoty, nazwy, zakresy i materiały bez zmian. Eksport bez TANGENT.
Uruchomienie: blender -b --python m05_31_panele_boczne_v11.py -- PANELE_BOCZNE_v02.glb PANELE_BOCZNE_v1.1.glb PBM3D_M05_30.blend
Układ: s = metry od nosa do tyłu (świat Blendera y = −s), h = nad stępką (z), x w prawo.
"""
import sys
import math
import bpy
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

argv = sys.argv[sys.argv.index("--") + 1:]
WEJ, WYJ = argv[0], argv[1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=WEJ)

S0, S1, H0, H1 = 3.275, 3.825, 2.85, 3.25      # płyta montażowa (obie strony)
W_S, W_H, W_NOWA = 0.035, 0.040, 0.018          # szerokość kołnierza: dziś (boki s, boki h), docelowo

EPS = 0.0015


def poz_klucz(p):
    return (round(p.x / 2e-4), round(p.y / 2e-4), round(p.z / 2e-4))


def popraw_normalne(ob, zmienione_f, kat=35.0):
    """Normalne narożników dla ścian zmienionych: średnia z ścian o tym samym położeniu wierzchołka i podobnym
    kierunku (siatka z GLB to osobne trójkąty, więc zwykłe gładkie cieniowanie nic nie daje)."""
    me = ob.data
    stare = [Vector(cn.vector) for cn in me.corner_normals]
    fn = [p.normal.copy() for p in me.polygons]
    mapa = {}
    for p in me.polygons:
        for li in p.loop_indices:
            mapa.setdefault(poz_klucz(me.vertices[me.loops[li].vertex_index].co), []).append(p.index)
    cosk = math.cos(math.radians(kat))
    nowe = stare[:]
    for fi in zmienione_f:
        p = me.polygons[fi]
        for li in p.loop_indices:
            k = poz_klucz(me.vertices[me.loops[li].vertex_index].co)
            n = Vector()
            for g in set(mapa[k]):
                if fn[g].dot(fn[fi]) >= cosk:
                    n += fn[g] * max(me.polygons[g].area, 1e-9)
            nowe[li] = n.normalized() if n.length > 0 else fn[fi]
    me.normals_split_custom_set(nowe)


W_S_ZEW, W_H_ZEW = 0.035, 0.050                 # brzeg otworu w obłożeniu (góra/dół: 1 cm stopki za ścianką ramy)


def scisnij(d, w, w_zew):
    """Odległość od krawędzi płyty: ścianka ramy 0..w -> 0..W_NOWA, stopka w..w_zew rozciągnięta do niezmienionego
    brzegu w_zew (u góry to zarazem górna krawędź panelu, h 3,30, której nie wolno obniżyć)."""
    if d <= w:
        return d * W_NOWA / w
    return W_NOWA + (d - w) * (w_zew - W_NOWA) / (w_zew - w)


def nowe_sh(s, h):
    ns, nh = s, h
    if H0 - W_H_ZEW - EPS <= h <= H1 + W_H_ZEW + EPS:
        if S0 - W_S_ZEW - EPS <= s < S0:
            ns = S0 - scisnij(S0 - s, W_S, W_S_ZEW)
        elif S1 < s <= S1 + W_S_ZEW + EPS:
            ns = S1 + scisnij(s - S1, W_S, W_S_ZEW)
    if S0 - W_S_ZEW - EPS <= s <= S1 + W_S_ZEW + EPS:
        if H0 - W_H_ZEW - EPS <= h < H0:
            nh = H0 - scisnij(H0 - h, W_H, W_H_ZEW)
        elif H1 < h <= H1 + W_H_ZEW + EPS:
            nh = H1 + scisnij(h - H1, W_H, W_H_ZEW)
    return ns, nh


def wyspy(ob):
    """Wyspy siatki po położeniu wierzchołków (GLB: osobne trójkąty)."""
    me = ob.data
    rodzic = list(range(len(me.vertices)))

    def f(i):
        while rodzic[i] != i:
            rodzic[i] = rodzic[rodzic[i]]
            i = rodzic[i]
        return i
    po_poz = {}
    for v in me.vertices:
        k = poz_klucz(v.co)
        if k in po_poz:
            rodzic[f(v.index)] = f(po_poz[k])
        else:
            po_poz[k] = v.index
    for p in me.polygons:
        a = p.vertices[0]
        for b in p.vertices[1:]:
            rodzic[f(b)] = f(a)
    gr = {}
    for v in me.vertices:
        gr.setdefault(f(v.index), []).append(v.index)
    return list(gr.values())


# ------------------------------------------------------------------------------------------------ 8. rama
for strona in "LR":
    for ob in [bpy.data.objects["SIDE_PANEL_%s_static_MAT_INT_%s" % (strona, m)] for m in ("InteriorGreen", "Sruba")]:
        mw, mi = ob.matrix_world, ob.matrix_world.inverted()
        ruszone = set()
        if ob.name.endswith("MAT_INT_Sruba"):          # nity: całe łby przesuwane o przesunięcie środka
            for w in wyspy(ob):
                c = sum((mw @ ob.data.vertices[i].co for i in w), Vector()) / len(w)
                ns, nh = nowe_sh(-c.y, c.z)
                if (ns, nh) != (-c.y, c.z):
                    d = Vector((0.0, -(ns + c.y), nh - c.z))
                    for i in w:
                        v = ob.data.vertices[i]
                        v.co = mi @ (mw @ v.co + d)
                        ruszone.add(i)
        else:
            for v in ob.data.vertices:
                p = mw @ v.co
                ns, nh = nowe_sh(-p.y, p.z)
                if (ns, nh) != (-p.y, p.z):
                    v.co = mi @ Vector((p.x, -ns, nh))
                    ruszone.add(v.index)
            if ruszone:
                ob.data.update()
                zf = [p.index for p in ob.data.polygons if any(i in ruszone for i in p.vertices)]
                popraw_normalne(ob, zf)
        if ruszone:
            print("rama %s: %-44s przesunięto %d wierzch." % (strona, ob.name, len(ruszone)))

# ------------------------------------------------------------------------------------------------ 9. teczki
TECZKI = {"L": ("SIDE_PANEL_L_static_MAT_INT_PlotnoKhaki", "DATA_CASE_L_lid_moving", -1),
          "R": ("SIDE_PANEL_R_static_MAT_INT_PlotnoKhaki", "MAP_CASE_R_lid_moving", 1)}
for strona, (korpus, klapa, zn) in TECZKI.items():
    kb = bpy.data.objects[korpus]
    ps = [kb.matrix_world @ v.co for v in kb.data.vertices]
    s0, s1 = min(-p.y for p in ps), max(-p.y for p in ps)
    h0, h1 = min(p.z for p in ps), max(p.z for p in ps)
    xw = max(abs(p.x) for p in ps)            # przy burcie
    xc = min(abs(p.x) for p in ps)            # lico teczki
    gl = xw - xc

    def pole(p):
        u = (-p.y - s0) / (s1 - s0)
        t = (p.z - h0) / (h1 - h0)
        if not (-0.05 <= u <= 1.05 and -0.05 <= t <= 1.05):
            return Vector()
        u, t = min(max(u, 0.0), 1.0), min(max(t, 0.0), 1.0)
        w = min(max((xw - abs(p.x)) / gl, 0.0), 1.0)          # 0 przy burcie, 1 na licu
        front = 0.006 * math.sin(math.pi * u) * math.sin(math.pi * t) ** 0.8 * w
        bok = 0.003 * math.sin(math.pi * t) * math.sin(math.pi * w) * (1 if u > 0.5 else -1) * (abs(u - 0.5) * 2) ** 4
        return Vector((-zn * front, -bok, 0.0))
    for nazwa in (korpus, klapa):
        ob = bpy.data.objects[nazwa]
        mw, mi = ob.matrix_world, ob.matrix_world.inverted()
        for v in ob.data.vertices:
            p = mw @ v.co
            v.co = mi @ (p + pole(p))
        kh = [i for i, m in enumerate(ob.data.materials) if m and "PlotnoKhaki" in m.name]
        zf = [p.index for p in ob.data.polygons if p.material_index in kh]
        ob.data.update()
        popraw_normalne(ob, zf, kat=40.0)
        print("teczka %s: %s wybrzuszona (%d ścian płótna)" % (strona, nazwa, len(zf)))

# ------------------------------------------------------------------------------------------------ 10. owal
plyta = bpy.data.objects["SIDE_PANEL_L_static_MAT_INT_PlytaMontazowa"]
dg = bpy.context.evaluated_depsgraph_get()
S_OW, H_OW, A_OW, B_OW = 3.795, 3.13, 0.011, 0.022
hit = bpy.context.scene.ray_cast(dg, Vector((-0.8, -S_OW, H_OW)), Vector((-1, 0, 0)))
assert hit[0] and hit[4] == plyta, "owal: nie trafiono w płytę"
C, n = hit[1], hit[2].normalized()
eh = (Vector((0, 0, 1)) - n * n.z).normalized()
es = n.cross(eh).normalized()
SEG = 24


def elipsa(a, b, off):
    return [C + n * off + es * (a * math.cos(2 * math.pi * i / SEG)) + eh * (b * math.sin(2 * math.pi * i / SEG))
            for i in range(SEG)]


def dopisz(ob, tris, uv_wzor=None):
    """Dopisuje trójkąty (świat) do siatki ob: osobny obiekt z tym samym materiałem i UV, potem złączenie."""
    tris = [t if (t[1] - t[0]).cross(t[2] - t[0]).dot(n) > 0 else (t[0], t[2], t[1]) for t in tris]
    mi = ob.matrix_world.inverted()
    me = bpy.data.meshes.new("dopisek")
    me.from_pydata([mi @ p for t in tris for p in t], [], [(3 * k, 3 * k + 1, 3 * k + 2) for k in range(len(tris))])
    for nazwa in [u.name for u in ob.data.uv_layers]:
        warstwa = me.uv_layers.new(name=nazwa)
        if uv_wzor and nazwa in uv_wzor:
            for d in warstwa.data:
                d.uv = uv_wzor[nazwa]
    me.materials.append(ob.data.materials[0])
    nl = (mi.to_3x3().inverted().transposed() @ n).normalized()
    me.normals_split_custom_set([nl] * len(me.loops))
    tmp = bpy.data.objects.new("dopisek", me)
    bpy.context.scene.collection.objects.link(tmp)
    tmp.matrix_world = ob.matrix_world
    with bpy.context.temp_override(active_object=ob, selected_editable_objects=[ob, tmp], object=ob):
        bpy.ops.object.join()


wew = elipsa(A_OW, B_OW, 0.0012)
zew = elipsa(A_OW + 0.004, B_OW + 0.004, 0.0004)
srodek = C + n * 0.0010
ciemne = [(srodek, wew[i], wew[(i + 1) % SEG]) for i in range(SEG)]
kolnierz = []
for i in range(SEG):
    j = (i + 1) % SEG
    kolnierz += [(zew[i], zew[j], wew[j] + n * 0.0006), (zew[i], wew[j] + n * 0.0006, wew[i] + n * 0.0006)]
dopisz(bpy.data.objects["SIDE_PANEL_L_static_MAT_INT_Szczelina"], ciemne)
pl = plyta.data.polygons[hit[3]]
dopisz(plyta, kolnierz, {u.name: u.data[pl.loop_start].uv.copy() for u in plyta.data.uv_layers})
print("owal: lewa płyta st. %.3f h %.2f, %d × %d mm" % (S_OW, H_OW, A_OW * 2000, B_OW * 2000))

# ------------------------------------------------------------------------------------------------ 11. do przodu
# Stanowisko pilotów 25 cm do przodu (m05_31_zamkniecie_kokpitu.py, DS). Burta jest tam węższa (o 2–6 cm, najwięcej
# u góry), więc obłożenie dociśnięte do niej wierzchołek po wierzchołku, a urządzenia (wyspy do 15 cm, węzły ruchome
# z pivotami) przesunięte w całości o różnicę w swoim środku. Poszycie METAL z .blend kadłuba (trzeci argument).
DS = 0.25
with bpy.data.libraries.load(argv[2], link=False) as (src, dst):
    dst.objects = [n for n in src.objects if n in ("METAL", "world")]
for o in dst.objects:                         # w scenie, żeby policzyć matrix_world z rodzicem "world"
    bpy.context.scene.collection.objects.link(o)
bpy.context.view_layer.update()
metal = next(o for o in dst.objects if o.name.startswith("METAL"))
BVH = BVHTree.FromPolygons([metal.matrix_world @ v.co for v in metal.data.vertices],
                           [p.vertices[:] for p in metal.data.polygons])


def burta(s, h, zn):
    hit = BVH.ray_cast(Vector((0.0, -s, min(max(h, 2.55), 3.30))), Vector((zn, 0, 0)), 3.0)
    return abs(hit[0].x) if hit[0] is not None else None


def zwez(p):
    """Przesunięcie w x punktu już przesuniętego do przodu: o ile burta jest tu węższa niż 25 cm dalej."""
    zn = 1 if p.x > 0 else -1
    a, b = burta(-p.y + DS, p.z, zn), burta(-p.y, p.z, zn)
    if a is None or b is None:                # znaczniki semantyczne poza kokpitem (bez geometrii)
        return Vector()
    return Vector((-zn * (a - b), 0.0, 0.0))


for strona in "LR":
    kor = bpy.data.objects["SIDE_PANEL_" + strona]
    kor.location.y += DS                      # świat Blendera y = −s
bpy.context.view_layer.update()
for strona in "LR":
    kor = bpy.data.objects["SIDE_PANEL_" + strona]
    n_w = n_r = 0
    for ob in list(kor.children):
        if ob.type == "MESH" and "_static_" in ob.name:
            mw, mi = ob.matrix_world, ob.matrix_world.inverted()
            for w in wyspy(ob):
                ps = [mw @ ob.data.vertices[i].co for i in w]
                roz = max((max(p[k] for p in ps) - min(p[k] for p in ps)) for k in range(3))
                if roz > 0.15:
                    for i, p in zip(w, ps):
                        ob.data.vertices[i].co = mi @ (p + zwez(p))
                    n_w += 1
                else:
                    d = zwez(sum(ps, Vector()) / len(ps))
                    for i, p in zip(w, ps):
                        ob.data.vertices[i].co = mi @ (p + d)
            ob.data.update()
        else:                                 # węzeł ruchomy / pivot: w całości, razem z dziećmi
            pts = [ob.matrix_world @ Vector(c) for c in ob.bound_box] if ob.type == "MESH" else \
                [c.matrix_world @ Vector(b) for c in ob.children_recursive if c.type == "MESH" for b in c.bound_box] or \
                [ob.matrix_world.translation]
            d = zwez(sum(pts, Vector()) / len(pts))
            ob.matrix_world = Matrix.Translation(d) @ ob.matrix_world
            n_r += 1
    print("panele %s: %.0f cm do przodu, obłożenie dociśnięte do burty (%d dużych wysp), %d węzłów przesuniętych w całości"
          % (strona, DS * 100, n_w, n_r))
for o in dst.objects:
    bpy.data.objects.remove(o, do_unlink=True)

bpy.ops.export_scene.gltf(filepath=WYJ, export_format="GLB", export_tangents=False, export_extras=True, export_yup=True)
print("zapisano", WYJ)
