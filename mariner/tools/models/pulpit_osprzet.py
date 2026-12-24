"""Osprzęt pulpitu pilotów od nowa: jeden standard gałek, dźwigienek, nakrętek, osłon, lampek i napisów (uwagi usera 2026-12-24).

Pulpit GPT miał wielokątne nakrętki i gałki, uchwyty przecinające napisy, puste pierścienie, tabliczki zasłonięte przez dźwigienki i trzy różne
style liter. Skrypt usuwa z KOKPIT_1_0.glb wszystko, co leży na trzech płytach pulpitu (zostają płyty, boki, obudowa trymerów), oraz stare klocki
INST_22 i INST_24 na tablicy, i tworzy PULPIT.glb: panele z sitodrukiem (napisy, ramki i podziałki w jednej teksturze) i ruchome części.

Wzór: AN 01-35ED-1, rys. 16 (pulpit) i 15 (dźwignia drzwi komór 22, uchwyt zrzutu 24). Lista odstępstw i wartości zgadniętych: docs/PULPIT.md.
Układ ruchomych węzłów PIV_*: X w prawo, Y w górę płyty, Z od płyty do pilota; dźwigienka w spoczynku stoi wzdłuż Z (Kokpit.Dzw), osłona
zwisa od zawiasu w −Y (Kokpit.Oslona).

Użycie: python pulpit_osprzet.py <katalog assets/kokpit>      (po kokpit_1_0.py i kokpit_1_0_ruchome.py; drugie uruchomienie zmienia tylko PULPIT.glb)
"""
import io, os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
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
    "PU_nikiel": ((176, 174, 168), .9, .34, False), "PU_stal": ((96, 97, 97), .85, .45, False), "PU_alu": ((138, 140, 140), .75, .5, False),
    "PU_mosiadz": ((168, 134, 70), .85, .4, False), "PU_guma": ((14, 14, 14), 0, .85, False), "PU_czerwony": ((150, 26, 18), 0, .45, False),
    "PU_kremowy": ((226, 221, 200), 0, .6, False), "PU_szklo_cz": ((120, 10, 8), 0, .12, False), "PU_szklo_bu": ((170, 92, 12), 0, .12, False),
    "PU_szklo_zi": ((20, 96, 34), 0, .12, False), "PU_otwor": ((4, 4, 4), 0, .95, False), "PU_napisy": None}


# ------------------------------------------------------------------ bryły (milimetry, układ płyty)
class Bryla:
    """Trójkąty według materiału; normalne z kąta załamania, więc wałki są gładkie, a krawędzie ostre."""
    def __init__(s): s.cz = {}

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
    t.dodaj(c); b.dodaj(t, (x, y, z), kat)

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

def klucz(napis_uv, r=9.4):
    """wtykany klucz odpalania: mosiężny kołnierz, karbowana bakelitowa główka z uchem, łańcuszek i czerwona blaszka z napisem; zero = dno gniazda"""
    b = Bryla(); f = lambda a, rr, z: 1 - (.05 * (1 - abs(np.cos(a * 9)) ** .7) if 14.2 < z < 25 and rr > r * .8 else 0)
    b.toczony("PU_mosiadz", [(r, 5.5), (r, 11.5), (r * 1.22, 11.8), (r * 1.22, 13), (r * 1.1, 13.5)], 40)
    b.toczony("PU_bakelit", [(r * 1.08, 13.4), (r * 1.08, 14.4), (r * 1.08, 24.6), (r, 26), (r * .8, 26.6), (0, 26.8)], 108, fala=f)
    b.wyciag("PU_kremowy", prost(1.6, r * 1.3, .4, 3), 26.6, 26.95)
    a = np.linspace(0, 2 * np.pi, 25); w_ = Bryla(); w_.rura("PU_nikiel", np.c_[np.zeros(25), 10.6 + 3.2 * np.cos(a) * -1, 20 + 3.2 * np.sin(a)] * [1, -1, 1], .7, 8)
    # łańcuszek z ogniw: od ucha do blaszki; całość wisi z boku, żeby nie zasłaniać napisów pod gniazdem
    L = np.array([[0, -13.5, 19], [1, -16, 16], [1.6, -18, 12.5]])
    for i, (p, q) in enumerate(zip(L, L[1:])):
        d = (q - p) / np.linalg.norm(q - p); w = np.cross(d, [0, 0, 1.] if i % 2 else [1., 0, 0]); w /= np.linalg.norm(w); m = (p + q) / 2
        w_.rura("PU_nikiel", m + np.outer(np.cos(a), d) * 2.7 + np.outer(np.sin(a), w) * 1.3, .45, 6)
    t = Bryla(); t.wyciag("PU_czerwony", prost(22.5, 9, 2, 5), 0, .9, .25, True); panel_uv(t, napis_uv, 0, 0, .92); w_.dodaj(t, (2, -23.5, 9.6), 6, "x"); b.dodaj(w_, kat=76); return b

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
def ruch(n, pl, x, y, z, b=None): RUCH[n] = (pl, (x, y, z), b)

