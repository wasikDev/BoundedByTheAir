"""M05.27: nowa, czysta siatka kadłuba (METAL) z przekrojów starej bryły.

Uruchomienie: blender -b --python m05_27_kadlub.py -- wej.blend wyj.blend
              (albo python -I z modułem bpy)

Co robi:
 1. Kopia METAL z zalepionymi otworami → przekroje co 3–10 cm (gęściej przy dziobie, redanach i końcu ogona).
 2. Każda połówka przekroju spróbkowana równo po łuku: 12 odcinków stępka→obła, 36 obła→grzbiet;
    linie wzdłuż kadłuba wygładzone (kp.wygladz_kadlub: regresja kwadratowa 30 cm, przy wnęce wieżyczki,
    redanie tylnym i końcu ogona tylko łagodnie, przez redan główny wcale).
 3. Siatka z czworokątów (odbicie lustrzane), dziób i koniec ogona domknięte pierścieniami rzutowanymi na starą bryłę.
 4. Otwory (kabina, okna, włazy) wycięte bryłami z łat starych otworów odsuniętych wzdłuż normalnych.
 5. Ostre krawędzie: obła, stępka, redany (kąt > 30°). UV: u = łuk przekroju, v = s.
Obiekt METAL dostaje nową siatkę (te same materiały), reszta pliku bez zmian.
"""
import sys
import os
import math
import bpy
import bmesh
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import kadlub_przekroje as kp  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
WEJ, WYJ = argv[0], argv[1]
NB, NS = 12, 36
ODSUW = 0.06            # połowa grubości bryły wycinającej otwór
KULA_S, KULA_H, KULA_R = 0.577, 2.864, 0.565   # wnęka wieżyczki dziobowej (o 1,5 cm większa od kuli wieżyczki: czasza nie nachodzi na kulę)
# otwory pod wieżyczki (od M05.28): strzelec siedzi w kopule, więc poszycie pod nią musi być otwarte
#   (s, h od, h do, promień): dno wnęki kuli dziobowej (wejście od dołu), pierścień grzbietowy, pierścień ogonowy
OTWORY_WIEZ = [(0.577, 1.95, 2.45, 0.27), (14.36, 3.70, 4.60, 0.56), (23.665, 4.80, 5.20, 0.45)]

bpy.ops.wm.open_mainfile(filepath=WEJ)
metal = bpy.data.objects["METAL"]
mw = metal.matrix_world.copy()

# ---------------------------------------------------------------- 1. stara bryła, otwory
stara = bmesh.new()
stara.from_mesh(metal.data)
stara.transform(mw)
stara.verts.ensure_lookup_table()
ostre = [[e.verts[0].index, e.verts[1].index] for e in stara.edges if not e.smooth and not e.is_boundary]
brzeg = [e for e in stara.edges if e.is_boundary]

# pętle otworów (do wycinania) — przed zalepieniem
petle_otworow = []
zostalo = set(brzeg)
while zostalo:
    e0 = zostalo.pop()
    petla = [e0.verts[0], e0.verts[1]]
    while True:
        v = petla[-1]
        nast = [e for e in v.link_edges if e in zostalo]
        if not nast:
            break
        e = nast[0]
        zostalo.discard(e)
        w = e.other_vert(v)
        if w == petla[0]:
            break
        petla.append(w)
    petle_otworow.append([(v.index, v.co.copy(), v.normal.copy()) for v in petla])
print("otworów:", len(petle_otworow))

pelna = stara.copy()
lata = bmesh.ops.holes_fill(pelna, edges=[e for e in pelna.edges if e.is_boundary], sides=0)["faces"]
for f in lata:
    f.material_index = 77          # łaty otworów (po triangulacji trójkąty dziedziczą numer)
