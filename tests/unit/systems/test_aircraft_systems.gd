## AircraftSystems: ścieżki elementów, czujniki z zasilaniem i usterkami,
## napędy między sieciami (pompa zasilana silnikiem elektrycznym), dane.
extends GdUnitTestSuite

const DT: float = 1.0 / 120.0


static func make_data() -> SystemsData:
	var bat: DcSourceData = DcSourceData.new()
	bat.id = &"bat"
	bat.kind = DcSourceData.Kind.BATTERY
	bat.bus = &"main"
	bat.nominal_v = 25.0
	bat.empty_v = 21.0
	bat.r_internal_ohm = 0.03
	bat.control = &"bat_sw"
	var motor: DcLoadData = DcLoadData.new()
	motor.id = &"booster"
	motor.kind = DcLoadData.Kind.MOTOR
	motor.bus = &"main"
	motor.stall_a = 60.0
	motor.run_a = 8.0
	motor.spin_up_s = 0.3
	motor.control = &"booster_sw"
	motor.default_on = false
	var b: DcBusData = DcBusData.new()
	b.id = &"main"
	var elec: DcNetworkData = DcNetworkData.new()
	elec.id = &"elec"
	elec.source = "test"
	elec.buses = [b]
	elec.sources = [bat]
	elec.loads = [motor]
	var tank: FluidNodeData = FluidNodeData.new()
	tank.id = &"tank"
	tank.kind = FluidNodeData.Kind.TANK
	tank.volume_l = 800.0
	tank.initial_fill = 0.9
	var line: FluidNodeData = FluidNodeData.new()
	line.id = &"line"
	line.volume_l = 0.5
	var pump: FluidLinkData = FluidLinkData.new()
	pump.id = &"booster_pump"
	pump.kind = FluidLinkData.Kind.PUMP
	pump.from = &"tank"
	pump.to = &"line"
	pump.conductance = 0.02
	pump.head_kpa = 150.0
	pump.drive = &"elec/booster"
	var ret: FluidLinkData = FluidLinkData.new()
	ret.id = &"ret"
	ret.kind = FluidLinkData.Kind.RELIEF
	ret.from = &"line"
	ret.to = &"tank"
	ret.cracking_kpa = 60.0
	ret.conductance = 0.5
	var fuel: FluidNetworkData = FluidNetworkData.new()
	fuel.id = &"fuel"
	fuel.source = "test"
	fuel.nodes = [tank, line]
	fuel.links = [pump, ret]
	var volts: SensorData = SensorData.new()
	volts.key = &"volts"
	volts.element = &"elec/main"
	volts.quantity = SensorData.Quantity.VOLTAGE
	volts.tau_s = 0.0
	var psi: SensorData = SensorData.new()
	psi.key = &"fuel_psi"
	psi.element = &"fuel/line"
	psi.quantity = SensorData.Quantity.PRESSURE_KPA
	psi.scale = 0.145038
	psi.tau_s = 0.0
	var qty: SensorData = SensorData.new()
	qty.key = &"fuel_qty"
	qty.element = &"fuel/tank"
	qty.quantity = SensorData.Quantity.FLUID_L
	qty.power_bus = &"elec/main"
	qty.tau_s = 0.0
	var sd: SystemsData = SystemsData.new()
	sd.source = "test"
	sd.dc_networks = [elec]
	sd.fluid_networks = [fuel]
	sd.sensors = [volts, psi, qty]
	sd.control_defaults = {"bat_sw": 1.0}
	return sd


func test_data_validates_and_detects_bad_references() -> void:
	var sd: SystemsData = make_data()
	assert_array(Array(sd.validate())).is_empty()
	sd.sensors[0].element = &"elec/nope"
	assert_array(Array(sd.validate())).is_not_empty()


func test_electric_booster_drives_fuel_pump_through_env() -> void:
	var sys: AircraftSystems = AircraftSystems.new(make_data())
	for i: int in 120:
		sys.step(DT)
	assert_float(sys.get_value(&"fuel_psi")).is_less(0.5)
	sys.controls.set_value(&"booster_sw", 1.0)
	for i: int in 240:
		sys.step(DT)
	assert_float(sys.get_value(&"fuel_psi")).is_between(7.0, 11.0)
	assert_float((sys.element(&"elec/booster") as DcLoad).current).is_greater(1.0)
	# Bez prądu (akumulator wyłączony) booster staje; silnik zużywa paliwo
	# z przewodu i ciśnienie znika.
	sys.controls.set_value(&"bat_sw", 0.0)
	sys.fluid(&"fuel").set_demand(&"line", 0.05)
	for i: int in 240:
		sys.step(DT)
	assert_float(sys.get_value(&"fuel_psi")).is_less(0.5)


func test_electric_gauge_drops_without_power_and_stuck_sensor_freezes() -> void:
	var sys: AircraftSystems = AircraftSystems.new(make_data())
	_sensor_tick(sys)
	assert_float(sys.get_value(&"fuel_qty")).is_equal_approx(720.0, 0.01)
	sys.controls.set_value(&"bat_sw", 0.0)
	_sensor_tick(sys)
	assert_float(sys.get_value(&"fuel_qty")).is_equal(0.0)
	assert_float(sys.get_value(&"volts")).is_less(0.01)
	sys.controls.set_value(&"bat_sw", 1.0)
	_sensor_tick(sys)
	sys.sensor(&"fuel_qty").add_fault(SystemFault.make(SystemFault.Kind.STUCK, 300.0))
	_sensor_tick(sys)
	assert_float(sys.get_value(&"fuel_qty")).is_equal(300.0)


func test_fault_injection_by_path() -> void:
	var sys: AircraftSystems = AircraftSystems.new(make_data())
	assert_bool(sys.inject_fault(&"fuel/tank", SystemFault.make(SystemFault.Kind.LEAK, 20.0))).is_true()
	assert_bool(sys.inject_fault(&"fuel/none", SystemFault.make(SystemFault.Kind.LEAK, 20.0))).is_false()
	for i: int in 600:
		sys.step(DT)
	assert_float(sys.fluid(&"fuel").lost_l).is_greater(0.1)
	assert_str(sys.debug_dump()).contains("[LEAK]")


## Czujniki liczą się z częstotliwością 30 Hz: cztery kroki 120 Hz.
static func _sensor_tick(sys: AircraftSystems) -> void:
	for i: int in 4:
		sys.step(DT)
