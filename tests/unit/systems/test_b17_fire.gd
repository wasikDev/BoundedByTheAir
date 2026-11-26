## Ogień w strefach B-17F (S7): zapłon mgiełki od gorącej gondoli i łuku
## ze zwarcia, odcięcie paliwa, zdmuchnięcie w nurkowaniu, przepalenia,
## gaśnice CO2, wybuch par w pustawym zbiorniku, tlen przyspiesza ogień.
extends GdUnitTestSuite

const TESTBOX: String = "res://data/aircraft/testbox/aircraft.tres"
const DT: float = 1.0 / 120.0


func _fm(alt: float = 3000.0, tas: float = 75.0) -> FlightModel:
	var fm: FlightModel = FlightModel.new(load(TESTBOX) as AircraftData)
	fm.reset_level(alt, tas)
	return fm


## Krok na stałej wysokości; hold_speed > 0: stała prędkość (jak w nurkowaniu).
static func run(fm: FlightModel, seconds: float, hold_speed: float = 0.0) -> void:
	var alt: float = fm.state.position.y
	for i: int in int(seconds / DT):
		fm.step(DT)
		fm.state.position.y = alt
		if hold_speed > 0.0:
			fm.state.velocity = fm.state.velocity.normalized() * hold_speed


## Przebieg z próbkowaniem intensywności strefy co 0,5 s; zwraca maksimum.
static func run_watch(fm: FlightModel, zone: StringName, seconds: float, hold_speed: float = 0.0) -> float:
	var peak: float = 0.0
	for k: int in int(seconds / 0.5):
		run(fm, 0.5, hold_speed)
		peak = maxf(peak, fm.systems.fire.intensity(zone))
	return peak


func _leak_nacelle_3(fm: FlightModel) -> void:
	fm.systems.inject_fault(&"fuel/carb_3", SystemFault.make(SystemFault.Kind.LEAK, 6.0))


func test_fuel_leak_at_hot_nacelle_ignites_and_dies_after_fuel_cutoff() -> void:
	var fm: FlightModel = _fm()
	run(fm, 2.0)
	_leak_nacelle_3(fm)
	var t_fire: float = -1.0
	for k: int in 60:
		run(fm, 0.5)
		if fm.systems.fire.intensity(&"nacelle_3") > 0.0:
			t_fire = (k + 1) * 0.5
			break
	var peak: float = run_watch(fm, &"nacelle_3", 20.0)
	# Procedura: zawór odcinający paliwo, booster wyłączony, chorągiewka.
	fm.systems.controls.set_value(&"fuel/shutoff_3", 0.0)
	fm.systems.controls.set_value(&"fuel/booster_3", 0.0)
	fm.controls.engines[2].feather = true
	fm.controls.engines[2].ignition = false
	var t_out: float = -1.0
	for k: int in 240:
		run(fm, 0.5)
		if fm.systems.fire.intensity(&"nacelle_3") <= 0.0:
			t_out = (k + 1) * 0.5
			break
	var evs: Array[Dictionary] = fm.systems.take_events()
	print("gondola 3: zapłon po %.1f s, szczyt %.2f, zgaszony %.0f s po odcięciu paliwa" % [t_fire, peak, t_out])
	assert_float(t_fire).is_between(1.0, 15.0)
	assert_float(peak).is_greater(0.6)
	assert_float(t_out).is_between(2.0, 90.0)
	assert_bool(evs.any(func(ev: Dictionary) -> bool: return ev["type"] == &"fire_zone_changed" and ev["zone"] == &"nacelle_3")).is_true()


func test_high_speed_blows_out_a_small_fire() -> void:
	var slow: FlightModel = _fm(3000.0, 75.0)
	var fast: FlightModel = _fm(3000.0, 125.0)
	for fm: FlightModel in [slow, fast]:
		run(fm, 2.0)
		fm.systems.inject_fault(&"fuel/carb_3", SystemFault.make(SystemFault.Kind.LEAK, 3.5))
	var p_slow: float = run_watch(slow, &"nacelle_3", 30.0)
	var p_fast: float = run_watch(fast, &"nacelle_3", 30.0, 125.0)
	print("mały wyciek: ogień przy 75 m/s %.2f, przy 125 m/s %.2f" % [p_slow, p_fast])
	assert_float(p_slow).is_greater(0.5)
	assert_float(p_fast).is_less(0.3)


func test_long_fire_burns_through_wiring_and_lines() -> void:
	var fm: FlightModel = _fm()
	run(fm, 2.0)
	_leak_nacelle_3(fm)
	run(fm, 120.0)
	var evs: Array[Dictionary] = fm.systems.take_events()
	var burnt: Array = evs.filter(func(ev: Dictionary) -> bool: return ev["type"] == &"fire_burn_through")
	print("2 min pożaru gondoli 3: przepalone %s" % [burnt.map(func(ev: Dictionary) -> String: return String(ev["element"]))])
	assert_int(burnt.size()).is_greater_equal(3)


