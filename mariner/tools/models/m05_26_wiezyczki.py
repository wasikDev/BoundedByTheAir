# M05.26 — stanowiska strzelców w wieżyczkach w ogólnych bryłach: siedziska, podnóżki, platforma wieżyczki grzbietowej,
# punkty SEAT_turret_bow/dorsal/tail (oko w kopule). Mechanizmy i km wieżyczek będą modelowane osobno.
# Położenia z modelu (PIV_TURRET_*, TURRET_* — szkło kopuł) i z Z1 v2 (A: s85 postacie strzelców; wymiary brył C).
#
# Uruchom: python -I m05_26_wiezyczki.py -- WEJSCIE_M05_25.blend WYJSCIE.blend
import bpy, bmesh, sys, math, json
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
bpy.ops.wm.open_mainfile(filepath=argv[0])
WY = argv[1]

kol = bpy.data.collections["WNETRZE"]
for ob in list(kol.objects):
    if ob.get("wiezyczki"):
        bpy.data.objects.remove(ob, do_unlink=True)
rodzic = bpy.data.objects.get("world")
M_IG = bpy.data.materials["MAT_INT_InteriorGreen"]
M_KHAKI = bpy.data.materials["MAT_INT_Khaki"]
M_AL = bpy.data.materials["MAT_INT_Aluminium"]
PRZ = []


def W(x, s, h):
    return Vector((x, -s, h))


def skrzynka(bm, x0, x1, s0, s1, h0, h1, mi=0, p=False):
    r = bmesh.ops.create_cube(bm, size=1.0)
    vs = r["verts"]
    bmesh.ops.scale(bm, vec=(x1 - x0, s1 - s0, h1 - h0), verts=vs)
    bmesh.ops.translate(bm, vec=((x0 + x1) / 2, -(s0 + s1) / 2, (h0 + h1) / 2), verts=vs)
    for f in {f for v in vs for f in v.link_faces}:
        f.material_index = mi
    if p:
        PRZ.append([round(v, 3) for v in (x0, x1, s0, s1, h0, h1)])


def rura(bm, a, b, r, seg=8, mi=0):
    a, b = Vector(a), Vector(b)
    d = b - a
    vs = bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r, radius2=r, depth=d.length)["verts"]
    bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=Vector((0, 0, 1)).rotation_difference(d.normalized()).to_matrix(), verts=vs)
    bmesh.ops.translate(bm, vec=(a + b) / 2, verts=vs)
    for f in {f for v in vs for f in v.link_faces}:
        f.material_index = mi


def dodaj(nazwa, bm, mats, opis):
    me = bpy.data.meshes.new(nazwa)
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(nazwa, me)
    kol.objects.link(ob)
    for m in mats:
        me.materials.append(m)
    ob["wnetrze"] = opis
    ob["wiezyczki"] = 1
    if rodzic is not None:
        mw = ob.matrix_world.copy()
        ob.parent = rodzic
        ob.matrix_world = mw


def punkt(nazwa, x, s, h, kier):
    e = bpy.data.objects.new(nazwa, None)
    kol.objects.link(e)
    e.empty_display_type = "SINGLE_ARROW"
    e.location = W(x, s, h)
    e.rotation_euler = (0, 0, -math.radians(kier))
    e["wiezyczki"] = 1
    e["kier"] = kier


def os_wiezyczki(nazwa):
    p = bpy.data.objects["PIV_" + nazwa].matrix_world.translation
    g = bpy.data.objects[nazwa]
    hmin = min((g.matrix_world @ Vector(c)).z for c in g.bound_box)
    hmax = max((g.matrix_world @ Vector(c)).z for c in g.bound_box)
    return -p.y, hmin, hmax


def siedzisko(bm, s, h_srp, przod=-1):
    """Siedzisko 40×40 z oparciem; przod = −1: strzelec patrzy do przodu (mniejsze s), +1 do tyłu."""
    skrzynka(bm, -0.20, 0.20, s - 0.20, s + 0.20, h_srp - 0.05, h_srp, mi=1)
    t = s - przod * 0.20                       # oparcie za plecami
    skrzynka(bm, -0.20, 0.20, min(t, t - przod * 0.04), max(t, t - przod * 0.04), h_srp, h_srp + 0.45, mi=1)


