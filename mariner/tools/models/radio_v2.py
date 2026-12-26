# Stanowisko radiooperatora PBM-3D v2 (Claude, Blender 5.3 bpy, 2026-12-21): aparatura od nowa, fotel, stół, stelaże,
# bęben anteny i lampa z dotychczasowego STATION_RADIO.glb (GPT v11).
#   pip install bpy==5.3.* Hershey-Fonts numpy pillow
#   python3 radio_v2.py -- STARY_STATION_RADIO.glb WYJSCIE_DIR [--czyste]
# STARY_STATION_RADIO.glb = game/assets/stanowiska/STATION_RADIO.glb z commita 305f8ff. --czyste: grubsze litery, bez rysowanych rys
# i odprysków; to półprodukt dla radio_v3.py, który sam liczy brud i przetarcia z geometrii (tak powstaje model w grze).
#
# Źródła (A = zdjęcie/dokument, B = analogia, C = założenie):
#  A  RAX-1: zdjęcie płyty CG-46115 (sprzedaż muzealna), wymiar 7,5 × 7,5 in (radiomuseum.org) — układ płyty 1:1.
#  A  DZ-2: zdjęcie płyty CEX-46152 (radioblvd.com) — układ płyty; zakresy na tabeli przeliczone na zakresy z gry.
#  A  LM: zdjęcie płyty LM-13 (frostburg.edu, ta sama rodzina co LM-7).
#  A  GO-9 i tablica antenowa: AN 01-35ED-1 rys. 53; skrzynka RL-24C: rys. 66.
#  C  Napisy GO-9 (funkcje jak w grze), barwa szafy (szary lakier; rysunek pokazuje jasne płyty), klucz, ślady zużycia.
# Konwencje jak dotąd: osie modelu x = prawa burta, y = góra, z = rufa; pivoty PIV_* bez obrotu; obrót +θ wokół X = w prawo dla
# patrzącego; dźwigienki w spoczynku do góry (+72° wokół Z = w dół).
import bpy, bmesh, sys, os, math, random, json
import numpy as np
from mathutils import Matrix, Vector
from mathutils.geometry import tessellate_polygon
from PIL import Image, ImageDraw, ImageFilter
from HersheyFonts import HersheyFonts

OLD, OUT = sys.argv[sys.argv.index("--") + 1:][:2]
os.makedirs(OUT, exist_ok=True); CZYSTE = "--czyste" in sys.argv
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
        mm *= s.sk; k = mm / 1000 / CAP; g = (grub or mm / 1000 * 0.15) * (1.35 if CZYSTE else 1)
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
        if CZYSTE: return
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
        if CZYSTE: return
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


NADR = Atlas("RADIO_NAPISY", 4096, 4096, (0, 0, 0, 0))
TAR = Atlas("RADIO_TARCZE", 4096, 4096, (20, 20, 19, 255))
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


def pivot(n, M): PIV[n] = M.translation.copy(); return n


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
    at = atlas or NADR; KW.append((par, mat or ("RADIO_NAPISY" if at is NADR else "RADIO_TARCZE"), at, ar, M @ T(n, u, v), skala))


KW = []
def tarcza(par, ar, M, r, n=48, mat="RADIO_TARCZE", r0=0.0): KW.append((par, mat, TAR, ar, M, ("kolo", r, n, r0)))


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
def wkret(M, u, v, r=0.0034, mat="RADIO_stal", n=0.0, par=None):
    m = M @ T(n, u, v); toc(par, mat, m, [(0, r), (r * .28, r * .97), (r * .5, r * .72), (r * .56, r * .3)], 12)
    box(par, "RADIO_ciemny", m @ Cw(R.uniform(0, 180)), (r * .52, 0, 0), (r * .12, r * 1.75, r * .26), 0)


def tog(p, M, u, v, par_static=None, duza=1.0):
    """przełącznik dźwigienkowy: nakrętka, tulejka, dźwignia pod pivotem (spoczynek: do góry)"""
    k = duza; m = M @ T(0, u, v)
    toc(None, "RADIO_nikiel", m, [(0, .0082 * k), (.0008, .0082 * k)], 20)
    toc(None, "RADIO_nikiel", m, [(.0008, .0072 * k), (.0032 * k, .0072 * k)], 6); toc(None, "RADIO_nikiel", m, [(.0032 * k, .0048 * k), (.0085 * k, .0048 * k), (.0092 * k, .0036 * k)], 14)
    mp = M @ T(.0085 * k, u, v); pivot(p, mp)
    a = rad(36); L = Matrix(((math.cos(a), 0, -math.sin(a), 0), (0, 1, 0, 0), (math.sin(a), 0, math.cos(a), 0), (0, 0, 0, 1)))
    toc(p, "RADIO_nikiel", mp @ L, [(-.003 * k, .003 * k), (0, .0036 * k), (.003 * k, .0028 * k), (.012 * k, .0024 * k), (.018 * k, .0034 * k), (.0205 * k, .0036 * k), (.0225 * k, .0027 * k), (.0232 * k, 0)], 12)


def galka(par, M, r, h, rest=0, mat="RADIO_bakelit", zeby=20, spod=1.22, kreska=True):
    """radełkowana gałka bakelitowa ze spódniczką i białą kreską"""
    m = M @ Cw(rest); n = zeby * 2
    if spod: toc(par, mat, m, [(.0006, r * spod), (h * .14, r * spod), (h * .22, r * (spod * .5 + .52))], 32)
    toc(par, mat, m, [(h * .16, r), (h * .82, r * .96), (h * .94, r * .9), (h, r * .78), (h * .985, r * .66), (h * .93, r * .6), (h * .93, 0)], n, fl=lambda i: 1 if i % 2 == 0 else .935)
    if kreska:
        box(par, "RADIO_biel", m, (h + .0001, 0, r * .72), (.0006, r * .11, r * .24), 0)
        if spod: box(par, "RADIO_biel", m, (h * .17, 0, r * (spod - .1)), (.0009, r * .1, r * .17), 0)


def wskaznik(par, M, L, rest=0, mat="RADIO_bakelit", s=1.0):
    """gałka „kurza stopa": wydłużony korpus ze szpicem (jak na DZ-2 i LM)"""
    m = M @ Cw(rest); w = .0085 * s; ob = [(-w, -L * .72), (w, -L * .72), (w * 1.08, L * .1), (w * .8, L * .55), (.0012, L), (-.0012, L), (-w * .8, L * .55), (-w * 1.08, L * .1)]
    toc(par, mat, m, [(.0004, L * .52), (.003, L * .52), (.004, L * .48)], 24)
    plyta(par, mat, m, ob, .003, .0165 * s, faz=.0022)
    box(par, "RADIO_biel", m, (.0166 * s, 0, L * .62), (.0006, .0011, L * .5), 0); wkret(m, 0, -L * .3, .0022, n=.0162 * s, par=par)


def korba(par, M, r, rest=0, h=0.012, kat=0):
    """uchwyt korbki przy krawędzi tarczy"""
    m = M @ Cw(rest + kat) @ T(h, 0, r)
    toc(par, "RADIO_nikiel", m, [(0, .0034), (.002, .0034)], 12); toc(par, "RADIO_bakelit", m, [(.002, .0042), (.004, .0056), (.013, .005), (.0165, .0056), (.019, .0044), (.0196, .002)], 16)
    toc(par, "RADIO_nikiel", m, [(.0194, .0022), (.0203, .0018)], 8)


def lampka(M, u, v, r=.007, mat="RADIO_czerwien"):
    m = M @ T(0, u, v); toc(None, "RADIO_nikiel", m, [(0, r * 1.45), (.003, r * 1.45), (.0045, r * 1.15), (.0045, r * .95)], 20, cap1=False)
    toc(None, mat, m, [(.002, r), (.005, r * .95), (.0085, r * .65), (.0105, 0)], 8)


def gniazdo(M, u, v, r=.0085):
    m = M @ T(0, u, v); toc(None, "RADIO_mosiadz", m, [(0, r * 1.12), (.001, r * 1.12)], 24); toc(None, "RADIO_nikiel", m, [(.001, r), (.0042, r)], 6)
    toc(None, "RADIO_nikiel", m, [(.0042, r * .72), (.0085, r * .72), (.009, r * .62), (.009, r * .42), (.004, r * .4)], 18, cap1=False); toc(None, "RADIO_ciemny", m, [(.0046, r * .42), (.0047, 0)], 12)


def bezpiecznik(M, u, v, r=.0075):
    m = M @ T(0, u, v); toc(None, "RADIO_nikiel", m, [(0, r * 1.2), (.002, r * 1.2)], 6); toc(None, "RADIO_bakelit", m, [(.002, r), (.012, r * .95), (.0135, r * .8)], 24, fl=lambda i: 1 if i % 2 else .94)
    box(None, "RADIO_ciemny", m, (.0135, 0, 0), (.0008, r * 1.2, .0014), 0)


def zacisk(M, u, v, lit, r=.0072):
    """zacisk antenowy: porcelanka + bakelitowa nakrętka z literą"""
    m = M @ T(0, u, v); toc(None, "RADIO_porcelana", m, [(0, r * 1.5), (.004, r * 1.42), (.011, r * 1.05), (.012, r * .8)], 24)
    toc(None, "RADIO_mosiadz", m, [(.012, r * .5), (.016, r * .5)], 10); toc(None, "RADIO_bakelit", m, [(.016, r * .95), (.017, r), (.027, r), (.0285, r * .85)], 24, fl=lambda i: 1 if i % 2 else .96)
    nadruk(None, "LIT_" + lit, m, .0287)


def wtyk(M, u, v, r=.017, wys=.05, kat=None):
    """okrągłe złącze typu AN z nakrętką; zwraca punkt wyjścia kabla (Blender)"""
    m = M @ T(0, u, v); toc(None, "RADIO_alu", m, [(0, r * 1.28), (.0025, r * 1.28), (.003, r * 1.02), (.008, r * 1.02)], 28)
    toc(None, "RADIO_kadm", m, [(.007, r * 1.16), (.02, r * 1.16), (.0215, r * 1.05)], 40, cap0=True, fl=lambda i: 1 if i % 2 else .955)
    toc(None, "RADIO_kadm", m, [(.0215, r * .92), (.03, r * .88), (.036, r * .66), (wys, r * .6)], 24)
    toc(None, "RADIO_kadm", m, [(wys - .008, r * .78), (wys, r * .78), (wys + .002, r * .6)], 6, cap0=True); return m @ Vector((wys, 0, 0)), m @ Vector((wys + .02, 0, 0))


def miernik(piv, M, u, v, r, ar, ucho=True):
    """miernik tablicowy: bakelitowy kołnierz, tarcza, wskazówka, szkło"""
    m = M @ T(0, u, v)
    toc(None, "RADIO_bakelit", m, [(0, r * 1.0), (.0045, r * 1.0), (.006, r * .97), (.007, r * .9), (.0145, r * .88), (.016, r * .85), (.016, r * .78), (.013, r * .76), (.004, r * .75)], 40, cap1=False)
    if ucho:
        for a in (45, 135, 225, 315): wkret(m, r * .93 * math.sin(rad(a)) * 1.0, r * .93 * math.cos(rad(a)), .0019, n=.0062)
    tarcza(None, ar, m @ T(.0045, 0, 0), r * .765, 36, "RADIO_TARCZE_MIERNIK")
    mp = m @ T(.0075, 0, -r * .18); pivot(piv, mp)
    toc(piv, "RADIO_ciemny", mp, [(-.001, r * .11), (.0022, r * .1), (.0026, 0)], 14)
    dodaj(piv, "RADIO_white", [mp @ Vector((q, a, b)) for q in (.0004, .0012) for a, b in ((-.0008, -r * .2), (.0008, -r * .2), (.00025, r * .74), (-.00025, r * .74))], [[4, 5, 6, 7], [3, 2, 1, 0], [0, 1, 5, 4], [1, 2, 6, 5], [2, 3, 7, 6], [3, 0, 4, 7]])
    toc(None, "RADIO_szklo", m, [(.0125, r * .77), (.0132, r * .5), (.0134, 0)], 28)


# ================================================================ RAX-1
ZAKR = {"LOW": [(200, 300, 5, 1), (300, 500, 10, 2), (500, 900, 20, 5), (900, 1500, 50, 10)],
        "MEDIUM": [(1500, 2400, 50, 10), (2400, 3800, 100, 20), (3800, 6000, 100, 20), (6000, 9000, 200, 50)],
        "HIGH": [(7000, 10000, 200, 50), (10000, 13000, 200, 50), (13000, 17500, 500, 100), (17500, 22500, 500, 100), (22500, 27000, 500, 100)]}
RAX = {"LOW": (0.663, 3.111, 4.66), "MEDIUM": (0.458, 3.416, 4.66), "HIGH": (0.458, 3.662, 4.66)}
OPISR = {"LOW": (".2-1.5", "MC."), "MEDIUM": ("1.5-9", "MC."), "HIGH": ("7-27", "MC.")}
POZ4 = [180, 254, 308, 413]; POZ5 = [180, 226, 272, 318, 402]      # położenia dźwigni BAND CHANGE (zdjęcie; 5 zakresów — C)
for lit in "AG":
    s = ark("LIT_" + lit, .014, .014, 6000); s.txt(0, 0, lit, 5, grub=.0008)
