# M05.23 — puste przedziały kadłuba PBM-3D: grodzie z otworami, podłogi, schodki, pomost.
# Wszystko to osobne obiekty (kolekcja WNETRZE), liczone z przekrojów METAL modelu,
# więc przetrwają późniejszą wymianę siatki kadłuba (wystarczy uruchomić skrypt ponownie).
#
# Uruchom: python -I m05_23_wnetrze.py -- WEJSCIE.blend WYJSCIE.blend
# Źródła stacji: Z1 v2 (mariner/docs) przeliczony na kadłub M05 bez wstawek
# (s < 6,40 bez zmian; 6,82–15,32 −0,42; dalej −0,84) i arkusze kokpitu K-0…K-9.
# Układ: s = metry od czubka dziobu do tyłu (świat y = −s), h = metry nad kilem (świat z).
import bpy, bmesh, sys, math, json
import numpy as np
from mathutils import Matrix, Vector

argv = sys.argv[sys.argv.index("--") + 1:]
WE, WY = argv[0], argv[1]
bpy.ops.wm.open_mainfile(filepath=WE)

ODSUN = 0.03     # odsunięcie od poszycia (grubość wręgi/poszycia)
GR_GRODZ = 0.02  # grubość grodzi
GR_PODL = 0.03   # grubość podłogi

# --- przekroje METAL ----------------------------------------------------------------
o = bpy.data.objects["METAL"]
dg = bpy.context.evaluated_depsgraph_get()
me = o.evaluated_get(dg).to_mesh()
me.calc_loop_triangles()
V = np.array([(o.matrix_world @ v.co)[:] for v in me.vertices])
T = np.array([t.vertices[:] for t in me.loop_triangles])
P = V[T]


def odcinki(s):
    d = P[:, :, 1] + s + 1.3e-5      # przesunięcie: nowa siatka kadłuba ma wiersze wierzchołków dokładnie na okrągłych stacjach
    sg = np.sign(d)
    m = (sg.min(1) < 0) & (sg.max(1) > 0)
    out = []
    for tri, dd in zip(P[m], d[m]):
        pts = []
        for i, j in ((0, 1), (1, 2), (2, 0)):
            if dd[i] * dd[j] < 0:
                t = dd[i] / (dd[i] - dd[j])
                pts.append((tri[i] + (tri[j] - tri[i]) * t)[[0, 2]])
        if len(pts) == 2:
            out.append(pts)
    return np.array(out)


_cache = {}


def przekroj(s):
    """Zwraca (h, pol_szer) dla stacji s; luki (okna, włazy) uzupełnione interpolacją."""
    k = round(s, 3)
    if k in _cache:
        return _cache[k]
    S = odcinki(s)
    hs = np.arange(0.0, 5.6, 0.02)
    hw = np.full(len(hs), np.nan)
    a, b = S[:, 0], S[:, 1]
    for i, h in enumerate(hs):
        m = (a[:, 1] - h) * (b[:, 1] - h) <= 0
        if not m.any():
            continue
        aa, bb = a[m], b[m]
        dz = bb[:, 1] - aa[:, 1]
        ok = np.abs(dz) > 1e-9
        t = np.where(ok, (h - aa[:, 1]) / np.where(ok, dz, 1), 0.5)
        x = np.abs(aa[:, 0] + (bb[:, 0] - aa[:, 0]) * t)
        x = x[x < 1.3]
        if len(x):
            hw[i] = x.max()
    c = np.abs(S[:, :, 0]).min(1) < 0.12
    zb = S[c][:, :, 1].min()
    wn = np.abs(S[:, :, 0]).max(1) < 1.3
    zt = S[wn][:, :, 1].max()   # najwyższy punkt poszycia (w kabinie dach jest otwarty: osłona)
    v = ~np.isnan(hw)
    lo, hi = hs[v].min(), hs[v].max()
    w = (hs >= lo) & (hs <= hi)
    hw[w] = np.interp(hs[w], hs[v], hw[v])
    _cache[k] = (hs, hw, max(zb, lo), min(zt, hi + 0.05) if zt > hi else zt)
    return _cache[k]


def pol_szer(s, h):
    hs, hw, zb, zt = przekroj(s)
    if h < zb or h > zt:
        return 0.0
    v = np.interp(h, hs, np.nan_to_num(hw, nan=0.0))
    return max(0.0, v - ODSUN)


def kil(s):
    return przekroj(s)[2]


