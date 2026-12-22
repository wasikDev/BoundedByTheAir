# Stanowisko radarzysty PBM-3D z radarem AN/APS-15 (Claude, Blender 5.3 bpy, 2026-12-19).
# Zastępuje STATION_RADAR.glb z GPT RADARZYSTA v04. Uruchomienie:
#   python3 radar_aps15.py -- WYJSCIE_DIR
# Wynik: STATION_RADAR.glb (z atlasem RADAR_PANELE.png wbudowanym), RADAR_PANELE.png (podgląd), raport JSON.
#
# Źródła i poziomy pewności (A = dokument, B = źródło wtórne / analogia, C = założenie):
#  A  AN 01-35ED-1 s. 1 i par. 4 rozdz. V: fotel radarzysty po lewej stronie pokładu, przed stołem nawigatora,
#     twarzą do przodu, „non-adjustable upholstered seat”, pas typu pilota; skrzynka interfonu
#     „outboard of Radar operator's left shoulder”; przetwornica radaru w kuchni (wspólna z GO-9).
#  A  RADTWOA (Radar Bulletin 2A, 1945): AN/APS-15 — X-band, wskaźnik z ekranami PPI i A, skrzynka sterowania,
#     zakresy 5/20/50/100 mil, znaczniki co 1/5/10/20 mil, pochylenie anteny ±20°, stabilizacja, sektor,
#     „open center”, beacon homing.
#  A  NASM A20070050000: skrzynka sterowania C-60/AP do AN/APS-15 (Philco), 22,9 × 39,1 × 8,9 cm.
#  B  Ekran PPI 5" i A 3" (typowe dla zestawów H2X/APS-15), amortyzatory pod jednostkami, czarny „crinkle”.
#  C  Rozmieszczenie gałek na płytach i napisy (poza C-60/AP brak zdjęcia płyty) — wzorowane na zestawach z epoki.
# Konwencje jak w STANOWISKA_v10: korzeń STATION_RADAR, ruchome części pod pustymi PIV_*; lokalne osie pivota:
# X = normalna płyty (do operatora), Y = w prawo, Z = do góry. Nazwy PIV_ zgodne z KabinaRadar.cs / KokpitRadar.cs.
import bpy, bmesh, sys, os, json, math
from mathutils import Matrix, Vector
from PIL import Image, ImageDraw, ImageFont

OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else "/tmp/radar_out"
os.makedirs(OUT, exist_ok=True)
FONT_B = "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"
FONT_M = "/usr/share/fonts/truetype/dejavu/DejaVuSansMono.ttf"


def W(x, s, h):            # współrzędne samolotu (x w prawo, s do tyłu, h w górę) -> Blender
    return Vector((x, -s, h))


def frame(origin, normal, right):
    n = Vector(normal).normalized(); r = Vector(right).normalized(); u = n.cross(r).normalized()
    r = u.cross(n).normalized()
    m = Matrix((n, r, u)).transposed().to_4x4()
    m.translation = origin
    return m


# ---------------------------------------------------------------- układ (jedno źródło dla geometrii i atlasu)
# Wskaźnik: płyta 0,38 × 0,33 m, lico na s 4,56, pionowo, twarzą do fotela (+s)
IND_C = W(-0.615, 4.56, 3.165)
IND = frame(IND_C, (0, -1, 0), (1, 0, 0))
IND_W, IND_H = 0.38, 0.33
PPI = (-0.05, 0.035, 0.0635)          # u, v, promień szybki (5")
ASC = (0.115, 0.105, 0.032)           # wskaźnik A (3")
# Skrzynka sterowania C-60/AP: obrócona 25° do fotela, odchylona 12° do tyłu
_a, _b = math.radians(25), math.radians(12)
CB_N = Vector((math.sin(_a) * math.cos(_b), -math.cos(_a) * math.cos(_b), math.sin(_b)))
CB_R = Vector((math.cos(_a), math.sin(_a), 0))
CB = frame(W(-0.95, 4.45, 3.212), CB_N, CB_R)
CB_W, CB_H, CB_D = 0.229, 0.391, 0.089
# Skrzynka interfonu na burcie przy lewym barku, twarzą do osi (+x)
SB = frame(W(-1.150, 4.96, 3.30), (1, 0, 0), (0, 1, 0))
SB_W, SB_H, SB_D = 0.11, 0.15, 0.06

# elementy: (pivot, rama, u, v, rodzaj, promień, napis, skala)
#  rodzaj: knob (ciągła 0..-270°, wskaźnik na 7:30), sel (przełącznik zakresu 4 poz. co -40°), tog (dźwigienka)
KONTROLKI = [
    ("PIV_CONTROL_02", "IND", 0.115, 0.022, "sel", 0.017, "RANGE", ["5", "20", "50", "100"]),
    ("PIV_CONTROL_04", "IND", 0.078, -0.062, "knob", 0.012, "INTENSITY", None),
    ("PIV_CONTROL_05", "IND", 0.152, -0.062, "knob", 0.012, "FOCUS", None),
    ("PIV_SWITCH_03", "IND", -0.150, -0.128, "tog", 0.0, "RANGE MARKS", ("ON", "OFF")),
    ("PIV_CONTROL_08", "IND", -0.085, -0.128, "knob", 0.011, "MARKER INT.", None),
    ("PIV_CONTROL_09", "IND", -0.015, -0.128, "knob", 0.011, "OPEN CENTER", None),
    ("PIV_CONTROL_11", "IND", 0.050, -0.128, "knob", 0.011, "DIAL LIGHTS", None),
    ("PIV_SWITCH_00", "CB", -0.060, 0.118, "tog", 0.0, "POWER", ("ON", "OFF")),
    ("PIV_SWITCH_01", "CB", 0.060, 0.118, "tog", 0.0, "TRANSMITTER", ("OPERATE", "STAND-BY")),
    ("PIV_SWITCH_02", "CB", -0.072, 0.050, "tog", 0.0, "ANTENNA", ("ROTATE", "STOP")),
    ("PIV_SWITCH_04", "CB", 0.0, 0.050, "tog", 0.0, "FUNCTION", ("BEACON", "SEARCH")),
    ("PIV_SWITCH_05", "CB", 0.072, 0.050, "tog", 0.0, "A.F.C.", ("ON", "OFF")),
    ("PIV_CONTROL_00", "CB", 0.0, -0.025, "knob", 0.021, "TUNING", "100"),
    ("PIV_CONTROL_03", "CB", -0.058, -0.095, "knob", 0.013, "RCVR GAIN", None),
    ("PIV_CONTROL_01", "CB", 0.058, -0.095, "knob", 0.013, "ANT. TILT", "TILT"),
    ("PIV_CONTROL_06", "CB", -0.072, -0.160, "knob", 0.011, "S.T.C.", None),
    ("PIV_CONTROL_07", "CB", 0.0, -0.160, "knob", 0.011, "BEACON GAIN", None),
    ("PIV_CONTROL_10", "CB", 0.072, -0.160, "knob", 0.011, "SECTOR", None),
]
RAMY = {"IND": IND, "CB": CB, "SB": SB}

