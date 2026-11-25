## Narzędzie deweloperskie: zrzuty bocznych paneli kokpitu z foteli pilotów
## do reports/screens/cockpit/ i lista elementów pod celownikiem.
##   VK_ICD_FILENAMES=/opt/lavapipe/lvp_icd.json xvfb-run -s "-screen 0 1280x720x24" \
##     godot --path . --fixed-fps 60 -s res://tools/capture_cockpit.gd [-- side_l]
## Argumenty po "--": tylko zrzuty, których nazwa zaczyna się od któregoś z nich.
extends SceneTree

const OUT: String = "res://reports/screens/cockpit"

var _scene: Node
var _frame: int = 0
var _shots: Array = []


func _sit(station: StringName, yaw: float, pitch: float) -> void:
	var c: CrewMember = _scene.get("crew")
	var pl: PlayerCrewController = _scene.get("player")
	if c.state == CrewMember.State.SEATED and c.station_name() != String(station):
		c.stand_up()
	if c.state != CrewMember.State.SEATED:
		var interior: InteriorData = (_scene.get("aircraft") as AircraftNode).aircraft_data.interior
		c.position = interior.access_point(interior.station_index(station))
		c.try_sit(0.5)
		pl._update_weapon()
	c.look_yaw = yaw
	c.look_pitch = pitch


## Kamera swobodna w układzie kokpitu (jak CockpitModel.to_aircraft).
func _free(eye: Vector3, at: Vector3, fov: float = 60.0) -> void:
	var pl: PlayerCrewController = _scene.get("player")
	pl.process_mode = Node.PROCESS_MODE_DISABLED
	var ck: Node3D = (_scene.get("aircraft") as AircraftNode).cockpit
	var cam: Camera3D = pl.camera
	cam.global_position = ck.global_transform * eye
	cam.look_at(ck.global_transform * at, ck.global_basis * Vector3.UP)
	cam.fov = fov
	cam.near = 0.02
	cam.make_current()


func _initialize() -> void:
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(OUT))
	_scene = (load("res://scenes/flight_test/flight_test.tscn") as PackedScene).instantiate()
	root.add_child(_scene)
	_shots = [
		["side_l", func() -> void: _sit(&"pilot", 1.35, -0.45)],
		["side_l_low", func() -> void: _sit(&"pilot", 1.2, -0.75)],
		["side_l_back", func() -> void: _sit(&"pilot", 1.9, -0.5)],
		["side_r", func() -> void: _sit(&"copilot", -1.35, -0.45)],
		["side_r_low", func() -> void: _sit(&"copilot", -1.2, -0.75)],
		["side_r_back", func() -> void: _sit(&"copilot", -1.9, -0.5)],
		["free_l", func() -> void: _free(Vector3(-0.3, 0.75, -2.35), Vector3(-0.85, 0.3, -2.45))],
		["free_l_top", func() -> void: _free(Vector3(-0.75, 0.9, -2.45), Vector3(-0.8, 0.2, -2.45))],
		["free_l_front", func() -> void: _free(Vector3(-0.55, 0.55, -2.0), Vector3(-0.85, 0.25, -2.5))],
		["free_r", func() -> void: _free(Vector3(0.3, 0.75, -2.35), Vector3(0.85, 0.3, -2.45))],
		["free_r_front", func() -> void: _free(Vector3(0.55, 0.55, -2.0), Vector3(0.85, 0.25, -2.5))],
	]
	var only: PackedStringArray = OS.get_cmdline_user_args()
	var t: int = 90
	var keep: Array = []
	for s: Array in _shots:
		var ok: bool = only.is_empty()
		for o: String in only:
			ok = ok or String(s[0]).begins_with(o)
		if ok:
			keep.append([t, s[0], s[1]])
			t += 20
	_shots = keep


func _process(_dt: float) -> bool:
	_frame += 1
	if _frame == 2:
		var ov: Label = _scene.get("overlay") as Label
		if ov != null:
			ov.visible = false
		(_scene.get("aircraft") as AircraftNode).sim_frozen = true
	for s: Array in _shots:
		if _frame >= int(s[0]) - 10 and _frame <= int(s[0]):
			(s[2] as Callable).call()
		if _frame == int(s[0]):
			var img: Image = root.get_viewport().get_texture().get_image()
			img.save_png("%s/%s.png" % [OUT, s[1]])
			var ck: Cockpit = (_scene.get("aircraft") as AircraftNode).cockpit
			var h: int = ck.hovered
			print("saved ", s[1], "  pod celownikiem: ", ck.data.controls[h].title if h >= 0 else "-")
			var pl: PlayerCrewController = _scene.get("player")
			pl.process_mode = Node.PROCESS_MODE_INHERIT
	return _frame > int(_shots[-1][0]) + 2 if not _shots.is_empty() else true
