# Przedział bombardiera (dziób) PBM-3D (Claude, Blender 5.3 bpy, 2026-12-22). Zastępuje bryły M05.25 (deski, czarne pudła).
#   python3 dziob_bombardiera.py -- WYJSCIE_DIR [PBM3D_gra.glb]
# Od 2026-12-29 okno, tablice, skrzynki i klucz są z modelu GPT (BOMBARDIER.glb): po tym skrypcie uruchomić bombardier_gpt.py, który je stąd usuwa.
# Wynik: STATION_BOMBARDIER.glb (atlas napisów wbudowany), DZIOB_NAPISY.png (podgląd), raport JSON z pivotami.
#
# Źródła i poziomy pewności (A = dokument, B = źródło wtórne / analogia, C = założenie):
#  A  AN 01-35ED-1 rys. 46: tablica przełączników bomb (24 pozycje), dźwignia blokady zamków, interwałomierz, tablica WARNING.
#  A  rys. 47: tablica przyrządów (prędkościomierz, wysokościomierz, temperatura), korba drzwi okna, reflektorek, okrągła szyba.
#  A  rys. 43–44: okno celownika — górne szyby, dolna pokrywa na zatrzaski z uchwytami; par. 1b: pokrywa zdejmowana w locie.
#  A  rys. 45: skrzynka rozdzielcza nad drzwiami wręgi 5. Rys. 56: okrągła szyba w burcie dziobu. Rys. 57: płócienny worek wieżyczki.
#  A  rys. 2: tablica przyrządów (10) i tablica bomb (22) na lewej burcie, nagrzewnica (9) z tyłu u góry, inklinometr (23) w dziobie.
#  B  Przekrój wnętrza z epoki (PBM_cutaway): bombardier klęczy na niskiej podstawie za celownikiem.
#  B  Celownik Norden Mk 15: głowica 33 × 43 × 24 cm (wymiary egzemplarza kolekcjonerskiego), głowica na prawym końcu stabilizatora,
#     panel kierunkowy po lewej; pokrętła z ogólnego opisu celownika, bez zdjęcia z PBM.
#  C  Wymiary tablic (z proporcji rysunków), dokładne położenia w cm, nieczytelne w skanie napisy, treść tablicy WARNING,
#     zwój liny i torba na prawej burcie, przebieg kabli, rozstaw wręg i podłużnic, kolory lampek.
# Konwencje jak w radar_aps15.py: korzeń STATION_*, ruchome części pod PIV_BOM_*; oś X pivota = normalna płyty, Y = w prawo, Z = w górę.
import bpy, bmesh, sys, os, json, math, struct
import numpy as np
from mathutils import Matrix, Vector
from PIL import Image, ImageDraw, ImageFont

_arg = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = _arg[0] if _arg else "/tmp/dziob_out"
KADLUB = _arg[1] if len(_arg) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../game/assets/samolot/PBM3D_gra.glb")
os.makedirs(OUT, exist_ok=True)
FONT_B = "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"
FONT_M = "/usr/share/fonts/truetype/dejavu/DejaVuSansMono.ttf"


def W(x, s, h):            # współrzędne samolotu (x w prawo, s do tyłu, h w górę) -> Blender
    return Vector((x, -s, h))


def frame(origin, normal, right):
    n = Vector(normal).normalized(); r = Vector(right).normalized(); u = n.cross(r).normalized()
    r = u.cross(n).normalized()
    m = Matrix((n, r, u)).transposed().to_4x4()
    m.translation = origin
    return m


# ---------------------------------------------------------------- poszycie dziobu z modelu gry (do pasowania wręg i okna)
def wczytaj_poszycie(p):
    b = open(p, "rb").read(); n = struct.unpack("<I", b[12:16])[0]; j = json.loads(b[20:20 + n]); d = b[28 + n:]

    def acc(i, dt, k):
        a = j["accessors"][i]; v = j["bufferViews"][a["bufferView"]]
        o = v.get("byteOffset", 0) + a.get("byteOffset", 0); st = v.get("byteStride", 0) or k * dt().itemsize
        raw = np.frombuffer(d, np.uint8, count=st * (a["count"] - 1) + k * dt().itemsize, offset=o)
        ix = (np.arange(a["count"])[:, None] * st + np.arange(k * dt().itemsize)[None]).ravel()
        return np.frombuffer(raw[ix].tobytes(), dt).reshape(-1, k)
    wez = next(x for x in j["nodes"] if x.get("name") == "STATYKA")
    P_, T_ = [], []; ile = 0
    for pr in j["meshes"][wez["mesh"]]["primitives"]:
        if j["materials"][pr["material"]]["name"] not in ("MAT_Hull", "MAT_HATCH_SEAM"):   # seam = szczelina wokół włazów
            continue
        P = acc(pr["attributes"]["POSITION"], np.float32, 3).astype(float)
        ct = {5125: np.uint32, 5123: np.uint16}[j["accessors"][pr["indices"]]["componentType"]]
        T = acc(pr["indices"], ct, 1).reshape(-1, 3).astype(int)
        T = T[P[T][:, :, 2].min(1) < 3.0]
        P_.append(P); T_.append(T + ile); ile += len(P)
    return np.concatenate(P_), np.concatenate(T_)


_P, _T = wczytaj_poszycie(KADLUB)
_a, _e1, _e2 = _P[_T[:, 0]], _P[_T[:, 1]] - _P[_T[:, 0]], _P[_T[:, 2]] - _P[_T[:, 0]]


def promien(o, d):
    """odległość do poszycia wzdłuż promienia (x, h, s); None = brak"""
    o = np.array(o, float); d = np.array(d, float); d /= np.linalg.norm(d)
    h = np.cross(d, _e2); de = (_e1 * h).sum(1); ok = np.abs(de) > 1e-12
    f = np.where(ok, 1 / np.where(ok, de, 1), 0); s = o - _a
    u = f * (s * h).sum(1); q = np.cross(s, _e1); v = f * (q @ d); t = f * (_e2 * q).sum(1)
    m = ok & (u >= -1e-6) & (v >= -1e-6) & (u + v <= 1 + 1e-6) & (t > 1e-4)
    return float(t[m].min()) if m.any() else None


def S_dziob(x, h):         # stacja poszycia dziobu przy danym x, h (patrząc od przodu)
    t = promien((x + 1e-4, h, -0.5), (0, 0, 1)); return -0.5 + t


def X_burta(s, h):         # pół szerokości kadłuba
    t = promien((0, h, s), (1, 0, 0)); return t if t else 0.0


# ---------------------------------------------------------------- układ
def rama(x, s, h, yaw=0.0, tilt=0.0, burta=-1):
    """płyta na lewej burcie (burta=-1): normalna do osi samolotu, yaw>0 odwraca ją do tyłu (do bombardiera), tilt>0 do góry"""
    y, t = math.radians(yaw), math.radians(tilt)
    n = Vector((-burta * math.cos(y) * math.cos(t), -math.sin(y) * math.cos(t), math.sin(t)))
    r = Vector((math.sin(y), -burta * math.cos(y), 0)) if burta < 0 else Vector((math.sin(y), -math.cos(y), 0))
    return frame(W(x, s, h), n, r)


SW = rama(-0.605, 1.195, 1.715, 28); SW_W, SW_H, SW_D = 0.36, 0.56, 0.125            # tablica bomb (rys. 46)
IP = rama(-0.500, 0.800, 1.905, 42, 6); IP_W, IP_H, IP_D = 0.345, 0.285, 0.075       # tablica przyrządów (rys. 47)
IV = rama(-0.425, 0.815, 1.590, 42, 14); IV_W, IV_H, IV_D = 0.250, 0.125, 0.150      # interwałomierz
WA = rama(-0.360, 0.900, 1.355, 42, 26); WA_W, WA_H = 0.250, 0.165                   # tablica WARNING
JB = frame(W(0.0, 2.745, 2.405), (0, 1, 0.12), (-1, 0, 0)); JB_W, JB_H, JB_D = 0.42, 0.20, 0.085   # skrzynka nad drzwiami wręgi 5
IC = rama(0.690, 1.150, 1.900, 25, 0, 1); IC_W, IC_H, IC_D = 0.11, 0.15, 0.06        # interfon
RAMY = {"SW": SW, "IP": IP, "IV": IV, "WA": WA, "JB": JB, "IC": IC}

# ---------------------------------------------------------------- atlas napisów
PPM = 4000
AT_W, AT_H = 4096, 4096
REG = {  # x0, y0, szer m, wys m, ppm
    "SW": (0, 0, SW_W, SW_H, PPM), "IP": (1460, 0, IP_W, IP_H, PPM), "IV": (2860, 0, IV_W, IV_H, PPM),
    "WA": (2860, 520, WA_W, WA_H, PPM), "JB": (1460, 1160, JB_W, JB_H, PPM), "IC": (3180, 1200, IC_W, IC_H, PPM),
    "LOCK": (3640, 1200, 0.085, 0.045, PPM), "NPL": (3640, 1400, 0.09, 0.045, PPM), "DISC": (3180, 1820, 0.11, 0.11, PPM),
    "TRAIL": (3640, 1600, 0.10, 0.03, PPM), "INC": (3640, 1740, 0.10, 0.045, PPM), "STAB": (0, 2260, 0.20, 0.13, PPM),
    "LIST": (820, 2260, 0.20, 0.26, 3000), "COVER": (1460, 1980, 0.20, 0.05, PPM),
}
BLACK = (15, 15, 14)
WHITE = (240, 236, 222)
CREAM = (204, 198, 178)
atlas = Image.new("RGB", (AT_W, AT_H), BLACK)
dr = ImageDraw.Draw(atlas)
_fonts = {}


def F(px, mono=False):
    k = (px, mono)
    if k not in _fonts:
        _fonts[k] = ImageFont.truetype(FONT_M if mono else FONT_B, px)
    return _fonts[k]


def P(reg, u, v):
    x0, y0, w, h, ppm = REG[reg]
    return (x0 + (u + w / 2) * ppm, y0 + (h / 2 - v) * ppm)


_napisy = []                       # rysowane na końcu (napisy_na_atlas), żeby litery mogły urosnąć do wolnego miejsca


def txt(reg, u, v, s, mm=2.4, col=WHITE, mono=False, anchor="mm"):
    if s: _napisy.append(dict(p=P(reg, u, v), s=s, px=1.4 * mm / 1000 * REG[reg][4], mm=mm, col=col, mono=mono, anchor=anchor, m=1.0))


def napisy_na_atlas(granica_mm=3.2, najwiecej=1.6):
    """Czytelność (uwaga usera 2026-12-23): drobne litery (do 3,2 mm) rosną najwyżej ×1,6, dopóki nie dotkną innego napisu, ramki ani kreski."""
    szary = atlas.convert("L")
    font = lambda t, m: F(max(8, int(t["px"] * m)), t["mono"])
    def pole(t, m, zapas=0):
        a = dr.textbbox(t["p"], t["s"], font=font(t, m), anchor=t["anchor"])
        return a[0] - zapas, a[1] - zapas, a[2] + zapas, a[3] + zapas
    def tlo(b): lo, hi = szary.crop(tuple(map(int, b))).getextrema(); return hi - lo
    for t in _napisy: t["b"] = pole(t, 1.0); t["t0"] = tlo(t["b"]); t["rosnie"] = t["mm"] <= granica_mm and not t["mono"] and t["anchor"] == "mm" and not t["s"].isdigit()   # cyfry tarcz: równe
    while any(t["rosnie"] for t in _napisy):                # wszystkie po trochu, żeby sąsiedzi dzielili się miejscem po równo
        for t in _napisy:
            if not t["rosnie"]: continue
            m = t["m"] + 0.05; b = pole(t, m, 5)
            if m > najwiecej + 1e-6 or tlo(b) > t["t0"] + 12 or any(
                    o is not t and b[0] < o["b"][2] and o["b"][0] < b[2] and b[1] < o["b"][3] and o["b"][1] < b[3] for o in _napisy):
                t["rosnie"] = False; continue
            t["m"], t["b"] = m, pole(t, m)
    for t in _napisy: dr.text(t["p"], t["s"], font=font(t, t["m"]), fill=t["col"], anchor=t["anchor"])
    print("napisy:", len(_napisy), "większe:", sum(t["m"] > 1 for t in _napisy), "średnio ×%.2f" % (sum(t["m"] for t in _napisy) / len(_napisy)))


def arc_scale(reg, u, v, r, a0, a1, n, labels=None, mm=2.6, major=None, out=True, lab_r=0.0105, col=WHITE):
    ppm = REG[reg][4]; cx, cy = P(reg, u, v); z = 1 if out else -1
    for i in range(n + 1):
        a = math.radians(a0 + (a1 - a0) * i / n)
        big = major is None or i % major == 0
        r1 = r * ppm; r2 = (r + z * (0.005 if big else 0.003)) * ppm
        dr.line([(cx + r1 * math.sin(a), cy - r1 * math.cos(a)), (cx + r2 * math.sin(a), cy - r2 * math.cos(a))],
                fill=col, width=max(2, int((0.0008 if big else 0.0005) * ppm)))
    if labels:
        for i, s in enumerate(labels):
            a = math.radians(a0 + (a1 - a0) * i / (len(labels) - 1)); rr = (r + z * lab_r) * ppm
            dr.text((cx + rr * math.sin(a), cy - rr * math.cos(a)), s, font=F(int(1.4 * mm / 1000 * ppm)), fill=col, anchor="mm")


def screw(reg, u, v, r=0.0028):
    ppm = REG[reg][4]; cx, cy = P(reg, u, v); r *= ppm
    dr.ellipse([cx - r, cy - r, cx + r, cy + r], fill=(66, 64, 58))
    dr.line([cx - r * 0.8, cy - r * 0.3, cx + r * 0.8, cy + r * 0.3], fill=(10, 10, 10), width=4)


def ramka(reg, u0, v0, u1, v1, r=0.006, w=3, wkrety=True):
    """grawerowana tabliczka z białą ramką i wkrętami w rogach, jak na rys. 46"""
    a = P(reg, u0, v1); b = P(reg, u1, v0)
    dr.rounded_rectangle([a, b], radius=r * REG[reg][4], fill=(9, 9, 9), outline=WHITE, width=w)
    if wkrety:
        for u in (u0 + 0.006, u1 - 0.006):
            for v in (v0 + 0.006, v1 - 0.006):
                screw(reg, u, v, 0.0022)


def plate(reg, u0, v0, u1, v1, lines, mm=2.0, bg=CREAM, fg=(24, 22, 18)):
    dr.rectangle([P(reg, u0, v1), P(reg, u1, v0)], fill=bg, outline=(90, 88, 80), width=3)
    n = len(lines)
    for i, s in enumerate(lines):
        m = mm
        if isinstance(s, tuple):
            s, m = s
        txt(reg, (u0 + u1) / 2, v1 - (v1 - v0) * (i + 0.5) / n, s, mm=m, col=fg)


