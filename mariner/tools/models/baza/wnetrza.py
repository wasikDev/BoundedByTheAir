# Wnętrza budynków bazy: cztery Quonsety (barak załogi, mesa, barak meteo, spadochroniarnia) i pokój biura kapitana portu.
# Wywołuje baza.py. Każde wnętrze to osobny węzeł WN_*; ekrany (LAGUNA, PORT, ZALOGA, DZIENNIK, WYNIKI, METEO, WIATRY, RATUNEK) rysuje gra.
# Zderzenia, miejsca do siadania, lampy i obrysy pomieszczeń idą prosto do Sim/BazaWnetrza.cs (plik generowany).
# Zgadnięte: rozmieszczenie, wyposażenie, barwy; wzory: koje, skrzynki i moskitiery z kwater na Pacyfiku, kuchnia polowa M-1937.
import math
from mathutils import Matrix
from siatka import Siatka, odc, los
from czesci import *

G = 2.5
WOJ, RDZA, GOLE, KOC, MATER, ALU = (.19, .21, .12), (.34, .20, .12), (.62, .50, .34), (.24, .26, .20), (.60, .57, .47), (.60, .61, .60)
CZERW, PAPIER, SKORA, PIASEK = (.42, .08, .05), (.80, .76, .64), (.30, .19, .11), (.62, .57, .45)
klocki, miejsca, lampy, pokoje, ludzie = [], [], [], [], []
D2 = lambda x0, y0, x1, y1: druk(x0, y0, x1, y1)


# ---------------- spis dla gry ----------------
def _sw(s, x, y, z): q = s.M @ __import__("mathutils").Vector((x, y, z)); return q.x, q.y, q.z
def kol(s, x0, x1, z0, z1, h=9):
    (a, y, b), (c, _, e) = _sw(s, x0, 0, z0), _sw(s, x1, 0, z1); klocki.append((min(a, c), max(a, c), min(b, e), max(b, e), y + h))
def siad(s, x, z, fx, fz, h=.46, kto=None, rola="lotnik"):
    """Miejsce do siedzenia: biodra nad (x, z), twarzą w (fx, fz), siedzisko h nad podłogą; kto = siedzi tam już człowiek z bazy."""
    a, y, b = _sw(s, x, 0, z); c, _, e = _sw(s, x + fx, 0, z + fz); yaw = math.atan2(-(c - a), -(e - b)); miejsca.append((a, y, b, yaw, h, kto is not None))
    if kto: ludzie.append((kto, rola, a, y, b, yaw, True, h))
def stoi(s, x, z, fx, fz, kto, rola):
    a, y, b = _sw(s, x, 0, z); c, _, e = _sw(s, x + fx, 0, z + fz); ludzie.append((kto, rola, a, y, b, math.atan2(-(c - a), -(e - b)), False, 0)); kol(s, x - .2, x + .2, z - .2, z + .2, 1.8)


# ---------------- drobne wykończenie ----------------
def jasn(k, j): return tuple(min(1, c * j) for c in k)
def fk(s, c, r, mat, k, f=.007, rant=None, R=None, krok=.7):
    """Klocek ze ściętymi krawędziami; ścięcie jaśniejsze, jakby wytarte (łapie światło, więc bryła nie wygląda na pudełko)."""
    c = siatka_V(c); h = [q / 2 for q in r]; f = min(f, min(h) * .6); rant = rant or jasn(k, 1.35)
    def W(p): p = siatka_V(p); return (R @ p if R else p) + c
    for os in range(3):
        i, j = [(1, 2), (2, 0), (0, 1)][os]
        for zn in (-1, 1):
            a, b, od = (j, i, -1) if r[i] > r[j] else (i, j, 1); q = []
            for sa, sb in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                p = [0, 0, 0]; p[os] = zn * h[os]; p[a] = sa * (h[a] - f); p[b] = sb * (h[b] - f); q.append(W(p))
            s.sciana(q if zn * od > 0 else [q[1], q[0], q[3], q[2]], mat, k, krok)
        for zi in (-1, 1):
            for zj in (-1, 1):      # krawędzie wzdłuż os
                p = []
                for e, wi, wj in ((-1, 0, f), (1, 0, f), (1, f, 0), (-1, f, 0)):
                    v = [0, 0, 0]; v[os] = e * (h[os] - f); v[i] = zi * (h[i] - wi); v[j] = zj * (h[j] - wj); p.append(W(v))
                s.sciana(p if zi * zj > 0 else [p[1], p[0], p[3], p[2]], mat, rant, 2)
def siatka_V(p): from mathutils import Vector; return Vector(p)
def sruby(s, pkt, os, r=.006, k=STAL):
    """Łby śrub i nitów w punktach pkt, wystające wzdłuż os."""
    o = siatka_V(os)
    for p in pkt: p = siatka_V(p); s.walec(p, p + o * .004, r, r * .7, 6, "metal", k)
def rura(s, pkt, r, k, mat="metal", n=7):
    for a, b in zip(pkt, pkt[1:]): s.walec(a, b, r, r, n, mat, k, True, krok=2)
def papier(s, c, w, h, ob, kat=0, mat="druk2"):
    """Kartka leżąca na blacie, górą w −Z."""
    k = s.w(c, kat); k.sciana([(-w / 2, 0, h / 2), (w / 2, 0, h / 2), (w / 2, 0, -h / 2), (-w / 2, 0, -h / 2)], mat, (1, 1, 1), uv=D2(*ob), krok=9)
def na_murze(s, c, w, h, ob, kier, mat="druk2", rama=None):
    """Kartka albo obraz na ścianie, przodem w kier ('+x', '-x', '+z', '-z')."""
    x, y, z = c; a = {"-x": ((0, -1), (0, 1)), "+x": ((0, 1), (0, -1)), "-z": ((1, 0), (-1, 0)), "+z": ((-1, 0), (1, 0))}[kier]; n = {"-x": (-1, 0), "+x": (1, 0), "-z": (0, -1), "+z": (0, 1)}[kier]
    P = lambda e, yy, o=0: (x + e[0] * w / 2 + n[0] * o, yy, z + e[1] * w / 2 + n[1] * o)
    if rama:
        g = .022; o = -.004
        for yy in (y - h / 2 - g / 2, y + h / 2 + g / 2): s.belka(P(a[0], yy, o), P(a[1], yy, o), g, g, "drewno", odc(rama))
        for e in a: s.belka(P(e, y - h / 2 - g, o), P(e, y + h / 2 + g, o), g, g, "drewno", odc(rama))
    s.sciana([P(a[0], y - h / 2), P(a[1], y - h / 2), P(a[1], y + h / 2), P(a[0], y + h / 2)], mat, (1, 1, 1), uv=D2(*ob) if ob else [(0, 0), (1, 0), (1, 1), (0, 1)], krok=9)
    if not rama and ob: sruby(s, [P(e, y + h / 2 - .015, .001) for e in ((a[0][0] * .9, a[0][1] * .9), (a[1][0] * .9, a[1][1] * .9))], (n[0], 0, n[1]), .005, RDZA)
def ekran(nazwa, baza, c, w, h, kier): e = Siatka(nazwa); e.M = baza.M; na_murze(e, c, w, h, None, kier, nazwa); return e
def tablica(s, c, w, h, kier, k=BRAZ, polka=False):
    """Deski i rama pod ekran, z narożnikami i śrubami."""
    x, y, z = c; wz = kier[1] == "x"; zn = 1 if kier[0] == "+" else -1; n = (zn, 0, 0) if wz else (0, 0, zn); P = lambda u, yy, o: (x + n[0] * o + (0 if wz else u), yy, z + n[2] * o + (u if wz else 0)); r = lambda a, b, g: (g, b, a) if wz else (a, b, g)
    for i in range(6): s.klocek(P(-w / 2 + w * (i + .5) / 6, y, -.022), r(w / 6 - .003, h, .02), "drewno", odc(JASNE, .08))
    for u in (-1, 1): fk(s, P(u * (w / 2 + .025), y, -.005), r(.05, h + .1, .045), "drewno", odc(k), .008)
    for v in (-1, 1): fk(s, P(0, y + v * (h / 2 + .025), -.005), r(w, .05, .045), "drewno", odc(k), .008)
    sruby(s, [P(u * (w / 2 + .025), y + v * (h / 2 + .025), .018) for u in (-1, 1) for v in (-1, 1)], n, .008)
    if polka: fk(s, P(0, y - h / 2 - .06, .035), r(w * .8, .02, .08), "drewno", odc(k))


# ---------------- meble i sprzęt ----------------
def stolik(s, x, z, L, B, h, k, deski=None, kolizja=True):
    """Stół z desek wzdłuż Z: ścięte krawędzie, oskrzynia, zastrzały i śruby."""
    n = deski or max(2, round(B / .15))
    for i in range(n): fk(s, (x - B / 2 + B * (i + .5) / n, h - .018, z), (B / n - .004, .036, L), "drewno", odc(k), .006)
    for a in (-1, 1):
        fk(s, (x + a * (B / 2 - .07), h - .085, z), (.026, .09, L - .16), "drewno", odc(k, .08))
        for b in (-1, 1):
            fk(s, (x + a * (B / 2 - .06), h / 2 - .02, z + b * (L / 2 - .11)), (.065, h - .04, .065), "drewno", odc(k, .08), .01); s.belka((x + a * (B / 2 - .06), h * .42, z + b * (L / 2 - .12)), (x + a * (B / 2 - .06), h - .06, z + b * (L / 2 - .42)), .03, .045, "drewno", odc(k))
        s.klocek((x + a * (B / 2 - .06), .012, z), (.01, .01, .01), "drewno", k)
    for b in (-1, 1): fk(s, (x, h - .085, z + b * (L / 2 - .09)), (B - .16, .09, .026), "drewno", odc(k, .08)); s.belka((x - B / 2 + .06, .12, z + b * (L / 2 - .11)), (x + B / 2 - .06, .12, z + b * (L / 2 - .11)), .03, .06, "drewno", odc(k))
    sruby(s, [(x - B / 2 + B * (i + .5) / n, h, z + b * (L / 2 - .09)) for i in range(n) for b in (-1, 1)], (0, 1, 0), .005, (.22, .20, .18))
    if kolizja: kol(s, x - B / 2, x + B / 2, z - L / 2, z + L / 2, h)
