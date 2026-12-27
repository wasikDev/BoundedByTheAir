# Zestaw do budowania brył bazy: układ GRY (x wschód, y góra, z południe; metry), ściany z UV w metrach, barwa w wierzchołkach (RGB), światło nieba w alfie.
import os, math, random
import bpy
from mathutils import Vector as V, Matrix
from mathutils.bvhtree import BVHTree

KAFEL = {"drewno": (.5, 2.), "blacha": (.54, .54), "farba": (2., 2.), "plotno": (1.5, 1.5), "koral": (3., 3.), "beton": (5., 5.), "metal": (1., 1.),
         "druk": (1, 1), "druk2": (1, 1), "szyba": (1, 1), "LAGUNA": (1, 1), "PORT": (1, 1), "ZALOGA": (1, 1), "DZIENNIK": (1, 1), "WYNIKI": (1, 1), "METEO": (1, 1), "WIATRY": (1, 1), "RATUNEK": (1, 1), "plakat": (1, 1), "szklo": (1, 1), "lampa": (1, 1), "MAPA": (1, 1), "TABLICA": (1, 1)}
OBROC = {"x": Matrix.Rotation(0, 3, "Y")}
los = random.Random(1944)


def odc(kol, r=.12):
    """Odcień jednej deski."""
    j = 1 + los.uniform(-r, r); return tuple(min(1, c * j * (1 + los.uniform(-r, r) * .15)) for c in kol)


