## Element sterujący w kokpicie, którego dotyka się myszą (celownik).
## `binding` to ścieżka w ControlInputs (patrz ControlInputs.get_value).
##
## LEVER: dźwignia przesuwana wzdłuż `travel_axis` (przeciąganie myszą).
## TOGGLE: przełącznik 0/1 (klik). BUTTON: wciśnięty, dopóki trzymasz.
## KNOB: pokrętło (przeciąganie), wartość min..max.
## ROCKER: przełącznik chwilowy -1/0/+1 (góra/dół trzymane) zmienia
## wartość z prędkością `rate` (np. klapy).
class_name CockpitControlData
extends SimData

enum Kind { LEVER, TOGGLE, BUTTON, KNOB, ROCKER }

@export var name: StringName = &""
@export var title: String = ""
@export var kind: Kind = Kind.LEVER
@export var binding: String = ""
@export var position: Vector3 = Vector3.ZERO
## Kierunek i długość ruchu dźwigni (pełny zakres).
@export var travel_axis: Vector3 = Vector3.FORWARD
@export var travel_m: float = 0.12
@export var min_value: float = 0.0
@export var max_value: float = 1.0
## Liczba położeń (0 = płynnie), np. mieszanka 3.
@export var steps: int = 0
@export var rate: float = 0.25
@export var pick_radius_m: float = 0.025
@export var color: Color = Color(0.15, 0.15, 0.15)


func validate() -> PackedStringArray:
	var errors: PackedStringArray = super.validate()
	if binding.is_empty():
		errors.append("%s/%s: brak binding" % [_label(), name])
	return errors
