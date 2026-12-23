# Nadruki (tabliczki z opisem) na panelach pilotów: tablica, pulpit, trymery, kwadrant sufitowy, ściany boczne.
#
# Model kokpitu (KOKPIT_1_0.glb, wcześniej PANEL_v1.2 i PANELE_BOCZNE_v1.1) zostaje bez zmian. Atlas w grze powstał na starych panelach
# (płyty i zaczepy są w tych samych miejscach); od 2026-12-23 liczony na KOKPIT_1_0. Skrypt tworzy osobny NADRUKI_PILOTOW.glb
# (jedna siatka + atlas napisów), który gra wczytuje razem z nimi. Styl jak nadruki_stanowisk.py.
#
# Trzy rodzaje wpisów:
#  P(x, h, s, szer, wys, teksty)   nakładka na pustą tabliczkę modelu (środek i wymiary z siatki MAT_INT_Tabliczka),
#  E(id, dx, dy, tekst, wys)       nowa tabliczka przy przełączniku: kotwica elementu z gry + przesunięcie w mm w płaszczyźnie panelu,
#  R(punkt, kierunek, gora, ...)   nowa tabliczka w miejscu, w które trafia promień (kwadrant, trymery, ściany).
# Głębokość liczona promieniami na siatkę modelu; tabliczka leży 0,5 mm nad najwyższym punktem pod nią, a skrypt wypisuje
# miejsca, gdzie podłoże nie jest płaskie (> 1,5 mm).
#
# Użycie (bpy 5.3): python3 -I nadruki_pilotow.py <katalog assets/kokpit> <wiz.json> <wyjście.glb>
# wiz.json: Godot --headless --path game -- --solo --wiz-json=plik
import bpy, json, math, os, re, sys
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from PIL import Image, ImageDraw, ImageFont

KAT, WIZ, WYJ = sys.argv[1:4]
FONT = "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"
TLO, LITERY, RAMKA = (30, 31, 28, 255), (244, 240, 222, 255), (120, 118, 104, 255)
PX_MM = 10                                             # rozdzielczość atlasu [px/mm]

GORA, DOL, SPOD, TAB = (0.766, 0.643), (0.7071, 0.7071), (0.6, 0.8), (0.14, 0.99)     # normalne płyt (h, s)
wpisy = []

def P(x, h, s, szer, wys, *teksty, dx=0, dy=0, n=None):
    """teksty: "NAPIS" albo (dx_mm, "NAPIS|DRUGA LINIA", wysokość liter mm[, dy_mm]); wiersz "<X" do lewej, ">X" do prawej"""
    wpisy.append(dict(typ="P", p=(x, h, s), n=n, szer=szer, wys=wys, dx=dx, dy=dy, t=list(teksty)))
def E(id, dx, dy, tekst, h, n):
    wpisy.append(dict(typ="E", id=id, dx=dx, dy=dy, n=n, t=[(0, tekst, h)]))
def R(punkt, kier, gora, teksty, szer=None, wys=None, dx=0, dy=0, wolna=False):
    wpisy.append(dict(typ="R", p=punkt, kier=kier, gora=gora, t=teksty, szer=szer, wys=wys, dx=dx, dy=dy, wolna=wolna))

