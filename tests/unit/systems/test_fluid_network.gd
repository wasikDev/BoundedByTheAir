## Sieć płynowa: hydrostatyka, pompy, zawory, wycieki, akumulator, gaz,
## bilans masy i odporność na dowolne usterki.
extends GdUnitTestSuite

const DT: float = 1.0 / 120.0


static func node(id: StringName, kind: FluidNodeData.Kind, vol: float, fill: float, pos: Vector3 = Vector3.ZERO) -> FluidNodeData:
	var n: FluidNodeData = FluidNodeData.new()
	n.id = id
	n.kind = kind
	n.volume_l = vol
	n.initial_fill = fill
	n.position = pos
	return n


static func link(id: StringName, kind: FluidLinkData.Kind, from: StringName, to: StringName, g: float) -> FluidLinkData:
	var l: FluidLinkData = FluidLinkData.new()
	l.id = id
	l.kind = kind
	l.from = from
	l.to = to
	l.conductance = g
	return l


static func net(nodes: Array[FluidNodeData], links: Array[FluidLinkData], density: float = 0.72) -> FluidNetwork:
	var d: FluidNetworkData = FluidNetworkData.new()
	d.id = &"test"
	d.source = "test"
	d.density_kg_l = density
	d.nodes = nodes
	d.links = links
	assert(d.validate().is_empty(), str(d.validate()))
	return FluidNetwork.new(d)


static func run(n: FluidNetwork, seconds: float, env: SystemEnv = null, controls: SystemControls = null) -> void:
	var e: SystemEnv = env if env != null else SystemEnv.new()
	var c: SystemControls = controls if controls != null else SystemControls.new()
	for i: int in int(seconds / DT):
		n.step(DT, e, c)


func test_tanks_level_out_by_gravity_and_conserve_mass() -> void:
	var a: FluidNodeData = node(&"a", FluidNodeData.Kind.TANK, 400.0, 1.0, Vector3(0, 0.5, 0))
	var b: FluidNodeData = node(&"b", FluidNodeData.Kind.TANK, 400.0, 0.0, Vector3(0, 0.5, 2))
	var n: FluidNetwork = net([a, b], [link(&"p", FluidLinkData.Kind.PIPE, &"a", &"b", 2.0)])
	var total: float = n.total_fluid()
	run(n, 120.0)
	assert_float(n.node(&"a").fill()).is_equal_approx(0.5, 0.02)
	assert_float(n.node(&"b").fill()).is_equal_approx(0.5, 0.02)
	assert_float(n.total_fluid()).is_equal_approx(total, 1e-6)


func test_pump_against_relief_valve_holds_pressure_and_feeds_consumer() -> void:
	var tank: FluidNodeData = node(&"tank", FluidNodeData.Kind.TANK, 500.0, 0.8)
	var line: FluidNodeData = node(&"carb", FluidNodeData.Kind.LINE, 0.5, 1.0)
	var pump: FluidLinkData = link(&"pump", FluidLinkData.Kind.PUMP, &"tank", &"carb", 0.002)
	pump.head_kpa = 300.0
	var relief: FluidLinkData = link(&"relief", FluidLinkData.Kind.RELIEF, &"carb", &"tank", 0.5)
	relief.cracking_kpa = 110.0  # ok. 16 psi
	var n: FluidNetwork = net([tank, line], [pump, relief])
	n.set_demand(&"carb", 0.06)  # ok. 57 gal/h
	var total: float = n.total_fluid()
	run(n, 10.0)
	assert_float(n.node(&"carb").pressure_kpa).is_between(105.0, 125.0)
	assert_float(n.get_delivered(&"carb")).is_equal_approx(0.06, 1e-6)
	assert_float(n.total_fluid() + n.consumed_l).is_equal_approx(total, 1e-6)
	# Pompa stoi (silnik zatrzymany): ciśnienie znika, odbiornik nie dostaje paliwa.
	var c: SystemControls = SystemControls.new()
	pump.control = &"pump_on"
	c.set_value(&"pump_on", 0.0)
	run(n, 20.0, null, c)
	assert_float(n.node(&"carb").pressure_kpa).is_less(1.0)
	assert_float(n.get_delivered(&"carb")).is_less(0.001)


