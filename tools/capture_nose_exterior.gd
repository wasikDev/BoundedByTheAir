## Narzędzie deweloperskie: zrzuty nosa z zewnątrz (z bliska) do
## reports/screens/nose_ext_*.png. Uruchamianie jak capture_screens.gd.
extends SceneTree

var _scene: Node
var _frame: int = 0


func _initialize() -> void:
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path("res://reports/screens"))
	_scene = (load("res://scenes/flight_test/flight_test.tscn") as PackedScene).instantiate()
	root.add_child(_scene)


func _process(_dt: float) -> bool:
	_frame += 1
	var p: PlayerCrewController = _scene.get("player")
	if _frame == 30:
		(_scene.get("overlay") as Label).visible = false
		p.exterior_view = true
		p.aircraft.set_interior_visible(false)
		p.set_process(false)
		p.aircraft.sim_frozen = true
	# [klatka, nazwa, pozycja kamery względem samolotu, punkt docelowy]
	var shots: Array = [[60, "nose_ext_side", Vector3(-12.0, 0.0, -4.0), Vector3(0, 0, -4.0)],
			[70, "nose_ext_front", Vector3(5.0, 2.0, -14.0), Vector3(0, 0, -4.0)],
			[80, "nose_ext_top", Vector3(3.0, 6.0, -6.0), Vector3(0, 0, -4.0)]]
	for s: Array in shots:
		var plane: Transform3D = p.aircraft.get_global_transform_interpolated()
		if _frame >= int(s[0]) - 3 and _frame <= int(s[0]):
			var eye: Vector3 = plane * (s[2] as Vector3)
			var target: Vector3 = plane * (s[3] as Vector3)
			p.camera.global_transform = Transform3D(Basis.looking_at(target - eye, plane.basis.y), eye)
		if _frame == int(s[0]):
			root.get_viewport().get_texture().get_image().save_png("res://reports/screens/%s.png" % s[1])
	return _frame > 82
