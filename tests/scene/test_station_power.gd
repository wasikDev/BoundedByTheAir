## Stanowiska poza kokpitem korzystają z instalacji 24 V: silnik drzwi komory
## bombowej, napęd wieżyczek i radiostacja WE stają bez prądu; światła
## kokpitu (tablica, reflektory) świecą tylko z włączonym obwodem.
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
		if _aircraft.bomb_bay != null:
			_aircraft.bomb_bay.step(DT)
		_aircraft.fm.step(DT)


## Odcina wszystkie źródła: prądnice i akumulatory.
func _dead_bus() -> void:
	var sc: SystemControls = _aircraft.fm.systems.controls
	for n: int in range(1, 5):
		sc.set_value(StringName("elec/gen_%d" % n), 0.0)
	sc.set_value(&"elec/battery_L", 0.0)
	sc.set_value(&"elec/battery_R", 0.0)


func test_bomb_doors_need_power() -> void:
	var st: BombBayState = _aircraft.bomb_bay.state
	st.command_doors(true)
	_run(3.0)
	assert_float(st.doors).is_greater(0.2)
	var amps: float = (_aircraft.fm.systems.element(&"elec/bomb_door_motor") as DcLoad).current
	assert_float(amps).is_greater(5.0)
	_dead_bus()
	_run(2.0)
	var frozen: float = st.doors
	_run(3.0)
	assert_float(st.doors).is_equal_approx(frozen, 0.01)


func test_turret_drive_runs_only_manned_and_powered() -> void:
	var top: PoweredTurret = null
	for g: CrewWeapon in _aircraft.guns:
		if g.station == &"top_turret":
			top = g as PoweredTurret
	assert_object(top).is_not_null()
	_run(1.0)
	assert_float(top.drive).is_less(0.05)  # nikt w wieżyczce: napęd wyłączony
	var crew: CrewMember = CrewMember.new()
	crew.aircraft = _aircraft
	_aircraft.hull.add_child(crew)
	var interior: InteriorData = _aircraft.aircraft_data.interior
	crew.position = interior.access_point(interior.station_index(&"top_turret"))
	assert_bool(crew.try_sit()).is_true()
	_run(3.0)
	# Na ziemi przy jałowych obrotach szyna ma ok. 23.5 V (akumulatory):
	# silnik napędu kręci się wolniej niż przy 28 V z prądnic.
	assert_float(top.drive).is_between(0.6, 1.0)
	_dead_bus()
	_run(3.0)
	assert_float(top.drive).is_less(0.1)
	var yaw0: float = top.yaw
	top.aim_direction(Vector3(1.0, 0.0, 0.0))
	top.update(1.0)
	assert_float(top.yaw).is_equal_approx(yaw0, 0.1)
	crew.free()


func test_radio_goes_silent_without_bus_power() -> void:
	var r: RadioSet = _aircraft.radio_room.radio
	r.set_value(&"sw_dynamotor", 1.0)
	r.set_value(&"sw_receiver", 1.0)
	_run(0.5)
	assert_bool(r.receiver_on()).is_true()
	var rx: DcLoad = _aircraft.fm.systems.element(&"elec/liaison_rx") as DcLoad
	assert_bool(rx.connected).is_true()
	_dead_bus()
	_run(2.0)
	assert_bool(r.powered()).is_false()


func test_cockpit_light_switches_drive_lights() -> void:
	var sc: SystemControls = _aircraft.fm.systems.controls
	sc.set_value(&"elec/landing_lights", 1.0)
	_run(0.5)
	_aircraft._update_electric_lights()
	var lamps: Array[Node] = _aircraft.find_children("LandingLight*", "SpotLight3D", true, false)
	assert_int(lamps.size()).is_equal(2)
	assert_bool((lamps[0] as SpotLight3D).visible).is_true()
	var panel: OmniLight3D = _aircraft.find_child("PanelLight", true, false) as OmniLight3D
	assert_float(panel.light_energy).is_greater(0.1)
	sc.set_value(&"elec/landing_lights", 0.0)
	sc.set_value(&"elec/panel_lights", 0.0)
	_run(0.5)
	_aircraft._update_electric_lights()
	assert_bool((lamps[0] as SpotLight3D).visible).is_false()
	assert_float(panel.light_energy).is_equal(0.0)