class Siatka:
    def __init__(s, nazwa, poz=(0, 0, 0), kat=0.):
        s.nazwa, s.M = nazwa, Matrix.Translation(V(poz)) @ Matrix.Rotation(math.radians(kat), 4, "Y")
        s.v, s.f, s.uv, s.kol, s.mat, s.gl = [], [], [], [], [], []

    def w(s, poz, kat=0., nachyl=None):
        """Podukład: kolejne bryły względem poz (obrót kat wokół pionu, potem macierz nachyl)."""
        k = Siatka.__new__(Siatka); k.__dict__ = dict(s.__dict__)
        k.M = s.M @ Matrix.Translation(V(poz)) @ Matrix.Rotation(math.radians(kat), 4, "Y") @ (nachyl.to_4x4() if nachyl else Matrix.Identity(4)); return k

    def sciana(s, p, mat, kol, krok=.7, uv=None, wzdluz=False, gladka=False, uv0=None):
        """Czworokąt p0..p3 (przeciwnie do zegara z zewnątrz), dzielony co krok. uv = 4 punkty (napisy); wzdluz: słoje wzdłuż p0→p1."""
        p = [V(q) for q in p]
        a, b = (p[1] - p[0]).length, (p[2] - p[1]).length
        if max(a, (p[3] - p[2]).length) < 1e-5 and b < 1e-5: return
        na, nb = max(1, math.ceil(a / krok)), max(1, math.ceil(b / krok))
        ku, kv = KAFEL[mat]; ou, ov = uv0 or ((los.random(), los.random()) if mat == "drewno" else (0, 0))
        o = len(s.v)
        for j in range(nb + 1):
            for i in range(na + 1):
                u, t = i / na, j / nb
                q = (p[0] * (1 - u) + p[1] * u) * (1 - t) + (p[3] * (1 - u) + p[2] * u) * t
                s.v.append(s.M @ q); s.kol.append(kol)
                if uv: e = [(uv[0][k] * (1 - u) + uv[1][k] * u) * (1 - t) + (uv[3][k] * (1 - u) + uv[2][k] * u) * t for k in (0, 1)]
                else: e = (ou + t * b / ku, ov + u * a / kv) if wzdluz else (ou + u * a / ku, ov + t * b / kv)
                s.uv.append(e)
        for j in range(nb):
            for i in range(na):
                k = o + j * (na + 1) + i
                s.f.append((k, k + 1, k + na + 2, k + na + 1)); s.mat.append(mat); s.gl.append(gladka)

    def dwustronna(s, p, mat, kol, **k):
        s.sciana(p, mat, kol, **k); u = k.pop("uv", None)
        s.sciana([p[1], p[0], p[3], p[2]], mat, kol, uv=[u[1], u[0], u[3], u[2]] if u else None, **k)

    def klocek(s, c, r, mat, kol, krok=.7, bez="", R=None):
        """Prostopadłościan o środku c i wymiarach r; bez: pominięte ściany z „+x-x+y-y+z-z”. R: macierz obrotu 3×3."""
        c = V(c); h = V(r) / 2
        for os, zn in ((0, 1), (0, -1), (1, 1), (1, -1), (2, 1), (2, -1)):
            if ("+" if zn > 0 else "-") + "xyz"[os] in bez: continue
            i, j = [(1, 2), (2, 0), (0, 1)][os]
            if r[i] > r[j]: a, b, od = j, i, -1     # V (słoje) wzdłuż dłuższego boku
            else: a, b, od = i, j, 1
            pts = []
            for sa, sb in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                q = V((0, 0, 0)); q[os] = zn * h[os]; q[a] = sa * h[a]; q[b] = sb * h[b]
                pts.append((R @ q if R else q) + c)
            if zn * od < 0: pts = [pts[1], pts[0], pts[3], pts[2]]
            s.sciana(pts, mat, kol, krok)

    def belka(s, a, b, sz, wy, mat, kol, krok=1.):
        """Belka od a do b o przekroju sz × wy."""
        a, b = V(a), V(b); d = (b - a); z = d.normalized(); g = V((0, 1, 0)) if abs(z.y) < .95 else V((1, 0, 0))
        x = g.cross(z).normalized(); y = z.cross(x)
        s.klocek((a + b) / 2, (sz, wy, d.length), mat, kol, krok, R=Matrix((x, y, z)).transposed())

    def walec(s, a, b, r0, r1, n, mat, kol, dna=True, krok=1.2):
        a, b = V(a), V(b); z = (b - a).normalized(); g = V((0, 1, 0)) if abs(z.y) < .9 else V((1, 0, 0)); x = g.cross(z).normalized(); y = z.cross(x)
        K = [(math.cos(2 * math.pi * i / n) * x + math.sin(2 * math.pi * i / n) * y) for i in range(n + 1)]
        ku, kv = KAFEL[mat]; L = (b - a).length; m = max(1, math.ceil(L / krok)); o = len(s.v)
        for j in range(m + 1):
            for i in range(n + 1):
                r = r0 + (r1 - r0) * j / m
                s.v.append(s.M @ (a + z * L * j / m + K[i] * r)); s.kol.append(kol); s.uv.append((i / n * 2 * math.pi * max(r0, r1) / ku, L * j / m / kv))
        for j in range(m):
            for i in range(n):
                k = o + j * (n + 1) + i; s.f.append((k, k + 1, k + n + 2, k + n + 1)); s.mat.append(mat); s.gl.append(True)
        if dna:
            for c, r, zn in ((a, r0, -1), (b, r1, 1)):
                if r < 1e-4: continue
                o = len(s.v)
                for i in range(n): s.v.append(s.M @ (c + K[i] * r)); s.kol.append(kol); s.uv.append((K[i].dot(x) * r / ku, K[i].dot(y) * r / kv))
                s.f.append(tuple(range(o, o + n))[::zn]); s.mat.append(mat); s.gl.append(False)

    def obiekt(s, rodzic=None):
        me = bpy.data.meshes.new(s.nazwa)
        me.from_pydata([(q.x, -q.z, q.y) for q in s.v], [], s.f)      # gra → Blender (glTF z +Y w górę odwraca to z powrotem)
        nz = sorted(set(s.mat)); [me.materials.append(material(n)) for n in nz]
        uv = me.uv_layers.new(name="UVMap"); kol = me.color_attributes.new("Col", "FLOAT_COLOR", "POINT")
        for i, p in enumerate(me.polygons):
            p.material_index = nz.index(s.mat[i]); p.use_smooth = s.gl[i]
            for li in p.loop_indices: uv.data[li].uv = s.uv[me.loops[li].vertex_index]
        for i, c in enumerate(s.kol): kol.data[i].color = (*c, 1)
        ob = bpy.data.objects.new(s.nazwa, me); bpy.context.collection.objects.link(ob); return ob


TEX = ""


def material(n):
    if n in bpy.data.materials: return bpy.data.materials[n]
    m = bpy.data.materials.new(n); m.use_nodes = True; N, L = m.node_tree.nodes, m.node_tree.links; b = N["Principled BSDF"]
    b.inputs["Roughness"].default_value = {"metal": .55, "blacha": .6, "szklo": .1}.get(n, .85)
    if n == "lampa": b.inputs["Emission Color"].default_value = (1, .78, .5, 1); b.inputs["Emission Strength"].default_value = 12; return m
    m.use_backface_culling = True
    at = N.new("ShaderNodeVertexColor"); at.layer_name = "Col"
    if n in KAFEL and n.isupper() and n not in ("MAPA", "TABLICA") or n == "szyba": return m
    plik = {"druk": "druki.png", "druk2": "druki2.png", "plakat": "plakaty.png", "MAPA": "/tmp/mapa_podglad.png", "TABLICA": "/tmp/tablica_podglad.png", "szklo": None}.get(n, n + "_kolor.jpg")
    if plik is not None and plik[0] == "/" and not os.path.exists(plik): return m
    if plik is None: b.inputs["Base Color"].default_value = (.03, .04, .045, 1); return m
    t = N.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(plik if plik[0] == "/" else f"{TEX}/{plik}")
    x = N.new("ShaderNodeMix"); x.data_type = "RGBA"; x.blend_type = "MULTIPLY"; x.inputs["Factor"].default_value = 1
    L.new(t.outputs["Color"], x.inputs[6]); L.new(at.outputs["Color"], x.inputs[7]); L.new(x.outputs[2], b.inputs["Base Color"])
    if n not in ("druk", "druk2", "plakat", "MAPA", "TABLICA"):
        g = N.new("ShaderNodeTexImage"); g.image = bpy.data.images.load(f"{TEX}/{n}_normal.png"); g.image.colorspace_settings.name = "Non-Color"
        nm = N.new("ShaderNodeNormalMap"); L.new(g.outputs["Color"], nm.inputs["Color"]); L.new(nm.outputs["Normal"], b.inputs["Normal"])
    return m