# --- tablica bomb (rys. 46): położenia odmierzone z rysunku, (u, v) od środka płyty
LAMPKI = [(f"BOMBA_{r * 4 + c + 1}", u, v, "bursztyn") for r, v in enumerate((0.238, 0.206, 0.174)) for c, u in enumerate((-0.104, -0.048, 0.030, 0.092))]
DRZWI_Z = [("RECZNY", -0.105, 0.036, "bursztyn"), ("AUTOMAT", -0.077, 0.036, "bursztyn"),
           ("DRZWI_L_ZAMK", -0.046, 0.036, "zielona"), ("DRZWI_P_ZAMK", -0.016, 0.036, "zielona"),
           ("DRZWI_L_OTW", -0.042, -0.064, "czerwona"), ("DRZWI_P_OTW", -0.012, -0.064, "czerwona")]
for u0, u1, s in ((-0.118, -0.034, "LEFT BOMB BAY"), (0.016, 0.106, "RIGHT BOMB BAY")):
    y = 0.2585
    dr.line([P("SW", u0, y - 0.004), P("SW", u0 + 0.002, y), P("SW", u1 - 0.002, y), P("SW", u1, y - 0.004)], fill=WHITE, width=3)
    txt("SW", (u0 + u1) / 2, y - 0.005, s, 1.9)
for (u, v) in [(-0.170, 0.268), (0.170, 0.268), (-0.170, -0.268), (0.170, -0.268), (0.170, 0.09), (-0.170, 0.09), (0.170, -0.12), (-0.170, -0.12)]:
    screw("SW", u, v, 0.0038)
ramka("SW", -0.142, 0.058, -0.072, 0.120)
txt("SW", -0.107, 0.113, "DIM", 2.0); txt("SW", -0.127, 0.102, "ON", 2.0); txt("SW", -0.086, 0.102, "TEST", 2.0)
txt("SW", -0.107, 0.0635, "INDICATOR LIGHTS", 1.7)
ramka("SW", -0.062, 0.058, 0.148, 0.120)
txt("SW", -0.008, 0.113, "LEFT", 2.2); txt("SW", 0.095, 0.113, "RIGHT", 2.2)
RAILS = [(-0.036, "OUTBOARD"), (0.016, "INBOARD"), (0.068, "INBOARD"), (0.120, "OUTBOARD")]
for u, s in RAILS:
    txt("SW", u, 0.104, s, 1.8); txt("SW", u + 0.012, 0.075, "OFF", 1.7)
txt("SW", 0.042, 0.0635, "BOMB RAIL SELECTORS", 1.7)
txt("SW", -0.091, 0.0525, "RELEASE CIRCUIT", 1.5); txt("SW", -0.105, 0.0475, "MAN.", 1.5); txt("SW", -0.077, 0.0475, "AUTO.", 1.5)
txt("SW", -0.031, 0.0525, "BAY DOORS CLOSED", 1.5); txt("SW", -0.046, 0.0475, "LEFT", 1.5); txt("SW", -0.016, 0.0475, "RIGHT", 1.5)
plate("SW", 0.010, 0.026, 0.150, 0.0535, ["THROW ALL RAIL SELECTOR SWITCHES", "TO OFF POSITION BEFORE MAKING", "NEW RACK SELECTION"], 1.9)
ramka("SW", -0.162, -0.054, -0.128, 0.022); txt("SW", -0.145, 0.009, "MASTER", 1.8); txt("SW", -0.145, -0.001, "ON", 1.7); txt("SW", -0.145, -0.041, "OFF", 1.7)
ramka("SW", -0.124, -0.054, -0.066, 0.022); txt("SW", -0.109, 0.012, "MANUAL", 1.6); txt("SW", -0.081, 0.012, "AUTO.", 1.6); txt("SW", -0.095, -0.049, "BOMB RELEASE", 1.6)
ramka("SW", -0.060, -0.050, 0.042, 0.022)
txt("SW", -0.027, 0.018, "BOMB BAY DOORS", 1.6); txt("SW", 0.022, 0.018, "STABIL.", 1.6)
for u, s in ((-0.042, "LEFT"), (-0.012, "RIGHT"), (0.022, "POWER")):
    txt("SW", u, 0.011, s, 1.5)
for u, a, b in ((-0.042, "OPEN", "CLOSE"), (-0.012, "OPEN", "CLOSE"), (0.022, "ON", "OFF")):
    txt("SW", u, 0.003, a, 1.5); txt("SW", u, -0.036, b, 1.5)
txt("SW", -0.027, -0.0465, "", 1.5)
ramka("SW", 0.086, -0.046, 0.146, 0.018); arc_scale("SW", 0.116, -0.012, 0.0135, -60, 60, 6)
txt("SW", 0.097, 0.007, "DIM", 1.6); txt("SW", 0.136, 0.007, "BRT", 1.6); txt("SW", 0.099, -0.033, "OFF", 1.6); txt("SW", 0.116, -0.0405, "PANEL LIGHTS", 1.7)
plate("SW", 0.010, -0.080, 0.150, -0.050, [("CAUTION", 2.6), "MAKE CERTAIN THAT ALL PERSONNEL AND", "OBSTRUCTIONS ARE CLEAR OF BOMB BAY", "DOORS BEFORE OPERATING DOOR CONTROLS"], 1.7)
ramka("SW", -0.105, -0.138, 0.148, -0.084, wkrety=False)
txt("SW", 0.030, -0.0885, "CIRCUIT BREAKERS", 1.8)
CB = [(-0.082, "BOMB", "CIRC. 1"), (-0.034, "BOMB", "CIRC. 2"), (0.016, "BOMB", "FUSING"), (0.066, "DOOR", "CONTR."), (0.118, "INDICATOR", "LIGHTS")]
for u, a, b in CB:
    txt("SW", u, -0.0965, a, 1.6); txt("SW", u, -0.1025, b, 1.6)
arc_scale("SW", -0.112, -0.176, 0.0235, -100, 100, 1)
txt("SW", -0.112, -0.1465, "EMERGENCY SALVO", 1.8); txt("SW", -0.142, -0.163, "PUSH", 1.6); txt("SW", -0.081, -0.163, "BUTTON", 1.6)
txt("SW", -0.078, -0.2045, "FIRING KEY", 1.8)
ramka("SW", -0.040, -0.252, 0.046, -0.150)
ramka("SW", -0.031, -0.236, 0.037, -0.164, 0.001)
txt("SW", 0.003, -0.188, "BOMB LOAD", 3.0); txt("SW", 0.003, -0.199, "CHART HOLDER", 3.0); txt("SW", 0.003, -0.2435, "SPARE LAMPS INSIDE", 1.6)
ramka("SW", 0.078, -0.262, 0.150, -0.142)
txt("SW", 0.094, -0.1545, "SAFE", 1.9); txt("SW", 0.134, -0.1545, "NOSE", 1.9); txt("SW", 0.134, -0.1605, "& TAIL", 1.6); txt("SW", 0.114, -0.192, "BOMB FUSING", 1.8)
txt("SW", 0.092, -0.200, "UTIL.", 1.6); txt("SW", 0.092, -0.213, "ON", 1.6); txt("SW", 0.136, -0.213, "OFF", 1.6); txt("SW", 0.114, -0.2575, "UTILITY RECEPT.", 1.6)

# --- tablica przyrządów (rys. 47)
for (u, v) in [(-0.162, 0.132), (0.162, 0.132), (-0.162, -0.132), (0.162, -0.132), (-0.05, -0.062), (-0.05, -0.125)]:
    screw("IP", u, v, 0.0036)
ASI, ALT, TMP = (-0.092, 0.068, 0.0395), (0.092, 0.068, 0.0395), (-0.092, -0.085, 0.0290)


def tarcza(reg, c):
    ppm = REG[reg][4]; cx, cy = P(reg, c[0], c[1]); r = c[2] * ppm
    dr.ellipse([cx - r, cy - r, cx + r, cy + r], fill=(6, 6, 6))


for c in (ASI, ALT, TMP):
    tarcza("IP", c)
# prędkościomierz: 0 u góry, 40 kt = 24°, 300 kt = 336° (liniowo od 40)
LUM = (196, 210, 160)
arc_scale("IP", ASI[0], ASI[1], ASI[2] - 0.0025, 24, 336, 52, None, major=4, out=False, col=LUM)
for i, k in enumerate(range(40, 301, 40)):
    a = math.radians(24 + (k - 40) * 1.2); rr = ASI[2] - 0.0125
    txt("IP", ASI[0] + rr * math.sin(a), ASI[1] + rr * math.cos(a), str(k), 2.8, LUM)
txt("IP", ASI[0], ASI[1] + 0.013, "AIRSPEED", 1.7, LUM); txt("IP", ASI[0], ASI[1] - 0.013, "KNOTS", 1.7, LUM)
arc_scale("IP", ALT[0], ALT[1], ALT[2] - 0.0025, 0, 360, 50, None, major=5, out=False, col=LUM)
for k in range(10):
    a = math.radians(36 * k); rr = ALT[2] - 0.0125
    txt("IP", ALT[0] + rr * math.sin(a), ALT[1] + rr * math.cos(a), str(k), 3.6, LUM)
txt("IP", ALT[0], ALT[1] + 0.013, "100 FEET", 1.6, LUM); txt("IP", ALT[0], ALT[1] - 0.013, "ALTITUDE", 1.7, LUM)
arc_scale("IP", TMP[0], TMP[1] - 0.004, TMP[2] - 0.004, -70, 70, 24, ["-70", "-40", "-10", "20", "50"], 2.0, major=6, out=False, lab_r=0.009, col=LUM)
txt("IP", TMP[0], TMP[1] - 0.006, "OUTSIDE AIR", 1.6, LUM); txt("IP", TMP[0], TMP[1] - 0.011, "TEMP. °C", 1.6, LUM)
dr.rectangle([P("IP", -0.128, 0.006), P("IP", -0.056, -0.026)], fill=(205, 198, 172), outline=(120, 116, 104), width=4)
for i, s in enumerate(("IAS   CAL.   ALT.   CORR.", "100    98     1000    -40", "120   119    5000    -65")):
    txt("IP", -0.092, -0.001 - i * 0.009, s, 1.6, (40, 38, 44))
ramka("IP", 0.000, -0.128, 0.140, -0.040)
arc_scale("IP", 0.034, -0.084, 0.0145, -60, 60, 6); txt("IP", 0.034, -0.0555, "PANEL LIGHT", 1.7); txt("IP", 0.013, -0.108, "OFF", 1.6)
for u, a, b in ((0.082, "SPOT", "LIGHT"), (0.116, "AIR", "TEMP.")):
    txt("IP", u, -0.054, a, 1.7); txt("IP", u, -0.060, b, 1.7); txt("IP", u, -0.068, "ON", 1.6); txt("IP", u, -0.108, "OFF", 1.6)

# --- interwałomierz (rys. 46-24)
IVD, IVS = (-0.058, -0.004, 0.030), (0.040, 0.022, 0.0185)
arc_scale("IV", IVD[0], IVD[1], IVD[2] + 0.002, -150, 150, 60, None, major=5)
for i, k in enumerate((20, 40, 60, 80, 100, 150, 200, 250, 300, 400, 500)):
    a = math.radians(-150 + 30 * i); rr = IVD[2] + 0.0125
    txt("IV", IVD[0] + rr * math.sin(a), IVD[1] + rr * math.cos(a), str(k), 1.8)
txt("IV", IVD[0], -0.056, "INTERVAL - FEET", 1.8)
arc_scale("IV", IVS[0], IVS[1], IVS[2] + 0.002, -150, 150, 50, ["0", "5", "10", "15", "20", "25", "30", "35", "40", "45", "50"], 1.7, major=5, lab_r=0.0095)
for i, s in enumerate(("NUMBER OF BOMBS", "SET INTERVAL AND GROUND SPEED", "BEFORE CLOSING TRAIN SWITCH", "LARGE DIAL - SPACING OF TRAIN", "SMALL DIAL - BOMBS TO BE RELEASED")):
    txt("IV", 0.040, -0.0185 - i * 0.0072, s, 1.6 if i else 1.9)
txt("IV", 0.106, 0.050, "SEL.", 1.9); txt("IV", 0.106, 0.012, "TRAIN", 1.9); txt("IV", 0.106, -0.012, "PILOT", 1.8); txt("IV", 0.106, -0.044, "LAMP", 1.8)
for u in (-0.118, 0.118):
    for v in (-0.055, 0.055):
        screw("IV", u, v)

# --- tablica WARNING (układ z rys. 46; treść złożona z par. 1b–1g rozdz. V)
txt("WA", 0, 0.074, "WARNING", 4.2)
WTXT = ["BEFORE TAKE-OFF BE SURE BOMB BAY DOORS ARE COMPLETELY",
        "CLOSED ELECTRICALLY.  BOMBSIGHT DOORS LOCKED.",
        "1  FORWARD HULL POWER SWITCH ON (FLIGHT ENGINEER).",
        "2  TEST FIRING KEY AT JUNCTION BOX ABOVE DOOR.",
        "3  MASTER SWITCH ON.",
        "4  RAIL SELECTOR SWITCHES ON AS DESIRED.",
        "5  BOMB MANUAL SWITCH ON.",
        "6  INTERVALOMETER TO SELECT OR TRAIN.",
        "    SET NUMBER OF BOMBS AND INTERVAL.",
        "7  UNLOCK BOMB RACK - LEVER UP.",
        "8  PRESS FIRING KEY TO RELEASE.  FIRST IMPULSE",
        "    OPENS BOMB BAY DOORS.",
        "9  SALVO: ALL BOMBS FALL ARMED."]
for i, s in enumerate(WTXT):
    txt("WA", -0.112, 0.060 - i * 0.0106, s, 2.35, anchor="lm")
for u in (-0.118, 0.118):
    for v in (-0.076, 0.076):
        screw("WA", u, v)

# --- skrzynka rozdzielcza (rys. 45): jasna płyta z czarnymi tabliczkami
dr.rectangle([P("JB", -JB_W / 2, JB_H / 2), P("JB", JB_W / 2, -JB_H / 2)], fill=(112, 120, 76))


def czarna(u0, v0, u1, v1):
    dr.rectangle([P("JB", u0, v1), P("JB", u1, v0)], fill=(10, 10, 10))


czarna(-0.170, 0.012, -0.060, 0.068); czarna(-0.036, -0.006, 0.044, 0.068); czarna(-0.196, -0.068, -0.110, 0.008)
czarna(-0.104, -0.068, 0.100, -0.012); czarna(0.106, -0.068, 0.194, 0.008)
txt("JB", -0.115, 0.063, "CIRCUIT BREAKERS", 2.0); txt("JB", -0.143, 0.054, "UTILITY", 2.0); txt("JB", -0.088, 0.054, "COMPARTMENT", 1.9)
txt("JB", -0.143, 0.020, "RECEPTACLE", 1.9); txt("JB", -0.088, 0.020, "LIGHT", 2.0)
txt("JB", -0.016, 0.061, "COMPT.", 2.0); txt("JB", -0.016, 0.053, "LIGHT ON", 1.9); txt("JB", -0.016, 0.004, "OFF", 2.0)
txt("JB", 0.024, 0.061, "TURRET", 2.0); txt("JB", 0.024, 0.053, "POWER ON", 1.9); txt("JB", 0.024, 0.004, "OFF", 2.0)
txt("JB", -0.153, 0.002, "UTILITY RECEPTACLE", 1.9); txt("JB", -0.180, -0.050, "OFF", 1.9)
txt("JB", 0.0, -0.018, "CIRCUIT BREAKERS", 2.0)
for u, a, b in ((-0.068, "BOMBERS SW.", "PANEL"), (-0.014, "FIRING KEY", "TEST RECPT."), (0.068, "BOMBERS INSTR.", "PANEL")):
    txt("JB", u, -0.026, a, 1.8); txt("JB", u, -0.062, b, 1.8)
