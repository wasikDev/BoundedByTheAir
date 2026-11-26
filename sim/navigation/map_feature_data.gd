## Obiekt na mapie misji: strefa flaku (koło), miasto, radiolatarnia.
## Położenie i promień w milach.
class_name MapFeatureData
extends Resource

enum Kind { FLAK, TOWN, BEACON, AIRFIELD, FIGHTERS }

@export var kind: Kind = Kind.TOWN
@export var title: String = ""
@export var position: Vector2 = Vector2.ZERO
@export var radius_mi: float = 0.0
## Siła (flak: 0..1, gęstość ognia; miasto: wielkość znaku).
@export var strength: float = 1.0


static func make(p_kind: Kind, p_title: String, p_pos: Vector2, p_r: float = 0.0, p_strength: float = 1.0) -> MapFeatureData:
	var f: MapFeatureData = MapFeatureData.new()
	f.kind = p_kind
	f.title = p_title
	f.position = p_pos
	f.radius_mi = p_r
	f.strength = p_strength
	return f