# --- materiały ----------------------------------------------------------------------
def mat(nazwa, hexkol, rough=0.7, metal=0.0):
    m = bpy.data.materials.get(nazwa) or bpy.data.materials.new(nazwa)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    c = tuple(int(hexkol[i:i + 2], 16) / 255 for i in (1, 3, 5))
    c = tuple(x ** 2.2 for x in c)
    bsdf.inputs["Base Color"].default_value = (*c, 1)
    bsdf.inputs["Roughness"].default_value = rough
    bsdf.inputs["Metallic"].default_value = metal
    m.diffuse_color = (*c, 1)
    return m


M_IG = mat("MAT_INT_InteriorGreen", "#6f7a4a")         # ANA 611, ściany P1–P3 (B)
M_ZC = mat("MAT_INT_ChromianCynku", "#c9b94a")          # dno, gródź 5 pod podestem (C)
M_SKL = mat("MAT_INT_Sklejka", "#8a6c43", 0.6)          # podest i pokłady (B/C)
M_AL = mat("MAT_INT_Aluminium", "#a7a9a6", 0.45, 0.8)   # pomost P5, okucia (C)

kol = bpy.data.collections.get("WNETRZE")
if kol is None:
    kol = bpy.data.collections.new("WNETRZE")
    bpy.context.scene.collection.children.link(kol)
for ob in list(kol.objects):
    bpy.data.objects.remove(ob, do_unlink=True)
rodzic = bpy.data.objects.get("world")


def dodaj(nazwa, mesh, material, opis):
    ob = bpy.data.objects.new(nazwa, mesh)
    kol.objects.link(ob)
    mesh.materials.clear()
    mesh.materials.append(material)
    for p in mesh.polygons:
        p.use_smooth = False
    ob["wnetrze"] = opis
    if rodzic is not None:
        mw = ob.matrix_world.copy()
        ob.parent = rodzic
        ob.matrix_world = mw
    return ob


def krzywa_na_siatke(nazwa, petle, grubosc):
    """petle: lista list punktów 2D; pierwsza = obrys, kolejne = otwory. Zwraca mesh."""
    cu = bpy.data.curves.new(nazwa + "_cu", "CURVE")
    cu.dimensions = "2D"
    cu.fill_mode = "BOTH"
    cu.extrude = grubosc / 2
    cu.resolution_u = 1
    for petla in petle:
        sp = cu.splines.new("POLY")
        sp.points.add(len(petla) - 1)
        for p, (x, y) in zip(sp.points, petla):
            p.co = (x, y, 0, 1)
        sp.use_cyclic_u = True
    tmp = bpy.data.objects.new(nazwa + "_tmp", cu)
    bpy.context.scene.collection.objects.link(tmp)
    dg = bpy.context.evaluated_depsgraph_get()
    mesh = bpy.data.meshes.new_from_object(tmp.evaluated_get(dg))
    bpy.data.objects.remove(tmp, do_unlink=True)
    bpy.data.curves.remove(cu)
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bm.to_mesh(mesh)
    bm.free()
    mesh.name = nazwa
    return mesh


def prostokat(x0, x1, y0, y1):
    return [(x0, y0), (x1, y0), (x1, y1), (x0, y1)]


def drzwi(xc, szer, h0, wys, r=0.12):
    """Otwór z zaokrąglonymi narożnikami (jak drzwi wodoszczelne)."""
    pts = []
    x0, x1, y0, y1 = xc - szer / 2, xc + szer / 2, h0, h0 + wys
    for cx, cy, a0 in ((x1 - r, y0 + r, -90), (x1 - r, y1 - r, 0), (x0 + r, y1 - r, 90), (x0 + r, y0 + r, 180)):
        for k in range(6):
            a = math.radians(a0 + 90 * k / 5)
            pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return pts


# dane do chodzenia w grze (zapisywane w pustym obiekcie NAV_WNETRZE, narzędzie przenosi je do geometrii)
NAV = {"podlogi": [], "grodzie": [], "otwory_podlog": []}

