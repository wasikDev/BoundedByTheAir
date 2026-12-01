#!/usr/bin/env python3
"""Generuje układ kokpitu samolotu testowego (data/aircraft/testbox/cockpit.tres):
przyrządy na tablicy przed pilotami i elementy sterujące na pulpicie.
Układ uproszczony względem B-17F (grupy jak w oryginale: pilot - przyrządy
lotu, środek - silniki, drugi pilot - temperatury, paliwo, klapy, podwozie).
Uruchom z katalogu repo: python3 tools/gen_cockpit.py
"""
import os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PANEL_Z = -3.455
# Tablica podniesiona do wysokości oczu pilota (oko ~0.98 m, górna krawędź
# tablicy ~0.72 m w układzie samolotu); współrzędne y poniżej są względem
# dawnego środka tablicy, przesunięcie dodaje PANEL_DY.
PANEL_DY = 0.26
SRC = 'source = "Układ kokpitu M2d: uproszczony, grupy przyrządów jak w B-17F."'


def fmt(v):
    return ("%.4f" % v).rstrip("0").rstrip(".") if v != int(v) else "%d" % v


def v3(v):
    return "Vector3(" + ", ".join(fmt(x) for x in v) + ")"


def arr(vals):
    return "PackedFloat32Array(" + ", ".join(fmt(v) for v in vals) + ")"


subs, inst_ids, ctrl_ids = [], [], []


def inst(name, title, source, x, y, style=0, r=0.045, lo=0.0, hi=1.0, a0=-135, a1=135, labels=(), per_rev=(), red=None, color=None, z=None, facing=None, texts=(), bezel=False, model=None):
    iid = "I_" + name.replace("/", "_")
    inst_ids.append(iid)
    lines = [f'[sub_resource type="Resource" id="{iid}"]', 'script = ExtResource("2_in")', f'name = &"{name}"',
             f'title = "{title}"', f'style = {style}', f'reading = &"{source}"', f'position = {v3((x, y + PANEL_DY, PANEL_Z) if z is None else (x, y, z))}',
             f'radius_m = {fmt(r)}', f'min_value = {fmt(lo)}', f'max_value = {fmt(hi)}', f'angle_min_deg = {fmt(a0)}',
             f'angle_max_deg = {fmt(a1)}', f'labels = {arr(labels)}', f'per_rev = {arr(per_rev)}', SRC]
    if texts:
        lines.append('dial_texts = PackedStringArray(' + ", ".join('"%s"' % t for t in texts) + ')')
    if red is not None:
        lines.append(f'red_from = {fmt(red)}')
    if facing is not None:
        lines.append(f'facing = {v3(facing)}')
    if bezel:
        lines.append('bezel = true')
    if model is not None:
        lines.append(f'model_path = "{KIT % model}"')
    if color is not None:
        lines.append(f'color = Color({", ".join(fmt(c) for c in color)}, 1)')
    subs.append("\n".join(lines))


def ctrl(name, title, kind, binding, pos, axis=(0, 0, -1), travel=0.12, lo=0.0, hi=1.0, steps=0, rate=0.25, color=(0.15, 0.15, 0.15), r=0.022):
    cid = "C_" + name
    ctrl_ids.append(cid)
    subs.append("\n".join([f'[sub_resource type="Resource" id="{cid}"]', 'script = ExtResource("3_cc")', f'name = &"{name}"',
                           f'title = "{title}"', f'kind = {kind}', f'binding = "{binding}"', f'position = {v3(pos)}',
                           f'travel_axis = {v3(axis)}', f'travel_m = {fmt(travel)}', f'min_value = {fmt(lo)}',
                           f'max_value = {fmt(hi)}', f'steps = {steps}', f'rate = {fmt(rate)}', f'pick_radius_m = {fmt(r)}',
                           f'color = Color({", ".join(fmt(c) for c in color)}, 1)', SRC]))


SWEEP, WRAP, ATT, TURN, LAMP = 0, 1, 2, 3, 4
# Modele przyrządów z kompletu detali R75 (paczka użytkownika, AN 01-20EF-1
# rys. 20): nadruk tarczy ustala zakres, opisy od -135° do +135° (wariometr:
# 0 na 9:00, 1000 ft/min co 40°).
KIT = "res://assets/models/b17g/details/kit/01_instruments/B17F_%s.glb"
LEVER, TOGGLE, BUTTON, KNOB, ROCKER = 0, 1, 2, 3, 4

