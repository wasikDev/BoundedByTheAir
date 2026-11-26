## Dryfomierz: wiatr misji wieje w symulacji, ustawiony na prawdziwy znos
## i z dokładnym czasem przejścia przyrząd wylicza wiatr bliski prawdziwemu;
## PPM wpisuje go do planu.
extends GdUnitTestSuite


func _aircraft() -> AircraftNode:
	var origin: WorldOrigin = auto_free(WorldOrigin.new())
	add_child(origin)
	var ac: AircraftNode = AircraftNode.new()
	ac.aircraft_data = load("res://data/aircraft/testbox/aircraft.tres") as AircraftData
	ac.mission = load("res://data/missions/m01_kessen.tres") as MissionData
	ac.start_altitude_m = 6100.0
	ac.start_speed_ms = 100.0
	ac.start_heading_deg = 70.0
	ac.sim_frozen = true
	origin.add_child(ac)
	return ac


func test_groundspeed_from_wire_timing() -> void:
	# 20 000 ft, druty ±8°: 2·6096·tan 8° = 1713 m; w 20 s to 85,7 m/s.
	assert_float(DriftMeter.groundspeed_from_timing(20000.0, 20.0)).is_equal_approx(Units.ms_to_mph(1713.4 / 20.0), 0.5)
	assert_bool(is_nan(DriftMeter.groundspeed_from_timing(20000.0, 0.1))).is_true()


func test_mission_true_wind_blows_in_sim() -> void:
	var ac: AircraftNode = _aircraft()
	var w: Vector3 = ac.fm.atmosphere.wind_at(Units.ft_to_m(25000.0))
	var tw: Vector2 = ac.mission.true_wind_at(25000.0)
	assert_vector(w).is_equal_approx(NavMath.wind_vector_world(tw.x, tw.y), Vector3(0.01, 0.01, 0.01))


func test_aligned_meter_measures_true_wind_and_logs_it() -> void:
	var ac: AircraftNode = _aircraft()
	var dm: DriftMeter = ac.drift_meter
	assert_object(dm).is_not_null()
	# Lot z autopilotem: wiatr znosi samolot z kursu.
	for k: int in 120 * 30:
		ac.autopilot.update(ac.fm, 1.0 / 120.0)
		ac.fm.step(1.0 / 120.0)
	for k: int in 40:
		ac.instruments.step(0.1, ac.fm)
	var drift: float = dm.true_drift_deg()
	assert_float(absf(drift)).is_greater(5.0)
	dm.rotate_grid(drift)
	var v: Vector3 = ac.fm.state.velocity
	var gs: float = Units.ms_to_mph(Vector2(v.x, v.z).length())
	var t: float = 2.0 * Units.ft_to_m(dm.altitude_ft()) * tan(deg_to_rad(DriftMeter.WIRE_DEG)) / Units.mph_to_ms(gs)
	dm.timing_mark()
	dm.timing_s = t
	dm.timing_mark()
	assert_float(dm.groundspeed_mph).is_equal_approx(gs, 0.5)
	var truth: Vector2 = ac.mission.true_wind_at(Units.m_to_ft(ac.fm.state.altitude()))
	assert_float(absf(wrapf(dm.wind.x - truth.x, -180.0, 180.0))).is_less(10.0)
	assert_float(dm.wind.y).is_equal_approx(truth.y, 15.0)
	assert_bool(dm.log_wind()).is_true()
	assert_int(ac.flight_plan.measured_winds.size()).is_equal(1)
