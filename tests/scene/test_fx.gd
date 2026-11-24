## Efekty walki i uszkodzeń: punkty zaczepienia (dane i węzły FX_ w modelu),
## efekty z silników i zdarzeń systemów, lufy i smugacze, wybuchy, flak.
extends GdUnitTestSuite

const DT: float = 1.0 / 60.0

var _origin: WorldOrigin
var _aircraft: AircraftNode


func before_test() -> void:
	_origin = auto_free(WorldOrigin.new())
	add_child(_origin)
	_aircraft = AircraftNode.new()
	_aircraft.aircraft_data = load("res://data/aircraft/testbox/aircraft.tres") as AircraftData
	_aircraft.start_altitude_m = 7600.0
	_aircraft.sim_frozen = true
	_origin.add_child(_aircraft)


func _run(fx: AircraftFx, seconds: float) -> void:
	for i: int in int(seconds / DT):
		fx._process(DT)


func test_anchors_from_data_and_model_override() -> void:
	var fx: AircraftFx = _aircraft.fx
	assert_object(fx).is_not_null()
	for n: int in range(1, 5):
		for part: String in ["cowl", "turbo", "nacelle"]:
			assert_bool(fx.has_anchor(StringName("engine_%d_%s" % [n, part]))).is_true()
	for t: TankData in _aircraft.aircraft_data.tanks:
		assert_bool(fx.has_anchor(StringName("tank_%s" % t.name))).is_true()
	assert_int(fx.gun_ids().size()).is_equal(FxAnchors.GUNS.size())
	# Turbo silnika 1 pod gondolą za piastą (lewe skrzydło zewnętrzne).
	var hub: Vector3 = _aircraft.aircraft_data.engines[0].position
	var turbo: Vector3 = (fx.anchors[&"engine_1_turbo"] as Transform3D).origin
	assert_float(turbo.z).is_greater(hub.z + 2.0)
	assert_float(turbo.y).is_less(hub.y)
	# Węzeł FX_ w nowej bryle przesuwa punkt.
	var model: Node3D = _aircraft.get_node(^"Visual/Exterior/Model") as Node3D
	var marker: Marker3D = Marker3D.new()
	marker.name = "FX_engine_1_turbo"
	model.add_child(marker)
	marker.global_position = _aircraft.to_global(Vector3(-9.0, -1.0, 1.0))
	var resolved: Dictionary = FxAnchors.resolve(_aircraft.aircraft_data, _aircraft, model)
	assert_vector((resolved[&"engine_1_turbo"] as Transform3D).origin).is_equal_approx(Vector3(-9.0, -1.0, 1.0), Vector3.ONE * 0.001)


func test_turbo_fire_grows_with_light_and_smoke() -> void:
	var fx: AircraftFx = _aircraft.fx
	_aircraft.fm.engines[1].turbo_fire = true
	_run(fx, 0.5)
	var early: float = fx.intensity(&"engine_2_turbo", AircraftFx.Kind.FIRE)
	assert_float(early).is_between(0.05, 0.5)
	_run(fx, 4.0)
	assert_float(fx.intensity(&"engine_2_turbo", AircraftFx.Kind.FIRE)).is_equal(1.0)
	var root: Node = fx.anchor_node(&"engine_2_turbo").get_child(0)
	assert_int(root.find_children("*", "FxEmitter", true, false).size()).is_equal(2)
	var light: OmniLight3D = root.find_children("*", "OmniLight3D", true, false)[0] as OmniLight3D
	assert_float(light.light_energy).is_greater(2.0)
	# Płomienie startują z prędkością samolotu (strumień niesie je do tyłu).
	var em: FxEmitter = root.find_children("*", "FxEmitter", true, false)[0] as FxEmitter
	assert_float(em.velocity_override.length()).is_equal_approx(_aircraft.fm.state.velocity.length(), 2.0)