# Układ na modelu kokpitu użytkownika (assets/models/b17g/cockpit/b17g_cockpit.glb):
# przyrządy w miejscach tarcz modelu, dźwignie w miejscach dźwigni modelu.
# Współrzędne w jednostkach modelu, M() przelicza na układ samolotu
# (jak CockpitModel.to_aircraft: skala 0.65, przesunięcie (0, -0.235, -2.4525):
# tablica modelu na płycie tablicy kadłuba R75, z = -3.45).
MODEL_PATH = "res://assets/models/b17g/cockpit/b17g_cockpit.glb"
MS, MOFF = 0.65, (0.0, -0.235, -2.4525)
GAUGE_Z = -1.497   # tuż przed szkłem tarcz modelu (z = -1.503)


def M(x, y, z=GAUGE_Z):
    return (x * MS + MOFF[0], y * MS + MOFF[1], z * MS + MOFF[2])


def G(name, title, source, x, y, r, **kw):
    """Przyrząd na tarczy modelu (x, y, promień w jednostkach modelu)."""
    px, py, pz = M(x, y, kw.pop("mz", GAUGE_Z))
    inst(name, title, source, px, py, r=round(r * MS * 0.97, 4), z=pz, **kw)


# Pilot: przyrządy lotu (lewa część tablicy)
G("ias", "MPH", "ias_mph", -0.85, 1.37, 0.076, model="speed", lo=0, hi=300, a0=-135, a1=135, labels=(50, 100, 150, 200, 250, 300, 350))
G("attitude", "", "pitch_deg", -0.63, 1.35, 0.075, style=ATT, model="attitude")
G("altimeter", "FT", "alt_ft", -0.35, 1.28, 0.069, style=WRAP, per_rev=(1000, 10000), model="height")
G("turn", "TURN", "turn_rate", -0.95, 1.12, 0.075, style=TURN, model="turn")
G("heading", "HDG", "heading_deg", -0.72, 1.12, 0.076, style=WRAP, per_rev=(360,), model="heading")
G("vsi", "100 FT/MIN", "vsi_fpm", -0.50, 1.14, 0.072, model="climb", lo=-4000, hi=4000, a0=-250, a1=70, labels=(-2000, -1000, 0, 1000, 2000))
# Paliwomierz z przełącznikiem zbiornika (jak w B-17F: jeden wskaźnik, wybór
# zbiornika głównego 1..4; zbiorniki Tokyo nie mają wskaźnika).
G("fuel", "GAL", "fuel_qty_gal", -1.07, 1.27, 0.08, model="fuelqty", lo=0, hi=450, labels=(0, 150, 300, 450))
# Ciśnienie paliwa przed gaźnikami 1..4 (PSI, czerwona kreska ~ 14 PSI).
for i, fx in enumerate((-0.28, -0.17, -0.06, 0.05)):
    G(f"fuel_psi/{i}", f"FUEL PSI {i + 1}", f"fuel_psi/{i}", fx, 0.90, 0.045, model="fuel", lo=0, hi=25, labels=(0, 10, 20))
G("flaps", "FLAPS %", "flaps_pct", -1.14, 1.04, 0.076, lo=0, hi=100, a0=-90, a1=90, labels=(0, 50, 100))
# Grupa silników (prawa część): doładowanie i obroty 2 x 4, temperatury i ciśnienia.
MAP_XY = [(0.45, 1.50), (0.64, 1.50), (0.84, 1.49), (1.04, 1.46)]
RPM_XY = [(0.45, 1.28), (0.65, 1.28), (0.85, 1.27), (1.05, 1.24)]
CHT_XY = [(-0.30, 1.06, 0.064), (-0.13, 1.10, 0.066), (0.08, 1.11, 0.069), (0.24, 1.10, 0.067)]
OIL_XY = [(0.51, 1.02, 0.069), (0.76, 1.02, 0.069), (1.05, 0.99, 0.066), (1.17, 1.105, 0.049)]
PSI_XY = [(-0.98, 0.90, 0.065), (-0.73, 0.90, 0.066), (-0.47, 0.90, 0.057), (0.18, 0.91, 0.057)]
for i in range(4):
    G(f"map/{i}", f"IN HG {i + 1}", f"map/{i}", *MAP_XY[i], 0.08, model="map", lo=10, hi=60, labels=(10, 30, 50, 70), red=46)
    G(f"rpm/{i}", f"RPM {i + 1}", f"rpm/{i}", *RPM_XY[i], 0.08, model="rpm", lo=0, hi=3500, labels=(0, 1000, 2000, 3000), red=2500)
    G(f"cht/{i}", f"CHT {i + 1}", f"cht/{i}", *CHT_XY[i], model="temp", lo=0, hi=300, labels=(0, 100, 200, 300), red=260)
    G(f"oil/{i}", f"OIL {i + 1}", f"oil/{i}", *OIL_XY[i], model="oilt", lo=0, hi=100, labels=(-50, 0, 50, 100, 150), red=95)
    G(f"oil_psi/{i}", f"PSI {i + 1}", f"oil_psi/{i}", *PSI_XY[i], model="oilp", lo=0, hi=100, labels=(0, 50, 100))