txt("JB", 0.150, 0.002, "FIRING KEY TEST", 1.9); txt("JB", 0.128, -0.062, "RECPT.", 1.8); txt("JB", 0.174, -0.062, "LIGHT", 1.8)

# --- interfon, tabliczki, celownik
for (u, v) in [(-0.047, 0.067), (0.047, 0.067), (-0.047, -0.067), (0.047, -0.067)]:
    screw("IC", u, v)
txt("IC", 0, 0.055, "INTERPHONE", 3.0); txt("IC", 0, 0.044, "BOMBER", 2.6)
arc_scale("IC", 0, 0.014, 0.014, -135, 135, 10, None, major=5); txt("IC", 0, -0.006, "VOL.", 2.4)
txt("IC", -0.025, -0.024, "PHONES", 2.2); txt("IC", 0.025, -0.024, "MIKE", 2.2); txt("IC", 0, -0.058, "CALL", 2.4)
for i, s in enumerate(("BOMB &", "TORPEDO RACKS", "LOCK CONTROL")):
    txt("LOCK", 0, 0.012 - i * 0.012, s, 3.0)
plate("NPL", -0.045, -0.0225, 0.045, 0.0225, [("BOMB SIGHT MK. 15", 3.0), ("MOD. 7   SER. N-____", 2.4), ("U.S. NAVY  BU. ORD.", 2.4), ("CARL L. NORDEN INC.  N.Y.", 2.0)], 2.2, (150, 146, 132))
dr.ellipse([P("DISC", -0.055, 0.055), P("DISC", 0.055, -0.055)], fill=(178, 176, 164))
arc_scale("DISC", 0, 0, 0.0525, 0, 360, 100, None, major=10, out=False, col=(20, 20, 20))
for k in range(10):
    a = math.radians(36 * k); txt("DISC", 0.040 * math.sin(a), 0.040 * math.cos(a), str(100 + 40 * k), 2.6, (20, 20, 20))
dr.rectangle([P("TRAIL", -0.05, 0.015), P("TRAIL", 0.05, -0.015)], fill=(178, 176, 164))
for i in range(41):
    u = -0.047 + 0.094 * i / 40
    dr.line([P("TRAIL", u, 0.014), P("TRAIL", u, 0.014 - (0.009 if i % 10 == 0 else 0.005))], fill=(20, 20, 20), width=3)
for i, s in enumerate(("0", "50", "100", "150", "200")):
    txt("TRAIL", -0.045 + 0.0225 * i, -0.004, s, 2.4, (20, 20, 20))
txt("TRAIL", 0, -0.0115, "TRAIL", 1.8, (20, 20, 20))
dr.rectangle([P("INC", -0.05, 0.0225), P("INC", 0.05, -0.0225)], fill=(20, 20, 19)); arc_scale("INC", 0, 0.050, 0.055, 150, 210, 12, None, major=3, col=LUM)
txt("INC", 0, 0.0165, "INCLINOMETER", 1.9)
txt("STAB", 0, 0.056, "DIRECTIONAL STABILIZER", 2.8); txt("STAB", -0.062, 0.030, "DIRECTIONAL CLUTCH", 1.9); txt("STAB", 0.062, 0.030, "BOMBSIGHT CLUTCH", 1.9)
txt("STAB", -0.062, -0.040, "ENGAGE", 1.8); txt("STAB", 0.062, -0.040, "ENGAGE", 1.8); txt("STAB", 0, -0.054, "SERVO        SIGHT GYRO        DIR. GYRO", 1.8)
plate("COVER", -0.10, -0.025, 0.10, 0.025, [("BOMBSIGHT WINDOW COVER", 4.2), ("STOW AFT RIGHT SIDE OF BULKHEAD 5", 3.2)], 3)
x0, y0, w, h, ppm = REG["LIST"]
dr.rectangle([x0, y0, x0 + w * ppm, y0 + h * ppm], fill=(222, 214, 190)); INK = (40, 38, 52)
txt("LIST", 0, 0.118, "BOMBING TABLE", 5.0, INK); txt("LIST", 0, 0.106, "MK. 15 SIGHT - DISC SPEED / TRAIL", 2.8, INK)
for i in range(18):
    v = 0.096 - i * 0.0118
    dr.line([P("LIST", -0.092, v), P("LIST", 0.092, v)], fill=(120, 116, 104), width=2)
for u in (-0.092, -0.046, 0.0, 0.046, 0.092):
    dr.line([P("LIST", u, 0.096), P("LIST", u, -0.105)], fill=(120, 116, 104), width=2)
for i, s in enumerate(("ALT FT", "TIME SEC", "D.S.", "TRAIL")):
    txt("LIST", -0.069 + 0.046 * i, 0.090, s, 2.6, INK)
for i in range(16):     # czas spadania w próżni i prędkość tarczy 5300/T — liczby orientacyjne
    alt = 500 + 500 * i; T = math.sqrt(2 * alt * 0.3048 / 9.81)
    for u, s in zip((-0.069, -0.023, 0.023, 0.069), (str(alt), f"{T:.1f}", f"{5300 / T:.0f}", f"{8 + 2 * i}")):
        txt("LIST", u, 0.0783 - i * 0.0118, s, 2.7, INK, mono=True)
napisy_na_atlas()
atlas_path = os.path.join(OUT, "DZIOB_NAPISY.png")
atlas.crop((0, 0, AT_W, 3072)).resize((4096, 3072)).save(atlas_path)
AT_H = 3072

# ---------------------------------------------------------------- scena
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene


def srgb(c):
    return tuple(((x / 255) / 12.92 if x / 255 <= 0.04045 else (((x / 255) + 0.055) / 1.055) ** 2.4) for x in c)


MATS = {}


def mat(name, col, rough=0.6, metal=0.0, emis=None, img=None):
    if name in MATS:
        return MATS[name]
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*srgb(col), 1)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    if emis:
        b.inputs["Emission Color"].default_value = (*srgb(emis[0]), 1)
        b.inputs["Emission Strength"].default_value = emis[1]
    if img:
        t = m.node_tree.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(img)
        m.node_tree.links.new(t.outputs["Color"], b.inputs["Base Color"])
    MATS[name] = m
    return m



M_CRINKLE = mat("BOM_crinkle", (22, 22, 21), 0.78)
M_CRACKLE = mat("BOM_crackle", (30, 30, 29), 0.55)          # czarny „crackle” celownika
M_CASE = mat("BOM_case", (38, 40, 40), 0.7)
M_PANEL = mat("BOM_panele", (255, 255, 255), 0.62, img=atlas_path)
M_ALU = mat("BOM_alu", (150, 150, 146), 0.42, 1.0)
M_ALUGAL = mat("BOM_alu_galki", (176, 174, 166), 0.34, 1.0)
M_ALUFARBA = mat("BOM_alufarba", (142, 144, 138), 0.55, 0.35)   # farba aluminiowa
M_NICKEL = mat("BOM_nikiel", (190, 190, 186), 0.26, 1.0)
M_KNOB = mat("BOM_bakelit", (12, 11, 10), 0.32)
M_WHITE = mat("BOM_wskaznik", (235, 232, 220), 0.5)
M_LUMI = mat("BOM_lumi", (206, 218, 172), 0.6)
M_RUBBER = mat("BOM_guma", (10, 10, 10), 0.92)
M_GREEN = mat("BOM_zielen", (111, 122, 74), 0.70)            # Interior Green, ten sam co ściany w grze (#6f7a4a)
M_BURTA = mat("BOM_burta", (74, 96, 116), 0.6)               # rama z zewnątrz: niebieski burty
M_WOOD = mat("BOM_drewno", (112, 80, 48), 0.7)
M_MASONIT = mat("BOM_masonit", (92, 66, 40), 0.8)
M_SEAT = mat("BOM_poduszka", (92, 80, 52), 0.9)
M_BELT = mat("BOM_pas", (120, 108, 80), 0.9)
M_PLOTNO = mat("BOM_plotno", (128, 118, 88), 0.93)
M_PLOTNO2 = mat("BOM_rura_plotno", (150, 146, 128), 0.85)
M_LINA = mat("BOM_lina", (150, 130, 92), 0.95)
M_CABLE = mat("BOM_kabel", (16, 16, 16), 0.85)
M_CADM = mat("BOM_kadm", (170, 160, 110), 0.38, 1.0)
M_RED = mat("BOM_czerwony", (150, 24, 18), 0.45)
M_ZAROWKA = mat("BOM_zarowka", (236, 226, 196), 0.35)
M_POZIOMNICA = mat("BOM_poziomnica", (150, 176, 70), 0.12)
M_SOCZEWKA = mat("BOM_soczewka", (20, 26, 44), 0.05)
LAMPY = {"bursztyn": mat("BOM_l_bursztyn", (170, 96, 16), 0.2), "zielona": mat("BOM_l_zielona", (22, 110, 48), 0.2),
         "czerwona": mat("BOM_l_czerwona", (150, 20, 14), 0.2), "bialy": mat("BOM_l_biala", (210, 206, 190), 0.2)}


def szklo(name, col, alfa, rough):
    m = mat(name, col, rough); m.node_tree.nodes["Principled BSDF"].inputs["Alpha"].default_value = alfa
    m.surface_render_method = 'BLENDED'; return m


M_SZYBA = szklo("BOM_szyba", (190, 205, 205), 0.10, 0.05)
M_SZKLO_ZEGARA = szklo("BOM_szklo_zegara", (200, 210, 210), 0.06, 0.05)

root = bpy.data.objects.new("STATION_BOMBARDIER", None); sc.collection.objects.link(root)
STATIC = []        # obiekty łączone na końcu według materiału
PIVOTS = {}


def mk(name, verts, faces, m, M=Matrix(), parent=None, smooth_ang=35):
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(v) for v in verts], [], faces)
    me.transform(M)
    me.materials.append(m)
    me.validate()
    for p in me.polygons:
        p.use_smooth = True
    me.set_sharp_from_angle(angle=math.radians(smooth_ang))
    o = bpy.data.objects.new(name, me); sc.collection.objects.link(o)
    if parent is None:
        o.parent = root; STATIC.append(o)
    else:
        o.parent = parent
    return o


def box_bm(sx, sy, sz, bev=0.0, seg=2):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co = Vector((v.co.x * sx, v.co.y * sy, v.co.z * sz))
    if bev > 0:
        bmesh.ops.bevel(bm, geom=list(bm.edges) + list(bm.verts), offset=bev, segments=seg, affect='EDGES', profile=0.5)
    return bm


def bm_to(name, bm, m, M, parent=None, ang=35):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    verts = [v.co.copy() for v in me.vertices]; faces = [list(p.vertices) for p in me.polygons]
    bpy.data.meshes.remove(me)
    return mk(name, verts, faces, m, M, parent, ang)


def box(name, c, size, m, bev=0.002, seg=2, M=Matrix()):
    """prostopadłościan w ramie M (lokalnie środek c, rozmiar size)"""
    return bm_to(name, box_bm(*size, bev, seg), m, M @ Matrix.Translation(Vector(c)))


def boxw(name, lo, hi, m, bev=0.002, seg=2):
    """prostopadłościan w układzie samolotu: lo/hi = (x, s, h)"""
    a = W(*lo); b = W(*hi)
    c = (a + b) / 2; sz = Vector([abs(b[i] - a[i]) for i in range(3)])
    return box(name, c, sz, m, bev, seg)


def ring_pts(r, n, ax, prof=None):
    return [(ax, r * math.cos(2 * math.pi * i / n) * (prof(i) if prof else 1), r * math.sin(2 * math.pi * i / n) * (prof(i) if prof else 1)) for i in range(n)]


def lathe(name, prof, n, m, M, parent=None, cap0=True, cap1=True, flute=None, ang=40):
    """bryła obrotowa wokół lokalnej osi X; prof = [(x, r), ...] od podstawy do czoła"""
    verts = []; faces = []
    for (ax, r) in prof:
        for i in range(n):
            f = flute(i) if flute and r > 0 else 1.0
            t = 2 * math.pi * i / n
            verts.append((ax, r * f * math.cos(t), r * f * math.sin(t)))
    for k in range(len(prof) - 1):
        for i in range(n):
            a = k * n + i; b = k * n + (i + 1) % n
            faces.append([a, a + n, b + n, b])
    if cap0:
        faces.append([i for i in reversed(range(n))])
    if cap1:
        o = (len(prof) - 1) * n; faces.append([o + i for i in range(n)])
    return mk(name, verts, faces, m, M, parent, ang)


def tube(name, r_out, r_in, x0, x1, n, m, M, parent=None):
    prof_o = [(x0, r_out), (x1, r_out)]
    verts = []; faces = []
    for (ax, r) in [(x0, r_out), (x1, r_out), (x1, r_in), (x0, r_in)]:
        for i in range(n):
            t = 2 * math.pi * i / n; verts.append((ax, r * math.cos(t), r * math.sin(t)))
    for k in range(4):
        kk = (k + 1) % 4
        for i in range(n):
            a = k * n + i; b = k * n + (i + 1) % n
            faces.append([a, kk * n + i, kk * n + (i + 1) % n, b])
    return mk(name, verts, faces, m, M, parent, 40)


def cyl_between(name, p0, p1, r, m, n=12):
    d = (p1 - p0); L = d.length
    x = d.normalized(); tmp = Vector((0, 0, 1)) if abs(x.z) < 0.9 else Vector((1, 0, 0))
    y = tmp.cross(x).normalized(); z = x.cross(y)
    M = Matrix((x, y, z)).transposed().to_4x4(); M.translation = p0
    return lathe(name, [(0, r), (L, r)], n, m, M)


def quad_uv(name, reg, M, w, h, n_off=0.0002, mtl=None, u0=None):
    """płaski prostokąt na licu (lokalnie X = normalna) z UV z regionu atlasu"""
    x0, y0, rw, rh, ppm = REG[reg]
    hw, hh = w / 2, h / 2
    verts = [(n_off, -hw, -hh), (n_off, hw, -hh), (n_off, hw, hh), (n_off, -hw, hh)]
    o = mk(name, verts, [[0, 1, 2, 3]], mtl or M_PANEL, M)
    uvl = o.data.uv_layers.new(name="UVMap")
    px = [(x0, y0 + rh * ppm), (x0 + rw * ppm, y0 + rh * ppm), (x0 + rw * ppm, y0), (x0, y0)]
    for li, loop in enumerate(o.data.loops):
        X, Y = px[loop.vertex_index]
        uvl.data[li].uv = (X / AT_W, 1 - Y / AT_H)
    return o


