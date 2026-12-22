"""Ubrania z symulacji materiału: powłoka „tights” MakeHuman (CC0) poluzowana, wydłużona i ułożona przez Blender Cloth na ciele."""
import bpy, numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
import cialo
from scena import siatka, wytnij

def normalne(v, f):
    n = np.zeros_like(v)
    for q in f:
        a = np.cross(v[q[2]] - v[q[0]], v[q[-1]] - v[q[1]])
        for i in q: n[i] += a
    return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)

def osie(v):
    """Punkty stawów (lewa strona) do liczenia położenia wzdłuż rękawa i nogawki."""
    return {k: cialo.staw(v, n) for k, n in dict(bark="upperarm01.L", lokiec="lowerarm01.L", nadg="wrist.L", biodro="upperleg01.L", kolano="lowerleg01.L", kostka="foot.L").items()}

def wzdluz(p, a, b, c):
    """0 w a, 1 w b, 2 w c (rzut na łamaną)."""
    p = p.copy(); p[:, 0] = -np.abs(p[:, 0])
    def t(q, r): d = r - q; return ((p - q) @ d) / (d @ d)
    t1, t2 = t(a, b), t(b, c)
    return np.where(t2 > 0, 1 + np.maximum(t2, 0), np.minimum(t1, 1))

def gladki(x, a, b): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)

def powloka():
    """Powłoka w układzie metrów: wierzchołki, ściany, st. indeksy, pola: reka (wzdłuż rękawa, <0 = tułów), noga."""
    vb = cialo.do_metrow(cialo.ksztalt(None)); g = cialo.baza()[2]
    v, f, st, _ = wytnij(vb, g["helper-tights"])
    s = osie(vb)
    # przynależność do rękawa z wag kości
    W = cialo.wagi_mh(); wr = np.zeros(len(vb)); wn = np.zeros(len(vb))
    for k, l in W.items():
        if k.startswith(("upperarm", "lowerarm", "wrist", "metacarpal", "finger")): 
            for i, w in l: wr[i] += w
        if k.startswith(("upperleg", "lowerleg", "foot", "toe")):
            for i, w in l: wn[i] += w
    return dict(v=v, f=f, st=st, reka=wzdluz(v, s["bark"], s["lokiec"], s["nadg"]), noga=wzdluz(v, s["biodro"], s["kolano"], s["kostka"]), wr=wr[st], wn=wn[st], vb=vb, s=s)

def cialo_kolizja(zapas=0.0):
    vb = cialo.do_metrow(cialo.ksztalt(None)); g = cialo.baza()[2]
    v, f, _, _ = wytnij(vb, g["helper-tights"])
    o = siatka("kolizja", v + normalne(v, f) * zapas, f)
    o.modifiers.new("C", "COLLISION"); o.collision.thickness_outer = 0.003; o.collision.cloth_friction = 12
    return o

def symuluj(nazwa, v, f, przypiete, wzrost=0.05, klatki=45, podz=1, sztyw=12.0, masa=0.25, zgiecie=0.4, grawitacja=1.0, zapas=0.0):
    """przypiete: waga 0..1 na wierzchołek. wzrost = o ile większy jest materiał niż bryła startowa (z tego biorą się fałdy)."""
    kol = cialo_kolizja(zapas)
    o = siatka(nazwa, v, f)
    vg = o.vertex_groups.new(name="pin")
    for i, w in enumerate(przypiete):
        if w > 0: vg.add([i], float(w), "REPLACE")
    if podz:
        m = o.modifiers.new("S", "SUBSURF"); m.levels = m.render_levels = podz
    c = o.modifiers.new("Cl", "CLOTH"); s = c.settings
    s.quality = 6; s.mass = masa; s.air_damping = 3
    s.tension_stiffness = s.compression_stiffness = sztyw; s.shear_stiffness = sztyw * 0.5; s.bending_stiffness = zgiecie
    s.tension_damping = s.compression_damping = 6; s.bending_damping = 0.5
    s.vertex_group_mass = "pin"; s.pin_stiffness = 1; s.shrink_min = -wzrost; s.effector_weights.gravity = grawitacja
    k = c.collision_settings; k.collision_quality = 3; k.distance_min = 0.004; k.use_self_collision = True; k.self_distance_min = 0.003; k.self_friction = 4
    c.point_cache.frame_start = 1; c.point_cache.frame_end = klatki
    sc = bpy.context.scene; sc.frame_start = 1; sc.frame_end = klatki
    for fr in range(1, klatki + 1): sc.frame_set(fr)
    dg = bpy.context.evaluated_depsgraph_get(); me = bpy.data.meshes.new_from_object(o.evaluated_get(dg))
    co = np.empty(len(me.vertices) * 3); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
    fa = [list(p.vertices) for p in me.polygons]
    bpy.data.objects.remove(o); bpy.data.objects.remove(kol); sc.frame_set(1)
    return co, fa

