## Tlen B-17F (S6): niezależne grupy butli, regulatory na żądanie
## i ciągłego przepływu, oddech i niedotlenienie załogi, zamarzanie maski,
## butla przenośna.
extends GdUnitTestSuite

const TESTBOX: String = "res://data/aircraft/testbox/aircraft.tres"
const DT: float = 1.0 / 120.0
const FT: float = 0.3048


static func p_kpa(alt_ft: float) -> float:
	return ISA.pressure(alt_ft * FT) / 1000.0


static func t_c(alt_ft: float) -> float:
	return ISA.temperature(alt_ft * FT) - 273.15


## Ile sekund do utraty przytomności bez tlenu (-1: nie traci).
static func tuc(alt_ft: float, exertion: float = 0.0, limit_s: float = 900.0) -> float:
	var c: CrewOxygen = CrewOxygen.new()
	c.exertion = exertion
	var t: float = 0.0
	while t < limit_s:
		c.step(0.2, p_kpa(alt_ft), 15.0, 0.0, false, true, false)
		t += 0.2
		if not c.conscious:
			return t
	return -1.0


func _fm(alt_m: float) -> FlightModel:
	var fm: FlightModel = FlightModel.new(load(TESTBOX) as AircraftData)
	fm.reset_level(alt_m, 85.0)
	return fm


static func run(fm: FlightModel, seconds: float) -> void:
	var alt: float = fm.state.position.y
	for i: int in int(seconds / DT):
		fm.step(DT)
		fm.state.position.y = alt


func test_time_of_useful_consciousness_without_oxygen() -> void:
	var t25: float = tuc(25000.0)
	var t35: float = tuc(35000.0)
	var t25_work: float = tuc(25000.0, 1.0)
	var c: CrewOxygen = CrewOxygen.new()
	for i: int in 3000:
		c.step(0.2, p_kpa(10000.0), 15.0, 0.0, false, true, false)
	print("bez tlenu: 25 000 ft %.0f s (wysiłek %.0f s), 35 000 ft %.0f s; 10 000 ft SpO2 %.0f%%" % [t25, t25_work, t35, c.spo2 * 100.0])
	assert_float(t25).is_between(150.0, 300.0)
	assert_float(t25_work).is_less(t25 * 0.6)
	assert_float(t35).is_between(25.0, 90.0)
	assert_float(c.spo2).is_between(0.90, 0.97)
	assert_bool(c.conscious).is_true()


func test_demand_regulator_automix_and_continuous_flow() -> void:
	var p: float = p_kpa(25000.0)
	var dem: CrewOxygen = CrewOxygen.new()
	var pure: CrewOxygen = CrewOxygen.new()
	var cont: CrewOxygen = CrewOxygen.new()
	cont.regulator = CrewOxygen.Regulator.CONTINUOUS
	cont.continuous_setting_ft = 25000.0
	var d1: float = 0.0
	var d2: float = 0.0
	var d3: float = 0.0
	for i: int in 1500:
		d1 = dem.step(0.2, p, -35.0, 400.0, true, true, false)
		d2 = pure.step(0.2, p, -35.0, 400.0, true, false, false)
		d3 = cont.step(0.2, p, -35.0, 400.0, true, true, false)
	print("25 000 ft, spoczynek: AUTO-MIX %.2f, 100%% %.2f, ciągły %.2f L/min; SpO2 %.0f/%.0f/%.0f%%" % [
			d1 * 60.0, d2 * 60.0, d3 * 60.0, dem.spo2 * 100.0, pure.spo2 * 100.0, cont.spo2 * 100.0])
	assert_float(dem.spo2).is_greater(0.93)
	assert_float(cont.spo2).is_greater(0.90)
	assert_float(d2).is_greater(d1 * 1.3)
	assert_float(d3).is_greater(d1)
	# Przy wysiłku ciągły przepływ nie nadąża za oddechem (więcej powietrza we wdechu).
	var rest: float = cont.spo2
	cont.exertion = 1.0
	for i: int in 1500:
		cont.step(0.2, p, -35.0, 400.0, true, true, false)
	assert_float(cont.spo2).is_less(rest - 0.03)


