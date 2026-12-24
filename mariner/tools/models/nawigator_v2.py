# Stanowisko nawigatora PBM-3D v2 (Claude, Blender 5.3 bpy, 2026-12-24): przyrządy i skrzynki w tej samej formie co radio i radar.
#   python3 nawigator_v2.py -- STARY_STATION_NAV.glb WYJSCIE.glb [KATALOG_TEKSTUR]      (stary GLB = z main 67d8e09)
# Zostają: układ, pivoty PIV_NAV_* z kątami spoczynku (KokpitNawigator.cs), stół, szuflada z mapami, taboret, szafka, wsporniki, bryła D-12.
# Nowe: tablica NAV, wskaźnik Gyro Fluxgate, tabliczka aretażu, skrzynka ściemniaczy, napisy, lakiery, śruby, przetarcia, blat.
# Źródła: A = AN 01-35ED-1 rys. 51 i 52 (układ, czarne skrzynki, jasna listwa stołu, tabliczka CAUTION); B = zegary i gałki jak w radiu;
#  C = treść CAUTION (na rysunku nieczytelna), barwa blatu, przetarcia. Skale tarcz = skale wskazówek w grze.
import sys
import aparatura_lib as L
from aparatura_lib import *

A = sys.argv[sys.argv.index("--") + 1:]; OLD, WYJ = A[:2]; L.OUT = A[2] if len(A) > 2 else "/tmp/nawigator_v2"
SK = wczytaj(OLD); BG = (19, 19, 18, 255)


def ram(x, y, z): return Matrix.Translation((x, -z, y))                 # patrzy na +X; u w prawo = dziób, v do góry
def poz(s): return gabaryt(s, Matrix())                                 # środek (x, −z, y) i wymiar


def model(s): c, d = poz(s); return (c[0], c[2], -c[1]), (d[0], d[2], d[1])


USUN = set()
def usun(warunek):
    for i, s in enumerate(SK):
        if i not in USUN and s["piv"] is None and warunek(s["mat"], *model(s)): USUN.add(i)


wsr = lambda c, x0, x1, y0, y1, z0, z1: x0 <= c[0] <= x1 and y0 <= c[1] <= y1 and z0 <= c[2] <= z1

# ================================================================ tablica NAV (rys. 51 poz. 4)
usun(lambda m, c, d: wsr(c, -.985, -.93, 3.23, 3.49, 5.38, 5.63) and ("paint" not in m))
usun(lambda m, c, d: "NAV_case" in m and wsr(c, -1.02, -.97, 3.3, 3.4, 5.45, 5.55))
FN = ram(-.9515, 3.360, 5.505); W, H = .236, .260
plyta(None, "AP_kreda", FN, pros(W, H, .030, 8), -.072, 0, faz=.005)
s = ark("NAV_P", W, H, 3600); s.wytarcie(60, (140, 140, 136), .0018, rogi=False, w=W - .012, h=H - .012); s.rysy(30)
G = {"ASI": (-(5.558 - 5.505), .040), "ALT": (-(5.452 - 5.505), .040), "CLK": (0, -.066)}
for (u, v), t in zip(G.values(), ("AIR SPEED", "ALTITUDE", "TIME - G.C.T.")): s.cien(u, v - .003, .050, .5)
nadruk(None, "NAV_P", FN, .0003)
for a in (-1, 1):
    for b in (-1, 1): wkret(FN, a * .099, b * .108, .0042)
s = ark("NAV_T", .046, .015, 8000, TAR, (150, 132, 84, 255)); C = (24, 24, 22, 255); wpisz(s, 0, .0022, "NAVIGATOR", .036, 3.4, C); wpisz(s, 0, -.0040, "PBM-3D", .03, 2.0, C); s.prost(-.0218, -.0063, .0218, .0063, outline=C, grub=.0003)
box(None, "AP_mosiadz", FN, (.0005, 0, .1085), (.001, .047, .016), .0003); nadruk(None, "NAV_T", FN, .0012, 0, .1085, TAR)
D = .0820


def tarc(n, D, ppm=8000): s = ark(n, D, D, ppm, TAR, BG); return s


