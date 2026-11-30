## Kokpit: przyrządy i elementy sterujące zbudowane z danych, celownik
## z oczu pilota trafia w dźwignię, wskazówka obrotomierza idzie za RPM.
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


func test_cockpit_built_from_data() -> void:
	var cp: Cockpit = _aircraft.cockpit
	assert_object(cp).is_not_null()
	assert_int(cp.data.instruments.size()).is_greater(20)
	assert_int(cp.data.controls.size()).is_greater(20)


func test_pilot_eye_ray_picks_throttle() -> void:
	var cp: Cockpit = _aircraft.cockpit
	var interior: InteriorData = _aircraft.aircraft_data.interior
	var eye: Vector3 = interior.station_positions[0] + Vector3(0.0, CrewMember.EYE_HEIGHT, 0.0)
	var idx: int = -1
	for i: int in cp.data.controls.size():
		if cp.data.controls[i].binding == "throttle/0":
			idx = i
	var target: Vector3 = cp.data.controls[idx].position
	# Dźwignia stoi w położeniu zależnym od wartości: celuj w jej uchwyt.
	_aircraft.instruments.step(0.016, _aircraft.fm)
	cp.update_view(_aircraft.instruments, _aircraft.fm.controls)
	# Węzeł kokpitu przesunięty (Cockpit.SHIFT): uchwyt w układzie wnętrza.
	target = cp.transform * cp._control_nodes[idx].position
	var dir: Vector3 = (target - eye).normalized()
	assert_int(cp.pick(eye, dir)).is_equal(idx)
	# Obok (10 cm w bok) nic nie jest wskazane albo inny element.
	assert_int(cp.pick(eye, (target + Vector3(0, 0.2, 0) - eye).normalized())).is_not_equal(idx)


func test_tachometer_needle_follows_rpm() -> void:
	var cp: Cockpit = _aircraft.cockpit
	var idx: int = -1
	for i: int in cp.data.instruments.size():
		if cp.data.instruments[i].reading == &"rpm/0":
			idx = i
	_aircraft.fm.engines[0].rpm = 0.0
	_aircraft.instruments = FlightInstruments.new()
	_aircraft.instruments.step(0.016, _aircraft.fm)
	cp.update_view(_aircraft.instruments, _aircraft.fm.controls)
	# Tablica R94: obroty silnika 1 na lewej wskazówce tarczy RPM_12.
	var needle: Node3D = cp.r94.panel.find_child("RPM_12_Wskazowka_1", true, false) as Node3D \
			if cp.r94 != null else cp._needles[idx][0]
	var a0: float = needle.rotation.z
	_aircraft.fm.engines[0].rpm = 2500.0
	for i: int in 400:
		_aircraft.instruments.step(0.016, _aircraft.fm)
	cp.update_view(_aircraft.instruments, _aircraft.fm.controls)
	# 2500 z 3500 przy -135..135: kąt 57.9°, wskazówka obraca się w prawo (-Z).
	assert_float(rad_to_deg(a0)).is_equal_approx(135.0, 0.5)
	assert_float(rad_to_deg(needle.rotation.z)).is_equal_approx(-57.86, 1.0)


func test_yoke_and_pedals_follow_controls() -> void:
	var cp: Cockpit = _aircraft.cockpit
	var c: ControlInputs = ControlInputs.new()
	c.ensure_engines(4)
	c.elevator = 1.0
	c.aileron = 1.0
	c.rudder = 1.0
	cp.update_view(_aircraft.instruments, c)
	var column: Node3D = cp._yokes[0][0]
	var wheel: Node3D = cp._yokes[0][1]
	# Ściągnięty wolant: góra kolumny bliżej pilota (+z); koło w prawo (zgodnie z zegarem).
	assert_float(column.rotation.x).is_greater(0.1)
	assert_float(wheel.rotation.z).is_less(-0.5)
	# Prawy pedał do przodu (-z) przy wychyleniu w prawo.
	assert_float((cp._yokes[0][3] as Node3D).position.z).is_less((cp._yokes[0][2] as Node3D).position.z)


