# Tarcze i tabliczki mechanika: cyfry, grubsze kreski i czytelne litery w atlasach STATION_FE.glb (uwaga usera 2026-12-23: „popraw czytelność
# paneli i napisów przy przyrządach”). Podmienia trzy obrazy w buforze GLB, siatki i węzły bez zmian.
#   MAT_FE_DialAtlas        tarcze 27-1…27-26 i ich tabliczki (GPT zostawił zegary bez cyfr, a tabliczki jako kropki)
#   MAT_FE_SwitchDialAtlas  amperomierze i woltomierz 28-8, 9, 23, 24, 25
#   MAT_FE_SwitchLabels     tabliczki przełączników: te same treści (nadruki_atlas_fe.py), większe i grubsze litery
# Cyfry wynikają ze skal wskazówek w grze (KokpitMechanik.cs, PokazMechanika), nie z fotografii tarcz. Zmiana skali w grze = zmiana tutaj.
# Kolorowe strefy (KokpitStrefy.cs) leżą NA ZEWNĄTRZ kresek: 205–247 px od środka na zwykłych zegarach, 100–128 px na CHT i CARB AIR.
# Wejście: STATION_FE.glb po nadruki_atlas_fe.py, a PRZED tym skryptem (drugi przebieg pogrubiłby duże litery jeszcze raz).
#
# Użycie: python3 -I tarcze_fe.py <STATION_FE.glb> <wyjście.glb> [<katalog na podgląd atlasów>]
import io, json, math, os, struct, sys
from PIL import Image, ImageDraw, ImageFilter, ImageFont

WE, WY = sys.argv[1:3]
PODGLAD = sys.argv[3] if len(sys.argv) > 3 else None
FONT = "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"
WASKI = "/usr/share/fonts/truetype/dejavu/DejaVuSansCondensed-Bold.ttf"
TLO, LITERY, TLO_TAB = (18, 20, 19), (240, 236, 218), (22, 22, 20)
KOM = 512


def f(px, plik=FONT): return ImageFont.truetype(plik, px)


class Komorka:
    """Jedna tarcza atlasu; kąty w stopniach od godz. 12 zgodnie z zegarem, jak w grze."""
    def __init__(self, atlas, kol, wiersz):
        self.img = Image.new("RGB", (KOM, KOM), TLO); self.d = ImageDraw.Draw(self.img)
        self.atlas, self.poz = atlas, (kol * KOM, wiersz * KOM)

    def pkt(self, kat, r, o=(256, 256)):
        a = math.radians(kat); return o[0] + r * math.sin(a), o[1] - r * math.cos(a)

    def kreska(self, kat, r0, r1, w, o=(256, 256)): self.d.line([self.pkt(kat, r0, o), self.pkt(kat, r1, o)], LITERY, w)

    def tekst(self, x, y, t, px): self.d.text((x, y), t, LITERY, f(px), anchor="mm")

    def skala(self, v0, v1, k0, k1, cyfry, drobne, r=214, rc=160, px=44, o=(256, 256), dlug=(26, 14), napis=str):
        """cyfry: wartości z cyfrą i długą kreską; drobne: krok krótkich kresek"""
        kat = lambda v: k0 + (k1 - k0) * (v - v0) / (v1 - v0)
        n = round((v1 - v0) / drobne)
        for i in range(n + 1): self.kreska(kat(v0 + i * drobne), r - dlug[1], r, 4, o)
        for v in cyfry:
            self.kreska(kat(v), r - dlug[0], r, 8, o)
            t = napis(v); self.tekst(*self.pkt(kat(v), rc - 14 * (len(t) > 2 and rc < r), o), t, px)      # trzy cyfry: dalej od kresek

    def wstaw(self): self.atlas.paste(self.img, self.poz)


def okragla(a, kol, w, nazwa, jedn, v0, v1, cyfry, drobne, napis=str, lr=False, px=44, r=214):
    t = Komorka(a, kol, w)
    t.skala(v0, v1, -135, 135, cyfry, drobne, napis=napis, px=px, r=r, rc=r - 54)
    t.tekst(256, 196, nazwa, 28)
    t.tekst(256, 340, jedn, 28)
    if lr: t.tekst(256, 392, "L  R", 34)
    t.wstaw()


def lukowa(a, kol, w, nazwa, jedn, v0, v1, cyfry, drobne):
    t = Komorka(a, kol, w)
    t.skala(v0, v1, -60, 60, cyfry, drobne, r=203, rc=148, px=48 if v1 < 200 else 40, dlug=(28, 15))
    t.tekst(256, 335, nazwa, 44); t.tekst(256, 390, jedn, 38)
    t.wstaw()