bmesh.ops.triangulate(pelna, faces=pelna.faces[:], quad_method="BEAUTY", ngon_method="BEAUTY")
pelna.verts.index_update()
V = np.array([v.co[:] for v in pelna.verts])
F = np.array([[v.index for v in f.verts] for f in pelna.faces])
bvh_pelna = BVHTree.FromBMesh(pelna)
trojkaty_lat = [[v.index for v in f.verts] for f in pelna.faces if f.material_index == 77]
bvh_stara = BVHTree.FromBMesh(stara)

# ---------------------------------------------------------------- 2. przekroje i pierścienie
br = kp.Bryla(V, F, ostre)
S = kp.stacje_domyslne()
R, jest_obla = kp.pierscienie(br, S, NB, NS)
R = kp.dziob_z_wzorca(S, R)
R0 = R.copy()
R = kp.wygladz_kadlub(S, R, jest_obla, NB, NS)
D = np.linalg.norm(R - R0, axis=2)
print("wygładzenie: śr %.1f mm, maks %.1f mm" % (D.mean() * 1000, D.max() * 1000))
N = NB + NS

# ---------------------------------------------------------------- 3. siatka
bm = bmesh.new()
uv = bm.loops.layers.uv.new("UVMap")
rzedy = []          # wierzchołki pierścieni: 2N na pierścień (prawa 0..N, lewa N-1..1)
luk = []            # długość łuku dla UV (prawa +, lewa −)
for i, st in enumerate(S):
    P = R[i]
    L = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]
    rz, lu = [], []
    for k in range(N + 1):
        rz.append(bm.verts.new((P[k, 0], -st, P[k, 1])))
        lu.append(L[k])
    for k in range(N - 1, 0, -1):
        rz.append(bm.verts.new((-P[k, 0], -st, P[k, 1])))
        lu.append(2 * L[-1] - L[k])
    rzedy.append(rz)
    luk.append(lu)
M = 2 * N
ROZPIETOSC_UV = 12.0      # m łuku na jednostkę u


def uv_wezel(i, k):
    return (luk[i][k] / ROZPIETOSC_UV, 1.0 - S[i] / 25.0)


for i in range(len(S) - 1):
    a, b = rzedy[i], rzedy[i + 1]
    for k in range(M):
        k1 = (k + 1) % M
        f = bm.faces.new((a[k], a[k1], b[k1], b[k]))
        for lp, (ii, kk) in zip(f.loops, ((i, k), (i, k1), (i + 1, k1), (i + 1, k))):
            u, v = uv_wezel(ii, kk)
            if kk == 0 and k1 == 0 and k == M - 1:
                u = 2 * luk[ii][N] / ROZPIETOSC_UV
            lp[uv].uv = (u, v)


def czapa(rzad, kier, nazwa, K=5):
    """Domknięcie końca: K pierścieni zbiegających do środka, rzutowanych wzdłuż osi na starą bryłę."""
    P0 = np.array([v.co[:] for v in rzad])
    c = P0.mean(0)
    poprz = rzad
    for k in range(1, K + 1):
        t = k / (K + 0.0)
        nowe = []
        for p in P0 if k < K else [c]:
            q = Vector(c + (np.array(p) - c) * (1 - t))
            if kier > 0:
                # dziób: kopułka eliptyczna do s = 0 (promień cos, wysunięcie sin) — bez szpica w środku
                q = Vector(c + (np.array(p) - c) * math.cos(t * math.pi / 2))
                q.y += -float(c[1]) * math.sin(t * math.pi / 2)
            else:
                start = q - Vector((0, kier * 0.05, 0))
                hit = bvh_pelna.ray_cast(start, Vector((0, kier, 0)), 0.4)
                if hit[0] is not None:
                    q = hit[0]
            nowe.append(bm.verts.new(q))
            if k == K:
                break
        if k < K:
            for j in range(len(poprz)):
                j1 = (j + 1) % len(poprz)
                f = (poprz[j], poprz[j1], nowe[j1], nowe[j])
                bm.faces.new(f if kier > 0 else f[::-1])
        else:
            for j in range(len(poprz)):
                j1 = (j + 1) % len(poprz)
                f = (poprz[j], poprz[j1], nowe[0])
                bm.faces.new(f if kier > 0 else f[::-1])
        poprz = nowe
    print("czapa", nazwa, "ok")


