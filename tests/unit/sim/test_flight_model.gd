## Testy modelu lotu na samolocie testowym M1.
extends GdUnitTestSuite

const TESTBOX: String = "res://data/aircraft/testbox/aircraft.tres"
const DT: float = 1.0 / 120.0


func _make() -> FlightModel:
	var data: AircraftData = load(TESTBOX) as AircraftData
	return FlightModel.new(data, Atmosphere.new(7))


func _fly(fm: FlightModel, ap: TestAutopilot, seconds: float) -> void:
	for i: int in int(seconds / DT):
		if ap != null:
			ap.update(fm, DT)
		fm.step(DT)


## Spadek swobodny bez powietrza (prędkość zero, brak paneli) = analityczny.
func test_free_fall_matches_analytic() -> void:
	var data: AircraftData = (load(TESTBOX) as AircraftData).duplicate()
	data.surfaces = []
	data.engines = []
	data.gear = []
	var fm: FlightModel = FlightModel.new(data)
	fm.state.position = DVec3.new(0.0, 5000.0, 0.0)
	var t: float = 10.0
	_fly(fm, null, t)
	# Semi-implicit Euler: błąd O(dt), dla 10 s < 0.5 m.
	assert_float(fm.state.position.y).is_equal_approx(5000.0 - 0.5 * FlightModel.G * t * t, 0.5)
	assert_float(fm.state.velocity.y).is_equal_approx(-FlightModel.G * t, 1e-2)


## Bryła bez momentów: moment pędu (w świecie) zachowany przy obrocie wokół osi pośredniej.
func test_torque_free_rotation_conserves_angular_momentum() -> void:
	var data: AircraftData = (load(TESTBOX) as AircraftData).duplicate()
	data.surfaces = []
	data.engines = []
	var fm: FlightModel = FlightModel.new(data)
	fm.state.angular_velocity = Vector3(0.3, 0.01, 0.2)
	var l0: Vector3 = fm.state.basis() * (fm.inertia * fm.state.angular_velocity)
	for i: int in 1200:
		fm._integrate(DT, Vector3.ZERO, Vector3.ZERO)
	var l1: Vector3 = fm.state.basis() * (fm.inertia * fm.state.angular_velocity)
	assert_float((l1 - l0).length() / l0.length()).is_less(0.02)


func test_level_flight_trims_and_holds() -> void:
	var fm: FlightModel = _make()
	fm.reset_level(3000.0, 75.0)
	var ap: TestAutopilot = TestAutopilot.new()
	ap.target_altitude = 3000.0
	ap.target_airspeed = 75.0
	_fly(fm, ap, 90.0)
	print("trim: alt=%.1f tas=%.1f alpha=%.2f elev=%.3f thr=%.2f n=%s" % [fm.state.altitude(), fm.airspeed_true, fm.alpha_deg, fm.controls.elevator, fm.controls.throttle(0), fm.load_factor_body()])
	assert_float(fm.state.altitude()).is_between(2970.0, 3030.0)
	assert_float(fm.airspeed_true).is_between(72.0, 78.0)
	assert_float(fm.alpha_deg).is_between(-2.0, 10.0)
	assert_float(absf(fm.controls.elevator)).is_less(0.8)
	assert_float(fm.load_factor_body().y).is_between(0.95, 1.05)


## Bez sterowania samolot jest statycznie stateczny: zaburzony w pochyleniu wraca.
func test_pitch_static_stability() -> void:
	var fm: FlightModel = _make()
	fm.reset_level(3000.0, 75.0)
	var ap: TestAutopilot = TestAutopilot.new()
	ap.target_altitude = 3000.0
	_fly(fm, ap, 30.0)
	var elev: float = fm.controls.elevator
	var a0: float = fm.alpha_deg
	fm.state.angular_velocity.x += deg_to_rad(6.0)  # impuls nosem w górę
	for i: int in int(6.0 / DT):
		fm.controls.elevator = elev
		fm.step(DT)
	print("pitch stab: a0=%.2f a=%.2f q=%.3f" % [a0, fm.alpha_deg, fm.state.angular_velocity.x])
	assert_float(absf(fm.alpha_deg - a0)).is_less(2.0)