func test_crew_breathes_from_system_and_supply_lasts_hours() -> void:
	var fm: FlightModel = _fm(25000.0 * FT)
	var net: FluidNetwork = fm.systems.fluid(&"oxy")
	var before: float = net.total_fluid()
	run(fm, 120.0)
	var used_l_s: float = (before - net.total_fluid()) / 120.0
	var hours: float = before / used_l_s / 3600.0
	var min_spo2: float = 1.0
	for c: CrewOxygen in fm.oxygen.crew:
		min_spo2 = minf(min_spo2, c.spo2)
	print("10 osób na 25 000 ft: %.1f L/min tlenu, zapas na %.1f h, min SpO2 %.0f%%, pilot %.0f psi" % [
			used_l_s * 60.0, hours, min_spo2 * 100.0, fm.systems.get_value(&"oxy_psi/pilot")])
	assert_float(min_spo2).is_greater(0.93)
	assert_float(hours).is_between(4.0, 12.0)
	assert_float(fm.systems.get_value(&"oxy_psi/pilot")).is_between(380.0, 420.0)
	# Mrugacz przepływu pilota miga z oddechem.
	var seen: Dictionary = {}
	for i: int in 40:
		run(fm, 0.25)
		seen[fm.systems.get_value(&"oxy_flow/pilot")] = true
	assert_bool(seen.has(1.0) and seen.has(0.0)).is_true()


func test_hit_cylinder_group_only_starves_its_stations() -> void:
	var fm: FlightModel = _fm(25000.0 * FT)
	run(fm, 5.0)
	fm.systems.inject_fault(&"oxy/cylinders_aft", SystemFault.make(SystemFault.Kind.LEAK, 30.0))
	var t_empty: float = -1.0
	for k: int in 240:
		run(fm, 1.0)
		if t_empty < 0.0 and fm.systems.get_value(&"oxy_psi/tail") < 30.0:
			t_empty = k + 1.0
	var tail: CrewOxygen = fm.oxygen.member(&"tail")
	var pilot: CrewOxygen = fm.oxygen.member(&"pilot")
	var events: Array[Dictionary] = fm.systems.take_events()
	print("przestrzał grupy tylnej: pusto po %.0f s; ogon SpO2 %.0f%% przytomny %s; pilot %.0f psi, SpO2 %.0f%%" % [
			t_empty, tail.spo2 * 100.0, tail.conscious, fm.systems.get_value(&"oxy_psi/pilot"), pilot.spo2 * 100.0])
	assert_bool(events.any(func(ev: Dictionary) -> bool: return ev["type"] == &"leak_started" and ev["fluid"] == &"oxygen")).is_true()
	assert_float(t_empty).is_between(10.0, 120.0)
	assert_bool(tail.conscious).is_false()
	assert_float(fm.systems.get_value(&"oxy_psi/pilot")).is_greater(350.0)
	assert_float(pilot.spo2).is_greater(0.93)


func test_mask_freezes_in_cold_and_clearing_it_restores_oxygen() -> void:
	var c: CrewOxygen = CrewOxygen.new()
	c.exertion = 0.3
	var p: float = p_kpa(25000.0)
	var t_frozen: float = -1.0
	for i: int in int(7200.0 / 0.5):
		c.step(0.5, p, -40.0, 400.0, true, true, false)
		if t_frozen < 0.0 and c.spo2 < 0.85:
			t_frozen = i * 0.5
	print("maska zamarza przy -40 °C: SpO2 < 85%% po %.0f min, lód %.2f" % [t_frozen / 60.0, c.mask_ice])
	assert_float(t_frozen).is_between(20.0 * 60.0, 90.0 * 60.0)
	c.clear_mask()
	for i: int in 300:
		c.step(0.5, p, -40.0, 400.0, true, true, false)
	assert_float(c.spo2).is_greater(0.93)


func test_portable_bottle_lasts_minutes_and_refills_from_station() -> void:
	var fm: FlightModel = _fm(25000.0 * FT)
	run(fm, 2.0)
	var c: CrewOxygen = fm.oxygen.member(&"waist_L")
	c.on_portable = true
	c.exertion = 0.6
	var t_empty: float = -1.0
	for k: int in 1200:
		run(fm, 1.0)
		if c.portable_l <= 0.0:
			t_empty = k + 1.0
			break
	print("butla przenośna przy wysiłku na 25 000 ft: %.1f min" % (t_empty / 60.0))
	assert_float(t_empty).is_between(4.0 * 60.0, 15.0 * 60.0)
	c.on_portable = false
	c.exertion = 0.0
	fm.systems.controls.set_value(&"oxy/waist_L/refill", 1.0)
	run(fm, 40.0)
	assert_float(c.portable_l).is_equal_approx(CrewOxygen.PORTABLE_L, 0.01)
