"""Jedna część gotowa do gry (uproszczona siatka, UV, wypalone i domalowane tekstury) do .npz + obrazów.
python3 czesci.py <część> <katalog z .npz symulacji> <katalog wyjściowy>; części: kombinezon koszula spodnie cialo_A..D kamizelka buty wlosy czapka helm sluchawki pas kolnierze"""
import sys, os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter, zoom
import scena, cialo, dodatki as D, ubrania as U
from scena import siatka, wytnij
from ubrania import gladki, TAL

def szum(P, sk, ziarno=0):
    """Gładki szum 3D z siatki losowej; P w metrach, sk = wielkość plam [m]. Wynik ok. −1..1."""
    from scipy.ndimage import map_coordinates
    g = np.random.default_rng(ziarno).normal(size=(48, 48, 48)); q = (P / sk).reshape(-1, 3).T
    return map_coordinates(g, q, order=1, mode="grid-wrap").reshape(P.shape[:-1])

def aktywny(o):
    bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.context.view_layer.objects.active = o

def uprosc(v, f, tr):
    o = siatka("low", v, f); m = o.modifiers.new("T", "TRIANGULATE"); n = sum(len(q) - 2 for q in f)
    d = o.modifiers.new("D", "DECIMATE"); d.ratio = min(1, tr / n); aktywny(o)
    for x in ("T", "D"): bpy.ops.object.modifier_apply(modifier=x)
    return o

def uv_ubrania(o):
    """Szwy: rękawy osobno, przód i tył osobno, jak wykrój."""
    me = o.data; c = np.array([p.center for p in me.polygons]); W = U.wagi_z_ciala(np.array([v.co for v in me.vertices])); s = U.osie(cialo.do_metrow(cialo.ksztalt(None)))
    wr = W["Ramie_L"] + W["Ramie_P"] + W["Przedramie_L"] + W["Przedramie_P"]; fr = np.array([wr[list(p.vertices)].mean() for p in me.polygons]) > .55
    q = c.copy(); q[:, 0] = -np.abs(q[:, 0]); r = U.wzdluz(c, s["bark"], s["lokiec"], s["nadg"]); a, b, d = s["bark"], s["lokiec"], s["nadg"]
    os_ = np.where((r <= 1)[:, None], a + (b - a) * r[:, None], b + (d - b) * (r - 1)[:, None])
    kl = np.where(fr, 4 + (q[:, 2] > os_[:, 2]) + 2 * (c[:, 0] > 0), (c[:, 1] > np.interp(c[:, 2], [.1, .5, .95, 1.3], [.02, .03, .0, .01])) + 0)
    kl = np.where(~fr & (c[:, 2] < .88), kl + 10 + 2 * (c[:, 0] > 0), kl)
    kr = {}
    for p in me.polygons:
        for k in p.edge_keys: kr.setdefault(k, []).append(kl[p.index])
    for e in me.edges: e.use_seam = len(set(kr.get(tuple(sorted(e.vertices)), [0]))) > 1
    me.uv_layers.new(name="UVMap"); aktywny(o); bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.unwrap(method="ANGLE_BASED", margin=.004); bpy.ops.uv.average_islands_scale(); bpy.ops.uv.pack_islands(margin=.004); bpy.ops.object.mode_set(mode="OBJECT")

def uv_auto(o):
    if not o.data.uv_layers: o.data.uv_layers.new(name="UVMap")
    aktywny(o); bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.uv.smart_project(angle_limit=1.15, island_margin=.004); bpy.ops.object.mode_set(mode="OBJECT")

def wypal(o, typ, n, high=None, probki=16, tlo=0.0):
    im = bpy.data.images.new("B", n, n, float_buffer=True, alpha=False); im.colorspace_settings.name = "Non-Color"; im.generated_color = (tlo, tlo, tlo, 1)
    if not o.data.materials: o.data.materials.append(scena.material("b", (1, 1, 1)))
    for m in o.data.materials:
        t = m.node_tree.nodes.get("CEL") or m.node_tree.nodes.new("ShaderNodeTexImage"); t.name = "CEL"; t.image = im; m.node_tree.nodes.active = t
    s = bpy.context.scene; s.render.engine = "CYCLES"; s.cycles.samples = probki; s.cycles.use_denoising = False
    if not s.world: s.world = bpy.data.worlds.new("W")
    aktywny(o); kw = {}
    if high: high.select_set(True); kw = dict(use_selected_to_active=True, cage_extrusion=.012, max_ray_distance=.03)
    bpy.ops.object.bake(type=typ, margin=8, **kw)
    a = np.empty(n * n * 4, np.float32); im.pixels.foreach_get(a); bpy.data.images.remove(im); return a.reshape(n, n, 4)[::-1, :, :3].copy()

