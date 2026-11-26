## Mechanik AI i procedury (S8): pożar silnika wg checklisty, pompy paliwa
## na wysokości, przelew paliwa, prądnica, kontrola tlenu, replikacja
## przełączników.
extends GdUnitTestSuite

const TESTBOX: String = "res://data/aircraft/testbox/aircraft.tres"
const DT: float = 1.0 / 120.0


func _fm(alt: float = 3000.0, tas: float = 75.0) -> FlightModel:
	var fm: FlightModel = FlightModel.new(load(TESTBOX) as AircraftData)
	fm.reset_level(alt, tas)
	fm.engineer.enabled = true
	return fm


static func run(fm: FlightModel, seconds: float) -> void:
	var alt: float = fm.state.position.y
	for i: int in int(seconds / DT):
		fm.step(DT)
		fm.state.position.y = alt


static func reports(evs: Array[Dictionary]) -> PackedStringArray:
	var out: PackedStringArray = PackedStringArray()
	for ev: Dictionary in evs:
		if ev["type"] == &"crew_report":
			out.append(String(ev["text"]))
	return out


func test_engineer_runs_engine_fire_checklist_and_puts_fire_out() -> void:
	var fm: FlightModel = _fm()
	run(fm, 2.0)
	fm.systems.inject_fault(&"fuel/carb_3", SystemFault.make(SystemFault.Kind.LEAK, 6.0))
	var t_warn: float = -1.0
	var t_out: float = -1.0
	var peak: float = 0.0
	for k: int in 240:
		run(fm, 0.5)
		var lit: bool = fm.systems.get_value(&"fire_warn/3") >= 0.5
		peak = maxf(peak, fm.systems.fire.intensity(&"nacelle_3"))
		if t_warn < 0.0 and lit:
			t_warn = (k + 1) * 0.5
		if t_warn > 0.0 and t_out < 0.0 and not lit and not fm.engineer.busy():
			t_out = (k + 1) * 0.5
			break
	var said: PackedStringArray = reports(fm.systems.take_events())
	print("pożar 3: lampka po %.1f s, szczyt %.2f, zgaszony po %.1f s; meldunki: %s" % [t_warn, peak, t_out, " / ".join(said)])
	assert_float(t_warn).is_greater(0.0)
	assert_float(t_out).is_greater(t_warn)
	assert_bool(said.has("Pożar silnika 3!")).is_true()
	assert_float(fm.systems.controls.get_value(&"fuel/shutoff_3", 1.0)).is_equal(0.0)
	assert_bool(fm.controls.engines[2].feather).is_true()
	assert_bool(fm.controls.engines[2].ignition).is_false()
	# Inne silniki nietknięte.
	assert_bool(fm.controls.engines[1].feather).is_false()
	assert_float(fm.systems.controls.get_value(&"fuel/shutoff_2", 1.0)).is_equal(1.0)
	assert_float(fm.systems.fire.intensity(&"nacelle_3")).is_equal(0.0)


func test_with_human_pilot_engineer_calls_out_instead_of_feathering() -> void:
	var fm: FlightModel = _fm()
	fm.engineer.hands_on_engine_controls = false
	run(fm, 1.0)
	fm.systems.values[&"fire_warn/2"] = 1.0  # lampka bez prawdziwego ognia (fałszywy alarm)
	fm.engineer.step(0.25)
	fm.systems.values[&"fire_warn/2"] = 0.0
	run(fm, 8.0)
	var said: PackedStringArray = reports(fm.systems.take_events())
	print("pilot za sterami: %s" % " / ".join(said))
	assert_bool(said.has("Pilot: chorągiewkować 2")).is_true()
	assert_bool(fm.controls.engines[1].feather).is_false()
	assert_float(fm.systems.controls.get_value(&"fuel/shutoff_2", 1.0)).is_equal(0.0)


func test_boosters_on_above_10000_ft() -> void:
	var fm: FlightModel = _fm(3500.0, 85.0)
	run(fm, 10.0)
	for n: int in range(1, 5):
		assert_float(fm.systems.controls.get_value(StringName("fuel/booster_%d" % n))).is_equal(1.0)
	assert_bool(reports(fm.systems.take_events()).has("Pompy paliwa włączone")).is_true()


