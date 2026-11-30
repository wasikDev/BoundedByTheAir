## Narzędzie deweloperskie: zrzuty wyposażenia z Rodin (gaśnice, butle,
## apteczki, spadochrony, skrzynki amunicji) do reports/screens/rodin/.
##   VK_ICD_FILENAMES=/opt/lavapipe/lvp_icd.json xvfb-run -s "-screen 0 1280x720x24" \
##     godot --path . --fixed-fps 60 -s res://tools/capture_rodin.gd [-- przedrostek]
## Argument po "--": przedrostek nazw plików (np. "przed_"), domyślnie "po_".
extends "res://tools/capture_audit.gd"


func _initialize() -> void:
	var pre: String = "po_"
	if not OS.get_cmdline_user_args().is_empty():
		pre = OS.get_cmdline_user_args()[0]
	OUT = "res://reports/screens/rodin"
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(OUT))
	_scene = (load("res://scenes/flight_test/flight_test.tscn") as PackedScene).instantiate()
	root.add_child(_scene)
	var shots: Array = [
		["nos", func() -> void: _hull_cam(Vector3(0.0, 0.0, -5.3), Vector3(0.0, -0.4, -4.0), 75.0)],
		["poklad", func() -> void: _hull_cam(Vector3(0.45, 0.55, -0.9), Vector3(-0.6, -0.05, -1.8), 70.0)],
		["radio", func() -> void: _hull_cam(Vector3(-0.1, 0.45, 3.3), Vector3(0.55, 0.25, 2.35), 70.0)],
		["burty_przod", func() -> void: _hull_cam(Vector3(0.0, 0.5, 5.6), Vector3(0.0, -0.15, 4.1), 75.0)],
		["burty_lewa_butle", func() -> void: _hull_cam(Vector3(0.35, 0.3, 4.9), Vector3(-0.9, 0.0, 4.05), 60.0)],
		["burty_tyl", func() -> void: _hull_cam(Vector3(0.0, 0.4, 6.6), Vector3(0.0, -0.05, 8.4), 75.0)],
		["ogon", func() -> void: _hull_cam(Vector3(0.0, 0.25, 9.0), Vector3(0.0, -0.15, 11.2), 70.0)],
	]
	var t: int = 90
	_shots = []
	for s: Array in shots:
		_shots.append([t, pre + String(s[0]), s[1]])
		t += 12
