## Narzędzie deweloperskie: klatki ruchu załogi AI (CrewFigures.Life) do
## reports/screens/crew_motion/<ujęcie>/; film: ffmpeg -framerate 20 -i %04d.png.
##   VK_ICD_FILENAMES=/opt/lavapipe/lvp_icd.json xvfb-run -s "-screen 0 1280x720x24" \\
##     godot --path . --fixed-fps 60 -s res://tools/capture_crew_motion.gd -- waist
## Ujęcia: waist (burtowi, flak z prawej), cockpit (piloci, gracz obok),
## exterior (strzelcy z zewnątrz, flak).
extends "res://tools/capture_stations.gd"

const MOTION_OUT: String = "res://reports/screens/crew_motion"
const FRAMES: int = 480
const EVERY: int = 3

var _shot: String = "waist"


func _initialize() -> void:
	_scene = (load("res://scenes/flight_test/flight_test.tscn") as PackedScene).instantiate()
	root.add_child(_scene)
	var a: PackedStringArray = OS.get_cmdline_user_args()
	if not a.is_empty():
		_shot = a[0]
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path("%s/%s" % [MOTION_OUT, _shot]))


func _aircraft() -> AircraftNode:
	return _scene.get("aircraft")


func _flak(local: Vector3) -> void:
	var a: AircraftNode = _aircraft()
	var fw: FxWorld = FxWorld.of(a)
	if fw != null:
		fw.flak_burst(a.global_transform * local, 1.0)


func _process(_dt: float) -> bool:
	_frame += 1
	if _frame == 2:
		(_scene.get("overlay") as Label).visible = false
	if _frame == 30:
		match _shot:
			"waist":
				_stand(Vector3(0.0, 0.0, 5.2), -0.5, PI, -0.05)
			"cockpit":
				_stand(Vector3(0.05, 0.0, -1.85), -0.37, 0.0, -0.2)
			"exterior":
				var p: PlayerCrewController = _player()
				p.exterior_view = true
				_aircraft().set_interior_visible(false)
				p.orbit_distance = 6.0
				p.orbit_target = Vector3(0.0, 0.3, 7.4)
				p._orbit_yaw = -1.25
				p._orbit_pitch = -0.08
	if _shot == "cockpit" and _frame == 260:
		_stand(Vector3(0.05, 0.0, -2.0), -0.37, 0.0, -0.2)
	for k: int in [150, 300, 390]:
		if _frame == k:
			_flak(Vector3(60.0 if k != 300 else -50.0, 15.0, -20.0 + k * 0.05))
	if _frame >= 60 and (_frame - 60) % EVERY == 0:
		var img: Image = root.get_viewport().get_texture().get_image()
		img.save_png("%s/%s/%04d.png" % [MOTION_OUT, _shot, (_frame - 60) / EVERY])
	return _frame >= 60 + FRAMES
