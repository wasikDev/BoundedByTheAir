# Plakaty do baraku odpraw (atlas 1504 × 512, cztery po 376 × 512). Własne rysunki i treść w duchu epoki (zgadnięte), sylwetki uproszczone.
import sys
from PIL import Image, ImageDraw, ImageFont
F = "/usr/share/fonts/opentype/bebas-neue/BebasNeue-Bold.otf"
f = lambda n: ImageFont.truetype(F, n)
S = 3; W, H = 376 * S, 512 * S
PAP, CZ, CR, NB = (212, 203, 176), (30, 30, 30), (150, 34, 26), (34, 56, 92)
im = Image.new("RGB", (4 * W, H), PAP); d = ImageDraw.Draw(im)
def t(x, y, s, n, k=CZ): 
    n *= S
    while f(n).getlength(s) > W * .86: n -= 2
    d.text((x, y * S), s, font=f(n), fill=k, anchor="mm")
def tlo(i, kol, s1, s2):
    d.rectangle([i * W + 8 * S, 8 * S, (i + 1) * W - 8 * S, H - 8 * S], outline=CZ, width=2 * S); d.rectangle([i * W + 14 * S, 14 * S, (i + 1) * W - 14 * S, 82 * S], fill=kol)
    t(i * W + W / 2, 40, s1, 46, PAP); t(i * W + W / 2, 70, s2, 17, PAP)
def sylwetka(i, silniki, rozp, dl, y0):
    """Rzut z góry, z przodu i z boku. rozp, dl w pikselach."""
    cx = (i + .5) * W; P = lambda p, oy: d.polygon([(cx + a * S, (oy + b) * S) for a, b in p], fill=CZ); r, l = rozp / 2, dl
    def lustro(p): return p + [(-a, b) for a, b in reversed(p)]
    k = r * .075
    P(lustro([(0, 0), (k * .8, l * .05), (k, l * .22), (k * .9, l * .5), (k * .35, l * .97), (0, l)]), y0)
    P(lustro([(0, l * .20), (r * .55, l * .23), (r * .93, l * .29), (r, l * .34), (r * .9, l * .37), (0, l * .47)]), y0)
    P(lustro([(0, l * .84), (r * .33, l * .87), (r * .36, l * .91), (0, l * .95)]), y0)
    if silniki == 2: [P([(z * r * .30 - k * .7, l * .10), (z * r * .30 + k * .7, l * .10), (z * r * .30 + k * .7, l * .45), (z * r * .30 - k * .7, l * .45)], y0) for z in (-1, 1)]
    y1 = y0 + l + 34     # przód
    d.ellipse([cx - k * 1.15 * S, (y1 - k * 1.15) * S, cx + k * 1.15 * S, (y1 + k * 1.15) * S], fill=CZ); P(lustro([(0, 4), (r, -8), (r, -10), (0, -4)]), y1); P([(-2, -k * 2.4), (2, -k * 2.4), (3, 0), (-3, 0)], y1); P(lustro([(0, -k * .8), (r * .34, -k * .9), (r * .34, -k * .9 - 2), (0, -k * .8 - 4)]), y1)
    if silniki == 2: [d.ellipse([cx + (z * r * .30 - k * .8) * S, (y1 - k * .8) * S, cx + (z * r * .30 + k * .8) * S, (y1 + k * .8) * S], fill=CZ) for z in (-1, 1)]
    y2 = y1 + 52         # bok, dziób w lewo
    P([(-l * .5, 0), (-l * .47, -k * .8), (-l * .30, -k), (-l * .24, -k * 1.9), (-l * .10, -k * 2.0), (l * .06, -k), (l * .36, -k * .6), (l * .43, -k * 2.7), (l * .49, -k * 2.6), (l * .50, -k * .3), (l * .2, k * .5), (-l * .2, k * .95), (-l * .47, k * .8)], y2)
tlo(0, CR, "ZEKE", "JAPANESE NAVY FIGHTER"); sylwetka(0, 1, 230, 176, 100); t(W / 2, 446, "SPAN 36 FT   LENGTH 30 FT", 22); t(W / 2, 474, "TWO 20 MM  TWO 7.7 MM", 22); t(W / 2, 495, "TURNS INSIDE YOU. STAY LOW, FLY STRAIGHT", 14, CR)
tlo(1, CR, "BETTY", "JAPANESE NAVY BOMBER"); sylwetka(1, 2, 290, 222, 96); t(1.5 * W, 468, "SPAN 82 FT   LENGTH 64 FT", 22); t(1.5 * W, 492, "TAIL GUN 20 MM", 18)
tlo(2, NB, "CHECK YOUR LIFE JACKET", "BEFORE EVERY FLIGHT")
x = 2.5 * W; G = (214, 160, 34)
for z in (-1, 1): d.rounded_rectangle([x + (z * 46 - 36) * S, 128 * S, x + (z * 46 + 36) * S, 300 * S], 30 * S, fill=G, outline=CZ, width=3 * S)
d.arc([x - 60 * S, 92 * S, x + 60 * S, 200 * S], 180, 360, fill=G, width=26 * S); d.rectangle([x - 88 * S, 250 * S, x + 88 * S, 262 * S], fill=PAP, outline=CZ, width=2 * S)
for j, s in enumerate(("1  CO2 CARTRIDGES IN PLACE", "2  STRAPS SNUG", "3  DYE MARKER AND LIGHT", "INFLATE OUTSIDE THE AIRPLANE")): t(x, 336 + 38 * j, s, 26 if j < 3 else 28, CZ if j < 3 else CR)
tlo(3, NB, "DOWN AT SEA", "WHAT DUMBO NEEDS FROM YOU")
x = 3.5 * W
for k in range(5): d.arc([x - 150 * S, (212 + 13 * k) * S, x - 40 * S, (240 + 13 * k) * S], 200, 340, fill=NB, width=3 * S); d.arc([x - 50 * S, (212 + 13 * k) * S, x + 60 * S, (240 + 13 * k) * S], 200, 340, fill=NB, width=3 * S); d.arc([x + 50 * S, (212 + 13 * k) * S, x + 160 * S, (240 + 13 * k) * S], 200, 340, fill=NB, width=3 * S)
d.rounded_rectangle([x - 78 * S, 180 * S, x + 78 * S, 216 * S], 17 * S, fill=G, outline=CZ, width=3 * S)
for a in (-38, 0, 40): d.ellipse([x + (a - 11) * S, 138 * S, x + (a + 11) * S, 160 * S], fill=CZ); d.rectangle([x + (a - 14) * S, 160 * S, x + (a + 14) * S, 186 * S], fill=CZ)
for j, s in enumerate(("STAY WITH THE RAFT", "SEND POSITION ON 500 KC", "SAVE FLARES UNTIL YOU HEAR ENGINES", "ONE MIRROR SEES 10 MILES")): t(x, 330 + 40 * j, s, 26, CZ if j else CR)
im = im.resize((1504, 512), Image.LANCZOS); im.save(sys.argv[1] + "/plakaty.png")
