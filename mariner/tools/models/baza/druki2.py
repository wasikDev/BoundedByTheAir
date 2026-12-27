# Drugi atlas napisów bazy (1024 × 1024): szyldy i papiery wnętrz (wnetrza.py). Treść i rysunki własne, zgadnięte, w duchu epoki.
#   python3 druki2.py KATALOG      (font Bebas Neue, OFL: github.com/google/fonts/ofl/bebasneue)
import math, os, random, sys
from PIL import Image, ImageDraw, ImageFont, ImageFilter
WY = sys.argv[1]; S = 2
F = next(p for p in (os.path.expanduser("~/.fonts/BebasNeue.ttf"), "/usr/share/fonts/opentype/bebas-neue/BebasNeue-Bold.otf") if os.path.exists(p))
M = "/usr/share/fonts/truetype/liberation/LiberationMono-Bold.ttf"
def f(n, p=F): return ImageFont.truetype(p, int(n * S))
im = Image.new("RGB", (1024 * S, 1024 * S), (200, 195, 180)); d = ImageDraw.Draw(im); los = random.Random(202)
BIAL, CZAR, OLIW, CZER, NIEB, PAP = (214, 208, 190), (28, 28, 26), (66, 70, 46), (140, 30, 24), (36, 54, 88), (212, 203, 176)
def R(x0, y0, x1, y1, kol, ram=None, w=2): d.rectangle([x0 * S, y0 * S, x1 * S - 1, y1 * S - 1], fill=kol, outline=ram, width=w * S)
def T(x, y, t, n, k=CZAR, a="mm", p=F, maks=0):
    while maks and f(n, p).getlength(t) > maks * S: n -= .5
    d.text((x * S, y * S), t, font=f(n, p), fill=k, anchor=a)
def szyld(x, y, tlo, tusz, a, b):
    R(x, y, x + 512, y + 128, tlo); d.rectangle([(x + 6) * S, (y + 6) * S, (x + 505) * S, (y + 121) * S], outline=tusz, width=3 * S); T(x + 256, y + 48, a, 66, tusz, maks=440); T(x + 256, y + 98, b, 28, tusz, maks=440)
szyld(0, 0, OLIW, BIAL, "CREW QUARTERS", "VP-202  QUIET - MEN SLEEPING"); szyld(512, 0, BIAL, CZAR, "MESS HALL", "0530-0730   1130-1300   1700-1830")
szyld(0, 128, OLIW, BIAL, "AEROLOGY", "WEATHER FOR FLIGHT CREWS"); szyld(512, 128, BIAL, CZER, "PARACHUTE LOFT", "SURVIVAL GEAR - NO SMOKING")
def kartka(x, y, w, h, tyt, linie, n=15, kol=PAP, tk=CZAR):
    R(x, y, x + w, y + h, kol); T(x + w / 2, y + 22, tyt, 25, tk, maks=w - 20); d.line([(x + 14) * S, (y + 38) * S, (x + w - 14) * S, (y + 38) * S], fill=tk, width=2 * S)
    for i, l in enumerate(linie): T(x + 14, y + 56 + i * (h - 66) / max(1, len(linie)), l, n, (46, 44, 40), "lm", M, maks=w - 26)
kartka(0, 256, 256, 320, "CHOW TODAY", ["BREAKFAST", " POWDERED EGGS", " TOAST  JAM  COFFEE", "DINNER", " BEEF STEW  RICE", " CANNED PEACHES", "SUPPER", " SPAM  BEANS  BREAD", " COFFEE", "", "TAKE ALL YOU WANT", "EAT ALL YOU TAKE"], 14)
kartka(256, 256, 256, 320, "NOTICE", ["TAKE ATABRINE DAILY.", "SHAKE OUT YOUR BOOTS.", "", "BLACKOUT AT CONDITION", "RED. HELMET ON, INTO", "THE SHELTER.", "", "NO SWIMMING OFF THE", "SEAPLANE RAMP.", "", "MAIL CALL 1300."], 14)
R(512, 256, 768, 576, PAP); R(512, 256, 768, 300, NIEB); T(640, 279, "FEBRUARY 1944", 32, BIAL)      # 1 lutego 1944 = wtorek
for i, t in enumerate("SMTWTFS"): T(530 + i * 36, 318, t, 20, CZER if i == 0 else CZAR)
for dz in range(1, 30):
    i, w = (dz + 1) % 7, (dz + 1) // 7; T(530 + i * 36, 350 + w * 46, str(dz), 24, CZER if i == 0 else CZAR)
    if dz < 10: x, y = 530 + i * 36, 350 + w * 46; d.line([(x - 12) * S, (y - 12) * S, (x + 12) * S, (y + 12) * S], fill=CZER, width=2 * S)