# ---------------------------------------------------------------- atlas napisów
PPM = 4000                       # px na metr dla płyt
AT_W, AT_H = 4096, 2048
REG = {  # x0, y0, szer m, wys m, ppm
    "IND": (0, 0, IND_W, IND_H, PPM),
    "CB": (1540, 0, CB_W, CB_H, PPM),
    "SB": (2480, 0, SB_W, SB_H, PPM),
    "LOG": (2480, 640, 0.215, 0.28, 3000),
    "PLATE": (3200, 0, 0.09, 0.045, PPM),
}
BLACK = (14, 14, 13)
WHITE = (226, 222, 208)
atlas = Image.new("RGB", (AT_W, AT_H), BLACK)
dr = ImageDraw.Draw(atlas)
_fonts = {}


def F(px, mono=False):
    k = (px, mono)
    if k not in _fonts:
        _fonts[k] = ImageFont.truetype(FONT_M if mono else FONT_B, px)
    return _fonts[k]


def P(reg, u, v):
    x0, y0, w, h, ppm = REG[reg]
    return (x0 + (u + w / 2) * ppm, y0 + (h / 2 - v) * ppm)


def txt(reg, u, v, s, mm=4.0, col=WHITE, mono=False, anchor="mm"):
    ppm = REG[reg][4]
    dr.text(P(reg, u, v), s, font=F(max(8, int(1.4 * mm / 1000 * ppm)), mono), fill=col, anchor=anchor)


def arc_scale(reg, u, v, r, a0, a1, n, labels=None, mm=2.6, major=None):
    """podziałka: kąty od godz. 12 zgodnie z zegarem"""
    ppm = REG[reg][4]
    cx, cy = P(reg, u, v)
    for i in range(n + 1):
        a = math.radians(a0 + (a1 - a0) * i / n)
        big = major is None or i % major == 0
        r1 = r * ppm; r2 = (r + (0.005 if big else 0.003)) * ppm
        dr.line([(cx + r1 * math.sin(a), cy - r1 * math.cos(a)), (cx + r2 * math.sin(a), cy - r2 * math.cos(a))],
                fill=WHITE, width=max(2, int(0.0007 * ppm)))
    if labels:
        for i, s in enumerate(labels):
            a = math.radians(a0 + (a1 - a0) * i / (len(labels) - 1))
            rr = (r + 0.0105) * ppm
            dr.text((cx + rr * math.sin(a), cy - rr * math.cos(a)), s, font=F(int(1.4 * mm / 1000 * ppm)), fill=WHITE, anchor="mm")


def screw(reg, u, v):
    ppm = REG[reg][4]; cx, cy = P(reg, u, v); r = 0.0032 * ppm
    dr.ellipse([cx - r, cy - r, cx + r, cy + r], fill=(48, 47, 44))
    dr.line([cx - r * 0.8, cy, cx + r * 0.8, cy], fill=(10, 10, 10), width=4)


def plate(reg, u0, v0, u1, v1, lines, mm=2.4):
    a = P(reg, u0, v1); b = P(reg, u1, v0)
    dr.rectangle([a, b], fill=(168, 164, 150), outline=(90, 88, 80), width=3)
    n = len(lines)
    for i, s in enumerate(lines):
        vv = v1 - (v1 - v0) * (i + 0.5) / n
        txt(reg, (u0 + u1) / 2, vv, s, mm=mm, col=(20, 20, 18))


# płyta wskaźnika
for (u, v) in [(-0.178, 0.153), (0.178, 0.153), (-0.178, -0.153), (0.178, -0.153)]:
    screw("IND", u, v)
pu, pv, pr = PPI
arc_scale("IND", pu, pv, 0.072, 0, 360 - 10, 35, None, major=3)
for d in range(0, 360, 30):
    a = math.radians(d); rr = 0.0855
    txt("IND", pu + rr * math.sin(a), pv + rr * math.cos(a), f"{d:03d}" if d else "000", mm=2.5)
txt("IND", -0.17, 0.152, "PPI", mm=3.2, anchor="lm")
au, av, ar = ASC
txt("IND", au, av + 0.053, "A-SCOPE", mm=3.0)
for c in KONTROLKI:
    pid, rama, u, v, rodz, r, nap, sk = c
    reg = rama
    if rodz == "knob":
        arc_scale(reg, u, v, r + 0.003, -135, 135, 10, ["0", "", "2", "", "4", "", "6", "", "8", "", "10"] if sk is None else None, major=2)
        if sk == "100":
            arc_scale(reg, u, v, r + 0.003, -135, 135, 50, None, major=5)
            arc_scale(reg, u, v, r + 0.003, -135, 135, 5, ["0", "20", "40", "60", "80", "100"], mm=2.8)
        if sk == "TILT":
            arc_scale(reg, u, v, r + 0.003, -135, 135, 4, ["-20", "-10", "0", "+10", "+20"], mm=2.6)
            txt(reg, u - 0.03, v - 0.024, "DOWN", mm=2.2); txt(reg, u + 0.03, v - 0.024, "UP", mm=2.2)
        txt(reg, u, v + r + 0.0175, nap, mm=3.0)
    elif rodz == "sel":
        for i, s in enumerate(sk):
            a = math.radians(-60 + 40 * i); rr = r + 0.012
            cx, cy = P(reg, u, v); ppm = REG[reg][4]
            dr.line([(cx + (r + 0.002) * ppm * math.sin(a), cy - (r + 0.002) * ppm * math.cos(a)),
                     (cx + (r + 0.006) * ppm * math.sin(a), cy - (r + 0.006) * ppm * math.cos(a))], fill=WHITE, width=5)
            txt(reg, u + rr * math.sin(a), v + rr * math.cos(a), s, mm=3.0)
        txt(reg, u, v - r - 0.009, "RANGE - MILES", mm=2.8)
    elif rodz == "tog":
        txt(reg, u, v + 0.026, nap, mm=2.9)
        txt(reg, u, v + 0.014, sk[0], mm=2.5)
        txt(reg, u, v - 0.015, sk[1], mm=2.5)
