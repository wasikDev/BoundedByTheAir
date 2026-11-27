## Narzędzie deweloperskie: zrzuty komory bombowej do reports/screens/bombbay/.
##   xvfb-run -s "-screen 0 1280x720x24" godot --path . --rendering-driver opengl3 -s res://tools/capture_bombbay.gd
extends SceneTree

var _scene: Node
var _frame: int = 0
var _shots: Array = []
## Kamera obserwatora w układzie samolotu (pozycja, punkt, na który patrzy).
var _spec: Camera3D
var _crew_cam: Camera3D
var _spec_pos: Vector3
var _spec_at: Vector3


func _initialize() -> void:
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path("res://reports/screens/bombbay"))
	_scene = (load("res://scenes/flight_test/flight_test.tscn") as PackedScene).instantiate()
	root.add_child(_scene)
	# [klatka, nazwa, akcja przed zrzutem]
	_shots = [
		[90, "b1_from_radio_forward", func() -> void:
			(_scene.get("overlay") as Label).visible = false
			_crew(Vector3(0.0, 0.28, 2.6), 0.0, -0.25)],
		[110, "b2_from_cockpit_aft", func() -> void:
			_crew(Vector3(0.0, 0.28, -1.35), PI, -0.3)],
		[130, "b3_catwalk_left_bombs", func() -> void:
			_crew(Vector3(0.0, 0.28, 0.55), PI * 0.5, -0.35)],
		[150, "b4_catwalk_right_bombs", func() -> void:
			_crew(Vector3(0.0, 0.28, 0.55), -PI * 0.5, -0.35)],
		[170, "b5_looking_down", func() -> void:
			_crew(Vector3(0.0, 0.28, 1.7), 0.0, -1.1)],
		[190, "b6_front_controls", func() -> void:
			_crew(Vector3(0.0, 0.28, -0.8), 0.0, -0.2)],
		[205, "b6b_panel_close", func() -> void:
			_crew(Vector3(0.15, 0.28, -0.85), 0.3, -0.62)],
		[215, "b6c_bomb_closeup", func() -> void:
			_crew(Vector3(0.0, 0.28, 1.1), PI * 0.62, -0.75)],
		[225, "b7_doors_open_down", func() -> void:
			_bay().state.doors = 1.0
			_bay().state.toggle_pin(0)
			_crew(Vector3(0.0, 0.28, 1.7), 0.0, -1.0)],
		[245, "b8_doors_open_aft", func() -> void:
			_crew(Vector3(0.0, 0.28, -0.9), PI, -0.6)],
		[265, "b9_exterior_doors_open", func() -> void:
			var p: PlayerCrewController = _scene.get("player")
			p.exterior_view = true
			(_scene.get("aircraft") as AircraftNode).set_interior_visible(false)
			_spectate(Vector3(7.0, -5.0, 6.0), Vector3(0, -1.0, 0.3))],
		[285, "b9b_exterior_into_bay", func() -> void:
			_spectate(Vector3(3.2, -3.6, -1.8), Vector3(0, -0.9, 0.3))],
		[300, "b10_salvo_falling", func() -> void:
			_bay().state.salvo()
			_spectate(Vector3(9.0, -6.0, 10.0), Vector3(0, -4.0, 1.0))],
		[320, "b11_doors_closed_exterior", func() -> void:
			_bay().state.doors = 0.0
			_bay().state.door_motor = 0
			_spectate(Vector3(7.0, -5.0, 6.0), Vector3(0, -1.0, 0.3))],
		# Radio przesunięte z grodzią S5 (komora R81): do tyłu i od burt do przodu.
		[340, "b12_radio_aft", func() -> void:
			var p: PlayerCrewController = _scene.get("player")
			p.exterior_view = false
			(_scene.get("aircraft") as AircraftNode).set_interior_visible(true)
			_spec.queue_free()
			_spec = null
			_crew_cam.current = true
			_crew(Vector3(0.0, 0.28, 2.55), PI, -0.3)],
		[360, "b13_waist_to_radio", func() -> void:
			_crew(Vector3(0.0, 0.4, 5.3), 0.0, -0.15)],
	]


func _spectate(pos: Vector3, at: Vector3) -> void:
	if _spec == null:
		_crew_cam = root.get_viewport().get_camera_3d()
		_spec = Camera3D.new()
		_spec.fov = 60.0
		root.add_child(_spec)
	_spec.current = true
	_spec_pos = pos
	_spec_at = at


func _bay() -> BombBay:
	return (_scene.get("aircraft") as AircraftNode).bomb_bay


func _crew(pos: Vector3, yaw: float, pitch: float) -> void:
	var c: CrewMember = _scene.get("crew")
	c.stand_up()
	c.position = pos
	c.look_yaw = yaw
	c.look_pitch = pitch


func _process(_dt: float) -> bool:
	_frame += 1
	if _spec != null:
		var a: AircraftNode = _scene.get("aircraft")
		var xf: Transform3D = a.global_transform
		_spec.global_transform = Transform3D(Basis(), xf * _spec_pos).looking_at(xf * _spec_at, xf.basis.y)
	for s: Array in _shots:
		if _frame == int(s[0]) - 6:
			(s[2] as Callable).call()
		if _frame == int(s[0]):
			var img: Image = root.get_viewport().get_texture().get_image()
			img.save_png("res://reports/screens/bombbay/%s.png" % s[1])
			print("saved ", s[1])
	return _frame > 370
