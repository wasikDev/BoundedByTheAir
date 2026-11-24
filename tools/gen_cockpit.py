#!/usr/bin/env python3
"""Generuje układ kokpitu samolotu testowego (data/aircraft/testbox/cockpit.tres):
przyrządy na tablicy przed pilotami i elementy sterujące na pulpicie.
Układ uproszczony względem B-17G (grupy jak w oryginale: pilot - przyrządy
lotu, środek - silniki, drugi pilot - temperatury, paliwo, klapy, podwozie).
Uruchom z katalogu repo: python3 tools/gen_cockpit.py
"""
import os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PANEL_Z = -5.44
# Tablica podniesiona do wysokości oczu pilota (oko ~0.98 m, górna krawędź
# tablicy ~0.72 m w układzie samolotu); współrzędne y poniżej są względem
# dawnego środka tablicy, przesunięcie dodaje PANEL_DY.
PANEL_DY = 0.26
SRC = 'source = "Układ kokpitu M2d: uproszczony, grupy przyrządów jak w B-17G."'


def fmt(v):
    return ("%.4f" % v).rstrip("0").rstrip(".") if v != int(v) else "%d" % v


def v3(v):
    return "Vector3(" + ", ".join(fmt(x) for x in v) + ")"


def arr(vals):
    return "PackedFloat32Array(" + ", ".join(fmt(v) for v in vals) + ")"


subs, inst_ids, ctrl_ids = [], [], []


def inst(name, title, source, x, y, style=0, r=0.045, lo=0.0, hi=1.0, a0=-135, a1=135, labels=(), per_rev=(), red=None, color=None, z=None, facing=None):
    iid = "I_" + name.replace("/", "_")
    inst_ids.append(iid)
    lines = [f'[sub_resource type="Resource" id="{iid}"]', 'script = ExtResource("2_in")', f'name = &"{name}"',
             f'title = "{title}"', f'style = {style}', f'reading = &"{source}"', f'position = {v3((x, y + PANEL_DY, PANEL_Z) if z is None else (x, y, z))}',
             f'radius_m = {fmt(r)}', f'min_value = {fmt(lo)}', f'max_value = {fmt(hi)}', f'angle_min_deg = {fmt(a0)}',
             f'angle_max_deg = {fmt(a1)}', f'labels = {arr(labels)}', f'per_rev = {arr(per_rev)}', SRC]
    if red is not None:
        lines.append(f'red_from = {fmt(red)}')
    if facing is not None:
        lines.append(f'facing = {v3(facing)}')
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
LEVER, TOGGLE, BUTTON, KNOB, ROCKER = 0, 1, 2, 3, 4

# Pilot: przyrządy lotu
inst("ias", "MPH", "ias_mph", -0.74, 0.22, r=0.05, lo=0, hi=400, a0=-150, a1=180, labels=(50, 100, 150, 200, 250, 300, 350))
inst("attitude", "", "pitch_deg", -0.62, 0.22, style=ATT, r=0.05)
inst("altimeter", "FT", "alt_ft", -0.50, 0.22, style=WRAP, r=0.05, per_rev=(1000, 10000))
inst("turn", "TURN", "turn_rate", -0.74, 0.10, style=TURN, r=0.05)
inst("heading", "HDG", "heading_deg", -0.62, 0.10, style=WRAP, r=0.05, per_rev=(360,))
inst("vsi", "100 FT/MIN", "vsi_fpm", -0.50, 0.10, r=0.05, lo=-2000, hi=2000, a0=-170, a1=170, labels=(-2000, -1000, 0, 1000, 2000))
# Środek-prawo (jak w B-17G): ramka z doładowaniem i obrotami 2 x 4
# (górny rząd MAP 1-2 | RPM 1-2, dolny MAP 3-4 | RPM 3-4), obok temperatury.
frames = []
for i in range(4):
    row, col = divmod(i, 2)
    y = 0.255 - 0.11 * row
    inst(f"map/{i}", f"IN HG {i + 1}", f"map/{i}", 0.02 + 0.1 * col, y, r=0.046, lo=10, hi=75, a0=-135, a1=135, labels=(10, 30, 50, 70), red=46)
    inst(f"rpm/{i}", f"RPM {i + 1}", f"rpm/{i}", 0.24 + 0.1 * col, y, r=0.046, lo=0, hi=3500, a0=-135, a1=135, labels=(0, 1000, 2000, 3000), red=2500)
    inst(f"cht/{i}", f"CHT {i + 1}", f"cht/{i}", 0.46 + 0.075 * col, y + 0.005, r=0.034, lo=0, hi=350, a0=-135, a1=135, labels=(0, 100, 200, 300), red=260)
    inst(f"oil/{i}", f"OIL {i + 1}", f"oil/{i}", 0.64 + 0.075 * col, y + 0.005, r=0.034, lo=-50, hi=150, a0=-135, a1=135, labels=(-50, 0, 50, 100, 150), red=95)
    inst(f"oil_psi/{i}", f"PSI {i + 1}", f"oil_psi/{i}", 0.46 + 0.075 * i, 0.03, r=0.03, lo=0, hi=200, a0=-135, a1=135, labels=(0, 100, 200))
