## Dane jednego typu samolotu. Kod gry nie zna słowa "B-17":
## inny samolot to inny katalog w `data/aircraft/`.
##
## M0 zawiera tylko wielkości ogólne. Kolejne etapy dodają odnośniki do
## SurfaceData, EngineData, TankData itd. (patrz docs/ARCHITECTURE.md).
class_name AircraftData
extends SimData

@export var id: StringName = &""
@export var display_name: String = ""
@export_group("Masy [kg]")
@export var empty_mass_kg: float = 0.0
@export var max_takeoff_mass_kg: float = 0.0
@export_group("Geometria [m]")
@export var wingspan_m: float = 0.0
@export var length_m: float = 0.0
@export var wing_area_m2: float = 0.0
@export_group("Załoga")
@export var crew_stations: int = 0


func validate() -> PackedStringArray:
	var errors: PackedStringArray = super.validate()
	var label: String = _label()
	if id == &"":
		errors.append("%s: brak 'id'" % label)
	if display_name.strip_edges().is_empty():
		errors.append("%s: brak 'display_name'" % label)
	_require_positive(errors, label, "empty_mass_kg", empty_mass_kg)
	_require_positive(errors, label, "max_takeoff_mass_kg", max_takeoff_mass_kg)
	_require_positive(errors, label, "wingspan_m", wingspan_m)
	_require_positive(errors, label, "length_m", length_m)
	_require_positive(errors, label, "wing_area_m2", wing_area_m2)
	if max_takeoff_mass_kg <= empty_mass_kg:
		errors.append("%s: max_takeoff_mass_kg musi być większa niż empty_mass_kg" % label)
	if crew_stations <= 0:
		errors.append("%s: crew_stations musi być > 0" % label)
	return errors


## Średnia cięciwa aerodynamiczna (przybliżenie: S / b).
func mean_chord_m() -> float:
	return wing_area_m2 / wingspan_m


func aspect_ratio() -> float:
	return wingspan_m * wingspan_m / wing_area_m2