kartka(768, 256, 256, 320, "TIDES - MAJURO", [f"FEB {dz:02d}  {h // 60:02d}{h % 60:02d}  {a:.1f}" for dz, h, a in ((10, 251, 5.1), (10, 626, .9), (10, 1000, 4.8), (11, 292, 5.0), (11, 668, 1.0), (11, 1041, 4.6), (12, 334, 4.8), (12, 711, 1.2), (12, 1084, 4.3))] + ["HEIGHTS IN FEET"], 15)
for i in range(4):      # zdjęcia z domu: sepia, białe brzegi
    x = i * 128; R(x, 576, x + 128, 704, (222, 214, 196)); R(x + 8, 584, x + 120, 688, (176, 156, 124)); ci, ja = (70, 54, 38), (208, 190, 156)
    P = lambda p, k: d.polygon([((x + a) * S, (576 + b) * S) for a, b in p], fill=k); E = lambda a, b, r, q, k: d.ellipse([(x + a - r) * S, (576 + b - q) * S, (x + a + r) * S, (576 + b + q) * S], fill=k)
    R(x + 8, 652, x + 120, 688, (126, 106, 78))
    if i == 0: P([(24, 82), (24, 52), (60, 30), (96, 52), (96, 82)], ci); P([(18, 54), (60, 26), (102, 54), (60, 34)], ja); [R(x + a, 634, x + a + 12, 650, ja) for a in (34, 74)]; R(x + 53, 636, x + 66, 658, ja)
    if i == 1: E(64, 46, 17, 20, ci); E(64, 50, 12, 15, ja); P([(34, 112), (44, 76), (64, 68), (84, 76), (94, 112)], ci)
    if i == 2: [(E(a, 50, 8, 9, ja), E(a, 45, 9, 7, ci), P([(a - 15, 112), (a - 11, 62), (a + 11, 62), (a + 15, 112)], ci)) for a in (46, 82)]
    if i == 3: P([(30, 88), (98, 88), (88, 100), (40, 100)], ci); P([(62, 26), (62, 84), (30, 84)], ja); P([(66, 34), (66, 84), (92, 84)], ja)
for i, (t, u, k) in enumerate((("COFFEE", "ROASTED GROUND", (120, 34, 26)), ("PEACHES", "IN SYRUP", (196, 120, 44)), ("BEANS", "WITH PORK", (60, 84, 48)), ("LUNCH MEAT", "U.S. NAVY", (44, 62, 100)))):
    x = 512 + i * 128; R(x, 576, x + 128, 704, k); R(x, 606, x + 128, 664, BIAL); T(x + 64, 628, t, 30, k, maks=112); T(x + 64, 652, u, 14, CZAR); R(x, 584, x + 128, 590, BIAL); R(x, 684, x + 128, 690, BIAL)
for i in range(8):      # karty do gry
    x = i * 64; R(x, 704, x + 64, 832, (226, 222, 210), (90, 86, 80), 1); k = CZER if i % 2 else CZAR; T(x + 14, 724, "AK98QJ75"[i], 28, k); T(x + 50, 812, "AK98QJ75"[i], 28, k)
    for y in (752, 784): d.polygon([((x + 32 + a) * S, (y + b) * S) for a, b in ((0, -12), (10, 0), (0, 12), (-10, 0))], fill=k)
