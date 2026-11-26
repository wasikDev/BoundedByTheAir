## Narzędzie deweloperskie: zrzuty podkładek z kartami pomocy przy stanowiskach
## i samych kart do reports/screens/help/.
##   VK_ICD_FILENAMES=/opt/lavapipe/lvp_icd.json xvfb-run -s "-screen 0 1280x720x24" \
##     godot --path . --fixed-fps 60 -s res://tools/capture_help.gd [-- board_pilot card_radio]
## Argumenty po "--": tylko zrzuty o nazwie zaczynającej się od któregoś z nich.
extends SceneTree

const OUT: String = "res://reports/screens/help"

var _scene: Node
var _frame: int = 0
var _shots: Array = []


func _crew() -> CrewMember:
	return _scene.get("crew")


func _player() -> PlayerCrewController:
	return _scene.get("player")


func _aircraft() -> AircraftNode:
	return _scene.get("aircraft")


## Staje przy stanowisku (po wstaniu) i patrzy na jego podkładkę.
func _look_at_board(station: String) -> void:
	var c: CrewMember = _crew()
	var interior: InteriorData = _aircraft().aircraft_data.interior
	var i: int = interior.station_index(StringName(station))
	if c.state == CrewMember.State.SEATED:
		c.stand_up()
		_player()._update_weapon()
	_player()._close_help()
	c.position = interior.access_point(i) + Vector3(0.0, 0.3, 0.0)
	c.velocity = Vector3.ZERO
	c.try_sit(0.5)
	c.stand_up()
	_player()._update_weapon()
	var board: HelpBoard = null
	for b: HelpBoard in _aircraft().help_boards:
		if b.card_key == station:
			board = b
	var eye: Vector3 = c.position + Vector3(0.0, c.eye_height(), 0.0)
	var d: Vector3 = board.position - eye
	c.look_yaw = atan2(-d.x, -d.z)
	c.look_pitch = atan2(d.y, Vector2(d.x, d.z).length())


func _card(key: String) -> void:
	_player()._open_help(key)


func _initialize() -> void:
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(OUT))
	_scene = (load("res://scenes/flight_test/flight_test.tscn") as PackedScene).instantiate()
	root.add_child(_scene)


func _build_shots() -> void:
	_shots = []
	for st: String in ["pilot", "copilot", "engineer", "navigator", "bombardier", "radio", "top_turret",
			"ball_turret", "waist_left", "waist_right", "tail", "nose_gun", "cheek_gun", "radio_gun"]:
		if _aircraft().aircraft_data.interior.station_index(StringName(st)) < 0:
			continue
		_shots.append(["board_" + st, func() -> void: _look_at_board(st)])
	for key: String in ["general", "pilot", "engineer", "navigator", "radio", "bomb_bay", "top_turret", "tail"]:
		_shots.append(["card_" + key, func() -> void: _card(key)])
	var only: PackedStringArray = OS.get_cmdline_user_args()
	if not only.is_empty():
		var keep: Array = []
		for s: Array in _shots:
			for o: String in only:
				if String(s[0]).begins_with(o):
					keep.append(s)
					break
		_shots = keep


func _process(_dt: float) -> bool:
	_frame += 1
	if _frame == 2:
		(_scene.get("overlay") as Label).visible = false
		_build_shots()
	if _frame < 3:
		return false
	var n: int = (_frame - 60) / 40
	var phase: int = (_frame - 60) % 40
	if _frame >= 60 and n < _shots.size():
		if phase == 0:
			(_shots[n][1] as Callable).call()
		elif phase == 30:
			var img: Image = root.get_viewport().get_texture().get_image()
			img.save_png("%s/%s.png" % [OUT, _shots[n][0]])
			print("saved ", _shots[n][0])
	return _frame > 60 + 40 * _shots.size() + 2
