## Model myśliwca z paczek użytkownika (glTF: nos w +Z, koła na Y=0,
## pozycja postojowa z ogonem na ziemi): Bf 109 G-6 (assets/models/bf109g6)
## i Fw 190 A-6 (assets/models/fw190a6). Oba mają te same
## nazwy węzłów (Smiglo*, Podwozie*, Skrzydlo_±1*, Statecznik*).
##
## Dwa ustawienia:
##   FLIGHT — układ lotu: środek ciężkości w (0,0,0), -Z do przodu, oś
##            kadłuba pozioma (model obrócony o kąt postojowy),
##            podwozie schowane, śmigło kręci się wokół osi piasty;
##   PARKED — na ziemi: koła na Y=0, nos w -Z (scenografia lotniska).
## Wyloty luf, strefy trafień i punkty efektów w układzie FLIGHT (FighterData).
class_name FighterModel
extends Node3D

## Typ -> [plik, kąt postojowy osi kadłuba [°], CG w glTF, piasta śmigła w glTF].
const SPECS: Dictionary = {
	&"bf109g6": ["res://assets/models/bf109g6/bf109_g6.glb", 10.5, Vector3(0.0, 0.95, 0.9), Vector3(0.0, 1.715, 3.8)],
	# Fw 190 A-6: wyższe podwozie, oś kadłuba (piasta → usterzenie) ok. 13°.
	&"fw190a6": ["res://assets/models/fw190a6/fw190_a6.glb", 13.0, Vector3(0.0, 1.7, 1.6), Vector3(0.0, 2.46, 3.6)],
}

static var _scenes: Dictionary = {}

var type_id: StringName = &"bf109g6"
var model: Node3D
var prop_hub: Node3D
var gear: Array[Node3D] = []
var parked: bool = false
## Obroty śmigła [obr/s] (ustawia FighterNode z mocy).
var prop_rps: float = 0.0


static func flight_transform(p_type: StringName = &"bf109g6") -> Transform3D:
	var sp: Array = SPECS[p_type]
	var b: Basis = Basis(Vector3.UP, PI) * Basis(Vector3.RIGHT, deg_to_rad(float(sp[1])))
	return Transform3D(b, -(b * (sp[2] as Vector3)))


static func create(p_parked: bool = false, p_type: StringName = &"bf109g6") -> FighterModel:
	var m: FighterModel = FighterModel.new()
	m.name = "Bf109" if p_type == &"bf109g6" else "Fw190"
	m.type_id = p_type
	m.parked = p_parked
	return m


func _ready() -> void:
	if not _scenes.has(type_id):
		_scenes[type_id] = load(String(SPECS[type_id][0])) as PackedScene
	model = (_scenes[type_id] as PackedScene).instantiate() as Node3D
	model.name = "Model"
	add_child(model)
	if parked:
		# Nos w -Z jak reszta gry; koła zostają na Y=0.
		model.transform = Transform3D(Basis(Vector3.UP, PI), Vector3.ZERO)
	else:
		model.transform = flight_transform(type_id)
	_collect_parts()
	if not parked:
		for g: Node3D in gear:
			g.visible = false
		_build_prop_hub()


func _collect_parts() -> void:
	for n: Node in model.find_children("*", "MeshInstance3D", true, false):
		var mi: MeshInstance3D = n as MeshInstance3D
		if String(mi.name).begins_with("Podwozie"):
			gear.append(mi)


## Śmigło (wszystkie siatki „Smiglo*”) pod węzłem w osi piasty.
func _build_prop_hub() -> void:
	var inner: Node3D = model.get_child(0) as Node3D if model.get_child_count() > 0 else model
	prop_hub = Node3D.new()
	prop_hub.name = "PropHub"
	inner.add_child(prop_hub)
	# Oś obrotu = oś kadłuba (w glTF uniesiona o kąt postojowy): lokalne +Z huba.
	var pitch: float = deg_to_rad(float(SPECS[type_id][1]))
	var ax: Vector3 = Vector3(0.0, sin(pitch), cos(pitch))
	var b: Basis = Basis.looking_at(-ax, Vector3.UP)
	prop_hub.transform = Transform3D(b, SPECS[type_id][3] as Vector3)
	for n: Node in model.find_children("Smiglo*", "MeshInstance3D", true, false):
		var mi: MeshInstance3D = n as MeshInstance3D
		# Siatki leżą w węźle `inner` (glTF): przenieś pod piastę, ten sam wygląd.
		var local: Transform3D = prop_hub.transform.affine_inverse() * mi.transform
		mi.get_parent().remove_child(mi)
		prop_hub.add_child(mi)
		mi.transform = local


func _process(dt: float) -> void:
	if prop_hub != null and prop_rps > 0.0:
		prop_hub.rotate_object_local(Vector3.BACK, prop_rps * TAU * dt)


## Siatki modelu (do zasłaniania/wyłączania cieni w tle).
func meshes() -> Array[MeshInstance3D]:
	var out: Array[MeshInstance3D] = []
	for n: Node in model.find_children("*", "MeshInstance3D", true, false):
		out.append(n as MeshInstance3D)
	return out


## Zasięg widoczności siatek (daleko: myśliwiec znika, ale smugi zostają).
func set_visibility_end(m: float) -> void:
	for mi: MeshInstance3D in meshes():
		mi.visibility_range_end = m