# --- grodzie ------------------------------------------------------------------------
def grodz(nazwa, s, h_max, drzwi_par, material, opis):
    otwory = [drzwi(*d) for d in drzwi_par]
    hs, hw, zb, zt = przekroj(s)
    gora = min(h_max, zt - ODSUN)
    dol = zb + ODSUN
    H = np.arange(dol, gora, 0.04).tolist() + [gora]
    prawa = [(pol_szer(s, h), h) for h in H]
    prawa = [(max(x, 0.01), h) for x, h in prawa]
    obrys = [(-x, h) for x, h in prawa] + [(x, h) for x, h in reversed(prawa)]
    if gora >= zt - ODSUN - 1e-6:   # pełna wysokość: domknij przy dachu w osi
        obrys = obrys[:len(prawa)] + [(0.0, gora)] + obrys[len(prawa):]
    mesh = krzywa_na_siatke(nazwa, [obrys] + otwory, GR_GRODZ)
    mesh.transform(Matrix.Rotation(math.pi / 2, 4, "X"))   # lokalne Y → świat Z
    mesh.transform(Matrix.Translation((0, -s, 0)))
    NAV["grodzie"].append({"nazwa": nazwa, "s": s, "h": [round(dol, 3), round(gora, 3)],
                           "drzwi": [[round(v, 3) for v in d] for d in drzwi_par]})
    return dodaj(nazwa, mesh, material, opis)


# Stacje (Z1 v2 → M05: s<6,40 bez zmian, za W1 −0,42, za W2 −0,84)
S_W5, S_W11, S_DZW, S_W24, S_W33 = 2.85, 5.65, 7.10, 12.03, 16.16
H_PODEST, H_LOTN, H_KUCH, H_GLOWNY, H_P1 = 2.55, 2.25, 0.75, 1.05, 0.90

grodz("BHD_5", S_W5, H_PODEST,
      [(0.0, 0.55, 0.95, 1.30)], M_ZC,
      "gródź wodoszczelna wr. 5 pod podestem pilotów; drzwi kuchnia→dziób 0,55×1,30 (A istnienie, C wymiar)")
grodz("BHD_11", S_W11, H_LOTN - GR_PODL,
      [(-0.40, 0.55, 0.80, 1.35)], M_IG,
      "gródź wodoszczelna wr. 11 pod pokładem lotniczym; drzwi po lewej 0,55×1,35 (A istnienie, C wymiar)")
grodz("BHD_DZWIGAR", S_DZW, H_LOTN - GR_PODL,
      [(-0.40, 0.60, 0.80, 1.35)], M_IG,
      "ścianka pod przednim dźwigarem, koniec pokładu lotniczego; przejście z dołu do przejścia 132 (B)")
def grodz_gorna(nazwa, s, h_min, material, opis):
    hs, hw, zb, zt = przekroj(s)
    gora = zt - ODSUN
    H = np.arange(h_min, gora, 0.04).tolist() + [gora]
    prawa = [(max(pol_szer(s, h), 0.01), h) for h in H]
    obrys = [(-x, h) for x, h in prawa] + [(0.0, gora)] + [(x, h) for x, h in reversed(prawa)]
    mesh = krzywa_na_siatke(nazwa, [obrys], GR_GRODZ)
    mesh.transform(Matrix.Rotation(math.pi / 2, 4, "X"))
    mesh.transform(Matrix.Translation((0, -s, 0)))
    return dodaj(nazwa, mesh, material, opis)


grodz_gorna("BHD_DZWIGAR_GORA", S_DZW, 3.10, M_IG,
            "ściana przedniego dźwigara nad sufitem P3 (h 3,10 – dach); z pokładu lotniczego zostaje przejście 0,85 m nad pokładem głównym (B/C)")
grodz("BHD_24", S_W24, 9.0,
      [(-0.25, 0.55, H_GLOWNY + 0.05, 1.40)], M_IG,
      "gródź wodoszczelna wr. 24, drzwi na lewo od osi (x −0,25) 0,55×1,40 — między kojami (A istnienie, C wymiar)")
grodz("BHD_33", S_W33, 9.0,
      [(0.0, 0.55, H_GLOWNY + 0.05, 0.90)], M_IG,
      "gródź wodoszczelna wr. 33, drzwi do tunelu ogonowego 0,55×0,90 (A istnienie, C wymiar)")