# Środkowa część tablicy (zamiast radiostacji modelu): radiokompas, zegar,
# hydraulika, wskaźnik kursu bombardiera (PDI), odladzanie, woltomierz.
# HIST-TODO: dokładny układ wg AN 01-20EF-1 (B-17F).
CENTER = dict(bezel=True)
G("adf", "RADIO COMPASS", "adf_rel_deg", 0.0, 1.40, 0.075, model="adf", lo=-180, hi=180, a0=-180, a1=180, labels=(-90, 0, 90), **CENTER)
G("clock", "", "clock_h", -0.175, 1.41, 0.05, style=WRAP, per_rev=(1, 12), model="clock", **CENTER)
G("hyd", "HYD PSI", "hyd_psi", 0.175, 1.41, 0.05, model="hydraulic", lo=0, hi=2000, labels=(0, 1000, 2000), **CENTER)
G("pdi", "PDI", "turn_rate", 0.0, 1.245, 0.05, lo=-2, hi=2, a0=-60, a1=60, labels=(), **CENTER)
G("deicer", "DE-ICER", "deicer_psi", -0.165, 1.245, 0.045, lo=0, hi=20, labels=(0, 10, 20), **CENTER)
G("volts", "VOLTS", "volts", 0.165, 1.245, 0.045, model="volt", lo=0, hi=40, labels=(0, 20, 40), **CENTER)
# Boczne panele przy burtach (pionowa płyta, tarcze zwrócone do środka):
# tlen (ciśnienie i mrugacz przepływu) dla każdego pilota, temperatura
# powietrza gaźnika (pilot) i ciśnienie hamulców (drugi pilot).
# HIST-TODO: dokładny układ paneli bocznych wg AN 01-20EF-1 (B-17F).
SIDE_X, SIDE_Y, SIDE_R = 1.241, 1.151, 0.0437
# Płyta panelu bocznego przesunięta do przodu razem z fotelami
# (CockpitModel.SIDE_PANEL_SHIFT, jednostki modelu).
SIDE_DZ = -0.3
for sx, side, st, third in [(-1, "l", "pilot", ("carb", "CARB °C", "carb_air_c", dict(model="carbtemp", lo=-50, hi=50, labels=(-50, 0, 50)))),
                        (1, "r", "copilot", ("brake", "BRAKE PSI", "hyd_psi", dict(model="hydraulic", lo=0, hi=2000, labels=(0, 1000, 2000))))]:
    face = dict(mz=0.0, facing=(-sx, 0, 0))
    for name, title, src, z, kw in [(f"oxy_psi_{side}", "OXYGEN PSI", "oxy_psi/" + st, -0.115, dict(model="oxygen", lo=0, hi=500, labels=(0, 100, 200, 300, 400, 500), red=450)),
                                    (f"oxy_flow_{side}", "FLOW", "oxy_flow/" + st, 0.067, dict(lo=0, hi=1, a0=-40, a1=40)),
                                    (third[0] + "_" + side, third[1], third[2], 0.249, third[3])]:
        mx, my, mz = M(sx * SIDE_X, SIDE_Y, z + SIDE_DZ)
        inst(name, title, src, mx, my, r=round(SIDE_R * MS * 0.97, 4), z=mz, facing=(-sx, 0, 0), **kw)
