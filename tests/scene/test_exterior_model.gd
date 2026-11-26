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
	assert_int(_aircraft.propellers.size()).is_equal(data.engines.size())
	for i: int in data.engines.size():
		# Węzły śmigieł bywają pod węzłem z przesunięciem modelu: układ samolotu.
		var hub: Vector3 = _aircraft.global_transform.affine_inverse() * _aircraft.propellers[i].global_position
		var eng: Vector3 = data.engines[i].position
		assert_float(Vector2(hub.x - eng.x, hub.y - eng.y).length()).is_less(0.05)
		assert_float(absf(hub.z - eng.z)).is_less(1.0)


func test_propellers_spin_with_engine_rpm() -> void:
	_aircraft.fm.engines[0].rpm = 2500.0
	_aircraft.fm.engines[2].rpm = 600.0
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


## Punkt na krawędzi spływu za zawiasem (lokalne +Z węzła zawiasu) w układzie samolotu.
func _trailing_point(hinge: Node3D) -> Vector3:
	return _aircraft.global_transform.affine_inverse() * (hinge.global_transform * Vector3(0.0, 0.0, 0.8))


func _hinge(nm: String) -> Node3D:
	for h: Dictionary in _aircraft.exterior_controls.hinges:
		if (h["node"] as Node).name == nm:
			return h["node"]
	return null


func test_control_surfaces_follow_fdm_deflection() -> void:
	# Lotki, klapy, stery wysokości (po 2) i ster kierunku z modelu R76.
	assert_int(_aircraft.exterior_controls.hinges.size()).is_equal(7)
	var ail: Node3D = _hinge("Zawias_Lotka_L")
	var rud: Node3D = _hinge("Zawias_Ster_kierunku")
	var flap: Node3D = _hinge("Zawias_Klapa_P")
	var a0: Vector3 = _trailing_point(ail)
	var r0: Vector3 = _trailing_point(rud)
	var f0: Vector3 = _trailing_point(flap)
	var fm: FlightModel = _aircraft.fm
	for i: int in fm.panels.size():
		match fm.panels[i].data.control:
			SurfaceData.ControlSurface.AILERON_LEFT, SurfaceData.ControlSurface.RUDDER:
				fm.panel_deflection[i] = 12.0
			SurfaceData.ControlSurface.FLAP:
				fm.panel_deflection[i] = 40.0
	_aircraft._process(0.01)
	# + = krawędź spływu w stronę -normalnej: lotka i klapa w dół, ster w lewo (normalna +X).
	assert_float(_trailing_point(ail).y - a0.y).is_less(-0.1)
	assert_float(_trailing_point(flap).y - f0.y).is_less(-0.4)
	assert_float(_trailing_point(rud).x - r0.x).is_less(-0.1)


func test_fx_anchors_come_from_model_nacelles() -> void:
	var a: Dictionary = FxAnchors.resolve(_aircraft.aircraft_data, _aircraft, _aircraft.get_node("Visual/Exterior/Model"))
	for i: int in 4:
		var hub: Vector3 = _aircraft.aircraft_data.engines[i].position
		var cowl: Vector3 = (a[StringName("engine_%d_cowl" % (i + 1))] as Transform3D).origin
		var turbo: Vector3 = (a[StringName("engine_%d_turbo" % (i + 1))] as Transform3D).origin
		assert_float(absf(cowl.x - hub.x)).is_less(0.05)
		assert_float(cowl.y).is_greater(hub.y + 0.4)
		assert_float(turbo.y).is_less(hub.y)
		assert_float(turbo.z).is_greater(hub.z + 2.0)
	assert_float((a[&"fin"] as Transform3D).origin.y).is_greater(1.5)
