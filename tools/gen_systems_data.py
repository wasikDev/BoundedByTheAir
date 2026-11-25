#!/usr/bin/env python3
"""Generuje instalacje pokładowe samolotu testowego (B-17F):
data/aircraft/testbox/systems.tres (docs/SYSTEMS.md).

Etap S2: instalacja elektryczna 24 V. Kolejne etapy (paliwo, olej,
hydraulika, tlen) dopisują swoje sieci w tym samym pliku.

Uruchom z katalogu repo: python3 tools/gen_systems_data.py
"""
import os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "data/aircraft/testbox/systems.tres")

SCRIPTS = {
    "SystemsData": "systems_data",
    "FluidNetworkData": "fluid_network_data",
    "FluidNodeData": "fluid_node_data",
    "FluidLinkData": "fluid_link_data",
    "DcNetworkData": "dc_network_data",
    "DcBusData": "dc_bus_data",
    "DcSourceData": "dc_source_data",
    "DcLoadData": "dc_load_data",
    "DcLinkData": "dc_link_data",
    "DcProtectionData": "dc_protection_data",
    "SensorData": "sensor_data",
}


class SN(str):
    """StringName (&"...")."""


class PSA(list):
    """PackedStringArray."""


class Obj:
    def __init__(self, cls, **fields):
        self.cls = cls
        self.fields = fields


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
        return ("%.6g" % v) if abs(v) < 1e6 else repr(v)
    if isinstance(v, str):
        return '"%s"' % v.replace('"', '\\"')
    if isinstance(v, tuple):
        return "Vector3(%s)" % ", ".join(lit(float(x), subs) for x in v)
    if isinstance(v, dict):
        return "{\n%s\n}" % ",\n".join('"%s": %s' % (k, lit(x, subs)) for k, x in v.items())
    if isinstance(v, PSA):
        return "PackedStringArray(%s)" % ", ".join(lit(x, subs) for x in v)
    if isinstance(v, list):
        if v and isinstance(v[0], Obj):
            cls = v[0].cls
            return 'Array[ExtResource("%s")]([%s])' % (cls, ", ".join(lit(x, subs) for x in v))
        return "[%s]" % ", ".join(lit(x, subs) for x in v)
    raise TypeError(v)


def emit(o, subs):
    """Zapisuje Obj jako sub_resource (najpierw zależności), zwraca id."""
    if id(o) in subs["ids"]:
        return subs["ids"][id(o)]
    body = ["script = ExtResource(\"%s\")" % o.cls]
    for k, v in o.fields.items():
        body.append("%s = %s" % (k, lit(v, subs)))
    rid = "%s_%d" % (o.cls, len(subs["ids"]))
    subs["ids"][id(o)] = rid
    subs["out"].append('[sub_resource type="Resource" id="%s"]\n%s\n' % (rid, "\n".join(body)))
    return rid


def write(root, path):
    subs = {"ids": {}, "out": []}
    body = ["script = ExtResource(\"SystemsData\")"]
    for k, v in root.fields.items():
        body.append("%s = %s" % (k, lit(v, subs)))
    ext = ['[ext_resource type="Script" path="res://data/schema/systems/%s.gd" id="%s"]' % (f, c)
           for c, f in SCRIPTS.items()]
    n = len(ext) + len(subs["out"]) + 1
    text = '[gd_resource type="Resource" script_class="SystemsData" load_steps=%d format=3]\n\n' % n
    text += "\n".join(ext) + "\n\n" + "\n".join(subs["out"]) + "\n[resource]\n" + "\n".join(body) + "\n"
    with open(path, "w") as f:
        f.write(text)


# --- Instalacja elektryczna B-17F -------------------------------------------
# Wszystkie liczby: HIST-TODO wg AN 01-20EF-1 (sekcja instalacji elektrycznej).

ENGINES = [(-6.6, -0.18, -3.5), (-3.16, -0.61, -4.0), (3.16, -0.61, -4.0), (6.6, -0.18, -3.5)]
NOMINAL = 28.0


def fuse(a, breaker=False, i2t=3.0):
    return Obj("DcProtectionData", rating_a=float(a), resettable=breaker, i2t_factor=float(i2t))


def bus(i, pos, zone):
    return Obj("DcBusData", id=SN(i), position=pos, zone=SN(zone))