frames = []
# Lampki podwozia nad czerwoną dźwignią podwozia drugiego pilota.
for k, (n, t, src, col) in enumerate([("gear_down", "DOWN", "gear_down_lamp", (0.1, 1, 0.2)),
                                      ("gear_moving", "TRANS", "gear_moving_lamp", (1, 0.6, 0.1)),
                                      ("gear_up", "UP", "gear_up_lamp", (1, 0.15, 0.1))]):
    px, py, pz = M(1.15 + 0.06 * k, 1.38)
    inst(n, t, src, px, py, style=LAMP, r=0.01, color=col, z=pz)
# Panel gaśnic pod dachem (tarcze modelu zwrócone do tyłu).
OVER = dict(facing=(0, 0, 1))
# W kadłubie panel jest obniżony pod dach (CockpitModel.OVERHEAD_DROP_M, R87: 0.04).
OVER_Y = 2.74 - 0.04 / MS
G("fat", "FREE AIR °C", "fat_c", -0.232, OVER_Y, 0.069, mz=-1.175, lo=-50, hi=50, labels=(-50, -25, 0, 25, 50), **OVER)
G("suction", "SUCTION", "suction_inhg", 0.232, OVER_Y, 0.069, mz=-1.175, model="vacuum", lo=0, hi=10, labels=(0, 5, 10), **OVER)

# --- Panel mechanika (prawa burta za fotelem drugiego pilota) -----------
# Układ wg panelu mechanika B-29 (zdjęcie użytkownika): tools/eng_panel_layout.py
# (wspólny z build_interior_details.py). Zegary z kompletu R75, żywe.
import eng_panel_layout as EP

for name, title, src, model, kw, x, y, r in EP.GAUGES:
    p = EP.to_aircraft(x, y, 0.004 * r / 0.0367)
    inst(name, title, src, p[0], p[1], r=r, z=p[2], facing=EP.Z, model=model, **kw)
# Przełączniki, selektor i dźwignie panelu mechanika działają (te same
# wiązania co u pilotów: oba przełączniki pokazują ten sam stan).
for name, title, kind, binding, x, y, z, kw in EP.CONTROLS:
    ctrl(name, title, {"TOGGLE": TOGGLE, "KNOB": KNOB, "LEVER": LEVER, "BUTTON": BUTTON}[kind], binding, EP.to_aircraft(x, y, z), **kw)

# --- Stanowisko nawigatora (nos, model użytkownika B-17F Rev29) --------
# Żywe tarcze nakładane na namalowane tarcze tablic bocznych modelu nosa
# (assets/models/b17g/nose/b17_nose.glb, NoseModel: skala 0.75, przesunięcie
# (0, -1.35, -8.065)). Lewa tablica (przed stołem nawigatora): prędkość,
# wysokość, kompas fluxgate, radiokompas, zegar, temperatura powietrza;
# prawa tablica: manometr tlenu i wskaźnik przepływu A-12.
# HIST-TODO: układ tablicy nawigatora wg AN 01-20EG-1.
import math
# Kadłub R75 ma tablice nawigatora z tą samą teksturą (R35_Nose_23_Side_Panel,
# panel_left / panel_right) już w układzie samolotu i w skali 1: tarcze
# kładzione na nie (wcześniej: model nosa z #10 w skali 0.75).
NOSE_S, NOSE_OFF = 1.0, (0.0, 0.0, 0.0)


def NM(p):
    return tuple(round(p[i] * NOSE_S + NOSE_OFF[i], 4) for i in range(3))


def _panel_point(a, du, dv, size, px, py, out):
    """Piksel tekstury tablicy -> punkt modelu (u w prawo, v w górę)."""
    u = (px / size[0] - 0.02) / 0.96
    v = 1.0 - py / size[1]
    return tuple(a[i] + du[i] * u + dv[i] * v for i in range(3))


def _n(v):
    n = math.sqrt(sum(c * c for c in v))
    return tuple(round(c / n, 4) for c in v)


# Lewa tablica: róg (u=0.02, v=0), wektor u (0.02 -> 0.98) i v (0 -> 1).
LP = dict(a=(-0.5891, -0.2496, -4.7475), du=(0.0, 0.0, -0.576), dv=(-0.165, 0.418, 0.0), size=(1536, 1080))
LP_FACING = _n((0.93, 0.367, 0.0))
RP = dict(a=(0.6341, -0.0696, -5.4371), du=(0.0, 0.0, 0.366), dv=(0.13, 0.265, 0.0), size=(1024, 768))
RP_FACING = _n((-0.898, 0.44, 0.0))
PX_M = 0.576 / (0.96 * 1536)  # metry modelu na piksel lewej tablicy
PX_M_R = 0.366 / (0.96 * 1024)