# ---- pulpit, góra: zapłon, ATA, filtr pasma, lampki paliwa (AN 01-35ED-1 rys. 16 poz. 1, 2, 3, 23, 24)
P(-0.005, 3.006, 2.775, 127.6, 10, (0, "IGNITION", 5.2), (-46, "LEFT ENG", 3.6), (46, "RIGHT ENG", 3.6), n=GORA)
E("ATA_KANAL", 0, 25, "CHANNEL", 3.0, GORA)
E("ATA_GLOS", 0, -24, "VOLUME", 3.0, GORA)
E("ATA_KANAL", 37, -59, "ATA TRANSMITTER", 3.8, GORA)
E("FILTR", 0, -57, "BEAM FILTER|VOICE - BOTH - RANGE", 4.2, GORA)
P(-0.127, 2.914, 2.863, 134.9, 10, n=GORA)                                   # napis modelu pod lampkami — zakryty, nowy niżej
P(-0.127, 2.914, 2.863, None, None, (0, "FUEL LEVEL WARNING LIGHTS", 3.2), dy=-24.5, n=GORA)
E("TEST_PALIWA", 0, -11.8, "LAMP TEST", 2.8, GORA)                             # tabliczkę modelu zasłania skrzynka filtra
# ---- światła rozpoznawcze, wycieraczki, klucz (4, 5, 16)
P(-0.133, 2.884, 2.899, 122, 12, (24.3, "RECOGNITION LIGHTS", 4.0, 1.5), n=GORA)
for i, k in enumerate(("WHITE", "RED", "GREEN", "AMBER")): E(f"ROZP_{i+1}", 0, -13.5, k, 2.8, GORA)
P(-0.1808, 2.868, 2.919, 56.5, 6, (-8.4, "WIPER L", 2.9), (15.1, "WIPER R", 2.9), n=GORA)
P(-0.054, 2.880, 2.904, 31.5, 6, (3.6, "SIGNAL KEY", 2.7), n=GORA)
# ---- flary i wyłączniki automatyczne (22, 25)
E("FLARY_1", 0, 18, "FLARE 1", 2.7, GORA); E("FLARY_2", 0, 18, "FLARE 2", 2.7, GORA)   # pod klapkami nie widać z fotela
P(0.135, 2.884, 2.900, 122, 9, (0, "CIRCUIT BREAKERS", 4.0), n=GORA)
for i, k in enumerate(("WING|FLAPS", "FUEL|PUMP L", "FUEL|PUMP R", "ELEC|INSTR.")): E(f"BEZP25_{i+1}", 0, -15.5, k, 2.8, GORA)
# ---- autopilot, przelicznik torpedowy, radio, śmigła, klapy (6, 7, 8, 17, 19, 20, 21, 26, 27, 28)
P(0.001, 2.897, 2.883, 51.3, 10, (0, "AUTO PILOT LOCK", 3.6), n=GORA)
P(0.002, 2.863, 2.925, 53.5, 10, (0, "TORPEDO DIRECTOR", 3.6), n=GORA)
P(-0.182, 2.847, 2.944, 35.2, 9.2, (0, "PILOT RADIO", 3.6), n=GORA)
for s, x, x8, h8, s8, x17 in (("L", -0.118, -0.118, 2.832, 2.962, -0.057), ("P", 0.120, 0.123, 2.833, 2.961, 0.059)):
    b = "LEFT" if s == "L" else "RIGHT"
    P(x, 2.857, 2.932, 47.7, 10, (0, f"{b} PROP", 3.0, 2.2), (-13, "FIXED", 2.8, -2.4), (13, "AUTO", 2.8, -2.4), n=GORA)
    E(f"SMIG_TRYB_{s}", -23, 0, "DEC|RPM", 2.8, GORA); E(f"SMIG_TRYB_{s}", 25, 0, "INC|RPM", 2.8, GORA)
    P(x8, h8, s8, 33, 6.2, (0, "PUSH TO RESET", 2.6), n=GORA)
    P(x17, 2.848, 2.943, 28, 10, (0, f"{b}|FEATHER", 3.2), n=GORA)
P(0.197, 2.854, 2.936, 35.2, 10, (0, "WING FLAPS", 3.7), n=GORA)
E("KLAPY", -17, 0, "UP|OFF|DOWN", 2.8, GORA)
# ---- światła zewnętrzne, podświetlenie, autopilot, celownik, P.D.I. (9, 18, 29, 30, 34, 35)
SW = ("LAND LT|LEFT", "LAND LT|RIGHT", "SECTION|LIGHTS", "FORMATION|LIGHTS", "RUN LTS|WING", "RUN LTS|TAIL",
      "ANCHOR|LIGHT", "BOW|LIGHT", "TAXI|LIGHT", "BOMB|SIGHT", "P.D.I.")
