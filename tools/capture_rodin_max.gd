## Narzędzie deweloperskie: zrzuty modeli Rodin Max w grze (Norden, karabiny
## M2, łopaty śmigieł) do reports/screens/rodin_max/. Kamera celuje w węzły
## znalezione w scenie (bez stałych współrzędnych):
##   VK_ICD_FILENAMES=/opt/lavapipe/lvp_icd.json xvfb-run -s "-screen 0 1600x900x24" \
##     godot --path . --resolution 1600x900 -s res://tools/capture_rodin_max.gd
extends SceneTree

const OUT: String = "res://reports/screens/rodin_max"
var _scene: Node
var _frame: int = 0
var _shots: Array = []


func _initialize() -> void:
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(OUT))
	_scene = (load("res://scenes/flight_test/flight_test.tscn") as PackedScene).instantiate()
	root.add_child(_scene)


## [nazwa, węzeł, przesunięcie kamery w układzie samolotu, przesunięcie celu, fov, z zewnątrz]
func _plan(a: AircraftNode) -> void:
	var specs: Array = [
		["fotel_skos", "Seat_Rodin_L", Vector3(0.9, 0.9, -0.9), Vector3(0, 0.45, 0), 60.0, false],
		["fotele_tyl", "Seat_Rodin_R", Vector3(-0.5, 1.0, 1.3), Vector3(-0.5, 0.4, 0), 65.0, false],
		["norden_skos", "Norden_fix_rodin", Vector3(0.45, 0.35, 0.55), Vector3(0, 0.12, 0), 50.0, false],
		["norden_bok", "Norden_fix_rodin", Vector3(-0.7, 0.2, 0.0), Vector3(0, 0.12, 0), 50.0, false],
		["m2_burta", "WaistGunL", Vector3(0.6, 0.35, 0.9), Vector3(0, 0, -0.3), 55.0, false],
		["m2_burta_bok", "WaistGunR", Vector3(-0.2, 0.3, 1.2), Vector3(0, 0, -0.4), 50.0, false],
		["m2_ogon", "TailGuns", Vector3(0.5, 0.4, -0.9), Vector3(0, 0, 0.3), 60.0, false],
		["m2_nos", "NoseGun", Vector3(0.5, 0.3, 0.7), Vector3(0, 0, -0.2), 60.0, false],
		["smiglo_1", "Smiglo_1", Vector3(-1.5, 0.8, -4.0), Vector3(0, 0, 0), 50.0, true],
		["smiglo_2_bok", "Smiglo_2", Vector3(-3.5, 0.3, -1.0), Vector3(0, 0, 0.5), 45.0, true],
		["silniki_przod", "Smiglo_2", Vector3(-1.0, 1.0, -7.0), Vector3(-1.5, 0, 0), 55.0, true]]
	var f: int = 50
	for s: Array in specs:
		var n: Node3D = a.find_child(s[1], true, false) as Node3D
		if n == null:
			print("brak węzła ", s[1])
			continue
		_shots.append([f, s[0], n, s[2], s[3], s[4], s[5]])
		f += 8


func _process(_dt: float) -> bool:
	_frame += 1
	var p: PlayerCrewController = _scene.get("player")
	if _frame == 30:
		for c: Node in _scene.find_children("*", "Control", true, false):
			(c as Control).visible = false
		p.set_process(false)
		p.aircraft.sim_frozen = true
		_plan(p.aircraft)
		# Śmigła stoją (bez rozmycia PropDisc), żeby było widać łopaty.
		for d: Node in p.aircraft.find_children("*", "PropDisc", true, false):
			(d as PropDisc).update_rpm(0.0)
		p.aircraft.prop_discs.clear()
		var names: Array = []
		for n: Node in p.aircraft.find_children("*", "FlexibleGun", true, false):
			names.append(n.name)
		print("karabiny: ", names)
	for s: Array in _shots:
		var f: int = s[0]
		if _frame == f - 4:
			p.exterior_view = s[6]
			p.aircraft.set_interior_visible(not s[6])
		if _frame >= f - 3 and _frame <= f:
			var plane: Basis = p.aircraft.global_transform.basis
			var at: Vector3 = (s[2] as Node3D).global_position + plane * (s[4] as Vector3)
			var eye: Vector3 = (s[2] as Node3D).global_position + plane * (s[3] as Vector3)
			p.camera.global_transform = Transform3D(Basis.looking_at(at - eye, plane.y), eye)
			p.camera.fov = float(s[5])
		if _frame == f:
			root.get_viewport().get_texture().get_image().save_png("%s/%s.png" % [OUT, s[1]])
			print("saved ", s[1])
	return _frame > 50 + 8 * 12
