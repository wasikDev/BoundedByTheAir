## Sieć prądu stałego: analiza węzłowa szyn (masa niejawna). Źródła jako
## SEM + rezystancja (Norton), odbiorniki jako przewodność + źródło prądu
## (SEM wsteczna silników), połączenia między szynami jako przewodności.
## Stany nieliniowe (przekaźniki zwrotne, odbiorniki stałej mocy, obroty
## silników) liczone z poprzedniego kroku — jeden układ na krok.
class_name DcNetwork
extends RefCounted

## Upływ każdej szyny do masy [S]: odcięta szyna ma 0 V, macierz nieosobliwa.
const G_LEAK: float = 1e-6

var data: DcNetworkData
var id: StringName
var buses: Array[DcBus] = []
var sources: Array[DcSource] = []
var loads: Array[DcLoad] = []
var links: Array[DcLink] = []

var _index: Dictionary = {}
var _drive_keys: Array[StringName] = []
var _accum: float = 0.0



func _init(p_data: DcNetworkData) -> void:
	data = p_data
	id = p_data.id
	var bus_index: Dictionary = {}
	for b: DcBusData in p_data.buses:
		bus_index[b.id] = buses.size()
		buses.append(DcBus.new(b))
		_index[b.id] = buses[-1]
	for s: DcSourceData in p_data.sources:
		var src: DcSource = DcSource.new(s)
		src.bus_i = int(bus_index[s.bus])
		sources.append(src)
		_index[s.id] = src
	for l: DcLoadData in p_data.loads:
		var ld: DcLoad = DcLoad.new(l)
		ld.bus_i = int(bus_index[l.bus])
		loads.append(ld)
		_index[l.id] = ld
		_drive_keys.append(StringName("%s/%s" % [id, l.id]))
	for k: DcLinkData in p_data.links:
		var lk: DcLink = DcLink.new(k)
		lk.from_i = int(bus_index[k.from])
		lk.to_i = int(bus_index[k.to])
		links.append(lk)
		_index[k.id] = lk


func element(el_id: StringName) -> SystemElement:
	return _index.get(el_id) as SystemElement


func bus(bus_id: StringName) -> DcBus:
	return _index.get(bus_id) as DcBus


func get_load(load_id: StringName) -> DcLoad:
	return _index.get(load_id) as DcLoad


func source(source_id: StringName) -> DcSource:
	return _index.get(source_id) as DcSource


func tick(dt: float, env: SystemEnv, controls: SystemControls) -> void:
	_accum += dt
	var step_dt: float = 1.0 / float(data.rate_hz)
	if _accum + 1e-9 >= step_dt:
		_accum -= step_dt
		step(step_dt, env, controls)


func step(dt: float, env: SystemEnv, controls: SystemControls) -> void:
	var n: int = buses.size()
	var a: PackedFloat64Array = PackedFloat64Array()
	a.resize(n * n)
	var b: PackedFloat64Array = PackedFloat64Array()
	b.resize(n)
	for i: int in n:
		a[i * n + i] = G_LEAK
		var bs: DcBus = buses[i]
		if bs.has_fault(SystemFault.Kind.SHORT):
			a[i * n + i] += 1.0 / maxf(bs.fault_value(SystemFault.Kind.SHORT, 0.01), 1e-4)
	for s: DcSource in sources:
		s.update_state(env, controls)
		if s.connected:
			var g: float = 1.0 / s.r_used
			a[s.bus_i * n + s.bus_i] += g
			b[s.bus_i] += s.emf * g
	for l: DcLoad in loads:
		# Wyłączony, stojący, sprawny odbiornik: nic nie pobiera (szybka ścieżka).
		if not l.connected and l.speed == 0.0 and l.faults.is_empty() \
				and not controls.is_on(l.d.control, l.d.default_on):
			continue
		l.update_state(buses[l.bus_i].voltage, controls)
		if l._g != 0.0:
			a[l.bus_i * n + l.bus_i] += l._g
			b[l.bus_i] += l._i_src
	for k: DcLink in links:
		k.update_state(controls)
		var g: float = k.conductance()
		if g > 0.0:
			a[k.from_i * n + k.from_i] += g
			a[k.to_i * n + k.to_i] += g
			a[k.from_i * n + k.to_i] -= g
			a[k.to_i * n + k.from_i] -= g
	var v: PackedFloat64Array = DenseSolver.solve(a, b, n)
	for i: int in n:
		buses[i].voltage = v[i]
	for s: DcSource in sources:
		s.after_solve(v[s.bus_i], dt, env, controls)
	for li: int in loads.size():
		var l: DcLoad = loads[li]
		if l.is_idle():
			env.drives[_drive_keys[li]] = 0.0
			continue
		l.after_solve(v[l.bus_i], dt)
		if l.d.kind == DcLoadData.Kind.MOTOR:
			env.drives[_drive_keys[li]] = l.speed
		else:
			env.drives[_drive_keys[li]] = 1.0 if l.connected and l.current > 0.1 else 0.0
	for k: DcLink in links:
		k.after_solve(v[k.from_i], v[k.to_i], dt)


## Moc oddawana przez źródła i pobierana przez odbiorniki + straty [W]
## (do testu bilansu energii).
func power_balance(env: SystemEnv) -> Vector2:
	var p_src: float = 0.0
	for s: DcSource in sources:
		if s.connected:
			p_src += s.emf * s.current
	var p_use: float = 0.0
	for s: DcSource in sources:
		if s.connected:
			p_use += s.current * s.current * s.r_used
	for l: DcLoad in loads:
		var vb: float = buses[l.bus_i].voltage
		p_use += vb * l.current
	for k: DcLink in links:
		p_use += (buses[k.from_i].voltage - buses[k.to_i].voltage) * k.current
	for i: int in buses.size():
		var bs: DcBus = buses[i]
		var g: float = G_LEAK
		if bs.has_fault(SystemFault.Kind.SHORT):
			g += 1.0 / maxf(bs.fault_value(SystemFault.Kind.SHORT, 0.01), 1e-4)
		p_use += bs.voltage * bs.voltage * g
	return Vector2(p_src, p_use)
