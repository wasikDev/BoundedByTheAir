## Element nośny w locie (docs/AIRFRAME.md §5.1): wytrzymałość 0..1
## (trafienia, ogień, zmęczenie), pęknięcie, udział w nośności przekroju.
class_name StructureMember
extends SystemElement

## Rozwój pęknięcia uszkodzonego elementu powyżej 2/3 obciążenia [1/s].
const FATIGUE_RATE: float = 0.02

var d: StructureMemberData
var failed: bool = false
## Ostatni wskaźnik obciążenia przekroju (moment / nośność).
var load_ratio: float = 0.0


func _init(p_data: StructureMemberData) -> void:
	d = p_data
	id = p_data.id
	position = (p_data.from + p_data.to) * 0.5
	zone = p_data.section


func capacity_share() -> float:
	return 0.0 if failed else d.share * health


func take_energy(energy_j: float) -> void:
	health = maxf(health - energy_j / maxf(d.toughness_j, 1.0), 0.0)
	if health <= 0.0:
		failed = true


## Zmęczenie: tylko uszkodzony element, tylko przy dużym obciążeniu.
func fatigue(dt: float, ratio: float) -> void:
	load_ratio = ratio
	if failed or health >= 1.0 or ratio < 0.67:
		return
	health = maxf(health - FATIGUE_RATE * (ratio - 0.67) * dt * (2.0 - health), 0.0)
	if health <= 0.0:
		failed = true