s = tarc("ASI", D); r = .0385; kat = lambda v: -125 + (v - 40) * 1.325
for v in range(40, 241, 5): s.tik(0, 0, r - (.0055 if v % 20 == 0 else .0040 if v % 10 == 0 else .0026), r, kat(v), .0009 if v % 20 == 0 else .0005)
for v in range(40, 241, 20): s.nak(0, 0, .0273, kat(v), str(v), 3.7, g=.00062)
wpisz(s, 0, .0118, "AIR SPEED", .026, 2.7); wpisz(s, 0, -.0125, "KNOTS", .02, 2.7); wpisz(s, 0, -.0335, "U.S. NAVY", .016, 1.6)
s = tarc("ALT", D)
for i in range(50): s.tik(0, 0, r - (.0058 if i % 5 == 0 else .0032), r, i * 7.2, .001 if i % 5 == 0 else .0005)
for i in range(10): s.nak(0, 0, .0268, i * 36, str(i), 5.0, g=.00085)
wpisz(s, 0, .0125, "ALTITUDE", .024, 2.6); wpisz(s, 0, -.0095, "FEET", .02, 2.4); s.prost(-.0072, -.0195, .0072, -.0140, fill=(222, 216, 196, 255)); s.txt(0, -.01675, "29.92", 2.6, C, grub=.0004)
s = tarc("CLK", D)
for m in range(60): s.tik(0, 0, r - (.0052 if m % 5 == 0 else .0028), r, m * 6, .001 if m % 5 == 0 else .0005)
for h in range(1, 13): s.nak(0, 0, .0275, h * 30, str(h), 4.6, g=.0008)
wpisz(s, 0, .0120, "8 DAY", .02, 2.4); wpisz(s, 0, .0075, "CIVIL DATE", .02, 1.5); s.luk(0, -.0150, .0072, 0, 360, .0003)
for i in range(12): s.tik(0, -.0150, .0058, .0072, i * 30, .0003)
for n, (u, v) in G.items(): zegar(FN, u, v, n, D, .0460, .0024, .0135, wkrety=True, n_g=.0118)
u, v = G["CLK"]
toc(None, "AP_bakelit", FN @ T(0, u + .0375, v - .0375), [(0, .0040), (.010, .0040), (.011, .0062), (.017, .0062), (.0178, .0050), (.0178, 0)], 20, fl=lambda i: 1 if i % 2 else .93)
lampa_oslonieta(FN, 0, .0775, .0080)
rest = {"PIV_NAV_ALT_NEEDLE_0": (34, .0215, .0021), "PIV_NAV_ALT_NEEDLE_1": (120, .0350, .0012), "PIV_NAV_ASI_NEEDLE_0": (251, .0345, .0013), "PIV_NAV_CLOCK_NEEDLE_0": (45, .0225, .0020), "PIV_NAV_CLOCK_NEEDLE_1": (120, .0340, .0012)}
for p, (k, l, w) in rest.items(): igla(p, Matrix.Translation(PM[p].translation), k, l, .24, w, .0006)
for n, (u, v) in G.items(): toc(None, "AP_bakelit", FN @ T(.0094, u, v), [(-.003, .0028), (0, .0028), (.0006, .0022), (.0007, 0)], 16)

# ================================================================ Gyro Fluxgate Master Indicator (rys. 52)
usun(lambda m, c, d: wsr(c, -.955, -.905, 3.18, 3.45, 5.73, 5.975) and "paint" not in m)
usun(lambda m, c, d: "ATLAS_4" in m or ("NAV_black" in m and d[2] < .004 and wsr(c, -1.04, -.94, 3.29, 3.40, 5.73, 5.74)))
FG = ram(-.9410, 3.325, 5.855); W, H = .226, .260; V0 = -.010
plyta(None, "AP_kreda", FG, pros(W, H, .004, 3, 0, V0), -.010, 0, faz=.0018)
s = ark("GYR_P", W, H, 3600); s.wytarcie(70, (140, 140, 136), .0022); s.rysy(30); s.cien(0, -.003, .098, .5); wpisz(s, .052, -.1215 - V0, "VARIATION", .030, 2.8); wpisz(s, -.050, -.1215 - V0, "TYPE AN5730", .034, 2.2)
nadruk(None, "GYR_P", FG, .0003, 0, V0)
for a in (-1, 1):
    for b in (.100, .062, -.082, -.120): wkret(FG, a * .098, b, .0055, "AP_nikiel")
