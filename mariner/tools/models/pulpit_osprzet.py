"""Osprzęt pulpitu pilotów od nowa: jeden standard gałek, dźwigienek, nakrętek, osłon, lampek i napisów (uwagi usera 2026-12-24).

Pulpit GPT miał wielokątne nakrętki i gałki, uchwyty przecinające napisy, puste pierścienie, tabliczki zasłonięte przez dźwigienki i trzy różne
style liter. Skrypt usuwa z KOKPIT_1_0.glb wszystko, co leży na trzech płytach pulpitu (zostają płyty, boki, obudowa trymerów), oraz stare klocki
INST_22 i INST_24 na tablicy, i tworzy PULPIT.glb: panele z sitodrukiem (napisy, ramki i podziałki w jednej teksturze) i ruchome części.

Wzór pulpitu: instrukcja pilota PBM-3D AN 01-35EE-1, rys. 7 i 8 (2026-12-27; wcześniej AN 01-35ED-1 dla PBM-5). Dźwignia drzwi komór 22
i uchwyt zrzutu 24 na pasku pod tablicą: AN 01-35ED-1, rys. 15. Lista odstępstw i wartości zgadniętych: docs/PULPIT.md.
Układ ruchomych węzłów PIV_*: X w prawo, Y w górę płyty, Z od płyty do pilota; dźwigienka w spoczynku stoi wzdłuż Z (Kokpit.Dzw), osłona
zwisa od zawiasu w −Y (Kokpit.Oslona).

Użycie: python pulpit_osprzet.py <katalog assets/kokpit>      (po kokpit_1_0.py i kokpit_1_0_ruchome.py; drugie uruchomienie zmienia tylko PULPIT.glb)
"""
import io, os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import wykonczenie as WY
from kokpit_1_0 import Glb, Pisarz, czesci_spojne, macierz, zwin

PX = 8                                    # rozdzielczość sitodruku [px/mm]
FONT = "/usr/share/fonts/truetype/dejavu/DejaVuSansCondensed-Bold.ttf"
TLO, FARBA = (33, 33, 31), (240, 237, 222)
TYTUL, OPIS, STAN = 3.3, 2.7, 2.1         # wysokość wersalików [mm]: tytuł grupy, nazwa elementu, położenie; innych nie używać
S2, C45 = np.sqrt(.5), np.sqrt(.5)
# płyty pulpitu i pasek pod tablicą pilota: (początek, oś Y, normalna) w układzie modelu [m]
PLYTY = {"TOP": ((0, 2.80, 2.99), (0, .6402, -.7682), (0, .7682, .6402)), "FACE": ((0, 2.67, 3.12), (0, C45, -C45), (0, C45, C45)),
         "LOWER": ((0, 2.55, 3.21), (0, .8, -.6), (0, .6, .8)), "TAB": ((-.365, 2.931, 2.744), (0, .99027, -.13917), (0, .13917, .99027))}
MATY = {  # nazwa: (kolor sRGB, metaliczność, szorstkość, mapa faktury)
    "PU_plyta": ((33, 33, 31), 0, .72, True), "PU_skrzynka": ((38, 38, 37), 0, .66, True), "PU_bakelit": ((20, 19, 18), 0, .34, False),
    "PU_nikiel": ((176, 174, 168), .9, .34, False), "PU_stal": ((96, 97, 97), .85, .45, False), "PU_szary": ((122, 124, 121), .2, .6, True), "PU_czarna": ((16, 16, 16), 0, .6, False), "PU_alu": ((138, 140, 140), .75, .5, False),
    "PU_mosiadz": ((168, 134, 70), .85, .4, False), "PU_guma": ((14, 14, 14), 0, .85, False), "PU_czerwony": ((150, 26, 18), 0, .45, False),
    "PU_kremowy": ((226, 221, 200), 0, .6, False), "PU_szklo_cz": ((120, 10, 8), 0, .12, False), "PU_jasny": ((192, 191, 180), .15, .5, False), "PU_szklo_ml": ((214, 206, 184), 0, .2, False), "PU_otwor": ((4, 4, 4), 0, .95, False), "PU_napisy": None}


# ------------------------------------------------------------------ bryły (milimetry, układ płyty)
class Bryla:
    """Trójkąty według materiału; normalne z kąta załamania, więc wałki są gładkie, a krawędzie ostre."""
    def __init__(s): s.cz = {}; s.wkrety = []      # położenia wkrętów: wokół nich farba jest wytarta

    def tr(s, mat, T, kat=38, uv=None):
        T = np.asarray(T, float).reshape(-1, 3, 3); n = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]); d = np.linalg.norm(n, axis=1)
        k = d > 1e-9; T, n, d = T[k], n[k], d[k]; u = n / d[:, None]
        if uv is not None: uv = np.asarray(uv, float).reshape(-1, 3, 2)[k]
        _, w = np.unique(np.round(T.reshape(-1, 3), 3), axis=0, return_inverse=True); w = w.ravel(); N = np.empty((len(w), 3)); cos = np.cos(np.radians(kat))
        kol = np.argsort(w); gr = np.split(kol, np.flatnonzero(np.diff(w[kol])) + 1)
        for q in gr:
            f = q // 3; bl = u[f] @ u[f].T > cos; N[q] = bl.astype(float) @ n[f]
        N /= np.linalg.norm(N, axis=1)[:, None]
        s.cz.setdefault(mat, []).append((T, N.reshape(-1, 3, 3), uv)); return s

    def toczony(s, mat, prof, seg=32, o=(0, 0, 0), os="z", fala=None):
        """prof: [(r, z)…] od dołu do góry; fala(kąt, r, z) → mnożnik promienia (moletowanie, karby)"""
        a = np.arange(seg) * 2 * np.pi / seg; R = []
        for r, z in prof:
            m = np.array([fala(x, r, z) for x in a]) if fala else 1
            R.append(np.c_[r * m * np.cos(a), r * m * np.sin(a), np.full(seg, z)])
        T = []
        for p, q in zip(R, R[1:]):
            p1, q1 = np.roll(p, -1, 0), np.roll(q, -1, 0); T += [np.stack([p, p1, q1], 1), np.stack([p, q1, q], 1)]
        T = np.concatenate(T)
        if os == "x": T = T[:, :, [2, 0, 1]]
        if os == "y": T = T[:, :, [1, 2, 0]]
        return s.tr(mat, T + np.asarray(o, float))

    def wyciag(s, mat, wiel, z0, z1, faza=0, dno=False):
        """wypukły wielokąt (x, y) od z0 do z1, z fazą u góry"""
        W = np.asarray(wiel, float); 
        if np.sum(W[:, 0] * np.roll(W[:, 1], -1) - np.roll(W[:, 0], -1) * W[:, 1]) < 0: W = W[::-1]
        c = W.mean(0); P = [(W, z0)]
        for t in ((0, .35, .7, 1) if faza else (0,)):
            u = W - c; r = np.linalg.norm(u, axis=1)[:, None]; f = faza * (1 - np.cos(t * np.pi / 2)); P.append((c + u * (1 - f / np.maximum(r, 1e-6)), z1 - faza * (1 - np.sin(t * np.pi / 2))))
        T = []; Q = [np.c_[w, np.full(len(w), z)] for w, z in P]
        for p, q in zip(Q, Q[1:]): p1, q1 = np.roll(p, -1, 0), np.roll(q, -1, 0); T += [np.stack([p, p1, q1], 1), np.stack([p, q1, q], 1)]
        g = Q[-1]; T.append(np.stack([np.repeat(g[:1], len(g) - 2, 0), g[1:-1], g[2:]], 1))
        if dno: g = Q[0][::-1]; T.append(np.stack([np.repeat(g[:1], len(g) - 2, 0), g[1:-1], g[2:]], 1))
        return s.tr(mat, np.concatenate(T))

    def rura(s, mat, pkt, r, seg=12):
        P = np.asarray(pkt, float); t = np.gradient(P, axis=0); t /= np.linalg.norm(t, axis=1)[:, None]; u = np.cross(t[0], [.13, .4, .9]); R = []
        for p, k in zip(P, t):
            u = u - k * (u @ k); u /= np.linalg.norm(u); v = np.cross(k, u); a = np.arange(seg) * 2 * np.pi / seg; R.append(p + r * (np.cos(a)[:, None] * u + np.sin(a)[:, None] * v))
        T = []
        for p, q in zip(R, R[1:]): p1, q1 = np.roll(p, -1, 0), np.roll(q, -1, 0); T += [np.stack([p, p1, q1], 1), np.stack([p, q1, q], 1)]
        for g, z in ((R[0][::-1], 0), (R[-1], 1)): T.append(np.stack([np.repeat(g[:1], seg - 2, 0), g[1:-1], g[2:]], 1))
        return s.tr(mat, np.concatenate(T))

    def dodaj(s, b, o=(0, 0, 0), kat=0, os="z"):
        """wstawia inną bryłę: obrót o kąt [°] wokół osi, potem przesunięcie"""
        c, d = np.cos(np.radians(kat)), np.sin(np.radians(kat)); R = {"z": [[c, -d, 0], [d, c, 0], [0, 0, 1]], "x": [[1, 0, 0], [0, c, -d], [0, d, c]], "y": [[c, 0, d], [0, 1, 0], [-d, 0, c]]}[os]
        for m, l in b.cz.items():
            for T, N, uv in l: s.cz.setdefault(m, []).append((T @ np.transpose(R) + np.asarray(o, float), N @ np.transpose(R), uv))
        s.wkrety += [np.array(R) @ np.array(p, float) + np.asarray(o, float) for p in b.wkrety]
        return s


def prost(w, h, r=2, k=5, cx=0, cy=0):
    P = []
    for i, (x, y) in enumerate(((1, 1), (-1, 1), (-1, -1), (1, -1))):
        for a in np.linspace(i * 90, i * 90 + 90, k): P.append((cx + x * (w / 2 - r) + r * np.cos(np.radians(a)), cy + y * (h / 2 - r) + r * np.sin(np.radians(a))))
    return P
def szesciokat(sw, obrot=0): return [(sw / np.sqrt(3) * np.cos(np.radians(a + obrot)), sw / np.sqrt(3) * np.sin(np.radians(a + obrot))) for a in range(0, 360, 60)]


# ------------------------------------------------------------------ standard elementów
def nakretka(b, sw, z, h, mat="PU_nikiel", obrot=30, r_otw=0):
    """nakrętka sześciokątna ze ściętymi narożami i okrągłą podkładką"""
    b.toczony("PU_stal", [(sw * .66, z), (sw * .66, z + .7), (sw * .62, z + .9), (0, z + .9)], 28); z += .9
    R = sw / np.sqrt(3); a = np.radians(np.arange(0, 360, 10)); hexr = (sw / 2) / np.cos((a - np.radians(obrot)) % (np.pi / 3) - np.pi / 6)
    W = lambda r, zz: np.c_[r * np.cos(a + np.pi / 6), r * np.sin(a + np.pi / 6), np.broadcast_to(zz, a.shape)]
    ucho = (hexr - sw / 2) * .55; A, B, C = W(hexr, z), W(hexr, z + h - ucho), W(np.full(len(a), sw / 2 * .97), z + h); T = []
    for p, q in ((A, B), (B, C)): p1, q1 = np.roll(p, -1, 0), np.roll(q, -1, 0); T += [np.stack([p, p1, q1], 1), np.stack([p, q1, q], 1)]
    T.append(np.stack([np.repeat([[0, 0, z + h]], len(a), 0), C, np.roll(C, -1, 0)], 1)); b.tr(mat, np.concatenate(T), 22)