func test_fuel_scan_and_transfer_to_lowest_tank() -> void:
	var fm: FlightModel = _fm()
	var net: FluidNetwork = fm.systems.fluid(&"fuel")
	for n: int in range(1, 5):
		var t: FluidNode = net.node(StringName("main_%d" % n))
		t.fluid_l = t.d.volume_l * (0.2 if n == 2 else 0.8)
	var t2: FluidNode = net.node(&"main_2")
	var before: float = t2.fluid_l
	run(fm, 1.0)
	fm.engineer._next_scan = 0.0
	run(fm, 120.0)
	var evs: Array[Dictionary] = fm.systems.take_events()
	var said: PackedStringArray = reports(evs)
	var gained_gal: float = (t2.fluid_l - before) / 3.785
	print("obchód: %s; przelew %s, zbiornik 2 +%.0f gal; %s" % [fm.engineer.memo, fm.engineer.transfer, gained_gal, " / ".join(said)])
	assert_float(float(fm.engineer.memo.get("tank_2", 0.0))).is_less(float(fm.engineer.memo.get("tank_1", 0.0)) - 100.0)
	assert_int(fm.engineer.transfer.y).is_equal(2)
	assert_float(fm.systems.controls.get_value(&"fuel/transfer_pump")).is_equal(1.0)
	assert_float(gained_gal).is_greater(5.0)


func test_dead_generator_gets_reset_then_switched_off() -> void:
	var fm: FlightModel = _fm()
	run(fm, 2.0)
	fm.systems.inject_fault(&"elec/gen_2", SystemFault.make(SystemFault.Kind.OPEN))
	run(fm, 30.0)
	var said: PackedStringArray = reports(fm.systems.take_events())
	print("prądnica 2: %s" % " / ".join(said))
	assert_bool(said.has("Prądnica 2 nie ładuje")).is_true()
	assert_float(fm.systems.controls.get_value(&"elec/gen_2", 1.0)).is_equal(0.0)
	assert_float(fm.systems.controls.get_value(&"elec/gen_1", 1.0)).is_equal(1.0)


func test_oxygen_check_names_crew_without_oxygen() -> void:
	var fm: FlightModel = _fm(25000.0 * 0.3048, 85.0)
	run(fm, 5.0)
	fm.systems.inject_fault(&"oxy/cylinders_aft", SystemFault.make(SystemFault.Kind.LEAK, 30.0))
	run(fm, 240.0)
	fm.systems.take_events()
	assert_bool(fm.engineer.start(&"oxygen_check")).is_true()
	run(fm, 12.0)
	var said: PackedStringArray = reports(fm.systems.take_events())
	print("kontrola tlenu: %s" % " / ".join(said))
	var line: String = ""
	for s: String in said:
		if s.begins_with("Tlen:"):
			line = s
	assert_str(line).contains("tail")
	assert_str(line).not_contains("pilot")


func test_unconscious_engineer_does_nothing() -> void:
	var fm: FlightModel = _fm(3500.0, 85.0)
	fm.oxygen.member(&"engineer").spo2 = 0.5
	fm.oxygen.member(&"engineer").conscious = false
	fm.engineer.step(0.25)
	assert_bool(fm.engineer.busy()).is_false()
	assert_float(fm.systems.controls.get_value(&"fuel/booster_1")).is_equal(0.0)


func test_system_controls_replicate_changes_and_snapshot() -> void:
	var host: SystemControls = SystemControls.new()
	var client: SystemControls = SystemControls.new()
	var defaults: Dictionary = {"fuel/shutoff_1": 1.0, "fire/co2_1": 0.0}
	host.load_defaults(defaults)
	client.load_defaults(defaults)
	assert_dict(host.take_changes()).is_empty()
	host.set_value(&"fuel/shutoff_1", 0.0)
	host.set_value(&"fuel/shutoff_1", 0.0)  # bez zmiany: bez nowej rewizji
	host.set_value(&"fire/co2_1", 1.0)
	assert_int(host.revision).is_equal(2)
	client.apply(host.take_changes())
	assert_float(client.get_value(&"fuel/shutoff_1", 1.0)).is_equal(0.0)
	assert_float(client.get_value(&"fire/co2_1")).is_equal(1.0)
	assert_dict(client.take_changes()).is_empty()
	var late: SystemControls = SystemControls.new()
	late.apply(host.snapshot())
	assert_dict(late.snapshot()).is_equal(host.snapshot())
