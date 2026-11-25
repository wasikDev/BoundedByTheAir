## Narzędzie deweloperskie: zrzuty audytu (mocowania broni z boku, materiały
## wnętrza) do reports/screens/audit/. Kamera swobodna, nie oczy postaci.
##   VK_ICD_FILENAMES=/opt/lavapipe/lvp_icd.json xvfb-run -s "-screen 0 1280x720x24" \
##     godot --path . --fixed-fps 60 -s res://tools/capture_audit.gd [-- gun_ mat_]
## Argumenty po "--": tylko zrzuty, których nazwa zaczyna się od któregoś z nich.
extends SceneTree

const OUT: String = "res://reports/screens/audit"

var _scene: Node
var _frame: int = 0
var _shots: Array = []
var _cam: Camera3D


func _aircraft() -> AircraftNode:
	return _scene.get("aircraft") as AircraftNode


func _weapon(n: String) -> Node3D:
	for w: CrewWeapon in _aircraft().guns:
		if String(w.name) == n:
			return w
	return null


## Kamera w układzie rodzica broni: `offset` w układzie broni (x w prawo
## od kierunku spoczynkowego, y w górę, z do tyłu), patrzy na czop + `look`.
func _gun_cam(n: String, offset: Vector3, look: Vector3 = Vector3.ZERO, fov: float = 55.0) -> void:
	var w: Node3D = _weapon(n)
	if w == null:
		push_warning("brak broni " + n)
		return
	var p: Node3D = w.get_parent_node_3d()
	var eye: Vector3 = p.global_transform * (w.transform * offset)
	var at: Vector3 = p.global_transform * (w.transform * look)
	_place(eye, at, p.global_basis * Vector3.UP, fov)


## Kamera w układzie samolotu (kadłub: x w prawo, y w górę, +z do ogona).
func _hull_cam(eye: Vector3, at: Vector3, fov: float = 60.0) -> void:
	var f: Node3D = _aircraft().fuselage
	var ref: Node3D = f if f != null else _aircraft()
	_place(ref.global_transform * eye, ref.global_transform * at, ref.global_basis * Vector3.UP, fov)


func _place(eye: Vector3, at: Vector3, up: Vector3, fov: float) -> void:
	_cam.global_position = eye
	_cam.look_at(at, up)
	_cam.fov = fov
	_cam.near = 0.02
	_cam.make_current()