D = .166; s = tarc("GYR", D, 6500); r = .0790
for i in range(72): s.tik(0, 0, r - (.0090 if i % 6 == 0 else .0066 if i % 2 == 0 else .0040), r, i * 5, .0015 if i % 6 == 0 else .0008)
for i in range(12): t = {0: "N", 3: "E", 6: "S", 9: "W"}.get(i, str(i * 3)); s.nak(0, 0, .0615, i * 30, t, 8.0 if t in "NESW" else 6.4, g=.0012 if t in "NESW" else .00095)
wpisz(s, 0, .0290, "GYRO FLUXGATE|COMPASS", .060, 3.6, odst=1.7); wpisz(s, 0, .0165, "MASTER INDICATOR", .05, 2.4)
for d in range(-30, 31, 5): s.tik(0, 0, .0395 - (.0045 if d % 10 == 0 else .0028), .0395, 180 + d, .0007)
s.luk(0, 0, .0395, 150, 210, .0004)
for d in range(-30, 31, 10):
    a, b = kier(180 + d, .0310); s.txt(a, b, str(abs(d)), 2.5, ang=d)
a, b = kier(222, .0385); s.txt(a, b, "E", 3); a, b = kier(138, .0385); s.txt(a, b, "W", 3)
zegar(FG, 0, 0, "GYR", D, .0890, .0150, .0270, wkrety=False, n_g=.0245)
for p, k, l, w in (("PIV_NAV_COMPASS_NEEDLE_0", 209, .0700, .0022),): igla(p, Matrix.Translation(PM[p].translation), k, l, .30, w, .0008)
toc(None, "AP_bakelit", FG @ T(.0195, 0, 0), [(-.002, .0052), (.0014, .0052), (.0022, .0042), (.0022, 0)], 24); wkret(FG, 0, 0, .0022, "AP_nikiel", .0216)
p = "PIV_NAV_COMPASS_VARIATION_INDEX"; m = Matrix.Translation(PM[p].translation) @ Cw(182); plyta(p, "AP_czerwien", m, [(-.0030, .0480), (0, .0412), (.0030, .0480)], -.0002, .0003)
wkret(FG, 0, .1030, .0085, "AP_nikiel"); p = "PIV_NAV_COMPASS_VARIATION_KNOB"; m = ram(-.941, 3.206, 5.855); toc(None, "AP_nikiel", m, [(0, .0185), (.004, .0185), (.0052, .0172), (.0052, .0145), (.002, .0142)], 36, cap1=False); toc(None, "AP_stal", m, [(0, .005), (.022, .005)], 12)
galka(p, Matrix.Translation(PM[p].translation) @ T(-.013, 0, 0), .0132, .026, 0, spod=0)
# tabliczka na boku skrzynki (napisy rysowane, na rycinie czytelne tylko CAUTION)
M = Matrix(((0, -1, 0, -.996), (1, 0, 0, -5.7345), (0, 0, 1, 3.342), (0, 0, 0, 1))); s = ark("CAU", .072, .092, 7000); s.prost(-.0335, -.0435, .0335, .0435, outline=WHITE, grub=.0005); wpisz(s, 0, .0345, "CAUTION", .05, 5.2)
for i, t in enumerate(("CAGE GYRO BEFORE", "STARTING INVERTER", "UNCAGE IN LEVEL FLIGHT", "ALLOW 5 MIN. TO WARM", "UP BEFORE USE", "DO NOT OPEN CASE", "RETURN TO NAVAL AIR", "STATION FOR REPAIR")): s.txt(-.0295, .0215 - i * .0078, t, 2.6, a="l", szer=min(1, 21 / max(21, len(t) * 1.02)) * .86)
s.wytarcie(10); nadruk(None, "CAU", M, .0006)

# ================================================================ aretaż (rys. 52) i wyłącznik wzmacniacza
usun(lambda m, c, d: wsr(c, -.99, -.955, 3.48, 3.565, 5.805, 5.905) and "paint" not in m)
FC = ram(-.9730, 3.522, 5.855); s = ark("CAG", .074, .078, 7000); wpisz(s, 0, .0030, "CAGING SWITCH", .060, 3.0); wpisz(s, 0, .0325, "CAGED", .03, 2.4); s.txt(-.022, -.019, "FREE", 2.4); s.txt(.022, -.019, "CAGE", 2.4); s.wytarcie(20, gr=.001); tabl(None, FC, 0, 0, .074, .078, "CAG", .003, wk=[(a * .031, b * .033) for a in (-1, 1) for b in (-1, 1)], r=.008, rw=.0030, faz=.001)
lampka(FC @ T(.003, 0, 0), 0, .0175, .0062, "AP_czerwien"); pp = "PIV_NAV_CAGING_SWITCH"


