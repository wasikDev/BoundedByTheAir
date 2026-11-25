## Przyrządy pokazują stan symulacji: prędkość przyrządowa, wysokość
## barometryczna z nastawą, kurs, przechylenie, opóźnienie wariometru.
extends GdUnitTestSuite

const TESTBOX: String = "res://data/aircraft/testbox/aircraft.tres"
const DT: float = 1.0 / 60.0


func _fm() -> FlightModel:
	var fm: FlightModel = FlightModel.new(load(TESTBOX) as AircraftData)
	fm.reset_level(3000.0, 75.0, 90.0)
	return fm


func test_airspeed_altitude_heading_in_level_flight() -> void:
	var fm: FlightModel = _fm()
	var fi: FlightInstruments = FlightInstruments.new()
	fi.step(DT, fm)
	var eas_mph: float = Units.ms_to_mph(75.0 * sqrt(ISA.density_ratio(3000.0)))
	assert_float(fi.get_value(&"ias_mph")).is_equal_approx(eas_mph, 1.0)
	assert_float(fi.get_value(&"alt_ft")).is_equal_approx(Units.m_to_ft(3000.0), 30.0)
	assert_float(fi.get_value(&"heading_deg")).is_equal_approx(90.0, 0.1)
	assert_float(fi.get_value(&"rpm/0")).is_equal_approx(2300.0, 1.0)


func test_kollsman_setting_shifts_altimeter() -> void:
	var fm: FlightModel = _fm()
	var fi: FlightInstruments = FlightInstruments.new()
	fi.kollsman_inhg = 30.42
	fi.step(DT, fm)
	assert_float(fi.get_value(&"alt_ft") - Units.m_to_ft(3000.0)).is_equal_approx(500.0, 40.0)


func test_bank_and_turn_signs() -> void:
	var fm: FlightModel = _fm()
	var fi: FlightInstruments = FlightInstruments.new()
	# Przechylenie w prawo = obrót wokół -Z (osie Godota).
	fm.state.orientation = fm.state.orientation * Quaternion(Vector3.FORWARD, deg_to_rad(30.0))
	fm.state.angular_velocity = Vector3(0.0, -deg_to_rad(3.0), 0.0)  # nos w prawo 3°/s
	fi.step(DT, fm)
	assert_float(fi.get_value(&"bank_deg")).is_equal_approx(30.0, 0.5)
	assert_float(fi.get_value(&"turn_rate")).is_equal_approx(1.0, 0.05)


func test_vertical_speed_indicator_lags() -> void:
	var fm: FlightModel = _fm()
	var fi: FlightInstruments = FlightInstruments.new()
	fi.step(DT, fm)
	fm.state.velocity.y = 5.08  # 1000 ft/min
	# Wariometr czuje zmianę ciśnienia statycznego (awionika), więc samolot
	# musi naprawdę się wznosić.
	fm.state.position.y += 5.08 * DT
	fi.step(DT, fm)
	assert_float(fi.get_value(&"vsi_fpm")).is_less(100.0)
	for i: int in 1500:
		fm.state.position.y += 5.08 * DT
		fi.step(DT, fm)
	assert_float(fi.get_value(&"vsi_fpm")).is_equal_approx(1000.0, 10.0)


func test_control_paths_round_trip() -> void:
	var c: ControlInputs = ControlInputs.new()
	c.ensure_engines(4)
	for path: String in ["throttle/2", "prop_lever/1", "cowl_flaps/3", "flaps", "elevator_trim"]:
		c.set_value(path, 0.25)
		assert_float(c.get_value(path)).is_equal_approx(0.25, 1e-6)
	for path: String in ["ignition/0", "starter/3", "feather/1", "gear_down", "parking_brake", "tailwheel_lock"]:
		c.set_value(path, 1.0)
		assert_float(c.get_value(path)).is_equal(1.0)
		c.set_value(path, 0.0)
		assert_float(c.get_value(path)).is_equal(0.0)
	c.set_value("mixture/2", 1.2)
	assert_int(c.engines[2].mixture).is_equal(EngineControls.Mixture.AUTO_LEAN)
	c.set_value("boost", 6.5)
	assert_float(c.engines[3].boost).is_equal(6.5)
	assert_bool(is_nan(c.get_value("nonsense"))).is_true()


func test_radio_compass_points_to_beacon() -> void:
	var fm: FlightModel = _fm()  # kurs 90 (na wschód, +X)
	var fi: FlightInstruments = FlightInstruments.new()
	var p: DVec3 = fm.state.position
	fi.beacon_x = p.x + 20000.0
	fi.beacon_z = p.z
	fi.step(DT, fm)
	assert_float(fi.get_value(&"adf_rel_deg")).is_equal_approx(0.0, 0.5)
	# Radiolatarnia na północy (-Z): przy kursie 90 namiar względny 270.
	fi.beacon_x = p.x
	fi.beacon_z = p.z - 20000.0
	fi.step(DT, fm)
	assert_float(fi.get_value(&"adf_rel_deg")).is_equal_approx(-90.0, 0.5)


func test_navigator_clock_and_magnetic_compass() -> void:
	var fm: FlightModel = _fm()
	var fi: FlightInstruments = FlightInstruments.new()
	fi.clock_start_h = 9.5
	for i: int in 600:
		fi.step(DT, fm)
	assert_float(fi.get_value(&"clock_h")).is_equal_approx(9.5 + 10.0 / 3600.0, 1e-4)
	assert_float(fi.get_value(&"mag_heading_deg")).is_equal_approx(90.0, 1.0)


func test_oxygen_flow_only_above_10000_ft() -> void:
	var fm: FlightModel = _fm()  # 3000 m < 10 000 ft
	var fi: FlightInstruments = FlightInstruments.new()
	fi.step(DT, fm)
	assert_float(fi.get_value(&"o2_flow_lamp")).is_equal(0.0)
	assert_float(fi.get_value(&"oxygen_psi")).is_equal(400.0)
	fm.reset_level(7000.0, 90.0, 0.0)
	var fi2: FlightInstruments = FlightInstruments.new()
	fi2.step(DT, fm)
	assert_float(fi2.get_value(&"o2_flow_lamp")).is_equal(1.0)
	assert_float(fi2.get_value(&"oxygen_psi")).is_less(400.0)
