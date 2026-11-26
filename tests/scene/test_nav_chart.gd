## Mapa nawigatora na stole: jest w samolocie z misją, celownik trafia w
## arkusz, przeciąganie przesuwa punkt zwrotny, PPM dodaje i usuwa punkt.
extends GdUnitTestSuite


func _aircraft() -> AircraftNode:
	var origin: WorldOrigin = auto_free(WorldOrigin.new())
	add_child(origin)
	var ac: AircraftNode = AircraftNode.new()
	ac.aircraft_data = load("res://data/aircraft/testbox/aircraft.tres") as AircraftData
	ac.mission = load("res://data/missions/m01_kessen.tres") as MissionData
	ac.sim_frozen = true
	origin.add_child(ac)
	return ac


func _index(p: FlightPlan, id: StringName) -> int:
	for i: int in p.waypoints.size():
		if p.waypoints[i].id == id:
			return i
	return -1


## Celownik z oka nad stołem na punkt arkusza [px].
func _aim(ch: NavChart, px: Vector2) -> void:
	var target: Vector3 = NavChart.sheet_point(px)
	var eye: Vector3 = target + Vector3(0.1, 0.5, -0.3)
	ch.set_hover(ch.pick(eye, (target - eye).normalized()))


func test_chart_on_table_with_plan_fuel_from_tanks() -> void:
	var ac: AircraftNode = _aircraft()
	assert_object(ac.nav_chart).is_not_null()
	assert_object(ac.flight_plan).is_not_null()
	assert_float(ac.flight_plan.fuel_on_board_gal).is_between(1000.0, 3000.0)


func test_pick_round_trip_and_reach() -> void:
	var ac: AircraftNode = _aircraft()
	var ch: NavChart = ac.nav_chart
	var px: Vector2 = Vector2(700, 400)
	var t: Vector3 = NavChart.sheet_point(px)
	var eye: Vector3 = t + Vector3(0.0, 0.6, 0.2)
	assert_vector(ch.pick(eye, (t - eye).normalized())).is_equal_approx(px, Vector2(0.5, 0.5))
	var far: Vector3 = t + Vector3(0.0, 3.0, 0.0)
	assert_vector(ch.pick(far, Vector3.DOWN)).is_equal(Vector2(-1, -1))


func test_drag_moves_turn_point_and_fixed_points_stay() -> void:
	var ac: AircraftNode = _aircraft()
	var ch: NavChart = ac.nav_chart
	var plan: FlightPlan = ac.flight_plan
	var i: int = _index(plan, &"turn_n")
	_aim(ch, ch.map_to_px(plan.waypoints[i].position))
	assert_int(ch.hit).is_equal(NavChart.Hit.WAYPOINT)
	assert_int(ch.hit_index).is_equal(i)
	assert_bool(ch.press_primary()).is_true()
	var dest: Vector2 = Vector2(260.0, 70.0)
	_aim(ch, ch.map_to_px(dest))
	assert_bool(ch.release_primary()).is_true()
	assert_vector(plan.waypoints[i].position).is_equal_approx(dest, Vector2(0.5, 0.5))
	var t: int = _index(plan, &"target")
	var tpos: Vector2 = plan.waypoints[t].position
	_aim(ch, ch.map_to_px(tpos))
	ch.press_primary()
	_aim(ch, ch.map_to_px(tpos + Vector2(30, 30)))
	ch.release_primary()
	assert_vector(plan.waypoints[t].position).is_equal(tpos)


func test_right_click_inserts_and_removes_turn_point() -> void:
	var ac: AircraftNode = _aircraft()
	var ch: NavChart = ac.nav_chart
	var plan: FlightPlan = ac.flight_plan
	var n: int = plan.waypoints.size()
	var a: Vector2 = ch.map_to_px(plan.waypoints[_index(plan, &"turn_s")].position)
	var b: Vector2 = ch.map_to_px(plan.waypoints[_index(plan, &"coast_back")].position)
	_aim(ch, a.lerp(b, 0.5))
	assert_int(ch.hit).is_equal(NavChart.Hit.LEG)
	ch.press_secondary()
	assert_int(plan.waypoints.size()).is_equal(n + 1)
	assert_int(ch.hit).is_equal(NavChart.Hit.WAYPOINT)
	ch.wheel(-3)
	assert_float(plan.waypoints[ch.hit_index].altitude_ft).is_equal(21000.0)
	ch.press_secondary()
	assert_int(plan.waypoints.size()).is_equal(n)


