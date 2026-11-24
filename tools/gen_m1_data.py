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


# Wnętrze projektowano w układzie "starym" (ściana przednia z=-9.55, grodzie
# -2.5 i 1.5, tył 10.55); zmapowane odcinkami liniowo na kadłub modelu
# zewnętrznego (assets/models/b17g): kabina zwęża się w nosie, komora bombowa
# nad skrzydłem, część burtowa za krawędzią spływu.
Z_MAP = [(-9.55, -6.2), (-2.5, -1.5), (1.5, 2.5), (10.55, 10.0)]


def zmap(z):
    for (a0, b0), (a1, b1) in zip(Z_MAP, Z_MAP[1:]):
        if z <= a1 or (a1, b1) == Z_MAP[-1]:
            return b0 + (b1 - b0) * (z - a0) / (a1 - a0)


def place(center, size):
    z0, z1 = zmap(center[2] - size[2] / 2), zmap(center[2] + size[2] / 2)
    return (center[0], center[1], (z0 + z1) / 2), (size[0], size[1], max(z1 - z0, 0.04))


# Przekrój poszycia (z, środek y, półszerokość, półwysokość) w układzie
# zmapowanym; superelipsa n=2.4. Podłoga na y=-1.0 przecina kadłub poniżej
# osi, jak na zdjęciach wnętrza (reference/b17_interior). HIST-TODO:
# przekroje wg rysunków Boeinga (wręgi stacji).
# Nos i ogon dopasowane do modelu zewnętrznego (przekroje zmierzone na
# b17g_exterior.glb, 2026-11-24): czubek nosa z=-7.05, koniec ogona z=15.9.
SHELL = [(-7.05, -0.3, 0.38, 0.68), (-6.5, -0.35, 0.64, 0.95), (-6.0, -0.4, 0.86, 1.12),
         (-5.3, -0.27, 0.97, 1.3), (-3.0, -0.15, 1.1, 1.4), (2.5, -0.05, 1.12, 1.45),
         (6.5, -0.05, 1.08, 1.4), (10.05, 0.0, 0.92, 1.05), (12.0, 0.05, 0.82, 0.86),
         (14.0, 0.0, 0.68, 0.68), (15.3, -0.05, 0.57, 0.55), (15.9, -0.1, 0.42, 0.42)]
SHELL_N = 2.4


def shell_sec(z):
    if z <= SHELL[0][0]:
        return SHELL[0][1:]
    for a, b in zip(SHELL, SHELL[1:]):
        if z <= b[0]:
            t = (z - a[0]) / (b[0] - a[0])
            return tuple(a[i] + (b[i] - a[i]) * t for i in (1, 2, 3))
    return SHELL[-1][1:]


def angle_at(z, y):
    """Kąt od góry [deg] punktu poszycia na wysokości y (po prawej stronie)."""
    import math
    cy, a, b = shell_sec(z)
    r = max(min((y - cy) / b, 1.0), -1.0)
    c = math.copysign(abs(r) ** (SHELL_N / 2.0), r)
    return math.degrees(math.acos(c))


def side_window(z0, z1, y0, y1, side):
    zm = 0.5 * (z0 + z1)
    a0, a1 = angle_at(zm, y1), angle_at(zm, y0)
    return (z0, z1, a0, a1) if side > 0 else (z0, z1, -a1, -a0)