frames += [(0.07, 0.2, 0.21, 0.225, (0.88, 0.88, 0.84)), (0.29, 0.2, 0.21, 0.225, (0.85, 0.12, 0.1)),
           (0.4975 + 0.0, 0.205, 0.155, 0.2, (0.8, 0.7, 0.15)), (0.6775, 0.205, 0.155, 0.2, (0.8, 0.7, 0.15))]
# Drugi pilot: paliwo, klapy, podwozie
inst("fuel", "GAL", "fuel_gal", 0.79, 0.24, r=0.04, lo=0, hi=3000, a0=-135, a1=135, labels=(0, 1000, 2000, 3000))
inst("flaps", "FLAPS %", "flaps_pct", 0.79, 0.13, r=0.04, lo=0, hi=100, a0=-90, a1=90, labels=(0, 50, 100))
inst("gear_down", "DOWN", "gear_down_lamp", 0.88, 0.25, style=LAMP, r=0.01, color=(0.1, 1, 0.2))
inst("gear_moving", "TRANS", "gear_moving_lamp", 0.88, 0.2, style=LAMP, r=0.01, color=(1, 0.6, 0.1))
inst("gear_up", "UP", "gear_up_lamp", 0.88, 0.15, style=LAMP, r=0.01, color=(1, 0.15, 0.1))
# Panel gaśnic nad wiatrochronem (podwieszony pod górną ramą, pochylony
# do pilotów): termometr powietrza i podciśnienie (żyroskopy).
OVER = dict(facing=(0, -0.35, 1))
inst("fat", "FREE AIR °C", "fat_c", -0.075, 1.112, r=0.036, lo=-50, hi=50, a0=-135, a1=135, labels=(-50, -25, 0, 25, 50), z=-5.118, **OVER)
inst("suction", "SUCTION", "suction_inhg", 0.075, 1.112, r=0.036, lo=0, hi=10, a0=-135, a1=135, labels=(0, 5, 10), red=5.5, z=-5.118, **OVER)


def P(x, y, dz=0.01):
    """Element na tablicy (y względem dawnego środka tablicy)."""
    return (x, y + PANEL_DY, PANEL_Z + dz)


# Pulpit (pedestał) między pilotami, jak w B-17G: wyższy stopień z 4
# przepustnicami, niższy z dźwigniami obrotów (lewo) i mieszanki (prawo),
# pokrętło turbo z tyłu niższego stopnia, trymer steru wysokości z lewej.
# Do przodu (-z) = więcej. Wymiary pulpitu: pedestal_* poniżej.
Q_TOP, Q_Z = 0.40, -5.26     # górny stopień: wierzch i środek
L_TOP, L_Z = 0.30, -5.0      # dolny stopień
for i in range(4):
    ctrl(f"throttle_{i}", f"GAZ {i + 1}", LEVER, f"throttle/{i}", (-0.075 + 0.05 * i, Q_TOP + 0.075, Q_Z), travel=0.12, r=0.02)
    ctrl(f"prop_{i}", f"OBR {i + 1}", LEVER, f"prop_lever/{i}", (-0.165 + 0.04 * i, L_TOP + 0.06, L_Z), travel=0.08, color=(0.5, 0.08, 0.06), r=0.017)
    ctrl(f"mixture_{i}", f"MIESZ {i + 1}", LEVER, f"mixture/{i}", (0.045 + 0.04 * i, L_TOP + 0.06, L_Z), travel=0.08, lo=0, hi=2, steps=3, color=(0.75, 0.6, 0.1), r=0.017)
