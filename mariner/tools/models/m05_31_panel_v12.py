"""M05.31 — poprawki zamrożonego panelu pilotów v1.1 (GPT v1.6) -> PANEL_v1.2 (lista „do Blendera”, 2026-12-07):
 7. PED_18: podwójna oprawa bursztynowej lampki na pulpicie — nowy pierścień LIB_lamp (MAT_INT_Obudowa) stał na starej
    zaokrąglonej podstawie z bakelitu (64 wierzch., do 14 mm od środka soczewki); stara podstawa usunięta;
 K15. kwadrant sufitowy (węzeł QUAD_overhead z dźwigniami i PIV) obniżony o 9 cm: w v1.1 górą 4,22, a osłona kabiny nad
    przodem kwadrantu (st. 3,14) jest na 4,15 — kwadrant wchodził w szybę dachu; nad nim belka QUAD_BEAM z m05_31;
 11. eksport bez atrybutu TANGENT (v1.1 miał 22 MB);
 12. tablica i pulpit (korzenie COCKPIT_PANEL, COCKPIT_PEDESTAL) 25 cm do przodu razem ze stanowiskiem pilotów
    (m05_31_zamkniecie_kokpitu.py, DS); kwadrant sufitowy zostaje na miejscu.
Uruchomienie: blender -b --python m05_31_panel_v12.py -- PANEL_v1.1_z_GPT_v1.6.glb PANEL_v1.2.glb
"""
import sys
import bpy
import bmesh
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
WEJ, WYJ = argv[0], argv[1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=WEJ)

LAMPKA = Vector((0.0, -3.2686, 2.788))     # (przed przesunięciem stanowiska)     # środek soczewki PED_18 (świat Blendera: x, −s, h)
QUAD_DOL = 0.09

# --- 7. stara podstawa lampki
o = bpy.data.objects["COCKPIT_PEDESTAL_static_MAT_INT_Bakelit"]
bm = bmesh.new()
bm.from_mesh(o.data)
mw = o.matrix_world
vs = [v for v in bm.verts if (mw @ v.co - LAMPKA).length < 0.02]
assert len(vs) == 64, "PED_18: oczekiwano 64 wierzchołków starej podstawy, jest %d" % len(vs)
bmesh.ops.delete(bm, geom=vs, context="VERTS")
bm.to_mesh(o.data)
bm.free()
print("PED_18: usunięto starą podstawę lampki (%d wierzch.)" % len(vs))

# --- K15. kwadrant niżej
q = bpy.data.objects["QUAD_overhead"]
assert q.parent is None
q.location.z -= QUAD_DOL
print("QUAD_overhead: obniżony o %.0f cm (z %.3f)" % (QUAD_DOL * 100, q.location.z))

# --- 12. stanowisko do przodu
DS = 0.25
for n in ("COCKPIT_PANEL", "COCKPIT_PEDESTAL"):
    r = bpy.data.objects[n]
    assert r.parent is None
    r.location.y += DS                    # świat Blendera y = −s
print("COCKPIT_PANEL, COCKPIT_PEDESTAL: %.0f cm do przodu" % (DS * 100))

# --- 11. eksport
bpy.ops.export_scene.gltf(filepath=WYJ, export_format="GLB", export_tangents=False, export_extras=True,
                          export_yup=True, export_apply=False)
print("zapisano", WYJ)
