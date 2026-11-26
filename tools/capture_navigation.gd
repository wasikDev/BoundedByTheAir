## Narzędzie deweloperskie: zrzuty mapy nawigatora (NavChart) i edycji trasy
## do reports/screens/navigation/ oraz sam arkusz (nav_chart_sheet*.png).
##   VK_ICD_FILENAMES=/opt/lavapipe/lvp_icd.json xvfb-run -s "-screen 0 1280x720x24" \
##     godot --path . --fixed-fps 60 -s res://tools/capture_navigation.gd
extends SceneTree

const OUT: String = "res://reports/screens/navigation"

var _scene: Node
var _frame: int = 0
var _shots: Array = []
## Punkt arkusza [px], na który patrzy postać (płynne przeciąganie).
var _aim_from: Vector2 = Vector2(-1, -1)
var _aim_to: Vector2 = Vector2(-1, -1)
var _aim_t0: int = 0
var _aim_frames: int = 1


func _crew() -> CrewMember:
	return _scene.get("crew")


func _ac() -> AircraftNode:
	return _scene.get("aircraft")


func _chart() -> NavChart:
	return _ac().nav_chart


func _sit_navigator() -> void:
	var c: CrewMember = _crew()
	var interior: InteriorData = _ac().aircraft_data.interior
	var i: int = interior.station_index(&"navigator")
	c.position = interior.access_point(i)
	c.try_sit(0.5)


## Patrz na punkt w układzie samolotu.
func _look_at(p: Vector3) -> void:
	var c: CrewMember = _crew()
	var d: Vector3 = p - c.eye_transform().origin
	c.look_yaw = atan2(-d.x, -d.z)
	c.look_pitch = asin(d.y / d.length())


func _look_px(px: Vector2) -> void:
	_look_at(NavChart.sheet_point(px))


func _wp_px(id: StringName) -> Vector2:
	var plan: FlightPlan = _chart().plan
	for w: WaypointData in plan.waypoints:
		if w.id == id:
			return _chart().map_to_px(w.position)
	return Vector2(-1, -1)


func _save_sheet(name: String) -> void:
	var img: Image = _chart().viewport.get_texture().get_image()
	img.save_png("%s/%s.png" % [OUT, name])


func _initialize() -> void:
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(OUT))
	_scene = (load("res://scenes/flight_test/flight_test.tscn") as PackedScene).instantiate()
	root.add_child(_scene)
	# [klatka, nazwa (pusta = bez zrzutu), akcja przed zrzutem]
	_shots = [
		[60, "", func() -> void:
			(_scene.get("overlay") as Label).visible = false
			_sit_navigator()
			_look_px(Vector2(1024, 760))],
		[90, "60_nav_seated_table", func() -> void:
			_look_px(Vector2(1024, 760))],
		[110, "61_nav_map_zoom", func() -> void:
			Input.action_press(&"zoom_view")
			_look_px(Vector2(1024, 560))],
		[130, "62_nav_hover_waypoint", func() -> void:
			_look_px(_wp_px(&"turn_n"))],
		[132, "", func() -> void:
			_save_sheet("nav_chart_sheet_1_odprawa")
			_chart().press_primary()
			# Skrót przez zagłębie Halbach: bliżej, ale w środku flaku.
			_aim_from = _wp_px(&"turn_n")
			_aim_to = _chart().map_to_px(Vector2(268.0, 40.0))
			_aim_t0 = _frame
			_aim_frames = 20],
		[160, "63_nav_drag_through_flak", func() -> void:
			pass],
		[164, "", func() -> void:
			_chart().release_primary()
			_save_sheet("nav_chart_sheet_2_skrot_przez_flak")],
		[185, "64_nav_log_zoom", func() -> void:
			_look_px(Vector2(1024, 1560))],
		[200, "", func() -> void:
			# Powrót: punkt zwrotny dalej na północ, omija flak.
			_look_px(_wp_px(&"turn_n"))],
		[204, "", func() -> void:
			_chart().press_primary()
			_aim_from = _wp_px(&"turn_n")
			_aim_to = _chart().map_to_px(Vector2(300.0, 92.0))
			_aim_t0 = _frame
			_aim_frames = 16],
		[226, "", func() -> void:
			_chart().release_primary()],
		[236, "", func() -> void:
			# Nowy punkt na odcinku powrotnym i wysokość 15 000 ft (słabszy wiatr).
			var plan: FlightPlan = _chart().plan
			var a: Vector2 = _wp_px(&"turn_s")
			var b: Vector2 = _wp_px(&"coast_back")
			_look_px(a.lerp(b, 0.5) + Vector2(0, 2))],
		[244, "65_nav_hover_leg", func() -> void:
			pass],
		[246, "", func() -> void:
			_chart().press_secondary()],
		[252, "", func() -> void:
			for k: int in 9:
				_chart().wheel(-1)],
		[262, "66_nav_new_turn_point", func() -> void:
			pass],
		[266, "", func() -> void:
			Input.action_release(&"zoom_view")
			_save_sheet("nav_chart_sheet_3_nowy_zwrot")],
		[290, "67_nav_standing_overview", func() -> void:
			var c: CrewMember = _crew()
			c.stand_up()
			c.position = Vector3(-0.15, c.position.y, -4.75)
			_look_at(NavChart.CENTER)],
	]


func _process(_dt: float) -> bool:
	_frame += 1
	if _aim_from.x >= 0.0 and _frame <= _aim_t0 + _aim_frames:
		_look_px(_aim_from.lerp(_aim_to, float(_frame - _aim_t0) / _aim_frames))
	for s: Array in _shots:
		if _frame == int(s[0]) - 8:
			(s[2] as Callable).call()
		if _frame == int(s[0]) and String(s[1]) != "":
			var img: Image = root.get_viewport().get_texture().get_image()
			img.save_png("%s/%s.png" % [OUT, s[1]])
			print("saved ", s[1])
	return _frame > int(_shots[-1][0]) + 2