def swiatlo_nieba(obiekty, grunt, promienie=40, odbicie=.20):
    """Alfa barwy = ułamek światła rozproszonego docierający do wierzchołka: niebo 1, ziemia 0,45, zasłonięte kierunki = odbicie.
    grunt = funkcja wysokości terenu do zderzeń promieni (płaszczyzna na 2,5 m)."""
    wv, wf = [], []
    for o in obiekty:
        k = len(wv); wv += [v.co.copy() for v in o.data.vertices]
        szk = [i for i, m in enumerate(o.data.materials) if m.name in ("lampa", "szyba")]
        wf += [tuple(k + i for i in p.vertices) for p in o.data.polygons if p.material_index not in szk]
    k = len(wv); wv += [V(q) for q in grunt]; wf.append((k, k + 1, k + 2, k + 3))
    B = BVHTree.FromPolygons(wv, wf); r = random.Random(5)
    kier = []
    for i in range(promienie):   # kosinusowo wokół +Z
        u, f = (i + .5) / promienie, i * 2.39996
        kier.append(V((math.sqrt(u) * math.cos(f), math.sqrt(u) * math.sin(f), math.sqrt(1 - u))))
    for o in obiekty:
        me = o.data; nr = [V((0, 0, 0)) for _ in me.vertices]
        for p in me.polygons:
            for i in p.vertices: nr[i] += p.normal
        kol = me.color_attributes["Col"]
        for i, vv in enumerate(me.vertices):
            n = nr[i].normalized() if nr[i].length > 0 else V((0, 0, 1)); q = n.to_track_quat("Z", "Y"); s = 0; p0 = vv.co + n * .012
            for d in kier:
                dd = q @ d; h = B.ray_cast(p0, dd, 25)
                s += odbicie if h[0] is not None and h[0].z != 2.5 else (1 if dd.z > 0 else .45) if h[0] is None else .45
            c = kol.data[i].color; kol.data[i].color = (c[0], c[1], c[2], min(1, s / promienie))


def zakamarki(obiekty, zasieg=.45, sila=.62, promienie=20):
    """Przyciemnia barwę w kątach, pod blatami i między przedmiotami (jak metoda ze stanowiska radia): krótkie promienie wokół normalnej."""
    r = random.Random(9); kier = []
    for i in range(promienie): u, f = (i + .5) / promienie, i * 2.39996; kier.append(V((math.sqrt(u) * math.cos(f), math.sqrt(u) * math.sin(f), math.sqrt(1 - u))))
    wv, wf = [], []
    for o in obiekty:
        k = len(wv); wv += [v.co.copy() for v in o.data.vertices]; wf += [tuple(k + i for i in p.vertices) for p in o.data.polygons]
    B = BVHTree.FromPolygons(wv, wf)
    for o in obiekty:
        me = o.data; kol = me.color_attributes["Col"]; nr = [V((0, 0, 0)) for _ in me.vertices]; bez = {i for i, m in enumerate(me.materials) if m.name in ("lampa", "szyba") or m.name.isupper()}; stop = set()
        for p in me.polygons:
            for i in p.vertices: nr[i] += p.normal
            if p.material_index in bez: stop.update(p.vertices)
        for i, vv in enumerate(me.vertices):
            if i in stop or nr[i].length == 0: continue
            n = nr[i].normalized(); q = n.to_track_quat("Z", "Y"); p0 = vv.co + n * .006; s = 0
            for d in kier:
                h = B.ray_cast(p0, q @ d, zasieg)
                if h[0] is not None: s += 1 - h[3] / zasieg
            m = 1 - sila * s / promienie; c = kol.data[i].color; kol.data[i].color = (c[0] * m, c[1] * m, c[2] * m, c[3])
