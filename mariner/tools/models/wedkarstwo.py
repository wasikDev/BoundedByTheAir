"""Modele do łowienia: 7 ryb rafowych Wysp Marshalla i linka ręczna na drewnianej listewce (zestaw z tratwy ratunkowej).

Użycie: python3 wedkarstwo.py KATALOG_GLB [KATALOG_PODGLĄDU]
Ryby długości 1 m (gra skaluje według masy), pysk w +Y Blendera. Kolory na wierzchołkach (Col), bez tekstur.
Kształty i ubarwienie z opisów gatunków, na oko — bez pomiarów z okazów."""
import bpy, math, sys, os
import numpy as np

NS, NR = 120, 56   # przekroje wzdłuż, punkty na obwodzie


def lin(c): return tuple(((v / 255) / 12.92 if v / 255 <= 0.04045 else ((v / 255 + 0.055) / 1.055) ** 2.4) for v in c)


def interp(t, pk):
    x = np.array([p[0] for p in pk]); y = np.array([p[1] for p in pk])
    # gładko (monotonicznie) między punktami
    i = np.clip(np.searchsorted(x, t) - 1, 0, len(x) - 2); u = (t - x[i]) / (x[i + 1] - x[i]); m = np.gradient(y, x); h = x[i + 1] - x[i]
    return ((2 * u**3 - 3 * u**2 + 1) * y[i] + (u**3 - 2 * u**2 + u) * h * m[i] + (-2 * u**3 + 3 * u**2) * y[i + 1] + (u**3 - u**2) * h * m[i + 1])


def szum(a, b, s=0):
    v = np.sin(a * 127.1 + b * 311.7 + s) * 43758.5453
    return v - np.floor(v)


def plamy(t, w, nt, nw, udzial, r, s=0.0, wyd=1.0):
    """Okrągłe, rozmyte plamy w przesuniętych oczkach siatki: 0…1. nt, nw: oczka wzdłuż i na pół obwodu, udzial: ile oczek ma plamę."""
    a, b = t * nt, np.arcsin(np.clip(w, -1, 1)) / np.pi * nw; m = np.zeros(np.shape(t))
    for di in (-1, 0, 1):
        for dj in (-1, 0, 1):
            i, j = np.floor(a) + di, np.floor(b) + dj
            x, y = i + .5 + .5 * (szum(i, j, s) - .5), j + .5 + .5 * (szum(i, j, s + 1.7) - .5)
            d = np.hypot((a - x) / wyd, b - y) / (r * (.75 + .5 * szum(i, j, s + 3.1)))
            m = np.maximum(m, np.where(szum(i, j, s + 5.3) < udzial, np.clip((1.25 - d) / .5, 0, 1), 0))
    return m


