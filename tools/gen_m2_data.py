#!/usr/bin/env python3
"""Generuje dane napędu M2: silnik Wright R-1820-97 (data/engines) i śmigło
Hamilton Standard 23E50 (data/propellers) z tablicami Ct/Cp liczonymi
teorią elementu łopaty (BEM z poprawką Prandtla na końcówkę).

Uruchom z katalogu repo: python3 tools/gen_m2_data.py
"""
import math, os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))

D = 3.53          # 11 ft 7 in
B = 3
R = D / 2
HUB = 0.18 * R
CHORD_075 = 0.24  # HIST-TODO: łopata 6477A-0, cięciwa szacowana z współczynnika aktywności


def chord(r):
    x = r / R
    return CHORD_075 * (0.85 + 0.6 * x - 0.6 * x * x) / (0.85 + 0.45 - 0.3375)


def airfoil(alpha):
    """Profil łopaty (Clark Y): CL, CD z przeciągnięciem i płaską płytą."""
    a0 = math.radians(-3.5)
    slope = 5.7
    cl_lin = slope * (alpha - a0)
    stall = math.radians(14.0)
    if abs(alpha) <= stall:
        cl = cl_lin
        cd = 0.012 + 0.25 * (alpha - math.radians(1.0)) ** 2
    else:
        flat = 1.1 * math.sin(2 * alpha)
        cl_stall = slope * (math.copysign(stall, alpha) - a0)
        t = min((abs(alpha) - stall) / math.radians(10.0), 1.0)
        cl = cl_stall * (1 - t) * 0.85 + flat * t if t < 1 else flat
        cd = 0.05 + 1.25 * math.sin(alpha) ** 2
    return cl, cd


def bem(J, beta75_deg, n_el=24):
    """Ct, Cp dla posuwu J i kąta łopaty na 0.75R (n = 1 obr/s, rho = 1).

    Na każdym pasku łopaty iteruje prędkość indukowaną osiową vi i obwodową
    vt_i tak, by siła z profilu zgadzała się z teorią strumieniową
    (dT = 4 pi r (V + vi) vi F, dQ = 4 pi r^3 (V + vi) w_t F); działa też
    przy V = 0 (ciąg statyczny)."""
    n = 1.0
    V = J * n * D
    omega = 2 * math.pi * n
    pitch075 = 0.75 * R * math.tan(math.radians(beta75_deg))
    T = 0.0
    Q = 0.0
    dr = (R - HUB) / n_el
    for i in range(n_el):
        r = HUB + (i + 0.5) * dr
        beta = math.atan2(pitch075, r)  # stały skok geometryczny
        c = chord(r)
        vi, wt = 0.0, 0.0
        dT = dQ = 0.0
        for _ in range(300):
            va = V + vi
            vt = omega * r - wt
            phi = math.atan2(va, vt)
            cl, cd = airfoil(beta - phi)
            W2 = va * va + vt * vt
            dT = 0.5 * W2 * B * c * (cl * math.cos(phi) - cd * math.sin(phi))
            dQ = 0.5 * W2 * B * c * (cl * math.sin(phi) + cd * math.cos(phi)) * r
            sphi = max(abs(math.sin(phi)), 1e-3)
            F = max(2 / math.pi * math.acos(min(math.exp(-B / 2 * (R - r) / (r * sphi)), 1.0)), 0.05)
            k = 4 * math.pi * r * F
            # dT = k (V + vi) vi  ->  vi
            if dT >= 0:
                vi_new = (-V + math.sqrt(V * V + 4 * dT / k)) / 2
            else:
                vi_new = -min((-V + math.sqrt(V * V + 4 * (-dT) / k)) / 2, 0.5 * V)  # stan wiatraka
            wt_new = dQ / (k * r * r * max(va, 0.3))
            wt_new = min(max(wt_new, -0.3 * omega * r), 0.3 * omega * r)
            if abs(vi_new - vi) < 1e-6 and abs(wt_new - wt) < 1e-6:
                break
            vi += 0.3 * (vi_new - vi)
            wt += 0.3 * (wt_new - wt)
        T += dT * dr
        Q += dQ * dr
    Ct = T / (n * n * D ** 4)
    Cp = 2 * math.pi * Q / (n * n * D ** 5)
    return Ct, Cp


def fmt(v):
    return ("%.5f" % v).rstrip("0").rstrip(".") if v != int(v) else "%d" % v


def arr(vals):
    return "PackedFloat32Array(" + ", ".join(fmt(v) for v in vals) + ")"


