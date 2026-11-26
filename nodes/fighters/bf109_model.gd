## Model Bf 109 G-6 z paczki użytkownika (assets/models/bf109g6, glTF:
## nos w +Z, koła na Y=0, pozycja postojowa z ogonem na ziemi).
##
## Dwa ustawienia:
##   FLIGHT — układ lotu: środek ciężkości w (0,0,0), -Z do przodu, oś
##            kadłuba pozioma (model obrócony o kąt postojowy 10,5°),
##            podwozie schowane, śmigło kręci się wokół osi piasty;
##   PARKED — na ziemi: koła na Y=0, nos w -Z (scenografia lotniska).
## Wyloty luf i punkty efektów w układzie FLIGHT (FighterData.guns).
class_name Bf109Model
extends Node3D

const MODEL_PATH: String = "res://assets/models/bf109g6/bf109_g6.glb"
## Kąt postojowy (oś kadłuba względem ziemi) i środek ciężkości w glTF.
const PARKED_PITCH_DEG: float = 10.5
const CG_GLTF: Vector3 = Vector3(0.0, 0.95, 0.9)
## Piasta śmigła w glTF (środek kołpaka).
const HUB_GLTF: Vector3 = Vector3(0.0, 1.715, 3.8)

## Punkty efektów (układ FLIGHT).
const P_ENGINE: Vector3 = Vector3(0.0, 0.24, -1.47)
const P_EXHAUST_L: Vector3 = Vector3(-0.57, 0.25, -1.57)
const P_EXHAUST_R: Vector3 = Vector3(0.57, 0.25, -1.57)
const P_RADIATOR_L: Vector3 = Vector3(-1.45, -0.25, 0.75)
const P_RADIATOR_R: Vector3 = Vector3(1.45, -0.25, 0.75)
const P_OIL: Vector3 = Vector3(0.0, -0.35, -1.5)
const P_TANK: Vector3 = Vector3(0.0, 0.0, 1.8)
const P_PILOT_EYE: Vector3 = Vector3(0.0, 0.87, 1.11)

static var _scene: PackedScene

var model: Node3D
var prop_hub: Node3D
var gear: Array[Node3D] = []
var parked: bool = false
## Obroty śmigła [obr/s] (ustawia FighterNode z mocy).
var prop_rps: float = 0.0


static func flight_transform() -> Transform3D:
	var b: Basis = Basis(Vector3.UP, PI) * Basis(Vector3.RIGHT, deg_to_rad(PARKED_PITCH_DEG))
	return Transform3D(b, -(b * CG_GLTF))


static func create(p_parked: bool = false) -> Bf109Model:
	var m: Bf109Model = Bf109Model.new()
	m.name = "Bf109"
	m.parked = p_parked
	return m


func _ready() -> void:
	if _scene == null:
		_scene = load(MODEL_PATH) as PackedScene
	model = _scene.instantiate() as Node3D
	model.name = "Model"
	add_child(model)
	if parked:
		# Nos w -Z jak reszta gry; koła zostają na Y=0.
		model.transform = Transform3D(Basis(Vector3.UP, PI), Vector3.ZERO)
	else:
		model.transform = flight_transform()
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
	var ax: Vector3 = Vector3(0.0, sin(deg_to_rad(PARKED_PITCH_DEG)), cos(deg_to_rad(PARKED_PITCH_DEG)))
	var b: Basis = Basis.looking_at(-ax, Vector3.UP)
	prop_hub.transform = Transform3D(b, HUB_GLTF)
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
