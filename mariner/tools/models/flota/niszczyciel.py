# Niszczyciel typu Fletcher (114,8 × 12,1 m) na kotwicy, prosty model do oglądania z paruset metrów. Układ gry: dziób w początku, rufa w +z, y = 0 na wodnicy.
# Dwa malowania: M22 (granat do pokładu, wyżej jasnoszary) i M21 (cały granatowy). python3 niszczyciel.py (bpy 5.3) → game/assets/flota/NISZCZYCIEL.glb
import bpy, os, sys, math
T = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, os.path.join(T, "../baza"))
import siatka
from siatka import Siatka
K = os.path.normpath(os.path.join(T, "../../../game/assets")); siatka.TEX = K + "/baza"
bpy.ops.wm.read_factory_settings(use_empty=True)
L = 114.8
GRANAT, SZARY, POKLAD, CZARNY, DNO = (.070, .095, .150), (.42, .47, .52), (.080, .100, .130), (.014, .014, .015), (.12, .03, .022)


def interp(tab, t):
    for (a, x), (b, y) in zip(tab, tab[1:]):
        if t <= b: return x + (y - x) * (t - a) / (b - a)
    return tab[-1][1]


SZER = [(0, .06), (.03, 1.25), (.06, 2.15), (.1, 3.1), (.15, 4.05), (.2, 4.8), (.3, 5.7), (.4, 6.03), (.62, 6.05), (.8, 5.5), (.9, 4.75), (1, 3.7)]
WODA = [(0, .04), (.03, .45), (.06, .95), (.1, 1.65), (.15, 2.55), (.2, 3.35), (.3, 4.85), (.4, 5.75), (.62, 5.9), (.8, 4.9), (.9, 3.7), (1, 2.3)]
POKL = [(0, 7.3), (.1, 6.3), (.2, 5.4), (.3, 4.75), (.45, 4.2), (.6, 3.85), (.8, 3.5), (1, 3.4)]
def yp(z): return interp(POKL, z / L)