def sruba(b, x, y, z, r=2.1, kat=35, mat="PU_stal"):
    """wkręt z łbem soczewkowym i rowkiem"""
    t = Bryla().toczony(mat, [(r, 0), (r, .5), (r * .88, .95), (r * .5, 1.25), (0, 1.35)], 18); c = Bryla().wyciag("PU_otwor", prost(r * 1.7, r * .32, .1, 2), 1.2, 1.42)
    t.dodaj(c); b.dodaj(t, (x, y, z), kat); b.wkrety.append((x, y, z))

def gwint(b, r, z0, z1, mat="PU_nikiel"):
    n = max(2, round((z1 - z0) / .9)); p = [(r, z0)]
    for i in range(n): p += [(r, z0 + (i + .1) * (z1 - z0) / n), (r * .92, z0 + (i + .5) * (z1 - z0) / n), (r, z0 + (i + .9) * (z1 - z0) / n)]
    b.toczony(mat, p + [(r, z1), (r * .8, z1 + .3), (0, z1 + .3)], 24)

OS_DZW = 7.0                               # wysokość osi dźwigienki nad panelem
def podstawa_dzw(b, x, y, z):
    t = Bryla(); nakretka(t, 10.5, 0, 2.6); gwint(t, 3.9, 3.4, 6.6); t.toczony("PU_guma", [(3.1, 6.7), (3.1, 6.95), (0, 6.95)], 20); b.dodaj(t, (x, y, z))
def dzwigienka(dl=17):
    """bat od kulki w tulei do pogrubionego końca; oś obrotu w zerze"""
    k = [(2.55 * np.sin(a), -2.55 * np.cos(a)) for a in np.linspace(.6, 2.2, 6)]
    c = [(2.75 * np.cos(a), dl - 2.75 + 2.75 * np.sin(a)) for a in np.linspace(0, np.pi / 2, 7)]
    return Bryla().toczony("PU_nikiel", k + [(1.55, 3.2), (1.75, dl * .4), (2.75, dl - 3.6)] + c, 20)

def galka(r=12, h=16, kreska=True, karby=20):
    """pokrętło karbowane z kołnierzem i kremową kreską na godz. 12"""
    b = Bryla(); f = lambda a, rr, z: 1 - (.045 * (1 - abs(np.cos(a * karby / 2)) ** .7) if 3.2 < z < h - 1.6 else 0)
    b.toczony("PU_bakelit", [(r * 1.16, .6), (r * 1.16, 1.8), (r * 1.1, 2.4), (r, 2.8), (r, 3.4), (r * .97, h - 2), (r * .93, h - .9), (r * .84, h - .2), (r * .74, h), (0, h)], karby * 6, fala=f)
    if kreska: b.wyciag("PU_kremowy", prost(1.3, r * .66, .3, 3, cy=r * .42), h - .1, h + .12); b.wyciag("PU_kremowy", prost(1.3, .5, .1, 2, cy=r * 1.1), 1.7, 2.7)
    return b

def galka_strzalka(dl=15, sz=9, h=13):
    """gałka skrzydełkowa (przełącznik położeń): okrągły kołnierz i wskaźnik w górę"""
    b = Bryla(); r = sz * .98; b.toczony("PU_bakelit", [(r, .6), (r, 2.6), (r * .9, 3.4), (0, 3.4)], 40)
    w = [(sz * .5 * np.cos(a), -r * .72 + sz * .42 * np.sin(a)) for a in np.linspace(np.pi, 2 * np.pi, 9)] + [(sz * .26, dl - 1.2), (sz * .14, dl), (-sz * .14, dl), (-sz * .26, dl - 1.2)]
    b.wyciag("PU_bakelit", w, 3, h, 1.4); b.wyciag("PU_kremowy", prost(1.2, dl * .62, .3, 3, cy=dl * .52), h - .1, h + .12); return b

def przycisk(r=4.4, h=5, mat="PU_bakelit"):
    return Bryla().toczony(mat, [(r, -3), (r, h - 1), (r * .93, h - .35), (r * .75, h), (0, h - .25)], 26)

def lampka_oprawa(b, x, y, z, r=9):
    """okrągła oprawa jak na rys. 16: kołnierz, karbowana obręcz, gniazdo soczewki"""
    f = lambda a, rr, zz: 1 - (.03 * (1 - abs(np.cos(a * 12)) ** .7) if 2 < zz < 7 and rr > r * .8 else 0); t = Bryla()
    t.toczony("PU_nikiel", [(r * 1.06, 0), (r * 1.06, 1.4), (r * .98, 1.9), (r * .98, 2.2), (r * .98, 6.6), (r * .92, 7.4), (r * .8, 7.6), (r * .76, 7), (r * .76, 5)], 72, fala=f); b.dodaj(t, (x, y, z))
def soczewka(r, mat, h=.62):
    a = np.linspace(0, np.pi / 2, 8); return Bryla().toczony(mat, [(r, -1.5)] + [(r * np.cos(t), r * h * np.sin(t)) for t in a], 28)

def oslona(sz, dl, wys, mat="PU_czerwony"):
    """klapka ochronna: zawias w zerze (oś X), skorupa zwisa w −Y; wys = wysokość nad osią zawiasu, dół 5 mm pod osią"""
    b = Bryla(); g = 1.4; d = -5
    W = prost(sz, dl, 2.4, 5, cy=-dl / 2 + 1); w = prost(sz - 2 * g, dl - 2 * g, 1.4, 5, cy=-dl / 2 + 1); W, w = np.array(W), np.array(w)
    b.wyciag(mat, W, d, wys, 2.0)
    A, B = np.c_[w, np.full(len(w), d)], np.c_[w, np.full(len(w), wys - g)]; A1, B1 = np.roll(A, -1, 0), np.roll(B, -1, 0)
    T = [np.stack([A, B1, A1], 1), np.stack([A, B, B1], 1), np.stack([np.repeat(B[:1], len(B) - 2, 0), B[2:], B[1:-1]], 1)]
    O = np.c_[W, np.full(len(W), d)]; O1 = np.roll(O, -1, 0); T += [np.stack([O, A1, O1], 1), np.stack([O, A, A1], 1)]; b.tr(mat, np.concatenate(T))
    b.toczony(mat, [(0, -sz * .32), (1.6, -sz * .32), (1.9, -sz * .3), (1.9, sz * .3), (1.6, sz * .32), (0, sz * .32)], 14, (0, -dl + 1.4, wys - 4.2), "x")      # ząbek do palca
    b.toczony("PU_stal", [(0, -sz / 2 - 1.8), (1.5, -sz / 2 - 1.8), (1.5, sz / 2 + 1.8), (0, sz / 2 + 1.8)], 14, (0, 0, 0), "x"); return b
def uszy(b, x, y, z, sz, os):
    """uszy zawiasu osłony na panelu; os = wysokość osi nad panelem"""
    for i in (-1, 1):
        t = Bryla().wyciag("PU_stal", [(-3, 0), (3, 0), (3, os - 1), (1.6, os + 1.6), (-1.6, os + 1.6), (-3, os - 1)], -.6, .6, 0, True)      # (y, z) → płytka prostopadła do X
        t2 = Bryla()
        for m, l in t.cz.items(): t2.cz[m] = [(T[:, :, [2, 0, 1]], N[:, :, [2, 0, 1]], None) for T, N, _ in l]
        b.dodaj(t2, (x + i * (sz / 2 + 1.1), y, z))

def gniazdo(b, x, y, z, r=12, wtyk=2):
    """okrągłe gniazdo z gwintowanym kołnierzem i wkładką z otworami (rys. 16 poz. 10, 13, 32)"""
    t = Bryla(); t.wyciag("PU_plyta", prost(r * 2.5, r * 2.5, 3, 6), 0, 1.6, .5)
    n = 5; p = [(r, 1.6)]
    for i in range(n): p += [(r, 2.4 + i * 1.6), (r * .95, 3.1 + i * 1.6), (r, 3.8 + i * 1.6)]
    zz = p[-1][1]; t.toczony("PU_nikiel", p + [(r, zz + .8), (r * .96, zz + 1.4), (r * .84, zz + 1.4), (r * .8, zz + .8), (r * .8, 3.2)], 44)
    t.toczony("PU_bakelit", [(r * .82, 3.2), (r * .82, 5), (r * .78, 5.4), (0, 5.4)], 40)
    for i in range(wtyk): t.toczony("PU_mosiadz", [(2.1, 5.4), (2.1, 5.7), (1.5, 5.7), (1.5, 5.45)], 18, ((i - (wtyk - 1) / 2) * r * .62, 0, 0)); t.toczony("PU_otwor", [(1.5, 5.46), (0, 5.46)], 18, ((i - (wtyk - 1) / 2) * r * .62, 0, 0))
    for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1)): sruba(t, i * r * 1.0, j * r * 1.0, 1.5, 1.6, 40 + 50 * i + 20 * j)
    b.dodaj(t, (x, y, z)); return zz + 1.4

def daszek(b, x, y, z):
    """osłonięta lampka z rys. 16 (18): blacha z kapturkiem otwartym w dół"""
    t = Bryla(); t.wyciag("PU_plyta", prost(26, 17, 3, 6), 0, 1.4, .4); a = np.linspace(-15, 195, 22); T = []
    P = [np.c_[9.2 * np.cos(np.radians(a)) * s, 9.2 * np.sin(np.radians(a)) * s - 1, np.full(len(a), h)] for s, h in ((1, 1.4), (1, 7), (.9, 9.6), (.66, 11.4), (.3, 12.4), (.02, 12.6))]
    for p, q in zip(P, P[1:]): T += [np.stack([p[:-1], p[1:], q[1:]], 1), np.stack([p[:-1], q[1:], q[:-1]], 1)]
    T = np.concatenate(T); t.tr("PU_skrzynka", T); t.tr("PU_guma", (T - [0, 0, .5])[:, ::-1]); sruba(t, -10.7, -4.6, 1.3, 1.5); sruba(t, 10.7, -4.6, 1.3, 1.5, 80); b.dodaj(t, (x, y, z))


# ------------------------------------------------------------------ sitodruk
ATLAS = []                                 # [(obraz, uv jako tablica [x0, y0, x1, y1] wypełniana przy pakowaniu)]
def los(ziarno, h, w, ile): r = np.random.default_rng(ziarno); return r.normal(0, ile, (h, w))

