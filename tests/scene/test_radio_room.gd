## Pomieszczenie radiooperatora z modelu użytkownika: model w kadłubie,
## gałki i przełączniki modelu poruszają się z RadioSet, celownik z oczu
## operatora trafia w odbiornik, lampka nadajnika świeci po włączeniu.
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


func test_radio_set_stands_in_fuselage_radio_room() -> void:
	var rr: RadioRoom = _aircraft.radio_room
	assert_object(rr).is_not_null()
	assert_bool(rr.in_fuselage).is_true()
	# Zespoły radiostacji w pomieszczeniu radia kadłuba R75: między grodzią
	# komory bombowej (z = 1.84) a ścianką części burtowej (z = 3.53), w burtach.
	var interior: InteriorData = _aircraft.aircraft_data.interior
	for i: int in rr.radio.controls.size():
		var p: Vector3 = rr.control_position(i)
		var id: StringName = rr.radio.controls[i].id
		assert_float(p.z).override_failure_message("%s z=%.2f" % [id, p.z]).is_between(1.84, 3.53)
		assert_float(absf(p.x)).override_failure_message("%s x=%.2f" % [id, p.x]).is_less(interior.shell_section(p.z).y)
		assert_float(p.y).override_failure_message("%s y=%.2f" % [id, p.y]).is_between(-0.62, 1.1)


func test_every_control_has_model_part() -> void:
	var rr: RadioRoom = _aircraft.radio_room
	for i: int in rr.radio.controls.size():
		assert_bool((rr._parts[i] as Array).is_empty()).override_failure_message(
				"brak części modelu dla %s" % rr.radio.controls[i].id).is_false()


func test_knob_turns_and_switch_flips() -> void:
	var rr: RadioRoom = _aircraft.radio_room
	var tune: int = rr.radio.index_of(&"rx_tune")
	var knob: Node3D = rr._parts[tune][0]
	rr.radio.set_value(&"rx_tune", 0.0)
	rr.update_view(0.016)
	var a0: float = knob.rotation.z
	rr.drag(tune, 1.0)
	rr.update_view(0.016)
	# Pełny zakres 280°, w prawo (zgodnie z zegarem = ujemny obrót wokół +Z).
	assert_float(a0 - knob.rotation.z).is_equal_approx(deg_to_rad(280.0), 0.01)
	var sw: int = rr.radio.index_of(&"sw_dynamotor")
	var lever: Node3D = rr._parts[sw][0]
	var r0: float = lever.rotation.x
	rr.press(sw, true)
	rr.update_view(0.016)
	assert_bool(rr.radio.powered()).is_true()
	assert_float(lever.rotation.x).is_not_equal(r0)


func test_operator_eye_ray_picks_receiver_tuning() -> void:
	var rr: RadioRoom = _aircraft.radio_room
	var interior: InteriorData = _aircraft.aircraft_data.interior
	var st: int = interior.station_index(&"radio")
	var eye: Vector3 = interior.station_positions[st] + Vector3(0.0, CrewMember.EYE_HEIGHT, 0.0)
	var idx: int = rr.radio.index_of(&"rx_tune")
	var target: Vector3 = rr.control_position(idx)
	# Odbiornik na stojaku po drugiej stronie przejścia (R75: operator przy
	# stoliku z kluczem po lewej burcie), w zasięgu wyciągniętej ręki.
	assert_float(eye.distance_to(target)).is_less(1.2)
	assert_int(rr.pick(eye, (target - eye).normalized())).is_equal(idx)


func test_transmitter_lamp_and_meter() -> void:
	var rr: RadioRoom = _aircraft.radio_room
	for id: StringName in [&"sw_dynamotor", &"sw_liaison", &"key"]:
		rr.radio.set_value(id, 1.0)
	rr.radio.set_value(&"tx_power", 1.0)
	rr.update_view(1.0)
	assert_float(rr._tx_lamp.emission_energy_multiplier).is_greater(0.5)
	assert_float(rr._tx_needle.rotation.z).is_less(deg_to_rad(60.0))
	rr.radio.set_value(&"sw_dynamotor", 0.0)
	rr.update_view(1.0)
	assert_float(rr._tx_lamp.emission_energy_multiplier).is_equal(0.0)
