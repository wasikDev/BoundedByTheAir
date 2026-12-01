## Narzędzie deweloperskie: zrzuty silników R-1820 (EngineDetail) w gondolach,
## z zamkniętą i otwartą osłoną, do reports/screens/engines/<nazwa>.png:
##   VK_ICD_FILENAMES=/opt/lavapipe/lvp_icd.json xvfb-run -s "-screen 0 1600x900x24" \
##     godot --path . --resolution 1600x900 -s res://tools/capture_engines.gd
extends SceneTree

const OUT: String = "res://reports/screens/engines"
var _scene: Node
var _frame: int = 0


func _initialize() -> void:
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(OUT))
	_scene = (load("res://scenes/flight_test/flight_test.tscn") as PackedScene).instantiate()
	root.add_child(_scene)


func _process(_dt: float) -> bool:
	_frame += 1
	var p: PlayerCrewController = _scene.get("player")
	var ed: EngineDetail = null
	if p != null and p.aircraft != null:
		ed = p.aircraft.find_child("EngineDetail", true, false) as EngineDetail
	if _frame == 30:
		for c: Node in _scene.find_children("*", "Control", true, false):
			(c as Control).visible = false
		p.exterior_view = true
		p.aircraft.set_interior_visible(false)
		p.set_process(false)
		p.aircraft.sim_frozen = true
		print("EngineDetail: ", ed, " zawiasy ", ed.hinges.size() if ed else 0)
	if _frame == 75 and ed != null:
		for i: int in range(1, 5):
			ed.set_cowl_open(i, 1.0, true)
	# [klatka, nazwa, kamera względem samolotu, cel, fov]
	var shots: Array = [
			[60, "zamkniete_lewe_skrzydlo", Vector3(-9.5, 1.6, -10.0), Vector3(-4.8, 0.2, -3.5), 45.0],
			[66, "zamkniety_silnik_2_przod", Vector3(-3.6, 0.5, -6.6), Vector3(-3.03, 0.09, -3.6), 40.0],
			[90, "otwarte_lewe_skrzydlo", Vector3(-9.5, 1.6, -10.0), Vector3(-4.8, 0.2, -3.5), 45.0],
			[96, "otwarty_silnik_1_z_gory", Vector3(-8.0, 3.2, -6.0), Vector3(-6.54, 0.3, -3.4), 45.0],
			[102, "otwarty_silnik_2_przod", Vector3(-3.6, 0.5, -6.6), Vector3(-3.03, 0.09, -3.6), 40.0],
			[108, "otwarty_silnik_1_bok", Vector3(-9.6, 1.4, -3.3), Vector3(-6.54, 0.3, -3.4), 40.0],
			[114, "otwarty_silnik_3_zblizenie", Vector3(4.3, 1.3, -5.0), Vector3(3.03, 0.1, -3.5), 40.0]]
	for s: Array in shots:
		var plane: Transform3D = p.aircraft.get_global_transform_interpolated()
		if _frame >= int(s[0]) - 3 and _frame <= int(s[0]):
			var eye: Vector3 = plane * (s[2] as Vector3)
			var target: Vector3 = plane * (s[3] as Vector3)
			p.camera.global_transform = Transform3D(Basis.looking_at(target - eye, plane.basis.y), eye)
			p.camera.fov = float(s[4])
		if _frame == int(s[0]):
			root.get_viewport().get_texture().get_image().save_png("%s/%s.png" % [OUT, s[1]])
			print("saved ", s[1])
	return _frame > 116
