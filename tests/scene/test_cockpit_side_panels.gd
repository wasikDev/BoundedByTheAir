## Panele boczne kokpitu: przełączniki przy burtach da się wskazać celownikiem
## z oczu siedzącego pilota (lewy panel) i drugiego pilota (prawy), nic
## (oparcie fotela, płyta, tarcze) nie zasłania ich na linii wzroku,
## a sfery wyboru sąsiednich przełączników na siebie nie nachodzą.
extends GdUnitTestSuite

## Elementy paneli bocznych (CockpitControlData.name) i fotel, z którego się ich używa.
const LEFT: PackedStringArray = ["booster_0", "booster_1", "booster_2", "booster_3", "generator_0", "generator_1",
		"generator_2", "generator_3", "pitot_heat", "landing_lights", "suit_pilot"]
const RIGHT: PackedStringArray = ["inverter", "inverter_spare", "command_radio", "panel_lights", "suit_copilot"]

var _origin: WorldOrigin
var _aircraft: AircraftNode
var _crew: CrewMember


func before_test() -> void:
	_origin = auto_free(WorldOrigin.new())
	add_child(_origin)
	_aircraft = AircraftNode.new()
	_aircraft.aircraft_data = load("res://data/aircraft/testbox/aircraft.tres") as AircraftData
	_aircraft.sim_frozen = true
	_origin.add_child(_aircraft)
	_crew = CrewMember.new()
	_crew.aircraft = _aircraft
	_aircraft.hull.add_child(_crew)


func after_test() -> void:
	_crew.free()


## Oko siedzącego członka załogi w układzie kokpitu.
func _eye(station: StringName) -> Vector3:
	var interior: InteriorData = _aircraft.aircraft_data.interior
	_crew.position = interior.access_point(interior.station_index(station))
	assert_bool(_crew.try_sit(0.5)).is_true()
	var g: Vector3 = _aircraft.hull.global_transform * _crew.eye_transform().origin
	# W układzie wnętrza (rodzic kokpitu), jak Cockpit.pick.
	return _aircraft.cockpit.get_parent_node_3d().global_transform.affine_inverse() * g


func _index(cp: Cockpit, n: String) -> int:
	for i: int in cp.data.controls.size():
		if String(cp.data.controls[i].name) == n:
			return i
	return -1


## Pierwsza siatka kokpitu (poza samym elementem) przecięta odcinkiem a-b.
func _blocker(cp: Cockpit, a: Vector3, b: Vector3, own: Node) -> String:
	var seg: AABB = AABB(a, Vector3.ZERO).expand(b)
	# Odcinek w układzie wnętrza (rodzic kokpitu; kokpit przesunięty o Cockpit.SHIFT).
	var inv: Transform3D = cp.get_parent_node_3d().global_transform.affine_inverse()
	for n: Node in cp.find_children("*", "MeshInstance3D", true, false):
		var mi: MeshInstance3D = n
		if not mi.is_visible_in_tree() or mi.is_queued_for_deletion() or own.is_ancestor_of(mi) or mi.mesh == null:
			continue
		var xf: Transform3D = inv * mi.global_transform
		if not (xf * mi.get_aabb()).intersects(seg):
			continue
		for s: int in mi.mesh.get_surface_count():
			var arr: Array = mi.mesh.surface_get_arrays(s)
			var v: PackedVector3Array = arr[Mesh.ARRAY_VERTEX]
			var idx: PackedInt32Array = arr[Mesh.ARRAY_INDEX] if arr[Mesh.ARRAY_INDEX] != null else PackedInt32Array()
			var cnt: int = idx.size() if not idx.is_empty() else v.size()
			for t: int in range(0, cnt, 3):
				var p0: Vector3 = xf * v[idx[t] if not idx.is_empty() else t]
				var p1: Vector3 = xf * v[idx[t + 1] if not idx.is_empty() else t + 1]
				var p2: Vector3 = xf * v[idx[t + 2] if not idx.is_empty() else t + 2]
				if Geometry3D.segment_intersects_triangle(a, b, p0, p1, p2) != null:
					return "%s/%s" % [mi.get_parent().name, mi.name]
	return ""


func _check_side(station: StringName, names: PackedStringArray) -> void:
	var cp: Cockpit = _aircraft.cockpit
	var eye: Vector3 = _eye(station)
	for n: String in names:
		var i: int = _index(cp, n)
		assert_int(i).override_failure_message("brak elementu " + n).is_greater_equal(0)
		var target: Vector3 = cp.transform * cp._control_nodes[i].position
		var dist: float = eye.distance_to(target)
		# Fotele pilotów wyżej o Cockpit.SEAT_LIFT (oczy nad osłoną tablicy):
		# pompy na lewej konsoli ok. 1.25 m od oczu, w zasięgu z pochyleniem.
		assert_float(dist).override_failure_message("%s za daleko: %.2f m" % [n, dist]).is_less(1.2 + Cockpit.SEAT_LIFT)
		assert_int(cp.pick(eye, (target - eye).normalized())).override_failure_message(
				"celownik na %s wskazuje inny element" % n).is_equal(i)
		# Linia wzroku do uchwytu (bez ostatnich 2 cm: płyta tuż za nim).
		var end: Vector3 = target + (eye - target).normalized() * 0.02
		var hit: String = _blocker(cp, eye, end, cp._control_nodes[i])
		assert_str(hit).override_failure_message("%s zasłania %s" % [hit, n]).is_empty()


func test_left_panel_reachable_from_pilot_seat() -> void:
	_check_side(&"pilot", LEFT)


func test_right_panel_reachable_from_copilot_seat() -> void:
	_check_side(&"copilot", RIGHT)


func test_side_switches_do_not_overlap() -> void:
	var cp: Cockpit = _aircraft.cockpit
	var all: PackedStringArray = LEFT + RIGHT
	for a: int in all.size():
		for b: int in range(a + 1, all.size()):
			var ca: CockpitControlData = cp.data.controls[_index(cp, all[a])]
			var cb: CockpitControlData = cp.data.controls[_index(cp, all[b])]
			assert_float(ca.position.distance_to(cb.position)).override_failure_message(
					"%s i %s nachodzą na siebie" % [all[a], all[b]]).is_greater(ca.pick_radius_m + cb.pick_radius_m)