func test_interior_shell_and_radio_station() -> void:
	var interior: InteriorData = _aircraft.aircraft_data.interior
	assert_array(interior.validate()).is_empty()
	# Poszycie obejmuje ściany kolizyjne na wysokości barków w części burtowej.
	assert_float(interior.shell_point(6.5, PI * 0.5).x).is_greater(1.0)
	assert_int(interior.station_index(&"radio")).is_greater(1)


func test_navigator_station_in_nose() -> void:
	var interior: InteriorData = _aircraft.aircraft_data.interior
	# Model nosa użytkownika z fotelami, stołem i tablicami; stanowisko
	# dokłada lampkę, podświetlenie i kompas podwieszony.
	var nose: NoseModel = _aircraft.find_child("NoseModel", true, false) as NoseModel
	if _aircraft.fuselage != null:
		# Kadłub R75 ma własny nos ze stanowiskami: bez modelu nosa z #10;
		# tarcze nawigatora leżą na tablicach R75 (R35_Nose_23_Side_Panel),
		# widoczne i zwrócone do oka nawigatora.
		assert_object(nose).is_null()
		var nav_i: int = interior.station_index(&"navigator")
		var nav_eye: Vector3 = interior.station_positions[nav_i] + Vector3(0.0, CrewMember.EYE_HEIGHT, 0.0)
		var count: int = 0
		for inst: InstrumentData in _aircraft.cockpit.data.instruments:
			if not String(inst.name).begins_with("nav_"):
				continue
			count += 1
			assert_float(inst.position.z).is_between(-5.5, -3.8)
			assert_float(absf(inst.position.x)).is_between(0.55, 0.8)
			if not String(inst.name).begins_with("nav_o2"):
				assert_float(inst.facing.normalized().dot((nav_eye - inst.position).normalized())).is_greater(0.3)
		assert_int(count).is_greater_equal(9)
		for n: Node in _aircraft.cockpit.find_children("nav_*", "Node3D", true, false):
			assert_bool((n as Node3D).visible).is_true()
		return
	assert_object(nose).is_not_null()
	assert_object(nose.model.find_child("22_Navigator_Table*", true, false)).is_not_null()
	await get_tree().process_frame
	assert_object(nose.model.find_child("MG50_Front_Display_Prop*", true, false)).is_null()
	var ns: NavigatorStation = _aircraft.find_child("NavigatorStation", true, false) as NavigatorStation
	assert_object(ns).is_not_null()
	assert_object(ns.table_light).is_not_null()
	assert_object(ns.find_child("MagCompassBowl", true, false)).is_not_null()
	# Fotel nawigatora z modelu: stanowisko przy jego siedzisku.
	var i: int = interior.station_index(&"navigator")
	var seat: Vector3 = NoseModel.to_aircraft(Vector3(-0.33, 0.65, 1.14))
	assert_float(Vector2(interior.station_positions[i].x, interior.station_positions[i].z).distance_to(Vector2(seat.x, seat.z))).is_less(0.15)
	# Tarcze nawigatora (żywe, w kokpicie) zwrócone do oka nawigatora.
	var eye: Vector3 = interior.station_positions[i] + Vector3(0.0, CrewMember.EYE_HEIGHT, 0.0)
	var names: Array[String] = []
	for inst: InstrumentData in _aircraft.cockpit.data.instruments:
		if String(inst.name).begins_with("nav_"):
			names.append(String(inst.name))
			assert_float(inst.position.z).is_less(NavigatorStation.DECK_FRONT_Z)
			if not String(inst.name).begins_with("nav_o2"):
				assert_float(inst.facing.normalized().dot((eye - inst.position).normalized())).is_greater(0.4)
	for n2: String in ["nav_ias", "nav_alt", "nav_compass", "nav_adf", "nav_clock", "nav_fat", "nav_magnetic", "nav_o2_psi"]:
		assert_array(names).contains([n2])


