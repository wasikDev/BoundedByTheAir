#!/usr/bin/env python3
"""Generuje dane M1: profile (data/airfoils) i samolot testowy
(data/aircraft/testbox). Uruchom z katalogu repo: python3 tools/gen_m1_data.py

Samolot testowy to "prostopadłościan ze skrzydłami" w skali B-17
(rozpiętość, powierzchnia, masa), ale bez danych historycznych B-17 —
te przyjdą w M2. Wszystkie liczby to szacunki inżynierskie.
"""
import math, os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


def fmt(v):
    if v != v:
        return "nan"
    return ("%.5f" % v).rstrip("0").rstrip(".") if v != int(v) else "%d" % v


def arr(vals):
    return "PackedFloat32Array(" + ", ".join(fmt(v) for v in vals) + ")"


def airfoil(name, alpha0, slope_per_deg, stall_pos, stall_neg, reattach, cd0, cm0, source, sep_scale=1.0):
    att_a = [a / 2 for a in range(int(-2 * (stall_neg + 8)), int(2 * (stall_pos + 8)) + 1)]
    att_cl, att_cd, att_cm = [], [], []
    for a in att_a:
        ac = max(min(a, stall_pos), -stall_neg)  # powyżej przeciągnięcia gałąź trzyma CLmax
        att_cl.append(slope_per_deg * (ac - alpha0))
        att_cd.append(cd0 + 0.006 * (a / 10.0) ** 2)
        att_cm.append(cm0)
    sep_a = list(range(-180, 181, 5))
    sep_cl, sep_cd, sep_cm = [], [], []
    # Gałąź oderwana: tuż za przeciągnięciem CL spada i przez ~10° maleje
    # z kątem (ujemne nachylenie = autorotacja, czyli korkociąg), potem
    # rośnie do płaskiej płyty (~1.05 przy 45°). Za 50°: płaska płyta.
    plateau = [(0, 0.0), (5, 0.35), (10, 0.7), (15, 0.98), (20, 0.86), (25, 0.80), (30, 0.86),
               (35, 0.95), (40, 1.02), (45, 1.05), (50, 1.05)]
    def cl_sep(a):
        x = abs(a)
        if x <= 50:
            for (a0, c0), (a1, c1) in zip(plateau, plateau[1:]):
                if a0 <= x <= a1:
                    v = c0 + (c1 - c0) * (x - a0) / (a1 - a0)
                    break
            v = v * (1 if a >= 0 else -0.85) * sep_scale
            return v
        return 1.07 * math.sin(2 * math.radians(a)) * sep_scale * (1 if abs(a) <= 90 else 0.8)
    for a in sep_a:
        r = math.radians(a)
        sep_cl.append(cl_sep(a))
        sep_cd.append(0.02 + 1.2 * math.sin(r) ** 2)
        sep_cm.append(cm0 - 0.4 * math.sin(r))
    return f'''[gd_resource type="Resource" script_class="AirfoilData" load_steps=2 format=3]

[ext_resource type="Script" path="res://data/schema/airfoil_data.gd" id="1_af"]

[resource]
script = ExtResource("1_af")
id = &"{name}"
attached_alpha_deg = {arr(att_a)}
attached_cl = {arr(att_cl)}
attached_cd = {arr(att_cd)}
attached_cm = {arr(att_cm)}
separated_alpha_deg = {arr(sep_a)}
separated_cl = {arr(sep_cl)}
separated_cd = {arr(sep_cd)}
separated_cm = {arr(sep_cm)}
stall_alpha_deg = {fmt(stall_pos)}
negative_stall_alpha_deg = {fmt(stall_neg)}
reattach_alpha_deg = {fmt(reattach)}
separation_lag_chords = 4.0
source = "{source}"
'''


def v3(v):
    return "Vector3(" + ", ".join(fmt(x) for x in v) + ")"


# Kadłub użytkownika ze stanowiskami (paczka R75) po tools/import_fuselage.py,
# już w układzie samolotu (nodes/aircraft/fuselage_model.gd). Grafika
# wnętrza jest z modelu; tu kolizje (ukryte), uchwyty, stanowiska i wejścia.
# Wymiary zmierzone na modelu (2026-11-25): podłogi, grodzie z drzwiami,
# sufit (poszycie od środka) i burty w pasie, w którym chodzi postać.
FUSELAGE_MODEL = "res://assets/models/b17g/fuselage/b17f_fuselage.glb"
RADIO_MODEL = "res://assets/models/b17g/radio/b17g_radio_room.glb"
BOMBBAY_MODEL = "res://assets/models/b17g/bombbay/b17f_bomb_bay.glb"

# Przekrój poszycia (z, środek y, półszerokość, półwysokość) zmierzony na
# R75 (R87: góra poszycia do z 8 wyżej o zmierzony przyrost); superelipsa n=2.4 (InteriorData.shell_section, dla kodu, który pyta
# o przekrój; grafika poszycia jest z modelu).
SHELL = [(-7.05, -0.25, 0.38, 0.73), (-6.5, -0.24, 0.64, 0.98), (-6.0, -0.175, 0.86, 1.075),
         (-5.0, -0.027, 1.0, 1.143), (-4.0, -0.019, 1.1, 1.251), (-3.0, 0.194, 1.18, 1.494),
         (-1.0, 0.208, 1.25, 1.508), (2.0, 0.14, 1.24, 1.35), (4.0, 0.095, 1.15, 1.225),
         (6.0, 0.026, 1.08, 1.056), (8.0, 0.079, 0.97, 0.898), (10.0, 0.1, 0.82, 0.73),
         (12.0, 0.1, 0.66, 0.55), (13.0, 0.07, 0.6, 0.54), (13.45, 0.08, 0.6, 0.55),
         # R83: komora strzelca ogonowego wyższa (dach blaszany y ~1.4 od z 13.5)
         # i pomost niżej (y -0.233); spód poszycia ok. -0.5.
         (13.55, 0.45, 0.58, 0.94), (14.0, 0.45, 0.58, 0.94), (15.4, 0.3, 0.42, 0.8)]
SHELL_N = 2.4

# Sufit i burty: z, góra poszycia (od środka, |x| < 0.25), półszerokość
# poszycia 0.3, 0.9 i 1.2 m nad podłogą. Nad pokładem pilotów za fotelami
# jest otwór wieżyczki górnej: tam sufit to pierścień wieżyczki (R87: 1.62).
# R87: kadłub według schematów wyższy (do 0.36 m nad kokpitem i komorą),
# przyrosty zmierzone tą samą metodą na R83 i R87 i dodane do tabeli.
R75_PROFILE = [
    (-3.5, 1.60, 1.17, 1.15, 0.99), (-3.0, 1.71, 1.18, 1.15, 1.23), (-2.5, 1.76, 1.20, 1.17, 1.12),
    (-2.25, 1.62, 1.22, 1.18, 1.11), (-1.25, 1.62, 1.22, 1.25, 1.17), (-1.0, 1.71, 1.22, 1.25, 1.18),
    (0.0, 1.65, 1.23, 1.26, 1.19), (1.0, 1.57, 1.22, 1.26, 1.19), (2.0, 1.49, 1.21, 1.24, 1.19),
    (3.0, 1.41, 1.17, 1.21, 1.18), (3.5, 1.38, 1.14, 1.18, 1.14), (4.0, 1.32, 1.12, 1.14, 1.07),
    (5.0, 1.19, 1.08, 1.07, 0.97), (5.5, 1.15, 1.07, 1.04, 0.91),
    # R83: dach nad stanowiskami burtowymi podniesiony (ok. 1.83 m nad podłogą).
    (5.75, 1.17, 1.06, 1.05, 0.93), (6.0, 1.27, 1.06, 1.05, 0.97), (6.25, 1.37, 1.05, 1.04, 0.99),
    (6.5, 1.38, 1.04, 1.03, 0.99), (7.0, 1.35, 0.99, 0.99, 0.94), (7.5, 1.33, 0.95, 0.96, 0.91),
    (8.0, 1.32, 0.91, 0.94, 0.89), (8.5, 1.26, 0.86, 0.92, 0.86), (8.75, 1.15, 0.82, 0.90, 0.82),
    (9.0, 0.99, 0.79, 0.87, 0.73)]


