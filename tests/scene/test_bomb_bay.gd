## Komora bombowa z modelu użytkownika: model między grodziami, kładka na
## podłodze, przejście między linami, bomby w kadłubie, drzwi w spodzie;
## zrzut zmniejsza masę ładunku, a bomba spada w świecie.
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


func _bounds(n: Node, part: String) -> AABB:
	var mi: MeshInstance3D = n.find_child(part, true, false) as MeshInstance3D
	return mi.get_aabb()


func test_model_fits_fuselage_and_catwalk_is_walkable() -> void:
	var bay: BombBay = _aircraft.bomb_bay
	assert_object(bay).is_not_null()
	var interior: InteriorData = _aircraft.aircraft_data.interior
	var bulk: AABB = _bounds(bay.model, "08_End_Bulkheads__olive_skin")
	assert_float(bulk.position.z).is_equal_approx(BombBay.Z_FRONT, 0.02)
	assert_float(bulk.end.z).is_equal_approx(BombBay.Z_REAR, 0.02)
	var walk: AABB = _bounds(bay.model, "06_Catwalk__walkway")
	assert_float(walk.end.y).is_equal_approx(-1.0, 0.01)
	assert_float(walk.size.x).is_greater(0.4)
	# Liny po bokach przejścia: co najmniej 0.7 m (kapsuła załoganta 0.44 m).
	var rope: AABB = _bounds(bay.model, "11_Safety_Ropes__rope_olive")
	assert_float(rope.size.x).is_greater(0.7)
	# Poszycie modelu nie wystaje poza przekrój kadłuba.
	var skin: AABB = _bounds(bay.model, "01_Curved_Fuselage__olive_skin")
	assert_float(skin.end.x).is_less_equal(interior.shell_section(0.5).y + 0.01)


func test_bombs_hang_beside_the_passage_inside_fuselage() -> void:
	var bay: BombBay = _aircraft.bomb_bay
	var interior: InteriorData = _aircraft.aircraft_data.interior
	assert_int(bay.state.bombs.size()).is_equal(12)
	for i: int in bay.state.bombs.size():
		var b: Node3D = bay._bombs[i]
		var p: Vector3 = b.position
		var inner: float = absf(p.x) - BombBay.BOMB_RADIUS
		assert_float(inner).override_failure_message("%s blisko kładki" % b.name).is_greater(0.42)
		var sec: Vector3 = interior.shell_section(p.z)
		assert_float(absf(p.x) + BombBay.BOMB_RADIUS).is_less(sec.y)
		assert_float(p.y - BombBay.BOMB_RADIUS).is_greater(BombBay.DOOR_PROFILE[BombBay.DOOR_PROFILE.size() - 1].y)


func test_crew_has_collision_on_catwalk_but_not_in_passage() -> void:
	var interior: InteriorData = _aircraft.aircraft_data.interior
	var catwalk: int = interior.box_names.find("catwalk")
	assert_float(interior.box_centers[catwalk].y + 0.5 * interior.box_sizes[catwalk].y).is_equal_approx(-1.0, 0.001)
	var rack: int = interior.box_names.find("bomb_rack_R")
	var inner: float = interior.box_centers[rack].x - 0.5 * interior.box_sizes[rack].x
	assert_float(inner).is_greater(0.45)


func test_release_drops_bomb_into_world_and_lightens_aircraft() -> void:
	var bay: BombBay = _aircraft.bomb_bay
	var mm: MassModel = _aircraft.fm.mass_model
	mm.recompute()
	var m0: float = mm.mass
	bay.state.doors = 1.0
	var i: int = bay.state.release_next()
	assert_int(i).is_not_equal(-1)
	mm.recompute()
	assert_float(m0 - mm.mass).is_equal_approx(BombBayState.BOMB_MASS_KG, 0.5)
	var bomb: Node3D = bay._bombs[i]
	assert_object(bomb.get_parent()).is_same(_origin)
	var y0: float = bomb.global_position.y
	var v0: Vector3 = _aircraft.fm.state.velocity
	for k: int in 60:
		bay.step(1.0 / 60.0)
	# Po 1 s spadła ok. 4.9 m względem lotu po prostej.
	var drop: float = y0 + v0.y - bomb.global_position.y
	assert_float(drop).is_between(4.0, 5.5)


func test_doors_swing_open_and_belly_is_cut_out() -> void:
	var bay: BombBay = _aircraft.bomb_bay
	bay.update_view(0.0)
	assert_float(bay._doors[0].rotation.z).is_equal(0.0)
	bay.state.doors = 1.0
	bay.update_view(0.0)
	assert_float(rad_to_deg(bay._doors[1].rotation.z)).is_equal_approx(-BombBay.DOOR_OPEN_DEG, 0.1)
	assert_bool(bay._exterior_meshes.is_empty()).is_false()
	assert_float(float(bay._exterior_meshes[0].get_instance_shader_parameter(&"bay_open"))).is_equal(1.0)


func test_controls_are_reachable_from_the_catwalk() -> void:
	var bay: BombBay = _aircraft.bomb_bay
	var eye: Vector3 = Vector3(0.1, 0.62, -0.95)
	for i: int in bay.controls.size():
		var c: Dictionary = bay.controls[i]
		if c.act == BombBay.Act.PIN:
			continue
		var dir: Vector3 = (Vector3(c.pos) - eye).normalized()
		assert_int(bay.pick(eye, dir)).override_failure_message("nie da się wskazać: %s" % c.title).is_equal(i)
	# Każda bomba z kładki (oko nad kładką, celownik na bok bomby).
	for i: int in bay.controls.size():
		var c: Dictionary = bay.controls[i]
		if c.act != BombBay.Act.PIN:
			continue
		var p: Vector3 = c.pos
		var eye2: Vector3 = Vector3(0.0, 0.62, p.z)
		var hit: int = bay.pick(eye2, (p - eye2).normalized())
		assert_int(hit).override_failure_message("bomba %d zasłonięta" % c.index).is_equal(i)