func test_nose_model_only_visible_from_nose() -> void:
	var nose: NoseModel = _aircraft.find_child("NoseModel", true, false) as NoseModel
	if nose == null:
		# Kadłub R75: nos z modelu kadłuba (test_navigator_station_in_nose).
		assert_object(_aircraft.fuselage).is_not_null()
		return
	assert_bool(NoseModel.camera_in_nose(Vector3(-0.25, 0.03, -7.2))).is_true()
	# Oko pilota i nawigatora w przejściu za kokpitem: poza nosem.
	assert_bool(NoseModel.camera_in_nose(Vector3(-0.53, 0.95, -4.42))).is_false()
	assert_bool(NoseModel.camera_in_nose(Vector3(-0.28, 0.62, -3.75))).is_false()
	_aircraft.view_local = Vector3(-0.53, 0.95, -4.42)
	nose._process(0.0)
	assert_bool(nose.model.visible).is_false()
	_aircraft.view_local = Vector3(-0.25, 0.03, -7.2)
	nose._process(0.0)
	assert_bool(nose.model.visible).is_true()


## Przyrządy z kompletu detali R75: model w miejscu tarczy, wskazówka
## w uchwycie stoi pionowo przy kącie 0 (cofnięty kąt z modelu) i idzie
## za wskazaniem jak wskazówka rysowana; panel mechanika ma amperomierze.
func test_kit_instruments_replace_drawn_dials() -> void:
	var cp: Cockpit = _aircraft.cockpit
	var with_model: int = 0
	var ias: int = -1
	# Z tablicą R94 prędkościomierz tablicy ma wskazówkę R94; z kompletu
	# zostaje ten sam przyrząd u nawigatora.
	var ias_name: StringName = &"nav_ias" if cp.r94 != null else &"ias"
	for i: int in cp.data.instruments.size():
		var inst: InstrumentData = cp.data.instruments[i]
		if inst.model_path != "":
			with_model += 1
			assert_bool(ResourceLoader.exists(inst.model_path)).is_true()
			var root: Node = cp.get_node_or_null(String(inst.name).validate_node_name())
			if root != null:
				assert_object(root.get_node_or_null("Model")).is_not_null()
		if inst.name == ias_name:
			ias = i
	assert_int(with_model).is_greater_equal(30 if cp.r94 != null else 40)
	assert_int(ias).is_not_equal(-1)
	var pivot: Node3D = cp._needles[ias][0]
	# Wskazówka w uchwycie: przy obrocie uchwytu 0 koniec wskazuje górę.
	var saved: float = pivot.rotation.z
	pivot.rotation.z = 0.0
	assert_float(rad_to_deg(Cockpit._hand_angle(pivot))).is_equal_approx(0.0, 1.0)
	pivot.rotation.z = saved
	var fi: FlightInstruments = FlightInstruments.new()
	fi.values[&"ias_mph"] = 150.0
	fi._initialized = true
	cp._update_instrument(cp.data.instruments[ias], cp._needles[ias], fi)
	# 150 mph to środek nadruku 0..300: wskazówka w pionie.
	assert_float(rad_to_deg(pivot.rotation.z)).is_equal_approx(0.0, 0.5)
	for n: String in ["eng_amps_1", "eng_amps_4", "eng_volts", "eng_ac_volts"]:
		assert_object(cp.get_node_or_null(n)).is_not_null()


