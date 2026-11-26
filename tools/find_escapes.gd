## Narzędzie deweloperskie: szuka miejsc, przez które postać wypada z kadłuba.
## Losowy spacer z wielu punktów startowych i wstawanie z każdego stanowiska;
## wypisuje punkty, w których postać znalazła się poza poszyciem.
##   godot --headless --path . -s res://tools/find_escapes.gd [-- sekundy_na_punkt]
extends SceneTree

var _scene: Node
var _crew: CrewMember
var _interior: InteriorData
var _frame: int = 0
var _starts: Array[Vector3] = []
var _si: int = -1
var _t: float = 0.0
var _seg_t: float = 0.0
var _per: float = 8.0
var _escapes: Array = []
var _last_in: Vector3
var _rng: RandomNumberGenerator = RandomNumberGenerator.new()
var _station_phase: int = 0


func _initialize() -> void:
	_rng.seed = 7
	var args: PackedStringArray = OS.get_cmdline_user_args()
	if not args.is_empty():
		_per = float(args[0])
	_scene = (load("res://scenes/flight_test/flight_test.tscn") as PackedScene).instantiate()
	root.add_child(_scene)


func _outside(p: Vector3) -> String:
	if p.y < -1.6:
		return "pod podłogą"
	if p.z < -6.3 or p.z > 15.0:
		return "poza końcem kadłuba"
	var sec: Vector3 = _interior.shell_section(p.z)
	var dy: float = (p.y - sec.x) / sec.z
	var dx: float = p.x / sec.y
	var r: float = pow(absf(dx), _interior.shell_exponent) + pow(absf(dy), _interior.shell_exponent)
	if r > 1.15:
		return "poza poszyciem (%.2f)" % r
	return ""


func _next_start() -> void:
	_si += 1
	if _si >= _starts.size():
		return
	_crew.position = _starts[_si]
	_crew.velocity = Vector3.ZERO
	_last_in = _starts[_si]
	_t = 0.0
	_seg_t = 0.0


func _process(dt: float) -> bool:
	_frame += 1
	if _frame == 3:
		_crew = _scene.get("crew")
		var ac: AircraftNode = _scene.get("aircraft")
		_interior = ac.aircraft_data.interior
		(_scene.get("player") as Node).set_physics_process(false)
		(_scene.get("player") as Node).set_process_unhandled_input(false)
		# Wstawanie z każdego stanowiska.
		for i: int in _interior.station_names.size():
			if _crew.state == CrewMember.State.SEATED:
				_crew.stand_up()
			_crew.position = _interior.access_point(i)
			_crew.try_sit(0.5)
			_crew.stand_up()
			var why: String = _outside(_crew.position)
			if why != "":
				_escapes.append(["wstanie: " + _interior.station_names[i], _crew.position, why])
		# Punkty startowe co 0.5 m wzdłuż kadłuba, na środku i przy burtach.
		var z: float = -5.6
		while z < 14.0:
			for x: float in [-0.5, 0.0, 0.5]:
				var p0: Vector3 = Vector3(x, 0.4, z)
				if _outside(p0) == "" and absf(p0.x) < 0.45 * _interior.shell_section(p0.z).y:
					_starts.append(p0)
			z += 0.5
		_next_start()
		return false
	if _frame < 3:
		return false
	if _si >= _starts.size():
		print("ESCAPES ", _escapes.size())
		for e: Array in _escapes:
			print("  ", e[0], " ", e[1], " ", e[2])
		return true
	if _crew.state == CrewMember.State.SEATED:
		_crew.stand_up()
	_seg_t -= dt
	if _seg_t <= 0.0:
		_seg_t = _rng.randf_range(0.4, 1.5)
		_crew.look_yaw = _rng.randf_range(-PI, PI)
		_crew.look_pitch = _rng.randf_range(-1.2, 1.2)
		_crew.move_input = Vector2(_rng.randf_range(-1, 1), _rng.randf_range(-0.3, 1)).limit_length(1.0)
		_crew.grab_input = _rng.randf() < 0.3
	var why: String = _outside(_crew.position)
	if why != "":
		_escapes.append(["spacer z %s" % _starts[_si], _last_in, why + " -> " + str(_crew.position)])
		_next_start()
		return false
	_last_in = _crew.position
	_t += dt
	if _t > _per:
		_next_start()
	return false
