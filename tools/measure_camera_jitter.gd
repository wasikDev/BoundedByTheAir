## Narzędzie deweloperskie: pomiar drgań kamery względem kabiny.
##   godot --headless --path . --fixed-fps 60 -s res://tools/measure_camera_jitter.gd [-- off] [-- ground]
## Wypisuje RMS i maksimum przyrostów (drugiej różnicy) obrotu i położenia
## kamery w układzie samolotu, w pikselach przy 1080 px i FOV kamery,
## dla punktu tablicy 0,5 m od oka.
extends SceneTree

var _scene: Node
var _frame: int = 0
var _rot: Array[Vector3] = []
var _pos: Array[Vector3] = []
var _ground: bool = false
var _slow_ms: int = 0
var _speed: Array[float] = []
var _prev_world: DVec3


func _initialize() -> void:
	var args: PackedStringArray = OS.get_cmdline_user_args()
	VisualSettings.current().cinematic = not args.has("off")
	_ground = args.has("ground")
	for a: String in args:
		if a.begins_with("slow="):
			_slow_ms = int(a.substr(5))
	_scene = (load("res://scenes/flight_test/flight_test.tscn") as PackedScene).instantiate()
	_scene.set("start_altitude_m", 7000.0)
	_scene.set("start_speed_ms", 100.0)
	root.add_child(_scene)
	# Pomiar po wszystkich węzłach (kontroler kamery, CinematicLook).
	var probe: Node = Node.new()
	probe.process_priority = 10000
	probe.set_script(_probe_script())
	probe.set_meta(&"owner_tree", self)
	_scene.add_child(probe)


func _probe_script() -> GDScript:
	var gs: GDScript = GDScript.new()
	gs.source_code = "extends Node\nfunc _process(dt: float) -> void:\n\tget_meta(&\"owner_tree\").sample(dt)\n"
	gs.reload()
	return gs


func _process(_dt: float) -> bool:
	_frame += 1
	var ac: AircraftNode = _scene.get("aircraft")
	var p: PlayerCrewController = _scene.get("player")
	if _frame == 5 and _ground:
		_scene.call("start_on_runway")
	if _frame == 6:
		for a: String in OS.get_cmdline_user_args():
			if a.begins_with("shift="):
				(_scene.get("world_origin") as WorldOrigin).shift_threshold_m = float(a.substr(6))
	if _frame == 10:
		var c: CrewMember = _scene.get("crew")
		var interior: InteriorData = ac.aircraft_data.interior
		var i: int = interior.station_index(&"pilot")
		c.position = interior.access_point(i)
		c.try_sit(0.5)
		c.look_yaw = 0.0
		c.look_pitch = -0.15
	if _frame == (360 if _slow_ms > 0 else 720):
		_report(p.camera.fov)
		return true
	return false


func sample(dt: float) -> void:
	var ac: AircraftNode = _scene.get("aircraft")
	var p: PlayerCrewController = _scene.get("player")
	if _slow_ms > 0:
		OS.delay_msec(int(_slow_ms * randf_range(0.7, 1.3)))
	if _frame > 120:
		var wo: WorldOrigin = _scene.get("world_origin")
		var cw: DVec3 = wo.to_world(p.camera.global_position)
		if _prev_world != null:
			var d: Vector3 = Vector3(cw.x - _prev_world.x, cw.y - _prev_world.y, cw.z - _prev_world.z)
			_speed.append(d.length() / dt)
		_prev_world = cw
		var cam: Camera3D = p.camera
		var plane: Transform3D = ac.get_global_transform_interpolated()
		var rel: Transform3D = plane.affine_inverse() * cam.global_transform
		_rot.append(rel.basis.get_euler())
		_pos.append(rel.origin)


func _report(fov: float) -> void:
	var px_per_rad: float = 1080.0 / deg_to_rad(fov)
	var rr: float = 0.0
	var rm: float = 0.0
	var pr: float = 0.0
	var pm: float = 0.0
	var n: int = 0
	for k: int in range(2, _rot.size()):
		var d2r: Vector3 = _rot[k] - 2.0 * _rot[k - 1] + _rot[k - 2]
		var d2p: Vector3 = _pos[k] - 2.0 * _pos[k - 1] + _pos[k - 2]
		var a: float = d2r.length() * px_per_rad
		var b: float = d2p.length() / 0.5 * px_per_rad
		rr += a * a
		pr += b * b
		rm = maxf(rm, a)
		pm = maxf(pm, b)
		n += 1
	var mean: float = 0.0
	for v: float in _speed:
		mean += v / _speed.size()
	var sd: float = 0.0
	var worst: float = 0.0
	for v: float in _speed:
		sd += (v - mean) * (v - mean) / _speed.size()
		worst = maxf(worst, absf(v - mean))
	var wo: WorldOrigin = _scene.get("world_origin")
	print("SPEED world mean %.2f m/s sd %.2f m/s max dev %.2f m/s, shifts %d, fps %.1f" % [mean, sqrt(sd), worst, wo.shift_count, Engine.get_frames_per_second()])
	print("PHYS ms/frame %.2f process ms %.2f" % [Performance.get_monitor(Performance.TIME_PHYSICS_PROCESS) * 1000.0, Performance.get_monitor(Performance.TIME_PROCESS) * 1000.0])
	print("JITTER rot rms %.3f px max %.3f px | pos rms %.3f px max %.3f px (n=%d)" % [sqrt(rr / n), rm, sqrt(pr / n), pm, n])
