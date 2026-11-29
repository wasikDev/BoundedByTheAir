## Narzędzie deweloperskie: zrzuty porównawcze wyglądu (CinematicLook)
## z kilku stanowisk i z zewnątrz, na wysokości bojowej (ok. 7 km).
##   VK_ICD_FILENAMES=/opt/lavapipe/lvp_icd.json xvfb-run -s "-screen 0 1280x720x24" \
##     godot --path . --fixed-fps 60 -s res://tools/capture_look.gd [-- off] [-- prefiks...]
## Argument "off": wygląd filmowy wyłączony (zrzuty „przed”), pliki z
## przyrostkiem _off. Pozostałe argumenty: tylko zrzuty o tej nazwie.
extends "res://tools/capture_crew.gd"

var _suffix: String = "_on"
var _r88: bool = false


func _initialize() -> void:
	var args: PackedStringArray = OS.get_cmdline_user_args()
	var off: bool = args.has("off")
	if off:
		_suffix = "_off"
	VisualSettings.current().cinematic = not off
	OUT_DIR = "res://reports/screens/look"
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(OUT_DIR))
	_scene = (load("res://scenes/flight_test/flight_test.tscn") as PackedScene).instantiate()
	_scene.set("start_altitude_m", 7000.0)
	_scene.set("start_speed_ms", 100.0)
	root.add_child(_scene)
	_shots = [
		[120, "01_pilot_seat", func() -> void:
			(_scene.get("overlay") as Label).visible = false
			_sit(&"pilot", -0.25, -0.12)],
		[150, "02_pilot_window", func() -> void:
			_sit(&"pilot", 1.1, -0.05)],
		[180, "03_nose_bombardier", func() -> void:
			_sit(&"bombardier", 0.0, -0.2)],
		[210, "04_navigator", func() -> void:
			_stand(Vector3(0.1, 0.0, -5.7), -0.78, PI - 0.3, -0.3)],
		[240, "05_radio_room", func() -> void:
			_stand(Vector3(0.0, 0.0, 3.3), -0.62, 0.0, -0.15)],
		[270, "06_waist_left", func() -> void:
			_sit(&"waist_left", 1.6, 0.0)],
		[300, "07_waist_aft", func() -> void:
			_stand(Vector3(0.0, 0.0, 4.4), -0.5, PI, -0.05)],
		[330, "08_tail_gunner", func() -> void:
			_sit(&"tail", PI, 0.0)],
		[360, "09_top_turret", func() -> void:
			_sit(&"top_turret", 0.6, 0.15)],
		[400, "10_exterior_side", func() -> void:
			_stand(Vector3(0.0, 0.0, 5.3), -0.5, PI, -0.1)
			_ext(-1.2, -0.12, 27.0)],
		[430, "11_exterior_above", func() -> void:
			_ext(0.7, -0.45, 30.0)],
		[460, "12_exterior_nose", func() -> void:
			_ext(PI - 0.6, -0.08, 16.0, Vector3(0.0, 0.0, -2.0))],
	]
	if args.has("r88"):
		# Porównanie z renderami R88: postój na pasie, silniki na biegu
		# jałowym, fotel drugiego pilota, pole widzenia jak 18,5 mm (57° pion).
		_shots = [
			[150, "r88_tablica", func() -> void:
				(_scene.get("overlay") as Label).visible = false
				_scene.call("start_on_runway")
				_player().camera.fov = 57.0
				_player()._base_fov = 57.0
				_sit(&"copilot", 0.4, -0.55)],
			[190, "r88_boczna_szyba", func() -> void:
				_sit(&"copilot", -1.1, -0.3)],
			[230, "r88_kokpit_przod", func() -> void:
				_sit(&"copilot", 0.15, -0.12)],
		]
		_r88 = true
		args.remove_at(args.find("r88"))
	if args.has("pilot"):
		# Porównanie z referencją widoku pilota (lewy fotel, 7 km, nisko
		# słońce): sufit z radiami, tablica, widok w tył na inżyniera.
		_shots = [
			[150, "p1_sufit", func() -> void:
				(_scene.get("overlay") as Label).visible = false
				_player().camera.fov = 70.0
				_player()._base_fov = 70.0
				_sit(&"pilot", -0.55, 0.75)],
			[190, "p2_tablica", func() -> void:
				_sit(&"pilot", -0.12, -0.28)],
			[230, "p3_w_tyl", func() -> void:
				_sit(&"pilot", -2.5, -0.1)],
			[270, "p4_bok", func() -> void:
				_sit(&"pilot", 1.2, -0.1)],
			[310, "p5_chmury", func() -> void:
				_sit(&"pilot", 1.45, -0.5)],
		]
		args.remove_at(args.find("pilot"))
	if args.has("r94"):
		# Panele R94 z bliska: tablica, pulpit, sufit (fotel pilota, wąskie pole).
		_shots = [
			[150, "q1_tablica_lewa", func() -> void:
				(_scene.get("overlay") as Label).visible = false
				_player().camera.fov = 42.0
				_player()._base_fov = 42.0
				_sit(&"pilot", -0.05, -0.3)],
			[190, "q2_tablica_prawa", func() -> void:
				_sit(&"pilot", -0.42, -0.3)],
			[230, "q3_pulpit", func() -> void:
				_sit(&"pilot", -0.45, -0.75)],
			[270, "q4_sufit", func() -> void:
				_sit(&"pilot", -0.4, 0.95)],
			[310, "q5_pulpit_z_prawego", func() -> void:
				_sit(&"copilot", 0.55, -0.7)],
		]
		args.remove_at(args.find("r94"))
	var keep: Array = []
	var t: int = 120
	var names: Array = []
	for a: String in args:
		if a != "off":
			names.append(a)
	for s: Array in _shots:
		var ok: bool = names.is_empty()
		for o: String in names:
			if String(s[1]).begins_with(o):
				ok = true
		if ok:
			keep.append([t, s[1], s[2]])
			t += 30
	_shots = keep


func _process(_dt: float) -> bool:
	_frame += 1
	if _frame == 2:
		(_scene.get("overlay") as Label).visible = false
	if _frame == 60 and not _r88:
		# Lot poziomy zamrożony: te same kadry w obu wariantach.
		(_scene.get("aircraft") as AircraftNode).sim_frozen = true
	for s: Array in _shots:
		if _frame == int(s[0]) - 12:
			(s[2] as Callable).call()
		if _frame == int(s[0]):
			var img: Image = root.get_viewport().get_texture().get_image()
			img.save_png("%s/%s%s.png" % [OUT_DIR, s[1], _suffix])
			print("saved ", s[1], _suffix)
	return _frame > int(_shots[-1][0]) + 2 if not _shots.is_empty() else true
