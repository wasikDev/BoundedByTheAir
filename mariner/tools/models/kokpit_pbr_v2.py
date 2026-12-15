# Kokpit pilotów v2.0 z koncepcji GPT „PBM_COCKPIT_PBR_v15_EDGE_TEST” (2026-12-15).
#
# Z całego samolotu v15 bierze tylko tablicę, pulpit, kwadrant i ściany boczne (nazwy węzłów i osie PIV jak
# w grze), ustawia je w tym samym miejscu co PANEL_v1.2 / PANELE_BOCZNE_v1.1 (korzeń z = −0,25 m),
# zamienia ~49 materiałów v15 na kilkanaście rodzin KP_* i wypala w Cycles atlas zużycia
# (R = krawędzie wypukłe, G = okluzja) na drugim kanale UV. Shader gry (shadery/lakier_kokpitu.gdshader)
# robi z tego przetarcia do gołego metalu tylko na krawędziach i brud we wnękach.
#
# Uruchomienie (bpy 5.3):  python kokpit_pbr_v2.py <v15.glb> <katalog_wyjściowy> [rozdzielczość_panelu=4096]
import bpy, sys, os, math, time

ARG = [a for a in sys.argv[1:] if not a.startswith('-')]
WE, WY = ARG[0], ARG[1]
RES_PANEL = int(ARG[2]) if len(ARG) > 2 else 4096
RES_BOK = 2048
os.makedirs(WY, exist_ok=True)

GRUPY = {
    'PANEL_v2.0': (['COCKPIT_PANEL', 'COCKPIT_PEDESTAL', 'QUAD_overhead'], RES_PANEL),
    'PANELE_BOCZNE_v2.0': (['SIDE_PANEL_L', 'SIDE_PANEL_R'], RES_BOK),
}
PRZES_Z_GLTF = -0.25   # jak korzenie PANEL_v1.2 (z glTF −0,25 = y Blendera +0,25)

# ---------------------------------------------------------------- rodziny materiałów
# (kolor liniowy, metallic, roughness, zużycie z atlasu)
RODZINY = {
    'KP_LakierCzarny': ((0.045, 0.047, 0.046), 0.0, 0.62, True),
    'KP_Oprawa':       ((0.030, 0.031, 0.031), 0.0, 0.45, True),
    'KP_LakierZielony': ((0.160, 0.198, 0.066), 0.0, 0.70, True),
    'KP_Bakelit':      ((0.020, 0.017, 0.014), 0.0, 0.38, True),
    'KP_Aluminium':    ((0.62, 0.63, 0.64), 1.0, 0.42, True),
    'KP_Sruby':        ((0.22, 0.22, 0.21), 0.8, 0.45, False),
    'KP_Szczelina':    ((0.010, 0.010, 0.010), 0.0, 0.90, False),
    'KP_Obrys':        ((0.62, 0.59, 0.50), 0.0, 0.85, False),
    'KP_Czerwony':     ((0.50, 0.035, 0.023), 0.0, 0.55, False),
    'KP_Wskazowka':    ((0.88, 0.86, 0.75), 0.0, 0.60, False),
}

def rodzina(n):
    if n is None: return None
    s = n
    if s.startswith('MAT_INT_Obudowa') or 'charcoal enamel' in s or 'pedestal instrument housings' in s \
       or 'pedestal wrinkle' in s or 'panel contact wear' in s or 'console handled enamel' in s \
       or s.startswith('MAT_INT_CzarnyMat') or 'black wrinkle enamel bezel' in s or 'worn edge enamel' in s:
        return 'KP_LakierCzarny'
    if s.startswith('MAT_INST_Oprawa') or 'retaining lip' in s: return 'KP_Oprawa'
    if s.startswith('MAT_INT_Bakelit') or 'moulded bakelite' in s: return 'KP_Bakelit'
    if s.startswith('MAT_INT_Aluminium'): return 'KP_Aluminium'
    if s.startswith('MAT_INT_Sruba') or 'fasteners' in s: return 'KP_Sruby'
    if s.startswith('CP14') or 'olive access panel' in s or 'aged interior enamel' in s: return 'KP_LakierZielony'
    if s.startswith('MAT_INT_Szczelina'): return 'KP_Szczelina'
    if s.startswith('MAT_INT_ObrysKremowy'): return 'KP_Obrys'
    if s == 'MAT_INST_Czerwony.001': return 'KP_Czerwony'
    if s.startswith('MAT_INST_Wskazowka') and s != 'MAT_INST_Wskazowka2' or 'ivory pointer' in s: return 'KP_Wskazowka'
    if 'clear instrument glass' in s: return 'MAT_INST_Szklo'   # gra rozpoznaje szkło po nazwie „Szklo”
    return None   # zostaje (tarcze, tabliczki, LIB, szkło, UV, soczewki, płótno)