def przel(pl, n, x, y, z, dl=17): podstawa_dzw(STALE[pl], x, y, z); ruch(n, pl, x, y, z + OS_DZW, dzwigienka(dl))

def pulpit():
    # ================= płyta górna; blacha obudowy sięga z = 2
    B = STALE["TOP"]; Z0 = 2
    # ---- 3, 24: lampki poziomu paliwa. Cztery lewe w grze znaczą zapas całkowity (Systemy.LampkiPaliwa), trzy prawe zbiorniki kadłubowe
    d = Druk(172, 40, nr=1); d.ram(-83.5, -17.5, 83.5, 17.5); X = (-57, -19, 19, 57)
    d.tytul(-70, 70, 13, "FUEL LEVEL WARNING")
    for x, t in zip(X, ("40 PCT", "25 PCT", "15 PCT", "8 PCT")): d.txt(x, -12.3, t, OPIS)
    z = panel(B, d, -118, 172, Z0)
    for i, x in enumerate(X): lampka_oprawa(B, -118 + x, 172, z); ruch(f"PED_03_lens_{i + 1}", "TOP", -118 + x, 172, z + 5.6, soczewka(6.8, "PU_szklo_cz"))
    d = Druk(172, 40, nr=2); d.ram(-83.5, -17.5, 83.5, 17.5); X = (-60, -28, 4); d.tytul(-72, 16, 13, "HULL TANKS"); d.txt(52, 13, "LAMP TEST", TYTUL); d.lin(26, -14, 26, 14)
    for x, t in zip(X, ("FORWARD", "CENTER", "AFT")): d.txt(x, -12.3, t, OPIS)
    d.txt(52, -12.3, "PUSH", STAN); z = panel(B, d, 118, 172, Z0)
    for i, x in enumerate(X): lampka_oprawa(B, 118 + x, 172, z); ruch(f"PED_03_lens_{i + 5}", "TOP", 118 + x, 172, z + 5.6, soczewka(6.8, "PU_szklo_cz"))
    t = Bryla(); nakretka(t, 14, 0, 3); t.toczony("PU_nikiel", [(6, 3.8), (6, 5), (5.2, 5.4), (0, 5.4)], 28); B.dodaj(t, (170, 172, z)); ruch("PIV_PED_24_control", "TOP", 170, 172, z + 5, przycisk(4.4, 5))
    # ---- 4, 5, 16: wycieraczki, światła rozpoznawcze, klucz sygnałowy
    d = Druk(172, 52, nr=3); d.ram(-83.5, -23.5, 83.5, 23.5); X = (-71, -47, -20, 3, 26, 49, 73); y0 = -3
    d.txt(-59, 18.5, "WIPERS", TYTUL); d.tytul(-29, 58, 18.5, "RECOGNITION LIGHTS"); d.txt(X[6], 17, "SIGNAL|KEY", OPIS); d.lin(-34, -19, -34, 19); d.lin(61.5, -19, 61.5, 19)
    for x, t in zip(X, ("LEFT", "RIGHT", "WHITE", "RED", "GREEN", "AMBER")): d.txt(x, 12.3, t, OPIS)
    for x in X[:2]: d.txt(x, y0 - 13.5, "OFF", STAN)
    for x in X[2:6]: d.txt(x - 7.6, y0 + 7, "KEY", 1.7, kot="m") if 0 else None; d.txt(x, y0 - 13.5, "STEADY", STAN)
    z = panel(B, d, -118, 122, Z0)
    for n, x in zip(("PIV_PED_05_control_1", "PIV_PED_05_control_2", *[f"PIV_PED_04_control_{i}" for i in (1, 2, 3, 4)]), X): przel("TOP", n, -118 + x, 122 + y0, z)
    t = Bryla(); nakretka(t, 14, 0, 3); t.toczony("PU_nikiel", [(6.2, 3.8), (6.2, 5), (5.4, 5.4), (0, 5.4)], 28); B.dodaj(t, (-118 + X[6], 122 + y0, z)); ruch("PIV_PED_16_control", "TOP", -118 + X[6], 122 + y0, z + 5, przycisk(4.6, 6))
    # ---- 22, 25: flary i wyłączniki automatyczne
    d = Druk(172, 52, nr=4); d.ram(-83.5, -23.5, 83.5, 23.5); X = (-69, -45, -17, 11, 39, 67); d.txt(-57, 18.5, "FLARES", TYTUL); d.tytul(-28, 78, 18.5, "CIRCUIT BREAKERS"); d.lin(-31.5, -19, -31.5, 19)
    for x, t in zip(X, ("NO. 1", "NO. 2")): d.txt(x, 12.8, t, OPIS)
    for x, t in zip(X[2:], ("WING|FLAPS", "FUEL|PUMP L", "FUEL|PUMP R", "ELEC|INSTR")): d.txt(x, -15.8, t, OPIS)
    for x in X[2:]: d.txt(x, 12.3, "PUSH ON", STAN)
    z = panel(B, d, 118, 122, Z0)
    for i, x in enumerate(X[:2]):
        x += 118; przel("TOP", f"PIV_PED_22_control_{i + 1}", x, 118, z, 11); uszy(B, x, 130, z, 15, 6); ruch(f"PIV_PED_22_guard_{i + 1}", "TOP", x, 130, z + 6, oslona(15, 27, 14))
    for i, x in enumerate(X[2:]):
        t = Bryla(); nakretka(t, 14, 0, 2.8); t.toczony("PU_nikiel", [(5.9, 3.6), (5.9, 4.6), (5.4, 5), (0, 5)], 28); B.dodaj(t, (118 + x, 122, z)); ruch(f"PIV_PED_25_control_{i + 1}", "TOP", 118 + x, 122, z + 4.5, przycisk(4.6, 4))
    # ---- 20: blokada autopilota
    d = Druk(56, 96, nr=5); d.ram(-25.5, -45.5, 25.5, 45.5); d.txt(0, 36.5, "AUTO PILOT|LOCK", TYTUL); y0 = -8
    d.luk(0, y0, 28 - 5, 3, 87); d.txt(0, 23.5, "ON", OPIS); d.txt(-19.5, y0 + 9.5, "OFF", OPIS); d.txt(0, -41 + 2, "TURN TO ENGAGE", STAN); z = panel(B, d, 0, 150, Z0)
    t = Bryla(); nakretka(t, 21, 0, 4); t.toczony("PU_nikiel", [(8, 4.9), (8, 9), (7.2, 9.8), (0, 9.8)], 32); B.dodaj(t, (0, 150 + y0, z))
    u = np.linspace(-1, 1, 17); b = Bryla().toczony("PU_nikiel", [(4.2, 0), (4.2, 9), (5.4, 12), (5.4, 18), (4, 20.4), (0, 21)], 28)
    P = np.c_[u * 20, np.zeros(17), 15 + 0 * u]; b.rura("PU_nikiel", P, 3.3, 16)
    for i in (-1, 1): b.toczony("PU_nikiel", [(0, -4.1)] + [(4.1 * np.cos(a), 4.1 * np.sin(a)) for a in np.linspace(-1.5, 1.5, 13)] + [(0, 4.1)], 20, (i * 20.5, 0, 15), "x")
    ruch("PIV_PED_20_control", "TOP", 0, 150 + y0, z + 9, b)
    # ---- 6, 7, 8, 17 i 21, 26, 27, 28: śmigła, radio, klapy
    def smiglo(zn, x7, x17, nr7, nr8, nr17, nazwa):
        d.txt(x7, 34, f"{nazwa} PROPELLER", TYTUL); ky = 9; d.kreski(x7, ky, 14.5, 17.5, (-90, -30, 30, 90), .8)
        d.txt(x7 - 13.5, ky + 18.6, "FIXED", OPIS); d.txt(x7 + 13.5, ky + 18.6, "AUTO", OPIS); d.txt(x7 - 25, ky, "DEC|RPM", OPIS); d.txt(x7 + 25, ky, "INC|RPM", OPIS)
        d.txt(x7, -13, "PUSH TO RESET", STAN); d.txt(x17, 27.5, f"{nazwa}|FEATHER", OPIS); d.txt(x17, -20.5, "LIFT GUARD|AND PUSH", STAN)
        return ky
    def smiglo3(z, cx, cy, x7, x17, nr7, nr8, nr17, ky):
        t = Bryla(); nakretka(t, 15, 0, 2.6); B.dodaj(t, (cx + x7, cy + ky, z)); ruch(f"PIV_PED_{nr7}_control", "TOP", cx + x7, cy + ky, z + 2.4, galka_strzalka(13, 10, 13))
        t = Bryla(); nakretka(t, 14, 0, 2.8); t.toczony("PU_nikiel", [(5.9, 3.6), (5.9, 4.6), (5.4, 5), (0, 5)], 28); B.dodaj(t, (cx + x7, cy - 26, z)); ruch(f"PIV_PED_{nr8}_control", "TOP", cx + x7, cy - 26, z + 4.5, przycisk(4.4, 4)); ruch(f"PED_{nr8}", "TOP", cx + x7, cy - 26, z + 2.5)
        t = Bryla(); t.toczony("PU_stal", [(11, 0), (11, 2), (10, 2.8), (8.6, 2.8), (8.6, 1)], 40); B.dodaj(t, (cx + x17, cy + 2, z)); ruch(f"PIV_PED_{nr17}_control", "TOP", cx + x17, cy + 2, z + 3, przycisk(8, 5, "PU_czerwony"))
        uszy(B, cx + x17, cy + 18, z, 27, 6); ruch(f"PIV_PED_{nr17}_guard_1", "TOP", cx + x17, cy + 18, z + 6, oslona(27, 32, 9))
    d = Druk(172, 86, nr=6); d.ram(-83.5, -40.5, 83.5, 40.5); d.txt(-62, 27.5, "PILOT|RADIO", OPIS); d.txt(-62, 14.8, "ON", STAN); d.txt(-62, -13.6, "OFF", STAN); ky = smiglo(1, -2, 60, "07", "08", "17", "LEFT"); z = panel(B, d, -118, 51, Z0)
    przel("TOP", "PIV_PED_06_control", -118 - 62, 51 - 1, z); smiglo3(z, -118, 51, -2, 60, "07", "08", "17", ky)
    d = Druk(172, 86, nr=7); d.ram(-83.5, -40.5, 83.5, 40.5); d.txt(62, 27.5, "WING|FLAPS", OPIS); d.txt(62, 14.8, "UP", STAN); d.txt(72.5, -1, "OFF", STAN); d.txt(62, -13.6, "DOWN", STAN); smiglo(-1, 2, -60, "27", "28", "21", "RIGHT"); z = panel(B, d, 118, 51, Z0)
    przel("TOP", "PIV_PED_26_control", 118 + 62, 51 - 1, z); smiglo3(z, 118, 51, 2, -60, "27", "28", "21", ky)
    # ---- 19: przelicznik torpedowy
    d = Druk(56, 86, nr=8); d.ram(-25.5, -40.5, 25.5, 40.5); d.txt(0, 31, "TORPEDO|DIRECTOR", TYTUL); pokretlo(d, 0, -3, 12); d.txt(0, -34, "SWITCH - DIMMER", STAN); z = panel(B, d, 0, 51, Z0); wal(B, 0, 48, z); ruch("PIV_PED_19_control", "TOP", 0, 48, z + 2.6, galka())
    # ---- 1: zapłon
    B.wyciag("PU_alu", prost(136, 108, 4, 6, 0, 255), Z0, 8, 1); 
    for i in (-1, 1):
        for j in (-1, 1): sruba(B, i * 61, 255 + j * 47, 8, 3, 30 + i * 40 + j * 15, "PU_nikiel"); sruba(B, i * 43, 255 + j * 40, 8, 2.4, 70 + i * 20 + j * 35, "PU_nikiel")
    d = Druk(96, 96, nr=9); d.txt(0, 35.5, "IGNITION", 4.4); d.txt(-20, 25.5, "LEFT", OPIS); d.txt(20, 25.5, "RIGHT", OPIS); ZX, ZY = 18, -4
    for zn in (-1, 1):
        for k, t in ((0, "OFF"), (42, "L"), (82, "R"), (122, "BOTH")):
            a = np.radians(k); s_, c_ = np.sin(a) * zn, -np.cos(a); x, y = zn * ZX + 22.5 * s_, ZY + 22.5 * c_; d.kreski(zn * ZX, ZY, 16.5, 18.8, [180 - zn * k], .6)
            d.txt(x + (1.2 * zn if t == "BOTH" else 0), y - (1 if t == "OFF" else 0) + (1.4 if t == "BOTH" else 0), t, OPIS)
    uvd = d.gotowe(); a = np.linspace(0, 2 * np.pi, 65)[:-1]; K = np.c_[np.cos(a), np.sin(a)] * 46; T = np.stack([np.zeros((64, 2)), K, np.roll(K, -1, 0)], 1)
    B.tr("PU_napisy", np.concatenate([T + [0, 255], np.full((64, 3, 1), 12.)], 2), uv=np.stack([T[:, :, 0] / 96 + .5, .5 - T[:, :, 1] / 96], 2)); NAPISY.append((uvd[0], B.cz["PU_napisy"][-1][2]))
    B.toczony("PU_nikiel", [(50.5, 8), (50.5, 11.6), (49.6, 13.4), (47.8, 14.4), (46.2, 14), (45.6, 12)], 96, (0, 255, 0))
    for i, zn in ((1, -1), (2, 1)):
        t = Bryla(); t.toczony("PU_nikiel", [(7.2, 0), (7.2, 1.6), (6.4, 2.6), (0, 2.6)], 36); B.dodaj(t, (zn * ZX, 255 + ZY, 12)); b = Bryla()
        w = [(5 * np.cos(x), 5 * np.sin(x)) for x in np.linspace(0, np.pi, 11)] + [(-3.1, -11), (-3.6, -14.2), (-2, -16), (2, -16), (3.6, -14.2), (3.1, -11)]
        b.wyciag("PU_bakelit", w, 2.4, 9.5, 1.4); b.wyciag("PU_kremowy", prost(1.2, 9.5, .3, 3, cy=-9), 9.4, 9.62); b.toczony("PU_nikiel", [(2.4, 9.4), (2.4, 10.2), (1.6, 10.6), (0, 10.6)], 18); ruch(f"PIV_PED_01_control_{i}", "TOP", zn * ZX, 255 + ZY, 12, b)
    d = Druk(16.6, 16.6, (150, 26, 18), 10); d.txt(0, 0, "PULL|OFF", OPIS); uvp = d.gotowe(); b = Bryla(); r = 8.3
    b.toczony("PU_nikiel", [(4, -6), (4, 6)], 24); b.toczony("PU_czerwony", [(r * .8, 5), (r + .9, 6.4), (r + 1.2, 8), (r + 1.2, 11), (r + .7, 12), (r, 12.4), (0, 12.4)], 44); K = np.c_[np.cos(a), np.sin(a)] * r; T = np.stack([np.zeros((64, 2)), K, np.roll(K, -1, 0)], 1)
    b.tr("PU_napisy", np.concatenate([T, np.full((64, 3, 1), 12.45)], 2), uv=np.stack([T[:, :, 0] / 16.6 + .5, .5 - T[:, :, 1] / 16.6], 2)); NAPISY.append((uvp[0], b.cz["PU_napisy"][-1][2])); ruch("PIV_PED_01_pull", "TOP", 0, 262, 12, b)
    # ---- 2: nadajnik ATA
    B.wyciag("PU_skrzynka", prost(126, 108, 6, 7, -141, 255), Z0, 30, 3); d = Druk(116, 98, nr=11); d.ram(-54, -45, 54, 45, 3, .7); d.txt(0, 37, "ATA TRANSMITTER", TYTUL); d.txt(-29, 24, "CHANNEL", OPIS); d.txt(27, 24, "VOLUME", OPIS)
    for k, t in zip((-60, -20, 20, 60), "1234"): d.kreski(-29, -10, 14, 17, [k], .8); d.txt(-29 + 21.5 * np.sin(np.radians(k)), -10 + 21.5 * np.cos(np.radians(k)), t, OPIS)
    pokretlo(d, 27, -10, 12, "MIN", "MAX"); z = panel(B, d, -141, 255, 30, 1.6); wal(B, -170, 245, z); ruch("PIV_PED_02_control_1", "TOP", -170, 245, z + 2.6, galka_strzalka(13, 10, 13)); wal(B, -114, 245, z); ruch("PIV_PED_02_control_2", "TOP", -114, 245, z + 2.6, galka())
    # ---- 23: filtr pasma
    B.wyciag("PU_skrzynka", prost(126, 108, 6, 7, 141, 255), Z0, 30, 3); d = Druk(116, 98, nr=12); d.ram(-54, -45, 54, 45, 3, .7); d.txt(0, 37, "BEAM FILTER", TYTUL)
    for k, t in ((-45, "VOICE"), (0, "BOTH"), (45, "RANGE")): d.kreski(0, -8, 14, 17, [k], .8); d.txt(np.sign(k) * 23, 10.5, t, OPIS) if k else d.txt(0, 14.5, t, OPIS)
    d.txt(-38, -30, "PHONES", STAN); d.txt(38, -30, "PHONES", STAN); z = panel(B, d, 141, 255, 30, 1.6); wal(B, 141, 247, z); ruch("PIV_PED_23_control", "TOP", 141, 247, z + 2.6, galka_strzalka(13, 10, 13))
    for i in (-1, 1): t = Bryla(); nakretka(t, 15, 0, 2.6); t.toczony("PU_nikiel", [(5.6, 3.4), (5.6, 6), (5, 6.6), (3.5, 6.6), (3.3, 5)], 30); t.toczony("PU_otwor", [(3.5, 5.2), (0, 5.2)], 24); B.dodaj(t, (141 + i * 38, 239, z))

    # ================= płyta środkowa
    B = STALE["FACE"]; X9 = 175
    for i, (x, m) in enumerate(((-104, "PU_szklo_bu"), (0, "PU_szklo_zi"), (104, "PU_szklo_cz"))): daszek(B, x, 160, Z0); ruch(f"PED_18_light_{i + 1}_lens", "FACE", x, 158, Z0 + 2.5, soczewka(5, m))
    def jasn(y, L, P, h):      # pokrętła na obu końcach rzędu
        for x, t, n in ((-X9, *L), (X9, *P)): d.txt(x, h, t, OPIS); pokretlo(d, x, y, 12); PK.append((n, x, y))
    PK = []; d = Druk(418, 74, nr=13); d.ram(-206, -34, 206, 34); jasn(-6, ("LOWER PANEL|LIGHT", "PIV_PED_09_control"), ("UPPER PANEL|LIGHT", "PIV_PED_30_control"), 23)
    NZ = ("LANDING|LEFT", "LANDING|RIGHT", "SECTION", "FORMA-|TION", "RUNNING|WING", "RUNNING|TAIL", "ANCHOR", "BOW", "TAXI", "SIGNAL", "MOORING", "AUTO|PILOT", "BOMB|SIGHT", "P.D.I.")
    WZ = [f"PIV_PED_18_control_{i}" for i in range(1, 12)] + ["PIV_PED_29_control", "PIV_PED_35_control", "PIV_PED_34_control"]; XS = [-136.5 + 21 * i for i in range(14)]
    d.tytul(XS[0] - 8, XS[10] + 8, 28, "EXTERIOR LIGHTS"); d.lin(XS[10] + 10.5, -28, XS[10] + 10.5, 28)
    for x, t in zip(XS, NZ): d.txt(x, 19, t, 2.4); d.txt(x, 10.5, "ON", STAN); d.txt(x, -21.5, "OFF", STAN)
    z = panel(B, d, 0, 106, Z0)
    for n, x in zip(WZ, XS): przel("FACE", n, x, 106 - 6, z)
    for n, x, y in PK: wal(B, x, 106 + y, z); ruch(n, "FACE", x, 106 + y, z + 2.6, galka())
    PK = []; d = Druk(418, 60, nr=14); d.ram(-206, -27, 206, 27); jasn(-7, ("PILOT|FLUOR. LIGHT", "PIV_PED_11_control"), ("CO-PILOT|FLUOR. LIGHT", "PIV_PED_31_control"), 19)
    for x in (-120, 120): d.txt(x, 20.5, "UTILITY", OPIS)
    NB = ("UTILITY|OUTLETS", "CABIN|LIGHTS", "INTER-|PHONE", "RADAR|ASG", "RADIO|XMTR", "W/SHLD|HEAT", "AUTO|PILOT", "PITOT|HEAT"); XB = [-81 + 23 * i for i in range(8)]; d.tytul(XB[1] - 9, XB[7] + 9, 23.2, "CIRCUIT BREAKERS", OPIS); d.lin(XB[0] + 11.5, -22, XB[0] + 11.5, 22)
    for x, t in zip(XB, NB): d.txt(x, 14.5, t, 2.4); d.txt(x, 6.4, "ON", STAN); d.txt(x, -23.4, "OFF", STAN)
    z = panel(B, d, 0, 36, Z0)
    for n, x in zip(["PIV_PED_10_switch"] + [f"PIV_PED_12_control_{i}" for i in range(1, 8)], XB): przel("FACE", n, x, 36 - 9, z)
    for x in (-120, 120): gniazdo(B, x, 36 - 4, z, 11)
    for n, x, y in PK: wal(B, x, 36 + y, z); ruch(n, "FACE", x, 36 + y, z + 2.6, galka())

    # ================= płyta dolna: uzbrojenie na skrajach, interkom w środku
    B = STALE["LOWER"]; YK = 28
    for x0, naz, nr in ((-176, "TORPEDO", "13"), (176, "BOMB", "32")):
        d = Druk(72, 138, nr=15 + (x0 > 0)); d.ram(-33.5, -66.5, 33.5, 66.5); d.txt(0, 58, f"{naz}|FIRING KEY", TYTUL)
        if x0 < 0: d.lin(-31, 4, 31, 4); d.txt(0, -2, "TORPEDO RELEASE", TYTUL); d.txt(-15, -8.5, "LEFT", OPIS); d.txt(15, -8.5, "RIGHT", OPIS); d.txt(0, -57, "LIFT GUARD - SWITCH UP", STAN)
        else: d.lin(-31, 4, 31, 4); d.txt(0, -5, "TORPEDO|CAMERA", TYTUL); d.txt(0, -15.5, "ON", STAN); d.txt(0, -47.5, "OFF", STAN)
        z = panel(B, d, x0, 74, Z0); gniazdo(B, x0, 74 + YK, z, 13); ruch(f"PED_{nr}", "LOWER", x0, 74 + YK, z + 8)
        n = Druk(21, 8.6, (150, 26, 18), 17 + (x0 > 0)); n.txt(0, 0, naz, OPIS); ruch(f"PIV_PED_{nr}_klucz", "LOWER", x0, 74 + YK, z, klucz(n.gotowe()))
        if x0 < 0:
            for i, x in ((1, x0 - 15), (2, x0 + 15)): przel("LOWER", f"PIV_PED_14_control_{i}", x, 74 - 34, z, 11); uszy(B, x, 74 - 18, z, 18, 6); ruch(f"PIV_PED_14_guard_{i}", "LOWER", x, 74 - 18, z + 6, oslona(18, 32, 14))
        else: przel("LOWER", "PIV_PED_33_control", x0, 74 - 32, z)
    d = Druk(272, 138, nr=19); d.ram(-133.5, -66.5, 133.5, 66.5); d.txt(0, 58, "PILOTS'|INTERPHONE", TYTUL)
    for zn, t in ((-1, "1ST PILOT"), (1, "2ND PILOT")):
        c = zn * 78; d.ram(c - 50, 6, c + 50, 61, 1.5); d.txt(c, 55.5, t, TYTUL)
        for k, (nn, a, b_) in enumerate((("", "MICROPHONE", "PHONES"), ("1", "COMMAND", "TEL"), ("2", "RADIO", "ICS"), ("3", "CREW", "ICS"))):
            y = 45.5 - k * 10; d.lin(c - 50, y + 5, c + 50, y + 5, .3); d.txt(c - 44, y, nn, OPIS) if nn else None; d.txt(c - 14, y, a, OPIS); d.txt(c + 32, y, b_, OPIS)
        d.lin(c - 38, 6, c - 38, 50.5, .3); d.lin(c + 14, 6, c + 14, 50.5, .3)
        d.txt(zn * 108, -1.4, "VOLUME", OPIS); pokretlo(d, zn * 108, -27, 13, "MIN", "MAX")
    d.txt(0, 47, "PULL TO|TRANSMIT", STAN); d.txt(46, -1, "CALL", OPIS); z = panel(B, d, 0, 74, Z0)
    for i, x in ((1, -108), (2, 108)): wal(B, x, 47, z); ruch(f"PIV_PED_15_control_{i}", "LOWER", x, 47, z + 2.6, galka(13, 16))
    t = Bryla(); nakretka(t, 14, 0, 2.8); t.toczony("PU_nikiel", [(5.9, 3.6), (5.9, 4.6), (5.4, 5), (0, 5)], 28); B.dodaj(t, (46, 60, z)); ruch("PIV_PED_15_button", "LOWER", 46, 60, z + 4.5, przycisk(4.6, 4))
    for i in (-1, 1): B.wyciag("PU_stal", prost(2.4, 70, 1, 3, i * 10, 80), z, z + 5, .6)
    b = Bryla(); b.wyciag("PU_alu", prost(14, 62, 2, 5), 1, 7, .8); b.toczony("PU_nikiel", [(0, -8.5), (2.6, -8.5), (3, -8), (3, 8), (2.6, 8.5), (0, 8.5)], 18, (0, -24, 9), "x"); n = Druk(11, 5, nr=20); n.txt(0, 0, "PULL", OPIS); panel_uv(b, n.gotowe(), 0, 20, 7.05); ruch("PIV_PED_15_pull_handle", "LOWER", 0, 80, z, b)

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

