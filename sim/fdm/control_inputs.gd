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
var engines: Array[EngineControls] = []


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


func copy_from(o: ControlInputs) -> void:
	elevator = o.elevator
	aileron = o.aileron
	rudder = o.rudder
	flaps = o.flaps
	elevator_trim = o.elevator_trim
	aileron_trim = o.aileron_trim
	rudder_trim = o.rudder_trim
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
	for e: EngineControls in engines:
		e.clamp_all()