func test_engine_co2_knocks_fire_down_but_it_relights_while_fuel_flows() -> void:
	var fm: FlightModel = _fm()
	run(fm, 2.0)
	_leak_nacelle_3(fm)
	run(fm, 15.0)
	var f: FireZones = fm.systems.fire
	assert_float(f.intensity(&"nacelle_3")).is_greater(0.3)
	fm.systems.controls.set_value(&"fire/co2_3", 1.0)
	run(fm, 0.5)
	fm.systems.controls.set_value(&"fire/co2_3", 0.0)
	var after: float = f.intensity(&"nacelle_3")
	var relit: float = run_watch(fm, &"nacelle_3", 40.0)
	# Druga butla po odcięciu paliwa: ogień już nie wraca.
	fm.systems.controls.set_value(&"fuel/shutoff_3", 0.0)
	fm.systems.controls.set_value(&"fuel/booster_3", 0.0)
	run(fm, 6.0)
	fm.systems.controls.set_value(&"fire/co2_3", 1.0)
	run(fm, 0.5)
	fm.systems.controls.set_value(&"fire/co2_3", 0.0)
	var final_peak: float = run_watch(fm, &"nacelle_3", 40.0)
	print("CO2: po pierwszej butli %.2f, nawrót %.2f, po odcięciu i drugiej %.2f, butli zostało %d" % [after, relit, final_peak, f.engine_co2_left])
	assert_float(after).is_less(0.1)
	assert_float(relit).is_greater(0.3)
	assert_float(final_peak).is_less(0.15)
	assert_int(f.engine_co2_left).is_equal(0)


func test_incendiary_explodes_tank_full_of_vapor_but_not_full_tank() -> void:
	var fm: FlightModel = _fm()
	run(fm, 1.0)
	var tl: FluidNode = fm.systems.element(&"fuel/tokyo_L") as FluidNode
	var tr: FluidNode = fm.systems.element(&"fuel/tokyo_R") as FluidNode
	tl.fluid_l = tl.d.volume_l * 0.1
	tr.fluid_l = tr.d.volume_l * 0.95
	fm.systems.take_events()
	fm.systems.fire.ignite(tl.zone)
	fm.systems.fire.ignite(tr.zone)
	run(fm, 1.0)
	var evs: Array[Dictionary] = fm.systems.take_events()
	var boom: Array = evs.filter(func(ev: Dictionary) -> bool: return ev["type"] == &"tank_explosion")
	print("pocisk zapalający: wybuchy %s" % [boom.map(func(ev: Dictionary) -> String: return String(ev["element"]))])
	assert_int(boom.size()).is_equal(1)
	assert_str(String(boom[0]["element"])).is_equal("tokyo_L")
	assert_float(fm.systems.fire.intensity(tl.zone)).is_greater(0.5)


func test_electric_arc_ignites_fuel_mist_in_wing() -> void:
	var fm: FlightModel = _fm()
	run(fm, 1.0)
	fm.systems.inject_fault(&"elec/feeder_gen_2", SystemFault.make(SystemFault.Kind.SHORT, 0.05))
	fm.systems.controls.set_value(&"fuel/booster_2", 1.0)
	fm.systems.inject_fault(&"fuel/outlet_2", SystemFault.make(SystemFault.Kind.LEAK, 6.0))
	var peak: float = run_watch(fm, &"wing_L_inner", 20.0)
	var evs: Array[Dictionary] = fm.systems.take_events()
	print("łuk w skrzydle L + wyciek paliwa: ogień %.2f" % peak)
	assert_bool(evs.any(func(ev: Dictionary) -> bool: return ev["type"] == &"arc_started")).is_true()
	assert_float(peak).is_greater(0.3)


func test_oxygen_leak_feeds_cabin_fire() -> void:
	var times: Array[float] = []
	for o2: bool in [false, true]:
		var fm: FlightModel = _fm()
		run(fm, 1.0)
		if o2:
			fm.systems.inject_fault(&"oxy/cylinders_radio", SystemFault.make(SystemFault.Kind.LEAK, 10.0))
		fm.systems.fire.ignite(&"radio_room")
		var t: float = -1.0
		for k: int in 120:
			run(fm, 0.5)
			if fm.systems.fire.intensity(&"radio_room") >= 0.6:
				t = (k + 1) * 0.5
				break
		times.append(t)
	print("pożar w przedziale radiowym do 60%%: bez tlenu %.1f s, z wyciekiem tlenu %.1f s" % [times[0], times[1]])
	assert_float(times[0]).is_greater(0.0)
	assert_float(times[1]).is_greater(0.0)
	assert_float(times[1]).is_less(times[0] * 0.7)
