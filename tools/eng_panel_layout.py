"""Układ panelu mechanika (prawa burta za fotelem drugiego pilota), wzorowany
na panelu mechanika B-29 (zdjęcie użytkownika, 2026-11-26): pionowa czarna
tablica w szafce przy burcie, zegary silników w obwiedzionych kolorem
blokach, rząd mierników obciążenia prądnic ("GENERATOR LOAD"), niżej
przełączniki z osłonami, pod tablicą pulpit z dźwigniami.
Uwaga historyczna: B-17F nie miał osobnego panelu mechanika (mechanik
czytał tablicę pilotów zza ich foteli); to stanowisko jest świadomym
dodatkiem na życzenie użytkownika.

Wspólne dla tools/build_interior_details.py (tablica, ramki bloków,
przełączniki, pulpit) i tools/gen_cockpit.py (żywe przyrządy "eng_*").
Współrzędne lokalne tablicy: x w prawo patrzącego (do tyłu samolotu),
y w górę, lico tablicy w z = 0, +z do kabiny.
"""

# Środek lica tablicy i osie (układ samolotu). Lico przed wręgami kabiny
# (R36 Aft Ring, wewnętrzna krawędź x ok. 0.8) i przed butlami tlenu
# (z > -1.52): wcześniej wręgi i butle przechodziły przez szafkę.
O = (0.78, 0.49, -1.92)  # R87: kabina 0.09 m wyżej
X = (0.0, 0.0, 1.0)
Y = (0.0, 1.0, 0.0)
Z = (-1.0, 0.0, 0.0)
W, H = 0.74, 0.56
# Tylna ściana szafki: do poszycia (x ok. 1.2 na dole, 1.0 u góry).
DEPTH = 0.3
R = 0.03          # zegary w blokach
R_SMALL = 0.021   # mierniki obciążenia prądnic, woltomierz
DESK_TOP = -0.27  # wierzch pulpitu względem środka tablicy
DESK_D = 0.13     # głębokość pulpitu (do kabiny): płytki, więcej miejsca

# Stołek mechanika (układ samolotu): środek kapsuły siedzącego (oko 0.72
# wyżej, ok. 0.6: górna część panelu), wierzch siedziska i podłoga pod nim
# (rampa z pokładu pilotów na podest). Przy szafce, poza przejściem do
# wieżyczki górnej (|x| < 0.3).
SEAT = (0.4, -0.03, -1.92)
SEAT_TOP = -0.08
SEAT_FLOOR = -0.33

# Bloki: (środek x, kolor ramki, napis).
BLOCKS = [(-0.27, "yellow", "ENGINES 1-2"), (-0.09, "blue", "ENGINES 3-4"),
          (0.09, "red", "FUEL"), (0.27, "white", "SYSTEMS")]
ROWS = (0.13, 0.055, -0.02)
COL = 0.0375
BLOCK_Y = (-0.06, 0.175)  # dół i góra ramki bloku
GEN_Y = -0.115
GEN_X = (-0.3, -0.245, -0.19, -0.135)


def _engine_block(cx, e0):
    out = []
    for c, e in ((-COL, e0), (COL, e0 + 1)):
        n = e + 1
        out += [
            (f"eng_oil_psi_{n}", f"OIL PSI {n}", f"oil_psi/{e}", "oilp", dict(lo=0, hi=100), cx + c, ROWS[0], R),
            (f"eng_oil_t_{n}", f"OIL °C {n}", f"oil/{e}", "oilt", dict(lo=0, hi=100), cx + c, ROWS[1], R),
            (f"eng_cht_{n}", f"CHT {n}", f"cht/{e}", "temp", dict(lo=0, hi=300), cx + c, ROWS[2], R),
        ]
    return out


