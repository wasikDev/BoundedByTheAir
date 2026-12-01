## Narzędzie deweloperskie: zrzuty panelu mechanika (tablica w szczegółach
## wnętrza, żywe tarcze "eng_" kokpitu, stołek) z kamery ustawionej w układzie
## samolotu, do reports/screens/engineer/.
##   VK_ICD_FILENAMES=/opt/lavapipe/lvp_icd.json xvfb-run -s "-screen 0 1280x720x24" \
##     godot --path . --fixed-fps 60 -s res://tools/capture_engineer.gd [-- przedrostek]
extends "res://tools/capture_stations.gd"


func _cam(eye: Vector3, target: Vector3) -> Callable:
	return func() -> void:
		_stand(Vector3(-0.5, 0.0, -1.3), -0.3, 0.0, 0.0)
		var ac: Node3D = _scene.get("aircraft") as Node3D
		var cam: Camera3D = ac.get_node_or_null("EngineerShotCam") as Camera3D
		if cam == null:
			cam = Camera3D.new()
			cam.name = "EngineerShotCam"
			cam.fov = 70.0
			cam.near = 0.02
			ac.add_child(cam)
		cam.transform = Transform3D(Basis.looking_at(target - eye, Vector3.UP), eye)
		cam.make_current()
		# Postacie załogi (strzelec wieżyczki górnej stoi przy panelu) zasłaniają.
		for n: Node in ac.find_children("*", "", true, false):
			if n is CrewFigures:
				(n as Node3D).visible = false


func _initialize() -> void:
	super._initialize()
	OUT_DIR = "res://reports/screens/engineer"
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(OUT_DIR))
	var pre: String = OS.get_cmdline_user_args()[0] if not OS.get_cmdline_user_args().is_empty() else ""
	_shots = [
		[90, pre + "1_panel_front", _cam(Vector3(0.05, 1.0, -1.75), Vector3(0.78, 0.78, -1.92))],
		[130, pre + "2_panel_side", _cam(Vector3(0.1, 1.0, -1.1), Vector3(0.78, 0.7, -2.0))],
		[170, pre + "3_panel_fwd", _cam(Vector3(0.2, 1.05, -2.6), Vector3(0.78, 0.7, -1.8))],
		[210, pre + "4_stool", _cam(Vector3(-0.2, 1.1, -1.3), Vector3(0.4, 0.0, -1.92))],
	]