def lawa(s, x, z, L, fx, ile=3, h=.45, zajete=(), k=JASNE):
    """Ławka wzdłuż Z, siedzący patrzą w ±X (fx); zajete = {numer: (kto, rola)}."""
    for i in (-1, 1): fk(s, (x + .075 * i, h - .016, z), (.143, .032, L), "drewno", odc(k), .008)
    for e in (-1, 1):
        for i in (-1, 1): s.belka((x + i * .14, 0, z + e * (L / 2 - .2)), (x + i * .06, h - .03, z + e * (L / 2 - .2)), .035, .06, "drewno", odc(k))
        fk(s, (x, h * .42, z + e * (L / 2 - .2)), (.20, .07, .03), "drewno", odc(k)); sruby(s, [(x + i * .075, h, z + e * (L / 2 - .2)) for i in (-1, 1)], (0, 1, 0), .006, (.22, .20, .18))
    s.belka((x, h * .42, z - L / 2 + .2), (x, h * .42, z + L / 2 - .2), .03, .06, "drewno", odc(k)); kol(s, x - .15, x + .15, z - L / 2, z + L / 2, h)
    for i in range(ile): zj = dict(zajete).get(i, (None, "")); siad(s, x, z + L * ((i + .5) / ile - .5) * .92, fx, 0, h, *zj)
def krzeslo(s, x, z, kat, k=JASNE, kto=None, rola="lotnik", miejsce=True):
    """Krzesło biurowe z drewna; siedzący patrzy w −Z obrócone o kat."""
    q = s.w((x, 0, z), kat)
    for i in range(3): fk(q, (-.135 + .135 * i, .445, 0), (.13, .024, .40), "drewno", odc(k), .008)
    for a in (-1, 1):
        fk(q, (a * .18, .215, -.17), (.036, .43, .036), "drewno", odc(k), .008); q.belka((a * .18, 0, .20), (a * .18, .46, .175), .036, .036, "drewno", odc(k)); q.belka((a * .18, .44, .18), (a * .18, .90, .25), .034, .034, "drewno", odc(k))
        q.belka((a * .18, .20, -.17), (a * .18, .20, .18), .02, .035, "drewno", odc(k))
    for y, o in ((.62, .208), (.74, .226), (.86, .243)): fk(q, (0, y, o), (.38, .07, .016), "drewno", odc(k), .006)
    q.belka((-.18, .27, -.17), (.18, .27, -.17), .02, .035, "drewno", odc(k)); fk(q, (0, .41, -.17), (.33, .05, .02), "drewno", odc(k))
    a, _, b = _sw(s, x, 0, z); klocki.append((a - .2, a + .2, b - .2, b + .2, s.M.translation.y + .46)); r = math.radians(kat)
    if miejsce: siad(s, x, z, -math.sin(r), -math.cos(r), .46, kto, rola)
def walek(s, a, b, r, k, mat="plotno", n=12):      # poduszka, zwinięty koc
    a, b = siatka_V(a), siatka_V(b); d = b - a
    for u0, u1, r0, r1 in ((0, .06, .55, .9), (.06, .5, .9, 1), (.5, .94, 1, .9), (.94, 1, .9, .55)): s.walec(a + d * u0, a + d * u1, r * r0, r * r1, n, mat, k, u0 == 0 or u1 == 1)
def koja(s, x, zn, k_koc=KOC, kto=None, zdjecie=0, buty=True, siatka_=True):
    """Łóżko z rurek, głową do ściany (zn = ±1), z moskitierą zwiniętą na ramie."""
    z0, z1 = zn * .88, zn * 2.70; B = .37; M = (.24, .26, .20)
    for a in (-1, 1):
        rura(s, [(x + a * B, .40, z0), (x + a * B, .40, z1)], .016, M)
        for z, h in ((z0, .66), (z1, .82)): rura(s, [(x + a * B, 0, z), (x + a * B, h, z)], .016, M); s.walec((x + a * B, 0, z), (x + a * B, .03, z), .022, .022, 8, "farba", CZARNY)
    for z, h in ((z0, .66), (z1, .82)):
        rura(s, [(x - B, h, z), (x + B, h, z)], .016, M); rura(s, [(x - B, h - .2, z), (x + B, h - .2, z)], .010, M)
        for i in range(-2, 3): rura(s, [(x + i * .13, h - .2, z), (x + i * .13, h, z)], .006, M, n=5)
    for i in range(9): z = z0 + (z1 - z0) * (i + .5) / 9; rura(s, [(x - B, .395, z), (x + B, .395, z)], .004, STAL, n=4)
    fk(s, (x, .455, (z0 + z1) / 2), (.72, .09, abs(z1 - z0) - .06), "plotno", MATER, .03, jasn(MATER, 1.05))
    fk(s, (x, .475, zn * 1.54), (.745, .085, 1.24), "plotno", k_koc, .03, jasn(k_koc, 1.15)); fk(s, (x, .522, zn * 2.12), (.742, .016, .15), "plotno", (.74, .72, .64), .006); fk(s, (x, .30, zn * 1.54), (.748, .12, 1.16), "plotno", jasn(k_koc, .8), .02)
    walek(s, (x - .27, .55, zn * 2.45), (x + .27, .55, zn * 2.45), .085, (.72, .70, .62)); s.klocek((x, .519, zn * 1.25), (.10, .003, .16), "plotno", (.70, .68, .58))
    if siatka_:      # rama z listew i zwinięta moskitiera
        for z, h in ((z0, 1.72), (z1 - zn * .55, 1.72)): s.belka((x + B + .02, .1, z), (x + B + .02, h, z), .022, .022, "drewno", odc(JASNE)); s.belka((x - B, h, z), (x + B + .03, h, z), .022, .022, "drewno", odc(JASNE))
        s.belka((x, 1.73, z0), (x, 1.73, z1 - zn * .55), .02, .02, "drewno", odc(JASNE))
        for i in range(7): t0, t1 = i / 7, (i + 1) / 7; g = lambda t: 1.67 - .05 * math.sin(math.pi * ((t * 3.5) % 1)); s.walec((x, g(t0), z0 + (z1 - zn * .55 - z0) * t0), (x, g(t1), z0 + (z1 - zn * .55 - z0) * t1), .055 + .012 * (i % 2), .067 - .012 * (i % 2), 9, "plotno", (.62, .62, .52))
        for i in (1, 3, 5): z = z0 + (z1 - zn * .55 - z0) * i / 7; s.walec((x, 1.655, z - .01), (x, 1.655, z + .01), .072, .072, 9, "plotno", (.36, .35, .25), False)
    if buty:
        for a in (0, .13): b = x - .2 + a; fk(s, (b, .035, z0 + zn * .16), (.085, .07, .25), "plotno", SKORA, .02); fk(s, (b, .13, z0 + zn * .24), (.08, .16, .10), "plotno", SKORA, .02)
    if zdjecie is not None: na_murze(s, (x, .74, z1 - zn * .02), .12, .12, (128 * zdjecie, 576, 128 * zdjecie + 128, 704), "-z" if zn > 0 else "+z", rama=BRAZ)
    kol(s, x - .4, x + .4, min(z0, z1), max(z0, z1), .52); siad(s, x + .18, zn * 1.5, 1, 0, .50, kto)
def kuferek(s, x, z, kat, k=WOJ, w=.78):
    q = s.w((x, 0, z), kat); fk(q, (0, .17, 0), (w, .30, .38), "farba", k, .01); fk(q, (0, .345, 0), (w + .015, .06, .395), "farba", jasn(k, 1.08), .012)
    for a in (-1, 1):
        for b in (-1, 1): q.klocek((a * (w / 2 - .02), .17, b * .1885), (.05, .30, .006), "metal", jasn(k, .7)); sruby(q, [(a * (w / 2 - .02), y, b * .192) for y in (.05, .17, .29)], (0, 0, b), .005)
        q.belka((a * (w / 2 + .012), .20, -.07), (a * (w / 2 + .012), .20, .07), .018, .03, "plotno", SKORA)
    fk(q, (0, .30, -.197), (.05, .08, .012), "metal", (.42, .38, .24)); q.walec((0, .265, -.205), (0, .265, -.225), .016, .016, 8, "metal", (.42, .38, .24)); q.sciana([(.26, .10, -.1895), (-.26, .10, -.1895), (-.26, .20, -.1895), (.26, .20, -.1895)], "druk", (.55, .55, .45), uv=druk(0, 576, 512, 704), krok=9)
    a, _, b = _sw(s, x, 0, z); r = w / 2 if kat % 180 == 0 else .2; t = .2 if kat % 180 == 0 else w / 2; klocki.append((a - r, a + r, b - t, b + t, s.M.translation.y + .38))
def puszka(s, x, y, z, nr, r=.05, h=.115, kat=0):
    u0, u1, v0, v1 = (512 + 128 * nr) / 1024, (640 + 128 * nr) / 1024, 1 - 704 / 1024, 1 - 576 / 1024; n = 12; P = lambda i, yy: (x + r * math.cos(math.radians(kat) + 2 * math.pi * i / n), yy, z + r * math.sin(math.radians(kat) + 2 * math.pi * i / n))
    for i in range(n): U = lambda j: u0 + (u1 - u0) * ((n - j) * 2 / n % 1.0001); a, b = U(i + 1), U(i); b = a + 2 * (u1 - u0) / n if b < a or b - a > .1 else b; s.sciana([P(i + 1, y + .004), P(i, y + .004), P(i, y + h - .004), P(i + 1, y + h - .004)], "druk2", (.9, .9, .9), uv=[(a, v0), (b, v0), (b, v1), (a, v1)], krok=9, gladka=True)
    for yy in (y, y + h - .006): s.walec((x, yy, z), (x, yy + .006, z), r + .003, r + .003, n, "metal", ALU)