func test_engine_driven_pump_follows_rpm() -> void:
	var tank: FluidNodeData = node(&"tank", FluidNodeData.Kind.TANK, 500.0, 0.8)
	var line: FluidNodeData = node(&"line", FluidNodeData.Kind.LINE, 0.5, 1.0)
	var pump: FluidLinkData = link(&"pump", FluidLinkData.Kind.PUMP, &"tank", &"line", 0.02)
	pump.head_kpa = 400.0
	pump.drive = &"rpm/0"
	pump.drive_full = 2000.0
	var relief: FluidLinkData = link(&"ret", FluidLinkData.Kind.PIPE, &"line", &"tank", 0.05)
	var n: FluidNetwork = net([tank, line], [pump, relief])
	var env: SystemEnv = SystemEnv.new()
	env.drives[&"rpm/0"] = 2000.0
	run(n, 3.0, env)
	var p_full: float = n.node(&"line").pressure_kpa
	env.drives[&"rpm/0"] = 1000.0
	run(n, 3.0, env)
	assert_float(n.node(&"line").pressure_kpa).is_less(p_full * 0.5)


func test_leak_drains_tank_only_below_hole_height() -> void:
	var a: FluidNodeData = node(&"a", FluidNodeData.Kind.TANK, 1000.0, 0.5)
	var n: FluidNetwork = net([a], [])
	n.node(&"a").add_fault(SystemFault.make(SystemFault.Kind.LEAK, 50.0, 0.8))
	run(n, 10.0)
	assert_float(n.lost_l).is_equal(0.0)
	n.node(&"a").add_fault(SystemFault.make(SystemFault.Kind.LEAK, 50.0, 0.1))
	run(n, 10.0)
	# 50 mm² przy słupie ok. 0,2 m: rzędu 0,05 L/s.
	assert_float(n.lost_l).is_between(0.2, 1.5)
	assert_float(n.node(&"a").fill()).is_less(0.5)
	assert_float(n.total_fluid() + n.lost_l).is_equal_approx(500.0, 1e-6)


func test_negative_g_uncovers_tank_outlet() -> void:
	var tank: FluidNodeData = node(&"tank", FluidNodeData.Kind.TANK, 500.0, 0.3)
	var line: FluidNodeData = node(&"carb", FluidNodeData.Kind.LINE, 0.3, 1.0)
	var pump: FluidLinkData = link(&"pump", FluidLinkData.Kind.PUMP, &"tank", &"carb", 0.02)
	pump.head_kpa = 200.0
	var n: FluidNetwork = net([tank, line], [pump])
	n.set_demand(&"carb", 0.05)
	var env: SystemEnv = SystemEnv.new()
	run(n, 2.0, env)
	assert_float(n.get_delivered(&"carb")).is_equal_approx(0.05, 1e-6)
	env.g_eff = Vector3(0.0, 4.0, 0.0)  # ujemne g
	run(n, 10.0, env)
	assert_float(n.get_delivered(&"carb")).is_less(0.001)


func test_valve_travel_needs_power() -> void:
	var a: FluidNodeData = node(&"a", FluidNodeData.Kind.TANK, 100.0, 1.0)
	var b: FluidNodeData = node(&"b", FluidNodeData.Kind.TANK, 100.0, 0.0)
	var v: FluidLinkData = link(&"valve", FluidLinkData.Kind.VALVE, &"a", &"b", 1.0)
	v.control = &"valve"
	v.drive = &"elec/valve_motor"
	v.travel_time_s = 4.0
	var n: FluidNetwork = net([a, b], [v])
	var env: SystemEnv = SystemEnv.new()
	var c: SystemControls = SystemControls.new()
	c.set_value(&"valve", 0.0)
	env.drives[&"elec/valve_motor"] = 0.0
	run(n, 1.0, env, c)
	assert_float(n.link(&"valve").open).is_equal(1.0)  # bez prądu stoi otwarty
	env.drives[&"elec/valve_motor"] = 1.0
	run(n, 2.0, env, c)
	assert_float(n.link(&"valve").open).is_equal_approx(0.5, 0.02)
	run(n, 3.0, env, c)
	assert_float(n.link(&"valve").open).is_equal(0.0)
	n.link(&"valve").add_fault(SystemFault.make(SystemFault.Kind.STUCK, 0.0))
	c.set_value(&"valve", 1.0)
	run(n, 5.0, env, c)
	assert_float(n.link(&"valve").open).is_equal(0.0)


