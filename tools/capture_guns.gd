## Narzędzie deweloperskie: zrzuty karabinów .50 (burty, ogon, nos) do
## reports/screens/. Wymaga renderera (np. Xvfb):
##   xvfb-run -s "-screen 0 1280x720x24" godot --path . --rendering-driver opengl3 -s res://tools/capture_guns.gd
extends SceneTree

var _scene: Node
var _frame: int = 0
var _shots: Array = []
var _free: Array = []


func _crew() -> CrewMember:
	return _scene.get("crew") as CrewMember


func _at(pos: Vector3, yaw: float, pitch: float, sit: bool = false) -> void:
	var c: CrewMember = _crew()
	c.stand_up()
	c.position = pos
	if sit:
		c.try_sit()
	c.look_yaw = yaw
	c.look_pitch = pitch


## Kamera swobodna w układzie kadłuba (kontroler gracza wstrzymany).
func _free_cam(eye: Vector3, target: Vector3) -> void:
	(_scene.get("player") as Node).set_process(false)
	_free = [eye, target]


func _free_cam_off() -> void:
	(_scene.get("player") as Node).set_process(true)
	_free = []


func _initialize() -> void:
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path("res://reports/screens"))
	_scene = (load("res://scenes/flight_test/flight_test.tscn") as PackedScene).instantiate()
	root.add_child(_scene)
	_shots = [
		[60, "g0_waist_detail", func() -> void:
			(_scene.get("overlay") as Label).visible = false
			_free_cam(Vector3(-0.2, 0.75, 7.85), Vector3(0.75, 0.25, 7.15))],
		[90, "g1_waist_overview", func() -> void:
			_free_cam_off()
			_at(Vector3(-0.35, -0.1, 8.6), -0.35, -0.08)],
		[110, "g2_waist_right_manned", func() -> void:
			_at(Vector3(0.2, -0.17, 7.15), 0.0, 0.0, true)
			_crew().look_yaw = -PI * 0.5 - 0.25
			_crew().look_pitch = 0.12],
		[125, "g3_waist_right_aimed", func() -> void:
			_crew().look_yaw = -PI * 0.5 + 0.55
			_crew().look_pitch = -0.35],
		[150, "g4_waist_left_aimed", func() -> void:
			_at(Vector3(-0.2, -0.17, 7.15), 0.0, 0.0, true)
			_crew().look_yaw = PI * 0.5 - 0.5
			_crew().look_pitch = 0.4],
		[190, "g6_tail_gunner", func() -> void:
			_at(Vector3(0.0, -0.1, 9.6), 0.0, 0.0, true)
			_crew().look_yaw = PI
			_crew().look_pitch = -0.05],
		[210, "g7_tail_aimed", func() -> void:
			_crew().look_yaw = PI - 0.4
			_crew().look_pitch = 0.2],
		[230, "g8_cheek_left", func() -> void:
			_at(Vector3(-0.28, -0.1, -3.75), 0.0, 0.0, true)
			_crew().look_yaw = 0.75
			_crew().look_pitch = -0.3],
		[250, "g9_cheek_right", func() -> void:
			_free_cam(Vector3(-0.1, 0.0, -6.6), Vector3(0.7, -0.35, -5.9))],
		[270, "g10_tail_detail", func() -> void:
			_free_cam(Vector3(0.3, 0.25, 14.6), Vector3(0.0, -0.1, 15.6))],
		[290, "g11_cheek_left_detail", func() -> void:
			_free_cam(Vector3(0.15, 0.05, -6.6), Vector3(-0.7, -0.35, -5.9))],
		[300, "g12_nose_gun", func() -> void:
			_free_cam(Vector3(-0.25, 0.05, -6.2), Vector3(0.2, -0.25, -6.9))],
		[310, "c1_receiver_close", func() -> void:
			_crew().stand_up()
			_free_cam(Vector3(0.55, 0.62, 7.62), Vector3(0.62, 0.36, 7.15))],
		[320, "c2_grips_close", func() -> void:
			_free_cam(Vector3(0.05, 0.55, 7.3), Vector3(0.38, 0.33, 7.15))],
		[330, "c3_jacket_close", func() -> void:
			_free_cam(Vector3(0.95, 0.55, 7.55), Vector3(1.25, 0.32, 7.15))],
		[350, "r1_radio_gun", func() -> void:
			_free_cam(Vector3(0.55, 0.2, 3.9), Vector3(0.0, 0.95, 2.9))],
		[370, "r2_radio_gun_manned", func() -> void:
			_free_cam_off()
			_at(Vector3(0.0, -0.05, 2.6), 0.0, 0.0, true)
			_crew().look_yaw = PI - 0.3
			_crew().look_pitch = 0.6],
	]


func _process(_dt: float) -> bool:
	_frame += 1
	if not _free.is_empty():
		var p: PlayerCrewController = _scene.get("player")
		var plane: Transform3D = p.aircraft.get_global_transform_interpolated()
		var eye: Vector3 = _free[0]
		p.camera.global_transform = plane * Transform3D(Basis.looking_at(_free[1] - eye, Vector3.UP), eye)
	for s: Array in _shots:
		if _frame == int(s[0]) - 8:
			(s[2] as Callable).call()
		if _frame == int(s[0]):
			var img: Image = root.get_viewport().get_texture().get_image()
			img.save_png("res://reports/screens/%s.png" % s[1])
			print("saved ", s[1])
	return _frame > 380
