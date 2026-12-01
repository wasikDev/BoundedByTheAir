## Wskazania przyrządów z epoki liczone z prawdziwego stanu symulacji,
## z bezwładnością przyrządów (nie z "idealnych" wartości FDM):
## prędkościomierz z ciśnienia dynamicznego (kalibrowany na ISA 0 m),
## wysokościomierz barometryczny z nastawą Kollsmana, wariometr z
## opóźnieniem, żyroskopy (horyzont, kurs), zakrętomierz z kulką, przyrządy
## silników. Odczyty w `values` pod kluczami (np. "ias_mph", "rpm/2").
class_name FlightInstruments
extends RefCounted

const VSI_TAU_S: float = 2.5
const IAS_TAU_S: float = 0.25
const ALT_TAU_S: float = 0.3
const NEEDLE_TAU_S: float = 0.4

## Nastawa wysokościomierza [inHg].
var kollsman_inhg: float = 29.92
## Zegar pokładowy: godzina startu misji [h] i czas od startu [s].
var clock_start_h: float = 9.5
var elapsed_s: float = 0.0
## Radiolatarnia dla radiokompasu (pozycja w świecie, x/z) [m].
## HIST-TODO: radiolatarnie z mapy misji; na razie jedna przy lotnisku.
var beacon_x: float = 0.0
var beacon_z: float = 0.0
## Instalacja tlenowa (niskociśnieniowa, ok. 400 psi pełna) [psi].
var oxygen_psi: float = 400.0
var values: Dictionary = {}
var _initialized: bool = false