def pivot(name, M):
    e = bpy.data.objects.new(name, None); sc.collection.objects.link(e)
    e.parent = root; e.matrix_world = M; e.empty_display_size = 0.01
    PIVOTS[name] = e
    return e


def kabel(name, pts, r, m=M_CABLE, n=10):
    cu = bpy.data.curves.new(name, 'CURVE'); cu.dimensions = '3D'
    sp = cu.splines.new('BEZIER'); sp.bezier_points.add(len(pts) - 1)
    for bp, p in zip(sp.bezier_points, pts):
        bp.co = p; bp.handle_left_type = bp.handle_right_type = 'AUTO'
    cu.bevel_depth = r; cu.bevel_resolution = 2; cu.resolution_u = 8
    o = bpy.data.objects.new(name, cu); sc.collection.objects.link(o)
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(o.evaluated_get(dg))
    bpy.data.objects.remove(o); bpy.data.curves.remove(cu)
    verts = [v.co.copy() for v in me.vertices]; faces = [list(p.vertices) for p in me.polygons]
    bpy.data.meshes.remove(me)
    return mk(name, verts, faces, m)


def T(u, v, n=0.0):
    return Matrix.Translation((n, u, v))


# ================================================================ konstrukcja kadłuba
def pas(name, pts, nrm, w, d, m, n0=0.0):
    """listwa prostokątna w × d wzdłuż łamanej; nrm = kierunek do środka kadłuba w każdym punkcie, n0 = odsunięcie od poszycia"""
    V, Fc = [], []; n = len(pts)
    for i in range(n):
        t = (pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]).normalized()
        nn = (nrm[i] - t * nrm[i].dot(t)).normalized(); b = t.cross(nn)
        for (a, c) in ((-w / 2, n0), (w / 2, n0), (w / 2, n0 + d), (-w / 2, n0 + d)):
            V.append(pts[i] + b * a + nn * c)
    for i in range(n - 1):
        for k in range(4):
            a = i * 4 + k; b_ = i * 4 + (k + 1) % 4
            Fc.append([a, b_, b_ + 4, a + 4])
    Fc += [[3, 2, 1, 0], [4 * n - 4, 4 * n - 3, 4 * n - 2, 4 * n - 1]]
    bm = bmesh.new(); vs = [bm.verts.new(v) for v in V]
    for f in Fc:
        bm.faces.new([vs[i] for i in f])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm_to(name, bm, m, Matrix())


NITY_V, NITY_F = [], []


def nit(p, n, r=0.0036):
    """łeb nita: niska kopułka 6-boczna (wszystkie w jednej siatce)"""
    n = n.normalized(); a = (Vector((0, 0, 1)) if abs(n.z) < 0.9 else Vector((1, 0, 0))).cross(n).normalized(); b = n.cross(a)
    o = len(NITY_V)
    for rr, hh in ((r, 0.0), (r * 0.7, r * 0.42)):
        for i in range(6):
            t = math.pi / 3 * i; NITY_V.append(p + a * (rr * math.cos(t)) + b * (rr * math.sin(t)) + n * hh)
    for i in range(6):
        k = (i + 1) % 6; NITY_F.append([o + i, o + k, o + 6 + k, o + 6 + i])
    NITY_F.append([o + 6 + i for i in range(6)])


def nity_wzdluz(pts, nrm, odst, n0, bok=0.0, r=0.0036):
    zapas = odst / 2
    for i in range(len(pts) - 1):
        d = pts[i + 1] - pts[i]; L = d.length
        if L < 1e-6: continue
        t = d / L; q = zapas
        while q < L:
            nn = nrm[i].lerp(nrm[i + 1], q / L).normalized(); b = t.cross(nn).normalized()
            nit(pts[i] + t * q + b * bok + nn * n0, nn, r); q += odst
        zapas = q - L


LUZ = 0.012        # odstęp od poszycia, żeby siatki się nie przenikały


def wrega(s, h0, h1, strona, w=0.034, d=0.040):
    """wręga (kątownik: stopka przy poszyciu + środnik) od wysokości h0 do h1 po jednej stronie; h1=None = przez grzbiet do osi"""
    C = (0.0, 1.95); pts, nrm = [], []
    for k in range(0, 121):
        a = math.radians(-62 + 152 * k / 120)
        r3 = [promien((0, C[1], q), (math.cos(a), math.sin(a), 0)) for q in (s - w / 2 - 0.002, s, s + w / 2 + 0.002)]
        if None in r3 or max(r3) - min(r3) > 0.10: continue
        t = min(r3)                    # najwęższe miejsce pod stopką, żeby krawędź nie wyszła przez poszycie
        x, h = t * math.cos(a), C[1] + t * math.sin(a)
        if h < h0 or (h1 is not None and h > h1): continue
        pts.append(W(strona * x, s, h))
    if len(pts) < 3: return
    for i in range(len(pts)):
        t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        n = Vector((0, 1, 0)).cross(t).normalized()
        if n.dot(W(0, s, C[1]) - pts[i]) < 0: n = -n
        nrm.append(n)
    pas("BOM_wrega", pts, nrm, w, 0.003, M_GREEN, LUZ)
    sr = [p + Vector((0, 1, 0)) * (w / 2 - 0.0015) for p in pts]
    pas("BOM_wrega", sr, nrm, 0.003, d, M_GREEN, LUZ)
    st = [p + n * (d + LUZ - 0.002) - Vector((0, 1, 0)) * 0.006 + Vector((0, 1, 0)) * (w / 2) for p, n in zip(pts, nrm)]
    pas("BOM_wrega", st, nrm, 0.014, 0.003, M_GREEN, 0.0)
    nity_wzdluz(pts, nrm, 0.055, LUZ + 0.003, -0.005 if strona > 0 else 0.005)


def podluznica(h, s0, s1, strona, w=0.022, d=0.016):
    pts, nrm = [], []
    n = max(3, int((s1 - s0) / 0.06))
    for i in range(n + 1):
        s = s0 + (s1 - s0) * i / n; x = min(X_burta(s, h - w / 2 - 0.002), X_burta(s, h), X_burta(s, h + w / 2 + 0.002))
        dx = (X_burta(s + 0.02, h) - X_burta(s - 0.02, h)) / 0.04; dh = (X_burta(s, h + 0.02) - X_burta(s, h - 0.02)) / 0.04
        pts.append(W(strona * x, s, h)); nrm.append(Vector((-strona, -dx, dh)).normalized())
    pas("BOM_podluznica", pts, nrm, w, 0.0025, M_GREEN, LUZ)
    pas("BOM_podluznica", pts, nrm, 0.0025, d, M_GREEN, LUZ)
    nity_wzdluz(pts, nrm, 0.055, LUZ + 0.0025, 0.007)


HATCH = (1.37, 2.07, 1.35, 2.56)      # włazy: s0, s1, h0, h1 (obie burty)
for st in (-1, 1):
    wrega(0.66, 1.18, 2.42, st); wrega(1.02, 0.93, 2.45, st); wrega(1.345, 0.93, None, st)
    for s in (1.60, 1.84):
        wrega(s, 0.93, HATCH[2] - 0.045, st); wrega(s, HATCH[3] + 0.050, None, st)
    wrega(2.095, 0.93, None, st); wrega(2.42, 0.93, None, st)
    for h in (1.15, 1.32):
        podluznica(h, 1.02 if h < 1.2 else 0.80, 2.56, st)
    for h in (1.62, 1.98, 2.30):
        podluznica(h, 0.64, HATCH[0] - 0.03, st); podluznica(h, HATCH[1] + 0.05, 2.56, st)
    for h in (2.62, 2.84):
        podluznica(h, 1.36, 2.56, st)
    # obrzeże włazu (rama z blachy z nitami)
    podluznica(HATCH[3] + 0.028, HATCH[0], HATCH[1], st, 0.036, 0.020)

# ================================================================ okno celownika (rys. 43-44) i okrągłe szyby (rys. 56)
OK_X, OK_H0, OK_H1, OK_HD = 0.236, 1.735, 2.105, 1.485    # pół szerokości, dół i góra szyb, dół pokrywy


def pn(x, h):
    s = S_dziob(x, h); e = 0.015
    dx = (S_dziob(x + e, h) - S_dziob(x - e, h)) / (2 * e); dh = (S_dziob(x, h + e) - S_dziob(x, h - e)) / (2 * e)
    # ograniczenie pochylenia: przy bokach dziobu normalna zawija mocno na burtę
    n = Vector((-dx, -1.0, -dh)).normalized()
    return W(x, s, h), n


def platowina(name, xs, hs, odst, m, grub=0.0):
    V, Fc = [], []
    for h in hs:
        for x in xs:
            p, n = pn(x, h); V.append(p + n * odst)
    nx = len(xs)
    for i in range(len(hs) - 1):
        for k in range(nx - 1):
            a = i * nx + k; Fc.append([a, a + nx, a + nx + 1, a + 1])
    return mk(name, V, Fc, m, Matrix(), None, 60)


lin = lambda a, b, n: [a + (b - a) * i / n for i in range(n + 1)]
for (x0, x1) in ((-OK_X, 0.0), (0.0, OK_X)):
    platowina("BOM_szyba", lin(x0, x1, 8), lin(OK_H0 - 0.01, OK_H1 + 0.01, 10), 0.012, M_SZYBA)


def listwa(p0, p1, w, d, n0=0.002, nity=0.035, m=None):
    pts, nrm = [], []
    for i in range(17):
        x = p0[0] + (p1[0] - p0[0]) * i / 16; h = p0[1] + (p1[1] - p0[1]) * i / 16
        p, n = pn(x, h); pts.append(p); nrm.append(n)
    pas("BOM_rama_okna", pts, nrm, w, d, m or M_GREEN, n0)
    if nity:
        for b in ((-w * 0.28, w * 0.28) if w > 0.035 else (0.0,)):
            nity_wzdluz(pts, nrm, nity, n0 + d, b, 0.003)


for x in (-OK_X, OK_X):
    xr = x + math.copysign(0.021, x); listwa((xr, OK_HD - 0.02), (xr, OK_H1 + 0.042), 0.045, 0.020, 0.007)
listwa((0, OK_H0), (0, OK_H1), 0.018, 0.026, nity=0)
for (a, b) in (((-OK_X, OK_H0), (-OK_X, OK_H1)), ((OK_X, OK_H0), (OK_X, OK_H1)), ((-OK_X, OK_H0), (OK_X, OK_H0)), ((-OK_X, OK_H1), (OK_X, OK_H1)), ((0, OK_H0), (0, OK_H1))):
    listwa(a, b, 0.024, 0.009, -0.005, 0, M_BURTA)
listwa((-OK_X, OK_H1 + 0.021), (OK_X, OK_H1 + 0.021), 0.045, 0.020, 0.007)
listwa((-OK_X, OK_H0 - 0.028), (OK_X, OK_H0 - 0.028), 0.052, 0.020, 0.007)
listwa((-OK_X, OK_HD), (OK_X, OK_HD), 0.040, 0.020, 0.007)
# pokrywa dolnego okna: blacha z uszczelką, górą na zaczepach, dołem trzy zatrzaski, po bokach uchwyty
platowina("BOM_pokrywa", lin(-OK_X + 0.014, OK_X - 0.014, 16), lin(OK_HD + 0.012, OK_H0 - 0.046, 10), 0.030, M_ALUFARBA)
for (a, b) in (((-OK_X + 0.018, OK_HD + 0.016), (OK_X - 0.018, OK_HD + 0.016)), ((-OK_X + 0.018, OK_H0 - 0.050), (OK_X - 0.018, OK_H0 - 0.050)),
               ((-OK_X + 0.018, OK_HD + 0.016), (-OK_X + 0.018, OK_H0 - 0.050)), ((OK_X - 0.018, OK_HD + 0.016), (OK_X - 0.018, OK_H0 - 0.050))):
    listwa(a, b, 0.010, 0.008, 0.030, 0, M_RUBBER)


def na_dziobie(x, h, odst=0.0):
    p, n = pn(x, h); up = Vector((0, 0, 1)); r = up.cross(n).normalized() * -1
    m = frame(p + n * odst, n, -r if (-r).x > 0 else r); return m


for x in (-0.165, 0.0, 0.165):        # zatrzaski
    m = na_dziobie(x, OK_HD + 0.010, 0.028)
    box("BOM_zatrzask", (0.008, 0, 0), (0.014, 0.020, 0.052), M_NICKEL, 0.003, 2, m)
    lathe("BOM_zatrzask_os", [(0.012, 0.006), (0.021, 0.006), (0.022, 0.004)], 10, M_NICKEL, m @ T(0, -0.016))
    box("BOM_zatrzask_jezyk", (0.020, 0, 0.020), (0.006, 0.013, 0.040), M_NICKEL, 0.002, 2, m)
for x in (-0.170, 0.170):             # uchwyty pokrywy
    m = na_dziobie(x, 1.590, 0.030)
    for v in (-0.045, 0.045):
        lathe("BOM_uchwyt_noga", [(0, 0.011), (0.003, 0.011), (0.004, 0.0055), (0.034, 0.0055)], 12, M_GREEN, m @ T(0, v))
    lathe("BOM_uchwyt", [(0, 0.0065), (0.106, 0.0065)], 12, M_GREEN, m @ T(0, -0.053, 0.034) @ Matrix.Rotation(math.radians(-90), 4, 'Y'))
quad_uv("BOM_tabl_pokrywa", "COVER", na_dziobie(0.115, 1.655, 0.036), 0.076, 0.019)
# inklinometr w dziobie (rys. 2 poz. 23)
m = frame(pn(0.325, 1.985)[0] + W(-0.030, 0.100, 0), (-0.18, -1, 0.0), (1, -0.18, 0))
box("BOM_inkl", (-0.006, 0, 0), (0.022, 0.11, 0.052), M_CRINKLE, 0.004, 2, m); quad_uv("BOM_inkl_t", "INC", m @ T(0, 0, 0.0052), 0.10, 0.045); box("BOM_inkl_wsp", (-0.035, 0.0, 0), (0.05, 0.03, 0.03), M_GREEN, 0.002, 2, m)

