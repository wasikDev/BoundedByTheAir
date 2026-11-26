## Rachunki nawigatora: trójkąt wiatru, TAS, kursy, odcinek w strefie.
extends GdUnitTestSuite


func test_course_on_map_north_east_south_west() -> void:
	var o: Vector2 = Vector2.ZERO
	assert_float(NavMath.course_deg(o, Vector2(0, 10))).is_equal_approx(0.0, 1e-4)
	assert_float(NavMath.course_deg(o, Vector2(10, 0))).is_equal_approx(90.0, 1e-4)
	assert_float(NavMath.course_deg(o, Vector2(0, -10))).is_equal_approx(180.0, 1e-4)
	assert_float(NavMath.course_deg(o, Vector2(-10, 0))).is_equal_approx(270.0, 1e-4)


func test_world_map_round_trip_and_north_is_minus_z() -> void:
	var p: Vector2 = NavMath.world_to_map(1609.344, -3218.688)
	assert_vector(p).is_equal_approx(Vector2(1.0, 2.0), Vector2(1e-4, 1e-4))
	assert_vector(NavMath.map_to_world(p)).is_equal_approx(Vector2(1609.344, -3218.688), Vector2(0.01, 0.01))


func test_headwind_and_tailwind_change_ground_speed_only() -> void:
	var head: Dictionary = NavMath.wind_triangle(90.0, 200.0, 90.0, 50.0)
	assert_float(head["wca"]).is_equal_approx(0.0, 1e-4)
	assert_float(head["gs"]).is_equal_approx(150.0, 1e-3)
	var tail: Dictionary = NavMath.wind_triangle(90.0, 200.0, 270.0, 50.0)
	assert_float(tail["gs"]).is_equal_approx(250.0, 1e-3)


func test_crosswind_from_right_turns_heading_into_wind() -> void:
	# Kurs na północ, wiatr ze wschodu: kurs do utrzymania w prawo (na wiatr).
	var t: Dictionary = NavMath.wind_triangle(0.0, 200.0, 90.0, 50.0)
	assert_float(t["wca"]).is_equal_approx(rad_to_deg(asin(0.25)), 1e-3)
	assert_float(t["heading"]).is_equal_approx(rad_to_deg(asin(0.25)), 1e-3)
	assert_float(t["gs"]).is_equal_approx(200.0 * cos(asin(0.25)), 1e-3)
	# Sprawdzenie wektorowe: TAS po kursie + wiatr = GS po kursie drogi.
	var air: Vector2 = NavMath.dir(t["heading"]) * 200.0
	var wind: Vector2 = NavMath.dir(90.0 + 180.0) * 50.0
	var ground: Vector2 = air + wind
	assert_float(ground.x).is_equal_approx(0.0, 1e-3)
	assert_float(ground.y).is_equal_approx(t["gs"], 1e-3)


func test_tas_grows_with_altitude() -> void:
	assert_float(NavMath.tas_mph(155.0, 0.0)).is_equal_approx(155.0, 0.01)
	# ISA 25 000 ft: sigma ok. 0,448 -> TAS ok. 1,49 x IAS.
	assert_float(NavMath.tas_mph(155.0, 25000.0)).is_between(228.0, 235.0)


func test_wind_vector_blows_away_from_its_direction() -> void:
	# Wiatr zachodni (z 270°) wieje na wschód: +X świata.
	var v: Vector3 = NavMath.wind_vector_world(270.0, 10.0)
	assert_float(v.x).is_equal_approx(10.0 * Units.MPH_TO_MS, 1e-4)
	assert_float(v.z).is_equal_approx(0.0, 1e-4)


func test_segment_in_circle() -> void:
	assert_float(NavMath.segment_in_circle(Vector2(-10, 0), Vector2(10, 0), Vector2.ZERO, 5.0)).is_equal_approx(10.0, 1e-4)
	assert_float(NavMath.segment_in_circle(Vector2(-10, 6), Vector2(10, 6), Vector2.ZERO, 5.0)).is_equal(0.0)
	assert_float(NavMath.segment_in_circle(Vector2(0, 0), Vector2(10, 0), Vector2.ZERO, 5.0)).is_equal_approx(5.0, 1e-4)


func test_wind_from_drift_inverts_wind_triangle() -> void:
	var tri: Dictionary = NavMath.wind_triangle(70.0, 230.0, 305.0, 100.0)
	# Znos = droga - kurs samolotu.
	var drift: float = wrapf(70.0 - tri["heading"], -180.0, 180.0)
	var w: Vector2 = NavMath.wind_from_drift(tri["heading"], 230.0, drift, tri["gs"])
	assert_float(w.x).is_equal_approx(305.0, 0.01)
	assert_float(w.y).is_equal_approx(100.0, 0.01)
