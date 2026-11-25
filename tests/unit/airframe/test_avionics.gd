## Awionika (docs/AIRFRAME.md §1–2): przyrządy ciśnieniowe przez instalację
## Pitota i statyki, żyroskopy na podciśnieniu, mechanizmy tarcz.
extends GdUnitTestSuite

const TESTBOX: String = "res://data/aircraft/testbox/aircraft.tres"
const DT: float = 1.0 / 60.0


func _fm() -> FlightModel:
	var fm: FlightModel = FlightModel.new(load(TESTBOX) as AircraftData)
	fm.reset_level(3000.0, 75.0, 90.0)
	return fm


func _run(fi: FlightInstruments, fm: FlightModel, seconds: float) -> void:
	for i: int in int(seconds / DT):
		fi.step(DT, fm)


func test_testbox_has_avionics_for_every_dial() -> void:
	var fm: FlightModel = _fm()
	assert_object(fm.avionics).is_not_null()
	assert_int(fm.avionics.units.size()).is_equal((load(TESTBOX) as AircraftData).cockpit.instruments.size())
	assert_int(fm.avionics.unit(&"ias").feed).is_equal(InstrumentUnit.Feed.ASI)
	assert_int(fm.avionics.unit(&"rpm/2").feed).is_equal(InstrumentUnit.Feed.TACH)


func test_pitot_static_matches_flight_in_level_flight() -> void:
	var fm: FlightModel = _fm()
	var fi: FlightInstruments = FlightInstruments.new()
	_run(fi, fm, 1.0)
	var eas_mph: float = Units.ms_to_mph(75.0 * sqrt(ISA.density_ratio(3000.0)))
	assert_float(fi.get_value(&"ias_mph")).is_equal_approx(eas_mph, 1.5)
	assert_float(fi.dial_value(&"ias", &"ias_mph")).is_equal_approx(eas_mph, 1.5)
	assert_float(fi.get_value(&"alt_ft")).is_equal_approx(Units.m_to_ft(3000.0), 30.0)
	assert_float(fi.get_value(&"vsi_fpm")).is_equal_approx(0.0, 30.0)


func test_blocked_pitot_with_open_drain_reads_zero() -> void:
	var fm: FlightModel = _fm()
	var fi: FlightInstruments = FlightInstruments.new()
	_run(fi, fm, 0.5)
	fm.avionics.pitot.pitot_block = 1.0
	_run(fi, fm, 12.0)
	assert_float(fi.get_value(&"ias_mph")).is_less(5.0)


func test_blocked_pitot_and_drain_acts_like_altimeter() -> void:
	var fm: FlightModel = _fm()
	var fi: FlightInstruments = FlightInstruments.new()
	_run(fi, fm, 0.5)
	var ias0: float = fi.get_value(&"ias_mph")
	fm.avionics.pitot.pitot_block = 1.0
	fm.avionics.pitot.drain_blocked = true
	# Wznoszenie o 1000 m przy tej samej prędkości: uwięzione ciśnienie
	# całkowite vs malejąca statyka -> prędkościomierz rośnie.
	fm.state.position.y += 1000.0
	_run(fi, fm, 1.0)
	assert_float(fi.get_value(&"ias_mph")).is_greater(ias0 + 40.0)


func test_blocked_static_freezes_altimeter_and_vsi() -> void:
	var fm: FlightModel = _fm()
	var fi: FlightInstruments = FlightInstruments.new()
	_run(fi, fm, 1.0)
	var alt0: float = fi.get_value(&"alt_ft")
	fm.avionics.pitot.static_block = 1.0
	for i: int in 120:
		fm.state.position.y -= 2.0  # zniżanie 120 m/s... w 2 s
		fi.step(DT, fm)
	assert_float(fi.get_value(&"alt_ft")).is_equal_approx(alt0, 5.0)
	assert_float(fi.get_value(&"vsi_fpm")).is_equal_approx(0.0, 50.0)


func test_cracked_altimeter_glass_vents_case_to_cabin() -> void:
	var fm: FlightModel = _fm()
	var fi: FlightInstruments = FlightInstruments.new()
	fm.avionics.cabin_dp_pa = -300.0
	_run(fi, fm, 1.0)
	fm.avionics.unit(&"altimeter").glass = InstrumentUnit.Glass.CRACKED
	_run(fi, fm, 2.0)
	# Kabina ma niższe ciśnienie niż statyka -> tarcza pokazuje wyżej (~90 ft).
	var shown: float = fi.dial_value(&"altimeter", &"alt_ft")
	assert_float(shown - fi.get_value(&"alt_ft")).is_between(40.0, 200.0)