# (nazwa, tytuł, odczyt, model, zakres, x, y, promień)
GAUGES = (
    _engine_block(BLOCKS[0][0], 0) + _engine_block(BLOCKS[1][0], 2) + [
        ("eng_fuel_psi_1", "FUEL PSI 1", "fuel_psi/0", "fuel", dict(lo=0, hi=25), 0.09 - COL, ROWS[0], R),
        ("eng_fuel_psi_2", "FUEL PSI 2", "fuel_psi/1", "fuel", dict(lo=0, hi=25), 0.09 + COL, ROWS[0], R),
        ("eng_fuel_psi_3", "FUEL PSI 3", "fuel_psi/2", "fuel", dict(lo=0, hi=25), 0.09 - COL, ROWS[1], R),
        ("eng_fuel_psi_4", "FUEL PSI 4", "fuel_psi/3", "fuel", dict(lo=0, hi=25), 0.09 + COL, ROWS[1], R),
        ("eng_carb_1", "CARB AIR 1", "carb_air_c/0", "carbtemp", dict(lo=-50, hi=50), 0.09 - COL, ROWS[2], R),
        ("eng_carb_4", "CARB AIR 4", "carb_air_c/3", "carbtemp", dict(lo=-50, hi=50), 0.09 + COL, ROWS[2], R),
        ("eng_oxygen", "OXYGEN", "oxy_psi/engineer", "oxygen", dict(lo=0, hi=500), 0.27 - COL, ROWS[0], R),
        ("eng_hyd", "HYD PSI", "hyd_psi", "hydraulic", dict(lo=0, hi=2000), 0.27 + COL, ROWS[0], R),
        ("eng_suction", "SUCTION", "suction_inhg", "vacuum", dict(lo=0, hi=10), 0.27 - COL, ROWS[1], R),
        ("eng_fuel_qty", "FUEL QTY", "fuel_qty_gal", "fuelqty", dict(lo=0, hi=450), 0.27 + COL, ROWS[1], R),
        ("eng_clock", "CLOCK", "clock_h", "clock", dict(style=1, per_rev=(1, 12)), 0.27 - COL, ROWS[2], R),
        ("eng_ac_volts", "AC VOLTS", "ac_volts", "acvolt", dict(lo=0, hi=150), 0.27 + COL, ROWS[2], R),
    ]
    + [(f"eng_amps_{i + 1}", f"GEN {i + 1} LOAD", f"amps/gen_{i + 1}", "amp", dict(lo=-100, hi=100), x, GEN_Y, R_SMALL)
       for i, x in enumerate(GEN_X)]
    + [("eng_volts", "VOLTS", "volts", "volt", dict(lo=0, hi=40), -0.06, GEN_Y, R_SMALL)]
)

# Żywe elementy panelu (Cockpit, wiązania jak przełączniki pilotów):
# (nazwa, tytuł, rodzaj, wiązanie, x, y, z lokalnie, dodatkowe).
# Dolny rząd: zawory odcinające paliwa pod czerwonymi osłonami, prądnice
# i pompy paliwa; selektor zbiornika wskaźnika ilości paliwa; na pulpicie
# klapy osłon silników (do kabiny = otwarte).
SWITCH_Y = -0.215
CONTROLS = (
    [(f"eng_shutoff_{i + 1}", f"ZAWÓR PALIWA {i + 1}", "TOGGLE", f"fuel/shutoff_{i + 1}", -0.33 + 0.042 * i, SWITCH_Y, 0.012,
      dict(color=(0.6, 0.08, 0.06), r=0.016)) for i in range(4)]
    + [(f"eng_gen_{i + 1}", f"PRĄDNICA {i + 1}", "TOGGLE", f"elec/gen_{i + 1}", -0.13 + 0.04 * i, SWITCH_Y, 0.012,
        dict(color=(0.75, 0.75, 0.72), r=0.016)) for i in range(4)]
    + [(f"eng_booster_{i + 1}", f"POMPA PALIWA {i + 1}", "TOGGLE", f"fuel/booster_{i + 1}", 0.05 + 0.04 * i, SWITCH_Y, 0.012,
        dict(color=(0.75, 0.75, 0.72), r=0.016)) for i in range(4)]
    + [("eng_fuel_sel", "ZBIORNIK (WSKAŹNIK)", "KNOB", "fuel/gauge_select", 0.29, GEN_Y - 0.01, 0.012,
        dict(lo=0, hi=3, steps=4, color=(0.08, 0.08, 0.08), r=0.022))]
    + [(f"eng_cowl_{i + 1}", f"KLAPY OSŁON {i + 1}", "LEVER", f"cowl_flaps/{i}", -0.21 + 0.06 * i, DESK_TOP + 0.04, 0.07,
        dict(axis=(-1.0, 0.0, 0.0), travel=0.05, r=0.018)) for i in range(4)]
)


