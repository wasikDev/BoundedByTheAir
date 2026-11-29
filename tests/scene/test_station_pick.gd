## Siadanie (F) tylko celując w małe pole na siedzisku: pola różnych
## stanowisk nie nachodzą na siebie, każde jest osiągalne z miejsca, w którym
## się przy nim stoi, a celując obok (w przyciski, stery) się nie siada.
extends GdUnitTestSuite

var _origin: WorldOrigin
var _aircraft: AircraftNode
var _crew: CrewMember
var _interior: InteriorData


func before_test() -> void:
	_origin = auto_free(WorldOrigin.new())
	add_child(_origin)
	_aircraft = AircraftNode.new()
	_aircraft.aircraft_data = load("res://data/aircraft/testbox/aircraft.tres") as AircraftData
	_aircraft.build_visuals = false
	_origin.add_child(_aircraft)
	_crew = CrewMember.new()
	_crew.aircraft = _aircraft
	_crew.position = Vector3(0.0, 0.4, 7.2)
	_aircraft.hull.add_child(_crew)
	_interior = _aircraft.aircraft_data.interior


func _eye() -> Vector3:
	return _crew.position + Vector3(0.0, _crew.eye_height(), 0.0)


func test_pick_fields_do_not_overlap() -> void:
	var r: float = InteriorData.SEAT_PICK_RADIUS_M
	assert_float(r).is_less_equal(0.25)
	var n: int = _interior.station_names.size()
	for i: int in n:
		for j: int in range(i + 1, n):
			var d: float = _interior.pick_point(i).distance_to(_interior.pick_point(j))
			assert_float(d).override_failure_message("pola siadania nachodzą: %s / %s (%.2f m)" % [
					_interior.station_names[i], _interior.station_names[j], d]).is_greater(2.0 * r)


func test_aiming_at_seat_sits_there() -> void:
	for i: int in _interior.station_names.size():
		var nm: String = _interior.station_names[i]
		_crew.position = _interior.access_point(i)
		var eye: Vector3 = _eye()
		var to: Vector3 = _interior.pick_point(i) - eye
		assert_float(to.length()).override_failure_message("pole poza zasięgiem: " + nm).is_less(CrewMember.SEAT_PICK_REACH_M)
		assert_int(_crew.aimed_station(eye, to.normalized())).override_failure_message("nie celuje w: " + nm).is_equal(i)


func test_aiming_beside_seat_does_not_sit() -> void:
	# 35 cm obok środka pola (przycisk, dźwignia, sąsiednie stanowisko): nic.
	for i: int in _interior.station_names.size():
		var nm: String = _interior.station_names[i]
		_crew.position = _interior.access_point(i)
		var eye: Vector3 = _eye()
		var p: Vector3 = _interior.pick_point(i)
		# Uchwyty tuż przy twarzy (karabin .30 radia nad głową): 35 cm obok
		# to kąt prosty, tam nie ma sensu sprawdzać.
		if p.distance_to(eye) < 0.45:
			continue
		var to: Vector3 = (p - eye).normalized()
		var side: Vector3 = to.cross(Vector3.UP)
		if side.length() < 0.1:
			side = Vector3.RIGHT
		var off: Vector3 = p + side.normalized() * 0.35
		assert_bool(_crew.aimed_station(eye, (off - eye).normalized()) == i).override_failure_message("siada obok pola: " + nm).is_false()


func test_far_from_station_cannot_sit() -> void:
	var i: int = _interior.station_index(&"radio")
	_crew.position = _interior.access_point(i) + Vector3(0.0, 0.0, 1.5)
	var eye: Vector3 = _eye()
	assert_int(_crew.aimed_station(eye, (_interior.pick_point(i) - eye).normalized())).is_equal(-1)
	assert_bool(_crew.sit_at(i)).is_false()
	_crew.position = _interior.access_point(i)
	assert_bool(_crew.sit_at(i)).is_true()
	assert_int(_crew.state).is_equal(CrewMember.State.SEATED)


func test_top_turret_not_from_bomb_bay_catwalk() -> void:
	# Zgłoszenie: na pomoście komory bombowej, patrząc wzdłuż kadłuba,
	# pokazywało się „F: usiądź: wieżyczka górna”.
	var i: int = _interior.station_index(&"top_turret")
	var p: Vector3 = _interior.pick_point(i)
	for dz: float in [1.0, 1.2, 1.5, 2.0]:
		_crew.position = _interior.access_point(i) + Vector3(0.0, 0.0, dz)
		var eye: Vector3 = _eye()
		assert_int(_crew.aimed_station(eye, Vector3.FORWARD)).override_failure_message("łapie z %.1f m" % dz).is_equal(-1)
		assert_int(_crew.aimed_station(eye, (p - eye).normalized())).override_failure_message("łapie celując z %.1f m" % dz).is_equal(-1)


func test_every_seat_pickable_after_standing_up_from_it() -> void:
	# Tam, gdzie się wstaje z fotela, stoi się też, żeby na nim usiąść:
	# stamtąd każde pole musi dać się wskazać.
	for i: int in _interior.station_names.size():
		var nm: String = _interior.station_names[i]
		_crew.position = _interior.access_point(i)
		assert_bool(_crew.try_sit(0.5)).is_true()
		_crew.stand_up()
		var eye: Vector3 = _eye()
		var d: Vector3 = (_interior.pick_point(i) - eye).normalized()
		assert_int(_crew.aimed_station(eye, d)).override_failure_message("po wstaniu nie celuje w: %s (stoi %s)" % [nm, _crew.position]).is_equal(i)
