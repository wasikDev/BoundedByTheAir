## Łączenie nieruchomych siatek (StaticBatcher): te same materiały w jedną
## siatkę w tym samym miejscu, wykluczenia i przezroczyste zostają, gęste
## drobiazgi zostają osobno, drobiazgi bez cienia; kokpit i kadłub samolotu
## zachowują ruchome części.
extends GdUnitTestSuite

var _root: Node3D


func before_test() -> void:
	_root = auto_free(Node3D.new())
	add_child(_root)


func _box(parent: Node3D, pos: Vector3, mat: Material, size: Vector3 = Vector3.ONE * 0.5) -> MeshInstance3D:
	var mi: MeshInstance3D = MeshInstance3D.new()
	var b: BoxMesh = BoxMesh.new()
	b.size = size
	mi.mesh = b
	mi.material_override = mat
	mi.position = pos
	parent.add_child(mi)
	return mi


func test_same_material_merged_in_place() -> void:
	var m: StandardMaterial3D = StandardMaterial3D.new()
	var holder: Node3D = Node3D.new()
	holder.position = Vector3(0.3, 0.0, 0.0)
	holder.rotation.y = 0.5
	_root.add_child(holder)
	_box(_root, Vector3(0, 0, 0), m)
	_box(holder, Vector3(0, 1, 0), m)
	var out: Array[MeshInstance3D] = StaticBatcher.merge(_root, [], Callable(), false)
	assert_int(out.size()).is_equal(1)
	assert_int(_root.find_children("*", "MeshInstance3D", true, false).size()).is_equal(1)
	var aabb: AABB = out[0].get_aabb()
	# Dwie kostki 0,5 m: od y=-0,25 do y=1,25.
	assert_float(aabb.position.y).is_equal_approx(-0.25, 0.01)
	assert_float(aabb.end.y).is_equal_approx(1.25, 0.01)
	assert_object(out[0].mesh.surface_get_material(0)).is_same(m)


func test_excluded_transparent_and_queued_stay() -> void:
	var m: StandardMaterial3D = StandardMaterial3D.new()
	var glass: StandardMaterial3D = StandardMaterial3D.new()
	glass.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	var keep: MeshInstance3D = _box(_root, Vector3(0, 0, 0), m)
	_box(_root, Vector3(1, 0, 0), m)
	_box(_root, Vector3(2, 0, 0), m)
	var g1: MeshInstance3D = _box(_root, Vector3(0, 1, 0), glass)
	var g2: MeshInstance3D = _box(_root, Vector3(1, 1, 0), glass)
	var gone: MeshInstance3D = _box(_root, Vector3(3, 0, 0), m)
	gone.queue_free()
	var out: Array[MeshInstance3D] = StaticBatcher.merge(_root, [keep], Callable(), false)
	assert_int(out.size()).is_equal(1)
	assert_bool(is_instance_valid(keep) and keep.is_inside_tree()).is_true()
	assert_bool(g1.is_inside_tree() and g2.is_inside_tree()).is_true()
	# Usuwana w tej klatce siatka (x = 3) nie wraca w paczce: kostki x = 1 i 2.
	assert_float(out[0].get_aabb().end.x).is_equal_approx(2.25, 0.01)


func test_dense_small_parts_stay_and_small_lose_shadow() -> void:
	var m: StandardMaterial3D = StandardMaterial3D.new()
	var dense: Array[MeshInstance3D] = []
	for i: int in 2:
		var mi: MeshInstance3D = MeshInstance3D.new()
		var s: SphereMesh = SphereMesh.new()
		s.radius = 0.05
		s.height = 0.1
		s.radial_segments = 64
		s.rings = 32
		var am: ArrayMesh = ArrayMesh.new()
		am.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, s.get_mesh_arrays())
		mi.mesh = am
		mi.material_override = m
		mi.position = Vector3(i * 0.2, 0, 0)
		_root.add_child(mi)
		dense.append(mi)
	_box(_root, Vector3(0, 0.5, 0), m, Vector3.ONE * 0.05)
	_box(_root, Vector3(0.1, 0.5, 0), m, Vector3.ONE * 0.05)
	var out: Array[MeshInstance3D] = StaticBatcher.merge(_root, [], Callable(), false)
	for mi: MeshInstance3D in dense:
		assert_bool(mi.is_inside_tree()).is_true()
	assert_int(out.size()).is_equal(1)
	assert_int(out[0].cast_shadow).is_equal(GeometryInstance3D.SHADOW_CASTING_SETTING_OFF)
	assert_int(int(out[0].get_meta(&"small_cast"))).is_equal(GeometryInstance3D.SHADOW_CASTING_SETTING_ON)


func test_aircraft_keeps_moving_parts() -> void:
	var origin: WorldOrigin = WorldOrigin.new()
	_root.add_child(origin)
	var ac: AircraftNode = AircraftNode.new()
	ac.aircraft_data = load("res://data/aircraft/testbox/aircraft.tres") as AircraftData
	origin.add_child(ac)
	await await_idle_frame()
	assert_object(ac.cockpit).is_not_null()
	assert_object(ac.fuselage).is_not_null()
	# Paczki są, a wskazówki, dźwignie i wolanty dalej osobnymi węzłami.
	assert_int(ac.cockpit.find_children("Batch_*", "MeshInstance3D", false, false).size()).is_greater(10)
	assert_int(ac.fuselage.model.find_children("Batch_*", "MeshInstance3D", false, false).size()).is_greater(10)
	for list: Array in ac.cockpit._needles:
		for v: Variant in list:
			if v is Node3D:
				assert_bool((v as Node3D).is_inside_tree()).is_true()
	for n: Node3D in ac.cockpit._control_nodes:
		assert_bool(n.is_inside_tree()).is_true()
		if n.has_meta(&"r95_lever"):
			# Dźwignia pulpitu R95: oś i rękojeść zostają w modelu.
			for part: Variant in (n.get_meta(&"r95_lever") as Array).slice(0, 2):
				assert_bool(is_instance_valid(part) and (part as Node3D).is_inside_tree()).is_true()
		else:
			assert_object(n.get_node_or_null("Handle")).is_not_null()
	# Wskazówki tablicy R94–R96 nie trafiają do paczek.
	if ac.cockpit.r94 != null:
		for nd: Array in ac.cockpit.r94._needles:
			assert_bool(is_instance_valid(nd[0]) and (nd[0] as Node3D).is_inside_tree()).is_true()
	# Widok z zewnątrz chowa też połączone wnętrze.
	ac.fuselage.set_detail_visible(false)
	for b: Node in ac.fuselage.model.find_children("Batch_*", "MeshInstance3D", false, false):
		if String(b.get_meta(&"batch_group", "")) == "int":
			assert_bool((b as MeshInstance3D).visible).is_false()
	ac.fuselage.set_detail_visible(true)
