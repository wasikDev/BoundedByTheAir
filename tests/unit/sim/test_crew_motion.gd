## Grawitacja efektywna i równowaga postaci (czysta fizyka, bez sceny).
extends GdUnitTestSuite

const G: float = FlightModel.G


func test_level_flight_is_one_g_down() -> void:
	var s: RigidState = RigidState.new()
	var g: Vector3 = CrewMotion.effective_gravity(s, Vector3(0, 0, 5))
	assert_vector(g).is_equal_approx(Vector3(0, -G, 0), Vector3.ONE * 1e-4)


## Ustalony zakręt 2 g: postać jest dociskana do podłogi z 2 g.
func test_coordinated_2g_turn_presses_into_floor() -> void:
	var s: RigidState = RigidState.new()
	s.orientation = Quaternion(Vector3.FORWARD, deg_to_rad(60.0))  # przechylenie 60°
	# Siła właściwa w zakręcie skoordynowanym: 2 g wzdłuż osi Y samolotu.
	var bt: Basis = s.basis().transposed()
	s.accel_body = Vector3(0, 2.0 * G, 0) + bt * FlightModel.GRAVITY_WORLD
	var g: Vector3 = CrewMotion.effective_gravity(s, Vector3.ZERO)
	assert_vector(g).is_equal_approx(Vector3(0, -2.0 * G, 0), Vector3.ONE * 1e-3)


## Obrót wokół osi pionowej: ogon (r = +12 m) czuje przyspieszenie dośrodkowe.
func test_yaw_rate_gives_centrifugal_at_tail() -> void:
	var s: RigidState = RigidState.new()
	s.angular_velocity = Vector3(0, 0.5, 0)
	s.accel_body = Vector3.ZERO
	var g: Vector3 = CrewMotion.effective_gravity(s, Vector3(0, 0, 12.0))
	# -w x (w x r) = +w^2 r (odśrodkowe, na zewnątrz)
	assert_float(g.z).is_equal_approx(0.25 * 12.0, 1e-4)


## Przyspieszenie kątowe (gwałtowne pochylenie) działa mocniej w ogonie.
func test_angular_accel_term() -> void:
	var s: RigidState = RigidState.new()
	s.angular_accel = Vector3(1.0, 0, 0)  # nos w górę
	var tail: Vector3 = CrewMotion.effective_gravity(s, Vector3(0, 0, 10.0))
	var cg: Vector3 = CrewMotion.effective_gravity(s, Vector3.ZERO)
	# alpha x r = (1,0,0) x (0,0,10) = (0,-10,0); g_eff -= that -> +10 w górę w ogonie
	assert_float(tail.y - cg.y).is_equal_approx(10.0, 1e-4)


func test_balance_thresholds() -> void:
	var standing: CrewMotion.Balance = CrewMotion.evaluate_balance(Vector3(0.3 * G, -G, 0), Vector3.UP, false)
	assert_bool(standing.slipping).is_false()
	var slip: CrewMotion.Balance = CrewMotion.evaluate_balance(Vector3(0.8 * G, -G, 0), Vector3.UP, false)
	assert_bool(slip.slipping).is_true()
	assert_float(slip.slip.x).is_equal_approx(0.3 * G, 1e-4)
	var hold: CrewMotion.Balance = CrewMotion.evaluate_balance(Vector3(0.8 * G, -G, 0), Vector3.UP, true)
	assert_bool(hold.slipping).is_false()
	var neg: CrewMotion.Balance = CrewMotion.evaluate_balance(Vector3(0, 0.5 * G, 0), Vector3.UP, false)
	assert_bool(neg.airborne).is_true()
