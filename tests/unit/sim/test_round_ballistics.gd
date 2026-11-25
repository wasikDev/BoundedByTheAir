## Balistyka pocisków karabinowych: prędkości i zasięg smugacza w granicach
## danych z epoki, mniejszy opór wysoko, pocisk dziedziczy prędkość samolotu.
extends GdUnitTestSuite


func _time_to_range(t: RoundBallistics.RoundType, rho: float, range_m: float) -> Array:
	var p: Vector3 = Vector3.ZERO
	var v: Vector3 = Vector3(0, 0, -t.muzzle_velocity_ms)
	var time: float = 0.0
	var dt: float = 1.0 / 240.0
	while -p.z < range_m and time < 10.0:
		v = RoundBallistics.step_velocity(v, Vector3.ZERO, rho, t.drag_k, dt)
		p += v * dt
		time += dt
	return [time, v.length(), p]


func test_cal50_retains_velocity_like_published_tables() -> void:
	# .50 M2 ball (G1 BC ~0.62): 2 900 ft/s u wylotu, ok. 1 950–2 200 ft/s na 1 000 yd (914 m).
	var r: Array = _time_to_range(RoundBallistics.cal50(), RoundBallistics.RHO0, 914.0)
	assert_float(float(r[1])).is_between(580.0, 680.0)
	assert_float(float(r[0])).is_between(1.1, 1.4)


func test_less_drag_at_altitude() -> void:
	var sea: Array = _time_to_range(RoundBallistics.cal50(), RoundBallistics.RHO0, 900.0)
	var high: Array = _time_to_range(RoundBallistics.cal50(), ISA.density(7600.0), 900.0)
	assert_float(float(high[1])).is_greater(float(sea[1]) + 60.0)


func test_tracer_burns_out_at_historical_distance() -> void:
	var t: RoundBallistics.RoundType = RoundBallistics.cal50()
	var out: Array = RoundBallistics.fly(t, Vector3(0, 0, -t.muzzle_velocity_ms), RoundBallistics.RHO0, t.tracer_burn_s)
	# Smugacz M1: ok. 1 600–1 850 m.
	assert_float(-(out[0] as Vector3).z).is_between(1500.0, 1900.0)
	var t30: RoundBallistics.RoundType = RoundBallistics.cal30()
	var o30: Array = RoundBallistics.fly(t30, Vector3(0, 0, -t30.muzzle_velocity_ms), RoundBallistics.RHO0, t30.tracer_burn_s)
	assert_float(-(o30[0] as Vector3).z).is_between(700.0, 1100.0)


func test_round_inherits_carrier_velocity_and_drops() -> void:
	var t: RoundBallistics.RoundType = RoundBallistics.cal50()
	var carrier: Vector3 = Vector3(0, 0, -75.0)
	# Strzał z burty w bok: pocisk leci też do przodu z prędkością samolotu.
	var v0: Vector3 = RoundBallistics.launch_velocity(t, Vector3.RIGHT, carrier)
	assert_float(v0.z).is_equal_approx(-75.0, 0.001)
	var out: Array = RoundBallistics.fly(t, v0, ISA.density(7600.0), 1.0)
	var p: Vector3 = out[0]
	assert_float(p.z).is_less(-40.0)
	assert_float(p.y).is_between(-5.5, -4.0)
