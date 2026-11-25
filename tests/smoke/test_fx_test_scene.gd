## Scena demonstracyjna efektów: ładuje się, flak strzela, lufy strzelają,
## klawisze wywołują pożary i wycieki bez błędów.
extends GdUnitTestSuite


func test_fx_scene_runs_with_all_effects() -> void:
	var runner: GdUnitSceneRunner = scene_runner("res://scenes/fx_test/fx_test.tscn")
	await runner.simulate_frames(10)
	var scene: Node = runner.scene()
	var aircraft: AircraftNode = scene.get("aircraft") as AircraftNode
	for k: Key in [KEY_J, KEY_N, KEY_M, KEY_O, KEY_U, KEY_I, KEY_H, KEY_Y, KEY_6, KEY_7, KEY_8, KEY_9, KEY_0, KEY_R]:
		assert_bool(scene.call("_fx_key", k)).is_true()
	aircraft.fx.set_all_triggers(true)
	await runner.simulate_frames(240)
	assert_int(aircraft.fx.active_effects()).is_greater(6)
	assert_int(FxWorld.of(aircraft).tracers.fired_total).is_greater(100)
	assert_float(aircraft.fm.state.altitude()).is_between(7300.0, 7900.0)
	scene.call("_fx_key", KEY_X)
	aircraft.fx.set_all_triggers(false)
	await runner.simulate_frames(10)