def link(i, a, b, r, pos, zone, control="", prot=None):
    f = dict(id=SN(i), **{"from": SN(a)}, to=SN(b), r_ohm=r, position=pos, zone=SN(zone))
    if control:
        f["control"] = SN(control)
    if prot:
        f["protection"] = prot
    return Obj("DcLinkData", **f)


def res(i, b, watts, pos, zone, control="", default_on=True, prot=None, kind=0, dropout=18.0):
    f = dict(id=SN(i), kind=kind, bus=SN(b), power_w=float(watts), position=pos, zone=SN(zone),
             default_on=default_on, dropout_v=dropout)
    if control:
        f["control"] = SN(control)
    if prot:
        f["protection"] = prot
    return Obj("DcLoadData", **f)


def cp(i, b, watts, pos, zone, control="", default_on=True, prot=None, dropout=20.0):
    return res(i, b, watts, pos, zone, control, default_on, prot, kind=1, dropout=dropout)


def motor(i, b, stall, run, spin, pos, zone, control, prot, default_on=False):
    return Obj("DcLoadData", id=SN(i), kind=2, bus=SN(b), stall_a=float(stall), run_a=float(run),
               spin_up_s=float(spin), position=pos, zone=SN(zone), control=SN(control),
               default_on=default_on, protection=prot)