def garnek(s, x, y, z, r, h, k=ALU, pokrywa=True):
    s.walec((x, y, z), (x, y + h, z), r, r, 18, "metal", k); s.walec((x, y + h - .012, z), (x, y + h, z), r + .008, r + .008, 18, "metal", jasn(k, 1.2), False)
    if pokrywa: s.walec((x, y + h, z), (x, y + h + .035, z), r, r * .35, 18, "metal", jasn(k, 1.05)); s.walec((x, y + h + .03, z), (x, y + h + .06, z), .016, .02, 8, "metal", CZARNY)
    for a in (-1, 1): rura(s, [(x + a * r, y + h * .7, z - .05), (x + a * (r + .04), y + h * .7, z - .04), (x + a * (r + .04), y + h * .7, z + .04), (x + a * r, y + h * .7, z + .05)], .007, k, n=5)
def tacka(s, x, y, z, kat=0):
    q = s.w((x, y, z), kat); fk(q, (0, .006, 0), (.38, .012, .27), "metal", ALU, .004)
    for a, b, w, g, k in ((-.095, -.06, .17, .11, (.40, .22, .12)), (.095, -.06, .17, .11, (.74, .70, .55)), (-.12, .075, .11, .09, (.55, .33, .12)), (.0, .075, .11, .09, (.36, .40, .20)), (.12, .075, .11, .09, (.62, .46, .26))): fk(q, (a, .012, b), (w, .008, g), "metal", jasn(ALU, .7), .003); q.walec((a, .014, b), (a, .032, b), min(w, g) * .42, min(w, g) * .25, 9, "farba", k)
def lampka(s, x, y, z, kat=0):
    q = s.w((x, y, z), kat); C = (.12, .20, .14); q.walec((0, 0, 0), (0, .025, 0), .085, .075, 16, "metal", C); rura(q, [(0, .02, 0), (0, .30, .05), (0, .38, -.04)], .009, (.45, .40, .25)); q.walec((0, .30, -.09), (0, .40, -.045), .095, .035, 14, "metal", C, False); q.walec((0, .399, -.046), (0, .302, -.089), .033, .092, 14, "metal", BIALY, False); q.walec((0, .32, -.08), (0, .37, -.06), .028, .02, 8, "lampa", (1, .8, .55))
def telefon(s, x, y, z, kat=0):
    q = s.w((x, y, z), kat); fk(q, (0, .05, 0), (.17, .10, .20), "metal", (.17, .18, .10), .01); rura(q, [(-.05, .10, -.10), (-.05, .15, -.10)], .008, CZARNY); rura(q, [(-.05, .10, .10), (-.05, .15, .10)], .008, CZARNY); q.belka((-.05, .155, -.12), (-.05, .155, .12), .03, .03, "metal", CZARNY)
    for e in (-.115, .115): q.walec((-.05, .165, e), (-.05, .118, e), .030, .034, 12, "metal", CZARNY)
    q.walec((.086, .06, .04), (.11, .06, .04), .012, .012, 8, "metal", STAL); q.belka((.11, .06, .04), (.11, .10, .04), .012, .008, "metal", STAL)
    rura(q, [(-.05, .13, .14), (-.03, .03, .17), (.06, .012, .20), (.12, .012, .14)], .005, CZARNY, n=5)
def maszyna(s, x, y, z, kat=0):
    """Maszyna do pisania, klawiatura w −Z."""
    q = s.w((x, y, z), kat); C = (.07, .07, .07); fk(q, (0, .045, .03), (.30, .09, .24), "metal", C, .012); fk(q, (0, .11, .07), (.26, .06, .14), "metal", C, .015); q.walec((-.18, .165, .10), (.18, .165, .10), .024, .024, 12, "metal", (.12, .12, .12)); [q.walec((a * .18, .165, .10), (a * .205, .165, .10), .03, .03, 10, "metal", (.25, .25, .25)) for a in (-1, 1)]
    for r in range(4):
        for i in range(10): p = (-.115 + .0255 * i + .006 * (r % 2), .052 + .017 * r, -.10 + .026 * r); q.walec(p, (p[0], p[1] + .008, p[2]), .0095, .0095, 7, "farba", (.74, .72, .64) if (r * 7 + i) % 9 else CZERW)
    q.sciana([(.105, .17, .078), (-.105, .17, .078), (-.105, .37, .115), (.105, .37, .115)], "druk2", (1, 1, 1), uv=D2(0, 832, 192, 1024), krok=9); q.sciana([(-.105, .17, .080), (.105, .17, .080), (.105, .37, .117), (-.105, .37, .117)], "farba", PAPIER)
    q.belka((-.19, .175, .10), (-.23, .20, .07), .006, .01, "metal", STAL)
def szafa_akt(s, x, z, kat, n=4, k=WOJ):
    q = s.w((x, 0, z), kat); H = .33 * n + .06; fk(q, (0, H / 2, 0), (.46, H, .60), "metal", k, .01)
    for i in range(n):
        y = .06 + .33 * i + .155; fk(q, (0, y, -.303), (.42, .30, .018), "metal", jasn(k, 1.12), .006); fk(q, (0, y + .03, -.322), (.12, .022, .022), "metal", STAL); q.klocek((0, y + .09, -.314), (.09, .04, .004), "farba", PAPIER); sruby(q, [(a * .19, y + b * .13, -.312) for a in (-1, 1) for b in (-1, 1)], (0, 0, -1), .004)
    a, _, b = _sw(s, x, 0, z); klocki.append((a - .3, a + .3, b - .3, b + .3, s.M.translation.y + H)); return H
def regal(s, x, z, L, g, H, polki, k=JASNE):
    """Regał wzdłuż Z o głębokości g; polki = wysokości."""
    for e in (-1, 0, 1) if L > 1.6 else (-1, 1):
        for a in (-1, 1): fk(s, (x + a * (g / 2 - .02), H / 2, z + e * (L / 2 - .025)), (.04, H, .05), "drewno", odc(k), .006)
    for y in polki:
        for i in (-1, 1): fk(s, (x + i * g / 4, y - .012, z), (g / 2 - .004, .024, L), "drewno", odc(k), .005)
        sruby(s, [(x - g / 2, y - .012, z + e * (L / 2 - .025)) for e in (-1, 1)], (-1, 0, 0), .006)
    s.belka((x + g / 2, .1, z - L / 2 + .05), (x + g / 2, H - .1, z + L / 2 - .05), .02, .05, "drewno", odc(k)); kol(s, x - g / 2, x + g / 2, z - L / 2, z + L / 2, H)
def skrzynka(s, x, y, z, w, h, g, kat=0, ob=None, k=JASNE):
    q = s.w((x, y, z), kat); n = max(2, round(h / .11))
    for i in range(n): fk(q, (0, h * (i + .5) / n, 0), (w - .03, h / n - .006, g - .03), "drewno", odc(k), .005)
    for a in (-1, 1):
        for b in (-1, 1): fk(q, (a * (w / 2 - .04), h / 2, b * (g / 2 - .008)), (.07, h, .018), "drewno", odc(k), .004); sruby(q, [(a * (w / 2 - .04), v, b * (g / 2 + .001)) for v in (h * .2, h * .8)], (0, 0, b), .005, (.25, .22, .2))
    if ob: e = min(w * .33, h * .7); q.sciana([(e, h / 2 - e / 2, -g / 2 - .002), (-e, h / 2 - e / 2, -g / 2 - .002), (-e, h / 2 + e / 2, -g / 2 - .002), (e, h / 2 + e / 2, -g / 2 - .002)], "druk2", (.95, .95, .9), uv=D2(*ob), krok=9)
def worek_z(s, x, z, r, h, k, przechyl=(0, 0)):      # worek marynarski
    p = lambda t: (x + przechyl[0] * t, h * t, z + przechyl[1] * t)
    for a, b, r0, r1 in ((0, .06, .8, 1), (.06, .5, 1, 1.05), (.5, .85, 1.05, .92), (.85, .93, .92, .42), (.93, 1, .42, .62)): s.walec(p(a), p(b), r * r0, r * r1, 14, "plotno", k, a == 0 or b == 1)
def helm(s, x, y, z):
    for a, b, r0, r1 in ((0, .05, .148, .14), (.05, .10, .14, .115), (.10, .14, .115, .07), (.14, .155, .07, .01)): s.walec((x, y + a, z), (x, y + b, z), r0, r1, 18, "metal", WOJ, False)
    s.walec((x, y, z), (x, y + .008, z), .156, .150, 18, "metal", jasn(WOJ, .8), False)
def ubranie(s, x, y, z, k, wz="x"):      # koszula na wieszaku
    w = (lambda a, b, c: (x + a, y + b, z + c)) if wz == "x" else (lambda a, b, c: (x + c, y + b, z + a))
    rura(s, [w(0, .06, 0), w(0, 0, 0)], .004, STAL, n=4); s.walec(w(-.10, -.10, 0), w(-.13, -.72, 0), .075, .085, 9, "plotno", k); s.walec(w(.10, -.10, 0), w(.13, -.72, 0), .075, .085, 9, "plotno", k); s.walec(w(0, -.06, 0), w(0, -.70, 0), .10, .13, 10, "plotno", k)
    for a in (-1, 1): s.walec(w(a * .10, -.07, 0), w(a * .26, -.50, 0), .065, .05, 8, "plotno", jasn(k, .94))
def plaszczak(s, x, y, z, w=.38, g=.38, h=.13, k=(.50, .48, .36)):
    """Złożony spadochron w pokrowcu z uprzężą."""
    fk(s, (x, y + h / 2, z), (w, h, g), "plotno", k, .035, jasn(k, 1.1)); [s.klocek((x + a * w * .27, y + h * .52, z), (.045, h * 1.02, g * 1.01), "plotno", (.62, .60, .50)) for a in (-1, 1)]; s.klocek((x, y + h + .002, z), (w * .2, .006, g * .8), "plotno", jasn(k, .75)); fk(s, (x + w * .27, y + h + .008, z + g * .2), (.055, .012, .05), "metal", STAL, .004)