XS = (-117.7, -94.1, -70.0, -46.4, -22.3, -0.4, 23.7, 47.3, 70.8, 95.5, 119.1)
P(-0.003, 2.767, 3.033, 257, 12, *[(x + 3, t, 3.3) for x, t in zip(XS, SW)], n=DOL)
E("CELOWNIK", -17.5, -27, "SIGNAL", 2.8, DOL); E("PDI", 18.5, -27, "MOORING", 2.8, DOL)      # światła 10 i 11: gra przesuwa ich dźwigienki 27 mm pod celownik i P.D.I. (Kokpit.RozsunSwiatla)
P(-0.165, 2.773, 3.026, 34.5, 10, (0, "LOWER PANEL|LIGHT", 3.0), n=DOL)
P(0.167, 2.773, 3.026, 34.5, 10, (0, "UPPER PANEL|LIGHT", 3.0), n=DOL)
E("AP", -21, -4, "AUTO|PILOT", 3.2, DOL)
# ---- lampy UV, gniazda, wyłączniki (10, 11, 12, 31)
P(-0.165, 2.721, 3.078, 48.4, 10, (0, "PILOT|FLUOR. LIGHT", 3.0), n=DOL)
P(0.169, 2.721, 3.078, 34.5, 10, (0, "CO-PILOT|FLUOR. LIGHT", 3.0), n=DOL)
P(-0.110, 2.715, 3.085, 54.3, 10, (0, "UTILITY RECEPTACLE", 3.6), n=DOL)
B12 = ("CABIN|LIGHTS", "INTER-|PHONE", "RADAR|ASG", "RADIO|XMTR", "WINDSHLD|HEAT", "AUTO|PILOT", "PITOT|HEAT")
P(-0.001, 2.712, 3.088, 164, 9.4, *[(x + 1, t, 2.9) for x, t in zip((-69.6, -46.2, -22.9, 0.5, 23.9, 47.3, 71.2), B12)], n=DOL)
# ---- uzbrojenie i interkom (13, 14, 15, 32, 33)
P(-0.175, 2.671, 3.127, 51.3, 10, (0, "TORPEDO FIRING KEY", 3.5), n=SPOD)
P(0.178, 2.671, 3.128, 51.3, 10, (0, "BOMB FIRING KEY", 3.5), n=SPOD)
E("TORP_1", 0, -29, "TORPEDO|LEFT", 2.8, SPOD); E("TORP_2", 0, -29, "TORPEDO|RIGHT", 2.8, SPOD)     # tabliczki modelu 14 i 33 zasłaniają gniazda
E("KAMERA", 0, -23, "TORPEDO|CAMERA", 3.2, SPOD)
P(-0.001, 2.666, 3.149, 234.7, 10, (0, "PILOTS' INTERPHONE", 4.0), n=SPOD)
E("ICS_1", 0, -25, "VOLUME", 3.2, SPOD); E("ICS_2", 0, -25, "VOLUME", 3.2, SPOD); E("ICS_PRZYCISK", 0, -12, "CALL", 3.2, SPOD)
# ---- tablica przyrządów (rys. 15 poz. 4–6, 13, 19, 20, 22, 24, 26, 27, 29)
E("DRZWI_BOMB", 0, 27, "BOMB BAY DOORS|DOORS - EMERGENCY", 3.6, TAB)
E("ZRZUT_AWAR", -8, 28, "BOMB JETTISON|PULL", 3.8, TAB)
E("RA_PROG", 0, -47, "RADIO ALT. LIMIT", 3.8, TAB)
E("RA_ZAKRES", 0, -47, "RANGE 400 - 4000 FT", 3.4, TAB)
E("BARO_L", 10, -20, "BARO SET", 3.2, TAB); E("BARO_P", -28, 0, "BARO|SET", 3.2, TAB)
E("ZEGAR", 4, -16, "CLOCK SET", 3.2, TAB)
E("KURS_AP", 0, -18, "COURSE SET", 3.0, TAB)
E("AP_KLATKA_K", 0, -26, "COURSE GYRO CAGE", 3.4, TAB); E("AP_KLATKA_H", 0, -26, "BANK & CLIMB CAGE", 3.4, TAB)
for i, k in enumerate(("AILERON", "ELEVATOR", "RUDDER")): E(f"AP_ZAWOR_{i+1}", 0, -23, k, 3.4, TAB)
E("AP_ZAWOR_2", 0, -36, "SERVO SPEED VALVES", 3.8, TAB)
# duże tabliczki modelu: treść z AN 01-35ED-1 (rozdz. II, pkt 4, 9, 17, 18 i autopilot); układ i podział na tabliczki przypuszczalne
P(-0.56, 3.186, 2.713, 78, 24, (0, "MAX. SPEED|<52000 LB|<56000 LB|<FLAPS DOWN", 4.0), (0, "|>210 KTS|>195 KTS|>108 KTS", 4.0), n=TAB)
P(-0.568, 2.932, 2.748, 110, 55, (0, "TAKE-OFF CHECK LIST", 4.6, 22.5), (0, "<1 C.G. NOT FORWARD OF 28% M.A.C.|<2 MOORING GEAR SECURED|<3 BOMBSIGHT DOORS, HATCHES CLOSED"
  "|<4 FLYING CONTROLS UNLOCKED|<5 PROPS AUTO 2800 RPM, FULL INC.|<6 CIRCUIT BREAKERS CHECKED|<7 FLAPS 30, TABS E 4-5 UP, R 2 RIGHT|<8 CREW AT STATIONS, BELTS FASTENED", 4.0, -4), n=TAB)
