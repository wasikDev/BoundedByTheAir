## Szyna sieci DC: napięcie względem masy.
class_name DcBus
extends SystemElement

var d: DcBusData
var voltage: float = 0.0


func _init(p_data: DcBusData) -> void:
	d = p_data
	id = p_data.id
	position = p_data.position
	zone = p_data.zone
