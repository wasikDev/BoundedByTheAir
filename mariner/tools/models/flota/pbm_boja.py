# Lekki PBM na boi: bryła z PBM3D_gra.glb bez wnętrza, w jednej siatce, uproszczona. Tekstury bierze gra z assets/samolot (materiały po nazwach),
# drobne materiały idą do jednego „farba” z barwą w wierzchołkach. Układ: dziób w początku, y = 0 pod stępką (jak samolot gracza).
# python3 pbm_boja.py (bpy 5.3) → game/assets/flota/PBM_BOJA.glb
import bpy, os, bmesh
K = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../../game/assets"))
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=K + "/samolot/PBM3D_gra.glb")
TEX = {"MAT_Hull": "Hull", "MAT_Cowl": "Cowl", "MAT_Cowl.001": "Cowl", "MAT_Lower": "Lower", "MAT_Upper": "Upper", "MAT_Prop": "Prop", "MAT_RC5A_Float": "Float",
       "MAT_Usterzenie_Fin": "Fin", "MAT_Usterzenie_Lower": "TailBottom", "MAT_Usterzenie_Top": "TailTop"}
POMIN = {"RC5C_Stencil", "MAT_Canopy_fastener", "MAT_Canopy_seal", "MAT_Canopy_bead", "MAT_Usterzenie_dark", "MAT_Usterzenie_plate", "MAT_Usterzenie_joint", "MAT_Wieza_rubber",
         "MAT_Wieza_lining", "MAT_Wieza_iron", "MAT_Wieza_red", "MAT_Wieza_bronze", "MAT_HATCH_SEAM", "MAT_Canopy_grip", "MAT_INT_Amunicja", "MAT_Pancerz", "MAT_Celownik_szybka", "MAT_Plat_cable"}
# ile trójkątów zostawić (ułamek) według materiału; reszta 0,3
ILE = {"Hull": .16, "Cowl": .20, "Lower": .5, "Upper": .5, "Fin": .22, "TailTop": .22, "TailBottom": .22, "Float": .4, "Prop": .4, "farba": .12, "szklo": .35}
BIERZ = ("STATYKA", "RIG_WING_SKIN", "ZEWN_", "WIEZ_", "PIV_STER", "PIV_LOTKA", "PIV_KLAPA", "PIV_SMIGLO", "SZYBY", "WLAZ_H03")


def barwa(m):
    b = m.node_tree.nodes.get("Principled BSDF"); return tuple(b.inputs["Base Color"].default_value)[:3] if b else (.2, .2, .2)


def nowy(n): return bpy.data.materials.get("M_" + n) or bpy.data.materials.new("M_" + n)


czesci = {}   # nazwa materiału gry → bmesh
bpy.context.view_layer.update()
for o in [o for o in bpy.data.objects if o.type == "MESH" and o.name.startswith(BIERZ)]:
    me = o.data; me.transform(o.matrix_world); uv = me.uv_layers[0].data if me.uv_layers else None
    for p in me.polygons:
        m = me.materials[p.material_index]
        if m.name in POMIN or m.name.startswith(("DETAL_", "RC5D3_")): continue   # okucia i lampy: za drobne z tej odległości
        szk = "GLASS" in m.name or "perspex" in m.name or "windshield" in m.name
        n = TEX.get(m.name) or ("szklo" if szk else "farba")
        kol = barwa(m) if n == "farba" else (1, 1, 1)
        if n not in czesci:
            b = bmesh.new(); czesci[n] = (b, b.loops.layers.uv.new("UVMap"), b.verts.layers.float_color.new("Col"))
        b, lu, lk = czesci[n]; vs = []
        for i in p.vertices:
            v = b.verts.new(me.vertices[i].co); v[lk] = (*kol, 1); vs.append(v)
        f = b.faces.new(vs)
        for l, li in zip(f.loops, p.loop_indices):
            if uv: l[lu].uv = uv[li].uv
ob = []
for n, (b, _, _) in czesci.items():
    bmesh.ops.remove_doubles(b, verts=b.verts, dist=.0008)
    me = bpy.data.meshes.new(n); b.to_mesh(me); me.validate(); przed = len(me.polygons); me.materials.append(nowy(n))
    o = bpy.data.objects.new("cz_" + n, me); bpy.context.collection.objects.link(o); ob.append(o)
    d = o.modifiers.new("d", "DECIMATE"); d.ratio = ILE.get(n, .3); d.use_collapse_triangulate = True
    bpy.context.view_layer.objects.active = o; bpy.ops.object.modifier_apply(modifier="d")
    print(n, przed, "→", len(o.data.polygons))
bpy.ops.object.select_all(action="DESELECT")
for o in ob: o.select_set(True)
bpy.context.view_layer.objects.active = ob[0]; bpy.ops.object.join()
o = ob[0]; o.name = o.data.name = "PBM"; o.data.validate()
bpy.ops.object.shade_smooth_by_angle(angle=.7)
for x in [x for x in bpy.data.objects if x is not o]: bpy.data.objects.remove(x)
os.makedirs(K + "/flota", exist_ok=True)
bpy.ops.export_scene.gltf(filepath=K + "/flota/PBM_BOJA.glb", export_format="GLB", export_image_format="NONE", export_vertex_color="NAME", export_vertex_color_name="Col", export_all_vertex_colors=False, export_animations=False, export_apply=True)
print("razem", len(o.data.polygons), os.path.getsize(K + "/flota/PBM_BOJA.glb") / 1e6, "MB")
