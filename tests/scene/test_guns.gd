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
	return _weapon(n) as FlexibleGun


func _weapon(n: String) -> CrewWeapon:
	for g: CrewWeapon in _aircraft.guns:
		if g.name == n:
			return g
	return null


func test_all_gun_positions_built_from_user_model() -> void:
	# Kadłub R75: karabiny z danych wnętrza w miejscu rekwizytów modelu
	# (burty, ogon, nos, policzek), .30 we włazie dachu radia i dwie
	# wieżyczki z napędem na częściach modelu (górna, kulowa).
	assert_object(_aircraft.fuselage).is_not_null()
	assert_int(_aircraft.guns.size()).is_equal(8)
	for n: String in ["WaistGunR", "WaistGunL", "NoseGun", "CheekGun", "TailGuns", "RadioGun"]:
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
	assert_bool(_gun("RadioGun").caliber_30).is_true()
	assert_object(_weapon("TopTurret") as PoweredTurret).is_not_null()
	assert_object(_weapon("BallTurret") as PoweredTurret).is_not_null()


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


## Każda broń stanowiska ma efekty luf (GunFx) na wylotach: spust strzela.
func test_every_weapon_has_muzzle_fx_and_fires() -> void:
	for w: CrewWeapon in _aircraft.guns:
		assert_int(w.muzzle_nodes().size()).override_failure_message("wyloty " + w.name).is_greater(0)
		assert_int(w.gun_fx.size()).is_equal(w.muzzle_nodes().size())
		assert_str(String(w.station)).is_not_empty()
	var tail: CrewWeapon = _weapon("TailGuns")
	assert_int(tail.gun_fx.size()).is_equal(2)
	tail.trigger = true
	for i: int in 20:
		await get_tree().process_frame
	tail.trigger = false
	assert_int(tail.gun_fx[0].rounds_fired).is_greater(0)
	assert_str(String(_weapon("RadioGun").gun_fx[0].round_type.name)).is_equal(String(RoundBallistics.cal30().name))


## Wieżyczki z napędem: obrót bez ograniczeń w poziomie z prędkością napędu,
## podniesienie w zakresie (kulowa: od poziomu do pionu w dół), części
## modelu obracają się razem z nią.
func test_powered_turrets_slew_with_drive_rate() -> void:
	var ball: PoweredTurret = _weapon("BallTurret") as PoweredTurret
	var gun_mesh: Node3D = ball.find_child("R71_Dolna_L_Prop_steel", true, false) as Node3D
	assert_object(gun_mesh).override_failure_message("karabin kuli nie pod wieżyczką").is_not_null()
	assert_int(ball.find_children("SperryBall_el_*", "MeshInstance3D", true, false).size()).is_greater(0)
	ball.aim_direction(Vector3(0.0, 0.0, 1.0))  # do tyłu: 180°
	ball.update(1.0)
	assert_float(absf(ball.yaw)).is_equal_approx(PoweredTurret.AZIMUTH_RATE, 0.001)
	for i: int in 10:
		ball.update(1.0)
	assert_float(ball.barrel_direction().angle_to(Vector3(0, 0, 1))).is_less(0.01)
	ball.aim_direction(Vector3(0.0, 1.0, -0.2))  # w górę: kula tylko do poziomu
	ball.snap()
	assert_float(ball.pitch).is_less_equal(deg_to_rad(3.0) + 0.001)
	ball.aim_direction(Vector3(0.0, -1.0, 0.0))
	ball.snap()
	assert_float(ball.barrel_direction().y).is_less(-0.99)
	var muzzle: Vector3 = ball.muzzle_positions()[0]
	assert_float(muzzle.y).is_less(-1.4)
	var top: PoweredTurret = _weapon("TopTurret") as PoweredTurret
	top.aim_direction(Vector3(0.0, -1.0, 0.0))
	top.snap()
	assert_float(top.pitch).is_greater_equal(deg_to_rad(-4.0) - 0.001)
	# Oko strzelca w kopule górnej, w kuli (pod podłogą) w dolnej.
	assert_float(top.sight_eye_point().y).is_between(1.3, 1.85)
	assert_float(ball.sight_eye_point().y).is_less(-0.9)


## Strzelec wieżyczki kulowej: wchodzi z góry przy obudowie (nie z drugiego
## końca samolotu), wzrok prowadzi kulę, a wzrok nie wychodzi poza zakres.
func test_ball_turret_manned_from_hatch() -> void:
	var crew: CrewMember = CrewMember.new()
	crew.aircraft = _aircraft
	_aircraft.hull.add_child(crew)
	var interior: InteriorData = _aircraft.aircraft_data.interior
	var st: int = interior.station_index(&"ball_turret")
	crew.position = Vector3(0.0, 0.4, 3.9)  # w drzwiach radia, daleko od kuli
	assert_bool(crew.try_sit()).is_false()
	crew.position = interior.access_point(st)
	assert_bool(crew.try_sit()).is_true()
	assert_str(crew.station_name()).is_equal("ball_turret")
	assert_object(_aircraft.manned_gun(crew)).is_equal(_weapon("BallTurret"))
	crew.look_pitch = 0.8  # w górę: poza zakresem kuli
	_aircraft._update_guns(1.0 / 60.0)
	assert_float(crew.look_pitch).is_less_equal(deg_to_rad(3.0) + 0.001)
	crew.stand_up()
	assert_float(crew.position.distance_to(interior.access_point(st))).is_less(0.3)
	crew.free()


