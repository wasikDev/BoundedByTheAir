## Model nosa użytkownika (assets/models/b17g/nose/b17_nose.glb, "B-17F Nose
## Rev29"): oszklenie, poszycie z wręgami, podłoga, fotele bombardiera
## i nawigatora, celownik, stół nawigatora, tablice boczne, karabiny
## policzkowe. Wstawiany w układzie samolotu (skala SCALE, przesunięcie
## OFFSET): podłoga modelu na podłodze nosa, tylna gródź tuż przed podłogą
## kokpitu.
##
## Model jest szerszy i dłuższy niż nos modelu zewnętrznego (zewnętrzny
## model AI ma za krótki nos), więc widać go tylko z kamery w nosie;
## z kokpitu i z zewnątrz widać nos modelu zewnętrznego.
class_name NoseModel
extends Node3D

const MODEL_PATH: String = "res://assets/models/b17g/nose/b17_nose.glb"
const SCALE: float = 0.75
## Model: podłoga y = 0.2, tylna gródź z = 1.62 (-Z do przodu).
const OFFSET: Vector3 = Vector3(0.0, -1.35, -6.865)
## Kamera w nosie: przed tą płaszczyzną i poniżej podłogi kokpitu.
const CAMERA_MAX_Z: float = -5.6
const CAMERA_MAX_Y: float = 0.4
## Części modelu ukrywane (prefiks nazwy węzła): karabin na przedniej szybie.
const HIDDEN_PREFIXES: PackedStringArray = ["MG50_Front_Display_Prop"]

var model: Node3D
## Węzły pokazywane tylko poza nosem (np. wierzch nosa kabiny).
var hide_in_nose: Array[Node3D] = []
## Węzły pokazywane tylko w nosie (razem z modelem).
var show_in_nose: Array[Node3D] = []
var _in_nose: bool = true


static func to_aircraft(p: Vector3) -> Vector3:
	return p * SCALE + OFFSET


static func exists() -> bool:
	return ResourceLoader.exists(MODEL_PATH)


static func build(parent: Node3D) -> NoseModel:
	var n: NoseModel = NoseModel.new()
	n.name = "NoseModel"
	parent.add_child(n)
	n.model = (load(MODEL_PATH) as PackedScene).instantiate() as Node3D
	n.model.name = "Model"
	n.model.transform = Transform3D(Basis.IDENTITY.scaled(Vector3.ONE * SCALE), OFFSET)
	n.add_child(n.model)
	for mi: Node in n.model.find_children("*", "MeshInstance3D", true, false):
		(mi as MeshInstance3D).cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		for pre: String in HIDDEN_PREFIXES:
			if String(mi.name).begins_with(pre):
				mi.queue_free()
	return n


## Czy kamera jest w nosie (układ samolotu).
static func camera_in_nose(cam_local: Vector3) -> bool:
	return cam_local.z < CAMERA_MAX_Z and cam_local.y < CAMERA_MAX_Y and absf(cam_local.x) < 1.2


func _process(_dt: float) -> void:
	var ac: AircraftNode = _aircraft()
	if ac == null:
		return
	# Oko z PlayerCrewController (bez opóźnienia interpolacji kamery).
	var inside: bool = not is_nan(ac.view_local.x) and camera_in_nose(ac.view_local)
	if inside == _in_nose:
		return
	_in_nose = inside
	model.visible = inside
	for n2: Node3D in show_in_nose:
		if is_instance_valid(n2):
			n2.visible = inside
	for n: Node3D in hide_in_nose:
		if is_instance_valid(n):
			n.visible = not inside


func _aircraft() -> AircraftNode:
	var p: Node = get_parent()
	while p != null and not (p is AircraftNode):
		p = p.get_parent()
	return p as AircraftNode
