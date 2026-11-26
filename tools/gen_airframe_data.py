#!/usr/bin/env python3
"""Generuje płatowiec do uszkodzeń i awionikę samolotu testowego (B-17F):
data/aircraft/testbox/airframe.tres i avionics.tres (docs/AIRFRAME.md).

Geometria z paneli FDM (gen_m1_data.py): skrzydło 4 pasy na stronę,
usterzenie, kadłub w sekcjach. Wszystko w układzie samolotu, niezależnie
od siatki modelu. Liczby wytrzymałościowe i momenty zawiasowe: HIST-TODO.

Uruchom z katalogu repo: python3 tools/gen_airframe_data.py
"""
import math
import os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT_AIRFRAME = os.path.join(ROOT, "data/aircraft/testbox/airframe.tres")
OUT_AVIONICS = os.path.join(ROOT, "data/aircraft/testbox/avionics.tres")

SCRIPTS = {
    "AirframeData": "airframe_data",
    "SkinPanelData": "skin_panel_data",
    "StructureMemberData": "structure_member_data",
    "ControlChannelData": "control_channel_data",
    "FlapSystemData": "flap_system_data",
    "AvionicsData": "avionics_data",
}

# Materiały (SkinPanelData.Material).
DURAL, FABRIC, GLASS, PLEXI, ARMOR = range(5)
# StructureMemberData.Kind
SPAR_FRONT, SPAR_REAR, LONGERON, STAB_SPAR, FIN_SPAR = range(5)
# ControlChannelData.Kind
AILERON, ELEVATOR, RUDDER, TAB = range(4)


class SN(str):
    pass


class PSA(list):
    pass


class PV3(list):
    """PackedVector3Array."""


class V2(tuple):
    pass


class Obj:
    def __init__(self, cls, **fields):
        self.cls = cls
        self.fields = fields


def num(x):
    return "%.6g" % x


def lit(v, subs):
    if isinstance(v, Obj):
        return 'SubResource("%s")' % emit(v, subs)
    if isinstance(v, SN):
        return '&"%s"' % v
    if isinstance(v, bool):
        return "true" if v else "false"
    if isinstance(v, int):
        return str(v)
    if isinstance(v, float):
        return num(v)
    if isinstance(v, str):
        return '"%s"' % v.replace('"', '\\"')
    if isinstance(v, V2):
        return "Vector2(%s)" % ", ".join(num(float(x)) for x in v)
    if isinstance(v, tuple):
        return "Vector3(%s)" % ", ".join(num(float(x)) for x in v)
    if isinstance(v, PSA):
        return "PackedStringArray(%s)" % ", ".join(lit(x, subs) for x in v)
    if isinstance(v, PV3):
        return "PackedVector3Array(%s)" % ", ".join(num(float(c)) for p in v for c in p)
    if isinstance(v, list):
        if v and isinstance(v[0], Obj):
            return 'Array[ExtResource("%s")]([%s])' % (v[0].cls, ", ".join(lit(x, subs) for x in v))
        return "[%s]" % ", ".join(lit(x, subs) for x in v)
    raise TypeError(v)


def emit(o, subs):
    if id(o) in subs["ids"]:
        return subs["ids"][id(o)]
    body = ['script = ExtResource("%s")' % o.cls]
    for k, v in o.fields.items():
        body.append("%s = %s" % (k, lit(v, subs)))
    rid = "%s_%d" % (o.cls, len(subs["ids"]))
    subs["ids"][id(o)] = rid
    subs["out"].append('[sub_resource type="Resource" id="%s"]\n%s\n' % (rid, "\n".join(body)))
    return rid


def write(root, path):
    subs = {"ids": {}, "out": []}
    body = ['script = ExtResource("%s")' % root.cls]
    for k, v in root.fields.items():
        body.append("%s = %s" % (k, lit(v, subs)))
    used = {root.cls} | {o.split("_")[0] for o in subs["ids"].values()}
    ext = ['[ext_resource type="Script" path="res://data/schema/airframe/%s.gd" id="%s"]' % (f, c)
           for c, f in SCRIPTS.items() if c in used]
    n = len(ext) + len(subs["out"]) + 1
    text = '[gd_resource type="Resource" script_class="%s" load_steps=%d format=3]\n\n' % (root.cls, n)
    text += "\n".join(ext) + "\n\n" + "\n".join(subs["out"]) + "\n[resource]\n" + "\n".join(body) + "\n"
    with open(path, "w") as f:
        f.write(text)


