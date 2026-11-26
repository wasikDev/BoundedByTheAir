## Instalacje pokładowe jednego samolotu: sieci płynowe i elektryczne,
## sterowanie i czujniki (docs/SYSTEMS.md). Czysta symulacja, krok 120 Hz.
##
## Kolejność kroku: sieci DC (publikują obroty silników elektrycznych
## i zasilanie do `env.drives`) -> sieci płynowe -> czujniki.
## Elementy adresowane ścieżką "sieć/element" (sieć, zapis, trafienia, debug).
class_name AircraftSystems
extends RefCounted

var data: SystemsData
var controls: SystemControls = SystemControls.new()
var env: SystemEnv = SystemEnv.new()
var fluids: Array[FluidNetwork] = []
var dc: Array[DcNetwork] = []
var sensors: Array[SystemSensor] = []
## Wskazania przyrządów: klucz czujnika -> wartość.
var values: Dictionary = {}
## Zdarzenia z ostatnich kroków (wycieki...), do odebrania przez
## `take_events()` (efekty, dźwięk, sieć jako niezawodne RPC).
var events: Array[Dictionary] = []

var _nets: Dictionary = {}
## Ogień w strefach (S7).
var fire: FireZones


func _init(p_data: SystemsData) -> void:
	data = p_data
	controls.load_defaults(p_data.control_defaults)
	for d: DcNetworkData in p_data.dc_networks:
		var net: DcNetwork = DcNetwork.new(d)
		dc.append(net)
		_nets[d.id] = net
	for f: FluidNetworkData in p_data.fluid_networks:
		var net: FluidNetwork = FluidNetwork.new(f)
		fluids.append(net)
		_nets[f.id] = net
	for s: SensorData in p_data.sensors:
		var power: DcBus = element(s.power_bus) as DcBus if s.power_bus != &"" else null
		var sensor: SystemSensor = SystemSensor.new(s, element(s.element), power)
		for alt: String in s.alternatives:
			sensor.alternatives.append(element(StringName(alt)))
		sensors.append(sensor)
	fire = FireZones.new(self)


const SENSOR_DT: float = 1.0 / 30.0
var _sensor_accum: float = 0.0


func step(dt: float) -> void:
	for net: DcNetwork in dc:
		net.tick(dt, env, controls)
	for net: FluidNetwork in fluids:
		net.tick(dt, env, controls)
		if not net.events.is_empty():
			events.append_array(net.events)
			net.events.clear()
	fire.step(dt)
	# Czujniki 30 Hz (wskazówki i tak mają bezwładność).
	_sensor_accum += dt
	if _sensor_accum + 1e-9 >= SENSOR_DT:
		var sdt: float = _sensor_accum
		_sensor_accum = 0.0
		for s: SystemSensor in sensors:
			s.step(sdt, controls)
			values[s.d.key] = s.value


## Zwraca i czyści zebrane zdarzenia.
func take_events() -> Array[Dictionary]:
	var out: Array[Dictionary] = events
	events = []
	return out


func fluid(net_id: StringName) -> FluidNetwork:
	return _nets.get(net_id) as FluidNetwork


func dc_net(net_id: StringName) -> DcNetwork:
	return _nets.get(net_id) as DcNetwork


func sensor(key: StringName) -> SystemSensor:
	for s: SystemSensor in sensors:
		if s.d.key == key:
			return s
	return null


## Element po ścieżce "sieć/element"; null, gdy nie istnieje.
func element(path: StringName) -> SystemElement:
	var parts: PackedStringArray = String(path).split("/", false, 1)
	if parts.size() != 2 or not _nets.has(StringName(parts[0])):
		return null
	var net: Variant = _nets[StringName(parts[0])]
	if net is FluidNetwork:
		return (net as FluidNetwork).element(StringName(parts[1]))
	return (net as DcNetwork).element(StringName(parts[1]))


## Element przypisany roli (SystemsData.roles); null, gdy brak.
func role(name: String) -> SystemElement:
	if not data.roles.has(name):
		return null
	return element(StringName(str(data.roles[name])))


func inject_fault(path: StringName, fault: SystemFault) -> bool:
	var el: SystemElement = element(path)
	if el == null:
		return false
	el.add_fault(fault)
	return true


func get_value(key: StringName, default_value: float = 0.0) -> float:
	return float(values.get(key, default_value))


## Zrzut stanu do logu/debugowania: jedna linia na element.
func debug_dump() -> String:
	var lines: PackedStringArray = PackedStringArray()
	for net: DcNetwork in dc:
		for b: DcBus in net.buses:
			lines.append("%s/%s  %.2f V%s" % [net.id, b.id, b.voltage, _faults(b)])
		for s: DcSource in net.sources:
			lines.append("%s/%s  emf %.2f V  %.1f A  %s%s" % [net.id, s.id, s.emf, s.current, "ON" if s.connected else "off", _faults(s)])
		for l: DcLoad in net.loads:
			var blown: String = " BLOWN" if l.protection != null and l.protection.blown else ""
			lines.append("%s/%s  %.1f A  %s%s%s" % [net.id, l.id, l.current, "ON" if l.connected else "off", blown, _faults(l)])
	for net: FluidNetwork in fluids:
		for n: FluidNode in net.nodes:
			lines.append("%s/%s  %.2f L  %.1f kPa%s" % [net.id, n.id, n.fluid_l, n.pressure_kpa, _faults(n)])
		for l: FluidLink in net.links:
			lines.append("%s/%s  %.4f L/s  open %.2f%s" % [net.id, l.id, l.flow_l_s, l.open, _faults(l)])
	return "\n".join(lines)


static func _faults(el: SystemElement) -> String:
	if el.faults.is_empty():
		return ""
	var names: PackedStringArray = PackedStringArray()
	for k: Variant in el.faults:
		names.append(SystemFault.Kind.keys()[int(k)])
	return "  [%s]" % ", ".join(names)
