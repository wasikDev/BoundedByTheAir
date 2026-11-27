## Narzędzie deweloperskie: uruchamia scenę testową M1 i zapisuje zrzuty
## ekranu z kilku widoków do reports/screens/. Wymaga renderera (np. Xvfb):
##   xvfb-run -s "-screen 0 1280x720x24" godot --path . --rendering-driver opengl3 -s res://tools/capture_screens.gd
extends SceneTree

var _scene: Node
var _frame: int = 0
var _shots: Array = []


func _initialize() -> void:
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path("res://reports/screens"))
	_scene = (load("res://scenes/flight_test/flight_test.tscn") as PackedScene).instantiate()
	root.add_child(_scene)
	# [klatka, nazwa, akcja przed zrzutem]
	_shots = [
		[90, "01_waist_forward", func() -> void:
			(_scene.get("overlay") as Label).visible = false
			var c: CrewMember = _scene.get("crew")
			c.position = Vector3(0.0, 0.4, 8.4)],
		[120, "01b_radio_room", func() -> void:
			var c: CrewMember = _scene.get("crew")
			c.stand_up()
			c.position = Vector3(0.0, 0.4, 4.05)
			c.look_yaw = 0.0
			c.look_pitch = -0.12],
		[130, "01c_tail_gunner", func() -> void:
			var c: CrewMember = _scene.get("crew")
			c.position = Vector3(0.0, 0.4, 8.45)
			c.try_sit()],
		[140, "01d_nose_bombardier", func() -> void:
			var c: CrewMember = _scene.get("crew")
			c.stand_up()
			c.position = Vector3(0.3, 0.3, -1.33)
			c.try_sit()
			c.look_pitch = -0.5],
		[152, "01e_nose_navigator", func() -> void:
			var c: CrewMember = _scene.get("crew")
			c.stand_up()
			c.position = Vector3(-0.3, 0.3, -1.33)
			c.try_sit()
			c.look_pitch = -0.35],
		[165, "02_bombbay_catwalk", func() -> void:
			var c: CrewMember = _scene.get("crew")
			c.stand_up()
			c.position = Vector3(0.0, 0.3, 1.45)
			c.look_yaw = 0.0
			c.look_pitch = -0.35],
		[210, "03_cockpit_seated", func() -> void:
			var c: CrewMember = _scene.get("crew")
			c.position = Vector3(-0.53, 0.5, -1.9)
			c.try_sit()],
		[240, "03b_cockpit_panel", func() -> void:
			var c: CrewMember = _scene.get("crew")
			(_scene.get("overlay") as Label).visible = false
			c.look_yaw = -0.15
			c.look_pitch = -0.3],
		[255, "03c_cockpit_pedestal", func() -> void:
			var c: CrewMember = _scene.get("crew")
			c.look_yaw = -0.55
			c.look_pitch = -0.95],
		[266, "03d_cockpit_overview", func() -> void:
			var c: CrewMember = _scene.get("crew")
			c.stand_up()
			c.position = Vector3(0.0, 0.55, -2.05)
			c.look_yaw = 0.0
			c.look_pitch = -0.3],
		[276, "03e_cockpit_zoom", func() -> void:
			var c: CrewMember = _scene.get("crew")
			c.position = Vector3(-0.53, 0.5, -1.9)
			c.try_sit()
			c.look_yaw = 0.0
			c.look_pitch = -0.42
			Input.action_press(&"zoom_view")],
		[286, "03f_center_panel", func() -> void:
			var c: CrewMember = _scene.get("crew")
			c.stand_up()
			c.position = Vector3(0.0, 0.55, -2.6)
			c.look_yaw = 0.0
			c.look_pitch = -0.62],
		[296, "03g_pedestal_top", func() -> void:
			# Kamera wolna (bez postaci): za pulpitem, patrzy w dół na tylną ścianę.
			var p: PlayerCrewController = _scene.get("player")
			p.set_process(false)
			var cam: Camera3D = p.camera
			cam.fov = 50.0
			var local: Transform3D = Transform3D(Basis.from_euler(Vector3(-0.75, 0.0, 0.0)), Vector3(0.0, 0.805, -1.965))
			cam.top_level = false
			cam.reparent(p.aircraft, false)
			cam.transform = local],
		[306, "03h_pedestal_side", func() -> void:
			var pl: PlayerCrewController = _scene.get("player")
			pl.camera.reparent(_scene, false)
			pl.camera.top_level = true
			pl.set_process(true)
			var c: CrewMember = _scene.get("crew")
			c.stand_up()
			c.position = Vector3(-0.53, 0.5, -1.9)
			c.try_sit()
			c.look_yaw = -0.75
			c.look_pitch = -0.75],
		[312, "03i_side_left", func() -> void:
			Input.action_release(&"zoom_view")
			var p: PlayerCrewController = _scene.get("player")
			p.set_process(false)
			p.camera.fov = 60.0
			p.camera.top_level = false
			p.camera.reparent(p.aircraft, false)
			p.camera.transform = Transform3D(Basis.from_euler(Vector3(-0.6, PI * 0.5 + 0.35, 0.0)), Vector3(-0.38, 0.735, -2.695))],
		[318, "03j_side_right", func() -> void:
			var c: CrewMember = _scene.get("crew")
			c.stand_up()
			c.position = Vector3(0.53, 0.5, -1.9)
			c.try_sit()
			c.look_yaw = -1.15
			c.look_pitch = -0.95
			var pl: PlayerCrewController = _scene.get("player")
			pl.camera.reparent(_scene, false)
			pl.camera.top_level = true
			pl.camera.fov = 75.0
			pl.set_process(true)],
		[330, "04_exterior", func() -> void:
			var p: PlayerCrewController = _scene.get("player")
			Input.action_release(&"zoom_view")
			(_scene.get("overlay") as Label).visible = true
			p.exterior_view = true
			p.aircraft.set_interior_visible(false)],
		[345, "05_exterior_front", func() -> void:
			var p: PlayerCrewController = _scene.get("player")
			p.set("_orbit_yaw", 2.4)
			p.set("_orbit_pitch", -0.25)],
		[450, "06_runway", func() -> void:
			_scene.call("start_on_runway")
			var p: PlayerCrewController = _scene.get("player")
			p.exterior_view = true
			p.aircraft.set_interior_visible(false)
			p.set("_orbit_yaw", 2.3)
			p.set("_orbit_pitch", -0.12)],
		# Radiooperator: radiostacja włączona, klucz wciśnięty (wskazówki).
		[500, "07_radio_operator", func() -> void:
			var p: PlayerCrewController = _scene.get("player")
			(_scene.get("overlay") as Label).visible = false
			p.exterior_view = false
			p.aircraft.set_interior_visible(true)
			var r: RadioSet = p.aircraft.radio_room.radio
			for id: StringName in [&"sw_dynamotor", &"sw_receiver", &"sw_liaison", &"key"]:
				r.set_value(id, 1.0)
			r.set_value(&"tx_power", 0.8)
			r.set_value(&"tx_channel", 1.0)
			r.set_value(&"ant_tune", 0.25)
			var c: CrewMember = _scene.get("crew")
			c.stand_up()
			c.position = Vector3(0.0, 0.3, 2.67)
			c.try_sit()
			c.look_yaw = PI
			c.look_pitch = -0.2],
		[530, "07b_radio_receiver", func() -> void:
			var c: CrewMember = _scene.get("crew")
			c.look_yaw = PI - 0.6
			c.look_pitch = -0.35],
		[545, "07c_radio_tuning_units", func() -> void:
			var c: CrewMember = _scene.get("crew")
			c.stand_up()
			c.position = Vector3(0.0, 0.3, 2.0)
			c.look_yaw = PI - 0.4
			c.look_pitch = -0.45],
		[560, "07d_radio_transmitter", func() -> void:
			var c: CrewMember = _scene.get("crew")
			c.position = Vector3(0.0, 0.3, 2.3)
			c.look_yaw = PI + 0.5
			c.look_pitch = -0.2],
		[575, "07e_radio_room_aft", func() -> void:
			var c: CrewMember = _scene.get("crew")
			c.position = Vector3(0.0, 0.4, 3.3)
			c.look_yaw = 0.0
			c.look_pitch = -0.1],
		[585, "08_waist_window", func() -> void:
			var c: CrewMember = _scene.get("crew")
			c.position = Vector3(0.45, 0.4, 7.45)
			c.look_yaw = -PI * 0.5
			c.look_pitch = -0.05],
		[595, "09_ball_turret", func() -> void:
			var c: CrewMember = _scene.get("crew")
			c.position = Vector3(0.0, 0.4, 6.2)
			c.look_yaw = 0.0
			c.look_pitch = -0.3],
	]


func _process(_dt: float) -> bool:
	_frame += 1
	for s: Array in _shots:
		if _frame == int(s[0]) - (60 if s[1] == "06_runway" else 6):
			(s[2] as Callable).call()
		if _frame == int(s[0]):
			var img: Image = root.get_viewport().get_texture().get_image()
			img.save_png("res://reports/screens/%s.png" % s[1])
			print("saved ", s[1])
	return _frame > 600