# --- podłogi ------------------------------------------------------------------------
def podloga(nazwa, s0, s1, h, otwory, material, opis, krok=0.05):
    S = np.arange(s0, s1, krok).tolist() + [s1]
    xs = [pol_szer(s, h) for s in S]
    pr = [(x, -s) for x, s in zip(xs, S) if x > 0.02]
    obrys = [(x, y) for x, y in pr] + [(-x, y) for x, y in reversed(pr)]
    otw = [[(x, -s) for x, s in o] for o in otwory]
    mesh = krzywa_na_siatke(nazwa, [obrys] + otw, GR_PODL)
    mesh.transform(Matrix.Translation((0, 0, h - GR_PODL / 2)))
    if nazwa.startswith("FLOOR_"):
        NAV["podlogi"].append({"nazwa": nazwa, "s": [round(s0, 3), round(s1, 3)], "h": h})
        for o in otwory:
            xs_, ss_ = [p[0] for p in o], [p[1] for p in o]
            NAV["otwory_podlog"].append({"podloga": nazwa, "x": [min(xs_), max(xs_)], "s": [min(ss_), max(ss_)]})
    return dodaj(nazwa, mesh, material, opis)


# schodki 53: z kuchni (0,75) na pokład lotniczy (2,25), prawa strona, wejście od przodu
SCH_X0, SCH_X1, SCH_S0, SCH_S1 = 0.18, 0.72, 5.72, 6.32   # stroma drabinka: mechanik siedzi tuż za nią (st. 6,55)
podloga("FLOOR_P1_dziob", 0.95, S_W5 - 0.01, H_P1, [], M_SKL,
        "dno dziobu P1 h 0,90 — stanowisko bombardiera (B)")
podloga("FLOOR_kuchnia", S_W5 + 0.01, S_DZW - 0.01, H_KUCH, [], M_SKL,
        "kuchnia i przejście pod pokładem lotniczym h 0,75 (C: wysokość do weryfikacji)")
podloga("FLOOR_podest", S_W5, 4.20, H_PODEST, [], M_SKL,
        "podest pilotów h 2,55, z 2,85–4,20 (K01, B)")
podloga("FLOOR_lotniczy", 4.20, S_DZW, H_LOTN,
        [prostokat(SCH_X0, SCH_X1, SCH_S0, SCH_S1)], M_SKL,
        "pokład lotniczy h 2,25: radio, nawigator, radar, mechanik; otwór schodków 53 (A istnienie, B wysokość)")
podloga("FLOOR_glowny", S_DZW + 0.01, S_W33 - 0.01, H_GLOWNY, [], M_SKL,
        "pokład główny P3–P4 h 1,05 (koje, wieżyczka grzbietowa, stanowiska burtowe) (B)")

# sufit P3 pod centropłatem: owiewki nasady skrzydła wchodzą do środka kadłuba (z ≥ 3,16), więc nad kojami
# jest płaski sufit h 3,10 (miejsce na APU 74 i tratwy 48, A [AN]); 2,05 m nad pokładem głównym
H_SUFIT = 3.10
podloga("CEIL_P3", S_DZW + 0.01, S_W24 - 0.01, H_SUFIT, [], M_IG,
        "sufit P3 pod centropłatem h 3,10; nad nim APU i tratwy (B)")

# stopień podest → pokład lotniczy (K02)
bm = bmesh.new()
w = pol_szer(4.20, H_LOTN) - 0.02
bmesh.ops.create_cube(bm, size=1.0)
bmesh.ops.scale(bm, vec=(2 * w, 0.03, H_PODEST - H_LOTN), verts=bm.verts)
bmesh.ops.translate(bm, vec=(0, -4.20 + 0.015, (H_PODEST + H_LOTN) / 2), verts=bm.verts)
mm = bpy.data.meshes.new("STEP_podest")
bm.to_mesh(mm)
bm.free()
dodaj("STEP_podest", mm, M_SKL, "czoło stopnia podest→pokład lotniczy, 30 cm (K02, B)")

# schodki 53
bm = bmesh.new()
n = 5
dh = (H_LOTN - H_KUCH) / n
dl = (SCH_S1 - SCH_S0) / n
for i in range(n):
    r = bmesh.ops.create_cube(bm, size=1.0)
    vs = r["verts"]
    bmesh.ops.scale(bm, vec=(SCH_X1 - SCH_X0 - 0.04, dl, 0.04), verts=vs)
    hst = H_KUCH + dh * (i + 1) - 0.02
    bmesh.ops.translate(bm, vec=((SCH_X0 + SCH_X1) / 2, -(SCH_S0 + dl * (i + 0.5)), hst), verts=vs)