# kierunek: przód kadłuba to +y (mniejsze s); pierwsza czapa idzie do +y, ostatnia do −y
czapa(rzedy[0], +1, "dziób", K=12)
czapa(rzedy[-1], -1, "ogon")
bm.normal_update()
bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
nm = [e for e in bm.edges if not e.is_manifold]
print("siatka przed otworami: %d ścian, krawędzie nie-rozmaitościowe: %d" % (len(bm.faces), len(nm)))
for e in nm[:10]:
    print("   ", [tuple(round(c, 3) for c in v.co) for v in e.verts], len(e.link_faces))

# ostre: obła (indeks NB i M−NB) tam, gdzie jest, oraz krawędzie o kącie > 30°
idx = {}
for i, rz in enumerate(rzedy):
    for k, v in enumerate(rz):
        idx[v] = (i, k)
for e in bm.edges:
    e.smooth = True
    a, b = e.verts
    if a in idx and b in idx:
        (ia, ka), (ib, kb) = idx[a], idx[b]
        if ka == kb and ka in (NB, M - NB) and jest_obla[ia] and jest_obla[ib]:
            e.smooth = False
            continue
    if len(e.link_faces) == 2 and e.calc_face_angle(0) > math.radians(30) and min(-v.co.y for v in e.verts) > 2.4:   # dziób z wzorca: bez załamań
        e.smooth = False

# ---------------------------------------------------------------- 4. otwory
wyc = bmesh.new()
# bryła wycinająca = łata otworu (te same trójkąty, z których liczyliśmy przekroje) odsunięta ±ODSUW wzdłuż normalnych
for petla in petle_otworow:
    ids = [i for i, _, _ in petla]
    pts = [p for _, p, _ in petla]
    c = sum(pts, Vector()) / len(pts)
    nn = Vector()
    for j in range(len(pts)):
        a, b = pts[j], pts[(j + 1) % len(pts)]
        nn += Vector(((a.y - b.y) * (a.z + b.z), (a.z - b.z) * (a.x + b.x), (a.x - b.x) * (a.y + b.y)))
    nn.normalize()
    if nn.dot(c - Vector((0, c.y, 2.3))) < 0:
        nn = -nn
    zew, wew = {}, {}
    for i, p, n in petla:
        nv = n.normalized() if n.length > 0.1 else nn
        if nv.dot(c - Vector((0, c.y, 2.3))) < 0 and n.length > 0.1:
            nv = -nv
        od = ODSUW if c.y < -0.8 else 0.20          # dziób przebudowany z wzorca (do 12 cm pełniejszy): grubszy wycinak
        zew[i] = wyc.verts.new(p + nv * od)
        wew[i] = wyc.verts.new(p - nv * ODSUW)
    for j in range(len(ids)):
        a, b = ids[j], ids[(j + 1) % len(ids)]
        wyc.faces.new((zew[a], zew[b], wew[b], wew[a]))
    zb = set(ids)
    for tri in trojkaty_lat:
        if tri[0] in zb:
            a, b, c3 = tri
            try:
                wyc.faces.new((zew[a], zew[b], zew[c3]))
                wyc.faces.new((wew[c3], wew[b], wew[a]))
            except ValueError:
                pass
bmesh.ops.recalc_face_normals(wyc, faces=wyc.faces[:])
for s_o, h0, h1, r_o in OTWORY_WIEZ:
    vs = bmesh.ops.create_cone(wyc, cap_ends=True, segments=40, radius1=r_o, radius2=r_o, depth=h1 - h0)["verts"]
    bmesh.ops.translate(wyc, vec=(0, -s_o, (h0 + h1) / 2), verts=vs)