ZOL, CZ, NB, BI, CC = (206, 168, 52), (166, 36, 30), (34, 60, 112), (222, 218, 206), (30, 30, 30)      # flagi kodu sygnałowego
for i, (a, b, u) in enumerate(((BI, NB, "v"), (CZ, CZ, ""), (NB, CZ, "c"), (ZOL, NB, "h"), (NB, BI, "p"), (CZ, ZOL, "x"), (ZOL, CC, "s"), (BI, CZ, "x2"), (CZ, BI, "v"), (BI, CZ, "p"), (NB, ZOL, "v"), (CC, ZOL, "s"), (BI, NB, "x2"), (ZOL, ZOL, ""), (NB, BI, "c"), (CZ, BI, "p"))):
    x, y = 512 + 64 * (i % 8), 704 + 64 * (i // 8); R(x, y, x + 64, y + 64, a)
    if u == "v": R(x + 32, y, x + 64, y + 64, b)
    if u == "h": R(x, y + 32, x + 64, y + 64, b)
    if u == "c": R(x + 16, y, x + 48, y + 64, b); R(x, y + 24, x + 64, y + 40, BI)
    if u == "p": R(x + 16, y + 16, x + 48, y + 48, b)
    if u == "x": d.polygon([(x * S, y * S), ((x + 64) * S, y * S), (x * S, (y + 64) * S)], fill=b)
    if u == "x2": [d.line([(x + p) * S, (y + q) * S, (x + r) * S, (y + t) * S], fill=b, width=14 * S) for p, q, r, t in ((0, 0, 64, 64), (64, 0, 0, 64))]
    if u == "s": [R(x + 13 * j, y, x + 13 * j + 7, y + 64, b) for j in range(5)]
R(0, 832, 192, 1024, (220, 214, 196))      # maszynopis
for i in range(14): T(14, 850 + i * 12, " ".join("".join(los.choice("AEINORSTLDHU") for _ in range(los.randint(2, 7))) for _ in range(5))[:los.choice((30, 30, 24, 14))], 8, (60, 58, 54), "lm", M)
R(192, 832, 384, 1024, (208, 206, 186))      # arkusz mapy morskiej
for i in range(1, 6): d.line([(192 + 32 * i) * S, 832 * S, (192 + 32 * i) * S, 1024 * S], fill=(150, 150, 140), width=S); d.line([192 * S, (832 + 32 * i) * S, 384 * S, (832 + 32 * i) * S], fill=(150, 150, 140), width=S)
for r, k in ((70, (150, 170, 166)), (54, (184, 176, 140))):
    p = [(288 + r * 1.1 * math.cos(a) + 8 * math.sin(3 * a), 926 + r * .8 * math.sin(a) + 7 * math.cos(4 * a)) for a in [i * math.pi / 24 for i in range(48)]]; d.polygon([(a * S, b * S) for a, b in p], outline=k, width=4 * S)
for _ in range(60): T(los.uniform(200, 376), los.uniform(840, 1016), str(los.randint(4, 38)), 8, (70, 80, 90))
d.line([210 * S, 1000 * S, 330 * S, 880 * S], fill=CZER, width=2 * S)
R(384, 832, 640, 1024, (222, 216, 200))      # taśma barografu: dwa garby na dobę
for i in range(1, 16): d.line([(384 + 16 * i) * S, 832 * S, (384 + 16 * i) * S, 1024 * S], fill=(196, 150, 130), width=S)
for i in range(1, 10): d.line([384 * S, (832 + 19 * i) * S, 640 * S, (832 + 19 * i) * S], fill=(196, 150, 130), width=S)
d.line([((384 + i) * S, (920 + i * .10 + 14 * math.sin(i / 256 * 4 * math.pi)) * S) for i in range(0, 230)], fill=NIEB, width=2 * S)
kartka(640, 832, 192, 192, "PHONE", ["TOWER       11", "OPERATIONS  14", "BOAT POOL   17", "SICK BAY    21", "MESS        25", "AEROLOGY    30"], 12)
R(832, 832, 1024, 928, (84, 84, 66)); T(928, 866, "LIFE RAFT", 38, (190, 184, 150), maks=170); T(928, 902, "MK IV - 4 MAN", 24, (190, 184, 150))
R(832, 928, 1024, 1024, (150, 132, 92)); T(928, 962, "PARACHUTE", 34, (44, 38, 30), maks=170); T(928, 998, "PACKED 2-7-44", 24, (44, 38, 30))
im = im.resize((1024, 1024), Image.LANCZOS); im.save(f"{WY}/druki2.png")