def add(a, b):
    return tuple(x + y for x, y in zip(a, b))


def scale(a, k):
    return tuple(x * k for x in a)


def norm(a):
    length = math.sqrt(sum(x * x for x in a))
    return tuple(x / length for x in a)


# --- Geometria FDM (jak w gen_m1_data.py / aircraft.tres) ---------------------
# (nazwa, x środka, y, cięciwa, rozpiętość, ster) — punkt 1/4 cięciwy z = 0.1.
SEMI = 3.95
WING = [(1, 1.975, 0.15544, 5.6), (2, 5.925, 0.46631, 4.7), (3, 9.875, 0.77718, 3.8), (4, 13.825, 1.08805, 2.9)]
AILERON_PANELS = (3, 4)
FLAP_PANELS = (1, 2)
Z_QC = 0.1
MTOW_KG = 29700.0
G = 9.80665
# Obciążenie niszczące: +3,67 g × 1,5 (HIST-TODO: B-17F, kategoria bombowca).
ULTIMATE_G = 3.67 * 1.5


# Obrys skrzydła modelu R76 użytkownika (tools/import_r76_exterior.py) w środku
# każdego panelu: krawędź natarcia, spływu i (dół, góra) w pasach przód/środek/tył.
# Poszycie do trafień idzie za bryłą (dziury DamageView trafiają w siatkę),
# aerodynamika (panele FDM w gen_m1_data.py) bez zmian.
VIS_WING = {1: (-1.35, 4.10, ((-0.39, 0.44), (-0.30, 0.42), (-0.11, 0.14))),
            2: (-0.90, 4.05, ((-0.10, 0.59), (-0.02, 0.57), (0.13, 0.33))),
            3: (-0.20, 4.05, ((0.21, 0.75), (0.28, 0.74), (0.39, 0.55))),
            4: (0.65, 4.05, ((0.53, 0.89), (0.57, 0.88), (0.64, 0.76)))}


def wing_skin(side):
    """Panele poszycia skrzydła: góra/dół × przód/środek/tył cięciwy."""
    sx = -1.0 if side == "L" else 1.0
    out = []
    nrm_up = norm((0.07846 * -sx, 0.99692, 0.0))
    for k, x, y, _ in WING:
        name = "wing_%s%d" % (side, k)
        le, te, ys = VIS_WING[k]
        c = te - le
        bands = [("front", 0.0, 0.4, True), ("mid", 0.4, 0.75, False), ("rear", 0.75, 1.0, False)]
        for bi, (band, f0, f1, is_le) in enumerate(bands):
            zc = le + c * 0.5 * (f0 + f1)
            length = c * (f1 - f0)
            mat = DURAL
            zone = "wing_%s" % ("L" if sx < 0 else "R") + ("_inner" if k <= 2 else "_outer")
            if band == "rear" and k in AILERON_PANELS:
                mat = FABRIC  # lotki kryte płótnem
            for upper in (True, False):
                yy = ys[bi][1] if upper else ys[bi][0]
                n = nrm_up if upper else scale(nrm_up, -1.0)
                out.append(Obj("SkinPanelData", id=SN("%s_%s_%s" % (name, "up" if upper else "lo", band)),
                               center=(sx * x, yy, zc), normal=n, u_axis=(1.0, 0.0, 0.0), size=V2((SEMI, length)),
                               material=mat, thickness_mm=0.8 if mat == DURAL else 0.4, aero_panel=SN(name),
                               upper=upper, leading_edge=is_le, zone=SN(zone), tear_n=9000.0 if mat == DURAL else 2500.0))
    return out


