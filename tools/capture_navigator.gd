## Narzędzie deweloperskie: zrzuty stanowiska nawigatora w nosie B-17G do
## reports/screens/nav_*.png. Wymaga renderera (np. Xvfb):
##   xvfb-run -s "-screen 0 1280x720x24" godot --path . --rendering-driver opengl3 -s res://tools/capture_navigator.gd
extends SceneTree

var _scene: Node
var _frame: int = 0
var _shots: Array = []


func _initialize() -> void:
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path("res://reports/screens"))
	_scene = (load("res://scenes/flight_test/flight_test.tscn") as PackedScene).instantiate()
	root.add_child(_scene)
	# [klatka, nazwa, yaw, pitch, pozycja oka (null = fotel nawigatora)]
	_shots = [
		[90, "nav_01_seated_table", 0.0, -0.45, null],
		[100, "nav_02_panel", -0.78, -0.62, null],
		[110, "nav_03_forward", -1.5, -0.15, null],
		[120, "nav_04_bombardier", -1.57, -0.35, Vector3(0.0, 0.02, -6.88)],
		[130, "nav_05_right", -2.7, -0.2, null],
		[135, "nav_07_aft", 1.75, -0.25, Vector3(0.15, -0.3, -6.8)],
		[140, "nav_06_overview", -0.25, -0.35, Vector3(0.45, -0.2, -6.3)],
	]


func _process(_dt: float) -> bool:
	_frame += 1
	if _frame == 60:
		for hn: String in OS.get_environment("NAV_HIDE").split(",", false):
			var hnode: Node3D = root.find_child(hn, true, false) as Node3D
			if hnode != null:
				hnode.visible = false
		(_scene.get("overlay") as Label).visible = false
		var c: CrewMember = _scene.get("crew")
		c.stand_up()
		c.position = Vector3(-0.28, -0.1, -3.75)
		c.try_sit()
	for s: Array in _shots:
		if _frame == int(s[0]) - 4:
			var c2: CrewMember = _scene.get("crew")
			if s[4] != null:
				c2.stand_up()
				c2.set_physics_process(false)
				c2.position = (s[4] as Vector3) - Vector3(0.0, CrewMember.EYE_HEIGHT, 0.0)
			c2.look_yaw = deg_to_rad(90.0) + float(s[2])
			c2.look_pitch = float(s[3])
		if _frame == int(s[0]):
			var img: Image = root.get_viewport().get_texture().get_image()
			img.save_png("res://reports/screens/%s.png" % s[1])
			print("saved ", s[1])
	return _frame > 146
