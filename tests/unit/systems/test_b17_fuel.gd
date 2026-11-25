## Instalacja paliwowa samolotu testowego (B-17F) podpięta do FlightModel:
## ciśnienie paliwa, zawory odcinające, korek parowy, samouszczelnianie,
## przelewanie, Tokyo tanks, masa paliwa.
extends GdUnitTestSuite

const TESTBOX: String = "res://data/aircraft/testbox/aircraft.tres"
const DT: float = 1.0 / 120.0


func _fm() -> FlightModel:
	return FlightModel.new(load(TESTBOX) as AircraftData)


static func run(fm: FlightModel, seconds: float) -> void:
	for i: int in int(seconds / DT):
		fm.step(DT)


static func cruise(fm: FlightModel, throttle: float = 0.7) -> void:
	for c: EngineControls in fm.controls.engines:
		c.throttle = throttle


static func fuel(fm: FlightModel) -> FluidNetwork:
	return fm.systems.fluid(&"fuel")


func test_engine_pumps_hold_fuel_pressure_and_mass_follows_consumption() -> void:
	var fm: FlightModel = _fm()
	fm.reset_level(3000.0, 75.0)
	cruise(fm)
	var net: FluidNetwork = fuel(fm)
	var start_l: float = net.total_fluid()
	run(fm, 20.0)
	for i: int in 4:
		var psi: float = fm.systems.get_value(StringName("fuel_psi/%d" % i))
		assert_float(psi).is_between(13.0, 19.0)
		assert_float(fm.engines[i].fuel_supply).is_greater(0.99)
	var used: float = start_l - net.total_fluid()
	assert_float(used).is_equal_approx(net.consumed_l, 1e-6)
	assert_float(used).is_between(1.0, 20.0)
	# Masa: MassModel czyta zbiorniki z instalacji.
	var tank_sum: float = 0.0
	for l: float in fm.mass_model.fuel_l:
		tank_sum += l
	var lines: float = 0.0
	for nd: FluidNode in net.nodes:
		if nd.d.kind != FluidNodeData.Kind.TANK:
			lines += nd.fluid_l
	assert_float(tank_sum + lines).is_equal_approx(net.total_fluid(), 0.01)


func test_closed_shutoff_valve_starves_engine() -> void:
	var fm: FlightModel = _fm()
	fm.reset_level(3000.0, 75.0)
	cruise(fm)
	run(fm, 3.0)
	fm.systems.controls.set_value(&"fuel/shutoff_3", 0.0)
	var t: float = 0.0
	while fm.engines[2].running and t < 120.0:
		fm.step(DT)
		t += DT
	print("silnik #3 bez paliwa zgasł po %.1f s" % t)
	assert_bool(fm.engines[2].running).is_false()
	# Paliwo z przewodów za zaworem starcza na kilka-kilkanaście sekund.
	assert_float(t).is_between(5.0, 60.0)
	assert_float(fm.systems.get_value(&"fuel_psi/2")).is_less(3.0)
	assert_bool(fm.engines[1].running).is_true()


func test_shutoff_valve_does_not_move_without_power() -> void:
	var fm: FlightModel = _fm()
	fm.reset_level(3000.0, 75.0)
	run(fm, 1.0)
	(fm.systems.element(&"elec/fuel_shutoff_1") as DcLoad).add_fault(SystemFault.make(SystemFault.Kind.OPEN))
	run(fm, 0.2)  # instalacja elektryczna liczy się co 50 ms
	fm.systems.controls.set_value(&"fuel/shutoff_1", 0.0)
	run(fm, 6.0)
	assert_float(fuel(fm).link(&"shutoff_1").open).is_equal(1.0)