def NAV(name, title, source, px, py, rpx, panel="L", **kw):
    pp, facing, pxm = (LP, LP_FACING, PX_M) if panel == "L" else (RP, RP_FACING, PX_M_R)
    mp = _panel_point(pp["a"], pp["du"], pp["dv"], pp["size"], px, py, 0.0)
    mp = tuple(mp[i] + facing[i] * 0.004 for i in range(3))
    x, y, z = NM(mp)
    inst(name, title, source, x, y, r=round((rpx + 4) * pxm * NOSE_S, 4), z=z, facing=facing, **kw)


COMPASS_ROSE = ("N", "3", "6", "E", "12", "15", "S", "21", "24", "W", "30", "33")
NAV("nav_ias", "MPH", "ias_mph", 215, 227, 115, model="speed", lo=0, hi=300, a0=-135, a1=135, labels=(100, 200, 300))
NAV("nav_alt", "ALT", "alt_ft", 552, 227, 98, style=WRAP, per_rev=(1000, 10000), model="height")
NAV("nav_compass", "FLUXGATE", "heading_deg", 215, 529, 115, style=WRAP, per_rev=(360,), texts=COMPASS_ROSE, model="heading")
NAV("nav_adf", "RADIO COMP", "nav_adf_rel_deg", 552, 529, 98, model="adf", lo=-180, hi=180, a0=-180, a1=180, labels=(-90, 0, 90))
NAV("nav_clock", "CLOCK", "clock_h", 215, 832, 104, style=WRAP, per_rev=(1, 12), texts=("12",) + tuple(str(h) for h in range(1, 12)), model="clock")
NAV("nav_fat", "AIR °C", "fat_c", 920, 874, 110, lo=-60, hi=40, a0=-135, a1=135, labels=(-60, -20, 20))
NAV("nav_suction", "SUCTION", "suction_inhg", 1274, 874, 110, model="vacuum", lo=0, hi=10, labels=(0, 5, 10))
NAV("nav_o2_psi", "O2 PSI", "oxy_psi/navigator", 276, 230, 140, panel="R", model="oxygen", lo=0, hi=500, labels=(0, 200, 400))
NAV("nav_o2_flow", "O2 FLOW", "oxy_flow/navigator", 511, 230, 24, panel="R", style=LAMP, color=(1.0, 0.85, 0.3))
# Kompas magnetyczny: przyrząd na lewej burcie nad stołem nawigatora
# (R35_Nose_27_Port_Wall_Gauge, szkło w x -0.675), tarcza tuż przed szkłem.
NAV_MAG = (-0.665, 0.54, -4.045)
_mf = (1.0, 0.0, 0.0)
inst("nav_magnetic", "MAG", "mag_heading_deg", NAV_MAG[0] + _mf[0] * 0.03, NAV_MAG[1] + _mf[1] * 0.03, style=WRAP,
     per_rev=(360,), r=0.058, z=NAV_MAG[2] + _mf[2] * 0.03, facing=_mf, texts=COMPASS_ROSE)

# Dźwignie pulpitu w miejscach dźwigni modelu (nazwy jak w CockpitModel.LEVER_PARTS):
# przepustnice na wierzchu pulpitu (do przodu = więcej), dźwignie turbo przy
# tablicy (B-17F: osobna dźwignia turbo dla każdego silnika; B-17G miał jedno pokrętło),
# obroty i mieszanka na tylnej ścianie pulpitu (do góry = więcej / bogata).
# Pulpit przesunięty do przodu (CockpitModel.PEDESTAL_SHIFT_Z, jednostki modelu).
PED_DZ = -0.4
THR_X = [-0.135, -0.045, 0.045, 0.135]
TURBO_X = [-0.163, -0.055, 0.055, 0.165]
PROP_X = [-0.147, -0.045, 0.045, 0.147]
for i in range(4):
    ctrl(f"throttle_{i}", f"GAZ {i + 1}", LEVER, f"throttle/{i}", M(THR_X[i], 1.12, -0.45 + PED_DZ), travel=0.1, r=0.02)
    ctrl(f"turbo_{i}", f"TURBO {i + 1}", LEVER, f"boost/{i}", M(TURBO_X[i], 1.27, -0.65 + PED_DZ), travel=0.05, lo=0, hi=10, rate=2.5, r=0.018)
    ctrl(f"prop_{i}", f"OBR {i + 1}", LEVER, f"prop_lever/{i}", M(PROP_X[i], 0.78, 0.145 + PED_DZ), axis=(0, 1, 0), travel=0.06, r=0.018)
    ctrl(f"mixture_{i}", f"MIESZ {i + 1}", LEVER, f"mixture/{i}", M(PROP_X[i], 0.54, 0.31 + PED_DZ), axis=(0, 1, 0), travel=0.05, lo=0, hi=2, steps=3, r=0.018)
