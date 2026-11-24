## Wejścia sterowe znormalizowane. Konwencja znaków:
## elevator +1 = drążek do siebie (nos w górę), aileron +1 = przechylenie
## w prawo, rudder +1 = nos w prawo, flaps 0..1. Każdy silnik ma własne
## EngineControls (przepustnica, obroty, turbo, mieszanka, ...).
class_name ControlInputs
extends RefCounted

var elevator: float = 0.0
var aileron: float = 0.0
var rudder: float = 0.0
var flaps: float = 0.0
## Trymery -1..1 (te same znaki co stery).
var elevator_trim: float = 0.0
var aileron_trim: float = 0.0
var rudder_trim: float = 0.0
## Hamulce kół (pedały) 0..1, hamulec postojowy, blokada kółka ogonowego.
var brake_left: float = 0.0
var brake_right: float = 0.0
var parking_brake: bool = false
var tailwheel_lock: bool = true
## Przełącznik podwozia (silnik elektryczny wysuwa/chowa).
var gear_down: bool = true
var engines: Array[EngineControls] = []
## Przełączniki instalacji pokładowych (AircraftSystems): ścieżki, których
## nie zna ControlInputs, trafiają tutaj (np. "elec/gen_1").
var systems: SystemControls

const ENGINE_FIELDS: PackedStringArray = ["throttle", "prop_lever", "mixture", "cowl_flaps", "ignition",
	"starter", "energize", "mesh", "feather", "boost"]


func ensure_engines(count: int) -> void:
	while engines.size() < count:
		engines.append(EngineControls.new())
	engines.resize(count)


func set_all_throttles(value: float, count: int = -1) -> void:
	if count >= 0:
		ensure_engines(count)
	for e: EngineControls in engines:
		e.throttle = clampf(value, 0.0, 1.0)


func throttle(i: int) -> float:
	return engines[i].throttle if i < engines.size() else 0.0


## Wartość wejścia po ścieżce (wiązania kokpitu, sieć): "gear_down",
## "flaps", "elevator_trim", "parking_brake", "tailwheel_lock", "boost"
## (wszystkie silniki) albo "<pole>/<silnik>": throttle, prop_lever,
## mixture (0..2), cowl_flaps, ignition, starter, feather, boost
## (B-17F: osobna dźwignia turbo na silnik). NAN = nieznana.
func get_value(path: String) -> float:
	var parts: PackedStringArray = path.split("/")
	if parts.size() == 2 and parts[0] in ENGINE_FIELDS and parts[1].is_valid_int():
		var i: int = int(parts[1])
		if i < 0 or i >= engines.size():
			return NAN
		var e: EngineControls = engines[i]
		match parts[0]:
			"throttle": return e.throttle
			"prop_lever": return e.prop_lever
			"mixture": return float(e.mixture)
			"cowl_flaps": return e.cowl_flaps
			"ignition": return 1.0 if e.ignition else 0.0
			"starter": return 1.0 if e.starter else 0.0
			"energize": return 1.0 if e.energize else 0.0
			"mesh": return 1.0 if e.mesh else 0.0
			"feather": return 1.0 if e.feather else 0.0
			"boost": return e.boost
		return NAN
	match path:
		"gear_down": return 1.0 if gear_down else 0.0
		"flaps": return flaps
		"elevator_trim": return elevator_trim
		"aileron_trim": return aileron_trim
		"rudder_trim": return rudder_trim
		"parking_brake": return 1.0 if parking_brake else 0.0
		"tailwheel_lock": return 1.0 if tailwheel_lock else 0.0
		"boost": return engines[0].boost if not engines.is_empty() else NAN
	if systems != null and systems.has(StringName(path)):
		return systems.get_value(StringName(path))
	return NAN


func set_value(path: String, v: float) -> void:
	var parts: PackedStringArray = path.split("/")
	if parts.size() == 2 and parts[0] in ENGINE_FIELDS and parts[1].is_valid_int():
		var i: int = int(parts[1])
		if i < 0 or i >= engines.size():
			return
		var e: EngineControls = engines[i]
		match parts[0]:
			"throttle": e.throttle = clampf(v, 0.0, 1.0)
			"prop_lever": e.prop_lever = clampf(v, 0.0, 1.0)
			"mixture": e.mixture = clampi(roundi(v), 0, 2) as EngineControls.Mixture
			"cowl_flaps": e.cowl_flaps = clampf(v, 0.0, 1.0)
			"ignition": e.ignition = v > 0.5
			"starter": e.starter = v > 0.5
			"energize": e.energize = v > 0.5
			"mesh": e.mesh = v > 0.5
			"feather": e.feather = v > 0.5
			"boost": e.boost = clampf(v, 0.0, 10.0)
		return
	match path:
		"gear_down": gear_down = v > 0.5
		"flaps": flaps = clampf(v, 0.0, 1.0)
		"elevator_trim": elevator_trim = clampf(v, -1.0, 1.0)
		"aileron_trim": aileron_trim = clampf(v, -1.0, 1.0)
		"rudder_trim": rudder_trim = clampf(v, -1.0, 1.0)
		"parking_brake": parking_brake = v > 0.5
		"tailwheel_lock": tailwheel_lock = v > 0.5
		"boost":
			for e: EngineControls in engines:
				e.boost = clampf(v, 0.0, 10.0)
		_:
			if systems != null:
				systems.set_value(StringName(path), v)


func copy_from(o: ControlInputs) -> void:
	elevator = o.elevator
	aileron = o.aileron
	rudder = o.rudder
	flaps = o.flaps
	elevator_trim = o.elevator_trim
	aileron_trim = o.aileron_trim
	rudder_trim = o.rudder_trim
	brake_left = o.brake_left
	brake_right = o.brake_right
	parking_brake = o.parking_brake
	tailwheel_lock = o.tailwheel_lock
	gear_down = o.gear_down
	if o.systems != null:
		systems = o.systems
	ensure_engines(o.engines.size())
	for i: int in o.engines.size():
		engines[i].copy_from(o.engines[i])


func clamp_all() -> void:
	elevator = clampf(elevator, -1.0, 1.0)
	aileron = clampf(aileron, -1.0, 1.0)
	rudder = clampf(rudder, -1.0, 1.0)
	flaps = clampf(flaps, 0.0, 1.0)
	elevator_trim = clampf(elevator_trim, -1.0, 1.0)
	aileron_trim = clampf(aileron_trim, -1.0, 1.0)
	rudder_trim = clampf(rudder_trim, -1.0, 1.0)
	brake_left = clampf(brake_left, 0.0, 1.0)
	brake_right = clampf(brake_right, 0.0, 1.0)
	for e: EngineControls in engines:
		e.clamp_all()