# ---------------- Quonset z wnętrzem ----------------
OKNA = (-4.88, -1.22, 2.44); RW = 3.05 - .135; MS = 7.3 - .06; XP = -7.3 + .06
def bok(zn, y): return zn * (math.sqrt(RW * RW - y * y) - .02)
def barak(nazwa, x, z, szyld_ob):
    s = Siatka(nazwa, (x, G + .25, z)); L = 14.6; quonset(s, wnetrze=True, okna=OKNA)
    s.klocek((0, -.05, 0), (L - .04, .03, 5.9), "drewno", (.05, .04, .03), krok=3)
    for i in range(40):      # deski jaśniejsze tam, gdzie się chodzi, piach przy progu
        z_ = -2.94 + .147 * (i + .5); a = -L / 2
        while a < L / 2 - .01:
            d = min(L / 2 - a, los.choice((2.4, 3.0, 3.7))); d = L / 2 - a if L / 2 - a - d < .8 else d; j = 1 + .30 * math.exp(-(z_ / .6) ** 2)
            s.klocek((a + d / 2, -.015, z_), (d - .004, .03, .142), "drewno", odc(jasn((.36, .29, .20), j), .14), krok=.6, bez="-y"); a += d
        sruby(s, [(q, 0, z_ + e) for q in (-6.6, -4.2, -1.8, .6, 3.0, 5.4) for e in (-.04, .04)], (0, 1, 0), .004, (.18, .16, .14))
    s.klocek((-L / 2 - .7, -.16, 0), (.9, .12, 1.4), "drewno", odc(SZARE)); s.klocek((-L / 2 - .3, -.03, 0), (.55, .05, 1.3), "drewno", odc(SZARE))
    dz = s.w((-L / 2 - .06, 0, -.48), 100); fk(dz, (.47, 1.03, 0), (.92, 2.03, .04), "farba", ZIEL); [fk(dz, (.47, y, 0), (.92, .1, .062), "drewno", odc(ZIEL)) for y in (.12, 1.0, 1.95)]; [fk(dz, (.03, y, -.035), (.14, .05, .012), "metal", STAL, .004) for y in (.3, 1.75)]; dz.walec((.86, 1.02, .03), (.86, 1.02, .08), .022, .026, 10, "metal", (.42, .38, .24))
    k = s.w((-L / 2 - .05, 2.44, 0), 90); k.klocek((0, 0, .015), (1.54, .415, .025), "drewno", SZARE); k.sciana([(.75, -.1875, 0), (-.75, -.1875, 0), (-.75, .1875, 0), (.75, .1875, 0)], "druk2", (1, 1, 1), uv=D2(*szyld_ob)); sruby(k, [(a * .70, b * .15, -.001) for a in (-1, 1) for b in (-1, 1)], (0, 0, -1), .009)
    for i in range(1, 12):      # wkręty w listwach wykładziny
        a = -L / 2 + L * i / 12; sruby(s, [(a, (RW - .002) * math.sin(q), (RW - .002) * math.cos(q)) for q in [math.pi * j / 14 for j in range(1, 14)] if not any(abs(a - o) < .56 and .85 < RW * math.sin(q) < 1.8 for o in OKNA)], (0, 0, 0), .006)
        for j in range(1, 14):
            q = math.pi * j / 14; p = siatka_V((a, RW * math.sin(q), RW * math.cos(q)))
            if any(abs(a - o) < .56 and .85 < p.y < 1.8 for o in OKNA): continue
            s.walec(p, p - siatka_V((0, math.sin(q), math.cos(q))) * .006, .008, .006, 6, "metal", (.30, .28, .24))
    for a in (-4.3, -.6, 3.1): lampa(s, a, 2.12, 0, 2.94); lampy.append((*_sw(s, a, 2.05, 0), 1.))
    lampy.append((*_sw(s, -.6, .75, 0), .22))      # słabe światło odbite od podłogi, żeby spody i boki mebli nie były czarne
    rura(s, [(-7.18, 1.35, .62), (-7.18, 2.70, .62), (-7.10, 2.86, .06), (5.0, 2.86, .06)], .011, (.42, .42, .38)); fk(s, (-7.17, 1.32, .62), (.05, .12, .075), "metal", (.42, .42, .38)); s.belka((-7.14, 1.33, .62), (-7.12, 1.35, .62), .012, .012, "farba", CZARNY)      # przewód, wyłącznik
    for a in (-4.3, -.6, 3.1): s.walec((a, 2.80, .03), (a, 2.90, .03), .045, .045, 10, "metal", (.42, .42, .38))
    for q in (.0, .27): s.walec((-6.98, .0, -.86 - q), (-6.98, .27, -.86 - q), .095, .125, 14, "metal", CZERW); s.walec((-6.98, .22, -.86 - q), (-6.98, .225, -.86 - q), .115, .115, 14, "koral", PIASEK); rura(s, [(-6.98, .265, -.98 - q), (-6.98, .20, -.99 - q)], .004, STAL, n=4)      # wiadra z piaskiem
    kol(s, -7.12, -6.85, -1.27, -.72, .3)
    kol(s, -8.6, 8.6, -3.1, -2.45); kol(s, -8.6, 8.6, 2.45, 3.1); kol(s, 7.15, 7.4, -3, 3); kol(s, -7.4, -7.2, -3, -.48); kol(s, -7.4, -7.2, .48, 3); kol(s, -8.25, -7.35, -.64, -.50)
    pokoje.append((x - 7.3, x + 7.3, z - 3, z + 3)); w = Siatka("WN_" + nazwa[6:]); w.M = s.M; return s, w


def zaloga():
    """Barak załogi: koje, stół, na ścianie skład załogi i dziennik lotów."""
    b, s = barak("BARAK_ZALOGI", 106, 60, (0, 0, 512, 128))
    KO = ((.24, .26, .20), (.30, .29, .23), (.21, .25, .24))
    for i, x in enumerate((-5.75, -3.95, -2.15, -.35, 1.45)):
        koja(s, x, -1, KO[i % 3], "Larsen" if i == 3 else None, i % 4, i != 3); koja(s, x, 1, KO[(i + 1) % 3], None, (i + 2) % 4 if i != 2 else None, i % 2 == 0)
    for x, z in ((-4.85, -2.25), (-3.05, 2.25), (-1.25, -2.25), (.55, 2.25), (.55, -2.25), (-4.85, 2.25)): kuferek(s, x, z, 90 if z < 0 else 270)
    helm(s, -4.85, .38, -2.2); helm(s, .55, .38, 2.2); papier(s, (-3.05, .378, 2.15), .15, .21, (0, 832, 192, 1024), 70); papier(s, (.55, .378, -2.3), .2, .25, (256, 256, 512, 576), 100)
    for x, z, k in ((2.35, -2.2, WOJ), (2.65, -2.1, (.52, .50, .40)), (2.4, 2.2, WOJ)): worek_z(s, x, z, .15, .82, k, (0, .05 if z < 0 else -.05))
    kol(s, 2.15, 2.85, -2.5, -1.9, .8); kol(s, 2.2, 2.6, 2.0, 2.4, .8)
    # stół z kartami, krzesła
    stolik(s, 4.55, 0, 1.25, .85, .76, BRAZ); krzeslo(s, 4.55, -.95, 180, kto="Kowalski"); krzeslo(s, 4.55, .95, 0, kto="Brennan"); krzeslo(s, 3.75, .05, -90)
    for i, (x, z, a) in enumerate(((4.45, -.40, 8), (4.52, -.41, -6), (4.60, -.39, -18), (4.50, .38, 175), (4.58, .40, 192), (4.40, .02, 40), (4.47, .06, 62), (4.60, -.04, 15))): papier(s, (x, .7605 + .0004 * i, z), .058, .088, (64 * i, 704, 64 * i + 64, 832), a)
    fk(s, (4.72, .775, .10), (.06, .03, .09), "farba", (.35, .10, .08), .004); kubek(s, 4.82, .76, -.35); kubek(s, 4.28, .76, .42); s.walec((4.78, .76, .36), (4.78, .785, .36), .06, .07, 12, "metal", ALU)      # talia, popielniczka
    for q in range(3): s.walec((4.76 + .02 * q, .787, .35), (4.80 + .02 * q, .792, .38), .004, .004, 5, "farba", (.8, .78, .7))
    # tablice na ścianie szczytowej
    e = []
    for n, z in (("ZALOGA", -.80), ("DZIENNIK", .80)): tablica(s, (MS - .03, 1.45, z), 1.38, 1.04, "-x", polka=n == "DZIENNIK"); e.append(ekran(n, s, (MS - .042, 1.45, z), 1.38, 1.04, "-x"))
    fk(s, (MS - .07, 2.16, 0), (.12, .045, 1.5), "metal", (.12, .20, .14)); s.klocek((MS - .07, 2.13, 0), (.06, .014, 1.4), "lampa", (1, .8, .55)); lampy.append((*_sw(s, 6.55, 2.05, 0), .55))
    # odbiornik i półka, wieszak z kombinezonami, stojak na ulotki
    regal(s, 6.55, 2.12, .95, .42, .92, (.30, .92)); fk(s, (6.55, 1.08, 2.12), (.26, .30, .46), "drewno", (.34, .20, .11), .03); s.klocek((6.418, 1.10, 2.22), (.004, .18, .18), "plotno", (.52, .46, .32)); s.klocek((6.418, 1.14, 2.00), (.004, .07, .13), "lampa", (.9, .7, .4)); [s.walec((6.42, .99, q), (6.395, .99, q), .018, .016, 10, "farba", (.12, .08, .06)) for q in (1.95, 2.05)]
    for i in range(7): fk(s, (6.50, .30 + .10, 1.78 + .045 * i), (.17, .20 - .02 * (i % 3), .036), "farba", odc(((.34, .12, .10), (.16, .22, .30), (.30, .28, .16))[i % 3]), .004)
    s.belka((3.0, 1.86, -bok(1, 1.86) + .10), (6.2, 1.86, -bok(1, 1.86) + .10), .03, .03, "drewno", odc(BRAZ))
    for i, k in enumerate(((.50, .46, .33), (.46, .44, .30), (.62, .62, .56), (.50, .46, .33))): ubranie(s, 3.55 + .6 * i, 1.83, -bok(1, 1.86) + .13, k, "z")
    na_murze(s, (XP + .02, 1.52, -.80), .40, .50, (256, 256, 512, 576), "+x", rama=BRAZ); na_murze(s, (XP + .02, 1.95, .86), .30, .375, (512, 256, 768, 576), "+x")
    return [b, s] + e


