## Scena testowa M1 ładuje się, samolot leci na autopilocie, a załogant
## stoi w kadłubie.
extends GdUnitTestSuite


func test_flight_test_scene_runs() -> void:
	var runner: GdUnitSceneRunner = scene_runner("res://scenes/flight_test/flight_test.tscn")
	await runner.simulate_frames(240)
	var scene: Node = runner.scene()
	var aircraft: AircraftNode = scene.get("aircraft") as AircraftNode
	var crew: CrewMember = scene.get("crew") as CrewMember
	assert_object(aircraft).is_not_null()
	assert_float(aircraft.fm.state.altitude()).is_between(1400.0, 1600.0)
	assert_int(crew.state).is_equal(CrewMember.State.STANDING)
	assert_bool(crew.is_on_floor()).is_true()


## Start z pasa: samolot stoi na kołach, gracz w fotelu pilota steruje.
func test_runway_start() -> void:
	var runner: GdUnitSceneRunner = scene_runner("res://scenes/flight_test/flight_test.tscn")
	await runner.simulate_frames(10)
	var scene: Node = runner.scene()
	scene.call("start_on_runway")
	await runner.simulate_frames(360)
	var aircraft: AircraftNode = scene.get("aircraft") as AircraftNode
	var crew: CrewMember = scene.get("crew") as CrewMember
	assert_bool(aircraft.fm.gear.weight_on_wheels).is_true()
	assert_bool(aircraft.fm.gear.belly_contact).is_false()
	assert_float(aircraft.fm.state.velocity.length()).is_less(0.2)
	assert_int(crew.state).is_equal(CrewMember.State.SEATED)
	assert_object(aircraft.pilot_input).is_not_null()
	assert_bool(aircraft.autopilot_engaged).is_false()


## Stanowiska: przyciski i dźwignie działają celownikiem na stojąco (bez
## siadania), siadanie przy broni nie przejmuje sterów, fotel pilota tak.
func test_controls_usable_standing_and_seat_binds_its_station() -> void:
	var runner: GdUnitSceneRunner = scene_runner("res://scenes/flight_test/flight_test.tscn")
	await runner.simulate_frames(10)
	var scene: Node = runner.scene()
	var aircraft: AircraftNode = scene.get("aircraft") as AircraftNode
	var crew: CrewMember = scene.get("crew") as CrewMember
	var player: PlayerCrewController = scene.get("player") as PlayerCrewController
	assert_int(crew.state).is_equal(CrewMember.State.STANDING)
	crew.position = Vector3(0.0, -0.37 + 0.5 * CrewMember.HEIGHT + 0.01, -2.85)
	crew.velocity = Vector3.ZERO
	await runner.simulate_frames(30)
	var eye: Vector3 = player._cam_local.origin
	var best: int = -1
	var best_d: float = 1.3
	var controls: Array[CockpitControlData] = aircraft.cockpit.data.controls
	for i: int in controls.size():
		var d: float = controls[i].position.distance_to(eye)
		if d < best_d:
			best_d = d
			best = i
	assert_int(best).override_failure_message("brak przełącznika w zasięgu ręki").is_greater_equal(0)
	# Celuje w aktualne położenie uchwytu (dźwignie stoją wg wartości),
	# z oka kamery; drugi raz po przeliczeniu oka (głowa w kadłubie).
	for pass_i: int in 2:
		var target: Vector3 = aircraft.cockpit._control_nodes[best].position
		var to: Vector3 = (target - player._cam_local.origin).normalized()
		crew.look_yaw = atan2(-to.x, -to.z)
		crew.look_pitch = asin(to.y)
		await runner.simulate_frames(3)
	assert_int(crew.state).is_not_equal(CrewMember.State.SEATED)
	assert_int(aircraft.cockpit.hovered).is_equal(best)
	# Bez pilota przełączniki działają wprost na stery samolotu.
	assert_object(player._panel_controls()).is_same(aircraft.fm.controls)
	# Radiostacja z przejścia (na stojąco, ok. 1.3 m od oka): gałka zespołu
	# strojenia nadajnika wygrywa z fotelem radiooperatora.
	var rr: RadioRoom = aircraft.radio_room
	crew.position = Vector3(0.0, -0.62 + 0.5 * CrewMember.HEIGHT + 0.01, 2.2)
	crew.velocity = Vector3.ZERO
	await runner.simulate_frames(30)
	var k: int = -1
	for j: int in rr.radio.controls.size():
		if rr.radio.controls[j].title == "Zespół strojenia nadajnika":
			k = j
	assert_int(k).is_greater_equal(0)
	for pass_i: int in 2:
		var to2: Vector3 = (rr.control_position(k) - player._cam_local.origin).normalized()
		crew.look_yaw = atan2(-to2.x, -to2.z)
		crew.look_pitch = asin(to2.y)
		await runner.simulate_frames(3)
	assert_int(rr.hovered).is_equal(k)
	assert_bool(player._hint.text.begins_with("F:")).is_false()
	# Mechanik siedzi na stołku przy panelu, bez broni i bez sterów.
	var ei: int = aircraft.aircraft_data.interior.station_index(&"engineer")
	assert_int(ei).is_greater_equal(0)
	crew.position = aircraft.aircraft_data.interior.access_point(ei)
	assert_bool(crew.try_sit(0.5)).is_true()
	player._update_weapon()
	assert_object(aircraft.manned_gun(crew)).is_null()
	assert_bool(player._at_controls()).is_false()
	crew.stand_up()
	# Siadanie przy karabinie burtowym: broń tak, stery nie.
	var interior: InteriorData = aircraft.aircraft_data.interior
	crew.position = interior.access_point(interior.station_index(&"waist_right"))
	assert_bool(crew.try_sit(0.5)).is_true()
	player._update_weapon()
	assert_object(aircraft.manned_gun(crew)).is_not_null()
	assert_object(aircraft.pilot_input).is_null()
	assert_bool(player._at_controls()).is_false()
	assert_bool(player._can_use_controls()).is_false()


