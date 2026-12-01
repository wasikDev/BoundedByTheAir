## Myśliwiec L1 (Bf 109 G-6): osiągi z obwiedni, pilot AI dochodzi do
## strzału i odchodzi przed zderzeniem, strefy trafień i ich skutki.
extends GdUnitTestSuite

const DT: float = 1.0 / 120.0


func _level_speed(alt_m: float, d: FighterData = null) -> float:
	var f: FighterFlight = FighterFlight.new(d if d != null else FighterData.bf109g6())
	f.base_alt_m = alt_m
	f.velocity = Vector3(0, 0, -120)
	for i: int in 120 * 240:
		# Lot poziomy: polecenie zerowego przyspieszenia poprzecznego + korekta wysokości.
		f.cmd_accel = Vector3.UP * clampf(-f.position.y * 0.05 - f.velocity.y * 0.5, -5.0, 5.0)
		f.step(DT)
	return f.speed()


func test_max_speed_matches_bf109g6_envelope() -> void:
	# Historycznie ~530 km/h przy ziemi, ~630 km/h na 6,6 km (HIST-TODO: ±5%).
	var v0: float = _level_speed(0.0) * 3.6
	var v66: float = _level_speed(6600.0) * 3.6
	assert_float(v0).is_between(490.0, 575.0)
	assert_float(v66).is_between(580.0, 680.0)
	assert_float(v66).is_greater(v0)


func test_fw190a6_envelope_and_zones() -> void:
	# Historycznie ~570 km/h przy ziemi, ~650 km/h na ~6 km (HIST-TODO: ±5%).
	var d: FighterData = FighterData.fw190a6()
	var v0: float = _level_speed(0.0, d) * 3.6
	var v6: float = _level_speed(5800.0, d) * 3.6
	assert_float(v0).is_between(520.0, 610.0)
	assert_float(v6).is_between(600.0, 700.0)
	assert_int(d.guns.size()).is_equal(6)
	# Silnik gwiazdowy: brak chłodnic glikolu.
	var dmg: FighterDamage = FighterDamage.new(d)
	assert_bool(dmg.hp.has(&"radiator_l")).is_false()
	assert_bool(dmg.hp.has(&"oil_cooler")).is_true()


func test_turn_is_limited_by_g_and_roll_rate() -> void:
	var f: FighterFlight = FighterFlight.new(FighterData.bf109g6())
	f.base_alt_m = 3000.0
	f.velocity = Vector3(0, 0, -150)
	f.cmd_accel = Vector3.RIGHT * 200.0
	var n_max: float = 0.0
	var n_at_02: float = 0.0
	for i: int in 240:
		f.step(DT)
		n_max = maxf(n_max, f.load_factor)
		if i == 24:
			n_at_02 = f.load_factor
	assert_float(n_max).is_less_equal(FighterData.bf109g6().g_limit + 0.01)
	assert_float(n_max).is_greater(5.0)
	# Po 0,2 s samolot dopiero się przechyla: daleko od pełnego przeciążenia.
	assert_float(n_at_02).is_less(3.0)
	assert_float(f.velocity.x).is_greater(30.0)


func _attack(kind: FighterPilot.Attack, pos: Vector3, vel: Vector3) -> Dictionary:
	var f: FighterFlight = FighterFlight.new(FighterData.bf109g6())
	f.base_alt_m = 7500.0
	f.position = pos
	f.velocity = vel
	var p: FighterPilot = FighterPilot.new(f, 11)
	p.choose_attack(kind)
	if kind == FighterPilot.Attack.HEAD_ON:
		p.state = FighterPilot.State.ATTACK
	var tp: Vector3 = Vector3.ZERO
	var tv: Vector3 = Vector3(0, 0, -75)
	var fire_s: float = 0.0
	var min_r: float = INF
	var broke: bool = false
	for i: int in 120 * 60:
		tp += tv * DT
		p.step(DT, tp, tv)
		f.step(DT)
		if p.trigger:
			fire_s += DT
			min_r = minf(min_r, f.position.distance_to(tp))
		if p.state == FighterPilot.State.BREAK:
			broke = true
		if broke and p.state == FighterPilot.State.EXTEND:
			break
	return {"fire_s": fire_s, "min_fire_r": min_r, "broke": broke, "alt": f.altitude()}