## Tablica R94 (assets/models/b17g/cockpit/r94): stoi w miejscu lica tablicy,
## wskazówki idą za odczytami wg nadruku, horyzont i żyrokompas z kompletu
## w tarczach ATT/GYRO, przyciski chorągiewkowania są uchwytami elementów.
func test_r94_panel_replaces_panel_face() -> void:
	var cp: Cockpit = _aircraft.cockpit
	if not CockpitR94.available():
		return
	assert_object(cp.r94).is_not_null()
	assert_object(cp.r94.pedestal).is_not_null()
	assert_object(cp.r94.overhead).is_not_null()
	# Górna krawędź tablicy na wysokości tablicy kadłuba R87 (1.04 m).
	assert_float(cp.r94.panel.position.y + 0.5 * CockpitR94.PANEL_SIZE.y).is_equal_approx(1.04, 0.02)
	var n_needles: int = CockpitR94.NEEDLES.size()
	if CockpitR94.r96_available():
		n_needles += CockpitR94.OVERHEAD_NEEDLES.size()
	assert_int(cp.r94._needles.size()).is_equal(n_needles)
	var fi: FlightInstruments = FlightInstruments.new()
	fi.values[&"ias_mph"] = 150.0
	fi.values[&"alt_ft"] = 2500.0
	fi.values[&"volts"] = 15.0
	fi._initialized = true
	cp.r94.update(fi)
	if CockpitR94.r96_available():
		# Kokpit R96: woltomierz mostka w suficie, 15 V w połowie łuku ±125°.
		var volts: Node3D = cp.r94.overhead.find_child("Wskazowka_VOLTS", true, false) as Node3D
		assert_float(rad_to_deg(volts.rotation.z)).is_equal_approx(0.0, 0.5)
	var ias: Node3D = cp.r94.panel.find_child("IAS_Wskazowka_1", true, false) as Node3D
	assert_float(rad_to_deg(ias.rotation.z)).is_equal_approx(-160.0, 0.5)
	# Wysokościomierz: duża wskazówka 1000 ft na obrót, mała 10000 ft.
	var alt1: Node3D = cp.r94.panel.find_child("ALT_Wskazowka_1", true, false) as Node3D
	var alt2: Node3D = cp.r94.panel.find_child("ALT_Wskazowka_2", true, false) as Node3D
	assert_float(absf(rad_to_deg(alt1.rotation.z))).is_equal_approx(180.0, 0.5)
	assert_float(rad_to_deg(alt2.rotation.z)).is_equal_approx(-90.0, 0.5)
	var att: InstrumentData = null
	for inst: InstrumentData in cp.data.instruments:
		assert_bool(cp._on_main_panel(inst.position) and not CockpitR94.KIT_SLOTS.has(inst.name)).is_false()
		if inst.name == &"attitude":
			att = inst
	assert_object(att).is_not_null()
	assert_vector(att.position).is_equal_approx(cp.r94.dial_position("ATT") + Vector3(0, 0, 0.002), Vector3.ONE * 0.001)
	for i: int in cp.data.controls.size():
		var c: CockpitControlData = cp.data.controls[i]
		if c.name == &"feather_0":
			assert_object(cp._control_nodes[i].get_node_or_null("Handle")).is_not_null()
			assert_vector(c.position).is_equal_approx(cp.r94.dial_position("PDI") + Vector3(0.155, -0.149, 0.0), Vector3.ONE * 0.01)


## Pulpit podłogowy R95: przepustnica 1 to dźwignia R95, obraca się z wartością
## (pełny gaz = rękojeść do przodu), węzeł elementu stoi w rękojeści.
func test_r95_throttle_lever_follows_control() -> void:
	var cp: Cockpit = _aircraft.cockpit
	if cp.r94 == null or not CockpitR94.floor_available():
		return
	assert_object(cp.r94.floor_pedestal).is_not_null()
	var idx: int = -1
	for i: int in cp.data.controls.size():
		if cp.data.controls[i].name == &"throttle_0":
			idx = i
	var node: Node3D = cp._control_nodes[idx]
	assert_bool(node.has_meta(&"r95_lever")).is_true()
	var c: CockpitControlData = cp.data.controls[idx]
	cp._update_control(c, node, c.min_value, false)
	var idle: Vector3 = node.position
	cp._update_control(c, node, c.max_value, false)
	assert_float(node.position.z).is_less(idle.z - 0.05)
	var pivot: Node3D = (node.get_meta(&"r95_lever") as Array)[0]
	assert_float(rad_to_deg(pivot.rotation.x)).is_equal_approx(-30.0, 0.5)
