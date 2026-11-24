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
## Model: podłoga y = 0.2, tylna gródź z = 1.62 (-Z do przodu). Nos
## wysunięty o SHIFT przed podłogę kokpitu (z = -5.65), żeby silniki nie
## były na wyciągnięcie ręki; między nim a kokpitem jest przejście (Tunnel).
const SHIFT: float = 1.2
const OFFSET: Vector3 = Vector3(0.0, -1.35, -6.865 - SHIFT)
const DECK_FRONT_Z: float = -5.65
## Przejście: szerokość, podłoga i sufit.
const TUNNEL_HALF_X: float = 0.55
const TUNNEL_FLOOR_Y: float = -1.2
const TUNNEL_TOP_Y: float = -0.12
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
	n.show_in_nose.append(n._build_tunnel(parent))
	for mi: Node in n.model.find_children("*", "MeshInstance3D", true, false):
		(mi as MeshInstance3D).cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		for pre: String in HIDDEN_PREFIXES:
			if String(mi.name).begins_with(pre):
				mi.queue_free()
	return n


## Przejście pod kokpitem od tylnej grodzi modelu do przodu podłogi
## kokpitu: ściany, podłoga z desek, sufit, wręgi i lampka.
func _build_tunnel(parent: Node3D) -> Node3D:
	var t: Node3D = Node3D.new()
	t.name = "NoseTunnel"
	parent.add_child(t)
	var z0: float = to_aircraft(Vector3(0.0, 0.0, 1.62)).z
	var z1: float = DECK_FRONT_Z
	var len: float = z1 - z0
	var zc: float = 0.5 * (z0 + z1)
	var olive: StandardMaterial3D = StandardMaterial3D.new()
	olive.albedo_color = Color(0.25, 0.27, 0.18)
	olive.roughness = 0.85
	var wood: StandardMaterial3D = StandardMaterial3D.new()
	wood.albedo_color = Color(0.42, 0.27, 0.14)
	wood.roughness = 0.8
	var rib: StandardMaterial3D = StandardMaterial3D.new()
	rib.albedo_color = Color(0.2, 0.22, 0.15)
	var h: float = TUNNEL_TOP_Y - TUNNEL_FLOOR_Y
	var yc: float = 0.5 * (TUNNEL_TOP_Y + TUNNEL_FLOOR_Y)
	_tbox(t, Vector3(0.0, TUNNEL_FLOOR_Y - 0.02, zc), Vector3(2.0 * TUNNEL_HALF_X, 0.04, len), wood, "TunnelFloor")
	_tbox(t, Vector3(0.0, TUNNEL_TOP_Y + 0.02, zc), Vector3(2.0 * TUNNEL_HALF_X, 0.04, len), olive, "TunnelCeiling")
	for sx: float in [-1.0, 1.0]:
		_tbox(t, Vector3(sx * (TUNNEL_HALF_X + 0.02), yc, zc), Vector3(0.04, h, len), olive, "TunnelWall")
	var k: int = 0
	var z: float = z0 + 0.3
	while z < z1 - 0.1:
		for sx2: float in [-1.0, 1.0]:
			_tbox(t, Vector3(sx2 * (TUNNEL_HALF_X - 0.01), yc, z), Vector3(0.03, h, 0.05), rib, "TunnelRib%d" % k)
		_tbox(t, Vector3(0.0, TUNNEL_TOP_Y - 0.01, z), Vector3(2.0 * TUNNEL_HALF_X, 0.03, 0.05), rib, "TunnelRibTop%d" % k)
		z += 0.4
		k += 1
	var lamp: OmniLight3D = OmniLight3D.new()
	lamp.name = "TunnelLight"
	lamp.position = Vector3(0.0, TUNNEL_TOP_Y - 0.08, zc)
	lamp.omni_range = 1.4
	lamp.light_energy = 0.5
	lamp.light_color = Color(1.0, 0.9, 0.7)
	t.add_child(lamp)
	return t


static func _tbox(parent: Node3D, c: Vector3, size: Vector3, m: Material, n: String) -> void:
	var mi: MeshInstance3D = MeshInstance3D.new()
	var b: BoxMesh = BoxMesh.new()
	b.size = size
	mi.mesh = b
	mi.material_override = m
	mi.position = c
	mi.name = n
	parent.add_child(mi)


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
