## Postać w kadłubie lecącego samolotu: stoi w locie poziomym, traci
## równowagę przy bocznym przeciążeniu, utrzymuje się przy uchwycie,
## odrywa się od podłogi przy ujemnym g.
extends GdUnitTestSuite

const G: float = FlightModel.G

var _origin: WorldOrigin
var _aircraft: AircraftNode
var _crew: CrewMember


func before_test() -> void:
	_origin = auto_free(WorldOrigin.new())
	add_child(_origin)
	_aircraft = AircraftNode.new()
	_aircraft.aircraft_data = load("res://data/aircraft/testbox/aircraft.tres") as AircraftData
	_aircraft.build_visuals = false
	_origin.add_child(_aircraft)
	_crew = CrewMember.new()
	_crew.aircraft = _aircraft
	# Między oknami burtowymi, za słupem wieżyczki kulowej (z = 5.2).
	_crew.position = Vector3(0.0, -0.1, 7.6)  # za wieżyczką kulową (z = 5.8)
	_aircraft.hull.add_child(_crew)


func _set_g_eff(g_eff: Vector3) -> void:
	# Zamrożony stan: orientacja pozioma, g_eff = g_body - accel_body.
	_aircraft.sim_frozen = true
	var s: RigidState = _aircraft.fm.state
	s.orientation = Quaternion.IDENTITY
	s.angular_velocity = Vector3.ZERO
	s.angular_accel = Vector3.ZERO
	s.accel_body = Vector3(0, -G, 0) - g_eff


func _run(seconds: float) -> void:
	for i: int in int(seconds * 120.0):
		await get_tree().physics_frame


func test_stands_still_in_level_flight() -> void:
	_set_g_eff(Vector3(0, -G, 0))
	await _run(0.5)
	var p0: Vector3 = _crew.position
	await _run(2.0)
	assert_bool(_crew.is_on_floor()).is_true()
	assert_float(_crew.position.distance_to(p0)).is_less(0.01)
	assert_int(_crew.state).is_equal(CrewMember.State.STANDING)


func test_walks_forward_in_flight() -> void:
	_set_g_eff(Vector3(0, -G, 0))
	await _run(0.5)
	var z0: float = _crew.position.z
	_crew.move_input = Vector2(0, 1)
	await _run(1.0)
	assert_float(z0 - _crew.position.z).is_between(1.0, 1.6)


## Przejście z części burtowej przez pomieszczenie radiooperatora, komorę
## bombową (kładka) i obie grodzie aż do kokpitu, bez zaczepiania.
func test_walks_from_waist_to_cockpit_through_bulkheads() -> void:
	_set_g_eff(Vector3(0, -G, 0))
	await _run(0.5)
	var interior: InteriorData = _aircraft.aircraft_data.interior
	var cockpit_z: float = interior.station_positions[0].z + 0.8
	var t: float = 0.0
	while _crew.position.z > cockpit_z and t < 15.0:
		# Słup wieżyczki kulowej (oś kadłuba, z = 5.8) obchodzi się bokiem,
		# przez drzwi grodzi idzie się środkiem.
		var target_x: float = 0.32 if _crew.position.z > 5.48 and _crew.position.z < 6.15 else 0.0
		_crew.move_input = Vector2(clampf((target_x - _crew.position.x) * 5.0, -1.0, 1.0), 1.0)
		await _run(1.0 / 30.0)
		t += 1.0 / 30.0
	print("walk to cockpit: z=%.2f after %.1f s" % [_crew.position.z, t])
	assert_float(_crew.position.z).is_less_equal(cockpit_z)
	assert_int(_crew.state).is_not_equal(CrewMember.State.FALLEN)


func test_lateral_g_makes_crew_stumble_and_fall() -> void:
	_set_g_eff(Vector3(0, -G, 0))
	await _run(0.5)
	var states: Array[int] = []
	_crew.state_changed.connect(func(s: CrewMember.State) -> void: states.append(s))
	_set_g_eff(Vector3(0.9 * G, -G, 0))
	await _run(1.5)
	assert_array(states).contains([CrewMember.State.STUMBLING])
	assert_array(states).contains([CrewMember.State.FALLEN])
	# Zsunął się pod prawą ścianę (x = +1.0 - grubość - promień).
	assert_float(_crew.position.x).is_greater(0.5)


func test_handhold_prevents_slip() -> void:
	_crew.position = Vector3(-0.6, -0.1, 6.5)  # przy poręczy burtowej
	_set_g_eff(Vector3(0, -G, 0))
	await _run(0.5)
	var p0: Vector3 = _crew.position
	_crew.grab_input = true
	_set_g_eff(Vector3(0.9 * G, -G, 0))
	await _run(1.5)
	assert_bool(_crew.holding).is_true()
	assert_float(_crew.position.distance_to(p0)).is_less(0.05)
	assert_int(_crew.state).is_not_equal(CrewMember.State.FALLEN)


func test_negative_g_lifts_crew_to_ceiling() -> void:
	_set_g_eff(Vector3(0, -G, 0))
	await _run(0.5)
	_set_g_eff(Vector3(0, 0.6 * G, 0))
	await _run(1.0)
	assert_int(_crew.state).is_not_equal(CrewMember.State.STANDING)
	# Głowa przy suficie: środek kapsuły = 1.0 - promień... - pół wysokości
	assert_float(_crew.position.y).is_greater(0.0)


## Pełna symulacja: zakręt 60° autopilotem — załogant stoi (siła wzdłuż
## pionu kadłuba), ale czuje ~2 g.
func test_coordinated_turn_crew_feels_2g_and_keeps_standing() -> void:
	_aircraft.fm.reset_level(3000.0, 95.0)
	_aircraft.autopilot.target_airspeed = 95.0
	_aircraft.sim_frozen = false
	await _run(5.0)
	_aircraft.autopilot.bank_override_deg = 60.0
	await _run(12.0)
	assert_float(-_crew.last_g_eff.y / G).is_between(1.7, 2.4)
	assert_int(_crew.state).is_equal(CrewMember.State.STANDING)


## Nos i ogon zajmuje się przez właz: stanowisko daleko, wejście blisko.
func test_hatch_stations_nose_and_tail() -> void:
	_set_g_eff(Vector3(0, -G, 0))
	var interior: InteriorData = _aircraft.aircraft_data.interior
	var tail: int = interior.station_index(&"tail")
	_crew.position = interior.access_point(tail) + Vector3(0, 0.25, 0)
	await _run(0.2)
	assert_int(_crew.nearest_station()).is_equal(tail)
	assert_bool(_crew.try_sit()).is_true()
	assert_float(_crew.position.distance_to(interior.station_positions[tail])).is_less(0.01)
	_crew.stand_up()
	assert_float(_crew.position.z).is_equal_approx(interior.access_point(tail).z, 0.01)
	var bomb: int = interior.station_index(&"bombardier")
	_crew.position = interior.access_point(bomb) + Vector3(0, 0.25, 0)
	assert_int(_crew.nearest_station()).is_equal(bomb)
