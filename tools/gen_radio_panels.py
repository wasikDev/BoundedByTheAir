#!/usr/bin/env python3
"""Generuje czytelną teksturę paneli radiostacji dla modelu pomieszczenia
radiooperatora (assets/models/b17g/radio/b17g_radio_room.glb).

Model użytkownika ma atlas 4096 px z panelami (komórki 1024 px), ale
z gęstymi plamami "wrinkle finish", drobnymi napisami i skalami bez
wskazówek. Ten skrypt rysuje panele od nowa w tym samym układzie UV:
czyste czarne malowanie, duże kremowe napisy, podziałki wokół gałek,
skale kc w okienkach zespołów strojenia (wskazówki są ruchome w grze,
nodes/radio/radio_room.gd), tarcze mierników bez wskazówek.

Każdy panel rysowany jest w proporcjach, jakie ma w grze (po skali
RadioRoom.MODEL_SCALE), i dopiero potem skalowany do kwadratowej komórki,
więc koła i litery nie są rozciągnięte.

Położenia gałek (u, v) to środki gałek modelu przeliczone na ułamki
panelu (patrz komentarze przy PANELS). Uruchom z katalogu repo:
    python3 tools/gen_radio_panels.py
Wymaga Pillow.
"""
import math
import os

from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "assets/models/b17g/radio/radio_panels.png")
ATLAS = 4096
CELL = 1024
# Skala modelu w poziomie i pionie (RadioRoom.MODEL_SCALE): panele w grze
# są węższe niż w modelu, więc rysunek dostaje proporcje z gry.
SX, SY = 0.78, 1.0
FONT_B = "/usr/share/fonts/truetype/dejavu/DejaVuSansCondensed-Bold.ttf"
FONT_R = "/usr/share/fonts/truetype/dejavu/DejaVuSansCondensed.ttf"
if not os.path.exists(FONT_B):
    FONT_B = "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"
    FONT_R = "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf"

PAINT = (38, 41, 40)
PAINT_EDGE = (24, 26, 25)
INK = (236, 228, 204)      # kremowe napisy
INK_DIM = (178, 172, 152)
PLATE = (14, 15, 15)       # czarne tabliczki znamionowe
CREAM = (238, 226, 188)    # okienka skal
SCALE_INK = (34, 30, 24)
RED = (176, 34, 26)

# Zespoły strojenia nadajnika BC-375 (zakresy wg TM 11-227): nazwa, kc od, kc do.
TUNING_UNITS = [("TU-5-B", 1500, 3000), ("TU-6-B", 3000, 4500), ("TU-7-B", 4500, 6200),
                ("TU-8-B", 6200, 7700), ("TU-9-B", 7700, 10000)]


def font(px, bold=True):
    return ImageFont.truetype(FONT_B if bold else FONT_R, max(int(px), 8))


