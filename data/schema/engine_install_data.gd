## Zabudowa jednego zespołu napędowego: silnik + śmigło w punkcie samolotu.
class_name EngineInstallData
extends SimData

@export var name: StringName = &""
## Piasta śmigła w układzie samolotu [m].
@export var position: Vector3 = Vector3.ZERO
## Kierunek ciągu (oś śmigła), domyślnie do przodu.
@export var direction: Vector3 = Vector3.FORWARD
@export var engine: EngineData
@export var propeller: PropellerData


func validate() -> PackedStringArray:
	var errors: PackedStringArray = super.validate()
	var label: String = "%s/%s" % [_label(), name]
	if engine == null or propeller == null:
		errors.append("%s: brak engine albo propeller" % label)
		return errors
	errors.append_array(engine.validate())
	errors.append_array(propeller.validate())
	return errors