P(-0.452, 2.932, 2.748, 100, 55, (0, "LANDING CHECK LIST", 4.6, 22.5), (0, "<1 BOMBSIGHT DOORS LOCKED|<2 WATERTIGHT DOORS CLOSED|<3 WING FLAPS DOWN AS DESIRED"
  "|<4 PROPS AUTO 2250 RPM|<5 CREW AT STATIONS, BELTS ON|<6 TRAILING ANTENNA IN, LOCKED|<7 DRIFTMETER RETRACTED|<8 GUNS, HATCHES, BOMB DOORS", 4.0, -4), n=TAB)
P(-0.444, 3.04, 2.733, 94, 38, (0, "CAUTION", 5.0, 12.5), (0, "DO NOT TAKE OFF WITH|CENTER OF GRAVITY FORWARD|OF 28 PERCENT M.A.C.", 4.2, -4), n=TAB)
P(-0.346, 3.04, 2.733, 68, 61, (0, "WARNING", 5.0, 23), (0, "ACROBATIC MANEUVERS|PROHIBITED| |BANKS UP TO 60 DEG|TO 48000 LB. ABOVE|48000 LB GENTLE|TURNS ONLY", 4.0, -5), n=TAB)
P(0.129, 3.176, 2.714, 42, 45, (0, "AUTO PILOT", 4.0, 17.5), (0, "VACUUM|3.5 - 5 IN. HG|OIL 140 LB|SERVO VALVES|1 - 3 TURNS|ALIGN, ENGAGE", 3.4, -4), n=TAB)
P(0.272, 3.18, 2.714, 77, 20, (0, "RAISE FLAPS AT 105 KTS|CLIMB AT 120 KTS", 4.2), n=TAB)
P(0.395, 3.001, 2.739, 95, 23, (0, "DO NOT LOWER WING FLAPS|ABOVE 108 KNOTS I.A.S.", 4.6), n=TAB)
# ---- trymery (rys. 14)
W_DOL, DZIOB = (0, -1, 0), (0, 0, -1)
R((-0.165, 3.4, 3.582), W_DOL, DZIOB, [(0, "ELEVATOR|TAB", 5.0)]); R((0.155, 3.4, 3.582), W_DOL, DZIOB, [(0, "RUDDER|TAB", 5.0)])
R((-0.036, 3.4, 3.46), W_DOL, DZIOB, [(0, "AILERON|TAB", 3.4)], dy=-12, wolna=True)
# ---- kwadrant sufitowy (rys. 22)
W_GORE, RUFA = (0, 1, 0), (0, 0, 1)
for i, x in ((1, -0.036), (2, 0.036)):
    R((x, 3.8, 3.253), W_GORE, RUFA, [(0, f"ARA RECEIVER {i}", 4.6)], szer=70, wys=11)