def z_wysokosci(nor, h, sila):
    """Dokłada do mapy normalnych (0..1, wiersz 0 = góra) relief z mapy wysokości h [m] przy sila = piksele na metr."""
    gy, gx = np.gradient(h); n = nor * 2 - 1; n[..., 0] -= gx * sila; n[..., 1] += gy * sila; n /= np.linalg.norm(n, axis=2, keepdims=True); return n * .5 + .5

srgb = lambda c: np.where(c < .0031308, c * 12.92, 1.055 * np.clip(c, 1e-9, None) ** (1 / 2.4) - .055)
def zapisz(p, a, q=92): Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)).save(p, quality=q)
def eksport(o, wyj, nazwa):
    me = o.data; me.calc_loop_triangles(); t = np.array([x.vertices for x in me.loop_triangles]); l = np.array([x.loops for x in me.loop_triangles])
    uv = np.empty(len(me.loops) * 2, np.float32); me.uv_layers[0].data.foreach_get("uv", uv)
    np.savez(f"{wyj}/{nazwa}.npz", v=np.array([x.co for x in me.vertices]), t=t, uv=uv.reshape(-1, 2)[l]); print(nazwa, len(t), "tr")

linia = lambda d, sz: np.exp(-(d / sz) ** 2)
def prost(a, b, x0, x1, y0, y1, r=.004):
    """Odległość od brzegu prostokąta (ujemna w środku)."""
    dx = np.abs(a - (x0 + x1) / 2) - (x1 - x0) / 2; dy = np.abs(b - (y0 + y1) / 2) - (y1 - y0) / 2
    return np.hypot(np.maximum(dx, 0), np.maximum(dy, 0)) + np.minimum(np.maximum(dx, dy), 0)

