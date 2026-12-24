# Wspólny warsztat aparatury „v2" (Claude, Blender 5.3 bpy): napisy grawerskie, płyty z krepowanym lakierem, gałki, zegary, dźwigienki, śruby,
# ślady zużycia. Wyjęty z radio_v2.py (PR 193/198), żeby nawigator i mechanik wyglądały tak samo jak radio. Używają go nawigator_v2.py i mechanik_v2.py.
#   pip install bpy==5.3.* Hershey-Fonts numpy pillow
# Stary GLB daje pivoty PIV_*, znaczniki MARK_* i bryły, które zostają (dostają nowe materiały); wszystkie siatki powstają od nowa z buforów.
import bpy, bmesh, sys, os, math, random, json
import numpy as np
from mathutils import Matrix, Vector
from mathutils.geometry import tessellate_polygon
from PIL import Image, ImageDraw, ImageFilter
from HersheyFonts import HersheyFonts

R = random.Random(1944)
SS = 2
rad = math.radians

# ================================================================ napisy (krój grawerski jednokreskowy)
_hf = HersheyFonts(); _hf.load_default_font("rowmans")
_c = {}


def glify(s):
    if s not in _c:
        st = [[(p[0], p[1]) for p in k] for k in _hf.strokes_for_text(s)]
        _c[s] = st
    return _c[s]


_H = [p for k in glify("H") for p in k]
CAP = max(p[1] for p in _H) - min(p[1] for p in _H); BASE = min(p[1] for p in _H)
WHITE = (232, 228, 212, 255)


