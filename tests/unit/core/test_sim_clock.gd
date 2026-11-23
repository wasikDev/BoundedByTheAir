extends GdUnitTestSuite


func test_default_rate_is_120_hz() -> void:
	var c: SimClock = SimClock.new()
	assert_int(c.rate_hz).is_equal(120)
	assert_float(c.dt).is_equal_approx(1.0 / 120.0, 1e-15)


func test_time_from_ticks_has_no_drift() -> void:
	var c: SimClock = SimClock.new()
	c.advance(120 * 3600 * 10)  # 10 godzin misji
	assert_float(c.time()).is_equal_approx(36000.0, 1e-9)


func test_is_due_dividers() -> void:
	var c: SimClock = SimClock.new()
	var hits_10hz: int = 0
	var hits_120hz: int = 0
	for i: int in 120:
		if c.is_due(10):
			hits_10hz += 1
		if c.is_due(120):
			hits_120hz += 1
		c.advance()
	assert_int(hits_10hz).is_equal(10)
	assert_int(hits_120hz).is_equal(120)
	assert_int(c.divider_for(30)).is_equal(4)
