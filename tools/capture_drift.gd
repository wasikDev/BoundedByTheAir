## Narzędzie deweloperskie: zrzuty dryfomierza B-3 (okular, widok w dół,
## pomiar znosu i prędkości, wiatr w dzienniku) do reports/screens/navigation/.
##   VK_ICD_FILENAMES=/opt/lavapipe/lvp_icd.json xvfb-run -s "-screen 0 1280x720x24" \
##     godot --path . --fixed-fps 60 -s res://tools/capture_drift.gd
extends SceneTree

const OUT: String = "res://reports/screens/navigation"

var _scene: Node
var _frame: int = 0
var _shots: Array = []
var _t_start: int = -1


func _ac() -> AircraftNode:
	return _scene.get("aircraft")


func _dm() -> DriftMeter:
	return _ac().drift_meter


func _look_at(p: Vector3) -> void:
	var c: CrewMember = _scene.get("crew")
	var d: Vector3 = p - c.eye_transform().origin
	c.look_yaw = atan2(-d.x, -d.z)
	c.look_pitch = asin(d.y / d.length())


func _initialize() -> void:
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(OUT))
	_scene = (load("res://scenes/flight_test/flight_test.tscn") as PackedScene).instantiate()
	root.add_child(_scene)
	_shots = [
		[60, "", func() -> void:
			(_scene.get("overlay") as Label).visible = false
			var c: CrewMember = _scene.get("crew")
			var interior: InteriorData = _ac().aircraft_data.interior
			c.position = interior.access_point(interior.station_index(&"navigator"))
			c.try_sit(0.5)
			_look_at(DriftMeter.EYEPIECE)],
		[90, "70_drift_meter_eyepiece", func() -> void:
			_look_at(DriftMeter.EYEPIECE)],
		[110, "71_drift_view_grid_zero", func() -> void:
			_dm().open()],
		[130, "72_drift_view_aligned", func() -> void:
			_dm().rotate_grid(_dm().true_drift_deg())],
		[132, "", func() -> void:
			_dm().timing_mark()
			_t_start = _frame],
		[150, "73_drift_view_timing", func() -> void:
			pass],
		[400, "", func() -> void:
			pass],
		[430, "74_drift_view_wind", func() -> void:
			pass],
		[436, "", func() -> void:
			_dm().log_wind()],
		[450, "", func() -> void:
			_dm().close()
			var img: Image = _ac().nav_chart.viewport.get_texture().get_image()
			img.save_png("%s/nav_chart_sheet_4_wiatr_zmierzony.png" % OUT)],
	]


func _process(_dt: float) -> bool:
	_frame += 1
	# Drugi znak pomiaru, gdy przypięty punkt dojdzie do tylnego drutu.
	if _t_start > 0 and _dm().timing_state == 1:
		var pin: Vector2 = _dm().pin_view_px()
		var c: Vector2 = Vector2(DriftMeter.VIEW_PX, DriftMeter.VIEW_PX) * 0.5
		var a: float = deg_to_rad(_dm().drift_setting)
		var along: Vector2 = Vector2(sin(a), -cos(a))
		if pin.x >= 0.0 and (pin - c).dot(along) <= -DriftMeter.wire_px():
			_dm().timing_mark()
			print("pomiar: %.2f s, GS %.0f mph, wiatr %s, znos prawdziwy %.1f" % [_dm().timing_s, _dm().groundspeed_mph, _dm().wind, _dm().true_drift_deg()])
	for s: Array in _shots:
		if _frame == int(s[0]) - 8:
			(s[2] as Callable).call()
		if _frame == int(s[0]) and String(s[1]) != "":
			var img: Image = root.get_viewport().get_texture().get_image()
			img.save_png("%s/%s.png" % [OUT, s[1]])
			print("saved ", s[1])
	return _frame > int(_shots[-1][0]) + 2