def electrical():
    buses = [
        bus("main", (0.0, -0.2, -3.6), "cockpit"),          # skrzynka rozdzielcza za pilotami
        bus("bat_L", (-2.0, -0.3, -2.5), "wing_L_inner"),  # HIST-TODO położenie akumulatorów
        bus("bat_R", (2.0, -0.3, -2.5), "wing_R_inner"),
        bus("radio", (0.4, -0.3, 3.0), "radio_room"),
        bus("aft", (0.0, -0.3, 7.5), "waist"),
    ] + [bus("nacelle_%d" % (i + 1), e, "nacelle_%d" % (i + 1)) for i, e in enumerate(ENGINES)]

    sources = []
    for i, e in enumerate(ENGINES):
        # Prądnica 200 A, 28,5 V; pełne napięcie od ok. 1400 obr/min silnika (HIST-TODO).
        sources.append(Obj("DcSourceData", id=SN("gen_%d" % (i + 1)), kind=0, bus=SN("nacelle_%d" % (i + 1)),
                           position=e, zone=SN("nacelle_%d" % (i + 1)), control=SN("elec/gen_%d" % (i + 1)),
                           nominal_v=28.5, r_internal_ohm=0.01, rated_a=200.0, drive=SN("rpm/%d" % i),
                           drive_full=1400.0, relay_close_v=0.35, relay_reverse_a=15.0))
    for side, x in (("L", -2.0), ("R", 2.0)):
        sources.append(Obj("DcSourceData", id=SN("battery_%s" % side), kind=1, bus=SN("bat_%s" % side),
                           position=(x, -0.3, -2.5), zone=SN("wing_%s_inner" % side),
                           control=SN("elec/battery_%s" % side), nominal_v=25.6, empty_v=21.5,
                           r_internal_ohm=0.03, capacity_ah=34.0, initial_charge=0.95))
    # APU („putt-putt”): HIST-TODO położenie i moc.
    sources.append(Obj("DcSourceData", id=SN("apu"), kind=2, bus=SN("radio"), position=(-0.4, -0.6, 3.6),
                       zone=SN("radio_room"), control=SN("elec/apu"), nominal_v=28.5, r_internal_ohm=0.04,
                       rated_a=100.0, drive=SN("apu/running")))

    links = [link("feeder_gen_%d" % (i + 1), "nacelle_%d" % (i + 1), "main", 0.004 if i in (1, 2) else 0.006,
                  ((e[0]) * 0.5, -0.3, -3.6), "wing_%s_%s" % ("L" if i < 2 else "R", "outer" if i in (0, 3) else "inner"))
             for i, e in enumerate(ENGINES)]
    links += [
        link("feeder_bat_L", "bat_L", "main", 0.003, (-1.0, -0.3, -3.0), "wing_L_inner"),
        link("feeder_bat_R", "bat_R", "main", 0.003, (1.0, -0.3, -3.0), "wing_R_inner"),
        # Kabel przez komorę bombową do radia: trafienie odcina tylną część samolotu.
        link("feeder_radio", "main", "radio", 0.006, (0.6, 0.2, 0.0), "bomb_bay", prot=fuse(250, True)),
        link("feeder_aft", "radio", "aft", 0.006, (0.4, 0.2, 5.5), "waist", prot=fuse(200, True)),
    ]

    loads = []
    for i, e in enumerate(ENGINES):
        n = i + 1
        # Rozrusznik inercyjny: rozpędzanie koła (energize) ok. 12-15 s z akumulatorów.
        loads.append(motor("starter_%d" % n, "main", 350, 90, 6.0, e, "nacelle_%d" % n,
                           "starter/%d/energize" % i, fuse(200, i2t=40.0), False))
        # Pompa chorągiewkowania: HIST-TODO prąd (ok. 100 A).
        loads.append(motor("feather_pump_%d" % n, "main", 250, 80, 0.4, e, "nacelle_%d" % n,
                           "prop/feather_%d" % i, fuse(150, i2t=20.0), False))
        # Pompa booster w zbiorniku (sieć paliwa: fuel/booster_<n>).
        loads.append(motor("booster_%d" % n, "main", 40, 10, 0.5, (e[0], e[1] - 0.2, e[2] + 1.2),
                           "wing_%s_%s" % ("L" if i < 2 else "R", "outer" if i in (0, 3) else "inner"),
                           "fuel/booster_%d" % n, fuse(20, i2t=20.0), False))
        # Silnik zaworu odcinającego paliwo (zawór przestawia się tylko z prądem).
        loads.append(res("fuel_shutoff_%d" % n, "main", 40.0, (e[0] * 0.8, e[1], e[2] + 0.8),
                         "nacelle_%d" % n, "", True, fuse(5)))
    loads += [
        motor("fuel_transfer_pump", "main", 60, 15, 0.5, (0.0, -0.6, -2.0), "bomb_bay", "fuel/transfer_pump", fuse(25, i2t=20.0), False),
        motor("gear_motor", "main", 400, 110, 1.0, (0.0, -0.8, -3.0), "wing_center", "gear/motor", fuse(200, i2t=30.0), False),
        motor("flap_motor", "main", 250, 70, 0.8, (0.0, -0.5, -1.5), "wing_center", "flaps/motor", fuse(120, i2t=30.0), False),
        motor("bomb_door_motor", "main", 200, 50, 0.8, (0.0, -1.0, -1.0), "bomb_bay", "bombbay/door_motor", fuse(100, i2t=30.0), False),
        motor("top_turret", "main", 120, 35, 0.6, (0.0, 0.9, -3.2), "top_turret", "turret/top_power", fuse(60, True, 20.0), False),
        motor("ball_turret", "aft", 120, 35, 0.6, (0.0, -1.4, 5.8), "ball_turret", "turret/ball_power", fuse(60, True, 20.0), False),
        cp("inverter_main", "main", 350.0, (0.6, -0.4, -3.4), "cockpit", "elec/inverter_main", True, fuse(25)),
        cp("inverter_spare", "main", 350.0, (0.7, -0.4, -3.4), "cockpit", "elec/inverter_spare", False, fuse(25)),
        res("pitot_heat", "main", 220.0, (-1.2, 0.0, -6.5), "nose", "elec/pitot_heat", False, fuse(15)),
        res("instrument_lights", "main", 60.0, (0.0, 0.4, -4.7), "cockpit", "elec/panel_lights", True, fuse(10)),
        res("landing_lights", "main", 1200.0, (0.0, -0.5, -5.0), "wing_center", "elec/landing_lights", False, fuse(60)),
        cp("command_radio", "main", 250.0, (0.3, -0.3, -3.0), "cockpit", "radio/command", True, fuse(20)),
        cp("radio_compass", "main", 120.0, (0.4, -0.3, 2.6), "radio_room", "radio/compass", True, fuse(15)),
        cp("interphone", "radio", 60.0, (0.4, -0.3, 3.2), "radio_room", "radio/interphone", True, fuse(10)),
        cp("liaison_tx", "radio", 500.0, (0.5, -0.3, 3.4), "radio_room", "radio/liaison_tx", False, fuse(40)),
        cp("liaison_rx", "radio", 60.0, (0.5, -0.1, 3.4), "radio_room", "radio/liaison_rx", True, fuse(10)),
    ]
    # Ogrzewane kombinezony (F-2, HIST-TODO moc ok. 250 W).
    for st, b, pos, zone in (("pilot", "main", (-0.45, -0.35, -4.7), "cockpit"),
                             ("copilot", "main", (0.45, -0.35, -4.7), "cockpit"),
                             ("bombardier", "main", (0.0, -0.4, -6.0), "nose"),
                             ("navigator", "main", (0.5, -0.4, -5.3), "nose"),
                             ("engineer", "main", (0.0, 0.0, -3.4), "cockpit"),
                             ("radio", "radio", (0.4, -0.4, 3.2), "radio_room"),
                             ("ball", "aft", (0.0, -1.4, 5.8), "ball_turret"),
                             ("waist_L", "aft", (-0.6, -0.4, 7.4), "waist"),
                             ("waist_R", "aft", (0.6, -0.4, 7.9), "waist"),
                             ("tail", "aft", (0.0, -0.2, 14.8), "tail")):
        loads.append(res("suit_%s" % st, b, 250.0, pos, zone, "suit/%s" % st, False, fuse(15)))

    return Obj("DcNetworkData", id=SN("elec"), rate_hz=20, buses=buses, sources=sources, loads=loads, links=links,
               source="Instalacja 24 V B-17F: 4 prądnice 200 A z regulatorami i przekaźnikami zwrotnymi, "
                      "2 akumulatory 24 V, APU, szyna główna za pilotami, kable do radia i części tylnej "
                      "(tools/gen_systems_data.py).",
               hist_todo=PSA(["Prądy, moce i bezpieczniki odbiorników wg AN 01-20EF-1",
                          "Położenie akumulatorów, APU i paneli bezpieczników",
                          "Obroty, od których prądnica daje pełne napięcie",
                          "Podział na szyny (czy są osobne szyny radia/wieżyczek)"]))


