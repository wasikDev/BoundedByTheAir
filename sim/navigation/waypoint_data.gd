## Punkt trasy misji. Położenie na mapie w milach (wschód, północ).
class_name WaypointData
extends Resource

enum Kind { BASE, ASSEMBLY, ROUTE, IP, TARGET, RALLY, HOME }

@export var id: StringName = &""
@export var kind: Kind = Kind.ROUTE
@export var title: String = ""
@export var position: Vector2 = Vector2.ZERO
## Wysokość planowa, na której samolot ma być nad punktem [ft].
@export var altitude_ft: float = 0.0
## Krążenie nad punktem [min] (zbiórka nad radiolatarnią, oczekiwanie).
@export var hold_min: float = 0.0
## Punkt z odprawy: nawigator nie może go przesunąć ani usunąć.
@export var fixed: bool = false


func copy() -> WaypointData:
	return duplicate() as WaypointData


static func make(p_id: StringName, p_kind: Kind, p_title: String, p_pos: Vector2, p_alt: float, p_fixed: bool, p_hold: float = 0.0) -> WaypointData:
	var w: WaypointData = WaypointData.new()
	w.id = p_id
	w.kind = p_kind
	w.title = p_title
	w.position = p_pos
	w.altitude_ft = p_alt
	w.fixed = p_fixed
	w.hold_min = p_hold
	return w
