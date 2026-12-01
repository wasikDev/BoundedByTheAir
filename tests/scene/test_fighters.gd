## Bf 109 w scenie lotu: atak z klawisza 6, trafienia pocisków w obie strony
## (CombatHits), lotniska myśliwców z misji ze scenografią z paczki.
extends GdUnitTestSuite


func _scene() -> Array:
	var runner: GdUnitSceneRunner = scene_runner("res://scenes/flight_test/flight_test.tscn")
	await runner.simulate_frames(10)
	return [runner, runner.scene()]


func test_launch_spawns_fighters_with_guns_and_model() -> void:
	var r: Array = await _scene()
	var scene: Node = r[1]
	var g: FighterGroup = scene.call("launch_fighters", 4)
	assert_int(g.alive()).is_equal(4)
	await (r[0] as GdUnitSceneRunner).simulate_frames(30)
	var f: FighterNode = g.fighters[0]
	assert_int(f.guns.size()).is_equal(3)
	assert_object(f.model.prop_hub).is_not_null()
	# Podwozie schowane w locie, śmigło przeniesione pod piastę.
	for m: Node3D in f.model.gear:
		assert_bool(m.visible).is_false()
	assert_int(f.model.prop_hub.get_child_count()).is_greater(0)
	# Myśliwiec leci (nie stoi) i jest dzieckiem WorldOrigin jak bombowiec.
	assert_float(f.flight.speed()).is_greater(100.0)
	assert_object(f.get_parent()).is_same((scene.get("aircraft") as Node).get_parent())
	# Rój mieszany: drugi to Fw 190 A-6 z sześcioma lufami i własnym modelem.
	var fw: FighterNode = g.fighters[1]
	assert_str(String(fw.data.type_id)).is_equal("fw190a6")
	assert_int(fw.guns.size()).is_equal(6)
	assert_str(String(fw.model.type_id)).is_equal("fw190a6")
	assert_object(fw.model.prop_hub).is_not_null()
	assert_int(fw.model.prop_hub.get_child_count()).is_greater(0)


func test_key_6_launches_single_fw190() -> void:
	var r: Array = await _scene()
	var runner: GdUnitSceneRunner = r[0]
	var scene: Node = r[1]
	runner.simulate_key_pressed(KEY_6)
	await runner.simulate_frames(2)
	var groups: Array = scene.get("fighter_groups")
	assert_int(groups.size()).is_equal(1)
	var g: FighterGroup = groups[0]
	assert_int(g.alive()).is_equal(1)
	assert_str(String(g.fighters[0].data.type_id)).is_equal("fw190a6")


func test_prop_discs_blur_running_engines() -> void:
	var r: Array = await _scene()
	var a: AircraftNode = (r[1] as Node).get("aircraft")
	await (r[0] as GdUnitSceneRunner).simulate_frames(5)
	assert_int(a.prop_discs.size()).is_equal(4)
	for d: PropDisc in a.prop_discs:
		assert_object(d).is_not_null()
		assert_bool(d.visible).is_true()
	# Silnik stoi: ostre łopaty, bez tarczy.
	a.prop_discs[0].update_rpm(0.0)
	assert_bool(a.prop_discs[0].visible).is_false()


func test_bomber_rounds_hit_fighter_zones() -> void:
	var r: Array = await _scene()
	var scene: Node = r[1]
	var a: AircraftNode = scene.get("aircraft")
	var g: FighterGroup = scene.call("launch_fighters", 1)
	var f: FighterNode = g.fighters[0]
	f.set_physics_process(false)
	var ch: CombatHits = CombatHits.of(a)
	# Pocisk .50 od lewej burty myśliwca przez silnik (układ myśliwca → świat).
	var from: Vector3 = f.to_global(Vector3(-6.0, 0.24, -1.47))
	var to: Vector3 = f.to_global(Vector3(2.0, 0.24, -1.47))
	var hit: bool = ch._hit_test(from, to, RoundBallistics.cal50(), a.get_instance_id())
	assert_bool(hit).is_true()
	assert_float(f.damage.engine_power).is_less(1.0)
	# Własny pocisk myśliwca go nie trafia.
	assert_bool(ch._hit_test(from, to, RoundBallistics.mg131(), f.get_instance_id())).is_false()
	# Pudło obok.
	assert_bool(ch._hit_test(f.to_global(Vector3(-6, 8, 0)), f.to_global(Vector3(6, 8, 0)), RoundBallistics.cal50(), a.get_instance_id())).is_false()


func test_fighter_rounds_damage_bomber_airframe() -> void:
	var r: Array = await _scene()
	var scene: Node = r[1]
	var a: AircraftNode = scene.get("aircraft")
	scene.call("launch_fighters", 1)
	var ch: CombatHits = CombatHits.of(a)
	var holes: Array = []
	a.fm.airframe.damage_event.connect(func(e: Dictionary) -> void: holes.append(e))
	var from: Vector3 = a.to_global(Vector3(-12.0, 0.8, 4.0))
	var to: Vector3 = a.to_global(Vector3(-0.3, 0.8, 4.0))
	assert_bool(ch._hit_test(from, to, RoundBallistics.mg151_20(), 12345)).is_true()
	assert_int(ch.hits_on_bombers).is_equal(1)
	assert_bool(holes.is_empty()).is_false()


func test_fighter_airfields_placed_at_mission_fighter_bases() -> void:
	var r: Array = await _scene()
	var scene: Node = r[1]
	var fields: Array = scene.get("airfields")
	var mission: MissionData = load("res://data/missions/m01_kessen.tres")
	assert_int(fields.size()).is_equal(mission.feature_count(MapFeatureData.Kind.FIGHTERS))
	var af: FieldAirfield = fields[0]
	assert_object(af.get_node_or_null(^"Scene")).is_not_null()
	assert_int(af.find_children("Parked_*", "", false, false).size()).is_equal(af.extra_parked)
	# Na mapie tam, gdzie znak lotniska myśliwców.
	var origin: WorldOrigin = scene.get("world_origin")
	var w: DVec3 = origin.to_world(af.position)
	var m: Vector2 = NavMath.world_to_map(w.x, w.z)
	var nearest: float = INF
	for f: MapFeatureData in mission.features:
		if f.kind == MapFeatureData.Kind.FIGHTERS:
			nearest = minf(nearest, f.position.distance_to(m))
	assert_float(nearest).is_less(0.01)


func test_key_9_toggles_flak_and_fragments_hit_airframe() -> void:
	var r: Array = await _scene()
	var runner: GdUnitSceneRunner = r[0]
	var scene: Node = r[1]
	runner.simulate_key_pressed(KEY_9)
	await runner.simulate_frames(2)
	var flak: FlakField = scene.get("flak")
	assert_object(flak).is_not_null()
	assert_bool(flak.enabled).is_true()
	var a: AircraftNode = scene.get("aircraft")
	flak.rng.seed = 3
	for i: int in 6:
		flak._detonate(a.get_parent() as Node3D, a.position + Vector3(0.0, 8.0, 2.0 * i))
	assert_int(flak.fragment_hits).is_greater(0)
	runner.simulate_key_pressed(KEY_9)
	await runner.simulate_frames(2)
	assert_bool(flak.enabled).is_false()
