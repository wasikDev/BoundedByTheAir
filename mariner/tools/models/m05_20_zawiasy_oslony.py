# M05.20: osie zawiasów (PIV_ z osią X wzdłuż zawiasu), osłony silników na 6 paneli, porządki
import bpy, sys, math, numpy as np
from mathutils import Vector, Matrix
a = sys.argv[sys.argv.index('--')+1:]; WEJ, WYJ_BLEND = a[0], a[1]
bpy.ops.wm.open_mainfile(filepath=WEJ)
sc = bpy.context.scene; O = bpy.data.objects
world = O['world']
def pts(o): return np.array([tuple(o.matrix_world @ v.co) for v in o.data.vertices])

def zawias(o, os_span, n=14, zakres=(0.0, 1.0)):
    P = pts(o); s = P[:, os_span]; lo0, hi0 = s.min(), s.max(); lo, hi = lo0+(hi0-lo0)*zakres[0], lo0+(hi0-lo0)*zakres[1]
    kraw = []
    for i in range(n):
        t0 = lo + (hi-lo)*(i+0.15)/n; t1 = lo + (hi-lo)*(i+0.85)/n
        m = (s >= t0) & (s <= t1)
        if m.sum() < 4: continue
        Q = P[m]; ymax = Q[:, 1].max(); b = Q[Q[:, 1] > ymax-0.03]
        kraw.append([b[:, 0].mean(), ymax, b[:, 2].mean()] if os_span != 2 else [b[:, 0].mean(), ymax, b[:, 2].mean()])
    K = np.array(kraw)
    for _ in range(3):
        c = K.mean(0); _, _, vt = np.linalg.svd(K-c); d = vt[0]
        r = np.linalg.norm((K-c) - np.outer((K-c)@d, d), axis=1)
        if r.max() < 0.03 or len(K) < 5: break
        K = K[r < max(0.03, np.median(r)*2)]
    if d[os_span] < 0: d = -d
    # punkt zawiasu: rzut środka obiektu na prostą
    return Vector(c), Vector(d).normalized(), np.abs((K-c) - np.outer((K-c)@d, d)).max()

def ustaw_piv(nazwa, o, c, d, pion=False):
    e = O.get(nazwa)
    if e is None:
        e = O.new(nazwa, None); e.empty_display_type = 'ARROWS'; e.empty_display_size = 0.4
        for col in o.users_collection: col.objects.link(e)
    stara = e.matrix_world.copy() if nazwa in O else None
    q = d.to_track_quat('X', 'Y' if pion else 'Z')
    mw = q.to_matrix().to_4x4(); mw.translation = c
    e.parent = world; e.matrix_world = mw
    mwo = o.matrix_world.copy(); o.parent = e; o.matrix_world = mwo
    return e


raport = []
for czesc, piv, span, pion in [("M024_ELEVATOR_L","PIV_ELEVATOR_L",0,False),("M024_ELEVATOR_R","PIV_ELEVATOR_R",0,False),
                               ("M024_RUDDER_L","PIV_RUDDER_L",2,True),("M024_RUDDER_R","PIV_RUDDER_R",2,True),
                               ("AILERON_L","PIV_AILERON_L",0,False),("AILERON_R","PIV_AILERON_R",0,False),
                               ("FLAP_L","PIV_FLAP_L",0,False),("FLAP_R","PIV_FLAP_R",0,False)]:
    o = O[czesc]; c, d, odch = zawias(o, span, 16, (0.05, 0.6) if pion else (0.0, 1.0))
    stary = O.get(piv)
    if stary is not None:
        ox = stary.matrix_world.to_3x3() @ Vector((1,0,0))
        if ox[span] < 0: ox = -ox
        raport.append(f"{piv}: oś modelu {tuple(round(v,3) for v in ox)} vs krawędź {tuple(round(v,3) for v in d)}; punkt {tuple(round(v,3) for v in stary.matrix_world.translation)} vs {tuple(round(v,3) for v in c)}")
        # zostaw położenie autora (jego zawias), popraw tylko kierunek osi na dodatni
        c = stary.matrix_world.translation.copy() + d * ((c - stary.matrix_world.translation).dot(d))
    e = ustaw_piv(piv, o, c, d, pion)
    raport.append(f"{piv}: punkt {tuple(round(v,3) for v in c)}, oś {tuple(round(v,3) for v in d)}, odchyłka krawędzi {odch:.3f} m")

# osłony silników: 6 paneli wokół osi śmigła (szwy co 60°, pierwszy na górze)
for st in ('L','R'):
    cowl = O['COWL_'+st]; piv = O['PIV_PROP_'+st]; osC = piv.matrix_world.translation
    for k in range(6):
        cp = cowl.copy(); cp.data = cowl.data.copy(); cp.name = f'COWL_{st}_P{k+1}'
        for col in cowl.users_collection: col.objects.link(cp)
        import bmesh
        bm = bmesh.new(); bm.from_mesh(cp.data); bm.transform(cp.matrix_world)
        a0 = math.radians(60*k); a1 = math.radians(60*(k+1))
        for ang, keep_pos in ((a0, True), (a1, False)):
            r = Vector((math.sin(ang), 0, math.cos(ang))); nrm = Vector((0,1,0)).cross(r)
            bmesh.ops.bisect_plane(bm, geom=bm.verts[:]+bm.edges[:]+bm.faces[:], dist=1e-5, plane_co=osC, plane_no=nrm,
                                   clear_inner=keep_pos, clear_outer=not keep_pos)
        bm.transform(cp.matrix_world.inverted()); bm.to_mesh(cp.data); bm.free()
        cp['czesc_odrywana'] = 1
    bpy.data.objects.remove(cowl, do_unlink=True)
    raport.append(f"COWL_{st}: 6 paneli " + ", ".join(f"{sum(len(p.vertices)-2 for p in O[f'COWL_{st}_P{k+1}'].data.polygons)}" for k in range(6)) + " tr.")

for n in ('M024_ELEVATOR_L','M024_ELEVATOR_R','M024_RUDDER_L','M024_RUDDER_R','AILERON_L','AILERON_R','FLAP_L','FLAP_R'):
    O[n]['czesc_odrywana'] = 1
sc.name = 'PBM3D_M05_20'
bpy.ops.wm.save_as_mainfile(filepath=WYJ_BLEND, compress=True)
print("\n".join(raport))