UKOS, UG = (0, 0.447, -0.894), (0, 0.894, 0.447)
R((0, 4.091 - 0.179, 3.330 + 0.358), UKOS, UG, [(-60, "PROP L", 3.6), (-21, "THROTTLE L", 3.6), (21, "THROTTLE R", 3.6), (60, "PROP R", 3.6)], szer=152, wys=7)
R((-0.4, 3.99, 3.405), (1, 0, 0), (0, 1, 0), [(0, "FRICTION|RELEASE", 3.4)]); R((0.4, 3.99, 3.405), (-1, 0, 0), (0, 1, 0), [(0, "FRICTION|ADJUST", 3.4)])
# ---- ściany boczne (rys. 18, 19)
for z, st, tecz in ((-1, "STACJA_L", "DATA CASE"), (1, "STACJA_P", "MAP CASE")):
    k, g = (z, 0, 0), (0, 1, 0)
    wpisy.append(dict(typ="B", id=st, dx=0, dy=0, kier=k, gora=g, t=[(0, "INTERPHONE VOLUME", 3.2)], poz=(0, -0.035)))
    wpisy.append(dict(typ="B", id="REFL_L" if z < 0 else "REFL_P", dx=0, dy=0, kier=k, gora=g, t=[(0, "SPOTLIGHT", 4.5)], poz=(0, -0.041)))
    R((z * 0.8, 2.655, 3.49), k, g, [(0, tecz, 9.0)])                       # przód teczki, pod wiekiem
IFF = (0.8, -0.6, 0)
for i, t in enumerate(("I.F.F.|POWER", "I.F.F.|TRANSMIT", "DESTRUCT")):
    wpisy.append(dict(typ="B", id=f"IFF_{i+1}", dx=0, dy=0, kier=IFF, gora=(0.6, 0.8, 0), t=[(0, t, 3.2)], poz=(0, 0.023)))
wpisy.append(dict(typ="B", id="IFF_TRYB", dx=0, dy=0, kier=IFF, gora=(0.6, 0.8, 0), t=[(0, "MODE", 3.2)], poz=(0, 0.022)))

# ------------------------------------------------------------------ geometria
def M(p): return Vector((p[0], -p[2], p[1]))          # model (x, h, s) → Blender
def szer_t(t, h): return max(map(len, t.split("|"))) * 0.64 * h + 1.4 * h
def wys_t(t, h): return (1.9 + 1.15 * t.count("|")) * h

wiz = {e["id"]: e["p"] for e in json.load(open(WIZ))}
bpy.ops.wm.read_factory_settings(use_empty=True)
for f in ("KOKPIT_1_0.glb",): bpy.ops.import_scene.gltf(filepath=os.path.join(KAT, f))
bpy.context.view_layer.update()

def ruchomy(o):
    while o:
        if o.name.startswith("PIV_"): return True
        o = o.parent
    return False
v, tr = [], []
for o in bpy.data.objects:
    if o.type != "MESH" or ruchomy(o) or "Szklo" in o.name: continue
    o.data.calc_loop_triangles(); b = len(v)
    v += [o.matrix_world @ w.co for w in o.data.vertices]
    tr += [tuple(b + i for i in t.vertices) for t in o.data.loop_triangles]
stale = BVHTree.FromPolygons(v, tr)

