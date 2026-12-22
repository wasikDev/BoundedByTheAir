# Komory bombowe w gondolach, drzwi, zaczepy, bomby 500 lb i podwieszenie torped PBM-3D (Claude, Blender 5.3 bpy, 2026-12-22).
#   pip install bpy==5.3.* numpy pillow Hershey-Fonts
#   python3 komory_bombowe.py -- ../../game/assets/samolot/PBM3D_gra.glb WYJSCIE_DIR
#
# Źródła (A = rysunek/dokument, B = analogia, C = założenie):
#  A  SAD s. 84 (PBM-3C): jedna para drzwi na gondolę ok. 2,5 m, 3,2–5,7 m za czołem osłony; przekrój: 4 zaczepy na komorę
#     (2 kolumny przy ścianach × 2 piętra); torpeda Mk 13 ok. 2,2 m od osi samolotu, między kadłubem a gondolą.
#  A  AN 01-35ED-1: komora w każdej gondoli, torpeda pod skrzydłem po wewnętrznej stronie komory, 14" między uszami bomby.
#  B  zamek wg typu Mk 4/Mk 8, elektromagnesy uzbrajania, rozpórki; bomba AN-M64; torpeda Mk 13 z pierścieniem ogonowym.
#  C  wręgi, szyny, wiązki, napęd drzwi, kolory wnętrza, kąt otwarcia 88°, położenie torpedy wzdłuż kadłuba.
# Osie modelu gry: x = prawa burta, y = góra, z = rufa. Budujemy prawą stronę, lewa to odbicie.
import bpy, sys, os, math, struct, json, random
import numpy as np
from mathutils import Vector
from mathutils.geometry import tessellate_polygon
from PIL import Image, ImageDraw
from HersheyFonts import HersheyFonts

SRC, OUT = sys.argv[sys.argv.index("--") + 1:][:2]
os.makedirs(OUT, exist_ok=True)
R = random.Random(1944)
XC, Z0, Z1 = 3.594, 9.14, 11.66              # oś gondoli, przednia i tylna krawędź drzwi
def yh(z): return 3.57 + (z - Z0) / (Z1 - Z0) * 0.29      # krawędź zawiasów (te same liczby w samolot.gdshader)
def ys(z): return 4.46 - (z - Z0) / (Z1 - Z0) * 0.26      # sufit komory (jw.)
KAT = 88.0
ZB = 10.05                                   # środek uszu bomb wzdłuż kadłuba
ZACZEPY = [(-0.31, 3.66), (0.31, 3.66), (-0.31, 4.07), (0.31, 4.07)]   # 0 dolny wewn., 1 dolny zewn., 2 górny wewn., 3 górny zewn.
RB = 0.180; LB = 1.503                       # AN-M64: 14,18 in, 59,16 in ze statecznikiem
XT, YT, ZT, RT, LT = 2.19, 2.96, 8.90, 0.2845, 4.09   # torpeda Mk 13: 22,4 in × 161 in

MAT = {  # sRGB, metaliczność, chropowatość
    "BB_ZIELEN": ((0x6f, 0x7a, 0x4a), 0.05, 0.62), "BB_CYNK": ((0x83, 0x88, 0x55), 0.05, 0.6), "BB_ALU": ((170, 172, 170), 0.85, 0.42),
    "BB_STAL": ((62, 64, 66), 0.75, 0.42), "BB_OLIV": ((74, 74, 48), 0.0, 0.62), "BB_ZOLTY": ((196, 156, 40), 0.0, 0.6),
    "BB_GUMA": ((24, 24, 24), 0.0, 0.9), "BB_KABEL": ((36, 34, 32), 0.0, 0.7), "BB_TORP": ((118, 121, 119), 0.25, 0.52),
    "BB_GLOWICA": ((92, 95, 94), 0.15, 0.55), "BB_BRAZ": ((150, 112, 58), 0.9, 0.35),
    "BB_NAPIS": ((255, 255, 255), 0.0, 0.6), "MAT_Cowl": ((150, 155, 158), 0.0, 0.6),
}