# grzbiet, brzuch: (t od pyska, wysokość jako ułamek długości); gr: grubość; kolor(t, w -1 brzuch…1 grzbiet) → RGB
def gat():
    C = np.array
    def mix(a, b, u): return a + (b - a) * np.clip(u, 0, 1)[..., None]
    def zwykle(grz, bok, brz):
        return lambda t, w: np.where((w > 0)[..., None], mix(C(bok, float), C(grz, float), w * 1.3), mix(C(bok, float), C(brz, float), -w * 1.2))
    lucjan = [(0, 0), (.06, .055), (.16, .13), (.30, .185), (.45, .175), (.65, .115), (.80, .055), (.87, .042)]
    lbrz = [(0, -.005), (.06, -.04), (.16, -.095), (.30, -.135), (.45, -.135), (.65, -.09), (.80, -.045), (.87, -.042)]
    g = {}
    b = zwykle((92, 34, 30), (168, 62, 48), (205, 128, 104))
    def bohar(t, w):
        k = b(t, w); return mix(k, k * .82, plamy(t, w, 26, 9, .5, .5))
    g["lucjan_czerwony"] = dict(grz=lucjan, brz=lbrz, gr=.075, kolor=bohar, pletwy=(96, 30, 28), ogon="lekki", gora=[(.26, .095), (.40, .085), (.55, .06), (.66, .075), (.76, .02)], dol=[(.60, .02), (.64, .075), (.74, .02)])
    gb = [(0, 0), (.05, .06), (.13, .15), (.25, .225), (.40, .215), (.62, .13), (.80, .055), (.87, .042)]
    gg = zwykle((178, 44, 44), (214, 84, 72), (236, 168, 150))
    g["lucjan_garbaty"] = dict(grz=gb, brz=lbrz, gr=.07, kolor=gg, pletwy=(120, 26, 36), ogon="lopata", gora=[(.24, .08), (.40, .075), (.58, .06), (.70, .08), (.78, .02)], dol=[(.60, .02), (.66, .09), (.76, .02)])
    kb = [(0, 0), (.05, .075), (.14, .145), (.30, .185), (.48, .165), (.68, .085), (.82, .026), (.87, .018)]
    kd = [(0, -.01), (.05, -.05), (.14, -.10), (.30, -.145), (.48, -.145), (.68, -.08), (.82, -.024), (.87, -.018)]
    kk = zwykle((52, 92, 118), (138, 164, 158), (212, 214, 200))
    def karanks(t, w):
        k = kk(t, w); p = plamy(t, w, 34, 12, .45, .30) * np.clip((w + .55) * 4, 0, 1) * np.clip((t - .10) * 20, 0, 1)
        return mix(k, C((24, 46, 92), float), p)
    g["karanks"] = dict(grz=kb, brz=kd, gr=.062, kolor=karanks, pletwy=(28, 104, 200), ogon="widelec", gora=[(.36, .02), (.42, .13), (.50, .05), (.66, .03), (.80, .015)], dol=[(.46, .02), (.52, .11), (.60, .045), (.80, .015)], piers_dl=.24)
    wb = [(0, 0), (.06, .05), (.18, .105), (.34, .135), (.55, .125), (.72, .085), (.82, .062), (.88, .06)]
    wd = [(0, -.02), (.06, -.055), (.18, -.10), (.34, -.12), (.55, -.115), (.72, -.075), (.82, -.058), (.88, -.058)]
    def granik(t, w):
        k = np.broadcast_to(C((66, 44, 34), float), t.shape + (3,)).copy()
        pas = np.sin(t * 46) > .45; k = np.where((pas & (t > .5))[..., None], C((112, 86, 70), float), k)
        k = mix(k, C((20, 16, 20), float), plamy(t, w, 26, 10, .9, .40)); k = mix(k, C((48, 128, 220), float), plamy(t, w, 26, 10, .9, .24)); return k
    g["granik_pawi"] = dict(grz=wb, brz=wd, gr=.085, kolor=granik, pletwy=(36, 40, 78), ogon="okragly", gora=[(.26, .06), (.40, .065), (.60, .075), (.72, .095), (.80, .02)], dol=[(.62, .02), (.68, .08), (.77, .02)])
    eb = [(0, -.02), (.10, .035), (.22, .105), (.34, .14), (.50, .13), (.68, .085), (.82, .042), (.88, .034)]
    ed = [(0, -.035), (.10, -.065), (.22, -.095), (.34, -.11), (.50, -.108), (.68, -.072), (.82, -.036), (.88, -.034)]
    ee = zwykle((112, 118, 104), (158, 160, 142), (214, 212, 198))
    def letr(t, w):
        k = ee(t, w); return mix(k, k * .72, plamy(t, w, 11, 5, .55, .55, 3) * np.clip((t - .24) * 12, 0, 1))
    g["letrinus_dlugopyski"] = dict(grz=eb, brz=ed, gr=.066, kolor=letr, pletwy=(150, 128, 110), ogon="widelec_maly", gora=[(.30, .06), (.45, .065), (.62, .055), (.72, .06), (.79, .015)], dol=[(.62, .015), (.67, .055), (.76, .015)])
    mb = [(0, 0), (.05, .085), (.13, .155), (.26, .20), (.44, .185), (.64, .11), (.80, .05), (.87, .04)]
    md = [(0, -.02), (.05, -.06), (.13, -.11), (.26, -.15), (.44, -.15), (.64, -.09), (.80, -.042), (.87, -.04)]
    mm = zwykle((86, 92, 96), (176, 182, 180), (226, 226, 220))
    def wielk(t, w):
        k = mm(t, w); return mix(k, k * .80, plamy(t, w, 22, 8, 1, .42))
    g["letrinus_wielkooki"] = dict(grz=mb, brz=md, gr=.075, kolor=wielk, pletwy=(182, 120, 84), ogon="widelec_maly", oko=.040, gora=[(.26, .07), (.42, .07), (.60, .055), (.70, .06), (.78, .015)], dol=[(.60, .015), (.66, .055), (.75, .015)])
    bb_ = [(0, -.012), (.08, .012), (.20, .04), (.36, .062), (.55, .064), (.72, .052), (.84, .034), (.90, .03)]
    bd = [(0, -.02), (.08, -.034), (.20, -.052), (.36, -.066), (.55, -.066), (.72, -.05), (.84, -.032), (.90, -.03)]
    br = zwykle((70, 84, 84), (168, 178, 176), (228, 230, 226))
    def barak(t, w):
        k = br(t, w); p = (np.sin(t * 118) > .35) & (w > .25) & (t > .22); k = np.where(p[..., None], k * .66, k)
        q = plamy(t, w, 24, 6, .35, .36, 9, 1.4) * np.clip(-w * 6, 0, 1) * np.clip((t - .4) * 15, 0, 1); return mix(k, C((40, 40, 44), float), q)
    g["barakuda"] = dict(grz=bb_, brz=bd, gr=.05, kolor=barak, pletwy=(60, 62, 66), ogon="widelec", gora=[(.42, .01), (.45, .07), (.52, .015), (.54, 0), (.70, 0), (.72, .075), (.80, .015)], dol=[(.70, 0), (.72, .07), (.80, .015)], paszcza=.10)
    return g


