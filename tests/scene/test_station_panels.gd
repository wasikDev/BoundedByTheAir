## Elementy poza kokpitem podpięte do instalacji: skrzynki regulatorów tlenu
## i kombinezonów przy stanowiskach (StationPanels), pulpit przełączników
## radiooperatora (interkom, radiokompas, IFF, nadajniki dowódcze) i ich
## skutki w symulacji.
extends GdUnitTestSuite

const DT: float = 1.0 / 120.0

var _origin: WorldOrigin
var _aircraft: AircraftNode


func before_test() -> void:
	_origin = auto_free(WorldOrigin.new())
	add_child(_origin)
	_aircraft = AircraftNode.new()
	_aircraft.aircraft_data = load("res://data/aircraft/testbox/aircraft.tres") as AircraftData
	_aircraft.sim_frozen = true
	_origin.add_child(_aircraft)
	_aircraft.fm.reset_on_ground(0.0, true)


func _run(seconds: float) -> void:
	for i: int in int(seconds / DT):
		_aircraft._couple_stations()
		_aircraft.fm.step(DT)


func _load(id: StringName) -> DcLoad:
	return _aircraft.fm.systems.element(id) as DcLoad


func test_every_station_has_a_panel_with_working_levers() -> void:
	var sp: StationPanels = _aircraft.station_panels
	assert_object(sp).is_not_null()
	var interior: InteriorData = _aircraft.aircraft_data.interior
	for st: String in StationPanels.STATIONS:
		assert_bool(interior.station_names.has(st)).override_failure_message("brak stanowiska " + st).is_true()
		assert_object(sp.get_node_or_null("Panel_" + st)).override_failure_message("brak skrzynki " + st).is_not_null()
	var sc: SystemControls = _aircraft.fm.systems.controls
	for i: int in sp.controls.size():
		var c: Dictionary = sp.controls[i]
		var before: bool = sp.value(i)
		sp.activate(i)
		assert_bool(sp.value(i)).override_failure_message(String(c.key)).is_equal(not before)
		assert_bool(sc.is_on(c.key, false) == sp.value(i)).is_true()
		# Celownik z przodu skrzynki trafia ten element.
		var p: Vector3 = sp.control_position(i)
		var box: Node3D = (c.node as Node3D).get_parent() as Node3D
		var normal: Vector3 = sp.transform.basis * box.transform.basis * Vector3.BACK
		var eye: Vector3 = p + normal * 0.5
		assert_int(sp.pick(eye, (p - eye).normalized())).override_failure_message("celownik na " + String(c.key)).is_equal(i)


func test_suit_switch_draws_current() -> void:
	var sp: StationPanels = _aircraft.station_panels
	var idx: int = -1
	for i: int in sp.controls.size():
		if sp.controls[i].key == &"suit/tail":
			idx = i
	assert_int(idx).is_greater_equal(0)
	_run(0.5)
	assert_float(_load(&"elec/suit_tail").current).is_less(0.5)
	sp.activate(idx)
	_run(0.5)
	assert_float(_load(&"elec/suit_tail").current).is_greater(5.0)


func test_emergency_and_automix_change_oxygen_use() -> void:
	var fm: FlightModel = _aircraft.fm
	fm.reset_level(7600.0, 75.0)  # 25 000 ft: tlen z instalacji
	var ox: OxygenCoupling = fm.oxygen
	var i: int = ox.index_of(&"tail")
	assert_int(i).is_greater_equal(0)
	_run(10.0)
	var normal: float = ox.crew[i].o2_l_s
	var sc: SystemControls = fm.systems.controls
	sc.set_value(&"oxy/tail/automix", 0.0)  # czysty tlen
	_run(10.0)
	var pure: float = ox.crew[i].o2_l_s
	assert_float(pure).is_greater(normal)
	sc.set_value(&"oxy/tail/emergency", 1.0)
	_run(10.0)
	assert_float(ox.crew[i].o2_l_s).is_greater(pure)


