## Wartości odniesienia: U.S. Standard Atmosphere 1976, tabela dla
## wysokości geometrycznych (zgodna z ISA do 32 km).
extends GdUnitTestSuite

# [wysokość m, T K, p Pa, rho kg/m^3]
const TABLE: Array[Array] = [
	[0.0, 288.150, 101325.0, 1.2250],
	[1000.0, 281.651, 89876.0, 1.1117],
	[5000.0, 255.676, 54048.0, 0.73643],
	[11000.0, 216.774, 22700.0, 0.36480],
	[15000.0, 216.650, 12111.0, 0.19476],
]


func test_matches_standard_table() -> void:
	for row: Array in TABLE:
		var h: float = row[0]
		assert_float(ISA.temperature(h)).override_failure_message("T @ %s m" % h).is_equal_approx(row[1], 0.01)
		assert_float(ISA.pressure(h)).override_failure_message("p @ %s m" % h).is_equal_approx(row[2], row[2] * 1e-4)
		assert_float(ISA.density(h)).override_failure_message("rho @ %s m" % h).is_equal_approx(row[3], row[3] * 1e-3)


func test_sea_level_speed_of_sound() -> void:
	assert_float(ISA.speed_of_sound(0.0)).is_equal_approx(340.294, 0.01)


func test_bomber_altitude_is_about_minus_35_c() -> void:
	# 25 000 ft — typowa wysokość nalotu; "−40°C przy otwartych oknach" z założeń.
	var t_c: float = Units.k_to_c(ISA.temperature(Units.ft_to_m(25000.0)))
	assert_float(t_c).is_between(-36.0, -34.0)


func test_continuous_at_tropopause() -> void:
	var below: float = ISA.pressure(11018.0)
	var above: float = ISA.pressure(11020.0)
	assert_float(absf(below - above) / below).is_less(1e-3)


func test_pressure_monotonic() -> void:
	var prev: float = ISA.pressure(0.0)
	var h: float = 250.0
	while h <= 20000.0:
		var p: float = ISA.pressure(h)
		assert_float(p).is_less(prev)
		prev = p
		h += 250.0