plate("IND", 0.092, -0.162, 0.186, -0.098, ["INDICATOR", "RADAR EQUIPMENT", "AN/APS-15", "PHILCO CORP.", "NAVY DEPT. - BU. AER."], mm=2.2)
txt("IND", 0.115, -0.090, "", mm=2)
# skrzynka C-60/AP
for (u, v) in [(-0.104, 0.185), (0.104, 0.185), (-0.104, -0.185), (0.104, -0.185)]:
    screw("CB", u, v)
plate("CB", -0.07, 0.150, 0.07, 0.183, ["CONTROL BOX C-60/AP", "RADAR EQUIPMENT AN/APS-15"], mm=2.6)
txt("CB", 0.0, 0.130, "PILOT", mm=2.3)
# skrzynka interfonu
for (u, v) in [(-0.047, 0.067), (0.047, 0.067), (-0.047, -0.067), (0.047, -0.067)]:
    screw("SB", u, v)
txt("SB", 0, 0.055, "INTERPHONE", mm=3.2)
txt("SB", 0, 0.043, "RADAR OPR.", mm=2.6)
arc_scale("SB", 0.0, 0.014, 0.014, -135, 135, 10, None, major=5)
txt("SB", 0.0, -0.006, "VOL.", mm=2.6)
txt("SB", -0.025, -0.024, "PHONES", mm=2.2); txt("SB", 0.025, -0.024, "MIKE", mm=2.2)
txt("SB", 0.0, -0.058, "CALL", mm=2.4)
# tabliczka tylna (na wierzchu wskaźnika)
plate("PLATE", -0.045, -0.0225, 0.045, 0.0225, ["CAUTION", "HIGH VOLTAGE", "DISCONNECT POWER", "BEFORE REMOVING"], mm=3.4)
# dziennik radaru na podkładce (papier)
x0, y0, w, h, ppm = REG["LOG"]
dr.rectangle([x0, y0, x0 + w * ppm, y0 + h * ppm], fill=(222, 214, 190))
ink = (40, 38, 52)


def ltxt(u, v, s, mm=4.0, anchor="lm", mono=True):
    txt("LOG", u, v, s, mm=mm, col=ink, mono=mono, anchor=anchor)


ltxt(0, 0.125, "RADAR LOG", mm=7, anchor="mm", mono=False)
ltxt(-0.098, 0.108, "PBM-3D   VP-202   DATE ________", mm=3.6)
cols = [-0.098, -0.072, -0.044, -0.014, 0.030]
for cu, s in zip(cols, ["TIME", "BRG", "RANGE", "CONTACT", "REMARKS"]):
    ltxt(cu + 0.002, 0.092, s, mm=3.2)
for i in range(16):
    vv = 0.085 - i * 0.0125
    dr.line([P("LOG", -0.1, vv), P("LOG", 0.1, vv)], fill=(120, 116, 104), width=2)
for cu in cols[1:]:
    dr.line([P("LOG", cu, 0.098), P("LOG", cu, -0.115)], fill=(120, 116, 104), width=2)
for i, row in enumerate([("0712", "238", "18", "SHIP?", "faint, lost 0715"), ("0804", "175", "41", "BEACON", "base YBZ")]):
    for cu, s in zip(cols, row):
        ltxt(cu + 0.002, 0.078 - i * 0.0125, s, mm=3.4, mono=False)
atlas_path = os.path.join(OUT, "RADAR_PANELE.png")
atlas.save(atlas_path, optimize=True)

# ---------------------------------------------------------------- scena
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene


def srgb(c):
    return tuple(((x / 255) / 12.92 if x / 255 <= 0.04045 else (((x / 255) + 0.055) / 1.055) ** 2.4) for x in c)


MATS = {}


def mat(name, col, rough=0.6, metal=0.0, emis=None, img=None):
    if name in MATS:
        return MATS[name]
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*srgb(col), 1)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    if emis:
        b.inputs["Emission Color"].default_value = (*srgb(emis[0]), 1)
        b.inputs["Emission Strength"].default_value = emis[1]
    if img:
        t = m.node_tree.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(img)
        m.node_tree.links.new(t.outputs["Color"], b.inputs["Base Color"])
    MATS[name] = m
    return m


M_CRINKLE = mat("RADAR_crinkle", (22, 22, 21), 0.78)
M_CASE = mat("RADAR_case", (38, 40, 40), 0.7)
M_PANEL = mat("RADAR_panele", (255, 255, 255), 0.62, img=atlas_path)
M_ALU = mat("RADAR_alu", (150, 150, 146), 0.42, 1.0)
M_NICKEL = mat("RADAR_nikiel", (190, 190, 186), 0.22, 1.0)
M_KNOB = mat("RADAR_bakelit", (12, 11, 10), 0.32)
M_WHITE = mat("RADAR_wskaznik", (235, 232, 220), 0.5)
M_GLASS = mat("RADAR_szklo", (16, 22, 20), 0.06)
M_RUBBER = mat("RADAR_guma", (10, 10, 10), 0.92)
M_GREEN = mat("RADAR_zielen", (88, 98, 58), 0.72)          # Interior Green (chromian cynku)
M_WOOD = mat("RADAR_blat", (58, 54, 44), 0.8)              # linoleum na sklejce
M_SEAT = mat("RADAR_tapicerka", (62, 50, 34), 0.82)
M_BELT = mat("RADAR_pas", (120, 108, 80), 0.9)
M_LAMP = mat("RADAR_lampka", (200, 30, 20), 0.2, emis=((255, 40, 20), 0.0))
M_CABLE = mat("RADAR_kabel", (16, 16, 16), 0.85)
M_CADM = mat("RADAR_kadm", (170, 160, 110), 0.38, 1.0)   # kadmowane wtyki AN