# --- Instalacja paliwowa B-17F ----------------------------------------------
# Na silnik: zbiornik główny -> booster (w zbiorniku, z obejściem) -> przewód
# w skrzydle -> zawór odcinający (elektryczny) -> pompa silnikowa (wyporowa,
# zawór nadmiarowy ok. 16 psi z powrotem na ssanie) -> gaźnik. Tokyo tanks
# spływają do zbiorników zewnętrznych (#1, #4). Układ przelewowy: kolektor
# ssący i tłoczący z zaworami do każdego zbiornika, pompa elektryczna
# i ręczna. Wszystko HIST-TODO wg AN 01-20EF-1.

GAL = 3.785411784
TANKS = [  # jak w aircraft.tres (TankData): nazwa, pozycja, pojemność [gal], wysokość [m], strefa
    ("main_1", (-6.4, 0.25, 0.4), 425, 0.5, "wing_L_outer"),
    ("main_2", (-3.3, -0.1, 0.4), 425, 0.55, "wing_L_inner"),
    ("main_3", (3.3, -0.1, 0.4), 425, 0.55, "wing_R_inner"),
    ("main_4", (6.4, 0.25, 0.4), 425, 0.5, "wing_R_outer"),
    ("tokyo_L", (-11.0, 0.6, 0.6), 540, 0.3, "wing_L_tip"),
    ("tokyo_R", (11.0, 0.6, 0.6), 540, 0.3, "wing_R_tip"),
]


def fnode(i, kind, vol, pos, zone, fill=1.0, **kw):
    return Obj("FluidNodeData", id=SN(i), kind=kind, volume_l=float(vol), position=pos, zone=SN(zone),
               initial_fill=float(fill), **kw)


def flink(i, kind, a, b, g, pos, zone, **kw):
    for k in ("control", "drive"):
        if k in kw:
            kw[k] = SN(kw[k])
    return Obj("FluidLinkData", id=SN(i), kind=kind, **{"from": SN(a)}, to=SN(b), conductance=float(g),
               position=pos, zone=SN(zone), **kw)


TANK, LINE = 0, 1
PIPE, VALVE, CHECK, RELIEF, PUMP = 0, 1, 2, 3, 4