func step(dt: float, fm: FlightModel) -> void:
	var s: RigidState = fm.state
	var alt: float = s.altitude()
	var rho: float = fm.atmosphere.density(alt)
	var b: Basis = s.basis()
	# Prędkościomierz: q z rurki Pitota, skala kalibrowana na gęstość ISA 0 m.
	var v_body: Vector3 = b.transposed() * (s.velocity - fm.atmosphere.wind_at(alt))
	var q: float = 0.5 * rho * maxf(-v_body.z, 0.0) ** 2
	var ias: float = Units.ms_to_mph(sqrt(2.0 * q / ISA.RHO0))
	# Wysokościomierz: wysokość ciśnieniowa z nastawą (ok. 1000 ft na inHg).
	var p_inhg: float = ISA.pressure(alt) / Units.INHG_TO_PA
	var alt_ft: float = Units.m_to_ft(_pressure_altitude(p_inhg)) + (kollsman_inhg - 29.92) * 1000.0
	var fwd: Vector3 = -b.z
	var pitch: float = rad_to_deg(asin(clampf(fwd.y, -1.0, 1.0)))
	var bank: float = rad_to_deg(atan2(b.x.y, b.y.y)) * -1.0
	var heading: float = wrapf(rad_to_deg(atan2(fwd.x, -fwd.z)), 0.0, 360.0)
	# Zakrętomierz: prędkość kątowa wokół pionu samolotu (standard: 3°/s = 1).
	var turn: float = rad_to_deg(-s.angular_velocity.y) / 3.0
	var slip: float = clampf(-fm.load_factor_body().x * 4.0, -1.0, 1.0)
	_smooth(dt, &"ias_mph", ias, IAS_TAU_S)
	_smooth(dt, &"alt_ft", alt_ft, ALT_TAU_S)
	_smooth(dt, &"vsi_fpm", Units.m_to_ft(s.velocity.y) * 60.0, VSI_TAU_S)
	values[&"pitch_deg"] = pitch
	values[&"bank_deg"] = bank
	values[&"heading_deg"] = heading
	_smooth(dt, &"turn_rate", turn, NEEDLE_TAU_S)
	_smooth(dt, &"slip", slip, NEEDLE_TAU_S)
	for i: int in fm.engines.size():
		var e: Powerplant = fm.engines[i]
		_smooth(dt, StringName("rpm/%d" % i), e.rpm, NEEDLE_TAU_S)
		_smooth(dt, StringName("map/%d" % i), e.map_inhg, NEEDLE_TAU_S)
		_smooth(dt, StringName("cht/%d" % i), e.cht_c, NEEDLE_TAU_S)
		_smooth(dt, StringName("oil/%d" % i), e.oil_temp_c, NEEDLE_TAU_S)
		# Ciśnienie oleju: ok. 70 psi na obrotach, spada bez oleju.
		var oil_psi: float = 0.0 if e._oil_pressure_lost() else clampf(e.rpm / 2300.0, 0.0, 1.0) * 75.0
		_smooth(dt, StringName("oil_psi/%d" % i), oil_psi, NEEDLE_TAU_S)
		_smooth(dt, StringName("carb_air_c/%d" % i), e.carb_air_c, NEEDLE_TAU_S * 5.0)
	var fuel_gal: float = 0.0
	for l: float in fm.mass_model.fuel_l:
		fuel_gal += l / Units.USGAL_TO_L
	values[&"fuel_gal"] = fuel_gal
	values[&"flaps_pct"] = fm.flap_position * 100.0
	values[&"gear_down_lamp"] = 1.0 if fm.gear.extension >= 0.999 else 0.0
	values[&"gear_up_lamp"] = 1.0 if fm.gear.extension <= 0.001 else 0.0
	values[&"gear_moving_lamp"] = 1.0 if fm.gear.extension > 0.001 and fm.gear.extension < 0.999 else 0.0
	# Termometr powietrza zewnętrznego (ISA) i podciśnienie dla żyroskopów:
	# pompy próżniowe na silnikach wewnętrznych (HIST-TODO: które silniki),
	# ok. 4 inHg od ok. 1000 obr/min.
	values[&"fat_c"] = ISA.temperature(alt) - 273.15
	var pump_rpm: float = 0.0
	for i: int in [1, 2]:
		if i < fm.engines.size():
			pump_rpm = maxf(pump_rpm, fm.engines[i].rpm)
	_smooth(dt, &"suction_inhg", clampf(pump_rpm / 1000.0, 0.0, 1.0) * 4.0, NEEDLE_TAU_S)
	_navigator(dt, fm, heading, turn)
	# Hydraulika, napięcie instalacji, przepływ tlenu pilotów, gaźnik.
	var gen_rpm: float = 0.0
	for e: Powerplant in fm.engines:
		gen_rpm = maxf(gen_rpm, e.rpm)
	_smooth(dt, &"hyd_psi", 800.0 if gen_rpm > 600.0 else 0.0, NEEDLE_TAU_S * 3.0)
	_smooth(dt, &"volts", 28.0 if gen_rpm > 1000.0 else 24.0, NEEDLE_TAU_S)
	var on_oxygen: bool = values.get(&"alt_ft", 0.0) > 10000.0
	_smooth(dt, &"oxy_flow", 1.0 if on_oxygen and oxygen_psi > 50.0 and fposmod(elapsed_s, 4.0) < 1.6 else 0.0, 0.15)
	# Termometr powietrza gaźnika: przełączany na silniki (HIST-TODO), tu silnik 1.
	var carb_c: float = fm.engines[0].carb_air_c if not fm.engines.is_empty() else values[&"fat_c"]
	_smooth(dt, &"carb_air_c", carb_c, NEEDLE_TAU_S * 5.0)
	values[&"boost"] = fm.controls.engines[0].boost if not fm.controls.engines.is_empty() else 0.0
	# Instalacje pokładowe (docs/SYSTEMS.md): ich czujniki zastępują
	# przybliżenia powyżej (np. "volts" z szyny głównej).
	if fm.systems != null:
		for k: Variant in fm.systems.values:
			values[k] = fm.systems.values[k]
	# Woltomierz prądu przemiennego (panel mechanika): inwertery 115 V
	# zasilane z szyny 24 V. HIST-TODO: przełącznik inwerterów.
	_smooth(dt, &"ac_volts", 115.0 if values.get(&"volts", 0.0) > 20.0 else 0.0, NEEDLE_TAU_S)
	# Awionika (docs/AIRFRAME.md): to, co naprawdę pokazują przyrządy —
	# przez Pitot/statykę, żyroskopy i mechanizmy tarcz (usterki, szybki).
	if fm.avionics != null:
		fm.avionics.step(dt, fm, values, kollsman_inhg)
	_initialized = true


## Czy radiokompas ma prąd (true bez instalacji pokładowej).
static func adf_powered(fm: FlightModel) -> bool:
	if fm.systems == null:
		return true
	var ld: DcLoad = fm.systems.element(&"elec/radio_compass") as DcLoad
	return ld == null or ld.current > 0.5