kula = bmesh.new()
bmesh.ops.create_uvsphere(kula, u_segments=160, v_segments=80, radius=KULA_R)   # gęsta: brzeg wnęki bez zębów
bmesh.ops.translate(kula, verts=kula.verts[:], vec=(0, -KULA_S, KULA_H))

nowa = bpy.data.meshes.new("METAL_M05_27")
bm.to_mesh(nowa)
bm.free()
ob_n = bpy.data.objects.new("METAL_nowy_tmp", nowa)
bpy.context.scene.collection.objects.link(ob_n)
me_w = bpy.data.meshes.new("WYC")
wyc.to_mesh(me_w)
wyc.free()
mat_w = bpy.data.materials.new("WYC_tmp")
me_w.materials.append(mat_w)
nowa.materials.append(bpy.data.materials.new("METAL_tmp"))
nowa.materials.append(mat_w)
for p in me_w.polygons:
    p.material_index = 0
ob_w = bpy.data.objects.new("WYC_tmp", me_w)
bpy.context.scene.collection.objects.link(ob_w)
me_k = bpy.data.meshes.new("KULA")
kula.to_mesh(me_k)
kula.free()
mat_k = bpy.data.materials.new("KULA_tmp")
me_k.materials.append(mat_k)
nowa.materials.append(mat_k)
ob_k = bpy.data.objects.new("KULA_tmp", me_k)
bpy.context.scene.collection.objects.link(ob_k)
kol_w = bpy.data.collections.new("WYCINAKI")
kol_w.objects.link(ob_w)
kol_w.objects.link(ob_k)
mod = ob_n.modifiers.new("otwory", "BOOLEAN")
mod.operation = "DIFFERENCE"
mod.solver = "EXACT"
mod.use_hole_tolerant = True
mod.use_self = True
mod.material_mode = "TRANSFER"
mod.operand_type = "COLLECTION"
mod.collection = kol_w
bpy.context.view_layer.objects.active = ob_n
dg = bpy.context.evaluated_depsgraph_get()
ev = ob_n.evaluated_get(dg)
wynik = bmesh.new()
wynik.from_mesh(ev.to_mesh())
ev.to_mesh_clear()
# usuń ścianki z bryły wycinającej (mają materiał nr 1)
do_usun = [f for f in wynik.faces if f.material_index == 1]
bmesh.ops.delete(wynik, geom=do_usun, context="FACES")
print("otwory: usunięto ścianek bryły wycinającej", len(do_usun))
# drzazgi po przecięciu prawie stycznych powierzchni (półka pod wnęką dziobową): scal bliskie wierzchołki, usuń zdegenerowane
bmesh.ops.remove_doubles(wynik, verts=wynik.verts[:], dist=0.003)
bmesh.ops.dissolve_degenerate(wynik, edges=wynik.edges[:], dist=0.003)

