"""Atlas tarcz przyrządów kokpitu 1.0 (4096 × 4096, komórki 672 px, margines 16 px, numer komórki = numer przyrządu z rys. 15 PBM-5;
komórki 18 i 25 po usuniętych zegarach zajmują synchroskop i prawy obrotomierz, zob. tablica_3d.py).

Wygląd (barwy, grubości kresek, farba fluorescencyjna) wzięty z atlasu „Cabin1_Scales” od GPT, ale SKALE są policzone z tych samych
wzorów, którymi gra ustawia wskazówki (game/src/Gra/Kokpit.cs: KatIas, KatVsi, PokazPrzyrzady). Atlas GPT miał inne zakresy
(np. prędkość 20–300 na łuku ±140°), więc wskazówki pokazywałyby złe wartości. Zmiana skali = zmiana w obu plikach.

Łuki kolorowe: AN 01-35ED-1 (52,5 inHg / 2800 obr/min start, 42 inHg / 2600 obr/min moc ciągła), klapy do 108 kt, Vne 210 kt.
Dolne końce zielonych łuków i łuk ciśnienia oleju to OCENA.
"""
import math
import os
from PIL import Image, ImageDraw, ImageFont

KOM, MARG, SR = 672, 16, 336
KREM, MIETA, TLO = (247, 238, 199), (195, 224, 184), (17, 21, 21)
CZERW, ZIEL, ZOLT, MOSIADZ, SZARY = (213, 60, 40), (88, 163, 108), (230, 171, 81), (230, 171, 81), (154, 159, 134)
CZCIONKI = ("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", "DejaVuSans-Bold.ttf")


def czcionka(px, _c={}):
    if px not in _c:
        for p in CZCIONKI:
            try:
                _c[px] = ImageFont.truetype(p, px)
                break
            except OSError:
                continue
    return _c[px]


# ---- wzory z Kokpit.cs (stopnie od godz. 12, zgodnie z ruchem wskazówek)
def kat_ias(kt): return -130 + (kt - 40)
def kat_vsi(v): a = min(v, 10) * 9 + max(v - 10, 0) * 4.5; return a            # od zera (godz. 9), setki ft/min
def liniowo(x0, x1): return lambda v: -130 + 260 * (v - x0) / (x1 - x0)


class Tarcza:
    def __init__(s):
        s.im = Image.new("RGB", (KOM, KOM), TLO)
        s.d = ImageDraw.Draw(s.im)

    def p(s, x, y): return SR + x, SR + y
    def bieg(s, kat, r): a = math.radians(kat); return r * math.sin(a), -r * math.cos(a)
    def napis(s, x, y, t, px=30, k=KREM): s.d.text(s.p(x, y), str(t), fill=k, font=czcionka(px), anchor="mm")
    def linia(s, x, y, u, v, k=KREM, w=5): s.d.line([s.p(x, y), s.p(u, v)], fill=k, width=w)
    def okrag(s, r, k, w=3): s.d.ellipse([s.p(-r, -r), s.p(r, r)], outline=k, width=w)
    def luk(s, r, a, b, k, w): s.d.arc([s.p(-r, -r), s.p(r, r)], a - 90, b - 90, fill=k, width=w)

    def obrys(s): s.okrag(308, (88, 89, 76), 4); s.okrag(299, (44, 47, 44), 5)

    def kreska(s, kat, dl, k=KREM, w=9, r=287): s.linia(*s.bieg(kat, r), *s.bieg(kat, r - dl), k, w)

    def skala(s, f, drobne, glowne, opisy, r=287, px=42, odst=79, form=str):
        glowne = set(glowne)
        for v in drobne:
            if v not in glowne: s.kreska(f(v), 21, MIETA, 4, r)
        for v in glowne: s.kreska(f(v), 41, KREM, 9, r)
        for v in opisy: s.napis(*s.bieg(f(v), r - odst), form(v), px)

    def tytul(s, t, j, y=-95, yj=91):
        s.napis(0, y, t, 29); s.napis(0, yj, j, 26, MIETA); s.napis(0, yj + 40, "U.S. NAVY", 18, SZARY)


