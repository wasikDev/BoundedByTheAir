## Wynik misji: punkt trafienia z odrzutu bomby, ocena i powrót nad bazę.
extends GdUnitTestSuite


func _plan() -> FlightPlan:
	var p: FlightPlan = FlightPlan.new(load("res://data/missions/m01_kessen.tres") as MissionData)
	p.set_fuel_on_board(1700.0)
	return p


func test_bomb_throw_about_three_miles_from_25000_ft() -> void:
	# 25 000 ft, 270 mph względem ziemi: ok. 3 mil do przodu.
	var t: Vector2 = MissionResult.bomb_throw_mi(25000.0, Vector2(270.0, 0.0))
	assert_float(t.x).is_between(2.5, 3.5)
	assert_float(t.y).is_equal_approx(0.0, 0.001)


func test_release_on_time_at_right_point_is_a_hit() -> void:
	var p: FlightPlan = _plan()
	var r: MissionResult = MissionResult.new(p)
	var target: Vector2 = p.waypoints[p.target_index()].position
	var gs: Vector2 = Vector2(200.0, -100.0)
	var rel: Vector2 = target - MissionResult.bomb_throw_mi(25000.0, gs)
	r.record_release(rel, rel + Vector2(2.0, 0.0), gs, 25000.0, p.mission.target_time_min * 60.0 + 60.0)
	assert_bool(r.bombed).is_true()
	assert_float(r.miss_mi).is_less(0.01)
	assert_str(r.verdict()).is_equal("BOMBY W CELU")
	assert_float(r.tot_delta_min).is_equal_approx(1.0, 0.01)
	assert_str(r.lines()[1]).contains("w oknie")
	# Drugi zrzut nic nie zmienia (liczy się pierwsza bomba).
	r.record_release(rel + Vector2(10.0, 0.0), rel, gs, 25000.0, 0.0)
	assert_float(r.miss_mi).is_less(0.01)


func test_release_over_target_misses_and_return_home_closes() -> void:
	var p: FlightPlan = _plan()
	var r: MissionResult = MissionResult.new(p)
	var target: Vector2 = p.waypoints[p.target_index()].position
	# Zrzut nad samym celem: bomby lecą dalej o odrzut.
	r.record_release(target, target, Vector2(270.0, 0.0), 25000.0, 9000.0)
	assert_str(r.verdict()).is_equal("BOMBY CHYBIONE")
	assert_bool(r.track(1.0, target, 9001.0, 900.0)).is_false()
	assert_bool(r.track(1.0, p.waypoints[-1].position + Vector2(1.0, 0.0), 18000.0, 300.0)).is_true()
	assert_bool(r.returned).is_true()
	assert_float(r.fuel_left_gal).is_equal(300.0)
	assert_int(r.lines().size()).is_equal(4)
