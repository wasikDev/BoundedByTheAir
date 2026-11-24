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
        # Pompa booster (S3 podepnie ją do sieci paliwa).
        loads.append(motor("booster_%d" % n, "main", 40, 10, 0.5, (e[0], e[1] - 0.2, e[2] + 1.2),
                           "wing_%s_%s" % ("L" if i < 2 else "R", "outer" if i in (0, 3) else "inner"),
                           "fuel/booster_%d" % i, fuse(20, i2t=20.0), False))
    loads += [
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

    return Obj("DcNetworkData", id=SN("elec"), rate_hz=60, buses=buses, sources=sources, loads=loads, links=links,
               source="Instalacja 24 V B-17F: 4 prądnice 200 A z regulatorami i przekaźnikami zwrotnymi, "
                      "2 akumulatory 24 V, APU, szyna główna za pilotami, kable do radia i części tylnej "
                      "(tools/gen_systems_data.py).",
               hist_todo=PSA(["Prądy, moce i bezpieczniki odbiorników wg AN 01-20EF-1",
                          "Położenie akumulatorów, APU i paneli bezpieczników",
                          "Obroty, od których prądnica daje pełne napięcie",
                          "Podział na szyny (czy są osobne szyny radia/wieżyczek)"]))


def sensors():
    out = [Obj("SensorData", key=SN("volts"), element=SN("elec/main"), quantity=4, tau_s=0.4)]
    for i in range(4):
        out.append(Obj("SensorData", key=SN("amps/gen_%d" % (i + 1)), element=SN("elec/gen_%d" % (i + 1)),
                       quantity=5, tau_s=0.4))
    return out


def main():
    defaults = {"elec/battery_L": 1.0, "elec/battery_R": 1.0}
    for i in range(4):
        defaults["elec/gen_%d" % (i + 1)] = 1.0
    roles = {"gear_motor": "elec/gear_motor", "flap_motor": "elec/flap_motor"}
    for i in range(4):
        roles["starter/%d" % i] = "elec/starter_%d" % (i + 1)
        roles["feather_pump/%d" % i] = "elec/feather_pump_%d" % (i + 1)
    root = Obj("SystemsData", dc_networks=[electrical()], sensors=sensors(), control_defaults=defaults, roles=roles,
               source="Instalacje pokładowe B-17F (docs/SYSTEMS.md), generowane przez tools/gen_systems_data.py.")
    write(root, OUT)
    print("zapisano", os.path.relpath(OUT, ROOT))


if __name__ == "__main__":
    main()