def tail_skin():
    out = []
    for side, sx in (("L", -1.0), ("R", 1.0)):
        for upper in (True, False):
            for band, z0, z1, mat in (("fixed", 11.0, 12.75, DURAL), ("elevator", 12.75, 13.95, FABRIC)):
                out.append(Obj("SkinPanelData", id=SN("htail_%s_%s_%s" % (side, "up" if upper else "lo", band)),
                               center=(sx * 3.2, 0.33 + (0.1 if upper else -0.1), 0.5 * (z0 + z1)),
                               normal=(0.0, 1.0 if upper else -1.0, 0.0), u_axis=(1.0, 0.0, 0.0),
                               size=V2((5.4, z1 - z0)), material=mat, thickness_mm=0.6 if mat == DURAL else 0.4,
                               aero_panel=SN("htail_" + side), upper=upper, zone=SN("tail"),
                               tear_n=7000.0 if mat == DURAL else 2000.0))
    for side, sx in (("L", -1.0), ("R", 1.0)):
        for band, z0, z1, mat in (("fin", 11.0, 14.0, DURAL), ("rudder", 14.0, 15.2, FABRIC)):  # R80
            out.append(Obj("SkinPanelData", id=SN("vtail_%s_%s" % (side, band)),
                           center=(sx * 0.12, 2.5, 0.5 * (z0 + z1)), normal=(sx, 0.0, 0.0), u_axis=(0.0, 0.0, 1.0),
                           size=V2((z1 - z0, 3.2)), material=mat, thickness_mm=0.6 if mat == DURAL else 0.4,
                           aero_panel=SN("vtail"), upper=sx > 0, zone=SN("tail"),
                           tear_n=7000.0 if mat == DURAL else 2000.0))
    return out


# Kadłub: sekcje (strefa, z0, z1, półszerokość, góra, dół, materiał boków).
# Granice wg kadłuba użytkownika R75 (gen_m1_data.py: grodzie S4 -1.13,
# S5 2.28 (komora R81), radio/burty 3.93, koniec części burtowej 8.8).
FUSELAGE = [
    ("nose", -7.2, -5.9, 0.85, 0.55, -0.9, PLEXI),
    ("cockpit", -5.9, -1.13, 1.15, 1.35, -1.25, DURAL),
    ("bomb_bay", -1.13, 2.28, 1.25, 1.4, -1.35, DURAL),
    ("radio_room", 2.28, 3.93, 1.2, 1.3, -1.3, DURAL),
    ("waist", 3.93, 8.8, 1.1, 1.1, -1.1, DURAL),
    ("tail", 8.8, 15.6, 0.6, 0.6, -0.75, DURAL),
]
# Kokpit w kadłubie R75 przesunięty względem dawnego układu (CockpitModel
# na tablicy R75): wiatrochron, pancerz foteli, kolumny sterów i przewody
# pitota przesuwane o ten wektor.
COCKPIT_SHIFT = (0.0, -0.045, 1.985)


def cs(p):
    return tuple(a + b for a, b in zip(p, COCKPIT_SHIFT))


def fuselage_skin():
    out = []
    for zone, z0, z1, hw, top, bot, mat in FUSELAGE:
        zc = 0.5 * (z0 + z1)
        ln = z1 - z0
        h = top - bot
        yc = 0.5 * (top + bot)
        for sx, sname in ((-1.0, "L"), (1.0, "R")):
            out.append(Obj("SkinPanelData", id=SN("fus_%s_%s" % (zone, sname)), center=(sx * hw, yc, zc),
                           normal=(sx, 0.0, 0.0), u_axis=(0.0, 0.0, 1.0), size=V2((ln, h)), material=mat,
                           thickness_mm=1.0 if mat == DURAL else 6.0, zone=SN(zone), tear_n=12000.0))
        out.append(Obj("SkinPanelData", id=SN("fus_%s_top" % zone), center=(0.0, top, zc), normal=(0.0, 1.0, 0.0),
                       u_axis=(1.0, 0.0, 0.0), size=V2((2.0 * hw, ln)), material=mat if zone != "cockpit" else DURAL,
                       thickness_mm=1.0 if mat == DURAL else 6.0, zone=SN(zone), tear_n=12000.0))
        out.append(Obj("SkinPanelData", id=SN("fus_%s_bottom" % zone), center=(0.0, bot, zc), normal=(0.0, -1.0, 0.0),
                       u_axis=(1.0, 0.0, 0.0), size=V2((2.0 * hw, ln)), material=mat,
                       thickness_mm=1.0 if mat == DURAL else 6.0, zone=SN(zone), tear_n=12000.0))
    # Nos z pleksi (czoło) i wiatrochron kokpitu (szkło).
    out.append(Obj("SkinPanelData", id=SN("nose_front"), center=(0.0, -0.2, -7.25), normal=(0.0, 0.0, -1.0),
                   u_axis=(1.0, 0.0, 0.0), size=V2((1.5, 1.3)), material=PLEXI, thickness_mm=6.0, zone=SN("nose"), tear_n=5000.0))
    for sx, sname in ((-1.0, "L"), (1.0, "R")):
        out.append(Obj("SkinPanelData", id=SN("windshield_%s" % sname), center=cs((sx * 0.45, 1.05, -5.85)),
                       normal=norm((0.0, 0.55, -1.0)), u_axis=(1.0, 0.0, 0.0), size=V2((0.85, 0.6)), material=GLASS,
                       thickness_mm=8.0, zone=SN("cockpit"), tear_n=8000.0))
    # Pancerz za fotelami pilotów (HIST-TODO: grubość, kształt B-17F).
    for sx, sname in ((-1.0, "L"), (1.0, "R")):
        out.append(Obj("SkinPanelData", id=SN("armor_seat_%s" % sname), center=cs((sx * 0.45, 0.2, -4.55)),
                       normal=(0.0, 0.0, 1.0), u_axis=(1.0, 0.0, 0.0), size=V2((0.55, 0.85)), material=ARMOR,
                       thickness_mm=9.5, zone=SN("cockpit"), tear_n=1.0e9))
    return out