# --- wieżyczka grzbietowa (1): siedzisko podwieszone pod pierścieniem, platforma 126 i stopnie z pokładu głównego
s_d, h0_d, h1_d = os_wiezyczki("TURRET_DORSAL")
H_SRP_D = h0_d + 0.30 - 0.78 + 0.10           # oko ok. 0,4 m nad podstawą kopuły
bm = bmesh.new()
siedzisko(bm, s_d + 0.05, H_SRP_D, przod=-1)
for dx in (-0.22, 0.22):                        # wieszaki siedziska do pierścienia
    rura(bm, (dx, -(s_d + 0.25), H_SRP_D), (dx, -(s_d + 0.25), h0_d - 0.30), 0.015)
skrzynka(bm, -0.25, 0.25, s_d - 0.45, s_d - 0.35, H_SRP_D - 0.50, H_SRP_D - 0.46, mi=0)   # podnóżek
skrzynka(bm, -0.45, 0.45, s_d + 0.35, s_d + 0.85, 1.05 + 0.75, 1.05 + 0.80, mi=0)  # platforma (126) do wsiadania (nad głową, przejście pod nią)
for k, h in enumerate((1.30, 1.55)):
    skrzynka(bm, -0.30, 0.30, s_d + 0.85 + 0.25 * k, s_d + 1.10 + 0.25 * k, h - 0.04, h, mi=0)
dodaj("TURRET_SEAT_dorsal", bm, [M_AL, M_KHAKI], "1 stanowisko strzelca wieżyczki grzbietowej: siedzisko pod pierścieniem, podnóżek, platforma 126 i stopnie (A miejsce, C bryły)")
punkt("SEAT_turret_dorsal", 0.0, s_d + 0.05, H_SRP_D, 0)

# --- wieżyczka ogonowa (46/86): siedzisko przodem do tyłu, podnóżek
s_t, h0_t, h1_t = os_wiezyczki("TURRET_TAIL")
H_SRP_T = h0_t + 0.35 - 0.78
bm = bmesh.new()
siedzisko(bm, s_t - 0.25, H_SRP_T, przod=+1)
rura(bm, (0, -(s_t - 0.30), H_SRP_T - 0.05), (0, -(s_t - 0.30), H_SRP_T - 0.75), 0.03)
skrzynka(bm, -0.22, 0.22, s_t + 0.05, s_t + 0.15, H_SRP_T - 0.45, H_SRP_T - 0.41, mi=0)
dodaj("TURRET_SEAT_tail", bm, [M_AL, M_KHAKI], "46/86 stanowisko strzelca ogonowego: siedzisko przodem do tyłu, podnóżek (A miejsce, C bryły)")
punkt("SEAT_turret_tail", 0.0, s_t - 0.25, H_SRP_T, 180)

# --- wieżyczka dziobowa (2): siedzisko jest w modelu (SEAT_TURRET_BOW); tylko punkt i stopnie z dna dziobu
s_b, h0_b, h1_b = os_wiezyczki("TURRET_BOW")
H_SRP_B = h0_b + 0.30 - 0.78
bm = bmesh.new()
for k, h in enumerate((1.25, 1.60, 1.95)):
    skrzynka(bm, -0.22, 0.22, 1.25 - 0.18 * k, 1.43 - 0.18 * k, h - 0.04, h, mi=0)
dodaj("TURRET_STEPS_bow", bm, [M_AL], "stopnie z dna dziobu do wieżyczki dziobowej (C)")
punkt("SEAT_turret_bow", 0.0, s_b + 0.05, H_SRP_B, 0)

e = bpy.data.objects["NAV_WNETRZE"]
d = json.loads(e["nav"])
d["przeszkody_wiezyczki"] = PRZ
e["nav"] = json.dumps(d, separators=(",", ":"))
for n, hs in (("dorsal", H_SRP_D), ("tail", H_SRP_T), ("bow", H_SRP_B)):
    print(f"SEAT_turret_{n}: SRP h {hs:.2f}, oko {hs + 0.78:.2f}")
print("dorsal s", round(s_d, 2), "kopuła", round(h0_d, 2), round(h1_d, 2), "| tail", round(s_t, 2), round(h0_t, 2), round(h1_t, 2), "| bow", round(s_b, 2), round(h0_b, 2), round(h1_b, 2))
bpy.ops.wm.save_as_mainfile(filepath=WY)
print("zapisano", WY)
