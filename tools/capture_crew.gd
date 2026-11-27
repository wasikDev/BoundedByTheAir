## Narzędzie deweloperskie: zrzuty postaci załogi (R83, ze szkieletem) na stanowiskach
## (CrewFigures) do reports/screens/crew/.
##   VK_ICD_FILENAMES=/opt/lavapipe/lvp_icd.json xvfb-run -s "-screen 0 1280x720x24" \
##     godot --path . --fixed-fps 60 -s res://tools/capture_crew.gd [-- 01 02]
extends "res://tools/capture_stations.gd"


func _initialize() -> void:
	super._initialize()
	OUT_DIR = "res://reports/screens/crew"
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(OUT_DIR))
	_shots = [
		[90, "01_cockpit_from_engineer", func() -> void:
			(_scene.get("overlay") as Label).visible = false
			_stand(Vector3(0.0, 0.0, -1.7), -0.6, 0.0, -0.15)],
		[110, "02_copilot_from_pilot", func() -> void:
			_sit(&"pilot", -1.1, -0.2)],
		[130, "03_nose_from_tunnel", func() -> void:
			_stand(Vector3(0.0, 0.0, -3.4), -0.78, 0.0, -0.2)],
		[150, "04_nose_aft_navigator", func() -> void:
			_stand(Vector3(0.1, 0.0, -5.7), -0.78, PI - 0.3, -0.3)],
		[170, "05_top_turret_gunner", func() -> void:
			_stand(Vector3(0.0, 0.0, -0.3), -0.62, 0.0, 0.35)],
		[190, "06_radio_operator", func() -> void:
			_stand(Vector3(0.0, 0.0, 3.3), -0.62, 0.0, -0.25)],
		[210, "07_waist_gunners", func() -> void:
			_stand(Vector3(0.0, 0.0, 5.3), -0.5, PI, -0.1)],
		[230, "08_ball_from_above", func() -> void:
			_stand(Vector3(0.0, 0.0, 5.3), -0.5, PI, -1.1)],
		[250, "09_tail_gunner", func() -> void:
			_stand(Vector3(0.0, 0.0, 12.6), -0.2, PI, -0.1, 0.9)],
		[270, "10_exterior_cockpit", func() -> void:
			_ext(0.35, -0.2, 4.5, Vector3(0.0, 0.3, -3.0))],
		[290, "11_exterior_waist", func() -> void:
			_ext(-1.3, -0.1, 4.0, Vector3(0.0, 0.3, 7.4))],
		[310, "12_exterior_ball", func() -> void:
			_ext(-0.9, 0.35, 2.2, Vector3(0.0, -1.19, 4.58))],
		[320, "12b_exterior_top_turret", func() -> void:
			_ext(-2.6, -0.45, 5.0)],
		[360, "12c_exterior_tail", func() -> void:
			_ext(0.6, -0.15, 3.2, Vector3(0.0, 0.0, 14.6))],
		[380, "12d_exterior_nose", func() -> void:
			_ext(PI - 0.7, -0.25, 3.5, Vector3(0.0, -0.3, -5.0))],
		[400, "13_seated_hides_figure", func() -> void:
			_ext_off()
			_sit(&"waist_left", 1.6, 0.0)],
	]
	var only: PackedStringArray = OS.get_cmdline_user_args()
	if not only.is_empty():
		var keep: Array = []
		for s: Array in _shots:
			for o: String in only:
				if String(s[1]).begins_with(o):
					keep.append(s)
		_shots = keep


func _ext(yaw: float, pitch: float, dist: float = 32.0, target: Vector3 = Vector3.ZERO) -> void:
	var p: PlayerCrewController = _player()
	p.orbit_distance = dist
	p.orbit_target = target
	p.exterior_view = true
	(_scene.get("aircraft") as AircraftNode).set_interior_visible(false)
	p._orbit_yaw = yaw
	p._orbit_pitch = pitch


func _ext_off() -> void:
	var p: PlayerCrewController = _player()
	p.exterior_view = false
	p.orbit_distance = 32.0
	p.orbit_target = Vector3.ZERO
	(_scene.get("aircraft") as AircraftNode).set_interior_visible(true)
