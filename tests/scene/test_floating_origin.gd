## Floating origin w scenie: przesunięcia nie zmieniają symulacji,
## a pozycje w scenie pozostają blisko zera.
extends GdUnitTestSuite


func _fly(origin_enabled: bool) -> Array:
	var origin: WorldOrigin = WorldOrigin.new()
	origin.enabled = origin_enabled
	origin.shift_threshold_m = 2000.0
	add_child(origin)
	var ac: AircraftNode = AircraftNode.new()
	ac.aircraft_data = load("res://data/aircraft/testbox/aircraft.tres") as AircraftData
	ac.build_visuals = false
	ac.start_speed_ms = 90.0
	origin.add_child(ac)
	# 30 km lotu przyspieszonego (bez czekania na klatki): wywołujemy krok
	# fizyki węzła ręcznie, jak robi to silnik.
	ac.set_physics_process(false)
	var steps: int = int(30000.0 / 90.0 * 120.0)
	for i: int in steps:
		ac._physics_process(1.0 / 120.0)
	var result: Array = [ac.fm.state.position.copy(), ac.position, origin.shift_count]
	origin.queue_free()
	return result


func test_origin_shift_does_not_change_trajectory() -> void:
	var with_shift: Array = _fly(true)
	var without: Array = _fly(false)
	var a: DVec3 = with_shift[0]
	var b: DVec3 = without[0]
	assert_int(with_shift[2]).is_greater(10)
	assert_float(a.distance_to(b)).is_less(0.001)
	# W scenie samolot jest blisko originu, a bez przesunięć — 30 km dalej.
	assert_float((with_shift[1] as Vector3).length()).is_less(2100.0)
	assert_float((without[1] as Vector3).length()).is_greater(25000.0)


func test_shift_moves_children_and_keeps_world_positions() -> void:
	var origin: WorldOrigin = auto_free(WorldOrigin.new())
	add_child(origin)
	var marker: Node3D = Node3D.new()
	origin.add_child(marker)
	marker.position = Vector3(100, 0, 0)
	var world_before: DVec3 = origin.to_world(marker.position)
	origin.shift_to(DVec3.new(250000.5, 7000.0, -300000.25))
	var world_after: DVec3 = origin.to_world(marker.position)
	assert_float(world_after.distance_to(world_before)).is_less(0.05)