# okrągłe szyby w burtach: środek s 0,46, h 1,76, promień 0,095
PO_S, PO_H, PO_R = 0.470, 1.760, 0.095
for st in (-1, 1):
    x = X_burta(PO_S, PO_H); dx = (X_burta(PO_S + 0.05, PO_H) - X_burta(PO_S - 0.05, PO_H)) / 0.10
    n = Vector((-st, -dx, 0)).normalized()
    ring = []
    N = 40
    for i in range(N + 1):
        t = 2 * math.pi * i / N
        s = PO_S + PO_R * math.cos(t); h = PO_H + PO_R * math.sin(t)
        ring.append(W(st * X_burta(s, h), s, h))
    ring2 = []
    for i in range(N + 1):
        t = 2 * math.pi * i / N; s = PO_S + (PO_R + 0.016) * math.cos(t); h = PO_H + (PO_R + 0.016) * math.sin(t)
        x = min(X_burta(PO_S + (PO_R + d) * math.cos(t), PO_H + (PO_R + d) * math.sin(t)) for d in (-0.002, 0.016, 0.036)); ring2.append(W(st * x, s, h))
    pas("BOM_iluminator", ring2, [n] * (N + 1), 0.036, 0.016, M_GREEN, 0.006)
    nity_wzdluz(ring2, [n] * (N + 1), 0.030, 0.022, 0.0, 0.003)
    pas("BOM_iluminator_zewn", ring, [n] * (N + 1), 0.022, 0.010, M_BURTA, -0.005)
    V = [sum(ring[:-1], Vector()) / N + n * 0.010] + [p + n * 0.010 for p in ring[:-1]]
    mk("BOM_szyba", V, [[0, 1 + i, 1 + (i + 1) % N] for i in range(N)], M_SZYBA)

# wzmocnienie pod oknem: skrzynka z blachy kryjąca od środka zewnętrzne okucie cumownicze (h 1,26-1,45, s 0,27-0,53)
V = [W(-0.150, 0.560, 1.462), W(0.150, 0.560, 1.462), W(-0.150, 0.745, 1.225), W(0.150, 0.745, 1.225)]
for h in (1.462, 1.225):
    V += [W(x, S_dziob(x, h) + 0.020, h) for x in (-0.150, 0.0, 0.150)]
bm = bmesh.new(); vs = [bm.verts.new(v) for v in V]
bmesh.ops.convex_hull(bm, input=vs); bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
bmesh.ops.bevel(bm, geom=list(bm.edges), offset=0.004, segments=2, affect='EDGES', profile=0.5)
bm_to("BOM_wzmocnienie", bm, M_GREEN, Matrix())
for h in (1.245, 1.442):
    for i in range(7):
        nit(W(-0.129 + 0.043 * i, 0.560 + 0.185 * (1.462 - h) / 0.237, h), Vector((0, -0.237, 0.185)), 0.0038)

# ================================================================ korba drzwi okna (rys. 47 poz. 8)
KO = frame(W(0.0, 0.800, 1.265), (0, -0.80, 0.60), (1, 0, 0))
lathe("BOM_korba_tarcza", [(-0.030, 0.0), (-0.030, 0.060), (-0.022, 0.078), (0, 0.080), (0.004, 0.077), (0.005, 0.0)], 40, M_GREEN, KO, cap0=False, cap1=False)
for i in range(18):
    t = math.radians(20 * i); bm_to("BOM_korba_zab", box_bm(0.006, 0.005, 0.014, 0.001, 1), M_NICKEL, KO @ Matrix.Rotation(-t, 4, 'X') @ T(0, 0.043, 0.007))
kp = pivot("PIV_BOM_KORBA", KO @ T(0, 0, 0.010))
Rk = Matrix.Rotation(math.radians(-14), 4, 'X')
bm_to("BOM_korba_ramie", box_bm(0.016, 0.032, 0.120, 0.006, 2), M_KNOB, Rk @ T(0, 0.045, 0.010), parent=kp)
lathe("BOM_korba_piasta", [(0.0, 0.020), (0.020, 0.018), (0.024, 0.010)], 20, M_NICKEL, Matrix(), parent=kp)
lathe("BOM_korba_uchwyt", [(0.0, 0.009), (0.010, 0.013), (0.035, 0.0155), (0.065, 0.0145), (0.082, 0.010), (0.086, 0.0)], 18, M_KNOB, Rk @ T(0, 0.095, 0.018), parent=kp, cap1=False)
lathe("BOM_korba_guzik", [(0.086, 0.006), (0.093, 0.006), (0.094, 0.004)], 10, M_NICKEL, Rk @ T(0, 0.095, 0.018), parent=kp)
pk = KO @ Vector((-0.03, 0, 0))
for st in (-1, 1):                    # zastrzały do burt i wałki do drzwi okna
    cyl_between("BOM_korba_wspornik", pk, W(st * (X_burta(0.86, 1.18) - 0.022), 0.86, 1.18), 0.013, M_GREEN)
    cyl_between("BOM_korba_walek", KO @ Vector((-0.045, st * 0.02, 0.03)), pn(st * 0.10, OK_HD - 0.035)[0] + Vector((0, -0.05, 0)), 0.008, M_NICKEL)

# ================================================================ elementy tablic
def dzwigienka(pid, M0, u, v, kat=36, skala=1.0):
    Mb = M0 @ T(u, v)
    lathe(pid + "_nakretka", [(0, 0.0072 * skala), (0.0030, 0.0072 * skala)], 6, M_NICKEL, Mb)
    lathe(pid + "_tulejka", [(0.0030, 0.0047 * skala), (0.0090, 0.0047 * skala), (0.0090, 0.0)], 14, M_NICKEL, Mb, cap1=False)
    e = pivot(pid, M0 @ T(u, v, 0.0090)); a = math.radians(kat)       # spoczynek: dźwigienka w dół (OFF), +2·kat wokół Y = ON
    Ml = Matrix(((math.cos(a), 0, math.sin(a), 0), (0, 1, 0, 0), (-math.sin(a), 0, math.cos(a), 0), (0, 0, 0, 1)))
    lathe(pid + "_dzwignia", [(-0.002, 0.0034), (0.0, 0.0034), (0.020, 0.0021), (0.0215, 0.0028), (0.0240, 0.0026), (0.0248, 0.0)], 10, M_NICKEL, Ml, parent=e, cap1=False)
    return e


def lampka(M0, u, v, kolor, nazwa, r=0.0075):
    Mb = M0 @ T(u, v)
    lathe("BOM_lampka_oprawa", [(0, r * 1.35), (0.004, r * 1.35), (0.0065, r * 1.08)], 18, M_NICKEL, Mb, cap0=False, cap1=False)
    e = pivot("LAMPKA_BOM_" + nazwa, Mb)
    lathe("LAMPKA_BOM_" + nazwa + "_szklo", [(0.004, r * 1.05), (0.0085, r * 0.95), (0.0115, r * 0.6), (0.0125, 0.0)], 16, LAMPY[kolor], Matrix(), parent=e, cap0=False, cap1=False)


def oslonka_swiatla(M0, u, v):        # daszek lampki tablicy (rys. 46 poz. 22)
    V, Fc = [], []; N = 12
    for x, r in ((0.0, 0.0125), (0.012, 0.0125), (0.018, 0.009)):
        for i in range(N + 1):
            t = math.pi * i / N; V.append((x, r * math.cos(t), r * math.sin(t)))
    for k in range(2):
        for i in range(N):
            a = k * (N + 1) + i; Fc.append([a, a + 1, a + N + 2, a + N + 1]); Fc.append([a + N + 1, a + N + 2, a + 1, a])
    o = 2 * (N + 1); Fc.append([o + i for i in range(N + 1)])
    mk("BOM_daszek", V, Fc, M_CRINKLE, M0 @ T(u, v))
    lathe("BOM_zarowka", [(0.0, 0.007), (0.008, 0.006), (0.010, 0.0)], 12, M_ZAROWKA, M0 @ T(u, v - 0.001), cap0=False, cap1=False)
    for d in (-0.018, 0.018):
        lathe("BOM_wkret", [(0, 0.0028), (0.0015, 0.0022)], 8, M_NICKEL, M0 @ T(u + d, v + 0.002))


def pokretlo_strzalka(pid, M0, u, v, L=0.032):
    """przełącznik obrotowy z długim noskiem (rys. 46 poz. 2, 15, 18); spoczynek = nosek w górę"""
    e = pivot(pid, M0 @ T(u, v))
    lathe(pid + "_podst", [(0, 0.0125), (0.005, 0.0120), (0.007, 0.0100), (0.007, 0.0)], 24, M_KNOB, Matrix(), parent=e, cap0=False, cap1=False)
    V = [(z, a, b) for z in (0.004, 0.017) for a, b in ((-0.0045, -L * 0.42), (0.0045, -L * 0.42), (0.0045, L * 0.25), (0.0, L * 0.58), (-0.0045, L * 0.25))]
    mk(pid + "_nosek", V, [[4, 3, 2, 1, 0], [5, 6, 7, 8, 9]] + [[i, (i + 1) % 5, 5 + (i + 1) % 5, 5 + i] for i in range(5)], M_KNOB, Matrix(), e)
    bm_to(pid + "_kreska", box_bm(0.0008, 0.0014, L * 0.36), M_WHITE, T(0, L * 0.32, 0.0172), parent=e)
    return e


def galka(pid, M0, u, v, r, h=0.016, kreska=True, m=None):
    e = pivot(pid, M0 @ T(u, v))
    lathe(pid + "_galka", [(0, r * 1.12), (0.003, r * 1.12), (0.004, r), (h - 0.0025, r * 0.96), (h - 0.0005, r * 0.86), (h, r * 0.78)], 32, m or M_KNOB, Matrix(), parent=e,
          cap0=False, flute=lambda i: 1.0 if i % 2 == 0 else 0.94)
    if kreska:
        bm_to(pid + "_kreska", box_bm(0.0010, 0.0016, r * 0.75), M_WHITE, T(0, r * 0.45, h + 0.0002), parent=e)
    return e


def gniazdo(M0, u, v, r=0.0135, lancuszek=True):
    lathe("BOM_gniazdo", [(0, r * 1.25), (0.003, r * 1.25), (0.004, r), (0.012, r), (0.012, r * 0.80), (0.003, r * 0.78), (0.003, 0)], 22, M_KNOB, M0 @ T(u, v), cap0=False, cap1=False,
          flute=None)
    for d in (-0.35, 0.35):
        lathe("BOM_gniazdo_styk", [(0.003, 0.0016), (0.009, 0.0014)], 8, M_NICKEL, M0 @ T(u + r * d, v))
    if lancuszek:                     # zaślepka na łańcuszku
        p = [M0 @ Vector((0.010, u + 0.012, v - r * 0.9 - 0.0062 * i)) for i in range(11)]
        for i in range(10):
            a = (p[i + 1] - p[i]); x = a.normalized(); y = (SWy(M0) if i % 2 else SWx(M0)); y = (y - x * y.dot(x)).normalized()
            mm = Matrix((x, y, x.cross(y))).transposed().to_4x4(); mm.translation = p[i]
            bm_to("BOM_ogniwo", box_bm(0.0085, 0.0045, 0.0014, 0.0006, 1), M_NICKEL, mm)
        q = M0 @ T(u + 0.012, v - r * 0.9 - 0.0062 * 10 - r)
        lathe("BOM_zaslepka", [(0, r * 1.05), (0.012, r * 1.05), (0.013, r * 0.92)], 22, M_KNOB, q, flute=lambda i: 1.0 if i % 2 else 0.95)


SWx = lambda M0: (M0.to_3x3() @ Vector((1, 0, 0))); SWy = lambda M0: (M0.to_3x3() @ Vector((0, 1, 0)))


def bezpiecznik(M0, u, v):
    lathe("BOM_bezp_nakr", [(0, 0.0068), (0.003, 0.0068)], 6, M_NICKEL, M0 @ T(u, v))
    lathe("BOM_bezp", [(0.003, 0.0046), (0.0085, 0.0046), (0.0095, 0.0036)], 14, M_KNOB, M0 @ T(u, v))


def zegar(M0, c):
    u, v, r = c; Mg = M0 @ T(u, v)
    lathe("BOM_zegar_ramka", [(0, r + 0.0060), (0.006, r + 0.0060), (0.008, r + 0.0040), (0.008, r + 0.0005), (0.0012, r - 0.0004)], 44, M_CRINKLE, Mg, cap0=False, cap1=False)
    for a in (45, 135, 225, 315):
        t = math.radians(a); k = r + 0.0085
        lathe("BOM_wkret", [(0, 0.0032), (0.0018, 0.0026)], 8, M_NICKEL, Mg @ T(k * math.cos(t), k * math.sin(t)))
    mk("BOM_zegar_szklo", [(0.0060, 0, 0)] + [(0.0060, r * math.cos(2 * math.pi * i / 36), r * math.sin(2 * math.pi * i / 36)) for i in range(36)],
       [[0, 1 + i, 1 + (i + 1) % 36] for i in range(36)], M_SZKLO_ZEGARA, Mg)


def wskazowka(pid, M0, c, L, w, n0, dol=0.0):
    e = pivot(pid, M0 @ T(c[0], c[1] + dol, n0))       # spoczynek = godz. 12
    V = [(0, -w * 0.6, -L * 0.22), (0, w * 0.6, -L * 0.22), (0, w, L * 0.62), (0, 0, L), (0, -w, L * 0.62)]
    mk(pid + "_w", V, [[0, 1, 2, 3, 4]], M_LUMI, Matrix(), e)
    lathe(pid + "_o", [(0, 0.0030), (0.0007, 0.0028), (0.0007, 0.0)], 12, M_KNOB, Matrix(), parent=e, cap0=False, cap1=False)


# ================================================================ tablica bomb (rys. 46)
box("BOM_sw_skrzynka", (-SW_D / 2 - 0.002, 0, 0), (SW_D, SW_W, SW_H), M_CASE, 0.016, 4, SW)
box("BOM_sw_plyta", (-0.0015, 0, 0), (0.003, SW_W - 0.004, SW_H - 0.004), M_CRINKLE, 0.001, 1, SW); quad_uv("BOM_sw_napisy", "SW", SW, SW_W - 0.006, SW_H - 0.006)
for v in (-0.17, 0.0, 0.17):          # zawiasy z lewej, zatrzaski z prawej
    lathe("BOM_zawias", [(0, 0.005), (0.05, 0.005)], 10, M_CASE, SW @ T(-SW_W / 2 - 0.004, v - 0.025, -0.006) @ Matrix.Rotation(math.radians(-90), 4, 'Y'))
    box("BOM_klamra", (-0.018, SW_W / 2 + 0.004, v), (0.030, 0.008, 0.030), M_NICKEL, 0.002, 2, SW)
for n, u, v, k in LAMPKI + DRZWI_Z:
    lampka(SW, u, v, k, n, 0.0078 if n.startswith("BOMBA") else 0.0068)
for u in (-0.055, 0.052):
    oslonka_swiatla(SW, u, 0.1365)
pokretlo_strzalka("PIV_BOM_WSKAZNIKI", SW, -0.107, 0.085, 0.030)
for i, (u, s) in enumerate(RAILS):
    dzwigienka(f"PIV_BOM_SZYNA_{i + 1}", SW, u, 0.089)
dzwigienka("PIV_BOM_GLOWNY", SW, -0.145, -0.020)
for pid, u in (("PIV_BOM_RECZNY", -0.109), ("PIV_BOM_AUTOMAT", -0.081)):       # klapki osłaniające (rys. 46 poz. 6 i 7)
    dzwigienka(pid, SW, u, -0.020)
    e = pivot(pid + "_KLAPKA", SW @ T(u, 0.004, 0.002))
    for (lo, hi) in (((0.024, -0.0095, -0.046), (0.0255, 0.0095, 0.0)), ((0.0, -0.0095, -0.046), (0.0255, -0.0085, 0.0)), ((0.0, 0.0085, -0.046), (0.0255, 0.0095, 0.0)), ((0.0, -0.0095, -0.0012), (0.0255, 0.0095, 0.0))):
        a, b = Vector(lo), Vector(hi); bm_to(pid + "_osl", box_bm(*(b - a), 0.0004, 1), M_RED, Matrix.Translation((a + b) / 2), parent=e)