# Czytelność (uwaga usera 2026-12-23): litery rosną do granic tabliczki, najwyżej o 35 %. Tabliczki modelu mają stały wymiar, więc liczy się
# wysokość i odstęp od sąsiedniego napisu; nowe tabliczki (E, B) rosną razem z literami, dopóki nie dotkną sąsiada albo dźwigienki.
def powieksz(w):
    tx = [t if len(t) > 3 else (*t, 0) for t in w["t"]]
    if not (w.get("szer") and w.get("wys")) or any("<" in t[1] or ">" in t[1] for t in tx): return
    def miesci(m):
        for i, (dx, s, h, dy) in enumerate(tx):
            a, b = szer_t(s, h * m) / 2, wys_t(s, h * m) / 2
            if abs(dx) + a > w["szer"] / 2 or abs(dy) + b > w["wys"] / 2 * 1.04: return False
            for dx2, s2, h2, dy2 in tx[i + 1:]:
                if abs(dx - dx2) < a + szer_t(s2, h2 * m) / 2 and abs(dy - dy2) < b + wys_t(s2, h2 * m) / 2: return False
        return True
    m = 1.0
    while m < 1.35 and miesci(m + 0.05): m += 0.05
    w["t"] = [(t[0], t[1], t[2] * m, t[3]) for t in tx]

for w in wpisy: powieksz(w)

