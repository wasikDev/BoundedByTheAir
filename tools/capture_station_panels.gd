## Narzędzie deweloperskie: zrzuty skrzynek regulatorów tlenu i kombinezonów
## przy stanowiskach (StationPanels), paneli bocznych kokpitu i podkładek
## pomocy, z oczu siedzącego członka załogi, do reports/screens/station_panels/.
## Postacie załogi są schowane (kamera stoi w miejscu głowy).
##   VK_ICD_FILENAMES=/opt/lavapipe/lvp_icd.json xvfb-run -s "-screen 0 1280x720x24" \
##     godot --path . --fixed-fps 60 -s res://tools/capture_station_panels.gd [-- pilot]
## Argumenty po "--": tylko zrzuty, których nazwa zaczyna się od któregoś z nich.
extends SceneTree

const OUT: String = "res://reports/screens/station_panels"

var _scene: Node
var _frame: int = 0
var _shots: Array = []


func _aircraft() -> AircraftNode:
	return _scene.get("aircraft") as AircraftNode


## Oko załoganta przy stanowisku (siedzącego albo stojącego przy wejściu)
## w układzie globalnym.
func _eye(station: String, sit: bool) -> Vector3:
	var c: CrewMember = _scene.get("crew")
	var interior: InteriorData = _aircraft().aircraft_data.interior
	if c.state == CrewMember.State.SEATED:
		c.stand_up()
	c.position = interior.access_point(interior.station_index(StringName(station)))
	if sit:
		c.try_sit(0.5)
	# Kadłub (hull) ma układ wnętrza; na ekran przez węzeł wnętrza (jak kokpit).
	return _interior_point(c.eye_transform().origin)


func _look(eye: Vector3, at: Vector3, fov: float) -> void:
	var pl: PlayerCrewController = _scene.get("player")
	pl.process_mode = Node.PROCESS_MODE_DISABLED
	var cam: Camera3D = pl.camera
	cam.global_position = eye
	cam.look_at(at, _aircraft().global_basis * Vector3.UP)
	cam.fov = fov
	cam.near = 0.02
	cam.make_current()


func _panel(station: String) -> void:
	var sp: StationPanels = _aircraft().station_panels
	var box: Node3D = sp.get_node("Panel_" + station) as Node3D
	_look(_eye(station, not StationPanels.ACCESS_STATIONS.has(station)), box.global_position, 55.0)


func _board(station: String) -> Vector3:
	for b: HelpBoard in _aircraft().help_boards:
		if b.card_key == station:
			return b.global_position
	return Vector3.ZERO


## Punkt w układzie wnętrza (kokpit: dane + Cockpit.SHIFT).
func _interior_point(p: Vector3) -> Vector3:
	return _aircraft().station_panels.get_parent_node_3d().global_transform * p


func _initialize() -> void:
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(OUT))
	_scene = (load("res://scenes/flight_test/flight_test.tscn") as PackedScene).instantiate()
	root.add_child(_scene)
	_shots = [
		["side_l", func() -> void: _look(_eye("pilot", true), _interior_point(Vector3(-0.835, 0.63, -2.92)), 60.0)],
		["side_r", func() -> void: _look(_eye("copilot", true), _interior_point(Vector3(0.835, 0.63, -2.92)), 60.0)],
		["board_l", func() -> void: _look(_eye("pilot", true), _board("pilot"), 75.0)],
		["board_r", func() -> void: _look(_eye("copilot", true), _board("copilot"), 75.0)],
		["deice_strip", func() -> void: _look(_eye("pilot", true), _interior_point(Vector3(-0.6, 0.62, -3.42)), 60.0)],
	]
	for st: String in StationPanels.STATIONS:
		_shots.append(["panel_" + st, _panel.bind(st)])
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
		_aircraft().sim_frozen = true
		for n: Node in _aircraft().find_children("*", "CrewFigures", true, false):
			(n as Node3D).visible = false
	for s: Array in _shots:
		if _frame >= int(s[0]) - 10 and _frame <= int(s[0]):
			(s[2] as Callable).call()
		if _frame == int(s[0]):
			var img: Image = root.get_viewport().get_texture().get_image()
			img.save_png("%s/%s.png" % [OUT, s[1]])
			print("saved ", s[1])
	return _frame > int(_shots[-1][0]) + 2 if not _shots.is_empty() else true
