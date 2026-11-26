## Sprzężenie załogi z instalacją tlenową (S6): każde stanowisko ma przewód
## w sieci `oxy` (rola "oxy_station/<stanowisko>") i jedną osobę (CrewOxygen).
## Pobór z oddechu idzie jako pobór węzła przewodu; ciśnienie przewodu wraca
## do regulatora. Liczone z częstotliwością sieci tlenu (wolno, tanio).
## Dźwignie regulatora w SystemControls: "oxy/<st>/mask", "oxy/<st>/automix",
## "oxy/<st>/emergency", "oxy/<st>/refill" (napełnianie butli przenośnej).
## Wartości dla przyrządów: "oxy_flow/<st>" (mrugacz), "spo2/<st>".
class_name OxygenCoupling
extends RefCounted

const PSI_KPA: float = 6.894757

var systems: AircraftSystems
var net: FluidNetwork
var stations: Array[StringName] = []
var crew: Array[CrewOxygen] = []
var lines: Array[FluidNode] = []
## Czy stanowisko jest zajęte (pusty fotel nie oddycha).
var occupied: PackedByteArray = PackedByteArray()
var _keys: Array[PackedStringArray] = []
var _accum: float = 0.0


func _init(p_systems: AircraftSystems) -> void:
	systems = p_systems
	for k: Variant in systems.data.roles:
		var role: String = str(k)
		if not role.begins_with("oxy_station/"):
			continue
		var st: StringName = StringName(role.substr(12))
		var nd: FluidNode = systems.role(role) as FluidNode
		if nd == null:
			continue
		if net == null:
			net = systems.fluid(StringName(str(systems.data.roles[k]).split("/")[0]))
		stations.append(st)
		crew.append(CrewOxygen.new())
		lines.append(nd)
		occupied.append(1)
		_keys.append(PackedStringArray(["oxy/%s/mask" % st, "oxy/%s/automix" % st, "oxy/%s/emergency" % st,
			"oxy/%s/refill" % st, "oxy_flow/%s" % st, "spo2/%s" % st]))


func index_of(station: StringName) -> int:
	return stations.find(station)


func member(station: StringName) -> CrewOxygen:
	var i: int = stations.find(station)
	return crew[i] if i >= 0 else null


## Przed krokiem instalacji (dt kroku modelu lotu).
func pre_step(dt: float) -> void:
	if net == null:
		return
	_accum += dt
	if not net.will_step(dt):
		return
	var step_dt: float = _accum
	_accum = 0.0
	var env: SystemEnv = systems.env
	var sc: SystemControls = systems.controls
	for i: int in crew.size():
		var line: FluidNode = lines[i]
		var k: PackedStringArray = _keys[i]
		var psi: float = maxf(line.pressure_kpa, 0.0) / PSI_KPA
		var draw: float = 0.0
		var c: CrewOxygen = crew[i]
		if occupied[i] == 1:
			draw = c.step(step_dt, env.ambient_kpa, env.ambient_c, psi, sc.is_on(StringName(k[0]), true),
					sc.is_on(StringName(k[1]), true), sc.is_on(StringName(k[2]), false))
			if sc.is_on(StringName(k[3]), false):
				var r: float = c.refill_rate(psi)
				draw += r
				c.portable_l = minf(c.portable_l + r * step_dt, CrewOxygen.PORTABLE_L)
		net.set_demand(line.id, draw)
		systems.values[StringName(k[4])] = c.flow_indicator if occupied[i] == 1 else 0.0
		systems.values[StringName(k[5])] = c.spo2
