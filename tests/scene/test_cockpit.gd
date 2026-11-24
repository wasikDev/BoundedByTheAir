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


func test_yoke_and_pedals_follow_controls() -> void:
	var cp: Cockpit = _aircraft.cockpit
	var c: ControlInputs = ControlInputs.new()
	c.ensure_engines(4)
	c.elevator = 1.0
	c.aileron = 1.0
	c.rudder = 1.0
	cp.update_view(_aircraft.instruments, c)
	var column: Node3D = cp._yokes[0][0]
	var wheel: Node3D = cp._yokes[0][1]
	# Ściągnięty wolant: góra kolumny bliżej pilota (+z); koło w prawo (zgodnie z zegarem).
	assert_float(column.rotation.x).is_greater(0.1)
	assert_float(wheel.rotation.z).is_less(-0.5)
	# Prawy pedał do przodu (-z) przy wychyleniu w prawo.
	assert_float((cp._yokes[0][3] as Node3D).position.z).is_less((cp._yokes[0][2] as Node3D).position.z)


func test_interior_shell_and_radio_station() -> void:
	var interior: InteriorData = _aircraft.aircraft_data.interior
	assert_array(interior.validate()).is_empty()
	# Poszycie obejmuje ściany kolizyjne na wysokości barków w części burtowej.
	assert_float(interior.shell_point(6.5, PI * 0.5).x).is_greater(1.0)
	assert_int(interior.station_index(&"radio")).is_greater(1)


func test_navigator_station_in_nose() -> void:
	var interior: InteriorData = _aircraft.aircraft_data.interior
	var ns: NavigatorStation = _aircraft.find_child("NavigatorStation", true, false) as NavigatorStation
	assert_object(ns).is_not_null()
	assert_object(ns.table_light).is_not_null()
	for n: String in ["TableTop", "Map", "SeatCushion", "NavPanel", "Astrodome", "SextantA10", "DriftColumn",
			"RadioCompassBox", "InterphoneBox", "OxygenRegulator", "CheekGunL", "CheekGunR", "DeckFrontWall"]:
		assert_object(ns.find_child(n, true, false)).override_failure_message("brak " + n).is_not_null()
	# Tarcze nawigatora są w kokpicie (żywe) i zwrócone do oka nawigatora.
	var i: int = interior.station_index(&"navigator")
	var eye: Vector3 = interior.station_positions[i] + Vector3(0.0, CrewMember.EYE_HEIGHT, 0.0)
	var names: Array[String] = []
	for inst: InstrumentData in _aircraft.cockpit.data.instruments:
		if String(inst.name).begins_with("nav_"):
			names.append(String(inst.name))
			assert_float(inst.facing.normalized().dot((eye - inst.position).normalized())).is_greater(0.4)
			# Przed podłogą kokpitu albo poniżej niej (nie przebijają pokładu pilotów).
			assert_bool(inst.position.z < NavigatorStation.DECK_FRONT_Z or inst.position.y < NavigatorStation.DECK_Y).is_true()
	for n2: String in ["nav_ias", "nav_alt", "nav_compass", "nav_adf", "nav_clock", "nav_fat", "nav_magnetic", "nav_o2_psi"]:
		assert_array(names).contains([n2])