def mesa():
    """Mesa: stoły z ławkami, wydawka, na ścianie tablica wyników dywizjonu."""
    b, s = barak("BARAK_MESA", 106, -10, (512, 0, 1024, 128)); Kr = (.62, .52, .38)
    for r, x in enumerate((-4.7, -2.45, -.2)):
        for zn in (-1, 1):
            z = zn * 1.55; stolik(s, x, z, 1.7, .72, .75, Kr, 5)
            lawa(s, x - .58, z, 1.7, 1, zajete={(0, -1): {1: ("Santos", "lotnik")}, (1, 1): {0: ("Whitaker", "sternik"), 2: ("Duffy", "lotnik")}}.get((r, zn), {}).items()); lawa(s, x + .58, z, 1.7, -1, zajete={(0, -1): {0: ("Novotny", "lotnik")}, (1, 1): {1: ("Greer", "lotnik")}}.get((r, zn), {}).items())
            s.walec((x, .75, z - .08), (x, .84, z - .08), .028, .024, 10, "szyba", (.9, .9, .86)); s.walec((x, .84, z - .08), (x, .865, z - .08), .026, .022, 10, "metal", ALU); s.walec((x + .07, .75, z - .05), (x + .07, .83, z - .05), .024, .02, 10, "farba", (.55, .10, .07)); s.walec((x - .07, .75, z + .02), (x - .07, .84, z + .02), .045, .045, 12, "metal", ALU)
    for x, z, a in ((-4.88, -1.52, 90), (-4.52, -2.07, -90), (-2.63, 1.03, 90), (-2.27, 1.55, -90), (-2.63, 2.07, 90)): tacka(s, x, .75, z, a); kubek(s, x + .02, .75, z + .24)
    # wydawka w poprzek, przejście po lewej od wejścia
    x = 2.7; fk(s, (x, .94, .62), (.62, .04, 3.5), "drewno", odc((.50, .40, .28)), .01); fk(s, (x - .02, .966, .62), (.50, .012, 3.4), "metal", ALU, .004); kol(s, x - .31, x + .31, -1.13, 2.45, .98)
    for i in range(23): s.klocek((x - .27, .46, -1.05 + .152 * i), (.02, .92, .146), "drewno", odc((.46, .50, .40), .07))
    for y in (.10, .84): fk(s, (x - .285, y, .62), (.02, .07, 3.46), "drewno", odc((.38, .42, .33)))
    rura(s, [(x - .42, .84, -1.05), (x - .42, .84, 2.2)], .014, ALU); rura(s, [(x - .50, .84, -1.05), (x - .50, .84, 2.2)], .014, ALU); [rura(s, [(x - .28, .80, q), (x - .52, .83, q)], .009, ALU) for q in (-1.0, .1, 1.1, 2.1)]      # prowadnica na tace
    for i in range(7): fk(s, (x - .02, .978 + .013 * i, -.80), (.38 - .001 * i, .010, .27), "metal", jasn(ALU, .85 + .05 * (i % 3)), .003)
    for q, k in ((-.28, (.42, .22, .11)), (.12, (.75, .71, .58)), (.52, (.52, .30, .12))): fk(s, (x, .995, q), (.36, .055, .34), "metal", ALU, .008); s.klocek((x, 1.024, q), (.31, .004, .29), "farba", k); [s.walec((x + los.uniform(-.12, .12), 1.022, q + los.uniform(-.11, .11)), (x, 1.045, q), .03, .012, 7, "farba", odc(k, .2)) for _ in range(7)]; s.belka((x - .12, 1.03, q + .06), (x + .14, 1.16, q + .14), .012, .012, "metal", STAL)
    s.walec((x, .97, 1.35), (x, 1.42, 1.35), .16, .16, 20, "metal", ALU); s.walec((x, 1.42, 1.35), (x, 1.48, 1.35), .165, .06, 20, "metal", jasn(ALU, 1.1)); [s.walec((x, y, 1.35), (x, y + .012, 1.35), .167, .167, 20, "metal", jasn(ALU, 1.2), False) for y in (1.0, 1.38)]; s.walec((x - .15, 1.05, 1.35), (x - .23, 1.05, 1.35), .014, .014, 8, "metal", (.45, .40, .25)); s.belka((x - .21, 1.05, 1.35), (x - .21, 1.11, 1.35), .012, .02, "farba", CZARNY)
    [kubek(s, x - .15 + .11 * i, .972 + .093 * k, 1.72 + .11 * j) for i in range(3) for j in range(3) for k in range(2 if (i + j) % 2 else 1)]
    # kuchnia polowa z garnkami, regał z puszkami, zlew
    for q in (-.35, .55, 1.45):
        fk(s, (4.75, .45, q), (.62, .84, .72), "metal", WOJ, .015); fk(s, (4.43, .52, q), (.02, .46, .58), "metal", jasn(WOJ, 1.12), .008); fk(s, (4.41, .66, q), (.03, .025, .22), "metal", STAL); sruby(s, [(4.42, y, q + e * .27) for y in (.32, .72) for e in (-1, 1)], (-1, 0, 0), .007); fk(s, (4.75, .885, q), (.66, .03, .76), "metal", (.12, .12, .11)); [s.walec((4.50, .20, q + e), (4.46, .20, q + e), .02, .02, 8, "farba", CZERW) for e in (-.2, .2)]
        [fk(s, (4.75 + a * .27, .03, q + e * .3), (.05, .06, .05), "metal", CZARNY) for a in (-1, 1) for e in (-1, 1)]
    garnek(s, 4.75, .90, -.35, .22, .34); garnek(s, 4.72, .90, .55, .19, .26, jasn(ALU, .9), False); s.walec((4.72, 1.10, .55), (4.72, 1.105, .55), .185, .185, 18, "farba", (.40, .20, .10)); s.belka((4.72, 1.0, .62), (4.60, 1.45, .75), .014, .014, "drewno", odc(JASNE)); garnek(s, 4.76, .90, 1.45, .16, .22); kol(s, 4.42, 5.08, -.73, 1.83, 1.2)
    rura(s, [(5.0, .9, .1), (5.12, 1.9, .1), (5.12, 2.75, .1)], .06, (.20, .20, .19), n=12); s.walec((5.12, 2.66, .1), (5.12, 2.80, .1), .10, .10, 12, "metal", STAL)      # rura od kuchni
    s.belka((4.9, 1.86, -.6), (4.9, 1.86, 1.7), .02, .035, "metal", STAL)
    for i, (r, l) in enumerate(((.09, .2), (.11, .24), (.05, .3), (.13, .22), (.05, .32), (.08, .2))): q = -.4 + .36 * i; rura(s, [(4.9, 1.86, q), (4.88, 1.80, q)], .004, STAL, n=4); s.belka((4.88, 1.80, q), (4.88, 1.80 - l, q), .008, .02, "metal", ALU); s.walec((4.90, 1.80 - l - r, q), (4.86, 1.80 - l - r, q), r, r * .9, 14, "metal", jasn(ALU, .85))
    regal(s, 6.85, .0, 3.4, .42, 1.95, (.12, .60, 1.08, 1.56, 1.95)); los_ = los
    for y in (.60, 1.08, 1.56):
        for i in range(24):
            q = -1.58 + .137 * i
            if los_.random() < .86: puszka(s, 6.80, y, q, (i // 6 + round(y * 2)) % 4, .055, .125, los_.uniform(0, 360)); los_.random() < .5 and y < 1.5 and puszka(s, 6.80, y + .126, q, (i // 6 + round(y * 2)) % 4, .055, .125, los_.uniform(0, 360))
    for i in range(5): walek(s, (6.68, .22, -1.45 + .62 * i), (7.0, .22, -1.45 + .62 * i), .14, (.60, .54, .40)); skrzynka(s, 6.85, 1.95, -1.3 + .62 * i, .5, .22, .34, 90)
    skrzynka(s, 6.1, 0, 2.05, .6, .42, .42, 12); skrzynka(s, 6.12, .42, 2.02, .55, .36, .4, -8); kol(s, 5.7, 6.5, 1.75, 2.35, .8); stoi(s, 3.65, .55, -1, 0, "Rossi", "sternik")
    # tablica wyników przy drzwiach (widać ją od stołów), jadłospis i zegar nad wydawką
    tablica(s, (XP + .03, 1.42, 1.72), 1.30, 1.16, "+x", polka=True); e = [ekran("WYNIKI", s, (XP + .042, 1.42, 1.72), 1.30, 1.16, "+x")]; lampy.append((*_sw(s, -6.4, 2.0, 1.4), .45))
    s.belka((2.62, 2.08, -.9), (2.62, 2.08, 2.0), .05, .16, "drewno", odc(BRAZ)); na_murze(s, (2.58, 1.80, -.45), .42, .525, (0, 256, 256, 576), "-x", rama=BRAZ); [rura(s, [(2.6, 2.06, q), (2.6, 2.80 if abs(q) < 1 else 2.1, q)], .006, STAL, n=4) for q in (-.6, .9)]
    na_murze(s, (XP + .02, 1.55, -.80), .36, .45, (512, 256, 768, 576), "+x")
    return [b, s] + e


def meteo():
    """Barak meteo: mapa pogody, wiatr godzina po godzinie, przyrządy; przy tablicy nawigator dostaje świeżą rozpiskę."""
    b, s = barak("BARAK_METEO", 106, -22, (0, 128, 512, 256)); e = []
    tablica(s, (MS - .03, 1.42, -.62), 1.90, 1.30, "-x"); e.append(ekran("METEO", s, (MS - .042, 1.42, -.62), 1.90, 1.30, "-x")); tablica(s, (MS - .03, 1.42, 1.18), 1.30, 1.30, "-x", polka=True); e.append(ekran("WIATRY", s, (MS - .042, 1.42, 1.18), 1.30, 1.30, "-x"))
    fk(s, (MS - .07, 2.30, .1), (.12, .045, 1.9), "metal", (.12, .20, .14)); s.klocek((MS - .07, 2.27, .1), (.06, .014, 1.8), "lampa", (1, .8, .55)); lampy.append((*_sw(s, 6.45, 2.15, .1), .6))
    # stół kreślarski z mapami synoptycznymi
    stolik(s, 2.9, 0, 1.9, 1.05, .84, BRAZ); papier(s, (2.9, .842, -.35), .8, .8, (192, 832, 384, 1024), 90); papier(s, (2.95, .8435, .55), .62, .62, (192, 832, 384, 1024), 78); papier(s, (3.22, .845, .15), .21, .28, (0, 832, 192, 1024), 100); s.belka((2.6, .85, -.1), (3.2, .85, -.55), .035, .005, "drewno", (.7, .6, .35)); [s.walec((2.62 + .03 * i, .85, .80 + .02 * i), (2.75 + .03 * i, .85, .88 + .02 * i), .004, .004, 6, "farba", k) for i, k in enumerate((CZERW, (.1, .2, .5), (.15, .35, .15)))]; lampka(s, 3.28, .84, -.80, 130)
    stoi(s, 2.0, .45, 1, 0, "Pierce", "oficer")
    # dalekopis i biurko obserwatora
    stolik(s, -.5, -1.95, 1.6, .75, .76, BRAZ); maszyna(s, -.5, .76, -2.25, 180 + 90); telefon(s, -.45, .76, -1.35, 20); papier(s, (-.62, .762, -1.75), .21, .28, (0, 832, 192, 1024), 95); papier(s, (-.35, .762, -1.80), .21, .28, (640, 832, 832, 1024), 80); krzeslo(s, -1.15, -1.95, -90, kto="Hughes", rola="sternik")
    fk(s, (1.15, .38, -2.0), (.50, .76, .62), "metal", WOJ, .015); fk(s, (1.15, .86, -2.0), (.44, .20, .54), "metal", (.10, .11, .09), .03); fk(s, (.95, .80, -2.0), (.16, .06, .50), "metal", (.10, .11, .09), .015); kol(s, .9, 1.4, -2.35, -1.65, 1)      # dalekopis
    for r in range(3): [s.walec((.89 + .035 * r, .832 + .010 * r, -2.2 + .045 * i), (.89 + .035 * r, .842 + .010 * r, -2.2 + .045 * i), .014, .014, 8, "farba", (.74, .72, .64)) for i in range(10)]
    s.walec((1.18, 1.0, -2.24), (1.18, 1.0, -1.76), .055, .055, 14, "farba", PAPIER); s.sciana([(1.13, .98, -1.8), (1.13, .98, -2.2), (1.02, 1.17, -2.2), (1.02, 1.17, -1.8)][::-1], "druk2", (1, 1, 1), uv=D2(0, 832, 192, 1024), krok=9)
    # szafka z barografem i psychrometrem
    regal(s, -.45, 2.12, 1.7, .46, .95, (.30, .95)); q = s.w((-.45, .95, 1.75), 90); fk(q, (0, .02, 0), (.34, .04, .20), "drewno", (.34, .19, .10), .01); q.walec((.08, .04, 0), (.08, .15, 0), .05, .05, 16, "druk2", (1, 1, 1)); q.w((0, 0, 0)).klocek((-.05, .07, .02), (.05, .06, .05), "metal", (.50, .42, .22)); q.belka((-.05, .10, -.03), (.04, .105, -.055), .003, .004, "metal", STAL)
    q.sciana([(.13, .045, -.053), (.03, .045, -.053), (.03, .148, -.053), (.13, .148, -.053)], "druk2", (1, 1, 1), uv=D2(384, 832, 640, 1024), krok=9); [q.belka((a * .165, .04, c * .095), (a * .165, .20, c * .095), .012, .012, "drewno", (.34, .19, .10)) for a in (-1, 1) for c in (-1, 1)]; fk(q, (0, .205, 0), (.345, .012, .205), "drewno", (.34, .19, .10), .004)
    s.walec((-.45, .95, 2.25), (-.45, 1.30, 2.25), .05, .05, 14, "farba", BIALY); s.walec((-.45, .955, 2.55), (-.45, .975, 2.55), .10, .10, 16, "metal", (.50, .42, .22)); s.walec((-.45, .97, 2.55), (-.45, 1.0, 2.55), .09, .088, 16, "metal", CZARNY)
    for i in range(6): fk(s, (-.45, .42, 1.45 + .20 * i), (.28, .22 - .02 * (i % 2), .05), "farba", odc((.24, .28, .20), .2), .005)
    # balony pilotowe: butle z helem, balon pod stropem, teodolit na trójnogu
    for i in range(3): x = -3.2 - .30 * i; s.walec((x, 0, -2.2), (x, 1.22, -2.2), .115, .115, 18, "metal", (.42, .42, .40)); s.walec((x, 1.22, -2.2), (x, 1.32, -2.2), .115, .045, 18, "metal", (.42, .42, .40), False); s.walec((x, 1.32, -2.2), (x, 1.42, -2.2), .03, .03, 10, "metal", (.45, .40, .25)); s.walec((x, .95, -2.2), (x, 1.02, -2.2), .118, .118, 18, "farba", (.55, .42, .16), False); s.walec((x + .03, 1.38, -2.2), (x + .08, 1.38, -2.2), .02, .02, 8, "metal", STAL)
    s.belka((-4.05, .82, -2.06), (-2.95, .82, -2.06), .02, .04, "metal", STAL); kol(s, -4.0, -3.05, -2.45, -2.05, 1.5)
    bx, by, bz = -3.5, 2.30, .95; N = 10
    for i in range(N):
        a0, a1 = -math.pi / 2 + math.pi * i / N, -math.pi / 2 + math.pi * (i + 1) / N; s.walec((bx, by + .30 * math.sin(a0), bz), (bx, by + .30 * math.sin(a1), bz), max(.002, .27 * math.cos(a0)), max(.002, .27 * math.cos(a1)), 20, "farba", (.66, .16, .11), False)
    s.walec((bx, by - .34, bz), (bx, by - .28, bz), .03, .015, 8, "farba", (.55, .12, .09)); rura(s, [(bx, by - .34, bz), (bx + .02, 1.45, bz + .02), (bx - .05, .95, bz + .1)], .0025, (.8, .78, .7), "plotno", 4)
    stolik(s, -3.55, 1.95, 1.0, .55, .80, JASNE); skrzynka(s, -3.55, .80, 2.15, .36, .20, .26, 90)
    tx, tz = -5.3, 1.35
    for i in range(3): a = i * 2.094 + .4; s.belka((tx + .10 * math.cos(a), 1.12, tz + .10 * math.sin(a)), (tx + .42 * math.cos(a), 0, tz + .42 * math.sin(a)), .035, .035, "drewno", odc((.60, .44, .24))); s.walec((tx + .42 * math.cos(a), 0, tz + .42 * math.sin(a)), (tx + .39 * math.cos(a), .10, tz + .39 * math.sin(a)), .012, .024, 8, "metal", (.45, .40, .25))
    s.walec((tx, 1.10, tz), (tx, 1.15, tz), .10, .10, 16, "metal", CZARNY); s.walec((tx, 1.15, tz), (tx, 1.21, tz), .085, .07, 16, "metal", (.45, .40, .25)); [fk(s, (tx, 1.29, tz + e * .06), (.05, .17, .018), "metal", CZARNY) for e in (-1, 1)]; s.walec((tx - .10, 1.30, tz), (tx + .12, 1.40, tz), .026, .034, 14, "metal", CZARNY); s.walec((tx - .10, 1.30, tz), (tx - .17, 1.268, tz), .018, .022, 10, "metal", (.45, .40, .25)); kol(s, tx - .3, tx + .3, tz - .3, tz + .3, 1.4)
    szafa_akt(s, -5.2, -2.0, 180, 3); fk(s, (-5.2, 1.13, -2.0), (.34, .10, .24), "farba", (.60, .56, .44), .006); lawa(s, -2.2, 1.95, 1.0, 1, 2)
    na_murze(s, (XP + .02, 1.52, -.80), .36, .45, (512, 256, 768, 576), "+x"); na_murze(s, (XP + .02, 1.52, .86), .36, .45, (768, 256, 1024, 576), "+x", rama=BRAZ)
    return [b, s] + e


def spadochrony():
    """Spadochroniarnia: długi stół z rozłożoną czaszą, regały, tratwy i tablica, jak opuścić samolot."""
    b, s = barak("BARAK_SPADOCHRONY", 106, -34, (512, 128, 1024, 256)); JED = (.80, .78, .70)
    x0, x1, z = -4.6, 2.6, -.95; L = x1 - x0      # stół do składania 7,2 m, blat ze sklejki
    for i in range(6): fk(s, (x0 + L * (i + .5) / 6, .80, z), (L / 6 - .003, .03, 1.05), "farba", (.66, .56, .40), .005); sruby(s, [(x0 + L * (i + a) / 6, .815, z + c * .48) for a in (.08, .5, .92) for c in (-1, 1)], (0, 1, 0), .005)
    for a in (-1, 1): fk(s, ((x0 + x1) / 2, .73, z + a * .49), (L, .10, .03), "drewno", odc(JASNE))
    for i in range(5): q = x0 + .1 + (L - .2) * i / 4; [fk(s, (q, .39, z + a * .46), (.07, .78, .07), "drewno", odc(JASNE), .01) for a in (-1, 1)]; s.belka((q, .16, z - .46), (q, .16, z + .46), .035, .08, "drewno", odc(JASNE))
    kol(s, x0, x1, z - .53, z + .53, .82); N = 26
    for i in range(N):      # czasza ułożona w długi wachlarz fałd, linki do uprzęży
        for j in range(8):
            def P(u, v): w = .10 + .30 * u ** .8; f = .012 + .016 * abs(math.sin(v * math.pi * 8)) * (.4 + u) + .012 * math.sin(u * 23 + v * 3); return (-1.3 - 3.0 * u + .06 * math.sin(v * 9) * u, .818 + f, z + (v - .5) * 2 * w)
            s.sciana([P((i + 1) / N, j / 8), P((i + 1) / N, (j + 1) / 8), P(i / N, (j + 1) / 8), P(i / N, j / 8)], "plotno", jasn(JED, .92 + .08 * ((j + i // 3) % 2)), krok=.05, gladka=True)
    for i in range(12): v = (i + .5) / 12 - .5; rura(s, [(-1.32, .835, z + v * .20), (-.4, .824, z + v * .16 + .02 * math.sin(i)), (.75, .824, z + v * .10)], .0028, JED, "plotno", 4)
    plaszczak(s, 1.0, .816, z); [walek(s, (-1.0 + 1.15 * i, .845, z - .40), (-.75 + 1.15 * i, .845, z - .40), .032, SKORA) for i in range(2)]      # woreczki ze śrutem
    fk(s, (1.75, .825, z + .3), (.30, .018, .035), "metal", ALU, .004); telefon(s, 2.3, .815, z - .25, 200); papier(s, (2.1, .817, z + .15), .21, .28, (0, 832, 192, 1024), -80)
    stoi(s, -.6, -.08, 0, -1, "Fisher", "sternik")
    for x in (-4.0, -1.55):      # regały z gotowymi spadochronami (wzdłuż ściany: regał obrócony)
        q = s.w((x, 0, 2.02), -90); regal(q, 0, 0, 2.2, .46, 1.45, (.12, .58, 1.04))
        for y in (.12, .58, 1.04):
            for i in range(5):
                if los.random() < .85: plaszczak(q, 0, y, -.86 + .43 * i, .40, .37, .15, odc((.50, .48, .36), .1)); q.sciana([(-.205, y + .04, -.86 + .43 * i - .06), (-.205, y + .04, -.86 + .43 * i + .06), (-.205, y + .10, -.86 + .43 * i + .06), (-.205, y + .10, -.86 + .43 * i - .06)], "druk2", (1, 1, 1), uv=D2(832, 928, 1024, 1024), krok=9)
        kol(s, x - 1.1, x + 1.1, 1.76, 2.3, 1.45)
    # tratwa Mk IV napompowana do przeglądu, oparta o ścianę szczytową po lewej; wiosła, skrzynie
    def tratwa(c, a, b_, r):
        n = 28; Q = lambda t: siatka_V((c[0] + .55 * b_ * math.sin(t) * .42, c[1] + b_ * math.sin(t), c[2] + a * math.cos(t)))
        for i in range(n):
            t0, t1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n; s.walec(Q(t0), Q(t1), r, r, 12, "plotno", (.72, .50, .10) if i % 7 else (.55, .37, .08), False)
        for i in range(10): u = -.9 + .18 * (i + .5) * 1.0; w = a * math.sqrt(max(0, 1 - (u) ** 2)); p, q = c[1] + b_ * (u - .09), c[1] + b_ * (u + .09); g = lambda y: c[0] + .55 * (y - c[1]) * .42; s.dwustronna([(g(p), p, c[2] - w), (g(p), p, c[2] + w), (g(q), q, c[2] + w), (g(q), q, c[2] - w)], "plotno", (.46, .33, .10))
    tratwa((5.55, .82, -1.35), 1.0, .62, .17); kol(s, 5.0, 6.1, -2.45, -.25, 1.5); [(s.belka((4.65 + .1 * i, 0, 2.25 - .05 * i), (4.8 + .1 * i, 1.45, 2.42 - .10 * i), .03, .03, "drewno", odc((.62, .46, .24))), fk(s, (4.81 + .1 * i, 1.48, 2.42 - .1 * i), (.025, .38, .13), "drewno", odc((.62, .46, .24)), .008)) for i in range(2)]
    for x, y, zz, a in ((3.6, 0, 2.02, 4), (3.62, .40, 2.0, -5), (4.35, 0, 2.02, -3)): skrzynka(s, x, y, zz, .66, .40, .46, a, (832, 832, 1024, 928))
    kol(s, 3.2, 4.95, 1.75, 2.35, .8)
    e = []; tablica(s, (MS - .03, 1.42, .55), 1.75, 1.32, "-x"); e.append(ekran("RATUNEK", s, (MS - .042, 1.42, .55), 1.75, 1.32, "-x")); fk(s, (MS - .07, 2.24, .55), (.12, .045, 1.4), "metal", (.12, .20, .14)); s.klocek((MS - .07, 2.21, .55), (.06, .014, 1.3), "lampa", (1, .8, .55)); lampy.append((*_sw(s, 6.45, 2.1, .55), .6))
    lawa(s, 3.55, .55, 1.5, 1, 3)
    # kamizelki na wieszakach przy drzwiach, drewniany stół do szycia z maszyną
    s.belka((-6.6, 1.72, -bok(1, 1.72) + .10), (-5.0, 1.72, -bok(1, 1.72) + .10), .03, .05, "drewno", odc(BRAZ))
    for i in range(5):
        k = s.w((-6.45 + .32 * i, 1.12, -bok(1, 1.72) + .16), los.uniform(-8, 8)); Z = (.74 * los.uniform(.9, 1.05), .52, .10)
        for a in (-1, 1): k.walec((a * .062, .06, 0), (a * .055, .50, 0), .062, .055, 10, "plotno", Z); k.walec((a * .062, 0, 0), (a * .062, .06, 0), .035, .062, 10, "plotno", Z); k.walec((a * .055, .50, 0), (a * .015, .60, 0), .05, .03, 10, "plotno", Z)
        k.klocek((0, .20, 0), (.25, .03, .135), "plotno", (.62, .58, .46)); [k.walec((a * .05, .10, .06), (a * .05, .15, .075), .012, .012, 7, "metal", STAL) for a in (-1, 1)]
    stolik(s, -6.2, 1.75, .9, .55, .76, BRAZ); q = s.w((-6.2, .76, 1.75), 90); fk(q, (0, .02, 0), (.40, .04, .17), "drewno", (.34, .19, .10)); fk(q, (.13, .15, 0), (.07, .22, .08), "metal", CZARNY, .02); fk(q, (-.02, .245, 0), (.34, .06, .07), "metal", CZARNY, .025); fk(q, (-.17, .15, 0), (.05, .15, .06), "metal", CZARNY, .015); q.walec((.17, .20, 0), (.19, .20, 0), .065, .065, 16, "metal", STAL); q.walec((-.17, .04, 0), (-.17, .08, 0), .003, .003, 5, "metal", STAL); walek(s, (-6.35, .80, 1.42), (-6.05, .80, 1.42), .045, JED)
    na_murze(s, (XP + .02, 1.52, -.80), .36, .45, (512, 256, 768, 576), "+x")
    return [b, s] + e


def biuro(o):
    """Pokój kapitana portu w siatce BIURO (podłoga 0,45 m nad gruntem); przód w −Z, za oknami laguna."""
    s = Siatka("WN_BIURO"); s.M = o.M @ Matrix.Translation((0, .45, 0)); e = []; KR = (.66, .65, .54)
    for i in range(42): z = -3.15 + .15 * (i + .5); j = 1 + .3 * math.exp(-((z + .8) / 1.6) ** 2); c = los.choice((-2.6, -.9, .8, 2.4)); [s.klocek(((a + b) / 2, -.011, z), (b - a - .004, .026, .146), "drewno", odc(jasn((.34, .25, .16), j), .14), krok=.6, bez="-y") for a, b in ((-4.98, c), (c, 4.98))]
    for i in range(40): s.sciana([(-4.95, 2.83, -3.15 + .158 * i), (4.95, 2.83, -3.15 + .158 * i), (4.95, 2.83, -3.0 + .158 * i), (-4.95, 2.83, -3.0 + .158 * i)], "drewno", odc((.62, .60, .50), .06), krok=.8, wzdluz=True)
    s.sciana([(-4.95, 2.838, -3.16), (4.95, 2.838, -3.16), (4.95, 2.838, 3.16), (-4.95, 2.838, 3.16)], "drewno", (.18, .17, .13), krok=1)
    for x in (-3.3, -1.1, 1.1, 3.3): fk(s, (x, 2.76, 0), (.10, .14, 6.3), "drewno", odc((.42, .30, .19)), .012, krok=1)
    for z in (-3.12, 3.12): [fk(s, (x0, .07, z), (w, .14, .03), "drewno", odc((.42, .30, .19)), .008) for x0, w in (((0, 9.9),) if z > 0 else ((-2.75, 4.4), (2.75, 4.4)))]
    for x in (-4.92, 4.92): fk(s, (x, .07, 0), (.03, .14, 6.2), "drewno", odc((.42, .30, .19)), .008)
    for x in (-2.4, 2.4): lampa(s, x, 2.05, 0, 2.83); lampy.append((*_sw(s, x, 1.98, 0), 1.))
    lampy.extend([(*_sw(s, -.4, .8, -1.9), .30), (*_sw(s, 4.2, .8, -1.0), .22)])      # odbite od podłogi
    # mapa laguny na ścianie naprzeciw drzwi
    tablica(s, (0, 1.55, 3.10), 2.10, 1.40, "-z"); e.append(ekran("LAGUNA", s, (0, 1.55, 3.088), 2.10, 1.40, "-z")); fk(s, (0, 2.42, 3.02), (1.7, .045, .12), "metal", (.12, .20, .14)); s.klocek((0, 2.39, 3.02), (1.6, .014, .06), "lampa", (1, .8, .55)); lampy.append((*_sw(s, 0, 2.2, 2.3), .7))
    tablica(s, (4.885, 1.55, 1.95), 1.45, 1.15, "-x", polka=True); e.append(ekran("PORT", s, (4.873, 1.55, 1.95), 1.45, 1.15, "-x"))
    # biurko kapitana, bokiem do okna
    q = s.w((-3.0, 0, 1.45), 90); stolik(q, 0, 0, 1.6, .85, .77, (.36, .22, .13)); [fk(q, (.02, .40, a * .57), (.70, .56, .38), "drewno", odc((.36, .22, .13), .06), .01) for a in (-1, 1)]
    for a in (-1, 1):
        for y in (.22, .40, .58): fk(q, (-.34, y, a * .57), (.02, .15, .32), "drewno", odc((.42, .27, .16), .06), .006); q.walec((-.352, y, a * .57), (-.372, y, a * .57), .014, .017, 9, "metal", (.45, .40, .25))
    lampka(s, -3.65, .77, 1.30, 150); telefon(s, -2.45, .77, 1.70, 100); maszyna(s, -2.55, .77, 1.28, 180); papier(s, (-3.05, .772, 1.50), .21, .28, (0, 832, 192, 1024), 176); papier(s, (-3.32, .7735, 1.40), .21, .28, (0, 832, 192, 1024), 160); kubek(s, -3.42, .77, 1.70); krzeslo(s, -3.0, 2.25, 0, BRAZ, "Harmon", "oficer"); krzeslo(s, -2.9, .35, 180); krzeslo(s, -3.75, .30, 160)
    H = szafa_akt(s, -4.6, -.95, 270); szafa_akt(s, -4.6, -1.45, 270); fk(s, (-4.6, H + .06, -1.2), (.30, .12, .42), "farba", (.60, .56, .44), .006); q = s.w((-4.45, 0, -2.6), 0); fk(q, (0, .40, 0), (.62, .80, .58), "metal", (.16, .20, .16), .03); fk(q, (0, .42, .295), (.50, .62, .02), "metal", (.20, .25, .20), .01); q.walec((.10, .45, .30), (.10, .45, .335), .045, .04, 16, "metal", STAL); q.belka((-.12, .38, .33), (-.12, .52, .33), .02, .02, "metal", (.45, .40, .25)); kol(s, -4.8, -4.1, -2.95, -2.25, .8); helm(s, -4.45, .80, -2.6)      # sejf
    # stół z mapami morskimi pod prawym oknem, przegródki z flagami sygnałowymi
    stolik(s, 2.6, .35, 1.5, 1.0, .86, (.46, .32, .19)); papier(s, (2.55, .862, .25), .75, .75, (192, 832, 384, 1024), 180); papier(s, (2.75, .8635, .72), .5, .5, (192, 832, 384, 1024), 160); s.belka((2.3, .868, .05), (2.75, .868, .42), .04, .006, "drewno", (.7, .6, .35)); s.belka((2.9, .87, -.15), (2.82, .87, .02), .006, .006, "metal", (.5, .44, .26)); s.belka((2.9, .87, -.15), (2.95, .87, .03), .006, .006, "metal", (.5, .44, .26)); lampka(s, 3.0, .86, 1.0, 200)
    q = s.w((3.9, 0, 2.9)); fk(q, (0, 1.10, .20), (1.15, 1.32, .02), "drewno", odc(JASNE)); [fk(q, (0, .46 + .215 * i, .06), (1.15, .018, .30), "drewno", odc(JASNE)) for i in range(7)]; [fk(q, (-.57 + .285 * i, 1.105, .06), (.018, 1.30, .30), "drewno", odc(JASNE)) for i in range(5)]
    for i in range(6):
        for j in range(4):
            n = (i * 4 + j) % 16; u, v = 512 + 64 * (n % 8), 704 + 64 * (n // 8); a, y = -.4275 + .285 * j, .469 + .215 * i; q.sciana([(a + .11, y + .008, -.06), (a - .11, y + .008, -.06), (a - .11, y + .125, -.05), (a + .11, y + .125, -.05)], "druk2", (.85, .85, .85), uv=D2(u + 4, v + 4, u + 60, v + 60), krok=9); q.sciana([(a + .11, y + .125, -.05), (a - .11, y + .125, -.05), (a - .11, y + .13, .16), (a + .11, y + .13, .16)], "druk2", (.75, .75, .75), uv=D2(u + 4, v + 4, u + 60, v + 60), krok=9)
    kol(s, 3.3, 4.5, 2.75, 3.15, 1.8)
    q = s.w((1.95, 0, -2.75), 90); lawa(q, 0, 0, 1.7, -1, 3)      # poczekalnia pod oknem
    q = s.w((-2.0, 0, -2.75), 90); regal(q, 0, 0, 1.5, .40, .85, (.30, .85)); [fk(q, (0, .41, -.6 + .11 * i), (.26, .22 - .03 * (i % 3), .055), "farba", odc(((.20, .24, .32), (.36, .14, .10), (.30, .28, .18))[i % 3], .15), .005) for i in range(11)]
    fk(q, (0, .93, -.35), (.24, .16, .30), "metal", (.17, .18, .10), .015); q.walec((-.125, .95, -.42), (-.14, .95, -.42), .03, .03, 12, "metal", CZARNY); q.w((0, .85, .25)).walec((0, 0, 0), (0, .24, 0), .075, .055, 14, "metal", BIALY); q.walec((0, .85, .50), (0, .97, .50), .035, .035, 10, "szyba", (.9, .9, .86))
    na_murze(s, (-1.75, 1.60, 3.09), .36, .45, (512, 256, 768, 576), "-z"); na_murze(s, (1.62, 1.60, 3.09), .40, .50, (768, 256, 1024, 576), "-z", rama=BRAZ); na_murze(s, (-4.885, 1.60, 2.1), .36, .36, (640, 832, 832, 1024), "+x", rama=BRAZ); s.walec((-.95, 2.30, -3.10), (-.95, 2.30, -3.05), .17, .17, 22, "metal", CZARNY); s.sciana([(-1.10, 2.15, -3.048), (-.80, 2.15, -3.048), (-.80, 2.45, -3.048), (-1.10, 2.45, -3.048)], "druk", (1, 1, 1), uv=druk(712, 520, 952, 760), krok=9)
    # weranda: ławki z widokiem na lagunę, luneta
    for x in (-3.3, 3.3): q = s.w((x, 0, -3.62), 90); lawa(q, 0, 0, 1.8, 1, 3, k=SZARE); [fk(q, (-.19, y, 0), (.02, .09, 1.8), "drewno", odc(SZARE), .006) for y in (.66, .80)]; [q.belka((-.13, .40, a), (-.20, .88, a), .03, .05, "drewno", odc(SZARE)) for a in (-.75, .75)]
    tx, tz = 1.25, -4.55
    for i in range(3): a = i * 2.094 + .5; s.belka((tx + .05 * math.cos(a), 1.22, tz + .05 * math.sin(a)), (tx + .34 * math.cos(a), 0, tz + .34 * math.sin(a)), .03, .03, "drewno", odc((.60, .44, .24)))
    s.walec((tx, 1.20, tz), (tx, 1.32, tz), .035, .03, 10, "metal", (.45, .40, .25))
    for z0, z1, r0, r1, k in ((-.52, -.12, .042, .038, CZARNY), (-.12, .16, .034, .032, (.50, .42, .22)), (.16, .36, .027, .025, (.50, .42, .22)), (.36, .42, .03, .034, CZARNY)): s.walec((tx, 1.35 - .05 * z0, tz + z0), (tx, 1.35 - .05 * z1, tz + z1), r0, r1, 14, "metal", k)
    kol(s, tx - .2, tx + .2, tz - .2, tz + .2, 1.4)
    kol(s, -5, -.5, -3.27, -3.05); kol(s, .5, 5, -3.27, -3.05); kol(s, -5, 5, 3.05, 3.3); kol(s, -5.1, -4.88, -3.2, 3.2); kol(s, 4.88, 5.1, -3.2, 3.2); [kol(s, a, c, -5.12, -4.98, 1.) for a, c in ((-4.9, -1.7), (1.7, 4.9))]
    pokoje.append((44 - 3.1, 44 + 3.1, 32 - 4.9, 32 + 4.9)); return [s] + e


def zapisz(plik):
    n = lambda v: f"{v:.3f}".rstrip("0").rstrip(".") if abs(v) > 5e-4 else "0"; w = lambda *a: ", ".join(n(q) for q in a); l = []
    l.append("// PLIK GENEROWANY przez tools/models/baza/baza.py (wnetrza.py): nie poprawiać ręcznie. Układ bazy: x wschód, z południe, y nad poziomem morza.\nnamespace Mariner.Sim;\n\npublic static class BazaWnetrza\n{")
    l.append("    /// <summary>Przeszkody: x0, x1, z0, z1, góra.</summary>\n    public static readonly double[][] Klocki =\n    {"); l += [f"        new[] {{ {w(*k)} }}," for k in klocki]
    l.append("    };\n    /// <summary>Miejsca do siedzenia: x, podłoga, z, obrót (jak ja.Yaw w świecie), siedzisko nad podłogą, 1 = siedzi tam człowiek z bazy.</summary>\n    public static readonly double[][] Miejsca =\n    {"); l += [f"        new[] {{ {w(*m[:5], int(m[5]))} }}," for m in miejsca]
    l.append("    };\n    /// <summary>Lampy: x, y, z, siła.</summary>\n    public static readonly double[][] Lampy =\n    {"); l += [f"        new[] {{ {w(*k)} }}," for k in lampy]
    l.append("    };\n    /// <summary>Pomieszczenia: x0, x1, z0, z1.</summary>\n    public static readonly double[][] Pokoje =\n    {"); l += [f"        new[] {{ {w(*k)} }}," for k in pokoje]
    l.append("    };\n    /// <summary>Ludzie: imię, strój, x, podłoga, z, obrót, czy siedzi, siedzisko.</summary>\n    public static readonly (string Kto, string Rola, double X, double Y, double Z, double Yaw, bool Siedzi, double H)[] Ludzie =\n    {"); l += [f'        ("{a}", "{b}", {w(x, y, z, q)}, {str(c).lower()}, {n(h)}),' for a, b, x, y, z, q, c, h in ludzie]
    l.append("    };\n}\n"); open(plik, "w").write("\n".join(l))