def dzw_nav(p, plyta_x):
    """dźwigienka obracana w grze wokół osi pionowej Z modelu (−60 = wyłączony): spoczynek jak w starym modelu"""
    o = PM[p].translation; e = max((v - o for s in SK if s["piv"] == p for v in s["V"]), key=lambda q: q.length); nak = o.x - plyta_x; dzwignia(p, Matrix.Translation(o), math.degrees(math.atan2(e.z, e.x)), .95, max(.004, nak))


dzw_nav(pp, -.970)
usun(lambda m, c, d: wsr(c, -.952, -.93, 2.52, 2.62, 5.40, 5.57) and ("metal.001" in m or "ATLAS" in m)); FA = ram(-.9500, 2.535, 5.465)
s = ark("AMP", .120, .020, 6000); wpisz(s, 0, .0035, "GYRO FLUXGATE AMPLIFIER", .108, 4.0); wpisz(s, 0, -.0050, "400 CYCLE  115 VOLT A.C.", .09, 2.4); s.wytarcie(12); tabl(None, FA, -.010, .0690, .120, .020, "AMP", .0070, wk=[(-.056, 0), (.056, 0)])
s = ark("AMS", .024, .040, 7000); s.txt(0, .0155, "ON", 2.6); s.txt(0, -.0155, "OFF", 2.6); s.wytarcie(6, gr=.0006); tabl(None, ram(-.9500, 2.540, 5.557), 0, 0, .024, .040, "AMS", .0050); dzw_nav("PIV_NAV_AMPLIFIER_SWITCH_OPTIONAL", -.945)

# ================================================================ skrzynka ściemniaczy (rys. 51 poz. 2): trzy pokrętła
Q = PM["PIV_NAV_LIGHT_TABLE"].copy(); usun(lambda m, c, d: wsr(c, -.90, -.83, 3.54, 3.645, 5.40, 5.60) and "paint" not in m and "case" not in m)
Q0 = Q @ T(-.0118, 0, 0); s = ark("SCI", .176, .078, 6000); s.wytarcie(30, gr=.0014); wpisz(s, 0, -.0325, "NAVIGATOR'S LIGHTS", .09, 2.8)
for z, t in ((5.557, "COMPASS"), (5.5, "TABLE"), (5.443, "PANEL")):
    u = 5.5 - z; s.txt(u, .0290, t, 3.6, grub=.00062); s.luk(u, 0, .0185, 0, 240, .0005)
    for i in range(9): s.tik(u, 0, .0185, .0212, i * 30, .0006)
    s.txt(u - .0050, .0225, "OFF", 1.9)
tabl(None, Q0, 0, 0, .176, .078, "SCI", .004, wk=[(a * .082, b * .033) for a in (-1, 1) for b in (-1, 1)], r=.004, rw=.0036, faz=.0012); nm = {"COMPASS": 5.557, "TABLE": 5.5, "PANEL": 5.443}
for t in nm: p = "PIV_NAV_LIGHT_" + t; galka(p, PM[p] @ T(-.0070, 0, 0), .0125, .0190, 0, spod=1.15)

# ================================================================ stół: blat, listwa, ślady pracy
s = ark("BLAT", .56, .84, 2100); O = (96, 88, 70); s.rysy(150, .05, (110, 100, 80), (30, 90)); s.rysy(60, .03, (225, 220, 200), (40, 110))
for _ in range(26):                                                    # ślady ołówka i linijki
    a = R.choice((0, 90, 37, 122)) + R.uniform(-4, 4); u, v = R.uniform(-.2, .2), R.uniform(-.32, .32); l = R.uniform(.03, .14); s.kreski([(u, v), (u + kier(a, l)[0], v + kier(a, l)[1])], .00035, (60, 58, 56, R.randrange(35, 90)))