def profile(z):
    if z > R75_PROFILE[-1][0]:
        # Ogon (za tabelą pomiarów R75): z przekroju poszycia, szerokość
        # tuż nad podłogą (tam jest postać na czworakach).
        fy = tail_floor_y(min(z, TAIL_DECK_Z))
        w = shell_half_width_at(z, fy + 0.15)
        # R83: pomost ogona niżej, a superelipsa przekroju przy dnie jest
        # węższa niż poszycie (wychodziło przejście 0.3 m): z siatki poszycia,
        # nie szerzej niż pomost podłogi (0.4) z zapasem.
        w = max(w, min(skin_half_width(z, fy + 0.15) - 0.08, 0.44))
        return (shell_top(z), w, w, w)
    if z <= R75_PROFILE[0][0]:
        return R75_PROFILE[0][1:]
    for a, b in zip(R75_PROFILE, R75_PROFILE[1:]):
        if z <= b[0]:
            t = (z - a[0]) / (b[0] - a[0])
            return tuple(a[i] + (b[i] - a[i]) * t for i in (1, 2, 3, 4))
    return R75_PROFILE[-1][1:]


# Podłogi (wierzch y): pokład pilotów, podest za nim (przed grodzią komory
# bombowej), kładka komory bombowej, pomieszczenie radia, część burtowa.
# R87: pokład pilotów 0.12 m wyżej, podest, kładka i radio ok. 0.045 m.
DECK_Y, LANDING_Y, CATWALK_Y, RADIO_Y, WAIST_Y = -0.25, -0.555, -0.575, -0.58, -0.5
# Stołek mechanika (środek kapsuły siedzącego): tools/eng_panel_layout.py.
from eng_panel_layout import SEAT as ENGINEER_SEAT
# Grodzie: z (środek), grubość, półszerokość drzwi, dół i góra drzwi.
BULK_S4 = (-1.13, 0.16, 0.38, -0.555, 1.4)      # kokpit / komora bombowa (R40)
BULK_S5 = (2.28, 0.12, 0.35, -0.64, 1.3)       # komora bombowa / radio (R81: 0.5 m dalej)
BULK_RADIO = (3.93, 0.06, 0.37, -0.61, 1.12)   # radio / część burtowa (R75_Scianka, otwarta u góry)
# Komora bombowa R81: lico grodzi S5 od strony komory (BombBay.R75_Z_REAR);
# za drzwiami radia rampa na pomost części burtowej (0.12 m wyżej).
BAY_Z_REAR = round(BULK_S5[0] - 0.5 * BULK_S5[1], 3)
WAIST_FLOOR_Z = 4.29
# Rekwizyty karabinów R75: czop (pod komorą zamka) i kierunek luf.
WAIST_GUN_R = ((1.0, 0.133, 7.6), (0.993, 0.0, -0.122))
WAIST_GUN_L = ((-1.0, 0.133, 7.25), (-0.993, 0.0, -0.122))
# Ogon (komora z blachy z paczki B17F_R80_Ogon): lufy przez płócienny
# fartuch w miejscu atrap (oś luf y 0.023, fartuch z 15.76-15.91), czop
# 0.085 m pod osią i 0.14 m przed atrapami jak w R75. Strzelec patrzy nad
# płytą pancerną (z 14.70-14.76, góra y 0.454) przez tylne okienko w blasze
# (y 0.40-0.57, z 15.57).
TAIL_GUNS = ((0.0, -0.062, 15.64), (0.0, 0.0, 1.0))
# R83: wyższa komora i niższy pomost (y -0.233), tylne okienko y 0.51-0.87:
# oko klęczącego strzelca w dolnej części okienka.
TAIL_EYE = (0.0, 0.65, 14.77)
# Nos: gniazdo kulowe w przedniej szybie (Nose_bubble), policzek: gniazdo
# w lewym oknie nosa (Nose_port_mid). Czop = środek kuli na osi lufy, tam
# gdzie oś lufy przechodzi przez pleksi (promień z dawnego czopu pod komorą
# zamka, zmierzone na modelu R75); komora zamka zostaje w tym samym miejscu
# (o SOCKET_* za kulą). .30 radia: czop we włazie dachu (RADIO_HATCH).
NOSE_GUN = ((0.0, 0.09, -7.038), (0.0, -0.08, -1.0))
NOSE_SOCKET = 0.533
CHEEK_GUN = ((-0.867, 0.063, -5.743), (-0.96, 0.0, -0.28))
CHEEK_SOCKET = 0.153
# Ogon: kołyska na poprzeczce między burtami pod czopem (półszerokość
# kadłuba R80 pod czopem, y -0.15, z 15.64: ~0.56 m).
TAIL_CROSSBAR = 0.55
RADIO_HATCH = (0.3, 2.47, 3.23)  # półszerokość, z przód, z tył
RADIO_GUN = ((0.0, 1.4, 2.95), (0.0, 0.45, 1.0))  # R87: dach radia 0.3 m wyżej
# Środek kuli wieżyczki dolnej (R71_Dolna) i kopuły górnej (R71_Gorna).
BALL_CENTER = (0.0, -1.19, 4.58)
TAIL_DECK_Z = 14.475  # tu rampa podłogi dochodzi do pomostu
TAIL_DECK_Y = -0.233  # płyty podestu R83 (y -0.233, z 13.61-14.53; R80: -0.078)
WAIST_REAR = 8.8  # dalej do ogona tylko na czworakach (podłoga się wznosi)
TAIL_END = 15.2
# Tunel do nosa pod pokładem pilotów (R42_Passage_Floor) i otwór w pokładzie
# między fotelami pilotów (półszerokość, z przód, z tył), jak w B-17F.
TUNNEL_Y = -1.05
TUNNEL_HOLE = (0.28, -2.58, -2.0)


def shell_section(z):
    if z <= SHELL[0][0]:
        return SHELL[0][1:]
    for a, b in zip(SHELL, SHELL[1:]):
        if z <= b[0]:
            t = (z - a[0]) / (b[0] - a[0])
            return tuple(a[i] + (b[i] - a[i]) * t for i in (1, 2, 3))
    return SHELL[-1][1:]


def shell_top(z):
    cy, hw, hh = shell_section(z)
    return cy + hh


def shell_half_width_at(z, y):
    # Superelipsa przekroju: |x| na wysokości y.
    cy, hw, hh = shell_section(z)
    t = min(abs(y - cy) / hh, 0.999)
    return hw * (1.0 - t ** SHELL_N) ** (1.0 / SHELL_N)


_SKIN = None


def skin_half_width(z, y):
    """|x| poszycia R75 na wysokości y (promień od osi do siatki "Skin");
    bez trimesh albo w oknie/otworze: z przekroju SHELL minus zapas."""
    global _SKIN
    if _SKIN is None:
        try:
            import trimesh
            sc = trimesh.load(os.path.join(ROOT, FUSELAGE_MODEL.replace("res://", "")))
            tr, g = sc.graph["Skin"]
            m = sc.geometry[g].copy()
            m.apply_transform(tr)
            _SKIN = trimesh.ray.ray_triangle.RayMeshIntersector(m)
        except Exception:
            _SKIN = False
    if _SKIN:
        best = None
        for side in (-1.0, 1.0):
            loc, _, _ = _SKIN.intersects_location([[0.0, y, z]], [[side, 0.0, 0.0]])
            if len(loc):
                w = min(abs(q[0]) for q in loc)
                best = w if best is None else min(best, w)
        if best is not None:
            return best
    return shell_half_width_at(z, y) - 0.1


