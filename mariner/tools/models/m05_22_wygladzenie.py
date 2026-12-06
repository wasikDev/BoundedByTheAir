# M05.22: wygładzenie pofalowanej bryły.
# 1) długie krawędzie (> PROG) dzielone z wygładzeniem nowych punktów wzdłuż krzywizny (bez ostrych krawędzi i brzegów),
# 2) delikatne wygładzenie Taubina tylko wzdłuż normalnej (bez kurczenia), ostre krawędzie i brzegi otworów stoją,
# 3) czyste normalne: gładkie ściany + ostre krawędzie (> 32° i oznaczone), stare własne normalne usunięte.
import bpy, sys, numpy as np, bmesh, math
a = sys.argv[sys.argv.index('--')+1:]; WEJ, WYJ = a[0], a[1]
PROG = float(a[2]) if len(a) > 2 else 0.15
ITER = int(a[3]) if len(a) > 3 else 60
RIGTRYB = WEJ.endswith('.glb')
if RIGTRYB:
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=WEJ)
    for o in list(bpy.data.objects):
        if o.name.startswith('Icosphere'): bpy.data.objects.remove(o)
else:
    bpy.ops.wm.open_mainfile(filepath=WEJ)
O = bpy.data.objects
CELE = {'RIG_WING_SKIN': 0.01} if RIGTRYB else {'METAL': 0.02, 'NACELLE_L': 0.015, 'NACELLE_R': 0.015, 'FAIRING_nasada_L': 0.015, 'FAIRING_nasada_P': 0.015, 'SKIN_skrzydlo': 0.01}
KAT = math.radians(32)
def ostre_kr(bm, me):
    sh = set()
    if 'sharp_edge' in me.attributes:
        v = np.zeros(len(me.edges), bool); me.attributes['sharp_edge'].data.foreach_get('value', v); sh = set(np.nonzero(v)[0])
    return {e for e in bm.edges if e.index in sh or e.is_boundary or (len(e.link_faces) == 2 and e.calc_face_angle(0) > KAT) or len(e.link_faces) != 2}
raport = []
for nazwa, LIMIT in CELE.items():
    o = O.get(nazwa)
    if o is None: continue
    me = o.data; t0 = len(me.polygons) and sum(len(p.vertices)-2 for p in me.polygons)
    if me.has_custom_normals:
        bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
        bpy.ops.mesh.customdata_custom_splitnormals_clear()
    bm = bmesh.new(); bm.from_mesh(me); bm.edges.ensure_lookup_table()
    ostre = ostre_kr(bm, me)
    for e in ostre: e.smooth = False
    dlugie = [e for e in bm.edges if e.calc_length() > PROG and e not in ostre] if PROG > 0 else []
    if dlugie:
        bmesh.ops.subdivide_edges(bm, edges=dlugie, cuts=1, smooth=0.0, use_grid_fill=False, use_single_edge=False)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    # Taubin wzdłuż normalnej na sklejonych szwach
    bm.verts.ensure_lookup_table(); bm.edges.ensure_lookup_table()
    co = np.array([v.co[:] for v in bm.verts]); n = len(co)
    klucz = {}; rep = np.array([klucz.setdefault(tuple(p), i) for i, p in enumerate(np.round(co, 5))])
    sas = [set() for _ in range(n)]; staly = np.zeros(n, bool); kraw = [set() for _ in range(n)]; naostr = np.zeros(n, bool)
    licz = {}
    for f in bm.faces:
        ids = [rep[v.index] for v in f.verts]
        for k in range(len(ids)):
            e = tuple(sorted((ids[k], ids[(k+1) % len(ids)]))); licz[e] = licz.get(e, 0) + 1
    for e in bm.edges:
        i, j = rep[e.verts[0].index], rep[e.verts[1].index]
        if i == j: continue
        sas[i].add(j); sas[j].add(i)
        if licz.get(tuple(sorted((i, j))), 0) == 1: staly[i] = staly[j] = True      # prawdziwy brzeg (otwór)
        elif not e.smooth: kraw[i].add(j); kraw[j].add(i); naostr[i] = naostr[j] = True
    for i in range(n):
        if naostr[i]:
            sas[i] = kraw[i] if len(kraw[i]) == 2 else set()     # na linii: tylko sąsiedzi na linii; węzeł linii stoi
            if len(kraw[i]) != 2: staly[i] = True
    R = np.unique(rep); idx = {r: k for k, r in enumerate(R)}
    S = [np.array([idx[j] for j in sas[r]], int) for r in R]
    Nn = np.zeros((len(R), 3))
    for f in bm.faces:
        fn = np.array(f.normal[:]) * f.calc_area()
        for v in f.verts: Nn[idx[rep[v.index]]] += fn
    Nn /= np.maximum(np.linalg.norm(Nn, axis=1), 1e-9)[:, None]
    ruch = ~staly[R]; naostrR = naostr[R]; P0 = co[R].copy(); P = P0.copy()
    for it in range(ITER):
        for f in (0.5, -0.53):
            L = np.array([P[s].mean(0) - P[k] if len(s) else np.zeros(3) for k, s in enumerate(S)])
            Lc = L.copy(); L = Nn * (L * Nn).sum(1)[:, None]
            L[naostrR] = Lc[naostrR] * 0.5     # wzdłuż ostrej krawędzi: pełny wektor (linia gładka w przestrzeni)
            P[ruch] += f * L[ruch]
    d = P - P0; dl = np.linalg.norm(d, axis=1)
    d *= (LIMIT * np.tanh(dl / LIMIT) / np.maximum(dl, 1e-12))[:, None]
    P = P0 + d
    for i in range(n): bm.verts[i].co = P[idx[rep[i]]]
    for f in bm.faces: f.smooth = True
    bm.to_mesh(me); bm.free()
    if 'sharp_face' in me.attributes: me.attributes.remove(me.attributes['sharp_face'])
    t1 = sum(len(p.vertices)-2 for p in me.polygons)
    raport.append(f"{nazwa}: trójkąty {t0} -> {t1}, podzielone krawędzie {len(dlugie)}, przesunięcie śr. {np.linalg.norm(d,axis=1)[ruch].mean()*1000:.1f} mm, maks. {np.linalg.norm(d,axis=1).max()*1000:.1f} mm")
if RIGTRYB:
    bpy.ops.export_scene.gltf(filepath=WYJ, export_format='GLB', export_yup=True, export_skins=True, export_texcoords=True, export_normals=True)
else:
    bpy.context.scene.name = 'PBM3D_M05_22'
    bpy.ops.wm.save_as_mainfile(filepath=WYJ, compress=True)
print("\n".join(raport))
