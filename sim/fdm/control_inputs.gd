## Wejścia sterowe znormalizowane. Konwencja znaków:
## elevator +1 = drążek do siebie (nos w górę), aileron +1 = przechylenie
## w prawo, rudder +1 = nos w prawo, throttle 0..1 na każdy napęd, flaps 0..1.
class_name ControlInputs
extends RefCounted

var elevator: float = 0.0
var aileron: float = 0.0
var rudder: float = 0.0
var flaps: float = 0.0
var throttle: PackedFloat32Array = PackedFloat32Array()


func set_all_throttles(value: float, count: int) -> void:
	throttle.resize(count)
	throttle.fill(clampf(value, 0.0, 1.0))


func clamp_all() -> void:
	elevator = clampf(elevator, -1.0, 1.0)
	aileron = clampf(aileron, -1.0, 1.0)
	rudder = clampf(rudder, -1.0, 1.0)
	flaps = clampf(flaps, 0.0, 1.0)
	for i: int in throttle.size():
		throttle[i] = clampf(throttle[i], 0.0, 1.0)
