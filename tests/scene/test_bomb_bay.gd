## Komora bombowa w kadłubie R75: bomby z modelu komory między grodziami
## kadłuba, przejście między linami, drzwi w spodzie poszycia;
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


func test_bay_fits_fuselage_bulkheads_and_catwalk() -> void:
	var bay: BombBay = _aircraft.bomb_bay
	assert_object(bay).is_not_null()
	var interior: InteriorData = _aircraft.aircraft_data.interior
	# Kadłub R75: grodzie komory i kładka z modelu kadłuba, z modelu komory
	# zostają bomby (konstrukcję Rev7 zastępuje kadłub).
	assert_float(bay.z_front).is_equal_approx(BombBay.R75_Z_FRONT, 0.001)
	assert_float(bay.z_rear).is_equal_approx(BombBay.R75_Z_REAR, 0.001)
	var walk: Node = bay.model.find_child("06_Catwalk__walkway", true, false)
	assert_bool(walk == null or walk.is_queued_for_deletion()).is_true()
	var s4: int = interior.box_names.find("bulkhead_s4_R")
	var s5: int = interior.box_names.find("bulkhead_s5_R")
	assert_float(interior.box_centers[s4].z + 0.5 * interior.box_sizes[s4].z).is_equal_approx(bay.z_front, 0.01)
	assert_float(interior.box_centers[s5].z - 0.5 * interior.box_sizes[s5].z).is_equal_approx(bay.z_rear, 0.01)
	# Liny po bokach przejścia: odstęp większy niż kapsuła załoganta (0.44 m).
	var rope: int = interior.box_names.find("bombbay_rope_R_low")
	assert_float(2.0 * interior.box_centers[rope].x - interior.box_sizes[rope].x).is_greater(2.0 * CrewMember.RADIUS)


func test_bombs_hang_beside_the_passage_inside_fuselage() -> void:
	var bay: BombBay = _aircraft.bomb_bay
	var interior: InteriorData = _aircraft.aircraft_data.interior
	# Komora R81: 8 atrap 500 lb z modelu kadłuba w pełnej długości (AN-M64,
	# 1.502 m, nie skrócone jak w R75), po dwie jedna za drugą na dwóch poziomach.
	assert_int(bay.state.bombs.size()).is_equal(8)
	assert_bool(bay.bombs_from_fuselage).is_true()
	assert_float(bay.bomb_length).is_equal_approx(1.502, 0.01)
	assert_object(_aircraft.fuselage.model.find_child(FuselageModel.BOMB_PREFIX + "*", true, false)).is_null()
	for i: int in bay.state.bombs.size():
		var b: Node3D = bay._bombs[i]
		var p: Vector3 = b.position
		var inner: float = absf(p.x) - bay.bomb_radius
		assert_float(inner).override_failure_message("%s blisko kładki" % b.name).is_greater(0.42)
		var sec: Vector3 = interior.shell_section(p.z)
		assert_float(absf(p.x) + bay.bomb_radius).is_less(sec.y)
		# Nad drzwiami (spód kadłuba R75) i między grodziami komory
		# (komora R81 o 0.5 m dłuższa niż R75).
		assert_float(p.y - bay.bomb_radius).is_greater(bay.door_profile[bay.door_profile.size() - 1].y)
		assert_float(p.z - 0.5 * bay.bomb_length).is_greater(bay.z_front)
		assert_float(p.z + 0.5 * bay.bomb_length).is_less(bay.z_rear)


func test_crew_has_collision_on_catwalk_but_not_in_passage() -> void:
	var interior: InteriorData = _aircraft.aircraft_data.interior
	var catwalk: int = interior.box_names.find("catwalk")
	assert_float(interior.box_centers[catwalk].y + 0.5 * interior.box_sizes[catwalk].y).is_equal_approx(BombBay.R75_CATWALK_Y, 0.001)
	var rack: int = interior.box_names.find("bomb_rack_R")
	var inner: float = interior.box_centers[rack].x - 0.5 * interior.box_sizes[rack].x
	assert_float(inner).is_greater(0.4)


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
	var eye: Vector3 = Vector3(0.1, BombBay.R75_CATWALK_Y + 1.6, -0.95)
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
		var eye2: Vector3 = Vector3(0.0, BombBay.R75_CATWALK_Y + 1.6, p.z)
		var hit: int = bay.pick(eye2, (p - eye2).normalized())
		assert_int(hit).override_failure_message("bomba %d zasłonięta" % c.index).is_equal(i)