for o in ZAKR:
    s = ark("RAX_P_" + o, .1905, .1905, 4500)
    for (u, a, t) in [(-.0757, 22, "MCW"), (-.0757, 0, "OFF"), (-.0757, -32, "CW")]:
        s.tik(u, .0137, .0305, .034, 180 + a, .0005)
    s.txt(-.0855, -.0235, "MCW", 2.6); s.txt(-.0757, -.0285, "OFF", 2.6); s.txt(-.0565, -.0195, "CW", 2.6)
    for a in (20, -20): s.tik(.0755, .0123, .0305, .034, 180 + a, .0005)
    s.txt(.0605, -.0235, "AVC", 2.6); s.txt(.0855, -.0235, "MAN", 2.6)
    s.txt(-.0735, -.0665, "ANT.TRIM", 2.7)
    for i in range(11): s.tik(.070, -.0555, .0215, .0245, -135 + 27 * i, .0005)
    s.txt(.0515, -.0765, "MIN", 2.2); s.txt(.0885, -.0765, "MAX", 2.2); s.txt(.0535, -.088, "PHONES", 2.4)
    s.kreski([(-.083, -.0785), (-.0815, -.0755), (-.0800, -.0785)], .0004); s.kreski([(.0885, .0715), (.0915, .070), (.0885, .0685)], .0004)
    s.wytarcie(150, gr=.0022); s.rysy(45)
    s.cien(-.0755, .0137, .014); s.cien(.0755, .0123, .014)
    k = ark("RAX_O_" + o, .136, .150, 4500); cz = POZ5 if o == "HIGH" else POZ4; dv = .0276 - .022
    for i, a in enumerate(cz): k.nak(0, dv, .0425 if a % 360 > 60 else .0405, a + (4 if a > 360 else 0), str(i + 1), 3.6)
    k.txt(-.0285, dv + .002, "BAND", 3.1); k.txt(.0315, dv + .002, "CHANGE", 3.1)
    k.lukiem(0, dv, .0535, 180 + 24, "INCREASE", 3.0, dol=True); k.lukiem(0, dv, .0535, 180 - 24, "DECREASE", 3.0, dol=True)
    k.luk(0, dv, .0535, 180 - 6, 180 + 6, .0005)
    for q in (1, -1):
        k.luk(0, dv, .0535, 180 + q * 42, 180 + q * 55, .0005); a = 180 + q * 55; U = .0535 * math.sin(rad(a)); V = dv + .0535 * math.cos(rad(a))
        k.kreski([(U + q * .0002, V - .004), (U, V), (U + q * .0034, V - .0026)], .0005)
    k.txt(0, -.0655, "FREQUENCY BAND", 2.7); k.rysy(20)
    d = ark("RAX_D_" + o, .126, .126, 7000, TAR, (17, 17, 16, 255)); pr = [.0590, .0520, .0450, .0380] if o != "HIGH" else [.0592, .0536, .048, .0424, .0368]
    for (a, b, lab, mal), r0 in zip(ZAKR[o], pr):
        d.luk(0, 0, r0 - .0022, 0, 320, .00022, (200, 196, 180, 255)); n = round((b - a) / mal)
        for i in range(n + 1):
            f = a + mal * i; g = 320 * (f - a) / (b - a); duz = (f % lab) == 0
            d.tik(0, 0, r0 - .0022, r0 - (.0002 if duz else .0012), g, .0003 if duz else .0002)
            if duz and (i < n or True):
                t = f"{f/1000:.1f}" if o == "HIGH" else str(f); gg = g
                x, y = (r0 - .0040) * math.sin(rad(gg)), (r0 - .0040) * math.cos(rad(gg)); d.txt(x, y, t, 2.0 if o != "HIGH" else 1.9, ang=gg, grub=.00032)
s = ark("RAX_SZYLD", .078, .045, 6000, TAR, (24, 24, 23, 255)); s.prost(-.038, -.0215, .038, .0215, outline=(176, 172, 158, 255))
for i, (t, m) in enumerate([("RADIO RECEIVER", 3.2), ("TYPE CG-46116", 2.2), ("SUPPLY: 28 VOLTS D.C.", 1.7), ("A UNIT OF MODEL RAX-1 AIRCRAFT RADIO EQUIPMENT", 1.4), ("NAVY DEPARTMENT - BUREAU OF SHIPS", 1.9), ("GENERAL ELECTRIC", 2.6)]):
    s.txt(0, .016 - i * .0063, t, m, (206, 202, 186, 255))
s = ark("RAX_TEL", .15, .023, 5000)
for (y, t) in ((.0072, "TEL B"), (0, "OFF"), (-.0072, "TEL A")): s.txt(.0585, y, t, 2.3, a="r"); s.kreski([(.0592, y), (.0612, y * .8)], .0003)
s.txt(-.070, 0, "OUTPUT", 2.4, a="l"); s.wytarcie(20, gr=.0012)