func test_engine_oil_leak_shows_spray_and_smoke_then_stops() -> void:
	var fx: AircraftFx = _aircraft.fx
	fx.contrails_enabled = false
	var e: Powerplant = _aircraft.fm.engines[2]
	e.oil_leak_l_s = 0.4
	_run(fx, 1.0)
	assert_float(fx.intensity(&"engine_3_nacelle", AircraftFx.Kind.LEAK_OIL)).is_equal(1.0)
	assert_float(fx.intensity(&"engine_3_cowl", AircraftFx.Kind.SMOKE_GREY)).is_greater(0.5)
	e.oil_leak_l_s = 0.0
	_run(fx, 1.0)
	assert_float(fx.intensity(&"engine_3_nacelle", AircraftFx.Kind.LEAK_OIL)).is_equal(0.0)
	# Po wygaśnięciu cząstek efekt jest usuwany.
	_run(fx, 8.0)
	assert_int(fx.active_effects()).is_equal(0)


func test_system_events_drive_leaks_and_fires() -> void:
	var fx: AircraftFx = _aircraft.fx
	fx.on_leak(&"hyd_brake_line_l", &"hydraulic", 0.075, Vector3(-3.3, -1.0, -1.5))
	fx.on_leak(&"tank_1", &"fuel", 1.5, Vector3.ZERO, &"tank_main_1")
	fx.on_fire_zone(&"cabin_radio_fire", 0.5, Vector3.ZERO, &"cabin_radio")
	_run(fx, 1.0)
	assert_bool(fx.has_anchor(&"sys_hyd_brake_line_l")).is_true()
	assert_float(fx.intensity(&"sys_hyd_brake_line_l", AircraftFx.Kind.LEAK_HYDRAULIC)).is_equal_approx(0.5, 0.01)
	assert_float(fx.intensity(&"tank_main_1", AircraftFx.Kind.LEAK_FUEL)).is_equal(1.0)
	# Pożar w kabinie: cząstki w układzie kadłuba, nie w strumieniu.
	_run(fx, 2.0)
	var cabin: Node = fx.anchor_node(&"cabin_radio").get_child(0)
	var em: FxEmitter = cabin.find_children("*", "FxEmitter", true, false)[0] as FxEmitter
	assert_bool(em.local_coords).is_true()
	fx.on_leak_stopped(&"tank_1")
	_run(fx, 1.0)
	assert_float(fx.intensity(&"tank_main_1", AircraftFx.Kind.LEAK_FUEL)).is_equal(0.0)


func test_contrails_only_when_cold() -> void:
	var fx: AircraftFx = _aircraft.fx
	_run(fx, 1.0)
	# 7 600 m ISA: -34.5 °C -> smugi, ale nie pełne.
	var c: float = fx.intensity(&"engine_1_turbo", AircraftFx.Kind.CONTRAIL)
	assert_float(c).is_between(0.1, 0.9)
	_aircraft.fm.state.position.y = 3000.0
	_run(fx, 2.0)
	assert_float(fx.intensity(&"engine_1_turbo", AircraftFx.Kind.CONTRAIL)).is_equal(0.0)


func test_engine_start_puff() -> void:
	var fx: AircraftFx = _aircraft.fx
	var e: Powerplant = _aircraft.fm.engines[0]
	e.running = false
	fx._process(DT)
	e.running = true
	fx._process(DT)
	var a: Node = fx.anchor_node(&"engine_1_turbo")
	var puffs: Array[Node] = a.find_children("start_puff", "FxEmitter", true, false)
	assert_int(puffs.size()).is_equal(1)