def panel_lift_1g():
    """Siła nośna paneli skrzydła przy 1 g (rozkład ∝ cięciwa × rozpiętość)."""
    total = sum(c * SEMI for _, _, _, c in WING) * 2.0
    return {k: MTOW_KG * G * (c * SEMI) / total for k, _, _, c in WING}


def wing_members(side):
    sx = -1.0 if side == "L" else 1.0
    lift = panel_lift_1g()
    out = []
    # Przekroje: nasada przy kadłubie i granice pasów.
    stations = [1.1, SEMI, 2 * SEMI, 3 * SEMI]
    for i, st in enumerate(stations):
        k = i + 1
        _, x, y, c = WING[i]
        outboard = [kk for kk, xx, _, _ in WING if xx > st]
        m1 = sum(lift[kk] * (WING[kk - 1][1] - st) for kk in outboard)
        allowable = max(m1 * ULTIMATE_G, 50000.0)
        x_end = (i + 1) * SEMI
        y0 = 0.15544 + (st - 1.975) * 0.0787
        y1 = 0.15544 + (x_end - 1.975) * 0.0787
        for kind, frac, share, nm in ((SPAR_FRONT, 0.2, 0.6, "front"), (SPAR_REAR, 0.6, 0.4, "rear")):
            le, te, _ = VIS_WING[k]
            z = le + frac * (te - le)  # dźwigary w obrysie skrzydła R76
            out.append(Obj("StructureMemberData", id=SN("spar_%s_%s%d" % (nm, side, k)), kind=kind,
                           section=SN("wing_%s%d" % (side, k)), **{"from": (sx * st, y0, z)}, to=(sx * x_end, y1, z),
                           radius_m=0.1 if k <= 2 else 0.07, share=share, station=(sx * st, y0, Z_QC),
                           bending_axis=(0.0, 0.0, -1.0 if sx > 0 else 1.0), allowable_nm=allowable,
                           outboard_panels=PSA(["wing_%s%d" % (side, kk) for kk in outboard]),
                           toughness_j=90000.0 if k <= 2 else 50000.0))
    return out


