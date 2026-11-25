## Ziemia: postój na podwoziu, hamulce, rozbieg i start, lądowanie,
## lądowanie na brzuchu, efekt przyziemny, chowanie podwozia.
## Profile startu/lądowania to pilot testowy w kodzie testu (technika
## z instrukcji: zablokowane kółko, podniesienie ogona, oderwanie).
extends GdUnitTestSuite

const TESTBOX: String = "res://data/aircraft/testbox/aircraft.tres"
const DT: float = 1.0 / 120.0


func _fm() -> FlightModel:
	return FlightModel.new(load(TESTBOX) as AircraftData)


static func _pitch_deg(fm: FlightModel) -> float:
	return rad_to_deg(asin(clampf(-fm.state.basis().z.y, -1.0, 1.0)))


static func _heading_deg(fm: FlightModel) -> float:
	var f: Vector3 = -fm.state.basis().z
	return rad_to_deg(atan2(f.x, -f.z))


func _settle(fm: FlightModel, seconds: float) -> void:
	for i: int in int(seconds / DT):
		fm.step(DT)


func test_sits_on_gear_at_rest() -> void:
	var fm: FlightModel = _fm()
	fm.reset_on_ground()
	_settle(fm, 10.0)
	var tail_share: float = fm.gear.normal_force[2] / (fm.mass * FlightModel.G)
	print("rest: v=%.3f pitch=%.1f comp=%.3f tail=%.3f" % [fm.state.velocity.length(), _pitch_deg(fm), fm.gear.compression[0], tail_share])
	for gi: int in fm.gear.gears.size():
		if fm.gear.normal_force[gi] > 0.0:
			print("  contact %s %.0f N" % [fm.gear.gears[gi].name, fm.gear.normal_force[gi]])
	assert_float(fm.state.velocity.length()).is_less(0.05)
	assert_float(fm.gear.compression[0]).is_between(0.08, 0.25)
	assert_float(tail_share).is_between(0.05, 0.16)
	assert_bool(fm.gear.belly_contact).is_false()
	assert_float(_pitch_deg(fm)).is_between(5.0, 11.0)


func test_brakes_stop_rolling_aircraft() -> void:
	var fm: FlightModel = _fm()
	fm.reset_on_ground()
	_settle(fm, 2.0)
	fm.controls.parking_brake = false
	fm.state.velocity = fm.state.basis() * Vector3.FORWARD * 25.0
	fm.state.velocity.y = 0.0
	var start: Vector3 = Vector3(fm.state.position.x, 0.0, fm.state.position.z)
	fm.controls.brake_left = 1.0
	fm.controls.brake_right = 1.0
	var t: float = 0.0
	while fm.state.velocity.length() > 0.3 and t < 30.0:
		fm.step(DT)
		t += DT
	var dist: float = Vector3(fm.state.position.x, 0.0, fm.state.position.z).distance_to(start)
	print("brake from 25 m/s: %.1f s, %.0f m" % [t, dist])
	assert_float(t).is_less(15.0)
	assert_float(dist).is_between(60.0, 250.0)


## Pilot testowy: kurs na sterze kierunku, pochylenie na sterze wysokości.
func _fly_step(fm: FlightModel, heading: float, pitch_target: float) -> void:
	var err: float = wrapf(_heading_deg(fm) - heading, -180.0, 180.0)
	var yaw_rate_right: float = -fm.state.angular_velocity.y
	fm.controls.rudder = clampf(-0.15 * err - 1.5 * yaw_rate_right, -1.0, 1.0)
	fm.controls.elevator = clampf(0.12 * (pitch_target - _pitch_deg(fm)) - 1.2 * fm.state.angular_velocity.x, -1.0, 1.0)
	var roll: float = atan2(fm.state.basis().x.y, fm.state.basis().y.y)
	fm.controls.aileron = clampf(1.5 * roll + 0.8 * fm.state.angular_velocity.z * -1.0, -1.0, 1.0)
	fm.step(DT)


func test_takeoff_roll_and_liftoff() -> void:
	var fm: FlightModel = _fm()
	fm.reset_on_ground()
	_settle(fm, 2.0)
	fm.controls.parking_brake = false
	fm.controls.tailwheel_lock = true
	fm.controls.set_all_throttles(1.0)
	for e: EngineControls in fm.controls.engines:
		e.boost = 8.0
		e.prop_lever = 1.0
	var start: Vector3 = Vector3(fm.state.position.x, 0.0, fm.state.position.z)
	var t: float = 0.0
	var liftoff_ias: float = -1.0
	var roll_m: float = -1.0
	var max_dev: float = 0.0
	var airborne_t: float = 0.0
	while t < 90.0:
		var ias: float = fm.indicated_airspeed()
		var target: float = 7.0 if ias > Units.mph_to_ms(110.0) else (0.5 if ias > Units.mph_to_ms(60.0) else _pitch_deg(fm))
		_fly_step(fm, 0.0, target)
		t += DT
		max_dev = maxf(max_dev, absf(_heading_deg(fm)))
		airborne_t = airborne_t + DT if not fm.gear.weight_on_wheels else 0.0
		if airborne_t > 1.0 and liftoff_ias < 0.0:
			liftoff_ias = ias
			roll_m = Vector3(fm.state.position.x, 0.0, fm.state.position.z).distance_to(start)
		if liftoff_ias > 0.0 and fm.state.altitude() - fm.gear.ground_elevation_m > 15.0:
			break
	print("takeoff: t=%.1f s liftoff %.0f mph roll %.0f m dev %.1f deg climb %.1f m/s" % [t, Units.ms_to_mph(liftoff_ias), roll_m, max_dev, fm.state.velocity.y])
	assert_float(liftoff_ias).is_greater(0.0)
	assert_float(Units.ms_to_mph(liftoff_ias)).is_between(100.0, 135.0)
	assert_float(roll_m).is_between(600.0, 1500.0)
	assert_float(max_dev).is_less(10.0)
	assert_bool(fm.gear.belly_contact).is_false()


