## Zegar symulacji o stałym kroku. Jedno źródło prawdy o czasie dla
## wszystkich systemów; wolne systemy (tlen, temperatura) liczą się co
## N-ty krok przez `is_due()`.
##
## W grze krokiem steruje `_physics_process` (120 Hz z project.godot),
## w testach headless wywołujemy `advance()` ręcznie.
class_name SimClock
extends RefCounted

const DEFAULT_RATE_HZ: int = 120

var rate_hz: int
var dt: float
var tick: int = 0


func _init(p_rate_hz: int = DEFAULT_RATE_HZ) -> void:
	assert(p_rate_hz > 0, "SimClock: rate_hz musi być > 0")
	rate_hz = p_rate_hz
	dt = 1.0 / float(p_rate_hz)


## Czas symulacji w sekundach, liczony z licznika kroków (bez dryfu sumowania).
func time() -> float:
	return float(tick) * dt


func advance(steps: int = 1) -> void:
	tick += steps


## Czy system odświeżany z częstotliwością `hz` ma liczyć się w tym kroku.
## `hz` musi dzielić rate_hz (np. 60, 30, 10, 2, 1).
func is_due(hz: int) -> bool:
	var divider: int = divider_for(hz)
	return tick % divider == 0


func divider_for(hz: int) -> int:
	assert(hz > 0 and hz <= rate_hz and rate_hz % hz == 0,
			"SimClock: %d Hz nie dzieli %d Hz" % [hz, rate_hz])
	return rate_hz / hz