func test_vapor_lock_at_altitude_with_warm_fuel_needs_boosters() -> void:
	var fm: FlightModel = _fm()
	fm.reset_level(9000.0, 85.0)
	cruise(fm, 1.0)
	var net: FluidNetwork = fuel(fm)
	for nd: FluidNode in net.nodes:
		nd.temperature_c = 35.0  # szybkie wznoszenie w lecie: paliwo jeszcze ciepłe
	# Paliwo w przewodach wystarcza na chwilę, potem w przewodzie skrzydła
	# powstaje pęcherz pary i pompa silnikowa łapie parę.
	var supply_off: float = 1.0
	for i: int in int(40.0 / DT):
		fm.step(DT)
		fm.state.position.y = 9000.0  # trzymamy wysokość (test instalacji, nie pilotażu)
		supply_off = minf(supply_off, fm.engines[1].fuel_supply)
	print("9000 m, ciepłe paliwo, bez boostera: najmniejszy dopływ %.2f, outlet %.2f" % [supply_off, net.node(&"outlet_2").fill()])
	assert_float(supply_off).is_less(0.6)
	fm = _fm()
	fm.reset_level(9000.0, 85.0)
	cruise(fm, 1.0)
	net = fuel(fm)
	for nd: FluidNode in net.nodes:
		nd.temperature_c = 35.0
	for n: int in range(1, 5):
		fm.systems.controls.set_value(StringName("fuel/booster_%d" % n), 1.0)
	var supply_on: float = 1.0
	for i: int in int(40.0 / DT):
		fm.step(DT)
		fm.state.position.y = 9000.0
		if i * DT > 3.0:  # po rozpędzeniu boosterów
			supply_on = minf(supply_on, fm.engines[1].fuel_supply)
	assert_float(supply_on).is_greater(0.9)
	print("z boosterem: %.1f psi, dopływ %.2f" % [fm.systems.get_value(&"fuel_psi/1"), fm.engines[1].fuel_supply])
	assert_float(fm.engines[1].fuel_supply).is_greater(0.98)
	assert_float(fm.systems.get_value(&"fuel_psi/1")).is_greater(12.0)


func test_self_sealing_tank_closes_small_hole_but_not_large_one() -> void:
	var fm: FlightModel = _fm()
	fm.reset_level(3000.0, 75.0)
	run(fm, 1.0)
	var net: FluidNetwork = fuel(fm)
	fm.systems.take_events()
	net.node(&"main_2").add_fault(SystemFault.make(SystemFault.Kind.LEAK, 60.0, 0.1))  # przestrzelina 12,7 mm
	net.node(&"main_3").add_fault(SystemFault.make(SystemFault.Kind.LEAK, 900.0, 0.1))  # odłamek 20 mm HE
	run(fm, 90.0)
	var small: float = net.node(&"main_2").leak_l_s
	var large: float = net.node(&"main_3").leak_l_s
	print("po 90 s: mała dziura %.4f L/s, duża %.3f L/s, stracono %.0f L" % [small, large, net.lost_l])
	assert_float(small).is_less(0.0008)
	assert_float(large).is_greater(0.3)
	var kinds: Dictionary = {}
	for ev: Dictionary in fm.systems.take_events():
		kinds[[ev["element"], ev["type"]]] = ev
		assert_str(String(ev["fluid"])).is_equal("fuel")
	assert_bool(kinds.has([&"fuel/main_2", &"leak_started"])).is_true()
	assert_bool(kinds.has([&"fuel/main_2", &"leak_stopped"])).is_true()
	assert_bool(kinds.has([&"fuel/main_3", &"leak_started"])).is_true()
	assert_bool(kinds.has([&"fuel/main_3", &"leak_stopped"])).is_false()