def main(kat):
    oczysc(os.path.join(kat, "KOKPIT_1_0.glb")); pulpit(); A = spakuj(); w = Pisarz(); lin = lambda c: [round((v / 255) ** 2.2, 5) for v in c] + [1]
    def obraz(im, f_, **k): f = io.BytesIO(); im.save(f, f_, **k); return {"bufferView": w.bajty(f.getvalue()), "mimeType": f"image/{f_.lower()}"}
    g = {"asset": {"version": "2.0", "generator": "pulpit_osprzet.py"}, "scene": 0, "scenes": [{"nodes": []}], "nodes": [], "meshes": [], "materials": [], "images": [{**obraz(A, "JPEG", quality=93, subsampling=0), "name": "napisy"}, {**obraz(faktura(), "PNG"), "name": "faktura"}], "samplers": [{"magFilter": 9729, "minFilter": 9987}], "textures": [{"source": 0, "sampler": 0}, {"source": 1, "sampler": 0}]}
    for n, m in MATY.items():
        if m is None: g["materials"].append({"name": n, "pbrMetallicRoughness": {"baseColorTexture": {"index": 0}, "metallicFactor": 0, "roughnessFactor": .72}}); continue
        g["materials"].append({"name": n, "pbrMetallicRoughness": {"baseColorFactor": lin(m[0]), "metallicFactor": m[1], "roughnessFactor": m[2]}, **({"normalTexture": {"index": 1, "scale": .6}} if m[3] else {})})
    nm = {n: i for i, n in enumerate(MATY)}; suma = 0
    def wezel(nazwa, M, b):
        nonlocal suma; n = {"name": nazwa, "matrix": M.T.ravel().tolist()}
        if b and b.cz:
            pr = []
            for m, l in b.cz.items():
                T = np.concatenate([x[0] for x in l]).reshape(-1, 3); N = np.concatenate([x[1] for x in l]).reshape(-1, 3); at = {"POSITION": (T / 1000).astype(np.float32), "NORMAL": N.astype(np.float32)}; suma += len(T) // 3
                if m == "PU_napisy": at["TEXCOORD_0"] = np.concatenate([x[2] for x in l]).reshape(-1, 2).astype(np.float32)
                elif MATY[m][3]:      # rzut z najbliższej osi, 30 mm na powtórzenie
                    F = np.abs(np.repeat(np.cross(T[1::3] - T[::3], T[2::3] - T[::3]), 3, 0)).argmax(1); at["TEXCOORD_0"] = (np.where((F == 0)[:, None], T[:, [1, 2]], np.where((F == 1)[:, None], T[:, [0, 2]], T[:, [0, 1]])) / 30).astype(np.float32)
                K = np.concatenate(list(at.values()), 1); _, i0, inv = np.unique(np.round(K, 6), axis=0, return_index=True, return_inverse=True)
                pr.append({"attributes": {k: w.tab(v[i0], "VEC2" if k == "TEXCOORD_0" else "VEC3") for k, v in at.items()}, "indices": w.tab(inv.ravel().astype(np.uint16 if len(i0) < 65536 else np.uint32), "SCALAR", 34963), "material": nm[m]})
            g["meshes"].append({"name": nazwa, "primitives": pr}); n["mesh"] = len(g["meshes"]) - 1
        g["scenes"][0]["nodes"].append(len(g["nodes"])); g["nodes"].append(n)
    for pl, b in STALE.items(): wezel(f"PULPIT_{pl}", uklad(pl), b)
    for n, (pl, p, b) in RUCH.items(): T = np.eye(4); T[:3, 3] = np.array(p) / 1000; wezel(n, uklad(pl) @ T, b)
    w.zapisz(g, os.path.join(kat, "PULPIT.glb")); print(f"PULPIT.glb: węzłów {len(g['nodes'])}, trójkątów {suma}")


if __name__ == "__main__":
    main(sys.argv[1])