dzwigienka("PIV_BOM_DRZWI_L", SW, -0.042, -0.016); dzwigienka("PIV_BOM_DRZWI_P", SW, -0.012, -0.016); dzwigienka("PIV_BOM_STABILIZATOR", SW, 0.022, -0.016)
pokretlo_strzalka("PIV_BOM_SWIATLO_TABLICY", SW, 0.116, -0.014, 0.030)
for (u, a, b) in CB:
    bezpiecznik(SW, u, -0.114)
# zrzut awaryjny: przycisk w głębi rurki (rys. 46 poz. 10)
lathe("BOM_salwa_podst", [(0, 0.0225), (0.006, 0.0225), (0.008, 0.019), (0.012, 0.0165)], 30, M_KNOB, SW @ T(-0.112, -0.176), cap0=False, cap1=False, flute=lambda i: 1 if i % 2 else 0.95)
tube("BOM_salwa_rurka", 0.0165, 0.0135, 0.010, 0.046, 28, M_NICKEL, SW @ T(-0.112, -0.176))
sp = pivot("PIV_BOM_SALWA", SW @ T(-0.112, -0.176, 0.012)); lathe("BOM_salwa_guzik", [(0, 0.012), (0.014, 0.012), (0.017, 0.009)], 20, M_RED, Matrix(), parent=sp)
gniazdo(SW, -0.078, -0.226)
pokretlo_strzalka("PIV_BOM_ZAPALNIKI", SW, 0.114, -0.171, 0.030)
dzwigienka("PIV_BOM_GNIAZDO", SW, 0.114, -0.208); gniazdo(SW, 0.114, -0.236)
# klucz zrzutu (firing key): rączka z przyciskiem na haku pod tablicą, przewód wpięty w gniazdo z rys. 46 poz. 11.
# Instrukcja opisuje klucz, ale go nie rysuje: kształt rączki i hak zgadnięte.
KL = SW @ T(0.052, -0.300, 0.020) @ Matrix.Rotation(math.radians(-90), 4, 'Y')      # oś X = w górę
lathe("BOM_klucz_raczka", [(-0.112, 0.007), (-0.106, 0.0125), (-0.080, 0.0145), (-0.045, 0.0135), (-0.012, 0.0155), (0.0, 0.0155), (0.003, 0.0125), (0.003, 0.0085)], 24, M_KNOB, KL, cap1=False,
      flute=lambda i: 1.0 if i % 2 else 0.97)
e = pivot("PIV_BOM_KLUCZ", KL @ T(0, 0, 0.002)); lathe("BOM_klucz_przycisk", [(0, 0.0080), (0.008, 0.0080), (0.0105, 0.0062), (0.011, 0.0)], 18, M_RED, Matrix(), parent=e, cap0=False, cap1=False)
box("BOM_klucz_hak", (0.0105, 0.052, -0.290), (0.028, 0.012, 0.004), M_NICKEL, 0.001, 1, SW @ T(0, 0, -0.022)); box("BOM_klucz_hak", (0.0, 0.052, -0.283), (0.004, 0.012, 0.018), M_NICKEL, 0.001, 1, SW @ T(0, 0, -0.008))
tube("BOM_klucz_obejma", 0.0180, 0.0158, -0.016, -0.008, 20, M_NICKEL, KL)
lathe("BOM_klucz_wtyk", [(0.004, 0.0100), (0.030, 0.0100), (0.034, 0.0080), (0.050, 0.0065)], 18, M_KNOB, SW @ T(-0.078, -0.226), cap0=False, flute=lambda i: 1.0 if i % 2 else 0.95)
kabel("BOM_klucz_przewod", [SW @ Vector((n, u, v)) for n, u, v in ((0.048, -0.078, -0.226), (0.066, -0.070, -0.262), (0.056, -0.030, -0.390), (0.034, 0.020, -0.455), (0.022, 0.050, -0.440), (0.020, 0.052, -0.410))], 0.0042)
# wspornik tablicy: rama do wręg i nogi do podłużnicy
for u in (-0.14, 0.14):
    a = SW @ Vector((-SW_D - 0.002, u, -0.20)); s = -a.y; cyl_between("BOM_sw_wsp", a, W(-(X_burta(s, 1.34) - 0.01), s, 1.34), 0.010, M_GREEN)
    a = SW @ Vector((-SW_D - 0.002, u, 0.20)); s = -a.y; cyl_between("BOM_sw_wsp", a, W(-(X_burta(s, a.z) - 0.008), s, a.z), 0.010, M_GREEN)

# ================================================================ tablica przyrządów (rys. 47)
box("BOM_ip_skrzynka", (-IP_D / 2 - 0.002, 0, 0), (IP_D, IP_W, IP_H), M_CASE, 0.022, 4, IP)
box("BOM_ip_plyta", (-0.0015, 0, 0), (0.003, IP_W - 0.02, IP_H - 0.02), M_CRINKLE, 0.001, 1, IP)
o = quad_uv("BOM_ip_napisy", "IP", IP, IP_W, IP_H, n_off=0.0004)
for c in (ASI, ALT, TMP):
    zegar(IP, c)
wskazowka("PIV_BOM_PREDKOSC", IP, ASI, 0.031, 0.0016, 0.0030)
wskazowka("PIV_BOM_WYSOKOSC_1000", IP, ALT, 0.021, 0.0026, 0.0026); wskazowka("PIV_BOM_WYSOKOSC_100", IP, ALT, 0.032, 0.0015, 0.0036)
wskazowka("PIV_BOM_TEMPERATURA", IP, TMP, 0.020, 0.0013, 0.0030, dol=-0.004)
galka("PIV_BOM_CISNIENIE", IP, ALT[0] - 0.046, ALT[1] - 0.044, 0.0065, 0.013, False)
oslonka_swiatla(IP, 0.0, 0.112)
pokretlo_strzalka("PIV_BOM_SWIATLO_PRZYRZADOW", IP, 0.034, -0.086, 0.030)
dzwigienka("PIV_BOM_REFLEKTOREK", IP, 0.082, -0.088); dzwigienka("PIV_BOM_TERMOMETR", IP, 0.116, -0.088)
for u in (-0.12, 0.10):
    a = IP @ Vector((-IP_D, u, 0.10)); s = -a.y; cyl_between("BOM_ip_wsp", a, W(-(X_burta(s, 1.98) - 0.008), s, 1.98), 0.009, M_GREEN)
    a = IP @ Vector((-IP_D, u, -0.10)); s = -a.y; cyl_between("BOM_ip_wsp", a, W(-(X_burta(s, 1.64) - 0.008), s, 1.64), 0.009, M_GREEN)
# reflektorek na przegubie (rys. 47 poz. 9)
RF = frame(IP @ Vector((0.010, -0.150, -0.185)), IP.to_3x3() @ Vector((0.85, 0.35, -0.38)), IP.to_3x3() @ Vector((0, 1, 0)))
lathe("BOM_reflektorek", [(-0.075, 0.010), (-0.070, 0.016), (-0.030, 0.018), (-0.012, 0.024), (0.0, 0.026), (0.010, 0.026), (0.010, 0.022), (0.002, 0.021)], 26, M_CRINKLE, RF, cap1=False)
lathe("BOM_reflektorek_szklo", [(0.003, 0.0215), (0.0045, 0.0)], 24, M_ZAROWKA, RF, cap0=False, cap1=False)
a = RF @ Vector((-0.04, 0, 0)); s = -a.y; cyl_between("BOM_reflektorek_ramie", a, IP @ Vector((-0.05, -0.150, -0.13)), 0.007, M_GREEN, 10)

# ================================================================ interwałomierz i tablica WARNING (rys. 46 poz. 24)
box("BOM_iv_skrzynka", (-IV_D / 2 - 0.002, 0, 0), (IV_D, IV_W, IV_H), M_CASE, 0.008, 3, IV)
box("BOM_iv_plyta", (-0.0015, 0, 0), (0.003, IV_W, IV_H), M_CRINKLE, 0.001, 1, IV); quad_uv("BOM_iv_napisy", "IV", IV, IV_W, IV_H)
e = pivot("PIV_BOM_ODSTEP", IV @ T(IVD[0], IVD[1])); r = IVD[2]
lathe("BOM_iv_tarcza", [(0, r), (0.004, r), (0.0055, r * 0.95), (0.0055, r * 0.42), (0.013, r * 0.38), (0.014, r * 0.30)], 40, M_KNOB, Matrix(), parent=e, cap0=False)
lathe("BOM_iv_korbka", [(0.0055, 0.0050), (0.018, 0.0045), (0.019, 0.003)], 14, M_NICKEL, T(0, r * 0.70), parent=e); bm_to("BOM_iv_kreska", box_bm(0.0008, 0.0014, r * 0.22), M_WHITE, T(0, r * 0.90, 0.0055), parent=e)
galka("PIV_BOM_LICZBA", IV, IVS[0], IVS[1], 0.0135, 0.015)
dzwigienka("PIV_BOM_SELECT_TRAIN", IV, 0.106, 0.030); lampka(IV, 0.106, -0.028, "czerwona", "INTERWAL", 0.0062)
for u in (-0.09, 0.09):
    a = IV @ Vector((-IV_D, u, 0)); s = -a.y; cyl_between("BOM_iv_wsp", a, W(-(X_burta(s, 1.56) - 0.01), s, 1.56), 0.009, M_GREEN)
box("BOM_wa_blacha", (-0.0015, 0, 0), (0.003, WA_W, WA_H), M_CRINKLE, 0.001, 1, WA); quad_uv("BOM_wa_napisy", "WA", WA, WA_W - 0.002, WA_H - 0.002)
for u in (-0.11, 0.11):
    a = WA @ Vector((-0.003, u, 0.05)); s = -a.y; cyl_between("BOM_wa_wsp", a, W(-(X_burta(s, 1.33) - 0.01), s, 1.33), 0.006, M_GREEN, 8)

# ================================================================ blokada zamków bombowych (rys. 46 poz. 23)
LK = rama(-0.640, 0.985, 1.560, 30)
lathe("BOM_zamek_beben", [(-0.10, 0.045), (-0.02, 0.050), (0.0, 0.048), (0.006, 0.040), (0.006, 0.0)], 30, M_GREEN, LK, cap1=False)
quad_uv("BOM_zamek_tabl", "LOCK", LK @ T(0, -0.0005, 0.0066), 0.060, 0.032)
lp = pivot("PIV_BOM_ZAMKI", LK @ T(0, 0.0, 0.012)); Rl = Matrix.Rotation(math.radians(62), 4, 'X')
bm_to("BOM_zamek_ramie", box_bm(0.008, 0.018, 0.125, 0.003, 2), M_NICKEL, Rl @ T(0, 0.055), parent=lp)
lathe("BOM_zamek_os", [(-0.006, 0.013), (0.010, 0.012), (0.012, 0.008)], 16, M_NICKEL, Matrix(), parent=lp)
lathe("BOM_zamek_uchwyt", [(0, 0.007), (0.008, 0.011), (0.050, 0.012), (0.058, 0.008), (0.060, 0)], 16, M_RED, Rl @ T(0, 0.110, 0.004), parent=lp, cap1=False)

# ================================================================ skrzynka rozdzielcza nad drzwiami wręgi 5 (rys. 45)
box("BOM_jb_skrzynka", (-JB_D / 2 - 0.002, 0, 0), (JB_D, JB_W, JB_H), M_GREEN, 0.006, 3, JB); quad_uv("BOM_jb_napisy", "JB", JB, JB_W - 0.004, JB_H - 0.004)
for (u, v) in ((-0.143, 0.037), (-0.088, 0.037), (-0.068, -0.044), (-0.014, -0.044), (0.068, -0.044)):
    bezpiecznik(JB, u, v)
dzwigienka("PIV_BOM_JB_SWIATLO", JB, -0.016, 0.028); dzwigienka("PIV_BOM_JB_WIEZYCZKA", JB, 0.024, 0.028); dzwigienka("PIV_BOM_JB_GNIAZDO", JB, -0.180, -0.030)
gniazdo(JB, -0.138, -0.032, 0.0145, False); gniazdo(JB, 0.128, -0.030, 0.0145, False); lampka(JB, 0.174, -0.030, "bialy", "KLUCZ_TEST", 0.0075)
lathe("BOM_jb_zawias", [(0, 0.0045), (JB_W, 0.0045)], 10, M_GREEN, JB @ T(-JB_W / 2, -JB_H / 2 - 0.003, -0.002) @ Matrix.Rotation(math.radians(90), 4, 'Z'))

# ================================================================ interfon na prawej burcie, słuchawki
box("BOM_ic_skrzynka", (-IC_D / 2 - 0.002, 0, 0), (IC_D, IC_W, IC_H), M_CASE, 0.004, 2, IC); quad_uv("BOM_ic_napisy", "IC", IC, IC_W, IC_H)
galka("PIV_BOM_GLOSNOSC", IC, 0, 0.014, 0.0105, 0.013)
for u in (-0.025, 0.025):
    lathe("BOM_ic_gniazdo", [(0, 0.0075), (0.006, 0.0075), (0.007, 0.004), (0.004, 0.0035)], 14, M_NICKEL, IC @ T(u, -0.038), cap0=False, cap1=False)
lathe("BOM_ic_przycisk", [(0, 0.0075), (0.004, 0.0075), (0.005, 0.0055), (0.009, 0.0055), (0.0095, 0.0)], 16, M_KNOB, IC @ T(0, -0.067 + 0.0), cap0=False, cap1=False)
a = IC @ Vector((-IC_D, 0, 0)); s = -a.y; boxw("BOM_ic_wsp", (a.x - 0.01, s - 0.02, 1.86), (X_burta(s, 1.9) - 0.006, s + 0.02, 1.94), M_GREEN)

# ================================================================ celownik Norden Mk 15 na stabilizatorze
NX, NS = 0.030, 1.115                 # środek głowicy
BH = 1.045                            # spód stabilizatora
for (x, s) in ((-0.20, NS - 0.10), (0.12, NS - 0.10), (-0.20, NS + 0.10), (0.12, NS + 0.10)):   # łoże z rur, amortyzatory
    xs = math.copysign(max(0.035, X_burta(s - 0.03, 0.90) - 0.040), x)        # dziób jest tu wąski: nogi schodzą się na podłodze
    cyl_between("BOM_loze_noga", W(xs, s, 0.90), W(x, s, BH - 0.025), 0.014, M_GREEN, 14)
    boxw("BOM_loze_stopa", (xs - 0.026, s - 0.026, 0.899), (xs + 0.026, s + 0.026, 0.906), M_GREEN, 0.002)
    lathe("BOM_loze_amort", [(0, 0.022), (0.006, 0.022), (0.008, 0.016), (0.020, 0.015), (0.021, 0.019), (0.027, 0.019)], 16, M_RUBBER, Matrix.Translation(W(x, s, BH - 0.027)) @ Matrix.Rotation(math.radians(-90), 4, 'Y'))