class Druk:
    """rysunek jednego panelu: współrzędne w mm od środka panelu, Y w górę"""
    def __init__(s, w, h, tlo=TLO, nr=0):
        s.w, s.h = w, h; s.im = Image.new("RGB", (round(w * PX), round(h * PX)), tlo); s.d = ImageDraw.Draw(s.im); s.nr = nr; s.zaj = []
    def p(s, x, y): return ((x + s.w / 2) * PX, (s.h / 2 - y) * PX)
    def txt(s, x, y, t, h, kol=FARBA, kot="m"):
        f = ImageFont.truetype(FONT, round(h * PX / .729)); L = t.split("|")
        for i, l in enumerate(L):
            yy = y + (len(L) - 1) * h * .75 - i * h * 1.5; s.d.text(s.p(x, yy), l, font=f, fill=kol, anchor=kot + "m", stroke_width=1, stroke_fill=kol)
            sz = s.d.textlength(l, font=f) / PX; x0 = x - sz / 2 if kot == "m" else x if kot == "l" else x - sz
            r = (x0, yy - h / 2, x0 + sz, yy + h / 2)
            if abs(r[0]) > s.w / 2 - .6 or abs(r[2]) > s.w / 2 - .6: print("  ! napis wychodzi za panel:", l, r, s.w)
            for q, m in s.zaj:
                if r[0] < q[2] and q[0] < r[2] and r[1] < q[3] and q[1] < r[3]: print("  ! napisy nachodzą:", l, "/", m)
            s.zaj.append((r, l))
    def lin(s, x0, y0, x1, y1, g=.45): s.d.line([s.p(x0, y0), s.p(x1, y1)], FARBA, max(2, round(g * PX)))
    def ram(s, x0, y0, x1, y1, r=2, g=.5): a, b = s.p(x0, y1), s.p(x1, y0); s.d.rounded_rectangle([*a, *b], r * PX, outline=FARBA, width=round(g * PX))
    def kreski(s, x, y, r0, r1, katy, g=.7):
        """katy: od godz. 12 zgodnie z ruchem wskazówek"""
        for k in katy: c, d = np.sin(np.radians(k)), np.cos(np.radians(k)); s.lin(x + r0 * c, y + r0 * d, x + r1 * c, y + r1 * d, g)
    def luk(s, x, y, r, a0, a1, g=.6): a, b = s.p(x - r, y + r), s.p(x + r, y - r); s.d.arc([*a, *b], a0 - 90, a1 - 90, FARBA, round(g * PX))
    def tytul(s, x0, x1, y, t, h=TYTUL):
        """tytuł grupy z klamrą po bokach, jak CIRCUIT BREAKERS na rys. 16"""
        f = ImageFont.truetype(FONT, round(h * PX / .729)); sz = s.d.textlength(t, font=f) / PX / 2 + 2; c = (x0 + x1) / 2; s.txt(c, y, t, h)
        for a, b in ((x0, c - sz), (c + sz, x1)):
            if abs(b - a) > 3: s.lin(a, y, b, y); e = a if a == x0 else b; s.lin(e, y, e, y - 2)
    def gotowe(s):
        a = np.asarray(s.im).astype(float); n = los(s.nr + 7, *a.shape[:2], 1); m = np.asarray(Image.fromarray(np.uint8(np.clip(n * 40 + 128, 0, 255))).filter(ImageFilter.GaussianBlur(3)).resize((a.shape[1], a.shape[0]))).astype(float) - 128
        wsp = np.where(a.mean(2) > 110, .5, .32)[:, :, None]; a = a + wsp * (n[:, :, None] * 3 + m[:, :, None] * .5)
        uv = np.zeros(4); ATLAS.append((Image.fromarray(np.uint8(np.clip(a, 0, 255))), uv)); return (uv, s.w, s.h)

NAPISY = []                                # czworokąty czekające na współrzędne atlasu: (uv, lista UV do podmiany)
def panel_uv(b, druk, x, y, z, r=0):
    uv, w, h = druk; P = np.array(prost(w, h, max(r, .01), 5)); T = np.stack([np.repeat(P[:1], len(P) - 2, 0), P[1:-1], P[2:]], 1)
    U = np.stack([T[:, :, 0] / w + .5, .5 - T[:, :, 1] / h], 2); b.tr("PU_napisy", np.concatenate([T + [x, y], np.full((*T.shape[:2], 1), z)], 2), uv=U); NAPISY.append((uv, b.cz["PU_napisy"][-1][2]))

def panel(b, d, x, y, z, gr=2, sruby=True, mat="PU_plyta", r=2.5, faza=.6):
    """płytka z nadrukiem; zwraca wysokość jej wierzchu"""
    b.wyciag(mat, prost(d.w, d.h, r, 5, x, y), z, z + gr, faza); panel_uv(b, Druk.gotowe(d)[:1] + (d.w - 2 * faza - .5, d.h - 2 * faza - .5), x, y, z + gr + .03, r - faza)
    if sruby:
        for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1)): sruba(b, x + i * (d.w / 2 - 4), y + j * (d.h / 2 - 4), z + gr, 1.7, 30 + 47 * i + 31 * j)
    return z + gr


# ------------------------------------------------------------------ układ pulpitu
STALE = {k: Bryla() for k in PLYTY}; RUCH = {}      # nazwa: (płyta, (x, y, z), bryła albo None, rodzic albo None)
LAKIER = ("PU_jasny", "WL_ziel")           # lakier bez mapy faktury, ale też wytarty na krawędziach
RODZIC = {}                                # {część: część, z którą się rusza}
def ruch(n, pl, x, y, z, b=None): RUCH[n] = (pl, (x, y, z), b)

def przel(pl, n, x, y, z, dl=17): podstawa_dzw(STALE[pl], x, y, z); ruch(n, pl, x, y, z + OS_DZW, dzwigienka(dl))

def krzywa(pkt, n=8):
    """gładka linia przez punkty (Catmull-Rom), do przewodów"""
    P = np.asarray(pkt, float); P = np.vstack([2 * P[0] - P[1], P, 2 * P[-1] - P[-2]]); t = np.linspace(0, 1, n, endpoint=False)[:, None]; w = []
    for a, b, c, d in zip(P, P[1:], P[2:], P[3:]): w.append(.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t ** 2 + (3 * b - a - 3 * c + d) * t ** 3))
    return np.vstack(w + [P[-2:-1]])

def guzik(pl, n, x, y, z, r=4.6, h=4, mat="PU_bakelit"):
    """przycisk w niklowanej nakrętce z kołnierzem (wyłączniki automatyczne, klucz sygnałowy, wywołanie)"""
    t = Bryla(); nakretka(t, 14, 0, 2.8); t.toczony("PU_nikiel", [(5.9, 3.6), (5.9, 4.6), (5.4, 5), (0, 5)], 28); STALE[pl].dodaj(t, (x, y, z)); ruch(n, pl, x, y, z + 4.5, przycisk(r, h, mat))

def wtyk(b, x, y, z, przewod=None, r=2.6):
    """gniazdko telefoniczne, a z przewodem: wtyczka w gnieździe; przewód to punkty od końca wtyczki, w układzie płyty"""
    t = Bryla(); nakretka(t, 15, 0, 2.6); t.toczony("PU_nikiel", [(5.6, 3.4), (5.6, 6), (5, 6.6), (3.5, 6.6), (3.3, 5)], 30); t.toczony("PU_otwor", [(3.5, 5.2), (0, 5.2)], 24)
    if przewod is not None:
        t.toczony("PU_nikiel", [(4.4, 5.5), (4.4, 9), (5.4, 9.6)], 24); t.toczony("PU_bakelit", [(5.4, 9.6), (5.8, 11), (5.8, 22), (4.6, 25), (3.2, 26), (0, 26)], 28)
        b.rura("PU_guma", krzywa([(x, y, z + 25)] + przewod), r, 14)
    b.dodaj(t, (x, y, z))

def pokrywa(r, kat):
    """okrągła pokrywa gniazda z płaskim ramieniem na środkowym nicie (rys. 7 poz. 10, 13, 32); zero = dno gniazda"""
    b = Bryla(); b.toczony("PU_alu", [(r * 1.0, 8.5), (r * 1.14, 9), (r * 1.14, 15.4), (r * 1.08, 16.4), (0, 16.4)], 48)
    t = Bryla(); t.wyciag("PU_nikiel", prost(r * 2.15, 6.6, 3.2, 6, cx=r * .72), 16.6, 18.8, .5, True); t.toczony("PU_stal", [(3.4, 18.8), (3.4, 19.6), (2.4, 20.4), (0, 20.6)], 22); t.toczony("PU_otwor", [(1.5, 18.85), (0, 18.85)], 14, (r * 1.45, 0, 0))
    return b.dodaj(t, kat=kat)

def lancuszek(b, A, B, n=8, zwis=5):
    """łańcuszek z ogniw od A do B, lekko zwisający w −Y"""
    A, B = np.asarray(A, float), np.asarray(B, float); u = np.linspace(0, 1, n + 1)[:, None]; L = A + (B - A) * u - np.array([0, 1, 0]) * zwis * 4 * u * (1 - u); a = np.linspace(0, 2 * np.pi, 13)
    for i, (p, q) in enumerate(zip(L, L[1:])):
        dl = np.linalg.norm(q - p); d = (q - p) / dl; w = np.cross(d, [0, 0, 1.] if i % 2 else [1., .2, 0]); w /= np.linalg.norm(w); b.rura("PU_nikiel", (p + q) / 2 + np.outer(np.cos(a), d) * dl * .62 + np.outer(np.sin(a), w) * 1.2, .42, 5)

# ---- trzy skrzynki: każda ma własny układ (początek = środek dolnej krawędzi ścianki na płycie górnej, 206 mm od jej początku)
def skrzynka(nazwa, x, kat):
    """kat = odchylenie ścianki od pionu w stronę tablicy, w stopniach"""
    k = np.radians(kat); PLYTY[nazwa] = ((x / 1000, 2.9334, 2.8330), (0, np.cos(k), -np.sin(k)), (0, np.sin(k), np.cos(k))); STALE[nazwa] = Bryla(); return STALE[nazwa]
def tyl(nazwa, y, s=2.747):
    """z tylnej ściany skrzynki na wysokości y: pion tuż przed tablicą"""
    o, g, n = PLYTY[nazwa]; return ((s - o[2]) * 1000 - y * g[2]) / n[2]
def pudlo(b, mat, szer, profil, faza=1, x=0):
    """bryła o bocznym obrysie [(y, z)…] i szerokości szer, z fazą na obu bokach"""
    for zn in (-1, 1): b.dodaj(Bryla().wyciag(mat, [(-zn * z, y) for y, z in profil], 0, szer / 2, faza), (x, 0, 0), zn * 90, "y")
def zaokr(W, r, k=5):
    """wielokąt z rogami zaokrąglonymi promieniem r (liczba albo lista na róg)"""
    W = np.asarray(W, float); R = np.broadcast_to(r, len(W)); P = []
    for i, (p, q) in enumerate(zip(W, R)):
        a, b = W[i - 1] - p, W[(i + 1) % len(W)] - p; la, lb = np.linalg.norm(a), np.linalg.norm(b); a, b = a / la, b / lb; f = np.arccos(np.clip(a @ b, -1, 1)); d = min(q / np.tan(f / 2), la * .48, lb * .48)
        if q <= 0 or d < .05: P.append(p); continue
        o = p + (a + b) / np.linalg.norm(a + b) * np.hypot(d, d * np.tan(f / 2)); u, v = p + a * d - o, p + b * d - o; g = np.arccos(np.clip(u @ v / (u @ u), -1, 1))
        for s in np.linspace(0, 1, k): P.append(o + (np.sin((1 - s) * g) * u + np.sin(s * g) * v) / np.sin(g))
    return P
def bok(t, zn, x):
    """część narysowana na płaszczyźnie (X = w górę skrzynki, Y = w głąb, Z od ścianki) → boczna ścianka x po stronie zn"""
    n = Bryla(); R = np.array([[0, 0, zn], [1, 0, 0], [0, -1, 0]]) if zn > 0 else np.array([[0, 0, -1], [1, 0, 0], [0, -1, 0]]); o = np.array([zn * x, 0, 0]); s = np.linalg.det(R) < 0
    for m, l in t.cz.items(): n.cz[m] = [((T @ R.T + o)[:, ::-1] if s else T @ R.T + o, (V @ R.T)[:, ::-1] if s else V @ R.T, uv) for T, V, uv in l]
    n.wkrety = [R @ np.array(p, float) + o for p in t.wkrety]; return n
def zaluzja(n, dl=26, co=6.5):
    """rząd wytłoczonych szczelin wentylacyjnych"""
    t = Bryla()
    for i in range(n): x = (i - (n - 1) / 2) * co; t.wyciag("PU_skrzynka", prost(3.6, dl, 1.7, 5, x, 0), 0, 1.5, 1.2); t.wyciag("PU_otwor", prost(1.3, dl - 4, .5, 3, x - 1.7, 0), 0, .9)
    return t
