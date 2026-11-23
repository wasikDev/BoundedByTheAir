## Zbiornik paliwa. `feeds_engine` = indeks silnika zasilanego bezpośrednio
## (-1: zbiornik przelewowy). `transfer_to` = indeks zbiornika, do którego
## paliwo przelewa się, gdy ma miejsce (Tokyo tanks -> zbiorniki zewnętrzne).
class_name TankData
extends SimData

@export var name: StringName = &""
@export var position: Vector3 = Vector3.ZERO
@export var capacity_l: float = 0.0
@export var feeds_engine: int = -1
@export var transfer_to: int = -1
@export var transfer_rate_l_s: float = 0.5
@export var self_sealing: bool = true
## Domyślne napełnienie 0..1 (ustawienie misji może zmienić).
@export var default_fill: float = 1.0


func validate() -> PackedStringArray:
	var errors: PackedStringArray = super.validate()
	_require_positive(errors, "%s/%s" % [_label(), name], "capacity_l", capacity_l)
	if default_fill < 0.0 or default_fill > 1.0:
		errors.append("%s/%s: default_fill poza 0..1" % [_label(), name])
	return errors