def siatka(nazwa, v, f, kol, rough=.32, gladko=True):
    me = bpy.data.meshes.new(nazwa); me.from_pydata([tuple(map(float, p)) for p in v], [], [tuple(int(i) for i in q) for q in f]); me.update()
    ca = me.color_attributes.new("Col", "FLOAT_COLOR", "POINT")
    ca.data.foreach_set("color", np.array([lin(np.clip(c, 0, 255)) + (1.0,) for c in kol], dtype=np.float32).ravel())
    if gladko: me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    o = bpy.data.objects.new(nazwa, me); bpy.context.scene.collection.objects.link(o)
    m = bpy.data.materials.new("M_" + nazwa); m.use_nodes = True; nt = m.node_tree; b = nt.nodes["Principled BSDF"]
    a = nt.nodes.new("ShaderNodeVertexColor"); a.layer_name = "Col"; nt.links.new(a.outputs[0], b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = rough; m.use_backface_culling = False
    me.materials.append(m); return o


def pletwa(pts, kol, gr=.0035, promienie=True):
    """Płetwa z dwóch łańcuchów (nasada, brzeg) punktów 3D: cienka, dwustronna, z prążkami promieni."""
    a, b = np.array(pts[0], float), np.array(pts[1], float); n = len(a); K = 5; v, k = [], []
    for i in range(n):
        for j in range(K):
            u = j / (K - 1); v.append(a[i] * (1 - u) + b[i] * u); c = np.array(kol, float) * (1.0 - .25 * u)
            k.append(c * (.78 if promienie and i % 2 else 1.08))
    f = [(i * K + j, (i + 1) * K + j, (i + 1) * K + j + 1, i * K + j + 1) for i in range(n - 1) for j in range(K - 1)]
    return v, f, k


def ryba(nazwa, g):
    t = np.linspace(0, 1, NS) ** 1.0; konc = g["grz"][-1][0]; tt = t * konc
    up, dn = interp(tt, g["grz"]), interp(tt, g["brz"])
    v, k = [], []
    gr = interp(tt, [(0, .012), (.06, g["gr"] * .55), (.18, g["gr"] * .92), (.32, g["gr"]), (.55, g["gr"] * .78), (.75, g["gr"] * .32), (konc, .009)])
    fi = np.linspace(0, 2 * np.pi, NR, endpoint=False)
    for i in range(NS):
        sr, pol = (up[i] + dn[i]) / 2, max((up[i] - dn[i]) / 2, .004)
        ww = np.sin(fi); x = np.sign(np.cos(fi)) * np.abs(np.cos(fi)) ** .9 * gr[i] * (1 - .25 * np.maximum(ww, 0) ** 2); z = sr + ww * pol
        c = g["kolor"](np.full(NR, tt[i]), ww)
        for q in range(NR):
            kol = np.array(c[q], float); d = tt[i]
            pm = g.get("paszcza", .045)
            if d < pm and abs(z[q] - (sr - pol * .25)) < .0045: kol = np.array((46, 22, 22.))              # szczelina pyska
            luk = .205 + .035 * (1 - ww[q] ** 2) if nazwa != "barakuda" else .235 + .02 * (1 - ww[q] ** 2)
            kol = kol * (1 - .42 * math.exp(-((d - luk) / .007) ** 2) * min(1, max(0, (.9 - abs(ww[q])) * 5)))                                     # krawędź pokrywy skrzelowej
            if d > .24: kol = kol * (1 + .10 * ((int(d * 150) + q) % 2))                                    # łuski
            u = min(1, max(0, (d - konc + .05) / .045)); kol = kol * (1 - u) + np.array(g["pletwy"], float) * u   # przejście w ogon
            v.append((x[q], -d, z[q])); k.append(kol)
    f = [(i * NR + q, i * NR + (q + 1) % NR, (i + 1) * NR + (q + 1) % NR, (i + 1) * NR + q) for i in range(NS - 1) for q in range(NR)]
    f += [tuple(range(NR))[::-1], tuple((NS - 1) * NR + q for q in range(NR))]
    def dodaj(p):
        n0 = len(v); v.extend(p[0]); f.extend(tuple(a + n0 for a in q) for q in p[1]); k.extend(p[2])
    P = g["pletwy"]
    for (pk, zn, prof) in ((g["gora"], 1, g["grz"]), (g["dol"], -1, g["brz"])):   # grzbietowa i odbytowa
        s = np.linspace(pk[0][0], pk[-1][0], 25); h = np.interp(s, [a[0] for a in pk], [a[1] for a in pk]); b = interp(s, prof)
        if zn > 0 and len(pk) == 5 and nazwa not in ("karanks",): h = h * (1 - .16 * (np.arange(25) % 2) * (s < .58))      # kolce
        dodaj(pletwa(([(0, -a, z - zn * .008) for a, z in zip(s, b)], [(0, -(a + hh * .45), z + zn * hh) for a, z, hh in zip(s, b, h)]), P))
    # ogon
    rodz = g["ogon"]; w0 = up[-1]; w1 = dn[-1]; m = 21; u = np.linspace(-1, 1, m)
    rozp, dl, wc = dict(lekki=(.135, .15, .22), lopata=(.15, .17, .30), widelec=(.165, .19, .72), widelec_maly=(.13, .16, .42), okragly=(.085, .13, -.25))[rodz]
    ks = dl * (1 - wc * (1 - np.abs(u) ** 1.3)) if wc > 0 else dl * (1 - .35 * np.abs(u) ** 2.5)
    dodaj(pletwa(([(0, -(konc - .03), (w0 + w1) / 2 + a * (w0 - w1) / 2) for a in u], [(0, -(konc + d), (w0 + w1) / 2 + a * rozp) for a, d in zip(u, ks)]), P))
    # piersiowe i brzuszne
    pd = g.get("piers_dl", .15); s0 = .25; z0 = float(interp(np.array([s0]), g["brz"])[0]) * .45; gx = float(np.interp(s0, tt, gr)) * .93
    for zn in (-1, 1):
        q = np.linspace(-1, 1, 13)
        dodaj(pletwa(([(zn * gx, -s0, z0 + a * .016) for a in q], [(zn * (gx + pd * .42), -(s0 + pd * (1 - .45 * abs(a - .3) ** 1.8)), z0 - .01 + a * pd * .22) for a in q]), np.array(P) * .5 + np.array(g["kolor"](np.array([.3]), np.array([0.]))[0]) * .5))
        zb = float(interp(np.array([.30]), g["brz"])[0])
        dodaj(pletwa(([(zn * gx * .35, -(.29 + a * .012), zb + .008) for a in q], [(zn * (gx * .35 + .03), -(.36 + a * .035), zb - .055 + a * .018) for a in q]), P))
    o = siatka("RYBA_" + nazwa, v, f, k)
    # oczy
    r = g.get("oko", .024 if nazwa != "barakuda" else .017); te = .115 if nazwa not in ("barakuda", "letrinus_dlugopyski") else (.135 if nazwa == "barakuda" else .17)
    ze = float(interp(np.array([te]), g["grz"])[0]) * .42 + (.002 if nazwa != "letrinus_dlugopyski" else .012); xe = float(np.interp(te, tt, gr)) * .82
    vo, fo, ko = [], [], []
    for zn in (-1, 1):
        n0 = len(vo); A, B = 18, 7
        for i in range(B + 1):
            th = i / B * math.pi / 2
            for j in range(A):
                ph = j / A * 2 * math.pi; rr = math.sin(th) * r
                vo.append((zn * (xe + math.cos(th) * r * .45), -te + rr * math.cos(ph), ze + rr * math.sin(ph)))
                ko.append((10, 10, 12) if i <= 3 else ((210, 170, 70) if i <= 5 else (50, 40, 36)))
        fo += [(n0 + i * A + j, n0 + i * A + (j + 1) % A, n0 + (i + 1) * A + (j + 1) % A, n0 + (i + 1) * A + j) for i in range(B) for j in range(A)]
    e = siatka("OCZY_" + nazwa, vo, fo, ko, rough=.06)
    bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); e.select_set(True); bpy.context.view_layer.objects.active = o; bpy.ops.object.join()
    return o


