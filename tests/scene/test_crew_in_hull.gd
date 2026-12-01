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
	# W części burtowej między oknami, za wieżyczką kulową (z = 4.6).
	_crew.position = Vector3(0.0, 0.4, 7.2)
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
		# Obudowę i kolumnę wieżyczki kulowej (oś kadłuba, z = 4.4-4.9)
		# obchodzi się bokiem, przez drzwi grodzi radia (z 3.93, tuż przed
		# kulą od komory R81) idzie się środkiem.
		var target_x: float = 0.65 if _crew.position.z > 4.3 and _crew.position.z < 5.25 else 0.0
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
	_crew.position = Vector3(-0.6, 0.4, 6.5)  # przy podłużnicy burty (uchwyt)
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
	var y0: float = _crew.position.y
	_set_g_eff(Vector3(0, 0.6 * G, 0))
	await _run(1.0)
	assert_int(_crew.state).is_not_equal(CrewMember.State.STANDING)
	# Oderwany od podłogi, głową przy suficie (pochylony pod niskim sufitem
	# części burtowej, więc do sufitu było kilka centymetrów).
	assert_float(_crew.position.y).is_greater(y0 + 0.01)
	assert_bool(_crew.is_on_floor()).is_false()


## Pod niskim sufitem części burtowej postać się pochyla (stopy na
## podłodze), a w komorze bombowej prostuje.
func test_crew_stoops_under_low_ceiling() -> void:
	_set_g_eff(Vector3(0, -G, 0))
	await _run(0.5)
	# R83: nad stanowiskami burtowymi dach podniesiony (1.83 m), stoi się prosto
	# (najwyżej o kilka cm niżej przy stopniach burt).
	assert_float(_crew.height).is_greater(CrewMember.HEIGHT - 0.05)
	# Przed nimi, za kulą, sufit niski (ok. 1.57 m): postać się schyla.
	_crew.position = Vector3(0.0, 0.3, 5.3)
	await _run(0.5)
	assert_bool(_crew.is_on_floor()).is_true()
	assert_float(_crew.height).is_less(CrewMember.HEIGHT - 0.1)
	assert_float(_crew.height).is_greater_equal(CrewMember.MIN_HEIGHT)
	var feet: float = _crew.position.y - 0.5 * _crew.height
	assert_float(feet).is_equal_approx(-0.5, 0.03)
	_crew.position = Vector3(0.0, 0.3, 0.3)  # kładka komory bombowej
	await _run(0.5)
	assert_float(_crew.height).is_equal_approx(CrewMember.HEIGHT, 0.01)
	assert_float(_crew.eye_height()).is_equal_approx(CrewMember.EYE_HEIGHT, 0.01)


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


## Nosa i ogona nie zajmuje się z daleka (bez teleportu): stanowisko jest
## tylko przy siedzisku, wstaje się w miejscu.
func test_nose_and_tail_stations_only_on_site() -> void:
	_set_g_eff(Vector3(0, -G, 0))
	var interior: InteriorData = _aircraft.aircraft_data.interior
	var tail: int = interior.station_index(&"tail")
	_crew.position = Vector3(0.0, 0.4, 8.45)  # koniec części burtowej
	assert_bool(_crew.nearest_station() == tail).is_false()
	var bomb: int = interior.station_index(&"bombardier")
	_crew.position = Vector3(0.3, 0.3, -1.33)  # podest przed komorą bombową
	assert_bool(_crew.nearest_station() == bomb).is_false()
	_crew.position = interior.station_positions[tail] + Vector3(0.0, 0.0, -0.6)
	assert_int(_crew.nearest_station()).is_equal(tail)
	assert_bool(_crew.try_sit()).is_true()
	assert_float(_crew.position.distance_to(interior.station_positions[tail])).is_less(0.01)
	_crew.stand_up()
	assert_float(_crew.position.z).is_less(interior.station_positions[tail].z)