for s in (NS - 0.10, NS + 0.10):
    cyl_between("BOM_loze_rura", W(-0.195, s, 1.012), W(0.115, s, 1.012), 0.010, M_GREEN)
MS = frame(W(-0.045, NS + 0.105, BH + 0.085), (0, -1, 0), (1, 0, 0))      # czoło stabilizatora do operatora
box("BOM_stab", (-0.105, 0, 0), (0.210, 0.440, 0.160), M_CRACKLE, 0.014, 4, MS)
box("BOM_stab_kolnierz", (-0.105, 0, 0.070), (0.216, 0.446, 0.012), M_CASE, 0.004, 2, MS)
MSP = MS @ T(-0.105, -0.012, 0.0035)                                      # panel kierunkowy (lewa strona)
box("BOM_stab_panel", (-0.0015, 0, 0), (0.004, 0.206, 0.128), M_CASE, 0.001, 1, MSP); quad_uv("BOM_stab_napisy", "STAB", MSP @ T(0, 0, 0.0008), 0.200, 0.124)
for i, (u, pid) in enumerate(((-0.062, "PIV_BOM_SPRZEGLO_KIER"), (0.062, "PIV_BOM_SPRZEGLO_CEL"))):   # dźwignie sprzęgieł
    e = pivot(pid, MSP @ T(u, -0.004, 0.002)); lathe(pid + "_o", [(0, 0.016), (0.008, 0.015), (0.010, 0.011)], 24, M_NICKEL, Matrix(), parent=e)
    bm_to(pid + "_r", box_bm(0.007, 0.012, 0.052, 0.003, 2), M_NICKEL, T(0, 0.024, 0.011), parent=e); lathe(pid + "_g", [(0.010, 0.0065), (0.028, 0.0075), (0.032, 0.005)], 14, M_KNOB, T(0, 0.046), parent=e)
box("BOM_stab_pokrywa", (0.003, 0.115, -0.005), (0.008, 0.150, 0.100), M_CRACKLE, 0.004, 3, MS)
lathe("BOM_stab_zyro", [(0.0, 0.043), (0.010, 0.043), (0.018, 0.036), (0.022, 0.020), (0.023, 0.0)], 34, M_CRACKLE, MS @ T(0.115, -0.005, 0.006), cap0=False, cap1=False)
for (u, v) in ((0.050, 0.035), (0.180, 0.035), (0.050, -0.045), (0.180, -0.045)):
    lathe("BOM_wkret", [(0, 0.0042), (0.003, 0.0036)], 10, M_NICKEL, MS @ T(u, v, 0.006))
HT = BH + 0.165                       # wierzch stabilizatora
UP = Matrix.Rotation(math.radians(-90), 4, 'Y')                           # lokalna oś X (toczenie) -> w górę
lathe("BOM_glowica_obrotnica", [(0, 0.078), (0.012, 0.078), (0.016, 0.066), (0.030, 0.062)], 44, M_NICKEL, Matrix.Translation(W(NX, NS, HT)) @ UP)
GL = frame(W(NX, NS, HT + 0.030), (0, -1, 0), (1, 0, 0))                  # układ głowicy: X do operatora, Y w prawo, Z w górę (0 = spód głowicy)
box("BOM_glowica_korpus", (0.0, 0.015, 0.085), (0.185, 0.215, 0.160), M_CRACKLE, 0.030, 5, GL)
box("BOM_glowica_kolnierz", (0.0, 0.015, 0.088), (0.189, 0.219, 0.008), M_CASE, 0.003, 2, GL)
# żyroskop pionowy: bęben z kopułą nad korpusem, po lewej
lathe("BOM_zyro_beben", [(0, 0.078), (0.045, 0.078), (0.062, 0.074), (0.078, 0.060), (0.088, 0.036), (0.092, 0.014), (0.092, 0.0)], 44, M_CRACKLE, GL @ T(-0.050, 0.158, -0.012) @ UP, cap0=False, cap1=False)
lathe("BOM_zyro_obrecz", [(0.040, 0.081), (0.050, 0.081)], 44, M_CASE, GL @ T(-0.050, 0.158, -0.012) @ UP)
lathe("BOM_zyro_aretaz", [(0.092, 0.011), (0.104, 0.011), (0.106, 0.008)], 20, M_NICKEL, GL @ T(-0.050, 0.158, -0.012) @ UP, flute=lambda i: 1 if i % 2 else 0.9)
for d, k in ((-0.030, 0), (0.030, 1)):                                    # poziomnice i pokrętła poziomowania
    pm = GL @ Matrix.Translation((0.046, -0.050 + d * 0.9, 0.222))
    lathe("BOM_poziomnica", [(-0.020, 0.0), (-0.020, 0.0052), (0.020, 0.0052), (0.020, 0.0)], 14, M_POZIOMNICA, pm @ (Matrix.Rotation(math.radians(90), 4, 'Z') if k else Matrix()), cap0=False, cap1=False)
    galka("PIV_BOM_POZIOM_" + "AB"[k], GL @ Matrix.Translation((0.088, 0, 0)), -0.078 + 0.056 * k, 0.120, 0.012, 0.022, False, M_ALUGAL)
# luneta: rura skośna do operatora, muszla gumowa
LU = frame(GL @ Vector((0.012, 0.058, 0.150)), Vector((0, -0.62, 0.785)), (1, 0, 0))
lathe("BOM_luneta", [(0, 0.030), (0.030, 0.030), (0.034, 0.024), (0.092, 0.024), (0.094, 0.027), (0.106, 0.027), (0.106, 0.0)], 32, M_CRINKLE, LU, cap0=False, cap1=False)
lathe("BOM_okular_guma", [(0.104, 0.022), (0.110, 0.026), (0.128, 0.031), (0.140, 0.034), (0.140, 0.030), (0.120, 0.018), (0.112, 0.014)], 32, M_RUBBER, LU, cap0=False, cap1=False)
lathe("BOM_okular_szklo", [(0.111, 0.0165), (0.113, 0.0)], 28, M_SOCZEWKA, LU, cap0=False, cap1=False)
galka("PIV_BOM_OSTROSC", frame(LU @ Vector((0.060, 0.024, 0)), (1, 0, 0), (0, 1, 0)), 0, 0, 0.009, 0.012, False, M_ALUGAL)
# prawa strona: tarcza prędkości (disc speed), ramię odchyłki (trail), pokrętła RATE / DISPLACEMENT współosiowe
PR = frame(GL @ Vector((0.0, 0.122, 0.085)), (1, 0, 0), (0, 1, 0))
lathe("BOM_tarcza_obud", [(0, 0.062), (0.022, 0.062), (0.028, 0.056)], 44, M_CRACKLE, PR @ T(0.018, 0.020))
e = pivot("PIV_BOM_TARCZA", PR @ T(0.018, 0.020, 0.029)); 
V = [(0, 0, 0)] + [(0, 0.050 * math.sin(2 * math.pi * i / 48), 0.050 * math.cos(2 * math.pi * i / 48)) for i in range(48)]
od = mk("BOM_tarcza_skala", V, [[0, 1 + (i + 1) % 48, 1 + i] for i in range(48)], M_PANEL, Matrix(), e)
uvl = od.data.uv_layers.new(name="UVMap"); X0, Y0, rw, rh, ppm = REG["DISC"]
for li, lo in enumerate(od.data.loops):
    v = od.data.vertices[lo.vertex_index].co; k = 0.0545 / 0.050
    uvl.data[li].uv = ((X0 + (0.055 + v.y * k) * ppm) / AT_W, 1 - (Y0 + (0.055 - v.z * k) * ppm) / AT_H)
lathe("BOM_tarcza_galka", [(0.0, 0.016), (0.012, 0.015), (0.014, 0.012)], 26, M_ALUGAL, Matrix(), parent=e, flute=lambda i: 1 if i % 2 else 0.94)
MT = PR @ T(0.0, 0.096, 0.006); quad_uv("BOM_trail", "TRAIL", MT, 0.10, 0.030); box("BOM_trail_l", (-0.003, 0, 0), (0.006, 0.106, 0.036), M_CASE, 0.002, 2, MT)
e = pivot("PIV_BOM_TRAIL", MT @ T(0.02, -0.060)); bm_to("BOM_trail_ramie", box_bm(0.004, 0.007, 0.080, 0.001, 1), M_NICKEL, T(0, 0.040, 0.003), parent=e); lathe("BOM_trail_g", [(0.004, 0.006), (0.016, 0.006)], 14, M_KNOB, T(0, 0.074), parent=e)
KR = GL @ T(0.088, 0.045, 0.090)
for pid, r0, z0, z1 in (("PIV_BOM_RATE", 0.027, 0.004, 0.022), ("PIV_BOM_DISPL", 0.020, 0.024, 0.046)):
    e = pivot(pid, KR @ T(0, 0, z0)); lathe(pid + "_g", [(0, r0), (z1 - z0 - 0.003, r0), (z1 - z0, r0 * 0.86)], 48, M_ALUGAL, Matrix(), parent=e, flute=lambda i: 1 if i % 2 else 0.955)
KL = GL @ T(-0.060, 0.045, 0.090)     # lewa strona: TURN / DRIFT współosiowe
for pid, r0, z0, z1 in (("PIV_BOM_TURN", 0.027, 0.004, 0.022), ("PIV_BOM_DRIFT", 0.020, 0.024, 0.046)):
    e = pivot(pid, KL @ T(0, 0, z0)); lathe(pid + "_g", [(0, r0), (z1 - z0 - 0.003, r0), (z1 - z0, r0 * 0.86)], 48, M_ALUGAL, Matrix(), parent=e, flute=lambda i: 1 if i % 2 else 0.955)
quad_uv("BOM_nord_tabl", "NPL", GL @ T(0.016, 0.092, 0.0930), 0.056, 0.028)
# obiektyw i zwierciadło z przodu u dołu
OB = frame(GL @ Vector((-0.090, 0.058, 0.055)), (0, 0.9, -0.43), (-1, 0, 0))
box("BOM_obiektyw", (0.0, 0, 0), (0.050, 0.075, 0.075), M_CRACKLE, 0.008, 3, OB); box("BOM_obiektyw_szklo", (0.0252, 0, 0), (0.002, 0.052, 0.052), M_SOCZEWKA, 0.001, 1, OB)

# ================================================================ podstawa i poduszka bombardiera (przekrój: klęczy za celownikiem)
boxw("BOM_podest", (-0.27, 1.50, 0.900), (0.27, 1.98, 0.914), M_GREEN, 0.004)
PV = []
bm = box_bm(0.50, 0.44, 0.046, 0.018, 4); bm_to("BOM_poduszka", bm, M_SEAT, Matrix.Translation(W(0, 1.74, 0.937)))
for i in range(2):
    for j_ in range(2):
        lathe("BOM_guzik", [(0, 0.011), (0.003, 0.010), (0.004, 0.0)], 14, M_BELT, Matrix.Translation(W(-0.12 + 0.24 * i, 1.64 + 0.20 * j_, 0.9595)) @ UP, cap0=False, cap1=False)
for x in (-0.19, 0.19):
    boxw("BOM_pasek", (x - 0.014, 1.512, 0.9135), (x + 0.014, 1.524, 0.952), M_BELT, 0.003, 1)

# ================================================================ worek ociekowy pod wieżyczką (rys. 57)
BC = (0.0, 0.577)                     # oś wieżyczki (x, s); worek zamyka od dołu jej kulistą wnękę (R 0,565 na h 2,864)
RB, HB0, HB1 = 0.462, 2.495, 2.085
V, Fc = [], []; NU, NV = 60, 16
for k in range(NV + 1):
    q = k / NV; fi = q * math.pi / 2
    r = RB * (math.cos(fi) ** 0.62) if q < 1 else 0.0; h = HB0 - (HB0 - HB1) * (math.sin(fi) ** 0.95)
    for i in range(NU):
        t = 2 * math.pi * i / NU
        fald = 1 + 0.012 * math.sin(9 * t + 3 * q) * math.sin(math.pi * q) + 0.007 * math.sin(23 * t + 7 * q) * (1 - q)
        x, s = r * fald * math.sin(t), r * fald * math.cos(t)
        g = min(1, max(0, (0.34 - math.hypot(x, s)) / 0.14)); g = g * g * (3 - 2 * g)          # dno gładkie: fałdy zbiegające się w środku dawały wir
        V.append(W(x, BC[1] + s, h + 0.006 * math.sin(5 * t + 9 * q) * q * (1 - g)))
for k in range(NV):
    for i in range(NU):
        a = k * NU + i; b = k * NU + (i + 1) % NU; Fc.append([a, a + NU, b + NU, b])
mk("BOM_worek", V, Fc, M_PLOTNO, Matrix(), None, 80)
pt = [W(BC[0] + (RB + 0.004) * math.sin(2 * math.pi * i / 60), BC[1] + (RB + 0.004) * math.cos(2 * math.pi * i / 60), HB0 - 0.02) for i in range(61)]
nz = [(p - W(BC[0], BC[1], HB0 - 0.02)).normalized() for p in pt]
pas("BOM_worek_obrecz", pt, nz, 0.034, 0.003, M_BELT, 0.0)
for i in range(0, 60, 5):
    lathe("BOM_worek_kolek", [(0, 0.0085), (0.004, 0.0085), (0.006, 0.005), (0.012, 0.005), (0.013, 0.0)], 12, M_NICKEL, frame(pt[i] + nz[i] * 0.003, nz[i], Vector((0, 0, 1)).cross(nz[i])), cap0=False, cap1=False)


def na_worku(t, q):                   # punkt i normalna na worku (t = kąt od tyłu, q = 0 góra .. 1 dno)
    fi = q * math.pi / 2; r = RB * (math.cos(fi) ** 0.62) * 1.012; h = HB0 - (HB0 - HB1) * (math.sin(fi) ** 0.95)
    p = W(r * math.sin(t), BC[1] + r * math.cos(t), h); n = (p - W(0, BC[1], HB0 - 0.05)).normalized(); return p, n


zz = []                               # zamek błyskawiczny: łuk wejścia od tyłu
for i in range(33):
    a = math.pi * i / 32; zz.append(na_worku(-0.52 * math.cos(a), 0.80 - 0.62 * math.sin(a) ** 0.7))
pas("BOM_worek_tasma", [p for p, n in zz], [n for p, n in zz], 0.032, 0.002, M_BELT, 0.0)
pas("BOM_worek_zamek", [p for p, n in zz], [n for p, n in zz], 0.007, 0.0045, M_NICKEL, 0.0)
p, n = zz[-1]; box("BOM_worek_suwak", (0.007, 0, -0.018), (0.003, 0.009, 0.040), M_NICKEL, 0.001, 1, frame(p, n, Vector((0, 0, 1)).cross(n)))