# Przełączniki na tablicy: dolny rząd (iskrowniki, rozruszniki, osłony
# silników, podwozie, klapy), chorągiewkowanie pod obrotomierzami,
# hamulec postojowy i blokada kółka nad przyrządami pilota.
ROW = 0.81
for i in range(4):
    ctrl(f"ignition_{i}", f"ISKR {i + 1}", TOGGLE, f"ignition/{i}", M(-0.90 + 0.06 * i, ROW))
    ctrl(f"starter_{i}", f"START {i + 1}", BUTTON, f"starter/{i}", M(-0.60 + 0.06 * i, ROW), color=(0.1, 0.1, 0.4))
    ctrl(f"cowl_{i}", f"OSŁ {i + 1}", TOGGLE, f"cowl_flaps/{i}", M(0.42 + 0.06 * i, ROW))
    ctrl(f"feather_{i}", f"CHOR {i + 1}", TOGGLE, f"feather/{i}", M(0.40 + 0.2 * i, 1.15), color=(0.7, 0.05, 0.05))
# Paliwo i prąd: pompy pomocnicze (booster), zawory odcinające, prądnice,
# akumulatory, przetwornica, przełącznik paliwomierza.
for i in range(4):
    ctrl(f"shutoff_{i}", f"ZAW. PAL {i + 1}", TOGGLE, f"fuel/shutoff_{i + 1}", M(-0.06 + 0.06 * i, ROW), color=(0.6, 0.08, 0.08))
ctrl("battery_L", "AKU L", TOGGLE, "elec/battery_L", M(-0.31, 1.50), color=(0.35, 0.3, 0.1))
ctrl("battery_R", "AKU P", TOGGLE, "elec/battery_R", M(-0.24, 1.50), color=(0.35, 0.3, 0.1))
# Olej i turbo: rozcieńczanie oleju (przed wyłączeniem na mrozie) i klapki
# intercoolerów, rząd obok przełączników akumulatorów.
for i in range(4):
    ctrl(f"dilute_{i}", f"ROZCIEŃCZ {i + 1}", TOGGLE, f"oil/dilute_{i + 1}", M(-0.10 + 0.055 * i, 1.50), color=(0.45, 0.3, 0.1))
    ctrl(f"intercooler_{i}", f"INTERC. {i + 1}", TOGGLE, f"turbo/intercooler_{i + 1}", M(0.12 + 0.055 * i, 1.50), color=(0.2, 0.25, 0.35))
# Hydraulika i podciśnienie (S5): pompa hydrauliczna (automat / wyłączona),
# pompa ręczna, zawór wyboru pompy podciśnienia, odladzacze.
ctrl("hyd_pump", "POMPA HYD", TOGGLE, "hyd/pump", M(-0.52, 1.50), color=(0.5, 0.1, 0.1))
ctrl("hand_pump", "POMPA RĘCZ.", BUTTON, "hyd/hand_pump", M(-0.59, 1.50), color=(0.5, 0.1, 0.1))
ctrl("vac_select", "PODCIŚN. 2/3", TOGGLE, "vac/select", M(-0.66, 1.50), color=(0.2, 0.2, 0.2))
ctrl("deicer", "ODLADZ.", TOGGLE, "deice/on", M(-0.73, 1.50), color=(0.2, 0.25, 0.35))
# Grupy odladzaczy: rozdzielacz pompuje tylko włączone grupy (np. po
# przestrzeleniu gumy jednego skrzydła zostaje reszta).
for g, t, x in (("wing_L", "ODL. L SKRZ.", -0.80), ("wing_R", "ODL. P SKRZ.", -0.87), ("tail", "ODL. OGON", -0.94)):
    ctrl(f"deice_{g}", t, TOGGLE, f"deice/group_{g}", M(x, 1.50), color=(0.2, 0.25, 0.35))