## Symetria: płatowiec przy zerowych sterach nie przechyla się ani nie odchyla.
## (Napęd B-17 nie jest symetryczny: wszystkie śmigła kręcą się w prawo.)
func test_symmetric_airframe_has_no_lateral_moments() -> void:
	var data: AircraftData = (load(TESTBOX) as AircraftData).duplicate()
	data.engines = []
	# Załoga i amunicja nie leżą symetrycznie: tu tylko płatowiec i paliwo.
	data.payload = []
	data.empty_cg.x = 0.0
	var fm: FlightModel = FlightModel.new(data)
	fm.reset_level(3000.0, 75.0)
	fm.step(DT)
	assert_float(absf(fm.last_moment_body.z)).is_less(1.0)
	assert_float(absf(fm.last_moment_body.y)).is_less(1.0)
	assert_float(absf(fm.last_force_body.x)).is_less(1.0)


## Śmigła kręcące się w prawo (od tyłu): reakcja momentu przechyla w lewo,
## a przy dużym kącie natarcia P-factor odchyla nos w lewo. Śmigła lewej
## strony odwrócone (przeciwbieżne) znoszą oba efekty.
func test_propeller_torque_and_p_factor() -> void:
	var fm: FlightModel = _make()
	fm.reset_level(500.0, 45.0)
	fm.controls.set_all_throttles(1.0)
	for e: EngineControls in fm.controls.engines:
		e.boost = 8.0
		e.prop_lever = 1.0
	_fly(fm, null, 0.0)
	var d0: AircraftData = (load(TESTBOX) as AircraftData).duplicate(true)
	var contra: FlightModel = _contra(d0)
	contra.reset_level(500.0, 45.0)
	contra.controls.copy_from(fm.controls)
	for i: int in 240:
		for m: FlightModel in [fm, contra]:
			m.state.orientation = Quaternion(Vector3.RIGHT, deg_to_rad(8.0))
			m.state.velocity = Vector3(0.0, 0.0, -45.0)
			m.state.angular_velocity = Vector3.ZERO
			m.step(DT)
	print("props: roll=%.0f yaw=%.0f  contra roll=%.0f yaw=%.0f" % [fm.last_moment_body.z, fm.last_moment_body.y, contra.last_moment_body.z, contra.last_moment_body.y])
	assert_float(fm.last_moment_body.z).is_greater(5000.0)   # +Z = przechylenie w lewo
	assert_float(fm.last_moment_body.y).is_greater(1000.0)   # +Y = nos w lewo
	assert_float(absf(contra.last_moment_body.z)).is_less(0.05 * fm.last_moment_body.z)
	assert_float(absf(contra.last_moment_body.y)).is_less(0.05 * fm.last_moment_body.y)


## Efekt żyroskopowy: odchylanie z kręcącymi się śmigłami daje moment pochylający.
func test_gyroscopic_moment_from_yaw_rate() -> void:
	var data: AircraftData = (load(TESTBOX) as AircraftData).duplicate()
	data.surfaces = []
	var fm: FlightModel = FlightModel.new(data)
	fm.reset_level(3000.0, 0.0)
	for e: Powerplant in fm.engines:
		e.rpm = 2300.0
	fm.state.angular_velocity = Vector3(0.0, 0.5, 0.0)  # nos w lewo
	var w0: float = fm.state.angular_velocity.x
	fm.step(DT)
	# H wzdłuż -Z (obrót w prawo od tyłu): -w x H = +X, czyli nos w górę.
	assert_float(fm.state.angular_velocity.x - w0).is_greater(0.0)


func _contra(d: AircraftData) -> FlightModel:
	var left: PropellerData = d.engines[0].propeller.duplicate()
	left.rotation = -1
	for i: int in 2:
		var inst: EngineInstallData = d.engines[i].duplicate()
		inst.propeller = left
		d.engines[i] = inst
	return FlightModel.new(d)


func test_aileron_rolls_right_rudder_yaws_right_elevator_pitches_up() -> void:
	var fm: FlightModel = _make()
	fm.reset_level(3000.0, 75.0)
	fm.controls.aileron = 1.0
	fm.step(DT)
	assert_float(fm.last_moment_body.z).is_less(0.0)  # przechylenie w prawo = obrót wokół -Z
	fm.reset_level(3000.0, 75.0)
	fm.controls.aileron = 0.0
	fm.controls.rudder = 1.0
	fm.step(DT)
	assert_float(fm.last_moment_body.y).is_less(0.0)  # nos w prawo = obrót wokół -Y
	fm.reset_level(3000.0, 75.0)
	fm.controls.rudder = 0.0
	fm.controls.elevator = 1.0
	fm.step(DT)
	assert_float(fm.last_moment_body.x).is_greater(0.0)  # nos w górę = obrót wokół +X


