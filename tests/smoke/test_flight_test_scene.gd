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
