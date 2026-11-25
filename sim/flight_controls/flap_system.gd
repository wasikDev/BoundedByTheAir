## Klapy L/P z jednym silnikiem i wałem skrętnym (docs/AIRFRAME.md §5.3).
## Przecięty wał: ta strona stoi (a strumień ją składa), druga jedzie
## dalej — asymetria klap i przechylenie. Zablokowana śruba: cały układ
## staje, silnik ciągnie prąd zwarciowy (bezpiecznik w instalacji).
class_name FlapSystem
extends RefCounted

var d: FlapSystemData
## Położenie 0..1: [lewa, prawa].
var position: PackedFloat32Array = PackedFloat32Array([0.0, 0.0])
var tube_cut: Array[bool] = [false, false]
var jack_jammed: Array[bool] = [false, false]
var tube_health: PackedFloat32Array = PackedFloat32Array([1.0, 1.0])
## Silnik zablokowany (śruba): FDM podnosi obciążenie silnika klap.
var motor_stalled: bool = false


func _init(p_data: FlapSystemData) -> void:
	d = p_data


func asymmetry() -> float:
	return position[0] - position[1]


## `target` dźwignia 0..1, `step_frac` część pełnego skoku w tym kroku
## (z obrotów silnika: dt · tempo / czas cyklu), `q` [Pa].
func step(dt: float, target: float, step_frac: float, q: float) -> void:
	motor_stalled = (jack_jammed[0] and not tube_cut[0]) or (jack_jammed[1] and not tube_cut[1])
	for s: int in 2:
		if tube_cut[s]:
			# Bez napędu: śruba nie trzyma, strumień składa klapę.
			if not jack_jammed[s] and q > d.blowback_q_pa:
				position[s] = maxf(position[s] - d.blowback_rate * dt * clampf(q / (2.0 * d.blowback_q_pa), 0.5, 2.0), 0.0)
			continue
		if motor_stalled or jack_jammed[s]:
			continue
		position[s] = move_toward(position[s], target, step_frac)


## Napęd zatrzymany po stronie s (uszkodzenie wału).
func damage_tube(side: int, energy_j: float, rng: RandomNumberGenerator) -> void:
	tube_health[side] = maxf(tube_health[side] - energy_j / 3000.0 - rng.randf_range(0.2, 0.6), 0.0)
	if tube_health[side] <= 0.0:
		tube_cut[side] = true


func damage_jack(side: int, rng: RandomNumberGenerator) -> void:
	if rng.randf() < 0.6:
		jack_jammed[side] = true
	else:
		tube_cut[side] = true