def horyzont(t):
    d = t.d
    d.rectangle([0, 0, KOM, SR], (65, 84, 86)); d.rectangle([0, SR, KOM, KOM], (64, 49, 39))
    t.linia(-330, 0, 330, 0, KREM, 13)
    for y in (-150, -100, -50, 50, 100, 150):
        v = 79 if abs(y) % 100 == 0 else 35
        t.linia(-v, y, v, y, KREM, 7)
        if v > 50: t.napis(112, y, abs(y) // 5, 25)
    for j in (-90, -60, -45, -30, -20, -10, 0, 10, 20, 30, 45, 60, 90):
        t.linia(*t.bieg(j, 291), *t.bieg(j, 253 if j % 30 == 0 else 268), KREM, 10 if j % 30 == 0 else 6)
    d.polygon([t.p(-17, -244), t.p(17, -244), t.p(0, -211)], fill=MOSIADZ)
    t.okrag(319, TLO, 20)


def roza(t, gwiazda=True):
    t.obrys()
    n = ["N", 3, 6, "E", 12, 15, "S", 21, 24, "W", 30, 33]
    t.skala(lambda v: v * 5, range(72), range(0, 72, 6), range(0, 72, 6), px=46, form=lambda v: n[v // 6])
    if not gwiazda: return
    t.okrag(145, (105, 114, 106)); t.okrag(142, (91, 101, 93))
    for j in range(8):
        a = j * 45
        t.d.polygon([t.p(*t.bieg(a, 122 if j % 2 == 0 else 81)), t.p(*t.bieg(a - 90, 15)), t.p(0, 0)], fill=MIETA)


def predkosc(t):
    t.obrys()
    t.luk(300, kat_ias(56), kat_ias(108), KREM, 8)                                # klapy
    t.skala(kat_ias, range(40, 301, 5), range(40, 301, 20), (40, 60, 80, 100, 120, 140, 180, 220, 260, 300), 283, 38, 82)
    t.kreska(kat_ias(210), 62, CZERW, 12, 299)
    t.tytul("AIR SPEED", "KNOTS", -80)


def wariometr(t):
    t.obrys()
    for zn in (1, -1):
        f = lambda v, zn=zn: -90 + zn * kat_vsi(v)
        t.skala(f, range(21), (0, 5, 10, 15, 20), (5, 10, 15, 20) if zn > 0 else (0, 5, 10, 15, 20), 284, 42)
    t.napis(0, -108, "UP", 32); t.napis(0, 98, "DOWN", 32); t.napis(75, -33, "CLIMB", 24); t.napis(76, 29, "100 FT/MIN", 19, MIETA)


def radio_wys(t, zakres, tyt, krok):
    t.obrys(); f = liniowo(0, zakres)
    t.skala(f, range(0, zakres + 1, 10), range(0, zakres + 1, 50), range(0, zakres + 1, krok), 284, 40)
    t.tytul("RADIO ALT", tyt)
    if zakres == 400: t.napis(0, 168, "RANGE 4000: ×10", 18, MIETA)


def silnik(t, zakres, kroki, tyt, jedn, luki, kreska):
    t.obrys(); f = liniowo(*zakres)
    for a, b, k in luki: t.luk(300, f(a), f(b), k, 13)
    drobne, glowne, opisy = kroki
    t.skala(f, drobne, glowne, opisy, 281, 44)
    for v in kreska: t.kreska(f(v), 58, CZERW, 12, 299)
    t.tytul(tyt, jedn)


def wysokosciomierz(t):
    t.obrys()
    t.skala(lambda v: v * 7.2, range(50), range(0, 50, 5), range(0, 50, 5), 284, 52, 82, lambda v: str(v // 5))
    t.napis(0, -104, "ALTITUDE", 24); t.napis(0, 83, "FEET", 26)


def zakretomierz(t):
    t.obrys()
    t.napis(0, -218, "TURN & BANK", 29); t.napis(-190, -73, "L", 61); t.napis(190, -73, "R", 61)
    for j in (-22, 0, 22): t.linia(*t.bieg(j, 172), *t.bieg(j, 126), KREM, 13 if j else 15)      # 22° = zakręt standardowy 3°/s
    t.d.arc([46, 8, 626, 579], 44, 136, fill=KREM, width=7); t.d.arc([79, 36, 593, 508], 44, 136, fill=KREM, width=7)
    for x in (-38, 38): t.linia(x, 170, x + 5 * (1 if x > 0 else -1), 249, KREM, 6)


def zaplon(t):
    """Opisy pod kątami dźwigienek z Kokpit.cs: ZAP_L −45, −60, −80, −95 i ZAP_P 35, 65, 90, 115 (układ jak w atlasie panelu v1.2)."""
    t.napis(0, -205, "IGNITION", 40)
    for zn in (-1, 1):
        for x, y, n in ((232, -97, "BOTH"), (251, 27, "R"), (207, 146, "L")): t.napis(zn * x, y, n, 27)
        t.napis(zn * 112, 228, "OFF", 27)
    t.napis(0, -20, "PULL", 27); t.napis(0, 22, "OFF", 27)


def rysuj(k):
    t = Tarcza()
    if k in (1, 12): predkosc(t)
    elif k in (2, 14, 28): horyzont(t)
    elif k in (3, 15): wariometr(t)
    elif k == 4: radio_wys(t, 400, "FEET", 100)
    elif k == 20: radio_wys(t, 500, "LIMIT", 100)
    elif k == 5:
        t.obrys(); t.skala(lambda v: v * 6, range(60), range(0, 60, 5), range(0, 60, 5), 287, 48, form=lambda v: str(v // 5 or 12))
        t.napis(0, -89, "8 DAYS", 23, MIETA); t.napis(0, 95, "ELGIN", 24)
    elif k in (6, 21, 32): roza(t)
    elif k == 7:
        silnik(t, (10, 75), (range(10, 76), range(10, 76, 5), range(10, 71, 10)), "MANIFOLD", "IN HG",
               ((28, 42, ZIEL), (42, 52.5, ZOLT)), (52.5,))
    elif k in (8, 25):                                                             # lewy i prawy obrotomierz
        silnik(t, (0, 35), (range(36), range(0, 36, 5), range(0, 36, 5)), "TACHOMETER", "RPM × 100",
               ((16, 26, ZIEL), (26, 28, ZOLT)), (28,))
    elif k == 31:
        silnik(t, (0, 200), (range(0, 201, 10), range(0, 201, 40), range(0, 201, 40)), "OIL PRESS", "PSI", ((120, 160, ZIEL),), (180,))
    elif k == 9:
        t.obrys(); t.skala(liniowo(0, 40), range(0, 41, 2), range(0, 41, 10), range(0, 41, 10), 287, 47, form=lambda v: str(v) if v else "UP")
        t.tytul("WING FLAPS", "DEGREES")
    elif k == 10:
        t.obrys(); t.luk(300, liniowo(0, 10)(3.5), liniowo(0, 10)(5), ZIEL, 13)
        t.skala(lambda v: liniowo(0, 10)(v / 5), range(51), range(0, 51, 10), range(0, 51, 10), 281, 50, form=lambda v: str(v // 5))
        t.tytul("VACUUM", "IN HG")
    elif k in (13, 19): wysokosciomierz(t)
    elif k in (16, 23): zakretomierz(t)
    elif k == 17: t.d.rectangle([124, 232, 548, 440], outline=KREM, width=10); t.napis(0, 0, "29.92", 112)
    elif k == 18:                                                                  # synchroskop (rys. 6 poz. 10): godz. 12 = obroty równe
        t.obrys()
        for a in range(-150, 151, 30):
            if a: t.kreska(a, 26, MIETA, 5)
        t.kreska(0, 70, KREM, 16)
        for zn, n in ((-1, "SLOW"), (1, "FAST")):
            t.luk(212, *sorted((zn * 28, zn * 92)), KREM, 9); x, y = t.bieg(zn * 100, 212)
            t.d.polygon([t.p(x, y + 26), t.p(x - 20, y - 14), t.p(x + 20, y - 14)], fill=KREM); t.napis(zn * 118, 6, n, 44)
        t.napis(0, 128, "SYNCHROSCOPE", 26, MIETA); t.napis(0, 170, "U.S. NAVY", 18, SZARY)
    elif k == 30:
        t.obrys(); t.skala(liniowo(-50, 50), range(-50, 51, 5), range(-50, 51, 25), range(-50, 51, 25), 284, 45); t.tytul("AIR TEMP", "°C")
    elif k == 33:
        for j in range(73): t.linia(-321 + j * 8.92, 0, -321 + j * 8.92, 75 if j % 6 == 0 else 33, KREM, 5)
        for j, n in enumerate(["N", 3, 6, "E", 12, 15, "S", 21, 24, "W", 30, 33]): t.napis(-320 + j * 53.5, -50, n, 32)
    elif k == 34:
        for j in range(-140, 141, 10): t.linia(*t.bieg(j, 290), *t.bieg(j, 233 if j % 30 == 0 else 268), KREM, 8)
    elif k == 35: zaplon(t)
    elif k == 36:
        t.luk(289, -102, 102, KREM, 16)
        for j in range(-90, 91, 15): t.linia(*t.bieg(j, 281), *t.bieg(j, 231), KREM, 8)
    else: t.obrys()
    return t.im


def atlas():
    im = Image.new("RGB", (4096, 4096), TLO)
    for k in range(1, 37): im.paste(rysuj(k), (MARG + KOM * ((k - 1) % 6), MARG + KOM * ((k - 1) // 6)))
    return im


if __name__ == "__main__":
    import sys
    atlas().save(sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.getcwd(), "tarcze.png"))