# ================================================================ siatki
class M:
    def __init__(s): s.v, s.f, s.m, s.uv, s.n, s.sm = [], [], [], {}, {}, []

    def add(s, vs, fs, mat, smooth=False, uv=None, nor=None):
        o = len(s.v); s.v += [tuple(p) for p in vs]
        for i, f in enumerate(fs):
            if uv is not None: s.uv[len(s.f)] = [uv[j] for j in f]
            if nor is not None: s.n[len(s.f)] = [nor[j] for j in f]
            s.f.append([o + j for j in f]); s.m.append(mat); s.sm.append(smooth)

    def box(s, c, d, mat, ax=None):
        """prostopadłościan: środek, wymiary, opcjonalnie baza (3 wektory)"""
        c = Vector(c); a = [Vector(k) for k in (ax or ((1, 0, 0), (0, 1, 0), (0, 0, 1)))]
        p = [c + a[0] * (sx * d[0] / 2) + a[1] * (sy * d[1] / 2) + a[2] * (sz * d[2] / 2) for sx in (-1, 1) for sy in (-1, 1) for sz in (-1, 1)]
        s.add(p, [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)], mat)

    def cyl(s, a, b, r, mat, n=12, r2=None, cap=True):
        a, b = Vector(a), Vector(b); w = (b - a).normalized(); u = w.orthogonal().normalized(); t = w.cross(u); r2 = r if r2 is None else r2
        p = [a + (u * math.cos(k * math.tau / n) + t * math.sin(k * math.tau / n)) * r for k in range(n)] + \
            [b + (u * math.cos(k * math.tau / n) + t * math.sin(k * math.tau / n)) * r2 for k in range(n)]
        s.add(p, [(k, (k + 1) % n, n + (k + 1) % n, n + k) for k in range(n)], mat, True)
        if cap: s.add(p, [tuple(range(n - 1, -1, -1)), tuple(range(n, 2 * n))], mat)

    def tube(s, pts, r, mat, n=8):
        """gięta rurka/przewód po łamanej (z wygładzeniem Catmulla-Roma)"""
        P = [Vector(p) for p in pts]; Q = []
        for i in range(len(P) - 1):
            a, b, c, d = P[max(i - 1, 0)], P[i], P[i + 1], P[min(i + 2, len(P) - 1)]
            for k in range(6):
                t = k / 6; Q.append(0.5 * ((2 * b) + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
        Q.append(P[-1]); V = []; u = None
        for i, q in enumerate(Q):
            w = (Q[min(i + 1, len(Q) - 1)] - Q[max(i - 1, 0)]).normalized()
            u = (u - w * u.dot(w)).normalized() if u else w.orthogonal().normalized(); t = w.cross(u)
            V += [q + (u * math.cos(k * math.tau / n) + t * math.sin(k * math.tau / n)) * r for k in range(n)]
        s.add(V, [(i * n + k, i * n + (k + 1) % n, (i + 1) * n + (k + 1) % n, (i + 1) * n + k) for i in range(len(Q) - 1) for k in range(n)], mat, True)

    def lathe(s, prof, mat, c, n=40):
        """bryła obrotowa wokół osi z: [(z, r)]; mat = nazwa albo funkcja(z)"""
        V = [(c[0] + r * math.cos(k * math.tau / n), c[1] + r * math.sin(k * math.tau / n), c[2] + z) for z, r in prof for k in range(n)]
        for i in range(len(prof) - 1):
            mm = mat if isinstance(mat, str) else mat((prof[i][0] + prof[i + 1][0]) / 2)
            s.add(V[i * n:(i + 2) * n], [(k, n + k, n + (k + 1) % n, (k + 1) % n) for k in range(n)], mm, True)

    def plate(s, outer, holes, to3, th, mat):
        """blacha z otworami: obrys 2D, otwory [(u, v, r)], to3(u, v, w) → punkt; th = grubość, brzegi otworów wywinięte"""
        H = [[(u + r * math.cos(-k * math.tau / 20), v + r * math.sin(-k * math.tau / 20)) for k in range(20)] for u, v, r in holes]
        L = [[Vector((a, b, 0)) for a, b in q] for q in [outer] + H]; P = [p for q in L for p in q]; T = tessellate_polygon(L)
        for w in (0, th): s.add([to3(p.x, p.y, w) for p in P], [tuple(t) for t in T], mat)
        for q in L:
            n = len(q); s.add([to3(p.x, p.y, w) for w in (0, th) for p in q], [(k, (k + 1) % n, n + (k + 1) % n, n + k) for k in range(n)], mat)

    def nit(s, p, w, r=0.004, mat="BB_ALU"):
        p, w = Vector(p), Vector(w).normalized(); u = w.orthogonal().normalized(); t = w.cross(u); n = 6
        V = [p + (u * math.cos(k * math.tau / n) + t * math.sin(k * math.tau / n)) * r for k in range(n)] + [p + w * r * 0.7]
        s.add(V, [(k, (k + 1) % n, n) for k in range(n)], mat, True)

    def lustro(s):
        q = M(); q.v = [(-x, y, z) for x, y, z in s.v]; q.f = [f[::-1] for f in s.f]; q.m = list(s.m); q.sm = list(s.sm)
        q.uv = {k: u[::-1] for k, u in s.uv.items()}; q.n = {k: [(-a, b, c) for a, b, c in u[::-1]] for k, u in s.n.items()}
        return q


bpy.ops.wm.read_factory_settings(use_empty=True)
BM = {}


def material(n):
    if n in BM: return BM[n]
    m = bpy.data.materials.new(n); BM[n] = m; m.use_nodes = True; b = m.node_tree.nodes["Principled BSDF"]
    c, met, rg = MAT[n]; lin = [((k / 255 + 0.055) / 1.055) ** 2.4 if k > 10 else k / 255 / 12.92 for k in c]
    b.inputs["Base Color"].default_value = (*lin, 1); b.inputs["Metallic"].default_value = met; b.inputs["Roughness"].default_value = rg
    if n == "BB_NAPIS":
        t = m.node_tree.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(napis_png)
        m.node_tree.links.new(t.outputs[0], b.inputs["Base Color"])
    m.use_backface_culling = False
    return m


def obiekt(name, m, o=(0, 0, 0), extras=None, cien=None):
    """o = początek węzła (układ gry); siatka zapisana względem niego; cien(p) = przyciemnienie 0..1 w kolorze wierzchołków"""
    B = lambda p: (p[0], -p[2], p[1])         # gra → Blender (eksporter z Y w górę oddaje układ gry)
    if m is None: ob = bpy.data.objects.new(name, None)
    else:
        me = bpy.data.meshes.new(name); me.from_pydata([B((p[0] - o[0], p[1] - o[1], p[2] - o[2])) for p in m.v], [], m.f)
        ms = sorted(set(m.m)); [me.materials.append(material(k)) for k in ms]; ix = {k: i for i, k in enumerate(ms)}
        me.polygons.foreach_set("material_index", [ix[k] for k in m.m]); me.polygons.foreach_set("use_smooth", m.sm)
        uv = me.uv_layers.new(name="UVMap").data
        for f, u in m.uv.items():
            for l, q in zip(me.polygons[f].loop_indices, u): uv[l].uv = (q[0], 1 - q[1])
        if cien:
            ca = me.color_attributes.new("COLOR_0", "FLOAT_COLOR", "POINT")
            me.color_attributes.render_color_index = 0; me.color_attributes.active_color_index = 0
            for i, p in enumerate(m.v): c = cien(p); ca.data[i].color = (c, c, c, 1)
        me.set_sharp_from_angle(angle=math.radians(40))
        if m.n:
            nn = [l.normal.copy() for l in me.corner_normals] if False else [Vector(c.vector) for c in me.corner_normals]
            for f, u in m.n.items():
                for l, q in zip(me.polygons[f].loop_indices, u): nn[l] = Vector(B(q))
            me.normals_split_custom_set(nn)
        ob = bpy.data.objects.new(name, me)
    ob.location = B(o); bpy.context.scene.collection.objects.link(ob)
    for k, v in (extras or {}).items(): ob[k] = v
    return ob


# ================================================================ poszycie gondoli z modelu gry
b = open(SRC, "rb").read(); nj = struct.unpack("<I", b[12:16])[0]; G = json.loads(b[20:20 + nj]); BIN = b[28 + nj:]
def acc(i):
    a = G["accessors"][i]; v = G["bufferViews"][a["bufferView"]]; c = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}[a["type"]]
    t = np.dtype({5121: "u1", 5123: "<u2", 5125: "<u4", 5126: "<f4"}[a["componentType"]]); sz = t.itemsize * c; st = v.get("byteStride", sz)
    r = np.frombuffer(BIN, np.uint8, st * (a["count"] - 1) + sz, v.get("byteOffset", 0) + a.get("byteOffset", 0))
    return np.lib.stride_tricks.as_strided(r, (a["count"], sz), (st, 1)).copy().view(t).reshape(-1, c)
tri = []
for p in G["meshes"][next(x for x in G["nodes"] if x.get("name") == "STATYKA")["mesh"]]["primitives"]:
    if G["materials"][p["material"]]["name"] != "MAT_Cowl" or "COLOR_0" in p["attributes"]: continue
    A = np.hstack([acc(p["attributes"][k]) for k in ("POSITION", "NORMAL", "TEXCOORD_0")]); tri.append(A[acc(p["indices"]).ravel().astype(int)].reshape(-1, 3, 8))
tri = np.concatenate(tri); tri = tri[tri[:, :, 0].min(1) > 2]
# główna bryła gondoli = największa spójna część (bez naklejonych płytek drzwi z RC5A)
ids, par = {}, []
def zn(a):
    while par[a] != a: par[a] = par[par[a]]; a = par[a]
    return a
T0 = []
for t in tri:
    r = []
    for v in t:
        k = tuple(np.round(v[:3], 4)); r.append(ids.setdefault(k, len(ids)))
        if len(par) < len(ids): par.append(len(par))
    par[zn(r[1])] = zn(r[0]); par[zn(r[2])] = zn(r[0]); T0.append(r[0])
kor = np.array([zn(i) for i in T0]); GON = tri[kor == np.bincount(kor).argmax()]


def przekroj(z):
    d = GON[:, :, 2] - z; S = []
    for t, e in zip(GON[(d.min(1) < 0) & (d.max(1) > 0)], d[(d.min(1) < 0) & (d.max(1) > 0)]):
        q = [t[a, :2] + (t[c, :2] - t[a, :2]) * e[a] / (e[a] - e[c]) for a, c in ((0, 1), (1, 2), (2, 0)) if (e[a] < 0) != (e[c] < 0)]
        if len(q) == 2: S.append(q)
    return np.array(S)
_ZS = np.linspace(Z0, Z1, 26); _P = [przekroj(z + 1e-4) for z in _ZS]
def szer(sg, y, z):
    """odległość poszycia od osi gondoli na wysokości y (sg = -1 wewnętrzna, +1 zewnętrzna)"""
    def jeden(S):
        w = [abs(p[0] + (q[0] - p[0]) * (y - p[1]) / (q[1] - p[1]) - XC) for p, q in S if (p[1] - y) * (q[1] - y) <= 0 and abs(p[1] - q[1]) > 1e-9 and ((p[0] + q[0]) / 2 - XC) * sg > 0]
        return max(w) if w else 0.0
    k = min(max((z - Z0) / (Z1 - Z0) * 25, 0), 24.999); i = int(k); f = k - i
    return jeden(_P[i]) * (1 - f) + jeden(_P[i + 1]) * f


def tnij(poly, d):
    """obcięcie wielokąta (wiersze x,y,z,n,uv) do d(p) >= 0"""
    out = []
    for i in range(len(poly)):
        p, q = poly[i], poly[(i + 1) % len(poly)]; a, b_ = d(p), d(q)
        if a >= 0: out.append(p)
        if (a >= 0) != (b_ >= 0): out.append(p + (q - p) * a / (a - b_))
    return out


# ================================================================ drzwi
def drzwi(sg):
    m = M(); z0, z1 = Z0 + 0.004, Z1 - 0.004
    pl = [lambda p: p[2] - z0, lambda p: z1 - p[2], lambda p: yh(p[2]) - 0.004 - p[1], lambda p: (p[0] - XC) * sg - 0.003]
    for t in GON[(GON[:, :, 1].min(1) < 4) & (GON[:, :, 2].max(1) > Z0) & (GON[:, :, 2].min(1) < Z1)]:
        w = list(t)
        for d in pl:
            w = tnij(w, d)
            if len(w) < 3: break
        if len(w) >= 3: m.add([v[:3] for v in w], [tuple(range(len(w)))], "MAT_Cowl", True, [v[6:8] for v in w], [v[3:6] for v in w])
    # siatka wnętrza skrzydła: parametr u 0 (środek) .. 1 (zawias) po obwodzie
    def dno(z): return min(min(p[1], q[1]) for p, q in _P[min(25, max(0, round((z - Z0) / (Z1 - Z0) * 25)))])
    def pt(u, z, gl):
        a = u * math.pi / 2; y0 = dno(z); H = yh(z) - y0; y = y0 + H * (1 - math.cos(a)) * 0.999 + 0.0004
        x = szer(sg, y, z) if u > 0.02 else 0.004
        def pkt(uu):
            yy = y0 + H * (1 - math.cos(uu * math.pi / 2)) * 0.999 + 0.0004; return np.array([szer(sg, yy, z), yy])
        t = pkt(min(1, u + 0.04)) - pkt(max(0.03, u - 0.04)); t /= np.linalg.norm(t)      # styczna w przekroju
        return Vector((XC + sg * (x - t[1] * gl), y + t[0] * gl, z))
    U = [0.0, 0.1, 0.2, 0.3, 0.42, 0.55, 0.68, 0.8, 0.9, 0.985]; Z = np.linspace(z0, z1, 11)
    # blacha wewnętrzna 26 mm nad poszyciem, z przetłoczeniami między żebrami
    g = {(i, j): pt(u, z, 0.022) for i, u in enumerate(U) for j, z in enumerate(Z)}; nu, nz = len(U), len(Z)
    m.add([g[i, j] for i in range(nu) for j in range(nz)], [(i * nz + j, i * nz + j + 1, (i + 1) * nz + j + 1, (i + 1) * nz + j) for i in range(nu - 1) for j in range(nz - 1)], "BB_ZIELEN", True)
    for j, z in enumerate(Z):                               # żebra poprzeczne (kształtownik) + nity
        k = 0.012
        for i in range(nu - 1):
            a, b_, c, d = pt(U[i], z - k if j else z, 0.021), pt(U[i], z + k if j < nz - 1 else z, 0.021), pt(U[i], z + k if j < nz - 1 else z, 0.040), pt(U[i], z - k if j else z, 0.040)
            a2, b2, c2, d2 = pt(U[i + 1], z - k if j else z, 0.021), pt(U[i + 1], z + k if j < nz - 1 else z, 0.021), pt(U[i + 1], z + k if j < nz - 1 else z, 0.040), pt(U[i + 1], z - k if j else z, 0.040)
            m.add([a, b_, c, d, a2, b2, c2, d2], [(0, 3, 7, 4), (3, 2, 6, 7), (2, 1, 5, 6)], "BB_CYNK")
        if 0 < j < nz - 1:
            for u in np.linspace(0.08, 0.92, 12):
                for dz in (-0.022, 0.022): m.nit(pt(u, z + dz, 0.022), pt(u, z, 1) - pt(u, z, 0), 0.0035)
    for u, mt, h, w in ((0.03, "BB_CYNK", 0.045, 0.035), (0.5, "BB_CYNK", 0.034, 0.03), (0.965, "BB_CYNK", 0.045, 0.035)):   # podłużnice
        for j in range(nz - 1):
            q = [pt(max(0.001, min(0.99, u + e * w)), z, hh) for z in (Z[j], Z[j + 1]) for e, hh in ((-1, 0.02), (-1, h), (1, h), (1, 0.02))]
            m.add(q, [(0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6)], mt)
    for j in range(nz - 1):                                 # uszczelka na styku skrzydeł i zamknięcie grubości krawędzi
        q = [pt(0, z, h) for z in (Z[j], Z[j + 1]) for h in (0.0, 0.045)]; m.add(q, [(0, 1, 3, 2)], "BB_GUMA")
        q = [pt(0.985, z, h) for z in (Z[j], Z[j + 1]) for h in (0.0, 0.045)]; m.add(q, [(0, 2, 3, 1)], "BB_ZIELEN")
    for z in (z0, z1):
        for i in range(nu - 1): m.add([pt(U[i], z, 0), pt(U[i], z, 0.040), pt(U[i + 1], z, 0.040), pt(U[i + 1], z, 0)], [(0, 1, 2, 3)], "BB_ZIELEN")
    # oś zawiasu: prosta przez końce krawędzi, 12 mm w głąb
    A = Vector((XC + sg * (szer(sg, yh(Z0), Z0) - 0.014), yh(Z0) + 0.004, Z0)); B = Vector((XC + sg * (szer(sg, yh(Z1), Z1) - 0.014), yh(Z1) + 0.004, Z1)); os_ = (B - A).normalized()
    for k in (0.08, 0.36, 0.64, 0.92):                      # gęsie szyje: ramię z drzwi do osi
        c = A.lerp(B, k); z = c.z; p = [pt(0.56, z, 0.024), pt(0.64, z, 0.040)] + [pt(u, z, 0.048) for u in (0.72, 0.80, 0.88)] + [pt(0.95, z, 0.066), c + Vector((-sg * 0.045, 0.05, 0)), c]
        for q, r in zip(p, p[1:]):
            w = (r - q).normalized(); n = w.cross(Vector((0, 0, 1))); m.box((q + r) / 2, ((r - q).length + 0.012, 0.030, 0.016), "BB_STAL", (w, n, (0, 0, 1)))
        m.cyl(c - os_ * 0.022, c + os_ * 0.022, 0.014, "BB_STAL")
    return m, A, B, os_


# ================================================================ komora: ściany, wręgi, grodzie, szyny, wiązki
def komora():
    m = M(); Z = np.linspace(Z0 + 0.002, Z1 - 0.002, 11); O = 0.018
    def sc(sg, k, z, gl):                                   # punkt ściany: k 0 (zawias) .. 1 (sufit)
        y = yh(z) + 0.006 + (ys(z) - yh(z) - 0.006) * k; return Vector((XC + sg * (szer(sg, y, z) - gl), y, z))
    K = np.linspace(0, 1, 7)
    for sg in (-1, 1):
        V = [sc(sg, k, z, O) for k in K for z in Z]; n = len(Z)
        m.add(V, [(i * n + j, i * n + j + 1, (i + 1) * n + j + 1, (i + 1) * n + j) for i in range(6) for j in range(n - 1)], "BB_ZIELEN", True)
        for j, z in enumerate(Z):                           # wręgi: pas pionowy 55 mm głęboki z półką
            for i in range(6):
                k = 0.016
                q = [sc(sg, kk, z + dz, g) for kk in (K[i], K[i + 1]) for dz, g in ((-0.002, O), (-0.002, 0.062), (k, 0.062), (k, 0.057))]
                m.add(q, [(0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6)], "BB_CYNK")
            if j % 2 == 0:
                for k in np.linspace(0.05, 0.95, 9): m.nit(sc(sg, k, z + 0.03, O), (-sg, 0, 0), 0.0035)
        for j in range(n - 1):                              # półka progu: zamyka szczelinę między ścianą a poszyciem
            m.add([sc(sg, 0, z, g) for z in (Z[j], Z[j + 1]) for g in (0.002, 0.045)], [(0, 1, 3, 2)], "BB_CYNK")
        for k in (0.0, 0.34, 0.68):                         # podłużnice (dolna = próg drzwi)
            for j in range(n - 1):
                q = [sc(sg, k + e, z, g) for z in (Z[j], Z[j + 1]) for e, g in ((0, O), (0, 0.045), (0.035, 0.045), (0.035, O))]
                m.add(q, [(0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6)], "BB_CYNK")
    # sufit z belkami
    def su(u, z, d): a, c = szer(-1, ys(z), z) - O, szer(1, ys(z), z) - O; return Vector((XC - a + (a + c) * u, ys(z) - d, z))
    for j in range(len(Z) - 1): m.add([su(u, z, 0) for z in (Z[j], Z[j + 1]) for u in (0, 0.5, 1)], [(0, 1, 4, 3), (1, 2, 5, 4)], "BB_ZIELEN", True)
    for z in Z[1:-1]: m.add([su(u, z + dz, d) for u in (0, 1) for dz, d in ((-0.012, 0), (-0.012, 0.028), (0.012, 0.028), (0.012, 0))], [(0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6)], "BB_CYNK")
    # grodzie: obrys z przekroju gondoli, usztywnienia pionowe, otwory odciążające z zaślepką (nie widać wnętrza gondoli)
    for z, s in ((Z0 + 0.004, 1), (Z1 - 0.004, -1)):
        S = _P[0 if s > 0 else 25]; dol = min(min(p[1], q[1]) for p, q in S); ob = []
        Y = np.linspace(dol + 0.02, ys(z), 14)
        ob = [(-(szer(-1, y, z) - 0.004), y) for y in Y][::-1] + [(szer(1, y, z) - 0.004, y) for y in Y]
        to = lambda u, v, w, z=z, s=s: Vector((XC + u, v, z + s * w))
        ot = [(-0.40, 3.98, 0.085), (0.40, 3.98, 0.085), (0.0, 3.98, 0.085), (0.0, 3.66, 0.07)]
        m.plate(ob, ot, to, 0.004, "BB_ZIELEN"); m.plate(ob, [], lambda u, v, w: to(u, v, w - 0.012), 0.001, "BB_CYNK")
        for x in (-0.58, -0.2, 0.2, 0.58):
            y0 = max(dol + 0.05, next((y for y in Y if min(szer(-1, y, z), szer(1, y, z)) > abs(x) + 0.02), 9))
            m.box((XC + x, (y0 + ys(z)) / 2, z + s * 0.014), (0.022, ys(z) - y0 - 0.01, 0.022), "BB_CYNK")
            for y in np.arange(y0 + 0.03, ys(z) - 0.02, 0.055): m.nit((XC + x + 0.019, y, z + s * 0.004), (0, 0, s), 0.0035)
    # zawiasy: wsporniki stałe
    for sg in (-1, 1):
        A, B = OS[sg][1], OS[sg][2]
        for k in (0.08, 0.36, 0.64, 0.92):
            c = A.lerp(B, k)
            for dz in (-0.03, 0.03): m.box(c + Vector((-sg * 0.002, 0.018, dz)), (0.034, 0.062, 0.006), "BB_ALU")
    # szyny zaczepów: po dwa ceowniki na ścianę, 14 in + zapas, z rzędem otworów regulacyjnych
    for sg in (-1, 1):
        for dz in (-0.29, 0.29):
            z = ZB + dz; y0, y1 = yh(z) + 0.02, ys(z) - 0.005; x = 0.585
            m.plate([(-0.030, y0), (0.030, y0), (0.030, y1), (-0.030, y1)], [(0, y, 0.0085) for y in np.arange(y0 + 0.04, y1 - 0.03, 0.05)],
                    lambda u, v, w, z=z: Vector((XC + sg * (x + w), v, z + u)), 0.004, "BB_ALU")
            for u in (-0.030, 0.030): m.box((XC + sg * (x + 0.016), (y0 + y1) / 2, z + u), (0.034, y1 - y0, 0.004), "BB_ALU")
            for y in np.linspace(y0 + 0.05, y1 - 0.05, 4):  # wsporniki do wręg
                w = szer(sg, y, z) - O; m.box((XC + sg * (x + 0.03 + w) / 2, y, z), (max(0.02, w - x - 0.03), 0.045, 0.05), "BB_CYNK")
        for y in (3.72, 4.14): m.cyl((XC + sg * 0.60, y, ZB - 0.29), (XC + sg * 0.60, y, ZB + 0.29), 0.011, "BB_ALU")   # poprzeczki
    for i, (dx, y) in enumerate(ZACZEPY): zaczep(m, 1 if dx > 0 else -1, dx, y)
    # napęd drzwi: silnik z przekładnią na przedniej grodzi, wał, koła linowe i linki do skrzydeł, korba z łańcuchem
    zw = Z0 + 0.10; yw = ys(zw) - 0.075
    m.cyl((XC - 0.17, yw, zw), (XC + 0.02, yw, zw), 0.048, "BB_STAL", 20); m.box((XC + 0.07, yw, zw), (0.10, 0.11, 0.10), "BB_ALU"); m.cyl((XC - 0.185, yw, zw), (XC - 0.17, yw, zw), 0.036, "BB_ALU", 16)
    m.cyl((XC - 0.50, yw - 0.0, zw + 0.07), (XC + 0.50, yw, zw + 0.07), 0.012, "BB_STAL")
    for x in (-0.47, 0.47): m.cyl((XC + x - 0.012, yw, zw + 0.07), (XC + x + 0.012, yw, zw + 0.07), 0.045, "BB_ALU", 20); m.cyl((XC + x - 0.004, yw, zw + 0.07), (XC + x + 0.004, yw, zw + 0.07), 0.047, "BB_STAL", 20)
    for sg in (-1, 1):
        c = OS[sg][1].lerp(OS[sg][2], 0.08); m.cyl((XC + sg * 0.47, yw - 0.02, zw + 0.112), c + Vector((-sg * 0.045, 0.05, 0)), 0.0025, "BB_STAL", 5)
    # wiązki elektryczne: od przedniej grodzi po szynach do każdego zaczepu, skrzynka rozdzielcza
    m.box((XC, 4.20, Z0 + 0.03), (0.20, 0.13, 0.045), "BB_ALU")
    for u in (-0.085, 0.085):
        for v in (-0.05, 0.05): m.nit((XC + u, 4.20 + v, Z0 + 0.0525), (0, 0, 1), 0.006, "BB_STAL")
    for sg in (-1, 1):
        zs = ZB - 0.33
        m.tube([(XC + sg * 0.10, 4.20, Z0 + 0.035), (XC + sg * 0.30, 4.22, Z0 + 0.05), (XC + sg * 0.55, 4.24, Z0 + 0.14), (XC + sg * 0.60, 4.24, zs - 0.12), (XC + sg * 0.60, 4.16, zs), (XC + sg * 0.60, 3.85, zs), (XC + sg * 0.58, 3.84, zs + 0.02)], 0.009, "BB_KABEL")
        m.box((XC + sg * 0.60, 4.24, zs - 0.12), (0.03, 0.03, 0.012), "BB_ALU")
    return m


def zaczep(m, sg, dx, y):
    """zamek bombowy (typ Mk 4/8) na wysięgniku z szyn, haki 14 in, zwalniak, elektromagnesy uzbrajania, 4 rozpórki"""
    x = XC + dx; yt = y + RB; ym = yt + 0.052
    for dz in (-0.29, 0.29):                                # wysięgniki z szyn nad bombę
        m.box((x + sg * 0.115, ym + 0.012, ZB + dz), (0.27, 0.030, 0.030), "BB_ALU"); m.box((XC + sg * 0.572, ym - 0.01, ZB + dz), (0.022, 0.10, 0.055), "BB_STAL")
        for u in (-0.03, 0.03): m.nit((XC + sg * 0.561, ym - 0.01 + u, ZB + dz), (-sg, 0, 0), 0.007, "BB_ALU")
        for e in (-1, 1):                                   # rozpórki ze śrubą i stopką na bombie
            a = math.radians(38); s_ = Vector((x + e * math.sin(a) * (RB + 0.006), y + math.cos(a) * (RB + 0.006), ZB + dz)); n = Vector((e * math.sin(a), math.cos(a), 0))
            m.cyl(s_, s_ + n * 0.008, 0.019, "BB_GUMA", 14); m.cyl(s_ + n * 0.008, s_ + n * 0.055, 0.007, "BB_STAL", 8); m.cyl(s_ + n * 0.022, s_ + n * 0.032, 0.013, "BB_STAL", 6)
            c = s_ + n * 0.045; m.box((c + Vector((x + e * 0.015, ym, ZB + dz))) / 2, ((c - Vector((x + e * 0.015, ym, ZB + dz))).length + 0.02, 0.018, 0.020), "BB_ALU",
                                      ((c - Vector((x + e * 0.015, ym, ZB + dz))).normalized(), Vector((0, 0, 1)).cross(c - Vector((x + e * 0.015, ym, ZB + dz))).normalized(), (0, 0, 1)))
    m.box((x, ym + 0.012, ZB), (0.036, 0.024, 0.58), "BB_ALU")                                     # belka podłużna zamka
    pr = [(-0.235, -0.012), (-0.215, -0.030), (0.215, -0.030), (0.235, -0.012), (0.235, 0.014), (0.20, 0.030), (-0.20, 0.030), (-0.235, 0.014)]
    for e in (-1, 1): m.plate(pr, [(-0.09, 0.0, 0.012), (0.09, 0.0, 0.012)], lambda u, v, w, e=e: Vector((x + e * (0.012 + w), ym - 0.008 + v, ZB + u)), 0.004, "BB_STAL")
    for dz in (-0.178, 0.178):                              # haki pod uszy
        m.plate([(-0.018, 0.02), (-0.020, -0.045), (0.002, -0.056), (0.020, -0.046), (0.018, -0.034), (0.002, -0.040), (-0.004, -0.032), (0.012, 0.02)], [],
                lambda u, v, w, dz=dz: Vector((x - 0.005 + w, ym - 0.008 + v, ZB + dz + u)), 0.010, "BB_STAL")
        m.cyl((x - 0.02, ym - 0.004, ZB + dz), (x + 0.02, ym - 0.004, ZB + dz), 0.007, "BB_ALU", 8)
    m.box((x + sg * 0.050, ym + 0.002, ZB + 0.02), (0.058, 0.050, 0.13), "BB_STAL"); m.cyl((x + sg * 0.050, ym + 0.002, ZB - 0.045), (x + sg * 0.050, ym + 0.002, ZB - 0.085), 0.017, "BB_ALU")
    for dz in (-0.255, 0.255): m.cyl((x + sg * 0.030, ym - 0.01, ZB + dz * 0.95), (x + sg * 0.030, ym - 0.01, ZB + dz * 1.10), 0.013, "BB_BRAZ")
    m.tube([(x + sg * 0.050, ym + 0.002, ZB - 0.085), (x + sg * 0.09, ym + 0.0, ZB - 0.15), (XC + sg * 0.54, ym - 0.02, ZB - 0.24), (XC + sg * 0.595, ym - 0.03, ZB - 0.33)], 0.006, "BB_KABEL", 6)


# ================================================================ bomba AN-M64 500 lb (nos do przodu, środek między uszami w 0)
def bomba():
    m = M(); zn_ = -0.62
    pr = [(0.0, 0.030), (0.012, 0.052)] + [(0.012 + 0.30 * k / 10, 0.052 + (RB - 0.052) * math.sin(k / 10 * math.pi / 2) ** 0.9) for k in range(1, 11)] + [(0.335, RB), (0.90, RB), (0.96, 0.172), (1.03, 0.150), (1.10, 0.118), (1.155, 0.088), (1.16, 0.0)]
    pr = [(zn_ + z, r) for z, r in pr]
    pasy = [(zn_ + 0.115, zn_ + 0.14), (zn_ + 0.945, zn_ + 0.97)]
    q = []
    for (a, ra), (b_, rb) in zip(pr, pr[1:]):               # dodatkowe pierścienie na żółtych pasach
        q.append((a, ra))
        for z in sorted(sum(([p, k] for p, k in pasy), [])):
            if a < z < b_: q.append((z, ra + (rb - ra) * (z - a) / (b_ - a)))
    q.append(pr[-1]); m.lathe(q, lambda z: "BB_ZOLTY" if any(a < z < b_ for a, b_ in pasy) else "BB_OLIV", (0, 0, 0), 48)
    # zapalnik nosowy AN-M103 z wiatraczkiem, ogonowy z wiatraczkiem
    m.lathe([(zn_ - 0.075, 0.0), (zn_ - 0.075, 0.014), (zn_ - 0.055, 0.016), (zn_ - 0.05, 0.030), (zn_ - 0.012, 0.034), (zn_ + 0.004, 0.034)], "BB_BRAZ", (0, 0, 0), 20)
    for zz, r in ((zn_ - 0.066, 0.042), (zn_ + 1.30, 0.036)):
        for k in range(4 if zz > 0 else 2):
            a = k * math.pi / (2 if zz > 0 else 1) + 0.4; u = Vector((math.cos(a), math.sin(a), 0)); w = Vector((-math.sin(a), math.cos(a), 0.7)).normalized()
            m.box(u * r / 2 + Vector((0, 0, zz)), (r, 0.018, 0.0015), "BB_ALU", (u, w, u.cross(w)))
    m.cyl((0, 0, zn_ + 1.155), (0, 0, zn_ + 1.31), 0.012, "BB_BRAZ")
    # statecznik skrzynkowy: tuleja, 4 pióra na skos, kwadratowa skrzynka
    m.lathe([(zn_ + 1.02, 0.156), (zn_ + 1.10, 0.122), (zn_ + 1.18, 0.080), (zn_ + 1.20, 0.066)], "BB_OLIV", (0, 0, 0), 32)
    zk0, zk1, h = zn_ + 1.215, zn_ + LB - 0.075, RB - 0.002
    for k in range(4):
        a = math.radians(45 + 90 * k); u = Vector((math.cos(a), math.sin(a), 0)); L = h * math.sqrt(2) - 0.002
        P = [u * 0.150 + Vector((0, 0, zn_ + 1.04)), u * L + Vector((0, 0, zk0)), u * L + Vector((0, 0, zk1)), u * 0.05 + Vector((0, 0, zk1)), u * 0.066 + Vector((0, 0, zn_ + 1.20))]
        t = Vector((-u.y, u.x, 0)) * 0.0012; m.add([p + t for p in P] + [p - t for p in P], [(0, 1, 2, 3, 4), (9, 8, 7, 6, 5)] + [(i, 5 + i, 5 + (i + 1) % 5, (i + 1) % 5) for i in range(5)], "BB_OLIV")
        b0 = math.radians(90 * k); n = Vector((math.cos(b0), math.sin(b0), 0)); w = Vector((-n.y, n.x, 0)); m.box(n * h + Vector((0, 0, (zk0 + zk1) / 2)), (0.0025, 2 * h, zk1 - zk0), "BB_OLIV", (n, w, (0, 0, 1)))
    for dz in (-0.178, 0.178):                              # uszy 14 in
        m.box((0, RB + 0.001, dz), (0.034, 0.008, 0.075), "BB_OLIV")
        pts = [(0, RB + 0.002, dz - 0.020), (0, RB + 0.024, dz - 0.018), (0, RB + 0.034, dz), (0, RB + 0.024, dz + 0.018), (0, RB + 0.002, dz + 0.020)]; m.tube(pts, 0.006, "BB_STAL", 8)
    m.tube([(0.03, RB + 0.035, -0.26), (0.03, RB + 0.004, -0.36), (0.022, 0.12, zn_ + 0.05), (0.012, 0.03, zn_ - 0.06)], 0.0011, "BB_ALU", 4)   # drut uzbrajający
    m.tube([(0.03, RB + 0.035, 0.26), (0.03, RB + 0.004, 0.33), (0.02, 0.10, zn_ + 1.12), (0.006, 0.014, zn_ + 1.29)], 0.0011, "BB_ALU", 4)
    # napis na boku (obie strony), tekstura
    for e in (-1, 1):
        n = 9; V, UV = [], []
        for i in range(n):
            a = math.radians(-24 + 48 * i / (n - 1))
            for z in (0, 1): V.append((e * (RB + 0.0008) * math.cos(a), (RB + 0.0008) * math.sin(a), -0.21 + 0.42 * z)); UV.append((z if e < 0 else 1 - z, 1 - i / (n - 1)))
        m.add(V, [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(n - 1)], "BB_NAPIS", True, UV)
    return m


# ================================================================ torpeda Mk 13 i jej podwieszenie
def torpeda():
    m = M(); z0 = -LT / 2
    pr = [(z0 + 0.30 * (1 - math.cos(k / 12 * math.pi / 2)), RT * math.sin(k / 12 * math.pi / 2) ** 0.72 if k else 0.0) for k in range(13)]
    pr += [(z0 + 0.98, RT), (z0 + 0.985, RT - 0.003), (z0 + 0.995, RT - 0.003), (z0 + 1.0, RT), (z0 + 2.62, RT), (z0 + 2.625, RT - 0.003), (z0 + 2.635, RT - 0.003), (z0 + 2.64, RT), (z0 + 2.95, RT)]
    pr += [(z0 + 2.95 + 0.86 * k / 12, RT - (RT - 0.075) * (k / 12) ** 1.75) for k in range(1, 13)]
    m.lathe(pr, lambda z: "BB_GLOWICA" if z < z0 + 0.985 else "BB_TORP", (0, 0, 0), 56)
    for zz in (z0 + 0.96, z0 + 1.02, z0 + 2.60, z0 + 2.66):
        for k in range(28): a = k * math.tau / 28; m.nit((RT * math.cos(a), RT * math.sin(a), zz), (math.cos(a), math.sin(a), 0), 0.006, "BB_STAL")
    m.cyl((0, 0, z0 - 0.015), (0, 0, z0 + 0.03), 0.045, "BB_BRAZ", 24)
    zf0, zf1 = z0 + 3.28, z0 + 3.80; zr = z0 + LT             # pióra, stery, pierścień ogonowy (1944)
    rk = lambda z: RT - (RT - 0.075) * min(1, max(0, (z - z0 - 2.95) / 0.86)) ** 1.75
    for k in range(4):
        a = math.radians(90 * k); u = Vector((math.cos(a), math.sin(a), 0)); t = Vector((-u.y, u.x, 0)) * 0.005; Z_ = np.linspace(zf0, zf1, 6)
        P = [u * (rk(z) - 0.004) + Vector((0, 0, z)) for z in Z_] + [u * (RT - 0.004) + Vector((0, 0, zf1)), u * (RT - 0.004) + Vector((0, 0, zf1 - 0.22))]; n = len(P)
        m.add([p + t for p in P] + [p - t for p in P], [tuple(range(n)), tuple(range(2 * n - 1, n - 1, -1))] + [(i, n + i, n + (i + 1) % n, (i + 1) % n) for i in range(n)], "BB_TORP")
        m.box(u * 0.19 + Vector((0, 0, zf1 + 0.035)), (0.15, 0.008, 0.055), "BB_STAL", (u, Vector((-u.y, u.x, 0)), (0, 0, 1)))
    for r in (RT, RT - 0.006): m.lathe([(zr - 0.26, r), (zr - 0.02, r)], "BB_TORP", (0, 0, 0), 56)
    for z in (zr - 0.26, zr - 0.02): m.lathe([(z, RT - 0.006), (z, RT)], "BB_TORP", (0, 0, 0), 56)
    m.lathe([(z0 + 3.81, 0.075), (z0 + 3.90, 0.066), (z0 + 4.04, 0.045), (z0 + 4.09, 0.0)], "BB_STAL", (0, 0, 0), 24)
    for zz, kr in ((z0 + 3.87, 1), (z0 + 3.99, -1)):          # dwie śruby przeciwbieżne po 4 łopaty
        for k in range(4):
            a = k * math.pi / 2 + (0.5 if kr > 0 else 0.1); V = []
            for i in range(7):
                r = 0.055 + 0.185 * i / 6; c = 0.085 * math.sin((0.18 + 0.72 * i / 6) * math.pi) ** 0.7; sk = kr * math.atan2(0.9, r * 9)
                u = Vector((math.cos(a), math.sin(a), 0)); t = Vector((-u.y, u.x, 0)); w = t * math.cos(sk) + Vector((0, 0, 1)) * math.sin(sk)
                V += [u * r + w * c * e + Vector((0, 0, zz)) for e in (-0.6, -0.1, 0.55)]
            m.add(V, [(3 * i + j, 3 * i + j + 1, 3 * i + j + 4, 3 * i + j + 3) for i in range(6) for j in range(2)], "BB_BRAZ", True)
    for dz in (-0.381, 0.381): m.box((0, RT + 0.004, dz), (0.05, 0.02, 0.09), "BB_STAL")     # uszy 30 in
    return m


SKRZ = [t for n in ("RIG_WING_SKIN",) for p in G["meshes"][next(x for x in G["nodes"] if x.get("name") == n)["mesh"]]["primitives"] if G["materials"][p["material"]]["name"] == "MAT_Lower"
        for t in acc(p["attributes"]["POSITION"])[acc(p["indices"]).ravel().astype(int)].reshape(-1, 3, 3)]
def spod(x, z):
    """wysokość spodu skrzydła"""
    for t in SKRZ:
        a, b_, c = t; d = (b_[2] - c[2]) * (a[0] - c[0]) + (c[0] - b_[0]) * (a[2] - c[2])
        if abs(d) < 1e-9: continue
        u = ((b_[2] - c[2]) * (x - c[0]) + (c[0] - b_[0]) * (z - c[2])) / d; v = ((c[2] - a[2]) * (x - c[0]) + (a[0] - c[0]) * (z - c[2])) / d
        if u >= -1e-6 and v >= -1e-6 and u + v <= 1 + 1e-6: return float(u * a[1] + v * b_[1] + (1 - u - v) * c[1])
    raise ValueError((x, z))


def belka_torpedy():
    """dwie pary zastrzałów w V od skrzydła, belka z zamkiem, łoża z gumą i opaski linowe"""
    m = M(); yt = YT + RT
    m.box((XT, yt + 0.075, ZT), (0.085, 0.075, 1.36), "BB_TORP"); m.box((XT, yt + 0.030, ZT), (0.05, 0.03, 0.95), "BB_STAL")
    m.lathe([(0, 0.0), (0.03, 0.03), (0.09, 0.0425)], "BB_TORP", (XT, yt + 0.075, ZT - 0.77), 16)
    for dz in (-0.58, 0.58):
        z = ZT + dz
        for e in (-1, 1):
            a = Vector((XT + e * 0.05, yt + 0.075, z)); x = XT + e * 0.27; b_ = Vector((x, spod(x, z) + 0.01, z)); w = (b_ - a).normalized(); n = w.cross(Vector((0, 0, 1)))
            c = (a + b_) / 2; L = (b_ - a).length; pr = [(math.cos(k * math.tau / 16) * 0.055, math.sin(k * math.tau / 16) * 0.017) for k in range(16)]   # profil kroplowy
            V = [q + Vector((0, 0, 1)) * u * (1.35 if u > 0 else 0.8) + n * v for q in (a, b_) for u, v in pr]; m.add(V, [(k, (k + 1) % 16, 16 + (k + 1) % 16, 16 + k) for k in range(16)], "BB_TORP", True)
            s_ = spod(x + 0.05, z) - spod(x - 0.05, z); u = Vector((0.1, s_, 0)).normalized(); m.box(b_ - Vector((0, 0.012, 0)), (0.12, 0.012, 0.19), "BB_TORP", (u, Vector((-u.y, u.x, 0)), (0, 0, 1)))
            for p in (-0.045, 0.045):
                for q in (-0.075, 0.075): m.nit(b_ + u * p + Vector((0, -0.018, q)), (0, -1, 0), 0.007, "BB_STAL")
            g = math.radians(33); f = Vector((XT + e * math.sin(g) * (RT + 0.012), YT + math.cos(g) * (RT + 0.012), z)); nn = Vector((e * math.sin(g), math.cos(g), 0))   # rozpórka ze stopką
            m.cyl(f - nn * 0.012, f, 0.032, "BB_GUMA", 16); m.cyl(f, f + nn * 0.05, 0.011, "BB_STAL", 8); q = f + nn * 0.03; h = Vector((XT + e * 0.035, yt + 0.075, z)); w2 = (q - h).normalized()
            m.box((q + h) / 2, ((q - h).length + 0.03, 0.026, 0.036), "BB_STAL", (w2, Vector((0, 0, 1)).cross(w2), (0, 0, 1)))
    for dz in (-0.381, 0.381): m.box((XT, yt + 0.028, ZT + dz), (0.066, 0.05, 0.11), "BB_STAL")
    m.tube([(XT + 0.02, yt + 0.11, ZT - 0.2), (XT + 0.10, yt + 0.20, ZT - 0.24), (XT + 0.14, spod(XT + 0.16, ZT - 0.25) - 0.03, ZT - 0.25), (XT + 0.16, spod(XT + 0.16, ZT - 0.25) + 0.02, ZT - 0.25)], 0.009, "BB_KABEL")
    return m


# ================================================================ napis na bombie
hf = HersheyFonts(); hf.load_default_font("rowmans"); napis_png = os.path.join(OUT, "napis_bomba.png")
im = Image.new("RGB", (1024, 384), MAT["BB_OLIV"][0]); d = ImageDraw.Draw(im)
for t, y, h in (("BOMB GP 500 LB", 70, 62), ("AN-M64  TNT", 170, 62), ("LOT 18-44", 270, 44)):
    st = [k for k in hf.strokes_for_text(t)]; xs = [p[0] for k in st for p in k]; ys_ = [p[1] for k in st for p in k]; k = h / (max(ys_) - min(ys_)); ox = 512 - (min(xs) + max(xs)) / 2 * k
    for q in st: d.line([(ox + p[0] * k, y + (p[1] - min(ys_)) * k) for p in q], fill=MAT["BB_ZOLTY"][0], width=9, joint="curve")
im.save(napis_png)

# ================================================================ złożenie
# luz: ładunek na dolnych zaczepach nie może przebijać zamkniętych drzwi (konstrukcja skrzydła 45 mm)
for dx, y in ZACZEPY[:2]:
    for z, h in ((ZB + 0.72, RB), (ZB + 0.62, RB)):         # narożnik skrzynki statecznika
        w = szer(1 if dx > 0 else -1, y - h, z); assert w > abs(dx) + h + 0.03, (dx, y, z, w)
    for z in (ZB - 0.3, ZB, ZB + 0.3):
        for a in np.linspace(-80, 0, 9): a = math.radians(a); assert szer(1 if dx > 0 else -1, y + RB * math.sin(a), z) > abs(dx) + RB * math.cos(a) + 0.045, (z, a)
OS = {sg: drzwi(sg) for sg in (-1, 1)}
def cien(p):                                                # głębiej = ciemniej (komora otwarta tylko od dołu) + drobne zabrudzenia
    g = min(1, max(0, (p[1] - 3.45) / 1.0)); return max(0.3, 1.0 - 0.62 * g) * (0.93 + 0.07 * R.random())
km = komora(); bt = belka_torpedy()
for st, sl in (("L", -1), ("P", 1)):
    lus = lambda q: q.lustro() if sl < 0 else q
    obiekt(f"KOMORA_{st}", lus(km), cien=cien); obiekt(f"BELKA_TORP_{st}", lus(bt))
    for sg, nz in ((-1, "WEW"), (1, "ZEW")):
        dm, A, B, os_ = OS[sg]; o = Vector((sl * A.x, A.y, A.z)); ax = Vector((sl * os_.x, os_.y, os_.z))
        # skrzydło opada: koniec przy osi gondoli idzie w dół i na zewnątrz od środka komory
        kat = sl * sg * KAT; obiekt(f"PIV_DRZWI_BOMB_{st}_{nz}", lus(dm), o, {"axis": list(ax), "range_deg": [0.0, kat]})
    for i, (dx, y) in enumerate(ZACZEPY): obiekt(f"ZACZEP_{st}_{i}", None, (sl * (XC + dx), y, ZB))
    obiekt(f"ZACZEP_TORP_{st}", None, (sl * XT, YT, ZT))
obiekt("BOMBA_500", bomba()); obiekt("TORPEDA_MK13", torpeda())
for o in bpy.data.objects:
    if o.type == "MESH": o.data.calc_loop_triangles(); print(o.name, len(o.data.loop_triangles))
bpy.ops.export_scene.gltf(filepath=os.path.join(OUT, "KOMORY_BOMBOWE.glb"), export_format="GLB", export_extras=True, export_yup=True, export_vertex_color="ACTIVE", export_all_vertex_colors=False, export_animations=False)
