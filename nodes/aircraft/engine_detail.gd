## Szczegółowe silniki Wright R-1820 w gondolach R76 (model z Rodin Gen-2.5-Max,
## tools/trim_rodin_engine.py) zamiast uproszczonej gwiazdy z modelu skrzydeł,
## oraz górna połówka osłony silnika na zawiasie: `set_cowl_open(i, 0..1)`
## otwiera ją płynnie (zawias wzdłuż gondoli po stronie zewnętrznej).
##
## Wszystko liczone z węzłów modelu (Gondola_N, Smiglo_N, Oslona_silnika__*),
## więc wymiana skrzydeł na nowszą wersję nie wymaga zmian, dopóki nazwy zostają.
class_name EngineDetail
extends Node3D

const ENGINE_SCENE: String = "res://assets/models/b17g/exterior/r1820/silnik_r1820.glb"
## Uproszczona gwiazda z modelu skrzydeł: chowana pod nowym silnikiem.
const HIDE: PackedStringArray = ["Cylindry_gwiazdy__Czern", "Zebra_chlodzace__Okucie", "Osprzet_frontowy__Stal"]
const COWL_UPPER: String = "Oslona_silnika__Kamuflaz"
## Łopata Hamilton Standard z Rodin (tools/prep_rodin_max.py lopata): +Y od
## nasady, cięciwa X; trzy na piaście w miejsce łopat i końcówek R76.
const BLADE_SCENE: String = "res://assets/models/b17g/exterior/r1820/lopata_hs.glb"
const OLD_BLADES: PackedStringArray = ["Lopaty__Grafit", "Zolte_koncowki__Zolty"]
const BLADE_ROOT_R: float = 0.14
const BLADE_PITCH_DEG: float = 28.0
## Model silnika (układ Rodin po obróbce): oś wału w (0, AXIS_Y), płaszczyzna
## cylindrów z = RING_Z, przód +Z, średnica gwiazdy MODEL_DIAMETER.
const MODEL_DIAMETER: float = 1.674
const AXIS_Y: float = 0.15
const RING_Z: float = 0.1
## R-1820: średnica ok. 1,38 m; w osłonie R76 (ok. 1,45 m) mieści się 1,30 m.
const RING_DIAMETER: float = 1.30
const COWL_OPEN_DEG: float = 110.0
const COWL_SPEED: float = 0.8  # pełne otwarcie w ok. 1,25 s

## Zawiasy górnych połówek osłon, kolejność jak silniki (Gondola_1..4).
var hinges: Array[Node3D] = []
var _side: PackedFloat32Array = []
var _open: PackedFloat32Array = []
var _target: PackedFloat32Array = []


static func available() -> bool:
	return ResourceLoader.exists(ENGINE_SCENE)


## Wstawia silniki do modelu zewnętrznego (węzeł z Skrzydla_R76). null, gdy
## brak modelu silnika albo gondoli.
static func build(model: Node) -> EngineDetail:
	if model == null or not available():
		return null
	var wings: Node3D = model.find_child("Skrzydla_R76", true, false) as Node3D
	if wings == null:
		return null
	var scene: PackedScene = load(ENGINE_SCENE) as PackedScene
	var ed: EngineDetail = EngineDetail.new()
	ed.name = "EngineDetail"
	model.add_child(ed)
	for i: int in range(1, 5):
		var gondola: Node3D = wings.get_node_or_null("Gondola_%d" % i) as Node3D
		var prop: Node3D = wings.get_node_or_null("Smiglo_%d" % i) as Node3D
		if gondola == null or prop == null:
			continue
		ed._fit(scene, wings, gondola, prop)
		_blades(prop)
	ed.set_process(false)
	return ed


