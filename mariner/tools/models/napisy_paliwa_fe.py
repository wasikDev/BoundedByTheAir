# Napisy tablicy paliwa mechanika (AN 01-35ED-1 rys. 26): atlas z STATION_FE.glb (STATION_FE_Image_12.png) z wypełnionymi
# pustymi tabliczkami. Położenia zaworów z game/src/Sim/KabinaMechanik.cs. Treść tabliczek nie pochodzi z rysunku (ocena, dla czytelności).
#   python3 napisy_paliwa_fe.py STATION_FE_Image_12.png FE_PALIWO_NAPISY.png
import sys
from PIL import Image, ImageDraw, ImageFont

FONT = "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"
im = Image.open(sys.argv[1]).convert("RGB")
d = ImageDraw.Draw(im)
f = lambda n: ImageFont.truetype(FONT, n)
CIEMNY, JASNY = (28, 28, 26), (222, 218, 200)


def tabliczka(ramka, tlo, kolor, wiersze):
    """wiersze: (tekst, rozmiar[, kolumna x]); bez kolumny = na środku, pionowo równo rozłożone"""
    x0, y0, x1, y1 = ramka
    d.rectangle(ramka, fill=tlo)
    krok = (y1 - y0) / len(wiersze)
    for i, w in enumerate(wiersze):
        y = y0 + krok * (i + 0.5)
        for tekst, rozm, *kol in (w if isinstance(w, list) else [w]):
            if kol: d.text((x0 + kol[0], y), tekst, kolor, f(rozm), anchor="lm")
            else: d.text(((x0 + x1) / 2, y), tekst, kolor, f(rozm), anchor="mm")


# duża tabliczka nad zaworami (uv 0,508–0,99 × 0,02–0,42)
tabliczka((1050, 26, 2020, 424), (190, 186, 172), CIEMNY, [
    ("FUEL VALVES - CLOCKWISE FROM OFF", 42),
    [("ENGINE L, R", 31, 24), ("SERVICE - HULL - BOMB BAY - DRAIN", 31, 290)],
    [("HULL TANK", 31, 24), ("FORWARD - CENTER - AFT", 31, 290)],
    [("CROSSOVER", 31, 24), ("CROSSOVER - DEFUEL HULL", 31, 290)],
    [("AUX, HEATER", 31, 24), ("ON", 31, 290)],
    [("STRAINER", 31, 24), ("DRAIN", 31, 290)],
])
tabliczka((1055, 514, 1482, 726), (214, 207, 184), CIEMNY, [("CAUTION", 44), ("SHUT OFF VALVES", 34), ("OF A DEAD ENGINE", 34)])
im.save(sys.argv[2])