func test_landing_and_braking() -> void:
	var fm: FlightModel = _fm()
	fm.reset_level(120.0, Units.mph_to_ms(120.0))
	fm.flap_position = 1.0
	fm.controls.flaps = 1.0
	fm.controls.gear_down = true
	fm.controls.parking_brake = false
	fm.controls.tailwheel_lock = true
	var t: float = 0.0
	var touchdown_vs: float = 0.0
	var touched: bool = false
	var td_pos: Vector3 = Vector3.ZERO
	var pitch_i: float = 2.0
	while t < 180.0:
		var h: float = fm.state.altitude() - fm.gear.ground_elevation_m
		var ias: float = fm.indicated_airspeed()
		if not touched:
			# Podejście: -2.5 m/s, wyrównanie od 8 m, gaz trzyma prędkość.
			var vs_cmd: float = -2.5 if h > 10.0 else lerpf(-0.5, -2.5, h / 10.0)
			var vs_err: float = vs_cmd - fm.state.velocity.y
			pitch_i = clampf(pitch_i + 0.4 * vs_err * DT, -6.0, 10.0)
			var pitch_t: float = clampf(pitch_i + 1.5 * vs_err, -6.0, 10.0)
			fm.controls.set_all_throttles(clampf(0.35 + (Units.mph_to_ms(115.0) - ias) * 0.05, 0.0, 1.0) if h > 5.0 else 0.0)
			_fly_step(fm, 0.0, pitch_t)
			if fm.gear.weight_on_wheels:
				touched = true
				touchdown_vs = fm.state.velocity.y
				td_pos = Vector3(fm.state.position.x, 0.0, fm.state.position.z)
		else:
			fm.controls.set_all_throttles(0.0)
			var brake: float = 0.6 if ias < Units.mph_to_ms(90.0) else 0.0
			fm.controls.brake_left = brake
			fm.controls.brake_right = brake
			# Dobieg: drążek do siebie (ogon na ziemi), hamowanie poniżej 90 mph.
			_fly_step(fm, 0.0, 30.0)
			if fm.state.velocity.length() < 0.5:
				break
		t += DT
	var roll_m: float = Vector3(fm.state.position.x, 0.0, fm.state.position.z).distance_to(td_pos)
	print("landing: touchdown vs %.2f m/s, roll %.0f m, t %.0f s, belly %s" % [touchdown_vs, roll_m, t, fm.gear.belly_contact])
	assert_bool(touched).is_true()
	assert_float(touchdown_vs).is_greater(-3.0)
	assert_float(fm.state.velocity.length()).is_less(0.5)
	assert_float(roll_m).is_between(300.0, 1500.0)
	assert_bool(fm.gear.belly_contact).is_false()


func test_belly_landing_slides_on_skids() -> void:
	var fm: FlightModel = _fm()
	fm.reset_level(4.0, Units.mph_to_ms(110.0))
	fm.controls.gear_down = false
	fm.gear.extension = 0.0
	fm.controls.set_all_throttles(0.0)
	var slid: bool = false
	var t: float = 0.0
	while t < 60.0:
		_fly_step(fm, 0.0, 3.0)
		slid = slid or fm.gear.belly_contact
		t += DT
		if slid and fm.state.velocity.length() < 0.5:
			break
	print("belly: stopped in %.0f s, v %.2f" % [t, fm.state.velocity.length()])
	assert_bool(slid).is_true()
	assert_bool(fm.gear.weight_on_wheels).is_false()
	assert_float(fm.state.velocity.length()).is_less(0.5)


func test_ground_effect_reduces_induced_drag() -> void:
	var drag: Array[float] = []
	for alt: float in [400.0, 3.0]:
		var data: AircraftData = (load(TESTBOX) as AircraftData).duplicate()
		data.engines = []  # bez śmigieł: sama aerodynamika
		var fm: FlightModel = FlightModel.new(data)
		fm.reset_level(alt, 50.0)
		fm.gear.extension = 0.0
		fm.controls.gear_down = false
		fm.controls.set_all_throttles(0.0)
		fm.state.orientation = Quaternion(Vector3.RIGHT, deg_to_rad(8.0))
		fm.state.velocity = Vector3(0.0, 0.0, -50.0)
		fm.step(DT)
		# Opór = składowa siły przeciwna prędkości.
		drag.append(-fm.last_force_body.dot(fm.state.basis().transposed() * Vector3(0, 0, -1)))
	print("ground effect drag: free %.0f N, at 3 m %.0f N" % drag)
	assert_float(drag[0]).is_greater(0.0)
	assert_float(drag[1]).is_less(0.98 * drag[0])


func test_gear_retraction_takes_time() -> void:
	var fm: FlightModel = _fm()
	fm.reset_level(1000.0, 70.0)
	fm.controls.gear_down = false
	_settle(fm, 10.0)
	assert_float(fm.gear.extension).is_between(0.4, 0.6)
	# Silnik elektryczny podwozia rozpędza się ok. 1 s (instalacja 24 V, S2).
	_settle(fm, 12.0)
	assert_float(fm.gear.extension).is_equal(0.0)
