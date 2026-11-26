## Pozycja zliczeniowa, prowadzenie po trasie i teren mapy.
extends GdUnitTestSuite

const MISSION: String = "res://data/missions/m01_kessen.tres"


func test_no_wind_moves_along_heading() -> void:
	var dr: DeadReckoning = DeadReckoning.new()
	dr.start(Vector2.ZERO)
	for k: int in 3600:
		dr.step(1.0, 90.0, 200.0, Vector2.ZERO)
	assert_vector(dr.position).is_equal_approx(Vector2(200.0, 0.0), Vector2(0.01, 0.01))
	assert_int(dr.track.size()).is_greater(100)
	assert_float(dr.track_deg).is_equal_approx(90.0, 0.01)


func test_wind_drifts_and_fix_resets() -> void:
	var dr: DeadReckoning = DeadReckoning.new()
	dr.start(Vector2.ZERO)
	# Wiatr z zachodu 50 mph, lot na północ: po godzinie 50 mi na wschód.
	for k: int in 360:
		dr.step(10.0, 0.0, 200.0, Vector2(270.0, 50.0))
	assert_vector(dr.position).is_equal_approx(Vector2(50.0, 200.0), Vector2(0.01, 0.01))
	dr.fix(Vector2(40.0, 190.0))
	assert_vector(dr.position).is_equal(Vector2(40.0, 190.0))
	assert_float(dr.fix_time_s).is_equal_approx(3600.0, 0.01)
	assert_int(dr.fixes.size()).is_equal(2)


func test_progress_advances_legs_and_guidance_signs() -> void:
	var p: FlightPlan = FlightPlan.new(load(MISSION) as MissionData)
	assert_int(p.active_leg).is_equal(0)
	p.update_progress(p.waypoints[1].position + Vector2(1.0, 0.0))
	assert_int(p.active_leg).is_equal(1)
	var a: Vector2 = p.waypoints[1].position
	var b: Vector2 = p.waypoints[2].position
	var d: Vector2 = (b - a).normalized()
	var right: Vector2 = Vector2(d.y, -d.x)
	var mid: Vector2 = a.lerp(b, 0.5) + right * 5.0
	var g: Dictionary = p.guidance(mid, 21000.0, 155.0)
	assert_float(g["xtk_mi"]).is_equal_approx(5.0, 0.01)
	assert_float(g["dist_mi"]).is_equal_approx(mid.distance_to(b), 0.01)
	# Na lewo od trasy kurs do punktu jest bardziej w prawo niż kurs odcinka.
	var g2: Dictionary = p.guidance(a.lerp(b, 0.5) - right * 5.0, 21000.0, 155.0)
	assert_float(g2["xtk_mi"]).is_less(0.0)
	assert_float(wrapf(g2["course"] - NavMath.course_deg(a, b), -180.0, 180.0)).is_greater(0.0)


func test_terrain_sea_between_coasts() -> void:
	var m: MissionData = load(MISSION) as MissionData
	var t: MissionTerrain = MissionTerrain.of(m)
	assert_bool(t.is_sea(Vector2(0.0, 0.0))).is_false()
	assert_bool(t.is_sea(Vector2(0.5 * (m.home_coast_mi + m.enemy_coast_mi), 0.0))).is_true()
	assert_bool(t.is_sea(Vector2(400.0, 35.0))).is_false()
	assert_object(MissionTerrain.of(m)).is_same(t)