# Górny rząd (S8, docs/systems/OGIEN.md, PALIWO.md): nad blokami silników
# przyciski stałej instalacji CO2 (płaskie, pod czerwoną osłoną) z lampką
# pożaru gondoli obok; nad blokami FUEL/SYSTEMS przelew paliwa (pompa,
# zawory "z" i "do" zbiornika każdego silnika), zawory Tokyo i APU.
TOP_Y = 0.245
FIRE_X = [BLOCKS[0][0] - COL, BLOCKS[0][0] + COL, BLOCKS[1][0] - COL, BLOCKS[1][0] + COL]
GAUGES = GAUGES + [
    (f"eng_fire_{i + 1}", f"FIRE {i + 1}", f"fire_warn/{i + 1}", None, dict(style=4, color=(1.0, 0.12, 0.08)),
     x + 0.012, TOP_Y, 0.008) for i, x in enumerate(FIRE_X)]
XFER_X0 = 0.035
XFER_DX = 0.028
CONTROLS = CONTROLS + (
    [(f"eng_co2_{i + 1}", f"CO2 {i + 1}", "BUTTON", f"fire/co2_{i + 1}", x - 0.01, TOP_Y, 0.004,
      dict(color=(0.7, 0.06, 0.05), r=0.011, axis=(1.0, 0.0, 0.0), travel=0.006)) for i, x in enumerate(FIRE_X)]
    + [("eng_xfer_pump", "PRZELEW", "TOGGLE", "fuel/transfer_pump", XFER_X0, TOP_Y, 0.012,
        dict(color=(0.75, 0.75, 0.72), r=0.013))]
    + [(f"eng_xfer_from_{i + 1}", f"Z {i + 1}", "TOGGLE", f"fuel/xfer_from_{i + 1}",
        XFER_X0 + XFER_DX * (i + 1), TOP_Y, 0.012, dict(color=(0.75, 0.75, 0.72), r=0.012)) for i in range(4)]
    + [(f"eng_xfer_to_{i + 1}", f"DO {i + 1}", "TOGGLE", f"fuel/xfer_to_{i + 1}",
        XFER_X0 + XFER_DX * (i + 5), TOP_Y, 0.012, dict(color=(0.75, 0.75, 0.72), r=0.012)) for i in range(4)]
    + [("eng_tokyo_L", "TOKYO L", "TOGGLE", "fuel/tokyo_L", 0.30, TOP_Y, 0.012, dict(color=(0.6, 0.08, 0.06), r=0.012)),
       ("eng_tokyo_R", "TOKYO P", "TOGGLE", "fuel/tokyo_R", 0.328, TOP_Y, 0.012, dict(color=(0.6, 0.08, 0.06), r=0.012)),
       ("eng_apu", "APU", "TOGGLE", "elec/apu", 0.356, TOP_Y - 0.04, 0.012, dict(color=(0.75, 0.75, 0.72), r=0.012))]
)


def to_aircraft(x, y, z=0.0):
    return tuple(O[i] + x * X[i] + y * Y[i] + z * Z[i] for i in range(3))