func test_top_turret_has_reflector_sight_and_detailed_guns() -> void:
	# Wieżyczka górna: celownik odblaskowy w kołysce (na linii oka strzelca),
	# szczegółowe AN/M2 zamiast rekwizytów i wnętrze pierścienia (azymut).
	var t: PoweredTurret = _weapon("TopTurret") as PoweredTurret
	assert_object(t).is_not_null()
	var el: Node3D = t.find_child("Elevation", true, false) as Node3D
	var az: Node3D = t.find_child("Azimuth", true, false) as Node3D
	var reticle: MeshInstance3D = el.find_child("R71_Gorna_Celownik_reticle", true, false) as MeshInstance3D
	assert_object(reticle).is_not_null()
	var eye: Vector3 = t.sight_eye_point()
	var c: Vector3 = (t.get_parent() as Node3D).global_transform.affine_inverse() \
			* reticle.global_transform * reticle.get_aabb().get_center()
	var to_reticle: Vector3 = (c - eye).normalized()
	assert_float(to_reticle.dot(t.barrel_direction().normalized())).is_greater(0.99)
	# Bryła Sperry A-1 (paczka użytkownika): kopuła i wnętrze obracają się w azymucie.
	var az_parts: Array[Node] = az.find_children("SperryTop_az_*", "MeshInstance3D", true, false)
	assert_int(az_parts.size()).is_greater(0)
	assert_int(az.find_children("SperryTop_fix_*", "MeshInstance3D", true, false).size()).is_equal(0)
	# Ten sam szczegółowy AN/M2 co w karabinach ruchomych (mg50_detail).
	var steel: MeshInstance3D = el.find_child("R71_Gorna_L_Prop_steel", true, false) as MeshInstance3D
	var ref: MeshInstance3D = _gun("WaistGunR").find_child("Prop_steel", true, false) as MeshInstance3D
	assert_object(steel).is_not_null()
	assert_object(ref).is_not_null()
	assert_int(steel.mesh.get_faces().size()).is_equal(ref.mesh.get_faces().size())
	assert_int(t.muzzle_nodes().size()).is_equal(2)


func test_interior_details_hidden_from_outside() -> void:
	var det: Node3D = _aircraft.fuselage.model.find_child("Details", true, false) as Node3D
	assert_object(det).is_not_null()
	var red: MeshInstance3D = det.find_child("Det_red", true, false) as MeshInstance3D
	assert_object(red).is_not_null()
	_aircraft.fuselage.set_detail_visible(false)
	assert_bool(red.visible).is_false()
	_aircraft.fuselage.set_detail_visible(true)
	assert_bool(red.visible).is_true()


## Żaden karabin nie wisi w powietrzu: każdy ma mocowanie. Nos i policzek
## (B-17F) obracają się w gnieździe kulowym w pleksi: kula leży na osi lufy
## w każdym położeniu, komora zamka zostaje za szybą, wylot przed nią.
## Ogon: kołyska na poprzeczce między burtami.
func test_every_flexible_gun_is_mounted() -> void:
	for n: String in ["WaistGunR", "WaistGunL", "RadioGun"]:
		assert_object(_gun(n).find_child("Pintle", true, false)).override_failure_message("czop " + n).is_not_null()
	var tail: FlexibleGun = _gun("TailGuns")
	assert_int(tail.mount_kind).is_equal(FlexibleGun.MOUNT_CROSSBAR)
	var bar: MeshInstance3D = tail.find_child("Crossbar", true, false) as MeshInstance3D
	assert_object(bar).is_not_null()
	assert_float((bar.mesh as BoxMesh).size.x).is_greater(0.5)
	for n: String in ["NoseGun", "CheekGun"]:
		var g: FlexibleGun = _gun(n)
		assert_int(g.mount_kind).override_failure_message("gniazdo " + n).is_equal(FlexibleGun.MOUNT_SOCKET)
		assert_object(g.find_child("SocketBall", true, false)).is_not_null()
		assert_object(g.find_child("Pintle", true, false)).is_null()
		for dir: Vector3 in [g.barrel_direction(), g.barrel_direction() + Vector3(0.3, 0.2, 0.0)]:
			g.aim_direction(dir)
			g.snap()
			var m: Vector3 = g.muzzle_positions()[0]
			var axis: Vector3 = g.barrel_direction().normalized()
			# Środek kuli (czop) na prostej lufy, wylot ok. 0.3-0.7 m przed kulą.
			var to_pivot: Vector3 = g.position - m
			assert_float(to_pivot.cross(axis).length()).override_failure_message(n + ": kula poza osią lufy").is_less(0.01)
			assert_float(-to_pivot.dot(axis)).is_between(0.25, 0.75)


func test_trigger_fires_along_the_aimed_barrel_with_recoil() -> void:
	var g: FlexibleGun = _gun("WaistGunR")
	g.aim_direction(Vector3(1.0, 0.25, 0.3))
	g.snap()
	var f: GunFx = g.gun_fx[0]
	var dirs: Array[Vector3] = []
	f.shot.connect(func(_p: Vector3, v: Vector3, _t: bool) -> void: dirs.append(v.normalized()))
	f.carrier_velocity = func(_p: Vector3) -> Vector3: return Vector3.ZERO
	g.trigger = true
	g.update(1.0 / 60.0)
	assert_bool(f.trigger).is_true()
	f._process(0.5)  # ~1/2 s ognia: 6–7 pocisków (750–850 strz./min)
	assert_int(f.rounds_fired).is_between(5, 8)
	assert_bool(g.is_firing()).is_true()
	var want: Vector3 = (g.get_parent_node_3d().global_basis * g.barrel_direction()).normalized()
	for d: Vector3 in dirs:
		assert_float(d.angle_to(want)).is_less(0.03)
	g.trigger = false
	for i: int in 10:
		g.update(1.0 / 60.0)
	assert_bool(f.trigger).is_false()
	assert_bool(g.is_firing()).is_false()