root = bpy.data.objects.new("STATION_RADAR", None); sc.collection.objects.link(root)
STATIC = []        # (obiekt) do połączenia według materiału
PIVOTS = {}


def mk(name, verts, faces, m, M=Matrix(), parent=None, smooth_ang=35):
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(v) for v in verts], [], faces)
    me.transform(M)
    me.materials.append(m)
    me.validate()
    for p in me.polygons:
        p.use_smooth = True
    me.set_sharp_from_angle(angle=math.radians(smooth_ang))
    o = bpy.data.objects.new(name, me); sc.collection.objects.link(o)
    if parent is None:
        o.parent = root; STATIC.append(o)
    else:
        o.parent = parent
    return o


def box_bm(sx, sy, sz, bev=0.0, seg=2):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co = Vector((v.co.x * sx, v.co.y * sy, v.co.z * sz))
    if bev > 0:
        bmesh.ops.bevel(bm, geom=list(bm.edges) + list(bm.verts), offset=bev, segments=seg, affect='EDGES', profile=0.5)
    return bm


def bm_to(name, bm, m, M, parent=None, ang=35):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    verts = [v.co.copy() for v in me.vertices]; faces = [list(p.vertices) for p in me.polygons]
    bpy.data.meshes.remove(me)
    return mk(name, verts, faces, m, M, parent, ang)


def box(name, c, size, m, bev=0.002, seg=2, M=Matrix()):
    """prostopadłościan w ramie M (lokalnie środek c, rozmiar size)"""
    return bm_to(name, box_bm(*size, bev, seg), m, M @ Matrix.Translation(Vector(c)))


def boxw(name, lo, hi, m, bev=0.002, seg=2):
    """prostopadłościan w układzie samolotu: lo/hi = (x, s, h)"""
    a = W(*lo); b = W(*hi)
    c = (a + b) / 2; sz = Vector([abs(b[i] - a[i]) for i in range(3)])
    return box(name, c, sz, m, bev, seg)


def ring_pts(r, n, ax, prof=None):
    return [(ax, r * math.cos(2 * math.pi * i / n) * (prof(i) if prof else 1), r * math.sin(2 * math.pi * i / n) * (prof(i) if prof else 1)) for i in range(n)]


def lathe(name, prof, n, m, M, parent=None, cap0=True, cap1=True, flute=None, ang=40):
    """bryła obrotowa wokół lokalnej osi X; prof = [(x, r), ...] od podstawy do czoła"""
    verts = []; faces = []
    for (ax, r) in prof:
        for i in range(n):
            f = flute(i) if flute and r > 0 else 1.0
            t = 2 * math.pi * i / n
            verts.append((ax, r * f * math.cos(t), r * f * math.sin(t)))
    for k in range(len(prof) - 1):
        for i in range(n):
            a = k * n + i; b = k * n + (i + 1) % n
            faces.append([a, a + n, b + n, b])
    if cap0:
        faces.append([i for i in reversed(range(n))])
    if cap1:
        o = (len(prof) - 1) * n; faces.append([o + i for i in range(n)])
    return mk(name, verts, faces, m, M, parent, ang)


def tube(name, r_out, r_in, x0, x1, n, m, M, parent=None):
    prof_o = [(x0, r_out), (x1, r_out)]
    verts = []; faces = []
    for (ax, r) in [(x0, r_out), (x1, r_out), (x1, r_in), (x0, r_in)]:
        for i in range(n):
            t = 2 * math.pi * i / n; verts.append((ax, r * math.cos(t), r * math.sin(t)))
    for k in range(4):
        kk = (k + 1) % 4
        for i in range(n):
            a = k * n + i; b = k * n + (i + 1) % n
            faces.append([a, kk * n + i, kk * n + (i + 1) % n, b])
    return mk(name, verts, faces, m, M, parent, 40)


def cyl_between(name, p0, p1, r, m, n=12):
    d = (p1 - p0); L = d.length
    x = d.normalized(); tmp = Vector((0, 0, 1)) if abs(x.z) < 0.9 else Vector((1, 0, 0))
    y = tmp.cross(x).normalized(); z = x.cross(y)
    M = Matrix((x, y, z)).transposed().to_4x4(); M.translation = p0
    return lathe(name, [(0, r), (L, r)], n, m, M)


def quad_uv(name, reg, M, w, h, n_off=0.0002, mtl=None, u0=None):
    """płaski prostokąt na licu (lokalnie X = normalna) z UV z regionu atlasu"""
    x0, y0, rw, rh, ppm = REG[reg]
    hw, hh = w / 2, h / 2
    verts = [(n_off, -hw, -hh), (n_off, hw, -hh), (n_off, hw, hh), (n_off, -hw, hh)]
    o = mk(name, verts, [[0, 1, 2, 3]], mtl or M_PANEL, M)
    uvl = o.data.uv_layers.new(name="UVMap")
    px = [(x0, y0 + rh * ppm), (x0 + rw * ppm, y0 + rh * ppm), (x0 + rw * ppm, y0), (x0, y0)]
    for li, loop in enumerate(o.data.loops):
        X, Y = px[loop.vertex_index]
        uvl.data[li].uv = (X / AT_W, 1 - Y / AT_H)
    return o


def pivot(name, M):
    e = bpy.data.objects.new(name, None); sc.collection.objects.link(e)
    e.parent = root; e.matrix_world = M; e.empty_display_size = 0.01
    PIVOTS[name] = e
    return e


# ---------------------------------------------------------------- stół
TOP_H = 2.97
boxw("RADAR_blat", (-1.10, 3.99, TOP_H - 0.02), (-0.42, 4.56, TOP_H), M_WOOD, 0.003)
for (lo, hi) in [((-1.105, 3.985, TOP_H - 0.028), (-0.415, 3.995, TOP_H + 0.004)),
                 ((-1.105, 4.555, TOP_H - 0.028), (-0.415, 4.565, TOP_H + 0.004)),
                 ((-0.425, 3.985, TOP_H - 0.028), (-0.415, 4.565, TOP_H + 0.004))]:
    boxw("RADAR_listwa", lo, hi, M_ALU, 0.0015)