# dziób pod wnęką wieżyczki: wygładzenie Taubina (bez skurczu) w obszarze s < 2,6 poniżej wargi wnęki;
# stoją: brzegi otworów, ostre krawędzie (obła, stępka), czasza wnęki i pas przejścia na granicy obszaru
def wygladz_dziob(bm, s_do=2.6, h_od=1.0, h_do=2.60, it=10):
    C = Vector((0, -KULA_S, KULA_H))
    stoi = set()
    for e in bm.edges:
        if e.is_boundary:
            stoi.update(v.index for v in e.verts)
        elif not e.smooth and min(v.co.z for v in e.verts) < h_od + 0.3:   # obła i stępka poniżej obszaru stoją
            stoi.update(v.index for v in e.verts)
    bm.verts.ensure_lookup_table()
    ruch = []
    for v in bm.verts:
        sv, hv = -v.co.y, v.co.z
        if v.index in stoi or sv > s_do or hv < h_od or hv > h_do:
            continue
        if abs((v.co - C).length - KULA_R) < 0.015:
            continue
        # waga: pełna w środku obszaru, wygasa 25 cm przy granicach (bez schodka)
        w = min(1.0, (s_do - sv) / 0.25, (hv - h_od) / 0.25, (h_do - hv) / 0.10)
        ruch.append((v, max(0.0, w)))
    for k in range(it):
        for lam in (0.5, -0.53):
            nowe = []
            for v, w in ruch:
                sas = [e.other_vert(v).co for e in v.link_edges]
                if not sas:
                    nowe.append(v.co.copy()); continue
                sr = sum(sas, Vector()) / len(sas)
                nowe.append(v.co + (sr - v.co) * lam * w)
            for (v, w), q in zip(ruch, nowe):
                v.co = q
    zb = {v for v, w in ruch}
    for e in bm.edges:                       # w wygładzonym obszarze bez ostrych załamań (cieniowanie gładkie)
        if not e.is_boundary and e.verts[0] in zb and e.verts[1] in zb:
            e.smooth = True
    print("dziób: wygładzono wierzchołków", len(ruch))
wygladz_dziob(wynik)


def wygladz_brzeg_wneki(bm, it=25):
    """Brzeg wnęki wieżyczki dziobowej (linia przecięcia kuli z poszyciem) bez ząbków: wierzchołki brzegu
    przesuwane ku średniej sąsiadów na brzegu i rzutowane z powrotem na kulę; poszycie obok dociągane lekko."""
    C = Vector((0, -KULA_S, KULA_H))
    def d(v):
        return (v.co - C).length - KULA_R
    na_kuli = {v for v in bm.verts if abs(d(v)) < 0.002}
    brzeg = [v for v in na_kuli if any(d(e.other_vert(v)) > 0.004 for e in v.link_edges)
             and any(e.other_vert(v) in na_kuli or d(e.other_vert(v)) < -0.004 for e in v.link_edges)]
    zb = set(brzeg)
    sas = {v: [e.other_vert(v) for e in v.link_edges if e.other_vert(v) in zb] for v in brzeg}
    for _ in range(it):
        nowe = {}
        for v in brzeg:
            if len(sas[v]) < 2:
                continue
            sr = sum((u.co for u in sas[v]), Vector()) / len(sas[v])
            q = v.co + (sr - v.co) * 0.5
            nowe[v] = C + (q - C).normalized() * KULA_R
        for v, q in nowe.items():
            v.co = q
    # pas poszycia przy brzegu: dwa kroki Laplace'a (bez wierzchołków kuli)
    pas = {e.other_vert(v) for v in brzeg for e in v.link_edges if d(e.other_vert(v)) > 0.004}
    pas |= {e.other_vert(v) for v in list(pas) for e in v.link_edges if d(e.other_vert(v)) > 0.004}
    for _ in range(3):
        for v in pas:
            if v.is_boundary:
                continue
            n = [e.other_vert(v).co for e in v.link_edges]
            v.co = v.co + (sum(n, Vector()) / len(n) - v.co) * 0.4
    print("brzeg wnęki: wierzchołków %d, pas %d" % (len(brzeg), len(pas)))
wygladz_brzeg_wneki(wynik)
for f in wynik.faces:
    f.material_index = 0
bpy.data.objects.remove(ob_w)
bpy.data.meshes.remove(me_w)
bpy.data.objects.remove(ob_k)
bpy.data.meshes.remove(me_k)
bpy.data.collections.remove(kol_w)
bpy.data.objects.remove(ob_n)

# ostre krawędzie po wycięciu: brzegi otworów zostają, reszta jak wyżej (atrybut sharp_edge przechodzi przez boolean)
wynik.transform(mw.inverted())
stare = metal.data
me = bpy.data.meshes.new("METAL")
wynik.to_mesh(me)
wynik.free()
for m in stare.materials:
    me.materials.append(m)