def tail_members():
    out = []
    q_max = 0.5 * 1.0 * 134.0 ** 2  # ~300 mph przy ziemi
    for side, sx in (("L", -1.0), ("R", 1.0)):
        m = 15.4 * 1.0 * q_max * 3.0 * 1.5
        out.append(Obj("StructureMemberData", id=SN("stab_spar_%s" % side), kind=STAB_SPAR, section=SN("htail_%s" % side),
                       **{"from": (sx * 0.5, 0.33, 12.2)}, to=(sx * 5.9, 0.4, 12.9), radius_m=0.06, share=1.0,
                       station=(sx * 0.4, 0.6, 11.7), bending_axis=(0.0, 0.0, -1.0 if sx > 0 else 1.0),
                       allowable_nm=m, outboard_panels=PSA(["htail_" + side]), toughness_j=40000.0))
    out.append(Obj("StructureMemberData", id=SN("fin_spar"), kind=FIN_SPAR, section=SN("vtail"),
                   **{"from": (0.0, 1.0, 13.0)}, to=(0.0, 3.9, 13.9), radius_m=0.06, share=1.0,
                   station=(0.0, 0.9, 12.2), bending_axis=(0.0, 0.0, 1.0), allowable_nm=13.6 * q_max * 2.0 * 1.5,
                   outboard_panels=PSA(["vtail"]), toughness_j=40000.0))
    # Podłużnice kadłuba za stanowiskami burtowymi: przekrój przed ogonem.
    for i, (x, y) in enumerate(((-0.9, 0.9), (0.9, 0.9), (-0.9, -0.9), (0.9, -0.9))):
        out.append(Obj("StructureMemberData", id=SN("longeron_%d" % i), kind=LONGERON, section=SN("fuselage_tail"),
                       **{"from": (x, y, 5.0)}, to=(x * 0.6, y * 0.6, 12.0), radius_m=0.05, share=0.25,
                       station=(0.0, 0.0, 9.0), bending_axis=(1.0, 0.0, 0.0), allowable_nm=30.8 * q_max * 2.7 * 1.5,
                       outboard_panels=PSA(["htail_L", "htail_R", "vtail"]), toughness_j=30000.0))
    return out


def cable_route(start, end_points, dx=0.0):
    pts = [add(start, (dx, 0.0, 0.0)), add(cs((0.0, -0.9, -4.6)), (dx, 0.0, 0.0))]
    pts += [add(p, (dx, 0.0, 0.0)) for p in end_points]
    return PV3(pts)


def channels():
    out = []
    # Lotki: wolant -> podłoga -> tylny dźwigar -> lotki (jedna pętla L-P).
    ail_l = [(-1.1, -0.2, 2.0), (-7.9, 0.45, 2.0), (-12.5, 0.85, 1.4)]
    ail_r = [(1.1, -0.2, 2.0), (7.9, 0.45, 2.0), (12.5, 0.85, 1.4)]
    out.append(Obj("ControlChannelData", id=SN("aileron"), kind=AILERON,
                   surfaces=PSA(["wing_L3", "wing_L4", "wing_R3", "wing_R4"]),
                   run_pos=cable_route(cs((-0.45, -0.3, -5.25)), ail_l, 0.03), run_neg=cable_route(cs((-0.45, -0.3, -5.25)), ail_r, -0.03),
                   tab=SN("aileron_tab"), ch_alpha=-0.0025, ch_delta=-0.0055, ch_tab=-0.0035, chord_m=0.85, area_m2=3.4,
                   hinge_points=PV3([(-10.0, 0.8, 2.1), (-13.5, 1.05, 1.6), (10.0, 0.8, 2.1), (13.5, 1.05, 1.6)]),
                   force_per_nm=0.03))
    tail_run = [(0.0, -0.95, 2.0), (0.0, -0.8, 8.0), (0.0, -0.3, 11.5)]
    out.append(Obj("ControlChannelData", id=SN("elevator"), kind=ELEVATOR, surfaces=PSA(["htail_L", "htail_R"]),
                   run_pos=cable_route(cs((-0.45, -0.3, -5.25)), tail_run, 0.05),
                   run_neg=cable_route(cs((-0.45, -0.3, -5.25)), tail_run, -0.05),
                   tab=SN("elevator_tab"), ch_alpha=-0.003, ch_delta=-0.006, ch_tab=-0.004, chord_m=0.95, area_m2=6.3,
                   hinge_points=PV3([(-2.5, 0.6, 11.9), (2.5, 0.6, 11.9)]), force_per_nm=0.015))
    rud_run = [(0.0, -0.95, 2.0), (0.0, -0.6, 8.0), (0.0, 1.0, 12.4)]
    out.append(Obj("ControlChannelData", id=SN("rudder"), kind=RUDDER, surfaces=PSA(["vtail"]),
                   run_pos=cable_route(cs((-0.45, -0.9, -5.3)), rud_run, 0.08),
                   run_neg=cable_route(cs((-0.45, -0.9, -5.3)), rud_run, -0.08),
                   tab=SN("rudder_tab"), ch_alpha=-0.003, ch_delta=-0.006, ch_tab=-0.004, chord_m=1.4, area_m2=5.6,
                   hinge_points=PV3([(0.0, 1.5, 12.5), (0.0, 3.5, 12.9)]), force_per_nm=0.02))
    # Klapki trymu: koła trymu przy postumencie, linki do sterów.
    for name, end, dx in (("elevator_tab", (0.0, -0.3, 12.6), 0.1), ("rudder_tab", (0.0, 1.5, 13.7), 0.12),
                          ("aileron_tab", (-12.0, 0.8, 2.0), 0.0)):
        route_end = [(0.0, -0.95, 2.0), end] if name != "aileron_tab" else [(-1.1, -0.2, 2.1), end]
        out.append(Obj("ControlChannelData", id=SN(name), kind=TAB,
                       run_pos=cable_route((-0.2, 0.0, -4.6), route_end, dx), run_neg=cable_route((-0.2, 0.0, -4.6), route_end, dx + 0.02),
                       ch_alpha=0.0, ch_delta=0.0, ch_tab=0.0, tab_max_deg=15.0, chord_m=0.2, area_m2=0.4))
    return out


