# Napisy bazy (jeden atlas 1024 × 1024) i podglądy mapy oraz tablicy do renderów. Treść tablic zgadnięta, w duchu epoki; odległości na drogowskazie liczone.
import sys, math
from PIL import Image, ImageDraw, ImageFont
WY = sys.argv[1]
F = "/usr/share/fonts/opentype/bebas-neue/BebasNeue-Bold.otf"
def f(n): return ImageFont.truetype(F, n)
im = Image.new("RGB", (1024, 1024), (200, 195, 180)); d = ImageDraw.Draw(im)
def szyld(x0, y0, x1, y1, tlo, tusz, linie, ramka=True):
    d.rectangle([x0, y0, x1, y1], fill=tlo)
    if ramka: d.rectangle([x0 + 6, y0 + 6, x1 - 7, y1 - 7], outline=tusz, width=3)
    W, H = x1 - x0, y1 - y0
    for t, h, y in linie:
        n = int(h * H)
        while f(n).getlength(t) > W * .88: n -= 1
        d.text((x0 + W / 2, y0 + y * H), t, font=f(n), fill=tusz, anchor="mm")
BIAL, CZAR, OLIW, CZER = (214, 208, 190), (28, 28, 26), (66, 70, 46), (140, 30, 24)
szyld(0, 0, 512, 128, OLIW, BIAL, [("BRIEFING", .50, .36), ("PATROL AIRCRAFT", .22, .74)])
szyld(512, 0, 1024, 128, BIAL, CZAR, [("HARBOR CAPTAIN", .42, .38), ("MAJURO ATOLL", .24, .75)])
szyld(0, 128, 512, 256, BIAL, CZAR, [("BOAT LANDING", .44, .38), ("FLIGHT CREWS ONLY", .24, .75)])
szyld(512, 128, 1024, 256, BIAL, CZER, [("DANGER", .44, .34), ("GASOLINE - NO SMOKING", .26, .74)])
R = 3440.07 * 1.1508   # mile lądowe
def nm(a, b, c, e):
    a, b, c, e = map(math.radians, (a, b, c, e)); return R * math.acos(math.sin(a) * math.sin(c) + math.cos(a) * math.cos(c) * math.cos(b - e))
for i, (n, la, lo) in enumerate([("TOKYO", 35.68, 139.75), ("PEARL HARBOR", 21.35, -157.95), ("SAN FRANCISCO", 37.8, -122.4), ("TRUK", 7.4, 151.8), ("KWAJALEIN", 8.72, 167.73)]):
    m = nm(7.12, 171.36, la, lo); print(n, round(m))
    szyld(0, 256 + 64 * i, 512, 320 + 64 * i, BIAL, CZAR, [(f"{n}  {m:,.0f} MI", .62, .5)], False)
# flaga z 48 gwiazdami (1:1,9)
x0, y0, W, H = 512, 256, 486, 256
for k in range(13): d.rectangle([x0, y0 + H * k // 13, x0 + W, y0 + H * (k + 1) // 13], fill=(150, 34, 38) if k % 2 == 0 else (222, 216, 202))
d.rectangle([x0, y0, x0 + int(W * .4), y0 + H * 7 // 13], fill=(34, 42, 78))
for r in range(6):
    for c in range(8):
        cx, cy = x0 + W * .4 * (c + .5) / 8, y0 + H * 7 / 13 * (r + .5) / 6
        d.polygon([(cx + (7 if k % 2 == 0 else 2.8) * math.sin(k * math.pi / 5), cy - (7 if k % 2 == 0 else 2.8) * math.cos(k * math.pi / 5)) for k in range(10)], fill=(226, 222, 210))
# kartki: regulamin (zarys), zegar 24 h, beczka
d.rectangle([512, 512, 704, 768], fill=(206, 198, 172)); d.text((608, 540), "BOAT SCHEDULE", font=f(20), fill=CZAR, anchor="mm")
for k, t in enumerate(["0430  CREW 4", "0600  CREW 7", "0930  CREW 2", "1300  MAIL", "1630  CREW 11", "1900  LAST BOAT"]): d.text((530, 575 + 28 * k), t, font=f(18), fill=(50, 46, 40))
cx, cy = 832, 640; d.rectangle([704, 512, 960, 768], fill=(40, 40, 38)); d.ellipse([cx - 120, cy - 120, cx + 120, cy + 120], fill=(222, 216, 200))
for h in range(24):
    a = h / 24 * 2 * math.pi; d.text((cx + 98 * math.sin(a), cy - 98 * math.cos(a)), str(h if h else 24), font=f(17), fill=CZAR, anchor="mm")
szyld(0, 576, 512, 704, (84, 84, 66), (190, 184, 150), [("U.S.N.  100 OCTANE", .4, .5)], False)
d.rectangle([0, 704, 512, 768], fill=(150, 124, 84)); d.text((256, 736), "U.S.N. - MAJURO - VP-202", font=f(30), fill=(40, 34, 28), anchor="mm")
im.save(f"{WY}/druki.png")