s.luk(.10, .16, .038, 20, 330, .0011, (92, 74, 48, 60)); s.luk(.103, .158, .0365, 200, 390, .0007, (92, 74, 48, 45))
s.wytarcie(80, (120, 108, 82), .004)
nadruk(None, "BLAT", Matrix(((0, 1, 0, -.862), (0, 0, 1, -5.60), (1, 0, 0, 3.0272), (0, 0, 0, 1))), .0002)
s = ark("SZU", .052, .016, 8000); wpisz(s, 0, 0, "CHARTS", .038, 4.2); s.wytarcie(6, gr=.0006); p = "PIV_NAV_CHART_DRAWER"
FR = max((v.x for s_ in SK if s_["piv"] == p and "paint" in s_["mat"] for v in s_["V"])); FS = ram(FR, 2.948, 5.6); tabl(p, FS, .13, .008, .052, .016, "SZU", .0012)
for a in (-1, 1): toc(p, "AP_mosiadz", FS @ T(.0012, .13 + a * .0225, .008), [(0, .0018), (.0008, .0016), (.001, 0)], 12)
p = "PIV_NAV_17_DOOR"; m = PM[p].translation; s = ark("DRZ", .062, .016, 8000); wpisz(s, 0, 0, "STOWAGE", .046, 4.2); s.wytarcie(6, gr=.0006); tabl(p, ram(m.x - .002, m.z + .125, -m.y + .140), 0, 0, .062, .016, "DRZ", .0012)

# ================================================================ D-12, szuflada i reszta
MAPA = {"darkmetal": "AP_ciemnystal", "NAV_edge": "AP_zielony", "metal": "AP_nikiel", "NAV_white": "AP_igla", "AN5748": "AP_szczotka", "NAV_black": "AP_kreda", "GLASS": "AP_szklo", "NAV_paper": "AP_papier", "NAV_paint": "AP_zielony", "NAV_cable": "AP_oplot", "NAV_case": "AP_zielony",
        "NAV_cloth": "AP_plotno", "NAV_green": "AP_zielonalampka", "NAV_lens": "AP_soczewka", "NAV_red": "AP_czerwien", "NAV_rubber": "AP_oplot", "NAV_seat": "AP_skora", "TABLE_RIM": "AP_alu", "NAV_top": "AP_blat", "ATLAS": "NAV_ATLAS_STARY"}
NOWE_PIV = {p for (p, _) in BUF if p} - {"PIV_NAV_CHART_DRAWER", "PIV_NAV_17_DOOR"}
for i, s_ in enumerate(SK):
    if i in USUN or s_["piv"] in NOWE_PIV: continue
    m = MAPA[next(k for k in MAPA if k in s_["mat"])]; c, d = model(s_)
    if s_["piv"] is None:
        if "NAV_case" in s_["mat"] and wsr(c, -1.04, -.95, 3.18, 3.46, 5.7, 5.98): m = "AP_kreda"                # skrzynka żyroskopu cała czarna (rys. 52)
        if "darkmetal" in s_["mat"] and (wsr(c, -.96, -.87, 3.08, 3.15, 5.2, 5.35) or wsr(c, -.79, -.70, 3.43, 3.5, 5.6, 5.75)): m = "AP_satyna"   # karbowane klosze lamp
        if "darkmetal" in s_["mat"] and c[1] < 2.63 and c[0] < -.9: m = "AP_satyna"
        if "metal" in m or "metal" in s_["mat"]: m = "AP_stal" if max(d) > .03 and m == "AP_nikiel" else m
    elif "D12" in s_["piv"] and "black" in s_["mat"]: m = "AP_kreda"
    elif "D12" in s_["piv"] and "metal" in s_["mat"]: m = "AP_stal"
    zostaw(s_, m, uv=m == "NAV_ATLAS_STARY")
# atlas map, róży i pierścienia D-12 zostaje bez zmian (skale skalibrowane w grze); nazwa zawiera NAV_ATLAS (KokpitNapisy.cs)
import struct, io
b = open(OLD, "rb").read(); n = struct.unpack_from("<I", b, 12)[0]; j = json.loads(b[20:20 + n]); v = j["bufferViews"][j["images"][0]["bufferView"]]; o = 28 + n + v.get("byteOffset", 0); os.makedirs(L.OUT, exist_ok=True); Image.open(io.BytesIO(b[o:o + v["byteLength"]])).convert("RGB").save(f"{L.OUT}/NAV_ATLAS_STARY.png")
MT["NAV_ATLAS_STARY"] = dict(tex="NAV_ATLAS_STARY", rough=.6); KAF["AP_skora"] = .05; MT["AP_skora"] = dict(col=(74, 52, 36), nor="AP_KREDA_N", ns=.35, rough=.55)
zbuduj("STATION_NAV", "STATION_NAV", WYJ)
