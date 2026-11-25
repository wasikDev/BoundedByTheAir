## Sieć DC: akumulator, prądnica z przekaźnikiem zwrotnym, bezpieczniki,
## silniki elektryczne, odbiorniki stałej mocy, bilans energii.
extends GdUnitTestSuite

const DT: float = 1.0 / 120.0


static func protection(rating: float, resettable: bool = false) -> DcProtectionData:
	var p: DcProtectionData = DcProtectionData.new()
	p.rating_a = rating
	p.resettable = resettable
	return p


static func battery(id: StringName, bus: StringName) -> DcSourceData:
	var s: DcSourceData = DcSourceData.new()
	s.id = id
	s.kind = DcSourceData.Kind.BATTERY
	s.bus = bus
	s.nominal_v = 25.0
	s.empty_v = 21.0
	s.r_internal_ohm = 0.03
	s.capacity_ah = 34.0
	return s


static func generator(id: StringName, bus: StringName, drive: StringName) -> DcSourceData:
	var s: DcSourceData = DcSourceData.new()
	s.id = id
	s.kind = DcSourceData.Kind.GENERATOR
	s.bus = bus
	s.nominal_v = 28.5
	s.r_internal_ohm = 0.01
	s.drive = drive
	s.drive_full = 1400.0
	return s


static func load_r(id: StringName, bus: StringName, watts: float, kind: DcLoadData.Kind = DcLoadData.Kind.RESISTIVE) -> DcLoadData:
	var l: DcLoadData = DcLoadData.new()
	l.id = id
	l.bus = bus
	l.kind = kind
	l.power_w = watts
	return l


static func bus(id: StringName) -> DcBusData:
	var b: DcBusData = DcBusData.new()
	b.id = id
	return b


static func make(buses: Array[DcBusData], sources: Array[DcSourceData], loads: Array[DcLoadData], links: Array[DcLinkData] = []) -> DcNetwork:
	var d: DcNetworkData = DcNetworkData.new()
	d.id = &"elec"
	d.source = "test"
	d.buses = buses
	d.sources = sources
	d.loads = loads
	d.links = links
	assert(d.validate().is_empty(), str(d.validate()))
	return DcNetwork.new(d)


static func run(n: DcNetwork, seconds: float, env: SystemEnv, c: SystemControls) -> void:
	for i: int in int(seconds / DT):
		n.step(DT, env, c)


func test_battery_feeds_resistive_load_by_ohms_law() -> void:
	var n: DcNetwork = make([bus(&"main")], [battery(&"bat", &"main")], [load_r(&"lamp", &"main", 280.0)])
	run(n, 0.1, SystemEnv.new(), SystemControls.new())
	var r_load: float = 28.0 * 28.0 / 280.0 + 0.005
	var expected_i: float = 25.0 / (r_load + 0.03)
	assert_float(n.get_load(&"lamp").current).is_equal_approx(expected_i, 0.05)
	assert_float(n.bus(&"main").voltage).is_equal_approx(expected_i * r_load, 0.05)


func test_generator_relay_charges_battery_and_opens_when_engine_slows() -> void:
	var n: DcNetwork = make([bus(&"main")], [battery(&"bat", &"main"), generator(&"gen1", &"main", &"rpm/0")],
		[load_r(&"radio", &"main", 600.0)])
	n.source(&"bat").charge = 0.6
	var env: SystemEnv = SystemEnv.new()
	var c: SystemControls = SystemControls.new()
	env.drives[&"rpm/0"] = 2000.0
	run(n, 1.0, env, c)
	assert_bool(n.source(&"gen1").relay_closed).is_true()
	assert_float(n.bus(&"main").voltage).is_between(27.5, 28.6)
	assert_float(n.source(&"bat").current).is_less(-5.0)  # ładowanie
	env.drives[&"rpm/0"] = 500.0
	run(n, 1.0, env, c)
	assert_bool(n.source(&"gen1").relay_closed).is_false()
	assert_float(n.source(&"gen1").current).is_equal(0.0)
	assert_float(n.bus(&"main").voltage).is_less(25.0)


func test_fuse_blows_on_short_according_to_i2t() -> void:
	var heater: DcLoadData = load_r(&"suit_heater", &"main", 250.0)
	heater.protection = protection(15.0)
	var n: DcNetwork = make([bus(&"main")], [battery(&"bat", &"main")], [heater])
	var env: SystemEnv = SystemEnv.new()
	var c: SystemControls = SystemControls.new()
	run(n, 2.0, env, c)
	assert_bool(n.get_load(&"suit_heater").protection.blown).is_false()
	n.get_load(&"suit_heater").add_fault(SystemFault.make(SystemFault.Kind.SHORT, 0.1))
	var t: float = 0.0
	while not n.get_load(&"suit_heater").protection.blown and t < 2.0:
		n.step(DT, env, c)
		t += DT
	# ok. 180 A przy 15 A: (12² − 1) → ok. 21 ms.
	assert_float(t).is_less(0.1)
	run(n, 0.1, env, c)
	assert_float(n.get_load(&"suit_heater").current).is_equal(0.0)
	# Wymiana bezpiecznika przy nieusuniętym zwarciu: przepala się znowu.
	n.get_load(&"suit_heater").protection.replace()
	run(n, 0.2, env, c)
	assert_bool(n.get_load(&"suit_heater").protection.blown).is_true()


