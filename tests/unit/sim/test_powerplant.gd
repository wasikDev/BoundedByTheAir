## Napęd: R-1820-97 + turbo GE + Hamilton Standard. Punkty znamionowe
## z instrukcji, regulator obrotów, turbo do wysokości krytycznej,
## chorągiewkowanie, rozbiegnięcie bez oleju, przegrzanie, rozruch.
extends GdUnitTestSuite

const DT: float = 1.0 / 120.0

var _pp: Powerplant
var _c: EngineControls


func before_test() -> void:
	var data: AircraftData = load("res://data/aircraft/testbox/aircraft.tres") as AircraftData
	_pp = Powerplant.new(data.engines[0])
	_c = EngineControls.new()


func _run(seconds: float, altitude_m: float, airspeed: float) -> void:
	var rho: float = ISA.density(altitude_m)
	var p: float = ISA.pressure(altitude_m)
	var t: float = ISA.temperature(altitude_m) - Units.ZERO_C_IN_K
	for i: int in int(seconds / DT):
		_pp.step(DT, _c, rho, p, t, Vector3(0.0, 0.0, -airspeed))


func test_takeoff_power_at_sea_level() -> void:
	_pp.set_running(2500.0, 150.0)
	_c.throttle = 1.0
	_c.boost = 8.0
	_c.prop_lever = 1.0
	_run(20.0, 0.0, 0.0)
	print("takeoff: map=%.1f rpm=%.0f bhp=%.0f thrust=%.0f beta=%.1f" % [_pp.map_inhg, _pp.rpm, _pp.bhp, _pp.thrust_n, _pp.blade_angle_deg])
	assert_float(_pp.map_inhg).is_between(44.5, 47.5)
	assert_float(_pp.rpm).is_between(2450.0, 2550.0)
	assert_float(_pp.bhp).is_between(1140.0, 1260.0)
	assert_float(_pp.thrust_n).is_between(14000.0, 21000.0)


func test_rated_power_held_to_critical_altitude() -> void:
	_pp.set_running(2300.0)
	_c.throttle = 1.0
	_c.prop_lever = inverse_lerp(1200.0, 2500.0, 2300.0)
	# Pokrętło na 38 inHg (moc nominalna).
	var no_turbo: float = _pp.boost_target_map(0.0)
	_c.boost = 8.0 * (38.0 - no_turbo) / (46.0 - no_turbo)
	_run(30.0, Units.ft_to_m(25000.0), 100.0)
	print("25k ft: map=%.1f bhp=%.0f turbo=%.0f" % [_pp.map_inhg, _pp.bhp, _pp.turbo_rpm])
	assert_float(_pp.map_inhg).is_between(37.0, 39.0)
	assert_float(_pp.bhp).is_between(930.0, 1070.0)
	assert_float(_pp.turbo_rpm).is_between(22000.0, 26400.0 * 1.02)
	assert_float(_pp.turbo_health).is_equal(1.0)


func test_turbo_overspeed_high_and_hard() -> void:
	_pp.set_running(2500.0)
	_c.throttle = 1.0
	_c.boost = 10.0
	_run(120.0, Units.ft_to_m(30000.0), 110.0)
	print("30k ft boost 10: turbo=%.0f health=%.2f" % [_pp.turbo_rpm, _pp.turbo_health])
	assert_float(_pp.turbo_health).is_less(1.0)


func test_governor_holds_rpm_when_speed_changes() -> void:
	_pp.set_running(2300.0)
	_c.throttle = 0.8
	_c.boost = 6.0
	_c.prop_lever = inverse_lerp(1200.0, 2500.0, 2300.0)
	_run(15.0, 3000.0, 60.0)
	var beta_slow: float = _pp.blade_angle_deg
	assert_float(_pp.rpm).is_between(2270.0, 2330.0)
	_run(20.0, 3000.0, 100.0)
	assert_float(_pp.rpm).is_between(2270.0, 2330.0)
	assert_float(_pp.blade_angle_deg).is_greater(beta_slow + 3.0)