def interior_tres():
    S, C, H, SEAT, G = 0, 1, 2, 3, 4
    HID, PAD, WOOD, METAL, EQ, OX, BOMB, DET = 5, 6, 7, 8, 9, 10, 11, 12
    boxes = [
        ("floor_nose", (0, -1.05, -6.0), (2.0, 0.1, 7.0), S),
        ("bombbay_pit_floor", (0, -1.35, -0.5), (2.0, 0.1, 4.0), S),
        ("floor_rear", (0, -1.05, 6.0), (2.0, 0.1, 9.0), S),
        ("catwalk", (0, -1.05, -0.5), (0.25, 0.1, 4.0), C),
        ("ceiling", (0, 1.05, 0.5), (2.2, 0.1, 20.2), HID),
        ("front_wall_low", (0, -0.5, -9.55), (2.2, 1.0, 0.1), HID),
        ("windscreen", (0, 0.55, -9.55), (2.2, 1.1, 0.05), G),
        ("rear_wall", (0, -0.5, 10.55), (2.2, 3.2, 0.1), HID),
    ]
    for side, x in (("L", -1.05), ("R", 1.05)):
        boxes += [
            ("wall_low_" + side, (x, -1.05, 0.5), (0.1, 2.1, 20.0), HID),
            ("wall_high_front_" + side, (x, 0.55, -2.25), (0.1, 1.1, 14.5), HID),
            ("wall_high_rear_" + side, (x, 0.55, 9.25), (0.1, 1.1, 2.5), HID),
            ("waist_window_top_" + side, (x, 0.95, 6.5), (0.1, 0.3, 3.0), HID),
        ]
    for name, z in (("bulkhead_front", -2.5), ("bulkhead_rear", 1.5)):
        boxes += [
            (name + "_L", (-0.65, -0.5, z), (0.7, 3.2, 0.1), HID),
            (name + "_R", (0.65, -0.5, z), (0.7, 3.2, 0.1), HID),
            # Drzwi 0.6 x 1.8 m (prześwit nad podłogą -1.0); HIST-TODO: wymiary drzwi grodzi.
            (name + "_top", (0, 0.95, z), (0.6, 0.3, 0.1), HID),
            (name + "_bottom", (0, -1.2, z), (0.6, 0.4, 0.1), HID),
        ]
    boxes += [
        ("bombbay_rope_L", (-0.35, 0.3, -0.5), (0.04, 0.04, 4.0), H),
        ("bombbay_rope_R", (0.35, 0.3, -0.5), (0.04, 0.04, 4.0), H),
        ("waist_rail_L", (-0.92, 0.9, 6.5), (0.04, 0.04, 5.0), H),
        ("waist_rail_R", (0.92, 0.9, 6.5), (0.04, 0.04, 5.0), H),
        ("cockpit_rail", (0, 0.9, -5.0), (0.04, 0.04, 4.0), H),
        ("seat_pilot", (-0.45, -0.75, -7.3), (0.55, 0.5, 0.55), SEAT),
        ("seat_copilot", (0.45, -0.75, -7.3), (0.55, 0.5, 0.55), SEAT),
    ]
    boxes = [(n,) + place(c, sz) + (k,) for n, c, sz, k in boxes]
    # Podłoga kokpitu kończy się przed pedałami; dalej w dół jest nos.
    boxes = [b for b in boxes if b[0] not in ("floor_nose", "front_wall_low", "windscreen")]
    boxes += [
        ("floor_cockpit", (0, -1.05, 0.5 * (-5.35 + zmap(-2.5))), (2.0, 0.1, zmap(-2.5) + 5.35), S),
        # Gródź pod tablicą: do nosa przechodzi się włazem (F), nie przez tablicę.
        ("nose_divider", (0, -0.1, -5.42), (2.2, 2.4, 0.06), HID),
    ]

    # Szczegóły wg zdjęć (współrzędne już w układzie kadłuba modelu).
    det = []

    def add(n, c, sz, k, color=None, rot=None):
        det.append((n, c, sz, k, color, rot))
    zs = zmap(-7.3)  # fotele pilotów
    # Kokpit: oparcia, osłona tablicy, obicie pod szybą.
    for side, x in (("pilot", -0.45), ("copilot", 0.45)):
        add("seat_back_" + side, (x, -0.2, zs + 0.3), (0.5, 0.65, 0.1), SEAT)
        add("seat_frame_" + side, (x, -0.88, zs), (0.4, 0.24, 0.4), METAL)
    add("glare_deck", (0, 0.33, -5.73), (1.6, 0.04, 0.55), EQ)
    add("glare_lip", (0, 0.36, -5.47), (1.6, 0.03, 0.04), EQ)
    # Panel gaśnic nad wiatrochronem (tarcze są w kokpicie: FAT i podciśnienie).
    add("overhead_panel", (0, 0.93, -5.27), (0.36, 0.17, 0.05), EQ)
    add("overhead_plate", (0, 0.865, -5.243), (0.12, 0.025, 0.005), DET, (0.85, 0.83, 0.75))
    add("overhead_handle_L", (-0.03, 0.97, -5.236), (0.015, 0.04, 0.015), DET, (0.75, 0.1, 0.08))
    add("overhead_handle_R", (0.03, 0.97, -5.236), (0.015, 0.04, 0.015), DET, (0.75, 0.1, 0.08))
    # Panele boczne pilotów: przełączniki i małe tarcze, po prawej czerwone
    # uchwyty gaśnic silników (jak na zdjęciu kokpitu).
    for side, sx in (("L", -1), ("R", 1)):
        x = sx * 0.84
        add("side_panel_" + side, (x, -0.33, -4.95), (0.03, 0.34, 0.55), EQ)
        for r in range(3):
            for c in range(5):
                add(f"side_sw_{side}{r}{c}", (x - sx * 0.025, -0.22 - 0.09 * r, -5.15 + 0.08 * c),
                    (0.025, 0.01, 0.01), DET, (0.7, 0.7, 0.68), (0, 0, sx * 70))
        for c in range(2):
            add(f"side_dial_{side}{c}", (x - sx * 0.017, -0.45, -5.08 + 0.16 * c), (0.004, 0.06, 0.06), DET, (0.08, 0.08, 0.08))
            add(f"side_dial_rim_{side}{c}", (x - sx * 0.019, -0.45, -5.08 + 0.16 * c), (0.002, 0.05, 0.05), DET, (0.8, 0.8, 0.75))
    for c in range(4):
        add(f"extinguisher_handle_{c}", (0.81, -0.12, -5.15 + 0.07 * c), (0.06, 0.018, 0.04), DET, (0.8, 0.08, 0.06))
    # Regulatory tlenu przy stanowiskach (pomarańczowe panele ze zdjęć).
    for n, pos in (("pilot", (-0.86, 0.05, -4.4)), ("copilot", (0.86, 0.05, -4.4)), ("radio", (-0.95, 0.05, 3.7)),
                   ("waist_R", (0.98, -0.05, 5.5)), ("waist_L", (-0.98, -0.05, 8.5)), ("nose", (-0.62, -0.35, -6.0)),
                   ("tail", (0.42, -0.05, 14.4))):
        add("oxygen_regulator_" + n, pos, (0.04, 0.16, 0.13), DET, (0.85, 0.45, 0.1))
    # Wieżyczka górna za pilotami: pierścień i kolumna (bez kolizji, przejście obok).
    add("top_turret_ring", (0, 0.92, -3.7), (0.9, 0.08, 0.9), DET)
    add("top_turret_column", (0, 0.2, -3.7), (0.1, 1.4, 0.1), DET)
    add("top_turret_platform", (0, -0.98, -3.7), (0.55, 0.04, 0.55), DET)
    # Komora bombowa: stojaki przy kładce i bomby 500 lb (12 szt. = 6000 lb).
    zb0, zb1 = zmap(-2.5) + 0.25, zmap(1.5) - 0.25
    for i, zr in enumerate((zb0, 0.5 * (zb0 + zb1), zb1)):
        for side, x in (("L", -0.3), ("R", 0.3)):
            add(f"bomb_rack_post_{side}{i}", (x, -0.2, zr), (0.06, 2.3, 0.08), METAL)
    for side, x in (("L", -0.3), ("R", 0.3)):
        add("bomb_rack_rail_" + side, (x, 0.85, 0.5 * (zb0 + zb1)), (0.05, 0.08, zb1 - zb0), METAL)
        for j, y in enumerate((-0.75, -0.25, 0.25)):
            for k, zc in enumerate((zb0 + 0.85, zb1 - 0.85)):
                # AN-M64 500 lb: korpus ~1.15 m, statecznik z tyłu (nos do przodu).
                add(f"bomb_{side}{j}{k}", (x * 1.85, y, zc - 0.15), (0.36, 0.36, 1.15), BOMB)
                add(f"bomb_fin_h_{side}{j}{k}", (x * 1.85, y, zc + 0.58), (0.36, 0.02, 0.3), DET)
                add(f"bomb_fin_v_{side}{j}{k}", (x * 1.85, y, zc + 0.58), (0.02, 0.36, 0.3), DET)
    # Pomieszczenie radiooperatora (gródź tylna radia na z=4.55).
    zr0, zr1 = zmap(1.5), 4.55
    add("radio_desk", (-0.74, -0.27, 3.35), (0.42, 0.05, 1.0), WOOD)
    add("radio_desk_leg", (-0.74, -0.65, 3.75), (0.05, 0.72, 0.05), WOOD)
    add("radio_receiver", (-0.82, -0.12, 3.15), (0.26, 0.24, 0.45), EQ)
    add("radio_stack_L", (-0.62, -0.5, zr0 + 0.2), (0.42, 0.95, 0.3), EQ)
    add("radio_table_R", (0.62, -0.62, zr0 + 0.3), (0.42, 0.76, 0.42), METAL)
    add("radio_transmitter_R", (0.62, -0.05, zr0 + 0.25), (0.42, 0.38, 0.3), EQ)
    add("radio_shelf_R", (0.62, 0.12, zr1 - 0.17), (0.4, 0.03, 0.28), METAL)
    add("radio_sets_R", (0.62, 0.25, zr1 - 0.17), (0.36, 0.22, 0.24), EQ)
    add("radio_sets_R2", (0.62, -0.18, zr1 - 0.17), (0.36, 0.2, 0.24), EQ)
    add("oxygen_bottle_1", (0.5, -0.62, zr1 - 0.12), (0.13, 0.55, 0.13), OX)
    add("oxygen_bottle_2", (0.68, -0.62, zr1 - 0.12), (0.13, 0.55, 0.13), OX)
    add("radio_chair", (-0.42, -0.72, 3.35), (0.4, 0.08, 0.4), SEAT)
    add("radio_chair_back", (-0.2, -0.45, 3.35), (0.08, 0.4, 0.38), SEAT)
    add("radio_chair_post", (-0.42, -0.88, 3.35), (0.05, 0.24, 0.05), METAL)
    add("radio_chair_2", (0.45, -0.72, 3.8), (0.4, 0.08, 0.4), SEAT)
    add("radio_chair_2_back", (0.45, -0.45, 4.02), (0.38, 0.4, 0.08), SEAT)
    for side, x in (("L", -0.65), ("R", 0.65)):
        add("bulkhead_radio_" + side, (x, -0.5, zr1), (0.7, 3.2, 0.1), HID)
    add("bulkhead_radio_top", (0, 0.95, zr1), (0.6, 0.3, 0.1), HID)
    # Przednie panele radiostacji: tarcze i pokrętła (jasne) na czarnych obudowach.
    for n, (x0, y0, z0, nx, ny) in {"stack_L": (-0.62, -0.15, zr0 + 0.36, 2, 4), "tx_R": (0.62, 0.02, zr0 + 0.41, 3, 2),
                                    "sets_R": (0.62, 0.25, zr1 - 0.3, 3, 1), "rx": (-0.82, -0.08, 3.38, 2, 1)}.items():
        for i in range(nx):
            for j in range(ny):
                add(f"radio_dial_{n}{i}{j}", (x0 - 0.08 * (nx - 1) / 2 + 0.08 * i, y0 - 0.17 * j, z0),
                    (0.05, 0.04, 0.008), DET, (0.82, 0.8, 0.72) if (i + j) % 2 == 0 else (0.25, 0.25, 0.25))
    add("radio_hatch_ring", (0, 1.25, 3.7), (0.95, 0.04, 0.9), DET, (0.3, 0.33, 0.28))
    # Wieżyczka kulowa: pokrywa w podłodze i słup do sufitu (słup ma kolizję, obchodzi się go bokiem).
    zt = 5.2
    add("ball_turret_cover", (0, -0.95, zt), (0.95, 0.1, 0.95), DET)
    add("ball_turret_post", (0, 0.0, zt), (0.07, 1.9, 0.07), METAL)
    add("ball_turret_skirt", (0, -0.98, zt), (1.05, 0.04, 1.05), DET, (0.45, 0.28, 0.13))
    add("ball_turret_hub", (0, -0.88, zt), (0.3, 0.1, 0.3), DET, (0.55, 0.57, 0.57))
    add("waist_walkway", (0, -0.995, 7.6), (0.55, 0.01, 4.4), DET, (0.38, 0.24, 0.12))
    # Część burtowa: okna przesunięte (prawe z przodu, lewe z tyłu), karabiny .50
    # na stojakach w oknach, skrzynki amunicyjne nad oknami.
    waist = {"R": (5.8, 6.9, 1), "L": (7.1, 8.2, -1)}
    for side, (z0, z1, sg) in waist.items():
        zm = 0.5 * (z0 + z1)
        add("waist_gun_" + side, (sg * 0.72, 0.32, zm), (0.75, 0.13, 0.13), DET)
        add("waist_gun_barrel_" + side, (sg * 1.25, 0.34, zm), (0.4, 0.05, 0.05), DET)
        add("waist_gun_mount_" + side, (sg * 0.98, 0.25, zm), (0.08, 0.3, 0.3), DET)
        add("waist_ammo_box_" + side, (sg * 0.85, 0.48, zm - 0.6), (0.22, 0.32, 0.45), WOOD)
        add("waist_ammo_chute_" + side, (sg * 0.8, 0.3, zm - 0.3), (0.1, 0.08, 0.35), DET)
        # Taśma z amunicją zwisająca z karabinu (ogniwa jak na zdjęciu).
        for k in range(6):
            add(f"waist_belt_{side}{k}", (sg * 0.62, 0.2 - 0.07 * k, zm + 0.04 * k), (0.1, 0.06, 0.03), DET,
                (0.62, 0.52, 0.3), (25, 0, 0))
        add("waist_gun_grip_" + side, (sg * 0.32, 0.32, zm), (0.06, 0.12, 0.16), DET)
        add("waist_gun_sight_" + side, (sg * 0.6, 0.43, zm), (0.03, 0.08, 0.03), DET)
    # --- Nos: bombardier z celownikiem Norden i nawigator ---------------
    add("nose_floor", (0, -1.25, -6.15), (1.3, 0.1, 1.6), S)
    add("bombardier_seat", (0, -0.98, -6.42), (0.3, 0.06, 0.3), SEAT)
    add("bombardier_seat_post", (0, -1.1, -6.42), (0.05, 0.2, 0.05), METAL)
    add("norden_body", (0, -0.6, -6.78), (0.14, 0.2, 0.2), DET, (0.15, 0.15, 0.15))
    add("norden_head", (0, -0.45, -6.75), (0.08, 0.1, 0.12), DET, (0.55, 0.55, 0.55))
    add("norden_eyepiece", (0, -0.38, -6.66), (0.03, 0.05, 0.06), DET)
    add("norden_stand", (0, -0.92, -6.8), (0.08, 0.6, 0.08), DET)
    add("chin_turret_arm", (0.3, 0.05, -6.78), (0.03, 0.4, 0.03), DET)
    add("chin_turret_yoke", (0.3, -0.16, -6.76), (0.2, 0.03, 0.04), DET)
    add("bombardier_panel", (-0.48, -0.55, -6.45), (0.04, 0.25, 0.3), EQ)
    for c in range(4):
        add(f"bombardier_sw_{c}", (-0.455, -0.5, -6.55 + 0.06 * c), (0.02, 0.01, 0.01), DET, (0.7, 0.7, 0.68), (0, 0, -70))
    add("nav_table", (-0.6, -0.5, -5.6), (0.32, 0.04, 0.45), WOOD)
    add("nav_table_map", (-0.6, -0.475, -5.6), (0.26, 0.005, 0.3), DET, (0.86, 0.83, 0.72))
    add("nav_seat", (-0.3, -0.98, -5.6), (0.28, 0.06, 0.28), SEAT)
    add("nav_instruments", (-0.78, 0.05, -5.55), (0.04, 0.16, 0.3), EQ)
    for c in range(3):
        add(f"nav_dial_{c}", (-0.758, 0.05, -5.65 + 0.1 * c), (0.004, 0.06, 0.06), DET, (0.82, 0.8, 0.72))
    for side, sg in (("L", -1), ("R", 1)):
        add("cheek_gun_" + side, (sg * 0.6, -0.3, -6.0), (0.45, 0.07, 0.07), DET)
        add("cheek_gun_grip_" + side, (sg * 0.36, -0.3, -6.0), (0.05, 0.1, 0.1), DET)
    # --- Ogon: strzelec ogonowy (klęczy), podwójne .50 -------------------
    add("tail_floor_1", (0, -0.8, 11.6), (1.2, 0.1, 3.1), S)
    add("tail_floor_2", (0, -0.67, 14.3), (0.9, 0.1, 2.2), S)
    add("tail_wheel_housing", (0, -0.55, 10.8), (0.55, 0.4, 0.6), METAL)
    add("tail_kneel_pad_L", (-0.15, -0.6, 14.62), (0.22, 0.06, 0.3), SEAT)
    add("tail_kneel_pad_R", (0.15, -0.6, 14.62), (0.22, 0.06, 0.3), SEAT)
    add("tail_seat", (0, -0.4, 14.95), (0.2, 0.06, 0.24), SEAT)
    add("tail_seat_post", (0, -0.52, 14.95), (0.04, 0.2, 0.04), METAL)
    for side, sx in (("L", -1), ("R", 1)):
        add("tail_gun_" + side, (sx * 0.09, -0.06, 15.75), (0.06, 0.06, 0.8), DET)
        add("tail_ammo_box_" + side, (sx * 0.38, -0.35, 13.4), (0.16, 0.26, 0.9), WOOD)
        add("tail_ammo_track_" + side, (sx * 0.25, -0.05, 14.4), (0.06, 0.05, 1.6), DET, (0.6, 0.52, 0.3))
    add("tail_gun_cradle", (0, -0.12, 15.42), (0.22, 0.08, 0.12), DET, (0.3, 0.3, 0.3))
    add("tail_gun_sight_post", (0, 0.12, 15.45), (0.012, 0.1, 0.012), DET)
    add("tail_gun_sight_ring", (0, 0.2, 15.45), (0.07, 0.07, 0.006), DET)
    add("tail_glass_end", (0, -0.1, 15.92), (0.9, 0.9, 0.02), G)
    add("nose_glass_tip", (0, -0.3, -7.07), (0.8, 1.4, 0.02), G)

    for d in det:
        boxes.append(d[:4])
    colors = [None] * (len(boxes) - len(det)) + [d[4] for d in det]
    rots = [None] * (len(boxes) - len(det)) + [d[5] for d in det]

    windows = [
        # Wiatrochron z dwóch szyb (słupek środkowy = przerwa) i okna boczne kokpitu.
        (-6.0, -5.32, -55.0, -3.0), (-6.0, -5.32, 3.0, 55.0),
        side_window(-5.25, -4.45, 0.12, 0.72, -1), side_window(-5.25, -4.45, 0.12, 0.72, 1),
        (-5.25, -4.85, -38.0, -14.0), (-5.25, -4.85, 14.0, 38.0),
        # Oszklenie nosa (trzy tafle) i okna policzkowe nawigatora.
        (-7.05, -6.4, -125.0, -44.0), (-7.05, -6.4, -40.0, 40.0), (-7.05, -6.4, 44.0, 125.0),
        (-6.15, -5.7, -105.0, -70.0), (-6.15, -5.7, 70.0, 105.0),
        # Ogon: oszklenie strzelca i okienka boczne.
        (15.3, 15.9, -55.0, 55.0), (14.55, 15.05, -85.0, -50.0), (14.55, 15.05, 50.0, 85.0),
        (-4.1, -3.3, -28.0, 28.0),  # kopuła wieżyczki górnej
        (3.3, 4.1, -22.0, 22.0),    # właz w suficie radia
        side_window(3.0, 3.4, 0.25, 0.6, -1), side_window(3.0, 3.4, 0.25, 0.6, 1),
        side_window(5.8, 6.9, -0.05, 0.75, 1), side_window(7.1, 8.2, -0.05, 0.75, -1),
    ]
    # Obicie tylko na burtach kokpitu pod oknami; reszta kokpitu i nos oliwkowe.
    padding = [(-5.4, -3.3, 80.0, 135.0), (-5.4, -3.3, -135.0, -80.0)]
    olive = [(-7.05, -3.3, -180.0, 180.0)]
    bulk = [(-5.42, 0.6, -0.55, -0.15), (zmap(-2.5), 0.6, 0.8, 9.0),
            (zmap(1.5), 0.6, 0.8, 9.0), (4.55, 0.6, 0.8, 9.0), (10.0, 0.5, -0.35, 9.0)]
    bulk_pad = [1, 1, 1, 1, 0]

    NAN = float("nan")
    st = [(-0.45, -0.35, zs), (0.45, -0.35, zs), (-0.42, -0.35, 3.35),
          (0.0, -0.8, -6.42), (-0.3, -0.8, -5.6), (0.0, -0.49, 14.85)]
    st_names = ["pilot", "copilot", "radio", "bombardier", "navigator", "tail"]
    st_titles = ["fotel pilota", "fotel drugiego pilota", "radiooperator",
                 "bombardier (właz do nosa)", "nawigator (właz do nosa)", "strzelec ogonowy (przejście do ogona)"]
    st_yaw = [0, 0, 90, 0, 90, 180]
    # Właz do nosa: przed wieżyczką górną, między fotelami (lewo: nawigator, prawo: bombardier).
    access = [(NAN, 0, 0), (NAN, 0, 0), (NAN, 0, 0), (0.28, -0.35, -3.75), (-0.28, -0.35, -3.75), (0.0, -0.35, 9.6)]
    spawn = (0, -0.1, round(zmap(6.0), 2))

    def pv3(vals):
        return "PackedVector3Array(" + ", ".join(", ".join(fmt(c) for c in v) for v in vals) + ")"

    def pv4(vals):
        return "PackedVector4Array(" + ", ".join(", ".join(fmt(round(c, 3)) for c in v) for v in vals) + ")"
    return f'''[gd_resource type="Resource" script_class="InteriorData" load_steps=2 format=3]

[ext_resource type="Script" path="res://data/schema/interior_data.gd" id="1_in"]

[resource]
script = ExtResource("1_in")
box_names = PackedStringArray({", ".join('"%s"' % b[0] for b in boxes)})
box_centers = {pv3([b[1] for b in boxes])}
box_sizes = {pv3([b[2] for b in boxes])}
box_kinds = PackedInt32Array({", ".join(str(b[3]) for b in boxes)})
box_colors = PackedColorArray({", ".join(("%s, %s, %s, 1" % tuple(fmt(x) for x in c)) if c else "0, 0, 0, 0" for c in colors)})
box_rotations_deg = {pv3([r if r else (0, 0, 0) for r in rots])}
station_names = PackedStringArray({", ".join('"%s"' % n for n in st_names)})
station_titles = PackedStringArray({", ".join('"%s"' % n for n in st_titles)})
station_positions = {pv3(st)}
station_access = {pv3(access)}
station_yaw_deg = {arr(st_yaw)}
shell_z = {arr([r[0] for r in SHELL])}
shell_center_y = {arr([r[1] for r in SHELL])}
shell_half_width = {arr([r[2] for r in SHELL])}
shell_half_height = {arr([r[3] for r in SHELL])}
shell_exponent = {fmt(SHELL_N)}
shell_windows = {pv4(windows)}
shell_padding = {pv4(padding)}
shell_olive = {pv4(olive)}
bulkheads = {pv4(bulk)}
bulkhead_padded = PackedInt32Array({", ".join(str(b) for b in bulk_pad)})
spawn_position = {v3(spawn)}
exterior_center = Vector3(0, 0, 4.7)
exterior_size = Vector3(2.2, 2.8, 23.8)
source = "Wnętrze M2 wg zdjęć muzealnego B-17 (reference/b17_interior): kokpit z obiciem, wieżyczka górna, komora bombowa z kładką, stojakami i bombami, radiooperator, wieżyczka kulowa, przesunięte okna burtowe. Wymiary przybliżone (HIST-TODO: rysunki Boeinga)."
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
    # Silniki jak w modelu zewnętrznym (piasty śmigieł, tools/import_b17_model.py).
    engines = [(-6.6, -0.18, -3.5), (-3.16, -0.61, -4.0), (3.16, -0.61, -4.0), (6.6, -0.18, -3.5)]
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
                               'source = "Zabudowa silnika: piasta śmigła z modelu zewnętrznego (tools/import_b17_model.py)."']))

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
        ("crew_engineer", 0, (0, 0.0, -3.4), 100, 1.0), ("crew_radio", 0, (0.4, -0.4, 3.2), 100, 1.0),
        ("crew_ball", 0, (0, -1.4, 5.0), 100, 1.0), ("crew_waist_L", 0, (-0.6, -0.4, 7.4), 100, 1.0),
        ("crew_waist_R", 0, (0.6, -0.4, 7.9), 100, 1.0), ("crew_tail", 0, (0, -0.2, 14.8), 100, 1.0),
        ("bombs", 1, (0, -0.6, 0.5), 6000 * 0.45359237, 1.0),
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
                               'source = "Załoga 100 kg z wyposażeniem; bomby 6000 lb; amunicja .50 cal ok. 0.12 kg na nabój z ogniwem. Położenia z wnętrza samolotu testowego."',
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
        ("skid_prop_1", 2, (-6.6, -1.95, -3.6), 0.2, 2e6, 2e5, 0.5, 0, 0.5, 0, False, False, 0),
        ("skid_prop_2", 2, (-3.16, -2.38, -4.1), 0.2, 2e6, 2e5, 0.5, 0, 0.5, 0, False, False, 0),
        ("skid_prop_3", 2, (3.16, -2.38, -4.1), 0.2, 2e6, 2e5, 0.5, 0, 0.5, 0, False, False, 0),
        ("skid_prop_4", 2, (6.6, -1.95, -3.6), 0.2, 2e6, 2e5, 0.5, 0, 0.5, 0, False, False, 0),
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
    load_steps = 14 + len(subs)
    out = [f'[gd_resource type="Resource" script_class="AircraftData" load_steps={load_steps} format=3]', "",
           '[ext_resource type="Script" path="res://data/schema/aircraft_data.gd" id="1_ad"]',
           '[ext_resource type="Script" path="res://data/schema/surface_data.gd" id="2_sd"]',
           '[ext_resource type="Script" path="res://data/schema/engine_install_data.gd" id="3_ei"]',
           '[ext_resource type="Resource" path="res://data/airfoils/generic_wing.tres" id="4_wing"]',
           '[ext_resource type="Resource" path="res://data/airfoils/generic_tail.tres" id="5_tail"]',
           '[ext_resource type="Resource" path="res://data/aircraft/testbox/interior.tres" id="6_int"]',
           '[ext_resource type="PackedScene" path="res://assets/models/b17g/b17g_exterior.glb" id="7_model"]',
           '[ext_resource type="Resource" path="res://data/engines/r1820_97.tres" id="8_eng"]',
           '[ext_resource type="Resource" path="res://data/propellers/hs_23e50.tres" id="9_prop"]',
           '[ext_resource type="Script" path="res://data/schema/tank_data.gd" id="10_tank"]',
           '[ext_resource type="Script" path="res://data/schema/point_mass_data.gd" id="11_pm"]',
           '[ext_resource type="Script" path="res://data/schema/gear_data.gd" id="12_gear"]',
           '[ext_resource type="Resource" path="res://data/aircraft/testbox/cockpit.tres" id="13_cockpit"]', ""]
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
            'exterior_model = ExtResource("7_model")',
            'propeller_nodes = PackedStringArray("prop_1", "prop_2", "prop_3", "prop_4")',
            'source = "Samolot testowy M1 w skali B-17 (rozpiętość, powierzchnia, masa bojowa ok. 25 t). Bezwładność szacowana z rozkładu mas (skrzydło, silniki, kadłub). Generowane przez tools/gen_m1_data.py."',
            'hist_todo = PackedStringArray("Bezwładność pustego płatowca i jego CG to szacunki")', ""]
    with open(os.path.join(ROOT, "data/aircraft/testbox/aircraft.tres"), "w") as f:
        f.write("\n".join(out))


main()