## Zakręt 60° z utrzymaniem wysokości daje ~2 g.
func test_60_degree_turn_gives_2g() -> void:
	var fm: FlightModel = _make()
	fm.reset_level(3000.0, 95.0)
	var ap: TestAutopilot = TestAutopilot.new()
	ap.target_altitude = 3000.0
	ap.target_airspeed = 95.0
	_fly(fm, ap, 20.0)
	ap.bank_override_deg = 60.0
	# Po ~12 s zakręt jest ustalony; dłużej samolot traci prędkość (za mało
	# mocy na 2 g) i w końcu przeciąga wewnętrzne skrzydło — to poprawne.
	_fly(fm, ap, 12.0)
	var n: float = fm.load_factor_body().y
	print("turn: bank=%.1f n=%.2f alt=%.0f tas=%.1f" % [TestAutopilot.bank_deg(fm), n, fm.state.altitude(), fm.airspeed_true])
	assert_float(TestAutopilot.bank_deg(fm)).is_between(52.0, 68.0)
	assert_float(n).is_between(1.7, 2.3)


## Przeciągnięcie: przy pełnym drążku i bez gazu kąt natarcia przekracza
## kąt przeciągnięcia, panele się odrywają, a nośność spada.
func test_stall_breaks_lift() -> void:
	var fm: FlightModel = _make()
	fm.reset_level(3000.0, 70.0)
	fm.controls.set_all_throttles(0.0)
	var max_cl: float = 0.0
	var any_stalled: bool = false
	for i: int in int(25.0 / DT):
		fm.controls.elevator = 1.0
		fm.step(DT)
		var p: AeroPanel = fm.panels[1]
		max_cl = maxf(max_cl, p.cl)
		if p.stalled:
			any_stalled = true
	assert_bool(any_stalled).is_true()
	assert_float(max_cl).is_greater(1.2)


## Histereza: panel przeciągnięty nie wraca do opływu przylegającego, dopóki
## kąt nie spadnie poniżej kąta ponownego przylgnięcia.
func test_panel_stall_hysteresis() -> void:
	var fm: FlightModel = _make()
	var p: AeroPanel = fm.panels[0]
	var out: Array[Vector3] = [Vector3.ZERO]
	var rho: float = 1.0
	var speed: float = 70.0
	var inc: float = p.data.incidence_deg
	for a: float in [5.0, 10.0, 14.0, 17.0, 13.0, 11.0]:
		var geom: float = deg_to_rad(a - inc)
		var v: Vector3 = Vector3(0.0, -sin(geom), -cos(geom)) * speed
		for k: int in 240:
			p.compute(v, rho, 0.0, 0.0, DT, out)
		if a == 17.0:
			assert_bool(p.stalled).is_true()
		if a == 13.0 or a == 11.0:
			assert_bool(p.stalled).override_failure_message("alpha %s" % a).is_true()
	var geom2: float = deg_to_rad(8.0 - inc)
	for k: int in 240:
		p.compute(Vector3(0.0, -sin(geom2), -cos(geom2)) * speed, rho, 0.0, 0.0, DT, out)
	assert_bool(p.stalled).is_false()


## Determinizm: ten sam seed i wejście = ta sama trajektoria bit w bit.
func test_deterministic_with_turbulence() -> void:
	var a: FlightModel = _make()
	var b: FlightModel = _make()
	for fm: FlightModel in [a, b]:
		fm.atmosphere.turbulence_sigma = 1.5
		fm.atmosphere.set_seed(42)
		fm.reset_level(3000.0, 75.0)
		_fly(fm, TestAutopilot.new(), 20.0)
	assert_float(a.state.position.x).is_equal(b.state.position.x)
	assert_float(a.state.position.y).is_equal(b.state.position.y)
	assert_float(a.state.position.z).is_equal(b.state.position.z)