TAL = 1.055   # wysokość pasa nad stopami [m]

def stroj(nazwa, luz_f, zostaw_f, pin_f, wzrost, **k):
    P = powloka(); v, f = P["v"], P["f"]; n = normalne(v, f)
    d = dict(z=v[:, 2], r=P["reka"], w=P["wr"] > 0.5, l=P["noga"], szyja=np.hypot(v[:, 0], (v[:, 1] - 0.0) * 0.85))
    v2 = v + n * luz_f(**d)[:, None]; zostaw = zostaw_f(**d)
    vv, ff, st, _ = wytnij(v2, [(q, q) for q in f if all(zostaw[i] for i in q)])
    # przypięty brzeg przy szyi i mankietach: wierzchołki krawędzi brzegowych
    kr = {}
    for q in ff:
        for a, b in zip(q, q[1:] + q[:1]): kr[(min(a, b), max(a, b))] = kr.get((min(a, b), max(a, b)), 0) + 1
    brzeg = np.zeros(len(st), bool); brzeg[[i for e, c in kr.items() if c == 1 for i in e]] = True
    pin = pin_f(brzeg=brzeg, **{a: b[st] for a, b in d.items()}).astype(float)
    return symuluj(nazwa, vv, ff, pin, wzrost=wzrost, podz=2, **k)

def _szyja(z, szyja): return (z > 1.40) & (szyja < 0.082)      # wycięcie przy podstawie szyi (kołnierz osobno)
def _gora(z, w, r): return 0.008 + 0.014 * np.exp(-((z - 1.16) / .09) ** 2) - 0.006 * np.exp(-((z - TAL) / .025) ** 2) + 0.004 * gladki(1.42 - z, 0, .15)

def kombinezon():
    """Letni kombinezon lotniczy US Navy M-426A: jednoczęściowy, luźny, pas w talii, ściągnięty przy kostce i nadgarstku."""
    return stroj("kombinezon",
        lambda z, r, w, l, szyja: np.where(w, 0.010 + 0.012 * gladki(r, 0.1, 0.8) - 0.008 * gladki(r, 1.6, 1.95), np.where(z < 0.90, 0.016 + 0.014 * gladki(l, 0.2, 1.0) - .008 * gladki(l, 1.6, 1.85), _gora(z, w, r))),
        lambda z, r, w, l, szyja: np.where(w, r < 1.95, l < 1.88) & ~_szyja(z, szyja),
        lambda z, r, w, l, szyja, brzeg: brzeg | (~w & (np.abs(z - TAL) < 0.014)), 0.04)

def koszula():
    """Koszula robocza (chambray lub khaki) z rękawami podwiniętymi nad łokieć, wpuszczona w spodnie."""
    return stroj("koszula",
        lambda z, r, w, l, szyja: np.where(w, 0.010 + 0.016 * gladki(r, 0.05, 0.6), _gora(z, w, r)),
        lambda z, r, w, l, szyja: np.where(w, r < 0.86, z > 1.0) & ~_szyja(z, szyja),
        lambda z, r, w, l, szyja, brzeg: brzeg | (~w & (z < TAL + .014)), 0.04)

def spodnie():
    """Drelichy (dungarees) albo spodnie khaki: prosta, szeroka nogawka, wolny dół."""
    return stroj("spodnie",
        lambda z, r, w, l, szyja: np.where(z > 0.93, 0.013 - 0.004 * gladki(z, 1.0, TAL), 0.014 + 0.018 * gladki(l, 0.2, 1.0) + 0.012 * gladki(l, 1.4, 1.9)),
        lambda z, r, w, l, szyja: ~w & (z < 1.09) & (l < 1.97),
        lambda z, r, w, l, szyja, brzeg: ~w & (z > TAL - .014), 0.03)