def podwojna(a, kol, w, nazwa, v0, v1, cyfry, drobne):
    """dwie wskazówki: oś lewego silnika po lewej (x 108), prawego po prawej (393); skale w środku tarczy, cyfry między nimi i nad"""
    t = Komorka(a, kol, w)
    for os_x, k0, k1, zn in ((108, 132, 48, 1), (393, -132, -48, -1)):
        o = (os_x, 256); kat = lambda v: k0 + (k1 - k0) * (v - v0) / (v1 - v0)
        for i in range(round((v1 - v0) / drobne) + 1): t.kreska(kat(v0 + i * drobne), 88, 98, 4, o)
        for v in cyfry: t.kreska(kat(v), 80, 98, 7, o)
    for v in cyfry:    # wspólne cyfry na osi tarczy, na wysokości kresek obu skal
        k = 132 - 84 * (v - v0) / (v1 - v0)
        y = 256 - 142 * math.cos(math.radians(k)) * 1.12
        t.tekst(250, y, str(v), 31)
    t.tekst(256, 62, nazwa, 40); t.tekst(256, 446, "°C", 38)
    t.tekst(66, 170, "L", 44); t.tekst(434, 170, "R", 44)
    t.wstaw()


def tabliczka(a, kol, w, mm, *linie):
    """Tabliczka 40 × 6,3 mm itp. jest rozciągnięta na kwadratową komórkę: rysunek w skali 20 px/mm, potem do 512 × 512."""
    W, H = round(mm[0] * 20), round(mm[1] * 20)
    im = Image.new("RGB", (W, H), TLO_TAB); d = ImageDraw.Draw(im)
    d.rectangle([5, 5, W - 6, H - 6], outline=(120, 118, 104), width=4)
    px = int((H - 24) / len(linie) / 0.80)
    while max(d.textlength(l, font=f(px)) for l in linie) > W - 36: px -= 1
    for i, l in enumerate(linie): d.text((W / 2, H / 2 + (i - (len(linie) - 1) / 2) * (H - 20) / len(linie)), l, LITERY, f(px), anchor="mm")
    a.paste(im.resize((KOM, KOM), Image.LANCZOS), (kol * KOM, w * KOM))


