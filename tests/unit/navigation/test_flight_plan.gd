## Plan lotu nawigatora na misji 1: odcinki, paliwo, edycja trasy.
extends GdUnitTestSuite

const MISSION: String = "res://data/missions/m01_kessen.tres"


func _plan() -> FlightPlan:
	var p: FlightPlan = FlightPlan.new(load(MISSION) as MissionData)
	p.set_fuel_on_board(1700.0)
	return p


func _index(p: FlightPlan, id: StringName) -> int:
	for i: int in p.waypoints.size():
		if p.waypoints[i].id == id:
			return i
	return -1


func test_mission_route_from_base_to_target_and_home() -> void:
	var p: FlightPlan = _plan()
	assert_int(p.waypoints[0].kind).is_equal(WaypointData.Kind.BASE)
	assert_int(p.waypoints[-1].kind).is_equal(WaypointData.Kind.HOME)
	assert_int(_index(p, &"target")).is_greater(_index(p, &"ip"))
	assert_int(p.legs.size()).is_equal(p.waypoints.size() - 1)


func test_default_plan_lands_with_fuel_above_reserve() -> void:
	var p: FlightPlan = _plan()
	assert_int(p.verdict).is_not_equal(FlightPlan.Verdict.SHORT)
	assert_float(p.landing_fuel_gal).is_greater(p.mission.reserve_gal)
	# Rachunek domyka się: zużycie odcinków + rozruch = paliwo na pokładzie - zostaje.
	var sum: float = p.mission.chart().start_taxi_gal
	for l: FlightPlan.Leg in p.legs:
		sum += l.fuel_gal
	assert_float(sum).is_equal_approx(p.total_fuel_gal, 0.01)
	assert_float(p.legs[-1].fuel_left_gal).is_equal_approx(p.landing_fuel_gal, 0.01)


func test_westerly_wind_makes_home_legs_slower() -> void:
	var p: FlightPlan = _plan()
	var out: FlightPlan.Leg = p.legs[_index(p, &"turn_n") - 1]
	var back: FlightPlan.Leg = p.legs[_index(p, &"coast_back") - 1]
	assert_float(out.gs_mph).is_greater(out.tas_mph)
	assert_float(back.gs_mph).is_less(back.tas_mph)


func test_fixed_points_cannot_move_route_points_can() -> void:
	var p: FlightPlan = _plan()
	var t: int = _index(p, &"target")
	var before: Vector2 = p.waypoints[t].position
	assert_bool(p.move(t, before + Vector2(20, 0))).is_false()
	assert_vector(p.waypoints[t].position).is_equal(before)
	var r: int = _index(p, &"turn_n")
	assert_bool(p.move(r, Vector2(250, 60))).is_true()
	assert_vector(p.waypoints[r].position).is_equal(Vector2(250, 60))


func test_shortcut_through_flak_saves_fuel_but_crosses_flak() -> void:
	var p: FlightPlan = _plan()
	var fuel0: float = p.landing_fuel_gal
	var flak0: float = p.flak_mi
	p.move(_index(p, &"turn_n"), Vector2(268.0, 40.0))
	assert_float(p.landing_fuel_gal).is_greater(fuel0)
	assert_float(p.flak_mi).is_greater(flak0 + 10.0)


func test_long_detours_run_out_of_fuel() -> void:
	var p: FlightPlan = _plan()
	p.move(_index(p, &"turn_n"), Vector2(300.0, 150.0))
	p.move(_index(p, &"turn_s"), Vector2(420.0, -150.0))
	p.move(_index(p, &"coast_back"), Vector2(200.0, -150.0))
	assert_int(p.verdict).is_equal(FlightPlan.Verdict.SHORT)


