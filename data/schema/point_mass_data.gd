## Ładunek skupiony (załoga, bomby, amunicja): masa przy pełnym
## napełnieniu i punkt w układzie samolotu. Napełnienie 0..1 zmienia się
## w locie (zużycie amunicji, zrzut bomb, przejście załoganta).
class_name PointMassData
extends SimData

enum Kind { CREW, BOMBS, AMMO, OTHER }

@export var name: StringName = &""
@export var kind: Kind = Kind.OTHER
@export var position: Vector3 = Vector3.ZERO
@export var mass_kg: float = 0.0
@export var default_fill: float = 1.0


func validate() -> PackedStringArray:
	var errors: PackedStringArray = super.validate()
	_require_positive(errors, "%s/%s" % [_label(), name], "mass_kg", mass_kg)
	return errors