def fuel():
    nodes, links = [], []
    for name, pos, gal, h, zone in TANKS:
        # Napełnienie ustawia misja (MassModel); tu tylko geometria.
        nodes.append(fnode(name, TANK, gal * GAL, pos, zone, 0.0, height_m=h, thermal_tau_s=5400.0,
                           self_sealing=True, seal_time_s=25.0 if name.startswith("main") else 35.0,
                           seal_max_mm2=500.0 if name.startswith("main") else 300.0))
    for i, e in enumerate(ENGINES):
        n = i + 1
        tank, tpos, _, _, tzone = TANKS[i]
        wing = "wing_%s_%s" % ("L" if i < 2 else "R", "outer" if i in (0, 3) else "inner")
        out_pos = ((tpos[0] + e[0]) * 0.5, tpos[1] - 0.2, (tpos[2] + e[2]) * 0.5)
        nodes += [
            fnode("outlet_%d" % n, LINE, 1.5, out_pos, wing, thermal_tau_s=900.0),
            fnode("pump_inlet_%d" % n, LINE, 0.5, (e[0], e[1] - 0.1, e[2] + 1.0), "nacelle_%d" % n, thermal_tau_s=900.0),
            fnode("carb_%d" % n, LINE, 0.3, (e[0], e[1] - 0.25, e[2] + 0.7), "nacelle_%d" % n, thermal_tau_s=900.0),
        ]
        links += [
            # Booster ok. 7 psi; wyłączony przepuszcza paliwo obejściem.
            flink("booster_pump_%d" % n, PUMP, tank, "outlet_%d" % n, 0.01, tpos, tzone,
                  head_kpa=50.0, drive="elec/booster_%d" % n, bypass_conductance=0.3),
            flink("shutoff_%d" % n, VALVE, "outlet_%d" % n, "pump_inlet_%d" % n, 0.3, out_pos, wing,
                  control="fuel/shutoff_%d" % n, drive="elec/fuel_shutoff_%d" % n, travel_time_s=4.0),
            # Pompa wyporowa: wysokość podnoszenia rośnie z obrotami do ok. 1250 obr/min.
            flink("engine_pump_%d" % n, PUMP, "pump_inlet_%d" % n, "carb_%d" % n, 0.002, e, "nacelle_%d" % n,
                  head_kpa=400.0, drive="rpm/%d" % i, drive_full=1000.0, bypass_conductance=0.2),
            flink("pump_relief_%d" % n, RELIEF, "carb_%d" % n, "pump_inlet_%d" % n, 0.3, e, "nacelle_%d" % n,
                  cracking_kpa=95.0),
        ]
    # Tokyo tanks -> zbiorniki zewnętrzne (grawitacyjnie, zawór otwarty domyślnie).
    links += [flink("tokyo_L_drain", VALVE, "tokyo_L", "main_1", 0.6, (-8.7, 0.4, 0.5), "wing_L_outer",
                    control="fuel/tokyo_L"),
              flink("tokyo_R_drain", VALVE, "tokyo_R", "main_4", 0.6, (8.7, 0.4, 0.5), "wing_R_outer",
                    control="fuel/tokyo_R")]
    # Układ przelewowy (mechanik).
    nodes += [fnode("xfer_suction", LINE, 1.0, (0.0, -0.6, -2.0), "bomb_bay"),
              fnode("xfer_discharge", LINE, 1.0, (0.1, -0.6, -2.0), "bomb_bay")]
    for name, pos, _, _, zone in TANKS[:4]:
        n = name.split("_")[1]
        links.append(flink("xfer_from_%s" % n, VALVE, name, "xfer_suction", 0.2, pos, zone,
                           control="fuel/xfer_from_%s" % n, normally_open=False, travel_time_s=2.0))
        links.append(flink("xfer_to_%s" % n, VALVE, "xfer_discharge", name, 0.2, pos, zone,
                           control="fuel/xfer_to_%s" % n, normally_open=False, travel_time_s=2.0))
    links += [
        flink("xfer_pump", PUMP, "xfer_suction", "xfer_discharge", 0.008, (0.0, -0.6, -2.0), "bomb_bay",
              head_kpa=150.0, drive="elec/fuel_transfer_pump"),
        flink("xfer_hand_pump", PUMP, "xfer_suction", "xfer_discharge", 0.004, (0.0, -0.5, -2.1), "bomb_bay",
              head_kpa=80.0, drive="hand/fuel_transfer"),
        flink("xfer_relief", RELIEF, "xfer_discharge", "xfer_suction", 0.3, (0.0, -0.6, -2.0), "bomb_bay",
              cracking_kpa=200.0),
    ]
    return Obj("FluidNetworkData", id=SN("fuel"), fluid=0, density_kg_l=0.72, vapor_kpa_38c=48.0, rate_hz=30,
               nodes=nodes, links=links,
               source="Instalacja paliwowa B-17F: 4 zbiorniki główne z boosterami, Tokyo tanks, zawory odcinające, "
                      "pompy silnikowe z zaworami nadmiarowymi, układ przelewowy (tools/gen_systems_data.py).",
               hist_todo=PSA(["Pojemności i podział zbiorników B-17F, czy jest zawór crossfeed",
                              "Ciśnienie boostera i pompy silnikowej, nastawa zaworu nadmiarowego",
                              "Tokyo tanks: grawitacyjnie czy pompą, do których zbiorników",
                              "Wydatek pompy przelewowej i położenie panelu przelewu"]))