# ================================================================ nagrzewnica i przewody powietrza (rys. 2 poz. 9; rury karbowane z rys. 46)
HX, HS, HH = -0.52, 2.30, 2.80
lathe("BOM_nagrzewnica", [(0, 0.055), (0.03, 0.105), (0.36, 0.105), (0.39, 0.060), (0.42, 0.060)], 32, M_ALUFARBA, Matrix.Translation(W(HX, HS + 0.20, HH)) @ Matrix.Rotation(math.radians(90), 4, 'Z'))
for s in (HS - 0.10, HS + 0.10):
    lathe("BOM_nagrzewnica_opaska", [(0, 0.108), (0.018, 0.108)], 32, M_NICKEL, Matrix.Translation(W(HX, s, HH)) @ Matrix.Rotation(math.radians(90), 4, 'Z'))
    boxw("BOM_nagrzewnica_wsp", (HX - 0.012, s - 0.018, HH + 0.10), (HX + 0.012, s, 3.02), M_GREEN)


def krzywa(pts, krok):
    cu = bpy.data.curves.new("k", 'CURVE'); cu.dimensions = '3D'; spl = cu.splines.new('BEZIER'); spl.bezier_points.add(len(pts) - 1)
    for bp, p in zip(spl.bezier_points, pts):
        bp.co = p; bp.handle_left_type = bp.handle_right_type = 'AUTO'
    cu.resolution_u = 32; o = bpy.data.objects.new("k", cu); sc.collection.objects.link(o)
    me = o.to_mesh(); q = [v.co.copy() for v in me.vertices]; o.to_mesh_clear(); bpy.data.objects.remove(o)
    out = [q[0]]; z = krok
    for i in range(len(q) - 1):
        d = q[i + 1] - q[i]; L = d.length
        while z <= L:
            out.append(q[i] + d * (z / L)); z += krok
        z -= L
    return out


def karbowana(name, pts, r, m, krok=0.007, n=16, amp=0.10):
    q = krzywa(pts, krok); V, Fc = [], []; y = None
    for i, p in enumerate(q):
        t = (q[min(i + 1, len(q) - 1)] - q[max(i - 1, 0)]).normalized()
        y = ((Vector((0, 0, 1)) if abs(t.z) < 0.9 else Vector((1, 0, 0))) if y is None else y); y = (y - t * y.dot(t)).normalized(); z = t.cross(y)
        rr = r * (1 + (amp if i % 2 else -amp) * 0.5)
        for k in range(n):
            a = 2 * math.pi * k / n; V.append(p + y * (rr * math.cos(a)) + z * (rr * math.sin(a)))
    for i in range(len(q) - 1):
        for k in range(n):
            a = i * n + k; b = i * n + (k + 1) % n; Fc.append([a, b, b + n, a + n])
    Fc += [list(reversed(range(n))), [(len(q) - 1) * n + k for k in range(n)]]
    return mk(name, V, Fc, m, Matrix(), None, 80)


karbowana("BOM_rura", [W(HX, HS - 0.22, HH), W(-0.62, 1.90, 2.76), W(-0.72, 1.55, 2.66), W(-0.70, 1.24, 2.46), W(-0.66, 0.98, 2.24), W(-0.58, 0.72, 2.12)], 0.045, M_PLOTNO2)
lathe("BOM_nawiew", [(0, 0.047), (0.02, 0.050), (0.05, 0.040), (0.09, 0.055), (0.09, 0.050), (0.055, 0.034)], 24, M_ALUFARBA, frame(W(-0.58, 0.725, 2.122), (0.45, 0.80, -0.42), (0, 0, 1)), cap1=False)

# ================================================================ kable i rurki (za tablicami, do skrzynek)
def rurka(pts, r=0.008, m=None):
    kabel("BOM_kabel", pts, r, m or M_CABLE)


sg = lambda u, d=SW_D: SW @ Vector((-d * 0.55, u, SW_H / 2))
for u, r in ((0.02, 0.011), (0.06, 0.011)):        # dwa wtyki AN na wierzchu tablicy bomb
    M_ = Matrix.Translation(sg(u)) @ UP; lathe("BOM_wtyk", [(0, 0.017), (0.012, 0.017), (0.014, 0.014), (0.040, 0.014), (0.050, 0.010)], 16, M_CADM, M_, flute=lambda i: 1.0 if i % 2 else 0.95)
    q = sg(u) + Vector((0, 0, 0.05)); x = X_burta(1.30, 2.2); rurka([q, q + Vector((-0.02, -0.02, 0.07)), W(-(x - 0.05), 1.345 + 0.0 + u * 0.4, 2.22), W(-(X_burta(1.345, 2.6) - 0.06), 1.345 + u * 0.4, 2.60)], r)
q = SW @ Vector((-0.06, -0.06, -SW_H / 2)); karbowana("BOM_rura_kabli", [q, q + Vector((0, 0, -0.10)), W(-(X_burta(1.19, 1.27) - 0.05), 1.20, 1.27), W(-(X_burta(1.25, 1.10) - 0.05), 1.26, 1.10)], 0.014, M_CADM, 0.005, 12, 0.14)
q = IV @ Vector((-0.09, 0.07, -IV_H / 2)); lathe("BOM_wtyk", [(0, 0.016), (0.012, 0.016), (0.014, 0.013), (0.036, 0.013)], 16, M_CADM, Matrix.Translation(q) @ Matrix.Rotation(math.radians(90), 4, 'Y'), flute=lambda i: 1.0 if i % 2 else 0.95)
karbowana("BOM_rura_kabli", [q + Vector((0, 0, -0.034)), q + Vector((-0.04, -0.03, -0.075)), W(-0.52, 0.99, 1.47), SW @ Vector((-0.07, 0.17, -0.12))], 0.010, M_CADM, 0.004, 12, 0.14)
q = IP @ Vector((-0.05, 0.03, IP_H / 2)); lathe("BOM_wtyk", [(0, 0.015), (0.012, 0.015), (0.014, 0.012), (0.034, 0.012)], 16, M_CADM, Matrix.Translation(q) @ UP, flute=lambda i: 1.0 if i % 2 else 0.95)
rurka([q + Vector((0, 0, 0.034)), q + Vector((-0.03, -0.03, 0.07)), W(-0.62, 0.95, 2.12), W(-(X_burta(1.02, 2.1) - 0.05), 1.02, 2.10)], 0.008)
for k in range(3):                    # rurki ciśnień i przewód termometru: od tablicy przyrządów w dół za interwałomierzem
    a = IP @ Vector((-IP_D * 0.9, 0.12 - 0.03 * k, -0.08)); s = 0.72 + 0.022 * k
    kabel("BOM_rurka", [a, W(-(X_burta(s, 1.70) - 0.045), s, 1.70), W(-(X_burta(s + 0.1, 1.42) - 0.04), s + 0.1, 1.42), W(-(X_burta(1.0, 1.10) - 0.05), 1.0 + 0.02 * k, 1.10)], 0.0045, M_ALU)
for k in range(5):                    # wiązka rurek z rys. 45, wzdłuż prawej burty ponad podłużnicą
    kabel("BOM_wiazka", [W(X_burta(s, 2.66 + 0.022 * k) - 0.052, s, 2.66 + 0.022 * k) for s in (1.40, 1.70, 2.00, 2.30, 2.55)], 0.0065, M_ALU if k % 2 else M_GREEN)
for s in (1.60, 2.095, 2.42):
    boxw("BOM_obejma", (X_burta(s, 2.70) - 0.063, s - 0.012, 2.645), (X_burta(s, 2.70) - 0.058, s + 0.012, 2.765), M_ALU, 0.001, 1)
q = MS @ Vector((-0.105, -0.222, -0.03)); lathe("BOM_wtyk", [(0, 0.018), (0.012, 0.018), (0.014, 0.015), (0.042, 0.015), (0.050, 0.011)], 16, M_CADM, Matrix.Translation(q) @ Matrix.Rotation(math.radians(180), 4, 'Z'), flute=lambda i: 1.0 if i % 2 else 0.95)
rurka([q + Vector((-0.048, 0, 0)), q + Vector((-0.070, 0.0, 0.045)), W(-(X_burta(1.10, 1.22) - 0.05), 1.11, 1.22), W(-(X_burta(1.15, 1.36) - 0.06), 1.16, 1.36), SW @ Vector((-0.07, 0.02, -SW_H / 2))], 0.0095)
rurka([IC @ Vector((-0.03, 0, IC_H / 2)), IC @ Vector((-0.04, 0.0, IC_H / 2 + 0.06)), W(X_burta(1.345, 2.1) - 0.055, 1.33, 2.10), W(X_burta(1.345, 2.6) - 0.06, 1.345, 2.62)], 0.007)
# stalowe linki blokady zamków: od dźwigni w górę i do tyłu pod pokładem
for d, s1 in ((0.0, 1.30), (0.03, 1.33)):
    cyl_between("BOM_linka", LK @ Vector((-0.02 - d, -0.035, 0.02)), W(-(X_burta(s1, 2.44) - 0.055), s1, 2.44), 0.0022, M_NICKEL, 6)

# ================================================================ prawa burta: lina cumownicza, torba na tablice, tabela bombowa
RX, RS, RH = X_burta(1.17, 1.42) - 0.070, 1.17, 1.56
for k in range(7):                    # zwój liny na kołku
    rr = 0.115 + 0.008 * (k % 3); pts = []
    for i in range(41):
        t = 2 * math.pi * i / 40; pts.append(W(RX + 0.014 * (k % 4) - 0.01 + 0.004 * math.sin(3 * t + k), RS + rr * 0.86 * math.sin(t) + 0.004 * math.sin(k * 2.1), RH - 0.02 * (k % 2) + rr * 1.18 * math.cos(t)))
    V, Fc = [], []; n = 7
    for i, p in enumerate(pts):
        t = (pts[(i + 1) % 40] - pts[(i - 1) % 40]).normalized(); y = Vector((1, 0, 0)); y = (y - t * y.dot(t)).normalized(); z = t.cross(y)
        for q_ in range(n):
            a = 2 * math.pi * q_ / n + i * 0.55; r_ = 0.0085 * (1 + 0.10 * math.cos(3 * (a)))
            V.append(p + y * (r_ * math.cos(a)) + z * (r_ * math.sin(a)))
    for i in range(40):
        for q_ in range(n):
            a = i * n + q_; b = i * n + (q_ + 1) % n; Fc.append([a, b, b + n, a + n])
    mk("BOM_lina", V, Fc, M_LINA, Matrix(), None, 80)
cyl_between("BOM_kolek", W(X_burta(RS, RH + 0.10) - 0.006, RS, RH + 0.10), W(RX - 0.075, RS, RH + 0.125), 0.013, M_WOOD, 14)
boxw("BOM_kolek_plyta", (X_burta(RS, RH + 0.1) - 0.018, RS - 0.045, RH + 0.05), (X_burta(RS, RH + 0.1) - 0.010, RS + 0.045, RH + 0.15), M_GREEN)
TB = rama(X_burta(2.13, 1.56) - 0.064, 2.255, 1.66, 0, 0, 1)
box("BOM_torba", (-0.022, 0, 0), (0.044, 0.250, 0.200), M_PLOTNO, 0.014, 3, TB); box("BOM_torba_klapa", (0.004, 0, 0.040), (0.006, 0.256, 0.125), M_PLOTNO, 0.0025, 2, TB)
for u in (-0.075, 0.075):
    box("BOM_torba_pasek", (0.0085, u, 0.010), (0.003, 0.018, 0.150), M_BELT, 0.001, 1, TB); box("BOM_torba_sprz", (0.011, u, -0.030), (0.004, 0.026, 0.020), M_NICKEL, 0.0012, 1, TB)
TL = rama(X_burta(2.25, 2.02) - 0.050, 2.255, 2.03, 0, 0, 1)
box("BOM_tabela_deska", (-0.004, 0, 0), (0.006, 0.225, 0.290), M_MASONIT, 0.002, 1, TL); quad_uv("BOM_tabela", "LIST", TL, 0.200, 0.260); box("BOM_tabela_klips", (0.004, 0, 0.135), (0.008, 0.10, 0.022), M_NICKEL, 0.003, 2, TL)
for M_, d in ((TL, 0.05), (TB, 0.05)):
    for u in (-0.09, 0.09):
        a = M_ @ Vector((-0.006, u, 0.06)); s = -a.y; cyl_between("BOM_wsp", a, W(X_burta(s, a.z) - 0.006, s, a.z), 0.006, M_GREEN, 8)
# lampa przedziału pod stropem (przełącznik na skrzynce rozdzielczej)
LP = Matrix.Translation(W(0, 1.95, (promien((0, 1.95, 1.95), (0, 1, 0)) or 1.5) + 1.95 - 0.055)) @ Matrix.Rotation(math.radians(90), 4, 'Y')
lathe("BOM_lampa_oprawa", [(-0.03, 0.055), (0, 0.055), (0.006, 0.050), (0.008, 0.044)], 28, M_ALUFARBA, LP, cap1=False)
lathe("LAMPA_BOM_klosz", [(0.006, 0.044), (0.020, 0.040), (0.032, 0.026), (0.036, 0.0)], 28, M_ZAROWKA, Matrix(), parent=pivot("LAMPA_BOM", LP), cap0=False, cap1=False)

mk("BOM_nity", NITY_V, NITY_F, M_GREEN, Matrix(), None, 25)

# ================================================================ łączenie statycznych siatek według materiału, eksport
by_mat = {}
for o in STATIC:
    by_mat.setdefault(o.data.materials[0].name, []).append(o)
for mname, objs in by_mat.items():
    if len(objs) > 1:
        with bpy.context.temp_override(active_object=objs[0], selected_editable_objects=objs, selected_objects=objs):
            bpy.ops.object.join()
    objs[0].name = ("SZYBY_BOM" if mname == "BOM_szyba" else "STATIC_" + mname)
tris = {}
for o in sc.objects:
    if o.type == 'MESH':
        k = o.data.materials[0].name; tris[k] = tris.get(k, 0) + sum(len(p.vertices) - 2 for p in o.data.polygons)
glb = os.path.join(OUT, "STATION_BOMBARDIER.glb")
bpy.ops.export_scene.gltf(filepath=glb, export_format='GLB', use_selection=False, export_apply=True, export_yup=True,
                          export_image_format='AUTO', export_extras=False, export_cameras=False, export_lights=False)
piv = []
bpy.context.view_layer.update()
for name, e in sorted(PIVOTS.items()):
    t = e.matrix_world.translation; piv.append({"name": name, "x": round(t.x, 4), "y_gltf": round(t.z, 4), "z_gltf": round(-t.y, 4)})
json.dump({"tris": sum(tris.values()), "tris_mat": tris, "okno": {"x": OK_X, "h": [OK_H0, OK_H1], "iluminator": [PO_S, PO_H, PO_R]}, "pivoty": piv},
          open(os.path.join(OUT, "STATION_BOMBARDIER_raport.json"), "w"), indent=1, ensure_ascii=False)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "STATION_BOMBARDIER.blend"))
print("OK tris", sum(tris.values()), tris)