t0 = time.time()
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=WE)
sc = bpy.context.scene
# jedna scena: druga („alternatywna”) do usunięcia
for s in list(bpy.data.scenes):
    if s != sc: bpy.data.scenes.remove(s)

def poddrzewo(o, acc):
    acc.append(o)
    for c in o.children: poddrzewo(c, acc)
    return acc

zostaw = {}
for g, (korzenie, _) in GRUPY.items():
    for k in korzenie:
        zostaw[k] = (g, poddrzewo(bpy.data.objects[k], []))
wszystkie = {o.name for _, (_, l) in zostaw.items() for o in l}
for o in list(bpy.data.objects):
    if o.name not in wszystkie: bpy.data.objects.remove(o, do_unlink=True)
for k in zostaw:
    o = bpy.data.objects[k]
    mw = o.matrix_world.copy(); o.parent = None; o.matrix_world = mw
    o.location.y += -PRZES_Z_GLTF
bpy.ops.outliner.orphans_purge(do_recursive=True)
print('obiekty', len(bpy.data.objects), f'{time.time()-t0:.0f}s')

# ---------------------------------------------------------------- materiały
nowe = {}
for nazwa, (kol, met, rou, _) in RODZINY.items():
    m = bpy.data.materials.new(nazwa); m.use_nodes = True
    b = m.node_tree.nodes['Principled BSDF']
    b.inputs['Base Color'].default_value = (*kol, 1); b.inputs['Metallic'].default_value = met
    b.inputs['Roughness'].default_value = rou
    nowe[nazwa] = m
for o in bpy.data.objects:
    if o.type != 'MESH': continue
    if o.data.users > 1: o.data = o.data.copy()
    for sl in o.material_slots:
        r = rodzina(sl.material.name if sl.material else None)
        if r in nowe: sl.material = nowe[r]
        elif r and bpy.data.materials.get(r): sl.material = bpy.data.materials[r]
bpy.ops.outliner.orphans_purge(do_recursive=True)
print('materiały', sorted(m.name for m in bpy.data.materials))

# ---------------------------------------------------------------- UV zużycia + wypalanie
sc.render.engine = 'CYCLES'
sc.cycles.device = 'CPU'; sc.cycles.samples = 16
sc.render.bake.margin = 4
BAKE = {n for n, v in RODZINY.items() if v[3]}

def do_wypalenia(obj):
    return obj.type == 'MESH' and any(sl.material and sl.material.name in BAKE for sl in obj.material_slots)