tab, uwagi = [], []
for w in wpisy:
    nazwa = w["t"][0][1] if w["t"] else "(puste)"
    tx = [t if len(t) > 3 else (*t, 0) for t in w["t"]]
    szer = w.get("szer") or max(2 * abs(t[0]) + szer_t(t[1], t[2]) for t in tx)
    wys = w.get("wys") or max(wys_t(t[1], t[2]) for t in tx)
    if w["typ"] in "PE":
        A = M(w["p"] if w["typ"] == "P" else wiz[w["id"]])
        n = M((0, *w["n"])).normalized()
        gora = (Vector((0, 0, 1)) - n * n.z).normalized()
        if w["typ"] == "P":                              # normalna z tabliczki modelu
            r = stale.find_nearest(A)
            if r[1].dot(n) > 0.97: n = r[1].normalized(); gora = (Vector((0, 0, 1)) - n * n.z).normalized()
    else:
        k = M(w["kier"]).normalized()
        A = M(w["p"]) if w["typ"] == "R" else M(wiz[w["id"]]) + M(w["gora"]).normalized() * w["poz"][1]
        o0 = A if w["typ"] == "R" else A - k * 0.05
        r = stale.ray_cast(o0, k, 1.0)
        if r[0] is None: uwagi.append(f"BRAK TRAFIENIA {nazwa}"); continue
        A, n = r[0], r[1].normalized()
        if n.dot(k) > 0: n = -n
        gora = M(w["gora"]); gora = (gora - n * gora.dot(n)).normalized()
    prawo = gora.cross(n).normalized()
    C = A + prawo * w["dx"] / 1000 + gora * w["dy"] / 1000
    if not w.get("wolna"):
        gl = []
        for i in range(-3, 4):
            for j in (-1, 0, 1):
                q = C + prawo * i * szer / 6000 * 0.96 + gora * j * wys / 2000 * 0.96
                r = stale.ray_cast(q + n * 0.012, -n, 0.05)
                if r[0] is None: gl.append(None)
                else: gl.append(n.dot(r[0]) - n.dot(C))
        jest = [g for g in gl if g is not None]
        if not jest: uwagi.append(f"POZA PANELEM {nazwa}"); continue
        if w["typ"] == "P" and w["szer"]: gora_gl = n.dot(A) - n.dot(C)    # nakładka: na wysokości tabliczki modelu
        else:
            sr = sorted(jest)[len(jest) // 2]
            gora_gl = max(g for g in jest if g < sr + 0.010)              # promień w dźwignię albo ramę obok nie podnosi tabliczki
            if len(jest) < len(gl) or max(jest) - min(jest) > 0.0015:
                uwagi.append(f"nierówno {nazwa}: {1000*(max(jest)-min(jest)):.1f} mm, poza {len(gl)-len(jest)}/{len(gl)}")
        C = C + n * (gora_gl + (0.0008 if w["typ"] == "P" else 0.0005))
    tab.append(dict(C=C, n=n, gora=gora, prawo=prawo, szer=szer, wys=wys, tx=tx, nakl=w["typ"] == "P" and bool(w["szer"]), stala=bool(w.get("szer")), rzad=re.sub(r"_?(\d|L|P)$", "", w["id"]) + f"/{w['t'][0][2]}/{w['dy']}" if "id" in w else len(tab)))

# nowe tabliczki: wzrost, dopóki prostokąt nie zbliży się do innej tabliczki ani do punktu chwytania elementu (promień gałki ok. 7 mm)
kotwice = [M(p) for p in wiz.values()]
def koliduje(a, m):
    for b in tab:
        if b is a or a["n"].dot(b["n"]) < 0.95: continue
        d = b["C"] - a["C"]
        if abs(d.dot(a["n"])) < 0.02 and abs(d.dot(a["prawo"])) * 1000 < (a["szer"] * m + b["szer"]) / 2 + 0.6 and abs(d.dot(a["gora"])) * 1000 < (a["wys"] * m + b["wys"]) / 2 + 0.6: return True
    for k in kotwice:
        d = k - a["C"]
        if -0.01 < d.dot(a["n"]) < 0.04 and abs(d.dot(a["prawo"])) * 1000 < a["szer"] * m / 2 + 7 and abs(d.dot(a["gora"])) * 1000 < a["wys"] * m / 2 + 7: return True
    return False
def plasko(a, m):
    for i in range(-3, 4):
        for j in (-1, 1):
            q = a["C"] + a["prawo"] * i * a["szer"] * m / 6000 + a["gora"] * j * a["wys"] * m / 2000
            r = stale.ray_cast(q + a["n"] * 0.012, -a["n"], 0.05)
            if r[0] is None or not -0.0025 < a["n"].dot(r[0] - a["C"]) < 0.0003: return False
    return True
wzrost = {}                                            # tabliczki jednego rzędu (WHITE, RED…) rosną tak samo: tyle, ile może najciaśniejsza
for a in tab:
    if a["stala"]: continue
    m = 1.0
    while m < 1.35 and not koliduje(a, m + 0.05) and plasko(a, m + 0.05): m += 0.05
    wzrost[a["rzad"]] = min(m, wzrost.get(a["rzad"], m))
for a in tab:
    if a["stala"]: continue
    m = wzrost[a["rzad"]]
    a["szer"] *= m; a["wys"] *= m; a["tx"] = [(dx * m, s, h * m, dy * m) for dx, s, h, dy in a["tx"]]
    if m > 1: print(f"  większa {a['tx'][0][1]}: ×{m:.2f}")

# nachodzenie na siebie
for i, a in enumerate(tab):
    for b in tab[i + 1:]:
        d = b["C"] - a["C"]
        if a["n"].dot(b["n"]) > 0.95 and abs(d.dot(a["n"])) < 0.006 and abs(d.dot(a["prawo"])) * 1000 < (a["szer"] + b["szer"]) / 2 - 0.3 and abs(d.dot(a["gora"])) * 1000 < (a["wys"] + b["wys"]) / 2 - 0.3:
            uwagi.append(f"nachodzą: {a['tx'][0][1] if a['tx'] else '-'} / {b['tx'][0][1] if b['tx'] else '-'}")

# ------------------------------------------------------------------ atlas i siatka
W, x, y, rz = 4096, 0, 0, 0
for t in sorted(tab, key=lambda t: -t["wys"]):
    pw, ph = round(t["szer"] * PX_MM), round(t["wys"] * PX_MM)
    if x + pw > W: x, y, rz = 0, y + rz + 8, 0
    t["px"] = (x, y, pw, ph); x += pw + 8; rz = max(rz, ph)
H = 1 << math.ceil(math.log2(y + rz + 8))
img = Image.new("RGB", (W, H), TLO[:3]); dr = ImageDraw.Draw(img)
for t in tab:
    px, py, pw, ph = t["px"]
    for dx, s, h, dy in t["tx"]:
        linie = s.split("|"); hp = h * PX_MM
        fn = ImageFont.truetype(FONT, round(hp / 0.729))                 # wysokość wersalików DejaVu = 0,729 em
        cel = szer_t(s, h) * PX_MM - 0.6 * hp
        tw = max(dr.textlength(l, font=fn) for l in linie)
        lista = "<" in s or ">" in s                        # wiersze "<..." do lewej, ">..." do prawej krawędzi tabliczki
        if lista: linie = [l.lstrip("<") for l in linie]; cel = pw - 1.6 * hp; tw = max(tw, cel)
        obraz = Image.new("L", (int(tw) + 4, round(hp * 1.5 * len(linie)) + 8), 0); d2 = ImageDraw.Draw(obraz)
        for k, l in enumerate(linie):
            kot = "r" if l.startswith(">") else "l" if lista and "<" + l in s else "m"
            l = l.lstrip(">")
            d2.text(({"l": 2, "m": obraz.width / 2, "r": obraz.width - 2}[kot], hp * (0.75 + 1.5 * k)), l, font=fn, fill=255, anchor=kot + "m")
        if lista and cel < 0.6 * tw: uwagi.append(f"za ciasny napis: {linie[0]}")
        wy = wys_t(s, h) * PX_MM
        obraz = obraz.resize((round(min(cel, obraz.width)), obraz.height), Image.LANCZOS)
        if len(linie) > 1 and obraz.height > wy: obraz = obraz.resize((obraz.width, round(wy)), Image.LANCZOS)
        img.paste(LITERY[:3], (round(px + pw / 2 + dx * PX_MM - obraz.width / 2), round(py + ph / 2 - dy * PX_MM - obraz.height / 2)), obraz)
    if not t["nakl"]: dr.rectangle([px + 3, py + 3, px + pw - 4, py + ph - 4], outline=RAMKA[:3], width=3)
png = os.path.join("/tmp", os.path.splitext(os.path.basename(WYJ))[0] + "_atlas.png"); img.save(png)

for o in list(bpy.data.objects): bpy.data.objects.remove(o)
mat = bpy.data.materials.new("MAT_NADRUKI_PILOTOW"); mat.use_backface_culling = True
nt = mat.node_tree; bsdf = nt.nodes["Principled BSDF"]
tex = nt.nodes.new("ShaderNodeTexImage"); tex.image = bpy.data.images.load(png)
nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"]); bsdf.inputs["Roughness"].default_value = 0.8
vs, fs, uvs = [], [], []
for t in tab:
    px, py, pw, ph = t["px"]; b = len(vs)
    for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
        vs.append(t["C"] + t["prawo"] * sx * t["szer"] / 2000 + t["gora"] * sy * t["wys"] / 2000)
        uvs.append(((px + pw * (sx + 1) / 2) / W, 1 - (py + ph * (1 - sy) / 2) / H))
    fs.append((b, b + 1, b + 2, b + 3))
me = bpy.data.meshes.new("NADRUKI_PILOTOW"); me.from_pydata(vs, [], fs)
uv = me.uv_layers.new()
for i, l in enumerate(me.loops): uv.data[i].uv = uvs[l.vertex_index]
me.materials.append(mat)
o = bpy.data.objects.new("NADRUKI_PILOTOW", me); bpy.context.scene.collection.objects.link(o)
bpy.ops.export_scene.gltf(filepath=WYJ, export_format="GLB")
print(f"tabliczek {len(tab)} z {len(wpisy)}; atlas {W}x{H}")
for u in uwagi: print("  !", u)
