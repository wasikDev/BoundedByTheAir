## Bezpiecznik/wyłącznik w obwodzie (model cieplny I²t, patrz DcProtectionData).
class_name CircuitProtection
extends RefCounted

## Chłodzenie elementu topikowego poniżej prądu znamionowego [1/s].
const COOL_RATE: float = 0.5

var d: DcProtectionData
var heat: float = 0.0
var blown: bool = false


func _init(p_data: DcProtectionData) -> void:
	d = p_data


func step(current_a: float, dt: float) -> void:
	if blown or d.rating_a <= 0.0:
		return
	var r: float = absf(current_a) / d.rating_a
	if r > 1.0:
		heat += (r * r - 1.0) * dt
	else:
		heat = maxf(heat - COOL_RATE * dt, 0.0)
	if heat >= d.i2t_factor:
		blown = true


## Wyłącznik: reset przyciskiem. Bezpiecznik: tylko `replace()`.
func reset() -> bool:
	if not d.resettable:
		return false
	blown = false
	heat = 0.0
	return true


## Wymiana bezpiecznika na nowy (zapas z ekwipunku).
func replace() -> void:
	blown = false
	heat = 0.0