if "UV_Production" not in me.uv_layers and len(me.uv_layers):
    me.uv_layers.new(name="UV_Production")
me.shade_smooth()
# kolor malowania (atrybut wierzchołków PBM3C_Paint: góra Sea Blue, spód biały) przeniesiony ze starej bryły
warstwa = stara.verts.layers.float_color.get("PBM3C_Paint")
if warstwa is not None:
    from mathutils.geometry import barycentric_transform
    stara.faces.ensure_lookup_table()
    atr = me.color_attributes.new("PBM3C_Paint", "FLOAT_COLOR", "POINT")
    for v in me.vertices:
        p = mw @ v.co
        loc, nrm, fi, dist = bvh_stara.find_nearest(p)
        f = stara.faces[fi]
        vs = f.verts[:3] if len(f.verts) == 3 else min(
            ([f.verts[0], f.verts[i], f.verts[i + 1]] for i in range(1, len(f.verts) - 1)),
            key=lambda t3: (sum((x.co for x in t3), Vector()) / 3 - loc).length)
        w = barycentric_transform(loc, vs[0].co, vs[1].co, vs[2].co, Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1)))
        w = [max(0.0, c) for c in w]
        sw = sum(w) or 1.0
        kol = [sum(w[j] * vs[j][warstwa][c] for j in range(3)) / sw for c in range(4)]
        atr.data[v.index].color = kol
    # czysta linia podziału farby (góra Sea Blue / spód jasny) zamiast plam przeniesionych ze starej siatki:
    # wysokość linii na stacji s dopasowana do starego malowania na burtach, wygładzona wzdłuż kadłuba
    NIEB = np.array([0.12, 0.18, 0.24, 1.0]); JASNY = np.array([0.46, 0.47, 0.45, 1.0])
    P = np.array([(mw @ v.co)[:] for v in me.vertices]); Ss, Hh = -P[:, 1], P[:, 2]
    jas = np.array([d.color[0] for d in atr.data]) > 0.29
    me.calc_normals_split() if hasattr(me, "calc_normals_split") else None
    Nx = np.array([abs(v.normal.x) for v in me.vertices])
    biny = np.arange(0.0, 24.4, 0.25); linia = np.full(len(biny), np.nan)
    for i, b in enumerate(biny):
        m = (Ss >= b) & (Ss < b + 0.25) & (Nx > 0.5)
        if m.sum() < 8:
            continue
        hs = np.sort(np.unique(np.round(Hh[m], 3)))
        bl = [((Hh[m] < t) & ~jas[m]).sum() + ((Hh[m] >= t) & jas[m]).sum() for t in hs]
        linia[i] = hs[int(np.argmin(bl))]
    ok = ~np.isnan(linia)
    lw = np.empty(len(biny))
    for i, b in enumerate(biny):
        w = np.exp(-0.5 * ((biny[ok] - b) / 0.8) ** 2)
        lw[i] = np.sum(w * linia[ok]) / np.sum(w)
    L = np.interp(Ss, biny + 0.125, lw)
    t = np.clip((Hh - L) / 0.20 + 0.5, 0, 1)   # miękki przejściowy pas ~20 cm jak natrysk; t = t * t * (3 - 2 * t)
    for i, d in enumerate(atr.data):
        d.color = tuple(JASNY * (1 - t[i]) + NIEB * t[i])
    print("farba: linia podziału h %.2f…%.2f" % (lw.min(), lw.max()))
    me.color_attributes.active_color = atr
    me.color_attributes.render_color_index = 0
metal.data = me

