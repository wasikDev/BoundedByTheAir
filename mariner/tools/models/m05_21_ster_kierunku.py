# M05.21: statecznik pionowy + ster kierunku od nowa wg PBM-3C (Nye s84): zawias pionowy w rzucie bocznym na st. 22,03 m,
# ster do wys. 7,88 m (wyżej czapka statecznika), klapka wyważająca 5,41-6,37 m, 0,31 m cięciwy. Obrys i grubość z M05.19.
import bpy, sys, math, numpy as np, bmesh
from mathutils import Vector, Matrix
a = sys.argv[sys.argv.index('--')+1:]; WEJ, WYJ = a[0], a[1]
bpy.ops.wm.open_mainfile(filepath=WEJ)
O = bpy.data.objects
def pts(o): return np.array([tuple(o.matrix_world @ v.co) for v in o.data.vertices])
Y_ZAW, Z_STER_GORA, Z_TRYM = -22.03, 7.88, (5.41, 6.37)
SZCZ = 0.012; TRYM_C = 0.31

def naca(x, t):  # połowa grubości, zamknięta krawędź spływu
    return 5*t*(0.2969*np.sqrt(x) - 0.1260*x - 0.3516*x**2 + 0.2843*x**3 - 0.1036*x**4)

P = np.vstack([pts(O['M024_FIN_FIXED_L']), pts(O['M024_RUDDER_L'])])
c = P.mean(0); _, _, vt = np.linalg.svd(P-c, full_matrices=False); n = vt[2]
if n[0] < 0: n = -n                         # n: na zewnątrz (dla L w prawo -> do środka samolotu? zostaje tylko jako oś grubości)
ey = np.array([0, 1, 0.]); ey -= n*(ey@n); ey /= np.linalg.norm(ey)
ev = np.cross(n, ey); ev = ev if ev[2] > 0 else -ev
U, V, W = (P-c)@ey, (P-c)@ev, (P-c)@n
# obrys co 5 cm wysokości
vs = np.arange(V.min()+0.03, V.max()-0.02, 0.05)
LE, TE, T = [], [], []
for v in vs:
    m = np.abs(V-v) < 0.05
    LE.append(U[m].max()); TE.append(U[m].min()); T.append(W[m].max()-W[m].min())
def gauss(q, sig=3.0):
    q = np.array(q); k = np.arange(-9, 10); w = np.exp(-0.5*(k/sig)**2); w /= w.sum()
    return np.convolve(np.pad(q, 9, mode='reflect', reflect_type='odd'), w, mode='valid')
LE, TE = gauss(LE), gauss(TE)
# grubość: gładka (10% cięciwy u nasady -> 8% u góry), zamiast zaszumionego pomiaru starej siatki
_tc = np.interp(vs, [vs[0], vs[-1]], [0.105, 0.08]); T = _tc * (LE - TE)
def na_swiat(u, v, w): return c + ey*u + ev*v + n*w
uz = (np.array([c[0], Y_ZAW, c[2]]) - c) @ ey      # zawias (oś pionowa w rzucie bocznym)
vz = lambda z: (z - c[2]) / ev[2]
vtop = vz(Z_STER_GORA); vt0, vt1 = vz(Z_TRYM[0]), vz(Z_TRYM[1])
NP = 22
KROK = 0.075
def profil(le, te, t, x0, x1, nos=False):
    """pierścień w (u,w): górna od x0 do x1, dolna z powrotem; x w ułamkach cięciwy od natarcia."""
    ch = le - te; tc = np.clip(t/ch, 0.06, 0.13)
    if nos:   # zaokrąglony nos steru / klapki: półelipsa o długości = połowa grubości
        r = naca(min(x0+0.02, 0.98), tc)*ch
        th = np.linspace(-np.pi/2, np.pi/2, 9)
        xs = np.linspace(x0 + r/ch, x1, NP-4)
        gora = [(le - (x0 + r/ch*(1-np.cos(q)))*ch, r*np.sin(q)) for q in th[4:]] + [(le - x*ch, naca(x, tc)*ch) for x in xs[1:]]
        dol = [(u, -w) for (u, w) in gora[::-1]]
        pkt = dol[:-1] + gora   # od spływu dołem do nosa, potem górą do spływu
        pkt = gora[::-1] + dol[1:]
        return pkt
    b = 0.5*(1-np.cos(np.linspace(0, np.pi, NP)))
    xs = x0 + (x1-x0)*b
    gora = [(le - x*ch, naca(x, tc)*ch) for x in xs]
    dol = [(u, -w) for (u, w) in gora[::-1]][1:]
    if x1 >= 0.999: dol = dol[1:]       # zamknięta krawędź spływu: wspólny punkt
    return gora + dol

