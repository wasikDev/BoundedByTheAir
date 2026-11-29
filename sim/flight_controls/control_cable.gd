## Gałąź pętli linek (docs/AIRFRAME.md §5.2): przecięta, postrzępiona
## (mniejsza sztywność, w końcu pęka pod obciążeniem), luz na krążku.
class_name ControlCable
extends SystemElement

var route: PackedVector3Array
var cut: bool = false
## Luz [deg wychylenia steru] (uszkodzony krążek, poluzowany napinacz).
var slack_deg: float = 0.0


func _init(p_id: StringName, p_route: PackedVector3Array) -> void:
	id = p_id
	route = p_route
	if not p_route.is_empty():
		position = p_route[p_route.size() / 2]


## Trafienie: odłamek/pocisk przecina linkę lub ją strzępi.
func take_hit(energy_j: float, rng: RandomNumberGenerator) -> void:
	# Pocisk (kilka kJ) zwykle przecina, ale bywa trafienie z boku (strzępi);
	# odłamek HE (80–500 J) zwykle tylko strzępi.
	if (energy_j > 600.0 and rng.randf() < 0.7) or rng.randf() < 0.15:
		cut = true
		health = 0.0
	else:
		health = maxf(health - rng.randf_range(0.1, 0.35), 0.2)
		slack_deg += rng.randf_range(0.5, 2.0)


## Postrzępiona linka pęka przy dużym napięciu (moment na zawiasie).
func check_tension(tension_nm: float, limit_nm: float) -> bool:
	if cut or health >= 1.0:
		return false
	if absf(tension_nm) > limit_nm * health:
		cut = true
		health = 0.0
		return true
	return false