boxw("RADAR_szyna_burtowa", (-1.13, 3.99, TOP_H - 0.06), (-1.10, 4.56, TOP_H - 0.02), M_GREEN, 0.002)
for s in (4.05, 4.50):
    cyl_between("RADAR_zastrzal", W(-1.115, s, TOP_H - 0.06), W(-1.20, s, 2.62), 0.011, M_GREEN)
    boxw("RADAR_okucie", (-1.215, s - 0.03, 2.58), (-1.195, s + 0.03, 2.66), M_GREEN, 0.002)
for s in (4.26, 4.52):
    cyl_between("RADAR_noga", W(-0.445, s, 2.27), W(-0.445, s, TOP_H - 0.02), 0.016, M_GREEN, 14)
    boxw("RADAR_stopka", (-0.48, s - 0.035, 2.25), (-0.41, s + 0.035, 2.27), M_GREEN, 0.003)
cyl_between("RADAR_poprzeczka", W(-0.445, 4.26, 2.48), W(-0.445, 4.52, 2.48), 0.011, M_GREEN)
cyl_between("RADAR_poprzeczka", W(-0.445, 4.26, TOP_H - 0.06), W(-1.10, 4.26, TOP_H - 0.06), 0.010, M_GREEN)

# ---------------------------------------------------------------- wskaźnik (indicator)
# taca amortyzacyjna + 4 amortyzatory
boxw("RADAR_taca", (-0.81, 4.08, TOP_H), (-0.42, 4.552, TOP_H + 0.012), M_CASE, 0.002)
for (x, s) in [(-0.78, 4.12), (-0.45, 4.12), (-0.78, 4.51), (-0.45, 4.51)]:
    p0 = W(x, s, TOP_H + 0.012)
    M = Matrix.Translation(p0) @ Matrix.Rotation(math.radians(-90), 4, 'Y')
    lathe("RADAR_amortyzator", [(0, 0.019), (0.006, 0.019), (0.007, 0.014), (0.016, 0.012), (0.017, 0.016), (0.022, 0.016)], 14, M_RUBBER, M)
BOX_LO, BOX_HI = (-0.795, 4.105, 3.005), (-0.435, 4.548, 3.325)
boxw("RADAR_wskaznik_obudowa", BOX_LO, BOX_HI, M_CASE, 0.006, 3)
# żaluzje wentylacyjne na wierzchu i bokach
for i in range(7):
    s0 = 4.17 + i * 0.035
    boxw("RADAR_zaluzja", (-0.76, s0, 3.325), (-0.47, s0 + 0.012, 3.329), M_CASE, 0.0015)
for x in (-0.797, -0.433):
    for i in range(5):
        h0 = 3.08 + i * 0.035
        boxw("RADAR_zaluzja", (x - 0.002, 4.20, h0), (x + 0.002, 4.40, h0 + 0.012), M_CASE, 0.001)
# płyta czołowa
box("RADAR_wskaznik_plyta", (-0.003, 0, 0), (0.006, IND_W, IND_H), M_CRINKLE, 0.002, 2, IND)
quad_uv("RADAR_wskaznik_napisy", "IND", IND, IND_W - 0.004, IND_H - 0.004)
# uchwyty
for u in (-0.178, 0.178):
    for v in (-0.085, 0.085):
        lathe("RADAR_uchwyt_noga", [(0, 0.006), (0.03, 0.005)], 10, M_NICKEL, IND @ Matrix.Translation((0, u, v)))
    M = IND @ Matrix.Translation((0.03, u, -0.085)) @ Matrix.Rotation(math.radians(-90), 4, 'Y')
    lathe("RADAR_uchwyt", [(0, 0.0055), (0.17, 0.0055)], 10, M_NICKEL, M)
# ekran PPI: kineskop w tubie, szybka, pierścień
pu, pv, pr = PPI
MP = IND @ Matrix.Translation((0, pu, pv))
tube("RADAR_ppi_pierscien", 0.070, pr + 0.001, 0.0, 0.007, 48, M_CRINKLE, MP)
lathe("RADAR_ppi_ramka", [(-0.004, 0.0675), (0.009, 0.0675), (0.0095, 0.0655), (0.008, pr + 0.002), (0.004, pr + 0.002)], 48, M_NICKEL, MP, cap0=False, cap1=False)
mk("RADAR_ppi_szyba_lico", [(0.0008, 0, 0)] + [(0.0008, (pr + 0.002) * math.cos(t), (pr + 0.002) * math.sin(t)) for t in [2 * math.pi * i / 48 for i in range(48)]],
   [[0, 1 + i, 1 + (i + 1) % 48] for i in range(48)], M_GLASS, MP)
for i in range(4):
    t = math.radians(45 + 90 * i)
    lathe("RADAR_ppi_wkret", [(0.0095, 0.0028), (0.0115, 0.0025), (0.012, 0.0)], 8, M_NICKEL,
          MP @ Matrix.Translation((0, 0.0665 * math.cos(t), 0.0665 * math.sin(t))), cap1=False)
# ekran A
au, av, ar = ASC
MA = IND @ Matrix.Translation((0, au, av))
lathe("RADAR_a_ramka", [(-0.002, ar + 0.010), (0.008, ar + 0.010), (0.009, ar + 0.008), (0.007, ar + 0.002), (0.003, ar + 0.002)], 36, M_NICKEL, MA, cap0=False, cap1=False)
mk("RADAR_a_szyba", [(0.0008, 0, 0)] + [(0.0008, (ar + 0.002) * math.cos(t), (ar + 0.002) * math.sin(t)) for t in [2 * math.pi * i / 36 for i in range(36)]],
   [[0, 1 + i, 1 + (i + 1) % 36] for i in range(36)], M_GLASS, MA)
# tabliczka ostrzegawcza na wierzchu (pozioma, do operatora)
MT = frame(W(-0.615, 4.49, 3.3295), (0, 0, 1), (1, 0, 0))
quad_uv("RADAR_tabliczka_hv", "PLATE", MT, 0.09, 0.045, n_off=0.0003)
# złącza AN z tyłu + kable
for k, (x, h) in enumerate([(-0.70, 3.12), (-0.60, 3.20), (-0.52, 3.12)]):
    M = Matrix.Translation(W(x, 4.105, h)) @ Matrix.Rotation(math.radians(90), 4, 'Z')
    lathe("RADAR_wtyk", [(0, 0.024), (0.012, 0.024), (0.014, 0.020), (0.045, 0.019), (0.06, 0.012)], 16, M_CADM, M, flute=lambda i: 1.0 if i % 2 else 0.95)