def dlawik(b, x, y, z, R=6.5):
    """dławik kablowy: nakrętka na ściance i gumowy kołnierz; przewód dorysować osobno"""
    t = Bryla(); nakretka(t, R * 2, 0, 5); t.toczony("PU_nikiel", [(R * .74, 5.8), (R * .74, 9), (R * .6, 10)], 24); t.toczony("PU_guma", [(R * .6, 9.6), (R * .5, 13), (0, 13)], 20); b.dodaj(t, (x, y, z))

def pochyl(t, k, dokad="tyl"):
    """obrót wokół X: „tyl” = oś Z części odchyla się ku górze o k, „dol” = oś Z w dół"""
    c, s = np.cos(k), np.sin(k); R = np.array([[1, 0, 0], [0, c, s], [0, -s, c]]) if dokad == "tyl" else np.array([[1, 0, 0], [0, 0, -1.], [0, 1, 0]]); n = Bryla(); n.cz = {m: [(T @ R.T, V @ R.T, uv) for T, V, uv in l] for m, l in t.cz.items()}; return n

def pulpit():
    # ================= płyta górna; blacha obudowy sięga z = 2
    B = STALE["TOP"]; Z0 = 2
    # ---- 3, 24: ostrzeganie o poziomie paliwa: skrzydła, komory bombowe, piąta lampka poza ramką, zbiorniki kadłubowe, próba
    d = Druk(172, 40, nr=1); X = (-67, -37, -1, 29, 69); d.ram(-83.5, -18, 48, 11.6, 1.5); d.tytul(-82, 80, 15.3, "FUEL LEVEL WARNING")
    for x, t in zip(X, ("LEFT", "RIGHT", "LEFT", "RIGHT")): d.txt(x, -15.6, t, 2.4)
    d.txt(-52, -11.4, "WING TANKS", 2.4); d.txt(14, -11.4, "BOMB BAY TANKS", 2.4); z = panel(B, d, -118, 172, Z0); yl = 173
    for i, x in enumerate(X): lampka_oprawa(B, -118 + x, yl, z); ruch(f"PED_03_lens_{i + 1}", "TOP", -118 + x, yl, z + 5.6, soczewka(6.8, "PU_szklo_cz"))
    d = Druk(172, 40, nr=2); X = (-67, -37, -7); d.ram(-83.5, -18, 83.5, 11.6, 1.5); d.tytul(-82, 9, 15.3, "FUEL LEVEL WARNING"); d.lin(12, -18, 12, 11.6)
    for x, t in zip(X, ("FORWARD", "CENTER", "AFT")): d.txt(x, -15.6, t, 2.4)
    d.txt(-37, -11.4, "HULL TANKS", 2.4); d.txt(28, 1, "TEST", OPIS); d.txt(69, 1, "NORMAL", OPIS); d.txt(47, -13.5, "LIGHTS", OPIS); z = panel(B, d, 118, 172, Z0)
    for i, x in enumerate(X): lampka_oprawa(B, 118 + x, yl, z); ruch(f"PED_03_lens_{i + 6}", "TOP", 118 + x, yl, z + 5.6, soczewka(6.8, "PU_szklo_cz"))
    przel("TOP", "PIV_PED_24_control", 118 + 47, yl, z)
    # ---- 4, 5, 16: wycieraczki, światła rozpoznawcze, klucz sygnałowy
    d = Druk(172, 52, nr=3); d.ram(-83.5, -23.5, 83.5, 23.5); X = (-71, -47, -20, 3, 26, 49, 73); y0 = 1.5
    d.txt(-59, 19.3, "WIPERS", TYTUL); d.tytul(-29, 58, 19.3, "RECOGNITION LIGHTS"); d.lin(-34, -20, -34, 20); d.lin(61.5, -20, 61.5, 20)
    for x, t in zip(X, ("LEFT", "RIGHT", "UPPER", "RED", "GREEN", "AMBER")): d.txt(x, 13.4, "ON", STAN); d.txt(x, -12.2, "OFF" if x < -34 else "SIGNAL", STAN); d.txt(x, -18.4, t, OPIS)
    d.txt(X[6], 13.4, "SIGNAL", OPIS); d.txt(X[6], -12.2, "KEY", OPIS); z = panel(B, d, -118, 122, Z0)
    for n, x in zip(("PIV_PED_05_control_1", "PIV_PED_05_control_2", *[f"PIV_PED_04_control_{i}" for i in (1, 2, 3, 4)]), X): przel("TOP", n, -118 + x, 122 + y0, z)
    guzik("TOP", "PIV_PED_16_control", -118 + X[6], 122 + y0, z, 4.6, 6)
    # ---- 22, 25: flary pod jasnymi osłonami i pięć wyłączników wciskanych
    d = Druk(172, 52, nr=4); d.ram(-83.5, -23.5, 83.5, 23.5); X = (-69, -45, -18, 3.5, 25, 46.5, 68); d.txt(-57, 19.3, "FLARES", TYTUL); d.tytul(-28, 78, 19.3, "CIRCUIT BREAKERS"); d.lin(-31.5, -20, -31.5, 20)
    for x, t in zip(X, ("NO. 1", "NO. 2")): d.txt(x, 13.4, t, OPIS)
    for x, t in zip(X[2:], ("RELEASE", "LEFT", "RIGHT", "DIR.", "FLAP")): d.txt(x, -17, t, OPIS); d.txt(x, 13.4, "PUSH ON", STAN)
    for x, t in ((X[2], "FLARE"), ((X[3] + X[4]) / 2, "PITOT HEATER"), (X[5], "TORP."), (X[6], "WING")): d.txt(x, -11.2, t, OPIS)
    z = panel(B, d, 118, 122, Z0)
    for i, x in enumerate(X[:2]):
        x += 118; przel("TOP", f"PIV_PED_22_control_{i + 1}", x, 118, z, 11); uszy(B, x, 130, z, 15, 6); ruch(f"PIV_PED_22_guard_{i + 1}", "TOP", x, 130, z + 6, oslona(15, 27, 14, "PU_jasny"))
    for i, x in enumerate(X[2:]): guzik("TOP", f"PIV_PED_25_control_{i + 1}", 118 + x, 122 + y0, z)
    # ---- 20: sprzęgło autopilota, uchwyt T do wyciągania
    d = Druk(56, 96, nr=5); d.ram(-25.5, -45.5, 25.5, 45.5); d.txt(0, 39.5, "GYROPILOT", TYTUL); d.ram(-18, 1, 18, 35, 1.5); y0 = -20; d.txt(0, 27.8, "PULL|ON", OPIS); d.lin(-13, 18, 13, 18, 1.1); d.txt(0, 8.2, "PUSH|OFF", OPIS); z = panel(B, d, 0, 150, Z0)
    t = Bryla(); nakretka(t, 21, 0, 4); t.toczony("PU_nikiel", [(8, 4.9), (8, 13), (7.2, 13.8), (0, 13.8)], 32); B.dodaj(t, (0, 150 + y0, z))
    u = np.linspace(-1, 1, 17); b = Bryla().toczony("PU_nikiel", [(4.2, -24), (4.2, 13), (5.4, 16), (5.4, 22), (4, 24.4), (0, 25)], 28); b.toczony("PU_mosiadz", [(3, 24.2), (3, 25.2), (0, 25.4)], 20)
    b.rura("PU_bakelit", np.c_[u * 20, np.zeros(17), 19 - 2.2 * u ** 2], 4.1, 16)
    for i in (-1, 1): b.toczony("PU_bakelit", [(0, -4.9)] + [(4.9 * np.cos(a), 4.9 * np.sin(a)) for a in np.linspace(-1.5, 1.5, 13)] + [(0, 4.9)], 20, (i * 20.5, 0, 16.8), "x")
    ruch("PIV_PED_20_control", "TOP", 0, 150 + y0, z + 9, b)
    # ---- 7, 8, 17 i 27, 28, 21: śmigła; 6 światła przyrządów, 26 klapy
    def smiglo(cx, x7, x17, nr7, nr8, nr17, nazwa, d, z=None):
        ky = 6
        if z is None:
            d.txt(x7, 34.5, f"{nazwa} PROPELLER", TYTUL); d.txt(x7, ky + 14.6, "AUTOMATIC", OPIS); d.txt(x7, ky - 14.6, "MANUAL", OPIS); d.txt(x7 - 21, ky, "DEC.|R.P.M.", OPIS); d.txt(x7 + 21, ky, "INC.|R.P.M.", OPIS); d.txt(x7, -36, "CIRCUIT BREAKER", OPIS); return
        t = Bryla(); nakretka(t, 15, 0, 2.6); t.toczony("PU_nikiel", [(6.4, 3), (6.4, 5.2), (5.4, 6), (4, 6.2)], 32); t.toczony("PU_guma", [(4.4, 6), (3.2, 6.9), (0, 6.95)], 20); B.dodaj(t, (cx + x7, 51 + ky, z)); ruch(f"PIV_PED_{nr7}_control", "TOP", cx + x7, 51 + ky, z + OS_DZW, dzwigienka(21))
        guzik("TOP", f"PIV_PED_{nr8}_control", cx + x7, 51 - 23, z, 4.4, 4); ruch(f"PED_{nr8}", "TOP", cx + x7, 51 - 23, z + 2.5)
        t = Bryla(); t.toczony("PU_stal", [(9, 0), (9, 2), (8.2, 2.8), (7.4, 2.8), (7.4, 1)], 40); B.dodaj(t, (cx + x17, 51 - 4, z)); ruch(f"PIV_PED_{nr17}_control", "TOP", cx + x17, 51 - 4, z + 3, przycisk(7, 5, "PU_czerwony"))
        gy = 51 + 27; uszy(B, cx + x17, gy, z, 23, 6); b = oslona(23, 56, 9, "PU_jasny"); n = Druk(19, 21, nr=22 + (nr17 == "21")); n.ram(-8.6, -9.6, 8.6, 9.6, 1, .35); n.txt(0, 0, f"{nazwa}|PROP|FEATHER|LIFT GUARD|AND PUSH", 1.75); panel_uv(b, n.gotowe(), 0, -11.5, 9.05)
        b.toczony("PU_stal", [(6, 8.9), (6, 9.7), (5.2, 10), (4.6, 9.4)], 32, (0, -31, 0)); b.toczony("PU_czerwony", [(4.7, 9.1), (0, 9.4)], 28, (0, -31, 0))
        for i in (-1, 0, 1): b.wyciag("PU_stal", prost(4.2, 9, .8, 3, i * 6, -46.5), 8.8, 10.2, .4)
        ruch(f"PIV_PED_{nr17}_guard_1", "TOP", cx + x17, gy, z + 6, b)
    L_ = (-118, -4, 62, "07", "08", "17", "LEFT"); P_ = (118, 4, -62, "27", "28", "21", "RIGHT")
    d = Druk(172, 86, nr=6); d.ram(-83.5, -40.5, 83.5, 40.5); d.txt(-62, 30, "INSTRUMENT|LIGHTS", OPIS); d.txt(-62, 14.8, "ON", STAN); d.txt(-62, -14.6, "OFF", STAN); d.lin(45, -38, 45, 38); smiglo(*L_, d); z = panel(B, d, -118, 51, Z0)
    przel("TOP", "PIV_PED_06_control", -118 - 62, 51, z); smiglo(*L_, d, z)
    d = Druk(172, 86, nr=7); d.ram(-83.5, -40.5, 83.5, 40.5); d.lin(-45, -38, -45, 38); smiglo(*P_, d); z = panel(B, d, 118, 51, Z0); smiglo(*P_, d, z)
    d = Druk(36, 76, nr=24); d.ram(-16, -36, 16, 36, 1.5); d.txt(0, 29, "WING", OPIS); d.txt(0, 15.5, "UP", STAN); d.txt(12.4, 0, "OFF", 1.75); d.txt(0, -16, "DOWN", STAN); d.txt(0, -29, "FLAPS", OPIS); z = panel(B, d, 118 + 62, 51, z, 2.4); przel("TOP", "PIV_PED_26_control", 118 + 62, 51, z)
    # ---- 19: przelicznik torpedowy: jasność i wyłącznik
    d = Druk(56, 86, nr=8); d.ram(-25.5, -40.5, 25.5, 40.5); pokretlo(d, 0, 16.5, 12); d.txt(0, -8, "TORPEDO DIRECTOR", OPIS); d.txt(-17, -24, "ALT", OPIS); d.txt(17, -24, "ON", OPIS); z = panel(B, d, 0, 51, Z0); wal(B, 0, 67.5, z); ruch("PIV_PED_19_control", "TOP", 0, 67.5, z + 2.6, galka()); przel("TOP", "PIV_PED_19_switch", 0, 27, z)
    # ================= trzy osobne skrzynki stojące na górnym końcu pulpitu
    B.wyciag("PU_skrzynka", prost(436, 44, 1, 3, 0, 324), -3, 2, .5)      # blacha za skrzynkami, aż do tablicy
    # ---- 1: zapłon w jasnej skrzynce; po bokach tarczy lampki pod kapturkami
    B = skrzynka("ZAPLON", 0, 28); SY = 56
    pudlo(B, "PU_szary", 150, zaokr([(-6, 0), (112, 0), (112, -4), (-6, -4)], (1.4, 1.4, 0, 0)), 1.6); T = tyl("ZAPLON", 108)      # płyta czołowa, za nią węższe pudło z blachy
    pudlo(B, "PU_szary", 143, zaokr([(-3, -3.6), (108.5, -3.6), (108.5, T), (-3, tyl("ZAPLON", -3))], (0, 3, 0, 0)), 2.6)
    for i in (-1, 1):
        t = Bryla(); t.wyciag("PU_szary", prost(96, 9, 2, 4, 52, 13), 0, 1.2, .5)      # zakładka blachy z wkrętami na boku
        for y in (12, 52, 92): sruba(t, y, 13, 1.1, 2.1, 37 * y, "PU_nikiel")
        B.dodaj(bok(t, i, 71.5))
    for i in (-1, 1):
        for j in (-1, 1): sruba(B, i * 68, SY + j * 47, 0, 3, 30 + i * 40 + j * 15, "PU_nikiel"); sruba(B, i * 43, SY + j * 40, 0, 2.4, 70 + i * 20 + j * 35, "PU_nikiel")
        t = Bryla(); a = np.linspace(0, 1, 9); t.toczony("PU_nikiel", [(8.4, 0), (8.4, 1.6), (7.6, 2.2), (0, 2.2)], 32); P = [np.c_[8.2 * np.cos(k) * s, 8.2 * np.sin(k) * s, np.full(len(k), h)] for k in [np.radians(np.linspace(-12, 192, 20))] for s, h in ((1, 2), (1, 9), (.88, 12.6), (.6, 15), (.25, 16), (.02, 16.1))]; T = []
        for p, q in zip(P, P[1:]): T += [np.stack([p[:-1], p[1:], q[1:]], 1), np.stack([p[:-1], q[1:], q[:-1]], 1)]
        T = np.concatenate(T); t.tr("PU_bakelit", T); t.tr("PU_kremowy", (T * [.96, .96, 1] - [0, 0, .5])[:, ::-1]); t.toczony("PU_nikiel", [(1.6, 0), (1.6, 5), (0, 5)], 14, (0, 11, 3)); B.dodaj(t, (i * 62.5, SY, 0)); ruch(f"PED_01_light_{1 if i < 0 else 2}_lens", "ZAPLON", i * 62.5, SY - 1.5, 3, soczewka(4, "PU_szklo_ml", 1.2))
    d = Druk(96, 96, nr=9); d.txt(0, 35.5, "IGNITION", 4.4); d.txt(-20, 25.5, "LEFT", OPIS); d.txt(20, 25.5, "RIGHT", OPIS); ZX, ZY = 18, -4
    for zn in (-1, 1):
        for k, t in ((0, "OFF"), (42, "L"), (82, "R"), (122, "BOTH")):
            a = np.radians(k); s_, c_ = np.sin(a) * zn, -np.cos(a); x, y = zn * ZX + 22.5 * s_, ZY + 22.5 * c_; d.kreski(zn * ZX, ZY, 16.5, 18.8, [180 - zn * k], .6)
            d.txt(x + (1.2 * zn if t == "BOTH" else 0), y - (1 if t == "OFF" else 0) + (1.4 if t == "BOTH" else 0), t, OPIS)
    d.im = Image.fromarray(np.uint8((255 - np.asarray(d.im).astype(float)) * (.64, .64, .61))); uvd = d.gotowe(); a = np.linspace(0, 2 * np.pi, 65)[:-1]; K = np.c_[np.cos(a), np.sin(a)] * 46; T = np.stack([np.zeros((64, 2)), K, np.roll(K, -1, 0)], 1)
    B.tr("PU_napisy", np.concatenate([T + [0, SY], np.full((64, 3, 1), 4.)], 2), uv=np.stack([T[:, :, 0] / 96 + .5, .5 - T[:, :, 1] / 96], 2)); NAPISY.append((uvd[0], B.cz["PU_napisy"][-1][2]))
    B.toczony("PU_nikiel", [(50.5, 0), (50.5, 3.6), (49.6, 5.4), (47.8, 6.4), (46.2, 6), (45.6, 4)], 96, (0, SY, 0))
    for i, zn in ((1, -1), (2, 1)):
        t = Bryla(); t.toczony("PU_nikiel", [(7.2, 0), (7.2, 1.6), (6.4, 2.6), (0, 2.6)], 36); B.dodaj(t, (zn * ZX, SY + ZY, 4)); b = Bryla()
        w = [(5 * np.cos(x), 5 * np.sin(x)) for x in np.linspace(0, np.pi, 11)] + [(-3.1, -11), (-3.6, -14.2), (-2, -16), (2, -16), (3.6, -14.2), (3.1, -11)]
        b.wyciag("PU_nikiel", w, 2.4, 9.5, 1.4); b.wyciag("PU_czarna", prost(1.2, 9.5, .3, 3, cy=-9), 9.4, 9.62); b.toczony("PU_nikiel", [(2.4, 9.4), (2.4, 10.2), (1.6, 10.6), (0, 10.6)], 18); ruch(f"PIV_PED_01_control_{i}", "ZAPLON", zn * ZX, SY + ZY, 4, b)
    d = Druk(16.6, 16.6, (150, 26, 18), 10); d.txt(0, 0, "PULL|OFF", OPIS); uvp = d.gotowe(); b = Bryla(); r = 8.3
    b.toczony("PU_nikiel", [(4, -6), (4, 6)], 24); b.toczony("PU_czerwony", [(r * .8, 5), (r + .9, 6.4), (r + 1.2, 8), (r + 1.2, 11), (r + .7, 12), (r, 12.4), (0, 12.4)], 44); K = np.c_[np.cos(a), np.sin(a)] * r; T = np.stack([np.zeros((64, 2)), K, np.roll(K, -1, 0)], 1)
    b.tr("PU_napisy", np.concatenate([T, np.full((64, 3, 1), 12.45)], 2), uv=np.stack([T[:, :, 0] / 16.6 + .5, .5 - T[:, :, 1] / 16.6], 2)); NAPISY.append((uvp[0], b.cz["PU_napisy"][-1][2])); ruch("PIV_PED_01_pull", "ZAPLON", 0, SY + 7, 4, b)
    # ---- 2: nadajnik ATA: ciemna skrzynka ze ściętą górą na podstawie; pod nią wtyczka mikrofonu i klucz telegraficzny
    B = skrzynka("ATA", -146, 18); T = lambda y: tyl("ATA", y)
    pudlo(B, "PU_skrzynka", 100, [(-8, -16), (34, -16), (34, T(34)), (-8, T(-8))], 1.5); pudlo(B, "PU_skrzynka", 118, zaokr([(32, 0), (109.5, 0), (128, -25), (128, T(128)), (32, T(32))], (3, 6, 5, 0, 0)), 3.4)
    for i in (-1, 1):
        t = Bryla(); t.dodaj(zaluzja(5), (80, 30, 0)); [sruba(t, y, s, 0, 1.8, 41 * y) for y, s in ((44, 14), (44, 52), (112, 40))]; B.dodaj(bok(t, i, 59))
        B.wyciag("PU_skrzynka", prost(15, 13, 2, 4, i * 57, -2), -16, -13.4, .5); sruba(B, i * 60, -2, -13.5, 2.5, 60 + 40 * i, "PU_nikiel")      # łapy podstawy
    for i in (-1, 1): pudlo(B, "PU_skrzynka", 2.2, zaokr([(34, 1.3), (110.2, 1.3), (129.3, -24.4), (129.3, T(128)), (34, T(34))], (2, 6.4, 5.4, 0, 0)), .5, i * 57.6)       # zagięte brzegi pokrywy
    d = Druk(112, 72, nr=11, tlo=(38, 38, 37)); yd = 70
    for k, t in ((-45, "TONE"), (0, "CW"), (45, "VOICE")): d.kreski(-33, -2, 13, 16, [k], .8); d.txt(-33 + np.sign(k) * 15.5, 14 if k else 18.2, t, OPIS)
    d.luk(31, -3, 21, -80, 80, 6.5)
    for k, t in zip((-60, -20, 20, 60), "1234"): d.txt(31 + 17.7 * np.sin(np.radians(k)), -3 + 17.7 * np.cos(np.radians(k)), t, 3.6, TLO)
    d.txt(31, -23.5, "TRANSMITTER|SELECTOR", OPIS); d.txt(-18, -17, "TRANS.|POWER", OPIS); d.txt(-1, -3, "ON", STAN); d.txt(-1, -28, "OFF", STAN); d.txt(-38, -31.5, "MIC", OPIS); d.txt(24, -31.5, "KEY", OPIS); panel_uv(B, d.gotowe(), 0, yd, .06, 1)
    for x, y, n in ((-33, -2, 3), (31, -3, 1)): wal(B, x, yd + y, 0); ruch(f"PIV_PED_02_control_{n}", "ATA", x, yd + y, 2.6, galka_strzalka(13, 10, 13))
    przel("ATA", "PIV_PED_02_power", -1, yd - 16, 0)
    for i in (-1, 1):
        for y in (36.5, 104): sruba(B, i * 53, y, 0, 1.7, 30 + 47 * i + y)
    t = Bryla(); t.toczony("PU_nikiel", [(7, 0), (7, 3), (9, 4), (16, 7), (16.6, 8.4), (15.6, 9.8), (9, 11), (0, 11.4)], 40); t.dodaj(Bryla().wyciag("PU_jasny", prost(30, 7.5, .8, 3), 0, .5), (35, -8.5, 0))      # gałka i tabliczka na ściętej górze
    for i in (-1, 1): t.wyciag("PU_nikiel", prost(17, 9, 1.5, 4, i * 41, 9), 0, 3, .6); t.toczony("PU_stal", [(2, -8), (2, 8)], 12, (i * 41, 9, 3), "x")
    k = np.arctan2(23.5, 17); B.dodaj(pochyl(t, k), (0, 119.5, -13.2))
    t = Bryla(); t.toczony("PU_nikiel", [(6.4, 0), (6.4, 5), (8, 6), (8, 9), (6, 10)], 28); t.toczony("PU_bakelit", [(6, 10), (7, 12), (7, 34), (5.4, 39), (3.4, 40), (0, 40)], 28); B.dodaj(pochyl(t, -np.pi / 2, "dol"), (-38, 33, -7)); B.rura("PU_guma", krzywa([(-38, -5, -7), (-38, -12, -6), (-41, -15, 1), (-52, -13, 5), (-60, -4, -4), (-61, 4, -14)]), 2.6, 12)      # mikrofon
    t = Bryla(); t.toczony("PU_nikiel", [(8, 0), (8, 3), (19, 7), (20.5, 9), (20, 11.5), (15, 13)], 48); t.toczony("PU_bakelit", [(15, 13), (17, 15), (15.6, 20), (10, 25), (7, 32), (0, 33)], 44); B.dodaj(pochyl(t, -np.pi / 2, "dol"), (24, 35, -9))      # klucz telegraficzny
    # ---- 23: filtr pasma: wysoka skrzynka, u góry płytka z przełącznikiem, niżej gładka pokrywa; w lewym gniazdku wtyczka słuchawek
    B = skrzynka("FILTR", 146, 18); T = lambda y: tyl("FILTR", y)
    pudlo(B, "PU_skrzynka", 106, zaokr([(-8, -12), (166, -12), (166, T(166)), (-8, T(-8))], (0, 7, 0, 0)), 4.4); pudlo(B, "PU_skrzynka", 93, zaokr([(-8, 6), (86, 6), (86, -14), (-8, -14)], (0, 5, 0, 0)), 3)
    for i in (-1, 1):
        for y in (6, 74): sruba(B, i * 39, y, 5.9, 2.2, 53 * i + y, "PU_nikiel")      # pokrywa na czterech wkrętach
    t = Bryla(); t.dodaj(zaluzja(6, 22), (128, 36, 0)); [sruba(t, y, 24, 0, 1.8, 29 * y) for y in (8, 94, 156)]; B.dodaj(bok(t, -1, 53))
    d = Druk(92, 78, nr=12); d.ram(-43.5, -36.5, 43.5, 36.5, 1.5, .5); d.txt(-28, 31, "PHONES", OPIS); d.txt(28, 31, "PHONES", OPIS); d.txt(0, -31, "BEAM FILTER", TYTUL)
    for k, t in ((-45, "VOICE"), (0, "BOTH"), (45, "RANGE")): d.kreski(0, -13, 15, 18, [k], .8); d.txt(np.sign(k) * 20.5, 2.6, t, OPIS) if k else d.txt(0, 8.6, t, OPIS)
    B.wyciag("PU_plyta", prost(92, 78, 1.5, 4, 0, 126), -12, 0, .6); panel_uv(B, d.gotowe()[:1] + (90.4, 76.4), 0, 126, .05, 1); wal(B, 0, 113, 0); ruch("PIV_PED_23_control", "FILTR", 0, 113, 2.6, galka_strzalka(14, 11, 17))
    for i in (-1, 1):
        for y in (92, 160): sruba(B, i * 41, y, 0, 1.7, 40 + 30 * i + y)
        sruba(B, i * 50, 40, -12, 2.6, 25 * i, "PU_nikiel")
    wtyk(B, -31, 145, 0, [(-32, 141, 34), (-46, 130, 38), (-59, 104, 30), (-65, 66, 22), (-60, 30, 12), (-55, 6, 4), (-54, -4, -6)], 3.6); wtyk(B, 31, 145, 0)
    B.rura("PU_guma", krzywa([(50, 108, -34), (57, 106, -33), (65, 96, -31), (68, 78, -30), (67, 56, -30), (60, 46, -31), (50, 44, -32)]), 5, 16)
    for y in (108, 44): B.toczony("PU_nikiel", [(7.4, 52), (7.4, 57), (5.6, 58)], 24, (0, y, -34 if y > 50 else -32), "x")
    B = STALE["TOP"]

    # ================= płyta środkowa
    B = STALE["FACE"]; X9 = 175; PK = []
    for i, x in enumerate((-104, 0, 104)): daszek(B, x, 160, Z0); ruch(f"PED_18_light_{i + 1}_lens", "FACE", x, 158, Z0 + 2.5, soczewka(5, "PU_szklo_ml"))      # lampki podświetlenia płyty
    def jasn(y, g, dol, L, P):      # pokrętła na obu końcach rzędu
        for x, (t, u, n) in ((-X9, L), (X9, P)): (d.txt(x, g + 6.4, t, OPIS) if t else None); d.txt(x, g, "INCREASE", STAN); d.txt(x, dol, u, OPIS); pokretlo(d, x, y, 12, "OFF", "ON"); PK.append((n, x, y))
    d = Druk(418, 74, nr=13); d.ram(-206, -34, 206, 34); jasn(-3, 21.8, -28.6, ("LOWER", "PANEL LIGHTS", "PIV_PED_09_control"), ("UPPER", "PANEL LIGHTS", "PIV_PED_30_control")); XS = [-125 + 25 * i for i in range(11)]; S = 12.5
    for a, b_, t, y in ((0, 1, "LAND. LIGHTS", 29), (2, 4, "SECTION & FORMATION|LIGHTS", 26.8), (5, 5, "ANCHOR|LIGHTS", 26.8), (6, 7, "RUN. LIGHTS", 29), (8, 8, "AUTO|PILOT", 26.8), (9, 9, "BOMB|SIGHT", 26.8), (10, 10, "P. D. I.", 26.8)): d.txt((XS[a] + XS[b_]) / 2, y, t, 2.4)
    for i in (0, 2, 5, 6, 8, 9, 10, 11): x = -125 + 25 * i - S - (3 if i == 0 else 0); d.lin(x, -31, x, 31) if i in (0, 11) else d.lin(x, 13.5, x, 31)
    for i, g, dn in ((0, "UP", "DOWN"), (1, "UP", "DOWN"), (2, "BRT.", "DIM"), (3, "ON", "FLASH"), (4, "BRT.", "DIM"), (5, "ON", "OFF"), (6, "BRIGHT", "DIM"), (7, "BRIGHT", "DIM"), (8, "ON", "OFF")): d.txt(XS[i], 10.4, g, STAN); d.txt(XS[i], -20.6, dn, STAN)
    for i, t in ((0, "LEFT"), (1, "RIGHT"), (6, "WING"), (7, "TAIL")): d.txt(XS[i], 20 if i < 2 else 20, t, 2.4)
    for i in (0, 1): d.txt(XS[i] - 10.4, -4.5, "OFF", 1.75)
    z = panel(B, d, 0, 106, Z0)
    for i in range(9): przel("FACE", f"PIV_PED_18_control_{i + 1}" if i < 8 else "PIV_PED_29_control", XS[i], 106 - 4.5, z); sruba(B, XS[i], 106 - 28, z, 2.2, 20 + 47 * i, "PU_nikiel")
    for i in (9, 10):      # zaślepki po przełącznikach celownika i P.D.I.
        B.wyciag("PU_skrzynka", prost(17, 48, 1, 4, XS[i], 106 - 9), z, z + 1.6, .4)
        for j in (-1, 1): sruba(B, XS[i], 106 - 9 + j * 18.5, z + 1.5, 2.4, 30 * i + 50 * j, "PU_nikiel")
    for n, x, y in PK: wal(B, x, 106 + y, z); ruch(n, "FACE", x, 106 + y, z + 2.6, galka())
    PK = []; d = Druk(418, 60, nr=14); d.ram(-206, -27, 206, 27); jasn(-1, 23.6, -23.8, ("", "PILOT SPOTLIGHT", "PIV_PED_11_control"), ("", "CO-PILOT SPOTLIGHT", "PIV_PED_31_control")); XG = 122; XB = [-81 + 27 * i for i in range(7)]
    for x in (-XG, XG): d.txt(x, 21.5, "UTILITY", OPIS); d.txt(x, -23.4, "RECEPTACLE", OPIS)
    d.tytul(XB[1] - 11, XB[5] + 11, 23.2, "ON - CIRCUIT BREAKERS - ON", OPIS); [d.lin(XB[i] - 13.5, -23, XB[i] - 13.5, 18 if 1 < i < 6 else 23) for i in range(1, 7)]
    for x, a, b_ in zip(XB, ("UTILITY", "LAND.", "EXT.", "PANEL", "PILOT'S", "TORP.", "UTILITY"), ("", "LIGHTS", "LIGHTS", "LIGHTS", "INDICATORS", "LEADS", "")): d.txt(x, 16.5, a, 2.4); d.txt(x, -18, b_, 2.4) if b_ else (d.txt(x, 12, "ON", STAN), d.txt(x, -16, "OFF", STAN))
    z = panel(B, d, 0, 36, Z0)
    for n, x in zip(["PIV_PED_10_switch_1"] + [f"PIV_PED_12_control_{i}" for i in range(1, 6)] + ["PIV_PED_10_switch_2"], XB): przel("FACE", n, x, 36 - 2, z)
    for x, k in ((-XG, 218), (XG, -32)):
        gniazdo(B, x, 36 - 1, z, 11); B.dodaj(pokrywa(11, k), (x, 36 - 1, z)); lancuszek(B, (x + np.sign(x) * 6, 46.5, z + 12), (x + np.sign(x) * 15.5, 36, z + 1), 7, -5); sruba(B, x + np.sign(x) * 16.5, 36, z, 2, 20)
    for n, x, y in PK: wal(B, x, 36 + y, z); ruch(n, "FACE", x, 36 + y, z + 2.6, galka())

    # ================= płyta dolna: uzbrojenie na skrajach, interkom w środku
    B = STALE["LOWER"]; YK = 28
    for x0, naz, nr, k in ((-176, "TORPEDO", "13", 180), (176, "BOMB", "32", 8)):
        d = Druk(72, 138, nr=15 + (x0 > 0)); d.ram(-33.5, -66.5, 33.5, 66.5); d.txt(0, 58, f"{naz}|FIRING KEY", TYTUL)
        if x0 < 0: d.txt(-15, -53.5, "LEFT", OPIS); d.txt(15, -53.5, "RIGHT", OPIS); d.txt(0, -60.5, "TORP. RELEASE", TYTUL)
        else: d.txt(0, -1, "TORP. CAMERA", TYTUL); d.txt(0, -15.5, "ON", STAN); d.txt(0, -47.5, "OFF", STAN)
        z = panel(B, d, x0, 74, Z0); gniazdo(B, x0, 74 + YK, z, 13); ruch(f"PED_{nr}", "LOWER", x0, 74 + YK, z + 8)
        n = Druk(21, 8.6, (150, 26, 18), 17 + (x0 > 0)); n.txt(0, 0, naz, OPIS); b = pokrywa(13, k); lancuszek(b, (11, 9, 12), (25, 6, 8), 8, 4); t = Bryla(); t.wyciag("PU_czerwony", prost(22.5, 9, 2, 5), 0, .9, .25, True); panel_uv(t, n.gotowe(), 0, 0, .92); b.dodaj(t, (22, -8, 5), -78); ruch(f"PIV_PED_{nr}_klucz", "LOWER", x0, 74 + YK, z, b)
        if x0 < 0:
            for i, x in ((1, x0 - 15), (2, x0 + 15)):
                B.wyciag("PU_skrzynka", prost(24, 48, 1.5, 4, x, 74 - 19), z, z + 1.2, .4); przel("LOWER", f"PIV_PED_14_control_{i}", x, 74 - 22, z + 1, 11); uszy(B, x, 74 - 6, z + 1, 16, 6); ruch(f"PIV_PED_14_guard_{i}", "LOWER", x, 74 - 6, z + 7, oslona(16, 32, 14, "PU_jasny"))
                for j in (8, -40): sruba(B, x, 74 + j, z + (1 if j < 0 else 0), 2, 40 * i + j, "PU_nikiel")
        else:
            przel("LOWER", "PIV_PED_33_control", x0, 74 - 32, z)
            for j in (-8.6, -56): sruba(B, x0, 74 + j, z, 2.2, 50 + j, "PU_nikiel")
    # ---- 15: interkom pilotów: tabele położeń, suwak 1–4, RECEIVER B, wywołanie radiooperatora, głośność
    d = Druk(272, 138, nr=19); WI, IS = "INTRA-SQUADRON|SET", "INTRA-SQUADRON|RECEIVER"
    for zn, t, mic in ((-1, "1ST PILOT", (WI, "ICS", "ICS", "ICS")), (1, "2ND PILOT", ("ICS", WI, "ICS", "ICS"))):
        c = zn * 79; L, P, K1, K2, Y = c - 50, c + 50, c - 41, c + 4.5, (62, 53, 46.5, 37, 27.5, 18, 8.5); d.ram(L - 1.8, Y[6] - 1.8, P + 1.8, Y[0] + 1.8, 1, .9); d.ram(L, Y[6], P, Y[0], .6, .5); d.txt(c, 57.5, t, 4.2); d.txt((K1 + K2) / 2, 49.75, "MIC. & PHONE NO. 1", 2.4); d.txt((K2 + P) / 2, 49.75, "PHONE NO. 2", 2.4)
        for y in Y[1:6]: d.lin(L, y, P, y, .5)
        d.lin(K1, Y[6], K1, Y[2], .5); d.lin(K2, Y[6], K2, Y[1], .5)
        for i in range(4):
            y = (Y[2 + i] + Y[3 + i]) / 2; d.txt(L + 4.5, y, str(i + 1), 4.2)
            for x, s in (((K1 + K2) / 2, mic[i]), ((K2 + P) / 2, IS if i < 3 else "ICS")): d.txt(x, y, s, 4.2 if s == "ICS" else 2.1)
        x, y, r = zn * 100, -24, 20.5; d.luk(x, y, r, -62, 58, .8); a = np.radians(62); q = np.array([x + r * np.sin(a), y + r * np.cos(a)]); s_ = np.array([np.cos(a), -np.sin(a)]); n = np.array([np.sin(a), np.cos(a)]); d.d.polygon([d.p(*(q + 2.5 * s_)), d.p(*(q - 2 * s_ + 1.9 * n)), d.p(*(q - 2 * s_ - 1.9 * n))], FARBA); d.txt(x, -49, "INCREASE VOLUME", OPIS)
    YS = (50, 26.5, 3, -20.5)      # niżej zasłania je obudowa trymerów
    for i, y in enumerate(YS): d.txt(-20, y, str(i + 1), 4.2); d.txt(20, y, str(i + 1), 4.2)
    d.txt(-52, 0.5, "RECEIVER B", OPIS); d.txt(-67.5, -14, "IN", OPIS); d.txt(-35, -14, "OUT", OPIS); d.txt(-52, -29, "POS. 1-2-3 ONLY", STAN); d.txt(52, 0.5, "RADIOMAN RECALL", OPIS); z = panel(B, d, 0, 74, Z0)
    for i, x in ((1, -100), (2, 100)): wal(B, x, 50, z); ruch(f"PIV_PED_15_control_{i}", "LOWER", x, 50, z + 2.6, galka(13, 16))
    przel("LOWER", "PIV_PED_15_receiver", -52, 60, z)
    t = Bryla(); nakretka(t, 17, 0, 2.8); t.toczony("PU_nikiel", [(7.4, 3.6), (7.4, 5), (6.8, 5.6), (5.4, 5.6)], 32); B.dodaj(t, (52, 60, z)); ruch("PIV_PED_15_button", "LOWER", 52, 60, z + 4.5, soczewka(5.2, "PU_szklo_cz", .7))
    B.wyciag("PU_otwor", prost(20, 104, 1, 3, 0, 88.75), z, z + .3)
    for i in (-1, 1): B.wyciag("PU_stal", prost(5.5, 106, 1, 3, i * 11, 88.75), z, z + 4.4, .8); B.wyciag("PU_stal", prost(27.5, 3.5, 1, 3, 0, 88.75 + i * 53), z, z + 4.6, .8)
    B.wyciag("PU_nikiel", prost(3, 100, 1, 3, 0, 88.75), z, z + 1.4, .4); b = Bryla(); b.wyciag("PU_stal", prost(20, 24, 1, 3), 4.6, 6.4, .4, True); b.wyciag("PU_bakelit", prost(17, 21, 3, 6), 6.2, 19, 2.6)
    for i in range(5): b.wyciag("PU_bakelit", prost(13, 1.5, .4, 3, 0, -6 + 3 * i), 18.6, 19.8, .3)
    ruch("PIV_PED_15_slide", "LOWER", 0, 74 + YS[0], z, b)

    # ================= pasek pod tablicą pilota (rys. 15 poz. 22 i 24)
    B = STALE["TAB"]; d = Druk(150, 58, nr=21); d.ram(-72, -26, 72, 26); d.lin(6, -23, 6, 23); d.txt(-33, 20.5, "BOMB BAY DOORS", TYTUL); d.txt(40, 20.5, "BOMB JETTISON", TYTUL)
    px, py = -33, -15; d.luk(px, py, 27, -46, 46); d.kreski(px, py, 25, 29, (-38, 38), .8); d.txt(px - 21, py + 27.5, "NORMAL", OPIS); d.txt(px + 23, py + 27.5, "EMERG.", OPIS); d.txt(40, -20.5, "PULL TO RELEASE", OPIS)
    cx, cy = 40, -1; z = panel(B, d, cx, cy, -.2, 2.4)
    t = Bryla(); nakretka(t, 13, 0, 3); B.dodaj(t, (cx + px, cy + py, z)); b = Bryla(); b.toczony("PU_nikiel", [(5.4, 3.6), (5.4, 9), (4.6, 10), (0, 10)], 28)
    b.wyciag("PU_nikiel", [(-3.6, 0), (3.6, 0), (2.6, 23), (-2.6, 23)], 4.4, 7.4, .7, True); b.toczony("PU_nikiel", [(2, 5), (2, 13)], 16, (0, 21, 0)); r = 6.6
    b.toczony("PU_czerwony", [(r * np.cos(a), 17 + r * np.sin(a)) for a in np.linspace(-1.25, np.pi / 2, 16)], 28, (0, 21, 0)); ruch("PIV_INST_22_dzwignia", "TAB", cx + px, cy + py, z, b)
    t = Bryla(); nakretka(t, 15, 0, 2.6); t.toczony("PU_nikiel", [(6, 3.4), (6, 7), (5.2, 7.8), (0, 7.8)], 28); B.dodaj(t, (cx + 40, cy + 1, z)); b = Bryla().toczony("PU_nikiel", [(2.8, -34), (2.8, 12), (4.4, 14), (4.4, 18)], 22); u = np.linspace(-1, 1, 21)
    b.rura("PU_czerwony", np.c_[u * 22, 0 * u, 20 - 3 * u ** 2], 4.4, 18)
    for i in (-1, 1): b.toczony("PU_czerwony", [(4.4 * np.cos(a), 4.4 * np.sin(a)) for a in np.linspace(-np.pi / 2, np.pi / 2, 13)], 18, (i * 22, 0, 17), "x")
    ruch("PIV_INST_24_uchwyt", "TAB", cx + 40, cy + 1, z, b)