def linka():
    """Listewka 20 × 5 × 0,9 cm z wycięciami na końcach, zwój bawełnianej linki, ołowiany ciężarek, haczyk z piórem."""
    rng = np.random.default_rng(4); v, f, k = [], [], []
    obr = [(-.025, -.10), (-.011, -.10), (0, -.086), (.011, -.10), (.025, -.10), (.025, .10), (.011, .10), (0, .086), (-.011, .10), (-.025, .10)]
    for y in (-.0045, .0045):
        for x, z in obr: v.append((x, y, z)); k.append(np.array((168, 128, 80)) * (.92 + .16 * rng.random()))
    n = len(obr); f += [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]
    for o0, od in ((0, False), (n, True)):
        for q in ((0, 1, 2, 7, 8, 9), (2, 3, 4, 5, 6, 7)): f.append(tuple(o0 + i for i in (q if od else q[::-1])))
    d = siatka("LINKA_LISTEWKA", v, f, k, rough=.75, gladko=False)
    def rurka(p, r, kol, nn=6, zamknij=False):
        p = np.array(p, float); vv, ff, kk = [], [], []; T = np.gradient(p, axis=0); T /= np.linalg.norm(T, axis=1)[:, None] + 1e-12
        for i in range(len(p)):
            a = np.cross(T[i], (0, 0, 1) if abs(T[i][2]) < .9 else (1, 0, 0)); a /= np.linalg.norm(a); b = np.cross(T[i], a)
            rr = r[i] if hasattr(r, "__len__") else r
            for j in range(nn):
                q = j / nn * 2 * math.pi; vv.append(p[i] + (a * math.cos(q) + b * math.sin(q)) * rr); kk.append(np.array(kol, float) * (1 if (i + j) % 3 else .84))
        ff = [(i * nn + j, i * nn + (j + 1) % nn, (i + 1) * nn + (j + 1) % nn, (i + 1) * nn + j) for i in range(len(p) - 1) for j in range(nn)]
        return vv, ff, kk
    p = []   # zwój: linka wzdłuż listewki, przez wycięcia
    for w in range(46):
        x = -.0105 + .021 * ((w * .618) % 1); y = .0052 + .0011 * (w // 9); zz = .0865 + .0008 * (w // 9)
        p += [(x, y + a * .0004, z) for a, z in zip(rng.random(6), np.linspace(-zz * .97, zz * .97, 6))] + [(x * .6, 0, zz + .001)]
        p += [(-x, -y - a * .0004, z) for a, z in zip(rng.random(6), np.linspace(zz * .97, -zz * .97, 6))] + [(x * .6, 0, -zz - .001)]
    koniec = [(.004 + .02 * u, .006 + .05 * math.sin(u * 2.2), -.088 - .11 * u) for u in np.linspace(0, 1, 14)]
    zw = siatka("LINKA_ZWOJ", *rurka(p + koniec, .0009, (214, 202, 168), 5), rough=.9)
    e = np.array(koniec[-1]); kie = np.array((.15, -.1, -1.0)); kie /= np.linalg.norm(kie)
    s = np.linspace(0, 1, 12); ol = siatka("LINKA_OLOW", *rurka([e + kie * .026 * a for a in s], [.0012 + .0048 * math.sin(math.pi * a) ** .7 for a in s], (98, 100, 104), 12), rough=.5)
    h0 = e + kie * .026; tr = [h0 + kie * .03 * a for a in np.linspace(0, 1, 6)]; tr1 = siatka("LINKA_PRZYPON", *rurka(tr, .0006, (170, 172, 176), 5), rough=.3)
    q = tr[-1]; hk = [q + np.array((0, 0, -.026 * a)) for a in np.linspace(0, 1, 6)] + [q + np.array((.0085 * (1 - math.cos(a)), 0, -.026 - .0085 * math.sin(a))) for a in np.linspace(.2, math.pi, 12)] + [q + np.array((.017, 0, -.026 + .009 * a)) for a in (.4, .8, 1.0)]
    ha = siatka("LINKA_HACZYK", *rurka(hk, [.0011] * (len(hk) - 2) + [.0008, .0002], (188, 190, 194), 8), rough=.22)
    vv, ff, kk = [], [], []   # przynęta z białych i czerwonych piór wokół trzonka
    for i in range(16):
        a = i / 16 * 2 * math.pi; n0 = len(vv); kol = (232, 228, 214) if i % 4 else (176, 34, 30); l = .034 + .008 * rng.random()
        for u in np.linspace(0, 1, 5):
            r = .0014 + .0075 * u ** 1.4; sz = .0022 * math.sin(math.pi * min(1, u * .85 + .1))
            c = q + np.array((math.cos(a) * r, math.sin(a) * r, -.004 - l * u)); t = np.array((-math.sin(a), math.cos(a), 0)) * sz
            vv += [c - t, c + t]; kk += [np.array(kol) * (.8 + .25 * u)] * 2
        ff += [(n0 + 2 * j, n0 + 2 * j + 1, n0 + 2 * j + 3, n0 + 2 * j + 2) for j in range(4)]
    pi = siatka("LINKA_PIORA", vv, ff, kk, rough=.8)
    return [d, zw, ol, tr1, ha, pi]


def eksport(obj, plik):
    bpy.ops.object.select_all(action="DESELECT")
    for o in obj: o.select_set(True)
    bpy.ops.export_scene.gltf(filepath=plik, use_selection=True, export_format="GLB", export_yup=True, export_vertex_color="ACTIVE", export_all_vertex_colors=True)
    print(os.path.basename(plik), sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in obj), "trójkątów,", os.path.getsize(plik) // 1024, "KB")


def podglad(rys, ln, kat):
    sc = bpy.context.scene; sc.render.engine = "CYCLES"; sc.cycles.samples = 40; sc.cycles.use_denoising = False
    try: sc.cycles.use_denoising = True
    except Exception: pass
    sc.view_settings.view_transform = "Standard"
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (.62, .70, .78, 1); w.node_tree.nodes["Background"].inputs[1].default_value = .55
    s = bpy.data.lights.new("s", "SUN"); s.energy = 2.6; s.angle = .1; so = bpy.data.objects.new("s", s); so.rotation_euler = (math.radians(35), math.radians(40), 0); sc.collection.objects.link(so)
    c = bpy.data.cameras.new("k"); c.type = "ORTHO"; co = bpy.data.objects.new("k", c); sc.collection.objects.link(co); sc.camera = co
    me = bpy.data.meshes.new("tlo"); me.from_pydata([(-1.2, -20, -20), (-1.2, 20, -20), (-1.2, 20, 20), (-1.2, -20, 20)], [], [(0, 1, 2, 3)]); t = bpy.data.objects.new("tlo", me); sc.collection.objects.link(t)
    m = bpy.data.materials.new("tlo"); m.use_nodes = True; m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (.30, .36, .38, 1); m.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 1; me.materials.append(m)
    ukl = [(0, 0), (1, 0), (0, 1), (1, 1), (0, 2), (1, 2), (0, 3)]
    for o, (i, j) in zip(rys, ukl): o.location = (0, .62 - i * 1.24, 1.08 - j * .60)
    from mathutils import Matrix
    for o in ln: o.matrix_world = Matrix(((0, 2.4, 0, .1), (0, 0, -2.4, -1.35), (-2.4, 0, 0, -.72), (0, 0, 0, 1)))   # listewka przodem, haczyk w prawo
    co.location = (6, -.5, .22); co.rotation_euler = (math.radians(90), 0, math.radians(90)); c.ortho_scale = 2.5
    sc.render.resolution_x, sc.render.resolution_y = 1200, 1100; sc.render.filepath = os.path.join(kat, "ryby_i_linka.png"); bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    wy = sys.argv[1]; os.makedirs(wy, exist_ok=True); rys = []
    for n, g in gat().items():
        o = ryba(n, g); rys.append(o); eksport([o], os.path.join(wy, f"RYBA_{n}.glb"))
    ln = linka(); eksport(ln, os.path.join(wy, "LINKA_RECZNA.glb"))
    if len(sys.argv) > 2: podglad(rys, ln, sys.argv[2])