func test_radio_switch_bank_drives_loads() -> void:
	var r: RadioSet = _aircraft.radio_room.radio
	_run(0.5)
	assert_float(_load(&"elec/iff").current).is_less(0.5)
	assert_float(_load(&"elec/command_tx").current).is_less(0.5)
	assert_float(_load(&"elec/interphone").current).is_greater(0.5)
	assert_float(_load(&"elec/radio_compass").current).is_greater(0.5)
	r.set_value(&"sw_iff", 1.0)
	r.set_value(&"sw_command", 1.0)
	r.set_value(&"sw_interphone", 0.0)
	r.set_value(&"sw_compass", 0.0)
	_run(0.5)
	assert_float(_load(&"elec/iff").current).is_greater(0.5)
	assert_float(_load(&"elec/command_tx").current).is_greater(0.5)
	assert_float(_load(&"elec/interphone").current).is_less(0.5)
	assert_float(_load(&"elec/radio_compass").current).is_less(0.5)
	assert_float(_aircraft.intercom_level()).is_equal(0.0)
	# Nadajniki dowódcze tylko z włączonym RADIO w kokpicie.
	_aircraft.fm.systems.controls.set_value(&"radio/command", 0.0)
	_run(0.5)
	assert_float(_load(&"elec/command_tx").current).is_less(0.5)


func test_intercom_volume_knob() -> void:
	var r: RadioSet = _aircraft.radio_room.radio
	_run(0.5)
	var full: float = _aircraft.intercom_level()
	assert_float(full).is_greater(0.5)
	r.set_value(&"interphone_volume", 0.2)
	assert_float(_aircraft.intercom_level()).is_less(0.5 * full)


func test_radio_compass_needle_needs_power() -> void:
	var r: RadioSet = _aircraft.radio_room.radio
	var fm: FlightModel = _aircraft.fm
	var inst: FlightInstruments = FlightInstruments.new()
	fm.reset_level(3000.0, 75.0)
	r.set_value(&"sw_compass", 0.0)
	for k: int in 120:
		_aircraft._couple_stations()
		fm.step(DT)
		inst.step(DT, fm)
	var frozen: float = float(inst.values[&"adf_rel_deg"])
	# Radiolatarnia w innym miejscu: z prądem namiar względny by się zmienił.
	inst.beacon_x += 20000.0
	for k: int in 120:
		_aircraft._couple_stations()
		fm.step(DT)
		inst.step(DT, fm)
	assert_float(float(inst.values[&"adf_rel_deg"])).is_equal_approx(frozen, 0.01)
	r.set_value(&"sw_compass", 1.0)
	for k: int in 120:
		_aircraft._couple_stations()
		fm.step(DT)
		inst.step(DT, fm)
	assert_float(absf(float(inst.values[&"adf_rel_deg"]) - frozen)).is_greater(1.0)


## Tablica ELECTRICAL EQUIPMENT nawigatora (nadruk na płycie nosa R35):
## przełączniki w miejscach gniazd, POWER i PANEL sterują podświetleniem.
func test_navigator_electrical_panel_switches_lights() -> void:
	var sp: StationPanels = _aircraft.station_panels
	var box: Node3D = sp.get_node_or_null("Panel_nav_electrical") as Node3D
	assert_object(box).override_failure_message("brak przełączników tablicy nawigatora").is_not_null()
	var keys: Array = []
	for c: Dictionary in sp.controls:
		if c.act == StationPanels.Act.SWITCH:
			keys.append(String(c.key))
	assert_int(keys.size()).is_equal(StationPanels.NAV_SWITCHES.size())
	# Przełączniki na płycie z nadrukiem: przy lewej burcie nosa, lico do środka.
	assert_float(box.position.x).is_less(-0.4)
	assert_float(box.position.y).is_between(-1.0, 1.0)
	assert_float(box.position.z).is_between(-6.5, -4.0)
	assert_float(box.basis.z.x).is_greater(0.3)
	var sc: SystemControls = _aircraft.fm.systems.controls
	_run(0.5)
	_aircraft._update_electric_lights()
	var lamp: Light3D = _aircraft._interior_visual.find_child("NavPanelLight", true, false) as Light3D
	assert_object(lamp).is_not_null()
	assert_float(lamp.light_energy).is_greater(0.1)
	sc.set_value(&"nav/dim", 1.0)
	_aircraft._update_electric_lights()
	var dimmed: float = lamp.light_energy
	assert_float(dimmed).is_greater(0.0)
	sc.set_value(&"nav/power", 0.0)
	_aircraft._update_electric_lights()
	assert_float(lamp.light_energy).is_equal(0.0)
	assert_bool(lamp.visible).is_false()