def pokretlo(d, x, y, r, a="OFF", b="BRT"):
    """podziałka pokrętła: od −135° do +135°, współśrodkowa z gałką"""
    d.luk(x, y, r * 1.45, -135, 135, .5); d.kreski(x, y, r * 1.45, r * 1.68, np.arange(-135, 136, 27), .6); d.txt(x - r * 1.05 - 3, y - r * 1.36 - 1.2, a, STAN); d.txt(x + r * 1.05 + 3, y - r * 1.36 - 1.2, b, STAN)
def wal(b, x, y, z): b.toczony("PU_stal", [(6.5, 0), (6.5, 1.2), (4, 1.6), (4, 3.4)], 24, (x, y, z))


# ------------------------------------------------------------------ czyszczenie kokpitu GPT i zapis
def uklad(pl):
    o, y, z = PLYTY[pl]; y, z = np.array(y, float), np.array(z, float); z /= np.linalg.norm(z); y -= z * (y @ z); y /= np.linalg.norm(y); M = np.eye(4); M[:3, 0], M[:3, 1], M[:3, 2], M[:3, 3] = np.cross(y, z), y, z, o; return M

def oczysc(plik):
    """usuwa stary osprzęt pulpitu z KOKPIT_1_0.glb"""
    z = Glb(plik); g = z.g; N = g["nodes"]; nr = {n["name"]: i for i, n in enumerate(N)}
    if "PED_01" not in nr: print("KOKPIT_1_0.glb: osprzęt pulpitu już usunięty"); return
    rodzic = {c: i for i, n in enumerate(N) for c in n.get("children", [])}; precz = set()
    def zbierz(i):
        precz.add(i)
        for c in N[i].get("children", []): zbierz(c)
    for pl in ("PED_TOP", "PED_FACE", "PED_LOWER"):
        for c in N[nr[pl]].get("children", []): zbierz(c)
        N[nr[pl]].pop("children", None)
    for k in ("PIV_INST_22_visual_handle", "PIV_INST_24_visual_handle"): zbierz(nr[k]); N[rodzic[nr[k]]]["children"].remove(nr[k])
    w = Pisarz(); typ = {k: a["type"] for k, a in enumerate(g["accessors"])}; norm = {k: a.get("normalized", False) for k, a in enumerate(g["accessors"])}
    uzyte = {}; ile = 0
    ODWR = {pl: np.linalg.inv(uklad(pl)) for pl in PLYTY}; BOX = {"TOP": (-224, 224, 3, 322, 1.2, 95), "FACE": (-224, 224, 7, 194, .5, 60), "LOWER": (-224, 224, -9, 146, .5, 90), "TAB": (-35.5, 175, -40, 30, -.8, 40)}
    for i, n in enumerate(N):
        if i in precz or "mesh" not in n or n["mesh"] in uzyte: continue
        uzyte[n["mesh"]] = 1; nowe = []
        for q in g["meshes"][n["mesh"]]["primitives"]:
            at = {k: z.akc(a) for k, a in q["attributes"].items()}; I = z.akc(q["indices"]).reshape(-1, 3).astype(np.int64); m = g["materials"][q["material"]]["name"]
            if n["name"] in ("KOKPIT_BAZA", "KOKPIT_DETAL"):
                P = at["POSITION"].astype(float); won = np.zeros(len(I), bool)
                for pl, bx in BOX.items():
                    L = (P @ ODWR[pl][:3, :3].T + ODWR[pl][:3, 3]) * 1000; C = L[I].mean(1); wsr = np.flatnonzero((C[:, 0] > bx[0]) & (C[:, 0] < bx[1]) & (C[:, 1] > bx[2] - 8) & (C[:, 1] < bx[3] + 8) & (C[:, 2] > bx[4] - 6) & (C[:, 2] < bx[5]) & ~won)
                    if not len(wsr): continue
                    l = czesci_spojne(P, I[wsr])
                    for j in np.unique(l):
                        t = wsr[l == j]; Q = L[I[t]].reshape(-1, 3); a, b = Q.min(0), Q.max(0)
                        if pl == "LOWER" and m in ("KP_rubber", "KP_plate") and a[2] > 70 and b[2] < 90 and min(abs(a[0]), abs(b[0])) > 155: won[t] = True; continue   # tabliczki L/R wiszące przed płytą
                        duza = b[0] - a[0] > 406 and b[2] < 6.1 and m not in ("MAT_INT_ObrysKremowy", "MAT_INT_Tabliczka")
                        if duza or m in ("KP_rail", "KP_enamel", "KP_cast", "KP_alloy") or min(abs(a[0]), abs(b[0])) > 213 and m.startswith("KP_") or pl == "LOWER" and m.startswith("KP_") and b[1] < 60 and max(-a[0], b[0]) < 95 or pl == "TAB" and (m.startswith("KP_") or b[0] - a[0] > 75): continue
                        if a[0] >= bx[0] and b[0] <= bx[1] and (a[2] >= bx[4] - 1.8 or m == "KP_gun" and (b - a)[0] < 12 and a[2] > -8) and (a[1] >= bx[2] - 4 or pl == "LOWER"): won[t] = True
                ile += int(won.sum()); I = I[~won]
            if not len(I): continue
            _, J, inne = zwin(at["POSITION"], I, at); pr = {"attributes": {k: w.tab(inne[k], typ[a], norm=norm[a]) for k, a in q["attributes"].items()}, "material": q["material"]}
            pr["indices"] = w.tab(J.ravel().astype(np.uint16 if len(inne["POSITION"]) < 65536 else np.uint32), "SCALAR", 34963); nowe.append(pr)
        g["meshes"][n["mesh"]]["primitives"] = nowe
    # węzły i siatki bez usuniętych
    mapa = {}; 
    for i in range(len(N)):
        if i not in precz: mapa[i] = len(mapa)
    ms = sorted(uzyte); mm = {k: j for j, k in enumerate(ms)}; g["meshes"] = [g["meshes"][k] for k in ms]; g["nodes"] = [N[i] for i in mapa]
    for n in g["nodes"]:
        if "children" in n: n["children"] = [mapa[c] for c in n["children"] if c in mapa] or n.pop("children") and None
        if n.get("children", 1) is None: n.pop("children")
        if "mesh" in n: n["mesh"] = mm[n["mesh"]]
    for s in g["scenes"]: s["nodes"] = [mapa[i] for i in s["nodes"] if i in mapa]
    for i, im in enumerate(g.get("images", [])): im["bufferView"] = w.bajty(z.obraz(i))
    w.zapisz(g, plik); print(f"KOKPIT_1_0.glb: usunięte węzły {len(precz)}, trójkąty z brył zbiorczych {ile}")