class Panel:
    """Rysunek panelu w proporcjach z gry; współrzędne w ułamkach (u, v)."""

    def __init__(self, w_m, h_m, px_h=1000):
        self.h = px_h
        self.w = int(round(px_h * (w_m * SX) / (h_m * SY)))
        self.m = px_h / h_m          # pikseli na metr (w pionie i w poziomie)
        self.img = Image.new("RGB", (self.w, self.h), PAINT)
        self.d = ImageDraw.Draw(self.img)

    def p(self, u, v):
        return (u * self.w, v * self.h)

    def mm(self, x):
        return x * self.m / 1000.0

    def text(self, u, v, s, size_mm, fill=INK, bold=True, anchor="mm"):
        self.d.text(self.p(u, v), s, font=font(self.mm(size_mm), bold), fill=fill, anchor=anchor)

    def plate(self, u0, v0, u1, v1, lines, size_mm):
        x0, y0 = self.p(u0, v0)
        x1, y1 = self.p(u1, v1)
        self.d.rectangle((x0, y0, x1, y1), fill=PLATE, outline=(90, 88, 80), width=max(2, int(self.mm(1.2))))
        n = len(lines)
        for i, s in enumerate(lines):
            self.d.text(((x0 + x1) / 2, y0 + (y1 - y0) * (i + 0.5) / n), s, font=font(self.mm(size_mm)),
                        fill=INK, anchor="mm")

    def frame(self):
        b = int(self.mm(6))
        self.d.rectangle((0, 0, self.w - 1, self.h - 1), outline=PAINT_EDGE, width=b)
        self.d.rectangle((b, b, self.w - 1 - b, self.h - 1 - b), outline=(58, 62, 60), width=max(2, int(self.mm(1))))
        r = self.mm(5)
        for u, v in ((0, 0), (1, 0), (0, 1), (1, 1)):
            cx = self.mm(13) if u == 0 else self.w - self.mm(13)
            cy = self.mm(13) if v == 0 else self.h - self.mm(13)
            self.d.ellipse((cx - r, cy - r, cx + r, cy + r), fill=(120, 122, 116), outline=(30, 30, 30), width=2)
            self.d.line((cx - r * 0.7, cy - r * 0.3, cx + r * 0.7, cy + r * 0.3), fill=(40, 40, 38), width=3)

    def knob_scale(self, u, v, r_mm, a0, a1, n, labels=None, size_mm=8, major_every=1):
        """Podziałka wokół gałki: kąty w stopniach od góry, zgodnie z zegarem."""
        cx, cy = self.p(u, v)
        r = self.mm(r_mm)
        for i in range(n):
            a = math.radians(a0 + (a1 - a0) * i / max(n - 1, 1))
            major = i % major_every == 0
            r0, r1 = r + self.mm(2), r + self.mm(9 if major else 6)
            self.d.line((cx + r0 * math.sin(a), cy - r0 * math.cos(a), cx + r1 * math.sin(a), cy - r1 * math.cos(a)),
                        fill=INK, width=max(3, int(self.mm(1.8 if major else 1.2))))
        if labels:
            for i, s in enumerate(labels):
                if s == "":
                    continue
                a = math.radians(a0 + (a1 - a0) * i / max(len(labels) - 1, 1))
                rl = r + self.mm(9) + self.mm(size_mm) * 0.9
                self.d.text((cx + rl * math.sin(a), cy - rl * math.cos(a)), s, font=font(self.mm(size_mm)),
                            fill=INK, anchor="mm")

    def hole(self, u, v, r_mm):
        cx, cy = self.p(u, v)
        r = self.mm(r_mm)
        self.d.ellipse((cx - r, cy - r, cx + r, cy + r), fill=(12, 12, 12))

    def slots(self, cols, rows, w_mm, h_mm):
        for u in cols:
            for v in rows:
                x, y = self.p(u, v)
                w, h = self.mm(w_mm) / 2, self.mm(h_mm) / 2
                self.d.rounded_rectangle((x - w, y - h, x + w, y + h), radius=h, fill=(8, 8, 8))

    def meter(self, u, v, r_mm, title, marks):
        """Tarcza miernika (wskazówka w grze): łuk -60..60 stopni od góry, oś niżej środka."""
        cx, cy = self.p(u, v)
        r = self.mm(r_mm)
        self.d.ellipse((cx - r, cy - r, cx + r, cy + r), fill=(16, 16, 16), outline=(150, 150, 140), width=3)
        pr = r * 0.78
        py = cy + r * 0.38
        n = len(marks)
        for i in range(n * 2 - 1):
            a = math.radians(-60 + 120 * i / (2 * n - 2))
            major = i % 2 == 0
            r0, r1 = pr * (0.80 if major else 0.86), pr
            self.d.line((cx + r0 * math.sin(a), py - r0 * math.cos(a), cx + r1 * math.sin(a), py - r1 * math.cos(a)),
                        fill=(235, 235, 225), width=max(2, int(self.mm(0.9))))
            if major:
                rl = pr * 0.66
                self.d.text((cx + rl * math.sin(a), py - rl * math.cos(a)), marks[i // 2],
                            font=font(r * 0.2), fill=(235, 235, 225), anchor="mm")
        self.d.text((cx, cy + r * 0.52), title, font=font(r * 0.17), fill=(200, 200, 190), anchor="mm")

    def window(self, u0, v0, u1, v1):
        x0, y0 = self.p(u0, v0)
        x1, y1 = self.p(u1, v1)
        bw = self.mm(4)
        self.d.rectangle((x0 - bw, y0 - bw, x1 + bw, y1 + bw), fill=(10, 10, 10))
        self.d.rectangle((x0, y0, x1, y1), fill=CREAM)
        return x0, y0, x1, y1

    def label_above(self, u, v_knob, r_mm, s, size_mm):
        self.text(u, v_knob - (self.mm(r_mm) + self.mm(10) + self.mm(size_mm) * 0.5) / self.h, s, size_mm)

    def label_below(self, u, v_knob, r_mm, s, size_mm):
        self.text(u, v_knob + (self.mm(r_mm) + self.mm(10) + self.mm(size_mm) * 0.5) / self.h, s, size_mm)


def tuning_unit(name, f0, f1, meter=False):
    # Model: panel 0.586 x 0.248 m. Gałka strojenia u .780 v .508 (śr. 99 mm),
    # zakres u .181 v .508 (43 mm), dźwignia blokady u .785 v .85, okienko
    # u .39–.59 v .31–.79, zatrzaski na krawędziach u .04 / .96.
    p = Panel(0.586, 0.248)
    p.frame()
    p.plate(0.30, 0.045, 0.70, 0.245, ["TUNING UNIT", "TYPE " + name], 13)
    x0, y0, x1, y1 = p.window(0.39, 0.31, 0.59, 0.79)
    # Skala pionowa (bęben): kreski poziome, liczby (kc x 100) po lewej;
    # czerwona wskazówka przesuwa się w grze w górę (wyższa częstotliwość).
    n = 20
    for i in range(n + 1):
        y = y1 - (y1 - y0) * (0.07 + 0.86 * i / n)
        major = i % 5 == 0
        p.d.line((x1 - p.mm(4), y, x1 - p.mm(22 if major else 12), y), fill=SCALE_INK,
                 width=max(2, int(p.mm(1.3 if major else 0.7))))
        if major:
            p.d.text((x1 - p.mm(26), y), "%d" % round((f0 + (f1 - f0) * i / n) / 100.0),
                     font=font(p.mm(14)), fill=SCALE_INK, anchor="rm")
    p.d.text((x0 + p.mm(4), y0 + p.mm(3)), "KC", font=font(p.mm(9)), fill=(110, 80, 40), anchor="lt")
    p.d.text((x0 + p.mm(4), y0 + p.mm(12)), "x100", font=font(p.mm(7)), fill=(110, 80, 40), anchor="lt")
    p.knob_scale(0.780, 0.508, 49, -140, 140, 11, None, major_every=5)
    p.label_above(0.780, 0.508, 55, "TUNING", 15)
    p.text(0.700, 0.85, "LOCK", 13)
    if meter:
        p.meter(0.218, 0.516, 36, "PA  MA", ["0", "100", "200"])
    else:
        p.knob_scale(0.181, 0.508, 22, -90, 90, 4, ["1", "2", "3", "4"], size_mm=11)
        p.label_below(0.181, 0.508, 36, "ANT. COUPL.", 12)
    for u in (0.04, 0.96):
        x, _ = p.p(u, 0)
        p.d.rectangle((x - p.mm(5), p.h * 0.16, x + p.mm(5), p.h * 0.84), fill=(20, 21, 21))
    return p.img


def transmitter():
    # Panel 0.63 x 0.56 m. Gałki v .84: u .149 (KANAŁ), .58 (EMISJA), .84 (MOC);
    # miernik u .373 v .83; lampka u .45 v .65; żaluzje (3 kol. x 5 rz.)
    # u .2/.46/.72, v .13–.53.
    p = Panel(0.63, 0.56)
    p.frame()
    p.plate(0.815, 0.04, 0.965, 0.33, ["RADIO", "TRANS-", "MITTER", "BC-375-E"], 10)
    p.slots([0.2, 0.46, 0.72], [0.13 + 0.1 * i for i in range(5)], 70, 12)
    p.knob_scale(0.149, 0.84, 30, -100, 100, 5, ["5", "6", "7", "8", "9"], size_mm=15)
    p.text(0.149, 0.715, "TUNING UNIT", 16)
    p.knob_scale(0.58, 0.84, 30, -60, 60, 3, ["CW", "TONE", "VOICE"], size_mm=13)
    p.text(0.62, 0.715, "EMISSION", 16)
    p.knob_scale(0.84, 0.84, 30, -140, 140, 11, ["OFF", "", "", "", "", "", "", "", "", "", "MAX"], size_mm=10,
                 major_every=5)
    p.text(0.86, 0.715, "POWER", 16)
    p.meter(0.373, 0.83, 45, "ANT. AMPS", ["0", "2", "4"])
    lx, ly = p.p(0.45, 0.65)
    p.text(0.45, 0.595, "ON", 15)
    p.d.rectangle((lx - p.mm(36), ly - p.mm(22), lx + p.mm(36), ly + p.mm(22)), fill=(60, 14, 12))
    return p.img


def receiver():
    # Panel 0.63 x 0.28 m. Gałki v .59: u .149 (głośność), .76 (strojenie, duża),
    # .91 (zakres); przełączniki v .79: u .28 (BFO), .53 (AVC). Okienko
    # u .30–.62 v .10–.45 (cyfry częstotliwości rysuje gra).
    p = Panel(0.63, 0.28)
    p.frame()
    p.plate(0.03, 0.06, 0.27, 0.26, ["RECEIVER", "BC-348-R"], 12)
    p.window(0.31, 0.10, 0.62, 0.45)
    p.knob_scale(0.149, 0.59, 24, -140, 140, 11, None, major_every=5)
    p.text(0.149, 0.33, "VOLUME", 15)
    p.knob_scale(0.76, 0.59, 38, -140, 140, 11, None, major_every=5)
    p.text(0.75, 0.22, "TUNING", 15)
    p.knob_scale(0.91, 0.59, 24, -100, 100, 6, ["1", "2", "3", "4", "5", "6"], size_mm=9)
    p.text(0.91, 0.9, "BAND", 14)
    for u, s in ((0.28, "BFO"), (0.53, "AVC")):
        p.text(u, 0.67, "ON", 12, INK_DIM)
        p.text(u, 0.92, s, 15)
    return p.img


def power_supply():
    # Panel 0.63 x 0.29 m. Przełączniki górnego rzędu v .83: u .246, .42, .595, .77
    # (dolny rząd jest pod panelem; napisy w grze).
    p = Panel(0.63, 0.29)
    p.frame()
    p.plate(0.25, 0.06, 0.75, 0.25, ["POWER SUPPLY", "DYNAMOTOR 28 V D.C."], 11)
    p.slots([0.12 + 0.19 * i for i in range(5)], [0.37, 0.48], 70, 11)
    for u, s in ((0.246, "INTERPH."), (0.42, "LIAISON"), (0.595, "RECEIVER"), (0.77, "DYNAMOTOR")):
        p.text(u, 0.65, s, 13)
    return p.img


def antenna_unit():
    # Panel 0.6 x 0.29 m. Gałki v .51: u .22 (strojenie anteny, duża),
    # u .81 (wybór anteny, mała).
    p = Panel(0.6, 0.29)
    p.frame()
    p.plate(0.40, 0.07, 0.66, 0.30, ["ANTENNA", "TUNING UNIT", "BC-306-A"], 10)
    p.knob_scale(0.22, 0.51, 53, -140, 140, 11, ["0", "", "20", "", "40", "", "60", "", "80", "", "100"],
                 size_mm=13)
    p.text(0.22, 0.925, "ANTENNA TUNING", 15)
    p.knob_scale(0.81, 0.51, 30, -60, 60, 2, ["FIXED", "TRAIL."], size_mm=13)
    p.text(0.81, 0.91, "ANTENNA", 15)
    return p.img


# Komórki atlasu (kolumna, wiersz) -> rysunek; zgodnie z UV modelu.
CELLS = {
    (0, 0): lambda: tuning_unit(*TUNING_UNITS[0]),
    (1, 0): lambda: tuning_unit(*TUNING_UNITS[1]),
    (2, 0): lambda: tuning_unit(*TUNING_UNITS[2]),
    (3, 0): lambda: tuning_unit(*TUNING_UNITS[3]),
    (0, 1): lambda: tuning_unit(*TUNING_UNITS[4], meter=True),
    (1, 1): antenna_unit,
    (2, 1): transmitter,
    (3, 1): receiver,
    (0, 2): power_supply,
}


def main():
    atlas = Image.new("RGB", (ATLAS, ATLAS), PAINT_EDGE)
    for (c, r), fn in CELLS.items():
        img = fn().resize((CELL - 16, CELL - 16), Image.LANCZOS)
        atlas.paste(img, (c * CELL + 8, r * CELL + 8))
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    atlas.save(OUT, optimize=True)
    print("zapisano", OUT)


if __name__ == "__main__":
    main()
