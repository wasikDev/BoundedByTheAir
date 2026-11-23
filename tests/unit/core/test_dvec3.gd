extends GdUnitTestSuite


func test_add_sub_scale() -> void:
	var a: DVec3 = DVec3.new(1.0, 2.0, 3.0)
	var b: DVec3 = DVec3.new(0.5, -1.0, 4.0)
	assert_bool(a.add(b).is_equal_approx_eps(DVec3.new(1.5, 1.0, 7.0), 1e-12)).is_true()
	assert_bool(a.sub(b).is_equal_approx_eps(DVec3.new(0.5, 3.0, -1.0), 1e-12)).is_true()
	assert_bool(a.scaled(2.0).is_equal_approx_eps(DVec3.new(2.0, 4.0, 6.0), 1e-12)).is_true()
	assert_float(DVec3.new(3.0, 4.0, 0.0).length()).is_equal(5.0)


## Sedno floating origin: 500 km od zera Vector3 (float32) traci
## milimetry, a DVec3 (float64) trzyma je dokładnie.
func test_keeps_millimetres_far_from_origin() -> void:
	var far: float = 500000.0
	var p: DVec3 = DVec3.new(far, 7000.0, far)
	p.add_scaled_vector3_in_place(Vector3(0.001, 0.0, 0.0), 1.0)
	var origin: DVec3 = DVec3.new(far, 7000.0, far)
	var local: Vector3 = p.relative_to(origin)
	assert_float(local.x).is_equal_approx(0.001, 1e-6)
	# Dla porównania ta sama operacja w float32 gubi przesunięcie:
	var f32: PackedFloat32Array = PackedFloat32Array([far])
	f32[0] = f32[0] + 0.001
	assert_float(absf((f32[0] - far) - 0.001)).is_greater(1e-4)


func test_integration_drift_over_300_km() -> void:
	# 300 km lotu z prędkością 75 m/s przy kroku 1/120 s.
	var p: DVec3 = DVec3.new()
	var v: Vector3 = Vector3(75.0, 0.0, 0.0)
	var dt: float = 1.0 / 120.0
	var steps: int = int(300000.0 / (75.0 * dt))
	for i: int in steps:
		p.add_scaled_vector3_in_place(v, dt)
	assert_float(p.x).is_equal_approx(float(steps) * 75.0 * dt, 1e-3)