def bryla(nazwa, poziomy, mat, zaok_dol=True, zaok_gora=True):
    """poziomy: lista (v, pierścień[(u,w)]) o tej samej liczbie punktów; domyka dno i górę."""
    bm = bmesh.new(); pier = []
    for v, ring in poziomy:
        pier.append([bm.verts.new(na_swiat(u, v, w)) for (u, w) in ring])
    for A, B in zip(pier[:-1], pier[1:]):
        k = len(A)
        for i in range(k):
            j = (i+1) % k
            try: bm.faces.new((A[i], A[j], B[j], B[i]))
            except ValueError: pass
    for ring, odwr in ((pier[0], True), (pier[-1], False)):
        try: bm.faces.new(ring[::-1] if odwr else ring)
        except ValueError: pass
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=1e-5)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(nazwa); bm.to_mesh(me); bm.free()
    for p in me.polygons: p.use_smooth = True
    me.materials.append(mat)
    return me

def ix(v): return int(np.clip(round((v - vs[0]) / 0.05), 0, len(vs)-1))
def dane(v): i = ix(v); return LE[i], TE[i], T[i]
def xzaw(le, te): return (le - uz)/(le - te)

mat = O['M024_FIN_FIXED_L'].data.materials[0]
# --- statecznik: część pod czapką (do zawiasu), czapka (pełna cięciwa)
vdol, vgora = vs[0], vs[-1]
lev = list(np.arange(vdol, vtop, KROK)) + [vtop]
pozF = []
for i, v in enumerate(lev):
    le, te, t = dane(v); xa = min(1.0, xzaw(le, te) - SZCZ/2/(le-te))
    sk = 1.0 if i else 0.6       # zaokrąglenie dolnej krawędzi
    pozF.append((v, profil(le, te, t*sk, 0.0, xa) if xa < 0.999 else profil(le, te, t*sk, 0.0, 0.9999)))
# wyrównaj liczbę punktów (pełny profil ma 2NP-2, ucięty 2NP-1) – ucięte: usuń jeden punkt dolny
def napraw(r, k): return r if len(r) == k else r[:NP] + r[NP+1:] if len(r) > k else r
K = 2*NP-2
pozF = [(v, napraw(r, K)) for v, r in pozF]
levC = [vtop] + list(np.arange(vtop+KROK, vgora-0.03, KROK)) + [vgora]
pozC = [(v, napraw(profil(*dane(v), 0.0, 0.9999), K)) for v in levC]
# zaokrąglona końcówka: cięciwa i grubość maleją do zera wokół środka cięciwy
leG, teG, tG = dane(vgora); sr = (leG + teG)/2; pol = (leG - teG)/2
for dv, k in ((0.03, 0.8), (0.06, 0.55), (0.08, 0.3), (0.09, 0.08)):
    pozC.append((vgora + dv, napraw(profil(sr + pol*k, sr - pol*k, tG*k, 0.0, 0.9999), K)))