def flaps():
    z_rear = Z_QC + 0.6 * 5.6
    return Obj("FlapSystemData", panels_left=PSA(["wing_L1", "wing_L2"]), panels_right=PSA(["wing_R1", "wing_R2"]),
               motor_position=(0.0, -0.4, z_rear),
               tube_left=PV3([(0.0, -0.4, z_rear), (-3.9, 0.2, 0.1 + 0.6 * 5.1), (-7.8, 0.45, 0.1 + 0.6 * 4.5)]),
               tube_right=PV3([(0.0, -0.4, z_rear), (3.9, 0.2, 0.1 + 0.6 * 5.1), (7.8, 0.45, 0.1 + 0.6 * 4.5)]),
               jack_left=(-3.9, 0.15, 0.1 + 0.7 * 5.1), jack_right=(3.9, 0.15, 0.1 + 0.7 * 5.1))


def airframe():
    return Obj("AirframeData",
               skin=wing_skin("L") + wing_skin("R") + tail_skin() + fuselage_skin(),
               members=wing_members("L") + wing_members("R") + tail_members(),
               channels=channels(), flaps=flaps(),
               source="Płatowiec B-17F do uszkodzeń (docs/AIRFRAME.md), generowany przez tools/gen_airframe_data.py. "
                      "Geometria z paneli FDM; wytrzymałość z +3,67 g × 1,5 przy MTOW.",
               hist_todo=PSA(["wytrzymałość dźwigarów i podłużnic B-17F", "momenty zawiasowe sterów (Ch_alpha, Ch_delta, Ch_tab)",
                              "na których sterach są klapki trymu (lotka lewa?)", "położenie silnika i wału klap, korba awaryjna",
                              "grubości poszycia i pancerza", "nadajnik wskaźnika klap (strona)"]))


def avionics():
    return Obj("AvionicsData",
               pitot_position=(-0.95, -0.55, -6.9),
               static_positions=PV3([(-1.0, 0.05, -6.2), (1.0, 0.05, -6.2)]),
               pitot_line_route=PV3([(-0.95, -0.55, -6.9), (-0.7, -0.3, -6.2), cs((-0.45, 0.25, -5.5))]),
               static_line_route=PV3([(-1.0, 0.05, -6.2), (-0.6, 0.1, -5.8), cs((-0.45, 0.25, -5.5))]),
               vacuum_line_route=PV3([(-3.16, -0.4, -3.0), cs((-0.6, 0.1, -4.9)), cs((-0.4, 0.3, -5.45)), cs((0.6, 0.1, -4.9)), (3.16, -0.4, -3.0)]),
               source="Awionika B-17F (docs/AIRFRAME.md), generowana przez tools/gen_airframe_data.py.",
               hist_todo=PSA(["położenie głowicy Pitota i portów statycznych B-17F", "które żyroskopy są pneumatyczne (zakrętomierz)",
                              "czasy rozpędzania/wybiegu żyroskopów AN 5735/5736", "granice wywrócenia horyzontu"]))


def main():
    write(airframe(), OUT_AIRFRAME)
    write(avionics(), OUT_AVIONICS)
    print("zapisano", os.path.relpath(OUT_AIRFRAME, ROOT), os.path.relpath(OUT_AVIONICS, ROOT))


if __name__ == "__main__":
    main()