func _initialize() -> void:
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(OUT))
	_scene = (load("res://scenes/flight_test/flight_test.tscn") as PackedScene).instantiate()
	root.add_child(_scene)
	_shots = [
		["gun_waist_r", func() -> void: _hull_cam(Vector3(0.45, 0.45, 8.1), Vector3(1.0, 0.05, 7.6))],
		["gun_waist_r_below", func() -> void: _hull_cam(Vector3(0.5, -0.25, 8.0), Vector3(1.0, 0.05, 7.6))],
		["gun_waist_l", func() -> void: _hull_cam(Vector3(-0.45, 0.45, 7.75), Vector3(-1.0, 0.05, 7.25))],
		["gun_tail", func() -> void: _hull_cam(Vector3(0.25, 0.35, 14.75), Vector3(0.0, 0.0, 15.4))],
		["gun_tail_below", func() -> void: _hull_cam(Vector3(-0.2, -0.05, 14.8), Vector3(0.0, 0.05, 15.4))],
		["gun_nose", func() -> void: _hull_cam(Vector3(0.3, 0.3, -5.7), Vector3(0.0, 0.0, -6.6))],
		["gun_nose_below", func() -> void: _hull_cam(Vector3(-0.25, -0.3, -5.8), Vector3(0.0, 0.05, -6.6))],
		["gun_cheek", func() -> void: _hull_cam(Vector3(-0.15, 0.25, -5.2), Vector3(-0.8, 0.0, -5.75))],
		["gun_cheek_below", func() -> void: _hull_cam(Vector3(-0.2, -0.3, -5.3), Vector3(-0.8, 0.0, -5.75))],
		["gun_radio", func() -> void: _hull_cam(Vector3(0.5, 0.3, 2.3), Vector3(0.0, 1.0, 3.0))],
		["gun_radio_side", func() -> void: _hull_cam(Vector3(-0.55, 0.5, 3.4), Vector3(0.0, 1.05, 2.95))],
		["gun_top_turret", func() -> void: _hull_cam(Vector3(0.7, 0.9, -1.0), Vector3(0.0, 1.25, -1.76))],
		["gun_ball_turret", func() -> void: _hull_cam(Vector3(0.8, 0.2, 5.0), Vector3(0.0, -0.5, 5.6))],
		["mat_cockpit", func() -> void: _hull_cam(Vector3(0.0, 0.75, -2.55), Vector3(0.0, 0.45, -3.45), 70.0)],
		["mat_cockpit_left", func() -> void: _hull_cam(Vector3(-0.4, 0.7, -2.95), Vector3(-0.45, 0.55, -3.45), 60.0)],
		["mat_cockpit_right", func() -> void: _hull_cam(Vector3(0.45, 0.6, -2.95), Vector3(0.6, 0.38, -3.45), 60.0)],
		["mat_cockpit_pedestal", func() -> void: _hull_cam(Vector3(0.25, 0.75, -2.75), Vector3(0.0, 0.25, -3.3), 60.0)],
		["mat_radio", func() -> void: _hull_cam(Vector3(0.3, 0.6, 3.6), Vector3(-0.4, 0.0, 2.3), 70.0)],
		["mat_radio_front", func() -> void: _hull_cam(Vector3(0.25, 0.5, 2.0), Vector3(-0.5, 0.0, 3.1), 70.0)],
		["mat_radio_front_r", func() -> void: _hull_cam(Vector3(-0.25, 0.5, 2.0), Vector3(0.5, 0.0, 3.1), 70.0)],
		["dbg_radio_hidden", func() -> void:
			if _aircraft().radio_room != null:
				_aircraft().radio_room.visible = false
			_hull_cam(Vector3(0.3, 0.6, 3.6), Vector3(-0.4, 0.0, 2.3), 70.0)],
		["mat_waist", func() -> void: _hull_cam(Vector3(0.0, 0.6, 9.0), Vector3(0.0, 0.1, 5.0), 70.0)],
		["mat_bomb_bay", func() -> void: _hull_cam(Vector3(0.0, 0.3, 1.5), Vector3(0.0, -0.3, -0.5), 70.0)],
		["mat_nose", func() -> void: _hull_cam(Vector3(0.0, 0.2, -4.1), Vector3(0.0, -0.3, -6.0), 75.0)],
		["mat_exterior", func() -> void: _hull_cam(Vector3(14.0, 3.5, 8.0), Vector3(0.0, 0.0, 2.0), 50.0)],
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
			t += 12
	_shots = keep


func _process(_dt: float) -> bool:
	_frame += 1
	if _frame == 2:
		var ov: Label = _scene.get("overlay") as Label
		if ov != null:
			ov.visible = false
		# Pusta postać nie zasłania kadru.
		var c: Node3D = _scene.get("crew") as Node3D
		if c != null:
			c.visible = false
		# Kamera tylko z narzędzia; podpowiedzi i celownik postaci schowane.
		var pl: PlayerCrewController = _scene.get("player") as PlayerCrewController
		_cam = pl.camera
		# Zatrzymany samolot: kamera nie zostaje klatkę za kadłubem.
		_aircraft().sim_frozen = true
		pl.process_mode = Node.PROCESS_MODE_DISABLED
		for cl: Node in _scene.find_children("*", "CanvasLayer", true, false):
			(cl as CanvasLayer).visible = false
		for ctl: Node in pl.find_children("*", "Control", true, false):
			(ctl as Control).visible = false
	for s: Array in _shots:
		# Samolot leci: kamerę ustawia się co klatkę aż do zrzutu.
		if _frame >= int(s[0]) - 6 and _frame <= int(s[0]):
			(s[2] as Callable).call()
		if _frame == int(s[0]):
			var img: Image = root.get_viewport().get_texture().get_image()
			img.save_png("%s/%s.png" % [OUT, s[1]])
			print("saved ", s[1])
	return _frame > int(_shots[-1][0]) + 2 if not _shots.is_empty() else true