func test_head_on_attack_fires_then_breaks() -> void:
	var r: Dictionary = _attack(FighterPilot.Attack.HEAD_ON, Vector3(200, 450, -4000), Vector3(0, 0, 150))
	assert_bool(r["broke"]).is_true()
	assert_float(r["fire_s"]).is_greater(0.5)
	# Ogień czołowy w zasięgu (nie z 2 km) i przerwany przed zderzeniem.
	assert_float(r["min_fire_r"]).is_greater(300.0)


func test_tail_attack_fires_then_breaks() -> void:
	var r: Dictionary = _attack(FighterPilot.Attack.TAIL, Vector3(300, 400, 2600), Vector3(0, 0, -150))
	assert_bool(r["broke"]).is_true()
	assert_float(r["fire_s"]).is_greater(1.0)
	# Seria nie dłuższa niż MAX_BURST_S (dawniej ogień przez całe podejście).
	assert_float(r["fire_s"]).is_less_equal(FighterPilot.MAX_BURST_S + 0.05)
	assert_float(r["alt"]).is_greater(5000.0)


func test_aim_point_leads_crossing_target() -> void:
	var f: FighterFlight = FighterFlight.new(FighterData.bf109g6())
	f.position = Vector3(0, 0, 600)
	f.velocity = Vector3(0, 0, -150)
	var p: FighterPilot = FighterPilot.new(f, 1)
	# Cel przecina tor w prawo z 75 m/s: punkt celowania przed nim (+X).
	var aim: Vector3 = p.aim_point(Vector3.ZERO, Vector3(75, 0, 0))
	assert_float(aim.x).is_between(40.0, 80.0)
	assert_float(aim.y).is_greater(0.0)


func _rng() -> RandomNumberGenerator:
	var r: RandomNumberGenerator = RandomNumberGenerator.new()
	r.seed = 5
	return r


func test_armor_plate_stops_rifle_round_from_behind() -> void:
	var d: FighterDamage = FighterDamage.new()
	# Pocisk od ogona w osi, na wysokości głowy pilota: najpierw pancerz.
	var zones: PackedStringArray = d.apply_round(Vector3(0, 0.65, 8.0), Vector3.FORWARD, 3000.0, 0.0078, 0.0, false, _rng())
	assert_bool(zones.has("armor")).is_true()
	assert_bool(zones.has("pilot")).is_false()
	assert_bool(d.pilot_dead or d.pilot_wounded).is_false()


func test_radiator_hit_leaks_coolant_and_engine_seizes() -> void:
	var d: FighterDamage = FighterDamage.new()
	var zones: PackedStringArray = d.apply_round(Vector3(-1.45, -3.0, 0.54), Vector3.UP, 14000.0, 0.0127, 0.0, false, _rng())
	assert_bool(zones.has("radiator_l")).is_true()
	assert_float(d.coolant_leak).is_greater(0.3)
	assert_int(d.fate).is_equal(FighterDamage.Fate.DAMAGED)
	for i: int in 120 * 120:
		d.step(DT)
	assert_bool(d.engine_seized).is_true()
	assert_float(d.engine_power).is_equal(0.0)


func test_repeated_hits_shear_wing_and_doom_aircraft() -> void:
	var d: FighterDamage = FighterDamage.new()
	var r: RandomNumberGenerator = _rng()
	for k: int in 40:
		d.apply_round(Vector3(3.0 + 0.02 * k, 3.0, 0.6), Vector3.DOWN, 14000.0, 0.0127, 0.0, false, r)
		if d.wing_lost != 0:
			break
	assert_int(d.wing_lost).is_equal(1)
	assert_int(d.fate).is_equal(FighterDamage.Fate.DOOMED)


func test_doomed_aircraft_spirals_down() -> void:
	var f: FighterFlight = FighterFlight.new(FighterData.bf109g6())
	f.base_alt_m = 5000.0
	f.velocity = Vector3(0, 0, -140)
	f.controlled = false
	f.spin_rate = 3.0
	f.throttle = 0.0
	for i: int in 120 * 20:
		f.step(DT)
	assert_float(f.altitude()).is_less(4000.0)


## Strzelec B-17: wyprzedzenie przed myśliwcem przecinającym tor i nad nim
## (spadek pocisku).
func test_gunner_leads_crossing_fighter() -> void:
	var d: Vector3 = GunnerAI.lead_direction(Vector3.ZERO, Vector3(0.0, 0.0, -500.0), Vector3(100.0, 0.0, 0.0), 884.0)
	var p: Vector3 = d * 500.0
	assert_float(p.x).is_between(40.0, 80.0)
	assert_float(p.y).is_greater(0.5)