# --- Instalacja olejowa B-17F (jedna sieć na silnik) -------------------------
# Suchy karter: zbiornik w gondoli -> rura ssąca nad rezerwą chorągiewkowania
# -> pompa ciśnieniowa (zawór nadmiarowy ok. 75 psi na ssanie) -> magistrala
# -> łożyska, regulator śmigła i regulator turbo (olejowy w F) -> karter
# -> pompa odsysająca -> chłodnica (obejście przy zimnym, gęstym oleju)
# -> zbiornik. Lepkość zależy od temperatury oleju. Wszystko HIST-TODO.

OIL_TANK_L = 160.0      # HIST-TODO: 37 gal zbiornika + przestrzeń na pianę
OIL_RESERVE_L = 10.0    # = EngineData.feather_oil_reserve_l


def oil(i):
    n = i + 1
    e = ENGINES[i]
    nz = "nacelle_%d" % n
    ex, ey, ez = e
    tank_pos = (ex, ey + 0.35, ez + 1.6)
    nodes = [
        fnode("tank", TANK, OIL_TANK_L, tank_pos, nz, 0.87, height_m=0.6),
        fnode("pump_inlet", LINE, 0.5, (ex, ey - 0.1, ez + 0.6), nz),
        fnode("gallery", LINE, 1.0, (ex, ey, ez + 0.3), nz),
        fnode("turbo_regulator", LINE, 0.2, (ex, ey - 0.5, ez + 2.4), nz),
        fnode("sump", TANK, 6.0, (ex, ey - 0.3, ez + 0.3), nz, 0.3, height_m=0.2),
        fnode("cooler", LINE, 3.0, (ex, ey - 0.4, ez - 0.4), nz),
    ]
    links = [
        flink("supply", PIPE, "tank", "pump_inlet", 0.08, tank_pos, nz, min_source_fill=OIL_RESERVE_L / OIL_TANK_L),
        flink("pressure_pump", PUMP, "pump_inlet", "gallery", 0.004, e, nz, head_kpa=700.0, drive="rpm/%d" % i,
              drive_full=1500.0),
        flink("relief", RELIEF, "gallery", "pump_inlet", 0.4, e, nz, cracking_kpa=500.0),
        flink("bearings", PIPE, "gallery", "sump", 0.022, e, nz),
        flink("prop_governor", PIPE, "gallery", "sump", 0.004, (ex, ey, ez - 0.8), nz),
        flink("turbo_regulator_line", PIPE, "gallery", "turbo_regulator", 0.004, (ex, ey - 0.4, ez + 1.4), nz),
        flink("turbo_regulator_bleed", PIPE, "turbo_regulator", "sump", 0.002, (ex, ey - 0.5, ez + 2.4), nz),
        flink("scavenge_pump", PUMP, "sump", "cooler", 0.01, e, nz, head_kpa=350.0, drive="rpm/%d" % i,
              drive_full=1500.0),
        flink("cooler_core", PIPE, "cooler", "tank", 0.06, (ex, ey - 0.4, ez - 0.4), nz),
        flink("cooler_bypass", RELIEF, "cooler", "tank", 0.05, (ex, ey - 0.4, ez - 0.4), nz, cracking_kpa=170.0),
    ]
    return Obj("FluidNetworkData", id=SN("oil_%d" % n), fluid=1, density_kg_l=0.88, rate_hz=10,
               viscosity_k=0.046, viscosity_ref_c=80.0, nodes=nodes, links=links,
               source="Instalacja olejowa silnika %d B-17F (suchy karter, regulator turbo olejowy), "
                      "tools/gen_systems_data.py." % n,
               hist_todo=PSA(["Pojemność zbiornika, rezerwa chorągiewkowania, ciśnienia pomp i zaworu nadmiarowego "
                              "wg AN 01-20EF-1", "Klapki chłodnicy oleju: automat czy ręcznie w B-17F",
                              "Kierunek awarii regulatora turbo bez oleju (otwarty upust?)"]))