# Siatka szerokości poszycia (InteriorData.skin_half_width): kamera i testy
# sprawdzają, czy oko jest w kadłubie. W oknach/otworach: najbliższy pomiar
# wzdłuż z (do 0.75 m), dalej -1 (brak danych).
SKIN_Z0, SKIN_DZ, SKIN_NZ = -6.0, 0.25, 86
SKIN_Y0, SKIN_DY, SKIN_NY = -1.3, 0.1, 29


def skin_grid():
    raw = [[None] * SKIN_NY for _ in range(SKIN_NZ)]
    for i in range(SKIN_NZ):
        for j in range(SKIN_NY):
            raw[i][j] = _skin_ray(SKIN_Z0 + i * SKIN_DZ, SKIN_Y0 + j * SKIN_DY)
    out = []
    for i in range(SKIN_NZ):
        for j in range(SKIN_NY):
            v = raw[i][j]
            if v is None:
                for d in (1, 2, 3):
                    c = [raw[k][j] for k in (i - d, i + d) if 0 <= k < SKIN_NZ and raw[k][j] is not None]
                    if c:
                        v = min(c)
                        break
            out.append(round(v, 3) if v is not None else -1.0)
    return out


def _skin_ray(z, y):
    skin_half_width(z, y)  # ładuje siatkę
    if not _SKIN:
        return None
    best = None
    for side in (-1.0, 1.0):
        loc, _, _ = _SKIN.intersects_location([[0.0, y, z]], [[side, 0.0, 0.0]])
        if len(loc):
            w = min(abs(q[0]) for q in loc)
            best = w if best is None else min(best, w)
    return best


def tail_floor_y(z):
    return WAIST_Y - 0.05 + (TAIL_DECK_Y - WAIST_Y + 0.05) * (z - WAIST_REAR) / (TAIL_DECK_Z - WAIST_REAR)


def floor_at(z):
    if z < -1.99:
        return DECK_Y
    if z < BULK_S5[0]:
        return LANDING_Y if z < -1.05 else CATWALK_Y
    if z < BULK_RADIO[0]:
        return RADIO_Y
    return WAIST_Y if z < WAIST_REAR else tail_floor_y(min(z, TAIL_DECK_Z))