# ---------------------------------------------------------------- skrzynka sterowania C-60/AP
box("RADAR_cb_obudowa", (-CB_D / 2, 0, 0), (CB_D, CB_W, CB_H), M_CASE, 0.005, 3, CB)
box("RADAR_cb_plyta", (-0.002, 0, 0), (0.004, CB_W + 0.006, CB_H + 0.006), M_CRINKLE, 0.0015, 2, CB)
quad_uv("RADAR_cb_napisy", "CB", CB, CB_W, CB_H)
# wspornik kątowy z amortyzatorami
cb_base = CB @ Vector((-CB_D / 2, 0, -CB_H / 2))
bx, bs = cb_base.x, -cb_base.y
boxw("RADAR_cb_wspornik", (bx - 0.10, bs - 0.07, TOP_H), (bx + 0.10, bs + 0.07, TOP_H + 0.008), M_CASE, 0.002)
for d in (-0.07, 0.07):
    p = CB @ Vector((-CB_D / 2, d, -CB_H / 2))
    cyl_between("RADAR_cb_amortyzator", Vector((p.x, p.y, TOP_H + 0.008)), Vector((p.x, p.y, p.z + 0.004)), 0.014, M_RUBBER, 12)
    cyl_between("RADAR_cb_podpora", Vector((p.x, p.y, TOP_H + 0.008)), p - CB_N * 0.02 + Vector((0, 0, 0.02)), 0.006, M_CASE, 8)
# kontrolka zasilania (PILOT)
lathe("RADAR_cb_lampka_oprawa", [(0, 0.0085), (0.004, 0.0085), (0.006, 0.0062)], 16, M_NICKEL, CB @ Matrix.Translation((0, 0.0, 0.118)), cap0=False)
lathe("RADAR_cb_lampka", [(0.004, 0.0062), (0.0085, 0.0055), (0.011, 0.0025), (0.0115, 0.0)], 16, M_LAMP, CB @ Matrix.Translation((0, 0.0, 0.118)), cap0=False, cap1=False)
# ---------------------------------------------------------------- kontrolki (pivoty + ruchome części)
for pid, rama, u, v, rodz, r, nap, sk in KONTROLKI:
    F_ = RAMY[rama]
    if rodz == "tog":
        # nakrętka sześciokątna + tulejka (statyczne), dźwigienka pod pivotem na końcu tulejki
        Mb = F_ @ Matrix.Translation((0, u, v))
        lathe(pid + "_nakretka", [(0, 0.0072), (0.0032, 0.0072)], 6, M_NICKEL, Mb)
        lathe(pid + "_tulejka", [(0.0032, 0.0047), (0.0095, 0.0047), (0.0095, 0.0)], 14, M_NICKEL, Mb, cap1=False)
        e = pivot(pid, F_ @ Matrix.Translation((0.0095, u, v)))
        a = math.radians(36)
        Ml = Matrix(((math.cos(a), 0, -math.sin(a), 0), (0, 1, 0, 0), (math.sin(a), 0, math.cos(a), 0), (0, 0, 0, 1)))
        lathe(pid + "_dzwignia", [(-0.002, 0.0034), (0.0, 0.0034), (0.020, 0.0021), (0.0215, 0.0026), (0.0235, 0.0024), (0.024, 0.0)], 10, M_NICKEL, Ml, parent=e, cap0=True, cap1=False)
        continue
    e = pivot(pid, F_ @ Matrix.Translation((0, u, v)))
    if rodz == "knob":
        h = 0.016 if r < 0.016 else 0.02
        lathe(pid + "_spodnica", [(0, r * 1.18), (0.003, r * 1.18), (0.0042, r * 1.05)], 28, M_KNOB, Matrix(), parent=e, cap0=False, cap1=False)
        lathe(pid + "_galka", [(0.0042, r), (h - 0.0025, r * 0.97), (h - 0.0005, r * 0.86), (h, r * 0.80)], 32, M_KNOB, Matrix(), parent=e, cap0=False,
              flute=lambda i: 1.0 if i % 2 == 0 else 0.93)
        # kreska wskaźnika na 7:30 (stan minimalny), na spodnicy i czole
        t = math.radians(-135)
        dy, dz = math.sin(t), math.cos(t)
        ang = math.atan2(dz, dy)
        Mr = Matrix.Rotation(ang, 4, 'X')
        o = bm_to(pid + "_kreska", box_bm(0.0012, r * 0.75, 0.0018), M_WHITE, Mr @ Matrix.Translation((h + 0.0001, r * 0.45, 0)), parent=e)
        o2 = bm_to(pid + "_kreska_sp", box_bm(0.0012, r * 0.16, 0.0016), M_WHITE, Mr @ Matrix.Translation((0.0044, r * 1.10, 0)), parent=e)
    elif rodz == "sel":
        lathe(pid + "_podstawa", [(0, r), (0.006, r), (0.008, r * 0.8), (0.008, 0)], 28, M_KNOB, Matrix(), parent=e, cap0=False, cap1=False)
        ang = math.atan2(math.cos(math.radians(-60)), math.sin(math.radians(-60)))
        Mr = Matrix.Rotation(ang, 4, 'X')
        bm_to(pid + "_belka", box_bm(0.012, r * 2.1, 0.009, 0.0025, 2), M_KNOB, Mr @ Matrix.Translation((0.013, 0, 0)), parent=e)
        bm_to(pid + "_kreska", box_bm(0.001, r * 0.9, 0.0016), M_WHITE, Mr @ Matrix.Translation((0.0191, r * 0.55, 0)), parent=e)

# ---------------------------------------------------------------- skrzynka interfonu na burcie + słuchawki + podkładka
box("RADAR_sb_obudowa", (-SB_D / 2, 0, 0), (SB_D, SB_W, SB_H), M_CASE, 0.004, 2, SB)
box("RADAR_sb_plyta", (-0.0015, 0, 0), (0.003, SB_W + 0.004, SB_H + 0.004), M_CRINKLE, 0.001, 1, SB)
quad_uv("RADAR_sb_napisy", "SB", SB, SB_W, SB_H)
lathe("RADAR_sb_glosnosc", [(0, 0.011), (0.012, 0.0105), (0.014, 0.009)], 24, M_KNOB, SB @ Matrix.Translation((0, 0.0, 0.014)), cap0=False,
      flute=lambda i: 1.0 if i % 2 == 0 else 0.93)
