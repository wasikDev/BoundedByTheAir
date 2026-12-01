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
		["mechanik_stolek", func() -> void: _hull_cam(Vector3(-0.3, 0.3, -1.2), Vector3(0.4, -0.3, -1.92), 65.0)],
		["burty_kamizelka", func() -> void: _hull_cam(Vector3(0.3, 0.3, 6.8), Vector3(-0.9, -0.1, 5.95), 65.0)],
		["burty_regulator", func() -> void: _hull_cam(Vector3(0.0, 0.4, 5.7), Vector3(-0.8, 0.35, 6.4), 60.0)],
		["ogon_kamizelka", func() -> void: _hull_cam(Vector3(0.0, 0.2, 9.7), Vector3(0.5, -0.1, 10.9), 65.0)],
		["radio_bc221_termos", func() -> void: _hull_cam(Vector3(0.35, 0.45, 3.0), Vector3(-0.6, 0.0, 3.5), 65.0)],
		["nawigator_stol", func() -> void: _hull_cam(Vector3(-0.1, 0.5, -4.9), Vector3(-0.6, 0.08, -4.1), 65.0)],
		["burty_mae_west", func() -> void: _hull_cam(Vector3(0.25, 0.35, 9.6), Vector3(-0.8, 0.0, 8.6), 70.0)],
		["burty_helm", func() -> void: _hull_cam(Vector3(-0.3, 0.3, 8.6), Vector3(0.7, -0.45, 7.9), 65.0)],
		["radio_stolik", func() -> void: _hull_cam(Vector3(0.3, 0.5, 2.9), Vector3(-0.45, -0.45, 3.8), 65.0)],
		["ogon_helm", func() -> void: _hull_cam(Vector3(0.0, 0.3, 10.8), Vector3(-0.3, -0.2, 11.6), 65.0)],
		["poklad_siekiera", func() -> void: _hull_cam(Vector3(0.35, 0.35, -0.75), Vector3(-0.75, 0.1, -1.45), 60.0)],
		["nos_teczka_race", func() -> void: _hull_cam(Vector3(0.35, -0.1, -4.9), Vector3(-0.6, -0.3, -4.4), 70.0)],
		["burty_luski", func() -> void: _hull_cam(Vector3(0.0, 0.5, 6.4), Vector3(0.0, -0.5, 7.6), 70.0)],
		["burty_torba", func() -> void: _hull_cam(Vector3(-0.2, 0.3, 8.1), Vector3(0.4, -0.45, 9.0), 65.0)],
		["ogon", func() -> void: _hull_cam(Vector3(0.0, 0.25, 9.0), Vector3(0.0, -0.15, 11.2), 70.0)],
		["burty_tasma", func() -> void: _hull_cam(Vector3(0.2, 0.2, 6.2), Vector3(-0.3, -0.5, 6.85), 60.0)],
		["burty_worek", func() -> void: _hull_cam(Vector3(-0.2, 0.2, 6.4), Vector3(0.42, -0.35, 7.05), 60.0)],
		["nos_teczka_map", func() -> void: _hull_cam(Vector3(0.3, -0.35, -4.4), Vector3(-0.6, -0.6, -5.0), 70.0)],
		["radio_radiokompas", func() -> void: _hull_cam(Vector3(-0.3, 0.4, 3.0), Vector3(0.45, -0.4, 3.72), 65.0)],
	]
	var t: int = 90
	_shots = []
	var only: PackedStringArray = OS.get_cmdline_user_args().slice(1)
	for s: Array in shots:
		if not only.is_empty() and not only.has(String(s[0])):
			continue
		_shots.append([t, pre + String(s[0]), s[1]])
		t += 12