func _fit(scene: PackedScene, wings: Node3D, gondola: Node3D, prop: Node3D) -> void:
	# Płaszczyzna cylindrów: środek starej gwiazdy (w układzie Skrzydla_R76).
	var ring_z: float = prop.position.z
	for n: String in HIDE:
		var mi: MeshInstance3D = _child(gondola, n)
		if mi == null:
			continue
		if n == HIDE[0]:
			ring_z = (gondola.transform * mi.transform * mi.get_aabb()).get_center().z
		mi.visible = false
	var s: float = RING_DIAMETER / MODEL_DIAMETER
	var b: Basis = Basis(Vector3.UP, PI).scaled(Vector3.ONE * s)  # przód modelu +Z -> -Z samolotu
	var axis: Vector3 = Vector3(prop.position.x, prop.position.y, ring_z)
	var engine: Node3D = scene.instantiate() as Node3D
	engine.name = "Silnik_R1820_" + String(gondola.name).trim_prefix("Gondola_")
	wings.add_child(engine)
	for mi: Node in engine.find_children("*", "MeshInstance3D", true, false):
		mi.set_meta(&"own_material", true)  # tekstury PBR Rodin zostają (CockpitCabin.apply_exterior_cutaway)
	engine.transform = Transform3D(b, axis - b * Vector3(0.0, AXIS_Y, RING_Z))
	# Zawias górnej połówki osłony: dolna krawędź po stronie zewnętrznej (od kadłuba).
	var upper: MeshInstance3D = _child(gondola, COWL_UPPER)
	var side: float = signf(prop.position.x) if prop.position.x != 0.0 else 1.0
	if upper == null:
		return
	var box: AABB = gondola.transform * upper.transform * upper.get_aabb()
	var hinge: Node3D = Node3D.new()
	hinge.name = "Zawias_oslony_" + String(gondola.name).trim_prefix("Gondola_")
	wings.add_child(hinge)
	var edge_x: float = box.end.x if side > 0.0 else box.position.x
	hinge.position = Vector3(edge_x, box.position.y, box.get_center().z)
	var local: Transform3D = gondola.transform * upper.transform  # w układzie Skrzydla_R76
	upper.owner = null
	upper.get_parent().remove_child(upper)
	hinge.add_child(upper)
	upper.transform = hinge.transform.affine_inverse() * local
	hinges.append(hinge)
	_side.append(side)
	_open.append(0.0)
	_target.append(0.0)


## Trzy łopaty z Rodin na piaście `prop` (przed PropDisc.attach, który zbiera
## siatki łopat do rozmycia), stare łopaty i końcówki R76 usunięte.
static func _blades(prop: Node3D) -> void:
	if not ResourceLoader.exists(BLADE_SCENE):
		return
	for base: String in OLD_BLADES:
		var old: MeshInstance3D = _child(prop, base)
		if old != null:
			prop.remove_child(old)
			old.free()
	var scene: PackedScene = load(BLADE_SCENE) as PackedScene
	for k: int in 3:
		var b: Node3D = scene.instantiate() as Node3D
		b.name = "Lopata_%d" % k
		var spin: Basis = Basis(Vector3.BACK, TAU * k / 3.0)
		b.transform = Transform3D(spin * Basis(Vector3.UP, deg_to_rad(BLADE_PITCH_DEG)), spin * Vector3(0.0, BLADE_ROOT_R, 0.0))
		prop.add_child(b)
		for mi: Node in b.find_children("*", "MeshInstance3D", true, false):
			mi.set_meta(&"own_material", true)


## Siatka gondoli po nazwie z modelu; import Godota dokleja numer do
## powtórzonych nazw (Oslona_silnika__Kamuflaz2 w Gondola_1 itd.).
static func _child(gondola: Node, base: String) -> MeshInstance3D:
	for c: Node in gondola.get_children():
		var nm: String = String(c.name)
		if c is MeshInstance3D and (nm == base or (nm.begins_with(base) and nm.substr(base.length()).is_valid_int())):
			return c as MeshInstance3D
	return null


## Otwarcie osłony silnika i (1..4 jak Gondola_N): 0 zamknięta, 1 otwarta.
## `instant` ustawia od razu (zrzuty, testy), inaczej rusza płynnie.
func set_cowl_open(i: int, amount: float, instant: bool = false) -> void:
	var k: int = i - 1
	if k < 0 or k >= hinges.size():
		return
	_target[k] = clampf(amount, 0.0, 1.0)
	if instant:
		_open[k] = _target[k]
		_apply(k)
	set_process(true)


func is_cowl_open(i: int) -> bool:
	var k: int = i - 1
	return k >= 0 and k < _target.size() and _target[k] > 0.5


func _process(dt: float) -> void:
	var moving: bool = false
	for k: int in hinges.size():
		if _open[k] == _target[k]:
			continue
		_open[k] = move_toward(_open[k], _target[k], COWL_SPEED * dt)
		_apply(k)
		moving = true
	if not moving:
		set_process(false)


func _apply(k: int) -> void:
	var t: float = _open[k]
	var eased: float = t * t * (3.0 - 2.0 * t)
	hinges[k].rotation = Vector3(0.0, 0.0, -_side[k] * deg_to_rad(COWL_OPEN_DEG) * eased)