## Przyrządy nawigatora: zegar, radiokompas (namiar względny na
## radiolatarnię), kompas magnetyczny z bezwładnością i wahaniem w zakręcie,
## tlen (spadek ciśnienia przy oddychaniu powyżej 10 000 ft, wskaźnik
## przepływu A-12 mruga przy każdym wdechu).
func _navigator(dt: float, fm: FlightModel, heading: float, turn: float) -> void:
	elapsed_s += dt
	values[&"clock_h"] = fposmod(clock_start_h + elapsed_s / 3600.0, 12.0)
	var p: DVec3 = fm.state.position
	var to_beacon: float = rad_to_deg(atan2(beacon_x - p.x, -(beacon_z - p.z)))
	# Radiokompas SCR-269 działa tylko zasilony (włącznik COMPASS
	# radiooperatora, odbiornik "radio_compass" w instalacji 24 V); bez
	# prądu wskazówka zostaje tam, gdzie stanęła.
	# Pulpit radiowy pilotów (PilotRadio): tryb CONTROL i zakres BAND
	# radiokompasu, sygnał radiolatarni (miernik LOOP), tarcze odbiorników.
	var sc: SystemControls = fm.controls.systems
	var mode: int = PilotRadio.adf_mode(sc)
	var band: int = PilotRadio.adf_band(sc)
	var dist: float = Vector2(beacon_x - p.x, beacon_z - p.z).length()
	var sgl: float = PilotRadio.adf_signal(mode, band, adf_powered(fm), dist)
	_smooth(dt, &"adf_signal", sgl, 0.6)
	values[&"adf_tuner_frac"] = PilotRadio.adf_tuner_fraction(band)
	for u: int in 3:
		values[StringName("cmd_tune_%d" % (u + 1))] = PilotRadio.get_value(sc, "radio/cmd_tune_%d" % (u + 1))
	# Słuchawki pilotów (FoleyAudio): radiokompas i odbiorniki dowódcze.
	var cmd: DcLoad = fm.systems.element(&"elec/command_radio") as DcLoad if fm.systems != null else null
	var hs: Dictionary = PilotRadio.headset(sc, sgl, cmd == null or cmd.current > 0.5)
	for k: String in ["noise", "tone", "voice", "tone_hz", "station"]:
		values[StringName("pilot_rx_" + k)] = float(hs[k])
	if PilotRadio.adf_points(mode, sgl):
		values[&"adf_rel_deg"] = wrapf(to_beacon - heading, -180.0, 180.0)
	elif not values.has(&"adf_rel_deg"):
		values[&"adf_rel_deg"] = 0.0
	# Powtarzacz radiokompasu nawigatora: zasilany z tablicy ELECTRICAL
	# EQUIPMENT (POWER i RADIO), bez prądu wskazówka stoi.
	if sc == null or (sc.is_on(&"nav/power") and sc.is_on(&"nav/radio")) or not values.has(&"nav_adf_rel_deg"):
		values[&"nav_adf_rel_deg"] = values[&"adf_rel_deg"]
	# Kompas magnetyczny: karta dogania kurs z opóźnieniem, w zakręcie
	# wychyla się (błąd przechylenia) proporcjonalnie do prędkości zakrętu.
	var mag_target: float = heading + clampf(turn, -2.0, 2.0) * 6.0
	if not values.has(&"mag_heading_deg"):
		values[&"mag_heading_deg"] = mag_target
	var cur: float = values[&"mag_heading_deg"]
	cur += wrapf(mag_target - cur, -180.0, 180.0) * clampf(dt / 1.2, 0.0, 1.0)
	values[&"mag_heading_deg"] = fposmod(cur, 360.0)
	var alt_ft: float = values.get(&"alt_ft", 0.0)
	var on_oxygen: bool = alt_ft > 10000.0
	if on_oxygen:
		oxygen_psi = maxf(oxygen_psi - dt * 0.02, 0.0)
	values[&"oxygen_psi"] = oxygen_psi
	# Wdech co ~4 s; przepływ (mrugnięcie) przez ok. 1/3 cyklu.
	values[&"o2_flow_lamp"] = 1.0 if on_oxygen and oxygen_psi > 0.0 and fposmod(elapsed_s, 4.0) < 1.4 else 0.0


func get_value(key: StringName) -> float:
	return float(values.get(key, 0.0))


## Wartość pokazywana przez konkretną tarczę (z jej usterkami), a gdy
## awionika jej nie liczy — wspólna wartość klucza.
func dial_value(dial: StringName, key: StringName) -> float:
	var dk: StringName = StringName("%s@%s" % [dial, key])
	if values.has(dk):
		return float(values[dk])
	return float(values.get(key, 0.0))


func _smooth(dt: float, key: StringName, target: float, tau: float) -> void:
	if not _initialized or not values.has(key):
		values[key] = target
		return
	var v: float = values[key]
	values[key] = v + (target - v) * clampf(dt / tau, 0.0, 1.0)


## Wysokość ciśnieniowa ISA (troposfera) z ciśnienia [inHg] w metrach.
static func _pressure_altitude(p_inhg: float) -> float:
	return 44330.8 * (1.0 - pow(p_inhg / 29.92, 0.190263))