for u in (-0.025, 0.025):
    lathe("RADAR_sb_gniazdo", [(0, 0.0075), (0.006, 0.0075), (0.007, 0.004), (0.004, 0.0035)], 14, M_NICKEL, SB @ Matrix.Translation((0, u, -0.038)), cap0=False, cap1=False)
lathe("RADAR_sb_przycisk", [(0, 0.008), (0.004, 0.008), (0.005, 0.0055), (0.009, 0.0055), (0.0095, 0.0)], 16, M_KNOB, SB @ Matrix.Translation((0, 0.0, -0.068 + 0.0)), cap0=False)
# wtyk słuchawek w gnieździe PHONES i przewód do słuchawek na haku
plug = SB @ Vector((0.012, -0.025, -0.038))
lathe("RADAR_wtyk_pl55", [(0, 0.006), (0.03, 0.0055), (0.034, 0.003)], 12, M_KNOB, SB @ Matrix.Translation((0.007, -0.025, -0.038)))
hook = W(-1.165, 5.06, 3.20)
boxw("RADAR_hak", (-1.20, 5.05, 3.19), (-1.155, 5.07, 3.21), M_GREEN, 0.003)
# słuchawki (opaska + dwie muszle) wiszące na haku
cx, cs, ch = -1.150, 5.06, 3.07
for ds in (-0.085, 0.085):
    Mm = Matrix.Translation(W(cx, cs + ds, ch)) @ Matrix.Rotation(math.radians(90), 4, 'Z')
    lathe("RADAR_sluchawka", [(-0.012, 0.0), (-0.012, 0.03), (0.005, 0.032), (0.018, 0.028), (0.022, 0.018), (0.023, 0.0)], 20, M_KNOB, Mm, cap0=False, cap1=False)
    lathe("RADAR_sluchawka_poduszka", [(0.023, 0.026), (0.032, 0.025), (0.033, 0.012)], 20, M_RUBBER, Mm, cap0=False)
pts = [W(cx, cs - 0.085, ch + 0.035)]
for i in range(1, 12):
    t = math.pi * i / 12
    pts.append(W(cx - 0.005, cs - 0.085 * math.cos(t), ch + 0.035 + 0.12 * math.sin(t) * (1 - 0.15 * math.sin(t))))
pts.append(W(cx, cs + 0.085, ch + 0.035))
for i in range(len(pts) - 1):
    cyl_between("RADAR_opaska", pts[i], pts[i + 1], 0.0055, M_NICKEL, 8)


def kabel(name, pts, r, m=M_CABLE, n=10):
    cu = bpy.data.curves.new(name, 'CURVE'); cu.dimensions = '3D'
    sp = cu.splines.new('BEZIER'); sp.bezier_points.add(len(pts) - 1)
    for bp, p in zip(sp.bezier_points, pts):
        bp.co = p; bp.handle_left_type = bp.handle_right_type = 'AUTO'
    cu.bevel_depth = r; cu.bevel_resolution = 2; cu.resolution_u = 8
    o = bpy.data.objects.new(name, cu); sc.collection.objects.link(o)
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(o.evaluated_get(dg))
    bpy.data.objects.remove(o); bpy.data.curves.remove(cu)
    verts = [v.co.copy() for v in me.vertices]; faces = [list(p.vertices) for p in me.polygons]
    bpy.data.meshes.remove(me)
    return mk(name, verts, faces, m)


kabel("RADAR_kabel_sluchawek", [W(-1.103, 4.935, 3.262), W(-1.09, 4.96, 3.18), W(-1.12, 5.00, 3.08), W(-1.145, 5.05, 3.055)], 0.0028)
# kable ze wskaźnika: za stół, w dół do kanału przy podłodze
for k, (x, h) in enumerate([(-0.70, 3.12), (-0.60, 3.20), (-0.52, 3.12)]):
    p0 = W(x, 4.105 - 0.06, h)
    kabel("RADAR_kabel_wsk", [p0, W(x - 0.02, 4.02, h - 0.03), W(-0.9 + 0.03 * k, 3.98, TOP_H - 0.05), W(-1.12 + 0.012 * k, 3.97, 2.75), W(-1.15 + 0.012 * k, 3.96, 2.32)],
          0.009 if k != 1 else 0.012)
pc = CB @ Vector((-CB_D, 0.0, -0.10))
kabel("RADAR_kabel_cb", [pc, pc + Vector((0, 0.04, -0.03)), W(-1.08, 4.28, TOP_H + 0.02), W(-1.12, 4.0, TOP_H - 0.04), W(-1.16, 3.97, 2.70), W(-1.17, 3.96, 2.32)], 0.008)
for s in (3.97,):
    for h in (2.55, 2.80):
        boxw("RADAR_obejma", (-1.19, s - 0.02, h - 0.012), (-1.125, s + 0.02, h + 0.012), M_ALU, 0.002)
# podkładka z dziennikiem radaru (na haczyku na burcie, przed skrzynką interfonu)
CL = frame(W(-1.170, 4.72, 2.93), (1, 0, 0), (0, 1, 0))   # pod iluminatorem P01 (h 3,17–3,42): wyżej kartka zasłaniała szybę i wchodziła w jej ramę
box("RADAR_podkladka", (-0.004, 0, 0), (0.006, 0.235, 0.32), mat("RADAR_masonit", (92, 66, 40), 0.8), 0.002, 1, CL)
quad_uv("RADAR_dziennik", "LOG", CL, 0.215, 0.28, n_off=0.0012)
box("RADAR_klips", (0.004, 0, 0.145), (0.008, 0.10, 0.025), M_NICKEL, 0.003, 2, CL)
lathe("RADAR_olowek", [(0, 0.0035), (0.15, 0.0035), (0.165, 0.0)], 6, mat("RADAR_olowek_mat", (180, 40, 30), 0.6),
      CL @ Matrix.Translation((0.008, -0.06, 0.14)) @ Matrix.Rotation(math.radians(-90), 4, 'Z'))

