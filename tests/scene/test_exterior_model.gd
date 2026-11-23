## Model zewnętrzny: wczytuje się z danych, ma 4 śmigła na osiach silników
## FDM, śmigła kręcą się wg przepustnicy, wnętrze da się ukryć.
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


func test_propellers_sit_on_engine_axes() -> void:
	var data: AircraftData = _aircraft.aircraft_data
	assert_int(_aircraft.propellers.size()).is_equal(data.thrusters.size())
	for i: int in data.thrusters.size():
		var hub: Vector3 = _aircraft.propellers[i].position
		var eng: Vector3 = data.thrusters[i].position
		assert_float(Vector2(hub.x - eng.x, hub.y - eng.y).length()).is_less(0.05)
		assert_float(absf(hub.z - eng.z)).is_less(1.0)


func test_propellers_spin_with_throttle() -> void:
	_aircraft.fm.controls.throttle = PackedFloat32Array([1.0, 1.0, 0.0, 0.0])
	var b0: Basis = _aircraft.propellers[0].basis
	var b2: Basis = _aircraft.propellers[2].basis
	_aircraft._process(0.01)
	var full: float = b0.get_rotation_quaternion().angle_to(_aircraft.propellers[0].basis.get_rotation_quaternion())
	var idle: float = b2.get_rotation_quaternion().angle_to(_aircraft.propellers[2].basis.get_rotation_quaternion())
	assert_float(full).is_greater(idle)
	assert_float(idle).is_greater(0.0)
	# Oś obrotu = oś silnika (lokalne Z): Z śmigła się nie zmienia.
	assert_float(_aircraft.propellers[0].basis.z.distance_to(b0.z)).is_less(1e-4)


func test_interior_can_be_hidden_for_exterior_view() -> void:
	var interior: Node3D = _aircraft.get_node("Visual/Interior") as Node3D
	_aircraft.set_interior_visible(false)
	assert_bool(interior.visible).is_false()
	_aircraft.set_interior_visible(true)
	assert_bool(interior.visible).is_true()