func test_insert_and_remove_turn_point() -> void:
	var p: FlightPlan = _plan()
	var n: int = p.waypoints.size()
	var leg: int = _index(p, &"turn_s")
	var i: int = p.insert(leg, Vector2(260.0, -30.0))
	assert_int(i).is_equal(leg + 1)
	assert_int(p.waypoints.size()).is_equal(n + 1)
	assert_bool(p.can_remove(i)).is_true()
	assert_str(p.label(i)).starts_with("Zwrot")
	assert_bool(p.remove(i)).is_true()
	assert_int(p.waypoints.size()).is_equal(n)
	# Odprawa: bez zwrotów na kursie bombowym, punktów stałych nie usuwa się.
	assert_int(p.insert(_index(p, &"ip"), Vector2(385.0, 50.0))).is_equal(-1)
	assert_bool(p.remove(_index(p, &"rally"))).is_false()


func test_altitude_steps_are_clamped() -> void:
	var p: FlightPlan = _plan()
	var r: int = _index(p, &"turn_s")
	p.change_altitude(r, 50)
	assert_float(p.waypoints[r].altitude_ft).is_equal(FlightPlan.MAX_ALT_FT)
	p.change_altitude(r, -100)
	assert_float(p.waypoints[r].altitude_ft).is_equal(FlightPlan.MIN_ALT_FT)


func test_climb_to_assembly_continues_in_the_orbit() -> void:
	var p: FlightPlan = _plan()
	var l: FlightPlan.Leg = p.legs[0]
	assert_float(l.climb_min).is_greater(l.distance_mi / l.gs_mph * 60.0)
	assert_float(l.hold_min).is_greater_equal(p.waypoints[1].hold_min)


func test_mission_wind_interpolates_between_layers() -> void:
	var m: MissionData = load(MISSION) as MissionData
	var w: Vector2 = m.wind_at(22500.0)
	assert_float(w.y).is_between(m.wind_mph[2], m.wind_mph[3])
	assert_float(m.wind_at(40000.0).y).is_equal(m.wind_mph[-1])


func test_measured_wind_replaces_forecast_near_its_altitude() -> void:
	var p: FlightPlan = _plan()
	var i: int = _index(p, &"turn_n")
	var leg: FlightPlan.Leg = p.legs[i - 1]
	var gs0: float = leg.gs_mph
	p.add_measured_wind(24500.0, 305.0, 100.0)
	leg = p.legs[i - 1]
	assert_float(leg.wind_from).is_equal(305.0)
	assert_float(absf(leg.gs_mph - gs0)).is_greater(1.0)
	assert_bool(p.is_measured(25000.0)).is_true()
	assert_bool(p.is_measured(12000.0)).is_false()
	# Nowy pomiar z bliskiej wysokości zastępuje stary.
	p.add_measured_wind(25000.0, 300.0, 95.0)
	assert_int(p.measured_winds.size()).is_equal(1)


func test_true_wind_differs_from_forecast_and_falls_back() -> void:
	var m: MissionData = load(MISSION) as MissionData
	assert_float(m.true_wind_at(25000.0).y).is_greater(m.wind_at(25000.0).y)
	var m2: MissionData = m.duplicate() as MissionData
	m2.true_wind_mph = PackedFloat32Array()
	assert_vector(m2.true_wind_at(25000.0)).is_equal(m2.wind_at(25000.0))


## N5: krążenie nad zbiórką przesuwa czas nad celem i kosztuje paliwo.
func test_assembly_hold_sets_time_over_target() -> void:
	var p: FlightPlan = _plan()
	var a: int = _index(p, &"assembly")
	var eta0: float = p.target_eta_min()
	var fuel0: float = p.landing_fuel_gal
	assert_float(p.tot_delta_min()).is_less(-p.mission.target_window_min)
	assert_bool(p.change_hold(a, 2)).is_true()
	assert_float(p.target_eta_min()).is_equal_approx(eta0 + 2.0 * FlightPlan.HOLD_STEP_MIN, 0.01)
	assert_float(p.landing_fuel_gal).is_less(fuel0)
	assert_float(absf(p.tot_delta_min())).is_less_equal(p.mission.target_window_min)
	assert_bool(p.change_hold(_index(p, &"turn_n"), 1)).is_false()
