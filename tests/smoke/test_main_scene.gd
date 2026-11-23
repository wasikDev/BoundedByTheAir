## Scena startowa ładuje się, zegar idzie z fizyką i nie ma błędów danych.
extends GdUnitTestSuite


func test_main_scene_runs_physics_ticks() -> void:
	var runner: GdUnitSceneRunner = scene_runner("res://scenes/main/main.tscn")
	await runner.simulate_frames(30)
	var main: Node = runner.scene()
	var clock: SimClock = main.get("clock") as SimClock
	assert_object(clock).is_not_null()
	assert_int(clock.rate_hz).is_equal(120)
	assert_int(clock.tick).is_greater(0)
	var data: AircraftData = main.get("aircraft_data") as AircraftData
	assert_str(data.display_name).contains("B-17G")
