## TYMCZASOWY napęd M1: źródło ciągu o stałej mocy z ograniczeniem ciągu
## statycznego. W M2 zastąpią go EngineData (Wright R-1820-97 z turbo)
## i PropellerData (Hamilton Standard). Nie udaje silnika: nie ma RPM,
## doładowania, temperatur ani awarii.
class_name ThrustData
extends SimData

@export var name: StringName = &""
## Punkt przyłożenia ciągu w układzie samolotu [m].
@export var position: Vector3 = Vector3.ZERO
## Kierunek ciągu (domyślnie do przodu).
@export var direction: Vector3 = Vector3.FORWARD
## Moc na wale przy pełnej przepustnicy [W] i sprawność śmigła.
@export var shaft_power_w: float = 0.0
@export var propeller_efficiency: float = 0.8
@export var static_thrust_n: float = 0.0
## Wysokość krytyczna doładowania [m]: do niej moc stała, wyżej spada z gęstością.
@export var critical_altitude_m: float = 7600.0


func validate() -> PackedStringArray:
	var errors: PackedStringArray = super.validate()
	var label: String = "%s/%s" % [_label(), name]
	_require_positive(errors, label, "shaft_power_w", shaft_power_w)
	_require_positive(errors, label, "static_thrust_n", static_thrust_n)
	if propeller_efficiency <= 0.0 or propeller_efficiency > 1.0:
		errors.append("%s: propeller_efficiency poza (0,1]" % label)
	return errors
