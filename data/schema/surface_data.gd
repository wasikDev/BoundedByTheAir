## Jeden panel aerodynamiczny (strip theory) albo element oporu kadłuba.
##
## Układ samolotu (jak w Godot): X w prawo, Y w górę, -Z do przodu,
## początek w punkcie odniesienia (nie w środku ciężkości — ten jest w
## AircraftData i zmienia się w locie).
class_name SurfaceData
extends SimData

enum Kind { LIFTING, BODY_DRAG }
enum ControlSurface { NONE, ELEVATOR, AILERON_LEFT, AILERON_RIGHT, RUDDER, FLAP }

@export var name: StringName = &""
@export var kind: Kind = Kind.LIFTING
## Punkt 1/4 cięciwy panelu w układzie samolotu [m].
@export var position: Vector3 = Vector3.ZERO
@export var span_m: float = 1.0
@export var chord_m: float = 1.0
## Normalna panelu (kierunek dodatniej siły nośnej przy małych kątach).
## Skrzydło: ~(0,1,0) z wzniosem; statecznik pionowy: (1,0,0) lub (-1,0,0).
@export var normal: Vector3 = Vector3.UP
## Kąt zaklinowania [deg] (dodatni = krawędź natarcia w górę).
@export var incidence_deg: float = 0.0
@export var airfoil: AirfoilData
## Ster na tym panelu i jego maksymalne wychylenie [deg].
@export var control: ControlSurface = ControlSurface.NONE
@export var control_max_deg: float = 0.0
## Skuteczność steru (tau): zmiana efektywnego kąta natarcia na stopień
## wychylenia; dla steru 25–30% cięciwy ok. 0.45–0.55.
@export var control_effectiveness: float = 0.5
## Dodatkowy opór steru przy pełnym wychyleniu.
@export var control_cd_full: float = 0.03
## Klapa (control = FLAP): przy pełnym wychyleniu przyrost CL, CM
## i obniżenie kąta przeciągnięcia (zamiast przesunięcia kąta natarcia,
## które przeciągałoby panel). Klapy krokodylowe B-17: HIST-TODO.
@export var flap_delta_cl: float = 0.0
@export var flap_delta_cm: float = 0.0
@export var flap_stall_shift_deg: float = 0.0
## Wydłużenie i współczynnik Oswalda do oporu indukowanego CDi = CL²/(π e AR).
@export var aspect_ratio: float = 7.5
@export var oswald_e: float = 0.8
## Część kąta natarcia skrzydła widziana przez ten panel jako odchylenie
## strumienia w dół (downwash), np. 0.4 dla usterzenia poziomego.
@export var downwash_factor: float = 0.0
## Grupa turbulencji: -1 lewa, +1 prawa strona, 0 środek (gradient podmuchu).
@export var gust_side: int = 0
## BODY_DRAG: powierzchnia oporu f = CD * S [m^2].
@export var drag_area_m2: float = 0.0


func area_m2() -> float:
	return span_m * chord_m


func validate() -> PackedStringArray:
	var errors: PackedStringArray = PackedStringArray()
	var label: String = "%s/%s" % [_label(), name]
	if kind == Kind.LIFTING:
		_require_positive(errors, label, "span_m", span_m)
		_require_positive(errors, label, "chord_m", chord_m)
		if airfoil == null:
			errors.append("%s: panel nośny bez airfoil" % label)
		if not is_equal_approx(normal.length(), 1.0):
			errors.append("%s: normal musi być wektorem jednostkowym" % label)
		if absf(normal.dot(Vector3.FORWARD)) > 0.01:
			errors.append("%s: normal musi być prostopadła do osi podłużnej" % label)
		if control != ControlSurface.NONE and control_max_deg <= 0.0:
			errors.append("%s: ster bez control_max_deg" % label)
	else:
		_require_positive(errors, label, "drag_area_m2", drag_area_m2)
	return errors