def ubranie(nazwa, sym, wyj, n=2048):
    d = np.load(f"{sym}/{nazwa}.npz"); v, f = d["v"], d["f"].tolist(); hi = siatka("hi", v, f)
    o = uprosc(v, f, dict(kombinezon=6500, koszula=3600, spodnie=3800)[nazwa]); uv_ubrania(o)
    nor = wypal(o, "NORMAL", n, hi, 1, .5); hi.hide_render = True; nor[nor.sum(2) < .1] = [.5, .5, 1]
    P = wypal(o, "POSITION", n, probki=1); ao = gaussian_filter(wypal(o, "AO", n // 2, probki=24, tlo=1)[..., 0], 1); ao = zoom(ao, 2, order=1)
    x, y, z = P[..., 0], P[..., 1], P[..., 2]; ax = np.abs(x); przod = y > .02
    # szwy i kieszenie: h = relief [m], sz = linia szwu 0..1
    h = np.zeros(x.shape); sz = np.zeros(x.shape)
    def kiesz(x0, x1, z0, z1, m, klapa=0, gr=.0016):
        nonlocal h, sz
        q = prost(ax, z, x0, x1, z0, z1); w = m & (q < .01); h += np.where(w, gr * gladki(-q, -.001, .002), 0); sz = np.maximum(sz, np.where(w, linia(q + .004, .0009), 0))
        if klapa:
            q = prost(ax, z, x0 - .003, x1 + .003, z1 - klapa, z1 + .008); w = m & (q < .01); h += np.where(w, gr * gladki(-q, -.001, .002), 0); sz = np.maximum(sz, np.where(w, linia(q + .004, .0009), 0))
            g = np.hypot(ax - (x0 + x1) / 2, z - (z1 - klapa * .55)); h += np.where(m, .0025 * gladki(.0065 - g, 0, .002), 0)
    tors = (z > 1.0) & (ax < .2)
    if nazwa != "spodnie":
        pl = np.where(przod & (z > 1.03) & (z < 1.45), 1, 0)
        if nazwa == "koszula":
            h += pl * .0012 * gladki(.016 - ax, 0, .002); sz = np.maximum(sz, pl * linia(ax - .013, .0009))
            for zz in (1.09, 1.17, 1.25, 1.33): h += pl * .003 * gladki(.0055 - np.hypot(x, z - zz), 0, .002)
            kiesz(.045, .150, 1.205, 1.325, przod & tors, .045)
        else:
            pl = np.where(przod & (z > .86) & (z < 1.45), 1, 0); h += pl * (.0015 * gladki(.014 - ax, 0, .002) - .002 * linia(ax, .0025)); sz = np.maximum(sz, pl * linia(ax - .012, .0009))
    if nazwa != "koszula":
        nog = z < 1.0
        if nazwa == "spodnie":
            h += np.where(przod & (z < 1.04) & (z > .87), .0012 * gladki(.030 - np.abs(x + .012), 0, .002), 0); kiesz(.075, .150, .84, .99, przod & nog, 0, .0008); kiesz(.035, .135, .83, .965, ~przod & nog, 0)
        else:
            q = np.abs((ax - .155) * .35 + (z - .93) * -.0 ) ; kiesz(.120, .128, .84, .98, przod & nog, 0, .0025); kiesz(.115, .215, .27, .42, przod & (z < .5), .045)
        sz = np.maximum(sz, np.where(z < .2, linia(z - .115, .001), 0))
    # szew boczny = granica przód/tył
    osy = np.interp(z, [.1, .5, .95, 1.3], [.02, .03, .0, .01]); W = np.abs(y - osy); m = (z > .13) & ((z < 1.28)); boczny = m & (ax > .06) & (ax < np.where(z > .95, .2, .5)); h -= np.where(boczny, .0010 * linia(W, .0022), 0); sz = np.maximum(sz, np.where(boczny, linia(W - .006, .0009), 0))
    kol = dict(kombinezon=(.335, .262, .150), koszula=(.215, .290, .395), spodnie=(.040, .055, .105))[nazwa]
    pl1, pl2 = szum(P, .11, 1), szum(P, .018, 2); wlok = szum(P * [1, 1, .15], .0025, 3)
    grz = gaussian_filter(nor[..., 0] - gaussian_filter(nor[..., 0], 6), 1); wys = gaussian_filter(h, 1.2)
    for kn, kk in (((nazwa, kol),) if nazwa == "kombinezon" else ((nazwa, kol), (nazwa + "_khaki", (.375, .300, .180)))):
        dr = 2.0 if kn == "spodnie" else 1.0        # drelich: mocniejsze przetarcia
        s = 1 + .055 * pl1 * dr + .03 * pl2 + .05 * wlok * dr
        c = np.array(kk) * s[..., None]
        wyt = gladki(.5 * pl1 + 1.4 * linia(z - .52, .09) * przod + .8 * linia(z - .87, .10) * ~przod, .5, 1.8) * (.55 if dr > 1 else .16)
        c = c + (np.array(kk) * 2.1 - c) * (wyt * .5)[..., None]
        pot = np.zeros(z.shape)
        if nazwa != "spodnie": pot = np.maximum(.9 * linia(np.hypot(ax - .165, (z - 1.285) * .7), .055), .7 * linia(np.hypot(x * .8, (z - 1.29) * .55), .075) * ~przod); pot = gladki(pot + .14 * pl2 * (pot > .1), .25, .75)
        c *= (1 - .30 * pot)[..., None]
        brud = gladki(szum(P, .06, 5) + 1.2 * linia(z - .14, .06), .9, 2.4) * .35; c = c * (1 - brud[..., None]) + np.array([.09, .07, .045]) * brud[..., None]
        c = c * (1 - .28 * sz)[..., None] * (.55 + .45 * np.clip(ao * 1.1, 0, 1))[..., None]
        if nazwa != "spodnie":   # biały podkoszulek w rozpięciu pod szyją
            t = przod & (z > 1.365) & (ax < np.minimum((z - 1.355) * .85, .068)); t &= z < 1.5; c = np.where(t[..., None], np.array([.62, .61, .57]) * (.75 + .25 * ao)[..., None], c)
        zapisz(f"{wyj}/{kn}_kolor.jpg", srgb(c), 90)
    zapisz(f"{wyj}/{nazwa}_normal.jpg", z_wysokosci(nor, wys, 900), 94); eksport(o, wyj, nazwa)

MAT = dict(  # kolor liniowy, chropowatość, metal, siła plam
    Wlosy=(.040, .024, .014, .75, 0, .5), Czapka=(.030, .042, .085, .92, 0, .35), CzapkaKhaki=(.36, .285, .165, .92, 0, .25), Helm=(.38, .295, .165, .9, 0, .25), Guma=(.018, .018, .018, .55, 0, .3), Skora=(.13, .055, .022, .6, 0, .5), Metal=(.42, .41, .38, .42, 1, .3),
    Szklo=(.007, .016, .011, .10, 0, 0), Tasma=(.42, .36, .23, .92, 0, .25), Poduszka=(.26, .14, .06, .7, 0, .4), Bakelit=(.012, .012, .012, .35, 0, .2), Pas=(.36, .30, .185, .9, 0, .25), Kamizelka=(.68, .36, .025, .62, 0, .28),
    Sznurek=(.33, .26, .16, .95, 0, .2), But=(.095, .048, .024, .93, 0, .5), Podeszwa=(.030, .022, .017, .85, 0, .3), Kombinezon=(.335, .262, .150, .92, 0, .2), Koszula=(.215, .290, .395, .92, 0, .2), Khaki=(.375, .300, .180, .92, 0, .2))

UPROSC = dict(helm=.60, buty=.55, kamizelka=.62, kolnierz=.55, wlosy=.65, czapka=.7)   # część trójkątów, która zostaje w grze
def dodatek(nazwa, cz, wyj, n=1024, popraw=None):
    V, F, mi, naz, k = [], [], [], sorted({c[0] for c in cz}), 0
    for m, v, f in cz: V.append(v); F += [[i + k for i in q] for q in f]; mi += [naz.index(m)] * len(f); k += len(v)
    o = siatka(nazwa, np.vstack(V), F); o.data.polygons.foreach_set("material_index", mi); mats = []
    for m in naz:
        x = bpy.data.materials.new(m); x.use_nodes = True; t = x.node_tree; e = t.nodes.new("ShaderNodeEmission"); e.name = "E"; t.links.new(e.outputs[0], t.nodes["Material Output"].inputs[0]); o.data.materials.append(x); mats.append(x)
    aktywny(o); bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.mesh.normals_make_consistent(inside=False); bpy.ops.object.mode_set(mode="OBJECT")
    q = UPROSC.get(nazwa.split("_")[0], 1)
    if q < 1: m = o.modifiers.new("D", "DECIMATE"); m.ratio = q; bpy.ops.object.modifier_apply(modifier="D")
    uv_auto(o)
    def em(fn):
        for m, x in zip(naz, mats): x.node_tree.nodes["E"].inputs[0].default_value = (*fn(MAT[m]), 1)
        return wypal(o, "EMIT", n, probki=1)
    c = em(lambda m: m[:3]); r = em(lambda m: (m[5], m[3], m[4])); P = wypal(o, "POSITION", n, probki=1); ao = gaussian_filter(wypal(o, "AO", n, probki=24, tlo=1)[..., 0], .8)
    a, b = szum(P, .05, 7), szum(P, .008, 8); pl = r[..., 0]; s = 1 + pl * (.22 * a + .16 * b); c = c * s[..., None]
    br = gladki(a + .5 * b + 1.5 * (1 - ao), .9, 2.6) * .45 * np.minimum(1, pl * 3); c = c * (1 - br[..., None]) + np.array([.07, .055, .035]) * br[..., None]
    c *= (.5 + .5 * ao)[..., None]; nor = np.zeros((n, n, 3)) + [.5, .5, 1.]; h = .0004 * b * pl
    if popraw: c, h = popraw(c, h, P, r)
    r[..., 1] = np.clip(r[..., 1] + .10 * b * pl, .05, 1)
    zapisz(f"{wyj}/{nazwa}_kolor.jpg", srgb(c), 90); zapisz(f"{wyj}/{nazwa}_orm.jpg", np.stack([ao, r[..., 1], r[..., 2]], 2), 92); zapisz(f"{wyj}/{nazwa}_normal.jpg", z_wysokosci(nor, gaussian_filter(h, .7), 700), 93); eksport(o, wyj, nazwa)

def katy(P): q = P - D.SR; return np.degrees(np.arctan2(-q[..., 0], q[..., 1])) % 360, np.degrees(np.arctan2(q[..., 2], np.hypot(q[..., 0], q[..., 1])))

def twarz(t, wyj, n=2048):
    vb = cialo.do_metrow(cialo.ksztalt(t)); g = cialo.baza()[2]; W = cialo.wagi_gry(); rk = sum(W[k + s] for k in ("Przedramie", "Dlon", "Palce1", "Palce2", "Kciuk1", "Kciuk2") for s in ("_L", "_P")); ram = W["Ramie_L"] + W["Ramie_P"]
    sr_ = U.osie(vb); rr = U.wzdluz(vb, sr_["bark"], sr_["lokiec"], sr_["nadg"])
    fa = [q for q in g["body"] if (vb[q[0]][:, 2].min() > 1.40 and np.hypot(vb[q[0]][:, 0], vb[q[0]][:, 1] - .012).max() < .105 or vb[q[0]][:, 2].min() > 1.49) or ((rk + ram)[q[0]].min() > .5 and vb[q[0]][:, 2].max() < 1.335 and rr[q[0]].max() > .62)]
    v, f, _, uvf = wytnij(vb, fa); o = siatka("c", v, f, cialo.baza()[1], uvf); m = o.modifiers.new("D", "DECIMATE"); m.ratio = .38; aktywny(o); bpy.ops.object.modifier_apply(modifier="D")
    P = wypal(o, "POSITION", n, probki=1); ao = gaussian_filter(wypal(o, "AO", n // 2, probki=32, tlo=1)[..., 0], 1); ao = zoom(ao, 2, order=1)
    x, y, z = P[..., 0], P[..., 1], P[..., 2]; ax = np.abs(x); gl = z > 1.42
    ok = np.array([vb[np.unique([i for q, _ in g[f"helper-{s}-eye"] for i in q])].mean(0) for s in "lr"]); ex, ey, ez = abs(ok[0, 0]), ok[0, 1], ok[0, 2]
    zu = vb[np.unique([i for q, _ in g["helper-upper-teeth"] for i in q])]; zl = vb[np.unique([i for q, _ in g["helper-lower-teeth"] for i in q])]; zm = (zu[:, 2].min() + zl[:, 2].max()) / 2; yp = zu[:, 1].max()
    B = D.bvh(v, f); zz = np.arange(zm - .014, zm + .012, .0005); prof = np.array([(lambda h: h[0][1] if h[0] else 0)(B.ray_cast(D.Vector((.004, .3, q)), D.Vector((0, -1, 0)), .3)) for q in zz])
    zm = zz[np.argmin(prof - gaussian_filter(prof, 7))]; print("usta", zm)      # szpara ust = najgłębszy punkt profilu
    cera = dict(A=(.40, .205, .125), B=(.46, .250, .160), C=(.34, .165, .095), D=(.42, .220, .138))[t]; wl = dict(A=(.030, .018, .010), B=(.115, .062, .025), C=(.018, .012, .009), D=(.060, .034, .016))[t]
    n1, n2, n3 = szum(P, .03, 11), szum(P, .006, 12), szum(P, .0016, 13)
    c = np.array(cera) * (1 + .05 * n1 + .04 * n2 + .05 * n3)[..., None]; prz = gladki(y, .09, .14) * gl
    czerw = .55 * linia(np.hypot(ax - .040, (z - (ez - .035)) * 1.1), .022) * prz + .6 * linia(np.hypot(x, z - (ez - .037)), .014) * prz + .5 * gladki(ax, .066, .078) * linia(z - (ez - .01), .035) * (y < .09) * gl + .25 * linia(z - (ez + .055), .02) * prz + .35 * (rk_kostki := (~gl) * gladki(n1, .3, 1.5))
    c = c * (1 - czerw[..., None] * np.array([-.05, .22, .20]))
    us = np.hypot(x / .0235, (z - zm) / np.where(z > zm, .0066 * (1 - .15 * linia(x, .004)), .0082)); u = .75 * gladki(1.15 - us, 0, .45) * (y > yp - .012) * gl; c = c * (1 - u[..., None]) + np.array([.33, .135, .098]) * (1 + .05 * n3)[..., None] * u[..., None]
    c *= (1 - .55 * linia(z - zm, .0011) * (ax < .025) * (y > yp - .015) * gl)[..., None]
    zar = gladki(zm + .020 - z, 0, .012) * gladki(z, 1.505, 1.535) * gladki(y, .045, .075) * gl + gladki(.0 + .016 - np.hypot((x) * .45, (z - zm - .012)), 0, .006) * prz
    zar = np.clip(zar + gladki(.012 - np.abs(ax - .066), 0, .01) * (z < ez - .005) * (z > zm) * gl, 0, 1) * (1 - u) * (.30 + .22 * (n3 > .3)); c = c * (1 - zar[..., None] * .55) + np.array([.085, .080, .078]) * (zar * .55)[..., None]
    luk = ez + .0150 + .0050 * (1 - ((ax - .032) / .02) ** 2); b = gladki(1 - np.abs(z - luk) / (.0056 * (1 - .5 * gladki(ax, .03, .052))), 0, .6) * gladki(ax, .009, .015) * gladki(.055 - ax, 0, .008) * prz * np.clip(.92 + .22 * szum(P * [1, 1, .35], .0012, 14), 0, 1)
    c = c * (1 - .88 * b[..., None]) + np.array(wl) * .88 * b[..., None]
    od = np.minimum(np.linalg.norm(P - ok[0], axis=-1), np.linalg.norm(P - ok[1], axis=-1)); c *= (1 - .60 * gladki(.0155 - od, 0, .0022))[..., None]; c *= (1 - .16 * linia(np.hypot(ax - ex, (z - ez + .012) * 1.5), .015) * prz)[..., None]
    th, ph = katy(P); lin = np.interp(np.minimum(th, 360 - th), [0, 30, 48, 62, 75, 88, 100, 115, 140, 180], [39, 38, 33, 14, -8, 8, 10, -14, -34, -38]); hw = gladki(ph - lin + 2.5 * n2 + 2 * n3, -3, 3) * gl
    c = c * (1 - .9 * hw[..., None]) + np.array(wl) * .9 * hw[..., None]
    c *= (.45 + .55 * np.clip(ao * 1.08, 0, 1))[..., None]; zapisz(f"{wyj}/cialo_{t}_kolor.jpg", srgb(c), 91)
    nor = np.zeros((n, n, 3)) + [.5, .5, 1.]; hh = .00010 * n3 + .00012 * n2 + .0004 * b; zapisz(f"{wyj}/cialo_{t}_normal.jpg", z_wysokosci(nor, gaussian_filter(hh, .8), 900)[::2, ::2], 92); eksport(o, wyj, f"cialo_{t}")
    # oczy: rzut od przodu
    V, T, UV = [], [], []; k = 0
    for i, s in enumerate("lr"):
        a, fe, _, _ = wytnij(vb, g[f"helper-{s}-eye"]); q = (a - ok[i])[:, [0, 2]] / .030 + .5; V.append(a)
        for l in fe:
            for tr in ((0, 1, 2), (0, 2, 3))[:len(l) - 2]: T.append([l[j] + k for j in tr]); UV.append(q[[l[j] for j in tr]])
        k += len(a)
    np.savez(f"{wyj}/oczy_{t}.npz", v=np.vstack(V), t=np.array(T), uv=np.array(UV))
    yy, xx = np.mgrid[0:512, 0:512] / 512 - .5; r = np.hypot(xx, yy) * .030; fi = np.arctan2(yy, xx); pr = np.random.default_rng(5).normal(size=720); pr = gaussian_filter(pr, 1.2, mode="wrap")[((fi + np.pi) / 2 / np.pi * 719).astype(int)]
    te = np.array(dict(A=(.055, .085, .115), B=(.075, .105, .13), C=(.085, .045, .02), D=(.060, .068, .040))[t]); e = np.zeros((512, 512, 3)) + [.52, .46, .42]; e *= (1 - .35 * gladki(r, .007, .013))[..., None]
    im = te * (1 + .35 * pr[..., None]) * (1 - .55 * gladki(r, .0042, .0056))[..., None]; w = gladki(.0057 - r, 0, .0006)[..., None]; e = e * (1 - w) + im * w; e *= (1 - .97 * gladki(.0024 - r, 0, .0004))[..., None]; bl = gladki(.0008 - np.hypot(xx * .03 + .0018, yy * .03 + .0022), 0, .0004)[..., None]; zapisz(f"{wyj}/oczy_{t}_kolor.jpg", srgb(e * (1 - bl) + .85 * bl))

if __name__ == "__main__":
    co, sym, wyj = sys.argv[1:4]; os.makedirs(wyj, exist_ok=True); scena.czysto()
    G = lambda: D.Glowa("ABCD")
    def ub(*n):
        V, F, k = [], [], 0
        for i in n: d = np.load(f"{sym}/{i}.npz"); V.append(d["v"]); F += (d["f"] + k).tolist(); k += len(d["v"])
        return D.Ubranie(np.vstack(V), F)
    if co in ("kombinezon", "koszula", "spodnie"): ubranie(co, sym, wyj)
    elif co.startswith("cialo_"): twarz(co[-1], wyj)
    elif co == "kamizelka":
        for n, u in (("", ub("kombinezon")), ("_koszula", ub("koszula"))):
            def popraw(c, h, P, r):   # przeszycia przy brzegu widać z AO; stempel i plamy soli
                s = gladki(szum(P, .035, 21), .8, 2.2) * .22 * (c[..., 0] > .2); return c * (1 - s[..., None]) + .55 * s[..., None], h + .0010 * szum(P, .016, 22) * (c[..., 0] > .15)
            scena.czysto(); dodatek("kamizelka" + n, D.kamizelka(D.z_kolnierzem(u, D.kolnierz(u, "Khaki"))), wyj, 1024, popraw)
    elif co == "buty": dodatek("buty", D.buty(), wyj)
    elif co == "wlosy":
        def pasma(c, h, P, r):
            th, ph = katy(P); s = szum(np.stack([P[..., 0] + .25 * P[..., 1], P[..., 1] * .12, P[..., 2] * .12], -1), .0016, 31); return c * (1 + .45 * s)[..., None], h + .0007 * s
        dodatek("wlosy", D.wlosy(G()), wyj, 1024, pasma)
    elif co == "czapka":
        def kliny(c, h, P, r):
            th, ph = katy(P); d = np.abs((th + 30) % 60 - 30) * np.cos(np.radians(ph)); m = ph > 32; return c * (1 - .3 * m * linia(d, .5))[..., None], h - .0012 * m * linia(d, .7)
        g = G()
        for i, k in (("czapka", "Czapka"), ("czapka_khaki", "CzapkaKhaki")): scena.czysto(); dodatek(i, D.czapka(g, k), wyj, 1024, kliny)
    elif co == "helm": g = G(); dodatek("helm", D.helm(g) + D.gogle(g), wyj, 2048)
    elif co == "sluchawki": 
        g = G()
        for i, c in (("sluchawki", False), ("sluchawki_czapka", True)): scena.czysto(); dodatek(i, D.sluchawki(g, c), wyj)
    elif co == "pas":
        for i, u in (("pas", ub("kombinezon")), ("pas_koszula", ub("koszula", "spodnie"))): scena.czysto(); dodatek(i, D.pas(u), wyj, 512)
    elif co == "kolnierze":
        for i, n, m in (("kolnierz_kombinezon", "kombinezon", "Kombinezon"), ("kolnierz_koszula", "koszula", "Koszula"), ("kolnierz_khaki", "koszula", "Khaki")): scena.czysto(); dodatek(i, D.kolnierz(ub(n), m), wyj, 512)
