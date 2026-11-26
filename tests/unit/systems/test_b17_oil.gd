## Instalacja olejowa B-17F (S4): ciśnienie zależne od lepkości, rezerwa
## chorągiewkowania, regulator turbo olejowy, rozcieńczanie, intercoolery.
extends GdUnitTestSuite

const TESTBOX: String = "res://data/aircraft/testbox/aircraft.tres"
const DT: float = 1.0 / 120.0


func _fm(alt: float = 3000.0, tas: float = 75.0) -> FlightModel:
	var fm: FlightModel = FlightModel.new(load(TESTBOX) as AircraftData)
	fm.reset_level(alt, tas)
	return fm


## Krok z przypiętą temperaturą oleju (NAN = bez zmian) i wysokością.
static func run(fm: FlightModel, seconds: float, oil_c: float = NAN, alt: float = NAN) -> void:
	for i: int in int(seconds / DT):
		if not is_nan(oil_c):
			for e: Powerplant in fm.engines:
				e.oil_temp_c = oil_c
		fm.step(DT)
		if not is_nan(alt):
			fm.state.position.y = alt


static func throttle(fm: FlightModel, t: float, boost: float = -1.0) -> void:
	for c: EngineControls in fm.controls.engines:
		c.throttle = t
		if boost >= 0.0:
			c.boost = boost


func _oil_psi_at(oil_c: float) -> float:
	var fm: FlightModel = _fm()
	throttle(fm, 0.6)
	run(fm, 15.0, oil_c)
	return fm.systems.get_value(&"oil_psi/1")


func test_oil_pressure_falls_as_oil_warms() -> void:
	var cold: float = _oil_psi_at(10.0)
	var normal: float = _oil_psi_at(75.0)
	var hot: float = _oil_psi_at(105.0)
	print("ciśnienie oleju: 10 °C %.0f psi, 75 °C %.0f psi, 105 °C %.0f psi" % [cold, normal, hot])
	assert_float(normal).is_between(60.0, 85.0)
	assert_float(cold).is_greater(normal + 15.0)
	assert_float(hot).is_less(normal - 3.0)


func test_oil_leak_stops_at_feather_reserve_engine_loses_pressure_but_can_feather() -> void:
	var fm: FlightModel = _fm()
	throttle(fm, 0.6)
	run(fm, 5.0, 75.0)
	var net: FluidNetwork = fm.systems.fluid(&"oil_2")
	# Sam olej, bez pożaru gondoli (ogień od wycieku: test_b17_fire).
	fm.systems.fire.enabled = false
	# Przestrzelona chłodnica: olej wraca za burtę, zbiornik pustoszeje do rury ssącej.
	fm.systems.inject_fault(&"oil_2/cooler", SystemFault.make(SystemFault.Kind.LEAK, 150.0))
	var e: Powerplant = fm.engines[1]
	var lost_at: float = -1.0
	for k: int in 400:
		run(fm, 1.0, 75.0)
		if e._oil_pressure_lost():
			lost_at = k
			break
	print("ciśnienie oleju zanikło po %.0f s, zostało %.1f L w zbiorniku" % [lost_at, net.node(&"tank").fluid_l])
	assert_float(lost_at).is_greater(10.0)
	assert_float(net.node(&"tank").fluid_l).is_greater(8.0)  # rezerwa pod rurą ssącą
	var events: Array[Dictionary] = fm.systems.take_events()
	assert_bool(events.any(func(ev: Dictionary) -> bool: return ev["type"] == &"leak_started" and ev["fluid"] == &"oil")).is_true()
	var health0: float = e.engine_health
	run(fm, 5.0, 75.0)
	assert_float(e.engine_health).is_less(health0)
	fm.controls.engines[1].feather = true
	run(fm, 15.0, 75.0)
	assert_float(e.blade_angle_deg).is_equal_approx(e.prop.feather_angle_deg, 0.5)