func test_right_click_on_empty_map_is_a_fix() -> void:
	var ac: AircraftNode = _aircraft()
	var ch: NavChart = ac.nav_chart
	assert_object(ch.dr).is_same(ac.dead_reckoning)
	var spot: Vector2 = Vector2(60.0, -110.0)
	_aim(ch, ch.map_to_px(spot))
	assert_int(ch.hit).is_equal(NavChart.Hit.MAP)
	ch.press_secondary()
	assert_vector(ac.dead_reckoning.position).is_equal_approx(spot, Vector2(0.5, 0.5))


func test_dead_reckoning_drifts_off_truth_with_forecast_wind() -> void:
	var ac: AircraftNode = _aircraft()
	ac.sim_frozen = false
	var dr: DeadReckoning = ac.dead_reckoning
	assert_float(dr.position.distance_to(ac.true_map_position())).is_less(0.01)
	# 10 minut lotu (przyrządy i zliczanie krokami jak w grze).
	for k: int in 120 * 600:
		ac.autopilot.update(ac.fm, 1.0 / 120.0)
		ac.fm.step(1.0 / 120.0)
		if k % 30 == 0:
			ac._process(0.25)
	var err: float = dr.position.distance_to(ac.true_map_position())
	# Prognoza na ~5000 ft różni się od wiatru prawdziwego o kilkanaście mph.
	assert_float(err).is_between(0.3, 6.0)


## N4: przycisk w ramce prowadzenia podaje pilotowi kurs; autopilot go
## przejmuje (kurs z poprawką na wiatr do aktywnego punktu, wysokość punktu).
func test_order_button_gives_heading_to_autopilot() -> void:
	var ac: AircraftNode = _aircraft()
	var ch: NavChart = ac.nav_chart
	var plan: FlightPlan = ac.flight_plan
	ac.autopilot_engaged = true
	ac.dead_reckoning.fix(Vector2(120.0, 40.0))
	plan.active_leg = _index(plan, &"coast_out")
	plan.update_progress(ac.dead_reckoning.position)
	_aim(ch, NavChart.ORDER_BTN.get_center())
	assert_int(ch.hit).is_equal(NavChart.Hit.ORDER)
	assert_bool(ch.press_primary()).is_true()
	var o: Dictionary = ac.nav_order
	assert_bool(o.is_empty()).is_false()
	var g: Dictionary = plan.guidance(ac.dead_reckoning.position, o["alt_ft"], plan.mission.cruise_ias_mph)
	assert_float(ac.autopilot.target_heading_deg).is_equal_approx(g["heading"], 0.01)
	assert_float(ac.autopilot.target_altitude).is_equal_approx(25000.0 * 0.3048, 1.0)
	assert_str(String(o["to_title"])).is_not_empty()


func test_auto_button_toggles_continuous_guidance() -> void:
	var ac: AircraftNode = _aircraft()
	var ch: NavChart = ac.nav_chart
	_aim(ch, NavChart.AUTO_BTN.get_center())
	assert_int(ch.hit).is_equal(NavChart.Hit.AUTO)
	ch.press_primary()
	assert_bool(ac.nav_auto).is_true()
	assert_bool(ac.nav_order.is_empty()).is_false()
	ch.press_primary()
	assert_bool(ac.nav_auto).is_false()


## N5: pierwsza bomba zapisuje wynik misji z prawdziwej pozycji.
func test_bomb_release_records_mission_result() -> void:
	var ac: AircraftNode = _aircraft()
	assert_object(ac.mission_result).is_not_null()
	ac._on_bomb_released(0, true)
	assert_bool(ac.mission_result.bombed).is_true()
	assert_vector(ac.mission_result.release_true).is_equal_approx(ac.true_map_position(), Vector2(0.01, 0.01))
	ac.nav_chart.redraw()


## N5: paliwo zamawia się kółkiem na nagłówku dziennika, tylko na ziemi.
func test_fuel_order_only_when_stopped() -> void:
	var ac: AircraftNode = _aircraft()
	var ch: NavChart = ac.nav_chart
	_aim(ch, Vector2(600.0, NavChart.MAP_H + 30.0))
	assert_int(ch.hit).is_equal(NavChart.Hit.FUEL)
	var before: float = ac.fuel_gal()
	ac.fm.state.velocity = Vector3(0.0, 0.0, -100.0)
	ch.wheel(-2)
	assert_float(ac.fuel_gal()).is_equal_approx(before, 0.5)
	ac.fm.state.velocity = Vector3.ZERO
	ch.wheel(-2)
	assert_float(ac.fuel_gal()).is_equal_approx(before - 2.0 * NavChart.FUEL_STEP_GAL, 1.0)
	assert_float(ac.flight_plan.fuel_on_board_gal).is_equal_approx(ac.fuel_gal(), 0.5)
