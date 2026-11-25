## Hydraulika, podciśnienie i odladzanie B-17F (S5): wyłącznik ciśnieniowy
## pompy, akumulator i hamulce, siłowniki osłon, pompy podciśnienia z zaworem
## wyboru, odladzacze z rozdzielaczem, lód i opór.
extends GdUnitTestSuite

const TESTBOX: String = "res://data/aircraft/testbox/aircraft.tres"
const DT: float = 1.0 / 120.0
const PSI: float = 6.894757


func _fm(alt: float = 3000.0, tas: float = 75.0) -> FlightModel:
	var fm: FlightModel = FlightModel.new(load(TESTBOX) as AircraftData)
	fm.reset_level(alt, tas)
	fm.controls.parking_brake = false
	return fm


## Krok na stałej wysokości (bez zmiany ciśnienia otoczenia).
static func run(fm: FlightModel, seconds: float) -> void:
	var alt: float = fm.state.position.y
	for i: int in int(seconds / DT):
		fm.step(DT)
		fm.state.position.y = alt


static func brakes(fm: FlightModel, v: float) -> void:
	fm.controls.brake_left = v
	fm.controls.brake_right = v


func _acc_psi(fm: FlightModel) -> float:
	return fm.utility.accumulator.pressure_kpa / PSI


func test_pressure_switch_cycles_pump_between_600_and_800_psi() -> void:
	var fm: FlightModel = _fm()
	run(fm, 30.0)
	var sc: SystemControls = fm.systems.controls
	assert_float(sc.get_value(&"hyd/pump_run")).is_equal(0.0)
	assert_float(_acc_psi(fm)).is_between(780.0, 830.0)
	var pump: DcLoad = fm.systems.role("hyd_pump") as DcLoad
	# Hamowanie zużywa płyn z akumulatora, aż wyłącznik włączy pompę.
	var started_psi: float = -1.0
	var min_psi: float = 9999.0
	for k: int in 20:
		brakes(fm, 1.0)
		run(fm, 1.5)
		brakes(fm, 0.0)
		run(fm, 1.5)
		min_psi = minf(min_psi, _acc_psi(fm))
		if sc.get_value(&"hyd/pump_run") > 0.5:
			started_psi = _acc_psi(fm)
			break
	run(fm, 1.0)
	var amps: float = pump.current
	print("pompa hydr.: włączona przy %.0f psi (min %.0f), prąd %.0f A" % [started_psi, min_psi, amps])
	assert_float(started_psi).is_between(500.0, 640.0)
	assert_float(amps).is_greater(15.0)
	run(fm, 40.0)
	assert_float(sc.get_value(&"hyd/pump_run")).is_equal(0.0)
	assert_float(_acc_psi(fm)).is_greater(780.0)
	assert_float(pump.current).is_less(1.0)


func test_brakes_without_pump_last_a_few_applications() -> void:
	var fm: FlightModel = _fm()
	run(fm, 30.0)
	fm.systems.controls.set_value(&"hyd/pump", 0.0)
	var full: int = 0
	var last: float = 1.0
	for k: int in 25:
		brakes(fm, 1.0)
		run(fm, 2.0)
		last = fm.gear.brake_from_systems.x
		if last > 0.9:
			full += 1
		brakes(fm, 0.0)
		run(fm, 1.0)
		assert_float(fm.gear.brake_from_systems.x).is_less(0.05)
	print("hamulce bez pompy: %d pełnych hamowań, potem %.0f%% siły, akumulator %.0f psi" % [full, last * 100.0, _acc_psi(fm)])
	assert_int(full).is_between(3, 12)
	assert_float(last).is_less(0.5)
	# Pompa ręczna przywraca ciśnienie.
	fm.systems.controls.set_value(&"hyd/hand_pump", 1.0)
	run(fm, 60.0)
	assert_float(_acc_psi(fm)).is_greater(500.0)