me_fin = bryla('FIN_L', pozF, mat); me_cap = bryla('FINCAP_L', pozC, mat)
# --- ster: od miejsca, gdzie spływ jest >= 25 cm za zawiasem, do vtop - szczelina; w strefie klapki ucięty
def ster_poz(v0, v1, x1fun, nazwa):
    lv = list(np.arange(v0, v1, KROK)) + [v1]; out = []
    for v in lv:
        le, te, t = dane(v); xs = xzaw(le, te) + SZCZ/2/(le-te)
        out.append((v, profil(le, te, t, xs, x1fun(le, te), nos=True)))
    k = min(len(r) for _, r in out)
    return bryla(nazwa, [(v, r[:k//2] + r[-(k - k//2):]) if len(r) != k else (v, r) for v, r in out], mat)
vr0 = next(v for v in vs if dane(v)[1] < uz - 0.25)
xt = lambda le, te: 1 - (TRYM_C + SZCZ/2)/(le-te)
rud_parts = [ster_poz(vr0, vt0, lambda le, te: 0.9999, 'R1'), ster_poz(vt0, vt1, xt, 'R2'), ster_poz(vt1, vtop - SZCZ/ev[2], lambda le, te: 0.9999, 'R3')]
def tab_poz():
    lv = list(np.arange(vt0+0.01, vt1-0.01, KROK)) + [vt1-0.01]; out = []
    for v in lv:
        le, te, t = dane(v); out.append((v, profil(le, te, t, 1 - (TRYM_C - SZCZ/2)/(le-te), 0.9999, nos=True)))
    return bryla('TAB', out, mat)
me_tab = tab_poz()

def zlacz(meshes, nazwa):
    bm = bmesh.new()
    for m in meshes: bm.from_mesh(m)
    me = bpy.data.meshes.new(nazwa); bm.to_mesh(me); bm.free(); me.materials.append(mat)
    for m in meshes: bpy.data.meshes.remove(m)
    return me
me_fin = zlacz([me_fin, me_cap], 'FIN_L'); me_rud = zlacz(rud_parts, 'RUD_L')

def lustro(me, nazwa):
    m2 = me.copy(); m2.name = nazwa
    m2.transform(Matrix.Scale(-1, 4, (1, 0, 0))); m2.flip_normals()
    return m2

def podmien(obj_n, me_world, rodzic=None):
    o = O.get(obj_n)
    if o is None:
        o = bpy.data.objects.new(obj_n, me_world); [cl.objects.link(o) for cl in O['M024_RUDDER_L'].users_collection]
    me_world.transform(o.matrix_world.inverted() if rodzic is None else (rodzic.matrix_world).inverted())
    if rodzic is not None: o.parent = rodzic; o.matrix_parent_inverse = Matrix.Identity(4); o.matrix_basis = Matrix.Identity(4)
    old = o.data; o.data = me_world
    if old and old.users == 0: bpy.data.meshes.remove(old)
    return o

siatki = {'L': (me_fin, me_rud, me_tab), 'R': (lustro(me_fin, 'FIN_R'), lustro(me_rud, 'RUD_R'), lustro(me_tab, 'TAB_R'))}
for st, zn in (('L', 1), ('R', -1)):
    f, r, t = siatki[st]
    # zawias: oś ev (pionowa w rzucie bocznym), punkt w płaszczyźnie statecznika na wys. środka steru
    pz = na_swiat(uz, (vr0 + vtop)/2, 0); d = Vector(ev)
    if st == 'R': pz = np.array([-pz[0], pz[1], pz[2]]); d = Vector((-ev[0], ev[1], ev[2]))
    piv = O['PIV_RUDDER_'+st]
    mw = d.to_track_quat('X', 'Y').to_matrix().to_4x4(); mw.translation = Vector(pz)
    piv.matrix_world = mw
    bpy.context.view_layer.update()
    rud = O['M024_RUDDER_'+st]
    fin = O['M024_FIN_FIXED_'+st]
    for obj, me in ((fin, f), (rud, r)):
        me.transform(obj.matrix_world.inverted()); old = obj.data; obj.data = me
        if old.users == 0: bpy.data.meshes.remove(old)
    tabn = 'TAB_RUDDER_'+st
    to = O.get(tabn) or bpy.data.objects.new(tabn, t)
    if to.name not in bpy.context.scene.objects: [cl.objects.link(to) for cl in rud.users_collection]
    to.parent = piv; to.matrix_parent_inverse = Matrix.Identity(4); to.matrix_basis = Matrix.Identity(4)
    bpy.context.view_layer.update()
    t.transform(to.matrix_world.inverted()); to.data = t
    to['czesc_odrywana'] = 1
    # owiewka nasady i końcówka statecznika poziomego: bez części za zawiasem (ster musi się obracać)
    for nn in ('M024_FIN_FILLET_'+st, 'M024_H_TIP_'+st):
        o = O[nn]; bm = bmesh.new(); bm.from_mesh(o.data); bm.transform(o.matrix_world)
        r_ = bmesh.ops.bisect_plane(bm, geom=bm.verts[:]+bm.edges[:]+bm.faces[:], dist=1e-5, plane_co=(0, Y_ZAW + SZCZ, 0), plane_no=(0, 1, 0), clear_inner=True)
        bmesh.ops.holes_fill(bm, edges=[e for e in r_['geom_cut'] if isinstance(e, bmesh.types.BMEdge)], sides=0)
        bm.transform(o.matrix_world.inverted()); bm.to_mesh(o.data); bm.free()

# UV na nowych częściach
bpy.ops.object.select_all(action='DESELECT')
for nn in ('M024_FIN_FIXED_L','M024_FIN_FIXED_R','M024_RUDDER_L','M024_RUDDER_R','TAB_RUDDER_L','TAB_RUDDER_R'):
    o = O[nn]; o.select_set(True); bpy.context.view_layer.objects.active = o
    o.data.uv_layers.new(name='UVMap')
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.01); bpy.ops.object.mode_set(mode='OBJECT')
bpy.context.scene.name = 'PBM3D_M05_21'
bpy.ops.wm.save_as_mainfile(filepath=WYJ, compress=True)
for nn in ('M024_FIN_FIXED_L','M024_RUDDER_L','TAB_RUDDER_L','M024_FIN_FILLET_L','M024_H_TIP_L'):
    o = O[nn]; Pp = pts(o); print(nn, 'tr', sum(len(p.vertices)-2 for p in o.data.polygons), 'y', Pp[:,1].min().round(3), Pp[:,1].max().round(3), 'z', Pp[:,2].min().round(3), Pp[:,2].max().round(3))
print('zawias', [round(v,3) for v in O['PIV_RUDDER_L'].matrix_world.translation], 'os', [round(v,3) for v in (O['PIV_RUDDER_L'].matrix_world.to_3x3() @ Vector((1,0,0)))])