# Panele boczne przy burtach (pionowa płyta obok fotela, w miejscu martwych
# przełączników modelu, CockpitModel.HIDDEN_PARTS). Układ samolotu wprost:
# lico płyty x = 0.847, górny rząd pod tarczami, dolny nad półką.
# Pilot: pompy booster i prądnice, ogrzewanie Pitota, reflektory, kombinezon.
# Drugi pilot: przetwornice, radiostacja dowodzenia, oświetlenie tablicy,
# kombinezon. HIST-TODO: rozmieszczenie wg AN 01-20EF-1 (B-17F).
SIDE_FACE_X = 0.835
# Rzędy 0.38 / 0.29: po podniesieniu foteli (Cockpit.SEAT_LIFT) dolny rząd
# 0.20 chował się w konsoli bocznej (test_cockpit_side_panels).
SIDE_ROW_Y = (0.38, 0.29)
SIDE_R = 0.018
ELEC = (0.35, 0.3, 0.1)


def side(sx, row, z):
    return (sx * SIDE_FACE_X, SIDE_ROW_Y[row], z)


# Pilot patrzy w lewo: przód jest po prawej, więc numery rosną ku przodowi
# (czytane od lewej: BOOST 1..4, PRĄDN 1..4).
for i in range(4):
    ctrl(f"booster_{i}", f"BOOST {i + 1}", TOGGLE, f"fuel/booster_{i + 1}", side(-1, 0, -2.455 - 0.045 * i), color=(0.2, 0.2, 0.2), r=SIDE_R)
    ctrl(f"generator_{i}", f"PRĄDN {i + 1}", TOGGLE, f"elec/gen_{i + 1}", side(-1, 0, -2.665 - 0.045 * i), color=ELEC, r=SIDE_R)
ctrl("pitot_heat", "GRZ. PITOTA", TOGGLE, "elec/pitot_heat", side(-1, 1, -2.56), color=ELEC, r=SIDE_R)
ctrl("landing_lights", "REFLEKTORY", TOGGLE, "elec/landing_lights", side(-1, 1, -2.68), color=ELEC, r=SIDE_R)
ctrl("suit_pilot", "KOMBINEZON", TOGGLE, "suit/pilot", side(-1, 1, -2.78), color=(0.5, 0.2, 0.1), r=SIDE_R)
ctrl("inverter", "PRZETW.", TOGGLE, "elec/inverter_main", side(1, 0, -2.80), color=ELEC, r=SIDE_R)
ctrl("inverter_spare", "PRZETW. ZAP.", TOGGLE, "elec/inverter_spare", side(1, 0, -2.72), color=ELEC, r=SIDE_R)
ctrl("command_radio", "RADIO", TOGGLE, "radio/command", side(1, 0, -2.62), color=(0.2, 0.25, 0.35), r=SIDE_R)
ctrl("panel_lights", "OŚW. TABLICY", TOGGLE, "elec/panel_lights", side(1, 0, -2.52), color=ELEC, r=SIDE_R)
ctrl("suit_copilot", "KOMBINEZON", TOGGLE, "suit/copilot", side(1, 1, -2.56), color=(0.5, 0.2, 0.1), r=SIDE_R)
ctrl("fuel_gauge_sel", "ZBIORNIK", KNOB, "fuel/gauge_select", M(-1.12, 1.42), lo=0, hi=3, steps=4, color=(0.08, 0.08, 0.08), r=0.03)
ctrl("gear", "PODWOZIE", TOGGLE, "gear_down", M(0.75, ROW), color=(0.6, 0.6, 0.6))
ctrl("flaps", "KLAPY", ROCKER, "flaps", M(0.85, ROW), rate=0.07, color=(0.6, 0.6, 0.6))
ctrl("parking_brake", "POSTOJ.", TOGGLE, "parking_brake", M(-0.45, 1.50), color=(0.6, 0.1, 0.1))
ctrl("tailwheel_lock", "KÓŁKO", TOGGLE, "tailwheel_lock", M(-0.38, 1.50))
ctrl("elevator_trim", "TRYM SW", KNOB, "elevator_trim", M(-0.27, 0.62, -0.30), lo=-1, hi=1, color=(0.08, 0.08, 0.08), r=0.06)
# Pulpit radiowy pod sufitem (R96 "Sufit", PilotRadio): położenie z węzła
# "<NAZWA>_Ruchomy" modelu (CockpitR94.CONTROL_NODES), tu tylko zapasowe.
OVH = (0.0, 1.5, -2.9)
RADIO_C = (0.08, 0.08, 0.08)
ctrl("adf_control", "RADIOKOMPAS: WYŁ/KOMP/ANT/RAMA", KNOB, "radio/adf_mode", OVH, lo=0, hi=3, steps=4, color=RADIO_C, r=0.012)
ctrl("adf_band", "RADIOKOMPAS: ZAKRES", KNOB, "radio/adf_band", OVH, lo=0, hi=2, steps=3, color=RADIO_C, r=0.012)
ctrl("adf_audio", "RADIOKOMPAS: GŁOŚNOŚĆ", KNOB, "radio/adf_audio", OVH, color=RADIO_C, r=0.012)
for i in range(3):
    ctrl(f"cmd_tune_{i + 1}", f"ODBIORNIK {i + 1}: STROJENIE", KNOB, f"radio/cmd_tune_{i + 1}", OVH, color=RADIO_C, r=0.012)