# części na dziobie dosunięte do nowego poszycia (dziób z wzorca jest pełniejszy niż stary)
bvh_nowa = BVHTree.FromPolygons([mw @ v.co for v in me.vertices], [p.vertices[:] for p in me.polygons])
def na_poszycie(ob, kier, luz):
    """Przesuwa obiekt wzdłuż kier (świat), aż jego punkt najbliższy poszyciu leży luz od niego (od wewnątrz)."""
    mo = ob.matrix_world
    best = None
    for v in ob.data.vertices:
        p = mo @ v.co
        hit = bvh_nowa.ray_cast(p - kier * 0.5, kier, 1.0)
        if hit[0] is not None:
            d = (hit[0] - p).dot(kier)
            best = d if best is None or d < best else best
    if best is not None and abs(best - luz) > 0.002:
        ob.matrix_world.translation += kier * (best - luz)
        print("dziób: przesunięto %s o %.0f mm" % (ob.name, (best - luz) * 1000))
def oblep(ob, luz=0.003):
    """Okno bombardiera oklejone na nowym poszyciu: każdy wierzchołek rzutowany wzdłuż osi na poszycie,
    grubość szyby zachowana (głębokość względem czoła), czoło luz przed poszyciem."""
    mo = ob.matrix_world; mi = mo.inverted()
    P = [mo @ v.co for v in ob.data.vertices]
    ymax = max(p.y for p in P)
    n = 0
    for v, p in zip(ob.data.vertices, P):
        hit = bvh_nowa.ray_cast(Vector((p.x, p.y - 0.6, p.z)), Vector((0, 1, 0)), 1.2)
        if hit[0] is None:
            continue
        q = Vector((p.x, hit[0].y + luz - (ymax - p.y), p.z))
        v.co = mi @ q
        n += 1
    print("dziób: %s oklejone na poszyciu (%d/%d wierzchołków)" % (ob.name, n, len(P)))


def przytnij_do_poszycia(ob, luz=0.004):
    """Usuwa ściany obiektu, które wystają na zewnątrz nowego poszycia (stara wykładzina gniazda wieżyczki miała poszarpany brzeg)."""
    bmo = bmesh.new(); bmo.from_mesh(ob.data)
    mo = ob.matrix_world
    zle = []
    for f in bmo.faces:
        c = mo @ f.calc_center_median()
        loc, nrm, fi, dist = bvh_nowa.find_nearest(c)
        r = (c - Vector((0, -KULA_S, KULA_H))).length
        przy_czaszy = r > 0.50 and c.z > 2.75          # poszarpany górny brzeg wykładziny tuż przy czaszy wnęki
        if przy_czaszy or (loc is not None and (c - loc).dot(nrm) > luz and r > KULA_R - 0.01):
            zle.append(f)
    bmesh.ops.delete(bmo, geom=zle, context="FACES")
    bmo.to_mesh(ob.data); bmo.free()
    print("dziób: %s przycięty do poszycia, usunięto ścian %d" % (ob.name, len(zle)))


if "GLASS_BOMBARDIER_WINDOW" in bpy.data.objects:
    oblep(bpy.data.objects["GLASS_BOMBARDIER_WINDOW"])
if "SEAT_TURRET_BOW" in bpy.data.objects:
    przytnij_do_poszycia(bpy.data.objects["SEAT_TURRET_BOW"])

bpy.data.meshes.remove(stare)
nt = sum(len(p.vertices) - 2 for p in me.polygons)
print("METAL: %d ścian, %d trójkątów, %d wierzchołków" % (len(me.polygons), nt, len(me.vertices)))

# odchyłka od starej bryły
od = []
for v in me.vertices:
    loc, nrm, fi, dist = bvh_pelna.find_nearest(mw @ v.co)
    od.append(dist)
od = np.array(od)
print("odchyłka od starej bryły: śr %.1f mm, p99 %.1f mm, maks %.1f mm" % (od.mean() * 1000, np.percentile(od, 99) * 1000, od.max() * 1000))
metal["m05_27"] = "nowa siatka z przekrojów (czworokąty), NB=%d NS=%d" % (NB, NS)
bpy.ops.wm.save_as_mainfile(filepath=WYJ, compress=True)