## Z pokładu pilotów przez otwór z drabinką do tunelu (na czworakach)
## i dalej do nosa, bez teleportu i bez upadku.
func test_climbs_down_and_crawls_through_tunnel_to_nose() -> void:
	_set_g_eff(Vector3(0, -G, 0))
	_crew.position = Vector3(0.0, -0.6 + 0.9, -1.4)  # podest za pokładem pilotów
	await _run(0.3)
	var lowest: float = CrewMember.HEIGHT
	var t: float = 0.0
	while _crew.position.z > -4.6 and t < 25.0:
		var feet: float = _crew.position.y - 0.5 * _crew.height
		# Nad otworem patrz w dół (schodzenie po drabince), dalej przed siebie.
		_crew.look_pitch = -0.8 if _crew.position.z > -2.6 and feet > -1.0 else 0.0
		_crew.move_input = Vector2(clampf(-_crew.position.x * 5.0, -1.0, 1.0), 1.0)
		await _run(1.0 / 30.0)
		t += 1.0 / 30.0
		lowest = minf(lowest, _crew.height)
	print("tunnel to nose: z=%.2f after %.1f s, lowest height %.2f" % [_crew.position.z, t, lowest])
	assert_float(_crew.position.z).is_less_equal(-4.6)
	assert_float(lowest).is_less(0.8)  # tunel tylko na czworakach
	assert_int(_crew.state).is_not_equal(CrewMember.State.FALLEN)
	# W nosie da się wyprostować (pod oszkleniem).
	await _run(0.5)
	assert_float(_crew.height).is_greater(1.3)
	# I z powrotem: w tunelu do tyłu, po drabince w górę na pokład.
	t = 0.0
	_crew.look_yaw = PI
	while _crew.position.z < -1.6 and t < 25.0:
		var feet2: float = _crew.position.y - 0.5 * _crew.height
		_crew.look_pitch = 0.6 if _crew.position.z > -2.6 and feet2 < -0.45 else 0.0
		_crew.move_input = Vector2(clampf(_crew.position.x * 5.0, -1.0, 1.0), 1.0)
		await _run(1.0 / 30.0)
		t += 1.0 / 30.0
	print("nose back to deck: z=%.2f y=%.2f after %.1f s" % [_crew.position.z, _crew.position.y, t])
	assert_float(_crew.position.z).is_greater_equal(-1.6)
	assert_float(_crew.position.y - 0.5 * _crew.height).is_greater(-0.65)


## Do ogona na czworakach: podłoga się wznosi, sufit obniża.
func test_crawls_to_tail_gunner() -> void:
	_set_g_eff(Vector3(0, -G, 0))
	await _run(0.3)
	var interior: InteriorData = _aircraft.aircraft_data.interior
	var tail: int = interior.station_index(&"tail")
	var lowest: float = CrewMember.HEIGHT
	var t: float = 0.0
	_crew.look_yaw = PI
	while _crew.nearest_station() != tail and t < 30.0:
		_crew.move_input = Vector2(clampf(_crew.position.x * 5.0, -1.0, 1.0), 1.0)
		await _run(1.0 / 30.0)
		t += 1.0 / 30.0
		lowest = minf(lowest, _crew.height)
	print("crawl to tail: z=%.2f after %.1f s, lowest %.2f" % [_crew.position.z, t, lowest])
	assert_int(_crew.nearest_station()).is_equal(tail)
	assert_float(lowest).is_less(1.0)
	assert_int(_crew.state).is_not_equal(CrewMember.State.FALLEN)