func test_cowl_flaps_follow_lever_only_with_hydraulic_pressure() -> void:
	var fm: FlightModel = _fm()
	run(fm, 20.0)
	for c: EngineControls in fm.controls.engines:
		c.cowl_flaps = 0.0
	var t_closed: float = -1.0
	for k: int in 40:
		run(fm, 0.5)
		if fm.engines[0].cowl_position <= 0.001:
			t_closed = (k + 1) * 0.5
			break
	print("osłony silnika 1 zamknięte po %.1f s" % t_closed)
	assert_float(t_closed).is_between(4.0, 15.0)
	# Przestrzelony przewód w lewym skrzydle: płyn ucieka, osłony 1 i 2 stają.
	fm.systems.inject_fault(&"hyd/cowl_line_L", SystemFault.make(SystemFault.Kind.LEAK, 20.0))
	run(fm, 60.0)
	var events: Array[Dictionary] = fm.systems.take_events()
	assert_bool(events.any(func(ev: Dictionary) -> bool: return ev["type"] == &"leak_started" and ev["fluid"] == &"hydraulic")).is_true()
	for c: EngineControls in fm.controls.engines:
		c.cowl_flaps = 1.0
	run(fm, 20.0)
	print("po wycieku: osłona 1 %.2f, osłona 4 %.2f, zbiornik %.1f L" % [fm.engines[0].cowl_position, fm.engines[3].cowl_position,
			fm.systems.fluid(&"hyd").node(&"reservoir").fluid_l])
	assert_float(fm.engines[0].cowl_position).is_less(0.1)
	assert_float(fm.engines[3].cowl_position).is_less(0.1)


func test_vacuum_pump_selector_and_lost_engine() -> void:
	var fm: FlightModel = _fm()
	run(fm, 10.0)
	var cruise: float = fm.systems.get_value(&"suction_inhg")
	# Silnik 2 zatrzymany i zachorągiewkowany: jego pompa stoi.
	fm.controls.engines[1].ignition = false
	fm.controls.engines[1].feather = true
	run(fm, 30.0)
	var lost: float = fm.systems.get_value(&"suction_inhg")
	fm.systems.controls.set_value(&"vac/select", 1.0)
	run(fm, 5.0)
	var switched: float = fm.systems.get_value(&"suction_inhg")
	print("ssanie: przelot %.2f, silnik 2 stoi %.2f, pompa 3 %.2f inHg (obroty 2: %.0f)" % [cruise, lost, switched, fm.engines[1].rpm])
	assert_float(cruise).is_between(3.7, 4.4)
	assert_float(lost).is_less(1.0)
	assert_float(switched).is_between(3.7, 4.4)


func test_vacuum_line_hit_drops_suction() -> void:
	var fm: FlightModel = _fm()
	run(fm, 10.0)
	fm.systems.inject_fault(&"vac/manifold", SystemFault.make(SystemFault.Kind.LEAK, 400.0))
	run(fm, 5.0)
	var s: float = fm.systems.get_value(&"suction_inhg")
	print("ssanie z dziurą 400 mm² w kolektorze: %.2f inHg" % s)
	assert_float(s).is_less(3.0)


func test_deicer_boots_cycle_and_shed_ice() -> void:
	var fm: FlightModel = _fm(4000.0, 80.0)
	var u: UtilityCoupling = fm.utility
	run(fm, 5.0)
	var v: Vector3 = Vector3(0.0, 0.0, -80.0)
	var rho: float = fm.atmosphere.density(4000.0)
	var drag_clean: float = u.drag_body(v, rho).length()
	u.icing_rate_mm_min = 2.0
	run(fm, 120.0)
	var ice: float = u.ice_mm[0]
	var drag_iced: float = u.drag_body(v, rho).length()
	fm.systems.controls.set_value(&"deice/on", 1.0)
	u.icing_rate_mm_min = 0.0
	var inflated: PackedFloat64Array = PackedFloat64Array([0.0, 0.0, 0.0])
	var peak_psi: float = 0.0
	var min_suction: float = 99.0
	for i: int in int(45.0 / 0.25):
		run(fm, 0.25)
		for g: int in 3:
			inflated[g] = maxf(inflated[g], u.boot_inflation[g])
		peak_psi = maxf(peak_psi, fm.systems.get_value(&"deicer_psi"))
		min_suction = minf(min_suction, fm.systems.get_value(&"suction_inhg"))
	print("lód po 2 min: %.1f mm, opór %.0f -> %.0f N; odladzanie: %.1f psi, lód %s mm, ssanie min %.2f inHg" % [
			ice, drag_clean, drag_iced, peak_psi, u.ice_mm, min_suction])
	assert_float(drag_clean).is_less(1.0)
	assert_float(ice).is_between(3.5, 4.5)
	assert_float(drag_iced).is_greater(300.0)
	assert_float(peak_psi).is_between(6.0, 14.0)
	for g: int in 3:
		assert_float(inflated[g]).is_equal(1.0)
		assert_float(u.ice_mm[g]).is_less(0.5)
	# Odladzacze wysysane do kolektora: chwilowy spadek ssania, ale żyroskopy dalej kręcą.
	assert_float(min_suction).is_greater(2.5)
	fm.systems.controls.set_value(&"deice/on", 0.0)
	run(fm, 15.0)
	assert_float(u.drag_body(v, rho).length()).is_less(150.0)