# ---------------------------------------------------------------- fotel (nieregulowany, tapicerowany, twarzą do przodu)
SX, SS, SH = -0.749, 4.87, 2.70
pivot("PIV_RADAR_SEAT_SLIDE", Matrix.Translation(W(SX, SS, 2.29)) @ Matrix.Rotation(math.radians(-90), 4, 'Z'))
pivot("PIV_RADAR_SEAT_SWIVEL", Matrix.Translation(W(SX, SS, 2.59)) @ Matrix.Rotation(math.radians(-90), 4, 'Z'))
PIVOTS["PIV_RADAR_SEAT_SWIVEL"].parent = PIVOTS["PIV_RADAR_SEAT_SLIDE"]
PIVOTS["PIV_RADAR_SEAT_SWIVEL"].matrix_world = Matrix.Translation(W(SX, SS, 2.59)) @ Matrix.Rotation(math.radians(-90), 4, 'Z')
boxw("RADAR_siedzisko", (SX - 0.215, SS - 0.20, SH - 0.075), (SX + 0.215, SS + 0.21, SH), M_SEAT, 0.022, 3)
boxw("RADAR_misa", (SX - 0.22, SS - 0.205, SH - 0.095), (SX + 0.22, SS + 0.215, SH - 0.07), M_GREEN, 0.004)
# oparcie odchylone 8°
BK = frame(W(SX, SS + 0.245, 2.96), (0, -math.cos(math.radians(8)), math.sin(math.radians(8))), (1, 0, 0))
box("RADAR_oparcie", (0, 0, 0), (0.07, 0.40, 0.44), M_SEAT, 0.022, 3, BK)
box("RADAR_oparcie_plyta", (-0.045, 0, 0), (0.02, 0.41, 0.45), M_GREEN, 0.004, 2, BK)
for d in (-0.17, 0.17):
    p_top = BK @ Vector((-0.06, d, 0.2)); p_bot = W(SX + d, SS + 0.225, SH - 0.09)
    cyl_between("RADAR_rama_oparcia", p_bot, p_top, 0.011, M_GREEN)
# nogi rurowe + poprzeczki + stopki
legs = [(SX - 0.18, SS - 0.17), (SX + 0.18, SS - 0.17), (SX - 0.18, SS + 0.19), (SX + 0.18, SS + 0.19)]
for (x, s) in legs:
    cyl_between("RADAR_noga_fotela", W(x, s, 2.26), W(x, s, SH - 0.095), 0.013, M_GREEN)
    boxw("RADAR_stopka_fotela", (x - 0.03, s - 0.03, 2.25), (x + 0.03, s + 0.03, 2.262), M_GREEN, 0.002)
for (a, b) in [(0, 1), (2, 3), (0, 2), (1, 3)]:
    (x0, s0), (x1, s1) = legs[a], legs[b]
    cyl_between("RADAR_poprzeczka_fotela", W(x0, s0, 2.40), W(x1, s1, 2.40), 0.009, M_GREEN)
# pas biodrowy typu pilota: dwie taśmy z boków, klamra
for d, L in ((-1, 0.20), (1, 0.16)):
    x = SX + d * 0.20
    pts = [W(x, SS + 0.16, SH - 0.06), W(x - d * 0.01, SS + 0.08, SH + 0.005), W(SX + d * (0.20 - L), SS - 0.02, SH + 0.004)]
    for i in range(2):
        a, b = pts[i], pts[i + 1]
        dvec = (b - a); n_ = dvec.normalized()
        side = Vector((0, 0, 1)).cross(n_).normalized()
        M = Matrix((n_, side, n_.cross(side))).transposed().to_4x4(); M.translation = (a + b) / 2
        bm_to("RADAR_pas", box_bm(dvec.length, 0.045, 0.004), M_BELT, M)
boxw("RADAR_klamra", (SX - 0.045, SS - 0.04, SH + 0.002), (SX + 0.005, SS + 0.0, SH + 0.012), M_NICKEL, 0.003)

# ---------------------------------------------------------------- łączenie statycznych siatek według materiału
by_mat = {}
for o in STATIC:
    by_mat.setdefault(o.data.materials[0].name, []).append(o)
for mname, objs in by_mat.items():
    if len(objs) == 1:
        objs[0].name = "STATIC_" + mname; continue
    with bpy.context.temp_override(active_object=objs[0], selected_editable_objects=objs, selected_objects=objs):
        bpy.ops.object.join()
    objs[0].name = "STATIC_" + mname
# ---------------------------------------------------------------- eksport + raport
tris = 0
for o in sc.objects:
    if o.type == 'MESH':
        tris += sum(len(p.vertices) - 2 for p in o.data.polygons)
glb = os.path.join(OUT, "STATION_RADAR.glb")
bpy.ops.export_scene.gltf(filepath=glb, export_format='GLB', use_selection=False, export_apply=True, export_yup=True,
                          export_image_format='AUTO', export_extras=False, export_cameras=False, export_lights=False)
piv = []
for name, e in sorted(PIVOTS.items()):
    t = e.matrix_world.translation
    piv.append({"name": name, "x": round(t.x, 4), "y_gltf": round(t.z, 4), "z_gltf": round(-t.y, 4)})
c_ppi = IND @ Vector((0.0, PPI[0], PPI[1])); c_a = IND @ Vector((0.0, ASC[0], ASC[1]))
raport = {"tris": tris, "meshes": sum(1 for o in sc.objects if o.type == 'MESH'), "pivoty": piv,
          "ppi_srodek_xhs": [round(c_ppi.x, 4), round(c_ppi.z, 4), round(-c_ppi.y, 4)], "ppi_r": PPI[2],
          "a_srodek_xhs": [round(c_a.x, 4), round(c_a.z, 4), round(-c_a.y, 4)], "a_r": ASC[2],
          "uwaga": "szybki ekranow 0,8 mm przed licem plyty (plyta bez otworow); quad shadera 1,5 mm przed licem (s 4,5615)"}
json.dump(raport, open(os.path.join(OUT, "STATION_RADAR_raport.json"), "w"), indent=1, ensure_ascii=False)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "STATION_RADAR_APS15.blend"))
print("OK tris", tris, "meshes", raport["meshes"])