func test_motor_inrush_then_run_current_and_seized_motor_blows_fuse() -> void:
	var motor: DcLoadData = load_r(&"gear_motor", &"main", 0.0, DcLoadData.Kind.MOTOR)
	motor.stall_a = 400.0
	motor.run_a = 60.0
	motor.spin_up_s = 0.5
	motor.protection = protection(100.0)
	motor.protection.i2t_factor = 30.0
	var gen: DcSourceData = generator(&"gen", &"main", &"rpm/0")
	gen.r_internal_ohm = 0.005
	var n: DcNetwork = make([bus(&"main")], [gen], [motor])
	var env: SystemEnv = SystemEnv.new()
	var c: SystemControls = SystemControls.new()
	env.drives[&"rpm/0"] = 2000.0
	n.source(&"gen").relay_closed = true
	n.step(DT, env, c)
	var inrush: float = n.get_load(&"gear_motor").current
	assert_float(inrush).is_greater(200.0)
	run(n, 3.0, env, c)
	var m: DcLoad = n.get_load(&"gear_motor")
	assert_float(m.current).is_between(40.0, 80.0)
	assert_float(m.speed).is_between(0.8, 1.15)
	assert_float(env.drive(&"elec/gear_motor")).is_equal_approx(m.speed, 1e-9)
	m.add_fault(SystemFault.make(SystemFault.Kind.SEIZED))
	run(n, 4.0, env, c)
	assert_bool(m.protection.blown).is_true()


func test_constant_power_load_drops_out_at_low_voltage() -> void:
	var radio: DcLoadData = load_r(&"dynamotor", &"main", 500.0, DcLoadData.Kind.CONSTANT_POWER)
	radio.dropout_v = 20.0
	var n: DcNetwork = make([bus(&"main")], [battery(&"bat", &"main")], [radio])
	var env: SystemEnv = SystemEnv.new()
	var c: SystemControls = SystemControls.new()
	run(n, 0.5, env, c)
	var v: float = n.bus(&"main").voltage
	assert_float(n.get_load(&"dynamotor").current * v).is_equal_approx(500.0, 15.0)
	n.source(&"bat").charge = 0.0
	n.source(&"bat").add_fault(SystemFault.make(SystemFault.Kind.DEGRADED, 0.8))
	run(n, 0.5, env, c)
	assert_float(n.get_load(&"dynamotor").current).is_less(0.5)


func test_open_link_isolates_bus_and_switch_controls_load() -> void:
	var link: DcLinkData = DcLinkData.new()
	link.id = &"tie"
	link.from = &"main"
	link.to = &"turret"
	link.r_ohm = 0.003
	var lamp: DcLoadData = load_r(&"lamp", &"turret", 100.0)
	lamp.control = &"lamp_sw"
	var n: DcNetwork = make([bus(&"main"), bus(&"turret")], [battery(&"bat", &"main")], [lamp], [link])
	var env: SystemEnv = SystemEnv.new()
	var c: SystemControls = SystemControls.new()
	run(n, 0.1, env, c)
	assert_float(n.bus(&"turret").voltage).is_greater(24.0)
	assert_float(n.get_load(&"lamp").current).is_greater(3.0)
	c.set_value(&"lamp_sw", 0.0)
	run(n, 0.1, env, c)
	assert_float(n.get_load(&"lamp").current).is_equal(0.0)
	c.set_value(&"lamp_sw", 1.0)
	n.element(&"tie").add_fault(SystemFault.make(SystemFault.Kind.OPEN))
	run(n, 0.1, env, c)
	assert_float(n.bus(&"turret").voltage).is_less(0.01)


func test_battery_discharges_by_amp_hours_and_cold_reduces_capacity() -> void:
	var n: DcNetwork = make([bus(&"main")], [battery(&"bat", &"main")], [load_r(&"heat", &"main", 680.0)])
	var env: SystemEnv = SystemEnv.new()
	var c: SystemControls = SystemControls.new()
	for i: int in 600:
		n.step(1.0, env, c)  # 10 min po 1 s (bez stanów szybkich)
	var warm: float = n.source(&"bat").charge
	# ok. 24 A przez 10 min = 4 Ah z 34 Ah.
	assert_float(warm).is_between(0.83, 0.92)
	var n2: DcNetwork = make([bus(&"main")], [battery(&"bat", &"main")], [load_r(&"heat", &"main", 680.0)])
	env.ambient_c = -30.0
	for i: int in 600:
		n2.step(1.0, env, c)
	assert_float(n2.source(&"bat").charge).is_less(warm - 0.03)


func test_energy_balance_holds() -> void:
	var link: DcLinkData = DcLinkData.new()
	link.id = &"tie"
	link.from = &"a"
	link.to = &"b"
	link.r_ohm = 0.01
	var motor: DcLoadData = load_r(&"m", &"b", 0.0, DcLoadData.Kind.MOTOR)
	var n: DcNetwork = make([bus(&"a"), bus(&"b")], [battery(&"bat", &"a"), generator(&"g", &"b", &"rpm/1")],
		[load_r(&"r", &"a", 300.0), load_r(&"cp", &"b", 400.0, DcLoadData.Kind.CONSTANT_POWER), motor], [link])
	var env: SystemEnv = SystemEnv.new()
	env.drives[&"rpm/1"] = 1800.0
	var c: SystemControls = SystemControls.new()
	for i: int in 240:
		n.step(DT, env, c)
		var p: Vector2 = n.power_balance(env)
		assert_float(p.x).is_equal_approx(p.y, maxf(absf(p.x) * 1e-6, 1e-6))