func test_accumulator_holds_pressure_and_check_valve_blocks_backflow() -> void:
	var res: FluidNodeData = node(&"res", FluidNodeData.Kind.TANK, 10.0, 0.8)
	var acc: FluidNodeData = node(&"acc", FluidNodeData.Kind.ACCUMULATOR, 4.0, 0.0)
	acc.precharge_kpa = 2400.0
	var pump: FluidLinkData = link(&"pump", FluidLinkData.Kind.PUMP, &"res", &"acc", 0.0005)
	pump.head_kpa = 6500.0
	pump.control = &"pump"
	var brake: FluidLinkData = link(&"brake", FluidLinkData.Kind.VALVE, &"acc", &"res", 0.01)
	brake.control = &"brake"
	brake.normally_open = false
	var n: FluidNetwork = net([res, acc], [pump, brake], 0.85)
	var c: SystemControls = SystemControls.new()
	c.set_value(&"pump", 1.0)
	run(n, 30.0, null, c)
	var p_charged: float = n.node(&"acc").pressure_kpa
	assert_float(p_charged).is_greater(4500.0)
	c.set_value(&"pump", 0.0)
	run(n, 10.0, null, c)
	# Zawór zwrotny pompy: ciśnienie zostaje.
	assert_float(n.node(&"acc").pressure_kpa).is_equal_approx(p_charged, p_charged * 0.01)
	# Kilka hamowań bez pompy wyczerpuje akumulator.
	for i: int in 6:
		c.set_value(&"brake", 1.0)
		run(n, 1.0, null, c)
		c.set_value(&"brake", 0.0)
		run(n, 0.5, null, c)
	assert_float(n.node(&"acc").pressure_kpa).is_less(2400.0)


func test_oxygen_bottle_regulator_and_leak() -> void:
	var bottle: FluidNodeData = node(&"bottle", FluidNodeData.Kind.GAS, 10.0, 28.0)  # ok. 2800 kPa
	var mask: FluidNodeData = node(&"mask", FluidNodeData.Kind.GAS, 0.5, 1.0)
	var reg: FluidLinkData = link(&"reg", FluidLinkData.Kind.REGULATOR, &"bottle", &"mask", 0.5)
	reg.set_kpa = 2.0
	reg.band_kpa = 1.0
	var n: FluidNetwork = net([bottle, mask], [reg], 0.001429)
	n.set_demand(&"mask", 0.2)  # oddech ok. 12 L/min tlenu
	var env: SystemEnv = SystemEnv.new()
	env.ambient_kpa = 37.6  # ok. 25 000 ft
	run(n, 5.0, env)
	var p0: float = n.node(&"bottle").pressure_kpa
	assert_float(n.get_delivered(&"mask")).is_equal_approx(0.2, 1e-6)
	assert_float(n.node(&"mask").pressure_kpa).is_between(0.0, 3.0)
	n.node(&"bottle").add_fault(SystemFault.make(SystemFault.Kind.LEAK, 3.0))
	run(n, 20.0, env)
	assert_float(n.node(&"bottle").pressure_kpa).is_less(p0 * 0.8)


func test_random_faults_never_produce_nan() -> void:
	var rng: RandomNumberGenerator = RandomNumberGenerator.new()
	rng.seed = 1943
	for trial: int in 20:
		var tank: FluidNodeData = node(&"tank", FluidNodeData.Kind.TANK, 500.0, rng.randf())
		var line: FluidNodeData = node(&"line", FluidNodeData.Kind.LINE, 0.5, rng.randf() * 1.5)
		var acc: FluidNodeData = node(&"acc", FluidNodeData.Kind.ACCUMULATOR, 3.0, rng.randf() * 0.5)
		acc.precharge_kpa = 1000.0
		var pump: FluidLinkData = link(&"pump", FluidLinkData.Kind.PUMP, &"tank", &"line", 0.01)
		pump.head_kpa = 500.0
		var chk: FluidLinkData = link(&"chk", FluidLinkData.Kind.CHECK, &"line", &"acc", 0.2)
		var ret: FluidLinkData = link(&"ret", FluidLinkData.Kind.RELIEF, &"line", &"tank", 0.3)
		ret.cracking_kpa = 300.0
		var vent: FluidLinkData = link(&"vent", FluidLinkData.Kind.VALVE, &"acc", &"ambient", 0.05)
		var n: FluidNetwork = net([tank, line, acc], [pump, chk, ret, vent])
		var start: float = n.total_fluid()
		var env: SystemEnv = SystemEnv.new()
		for s: int in 600:
			if s % 60 == 0:
				var el: SystemElement = [n.node(&"tank"), n.node(&"line"), n.node(&"acc"), n.link(&"pump"), n.link(&"chk")][rng.randi() % 5]
				el.add_fault(SystemFault.make(rng.randi() % 8 as SystemFault.Kind, rng.randf() * 20.0, rng.randf()))
				env.g_eff = Vector3(rng.randf_range(-5, 5), rng.randf_range(-25, 8), rng.randf_range(-5, 5))
			n.set_demand(&"line", rng.randf() * 0.1)
			n.step(DT, env, SystemControls.new())
		for nd: FluidNode in n.nodes:
			assert_bool(is_finite(nd.fluid_l) and is_finite(nd.pressure_kpa)).is_true()
			assert_float(nd.fluid_l).is_greater_equal(0.0)
		assert_float(n.total_fluid() + n.lost_l + n.consumed_l).is_equal_approx(start, 1e-6)