func test_feathering_stops_windmilling_prop() -> void:
	_pp.set_running(2300.0)
	_c.throttle = 0.0
	_c.ignition = false
	_c.feather = true
	_run(20.0, 3000.0, 70.0)
	print("feathered: beta=%.1f rpm=%.0f thrust=%.0f" % [_pp.blade_angle_deg, _pp.rpm, _pp.thrust_n])
	assert_float(_pp.blade_angle_deg).is_equal_approx(88.0, 0.5)
	assert_float(_pp.rpm).is_less(120.0)
	assert_bool(_pp.running).is_false()


func test_no_oil_means_no_feathering_and_runaway() -> void:
	_pp.set_running(2300.0)
	_pp.oil_l = 0.0
	_c.throttle = 0.0
	_c.ignition = false
	_c.feather = true
	_run(30.0, 3000.0, 100.0)
	print("no oil: beta=%.1f rpm=%.0f" % [_pp.blade_angle_deg, _pp.rpm])
	assert_float(_pp.blade_angle_deg).is_less(30.0)
	assert_float(_pp.rpm).is_greater(2300.0)


func test_ground_run_overheats_with_cowls_closed() -> void:
	_pp.set_running(2300.0, 150.0)
	_c.throttle = 1.0
	_c.boost = 8.0
	_c.cowl_flaps = 0.0
	var max_cht: float = 0.0
	for i: int in 300:
		_run(1.0, 0.0, 0.0)
		max_cht = maxf(max_cht, _pp.cht_c)
	print("ground run: max cht=%.0f health=%.2f" % [max_cht, _pp.engine_health])
	assert_float(max_cht).is_greater(260.0)
	assert_float(_pp.engine_health).is_less(1.0)


func test_cruise_temperatures_in_limits() -> void:
	_pp.set_running(2100.0, 180.0)
	_c.throttle = 0.75
	_c.boost = 5.0
	_c.prop_lever = inverse_lerp(1200.0, 2500.0, 2100.0)
	_c.mixture = EngineControls.Mixture.AUTO_LEAN
	_c.cowl_flaps = 0.0
	_run(600.0, Units.ft_to_m(20000.0), 85.0)
	print("cruise: map=%.1f bhp=%.0f cht=%.0f oil=%.0f fuel=%.0f kg/h" % [_pp.map_inhg, _pp.bhp, _pp.cht_c, _pp.oil_temp_c, _pp.fuel_flow_kg_h])
	assert_float(_pp.cht_c).is_between(140.0, 232.0)
	assert_float(_pp.oil_temp_c).is_between(40.0, 95.0)
	assert_float(_pp.engine_health).is_equal(1.0)


func test_starter_brings_engine_to_idle() -> void:
	_pp.set_stopped(15.0)
	_c.throttle = 0.1
	_c.ignition = true
	_c.starter = true
	_run(5.0, 0.0, 0.0)
	_c.starter = false
	_run(10.0, 0.0, 0.0)
	print("start: running=%s rpm=%.0f map=%.1f" % [_pp.running, _pp.rpm, _pp.map_inhg])
	assert_bool(_pp.running).is_true()
	assert_float(_pp.rpm).is_between(600.0, 1500.0)
	# Przepustnica zamknięta: bieg jałowy.
	_c.throttle = 0.0
	_run(15.0, 0.0, 0.0)
	print("idle: rpm=%.0f map=%.1f" % [_pp.rpm, _pp.map_inhg])
	assert_bool(_pp.running).is_true()
	assert_float(_pp.rpm).is_between(400.0, 900.0)


func test_engine_stops_on_mixture_cutoff() -> void:
	_pp.set_running(1000.0)
	_c.throttle = 0.1
	_c.mixture = EngineControls.Mixture.CUTOFF
	_run(20.0, 0.0, 0.0)
	assert_bool(_pp.running).is_false()
	assert_float(_pp.rpm).is_less(50.0)