## Turbulencja potrząsa samolotem: rozrzut przeciążenia rośnie z sigma.
func test_turbulence_shakes_aircraft() -> void:
	var results: Array[float] = []
	for sigma: float in [0.0, 2.0]:
		var fm: FlightModel = _make()
		fm.atmosphere.turbulence_sigma = sigma
		fm.reset_level(3000.0, 75.0)
		var ap: TestAutopilot = TestAutopilot.new()
		_fly(fm, ap, 10.0)
		var acc: float = 0.0
		var n: int = 0
		for i: int in int(20.0 / DT):
			ap.update(fm, DT)
			fm.step(DT)
			var nz: float = fm.load_factor_body().y - 1.0
			acc += nz * nz
			n += 1
		results.append(sqrt(acc / n))
	print("turbulence rms dn: ", results)
	assert_float(results[1]).is_greater(results[0] * 3.0 + 0.02)


## Wiatr: samolot dryfuje z wiatrem, prędkość względem powietrza bez zmian.
func test_wind_drift() -> void:
	var fm: FlightModel = _make()
	fm.atmosphere.set_wind_layers(PackedFloat32Array([0.0, 10000.0]), PackedVector3Array([Vector3(20, 0, 0), Vector3(20, 0, 0)]))
	fm.reset_level(3000.0, 75.0)
	fm.state.velocity += Vector3(20, 0, 0)
	var ap: TestAutopilot = TestAutopilot.new()
	_fly(fm, ap, 60.0)
	assert_float(fm.airspeed_true).is_between(70.0, 80.0)
	# Kurs trzymany na północ, więc znoszenie na wschód ~20 m/s * 60 s.
	assert_float(fm.state.position.x).is_between(900.0, 1500.0)


## Asymetryczne przeciągnięcie: pełny drążek + pełny ster kierunku w
## przeciągnięciu powoduje przewrót przez skrzydło (spirala/korkociąg),
## a poprawna technika wyprowadzenia (przeciwny ster kierunku, drążek od
## siebie, lotki neutralnie, potem łagodne wyrównanie) przywraca opływ.
func test_wing_drop_and_spin_recovery() -> void:
	var fm: FlightModel = _make()
	fm.reset_level(4000.0, 65.0)
	fm.controls.set_all_throttles(0.0)
	for i: int in int(4.0 / DT):
		fm.controls.elevator = 1.0
		fm.step(DT)
	var max_bank: float = 0.0
	var max_roll_rate: float = 0.0
	for i: int in int(12.0 / DT):
		fm.controls.elevator = 1.0
		fm.controls.rudder = 1.0
		fm.step(DT)
		max_bank = maxf(max_bank, absf(TestAutopilot.bank_deg(fm)))
		max_roll_rate = maxf(max_roll_rate, absf(rad_to_deg(fm.state.angular_velocity.z)))
	assert_float(max_bank).override_failure_message("brak przewrotu przez skrzydło").is_greater(45.0)
	assert_float(max_roll_rate).is_greater(10.0)
	# Wyprowadzenie.
	for i: int in int(4.0 / DT):
		fm.controls.rudder = -1.0
		fm.controls.elevator = -0.5
		fm.controls.aileron = 0.0
		fm.step(DT)
	fm.controls.rudder = 0.0
	var stalled: int = 0
	for p: AeroPanel in fm.panels:
		if p.data.kind == SurfaceData.Kind.LIFTING and p.stalled:
			stalled += 1
	assert_int(stalled).override_failure_message("opływ nie wrócił").is_equal(0)
	var ap: TestAutopilot = TestAutopilot.new()
	ap.target_altitude = fm.state.altitude() - 300.0
	ap.target_heading_deg = rad_to_deg(atan2(-fm.state.basis().z.x, fm.state.basis().z.z))
	ap.target_airspeed = 80.0
	_fly(fm, ap, 30.0)
	print("recovery: alt=%.0f vs=%.1f bank=%.0f tas=%.0f" % [fm.state.altitude(), fm.state.velocity.y, TestAutopilot.bank_deg(fm), fm.airspeed_true])
	assert_float(fm.state.altitude()).is_greater(1500.0)
	assert_float(absf(TestAutopilot.bank_deg(fm))).is_less(30.0)
	assert_float(absf(fm.state.velocity.y)).is_less(10.0)