func test_standing_up_from_every_station_stays_inside_hull() -> void:
	# F przy każdym stanowisku: po wstaniu postać stoi (albo klęczy/pełza
	# w ciasnym miejscu) na podłodze w kadłubie, nie wypada przez poszycie.
	_set_g_eff(Vector3(0, -G, 0))
	var interior: InteriorData = _aircraft.aircraft_data.interior
	for i: int in interior.station_names.size():
		var nm: String = interior.station_names[i]
		_crew.position = interior.access_point(i)
		_crew.velocity = Vector3.ZERO
		assert_bool(_crew.try_sit(0.5)).override_failure_message("nie siada: " + nm).is_true()
		await _run(0.2)
		_crew.stand_up()
		await _run(1.5)
		var p: Vector3 = _crew.position
		var sec: Vector3 = interior.shell_section(p.z)
		var feet: float = p.y - 0.5 * _crew.height
		assert_bool(_crew.is_on_floor()).override_failure_message("nie stoi na podłodze po wstaniu: %s %s" % [nm, p]).is_true()
		assert_float(absf(p.x)).override_failure_message("poza burtą: %s %s" % [nm, p]).is_less(sec.y)
		assert_float(feet).override_failure_message("pod podłogą/poza kadłubem: %s %s" % [nm, p]).is_greater(sec.x - sec.z - 0.1)
		assert_float(_crew.velocity.length()).override_failure_message("spada: %s" % nm).is_less(0.3)


func test_head_stays_inside_skin_when_pushing_against_walls() -> void:
	# Burty nad głową zwężają się: postać przy burcie opiera się głową
	# o stopnie ścian i schyla, oko zostaje w poszyciu (radio, burty, kokpit).
	_set_g_eff(Vector3(0, -G, 0))
	var interior: InteriorData = _aircraft.aircraft_data.interior
	for z: float in [-1.5, 2.3, 4.6, 6.0, 8.3]:
		for side: float in [-1.0, 1.0]:
			_crew.position = Vector3(0.0, 0.6, z)
			_crew.velocity = Vector3.ZERO
			_crew.look_yaw = 0.0
			await _run(0.3)
			_crew.move_input = Vector2(side, 0.0)
			await _run(2.0)
			_crew.move_input = Vector2.ZERO
			await _run(0.3)
			var eye: Vector3 = _crew.eye_transform().origin
			var hw: float = interior.skin_half_width(eye.z, eye.y)
			assert_float(hw).override_failure_message("oko nad poszyciem: z %.1f %s" % [z, eye]).is_greater(0.0)
			assert_float(absf(eye.x)).override_failure_message("oko poza burtą: z %.1f %s (poszycie %.2f)" % [z, eye, hw]).is_less(hw - 0.03)


func test_cannot_fall_off_flight_deck_ramp_or_under_deck() -> void:
	# Dawne dziury: obok rampy z pokładu pilotów na podest (|x| > 0.6,
	# z -1.99..-1.49) i pustka pod pokładem obok ścian tunelu do nosa.
	# Postać pchana w bok i ukośnie zostaje na podłodze w kadłubie.
	_set_g_eff(Vector3(0, -G, 0))
	var interior: InteriorData = _aircraft.aircraft_data.interior
	for z: float in [-1.75, -2.4, -3.2]:
		for side: float in [-1.0, 1.0]:
			for fwd: float in [-0.6, 0.0, 0.6]:
				# Pokład pilotów podniesiony o Cockpit.SHIFT.y (skorupa wg planu).
				_crew.position = Vector3(0.0, 0.3 + Cockpit.SHIFT.y, z)
				_crew.velocity = Vector3.ZERO
				_crew.look_yaw = 0.0
				await _run(0.3)
				_crew.move_input = Vector2(side, fwd).normalized()
				await _run(2.0)
				_crew.move_input = Vector2.ZERO
				await _run(0.5)
				var p: Vector3 = _crew.position
				var feet: float = p.y - 0.5 * _crew.height
				var tag: String = "z %.2f bok %d przód %.1f -> %s" % [z, int(side), fwd, p]
				assert_float(feet).override_failure_message("spadł pod pokład: " + tag).is_greater(-0.7 + Cockpit.SHIFT.y)
				assert_float(absf(p.x)).override_failure_message("poza burtą: " + tag).is_less(interior.shell_section(p.z).y)
