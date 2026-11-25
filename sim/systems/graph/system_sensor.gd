## Czujnik z wskaźnikiem: czyta wielkość z elementu instalacji, ma
## bezwładność wskazówki i (dla wskaźników elektrycznych) zasilanie.
## Usterki: STUCK (wskazówka zamarza na `value`), OPEN (przerwa: opada
## jak bez zasilania).
class_name SystemSensor
extends SystemElement

var d: SensorData
var element: SystemElement
var power: DcBus
## Wskaźnik z przełącznikiem: elementy do wyboru (SensorData.alternatives).
var alternatives: Array[SystemElement] = []
var value: float = 0.0
var _initialized: bool = false


func _init(p_data: SensorData, p_element: SystemElement, p_power: DcBus) -> void:
	d = p_data
	id = p_data.key
	element = p_element
	power = p_power
	if p_element != null:
		position = p_element.position
		zone = p_element.zone


func step(dt: float, controls: SystemControls = null) -> void:
	if not alternatives.is_empty() and controls != null:
		var idx: int = clampi(roundi(controls.get_value(d.select_control)), 0, alternatives.size() - 1)
		element = alternatives[idx]
	var target: float
	if has_fault(SystemFault.Kind.STUCK):
		value = fault_value(SystemFault.Kind.STUCK, value)
		return
	if has_fault(SystemFault.Kind.OPEN) or (power != null and power.voltage < d.min_power_v):
		target = d.unpowered_value
	else:
		target = raw() * d.scale + d.offset
	if not _initialized or d.tau_s <= 0.0:
		value = target
		_initialized = true
	else:
		value += (target - value) * clampf(dt / d.tau_s, 0.0, 1.0)


func raw() -> float:
	var q: SensorData.Quantity = d.quantity
	if element is FluidNode:
		var n: FluidNode = element as FluidNode
		match q:
			SensorData.Quantity.PRESSURE_KPA:
				return n.pressure_kpa
			SensorData.Quantity.FLUID_L:
				return n.fluid_l
			SensorData.Quantity.FILL:
				return n.fill()
			SensorData.Quantity.FLOW_L_S:
				return n.leak_l_s
	elif element is FluidLink:
		var l: FluidLink = element as FluidLink
		match q:
			SensorData.Quantity.FLOW_L_S:
				return l.flow_l_s
			SensorData.Quantity.POSITION:
				return l.open
			SensorData.Quantity.SPEED:
				return l.speed
	elif element is DcBus:
		if q == SensorData.Quantity.VOLTAGE:
			return (element as DcBus).voltage
	elif element is DcSource:
		var s: DcSource = element as DcSource
		match q:
			SensorData.Quantity.CURRENT:
				return s.current
			SensorData.Quantity.FILL:
				return s.charge
			SensorData.Quantity.OK:
				return 1.0 if s.connected else 0.0
	elif element is DcLoad:
		var ld: DcLoad = element as DcLoad
		match q:
			SensorData.Quantity.CURRENT:
				return ld.current
			SensorData.Quantity.SPEED:
				return ld.speed
			SensorData.Quantity.VOLTAGE:
				return ld.voltage
			SensorData.Quantity.OK:
				return 0.0 if ld.protection != null and ld.protection.blown else 1.0
	elif element is DcLink:
		var lk: DcLink = element as DcLink
		match q:
			SensorData.Quantity.CURRENT:
				return lk.current
			SensorData.Quantity.OK:
				return 1.0 if lk.closed else 0.0
	return 0.0