func test_guns_fire_at_cyclic_rate_with_tracers() -> void:
	var fx: AircraftFx = _aircraft.fx
	var g: GunFx = fx.gun(&"gun_waist_right")
	var pool: TracerPool = FxWorld.of(_aircraft).tracers
	pool.set_physics_process(false)
	g.trigger = true
	for i: int in 60:
		g._process(DT)
	# AN/M2: ~800 strz/min -> ~13 w sekundę, co piąty smugacz.
	assert_int(g.rounds_fired).is_between(12, 14)
	assert_int(pool.count()).is_equal(g.rounds_fired)
	pool._draw()
	assert_int(pool.visible_tracers()).is_between(2, 3)
	# Pocisk z burty leci w prawo i do przodu z prędkością samolotu.
	var v: Vector3 = pool._vel[0]
	var right: Vector3 = _aircraft.global_basis.x
	var fwd: Vector3 = -_aircraft.global_basis.z
	assert_float(v.dot(right)).is_greater(800.0)
	assert_float(v.dot(fwd)).is_equal_approx(_aircraft.fm.state.velocity.length(), 15.0)
	g.trigger = false
	g._process(DT)
	var n: int = g.rounds_fired
	g._process(DT)
	assert_int(g.rounds_fired).is_equal(n)
	# Radio B-17F: .30, szybciej i mniejszy błysk.
	assert_object(fx.gun(&"gun_radio").round_type.name).is_equal(&"cal30")


func test_rounds_follow_floating_origin_shift() -> void:
	var pool: TracerPool = FxWorld.of(_aircraft).tracers
	pool.set_physics_process(false)
	var t: RoundBallistics.RoundType = RoundBallistics.cal50()
	pool.fire(Vector3(10, 0, 0), Vector3(0, 0, -800), t, true)
	var world_before: DVec3 = _origin.to_world(pool.to_global(pool._pos[0]))
	_origin.shift_to(DVec3.new(5000.0, 7600.0, -3000.0))
	var world_after: DVec3 = _origin.to_world(pool.to_global(pool._pos[0]))
	assert_float(world_after.distance_to(world_before)).is_less(0.01)
	# Pocisk zwalnia i spada; po MAX_AGE znika.
	for i: int in int(TracerPool.MAX_AGE_S * 120.0) + 2:
		pool.step(1.0 / 120.0)
	assert_int(pool.count()).is_equal(0)


func test_flak_burst_and_explosions_clean_up() -> void:
	var fw: FxWorld = FxWorld.of(_aircraft)
	var hits: Array = []
	fw.flak_detonated.connect(func(p: Vector3, _s: float) -> void: hits.append(p))
	fw.flak_burst(Vector3(0, 0, -100))
	fw.bomb_explosion(Vector3(0, -7600, -300))
	fw.air_explosion(Vector3(200, 0, 0), Vector3(0, 0, -70))
	fw.hit_sparks(Vector3(1, 0, 0), Vector3.RIGHT)
	assert_int(fw.active_oneshots()).is_equal(4)
	assert_int(hits.size()).is_equal(1)
	for i: int in 70 * 10:
		fw._process(0.1)
	assert_int(fw.active_oneshots()).is_equal(0)


func test_flak_field_salvo_near_target_with_demo_damage() -> void:
	var ff: FlakField = auto_free(FlakField.new())
	ff.target = _aircraft
	ff.rng.seed = 7
	ff.battery_error_m = 0.0
	ff.shell_spread_m = 6.0
	ff.lead_time_s = 0.0
	ff.demo_damage = true
	add_child(ff)
	var d: Array = []
	ff.burst.connect(func(_p: Vector3, dist: float) -> void: d.append(dist))
	ff.salvo()
	ff.enabled = false
	for i: int in 60:
		ff._process(DT)
	assert_int(d.size()).is_between(4, 8)
	for dist: float in d:
		assert_float(dist).is_less(40.0)
	# Bliskie wybuchy: iskry trafień na poszyciu.
	assert_int(FxWorld.of(_aircraft).active_oneshots()).is_greater(d.size())


func test_armed_bomb_explodes_on_ground() -> void:
	var bay: BombBay = _aircraft.bomb_bay
	if bay == null:
		return
	var fw: FxWorld = FxWorld.of(_aircraft)
	var before: int = fw.active_oneshots()
	bay._explosion(Vector3(0, -7600, 0))
	assert_int(fw.active_oneshots()).is_equal(before + 1)