def faktura(n=256):
    """bezszwowa mapa normalnych: drobna marszczona farba"""
    r = np.random.default_rng(3); f = np.fft.fftfreq(n) * n; k = np.hypot(*np.meshgrid(f, f)); h = np.real(np.fft.ifft2(np.fft.fft2(r.normal(size=(n, n))) * np.exp(-((k - 26) / 11) ** 2))); h /= h.std()
    dx, dy = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * .34, (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * .34; v = np.dstack([-dx, dy, np.ones_like(h)]); v /= np.linalg.norm(v, axis=2)[:, :, None]; return Image.fromarray(np.uint8(v * 127.5 + 127.5))

def spakuj():
    kol = sorted(range(len(ATLAS)), key=lambda i: -ATLAS[i][0].height); W = 4096; x = y = rz = 0; poz = {}
    for i in kol:
        im = ATLAS[i][0]
        if x + im.width > W: x, y, rz = 0, y + rz + 8, 0
        poz[i] = (x, y); x += im.width + 8; rz = max(rz, im.height)
    H = 4 * -(-(y + rz) // 4); A = Image.new("RGB", (W, H), TLO)
    for i, (x, y) in poz.items(): im, uv = ATLAS[i]; A.paste(im, (x, y)); uv[:] = (x / W, y / H, im.width / W, im.height / H)
    for uv, U in NAPISY: U[:] = U * uv[2:] + uv[:2]
    print("atlas", A.size); return A

def swiat(b, M):
    """trójkąty bryły w metrach, w układzie modelu"""
    L = [x[0] for l in b.cz.values() for x in l]; return np.concatenate(L) / 1000 @ M[:3, :3].T + M[:3, 3] if L else np.zeros((0, 3, 3))
def otoczenie(kat):
    """nieruchome wnętrze kokpitu, które też rzuca cień na osprzęt"""
    z = Glb(os.path.join(kat, "KOKPIT_1_0.glb")); w = []
    for n in z.g["nodes"]:
        if n["name"] not in ("KOKPIT_BAZA", "KOKPIT_DETAL"): continue
        M = macierz(n)
        for q in z.g["meshes"][n["mesh"]]["primitives"]: P = z.akc(q["attributes"]["POSITION"]).astype(float) @ M[:3, :3].T + M[:3, 3]; w.append(P[z.akc(q["indices"]).reshape(-1, 3).astype(int)])
    return np.concatenate(w)

def zapisz_osprzet(kat, nazwa, prefiks):
    """STALE, RUCH i napisy → <nazwa>.glb (także dla tablicy: tablica_3d.py); wykończenie farb: wykonczenie.py"""
    A = spakuj(); w = Pisarz(); lin = lambda c, k=1: [round((v / 255) ** 2.2 * k, 5) for v in c] + [1]
    wezly = [(f"{prefiks}_{pl}", uklad(pl), b, True) for pl, b in STALE.items() if b.cz]
    for n, (pl, p, b) in RUCH.items(): T = np.eye(4); T[:3, 3] = np.array(p) / 1000; wezly.append((n, uklad(pl) @ T, b, False))
    pr = WY.Promienie(np.concatenate([swiat(b, M) for _, M, b, _ in wezly if b] + [otoczenie(kat)]))
    # napisy: cienie, brud i przetarcia wprost w teksturze
    nap = [(x[0] / 1000 @ M[:3, :3].T + M[:3, 3], x[2]) for _, M, b, _ in wezly if b for x in b.cz.get("PU_napisy", [])]
    galki = [(M[:3, 3], min(.016, np.abs(np.concatenate([x[0] for x in b.cz["PU_bakelit"]])[:, :, :2]).max() / 1000)) for _, M, b, st in wezly if b and not st and "PU_bakelit" in b.cz]
    wkrety = [(M[:3, :3] @ (np.array(o) / 1000) + M[:3, 3], 0) for _, M, b, st in wezly if b and st for o in b.wkrety]
    A, orm = WY.atlas(A, nap, pr, galki, wkrety, PX); fakt = faktura(); kk, ko, kn = WY.kafelek(fakt)
    def obraz(im, f_, nm, **k): f = io.BytesIO(); im.save(f, f_, **k); return {"bufferView": w.bajty(f.getvalue()), "mimeType": f"image/{f_.lower()}", "name": nm}
    g = {"asset": {"version": "2.0", "generator": f"{nazwa}"}, "scene": 0, "scenes": [{"nodes": []}], "nodes": [], "meshes": [], "materials": [],
         "images": [obraz(A, "JPEG", "napisy", quality=93, subsampling=0), obraz(orm, "JPEG", "napisy_orm", quality=88), obraz(WY.normalne_atlasu(*A.size, fakt), "JPEG", "napisy_norm", quality=72, subsampling=0),
                    obraz(WY.obraz(kk), "JPEG", "farba", quality=90, subsampling=0), obraz(WY.obraz(ko), "JPEG", "farba_orm", quality=88), obraz(Image.fromarray(kn), "PNG", "faktura")],
         "samplers": [{"magFilter": 9729, "minFilter": 9987}], "textures": [{"source": i, "sampler": 0} for i in range(6)]}
    nm = {}; suma = 0
    def material(n):
        """kolor rozjaśniony o WY.zapas: resztę oddaje kolor wierzchołków, dzięki temu krawędzie mogą być jaśniejsze od lakieru"""
        if n in nm: return nm[n]
        m = MATY[n]; nm[n] = len(g["materials"])
        if m is None: q = {"pbrMetallicRoughness": {"baseColorTexture": {"index": 0}, "metallicRoughnessTexture": {"index": 1}}, "normalTexture": {"index": 2, "scale": .35}}
        else:
            q = {"pbrMetallicRoughness": {"baseColorFactor": lin(m[0], WY.zapas(lin(m[0])[:3]) if m[3] or n in LAKIER else 1), "metallicFactor": m[1], "roughnessFactor": m[2]}}
            if m[3]: q["pbrMetallicRoughness"].update(baseColorTexture={"index": 3}, metallicRoughnessTexture={"index": 4}, roughnessFactor=m[2] * 1.12); q["normalTexture"] = {"index": 5, "scale": .6}
        g["materials"].append({"name": n, **q}); return nm[n]
    def wezel(nazwa, M, b, staly):
        nonlocal suma; n = {"name": nazwa, "matrix": M.T.ravel().tolist()}
        if b and b.cz:
            czesci = []
            for m, l in b.cz.items():
                T, V, C = np.concatenate([x[0] for x in l]), np.concatenate([x[1] for x in l]), None
                if m != "PU_napisy" and not m.startswith("PU_szklo"): T, V, C = WY.wierzcholki(T, V, M, pr, lin(MATY[m][0])[:3] if MATY[m][3] or m in LAKIER else None, staly)
                T, N = T.reshape(-1, 3), V.reshape(-1, 3); at = {"POSITION": (T / 1000).astype(np.float32), "NORMAL": N.astype(np.float32)}; suma += len(T) // 3
                if m == "PU_napisy": at["TEXCOORD_0"] = np.concatenate([x[2] for x in l]).reshape(-1, 2).astype(np.float32)
                elif MATY[m][3]:      # rzut z najbliższej osi
                    F = np.abs(np.repeat(np.cross(T[1::3] - T[::3], T[2::3] - T[::3]), 3, 0)).argmax(1); at["TEXCOORD_0"] = (np.where((F == 0)[:, None], T[:, [1, 2]], np.where((F == 1)[:, None], T[:, [0, 2]], T[:, [0, 1]])) / WY.KAFEL).astype(np.float32)
                if C is not None: at["COLOR_0"] = np.c_[np.repeat(np.rint(np.clip(C.ravel(), 0, 1) * 255)[:, None], 3, 1), np.full(len(T), 255)].astype(np.uint8)
                K = np.concatenate(list(at.values()), 1); _, i0, inv = np.unique(np.round(K, 6), axis=0, return_index=True, return_inverse=True); typ = {"TEXCOORD_0": "VEC2", "COLOR_0": "VEC4"}
                czesci.append({"attributes": {k: w.tab(v[i0], typ.get(k, "VEC3"), norm=k == "COLOR_0") for k, v in at.items()}, "indices": w.tab(inv.ravel().astype(np.uint16 if len(i0) < 65536 else np.uint32), "SCALAR", 34963), "material": material(m)})
            g["meshes"].append({"name": nazwa, "primitives": czesci}); n["mesh"] = len(g["meshes"]) - 1
        g["scenes"][0]["nodes"].append(len(g["nodes"])); g["nodes"].append(n)
    for q in wezly: wezel(*q)
    nr = {n["name"]: i for i, n in enumerate(g["nodes"])}; T = lambda n: np.array(n["matrix"]).reshape(4, 4).T
    for d, r in RODZIC.items():      # części, które ruszają się razem z inną (przycisk na wolancie)
        D, R = g["nodes"][nr[d]], g["nodes"][nr[r]]; D["matrix"] = (np.linalg.inv(T(R)) @ T(D)).T.ravel().tolist(); R.setdefault("children", []).append(nr[d]); g["scenes"][0]["nodes"].remove(nr[d])
    w.zapisz(g, os.path.join(kat, f"{nazwa}.glb")); print(f"{nazwa}.glb: węzłów {len(g['nodes'])}, trójkątów {suma}")


def main(kat): oczysc(os.path.join(kat, "KOKPIT_1_0.glb")); pulpit(); zapisz_osprzet(kat, "PULPIT", "PULPIT")


if __name__ == "__main__":
    main(sys.argv[1])
