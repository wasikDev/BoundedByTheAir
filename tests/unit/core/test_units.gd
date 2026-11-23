extends GdUnitTestSuite


func test_round_trips() -> void:
	assert_float(Units.m_to_ft(Units.ft_to_m(25000.0))).is_equal_approx(25000.0, 1e-9)
	assert_float(Units.ms_to_mph(Units.mph_to_ms(287.0))).is_equal_approx(287.0, 1e-9)
	assert_float(Units.kg_to_lb(Units.lb_to_kg(65500.0))).is_equal_approx(65500.0, 1e-9)
	assert_float(Units.pa_to_inhg(Units.inhg_to_pa(46.0))).is_equal_approx(46.0, 1e-9)


func test_known_values() -> void:
	assert_float(Units.ft_to_m(1.0)).is_equal(0.3048)
	assert_float(Units.mph_to_ms(100.0)).is_equal_approx(44.704, 1e-9)
	assert_float(Units.inhg_to_pa(29.92)).is_equal_approx(101320.8, 1.0)
	assert_float(Units.f_to_c(-40.0)).is_equal_approx(-40.0, 1e-9)
	assert_float(Units.c_to_k(0.0)).is_equal(273.15)