def interior_tres():
    import math
    H, HID = 2, 5
    boxes = []

    def box(n, c, sz, k=HID, rot=None):
        boxes.append((n, c, sz, k, rot))

    def span(n, x0, x1, y0, y1, z0, z1, k=HID):
        box(n, (0.5 * (x0 + x1), 0.5 * (y0 + y1), 0.5 * (z0 + z1)), (x1 - x0, y1 - y0, z1 - z0), k)

    def ramp(n, hx, z0, y0, z1, y1):
        # Wierzch od (z0, y0) do (z1, y1); obrót wokół X podnosi przód (-Z).
        a = math.atan2(y0 - y1, z1 - z0)
        length = math.hypot(z1 - z0, y1 - y0)
        mid = (0.5 * (y0 + y1), 0.5 * (z0 + z1))
        c = (0.0, mid[0] - 0.05 * math.cos(a), mid[1] - 0.05 * math.sin(a))
        box(n, tuple(round(v, 4) for v in c), (2 * hx, 0.1, round(length, 4)), HID, (round(math.degrees(a), 3), 0, 0))

    # --- Podłogi i rampy -------------------------------------------------
    span("nose_floor", -0.9, 0.9, -0.86, -0.76, -6.0, -4.0)
    # Pokład pilotów (cienka płyta: pod nią tunel do nosa) z otworem między
    # fotelami (TUNNEL_HOLE), przez który schodzi się do tunelu.
    hx, hz0, hz1 = TUNNEL_HOLE
    span("flight_deck", -1.15, 1.15, DECK_Y - 0.02, DECK_Y, -3.45, hz0)
    span("flight_deck_L", -1.15, -hx, DECK_Y - 0.02, DECK_Y, hz0, -1.99)
    span("flight_deck_R", hx, 1.15, DECK_Y - 0.02, DECK_Y, hz0, -1.99)
    # Z pokładu pilotów na podest: stopień 0.11 + 0.12 m w modelu, tu rampa.
    # Rampa na całą szerokość (wcześniej |x| < 0.6: obok niej, przy panelu
    # mechanika, była dziura w podłodze aż pod kadłub).
    ramp("flight_deck_ramp", 1.15, -1.99, DECK_Y, -1.49, LANDING_Y)
    span("rear_landing", -1.2, 1.2, -1.3, LANDING_Y, -1.49, -1.05)
    # Tunel pod pokładem (R42: podłoga y -1.05, ok. 0.66 m do spodu pokładu,
    # na czworakach), stopień i rampa do nosa przez drzwi grodzi S3.
    span("tunnel_floor", -0.38, 0.38, TUNNEL_Y - 0.1, TUNNEL_Y, -3.67, -1.99)
    # Pełne bloki pod pokładem pilotów na zewnątrz ścian tunelu i pod tablicą
    # (przed pokładem): przez pustkę obok tunelu wypadało się z kadłuba.
    for side, sx in (("L", -1.0), ("R", 1.0)):
        span("under_deck_" + side, min(sx * 0.5, sx * 1.2), max(sx * 0.5, sx * 1.2), -1.4, DECK_Y - 0.02, -4.0, -1.99)
    ramp("tunnel_nose_ramp", 0.32, -4.02, -0.76, -3.52, TUNNEL_Y)
    for side, sx in (("L", -1), ("R", 1)):
        span("tunnel_wall_" + side, min(sx * 0.38, sx * 0.5), max(sx * 0.38, sx * 0.5), TUNNEL_Y - 0.1, DECK_Y - 0.02, -3.67, -1.99)
    span("tunnel_aft_wall", -0.6, 0.6, TUNNEL_Y - 0.1, DECK_Y - 0.13, -1.99, -1.9)
    span("catwalk", -0.16, 0.16, CATWALK_Y - 0.1, CATWALK_Y, -1.13, 2.3)
    span("bombbay_pit_floor", -1.2, 1.2, -1.45, -1.35, -1.05, BAY_Z_REAR)
    span("radio_floor", -1.2, 1.2, RADIO_Y - 0.1, RADIO_Y, BAY_Z_REAR, BULK_RADIO[0])
    # Podłoga części burtowej 0.12 m wyżej niż radia: rampa w drzwiach.
    ramp("radio_waist_ramp", 1.1, BULK_RADIO[0], RADIO_Y, WAIST_FLOOR_Z, WAIST_Y)
    span("waist_floor", -1.1, 1.1, WAIST_Y - 0.1, WAIST_Y, WAIST_FLOOR_Z, WAIST_REAR)
    # Do ogona: podłoga R71_Tyl_podloga wznosi się do stanowiska (czworaki).
    # Koniec podłogi na wysokości pomostu stanowiska ogonowego (paczka
    # B17F_R80_Ogon: płyty podestu y -0.078, z 13.61-14.53).
    ramp("tail_floor", 0.4, WAIST_REAR, WAIST_Y - 0.05, TAIL_DECK_Z, TAIL_DECK_Y)
    span("tail_floor_end", -0.4, 0.4, TAIL_DECK_Y - 0.1, TAIL_DECK_Y, TAIL_DECK_Z, TAIL_END)

    # --- Sufit i burty (pas, w którym chodzi postać), co 0.5 m ----------
    z = -3.5
    while z < TAIL_END - 1e-6:
        z1 = min(z + 0.5, TAIL_END)
        pa, pb = profile(z), profile(z1)
        top = min(pa[0], pb[0]) - 0.04
        wall = min(min(p[1], p[2], p[3] + 0.1) for p in (pa, pb)) - 0.02
        fy = min(floor_at(z), floor_at(z1 - 0.01))
        tag = ("%+.1f" % z).replace(".", "_")
        span("ceiling" + tag, -1.3, 1.3, top, top + 0.1, z, z1)
        for side, sx in (("L", -1), ("R", 1)):
            x0 = sx * wall
            span("wall_%s%s" % (side, tag), min(x0, x0 + sx * 0.1), max(x0, x0 + sx * 0.1), fy - 0.8, top + 0.1, z, z1)
        # Burty nad głową idą do środka (przekrój się zwęża): stopnie ścian co
        # 0.15 m, każdy na szerokości poszycia tuż nad swoim dołem. Kapsuła
        # stojąca przy burcie opiera się o nie głową, a postać schyla się, gdy
        # podchodzi bliżej (kamera zostaje w kadłubie, nie wychodzi przez dach).
        yb = fy + 0.8
        k = 0
        while yb < top - 0.05:
            ys = min(yb + 0.12, top - 0.02)
            face = min(skin_half_width(zz, ys) for zz in (z + 0.02, 0.5 * (z + z1), z1 - 0.02)) - 0.01
            if 0.25 <= face < wall - 0.03:
                for side, sx in (("L", -1), ("R", 1)):
                    span("wall_%s%s_t%d" % (side, tag, k), min(sx * face, sx * (wall + 0.1)),
                         max(sx * face, sx * (wall + 0.1)), round(yb, 3), top + 0.1, z, z1)
            yb += 0.15
            k += 1
        z = z1
    # Nos: sufit i burty z przekroju poszycia, czoło przy oszkleniu.
    z = -6.0
    while z < -3.93 - 1e-6:
        z1 = min(z + 0.5, -3.93)
        top = min(shell_top(z), shell_top(z1)) - 0.04
        wall = min(shell_half_width_at(z, -0.6), shell_half_width_at(z1, -0.6)) - 0.02
        tag = ("%+.1f" % z).replace(".", "_")
        span("nose_ceiling" + tag, -1.1, 1.1, top, top + 0.1, z, z1)
        for side, sx in (("L", -1), ("R", 1)):
            span("nose_wall_%s%s" % (side, tag), min(sx * wall, sx * (wall + 0.1)), max(sx * wall, sx * (wall + 0.1)), -0.9, top + 0.1, z, z1)
        z = z1
    span("nose_front_wall", -1.0, 1.0, -0.9, 1.0, -6.12, -6.02)
    # Stół nawigatora (R75 Biurko) i skrzynka sprzętu na prawej burcie.
    span("navigator_table", -1.07, -0.34, -0.78, 0.07, -4.61, -3.93)
    span("nose_equipment_case", 0.32, 0.74, -0.78, -0.07, -4.99, -4.1)

    # --- Grodzie z drzwiami ---------------------------------------------
    def bulkhead(n, zc, t, door, y0, y1, top=True, sill=True):
        for side, sx in (("L", -1), ("R", 1)):
            span("%s_%s" % (n, side), min(sx * door, sx * 1.3), max(sx * door, sx * 1.3), -1.45, 1.45 if top else y1, zc - t / 2, zc + t / 2)
        if top:
            span(n + "_top", -door, door, y1, 1.45, zc - t / 2, zc + t / 2)
        if sill:
            span(n + "_sill", -door, door, -1.45, y0 - 0.02, zc - t / 2, zc + t / 2)
    span("cockpit_front_wall", -1.2, 1.2, DECK_Y + 0.05, 1.8, -3.55, -3.45)
    bulkhead("bulkhead_s4", *BULK_S4)
    bulkhead("bulkhead_s5", *BULK_S5)
    bulkhead("bulkhead_radio", *BULK_RADIO, top=False, sill=False)
    # Gródź S3 (nos / tunel, R31_Bulkhead_S3) z niskimi drzwiami (R45_Portal).
    bulkhead("bulkhead_s3", -3.895, 0.09, 0.34, TUNNEL_Y, -0.01)

    # --- Komora bombowa: stojaki z bombami po bokach kładki, słupki przy
    # kładce, liny (uchwyty) na dwóch wysokościach, jak w modelu.
    for side, sx in (("L", -1), ("R", 1)):
        span("bomb_rack_" + side, min(sx * 0.42, sx * 1.2), max(sx * 0.42, sx * 1.2), -1.35, 0.7, -1.05, BAY_Z_REAR)
        for i, zp in enumerate((-0.974, 0.042, 1.058, 2.074)):
            box("bombbay_stanchion_%s%d" % (side, i), (sx * 0.26, 0.088, zp), (0.04, 1.355, 0.05))
        for lvl, y in (("low", 0.045), ("high", 0.643)):
            box("bombbay_rope_%s_%s" % (side, lvl), (sx * 0.26, y, 0.55), (0.03, 0.03, 3.05), H)

    # --- Radio: fotele, stojaki radiostacji, pulpit -----------------------
    span("radio_chair_R", 0.34, 1.02, RADIO_Y, 0.55, 2.3, 2.9)
    span("radio_chair_L", -1.02, -0.26, RADIO_Y, 0.57, 2.31, 3.04)
    span("radio_rack_R", 0.33, 0.95, RADIO_Y, 0.94, 3.28, 3.86)
    span("radio_rack_L", -0.92, -0.36, RADIO_Y, 0.95, 3.03, 3.83)

    # --- Część burtowa: obudowa i kolumna wieżyczki kulowej (obchodzi się
    # je bokiem; skrzynie amunicji na burtach bez kolizji, bo przejście
    # między nimi a obudową byłoby węższe niż postać), podłużnice jako uchwyty.
    # Od R81 drzwi radia (lico grodzi z 3.96) są 0.2 m przed ramą nośną kuli
    # Sperry (pierścień r 0.41 wokół z 4.58): obudowa węższa i krótsza niż
    # rama, inaczej postać (r 0.22) nie przeszłaby z radia na burty. Kompromis:
    # przy przeciskaniu się obok kuli postać wchodzi kilka cm w ramę.
    span("ball_turret_housing", -0.3, 0.3, WAIST_Y, 0.0, 4.42, 4.87)
    span("ball_turret_column", -0.12, 0.12, WAIST_Y, 1.22, 4.46, 4.7)
    for side, sx in (("L", -1), ("R", 1)):
        box("waist_stringer_" + side, (sx * 0.95, 0.07, 6.3), (0.04, 0.04, 4.8), H)

    NAN = float("nan")
    # Postać siedząca: środek kapsuły = oko - CrewMember.EYE_HEIGHT (0.72).
    # Piloci w fotelach modelu kokpitu (CockpitModel), radiooperator na lewym
    # fotelu przodem do pulpitu i nadajnika (do tyłu), bombardier i nawigator
    # w nosie, strzelec ogonowy na siodełku przodem do karabinów.
    # R87: kokpit (CockpitModel) 0.11 m wyżej, fotel radia 0.16 m, fotele
    # w nosie 0.06 m (siedziska wyżej nad podłogą).
    st = [(-0.53, 0.295, -2.435), (0.53, 0.295, -2.435), (-0.58, 0.09, 2.67),
          (0.0, -0.27, -5.42), (-0.4, -0.24, -4.65), (0.0, -0.12, 14.3)]
    st_names = ["pilot", "copilot", "radio", "bombardier", "navigator", "tail"]
    st_titles = ["fotel pilota", "fotel drugiego pilota", "radiooperator",
                 "bombardier", "nawigator", "strzelec ogonowy"]
    st_yaw = [0, 0, 180, 0, 140, 180]
    # Strzelcy burtowi (B-17F: okna naprzeciw siebie, plecami do siebie) przy
    # karabinach R75 (rekwizyty R73_Rekwizyt_L/P), schyleni pod niskim sufitem.
    st += [(0.2, round(WAIST_Y + 0.83, 3), WAIST_GUN_R[0][2]), (-0.2, round(WAIST_Y + 0.83, 3), WAIST_GUN_L[0][2])]
    st_names += ["waist_right", "waist_left"]
    st_titles += ["prawy strzelec burtowy", "lewy strzelec burtowy"]
    st_yaw += [-90, 90]
    # Wieżyczki z napędem (PoweredTurret na częściach R75): górna za fotelami
    # pilotów (strzelec stoi na podeście, głowa w kopule), kulowa pod podłogą
    # części burtowej (wchodzi się z góry, przy obudowie). Karabin nosowy
    # i policzkowy (lewy) w nosie, .30 radiooperatora we włazie w dachu radia.
    st += [(0.0, 0.91, -1.62), (0.0, -1.9, BALL_CENTER[2]), (0.0, round(-0.78 + 0.82, 3), -5.95),
           (-0.3, round(-0.78 + 0.82, 3), -5.55), (0.0, round(RADIO_Y + 0.875 + 0.3, 3), 2.6)]
    st_names += ["top_turret", "ball_turret", "nose_gun", "cheek_gun", "radio_gun"]
    st_titles += ["wieżyczka górna", "wieżyczka kulowa (wejście z góry)", "karabin nosowy",
                  "karabin policzkowy", "karabin .30 we włazie radia"]
    st_yaw += [0, 0, 0, 60, 180]
    # Mechanik na stołku przy panelu (tools/eng_panel_layout.py, prawa burta
    # za fotelem drugiego pilota), przodem do burty; stołek przy szafce, nie
    # w przejściu do wieżyczki górnej (x 0.5, przejście |x| < 0.3).
    st += [ENGINEER_SEAT]
    st_names += ["engineer"]
    st_titles += ["mechanik"]
    st_yaw += [-90]
    # Wejścia: wszędzie dochodzi się samemu (tunel do nosa, czworaki do ogona);
    # osobny punkt mają tylko stanowiska, z których się wstaje gdzie indziej:
    # radiooperator (przejście), wieżyczka górna (podest) i kulowa (nad nią).
    stand = 0.875 - 0.25  # środek kapsuły nad podłogą minus podniesienie przy wstawaniu
    access = [(NAN, 0, 0), (NAN, 0, 0), (0.0, round(RADIO_Y + stand, 3), 2.67),
              (NAN, 0, 0), (NAN, 0, 0), (NAN, 0, 0), (NAN, 0, 0), (NAN, 0, 0),
              (0.0, round(LANDING_Y + stand, 3), -1.3), (0.0, round(WAIST_Y + stand, 3), 5.15),
              (NAN, 0, 0), (NAN, 0, 0), (NAN, 0, 0), (NAN, 0, 0)]
    # Karabiny (FlexibleGun) w miejscu rekwizytów R75 (czop i kierunek
    # zmierzone na b17f_fuselage.glb; rekwizyty chowa AircraftNode):
    # nazwa, czop, kierunek spoczynkowy, (yaw-, yaw+, pitch-, pitch+),
    # stanowisko, odstęp luf, słupek, wylot skrzynki amunicji, długość [m].
    # Nos (R69 Prop) i policzek (R70) na gnieździe w oszkleniu; .30 radia
    # na wsporniku we włazie dachu (R75 nie ma włazu: dorabia go AircraftNode).
    guns = [("WaistGunR",) + WAIST_GUN_R + ((-60, 60, -45, 55), "waist_right", 0.0, 0.0, (NAN, 0, 0), 1.45),
            ("WaistGunL",) + WAIST_GUN_L + ((-60, 60, -45, 55), "waist_left", 0.0, 0.0, (NAN, 0, 0), 1.45),
            ("TailGuns", TAIL_GUNS[0], TAIL_GUNS[1], (-30, 30, -25, 30), "tail", 0.236, 0.0, (NAN, 0, 0), 1.45, (2, TAIL_CROSSBAR)),
            ("NoseGun",) + NOSE_GUN + ((-25, 25, -30, 20), "nose_gun", 0.0, 0.0, (NAN, 0, 0), 1.45, (1, NOSE_SOCKET)),
            ("CheekGun",) + CHEEK_GUN + ((-35, 35, -30, 30), "cheek_gun", 0.0, 0.0, (NAN, 0, 0), 1.45, (1, CHEEK_SOCKET)),
            ("RadioGun",) + RADIO_GUN + ((-45, 45, -25, 50), "radio_gun", 0.0, 0.0, (NAN, 0, 0), 1.0)]
    # Pola siadania (F tylko celując w nie, kula InteriorData.SEAT_PICK_RADIUS_M):
    # NAN = siedzisko (pozycja stanowiska). Stanowiska stojące: uchwyty
    # karabinu (za czopem wzdłuż lufy); kulowa: właz w podłodze nad kulą.
    def grip(name, back):
        g = next(g for g in guns if g[0] == name)
        p, d = g[1], g[2]
        n = math.sqrt(sum(c * c for c in d))
        return tuple(round(p[k] - d[k] / n * back, 3) for k in range(3))
    pick = [(NAN, 0, 0)] * len(st_names)
    # Burtowe i nosowy bliżej przejścia: stąd się do nich podchodzi
    # (nosowy: zza fotela bombardiera).
    for nm, gun, back in [("waist_right", "WaistGunR", 0.6), ("waist_left", "WaistGunL", 0.6),
                          ("nose_gun", "NoseGun", 0.75), ("cheek_gun", "CheekGun", 0.45),
                          ("radio_gun", "RadioGun", 0.35)]:
        pick[st_names.index(nm)] = grip(gun, back)
    pick[st_names.index("ball_turret")] = (0.0, round(WAIST_Y + 0.05, 3), BALL_CENTER[2])
    # Strefa wspinania: otwór w pokładzie pilotów nad tunelem do nosa.
    climbs = [((0.0, round(0.5 * (TUNNEL_Y - 0.1 + DECK_Y + 0.12), 3), round(0.5 * (hz0 + hz1), 3)),
               (round(2 * hx, 3), round(DECK_Y + 0.12 - TUNNEL_Y + 0.1, 3), round(hz1 - hz0, 3)))]
    spawn = (0.0, 0.4, 6.0)
    lights = [-5.0, -2.8, 0.3, 5.0, 7.5, 12.0]

    def pv3(vals):
        return "PackedVector3Array(" + ", ".join(", ".join(fmt(c) for c in v) for v in vals) + ")"

    def pv4(vals):
        return "PackedVector4Array(" + ", ".join(", ".join(fmt(round(c, 3)) for c in v) for v in vals) + ")"
    rots = [b[4] for b in boxes]
    return f'''[gd_resource type="Resource" script_class="InteriorData" load_steps=2 format=3]

[ext_resource type="Script" path="res://data/schema/interior_data.gd" id="1_in"]

[resource]
script = ExtResource("1_in")
box_names = PackedStringArray({", ".join('"%s"' % b[0] for b in boxes)})
box_centers = {pv3([b[1] for b in boxes])}
box_sizes = {pv3([b[2] for b in boxes])}
box_kinds = PackedInt32Array({", ".join(str(b[3]) for b in boxes)})
box_colors = PackedColorArray({", ".join("0, 0, 0, 0" for _ in boxes)})
box_rotations_deg = {pv3([r if r else (0, 0, 0) for r in rots])}
station_names = PackedStringArray({", ".join('"%s"' % n for n in st_names)})
station_titles = PackedStringArray({", ".join('"%s"' % n for n in st_titles)})
station_positions = {pv3(st)}
station_access = {pv3(access)}
station_pick = {pv3(pick)}
station_yaw_deg = {arr(st_yaw)}
shell_z = {arr([r[0] for r in SHELL])}
shell_center_y = {arr([r[1] for r in SHELL])}
shell_half_width = {arr([r[2] for r in SHELL])}
shell_half_height = {arr([r[3] for r in SHELL])}
shell_exponent = {fmt(SHELL_N)}
gun_names = PackedStringArray({", ".join('"%s"' % g[0] for g in guns)})
gun_pivots = {pv3([g[1] for g in guns])}
gun_rest_dirs = {pv3([g[2] for g in guns])}
gun_limits_deg = {pv4([g[3] for g in guns])}
gun_stations = PackedStringArray({", ".join('"%s"' % g[4] for g in guns)})
gun_twin_spacing = {arr([g[5] for g in guns])}
gun_post_len = {arr([g[6] for g in guns])}
gun_feed_points = {pv3([g[7] for g in guns])}
gun_length_m = {arr([g[8] for g in guns])}
gun_eyes = {pv3([TAIL_EYE if g[0] == "TailGuns" else (NAN, 0, 0) for g in guns])}
gun_mounts = PackedVector2Array({", ".join(", ".join(fmt(c) for c in (g[9] if len(g) > 9 else (0, 0))) for g in guns)})
climb_centers = {pv3([c for c, _ in climbs])}
climb_sizes = {pv3([sz for _, sz in climbs])}
skin_z0 = {fmt(SKIN_Z0)}
skin_dz = {fmt(SKIN_DZ)}
skin_y0 = {fmt(SKIN_Y0)}
skin_dy = {fmt(SKIN_DY)}
skin_ny = {SKIN_NY}
skin_half_widths = {arr(skin_grid())}
spawn_position = {v3(spawn)}
fuselage_model_path = "{FUSELAGE_MODEL}"
radio_model_path = "{RADIO_MODEL}"
bombbay_model_path = "{BOMBBAY_MODEL}"
light_z = PackedFloat32Array({", ".join(fmt(z) for z in lights)})
exterior_center = Vector3(0, 0, 4.5)
exterior_size = Vector3(2.5, 2.8, 23.2)
source = "Wnętrze R75: kadłub ze stanowiskami z modelu użytkownika (FuselageModel); tu kolizje zmierzone na modelu, uchwyty, stanowiska i wejścia. Komora bombowa R81 (3.27 m między grodziami): 8 bomb 500 lb w pełnej długości z modelu użytkownika. Część burtowa ma ok. 1.5 m wysokości: postać się schyla; do nosa tunelem pod pokładem pilotów i do ogona na czworakach."
'''


