## Instalacja 24 V samolotu testowego (B-17F) podpięta do FlightModel:
## prądnice, akumulatory, rozruch z rozrusznika inercyjnego, elektryczne
## pompy chorągiewkowania, silniki podwozia, kable do tyłu samolotu.
extends GdUnitTestSuite

const TESTBOX: String = "res://data/aircraft/testbox/aircraft.tres"
const DT: float = 1.0 / 120.0


func _fm() -> FlightModel:
	return FlightModel.new(load(TESTBOX) as AircraftData)


static func run(fm: FlightModel, seconds: float) -> void:
	for i: int in int(seconds / DT):
		fm.step(DT)


static func load_of(fm: FlightModel, id: String) -> DcLoad:
	return fm.systems.element(StringName("elec/" + id)) as DcLoad


func test_data_has_systems_and_generators_carry_bus_in_flight() -> void:
	var fm: FlightModel = _fm()
	assert_object(fm.systems).is_not_null()
	fm.reset_level(3000.0, 75.0)
	run(fm, 3.0)
	assert_float(fm.systems.get_value(&"volts")).is_between(27.8, 28.7)
	for i: int in 4:
		assert_bool((fm.systems.element(StringName("elec/gen_%d" % (i + 1))) as DcSource).relay_closed).is_true()
	# Przyrządy dostają woltomierz z instalacji.
	var fi: FlightInstruments = FlightInstruments.new()
	fi.step(DT, fm)
	assert_float(fi.get_value(&"volts")).is_equal_approx(fm.systems.get_value(&"volts"), 1e-6)


func test_losing_generators_drains_batteries_under_combat_load() -> void:
	var fm: FlightModel = _fm()
	fm.reset_level(7600.0, 75.0)
	var sc: SystemControls = fm.systems.controls
	for st: String in ["pilot", "copilot", "bombardier", "navigator", "engineer", "radio", "ball", "waist_L", "waist_R", "tail"]:
		sc.set_value(StringName("suit/" + st), 1.0)
	sc.set_value(&"turret/top_power", 1.0)
	sc.set_value(&"turret/ball_power", 1.0)
	run(fm, 2.0)
	var amps: float = 0.0
	for i: int in 4:
		amps += fm.systems.get_value(StringName("amps/gen_%d" % (i + 1)))
	print("obciążenie bojowe: %.0f A" % amps)
	assert_float(amps).is_greater(100.0)
	for i: int in 4:
		sc.set_value(StringName("elec/gen_%d" % (i + 1)), 0.0)
	var bat: DcSource = fm.systems.element(&"elec/battery_L") as DcSource
	var c0: float = bat.charge
	run(fm, 60.0)
	var v: float = fm.systems.get_value(&"volts")
	var per_min: float = c0 - bat.charge
	print("bez prądnic: %.1f V, akumulator -%.1f%%/min" % [v, per_min * 100.0])
	assert_float(v).is_less(25.0)
	# Przy pełnym obciążeniu bojowym akumulatory starczają na kilkanaście minut, nie godziny.
	assert_float(per_min).is_between(0.03, 0.2)


func test_cold_start_with_inertia_starter_needs_battery() -> void:
	var fm: FlightModel = _fm()
	fm.reset_on_ground(0.0, false)
	var c: EngineControls = fm.controls.engines[1]
	c.ignition = true
	c.throttle = 0.1
	c.starter = true
	var t: float = 0.0
	var meshed_at: float = -1.0
	while t < 40.0 and not fm.engines[1].running:
		fm.step(DT)
		t += DT
		if meshed_at < 0.0 and fm.engines[1].starter_mesh:
			meshed_at = t
	print("rozruch #2: sprzęgnięcie po %.1f s, zapłon po %.1f s" % [meshed_at, t])
	assert_bool(fm.engines[1].running).is_true()
	# Najpierw rozpędzanie koła zamachowego (kilka-kilkanaście s), potem sprzęgnięcie.
	assert_float(meshed_at).is_between(5.0, 25.0)
	# Bez akumulatorów rozrusznik nie ruszy.
	var fm2: FlightModel = _fm()
	fm2.reset_on_ground(0.0, false)
	fm2.systems.controls.set_value(&"elec/battery_L", 0.0)
	fm2.systems.controls.set_value(&"elec/battery_R", 0.0)
	var c2: EngineControls = fm2.controls.engines[1]
	c2.ignition = true
	c2.throttle = 0.1
	c2.starter = true
	run(fm2, 30.0)
	assert_bool(fm2.engines[1].running).is_false()


func test_feathering_needs_electric_pump() -> void:
	var fm: FlightModel = _fm()
	fm.reset_level(3000.0, 75.0)
	run(fm, 1.0)
	# Zwarcie w obwodzie pompy chorągiewkowania #3: bezpiecznik się przepala.
	load_of(fm, "feather_pump_3").add_fault(SystemFault.make(SystemFault.Kind.SHORT, 0.05))
	fm.controls.engines[2].feather = true
	fm.controls.engines[0].feather = true
	run(fm, 15.0)
	assert_bool(load_of(fm, "feather_pump_3").protection.blown).is_true()
	assert_float(fm.engines[0].blade_angle_deg).is_greater(fm.engines[0].prop.blade_angle_max_deg)
	assert_float(fm.engines[2].blade_angle_deg).is_less(fm.engines[2].prop.blade_angle_max_deg)


func test_gear_motor_speed_sets_retraction_time_and_needs_power() -> void:
	var fm: FlightModel = _fm()
	fm.reset_level(1500.0, 70.0)
	fm.controls.gear_down = false
	run(fm, 10.0)
	var half: float = fm.gear.extension
	assert_float(half).is_between(0.35, 0.65)
	# Przerwa w obwodzie silnika podwozia: podwozie staje (korba awaryjna — S8).
	load_of(fm, "gear_motor").add_fault(SystemFault.make(SystemFault.Kind.OPEN))
	run(fm, 5.0)
	var stuck: float = fm.gear.extension
	run(fm, 10.0)
	assert_float(fm.gear.extension).is_equal_approx(stuck, 1e-6)
	assert_float(stuck).is_greater(0.1)


func test_cut_cable_to_radio_room_kills_aft_buses() -> void:
	var fm: FlightModel = _fm()
	fm.reset_level(3000.0, 75.0)
	run(fm, 1.0)
	var radio: DcBus = fm.systems.element(&"elec/radio") as DcBus
	assert_float(radio.voltage).is_greater(27.0)
	fm.systems.inject_fault(&"elec/feeder_radio", SystemFault.make(SystemFault.Kind.OPEN))
	run(fm, 1.0)
	assert_float(radio.voltage).is_less(0.1)
	assert_float((fm.systems.element(&"elec/aft") as DcBus).voltage).is_less(0.1)
	assert_bool(load_of(fm, "interphone").current < 0.01).is_true()
	# APU w przedziale radiowym zasila tył samolotu niezależnie.
	# Przełącznik uruchamia silniczek APU, prądnica daje napięcie po ok. 8 s.
	fm.systems.controls.set_value(&"elec/apu", 1.0)
	run(fm, 4.0)
	assert_float(radio.voltage).is_less(0.1)
	run(fm, 5.0)
	assert_float(radio.voltage).is_greater(26.0)