def tarcze(a):
    for i in range(3): podwojna(a, i, 0, "CHT", 0, 350, (0, 100, 200, 300), 25)
    okragla(a, 3, 0, "MAN PRESS", "IN HG", 10, 75, range(10, 71, 10), 2.5, lr=True)
    okragla(a, 4, 0, "OIL PRESS", "PSI", 0, 150, range(0, 151, 25), 5, lr=True)
    okragla(a, 5, 0, "FUEL PRESS", "PSI", 0, 25, range(0, 26, 5), 1, lr=True)
    lukowa(a, 6, 0, "OIL TEMP", "°C", 0, 120, (0, 40, 80, 120), 10)
    okragla(a, 7, 0, "RPM", "X 100", 0, 3500, range(0, 3501, 500), 100, napis=lambda v: str(v // 100), lr=True)
    lukowa(a, 0, 1, "OIL TEMP", "°C", 0, 120, (0, 40, 80, 120), 10)
    lukowa(a, 1, 1, "AIR TEMP", "°C", -50, 50, (-50, -25, 0, 25, 50), 5)
    okragla(a, 2, 1, "BMEP", "PSI", 0, 300, range(0, 301, 50), 10, lr=True)
    okragla(a, 3, 1, "FUEL FLOW", "100 LB/HR", 100, 1000, range(100, 1001, 100), 50, napis=lambda v: str(v // 100), lr=True)
    podwojna(a, 4, 1, "CARB AIR", -50, 50, (-50, -25, 0, 25, 50), 10)
    # poziom paliwa: licznik u góry jest w modelu atrapą, wskazówka ma oś (248, 365)
    t = Komorka(a, 5, 1)
    t.tekst(256, 50, "FUEL LEVEL", 44)
    t.d.rounded_rectangle([46, 92, 464, 172], 18, outline=LITERY, width=5)
    t.d.text((256, 132), "SELECTED HULL TANK", LITERY, f(32, WASKI), anchor="mm")
    t.skala(0, 1, -70, 70, (0, 0.25, 0.5, 0.75, 1), 0.125, r=172, rc=112, px=40, o=(248, 365), dlug=(24, 14),
            napis=lambda v: {0: "E", 0.25: "¼", 0.5: "½", 0.75: "¾", 1: "F"}[v])
    t.wstaw()
    t = Komorka(a, 6, 1)
    for m in range(60): t.kreska(m * 6, 202, 216, 4)
    for h in range(1, 13): t.kreska(h * 30, 190, 216, 8); t.tekst(*t.pkt(h * 30, 158), str(h), 48)
    t.tekst(256, 336, "CLOCK", 28); t.wstaw()
    okragla(a, 7, 1, "DE-ICER", "PSI", 0, 20, range(0, 21, 5), 1, px=50)
    lukowa(a, 0, 2, "OIL TEMP", "°C", 0, 120, (0, 40, 80, 120), 10)
    okragla(a, 1, 2, "OIL PRESS", "PSI", 0, 100, range(0, 101, 20), 5, px=48, r=195)   # strefa od 197 px
    lukowa(a, 2, 2, "CHT", "°C", 0, 300, (0, 100, 200, 300), 25)
    # tabliczki: w modelu były same kropki; treść = nazwa zegara obok (przypuszczalna, bez źródła)
    for i in range(3): tabliczka(a, 3 + i, 2, (40, 6.3), f"HEAD TEMP {i + 1}")
    tabliczka(a, 6, 2, (32, 8.1), "OIL TEMP L"); tabliczka(a, 7, 2, (32, 8.1), "OIL TEMP R")
    tabliczka(a, 0, 3, (49.4, 8.8), "ENGINE RPM"); tabliczka(a, 1, 3, (40.7, 15), "FUEL FLOW", "PER ENGINE")
    tabliczka(a, 2, 3, (162.8, 12.5), "FUEL LOW LEVEL WARNING LIGHTS")
    tabliczka(a, 3, 3, (32, 8.1), "APU OIL TEMP"); tabliczka(a, 4, 3, (29.3, 11.3), "APU OIL", "PRESSURE"); tabliczka(a, 5, 3, (37.4, 8.1), "APU HEAD TEMP")


def mierniki(a):
    for kol, os_, k0, k1, v0, v1, cyfry, drobne, jedn in (
            (0, (255, 358), -45, 45, 0, 150, (0, 50, 100, 150), 10, "AMP"), (1, (255, 358), -45, 45, 0, 300, (0, 100, 200, 300), 20, "AMP"),
            (2, (313, 355), -113, -25, 0, 30, (0, 10, 20, 30), 2, "VOLT"), (3, (255, 358), -45, 45, 0, 300, (0, 100, 200, 300), 20, "AMP"),
            (4, (255, 368), -45, 45, -150, 150, (-150, 0, 150), 25, "AMP")):
        t = Komorka(a, kol, 0)
        if kol == 2:     # strefy woltomierza na 209–240 px: cyfry po wewnętrznej
            t.skala(v0, v1, k0, k1, cyfry, drobne, r=206, rc=146, px=44, o=os_, dlug=(26, 14)); t.tekst(360, 425, jedn, 40)
        else:            # reszta bez stref: cyfry nad skalą
            t.skala(v0, v1, k0, k1, cyfry, drobne, r=206, rc=244, px=44, o=os_, dlug=(28, 16)); t.tekst(256, 440, jedn, 40)
            t.d.arc([os_[0] - 206, os_[1] - 206, os_[0] + 206, os_[1] + 206], -135, -45, LITERY, 4)
        t.wstaw()


# tabliczki przełączników: (prostokąt tabliczki w modelu z UV) → (pas na napis: y, wysokość) i treść z nadruki_atlas_fe.py
def przelaczniki(a):
    tresc = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "nadruki_atlas_fe.py"), encoding="utf-8").read()
    ns = {}
    exec(tresc[tresc.index("SZYNY = "):tresc.index("def czytaj")], ns)      # ta sama lista miejsc i treści, bez kopiowania
    a.paste(a.filter(ImageFilter.MaxFilter(3)))                            # duże napisy modelu (OIL, COWL, INVERTER…): grubsza kreska
    d = ImageDraw.Draw(a)
    d.rectangle([695, 226, 1416, 292], fill=(24, 24, 22))                  # model miał tu resztki kropek przekreślające litery
    for x, t in ((782, "OIL DIL"), (965, "BOOST L"), (1143, "BOOST R"), (1318, "OIL DIL")): d.text((x, 266), t, LITERY, f(36, WASKI), anchor="mm")
    for (x, y, w, h), t in ns["MIEJSCA"].items():
        x0, x1 = next(((p[0], p[2]) for p in PLYTY if p[0] - 4 <= x + w / 2 <= p[2] + 4 and p[1] - 4 <= y + h / 2 <= p[3] + 4))
        gora = max(y - 11, next(p[1] for p in PLYTY if p[0] == x0 and p[1] - 4 <= y + h / 2 <= p[3] + 4) + 1)
        dol = min(y + h + 11, next(p[3] for p in PLYTY if p[0] == x0 and p[1] - 4 <= y + h / 2 <= p[3] + 4) - 1)
        linie = t.lstrip("^").split("|")
        if t.startswith("GEN FIELD"): linie = [t.replace("FIELD|", "FLD "), ""]      # druga linia chowała się pod białym polem
        d.rectangle([x0 + 2, gora, x1 - 2, dol], fill=(24, 24, 22))
        px = min(int((dol - gora) / len(linie) * 0.98), 40 if t == "POWER ON" else 27)
        while max(d.textlength(l, font=f(px, WASKI)) for l in linie) > x1 - x0 - 8: px -= 1
        for k, l in enumerate(linie):
            d.text(((x0 + x1) / 2, (gora + dol) / 2 + (k - (len(linie) - 1) / 2) * px * 1.0), l, LITERY, f(px, WASKI), anchor="mm")


PLYTY = [(219, 918, 481, 950), (586, 918, 849, 950), (936, 918, 1199, 950), (1281, 918, 1543, 950), (1607, 918, 1870, 950), (887, 950, 1225, 1047),
         (957, 1122, 1144, 1186), (429, 1211, 575, 1549), (1508, 1211, 1654, 1549), *[(193 + round(142.1 * i), 1675, 321 + round(142.1 * i), 2104) for i in range(12)],
         (120, 2158, 265, 2577), (464, 2303, 668, 2582), (295, 2370, 464, 2579), (1736, 3234, 1940, 3605), (1316, 3318, 1415, 3586), (1421, 3318, 1520, 3586),
         (251, 3621, 356, 3905), (356, 3621, 461, 3905), (677, 3621, 782, 3905)]

# ------------------------------------------------------------------ GLB
b = open(WE, "rb").read(); assert b[:4] == b"glTF"
dl = struct.unpack_from("<I", b, 12)[0]; js = json.loads(b[20:20 + dl])
o = 20 + dl; bin_ = b[o + 8:o + 8 + struct.unpack_from("<I", b, o)[0]]
nowe = {}
for nazwa, rob in (("MAT_FE_DialAtlas", tarcze), ("MAT_FE_SwitchDialAtlas", mierniki), ("MAT_FE_SwitchLabels", przelaczniki)):
    m = next(m for m in js["materials"] if m["name"] == nazwa)
    im = js["images"][js["textures"][m["pbrMetallicRoughness"]["baseColorTexture"]["index"]]["source"]]
    v = js["bufferViews"][im["bufferView"]]; p = v.get("byteOffset", 0)
    a = Image.open(io.BytesIO(bin_[p:p + v["byteLength"]])).convert("RGB")
    rob(a)
    buf = io.BytesIO(); a.save(buf, "PNG"); nowe[im["bufferView"]] = buf.getvalue()
    if PODGLAD: a.save(os.path.join(PODGLAD, nazwa + ".png"))
nb = bytearray()
for i, v in sorted(enumerate(js["bufferViews"]), key=lambda t: t[1].get("byteOffset", 0)):
    p = v.get("byteOffset", 0); dane = nowe.get(i) or bin_[p:p + v["byteLength"]]
    nb += b"\0" * (-len(nb) % 4); v["byteOffset"] = len(nb); v["byteLength"] = len(dane); nb += dane
nb += b"\0" * (-len(nb) % 4)
js["buffers"][0]["byteLength"] = len(nb)
j = json.dumps(js, separators=(",", ":")).encode(); j += b" " * (-len(j) % 4)
with open(WY, "wb") as w:
    w.write(struct.pack("<III", 0x46546C67, 2, 28 + len(j) + len(nb)) + struct.pack("<II", len(j), 0x4E4F534A) + j + struct.pack("<II", len(nb), 0x004E4942) + nb)
print(f"podmieniono {len(nowe)} atlasy, GLB {len(b)} → {28 + len(j) + len(nb)} B")