def zrob_rax(o):
    x, y, z = RAX[o]; F = rama(x, y, z); p = f"PIV_RAX_{o}_"; W = .1905
    box(None, "RADIO_kreda", F, (-.216, 0, 0), (.424, .186, .186), .003)                    # skrzynia
    plyta(None, "RADIO_kreda", F, pros(W, W, .003), -.006, 0, faz=.0012)
    box(None, "RADIO_kreda", F, (-.21, 0, .0945), (.425, .191, .005), .0015)                # pokrywa z rantem
    for u in (-.0962, .0962): box(None, "RADIO_kreda", F, (-.21, u, .087), (.425, .0014, .014), .0005)
    nadruk(None, "RAX_P_" + o, F)
    for (u, v) in [(-.086, .0775), (.056, .0775), (.0905, .0775), (-.0875, .031), (.0905, .0265), (-.0885, -.0385), (.0905, -.0385), (-.0905, -.075), (.0905, -.0865)]: wkret(F, u, v, .0036, "RADIO_ciemnystal")
    for (sg) in (-1, 1):                                                                       # szyld na boku
        S = Matrix(((0, 0 if 0 else -sg * 0, 0, 0),) * 4) if False else None
    if o != "LOW" or True:
        # bok rufowy (z +): normalna −y Blendera
        S = Matrix(((1, 0, 0, 0), (0, 1, 0, 0), (0, 0, 1, 0), (0, 0, 0, 1)))
        S = Matrix(((0, 1, 0, x + .16), (-1, 0, 0, -(z + .0968)), (0, 0, 1, y - .005), (0, 0, 0, 1)))
        box(None, "RADIO_ciemny", S, (.0002, 0, 0), (.0008, .078, .045), 0); nadruk(None, "RAX_SZYLD", S, .0008, atlas=TAR)
    # obudowa skali: okrąg z uchem u góry i u dołu
    ob = []
    R0 = .065; cv = .022
    def lk(a0, a1, n): return [(R0 * math.sin(rad(a0 + (a1 - a0) * i / n)), cv + R0 * math.cos(rad(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]
    g = [(.0375, .0945), (.0395, .0915), (.0395, .078)] + lk(42, 146, 18) + [(.0355, -.040), (.0325, -.048), (.029, -.050)]
    ob = list(reversed(g + [(-a, b) for a, b in reversed(g)]))
    hub = .0276
    okno = [(-.0245, hub + .0565), (-.0125, hub + .0612), (0, hub + .0627), (.0125, hub + .0612), (.0245, hub + .0565), (.0245, hub + .0255), (.0125, hub + .0155), (-.0125, hub + .0155), (-.0245, hub + .0255)]
    H = .0125; G = F @ T(H, 0, 0)
    plyta(None, "RADIO_kreda", F, ob, 0, H, [okno], faz=.003)
    nadruk(None, "RAX_O_" + o, G, u=0, v=cv)
    plyta(None, "RADIO_ciemnystal", F, [(u * 1.0 + (.0014 if u > 0 else -.0014 if u < 0 else 0), v + (.0014 if v > hub + .03 else -.0014)) for u, v in reversed(okno)], H, H + .0008, [okno], faz=0)
    D = pivot(p + "DIAL", F @ T(.006, 0, hub)); tarcza(D, "RAX_D_" + o, F @ T(.006, 0, hub), .0625, 64, "RADIO_DIAL")
    box(None, "RADIO_wlos", F, (H - .0025, 0, hub + .0375), (.0005, .00032, .0475), 0)                  # kreska odczytu
    dodaj(None, "RADIO_szklo", [F @ Vector((H - .0012, *q)) for q in okno], [list(reversed(range(len(okno))))])
    for q in (-1, 1):
        for (u, v) in ((.0308, hub + .054), (.0308, hub + .031), (.0215, hub + .0165)): wkret(G, q * u, v, .0024, "RADIO_ciemnystal")
    # dźwignia zmiany zakresu
    m = G @ T(0, 0, hub); toc(None, "RADIO_kreda", m, [(0, .0135), (.003, .013), (.0045, .0115), (.007, .0112)], 28); pivot(p + "BAND", m)
    toc(p + "BAND", "RADIO_kreda", m, [(.007, .0088), (.017, .0082), (.0195, .0066), (.0205, .003)], 24)
    A = m @ Cw(180); plyta(p + "BAND", "RADIO_kreda", A, [(-.0036, 0), (.0036, 0), (.0030, .030), (.0018, .0328), (-.0018, .0328), (-.0030, .030)], .0095, .0155, faz=.0018)
    box(p + "BAND", "RADIO_goly", A, (.0156, 0, .0295), (.0006, .0026, .0045), .0002)
    for a in (55, 165): toc(None, "RADIO_ciemnystal", m @ T(0, .0205 * math.sin(rad(a)), .0205 * math.cos(rad(a))), [(0, .003), (.006, .003), (.0068, .0022)], 12)
    # dźwignie rodzaju pracy i AVC
    for (nz, u, v) in (("MODE0", -.0757, .0137), ("MODE1", .0755, .0123)):
        m = F @ T(0, u, v); toc(None, "RADIO_kreda", m, [(0, .0095), (.0035, .009)], 24); pivot(p + nz, m); A = m @ Cw(180)
        toc(p + nz, "RADIO_kreda", m, [(.0035, .0078), (.0105, .0075), (.013, .0058), (.0135, .002)], 20)
        plyta(p + nz, "RADIO_kreda", A, [(-.0048, 0), (.0048, 0), (.0040, .0245), (.003, .0285), (-.003, .0285), (-.0040, .0245)], .0045, .0115, faz=.0018)
        box(p + nz, "RADIO_biel", A, (.0116, 0, .0225), (.0005, .0008, .009), 0)
    m = F @ T(0, -.0755, -.0515); pivot(p + "GAIN", m); galka(p + "GAIN", m, .0095, .017, -135, "RADIO_kreda", 16, 1.05)
    m = F @ T(0, .070, -.0555); galka(None, m, .0165, .021, 20, zeby=34, spod=0); nadruk(None, "RAX_VOL", m, .0212)
    # pokrętło strojenia — tarcza z korbką
    m = F @ T(0, -.002, -.0765); pivot(p + "TUNING", m)
    toc(p + "TUNING", "RADIO_kreda", m, [(.002, .024), (.004, .0278), (.0125, .0278), (.0142, .0262), (.0144, 0)], 48, cap0=True); nadruk(p + "TUNING", "RAX_TUN", m, .0146); korba(p + "TUNING", m, .0185, 0, .0143)
    gniazdo(F, .072, -.0885 + .0025, .0072); pivot(p + "PHONES", F @ T(.0, .072, -.086))
    q = F @ T(0, .072, -.086); toc(p + "PHONES", "RADIO_bakelit", q, [(.009, .0052), (.030, .0056), (.033, .0042), (.034, .0028)], 16, cap0=True)
    e = q @ Vector((.034, 0, 0)); PHON[o] = e
    zacisk(F, .0765, .0695, "A"); zacisk(F, -.083, -.0885, "G")
    a = F @ Vector((.0145, .0765, .0695)); rurka(None, "RADIO_oplot", [a, F @ Vector((.018, .0905, .068)), F @ Vector((.006, .1005, .066)), F @ Vector((-.05, .103, .058)), F @ Vector((-.16, .103, .03))], .0016, 8)
    # uchwyty mocujące i rama amortyzowana z przełącznikiem wyjścia
    for u in (-.046, .042):
        plyta(None, "RADIO_mosiadz", F, [(u - .0072, -.0985), (u + .0072, -.0985), (u + .0072, -.0855), (u + .0045, -.0805), (u - .0045, -.0805), (u - .0072, -.0855)], .0002, .0016, faz=.0005); wkret(F, u, -.088, .0042, "RADIO_mosiadz", .0016)
    E = rama(x - .004, y - .1105, z); plyta(None, "RADIO_kreda", E, pros(.186, .0225, .002), -.004, 0, faz=.0008)
    box(None, "RADIO_kreda", E, (-.19, 0, .0085), (.37, .18, .003), .0005); nadruk(None, "RAX_TEL", E)
    tog(p + "RACK_OUTPUT", E, .070, 0, duza=.8)
    for u in (-.088, .0885): wkret(E, u, 0, .0026, "RADIO_ciemnystal")
    for u in (-.065, .065):
        for n in (-.05, -.33): toc(None, "RADIO_guma", E @ T(n, u, -.0112) @ Matrix.Rotation(-math.pi / 2, 4, 'Y'), [(0, .017), (.006, .017), (.008, .012), (.018, .011)], 16)


PHON = {}
s = ark("RAX_VOL", .034, .034, 7000); s.txt(0, -.0005, "INCREASE", 2.5, (214, 186, 130, 255), ang=8); s.txt(-.0005, -.0045, "OUTPUT", 2.5, (214, 186, 130, 255), ang=8)
s.kreski([(.0015, .0035), (.0025, .0115)], .0005, (214, 186, 130, 255)); s.kreski([(.0008, .009), (.0025, .0115), (.0036, .0088)], .0005, (214, 186, 130, 255)); s.luk(0, 0, .0118, 140, 235, .0005, (214, 186, 130, 255))
s = ark("RAX_TUN", .056, .056, 5000); s.txt(0, -.006, "TUNING", 3.4)
for _ in range(60):
    a = R.uniform(0, 360); s.luk(0, 0, R.uniform(.0252, .0268), a, a + R.expovariate(1 / 7), R.uniform(.0003, .0011), (165, 163, 156, R.randrange(120, 255)))

# ================================================================ DZ
DZF = rama(0.369, 3.512, 4.922); DW, DH = .304, .270; OKN = (.103, .013)
s = ark("DZ_P", DW, DH, 4500)
s.txt(-.028, .125, "UNILATERAL", 3); s.txt(-.028, .1195, "ADJUSTMENT", 3)
for i in range(21): s.tik(-.028, .070, .029, .0335 if i % 2 == 0 else .0315, -135 + 13.5 * i, .0005)
for i in range(11): s.nak(-.028, .070, .0385, -135 + 27 * i, str(i * 10), 2.6)
for a, t1, t2 in ((-55, "200", "400"), (0, "400", "800"), (55, "800", "1600")):
    s.tik(-.077, -.009, .038, .042, a, .0006); q = .051; U, V = -.077 + q * math.sin(rad(a)) * 1.06, -.009 + q * math.cos(rad(a)); s.txt(U, V + .0022, t1, 2.7); s.txt(U, V - .0022, t2, 2.7)
s.txt(-.077, -.0465, "FREQUENCY RANGE", 2.9); s.txt(-.077, -.0515, "KILOCYCLES", 2.2)
for a, t in ((-32, "ANT."), (32, "LOOP")): s.tik(.022, -.079, .033, .0365, a, .0006); s.nak(.022, -.079, .0425, a, t, 2.8)
s.txt(.022, -.1165, "SELECTOR", 3)
s.lukiem(.044, -.016, .0268, 0, "VOLUME", 3); 
for q in (1, -1): s.luk(.044, -.016, .0268, q * 30, q * 62, .0005); s.kreski([(.044 + q * .0205, -.0005), (.044 + q * .0238, -.0036), (.044 + q * .0195, -.0040)], .0005)
for (u, a, b, c) in ((-.080, "CW", "MCW", ""), (-.050, "ON", "OFF", "AUDIO"), (-.019, "ON", "OFF", "POWER")): s.txt(u, -.0675, a, 2.6); s.txt(u, -.1035, b, 2.6); s.txt(u, -.1105, c, 2.8)
s.txt(-.1185, -.0765, "LOOP", 2.8); s.txt(.066, -.0785, "DYNAMOTOR", 2.4); s.txt(.103, -.0785, "POWER", 2.6); s.txt(.1255, -.1255, "PHONES", 2.2)
for v, t, t2 in ((.030, "UNILAT.", "COUP."), (.004, "UNILAT.", "TRIM"), (-.022, "ANT.", "TRIM")): s.txt(-.008, v - .0092, t, 1.9); s.txt(-.008, v - .0122, t2, 1.9)
s.txt(-.1185, -.0235, "ANTENNA", 2.1); s.txt(-.1185, -.0268, "EQUALIZER", 2.1); s.txt(OKN[0], .0375, "TUNING", 3.2)
s.wytarcie(90, gr=.0014); s.rysy(70)
c = ark("DZ_TAB", .112, .060, 7000, TAR, (15, 15, 14, 255)); KR = (222, 218, 202, 255); c.prost(-.055, -.029, .055, .029, outline=KR, grub=.0005); c.txt(0, .0247, "FREQUENCY IN KILOCYCLES", 2.7)
c.prost(-.055, -.029, .055, .0213, outline=KR); kol = [-.045, -.018, .011, .040]
for u, t in zip(kol, ["DIAL", "200-400", "400-800", "800-1600"]): c.txt(u, .0186, t, 2.1)
for u in (-.0345, -.0035, .0255): c.kreski([(u, .0213), (u, -.029)], .0003)
c.kreski([(-.055, .0157), (.055, .0157)], .0004)
for i in range(11):
    v = .0134 - i * .00405
    for u, t in zip(kol, [str(i * 100), str(200 + 20 * i), str(400 + 40 * i), str(800 + 80 * i)]): c.txt(u, v, t, 2.1)
    if i: c.kreski([(-.055, v + .002), (.055, v + .002)], .00015, (120, 118, 108, 255))
d = ark("DZ_D", .072, .072, 9000, TAR, (24, 23, 20, 255))
d.luk(0, 0, .0345, 0, 300, .0003)
for i in range(101):
    g = 3 * i; d.tik(0, 0, .0345, .0318 if i % 10 == 0 else .0327 if i % 5 == 0 else .0333, g, .0003)
    if i % 5 == 0: d.txt(.0297 * math.sin(rad(g)), .0297 * math.cos(rad(g)), str(i * 10), 2.3 if i % 10 == 0 else 1.7, ang=g, grub=.00035)
s = ark("DZ_SZYLD", .10, .032, 6000, TAR, (58, 92, 84, 255)); s.prost(-.0485, -.0145, .0485, .0145, outline=(190, 200, 180, 255))
for i, (t, m) in enumerate([("RADIO DIRECTION FINDER RECEIVER", 2.4), ("NAVY MODEL DZ-2     28 VOLTS D.C.", 2), ("NAVY DEPARTMENT - BUREAU OF SHIPS", 2), ("RCA MANUFACTURING CO.  CAMDEN, N.J.", 1.8)]): s.txt(0, .0098 - i * .0065, t, m, (214, 214, 190, 255))


def zrob_dz():
    F = DZF; ou, ov = OKN; ok = pros(.044, .032, .002, 3, ou, ov)
    box(None, "RADIO_kreda", F, (-.26, 0, 0), (.488, .296, .262), .004)
    plyta(None, "RADIO_alu", F, pros(DW, DH, .002), -.016, -.003, [ok], faz=.0004); plyta(None, "RADIO_satyna", F, pros(DW - .005, DH - .005, .002), -.003, 0, [ok], faz=.0006); nadruk(None, "DZ_P", F)
    G = Matrix(((0, 0, 1, .52), (0, -1, 0, -4.922), (1, 0, 0, 3.512 + .1312), (0, 0, 0, 1))); nadruk(None, "DZ_SZYLD", G, .0006, v=-.11, atlas=TAR)
    for (u, v) in [(-.105, .126), (.02, .126), (.139, .126), (-.143, .0), (.146, -.03), (-.143, -.126), (-.04, -.126), (.05, -.126), (.146, -.126)]: wkret(F, u, v, .0036, "RADIO_ciemnystal")
    # okno strojenia
    D = F @ T(-.0105, ou, ov - .026); pivot("PIV_DZ_DIAL", D); tarcza("PIV_DZ_DIAL", "DZ_D", D, .0355, 56, "RADIO_DIAL"); box(None, "RADIO_ciemny", F, (-.0135, ou, ov), (.001, .046, .034), 0)
    plyta(None, "RADIO_bakelit", F, pros(.054, .042, .004, 4, ou, ov), 0, .0055, [ok], faz=.0018); box(None, "RADIO_czerwien", F, (.0012, ou, ov + .0095), (.0004, .0007, .012), 0)
    dodaj(None, "RADIO_szklo", [F @ Vector((.0022, *q)) for q in ok], [list(range(len(ok)))])
    box(None, "RADIO_ciemny", F, (.0006, .078, .0895), (.0012, .114, .062), .0004); nadruk(None, "DZ_TAB", F, .0014, .078, .0895, TAR)
    for (u, v) in ((.0235, .1205), (.1325, .1205), (.0235, .0585), (.1325, .0585)): wkret(F, u, v, .0017, n=.0013)
    # gałki
    m = F @ T(0, -.028, .070); pivot("PIV_DZ_UNILATERAL", m); galka("PIV_DZ_UNILATERAL", m, .0165, .021, -40, zeby=12, spod=1.2)
    plyta("PIV_DZ_UNILATERAL", "RADIO_biel", m @ Cw(-40), [(-.0052, .0175), (.0052, .0175), (0, .0275)], .0004, .0012)
    m = F @ T(0, .044, -.016); pivot("PIV_DZ_VOLUME", m); galka("PIV_DZ_VOLUME", m, .0145, .020, -135, zeby=12)
    m = F @ T(0, ou, -.045); pivot("PIV_DZ_TUNE", m); galka("PIV_DZ_TUNE", m, .0155, .021, 0, zeby=12)
    m = F @ T(0, -.077, -.009); pivot("PIV_DZ_RANGE", m); wskaznik("PIV_DZ_RANGE", m, .035, -55, s=1.15)
    m = F @ T(0, .022, -.079); pivot("PIV_DZ_SELECTOR", m); wskaznik("PIV_DZ_SELECTOR", m, .031, -32, s=1.15)
    for i, u in enumerate((-.080, -.050, -.019)): tog(f"PIV_DZ_SWITCH_{i}", F, u, -.0855)
    galka(None, F @ T(0, -.1185, -.012), .008, .013, 30, zeby=10, spod=1.1); zacisk(F, -.112, .084, "A")
    for v in (.030, .004, -.022): toc(None, "RADIO_nikiel", F @ T(0, -.008, v), [(0, .0072), (.0022, .0068), (.0022, .0048), (.0006, .0046)], 20, cap1=False); toc(None, "RADIO_ciemny", F @ T(.0006, -.008, v), [(0, .0047), (.0001, 0)], 12); box(None, "RADIO_mosiadz", F @ T(0, -.008, v) @ Cw(R.uniform(0, 90)), (.0009, 0, 0), (.0006, .0085, .0012), 0)
    gniazdo(F, .135, -.0905, .0066); gniazdo(F, .135, -.1115, .0066)
    # uchwyty: czarny walec na niklowanych głowicach
    for u in (-.1395, .1435):
        for v in (.096, -.052):
            toc(None, "RADIO_ciemnystal", F @ T(0, u, v), [(0, .0085), (.002, .0085), (.003, .006), (.036, .006)], 16); m = F @ T(.036, u, v); toc(None, "RADIO_kreda", m, [(-.0085, .0092), (.0085, .0092), (.0105, .0078)], 20, cap0=True); wkret(m, 0, 0, .0042, n=.0105)
        toc(None, "RADIO_kreda", F @ T(.036, u, -.052) @ Matrix.Rotation(-math.pi / 2, 4, 'Y'), [(0, .0062), (.148, .0062)], 16)
    # złącza i pancerne kable
    a, b = wtyk(F, -.1185, -.1015, .0165, .052); rurka(None, "RADIO_oplot", [a, b, B(.292, 3.375, 4.802), B(.306, 3.318, 4.804), B(.345, 3.290, 4.808), B(.45, 3.288, 4.81), B(.72, 3.288, 4.81)], .0072, 12)
    a, b = wtyk(F, .066, -.1015, .0165, .046); rurka(None, "RADIO_oplot", [a, b, B(.299, 3.370, 4.990), B(.312, 3.316, 4.994), B(.350, 3.290, 5.00), B(.45, 3.288, 5.01), B(.72, 3.288, 5.03)], .0072, 12)
    a, b = wtyk(F, .103, -.1015, .0165, .046); rurka(None, "RADIO_oplot", [a, b, B(.298, 3.370, 5.028), B(.311, 3.316, 5.031), B(.349, 3.290, 5.035), B(.45, 3.288, 5.04), B(.72, 3.288, 5.05)], .0072, 12)
    box(None, "RADIO_kreda", Matrix(), B(.59, 3.342, 4.922), (.43, .285, .011), .002)
    for n in (.42, .77):
        for u in (-.115, .115): toc(None, "RADIO_guma", Matrix.Translation(B(n, 3.347, 4.922 + u)) @ Matrix.Rotation(-math.pi / 2, 4, 'Y'), [(0, .024), (.008, .024), (.011, .017), (.032, .015)], 18)


# ================================================================ LM-7
LMF = rama(0.618, 3.565, 5.205); LW = .208
s = ark("LM_P", LW, LW, 4500)
s.txt(-.073, .0645, "DIAL HUNDREDS", 2.6); s.txt(-.018, .0555, "DIAL UNITS", 2.6); s.txt(.0780, .0680, "CORRECTOR", 2.5); s.txt(.0585, .0165, "FREQ. BAND", 2.6); s.txt(.0465, .0105, "LOW", 2.5); s.txt(.0735, .0105, "HIGH", 2.5)
for i in range(11): s.tik(.0715, .043, .0135, .0185, -90 + 18 * i, .0005)
s.txt(.0500, .043, "1", 2.6); s.txt(.0945, .043, "10", 2.6); s.txt(-.078, -.0005, "R.F.CPLG.", 2.5); s.txt(-.085, -.0435, "CRYSTAL", 2.6); s.txt(-.085, -.0495, "ON", 2.4); s.txt(-.085, -.0835, "OFF", 2.4)
s.txt(-.048, -.0435, "R.F.COUPLING", 2.5, szer=.92); s.txt(-.012, -.0475, "PHONES", 2.5); s.txt(.030, -.0385, "MODULATION", 2.5); s.txt(.022, -.0438, "OFF", 2.4); s.txt(.038, -.0438, "ON", 2.4); s.txt(.077, -.0435, "POWER", 2.6); s.txt(.077, -.0495, "ON", 2.4); s.txt(.077, -.0835, "OFF", 2.4)
s.kreski([(-.018, .0535), (-.018, .0465)], .0005); s.wytarcie(110, gr=.0018); s.rysy(50)
d = ark("LM_D", .0880, .0880, 7000, TAR, (15, 15, 14, 255))
for i in range(100): d.tik(0, 0, .0345, .0385 if i % 5 == 0 else .0368, 3.6 * i, .0004)
for i in range(10): d.txt(.0307 * math.sin(rad(36 * i)), .0307 * math.cos(rad(36 * i)), str(i * 10), 2.8, ang=36 * i)
# bęben setek: 50 podziałek na obwodzie (jak 50 obrotów tarczy jednostek), 20 płaskich ścianek po 2,5 podziałki
LM_R = 50 * .0015 / (2 * math.pi)
for k in range(20):
    s = ark(f"LM_B{k}", .012, .0038, 9000, TAR, (92, 78, 44, 255)); c = 2.5 * k
    for h in range(math.ceil(c - 1.25), math.floor(c + 1.25) + 1): s.kreski([(.0055, (c - h) * .0015), (.0008 if h % 5 == 0 else .0025, (c - h) * .0015)], .0003, (30, 26, 16, 255))
    if k % 2 == 0: s.txt(-.0028, 0, str(int(c)), 2.5, (26, 22, 14, 255))
s = ark("LM_SZYLD", .148, .021, 6000, TAR, (18, 18, 17, 255)); s.prost(-.073, -.0095, .073, .0095, outline=(150, 146, 134, 255)); s.txt(0, .0035, "HETERODYNE FREQUENCY METER   LM-7", 2.7); s.txt(0, -.0035, "BENDIX RADIO     U.S. NAVY - BUREAU OF SHIPS     SERIAL 2148", 1.7)


def zrob_lm():
    F = LMF; box(None, "RADIO_kreda", F, (-.105, 0, 0), (.198, LW - .004, LW - .004), .008, 3); plyta(None, "RADIO_kreda", F, pros(LW, LW, .007), -.008, 0, [pros(.0125, .0235, 0, 3, -.071, .041)], faz=.002); nadruk(None, "LM_P", F)
    box(None, "RADIO_ciemny", F, (.0008, -.018, .083), (.0016, .154, .024), .0005); nadruk(None, "LM_SZYLD", F, .0018, -.018, .083, TAR)
    for (u, v) in ((-.091, .083), (.055, .083)): wkret(F, u, v, .002, n=.0017)
    for (u, v) in ((-.0925, .031), (.089, -.0185), (-.0915, -.019), (.077, -.0285), (.018, -.028), (-.03, -.094), (.03, -.094), (.092, .092), (.092, -.094), (-.094, -.094)): wkret(F, u, v, .0032, "RADIO_ciemnystal")
    m = F @ T(0, -.018, .007); pivot("PIV_AUX_KNOB0", m); toc(None, "RADIO_bakelit", m, [(0, .0447), (.0025, .0447), (.0035, .0435), (.0035, .0385), (.0015, .0384)], 56, cap1=False)
    for a in (45, 135, 225, 315): wkret(m, .0412 * math.sin(rad(a)), .0412 * math.cos(rad(a)), .0028, "RADIO_nikiel", .0035)
    k = "PIV_AUX_KNOB0"; tarcza(k, "LM_D", m @ T(.003, 0, 0), .0386, 56, r0=.02); toc(k, "RADIO_bakelit", m, [(.0032, .025), (.014, .0245), (.016, .023), (.0162, 0)], 56, fl=lambda i: 1 if i % 2 else .985)
    for a in (120, 240, 0): wkret(m, .008 * math.sin(rad(a)), .008 * math.cos(rad(a)), .0028, "RADIO_nikiel", .0162, k)
    korba(k, m, .0165, 0, .016, 20)
    plyta(None, "RADIO_ciemnystal", F, pros(.0165, .029, .002, 3, -.071, .041), 0, .003, [pros(.011, .022, 0, 3, -.071, .041)], faz=.0008); box(None, "RADIO_biel", F, (.0024, -.0675, .041), (.0004, .004, .0005), 0)
    m = F @ T(.0018 - LM_R, -.071, .041); pivot("PIV_LM7_HUNDREDS", m)
    for q in range(20): nadruk("PIV_LM7_HUNDREDS", f"LM_B{q}", m @ Matrix.Rotation(rad(18 * q), 4, 'Y'), LM_R, atlas=TAR)
    m = F @ T(0, .0715, .043); pivot("PIV_LM7_CORRECTOR", m); wskaznik("PIV_LM7_CORRECTOR", m, .0125, -90, s=.85)
    m = F @ T(0, .0605, -.0105); pivot("PIV_LM7_BAND", m); wskaznik("PIV_LM7_BAND", m, .0155, -26, s=.85)
    wskaznik(None, F @ T(0, -.048, -.066), .0145, 200, s=.85); wskaznik(None, F @ T(0, .030, -.066), .0145, -20, s=.85); s2 = None
    tog("PIV_LM7_CRYSTAL", F, -.085, -.0665); tog("PIV_AUX_SWITCH0", F, .077, -.0665); gniazdo(F, -.012, -.066, .0078); zacisk(F, -.079, -.0185, "G" if False else "A", .0068)
    for q in (-1, 1):
        for n in (-.03, -.17): toc(None, "RADIO_guma", rama(.618, 3.4605, 5.205 + q * .085) @ T(n, 0, 0) @ Matrix.Rotation(-math.pi / 2, 4, 'Y'), [(0, .013), (.004, .012)], 14)


# ================================================================ RL-24C (rys. 66)
RLF = rama(0.688, 3.1955, 4.970); RW, RH = .216, .130
s = ark("RL_P", RW, RH, 4500); s.lukiem(-.074, -.026, .0275, 0, "INCREASE VOLUME", 2.3); s.txt(0, .0035, "RECALL", 2.4); s.txt(-.0305, -.0065, "ON", 2.2); s.txt(-.0305, -.043, "OFF", 2.2); s.txt(-.0305, -.0505, "POWER", 2.3); s.txt(.031, -.0065, "RADIO", 2.2); s.txt(.031, -.043, "I.C.S.", 2.2)
for i in range(6): a = -75 + 30 * i; s.tik(.076, -.026, .0205, .0232, a, .0005); s.nak(.076, -.026, .0268, a, str(i + 1), 2.5)
s.txt(0, -.0585, "PRESS TO TALK", 2.4); s.wytarcie(90, gr=.0018); s.rysy(40)
c = ark("RL_TAB", .158, .046, 7000, TAR, (15, 15, 14, 255)); c.prost(-.078, -.022, .078, .022, outline=KR, grub=.0005); c.txt(-.036, .0188, "PHONE NO. 1", 2.2); c.txt(.036, .0188, "PHONE NO. 2", 2.2)
for i, (a, b) in enumerate([("RECEIVER A", "RECEIVER B - I.C.S."), ("RECEIVER A", "I.C.S."), ("RECEIVER B", "I.C.S."), ("I.C.S.", "I.C.S."), ("RECEIVER A", "RECEIVER A"), ("RECEIVER B", "RECEIVER B")]):
    v = .0128 - i * .0062; c.txt(-.074, v, str(i + 1), 2.2); c.txt(.074, v, str(i + 1), 2.2); c.txt(-.036, v, a, 2.1); c.txt(.036, v, b, 2.1); c.kreski([(-.078, v + .0031), (.078, v + .0031)], .0002)
for u in (-.070, 0, .070): c.kreski([(u, .022), (u, -.022)], .0002)


def zrob_rl():
    F = RLF; box(None, "RADIO_kreda", F, (-.045, 0, 0), (.088, RW - .003, RH - .003), .003); plyta(None, "RADIO_kreda", F, pros(RW, RH, .003), -.004, 0, faz=.001); nadruk(None, "RL_P", F)
    box(None, "RADIO_ciemny", F, (.0006, 0, .035), (.0012, .161, .049), .0004); nadruk(None, "RL_TAB", F, .0014, 0, .035, TAR)
    for (u, v) in ((-.099, .056), (.099, .056), (-.099, -.056), (.099, -.056)): wkret(F, u, v, .0034, "RADIO_ciemnystal")
    galka(None, F @ T(0, -.074, -.026), .018, .02, -30, zeby=12); galka(None, F @ T(0, .076, -.026), .0165, .02, -15, zeby=12); lampka(F, 0, -.0155, .0085)
    for u in (-.0305, .031): toc(None, "RADIO_nikiel", F @ T(0, u, -.025), [(0, .0072), (.003, .0072)], 6); toc(None, "RADIO_nikiel", F @ T(0, u, -.025) @ Matrix.Rotation(rad(-30), 4, 'Y'), [(.002, .0044), (.008, .0044), (.009, .0026), (.021, .0034), (.0235, .002)], 12)
    m = F @ T(0, 0, -.044); pivot("PIV_RL24_PTT", m); toc(None, "RADIO_nikiel", m, [(0, .0115), (.004, .011), (.005, .0095), (.005, .0082)], 28, cap1=False); toc("PIV_RL24_PTT", "RADIO_bakelit", m, [(.001, .008), (.0085, .008), (.0105, .0065), (.011, 0)], 24)
    # pokrywa z rączką, złącza z lewego boku i pętle kabli
    box(None, "RADIO_ciemnystal", F, (-.045, 0, RH / 2 + .001), (.03, .13, .004), .0015)
    S = Matrix(((0, 1, 0, .688), (1, 0, 0, -4.970 + RW / 2), (0, 0, 1, 3.1955), (0, 0, 0, 1))); S = Matrix(((0, -1, 0, .733), (1, 0, 0, -(4.970 - RW / 2)), (0, 0, 1, 3.1955), (0, 0, 0, 1)))
    for v in (.038, .006):
        a, b = wtyk(S, 0, v, .0105, .030); rurka(None, "RADIO_oplot", [a, S @ Vector((.040, 0, v)), S @ Vector((.047, -.02, v - .01)), S @ Vector((.040, -.06, v + .01)), S @ Vector((.03, -.13, v + .05))], .0052, 10)


# ================================================================ GO-9
GX = 0.705; GY = 2.7795; GH = .863; SEK = {1: (5.4535, .263), 2: (5.681, .184), 3: (5.9085, .263)}
SZ = (30, 30, 28, 255)


def skala100(d, r0):
    d.luk(0, 0, r0, 0, 300, .0003)
    for i in range(101): d.tik(0, 0, r0, r0 - (.0045 if i % 10 == 0 else .0032 if i % 5 == 0 else .0022), -3 * i, .00032)
    for i in range(11): d.txt((r0 - .0068) * math.sin(rad(-30 * i)), (r0 - .0068) * math.cos(rad(-30 * i)), str(i * 10), 2.5, ang=-30 * i, grub=.0004)


d = ark("GO_SK", .070, .070, 7000, TAR, (15, 15, 14, 255)); skala100(d, .0318)
d = ark("GO_SKP", .070, .070, 7000, TAR, (15, 15, 14, 255))
for i in range(60): d.tik(0, 0, .0318, .0318 - (.004 if i % 5 == 0 else .0022), 6 * i, .00032)
d.d.polygon([d.P(-.0032, .0245), d.P(.0032, .0245), d.P(0, .0315)], fill=(214, 60, 40, 255))
def twarz(n, opis, jedn, maks, podz, lab, czer=None):
    d = ark(n, .048, .048, 7500, TAR, (226, 220, 198, 255)); K = (22, 20, 18, 255); o = -.0055; d.luk(0, o, .0172, -50, 50, .0004, K); m = maks / podz
    if czer: d.luk(0, o, .0180, *[-50 + 100 * q for q in czer], .0014, (190, 40, 28, 255))
    for i in range(podz + 1): g = -50 + 100 * i / podz; d.tik(0, o, .0172, .0212 if i % lab == 0 else .0194, g, .0005 if i % lab == 0 else .0003, K)
    for i in range(0, podz + 1, lab): g = -50 + 100 * i / podz; t = m * i; d.txt(.0143 * math.sin(rad(g)), o + .0143 * math.cos(rad(g)), f"{t:g}", 2.7, K, ang=0, grub=.0005)
    d.txt(0, -.0118, opis, 2.4, K); d.txt(0, -.0157, jedn, 1.7, K); d.kolo(0, o, .0042, (30, 28, 26, 255))
    return d


twarz("MT_ANT", "ANTENNA", "R.F. AMPERES", 10, 20, 4); twarz("MT_GRID", "GRID", "D.C. MILLIAMP.", 50, 25, 5); twarz("MT_PL", "PLATE", "D.C. MILLIAMP.", 500, 25, 5, (.8, 1)); twarz("MT_KV", "PLATE", "D.C. KILOVOLTS", 2, 20, 5); twarz("MT_FIL", "FILAMENT", "VOLTS", 15, 15, 5); twarz("MT_MOD", "MODULATOR", "D.C. MILLIAMP.", 200, 20, 5); twarz("MT_LIN", "TRAILING ANT.", "FEET OUT", 250, 25, 5)


def papier(n, w, h, tyt, wier, ppm=6000):
    p = ark(n, w, h, ppm, TAR, (216, 206, 172, 255)); K = (38, 34, 30, 255); p.prost(-w / 2 + .002, -h / 2 + .002, w / 2 - .002, h / 2 - .002, outline=K, grub=.0003); p.txt(0, h / 2 - .0080, tyt, 3.3, K)
    v = h / 2 - .0165
    for i, w_ in enumerate(wier):
        for k, t in enumerate(w_): p.txt(-w / 2 + .006 + k * (w - .010) / len(w_), v, t, 2.7 if i else 2.4, K if i == 0 else (52, 58, 96, 255), a="l", grub=.00038)
        p.kreski([(-w / 2 + .002, v - .0040), (w / 2 - .002, v - .0040)], .00018, (120, 110, 90, 255)); v -= .0081
        if v < -h / 2 + .004: break
    for _ in range(5): p.kolo(R.uniform(-w / 2, w / 2), R.uniform(-h / 2, h / 2), R.uniform(.0006, .0018), (188, 172, 130, 255))
    return p


papier("KP_1", .086, .094, "TUNING DATA - I.F.", [("CH.", "KC.", "M.O.", "P.A."), ("1", "500", "1", "24"), ("2", "4235", "1", "27"), ("3", "6470", "1", ""), ("4", "8470", "1", ""), ("",), ("",), ("",), ("",), ("",), ("",)])
papier("KP_2", .086, .094, "ANTENNA TUNING", [("KC.", "FIXED", "TRAILING"), ("500", "", ""), ("4235", "34", ""), ("6470", "", ""), ("8470", "", ""), ("",), ("",), ("",), ("",), ("",), ("",)])
papier("KP_3", .084, .088, "HIGH FREQ. TRANS.", [("CH.", "KC.", "COUPL.", "LOAD"), ("1", "500", "1", "1"), ("2", "4235", "1", "1"), ("3", "6470", "1", "1"), ("4", "8470", "1", "1"), ("",), ("",), ("",), ("",), ("",)])
papier("KP_4", .084, .088, "FREQ. CHECK  LM-7", [("DATE", "KC.", "DIAL"), ("12 JAN", "4235", "3835"), ("19 JAN", "4235", "3836"), ("26 JAN", "500", "0100"), ("",), ("",), ("",), ("",), ("",), ("",)])


def szyld(n, wier, w=.104, h=.040):
    p = ark(n, w, h, 6000, TAR, (20, 20, 19, 255)); p.prost(-w / 2 + .0012, -h / 2 + .0012, w / 2 - .0012, h / 2 - .0012, outline=(170, 166, 150, 255))
    for i, (t, m) in enumerate(wier): p.txt(0, h / 2 - .0065 - i * (h - .009) / len(wier), t, m, (210, 206, 190, 255))


szyld("SZ_1", [("INTERMEDIATE FREQUENCY TRANSMITTER", 1.9), ("NAVY TYPE CAY-52192", 3), ("300 TO 600 KC.   C.W. - M.C.W.", 1.9), ("A UNIT OF MODEL GO-9 EQUIPMENT", 1.9), ("WESTINGHOUSE ELEC. & MFG. CO.", 2.0)])
szyld("SZ_3", [("HIGH FREQUENCY TRANSMITTER", 2.1), ("NAVY TYPE CAY-52193", 3), ("3000 TO 18100 KC.   C.W. - M.C.W.", 1.9), ("A UNIT OF MODEL GO-9 EQUIPMENT", 1.9), ("WESTINGHOUSE ELEC. & MFG. CO.", 2.0)])
szyld("SZ_2", [("RECTIFIER UNIT  CAY-20103", 2.4), ("INPUT 120 V. 800 CYCLES", 2)], .078, .018)
szyld("SZ_HV", [("DANGER - HIGH VOLTAGE", 3.0), ("OPEN DOOR ONLY WITH POWER OFF", 1.9)], .092, .019)
ARK["SZ_HV"].im.paste((150, 28, 20, 255), (0, 0) + ARK["SZ_HV"].im.size); _p = ARK["SZ_HV"]; _p.prost(-.0448, -.0083, .0448, .0083, outline=(235, 228, 210, 255)); _p.txt(0, .0028, "DANGER - HIGH VOLTAGE", 3.4); _p.txt(0, -.0040, "OPEN DOOR ONLY WITH POWER OFF", 2.0)
AR_G = {}
for i, (zc, w) in SEK.items(): AR_G[i] = ark(f"GO_P{i}", w, GH, 2600)
CK = (24, 24, 22, 255)


def ety(i, u, y, t, mm=3.5):
    """grawerowana czarna tabliczka z białym napisem"""
    s = AR_G[i]; k = mm / 1000 / CAP; xs = [p[0] for q in glify(t) for p in q]; w = (max(xs) - min(xs)) * k + .006; v = y - GY
    s.prost(u - w / 2, v - mm * .00095, u + w / 2, v + mm * .00095, fill=CK, outline=(150, 148, 138, 255), grub=.00025); s.txt(u, v, t, mm)


def szafa():
    for i, (zc, w) in SEK.items():
        F = rama(GX, GY, zc); s = AR_G[i]
        box(None, "RADIO_szary", F, (-.217, 0, 0), (.422, w - .001, GH - .002), .004); plyta(None, "RADIO_szary", F, pros(w - .003, GH - .004, .003), -.006, 0, faz=.0014)
        box(None, "RADIO_ciemny", F, (-.0068, 0, 0), (.0012, w - .0002, GH - .001), 0)
        nadruk(None, f"GO_P{i}", F)
        for v in (GH / 2 - .012, GH / 4, 0, -GH / 4, -GH / 2 + .012):
            for q in (-1, 1): wkret(F, q * (w / 2 - .0085), v + (.0 if abs(v) > .3 else .004), .0037, "RADIO_ciemnystal"); s.cien(q * (w / 2 - .0085), v + (.0 if abs(v) > .3 else .004), .0045, .5)
        s.wytarcie(170, (156, 158, 154), .0018); s.rysy(90, .014, (92, 94, 90), (40, 110)); s.rysy(30, .006, (200, 202, 198), (60, 160))
        for _ in range(0 if CZYSTE else 70):                   # odpryski w rejonie gałek
            u, v = R.uniform(-w / 2, w / 2), R.uniform(-GH / 2, GH / 2); q = R.expovariate(1 / .0007); s.d.polygon([s.P(u + q * R.uniform(.3, 1) * math.cos(a), v + q * R.uniform(.3, 1) * math.sin(a)) for a in (0, 1, 2, 3, 4, 5, 5.8)], fill=(150, 152, 146, R.randrange(120, 230)))
        # wierzch: pokrywa z żaluzjami i zamkami
        G = Matrix(((0, 0, 1, GX + .215), (0, -1, 0, -zc), (1, 0, 0, GY + GH / 2), (0, 0, 0, 1)))
        plyta(None, "RADIO_szary", G, pros(w - .012, .40, .006), 0, .0025, faz=.001)
        for q in range(5): zaluzja(G, 0, -.02 + q * .034, w * .62, .012, "RADIO_szary", .0025)
        for (u, v) in ((-w / 2 + .02, -.18), (w / 2 - .02, -.18), (-w / 2 + .02, .18), (w / 2 - .02, .18)): wkret(G, u, v, .005, "RADIO_nikiel", .0025)
        for q in (-1, 1):                                       # amortyzatory
            for n in (-.07, -.36): toc(None, "RADIO_guma", Matrix.Translation(B(GX - n, 2.307, zc + q * (w / 2 - .04))) @ Matrix.Rotation(-math.pi / 2, 4, 'Y'), [(0, .025), (.008, .025), (.012, .017), (.034, .016), (.036, .02), (.0415, .02)], 18)
    # prawy bok szafy (rufa): duże żaluzje jak na rys. 53
    zc, w = SEK[3]; S = Matrix(((0, 1, 0, GX + .217), (-1, 0, 0, -(zc + w / 2 - .0004)), (0, 0, 1, GY), (0, 0, 0, 1)))
    for k in range(13): zaluzja(S, 0, .33 - k * .055, .33, .026, "RADIO_szary", 0, .013)
    for (u, v) in ((-.2, .4), (.2, .4), (-.2, 0), (.2, 0), (-.2, -.4), (.2, -.4)): wkret(S, u, v, .004, "RADIO_ciemnystal")


def zaluzja(M, u, v, w, h, mat, n0=0.0, gl=.007):
    """przetłoczenie żaluzjowe: daszek otwarty od dołu, zaokrąglone końce"""
    V = []; F = []; k = 5; m = 14
    for i in range(m + 1):
        x = -w / 2 + w * i / m; e = min(1, math.sqrt(max(0, 1 - max(0, (abs(x) - (w / 2 - h)) / h) ** 2)))
        for j in range(k + 1): t = j / k; V.append(M @ Vector((n0 + gl * e * math.sin(t * math.pi / 2), u + x, v + h / 2 - h * e * (1 - math.cos(t * math.pi / 2)) - h * (1 - e) * .5)))
    for i in range(m):
        for j in range(k): a = i * (k + 1) + j; b = a + k + 1; F.append([a, a + 1, b + 1, b])
    dodaj(None, mat, V, F); box(None, "RADIO_ciemny", M, (n0 + .0003, u, v - h * .12), (.0008, w - h, h * .7), 0)
    dodaj(None, mat, V, [list(reversed(f)) for f in F]) if False else None


def pokretlo_korba(piv, F, i, u, y, r=.0318, skala=True, rest=0):
    v = y - GY; m = F @ T(0, u, v); pivot(piv, m); q = "GO_SK" if skala else "GO_SKP"; AR_G[i].cien(u, v, r * 1.1, .6)
    toc(None, "RADIO_bakelit", m, [(0, r * 1.04), (.0018, r * 1.03)], 40)
    toc(piv, "RADIO_bakelit", m, [(.0022, r), (.0048, r), (.0056, r * .97)], 48); tarcza(piv, q, m @ T(.0058, 0, 0), r * .97, 48, r0=r * .4)
    toc(piv, "RADIO_bakelit", m, [(.0056, r * .60), (.017, r * .56), (.0195, r * .5), (.0195, r * .36), (.018, r * .32), (.018, 0)], 48, fl=lambda i: 1 if i % 2 else .95); wkret(m, 0, 0, .0036, "RADIO_nikiel", .018, piv)
    korba(piv, m, r * .80, 0, .006, 200)
    # znacznik odczytu na płycie
    plyta(None, "RADIO_biel", F, [(u - .003, v + r + .0075), (u, v + r + .0022), (u + .003, v + r + .0075)], .0003, .0014)


def skok3(i, u, y, r, n=3, k=40, teksty=None):
    s = AR_G[i]; v = y - GY
    for q in range(n):
        s.tik(u, v, r, r + .0036, q * k, .0008, CK); s.nak(u, v, r + .0080, q * k, (teksty or "123456")[q], 3.4, CK, .0007)


def zrob_go9():
    F1, F2, F3 = (rama(GX, GY, SEK[i][0]) for i in (1, 2, 3)); g = "PIV_GO9_SECTION_"
    # ---- sekcja 1
    s = AR_G[1]
    ety(1, -.067, 3.1705, "I.P.A. TUNING"); skok3(1, -.067, 3.129, .0245); s.cien(-.067, 3.129 - GY, .02, .6); m = F1 @ T(0, -.067, 3.129 - GY); pivot(g + "1_TOPKNOB", m); wskaznik(g + "1_TOPKNOB", m, .023, 0)
    plyta(None, "RADIO_kreda", F1, pros(.044, .062, .003, 4, .066, 3.135 - GY), 0, .0025, faz=.001); nadruk(None, "GO_FIL", F1, .0027, .066, 3.135 - GY); tog(g + "1_TOP_SWITCH", F1 @ T(.0025, 0, 0), .066, 3.135 - GY, duza=1.35)
    for q in (-1, 1): wkret(F1, .066 + q * .017, 3.135 - GY + q * .026, .002, n=.0025)
    ety(1, .066, 3.1765, "FILAMENT"); ety(1, -.067, 3.0535, "ANT. TUNING"); pokretlo_korba(g + "1_TUNING", F1, 1, -.067, 3.003)
    miernik(g + "1_TOPMETER", F1, .064, 2.997 - GY, .030, "MT_ANT"); s.cien(.064, 2.997 - GY, .032, .6)
    # przełącznik kanałów na trapezowej tabliczce
    v = 2.915 - GY; trap = lambda u, v, a=.046, b=.030, h1=.036, h2=.026: [(u - b, v - h2), (u + b, v - h2), (u + a, v + .004), (u + a, v + h1), (u - a, v + h1), (u - a, v + .004)]
    plyta(None, "RADIO_kreda", F1, trap(0, v), 0, .0022, faz=.0008); nadruk(None, "GO_KAN", F1, .0024, 0, v); m = F1 @ T(.0022, 0, v); pivot(g + "1_SELECTOR", m); wskaznik(g + "1_SELECTOR", m, .020, -60, s=.9)
    for (n, u, t) in (("1_LOWKNOB", -.063, "P.A. TUNING"), ("1_LOWKNOB2", .062, "M.O. TUNING")): ety(1, u, 2.8705, t); pokretlo_korba(g + n, F1, 1, u, 2.82, skala=n[-1] != "2")
    skok3(1, .062, 2.82, .0345)
    miernik(g + "1_MIDMETER", F1, 0, 2.695 - GY, .0245, "MT_GRID"); s.cien(0, 2.695 - GY, .026, .5)
    for q, a in ((-1, "KP_1"), (1, "KP_2")): karta(F1, q * .0755, 2.700 - GY, a, .086, .094)
    szyl(F1, 0, 2.608 - GY, "SZ_1", .104, .040)
    P = F1 @ T(0, 0, 2.463 - GY); plyta(None, "RADIO_kreda", P, pros(.245, .212, .004), 0, .004, faz=.0012); P = P @ T(.004, 0, 0); nadruk(None, "GO_D1", P)
    m = P @ T(0, -.042, .019); pivot(g + "1_BOTTOM_KNOB", m); wskaznik(g + "1_BOTTOM_KNOB", m, .024, 0); m = P @ T(0, .063, -.035); pivot(g + "1_BOTTOM_SW", m)
    lampka(P, .063, .040, .0075); gniazdo(P, .063, -.035, .0085); bezpiecznik(P, -.085, -.065); bezpiecznik(P, -.045, -.065); bezpiecznik(P, -.005, -.065)
    rogi(P, .245, .212)
    # ---- sekcja 2
    s = AR_G[2]
    miernik(g + "2_METER_0", F2, -.046, 3.137 - GY, .030, "MT_PL"); miernik(g + "2_METER_1", F2, .046, 3.137 - GY, .030, "MT_KV")
    for q in (-1, 1): s.cien(q * .046, 3.137 - GY, .032, .6)
    D = F2 @ T(0, 0, 2.930 - GY); plyta(None, "RADIO_ciemny", D, pros(.152, .322, .003), 0, .0006); plyta(None, "RADIO_szary", D, pros(.148, .318, .004), .0006, .0045, faz=.0015)
    for k in range(10): zaluzja(D, 0, .118 - k * .0262, .108, .015, "RADIO_szary", .0045, .0085)
    for v in (.125, -.125): toc(None, "RADIO_ciemnystal", D @ T(.005, -.0745, v - .02) @ Matrix.Rotation(-math.pi / 2, 4, 'Y'), [(0, .0038), (.04, .0038)], 12, cap0=True); box(None, "RADIO_ciemnystal", D, (.0048, -.064, v), (.0016, .018, .036), .0005); [wkret(D, -.062, v + q, .002, n=.0056) for q in (-.01, .01)]
    for v in (.125, -.125):
        m = D @ T(.0045, .064, v); toc(None, "RADIO_nikiel", m, [(0, .0075), (.004, .0075), (.005, .006)], 20); plyta(None, "RADIO_nikiel", m @ Cw(90), [(-.0035, -.004), (.0035, -.004), (.0025, .018), (-.0025, .018)], .005, .008, faz=.001)
    szyl(D @ T(.0045, 0, 0), 0, .1435, "SZ_HV", .092, .019)
    P = F2 @ T(0, 0, 2.533 - GY); plyta(None, "RADIO_kreda", P, pros(.170, .352, .004), 0, .004, faz=.0012); P = P @ T(.004, 0, 0); nadruk(None, "GO_D2", P); rogi(P, .170, .352)
    for k, u in ((0, -.045), (1, .045)): tog(g + f"2_UPPER_SW_{k}", P, u, .128, duza=1.3)
    szyl(P, 0, .073, "SZ_2", .078, .018); lampka(P, -.045, .040, .0075, "RADIO_zielen_l"); lampka(P, .045, .040, .0075)
    for k, u in enumerate((-.052, 0, .052)): m = P @ T(0, u, -.013); pivot(g + f"2_LOW_KNOB_{k}", m); galka(g + f"2_LOW_KNOB_{k}", m, .0125, .018, 0, zeby=14)
    for k, u in enumerate((-.054, -.018, .018, .054)): bezpiecznik(P, u, -.082, .0085)
    a, b = wtyk(P, -.040, -.137, .015, .044); rurka(None, "RADIO_oplot", [a, b, B(.632, 2.345, 5.636), B(.640, 2.290, 5.62), B(.675, 2.275, 5.57), B(.69, 2.272, 5.42), B(.69, 2.272, 5.30)], .0075, 12); gniazdo(P, .030, -.137, .0085); gniazdo(P, .060, -.137, .0085)
    # ---- sekcja 3
    s = AR_G[3]
    def skrzynka(piv, u, y, t):
        """osobna płytka z pokrętłem gwiazdowym i dźwignią (rys. 53)"""
        v = y - GY; plyta(None, "RADIO_kreda", F3, pros(.070, .078, .004, 4, u, v + .003), 0, .0085, faz=.002); m = F3 @ T(.0085, 0, 0); nadruk(None, "GO_SKRZ", m, u=u, v=v + .003); rogi(m @ T(0, u, v + .003), .070, .078, .006, .0024)
        q = m @ T(0, u, v); pivot(piv, q); n = 48; toc(piv, "RADIO_bakelit", q, [(.0005, .0215), (.013, .0205), (.016, .0185), (.0165, .012), (.0155, .011), (.0155, 0)], n, fl=lambda i: 1 - .085 * (0.5 + .5 * math.cos(8 * 2 * math.pi * i / n)) ** 2)
        box(piv, "RADIO_biel", q, (.0168, 0, .0155), (.0006, .0016, .005), 0); wkret(q, 0, 0, .0038, "RADIO_nikiel", .0155, piv)
        ety(3, u, y + .0505, t); s.cien(u, v + .003, .042, .45)
    skrzynka(g + "3_TOPKNOB_0", -.067, 3.135, "ANT. COUPLING"); ety(3, .066, 3.1865, "LOADING"); pokretlo_korba(g + "3_TOPKNOB_1", F3, 3, .066, 3.135, skala=False); skok3(3, .066, 3.135, .0345)
    v = 3.071 - GY; plyta(None, "RADIO_kreda", F3, trap(0, v, .040, .026, .022, .024), 0, .0022, faz=.0008) if False else None
    PL = [(-.024, v - .036), (.024, v - .036), (.031, v - .012), (.031, v + .031), (-.031, v + .031), (-.031, v - .012)]
    plyta(None, "RADIO_kreda", F3, PL, 0, .0022, faz=.0008); nadruk(None, "GO_ANT", F3, .0024, 0, v); m = F3 @ T(.0022, 0, v - .006); pivot(g + "3_SELECTOR", m); wskaznik(g + "3_SELECTOR", m, .0195, -36, s=.9)
    miernik(g + "3_TOPMETER", F3, 0, 2.974 - GY, .0245, "MT_FIL"); s.cien(0, 2.974 - GY, .026, .5)
    for q, a in ((-1, "KP_3"), (1, "KP_4")): karta(F3, q * .0785, 2.996 - GY if False else 3.005 - GY, a, .084, .088) if False else karta(F3, q * .0785, 2.988 - GY, a, .084, .088)
    ety(3, -.064, 2.9205, "P.A. BAND"); pokretlo_korba(g + "3_MIDKNOB_0", F3, 3, -.064, 2.866, skala=False); skok3(3, -.064, 2.866, .0345); skrzynka(g + "3_MIDKNOB_1", .066, 2.862, "M.O. BAND")
    miernik(g + "3_METER_0", F3, -.064, 2.779 - GY, .030, "MT_MOD"); miernik(g + "3_METER_1", F3, -.064, 2.700 - GY, .030, "MT_LIN"); s.cien(-.064, 2.74 - GY, .04, .5)
    v = 2.783 - GY; plyta(None, "RADIO_kreda", F3, trap(.066, v, .046, .030, .029, .030), 0, .0022, faz=.0008); nadruk(None, "GO_BND", F3, .0024, .066, v); m = F3 @ T(.0022, .066, v - .008); pivot(g + "3_BAND", m); wskaznik(g + "3_BAND", m, .0175, -50, s=.85)
    ety(3, .066, 2.6430, "TONE"); pokretlo_korba(g + "3_LOWKNOB", F3, 3, .066, 2.689, .029, skala=False); skok3(3, .066, 2.689, .0315)
    szyl(F3, -.055, 2.625 - GY, "SZ_3", .104, .040)
    P = F3 @ T(0, 0, 2.463 - GY); plyta(None, "RADIO_kreda", P, pros(.245, .212, .004), 0, .004, faz=.0012); P = P @ T(.004, 0, 0); nadruk(None, "GO_D3", P); rogi(P, .245, .212)
    m = P @ T(0, -.064, .012); pivot(g + "3_BOTTOM_KNOB", m); wskaznik(g + "3_BOTTOM_KNOB", m, .024, 0); tog(g + "3_BOTTOM_SW", P, .058, .022, duza=1.3); gniazdo(P, .040, -.062, .0085); gniazdo(P, .076, -.062, .0085); bezpiecznik(P, -.085, -.068); bezpiecznik(P, -.045, -.068)


def rogi(P, w, h, d=.009, r=.0032):
    for a in (-1, 1):
        for b in (-1, 1): wkret(P, a * (w / 2 - d), b * (h / 2 - d), r, "RADIO_nikiel")


def karta(F, u, v, a, w, h):
    """karta danych strojenia w metalowej ramce pod celuloidem"""
    plyta(None, "RADIO_alu", F, pros(w + .008, h + .008, .002, 3, u, v), 0, .0022, [pros(w - .003, h - .003, 0, 0, u, v)], faz=.0006); nadruk(None, a, F, .0008, u, v, TAR)
    for p in (-1, 1):
        for q in (-1, 1): wkret(F, u + p * (w / 2 + .0012), v + q * (h / 2 + .0012), .0016, n=.0022)


def szyl(F, u, v, a, w, h):
    box(None, "RADIO_ciemny", F, (.0005, u, v), (.001, w, h), .0002); nadruk(None, a, F, .0012, u, v, TAR)
    for p in (-1, 1): wkret(F, u + p * (w / 2 - .003), v, .0014, "RADIO_mosiadz", .0012)


s = ark("GO_FIL", .044, .062, 5000); s.txt(-.0145, .0165, "ON", 3); s.txt(0, -.0235, "OFF", 3); s.wytarcie(20, gr=.001)
s = ark("GO_KAN", .092, .064, 5000); s.txt(0, -.0215, "CHANNEL", 3)
for i in range(4): s.tik(0, 0, .0215, .0245, -60 + 40 * i, .0006); s.nak(0, 0, .0285, -60 + 40 * i, str(i + 1), 3.2)
s.wytarcie(20, gr=.001)
s = ark("GO_ANT", .064, .070, 5000); s.txt(0, .027, "ANTENNA", 2.7)
for a, t in ((-36, "FIXED"), (36, "TRAIL.")): s.tik(0, -.006, .0205, .0235, a, .0006); s.txt((1 if a > 0 else -1) * .0205, .0165, t, 2.4)
s = ark("GO_BND", .094, .062, 5000); s.txt(0, -.0255, "BAND", 3)
for i in range(3): a = -50 + 50 * i; s.tik(0, -.008, .0185, .0215, a, .0006); s.nak(0, -.008, .0252, a, str(i + 1), 3)
s = ark("GO_SKRZ", .070, .078, 5000)
for i in range(3): s.tik(0, -.003, .0235, .027, 40 * i, .0006); s.nak(0, -.003, .0308, 40 * i, str(i + 1), 2.9)
s.txt(-.013, .0335, "LOCK", 2); s.wytarcie(30, gr=.0012)
s = ark("GO_D1", .245, .212, 3600); s.sk = 1.25; s.txt(-.042, .068, "METER SWITCH", 3)
for i, t in enumerate(("ANT.", "PLATE", "GRID")): s.tik(-.042, .019, .0265, .030, 40 * i, .0006)
s.txt(-.042, .0525, "ANT.", 2.6); s.txt(-.010, .0475, "PLATE", 2.6); s.txt(-.0005, .0145, "GRID", 2.6)
s.txt(.063, .060, "OVERLOAD", 2.6); s.txt(.063, -.0545, "KEY", 3); s.txt(-.045, -.0485, "SPARE FUSES  15 AMP.", 2.5); s.wytarcie(80, gr=.0016); s.rysy(40)
s = ark("GO_D2", .170, .352, 3400); s.sk = 1.25
for u, t, a, b in ((-.045, "EMISSION", "MCW", "CW"), (.045, "PLATE", "ON", "OFF")): s.txt(u, .1625, t, 3); s.txt(u, .1535, a, 2.7); s.txt(u, .1035, b, 2.7)
s.txt(-.045, .0545, "FIL. ON", 2.4); s.txt(.045, .0545, "PLATE ON", 2.4)
for k, u in enumerate((-.052, 0, .052)):
    s.txt(u, .0195, f"PRESET {k + 1}", 2.4)
    for i in range(3): s.tik(u, -.013, .0165, .019, 40 * i, .0005); s.nak(u, -.013, .0222, 40 * i, str(i + 1), 2.1)
s.txt(0, -.0615, "FUSES", 2.6)
for u, t in zip((-.054, -.018, .018, .054), ("5 A.", "5 A.", "15 A.", "30 A.")): s.txt(u, -.100, t, 2.3)
s.txt(-.040, -.1625, "POWER", 2.4); s.txt(.045, -.1185, "PHONES", 2.4); s.wytarcie(110, gr=.0016); s.rysy(60)
s = ark("GO_D3", .245, .212, 3600); s.sk = 1.25; s.txt(-.064, .061, "SIDETONE", 3)
for i in range(3): s.tik(-.064, .012, .0265, .030, 40 * i, .0006)
s.txt(-.064, .0465, "LOUD", 2.6); s.txt(-.031, .0405, "SOFT", 2.6); s.txt(-.022, .0065, "OFF", 2.6); s.txt(.058, .061, "TEST", 3); s.txt(.058, .050, "DUMMY ANT.", 2.6); s.txt(.058, -.008, "ANTENNA", 2.6)
s.txt(.058, -.0445, "PHONES", 2.5); s.txt(-.065, -.0505, "FUSES  10 AMP.", 2.5); s.wytarcie(80, gr=.0016); s.rysy(40)

# ================================================================ tablica antenowa, klucz, słuchawki, drobiazgi na stole
s = ark("ANT_T", .20, .105, 5000)
for u, t in ((-.062, "FIXED"), (0, "TRAILING"), (.062, "RAX")): s.txt(u, .040, t, 3.6)
s.txt(0, -.0435, "ANTENNA TERMINAL BOARD", 2.4); s.wytarcie(30, (120, 84, 50), .0012)
s = ark("KLUCZ", .040, .016, 7000, TAR, (150, 132, 84, 255)); s.txt(0, .003, "CW-26003A", 3.2, CK); s.txt(0, -.0035, "U.S. NAVY", 2.4, CK)
s = ark("KSIAZKA", .13, .17, 4200, TAR, (62, 70, 52, 255)); s.prost(-.058, -.078, .058, .078, outline=(196, 186, 150, 255)); K2 = (208, 198, 160, 255)
for v, t, m in ((.050, "CALIBRATION", 7), (.036, "BOOK", 7), (.010, "HETERODYNE", 4.4), (.001, "FREQUENCY METER", 4.4), (-.013, "MODEL LM-7", 5), (-.050, "NAVY DEPARTMENT", 3.4), (-.057, "BUREAU OF SHIPS", 3.4)): s.txt(0, v, t, m, K2)


def koralik(Q, co=.0095):
    """sznur porcelanowych koralików wzdłuż łamanej Q"""
    d = 0; n = 0
    for a, b in zip(Q, Q[1:]):
        L = (b - a).length; e = (b - a).normalized()
        while d < L:
            x = e; t = Vector((0, 0, 1)) if abs(e.z) < .9 else Vector((1, 0, 0)); y = t.cross(x).normalized(); z = x.cross(y); M = Matrix((x, y, z)).transposed().to_4x4(); M.translation = a + e * d
            toc(None, "RADIO_porcelana", M, [(-.0044, .0024), (-.0028, .0044), (.0028, .0044), (.0044, .0024)], 8, cap0=True); d += co
        d -= L


def stojak(M, h=.04, r=.013):
    toc(None, "RADIO_porcelana", M, [(0, r), (.003, r), (h * .2, r * .82), (h * .28, r * .95), (h * .36, r * .72), (h * .5, r * .84), (h * .58, r * .62), (h * .75, r * .7), (h * .82, r * .5), (h, r * .48)], 20)
    toc(None, "RADIO_mosiadz", M, [(h, r * .55), (h + .003, r * .55)], 6); toc(None, "RADIO_mosiadz", M, [(h + .003, r * .22), (h + .008, r * .22), (h + .008, r * .5), (h + .013, r * .5), (h + .014, r * .3)], 16, fl=lambda i: 1 if i % 2 else .92)
    return M @ Vector((h + .006, 0, 0))


def reszta():
    # tablica zacisków antenowych na szafie
    F = rama(.800, 3.317, 5.4535); plyta(None, "RADIO_pertinaks", F, pros(.20, .105, .003), -.007, 0, faz=.0008); nadruk(None, "ANT_T", F)
    for u in (-.080, .080): box(None, "RADIO_ciemnystal", F, (-.009, u, -.045), (.003, .018, .125), .0006); box(None, "RADIO_ciemnystal", F, (-.024, u, -.104), (.032, .018, .003), .0006); wkret(F, u, -.035, .003, "RADIO_nikiel"); wkret(F, u, .044, .003, "RADIO_nikiel")
    k = [stojak(F @ T(0, u, .005), .030, .0125) for u in (-.062, 0, .062)]
    G = Matrix(((0, 0, 1, .765), (0, -1, 0, -5.398), (1, 0, 0, 3.2135), (0, 0, 0, 1))); w = stojak(G, .040, .017)
    q = rurka(None, "RADIO_miedz", [w, w + Vector((-.012, .004, .035)), k[0] + Vector((-.020, .004, -.018)), k[0]], .0009, 6); koralik(q)
    # izolatory przepustowe na poszyciu (ściana zmierzona w PBM3D_gra.glb), oś prostopadle do pochylonej burty
    Q = Vector((1, 0, 0)).rotation_difference(Vector((-.84, 0, -.545))).to_matrix().to_4x4()
    sc = [stojak(Matrix.Translation(b) @ Q, .04, .022) for b in (B(1.011, 3.56, 5.36), B(1.050, 3.50, 5.47))]
    for i, (e, m) in enumerate(((sc[0], .10), (sc[1], .08), (B(.70, 3.60, 4.72), .06))):
        a = k[i]; rurka(None, "RADIO_oplot", [a, a + Vector((-.012, 0, .03)), a + Vector((.02, 0, m)), (a + e) / 2 + Vector((0, 0, .06)), e], .0024, 8)
    # klucz (oś dźwigni wzdłuż x, gałka do operatora)
    M = rama(.800, 2.989, 4.830); X = lambda x, y, z: (.800 - x, z - 4.830, y - 2.989)
    G = Matrix(((0, 0, 1, .795), (0, -1, 0, -4.830), (1, 0, 0, 2.989), (0, 0, 0, 1)))
    plyta(None, "RADIO_bakelit", G, pros(.074, .165, .006), 0, .011, faz=.0022); plyta(None, "RADIO_mosiadz", G, pros(.046, .086, .003, 4, 0, .018), .011, .0135, faz=.0008)
    for u in (-.031, .031):
        for v in (-.074, .074): wkret(G, u, v, .0035, "RADIO_mosiadz", .011)
    nadruk(None, "KLUCZ", G, .0113, 0, -.063, TAR)
    PX, PY = .821, 3.021
    for q in (-1, 1): box(None, "RADIO_mosiadz", M, X(PX, 3.013, 4.830 + q * .017), (.014, .006, .030), .0015); toc(None, "RADIO_nikiel", Matrix.Translation(B(PX, PY, 4.830 + q * .029)) @ Matrix.Rotation(-q * math.pi / 2, 4, 'Z').inverted(), [(-.012, .0042), (-.002, .0042), (0, .0052), (.004, .0052)], 16, fl=lambda i: 1 if i % 2 else .93)
    p = "PIV_RADIO_KEY_26003A"; PIV[p] = B(PX, PY, 4.830)
    box(p, "RADIO_nikiel", M, X(.795, 3.021, 4.830), (.150, .0095, .0062), .0012); toc(p, "RADIO_nikiel", Matrix.Translation(B(PX, PY, 4.817)) @ Matrix.Rotation(-math.pi / 2, 4, 'Z'), [(0, .0036), (.026, .0036)], 12, cap0=True)
    G2 = lambda x, y: Matrix(((0, 0, 1, x), (0, -1, 0, -4.830), (1, 0, 0, y), (0, 0, 0, 1)))
    toc(p, "RADIO_nikiel", G2(.728, 3.024), [(0, .004), (.006, .004)], 12); toc(p, "RADIO_bakelit", G2(.728, 3.028), [(0, .012), (.0008, .0205), (.004, .021), (.006, .0195), (.0072, .011), (.009, .0095), (.013, .013), (.017, .0145), (.0195, .0125), (.0205, .006), (.0207, 0)], 32, cap0=True)
    toc(p, "RADIO_nikiel", G2(.768, 3.010), [(0, .0028), (.02, .0028), (.0205, .006), (.0235, .006)], 16); toc(p, "RADIO_nikiel", G2(.858, 3.004), [(0, .0028), (.026, .0028), (.0265, .0062), (.030, .0062)], 16)
    toc(None, "RADIO_mosiadz", G2(.768, 3.0025), [(0, .0055), (.005, .0055), (.007, .003)], 14); toc(None, "RADIO_mosiadz", G2(.858, 3.0), [(0, .0055), (.0035, .0055)], 14)
    t = [G2(.790, 3.003) @ Vector((i * .016 / 56, .0042 * math.sin(i * 2 * math.pi / 8), .0042 * math.cos(i * 2 * math.pi / 8))) for i in range(57)]; rurka(None, "RADIO_nikiel", t, .0007, 6, 1)
    for q in (-1, 1): toc(None, "RADIO_mosiadz", G @ T(.011, q * .022, .068), [(0, .0055), (.004, .0055), (.004, .003), (.007, .003), (.007, .006), (.013, .006), (.0135, .004)], 16)
    rurka(None, "RADIO_kabel", [B(.866, 3.006, 4.812), B(.882, 3.008, 4.81), B(.92, 2.994, 4.83), B(1.02, 2.993, 4.86), B(1.10, 2.993, 4.90), B(1.185, 2.99, 4.93)], .0032, 8)
    # słuchawki
    for zz, a in ((5.045, .1), (5.205, -.1)):
        g = Matrix.Translation(B(.905, 2.990, zz)) @ Matrix.Rotation(-math.pi / 2, 4, 'Y') @ Matrix.Rotation(a * .6, 4, 'Z')
        toc(None, "RADIO_guma", g, [(0, .026), (.004, .035), (.013, .037), (.018, .034)], 28, cap0=True); toc(None, "RADIO_bakelit", g, [(.016, .031), (.024, .031), (.031, .027), (.033, .016), (.0335, 0)], 28); toc(None, "RADIO_nikiel", g, [(.033, .006), (.036, .006), (.037, .004)], 12)
    pk = [B(.905 + .115 * math.sin(math.pi * i / 10), 3.022 - .010 * math.sin(math.pi * i / 10), 5.125 - .080 * math.cos(math.pi * i / 10)) for i in range(11)]
    rurka(None, "RADIO_skora", pk[2:9], .0085, 10, 4); rurka(None, "RADIO_nikiel", [q + Vector((0, 0, .004)) for q in pk], .0021, 8, 4); rurka(None, "RADIO_nikiel", [q - Vector((0, 0, .005)) for q in pk], .0021, 8, 4)
    kab = [B(.885, 3.015, 5.012), B(.86, 2.996, 4.985), B(.835, 2.993, 4.93), B(.790, 2.993, 4.905), B(.70, 2.994, 4.885), B(.628, 3.0, 4.80), B(.605, 3.012, 4.75)]
    rurka(None, "RADIO_kabel", kab + [PHON["LOW"] + Vector((-.012, 0, -.002)), PHON["LOW"]], .0026, 8)
    # księga kalibracji LM-7 i ołówek
    a = Matrix.Translation(B(1.085, 2.989, 5.17)) @ Matrix(((0, 0, 1, 0), (0, -1, 0, 0), (1, 0, 0, 0), (0, 0, 0, 1))) @ Cw(-7)
    box(None, "RADIO_papier", a, (.008, .001, 0), (.012, .126, .165), .0005); box(None, "RADIO_okladka", a, (.0009, 0, 0), (.0018, .132, .172), .0006); box(None, "RADIO_okladka", a, (.0151, 0, 0), (.0018, .132, .172), .0006); box(None, "RADIO_okladka", a, (.008, -.0655, 0), (.016, .0025, .172), .001); nadruk(None, "KSIAZKA", a, .0162, atlas=TAR)
    o = Matrix.Translation(B(.822, 2.9925, 4.965)) @ Matrix.Rotation(rad(-78), 4, 'Z'); toc(None, "RADIO_olowek", o, [(0, .0036), (.135, .0036)], 6, cap0=True); toc(None, "RADIO_papier", o, [(.135, .0034), (.147, .0010)], 6); toc(None, "RADIO_ciemny", o, [(.147, .0010), (.151, 0)], 6)


for o in RAX: zrob_rax(o)
zrob_dz(); zrob_lm(); zrob_rl(); zrob_go9(); szafa(); reszta()
NADR.uloz(); TAR.uloz(); print("atlasy", round(NADR.uzyte, 2), round(TAR.uzyte, 2))
# ułożone prostokąty / tarcze z atlasu
for (par, mat, at, ar, M, sk) in KW:
    u0, v0, u1, v1, w, h = at.uv[ar]
    if isinstance(sk, tuple):
        _, r, n, r0 = sk; uv = lambda y, z: (u0 + (u1 - u0) * (.5 + y / w), v0 + (v1 - v0) * (.5 + z / h)); P = [(r * math.sin(2 * math.pi * i / n), r * math.cos(2 * math.pi * i / n)) for i in range(n)]
        dodaj(par, mat, [M @ Vector((0, *p)) for p in P], [list(reversed(range(n)))], [[uv(*p) for p in reversed(P)]])
    else:
        P = [(-w / 2, -h / 2), (w / 2, -h / 2), (w / 2, h / 2), (-w / 2, h / 2)]; dodaj(par, mat, [M @ Vector((0, *p)) for p in P], [[0, 1, 2, 3]], [[(u0, v0), (u1, v0), (u1, v1), (u0, v1)]])
NADR.im.save(f"{OUT}/RADIO_NAPISY.png"); TAR.im.convert("RGB").save(f"{OUT}/RADIO_TARCZE.png")

# ================================================================ tekstury lakieru „wrinkle" (kafelki)
rng = np.random.default_rng(7); N = 512


def pasmo(l0, l1):
    f = np.fft.fft2(rng.standard_normal((N, N))); q = np.hypot(*np.meshgrid(np.fft.fftfreq(N) * N, np.fft.fftfreq(N) * N)); f *= np.exp(-((np.log(np.maximum(q, .5)) - math.log(math.sqrt(l0 * l1))) / (math.log(l1 / l0) / 2 + .1)) ** 2); h = np.fft.ifft2(f).real; return h / h.std()


h = np.tanh(pasmo(38, 70) * 1.3) + .25 * pasmo(90, 160); gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 2.0; gy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 2.0
nn = np.stack([-gx, gy, np.ones_like(gx) * 1.0], -1); nn /= np.linalg.norm(nn, axis=-1, keepdims=True); Image.fromarray(((nn * .5 + .5) * 255).astype(np.uint8)).save(f"{OUT}/RADIO_KREDA_N.png")
hh = (h - h.min()) / (h.max() - h.min()); pl = pasmo(2, 6); orm = np.zeros((N, N, 3)); orm[..., 0] = 255; orm[..., 1] = np.clip(.62 - .22 * hh + .05 * pl, .25, .95) * 255; Image.fromarray(orm.astype(np.uint8)).save(f"{OUT}/RADIO_KREDA_ORM.png")
sz = np.clip(1 + .010 * pl + .012 * pasmo(10, 40), .8, 1.15)[..., None] * np.array([132, 133, 127]); Image.fromarray(np.clip(sz, 0, 255).astype(np.uint8)).save(f"{OUT}/RADIO_SZARY.png")
op = np.zeros((128, 128)); yy, xx = np.mgrid[0:128, 0:128]; op = np.maximum(np.cos((xx + yy) * 2 * math.pi / 16) * (np.sin((xx - yy) * 2 * math.pi / 32) > 0), np.cos((xx - yy) * 2 * math.pi / 16) * (np.sin((xx + yy) * 2 * math.pi / 32) > 0)); op = np.clip(op, 0, 1)
gx = (np.roll(op, -1, 1) - np.roll(op, 1, 1)) * 1.2; gy = (np.roll(op, -1, 0) - np.roll(op, 1, 0)) * 1.2; nn = np.stack([-gx, gy, np.ones_like(gx)], -1); nn /= np.linalg.norm(nn, axis=-1, keepdims=True); Image.fromarray(((nn * .5 + .5) * 255).astype(np.uint8)).save(f"{OUT}/RADIO_OPLOT_N.png")
Image.fromarray((np.clip(.62 + .38 * op, 0, 1)[..., None] * np.array([82, 78, 68])).astype(np.uint8)).save(f"{OUT}/RADIO_OPLOT.png")

# ================================================================ scena: z pliku starego zostają fotel, stół, stelaże, bęben, lampa
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=OLD); sc = bpy.context.scene
root = bpy.data.objects["STATION_RADIO"]; ZOST = {"V08_green", "V09_green", "V08_steel", "V10_table_edge", "RADIO_top", "RADIO_paint", "V07_WIRE", "V08_black", "RADIO_lens"}
for o in list(bpy.data.objects):
    if o.type != "MESH":
        if o.name.startswith("PIV_") and not o.name.startswith(("PIV_RADIO_CHAIR", "PIV_RADIO_TRAILING")): pass
        continue
    if "CHAIR" in o.name or "TRAILING_REEL" in o.name: continue
    if "STATIC" not in o.name: bpy.data.objects.remove(o); continue
    if o.data.materials[0].name in ZOST: continue
    bm = bmesh.new(); bm.from_mesh(o.data); gr = {}; mw = o.matrix_world.copy(); vis = set()
    kl = {}
    for v in bm.verts: kl.setdefault(tuple(round(c, 4) for c in v.co), []).append(v)
    usun = []
    for v0 in bm.verts:
        if v0 in vis: continue
        st = [v0]; vis.add(v0); g = []
        while st:
            v = st.pop(); g.append(v)
            for w in [e.other_vert(v) for e in v.link_edges] + kl[tuple(round(c, 4) for c in v.co)]:
                if w not in vis: vis.add(w); st.append(w)
        q = [mw @ v.co for v in g]; cx, cy, cz = [(min(a) + max(a)) / 2 for a in ([p.x for p in q], [p.z for p in q], [-p.y for p in q])]
        if not ((cy < 2.96 and cz < 5.30) or (cy > 3.4 and cz > 5.69) or (cz < 4.545 and 3.42 < cy < 3.63 and cx > .53)): usun += g
    bmesh.ops.delete(bm, geom=usun, context="VERTS"); bm.to_mesh(o.data); n = len(bm.verts); bm.free()
    if n == 0: bpy.data.objects.remove(o)
for n in list(bpy.data.objects):
    if n.type == "EMPTY" and n.name.startswith("PIV_") and not n.name.startswith(("PIV_RADIO_CHAIR", "PIV_RADIO_TRAILING")):
        if n.name not in PIV: print("BRAK W NOWYM:", n.name)
        bpy.data.objects.remove(n)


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


MT = {"RADIO_kreda": dict(col=(30, 30, 31), nor="RADIO_KREDA_N", orm="RADIO_KREDA_ORM"), "RADIO_satyna": dict(col=(26, 26, 27), nor="RADIO_KREDA_N", ns=.22, rough=.42), "RADIO_szary": dict(tex="RADIO_SZARY", nor="RADIO_KREDA_N", ns=.13, rough=.48),
      "RADIO_bakelit": dict(col=(17, 15, 14), rough=.26), "RADIO_ciemny": dict(col=(10, 10, 10), rough=.8), "RADIO_guma": dict(col=(24, 24, 23), rough=.92), "RADIO_biel": dict(col=(232, 228, 212), rough=.5), "RADIO_white": dict(col=(24, 22, 20), rough=.5),
      "RADIO_wlos": dict(col=(240, 236, 220), rough=.5), "RADIO_nikiel": dict(col=(196, 194, 188), rough=.24, met=1), "RADIO_stal": dict(col=(150, 150, 146), rough=.4, met=1), "RADIO_ciemnystal": dict(col=(62, 62, 62), rough=.42, met=.9), "RADIO_goly": dict(col=(178, 176, 170), rough=.4, met=1),
      "RADIO_alu": dict(col=(176, 178, 178), rough=.42, met=1), "RADIO_kadm": dict(col=(172, 168, 146), rough=.4, met=1), "RADIO_mosiadz": dict(col=(186, 154, 92), rough=.34, met=1), "RADIO_miedz": dict(col=(170, 104, 70), rough=.4, met=1), "RADIO_porcelana": dict(col=(226, 218, 200), rough=.16),
      "RADIO_pertinaks": dict(col=(74, 44, 26), rough=.38), "RADIO_oplot": dict(tex="RADIO_OPLOT", nor="RADIO_OPLOT_N", rough=.62), "RADIO_kabel": dict(col=(28, 26, 24), rough=.7), "RADIO_skora": dict(col=(74, 48, 30), rough=.6), "RADIO_papier": dict(col=(216, 206, 176), rough=.9), "RADIO_okladka": dict(col=(62, 70, 52), rough=.8), "RADIO_olowek": dict(col=(188, 142, 40), rough=.45),
      "RADIO_czerwien": dict(col=(170, 22, 14), rough=.12), "RADIO_zielen_l": dict(col=(24, 110, 50), rough=.12), "RADIO_szklo": dict(col=(210, 220, 220), rough=.04, alpha=.07), "RADIO_NAPISY": dict(tex="RADIO_NAPISY", alfa=True, rough=.5),
      "RADIO_TARCZE": dict(tex="RADIO_TARCZE", rough=.5), "RADIO_TARCZE_MIERNIK": dict(tex="RADIO_TARCZE", rough=.55), "RADIO_DIAL": dict(tex="RADIO_TARCZE", rough=.5)}
KAF = {"RADIO_szary": .045, "RADIO_satyna": .035, "RADIO_oplot": .0085}
MAT = {k: material(k, **v) for k, v in MT.items()}
for n, p in PIV.items(): e = bpy.data.objects.new(n, None); sc.collection.objects.link(e); e.parent = root; e.location = p; e.empty_display_size = .01
tri = 0
for (par, mat), (V, F, U) in BUF.items():
    n = f"STATION_RADIO_{par[4:]}_{mat}" if par else f"STATION_RADIO_STATIC_{mat}"
    if mat == "RADIO_TARCZE_MIERNIK": n = "STATION_RADIO_GO9_METER_TARCZE_RADIO_white"
    if mat == "RADIO_DIAL": n = f"STATION_RADIO_STATIC_RADIO_DIAL_{par[4:]}"
    o3 = PIV[par] if par else Vector((0, 0, 0)); me = bpy.data.meshes.new(n); me.from_pydata([v - o3 for v in V], [], F); me.materials.append(MAT[mat]); uv = me.uv_layers.new(name="UVMap"); k = KAF.get(mat, .05)
    for p, u in zip(me.polygons, U):
        p.use_smooth = True
        if u:
            for li, q in zip(p.loop_indices, u): uv.data[li].uv = q
        else:
            a = max(range(3), key=lambda i: abs(p.normal[i])); b, c = [(1, 2), (0, 2), (0, 1)][a]
            for li in p.loop_indices: q = V[me.loops[li].vertex_index]; uv.data[li].uv = (q[b] / k, q[c] / k)
    me.set_sharp_from_angle(angle=rad(38)); o = bpy.data.objects.new(n, me); sc.collection.objects.link(o); o.parent = bpy.data.objects[par] if par else root; tri += sum(len(p.vertices) - 2 for p in me.polygons)
print("nowe trójkąty", tri)
bpy.ops.export_scene.gltf(filepath=f"{OUT}/STATION_RADIO.glb", export_format="GLB", export_yup=True, export_apply=False, export_tangents=False, export_image_format="AUTO", export_extras=True)
bpy.ops.wm.save_as_mainfile(filepath=f"{OUT}/STATION_RADIO_v2.blend", compress=True)
json.dump({"trojkaty_nowe": tri, "pivoty": {n: [round(p.x, 4), round(p.z, 4), round(-p.y, 4)] for n, p in sorted(PIV.items())}}, open(f"{OUT}/STATION_RADIO_raport.json", "w"), indent=1, ensure_ascii=False)