## Panel mechanika: z siedzenia na stołku sięga się do przełączników
## generatorów, pomp, zaworów i dźwigni klap osłon; kliknięcie zmienia
## stan instalacji (ControlInputs -> AircraftSystems).
func test_engineer_panel_switches_drive_systems() -> void:
	var runner: GdUnitSceneRunner = scene_runner("res://scenes/flight_test/flight_test.tscn")
	await runner.simulate_frames(10)
	var scene: Node = runner.scene()
	var aircraft: AircraftNode = scene.get("aircraft") as AircraftNode
	var crew: CrewMember = scene.get("crew") as CrewMember
	var player: PlayerCrewController = scene.get("player") as PlayerCrewController
	var interior: InteriorData = aircraft.aircraft_data.interior
	crew.position = interior.access_point(interior.station_index(&"engineer"))
	assert_bool(crew.try_sit(0.5)).is_true()
	await runner.simulate_frames(10)
	var controls: Array[CockpitControlData] = aircraft.cockpit.data.controls
	for binding: String in ["elec/gen_1", "fuel/booster_4", "fuel/shutoff_2", "fuel/gauge_select"]:
		var idx: int = -1
		for i: int in controls.size():
			if controls[i].binding == binding and controls[i].position.x > 0.5 and controls[i].position.z > -2.4:
				idx = i
		assert_int(idx).override_failure_message("brak na panelu mechanika: " + binding).is_greater_equal(0)
		for pass_i: int in 2:
			var to: Vector3 = (aircraft.cockpit._control_nodes[idx].position - player._cam_local.origin).normalized()
			crew.look_yaw = atan2(-to.x, -to.z)
			crew.look_pitch = asin(to.y)
			await runner.simulate_frames(3)
		assert_int(aircraft.cockpit.hovered).override_failure_message("nie wskazuje " + binding).is_equal(idx)
		if controls[idx].kind != CockpitControlData.Kind.TOGGLE:
			continue
		# Kliknięcie (bez przechwyconej myszy w teście: wprost naciśnięcie).
		var before: float = aircraft.fm.controls.get_value(binding)
		player._press_control(idx, MOUSE_BUTTON_LEFT)
		player._active = -1
		assert_float(aircraft.fm.controls.get_value(binding)).override_failure_message(binding + " bez zmiany").is_not_equal(before)
	# Generator 1 wyłączony: instalacja to widzi.
	assert_float(aircraft.fm.controls.systems.get_value(&"elec/gen_1", -1.0)).is_less(0.5)


## Pilot w locie na autopilocie: wychylenie drążka przejmuje stery
## i samolot reaguje (przechyla się).
func test_pilot_takes_over_from_autopilot() -> void:
	var runner: GdUnitSceneRunner = scene_runner("res://scenes/flight_test/flight_test.tscn")
	await runner.simulate_frames(30)
	var scene: Node = runner.scene()
	var aircraft: AircraftNode = scene.get("aircraft") as AircraftNode
	var crew: CrewMember = scene.get("crew") as CrewMember
	var player: PlayerCrewController = scene.get("player") as PlayerCrewController
	var interior: InteriorData = aircraft.aircraft_data.interior
	crew.position = interior.station_positions[interior.station_index(&"pilot")]
	player.sit_at_controls()
	assert_bool(player._at_controls()).is_true()
	assert_object(aircraft.pilot_input).is_same(player.pilot_controls)
	assert_bool(aircraft.autopilot_engaged).is_true()
	var roll0: float = Basis(aircraft.fm.state.orientation).get_euler().z
	Input.action_press(&"roll_right")
	await runner.simulate_frames(120)
	Input.action_release(&"roll_right")
	assert_bool(aircraft.autopilot_engaged).is_false()
	assert_float(aircraft.fm.controls.aileron).is_greater(0.5)
	var roll1: float = Basis(aircraft.fm.state.orientation).get_euler().z
	assert_float(absf(roll1 - roll0)).is_greater(0.05)
