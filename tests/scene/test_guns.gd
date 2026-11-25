## Karabiny .50 (FlexibleGun): model użytkownika w skali AN/M2 na
## wszystkich stanowiskach, ograniczenia kątów mocowania i prowadzenie
## karabinu wzrokiem strzelca na jego stanowisku.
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


func _gun(n: String) -> FlexibleGun:
	for g: FlexibleGun in _aircraft.guns:
		if g.name == n:
			return g
	return null


func test_all_gun_positions_built_from_user_model() -> void:
	# Kadłub R75: karabiny w miejscu rekwizytów modelu (burty, ogon z danych
	# wnętrza; nos i policzek przez replace_props). Radio bez .30: R75 nie ma
	# włazu w dachu radia (HIST-TODO).
	assert_object(_aircraft.fuselage).is_not_null()
	assert_int(_aircraft.guns.size()).is_equal(5)
	for n: String in ["WaistGunR", "WaistGunL", "NoseGun", "CheekGun", "TailGuns"]:
		var g: FlexibleGun = _gun(n)
		assert_object(g).override_failure_message("brak " + n).is_not_null()
		assert_object(g.find_child("RingSight", true, false)).is_not_null()
		# Model szczegółowy z pliku GLB (tools/build_mg50.py), nie zastępczy.
		assert_object(g.guns[0].find_child("Prop_jacket", true, false)).is_not_null()
	assert_int(_gun("TailGuns").guns.size()).is_equal(2)
	assert_int(_gun("WaistGunR").guns.size()).is_equal(1)
	# Rekwizyty R75 ukryte, karabiny w ich miejscu.
	var model: Node3D = _aircraft.fuselage.model
	for prop: String in ["R73_Rekwizyt_L_Prop_steel", "R73_Rekwizyt_P_Prop_steel", "R71_Ogon_L_Prop_steel",
			"R71_Ogon_P_Prop_steel", "Prop_steel", "R70_Boczny_Prop_steel"]:
		var mi: Node3D = model.find_child(prop, true, false) as Node3D
		assert_object(mi).override_failure_message("brak " + prop).is_not_null()
		assert_bool(mi.visible).override_failure_message(prop + " widoczny").is_false()
	var lp: Node3D = model.find_child("R73_Rekwizyt_L", true, false) as Node3D
	var gl: FlexibleGun = _gun("WaistGunL")
	assert_float(gl.global_position.distance_to(lp.global_position)).is_less(0.2)
	assert_float(_gun("NoseGun").position.z).is_less(-6.0)
	assert_object(_gun("RadioGun")).is_null()


func test_gun_scaled_to_an_m2_length() -> void:
	var g: FlexibleGun = _gun("WaistGunR")
	var aabb: AABB = AABB()
	var first: bool = true
	for mi: Node in g.guns[0].find_children("*", "MeshInstance3D", true, false):
		var m: MeshInstance3D = mi as MeshInstance3D
		var box: AABB = (g.guns[0].transform * m.transform) * m.get_aabb()
		aabb = box if first else aabb.merge(box)
		first = false
	# AN/M2 (lotniczy): 1.45 m od wylotu do rękojeści.
	assert_float(aabb.size.z).is_equal_approx(1.45, 0.03)
	assert_float(aabb.size.x).is_less(0.2)


func test_b17f_waist_windows_opposite_each_other() -> void:
	# B-17F: okna i karabiny burtowe naprzeciw siebie (bez przesunięcia o całe
	# okno jak w późnym G); w modelu R75 prawy jest 0.35 m przed lewym.
	assert_float(_gun("WaistGunR").position.z).is_equal_approx(_gun("WaistGunL").position.z, 0.4)
	var interior: InteriorData = _aircraft.aircraft_data.interior
	assert_int(interior.box_names.find("chin_turret_arm")).is_equal(-1)


func test_waist_gun_points_out_of_window_and_sticks_out() -> void:
	var g: FlexibleGun = _gun("WaistGunR")
	g.snap()
	assert_float(g.barrel_direction().x).is_greater(0.99)
	var muzzle: Vector3 = g.muzzle_positions()[0]
	var interior: InteriorData = _aircraft.aircraft_data.interior
	# Wylot za poszyciem (na zewnątrz okna), rękojeści w kadłubie.
	assert_float(muzzle.x).is_greater(interior.shell_section(muzzle.z).y)
	var l: FlexibleGun = _gun("WaistGunL")
	l.snap()
	assert_float(l.muzzle_positions()[0].x).is_less(-interior.shell_section(l.position.z).y)


func test_aim_is_clamped_to_mount_limits() -> void:
	var g: FlexibleGun = _gun("TailGuns")
	g.aim_direction(Vector3(1.0, 0.0, 0.0))  # 90° w bok: poza zakresem 30°
	g.snap()
	assert_float(absf(g.yaw)).is_equal_approx(deg_to_rad(30.0), 0.001)
	g.aim_direction(Vector3(0.0, -1.0, 0.2))
	g.snap()
	assert_float(g.pitch).is_equal_approx(deg_to_rad(-25.0), 0.001)
	g.aim_direction(Vector3(0.2, 0.1, 1.0))
	g.snap()
	var d: Vector3 = g.barrel_direction()
	assert_float(d.angle_to(Vector3(0.2, 0.1, 1.0).normalized())).is_less(0.01)


func test_seated_gunner_steers_waist_gun_with_view() -> void:
	var crew: CrewMember = CrewMember.new()
	crew.aircraft = _aircraft
	_aircraft.hull.add_child(crew)
	var interior: InteriorData = _aircraft.aircraft_data.interior
	crew.position = interior.station_positions[interior.station_index(&"waist_right")]
	assert_bool(crew.try_sit(0.5)).is_true()
	assert_str(crew.station_name()).is_equal("waist_right")
	crew.look_yaw -= 0.4  # w prawo (do tyłu)
	crew.look_pitch = 0.3
	for i: int in 60:
		_aircraft._update_guns(1.0 / 60.0)
	var g: FlexibleGun = _gun("WaistGunR")
	var look: Vector3 = -crew.eye_transform().basis.z
	assert_float(g.barrel_direction().angle_to(look)).is_less(0.01)
	# Nieobsadzony lewy stoi w spoczynku.
	assert_float(_gun("WaistGunL").yaw).is_equal(0.0)
	crew.free()