func _overboost(oil_c: float) -> Vector2:
	var fm: FlightModel = _fm(6000.0, 90.0)
	throttle(fm, 0.4, 8.0)
	run(fm, 30.0, oil_c, 6000.0)
	throttle(fm, 1.0)
	var e: Powerplant = fm.engines[1]
	var peak: float = 0.0
	for i: int in int(20.0 / DT):
		run(fm, DT, oil_c, 6000.0)
		peak = maxf(peak, e.map_inhg)
	return Vector2(peak, e.boost_target_map(8.0))


func test_cold_oil_makes_turbo_regulator_overboost() -> void:
	var cold: Vector2 = _overboost(5.0)
	var warm: Vector2 = _overboost(80.0)
	print("szczyt MAP po pchnięciu przepustnicy: zimny olej %.1f, ciepły %.1f (zadane %.1f inHg)" % [cold.x, warm.x, warm.y])
	assert_float(warm.x).is_less(warm.y + 1.5)
	assert_float(cold.x).is_greater(cold.y + 5.0)


func test_turbo_loses_boost_without_oil_pressure() -> void:
	var fm: FlightModel = _fm(7000.0, 95.0)
	throttle(fm, 0.9, 8.0)
	run(fm, 20.0, 75.0, 7000.0)
	var e: Powerplant = fm.engines[2]
	var map0: float = e.map_inhg
	fm.systems.inject_fault(&"oil_3/gallery", SystemFault.make(SystemFault.Kind.LEAK, 400.0))
	run(fm, 40.0, 75.0, 7000.0)
	print("MAP silnika 3 na 7000 m: %.1f -> %.1f inHg bez ciśnienia oleju" % [map0, e.map_inhg])
	assert_bool(e.turbo_reg_pressure_ok).is_false()
	assert_float(e.map_inhg).is_less(map0 - 10.0)


func test_oil_dilution_thins_cold_oil_then_boils_off() -> void:
	var plain: FlightModel = _fm()
	var dil: FlightModel = _fm()
	throttle(plain, 0.5)
	throttle(dil, 0.5)
	dil.systems.controls.set_value(&"oil/dilute_2", 1.0)
	run(plain, 120.0, 20.0)
	run(dil, 120.0, 20.0)
	dil.systems.controls.set_value(&"oil/dilute_2", 0.0)
	var fuel_in_oil: float = dil.dilution_l[1]
	var tank_plain: float = plain.systems.fluid(&"oil_2").node(&"tank").fluid_l
	var tank_dil: float = dil.systems.fluid(&"oil_2").node(&"tank").fluid_l
	# Rzadszy olej: przy tym samym ciśnieniu przez łożyska płynie go więcej.
	var flow_plain: float = plain.systems.fluid(&"oil_2").link(&"bearings").flow_l_s
	var flow_dil: float = dil.systems.fluid(&"oil_2").link(&"bearings").flow_l_s
	print("rozcieńczanie 2 min: %.1f L paliwa w oleju, przepływ przez łożyska w 20 °C %.2f -> %.2f L/s" % [fuel_in_oil, flow_plain, flow_dil])
	assert_float(fuel_in_oil).is_between(5.0, 8.0)
	assert_float(tank_dil - tank_plain).is_equal_approx(fuel_in_oil, 0.5)
	assert_float(flow_dil).is_greater(flow_plain * 1.3)
	# Gorący olej: paliwo odparowuje.
	run(dil, 300.0, 85.0)
	assert_float(dil.dilution_l[1]).is_less(fuel_in_oil * 0.9)


func test_intercooler_shutters_set_carburetor_air_temperature() -> void:
	var fm: FlightModel = _fm(7000.0, 95.0)
	throttle(fm, 1.0, 8.0)
	run(fm, 15.0, 75.0, 7000.0)
	var open_c: float = fm.engines[0].carb_air_c
	fm.systems.controls.set_value(&"turbo/intercooler_1", 0.0)
	run(fm, 2.0, 75.0, 7000.0)
	var closed_c: float = fm.engines[0].carb_air_c
	print("powietrze gaźnika na 7000 m: klapki otwarte %.0f °C, zamknięte %.0f °C" % [open_c, closed_c])
	assert_float(closed_c).is_greater(open_c + 10.0)