for xs in (SCH_X0 + 0.01, SCH_X1 - 0.01):  # policzki
    r = bmesh.ops.create_cube(bm, size=1.0)
    vs = r["verts"]
    dlug = math.hypot(SCH_S1 - SCH_S0, H_LOTN - H_KUCH)
    bmesh.ops.scale(bm, vec=(0.02, dlug, 0.12), verts=vs)
    kat = math.atan2(H_LOTN - H_KUCH, SCH_S1 - SCH_S0)
    bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=Matrix.Rotation(-kat, 3, "X"), verts=vs)
    bmesh.ops.translate(bm, vec=(xs, -(SCH_S0 + SCH_S1) / 2, (H_KUCH + H_LOTN) / 2 - 0.04), verts=vs)
NAV["podlogi"].append({"nazwa": "LADDER_53", "s": [SCH_S0, SCH_S1], "h": H_KUCH, "x": [SCH_X0, SCH_X1],
                       "profil": [[SCH_S0, H_LOTN], [SCH_S1, H_KUCH]]})   # wznosi się do dziobu; bryłę rysuje zejscie.py, tę poniżej gra ukrywa
mm = bpy.data.meshes.new("LADDER_53")
bm.to_mesh(mm)
bm.free()
dodaj("LADDER_53", mm, M_SKL, "schodki 53 kuchnia → pokład lotniczy, prawa strona (A istnienie [AN], C kształt)")

# pomost 76 w tunelu ogonowym: deska 0,50 m 0,25 nad dnem, od wr. 33 do wieżyczki ogonowej
S_KON = 22.9
S = np.arange(S_W33 + 0.02, S_KON, 0.25).tolist() + [S_KON]
bm = bmesh.new()
prev = None
prof = []
for s in S:
    h = max(kil(s) + 0.25, H_GLOWNY if s < S_W33 + 0.4 else 0)
    prof.append([round(s, 3), round(h, 3)])
    w = min(0.25, pol_szer(s, h) - 0.02)
    a = bm.verts.new((-w, -s, h))
    b = bm.verts.new((w, -s, h))
    if prev:
        bm.faces.new((prev[0], prev[1], b, a))
    prev = (a, b)
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
for f in bm.faces:
    if f.normal.z < 0:
        f.normal_flip()
r = bmesh.ops.extrude_face_region(bm, geom=bm.faces[:])
bmesh.ops.translate(bm, vec=(0, 0, -0.03), verts=[v for v in r["geom"] if isinstance(v, bmesh.types.BMVert)])
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
NAV["podlogi"].append({"nazwa": "FLOOR_pomost_76", "s": [prof[0][0], prof[-1][0]], "h": prof[0][1], "profil": prof})
mm = bpy.data.meshes.new("FLOOR_pomost_76")
bm.to_mesh(mm)
bm.free()
dodaj("FLOOR_pomost_76", mm, M_AL, "pomost 76 w tunelu P5, 0,25 nad dnem, czołganie od s≈21 (B)")

# objętości przedziałów (dla wody w kadłubie): puste obiekty z wymiarami
for nazwa, s0, s1 in (("CMP_P1", 0.0, S_W5), ("CMP_P2", S_W5, S_W11), ("CMP_P3", S_W11, S_W24),
                      ("CMP_P4", S_W24, S_W33), ("CMP_P5", S_W33, 24.2)):
    e = bpy.data.objects.new(nazwa, None)
    kol.objects.link(e)
    e.empty_display_type = "CUBE"
    e.location = (0, -(s0 + s1) / 2, 2.2)
    e.scale = (1.2, (s1 - s0) / 2, 2.2)
    e["s_od"], e["s_do"] = s0, s1
    if rodzic is not None:
        mw = e.matrix_world.copy()
        e.parent = rodzic
        e.matrix_world = mw

# półszerokość wnętrza (wewnętrzna strona poszycia) na siatce s × h, do ścian przy chodzeniu
NS = np.round(np.arange(0.4, 24.0, 0.2), 2)
NH = np.round(np.arange(0.2, 4.4, 0.2), 2)
NAV["polszer"] = {"s": NS.tolist(), "h": NH.tolist(),
                  "w": [[round(pol_szer(float(s_), float(h_)), 3) for h_ in NH] for s_ in NS]}
e = bpy.data.objects.new("NAV_WNETRZE", None)
kol.objects.link(e)
e["nav"] = json.dumps(NAV, separators=(",", ":"))

for ob in kol.objects:
    if ob.type == "MESH":
        print(f"{ob.name:18s} {len(ob.data.polygons):5d} ścian")
bpy.ops.wm.save_as_mainfile(filepath=WY)
print("zapisano", WY)