class Sheet:
    """arkusz nadruku w metrach; (0,0) = środek; v do góry"""
    def __init__(s, w, h, ppm, bg=(0, 0, 0, 0)):
        s.w, s.h, s.ppm = w, h, ppm; s.k = ppm * SS
        s.W, s.H = round(w * ppm), round(h * ppm)
        s.im = Image.new("RGBA", (s.W * SS, s.H * SS), bg); s.d = ImageDraw.Draw(s.im); s.cienie = []; s.bg = bg; s.sk = 1.0

    def P(s, u, v): return ((u + s.w / 2) * s.k, (s.h / 2 - v) * s.k)

    def kreski(s, pts, grub, col=WHITE):
        q = [s.P(*p) for p in pts]; w = max(1, grub * s.k); r = w / 2
        if len(q) > 1: s.d.line(q, fill=col, width=round(w))
        for (x, y) in (q if w > 2.5 else []): s.d.ellipse([x - r, y - r, x + r, y + r], fill=col)

    def txt(s, u, v, t, mm=2.5, col=WHITE, a="m", ang=0.0, grub=None, szer=1.0):
        """mm = wysokość wersalików; ang = obrót w prawo [st.]"""
        mm *= s.sk; k = mm / 1000 / CAP; g = grub or mm / 1000 * 0.15
        st = glify(t); xs = [p[0] for q in st for p in q]
        if not xs: return
        x0, x1 = min(xs), max(xs); w = (x1 - x0) * k * szer
        ox = {"m": -w / 2, "l": 0, "r": -w}[a]; ca, sa = math.cos(rad(ang)), math.sin(rad(ang))
        for q in st:
            pp = []
            for (x, y) in q:
                X = ox + (x - x0) * k * szer; Y = (abs(y - BASE) if OSY < 0 else (y - BASE)) * k - mm / 2000
                if OSY < 0: Y = (BASE_D - y) * k - mm / 2000
                pp.append((u + X * ca + Y * sa, v - X * sa + Y * ca))
            s.kreski(pp, g, col)
        return w

    def luk(s, u, v, r, a0, a1, grub=0.0004, col=WHITE):
        n = max(8, int(abs(a1 - a0) / 3))
        s.kreski([(u + r * math.sin(rad(a0 + (a1 - a0) * i / n)), v + r * math.cos(rad(a0 + (a1 - a0) * i / n))) for i in range(n + 1)], grub, col)

    def tik(s, u, v, r0, r1, a, grub=0.0004, col=WHITE):
        S, C = math.sin(rad(a)), math.cos(rad(a)); s.kreski([(u + r0 * S, v + r0 * C), (u + r1 * S, v + r1 * C)], grub, col)

    def nak(s, u, v, r, a, t, mm=2.4, col=WHITE, g=None):
        s.txt(u + r * math.sin(rad(a)), v + r * math.cos(rad(a)), t, mm, col, grub=g)

    def lukiem(s, u, v, r, a, t, mm=2.5, col=WHITE, dol=False):
        """napis po łuku; a = kąt środka"""
        k = mm / 1000 / CAP; wid = [(max([p[0] for q in glify(c) for p in q] or [10]) - min([p[0] for q in glify(c) for p in q] or [0])) * k + mm * 0.00045 if c != " " else mm * 0.0007 for c in t]
        tot = sum(wid); x = -tot / 2
        for c, w in zip(t, wid):
            m = x + w / 2; x += w
            if c == " ": continue
            b = a + (-1 if dol else 1) * math.degrees(m / r)
            s.txt(u + r * math.sin(rad(b)), v + r * math.cos(rad(b)), c, mm, col, ang=b + (180 if dol else 0))

    def prost(s, u0, v0, u1, v1, fill=None, outline=None, grub=0.0004):
        a = s.P(u0, v1); b = s.P(u1, v0)
        s.d.rectangle([a, b], fill=fill, outline=outline, width=max(1, round(grub * s.k)))

    def kolo(s, u, v, r, fill):
        x, y = s.P(u, v); q = r * s.k; s.d.ellipse([x - q, y - q, x + q, y + q], fill=fill)

    def cien(s, u, v, r, moc=0.5): s.cienie.append((u, v, r, moc))

    def wytarcie(s, ile=60, col=(150, 150, 146), gr=0.0016, rogi=True, w=None, h=None):
        """odpryski lakieru na krawędziach płyty: goły metal"""
        W, H = (w or s.w) / 2 - .0012, (h or s.h) / 2 - .0012
        for _ in range(ile):
            b = R.randrange(4); L = W if b < 2 else H
            t = (R.betavariate(0.35, 0.35) * 2 - 1) * L if rogi else R.uniform(-L, L)
            dl = R.expovariate(1 / 0.004); g = min(gr, R.expovariate(1 / (gr * 0.35)))
            j = R.randrange(-22, 22); c = tuple(min(255, max(0, x + j)) for x in col) + (R.randrange(170, 255),)
            n = max(5, int(dl / 0.0008)); q = []
            for i in range(n + 1): q.append((t + dl * (i / n - .5), g * R.uniform(.25, 1) * math.sin(math.pi * (i + .3) / (n + .6))))
            f = {0: lambda x, y: (x, H - y), 1: lambda x, y: (x, -H + y), 2: lambda x, y: (-W + y, x), 3: lambda x, y: (W - y, x)}[b]
            s.d.polygon([s.P(*f(x, y)) for x, y in q] + [s.P(*f(q[-1][0], 0)), s.P(*f(q[0][0], 0))], fill=c)

    def rysy(s, ile, dl=0.012, col=(190, 190, 184), al=(40, 120), obszar=None):
        u0, v0, u1, v1 = obszar or (-s.w / 2, -s.h / 2, s.w / 2, s.h / 2)
        for _ in range(ile):
            u, v = R.uniform(u0, u1), R.uniform(v0, v1); a = R.uniform(0, 6.28); L = R.expovariate(1 / dl)
            s.kreski([(u, v), (u + L * math.cos(a) * .5, v + L * math.sin(a) * .5 + R.uniform(-.0006, .0006)), (u + L * math.cos(a), v + L * math.sin(a))], 0.00016, col + (R.randrange(*al),))

    def gotowy(s):
        im = s.im.resize((s.W, s.H), Image.LANCZOS)
        if s.cienie:
            q = 4; m = Image.new("L", (s.W // q + 1, s.H // q + 1), 0); d = ImageDraw.Draw(m)
            for (u, v, r, moc) in s.cienie:
                x, y = (u + s.w / 2) * s.ppm / q, (s.h / 2 - v) * s.ppm / q; e = r * s.ppm / q
                d.ellipse([x - e, y - e, x + e, y + e], fill=int(255 * moc))
            m = m.filter(ImageFilter.GaussianBlur(0.0035 * s.ppm / q)).resize((s.W, s.H), Image.BILINEAR)
            pod = Image.new("RGBA", im.size, (8, 8, 7, 0)); pod.putalpha(m); im = Image.alpha_composite(pod, im)
        return im


# kierunek osi Y w kroju
_L = [p for k in glify("L") for p in k]
_n = sum(1 for p in _L if abs(p[1] - max(q[1] for q in _L)) < .5); OSY = -1 if _n >= 2 and sum(1 for p in _L if abs(p[1] - min(q[1] for q in _L)) < .5) < 2 else 1
BASE_D = max(p[1] for p in _H)


class Atlas:
    def __init__(s, name, W, H, bg): s.name, s.W, s.H = name, W, H; s.im = Image.new("RGBA", (W, H), bg); s.pol = []; s.uv = {}
    def dodaj(s, n, sh): s.pol.append((n, sh))
    def uloz(s):
        """układanie „skyline": najniższe wolne miejsce"""
        sky = [0] * (s.W // 4)                                  # wysokość zajęta w kolumnach co 4 px
        for n, sh in sorted(s.pol, key=lambda q: (-q[1].H, -q[1].W)):
            k = (sh.W + 11) // 4; best = min(range(len(sky) - k + 1), key=lambda i: (max(sky[i:i + k]), i)); y = max(sky[best:best + k]); x = best * 4
            if y + sh.H > s.H: raise SystemExit(f"atlas {s.name} pełny: {n}")
            for i in range(best, best + k): sky[i] = y + sh.H + 8
            s.im.paste(sh.gotowy(), (x, y)); s.uv[n] = (x / s.W, 1 - (y + sh.H) / s.H, (x + sh.W) / s.W, 1 - y / s.H, sh.w, sh.h)
        s.uzyte = max(sky) / s.H


NADR = Atlas("AP_NAPISY", 4096, 4096, (0, 0, 0, 0))
TAR = Atlas("AP_TARCZE", 4096, 4096, (20, 20, 19, 255))
ARK = {}


def ark(name, w, h, ppm, at=None, bg=(0, 0, 0, 0)):
    s = Sheet(w, h, ppm, bg); ARK[name] = s; (at or NADR).dodaj(name, s); return s


# ================================================================ geometria: bufory (rodzic, materiał) -> siatka
BUF = {}; PIV = {}


def buf(par, mat): return BUF.setdefault((par, mat), ([], [], []))


def dodaj(par, mat, verts, faces, uvs=None):
    V, F, U = buf(par, mat); o = len(V); V.extend(verts)
    for i, f in enumerate(faces): F.append([o + a for a in f]); U.append(uvs[i] if uvs else None)


def rama(x, y, z):
    """rama płyty patrzącej w −X: lokalnie (n do operatora, u w prawo = rufa, v do góry)"""
    return Matrix(((-1, 0, 0, x), (0, -1, 0, -z), (0, 0, 1, y), (0, 0, 0, 1)))


def T(n, u, v): return Matrix.Translation((n, u, v))
def Cw(a): return Matrix.Rotation(-rad(a), 4, 'X')




def z_bm(par, mat, bm, M):
    bm.verts.ensure_lookup_table(); bm.verts.index_update()
    dodaj(par, mat, [M @ v.co for v in bm.verts], [[v.index for v in f.verts] for f in bm.faces]); bm.free()


def box(par, mat, M, c, sz, bev=0.0015, seg=2):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts: v.co = Vector((v.co.x * sz[0], v.co.y * sz[1], v.co.z * sz[2]))
    if bev > 0: bmesh.ops.bevel(bm, geom=list(bm.edges) + list(bm.verts), offset=min(bev, min(sz) * .45), segments=seg, affect='EDGES', profile=.5)
    z_bm(par, mat, bm, M @ T(*c))


def toc(par, mat, M, prof, n=24, cap0=False, cap1=True, fl=None):
    """bryła obrotowa wokół n; prof = [(n, r)]; fl(i) = mnożnik promienia (radełko)"""
    V = []; F = []; rows = []
    for (a, r) in prof:
        if r <= 1e-6: V.append(M @ Vector((a, 0, 0))); rows.append([len(V) - 1] * n); continue
        row = []
        for i in range(n):
            t = 2 * math.pi * i / n; q = r * (fl(i) if fl else 1); V.append(M @ Vector((a, q * math.sin(t), q * math.cos(t)))); row.append(len(V) - 1)
        rows.append(row)
    for a, b in zip(rows, rows[1:]):
        for i in range(n):
            j = (i + 1) % n; f = [a[i], a[j], b[j], b[i]]; f = list(dict.fromkeys(f))
            if len(f) > 2: F.append(f)
    if cap0 and prof[0][1] > 0: F.append(list(reversed(rows[0])))
    if cap1 and prof[-1][1] > 0: F.append(list(rows[-1]))
    F = [list(reversed(f)) for f in F]
    dodaj(par, mat, V, F)


def plyta(par, mat, M, obrys, n0, n1, otw=(), faz=0.0, tyl=False):
    """płyta z obrysu (u,v) CCW widzianego od operatora, z otworami; faz = sfazowanie krawędzi zewnętrznej"""
    cu = sum(p[0] for p in obrys) / len(obrys); cv = sum(p[1] for p in obrys) / len(obrys)
    def zm(p, d):
        L = math.hypot(p[0] - cu, p[1] - cv); return (p[0] - (p[0] - cu) / L * d, p[1] - (p[1] - cv) / L * d)
    warst = [(n0, obrys)] + ([(n1 - faz, obrys), (n1 - faz * .3, [zm(p, faz * .3) for p in obrys]), (n1, [zm(p, faz) for p in obrys])] if faz else [(n1, obrys)])
    m = len(obrys); V = []; F = []
    for (a, o) in warst: V += [M @ Vector((a, *p)) for p in o]
    for k in range(len(warst) - 1):
        for i in range(m): j = (i + 1) % m; F.append([k * m + i, k * m + j, (k + 1) * m + j, (k + 1) * m + i])
    top = warst[-1][1]; pet = [top] + [list(o) for o in otw]
    tri = tessellate_polygon([[Vector((p[0], p[1], 0)) for p in q] for q in pet])
    o0 = len(V); pl = [p for q in pet for p in q]; V += [M @ Vector((n1, *p)) for p in pl]
    for t in tri:
        a, b, c = [pl[i] for i in t]; s = (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
        F.append([o0 + i for i in (t if s > 0 else reversed(t))])
    for q in otw:
        o1 = len(V); k = len(q); V += [M @ Vector((n1, *p)) for p in q] + [M @ Vector((n0, *p)) for p in q]
        ar = sum(q[i][0] * q[(i + 1) % k][1] - q[(i + 1) % k][0] * q[i][1] for i in range(k))
        for i in range(k):
            j = (i + 1) % k; f = [o1 + i, o1 + j, o1 + k + j, o1 + k + i]; F.append(f if ar > 0 else list(reversed(f)))
    dodaj(par, mat, V, F)


def pros(w, h, r=0.0, n=4, cu=0, cv=0):
    if r <= 0: return [(cu - w / 2, cv - h / 2), (cu + w / 2, cv - h / 2), (cu + w / 2, cv + h / 2), (cu - w / 2, cv + h / 2)]
    o = []
    for (x, y, a) in [(w / 2 - r, h / 2 - r, 0), (-w / 2 + r, h / 2 - r, 90), (-w / 2 + r, -h / 2 + r, 180), (w / 2 - r, -h / 2 + r, 270)]:
        for i in range(n + 1): t = rad(a + 90 * i / n); o.append((cu + x + r * math.cos(t), cv + y + r * math.sin(t)))
    return o


def nadruk(par, ar, M, n=0.00025, u=0, v=0, atlas=None, mat=None, skala=1.0):
    at = atlas or NADR; KW.append((par, mat or ("AP_NAPISY" if at is NADR else "AP_TARCZE"), at, ar, M @ T(n, u, v), skala))


KW = []
def tarcza(par, ar, M, r, n=48, mat="AP_TARCZE", r0=0.0): KW.append((par, mat, TAR, ar, M, ("kolo", r, n, r0)))


def rurka(par, mat, pts, r, n=10, gl=6, oplot=False):
    """rura po łamanej wygładzonej Catmull-Romem"""
    P = [Vector(p) for p in pts]; Q = [P[0]]
    for i in range(len(P) - 1):
        p0 = P[max(0, i - 1)]; p1 = P[i]; p2 = P[i + 1]; p3 = P[min(len(P) - 1, i + 2)]
        for k in range(1, gl + 1):
            t = k / gl; Q.append(.5 * ((2 * p1) + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (3 * p1 - p0 - 3 * p2 + p3) * t ** 3))
    V = []; F = []; up = None
    for i, q in enumerate(Q):
        d = (Q[min(i + 1, len(Q) - 1)] - Q[max(i - 1, 0)]).normalized()
        if up is None: up = Vector((0, 0, 1)) if abs(d.z) < .9 else Vector((1, 0, 0))
        s = d.cross(up).normalized(); up = s.cross(d).normalized()
        V += [q + (s * math.cos(2 * math.pi * k / n) + up * math.sin(2 * math.pi * k / n)) * r for k in range(n)]
    for i in range(len(Q) - 1):
        for k in range(n): j = (k + 1) % n; F.append([i * n + k, i * n + j, (i + 1) * n + j, (i + 1) * n + k])
    F = [list(reversed(f)) for f in F]; F += [list(range(n)), list(reversed([(len(Q) - 1) * n + k for k in range(n)]))]
    dodaj(par, mat, V, F); return Q


def B(x, y, z): return Vector((x, -z, y))      # układ modelu -> Blender


# ---------------------------------------------------------------- drobnica
def wkret(M, u, v, r=0.0034, mat="AP_stal", n=0.0, par=None):
    m = M @ T(n, u, v); toc(par, mat, m, [(0, r), (r * .28, r * .97), (r * .5, r * .72), (r * .56, r * .3)], 12)
    box(par, "AP_ciemny", m @ Cw(R.uniform(0, 180)), (r * .52, 0, 0), (r * .12, r * 1.75, r * .26), 0)


def galka(par, M, r, h, rest=0, mat="AP_bakelit", zeby=20, spod=1.22, kreska=True):
    """radełkowana gałka bakelitowa ze spódniczką i białą kreską"""
    m = M @ Cw(rest); n = zeby * 2
    if spod: toc(par, mat, m, [(.0006, r * spod), (h * .14, r * spod), (h * .22, r * (spod * .5 + .52))], 32)
    toc(par, mat, m, [(h * .16, r), (h * .82, r * .96), (h * .94, r * .9), (h, r * .78), (h * .985, r * .66), (h * .93, r * .6), (h * .93, 0)], n, fl=lambda i: 1 if i % 2 == 0 else .935)
    if kreska:
        box(par, "AP_biel", m, (h + .0001, 0, r * .72), (.0006, r * .11, r * .24), 0)
        if spod: box(par, "AP_biel", m, (h * .17, 0, r * (spod - .1)), (.0009, r * .1, r * .17), 0)


def wskaznik(par, M, L, rest=0, mat="AP_bakelit", s=1.0):
    """gałka „kurza stopa": wydłużony korpus ze szpicem (jak na DZ-2 i LM)"""
    m = M @ Cw(rest); w = .0085 * s; ob = [(-w, -L * .72), (w, -L * .72), (w * 1.08, L * .1), (w * .8, L * .55), (.0012, L), (-.0012, L), (-w * .8, L * .55), (-w * 1.08, L * .1)]
    toc(par, mat, m, [(.0004, L * .52), (.003, L * .52), (.004, L * .48)], 24)
    plyta(par, mat, m, ob, .003, .0165 * s, faz=.0022)
    box(par, "AP_biel", m, (.0166 * s, 0, L * .62), (.0006, .0011, L * .5), 0); wkret(m, 0, -L * .3, .0022, n=.0162 * s, par=par)


def korba(par, M, r, rest=0, h=0.012, kat=0):
    """uchwyt korbki przy krawędzi tarczy"""
    m = M @ Cw(rest + kat) @ T(h, 0, r)
    toc(par, "AP_nikiel", m, [(0, .0034), (.002, .0034)], 12); toc(par, "AP_bakelit", m, [(.002, .0042), (.004, .0056), (.013, .005), (.0165, .0056), (.019, .0044), (.0196, .002)], 16)
    toc(par, "AP_nikiel", m, [(.0194, .0022), (.0203, .0018)], 8)


def lampka(M, u, v, r=.007, mat="AP_czerwien"):
    m = M @ T(0, u, v); toc(None, "AP_nikiel", m, [(0, r * 1.45), (.003, r * 1.45), (.0045, r * 1.15), (.0045, r * .95)], 20, cap1=False)
    toc(None, mat, m, [(.002, r), (.005, r * .95), (.0085, r * .65), (.0105, 0)], 8)


def gniazdo(M, u, v, r=.0085):
    m = M @ T(0, u, v); toc(None, "AP_mosiadz", m, [(0, r * 1.12), (.001, r * 1.12)], 24); toc(None, "AP_nikiel", m, [(.001, r), (.0042, r)], 6)
    toc(None, "AP_nikiel", m, [(.0042, r * .72), (.0085, r * .72), (.009, r * .62), (.009, r * .42), (.004, r * .4)], 18, cap1=False); toc(None, "AP_ciemny", m, [(.0046, r * .42), (.0047, 0)], 12)


def bezpiecznik(M, u, v, r=.0075):
    m = M @ T(0, u, v); toc(None, "AP_nikiel", m, [(0, r * 1.2), (.002, r * 1.2)], 6); toc(None, "AP_bakelit", m, [(.002, r), (.012, r * .95), (.0135, r * .8)], 24, fl=lambda i: 1 if i % 2 else .94)
    box(None, "AP_ciemny", m, (.0135, 0, 0), (.0008, r * 1.2, .0014), 0)


# ================================================================ części wspólne dla mechanika i nawigatora
def kier(k, r=1.0): return r * math.sin(rad(k)), r * math.cos(rad(k))


def wpisz(s, u, v, linie, szer, mm, col=WHITE, odst=1.5, grub=.19):
    """wiersze wyśrodkowane w (u, v); litery zwężane, potem zmniejszane do szerokości"""
    linie = linie.split("|") if isinstance(linie, str) else linie
    def dl(t, m): xs = [p[0] for q in glify(t) for p in q]; return (max(xs) - min(xs)) * m / 1000 / CAP if xs else 0
    L = max(dl(t, mm) for t in linie); k = min(1, szer / L) if L else 1
    if k < .8: mm *= k / .8; k = .8
    for i, t in enumerate(linie): s.txt(u, v + ((len(linie) - 1) / 2 - i) * mm * odst / 1000, t, mm, col, szer=k, grub=mm / 1000 * grub)


def dzwignia(p, M, kat, k=1.0, nak=.0065):
    """przełącznik dźwigienkowy; M = rama w osi obrotu, kat = wychylenie w spoczynku nad normalną, nak = odległość osi od płyty"""
    b = M @ T(-nak, 0, 0); toc(None, "AP_nikiel", b, [(0, .0078 * k), (.0007, .0078 * k)], 16, cap0=False)
    toc(None, "AP_nikiel", b, [(.0007, .0070 * k), (.0030 * k, .0070 * k)], 6); toc(None, "AP_nikiel", b, [(.0030 * k, .0047 * k), (nak * .93, .0047 * k), (nak, .0036 * k)], 12)
    a = rad(kat); L = Matrix(((math.cos(a), 0, -math.sin(a), 0), (0, 1, 0, 0), (math.sin(a), 0, math.cos(a), 0), (0, 0, 0, 1)))
    toc(p, "AP_nikiel", M @ L, [(-.002 * k, .003 * k), (0, .0035 * k), (.003 * k, .0027 * k), (.011 * k, .0023 * k), (.0165 * k, .0033 * k), (.0188 * k, .0035 * k), (.0205 * k, .0026 * k), (.0211 * k, 0)], 10)


def lampa_oslonieta(M, u, v, r=.0085):
    """lampka tablicy z daszkiem: światło idzie tylko w dół"""
    m = M @ T(0, u, v); toc(None, "AP_kreda", m, [(0, r * 1.12), (.0016, r * 1.12), (.0022, r)], 24, cap1=True)
    V = []; F = []; n = 16; k = 5                                     # ćwiartka kuli otwarta od dołu
    for i in range(n + 1):
        for j in range(k + 1): a = math.pi * i / n; b = math.pi / 2 * j / k; V.append(m @ Vector((.002 + r * 1.05 * math.sin(b), r * math.cos(a) * math.cos(b), r * math.sin(a) * math.cos(b) - r * .12)))
    for i in range(n):
        for j in range(k): a = i * (k + 1) + j; F.append([a, a + k + 1, a + k + 2, a + 1])
    dodaj(None, "AP_satyna", V, F); dodaj(None, "AP_ciemny", [q - (m.to_3x3() @ Vector((.0004, 0, 0))) for q in V], [list(reversed(f)) for f in F])
    toc(None, "AP_mleczne", m, [(.002, r * .42), (.0045, r * .36), (.006, 0)], 12)


def zegar(M, u, v, ar, D, R0, n_t, n_p, atl_r=None, wkrety=True, n_g=None, kraw=0.0, flansza=1.0):
    """zegar lotniczy: kołnierz z krepowanego lakieru, wewnętrzny stożek, tarcza na głębokości n_t, szybka tuż pod wargą n_p"""
    m = M @ T(0, u, v); r = D / 2
    if wkrety:
        for a in (45, 135, 225, 315): x, y = kier(a, R0 * 1.0 + .0012); wkret(m, x, y, .0019, "AP_ciemnystal")
    toc(None, "AP_bakelit", m, [(0, R0 * flansza), (n_p - .0016, R0 * flansza), (n_p - .0004, R0 * flansza - .0009), (n_p, R0 * flansza - .0019), (n_p, r + .0004), (n_p - .0007, r - .0001), (n_t, r - .0009)], 48, cap1=False)
    tarcza(None, ar, m @ T(n_t, 0, 0), r, 48, "AP_TARCZE"); toc(None, "AP_szklo", m, [(n_g or n_p - .0010, r), (n_g or n_p - .0010, 0)], 32)


def igla(p, M, kat, L, ogon=.28, w=.0011, gr=.0004, mat="AP_igla", grot=True):
    """biała wskazówka w spoczynku pod kątem kat (zgodnie z zegarem od góry)"""
    m = M @ Cw(kat); t = L * ogon
    ob = [(-w * .8, -t), (w * .8, -t), (w * .75, L * .55), (w * 1.5, L * .62), (.0002, L), (-.0002, L), (-w * 1.5, L * .62), (-w * .75, L * .55)] if grot else [(-w, -t), (w, -t), (w * .5, L), (-w * .5, L)]
    plyta(p, mat, m, ob, -gr / 2, gr / 2); toc(p, mat, m, [(-gr / 2, w * 1.9), (gr * .8, w * 1.9)], 14)


def tabl(par, F, u, v, w, h, ar=None, gr=.0014, mat="AP_kreda", wk=(), r=.0015, rw=.0019, faz=.0006):
    """tabliczka lub płytka z napisem i śrubkami; wk = położenia śrub względem środka"""
    plyta(par, mat, F, pros(w, h, r, 3, u, v), 0, gr, faz=faz)
    if ar: nadruk(par, ar, F, gr + .00022, u, v)
    for (a, b) in wk: wkret(F, u + a, v + b, rw, n=gr)


def nadruk_luk(ar, M, R, n=14):
    """nadruk na walcu o osi u; M = rama w osi walca, arkusz wycentrowany na kierunku +n"""
    KW.append((None, "AP_NAPISY", NADR, ar, M, ("walec", R, n, 0)))


# ================================================================ stary GLB: pivoty, znaczniki, bryły do zachowania
STARE = {}; PM = {}


def wczytaj(sciezka):
    """zwraca składowe spójne: (nazwa obiektu, materiał, pivot albo None, bmesh w układzie świata, środek, wymiar)"""
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=sciezka); bpy.context.view_layer.update()
    sk = []
    for o in list(bpy.data.objects):
        if o.type != "MESH":
            if o.name.startswith("PIV_"): PM[o.name] = o.matrix_world.copy()
            continue
        par = o.parent.name if o.parent and o.parent.name.startswith("PIV_") else None
        bm = bmesh.new(); bm.from_mesh(o.data); bm.transform(o.matrix_world); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=2e-5); uv = bm.loops.layers.uv.active; vis = set()
        for v0 in bm.verts:
            if v0 in vis: continue
            st = [v0]; vis.add(v0); g = []
            while st:
                v = st.pop(); g.append(v)
                for e in v.link_edges:
                    w = e.other_vert(v)
                    if w not in vis: vis.add(w); st.append(w)
            ix = {v: i for i, v in enumerate(g)}; fs = {f for v in g for f in v.link_faces}
            sk.append(dict(mat=o.data.materials[0].name, piv=par, V=[v.co.copy() for v in g], F=[[ix[v] for v in f.verts] for f in fs], U=[[tuple(l[uv].uv) for l in f.loops] if uv else None for f in fs]))
        bm.free()
    for o in list(bpy.data.objects):
        if o.type == "MESH": bpy.data.objects.remove(o)
    for m in list(bpy.data.materials): bpy.data.materials.remove(m)
    for i in list(bpy.data.images): bpy.data.images.remove(i)
    return sk


def gabaryt(s, M):
    """środek i wymiar składowej w ramie M: (n, u, v), (dn, du, dv)"""
    I = M.inverted(); q = [I @ v for v in s["V"]]; a = [min(c) for c in zip(*q)]; b = [max(c) for c in zip(*q)]
    return tuple((x + y) / 2 for x, y in zip(a, b)), tuple(y - x for x, y in zip(a, b))


def zostaw(s, mat, uv=False): dodaj(s["piv"], mat, s["V"], s["F"], s["U"] if uv else None)


# ================================================================ tekstury i materiały
OUT = "."
rng = np.random.default_rng(7); N = 512


def pasmo(l0, l1):
    f = np.fft.fft2(rng.standard_normal((N, N))); q = np.hypot(*np.meshgrid(np.fft.fftfreq(N) * N, np.fft.fftfreq(N) * N)); f *= np.exp(-((np.log(np.maximum(q, .5)) - math.log(math.sqrt(l0 * l1))) / (math.log(l1 / l0) / 2 + .1)) ** 2); h = np.fft.ifft2(f).real; return h / h.std()


def tekstury():
    h = np.tanh(pasmo(38, 70) * 1.3) + .25 * pasmo(90, 160); gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 2.0; gy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 2.0
    nn = np.stack([-gx, gy, np.ones_like(gx) * 1.0], -1); nn /= np.linalg.norm(nn, axis=-1, keepdims=True); Image.fromarray(((nn * .5 + .5) * 255).astype(np.uint8)).save(f"{OUT}/AP_KREDA_N.png")
    hh = (h - h.min()) / (h.max() - h.min()); pl = pasmo(2, 6); orm = np.zeros((N, N, 3)); orm[..., 0] = 255; orm[..., 1] = np.clip(.62 - .22 * hh + .05 * pl, .25, .95) * 255; Image.fromarray(orm.astype(np.uint8)).save(f"{OUT}/AP_KREDA_ORM.png")
    sz = np.clip(1 + .010 * pl + .012 * pasmo(10, 40), .8, 1.15)[..., None] * np.array([132, 133, 127]); Image.fromarray(np.clip(sz, 0, 255).astype(np.uint8)).save(f"{OUT}/AP_SZARY.png")
    op = np.zeros((128, 128)); yy, xx = np.mgrid[0:128, 0:128]; op = np.maximum(np.cos((xx + yy) * 2 * math.pi / 16) * (np.sin((xx - yy) * 2 * math.pi / 32) > 0), np.cos((xx - yy) * 2 * math.pi / 16) * (np.sin((xx + yy) * 2 * math.pi / 32) > 0)); op = np.clip(op, 0, 1)
    gx = (np.roll(op, -1, 1) - np.roll(op, 1, 1)) * 1.2; gy = (np.roll(op, -1, 0) - np.roll(op, 1, 0)) * 1.2; nn = np.stack([-gx, gy, np.ones_like(gx)], -1); nn /= np.linalg.norm(nn, axis=-1, keepdims=True); Image.fromarray(((nn * .5 + .5) * 255).astype(np.uint8)).save(f"{OUT}/AP_OPLOT_N.png")
    Image.fromarray((np.clip(.62 + .38 * op, 0, 1)[..., None] * np.array([82, 78, 68])).astype(np.uint8)).save(f"{OUT}/AP_OPLOT.png")
    # lakier zielony i oliwkowy wnętrza, płótno, blat stołu
    def kol(n, w, c): Image.fromarray(np.clip(w[..., None] * np.array(c), 0, 255).astype(np.uint8)).save(f"{OUT}/{n}.png")
    pl1 = pasmo(3, 9); plam = pasmo(2, 5); kol("AP_ZIELONY", 1 + .016 * pl + .018 * pasmo(20, 60), (137, 151, 128)); kol("AP_OLIWKA", 1 + .02 * pl + .02 * pasmo(20, 60), (124, 132, 92))
    y, x = np.mgrid[0:N, 0:N]; sp = .5 + .25 * np.sin(x * 2 * math.pi / 8) * (np.sin(y * 2 * math.pi / 16) > 0) + .25 * np.sin(y * 2 * math.pi / 8) * (np.sin(x * 2 * math.pi / 16) > 0); kol("AP_PLOTNO", .72 + .36 * sp + .03 * pl1, (142, 124, 92))
    wl = np.fft.ifft2(np.fft.fft2(rng.standard_normal((N, N))) * np.exp(-(np.fft.fftfreq(N)[None, :] * N / 9) ** 2 - (np.fft.fftfreq(N)[:, None] * N / 170) ** 2)).real; wl /= wl.std(); kol("AP_BLAT", 1 + .018 * wl + .022 * plam + .008 * pasmo(60, 160), (178, 172, 150))


def lin(c): return tuple((x / 255 / 12.92 if x / 255 <= .04045 else ((x / 255 + .055) / 1.055) ** 2.4) for x in c[:3])


def material(n, col=(255, 255, 255), rough=.5, met=0., tex=None, nor=None, ns=1., orm=None, alfa=None, alpha=1.):
    if n in bpy.data.materials: bpy.data.materials[n].name = n + "_stary"
    m = bpy.data.materials.new(n); m.use_nodes = True; t = m.node_tree; b = t.nodes["Principled BSDF"]; b.inputs["Base Color"].default_value = (*lin(col), 1); b.inputs["Roughness"].default_value = rough; b.inputs["Metallic"].default_value = met
    def im(f, dane=False):
        q = t.nodes.new("ShaderNodeTexImage"); q.image = bpy.data.images.load(f"{OUT}/{f}.png", check_existing=True)
        if dane: q.image.colorspace_settings.name = "Non-Color"
        return q
    if tex:
        q = im(tex); t.links.new(q.outputs["Color"], b.inputs["Base Color"])
        if alfa: t.links.new(q.outputs["Alpha"], b.inputs["Alpha"]); m.surface_render_method = "BLENDED"
    if nor: q = im(nor, True); k = t.nodes.new("ShaderNodeNormalMap"); k.inputs["Strength"].default_value = ns; t.links.new(q.outputs["Color"], k.inputs["Color"]); t.links.new(k.outputs["Normal"], b.inputs["Normal"])
    if orm: q = im(orm, True); k = t.nodes.new("ShaderNodeSeparateColor"); t.links.new(q.outputs["Color"], k.inputs["Color"]); t.links.new(k.outputs["Green"], b.inputs["Roughness"]); t.links.new(k.outputs["Blue"], b.inputs["Metallic"])
    if alpha < 1: b.inputs["Alpha"].default_value = alpha; m.surface_render_method = "BLENDED"
    m.use_backface_culling = True; return m


MT = {"AP_kreda": dict(col=(30, 30, 31), nor="AP_KREDA_N", orm="AP_KREDA_ORM"), "AP_satyna": dict(col=(26, 26, 27), nor="AP_KREDA_N", ns=.22, rough=.42), "AP_szary": dict(tex="AP_SZARY", nor="AP_KREDA_N", ns=.10, rough=.48),
      "AP_bakelit": dict(col=(17, 15, 14), rough=.26), "AP_ciemny": dict(col=(10, 10, 10), rough=.8), "AP_guma": dict(col=(24, 24, 23), rough=.92), "AP_biel": dict(col=(232, 228, 212), rough=.5), "AP_white": dict(col=(24, 22, 20), rough=.5),
      "AP_wlos": dict(col=(240, 236, 220), rough=.5), "AP_nikiel": dict(col=(196, 194, 188), rough=.24, met=1), "AP_stal": dict(col=(150, 150, 146), rough=.4, met=1), "AP_ciemnystal": dict(col=(62, 62, 62), rough=.42, met=.9), "AP_goly": dict(col=(178, 176, 170), rough=.4, met=1),
      "AP_alu": dict(col=(176, 178, 178), rough=.42, met=1), "AP_kadm": dict(col=(172, 168, 146), rough=.4, met=1), "AP_mosiadz": dict(col=(186, 154, 92), rough=.34, met=1), "AP_miedz": dict(col=(170, 104, 70), rough=.4, met=1), "AP_porcelana": dict(col=(226, 218, 200), rough=.16),
      "AP_pertinaks": dict(col=(74, 44, 26), rough=.38), "AP_oplot": dict(tex="AP_OPLOT", nor="AP_OPLOT_N", rough=.62), "AP_kabel": dict(col=(28, 26, 24), rough=.7), "AP_skora": dict(col=(74, 48, 30), rough=.6), "AP_papier": dict(col=(216, 206, 176), rough=.9), "AP_okladka": dict(col=(62, 70, 52), rough=.8), "AP_olowek": dict(col=(188, 142, 40), rough=.45),
      "AP_czerwien": dict(col=(170, 22, 14), rough=.12), "AP_zielen_l": dict(col=(24, 110, 50), rough=.12), "AP_szklo": dict(col=(210, 220, 220), rough=.04, alpha=.07), "AP_NAPISY": dict(tex="AP_NAPISY", alfa=True, rough=.5),
      "AP_TARCZE": dict(tex="AP_TARCZE", rough=.5), "AP_TARCZE_MIERNIK": dict(tex="AP_TARCZE", rough=.55), "AP_DIAL": dict(tex="AP_TARCZE", rough=.5)}
MT.update({"AP_igla": dict(col=(236, 232, 214), rough=.6), "AP_mleczne": dict(col=(214, 206, 180), rough=.35), "AP_zielony": dict(tex="AP_ZIELONY", nor="AP_KREDA_N", ns=.07, rough=.5), "AP_oliwka": dict(tex="AP_OLIWKA", nor="AP_KREDA_N", ns=.08, rough=.55),
           "AP_plotno": dict(tex="AP_PLOTNO", rough=.92), "AP_blat": dict(tex="AP_BLAT", rough=.46), "AP_skoraczarna": dict(col=(36, 33, 31), nor="AP_KREDA_N", ns=.35, rough=.46), "AP_welt": dict(col=(24, 22, 20), rough=.6), "AP_bialatabl": dict(col=(206, 202, 188), rough=.55),
           "AP_kosc": dict(col=(222, 214, 188), rough=.4), "AP_szczotka": dict(col=(186, 187, 184), rough=.38, met=1), "AP_zielonalampka": dict(col=(24, 110, 50), rough=.12), "AP_soczewka": dict(col=(206, 198, 170), rough=.3),
           "MAT_FE_SW_LAMP_28": dict(col=(150, 26, 18), rough=.12), "MAT_INST_Czerwony": dict(col=(170, 22, 14), rough=.12)})
KAF = {"AP_szary": .045, "AP_satyna": .035, "AP_oplot": .0085, "AP_zielony": .032, "AP_oliwka": .032, "AP_plotno": .05, "AP_blat": .45, "AP_skoraczarna": .06}


def zbuduj(root, przed, wyj):
    """atlasy, tekstury, siatki, eksport GLB; przed = przedrostek nazw siatek (STATION_NAV…) i atlasów"""
    os.makedirs(OUT, exist_ok=True); NADR.uloz(); TAR.uloz(); print("atlasy: napisy", round(NADR.uzyte, 2), "tarcze", round(TAR.uzyte, 2))
    for (par, mat, at, ar, M, sk) in KW:
        u0, v0, u1, v1, w, h = at.uv[ar]
        if isinstance(sk, tuple) and sk[0] == "walec":
            _, Rw, n, _ = sk; am = h / 2 / Rw; V = []; F = []; U = []
            for i in range(n + 1):
                a = -am + 2 * am * i / n
                for q in (-w / 2, w / 2): V.append(M @ Vector((Rw * math.cos(a), q, Rw * math.sin(a))))
            for i in range(n): F.append([2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2]); a, b = [v0 + (v1 - v0) * (i + t) / n for t in (0, 1)]; U.append([(u0, a), (u1, a), (u1, b), (u0, b)])
            dodaj(par, mat, V, F, U)
        elif isinstance(sk, tuple) and sk[0] == "wielokat":
            P = sk[1]; dodaj(par, mat, [M @ Vector((0, *p)) for p in P], [list(range(len(P)))], [[(u0 + (u1 - u0) * (.5 + a / w), v0 + (v1 - v0) * (.5 + b / h)) for a, b in P]])
        elif isinstance(sk, tuple):
            _, r, n, r0 = sk; uv = lambda y, z: (u0 + (u1 - u0) * (.5 + y / w), v0 + (v1 - v0) * (.5 + z / h)); P = [(r * math.sin(2 * math.pi * i / n), r * math.cos(2 * math.pi * i / n)) for i in range(n)]
            dodaj(par, mat, [M @ Vector((0, *p)) for p in P], [list(reversed(range(n)))], [[uv(*p) for p in reversed(P)]])
        else:
            P = [(-w / 2, -h / 2), (w / 2, -h / 2), (w / 2, h / 2), (-w / 2, h / 2)]; dodaj(par, mat, [M @ Vector((0, *p)) for p in P], [[0, 1, 2, 3]], [[(u0, v0), (u1, v0), (u1, v1), (u0, v1)]])
    NADR.im.save(f"{OUT}/AP_NAPISY.png"); TAR.im.convert("RGB").save(f"{OUT}/AP_TARCZE.png"); tekstury()
    kod = przed.split("_")[1]; sc = bpy.context.scene; ro = bpy.data.objects[root]; M = {}; tri = 0
    for (par, mat), (V, F, U) in BUF.items():
        if mat not in M: M[mat] = material(mat, **MT[mat])
        n = f"{przed}_{par[4:]}_{mat}" if par else f"{przed}_STATIC_{mat}"; I = PM[par].inverted() if par else Matrix(); me = bpy.data.meshes.new(n)
        me.from_pydata([I @ v for v in V], [], F); me.materials.append(M[mat]); uv = me.uv_layers.new(name="UVMap"); k = KAF.get(mat, .05); me.update(); R3 = PM[par].to_3x3() if par else Matrix.Identity(3)
        for p, u in zip(me.polygons, U):
            p.use_smooth = True
            if u:
                for li, q in zip(p.loop_indices, u): uv.data[li].uv = q
            else:
                nn = R3 @ p.normal; a = max(range(3), key=lambda i: abs(nn[i])); b, c = [(1, 2), (0, 2), (0, 1)][a]
                for li in p.loop_indices: q = V[me.loops[li].vertex_index]; uv.data[li].uv = (q[b] / k, q[c] / k)
        me.set_sharp_from_angle(angle=rad(38)); o = bpy.data.objects.new(n, me); sc.collection.objects.link(o); o.parent = bpy.data.objects[par] if par else ro
        tri += sum(len(p.vertices) - 2 for p in me.polygons)
    for m in bpy.data.materials:                                       # nazwy z kodem stanowiska: w grze każdy GLB ma własne atlasy
        if m.name in ("AP_NAPISY", "AP_TARCZE"): m.name = f"{kod}2_{m.name[3:]}"
    for i in bpy.data.images:
        if i.name.startswith(("AP_NAPISY", "AP_TARCZE")): i.name = f"{kod}2_{i.name[3:].split('.')[0]}"
    print("trójkąty", tri, "siatki", len(BUF)); bpy.ops.export_scene.gltf(filepath=wyj, export_format="GLB", export_yup=True, export_apply=False, export_tangents=False, export_image_format="AUTO", export_extras=True)
    return tri