def sensors():
    out = [Obj("SensorData", key=SN("volts"), element=SN("elec/main"), quantity=4, tau_s=0.4)]
    for i in range(4):
        out.append(Obj("SensorData", key=SN("amps/gen_%d" % (i + 1)), element=SN("elec/gen_%d" % (i + 1)),
                       quantity=5, tau_s=0.4))
    for i in range(4):
        out.append(Obj("SensorData", key=SN("fuel_psi/%d" % i), element=SN("fuel/carb_%d" % (i + 1)),
                       quantity=0, scale=0.145038, tau_s=0.3))
    for i in range(4):
        out.append(Obj("SensorData", key=SN("oil_psi/%d" % i), element=SN("oil_%d/gallery" % (i + 1)),
                       quantity=0, scale=0.145038, tau_s=0.3))
        out.append(Obj("SensorData", key=SN("oil_qty_gal/%d" % i), element=SN("oil_%d/tank" % (i + 1)),
                       quantity=1, scale=1.0 / GAL, tau_s=2.0))
    # Wskaźnik ilości paliwa (Liquidometer) z przełącznikiem zbiorników 1-4; elektryczny.
    out.append(Obj("SensorData", key=SN("fuel_qty_gal"), element=SN("fuel/main_1"), quantity=1,
                   scale=1.0 / GAL, tau_s=1.0, power_bus=SN("elec/main"),
                   alternatives=PSA(["fuel/main_%d" % n for n in range(1, 5)]), select_control=SN("fuel/gauge_select")))
    return out


def main():
    defaults = {"elec/battery_L": 1.0, "elec/battery_R": 1.0}
    for i in range(4):
        defaults["elec/gen_%d" % (i + 1)] = 1.0
    for n in range(1, 5):
        defaults["fuel/shutoff_%d" % n] = 1.0
        defaults["fuel/booster_%d" % n] = 0.0
    defaults.update({"fuel/tokyo_L": 1.0, "fuel/tokyo_R": 1.0, "fuel/gauge_select": 0.0, "fuel/transfer_pump": 0.0,
                     "elec/inverter_main": 1.0, "elec/inverter_spare": 0.0, "elec/apu": 0.0})
    for n in ("1", "2", "3", "4"):
        defaults["fuel/xfer_from_" + n] = 0.0
        defaults["fuel/xfer_to_" + n] = 0.0
    roles = {"gear_motor": "elec/gear_motor", "flap_motor": "elec/flap_motor"}
    for i, t in enumerate(TANKS):
        roles["tank/%d" % i] = "fuel/" + t[0]
    for i in range(4):
        roles["carburetor/%d" % i] = "fuel/carb_%d" % (i + 1)
    for i in range(4):
        roles["starter/%d" % i] = "elec/starter_%d" % (i + 1)
        roles["feather_pump/%d" % i] = "elec/feather_pump_%d" % (i + 1)
    for i in range(4):
        roles["oil_tank/%d" % i] = "oil_%d/tank" % (i + 1)
        roles["oil_gallery/%d" % i] = "oil_%d/gallery" % (i + 1)
        roles["oil_regulator/%d" % i] = "oil_%d/turbo_regulator" % (i + 1)
        defaults["oil/dilute_%d" % (i + 1)] = 0.0
        defaults["turbo/intercooler_%d" % (i + 1)] = 1.0
    root = Obj("SystemsData", dc_networks=[electrical()], fluid_networks=[fuel()] + [oil(i) for i in range(4)], sensors=sensors(), control_defaults=defaults, roles=roles,
               source="Instalacje pokładowe B-17F (docs/SYSTEMS.md), generowane przez tools/gen_systems_data.py.")
    write(root, OUT)
    print("zapisano", os.path.relpath(OUT, ROOT))


if __name__ == "__main__":
    main()