# Dolny rząd tablicy: iskrowniki, rozruszniki, osłony silnika; chorągiewkowanie u góry.
for i in range(4):
    ctrl(f"ignition_{i}", f"ISKR {i + 1}", TOGGLE, f"ignition/{i}", P(-0.88 + 0.045 * i, -0.07))
    ctrl(f"starter_{i}", f"START {i + 1}", BUTTON, f"starter/{i}", P(-0.66 + 0.045 * i, -0.07), color=(0.1, 0.1, 0.4))
    ctrl(f"feather_{i}", f"CHOR {i + 1}", TOGGLE, f"feather/{i}", P(-0.27 + 0.055 * i, 0.30), color=(0.7, 0.05, 0.05))
    ctrl(f"cowl_{i}", f"OSŁ {i + 1}", TOGGLE, f"cowl_flaps/{i}", P(0.46 + 0.045 * i, -0.07))
ctrl("boost", "TURBO", KNOB, "boost", (0.0, L_TOP - 0.03, L_Z + 0.115), lo=0, hi=10, color=(0.55, 0.55, 0.5))
ctrl("gear", "PODWOZIE", TOGGLE, "gear_down", P(0.80, -0.07), color=(0.6, 0.6, 0.6))
ctrl("flaps", "KLAPY", ROCKER, "flaps", P(0.88, -0.07), rate=0.07, color=(0.6, 0.6, 0.6))
ctrl("parking_brake", "POSTOJ.", TOGGLE, "parking_brake", P(-0.86, 0.20), color=(0.6, 0.1, 0.1))
ctrl("tailwheel_lock", "KÓŁKO", TOGGLE, "tailwheel_lock", P(-0.80, 0.20))
ctrl("elevator_trim", "TRYM SW", KNOB, "elevator_trim", (-0.205, 0.16, -5.12), lo=-1, hi=1, color=(0.3, 0.2, 0.1), r=0.03)

load_steps = 4 + len(subs)
out = [f'[gd_resource type="Resource" script_class="CockpitData" load_steps={load_steps} format=3]', "",
       '[ext_resource type="Script" path="res://data/schema/cockpit_data.gd" id="1_cd"]',
       '[ext_resource type="Script" path="res://data/schema/instrument_data.gd" id="2_in"]',
       '[ext_resource type="Script" path="res://data/schema/cockpit_control_data.gd" id="3_cc"]', ""]
out += [s + "\n" for s in subs]
out += ['[resource]', 'script = ExtResource("1_cd")',
        'instruments = Array[ExtResource("2_in")]([' + ", ".join(f'SubResource("{i}")' for i in inst_ids) + '])',
        'controls = Array[ExtResource("3_cc")]([' + ", ".join(f'SubResource("{i}")' for i in ctrl_ids) + '])',
        f'panel_center = {v3((0, 0.4, PANEL_Z - 0.03))}', 'panel_size = Vector3(1.8, 0.6, 0.05)',
        f'pedestal_center = {v3((0, Q_TOP - 0.06, Q_Z))}', 'pedestal_size = Vector3(0.3, 0.12, 0.3)',
        'frames = PackedVector4Array(' + ", ".join(", ".join(fmt(v) for v in (f[0], f[1] + PANEL_DY, f[2], f[3])) for f in frames) + ')',
        'frame_colors = PackedColorArray(' + ", ".join(", ".join(fmt(v) for v in f[4]) + ", 1" for f in frames) + ')',
        'source = "Układ kokpitu samolotu testowego (tools/gen_cockpit.py). Rozmieszczenie uproszczone, HIST-TODO: układ tablicy B-17G."',
        'hist_todo = PackedStringArray("Rozmieszczenie przyrządów i dźwigni według zdjęć tablicy B-17G")', ""]
with open(os.path.join(ROOT, "data/aircraft/testbox/cockpit.tres"), "w") as f:
    f.write("\n".join(out))
print(len(inst_ids), "przyrządów,", len(ctrl_ids), "elementów")