func test_vacuum_loss_spins_down_gyros_and_horizon_drifts() -> void:
	var fm: FlightModel = _fm()
	var fi: FlightInstruments = FlightInstruments.new()
	_run(fi, fm, 1.0)
	fm.avionics.vacuum_leak = 1.0
	# 15 minut bez ssania (krok przyrządów 1 s wystarcza dla żyroskopów).
	for i: int in 900:
		fi.step(1.0, fm)
	var g: GyroUnit = fm.avionics.attitude_gyro
	assert_float(g.spin).is_less(0.2)
	assert_float(absf(g.err_bank) + absf(g.err_pitch)).is_greater(8.0)
	assert_float(fi.get_value(&"suction_inhg")).is_less(0.1)
	# Zakrętomierz bez obrotów nie pokazuje zakrętu.
	fm.state.angular_velocity = Vector3(0.0, -deg_to_rad(3.0), 0.0)
	fi.step(DT, fm)
	assert_float(absf(fi.get_value(&"turn_rate"))).is_less(0.3)


func test_horizon_tumbles_past_limits_and_cage_resets() -> void:
	var fm: FlightModel = _fm()
	var fi: FlightInstruments = FlightInstruments.new()
	_run(fi, fm, 0.5)
	var q0: Quaternion = fm.state.orientation
	fm.state.orientation = q0 * Quaternion(Vector3.FORWARD, deg_to_rad(120.0))
	_run(fi, fm, 0.5)
	assert_bool(fm.avionics.attitude_gyro.tumbled).is_true()
	fm.state.orientation = q0
	_run(fi, fm, 2.0)
	assert_float(absf(fi.get_value(&"bank_deg"))).is_greater(5.0)
	fm.avionics.cage_attitude = true
	_run(fi, fm, 0.5)
	fm.avionics.cage_attitude = false
	_run(fi, fm, 0.5)
	assert_bool(fm.avionics.attitude_gyro.tumbled).is_false()
	assert_float(absf(fi.get_value(&"bank_deg"))).is_less(1.0)


func test_stuck_needle_holds_while_source_changes() -> void:
	var fm: FlightModel = _fm()
	var fi: FlightInstruments = FlightInstruments.new()
	_run(fi, fm, 1.0)
	var u: InstrumentUnit = fm.avionics.unit(&"altimeter")
	var before: float = fi.dial_value(&"altimeter", &"alt_ft")
	u.add_fault(SystemFault.make(SystemFault.Kind.STUCK))
	fm.state.position.y += 300.0
	_run(fi, fm, 2.0)
	assert_float(fi.dial_value(&"altimeter", &"alt_ft")).is_equal_approx(before, 1.0)
	assert_float(fi.get_value(&"alt_ft") - before).is_greater(900.0)


func test_loose_needle_falls_to_bottom_of_dial() -> void:
	var fm: FlightModel = _fm()
	var fi: FlightInstruments = FlightInstruments.new()
	_run(fi, fm, 0.5)
	var u: InstrumentUnit = fm.avionics.unit(&"ias")
	u.loose = true
	u.loose_angle = 0.0
	_run(fi, fm, 6.0)
	# Wskazówka wisi w dół: najbliżej któregoś końca skali (±135° na tarczy).
	var deg: float = rad_to_deg(absf(u.loose_angle))
	assert_float(deg).is_greater(150.0)


func test_cut_tach_wire_reads_zero_and_electric_gauge_drops() -> void:
	var fm: FlightModel = _fm()
	var fi: FlightInstruments = FlightInstruments.new()
	_run(fi, fm, 0.5)
	fm.avionics.unit(&"rpm/1").feed_cut = true
	fm.avionics.unit(&"oil/1").feed_cut = true
	_run(fi, fm, 3.0)
	assert_float(fi.dial_value(&"rpm/1", &"rpm/1")).is_less(20.0)
	assert_float(fi.get_value(&"rpm/1")).is_greater(2000.0)
	var oil: InstrumentData = fm.avionics.unit(&"oil/1").inst
	assert_float(fi.dial_value(&"oil/1", &"oil/1")).is_equal_approx(oil.min_value, 2.0)


func test_pitot_ices_without_heater_in_cloud() -> void:
	var fm: FlightModel = _fm()
	var fi: FlightInstruments = FlightInstruments.new()
	fm.avionics.moisture = 1.0
	fm.systems.controls.set_value(&"elec/pitot_heat", 0.0)
	fm.state.position.y = 6000.0  # -24 °C
	for i: int in 480:
		fi.step(0.5, fm)
	assert_float(fm.avionics.pitot.ice).is_greater(0.99)
	assert_float(fi.get_value(&"ias_mph")).is_less(20.0)
