## Narzędzie deweloperskie: zrzuty przejść i stanowisk (tunel do nosa, nos,
## ogon na czworakach, wieżyczki, karabiny, właz radia) do reports/screens/stations/.
##   VK_ICD_FILENAMES=/opt/lavapipe/lvp_icd.json xvfb-run -s "-screen 0 1280x720x24" \
##     godot --path . --fixed-fps 60 -s res://tools/capture_stations.gd [-- 17 2]
## Argumenty po "--": tylko zrzuty, których nazwa zaczyna się od któregoś z nich.
## Postać jest tu przestawiana ręcznie (ustawienie kadru), w grze dochodzi się
## na stanowiska samemu.
extends SceneTree

const OUT: String = "res://reports/screens/stations"

var _scene: Node
## Katalog zrzutów (narzędzia pochodne podmieniają).
var OUT_DIR: String = OUT
var _frame: int = 0
var _follow: Callable = Callable()
var _shots: Array = []


func _crew() -> CrewMember:
	return _scene.get("crew")


func _player() -> PlayerCrewController:
	return _scene.get("player")


## Stoi (albo pełza) w punkcie: stopy na `floor_y`, wysokość postaci `h`.
func _stand(p: Vector3, floor_y: float, yaw: float, pitch: float, h: float = CrewMember.HEIGHT) -> void:
	var c: CrewMember = _crew()
	if c.state == CrewMember.State.SEATED:
		c.stand_up()
		_player()._update_weapon()
	c._set_height(h)
	c.position = Vector3(p.x, floor_y + 0.5 * h + 0.01, p.z)
	# Na stojąco: podłoga z kolizji (wysokości pokładów zmieniają się z modelem,
	# np. R87 podniósł pokład pilotów o 12 cm; stałe floor_y są przybliżone).
	if h == CrewMember.HEIGHT:
		c._place_standing(Vector3(p.x, floor_y + 0.9, p.z))
	c.velocity = Vector3.ZERO
	c.look_yaw = yaw
	c.look_pitch = pitch


func _sit(station: StringName, yaw: float, pitch: float) -> void:
	var c: CrewMember = _crew()
	if c.state == CrewMember.State.SEATED:
		c.stand_up()
	var interior: InteriorData = (_scene.get("aircraft") as AircraftNode).aircraft_data.interior
	var i: int = interior.station_index(station)
	c.position = interior.access_point(i)
	c.try_sit(0.5)
	c.look_yaw = yaw
	c.look_pitch = pitch
	_player()._update_weapon()
	var w: CrewWeapon = _player()._weapon
	if w != null:
		w.aim_direction(-c.eye_transform().basis.z)
		w.snap()