def main():
    with open(os.path.join(ROOT, "data/airfoils/generic_wing.tres"), "w") as f:
        f.write(airfoil("generic_wing", -2.0, 0.0838, 15.0, 12.0, 10.0, 0.009, -0.05,
                        "Ogólny profil skrzydła o wydłużeniu ~7.5: nachylenie 4.8/rad (2D 2pi skorygowane na AR), alfa0 -2 deg, CLmax ~1.4. Gałąź oderwana: spadek CL tuż za przeciągnięciem (ujemne nachylenie do 25 deg, źródło autorotacji), dalej płaska płyta 1.07 sin2a; CD=0.02+1.2 sin^2 a. Szacunek inżynierski M1, nie dane B-17."))
    with open(os.path.join(ROOT, "data/airfoils/generic_tail.tres"), "w") as f:
        f.write(airfoil("generic_tail", 0.0, 0.0698, 16.0, 16.0, 11.0, 0.008, 0.0,
                        "Symetryczny profil usterzenia o wydłużeniu ~4.5: nachylenie 4.0/rad, przeciągnięcie +-16 deg. Szacunek inżynierski M1.", 0.9))

    subs = []
    ids = []

    def surface(name, pos, span, chord, normal, inc, airfoil_id, control="NONE", cmax=0.0, tau=0.5,
                ar=7.5, downwash=0.0, side=0, kind="LIFTING", drag_area=0.0):
        sid = "Surface_%s" % name
        ids.append(sid)
        kinds = {"LIFTING": 0, "BODY_DRAG": 1}
        controls = {"NONE": 0, "ELEVATOR": 1, "AILERON_LEFT": 2, "AILERON_RIGHT": 3, "RUDDER": 4, "FLAP": 5}
        lines = [f'[sub_resource type="Resource" id="{sid}"]', 'script = ExtResource("2_sd")',
                 f'name = &"{name}"', f'kind = {kinds[kind]}', f'position = {v3(pos)}']
        if kind == "LIFTING":
            lines += [f'span_m = {fmt(span)}', f'chord_m = {fmt(chord)}', f'normal = {v3(normal)}',
                      f'incidence_deg = {fmt(inc)}', f'airfoil = ExtResource("{airfoil_id}")',
                      f'control = {controls[control]}', f'control_max_deg = {fmt(cmax)}',
                      f'control_effectiveness = {fmt(tau)}', f'aspect_ratio = {fmt(ar)}',
                      f'downwash_factor = {fmt(downwash)}', f'gust_side = {side}']
            if control == "FLAP":
                # Klapy krokodylowe (split) 40°: przyrost CL, moment nurkujący,
                # wcześniejsze przeciągnięcie, duży opór. Szacunek, HIST-TODO.
                lines += ['flap_delta_cl = 0.85', 'flap_delta_cm = -0.12', 'flap_stall_shift_deg = 3.0',
                          'control_cd_full = 0.1']
        else:
            lines += [f'drag_area_m2 = {fmt(drag_area)}']
        subs.append("\n".join(lines))

    dihedral = math.radians(4.5)
    half_span = 15.8
    n_panels = 4
    pspan = half_span / n_panels
    chords = [5.6, 4.7, 3.8, 2.9]
    incid = [3.0, 2.5, 2.0, 1.0]  # skręcenie skrzydła (washout)
    for side_name, sgn in (("L", -1), ("R", 1)):
        for i in range(n_panels):
            x = sgn * pspan * (i + 0.5)
            y = abs(x) * math.tan(dihedral)
            normal = (-sgn * math.sin(dihedral), math.cos(dihedral), 0.0)
            control, cmax, tau = "NONE", 0.0, 0.5
            if i >= 2:
                control = "AILERON_LEFT" if sgn < 0 else "AILERON_RIGHT"
                cmax, tau = 16.0, 0.4
            elif i <= 1:
                control, cmax, tau = "FLAP", 40.0, 0.45
            surface("wing_%s%d" % (side_name, i + 1), (x, y, 0.1), pspan, chords[i], normal, incid[i],
                    "4_wing", control, cmax, tau, 7.5, 0.0, sgn)
    for side_name, sgn in (("L", -1), ("R", 1)):
        surface("htail_%s" % side_name, (sgn * 3.35, 0.6, 11.7), 6.7, 2.3, (0, 1, 0), -2.0, "5_tail",
                "ELEVATOR", 20.0, 0.5, 4.5, 0.45, sgn)
    surface("vtail", (0, 2.9, 12.2), 4.0, 3.4, (1, 0, 0), 0.0, "5_tail", "RUDDER", 25.0, 0.5, 2.0, 0.0, 0)
    surface("fuselage", (0, 0, 1.0), 0, 0, (0, 1, 0), 0, "", kind="BODY_DRAG", drag_area=1.2)
    # Silniki jak w modelu zewnętrznym: piasty śmigieł gondoli R76 użytkownika
    # (węzły Smiglo_1..4, tools/import_r76_exterior.py, układ samolotu).
    engines = [(-6.543, 0.33, -3.392), (-3.025, 0.09, -3.955), (3.025, 0.09, -3.955), (6.543, 0.33, -3.392)]
    for i, (x, y, z) in enumerate(engines):
        surface("nacelle_%d" % (i + 1), (x, y, z + 1.0), 0, 0, (0, 1, 0), 0, "", kind="BODY_DRAG", drag_area=0.2)

    thr = []
    for i, (x, y, z) in enumerate(engines):
        tid = "Engine_%d" % (i + 1)
        thr.append(tid)
        subs.append("\n".join([f'[sub_resource type="Resource" id="{tid}"]', 'script = ExtResource("3_ei")',
                               f'name = &"engine_{i + 1}"', f'position = {v3((x, y, z))}',
                               'direction = Vector3(0, 0, -1)', 'engine = ExtResource("8_eng")',
                               'propeller = ExtResource("9_prop")',
                               'source = "Zabudowa silnika: piasta śmigła z modelu zewnętrznego (gondole R76, tools/import_r76_exterior.py)."']))

    # --- Masy (M2b). Zbiorniki: 4 główne (po jednym na silnik) i Tokyo tanks
    # przelewane do zbiorników zewnętrznych; ładunek: załoga, bomby, amunicja.
    GAL = 3.785411784
    tanks = [  # nazwa, pozycja, pojemność [l], silnik, przelew do, napełnienie
        ("main_1", (-6.4, 0.25, 0.4), 425 * GAL, 0, -1, 1.0),
        ("main_2", (-3.3, -0.1, 0.4), 425 * GAL, 1, -1, 1.0),
        ("main_3", (3.3, -0.1, 0.4), 425 * GAL, 2, -1, 1.0),
        ("main_4", (6.4, 0.25, 0.4), 425 * GAL, 3, -1, 1.0),
        ("tokyo_L", (-11.0, 0.6, 0.6), 540 * GAL, -1, 0, 0.0),
        ("tokyo_R", (11.0, 0.6, 0.6), 540 * GAL, -1, 3, 0.0),
    ]
    payload = [  # nazwa, rodzaj, pozycja, masa [kg], napełnienie
        ("crew_bombardier", 0, (0, -0.4, -6.0), 100, 1.0), ("crew_navigator", 0, (0.5, -0.4, -5.3), 100, 1.0),
        ("crew_pilot", 0, (-0.45, -0.35, -4.7), 100, 1.0), ("crew_copilot", 0, (0.45, -0.35, -4.7), 100, 1.0),
        ("crew_engineer", 0, (0, 0.0, -3.4), 100, 1.0), ("crew_radio", 0, (0.4, -0.4, 3.7), 100, 1.0),
        ("crew_ball", 0, (0, -1.4, 5.0), 100, 1.0), ("crew_waist_L", 0, (-0.6, -0.4, 7.4), 100, 1.0),
        ("crew_waist_R", 0, (0.6, -0.4, 7.9), 100, 1.0), ("crew_tail", 0, (0, -0.2, 14.8), 100, 1.0),
        ("bombs", 1, (0, -0.125, 0.565), 4000 * 0.45359237, 1.0),
        ("ammo_chin", 2, (0, -0.9, -6.3), 365 * 0.12, 1.0), ("ammo_cheek", 2, (0, -0.4, -5.6), 610 * 0.12, 1.0),
        ("ammo_top", 2, (0, 0.6, -3.0), 800 * 0.12, 1.0),
        ("ammo_ball", 2, (0, -1.1, 5.0), 1000 * 0.12, 1.0), ("ammo_waist", 2, (0, -0.5, 7.6), 1200 * 0.12, 1.0),
        ("ammo_tail", 2, (0, -0.2, 14.0), 1130 * 0.12, 1.0),
    ]
    empty_mass = 16390.56
    empty_inertia = (380000, 760000, 400000)
    # CG pustego płatowca dobrany tak, by przy domyślnym załadunku CG = (0, 0, 0)
    # (ok. 25% SCA, tam gdzie samolot testowy był stateczny w M1). HIST-TODO.
    loads = [(t[1], t[2] * t[5] * 0.72) for t in tanks] + [(pm[2], pm[3] * pm[4]) for pm in payload]
    lm = sum(m for _, m in loads)
    empty_cg = tuple(-sum(p[k] * m for p, m in loads) / empty_mass for k in range(3))
    total = empty_mass + lm
    def steiner(p, m):
        return (m * (p[1] ** 2 + p[2] ** 2), m * (p[0] ** 2 + p[2] ** 2), m * (p[0] ** 2 + p[1] ** 2))
    inertia = list(empty_inertia)
    for p, m in loads + [(empty_cg, empty_mass)]:  # wokół CG = (0, 0, 0)
        inertia = [i + d for i, d in zip(inertia, steiner(p, m))]
    print("masa domyślna %.0f kg, empty_cg %s, bezwładność %s" % (total, tuple(round(c, 3) for c in empty_cg), [round(i) for i in inertia]))
    tank_ids, pm_ids = [], []
    for name, pos, cap, feeds, to, fill in tanks:
        tid = "Tank_%s" % name
        tank_ids.append(tid)
        subs.append("\n".join([f'[sub_resource type="Resource" id="{tid}"]', 'script = ExtResource("10_tank")',
                               f'name = &"{name}"', f'position = {v3(pos)}', f'capacity_l = {fmt(cap)}',
                               f'feeds_engine = {feeds}', f'transfer_to = {to}', f'default_fill = {fmt(fill)}',
                               'source = "B-17G: 4 zbiorniki główne po 425 gal i Tokyo tanks 540 gal na skrzydło (razem 2780 gal). Położenia szacowane z modelu."',
                               'hist_todo = PackedStringArray("Pojemności i położenia zbiorników potwierdzić w AN 01-20EG-1")']))
    for name, kind, pos, mass_kg, fill in payload:
        pid = "Mass_%s" % name
        pm_ids.append(pid)
        subs.append("\n".join([f'[sub_resource type="Resource" id="{pid}"]', 'script = ExtResource("11_pm")',
                               f'name = &"{name}"', f'kind = {kind}', f'position = {v3(pos)}', f'mass_kg = {fmt(mass_kg)}',
                               f'default_fill = {fmt(fill)}',
                               'source = "Załoga 100 kg z wyposażeniem; bomby 8 x 500 lb (komora R81); amunicja .50 cal ok. 0.12 kg na nabój z ogniwem. Położenia z wnętrza samolotu testowego."',
                               'hist_todo = PackedStringArray("Zapas amunicji na stanowiskach i położenia do potwierdzenia")']))

    # --- Podwozie (M2c): punkty styku przy wysuniętej goleni. Rozstaw kół
    # głównych 21.5 ft, kółko ogonowe samonastawne z blokadą; płozy dla
    # lądowania na brzuchu (wystające schowane koła, kadłub, końcówki skrzydeł).
    gear = [  # nazwa, rodzaj, pozycja, skok, k, c, mu toczne, hamulec, bok, strona, samonast., chowane, opór
        ("main_L", 0, (-3.28, -3.0, -1.4), 0.35, 8e5, 1.2e5, 0.02, 0.4, 0.8, -1, False, True, 1.2),
        ("main_R", 0, (3.28, -3.0, -1.4), 0.35, 8e5, 1.2e5, 0.02, 0.4, 0.8, 1, False, True, 1.2),
        ("tail", 1, (0.0, -1.1, 12.8), 0.25, 2e5, 2.5e4, 0.03, 0.0, 0.8, 0, True, True, 0.2),
        ("skid_wheel_L", 2, (-3.28, -1.95, -1.4), 0.2, 2e6, 2e5, 0.3, 0, 0.35, 0, False, False, 0),
        ("skid_wheel_R", 2, (3.28, -1.95, -1.4), 0.2, 2e6, 2e5, 0.3, 0, 0.35, 0, False, False, 0),
        ("skid_nose", 2, (0.0, -1.5, -5.0), 0.2, 2e6, 2e5, 0.5, 0, 0.5, 0, False, False, 0),
        ("skid_belly", 2, (0.0, -1.45, 1.0), 0.2, 2e6, 2e5, 0.5, 0, 0.5, 0, False, False, 0),
        ("skid_aft", 2, (0.0, -1.05, 9.0), 0.2, 2e6, 2e5, 0.5, 0, 0.5, 0, False, False, 0),
        ("skid_tail", 2, (0.0, -0.35, 15.5), 0.2, 2e6, 2e5, 0.5, 0, 0.5, 0, False, False, 0),
        ("skid_tip_L", 2, (-15.6, 1.2, 1.4), 0.2, 2e6, 2e5, 0.5, 0, 0.5, 0, False, False, 0),
        ("skid_tip_R", 2, (15.6, 1.2, 1.4), 0.2, 2e6, 2e5, 0.5, 0, 0.5, 0, False, False, 0),
        ("skid_prop_1", 2, (-5.63, -1.95, -4.6), 0.2, 2e6, 2e5, 0.5, 0, 0.5, 0, False, False, 0),
        ("skid_prop_2", 2, (-2.55, -2.38, -4.92), 0.2, 2e6, 2e5, 0.5, 0, 0.5, 0, False, False, 0),
        ("skid_prop_3", 2, (2.55, -2.38, -4.92), 0.2, 2e6, 2e5, 0.5, 0, 0.5, 0, False, False, 0),
        ("skid_prop_4", 2, (5.63, -1.95, -4.6), 0.2, 2e6, 2e5, 0.5, 0, 0.5, 0, False, False, 0),
    ]
    gear_ids = []
    for (name, kind, pos, travel, k, c, mu_r, mu_b, mu_s, side, caster, retract, drag) in gear:
        gid = "Gear_%s" % name
        gear_ids.append(gid)
        subs.append("\n".join([f'[sub_resource type="Resource" id="{gid}"]', 'script = ExtResource("12_gear")',
                               f'name = &"{name}"', f'kind = {kind}', f'position = {v3(pos)}', f'travel_m = {fmt(travel)}',
                               f'spring_n_m = {fmt(k)}', f'damper_n_s_m = {fmt(c)}', f'rolling_mu = {fmt(mu_r)}',
                               f'brake_mu = {fmt(mu_b)}', f'side_mu = {fmt(mu_s)}', f'brake_side = {side}',
                               f'castering = {"true" if caster else "false"}', f'retractable = {"true" if retract else "false"}',
                               f'drag_area_m2 = {fmt(drag)}',
                               'source = "Rozstaw kół głównych 21 ft 6 in; kółko ogonowe samonastawne z blokadą. Położenia styku, sztywności (ugięcie statyczne ok. 15 cm) i tłumienia (ok. 0.6 krytycznego) szacowane."',
                               'hist_todo = PackedStringArray("Skok amortyzatorów i kąt postoju potwierdzić")']))

    with open(os.path.join(ROOT, "data/aircraft/testbox/interior.tres"), "w") as f:
        f.write(interior_tres())
    load_steps = 17 + len(subs)
    out = [f'[gd_resource type="Resource" script_class="AircraftData" load_steps={load_steps} format=3]', "",
           '[ext_resource type="Script" path="res://data/schema/aircraft_data.gd" id="1_ad"]',
           '[ext_resource type="Script" path="res://data/schema/surface_data.gd" id="2_sd"]',
           '[ext_resource type="Script" path="res://data/schema/engine_install_data.gd" id="3_ei"]',
           '[ext_resource type="Resource" path="res://data/airfoils/generic_wing.tres" id="4_wing"]',
           '[ext_resource type="Resource" path="res://data/airfoils/generic_tail.tres" id="5_tail"]',
           '[ext_resource type="Resource" path="res://data/aircraft/testbox/interior.tres" id="6_int"]',
           '[ext_resource type="PackedScene" path="res://assets/models/b17g/exterior/b17f_exterior_r76.tscn" id="7_model"]',
           '[ext_resource type="Resource" path="res://data/engines/r1820_97.tres" id="8_eng"]',
           '[ext_resource type="Resource" path="res://data/propellers/hs_23e50.tres" id="9_prop"]',
           '[ext_resource type="Script" path="res://data/schema/tank_data.gd" id="10_tank"]',
           '[ext_resource type="Script" path="res://data/schema/point_mass_data.gd" id="11_pm"]',
           '[ext_resource type="Script" path="res://data/schema/gear_data.gd" id="12_gear"]',
           '[ext_resource type="Resource" path="res://data/aircraft/testbox/cockpit.tres" id="13_cockpit"]',
           '[ext_resource type="Resource" path="res://data/aircraft/testbox/systems.tres" id="14_systems"]',
           '[ext_resource type="Resource" path="res://data/aircraft/testbox/airframe.tres" id="15_airframe"]',
           '[ext_resource type="Resource" path="res://data/aircraft/testbox/avionics.tres" id="16_avionics"]', ""]
    out += [s + "\n" for s in subs]
    out += ['[resource]', 'script = ExtResource("1_ad")', 'id = &"testbox"',
            'display_name = "Samolot testowy M1 (prostopadłościan ze skrzydłami)"',
            'empty_mass_kg = ' + fmt(empty_mass), 'max_takeoff_mass_kg = 29700.0', 'wingspan_m = 31.6',
            'length_m = 22.7', 'wing_area_m2 = 134.0', 'crew_stations = 10',
            'empty_cg = ' + v3(empty_cg), 'empty_inertia_kgm2 = ' + v3(empty_inertia),
            'tanks = Array[ExtResource("10_tank")]([' + ", ".join('SubResource("%s")' % i for i in tank_ids) + '])',
            'payload = Array[ExtResource("11_pm")]([' + ", ".join('SubResource("%s")' % i for i in pm_ids) + '])',
            'gear = Array[ExtResource("12_gear")]([' + ", ".join('SubResource("%s")' % i for i in gear_ids) + '])',
            'surfaces = Array[ExtResource("2_sd")]([' + ", ".join('SubResource("%s")' % i for i in ids) + '])',
            'engines = Array[ExtResource("3_ei")]([' + ", ".join('SubResource("%s")' % i for i in thr) + '])',
            'interior = ExtResource("6_int")',
            'cockpit = ExtResource("13_cockpit")',
            'systems = ExtResource("14_systems")',
            'airframe = ExtResource("15_airframe")',
            'avionics = ExtResource("16_avionics")',
            'exterior_model = ExtResource("7_model")',
            'propeller_nodes = PackedStringArray("Wings/Skrzydla_R76/Smiglo_1", "Wings/Skrzydla_R76/Smiglo_2", "Wings/Skrzydla_R76/Smiglo_3", "Wings/Skrzydla_R76/Smiglo_4")',
            'source = "Samolot testowy M1 w skali B-17 (rozpiętość, powierzchnia, masa bojowa ok. 25 t). Bezwładność szacowana z rozkładu mas (skrzydło, silniki, kadłub). Generowane przez tools/gen_m1_data.py."',
            'hist_todo = PackedStringArray("Bezwładność pustego płatowca i jego CG to szacunki")', ""]
    with open(os.path.join(ROOT, "data/aircraft/testbox/aircraft.tres"), "w") as f:
        f.write("\n".join(out))


main()