def main():
    js = [round(0.1 * i, 2) for i in range(0, 41)]
    betas = [10, 15, 20, 25, 30, 35, 40, 45, 50, 55, 60, 70, 80, 90]
    cts, cps = [], []
    for b in betas:
        for j in js:
            ct, cp = bem(j, b)
            cts.append(ct)
            cps.append(cp)
    os.makedirs(os.path.join(ROOT, "data/propellers"), exist_ok=True)
    os.makedirs(os.path.join(ROOT, "data/engines"), exist_ok=True)
    with open(os.path.join(ROOT, "data/propellers/hs_23e50.tres"), "w") as f:
        f.write(f'''[gd_resource type="Resource" script_class="PropellerData" load_steps=2 format=3]

[ext_resource type="Script" path="res://data/schema/propeller_data.gd" id="1_pd"]

[resource]
script = ExtResource("1_pd")
id = &"hs_23e50"
diameter_m = {fmt(D)}
blade_count = {B}
blade_area_m2 = 0.36
gear_ratio = 0.5625
inertia_kgm2 = 55.0
rotation = 1
blade_angle_min_deg = 20.0
blade_angle_max_deg = 55.0
feather_angle_deg = 88.0
governor_rate_deg_s = 8.0
feather_rate_deg_s = 6.0
governor_rpm_min = 1200.0
governor_rpm_max = 2500.0
j_values = {arr(js)}
blade_angles_deg = {arr(betas)}
ct_table = {arr(cts)}
cp_table = {arr(cps)}
p_factor = 0.15
source = "Hamilton Standard Hydromatic 23E50, łopaty 6477A-0: średnica 11 ft 7 in, 3 łopaty, przekładnia 0.5625 (9:16). Ct/Cp z teorii elementu łopaty (tools/gen_m2_data.py, profil Clark Y, stały skok geometryczny, poprawka Prandtla)."
hist_todo = PackedStringArray("Cięciwa i skręcenie łopaty 6477A-0 szacowane; skalibrować z wykresami Hamilton Standard", "Zakres kątów łopat (min 20, max 55, chorągiewka 88) i prędkość zmiany skoku do potwierdzenia", "Bezwładność śmigła 55 kg m^2 szacowana (masa ok. 370 lb)")
''')
    with open(os.path.join(ROOT, "data/engines/r1820_97.tres"), "w") as f:
        f.write('''[gd_resource type="Resource" script_class="EngineData" load_steps=2 format=3]

[ext_resource type="Script" path="res://data/schema/engine_data.gd" id="1_ed"]

[resource]
script = ExtResource("1_ed")
id = &"r1820_97"
takeoff_bhp = 1200.0
takeoff_rpm = 2500.0
takeoff_map_inhg = 46.0
rated_bhp = 1000.0
rated_rpm = 2300.0
rated_map_inhg = 38.0
friction_bhp = 120.0
pumping_map_inhg = 8.0
enrichment_map_inhg = 40.0
supercharger_gain = 0.17
throttle_min_flow = 0.34
boost_takeoff_setting = 8.0
turbo_max_rpm = 26400.0
turbo_pressure_ratio_at_max = 3.0
turbo_physical_limit = 1.15
turbo_time_constant_s = 1.5
engine_inertia_kgm2 = 3.0
idle_rpm = 500.0
stall_rpm = 200.0
starter_torque_nm = 900.0
starter_max_rpm = 180.0
max_rpm = 2500.0
overspeed_rpm = 2800.0
cht_max_c = 260.0
cht_max_continuous_c = 232.0
oil_max_c = 95.0
heat_coeff = 1.0
cool_base = 2.62
cool_flow = 0.0303
cht_time_constant_s = 40.0
oil_time_constant_s = 120.0
isfc_rich = 0.545
isfc_lean = 0.41
enrichment_fuel_extra = 0.25
idle_fuel_kg_h = 14.0
oil_capacity_l = 139.7
feather_oil_reserve_l = 10.0
source = "Wright R-1820-97 Cyclone z turbosprężarką GE B-22: start 1200 KM/2500 obr/min/46 inHg, moc nominalna 1000 KM/2300/38 inHg do ok. 25 000 ft, maks. obroty turbiny 26 400 (powszechnie cytowane dane z instrukcji pilota B-17). Model cieplny i tarcia skalibrowany szacunkowo: CHT ok. 230 °C przy starcie, ok. 180-200 °C w przelocie."
hist_todo = PackedStringArray("Limity CHT (260 °C 5 min, 232 °C ciągle) i oleju (95 °C) potwierdzić w AN 01-20EG-1", "Wzmocnienie sprężarki wewnętrznej (MAP bez turbo ok. 35 inHg) szacowane", "Zużycie paliwa (BSFC 0.65 rich / 0.5 lean) szacowane", "Olej 36.9 gal na silnik: potwierdzić", "Temperatura ładunku (intercooler) pominięta")
''')
    # Kontrola: statyka i przelot
    for (j, b) in [(0, 20), (0, 25), (0.6, 25), (1.0, 30), (1.4, 35), (1.6, 40)]:
        ct, cp = bem(j, b)
        print("J %.1f beta %d: Ct %.4f Cp %.4f eta %.2f" % (j, b, ct, cp, (ct * j / cp) if cp > 0 else 0))


main()
