## Kokpit: przyrządy i elementy sterujące zbudowane z danych, celownik
## z oczu pilota trafia w dźwignię, wskazówka obrotomierza idzie za RPM.
extends GdUnitTestSuite

var _origin: WorldOrigin
var _aircraft: AircraftNode


func before_test() -> void:
	_origin = auto_free(WorldOrigin.new())
	add_child(_origin)
	_aircraft = AircraftNode.new()
	_aircraft.aircraft_data = load("res://data/aircraft/testbox/aircraft.tres") as AircraftData
	_aircraft.sim_frozen = true
	_origin.add_child(_aircraft)


func test_cockpit_built_from_data() -> void:
	var cp: Cockpit = _aircraft.cockpit
	assert_object(cp).is_not_null()
	assert_int(cp.data.instruments.size()).is_greater(20)
	assert_int(cp.data.controls.size()).is_greater(20)


func test_pilot_eye_ray_picks_throttle() -> void:
	var cp: Cockpit = _aircraft.cockpit
	var interior: InteriorData = _aircraft.aircraft_data.interior
	var eye: Vector3 = interior.station_positions[0] + Vector3(0.0, CrewMember.EYE_HEIGHT, 0.0)
	var idx: int = -1
	for i: int in cp.data.controls.size():
		if cp.data.controls[i].binding == "throttle/0":
			idx = i
	var target: Vector3 = cp.data.controls[idx].position
	# Dźwignia stoi w położeniu zależnym od wartości: celuj w jej uchwyt.
	_aircraft.instruments.step(0.016, _aircraft.fm)
	cp.update_view(_aircraft.instruments, _aircraft.fm.controls)
	target = cp._control_nodes[idx].position
	var dir: Vector3 = (target - eye).normalized()
	assert_int(cp.pick(eye, dir)).is_equal(idx)
	# Obok (10 cm w bok) nic nie jest wskazane albo inny element.
	assert_int(cp.pick(eye, (target + Vector3(0, 0.2, 0) - eye).normalized())).is_not_equal(idx)


func test_tachometer_needle_follows_rpm() -> void:
	var cp: Cockpit = _aircraft.cockpit
	var idx: int = -1
	for i: int in cp.data.instruments.size():
		if cp.data.instruments[i].reading == &"rpm/0":
			idx = i
	_aircraft.fm.engines[0].rpm = 0.0
	_aircraft.instruments = FlightInstruments.new()
	_aircraft.instruments.step(0.016, _aircraft.fm)
	cp.update_view(_aircraft.instruments, _aircraft.fm.controls)
	var needle: Node3D = cp._needles[idx][0]
	var a0: float = needle.rotation.z
	_aircraft.fm.engines[0].rpm = 2500.0
	for i: int in 400:
		_aircraft.instruments.step(0.016, _aircraft.fm)
	cp.update_view(_aircraft.instruments, _aircraft.fm.controls)
	# 2500 z 3500 przy -135..135: kąt 57.9°, wskazówka obraca się w prawo (-Z).
	assert_float(rad_to_deg(a0)).is_equal_approx(135.0, 0.5)
	assert_float(rad_to_deg(needle.rotation.z)).is_equal_approx(-57.86, 1.0)