def okret(nazwa, dol, gora):
    s = Siatka(nazwa); N = 46
    st = [i / N for i in range(N + 1)]
    def p(t, y, strona):   # punkt poszycia: rozchylenie burt od wodnicy do pokładu, wychylona dziobnica
        yd = interp(POKL, t)
        if y >= 0: k = (y / yd) ** 1.3; h = interp(WODA, t) * (1 - k) + interp(SZER, t) * k
        else: h = interp(WODA, t) * (1 + y * .10)
        return (strona * h, y, t * L + (5.2 * (1 - y / yd) * (1 - t) ** 9 if t < .6 else -1.2 * (1 - y / yd) * max(0, (t - .97) / .03)))
    for a, b in zip(st, st[1:]):
        for zn in (1, -1):
            for lo, hi, kol in ((-3, -.45, DNO), (-.45, .45, CZARNY), (.45, .55, dol), (.55, .82, dol), (.82, 1, dol)):
                ya = [q if q < .46 else q * interp(POKL, a) for q in (lo, hi)]; yb = [q if q < .46 else q * interp(POKL, b) for q in (lo, hi)]
                q = [p(a, ya[0], zn), p(b, yb[0], zn), p(b, yb[1], zn), p(a, ya[1], zn)]
                s.sciana(q if zn < 0 else q[::-1], "farba", kol, krok=9, gladka=True)
        ya, yb = interp(POKL, a), interp(POKL, b)
        s.sciana([p(a, ya, -1), p(b, yb, -1), p(b, yb, 1), p(a, ya, 1)], "farba", POKLAD, krok=9)
    y0 = interp(POKL, 1); s.sciana([p(1, -3, -1), p(1, -3, 1), p(1, y0, 1), p(1, y0, -1)], "farba", dol, krok=9)

    def blok(z0, z1, w, y, h, kol=gora, klin=0.):   # nadbudówka: ściany + ciemny dach; klin = o ile przód węższy
        a, b = w / 2 - klin, w / 2
        P = [(-a, z0), (a, z0), (b, z0 + klin * 1.4), (b, z1), (-b, z1), (-b, z0 + klin * 1.4)]
        for (xa, za), (xb, zb) in zip(P, P[1:] + P[:1]):
            if abs(xa - xb) + abs(za - zb) < 1e-6: continue
            s.sciana([(xb, y, zb), (xa, y, za), (xa, y + h, za), (xb, y + h, zb)], "farba", kol, krok=6)
        d = y + h; s.sciana([(-b, d, z0 + klin * 1.4), (-b, d, z1), (b, d, z1), (b, d, z0 + klin * 1.4)], "farba", POKLAD, krok=6)
        if klin: s.sciana([(-a, d, z0), (-b, d, z0 + klin * 1.4), (b, d, z0 + klin * 1.4), (a, d, z0)], "farba", POKLAD, krok=6)

    def okna(z0, z1, w, y, n):   # rząd okien mostka z przodu
        for i in range(n): s.klocek(((i - (n - 1) / 2) * w / n, y, z0), (w / n * .62, .55, .08), "farba", (.01, .012, .015))
        for zn in (-1, 1):
            for i in range(3): s.klocek((zn * (w / 2 + .75), y, z0 + 2 + i * 1.0), (.08, .55, .6), "farba", (.01, .012, .015))

    def dzialo(z, y, przod=True):   # 5"/38 Mk 30: osłona ze ściętym przodem i lufa
        k = s.w((0, y, z), 0 if przod else 180)
        k.walec((0, 0, 0), (0, .35, 0), 2.0, 2.0, 16, "farba", gora)
        dach, pl = 3.0, .35
        A = [(-1.75, -1.7), (1.75, -1.7), (1.95, 2.3), (-1.95, 2.3)]; G = [(-1.35, -.9), (1.35, -.9), (1.6, 2.1), (-1.6, 2.1)]
        for i in range(4):
            a, b, c, d = A[i], A[(i + 1) % 4], G[(i + 1) % 4], G[i]
            k.sciana([(b[0], pl, b[1]), (a[0], pl, a[1]), (d[0], dach, d[1]), (c[0], dach, c[1])], "farba", gora, krok=4)
        k.sciana([(G[0][0], dach, G[0][1]), (G[3][0], dach, G[3][1]), (G[2][0], dach, G[2][1]), (G[1][0], dach, G[1][1])], "farba", POKLAD, krok=4)
        k.walec((0, 1.75, -1.1), (0, 2.0, -5.6), .17, .10, 10, "farba", gora)

    def boforsy(z, y, x=0, przod=True):
        k = s.w((x, y, z), 0 if przod else 180); k.walec((0, 0, 0), (0, 1.0, 0), 1.9, 1.9, 14, "farba", gora, dna=False); k.walec((0, 1.0, 0), (0, 0, 0), 1.8, 1.8, 14, "farba", POKLAD, dna=False)
        k.klocek((0, .9, .1), (1.3, 1.1, 1.2), "farba", GRANAT)
        for dx in (-.14, .14): k.walec((dx, 1.3, -.4), (dx, 1.75, -2.6), .07, .05, 6, "farba", GRANAT)

    def oerlikon(x, z, y, kat):
        k = s.w((x, y, z), kat); k.walec((0, 0, 0), (0, 1.1, 0), .22, .12, 8, "farba", GRANAT); k.belka((0, 1.2, .3), (0, 1.7, -1.4), .08, .1, "farba", GRANAT); k.klocek((0, 1.35, -.2), (1.1, .9, .05), "farba", gora)

    def komin(z, y, h):
        k = s.w((0, y, z)); A = lambda yy, r: [(math.cos(a) * r * .62, yy, math.sin(a) * r + yy * .11) for a in [2 * math.pi * i / 18 for i in range(18)]]
        for y0, y1, r0, r1, kol in ((0, h - .9, 2.05, 1.85, gora), (h - .9, h, 1.93, 1.9, CZARNY)):
            a, b = A(y0, r0), A(y1, r1)
            for i in range(18): j = (i + 1) % 18; k.sciana([a[j], a[i], b[i], b[j]], "farba", kol, krok=9, gladka=True)
        t = A(h - .25, 1.7); c = (0, h - .25, (h - .25) * .11)
        for i in range(18): j = (i + 1) % 18; k.sciana([t[j], t[i], c, c], "farba", (.004, .004, .004), krok=9)
        k.walec((0, h * .55, -1.95), (0, h + .7, -1.55), .16, .13, 8, "farba", gora)

    def torpedy(z, y):   # pięć rur 21"
        k = s.w((0, y, z)); k.walec((0, 0, 0), (0, .6, 0), 1.3, 1.2, 14, "farba", gora)
        for i in range(5): k.walec(((i - 2) * .66, 1.0, -4.3), ((i - 2) * .66, 1.0, 3.6), .31, .31, 10, "farba", gora)
        k.klocek((0, 1.6, .8), (2.0, 1.0, 1.5), "farba", gora)

    # nadbudówka pierwszego poziomu przez śródokręcie
    y1 = yp(24); g1 = y1 + 2.45
    blok(22, 47, 6.6, yp(47) - .3, g1 - yp(47) + .3, klin=1.4); g2 = yp(60) + 2.3
    blok(47, 72, 4.6, yp(72) - .3, g2 - yp(72) + .3); blok(74, 95, 5.4, yp(95) - .3, g2 - yp(95) + .3)
    # mostek: dwa poziomy, sterówka z oknami, pokład nawigacyjny, dalocelownik Mk 37 z radarem
    blok(30.5, 43.5, 6.2, g1, 2.4, klin=1.0); blok(31, 40, 5.6, g1 + 2.4, 2.4, klin=1.3); okna(30.96, 0, 3.0, g1 + 4.0, 5)
    s.klocek((0, g1 + 2.45, 35), (9.4, .14, 4.2), "farba", POKLAD)
    for zn in (-1, 1): s.klocek((zn * 4.65, g1 + 3.0, 35), (.08, 1.1, 4.2), "farba", gora); s.klocek((zn * 3.9, g1 + 3.0, 32.9), (1.6, 1.1, .08), "farba", gora)
    gm = g1 + 4.8
    for zn in (-1, 1): s.klocek((zn * 2.75, gm + .5, 36), (.08, 1.0, 7.6), "farba", gora)
    s.walec((0, gm, 38), (0, gm + 1.7, 38), 1.5, 1.4, 14, "farba", gora); s.klocek((0, gm + 2.8, 38), (3.2, 2.2, 3.4), "farba", gora); s.belka((-2.3, gm + 3.0, 37.6), (2.3, gm + 3.0, 37.6), .45, .45, "farba", gora)
    for a in (-.45, .45): s.klocek((0, gm + 4.7 + a * 1.4, 37.7 + abs(a) * .3), (2.1, 1.1, .12), "farba", GRANAT)
    s.walec((0, gm + 3.8, 38.3), (0, gm + 4.6, 38), .2, .2, 8, "farba", GRANAT)
    # maszt z reją, radar SC (krata) i SG (mały), masztówka na rufie
    zm, top = 45.2, 28.5
    s.walec((0, g1, zm), (0, top, zm + .9), .24, .12, 10, "farba", gora)
    for zn in (-1, 1): s.walec((zn * 2.0, g1, zm + 1.7), (0, 17, zm + .5), .10, .08, 6, "farba", gora)
    s.belka((-4.0, 21, zm + .55), (4.0, 21, zm + .55), .14, .14, "farba", gora); s.klocek((0, 24.2, zm + .5), (1.3, .1, 1.3), "farba", gora); s.klocek((0, 24.8, zm + .1), (1.2, .55, .3), "farba", GRANAT)
    for i in range(4): s.belka((-2.1, top + .1 + i * .42, zm + .5), (2.1, top + .1 + i * .42, zm + .5), .06, .06, "farba", GRANAT)
    for i in range(6): s.belka((-2.1 + i * .84, top, zm + .5), (-2.1 + i * .84, top + 1.5, zm + .5), .06, .06, "farba", GRANAT)
    s.walec((0, g2, 73.2), (0, g2 + 9, 73.6), .13, .07, 8, "farba", gora)
    # kominy, wyrzutnie, artyleria
    komin(50.5, g2, 9.2); komin(64.0, g2, 8.6); torpedy(57.6, g2); torpedy(70.2, g2)
    dzialo(16.2, yp(16)); dzialo(25.4, g1); dzialo(79.5, g2, False); dzialo(91.0, g2, False); dzialo(99.5, yp(99.5), False)
    s.walec((0, g2, 85.3), (0, g2 + 1.6, 85.3), 1.7, 1.9, 14, "farba", gora); boforsy(85.3, g2 + 1.6, 0, False)
    for zn in (-1, 1):
        boforsy(47.2, g1 - .2, zn * 3.4); boforsy(60.8, g2, zn * 3.1)
        for z, y in ((29.2, g1), (66.5, yp(66)), (69.2, yp(69)), (72, yp(72))): oerlikon(zn * (2.7 if z < 30 else 5.0), z, y, -zn * 80)
        # szalupy na żurawikach, tratwy, zrzutnie bomb głębinowych, kotwice, osłony śrub
        k = s.w((zn * 4.7, yp(53) + 1.5, 53)); n = 8
        for i in range(n):
            a, b = i / n, (i + 1) / n; r = lambda t: 1.05 * math.sin(math.pi * min(1, .08 + t * .92)) ** .6; Z = lambda t: (t - .5) * 7.4
            for q in (1, -1):
                w4 = [(q * .15, 0, Z(a)), (q * .15, 0, Z(b)), (q * r(b), 1.0, Z(b)), (q * r(a), 1.0, Z(a))]; k.sciana(w4 if q < 0 else w4[::-1], "farba", gora, krok=9, gladka=True)
            k.sciana([(-r(a), .95, Z(a)), (-r(b), .95, Z(b)), (r(b), .95, Z(b)), (r(a), .95, Z(a))], "farba", (.20, .19, .16), krok=9)
        for dz in (-2.6, 2.6): s.belka((zn * 3.6, yp(53), 53 + dz), (zn * 3.9, yp(53) + 3.6, 53 + dz), .16, .16, "farba", gora); s.belka((zn * 3.9, yp(53) + 3.6, 53 + dz), (zn * 4.9, yp(53) + 3.7, 53 + dz), .14, .14, "farba", gora)
        for z in (33.5, 77, 89): s.klocek((zn * (3.35 if z < 40 else 2.85), g1 - .9 if z < 40 else g2 - 1.0, z), (.35, 1.2, 2.6), "farba", (.30, .29, .25))
        for z in (82, 86, 90): s.walec((zn * 4.6, yp(z), z), (zn * 4.9, yp(z) + 1.1, z), .3, .3, 8, "farba", GRANAT)
        s.belka((zn * 1.9, yp(108) + .8, 104.5), (zn * 1.9, yp(112) + .6, 114.3), .9, .8, "farba", GRANAT)
        s.klocek((zn * 1.62, yp(5) - 1.6, 7.4), (.35, 1.5, .9), "farba", CZARNY)
        s.belka((zn * 4.6, yp(105) - 1.7, 103.5), (zn * 5.3, yp(108) - 1.7, 108.5), .14, .14, "farba", dol); s.belka((zn * 5.3, yp(108) - 1.7, 108.5), (zn * 3.9, yp(112) - 1.7, 112.5), .14, .14, "farba", dol)
        # reling: słupki co 2,4 m i dwie linki
        z = 3.0
        while z < 112:
            a, b = z, min(z + 2.4, 113.5); xa, xb = [zn * (interp(SZER, q / L) - .12) for q in (a, b)]
            s.belka((xa, yp(a), a), (xa, yp(a) + 1.05, a), .05, .05, "farba", gora)
            for h in (.55, 1.05): s.belka((xa, yp(a) + h, a), (xb, yp(b) + h, b), .035, .035, "farba", gora, krok=9)
            z += 2.4
    s.walec((0, yp(9), 9), (0, yp(9) + .8, 9), .5, .4, 12, "farba", GRANAT); s.klocek((0, yp(11.6) + .5, 11.6), (1.8, 1.0, 1.4), "farba", gora)
    s.walec((0, yp(1.5), 1.6), (0, yp(1) + 3.2, 1.4), .05, .04, 6, "farba", gora); s.walec((0, yp(114), 113.6), (0, yp(114) + 4.2, 114.2), .05, .04, 6, "farba", gora)
    s.belka((.3, 5.6, 1.6), (.8, -2.5, -9), .11, .11, "farba", CZARNY)   # łańcuch kotwiczny
    return s.obiekt()


ob = [okret("DD_M22", GRANAT, SZARY), okret("DD_M21", GRANAT, (.085, .115, .175))]
for o in ob: siatka.swiatlo_nieba([o], [(-400, -400, 0), (400, -400, 0), (400, 400, 0), (-400, 400, 0)], 24)
b = Siatka("BOJA"); b.walec((0, -.5, 0), (0, .55, 0), .85, .85, 16, "farba", (.55, .33, .03)); b.walec((0, .55, 0), (0, 1.0, 0), .12, .1, 8, "farba", CZARNY); ob.append(b.obiekt())
bpy.ops.export_scene.gltf(filepath=K + "/flota/NISZCZYCIEL.glb", export_format="GLB", export_image_format="NONE", export_vertex_color="NAME", export_vertex_color_name="Col", export_all_vertex_colors=False, export_animations=False)
print([(o.name, len(o.data.polygons)) for o in ob], os.path.getsize(K + "/flota/NISZCZYCIEL.glb") / 1e6, "MB")