ctrl("cmd_cw", "ODBIORNIKI: CW (dudnienia)", KNOB, "radio/cmd_cw", OVH, steps=2, color=RADIO_C, r=0.012)
ctrl("cmd_mcw", "ODBIORNIKI: MCW (modulowane)", KNOB, "radio/cmd_mcw", OVH, steps=2, color=RADIO_C, r=0.012)
ctrl("cmd_receiver", "ODBIORNIKI DOWÓDCZE", KNOB, "radio/cmd_rx", OVH, steps=2, color=RADIO_C, r=0.012)
ctrl("cmd_volume", "ODBIORNIKI: GŁOŚNOŚĆ", KNOB, "radio/cmd_volume", OVH, color=RADIO_C, r=0.012)
ctrl("cmd_tel", "ODBIORNIKI: TEL. (słuchawki)", KNOB, "radio/cmd_tel", OVH, steps=2, color=RADIO_C, r=0.012)
Q_TOP, Q_Z = 0.355, -3.275

load_steps = 4 + len(subs)
out = [f'[gd_resource type="Resource" script_class="CockpitData" load_steps={load_steps} format=3]', "",
       '[ext_resource type="Script" path="res://data/schema/cockpit_data.gd" id="1_cd"]',
       '[ext_resource type="Script" path="res://data/schema/instrument_data.gd" id="2_in"]',
       '[ext_resource type="Script" path="res://data/schema/cockpit_control_data.gd" id="3_cc"]', ""]
out += [s + "\n" for s in subs]
out += ['[resource]', 'script = ExtResource("1_cd")',
        'instruments = Array[ExtResource("2_in")]([' + ", ".join(f'SubResource("{i}")' for i in inst_ids) + '])',
        'controls = Array[ExtResource("3_cc")]([' + ", ".join(f'SubResource("{i}")' for i in ctrl_ids) + '])',
        f'panel_center = {v3(M(0, 1.2, -1.55))}', 'panel_size = Vector3(1.74, 0.57, 0.05)',
        f'model_path = "{MODEL_PATH}"',
        f'pedestal_center = {v3((0, Q_TOP - 0.06, Q_Z))}', 'pedestal_size = Vector3(0.3, 0.12, 0.3)',
        'frames = PackedVector4Array(' + ", ".join(", ".join(fmt(v) for v in (f[0], f[1] + PANEL_DY, f[2], f[3])) for f in frames) + ')',
        'frame_colors = PackedColorArray(' + ", ".join(", ".join(fmt(v) for v in f[4]) + ", 1" for f in frames) + ')',
        'source = "Układ kokpitu samolotu testowego (tools/gen_cockpit.py). Rozmieszczenie uproszczone, HIST-TODO: układ tablicy B-17F."',
        'hist_todo = PackedStringArray("Rozmieszczenie przyrządów i dźwigni według zdjęć tablicy B-17F")', ""]
with open(os.path.join(ROOT, "data/aircraft/testbox/cockpit.tres"), "w") as f:
    f.write("\n".join(out))
print(len(inst_ids), "przyrządów,", len(ctrl_ids), "elementów")