func _initialize() -> void:
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(OUT))
	_scene = (load("res://scenes/flight_test/flight_test.tscn") as PackedScene).instantiate()
	root.add_child(_scene)
	# [klatka, nazwa, akcja przed zrzutem]
	_shots = [
		[90, "10_deck_hole", func() -> void:
			(_scene.get("overlay") as Label).visible = false
			_stand(Vector3(0.0, 0.0, -1.55), -0.6, 0.0, -0.75)],
		[110, "11_tunnel_crawl", func() -> void:
			_stand(Vector3(0.0, 0.0, -2.3), -1.05, 0.0, -0.05, 0.6)],
		[130, "12_tunnel_to_nose", func() -> void:
			_stand(Vector3(0.0, 0.0, -3.1), -1.05, 0.0, 0.05, 0.6)],
		[150, "13_nose_interior", func() -> void:
			_stand(Vector3(0.1, 0.0, -4.3), -0.78, 0.0, -0.15)],
		[170, "13b_nose_aft", func() -> void:
			_stand(Vector3(0.0, 0.0, -5.6), -0.78, PI, -0.3)],
		[190, "14_nose_gun", func() -> void:
			_sit(&"nose_gun", 0.15, -0.05)],
		[210, "15_cheek_gun", func() -> void:
			_sit(&"cheek_gun", 1.3, 0.05)],
		[230, "16_navigator_panel", func() -> void:
			_sit(&"navigator", 1.35, -0.3)],
		[250, "17_top_turret", func() -> void:
			_sit(&"top_turret", 0.0, 0.15)],
		[330, "17b_top_turret_aft", func() -> void:
			var c: CrewMember = _crew()
			c.look_yaw = PI - 0.4
			c.look_pitch = 0.1],
		[350, "18_ball_turret", func() -> void:
			_sit(&"ball_turret", 0.3, -0.25)],
		[420, "18b_ball_turret_down", func() -> void:
			var c: CrewMember = _crew()
			c.look_yaw = 1.2
			c.look_pitch = -1.0],
		[440, "19_tail_crawl", func() -> void:
			_stand(Vector3(0.0, 0.0, 11.0), -0.33, PI, -0.05, 0.9)],
		[460, "20_tail_gunner", func() -> void:
			_sit(&"tail", PI, 0.0)],
		[480, "21_radio_gun", func() -> void:
			_sit(&"radio_gun", PI, 0.45)],
		[500, "22_radio_hatch_below", func() -> void:
			_stand(Vector3(0.0, 0.0, 2.2), -0.62, PI, 0.9)],
		[520, "23_waist_gun_firing", func() -> void:
			_sit(&"waist_right", -1.6, 0.05)
			_player()._weapon.trigger = true],
		[540, "24_tail_firing", func() -> void:
			_player()._weapon.trigger = false
			_sit(&"tail", PI + 0.2, 0.1)
			_player()._weapon.trigger = true],
		[560, "25_cockpit_hint", func() -> void:
			_player()._weapon.trigger = false
			_sit(&"pilot", -0.15, -0.3)],
		[580, "26_waist_walk", func() -> void:
			_stand(Vector3(0.0, 0.0, 6.2), -0.5, 0.0, -0.1)],
		[600, "27_radio_room", func() -> void:
			_stand(Vector3(0.0, 0.0, 3.4), -0.62, 0.0, -0.1)],
		[620, "28_exterior_turrets", func() -> void:
			_sit(&"top_turret", 0.6, 0.3)
			var p: PlayerCrewController = _player()
			p.exterior_view = true
			(_scene.get("aircraft") as AircraftNode).set_interior_visible(false)
			p._orbit_yaw = 2.4
			p._orbit_pitch = -0.15],
		[640, "29_engineer_panel", func() -> void:
			var p: PlayerCrewController = _player()
			p.exterior_view = false
			(_scene.get("aircraft") as AircraftNode).set_interior_visible(true)
			_stand(Vector3(0.0, 0.0, -1.55), -0.6, -1.25, -0.05)],
		[660, "30_top_turret_below", func() -> void:
			_stand(Vector3(0.0, 0.0, -1.3), -0.6, 0.0, 1.0)],
		[680, "31_waist_aft", func() -> void:
			_stand(Vector3(0.0, 0.0, 4.4), -0.5, PI, -0.05)],
		[700, "32_waist_forward", func() -> void:
			_stand(Vector3(0.0, 0.0, 8.3), -0.5, 0.0, 0.0)],
		[720, "33_tail_forward", func() -> void:
			_stand(Vector3(0.0, 0.0, 12.6), -0.2, 0.0, -0.1, 0.9)],
		[740, "34_radio_room_fwd", func() -> void:
			_stand(Vector3(0.0, 0.0, 3.2), -0.62, 0.0, -0.05)],
		[780, "36_bomb_bay", func() -> void:
			_stand(Vector3(0.0, 0.0, -0.6), -0.62, PI, 0.05)],
		[800, "37_radio_left_low", func() -> void:
			_stand(Vector3(0.0, 0.0, 2.9), -0.62, 1.9, -0.45)],
		[760, "35_nose_right", func() -> void:
			_stand(Vector3(0.1, 0.0, -4.9), -0.78, -2.1, -0.15)],
		[820, "38_tail_up_side", func() -> void:
			_sit(&"tail", PI + 0.5, 0.45)],
		[880, "39_top_turret_up", func() -> void:
			_sit(&"top_turret", 0.3, 0.6)],
		[940, "40_cockpit_roof", func() -> void:
			_sit(&"pilot", 0.3, 0.7)],
		[960, "41_nose_aft_gap", func() -> void:
			_stand(Vector3(-0.2, 0.0, -4.6), -0.78, PI, 0.15)],
		[980, "42_bombardier", func() -> void:
			_sit(&"bombardier", 0.0, -0.35)],
		[1000, "43_waist_wall_head", func() -> void:
			_stand(Vector3(0.4, 0.0, 6.0), -0.5, -1.2, 0.5)],
		[1020, "44_panel_pilot", func() -> void:
			_stand(Vector3(-0.45, 0.0, -3.05), -0.37, 0.0, -0.35)],
		[1040, "45_panel_engines", func() -> void:
			_stand(Vector3(0.45, 0.0, -3.05), -0.37, 0.0, -0.35)],
		[1060, "46_nav_panel_close", func() -> void:
			_stand(Vector3(-0.3, 0.0, -4.85), -0.78, 1.57, -0.45)],
		[1080, "47_engineer_close", func() -> void:
			_stand(Vector3(0.25, 0.0, -1.92), -0.4, -1.57, -0.45)],
		[1090, "47b_engineer_wide", func() -> void:
			_stand(Vector3(0.45, 0.0, -2.6), -0.6, -2.2, -0.3)],
		[1100, "48_nav_table", func() -> void:
			_stand(Vector3(-0.25, 0.0, -4.25), -0.78, 1.4, -0.9)],
		[1120, "49_radio_table", func() -> void:
			_stand(Vector3(-0.55, 0.0, 2.15), -0.62, PI, -0.7)],
		[1140, "50_waist_intercom", func() -> void:
			_stand(Vector3(0.2, 0.0, 6.0), -0.5, -1.4, -0.05)],
		[1160, "51_engineer_seated", func() -> void:
			_sit(&"engineer", -1.57, -0.35)],
		[1180, "52_pedestal_behind", func() -> void:
			_stand(Vector3(0.0, 0.0, -2.3), -0.37, 0.0, -0.75)],
		[1200, "53_engineer_stool", func() -> void:
			_stand(Vector3(-0.1, 0.0, -2.55), -0.37, -2.5, -0.6)],
		[1220, "54_pedestal_side", func() -> void:
			_stand(Vector3(-0.55, 0.0, -2.6), -0.37, -1.0, -0.6)],
		[1240, "55_exterior_tail", func() -> void:
			_sit(&"tail", PI, 0.0)
			var p: PlayerCrewController = _player()
			p.set_process(false)
			var ac: Node3D = _scene.get("aircraft") as Node3D
			var eye: Vector3 = Vector3(2.2, 1.1, 18.6)
			var cam_t: Transform3D = Transform3D(Basis.looking_at(Vector3(0.0, 0.25, 15.3) - eye, Vector3.UP), eye)
			_follow = func() -> void: p.camera.global_transform = ac.global_transform * cam_t
			process_frame.connect(_follow)],
		[1260, "56_tail_gunner_aim", func() -> void:
			var p: PlayerCrewController = _player()
			p.set_process(true)
			if _follow.is_valid():
				process_frame.disconnect(_follow)
			_sit(&"tail", PI - 0.45, 0.25)],
		[1280, "57_norden_side", func() -> void:
			_stand(Vector3(0.45, 0.0, -5.55), -0.78, 0.75, -0.45)],
		[1300, "58_exterior_nose", func() -> void:
			var p: PlayerCrewController = _player()
			p.set_process(false)
			var ac: Node3D = _scene.get("aircraft") as Node3D
			var eye: Vector3 = Vector3(1.6, 0.3, -8.6)
			var cam_t: Transform3D = Transform3D(Basis.looking_at(Vector3(0.0, -0.2, -6.0) - eye, Vector3.UP), eye)
			_follow = func() -> void: p.camera.global_transform = ac.global_transform * cam_t
			process_frame.connect(_follow)],
	]
	var only: PackedStringArray = OS.get_cmdline_user_args()
	if not only.is_empty():
		var keep: Array = []
		var t: int = 90
		for s: Array in _shots:
			for o: String in only:
				if String(s[1]).begins_with(o):
					# Klatki co 60 (wieżyczki potrzebują czasu na obrót).
					keep.append([t, s[1], s[2]])
					t += 60
					break
		_shots = keep


func _process(_dt: float) -> bool:
	_frame += 1
	if _frame == 2:
		(_scene.get("overlay") as Label).visible = false
	for s: Array in _shots:
		if _frame == int(s[0]) - 8:
			(s[2] as Callable).call()
		if _frame == int(s[0]):
			var img: Image = root.get_viewport().get_texture().get_image()
			img.save_png("%s/%s.png" % [OUT_DIR, s[1]])
			print("saved ", s[1])
	return _frame > int(_shots[-1][0]) + 2 if not _shots.is_empty() else true