func test_engineer_transfers_fuel_between_tanks() -> void:
	var fm: FlightModel = _fm()
	fm.reset_level(3000.0, 75.0)
	var net: FluidNetwork = fuel(fm)
	net.node(&"main_2").fluid_l = 600.0
	var sc: SystemControls = fm.systems.controls
	sc.set_value(&"fuel/xfer_from_1", 1.0)
	sc.set_value(&"fuel/xfer_to_2", 1.0)
	run(fm, 3.0)
	var t1: float = net.node(&"main_1").fluid_l
	var t2: float = net.node(&"main_2").fluid_l
	run(fm, 30.0)  # zawory otwarte, pompa wyłączona: prawie nic nie płynie
	assert_float(net.node(&"main_2").fluid_l - t2).is_less(5.0)
	sc.set_value(&"fuel/transfer_pump", 1.0)
	run(fm, 60.0)
	var moved: float = net.node(&"main_2").fluid_l - t2
	print("przelew 60 s: %.0f L (%.1f gal/min)" % [moved, moved / 3.785])
	assert_float(moved).is_greater(40.0)
	assert_float(t1 - net.node(&"main_1").fluid_l).is_greater(moved)  # plus zużycie silnika #1
	# Pompa ręczna działa bez prądu, wolniej.
	sc.set_value(&"fuel/transfer_pump", 0.0)
	fm.systems.env.drives[&"hand/fuel_transfer"] = 1.0
	var t2b: float = net.node(&"main_2").fluid_l
	run(fm, 30.0)
	var hand: float = net.node(&"main_2").fluid_l - t2b
	assert_float(hand).is_greater(5.0)
	assert_float(hand).is_less(moved / 2.0)


func test_tokyo_tanks_drain_into_outer_tank_without_overflow() -> void:
	var fm: FlightModel = _fm()
	fm.reset_level(3000.0, 75.0)
	cruise(fm)
	var net: FluidNetwork = fuel(fm)
	net.node(&"tokyo_L").fluid_l = 1000.0
	net.node(&"main_1").fluid_l = net.node(&"main_1").d.volume_l * 0.5
	var total: float = net.total_fluid()
	run(fm, 120.0)
	# Grawitacyjnie (wznios skrzydła): wolno, tym wolniej, im pełniejszy #1.
	print("Tokyo L -> #1 w 120 s: %.0f L" % (1000.0 - net.node(&"tokyo_L").fluid_l))
	assert_float(net.node(&"tokyo_L").fluid_l).is_less(1000.0 - 50.0)
	# Pełny #1 przy pełnych Tokyo: nie przelewa się za burtę.
	net.node(&"main_1").fluid_l = net.node(&"main_1").d.volume_l * 0.999
	net.node(&"tokyo_L").fluid_l = net.node(&"tokyo_L").d.volume_l
	total = net.total_fluid()
	var consumed0: float = net.consumed_l
	run(fm, 60.0)
	assert_float(net.node(&"main_1").fill()).is_less_equal(1.002)
	assert_float(net.lost_l).is_less(0.01)
	assert_float(total - net.total_fluid()).is_equal_approx(net.consumed_l - consumed0, 0.01)
	# Zawór Tokyo zamknięty: nic nie spływa.
	fm.systems.controls.set_value(&"fuel/tokyo_L", 0.0)
	run(fm, 1.0)
	var tl: float = net.node(&"tokyo_L").fluid_l
	run(fm, 30.0)
	assert_float(net.node(&"tokyo_L").fluid_l).is_equal_approx(tl, 0.01)


func test_fuel_gauge_selector_and_power() -> void:
	var fm: FlightModel = _fm()
	fm.reset_level(3000.0, 75.0)
	var net: FluidNetwork = fuel(fm)
	net.node(&"main_3").fluid_l = 800.0
	fm.systems.controls.set_value(&"fuel/gauge_select", 2.0)
	run(fm, 6.0)
	assert_float(fm.systems.get_value(&"fuel_qty_gal")).is_equal_approx(net.node(&"main_3").fluid_l / 3.785411784, 2.0)
	for k: String in ["elec/battery_L", "elec/battery_R", "elec/gen_1", "elec/gen_2", "elec/gen_3", "elec/gen_4"]:
		fm.systems.controls.set_value(StringName(k), 0.0)
	run(fm, 8.0)
	assert_float(fm.systems.get_value(&"fuel_qty_gal")).is_less(5.0)