# węzły emisji do wypalenia: R = krawędź wypukła (Bevel vs normalna płaska), G = AO
def ustaw_emisje(m, obraz):
    nt = m.node_tree; N = nt.nodes; L = nt.links
    out = next(n for n in N if n.type == 'OUTPUT_MATERIAL' and n.is_active_output)
    stary = out.inputs['Surface'].links[0].from_socket if out.inputs['Surface'].links else None
    bev = N.new('ShaderNodeBevel'); bev.inputs['Radius'].default_value = 0.0035; bev.samples = 8
    geo = N.new('ShaderNodeNewGeometry')
    dot = N.new('ShaderNodeVectorMath'); dot.operation = 'DOT_PRODUCT'
    L.new(bev.outputs['Normal'], dot.inputs[0]); L.new(geo.outputs['Normal'], dot.inputs[1])   # normalna cieniowania: walce gładkie nie dają fałszywych krawędzi
    kr = N.new('ShaderNodeMath'); kr.operation = 'SUBTRACT'; kr.inputs[0].default_value = 1.0
    L.new(dot.outputs['Value'], kr.inputs[1])
    mul = N.new('ShaderNodeMath'); mul.operation = 'MULTIPLY'; mul.inputs[1].default_value = 6.0; mul.use_clamp = True
    L.new(kr.outputs[0], mul.inputs[0])
    ao = N.new('ShaderNodeAmbientOcclusion'); ao.inputs['Distance'].default_value = 0.04; ao.samples = 16
    # krawędź tylko tam, gdzie nie ma wnęki (wklęsłe krawędzie też różnią normalną)
    ao2 = N.new('ShaderNodeAmbientOcclusion'); ao2.inputs['Distance'].default_value = 0.006; ao2.samples = 8
    wyp = N.new('ShaderNodeMath'); wyp.operation = 'MULTIPLY'; wyp.use_clamp = True
    L.new(mul.outputs[0], wyp.inputs[0]); L.new(ao2.outputs['AO'], wyp.inputs[1])
    comb = N.new('ShaderNodeCombineColor')
    L.new(wyp.outputs[0], comb.inputs['Red']); L.new(ao.outputs['AO'], comb.inputs['Green'])
    em = N.new('ShaderNodeEmission'); L.new(comb.outputs['Color'], em.inputs['Color'])
    L.new(em.outputs['Emission'], out.inputs['Surface'])
    img = N.new('ShaderNodeTexImage'); img.image = obraz; N.active = img
    return (stary, [bev, geo, dot, kr, mul, ao, ao2, wyp, comb, em, img])

def przywroc(m, stan):
    nt = m.node_tree; stary, nodes = stan
    out = next(n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL' and n.is_active_output)
    for n in nodes: nt.nodes.remove(n)
    if stary: nt.links.new(stary, out.inputs['Surface'])

for g, (korzenie, res) in GRUPY.items():
    obj = [o for k in korzenie for o in poddrzewo(bpy.data.objects[k], []) if do_wypalenia(o)]
    print(g, 'do wypalenia', len(obj), 'obiektów', sum(len(o.data.polygons) for o in obj), 'ścian')
    for o in obj:
        uv = o.data.uv_layers.get('UV_ZUZYCIE') or o.data.uv_layers.new(name='UV_ZUZYCIE')
        o.data.uv_layers.active = uv
    bpy.ops.object.select_all(action='DESELECT')
    for o in obj: o.select_set(True)
    bpy.context.view_layer.objects.active = obj[0]
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=0.0, scale_to_bounds=False)
    bpy.ops.uv.select_all(action='SELECT')
    bpy.ops.uv.average_islands_scale()
    bpy.ops.uv.pack_islands(margin=0.002, rotate=True)
    bpy.ops.object.mode_set(mode='OBJECT')
    print(g, f'UV gotowe {time.time()-t0:.0f}s')
    obraz = bpy.data.images.new(f'{g}_zuzycie', res, res, alpha=False)
    obraz.generated_color = (0, 1, 0, 1)
    mats = {sl.material for o in obj for sl in o.material_slots if sl.material}
    stany = {m: ustaw_emisje(m, obraz) for m in mats}
    bpy.ops.object.bake(type='EMIT', margin=4, use_clear=False)
    for m, s in stany.items(): przywroc(m, s)
    obraz.filepath_raw = os.path.join(WY, f'{g}_zuzycie.png'); obraz.file_format = 'PNG'; obraz.save()
    print(g, f'wypalone {time.time()-t0:.0f}s')
    for o in obj: o.data.uv_layers.active = o.data.uv_layers[0]

# ---------------------------------------------------------------- eksport
for g, (korzenie, _) in GRUPY.items():
    bpy.ops.object.select_all(action='DESELECT')
    for k in korzenie:
        for o in poddrzewo(bpy.data.objects[k], []): o.select_set(True)
    bpy.ops.export_scene.gltf(filepath=os.path.join(WY, f'{g}.glb'), export_format='GLB', use_selection=True,
                              export_extras=True, export_yup=True, export_apply=False,
                              export_image_format='AUTO', export_tangents=False)
    print(g, 'zapisany', f'{time.time()-t0:.0f}s')
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(WY, 'kokpit_v2.blend'))
