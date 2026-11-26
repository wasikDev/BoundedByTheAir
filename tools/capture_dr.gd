## Narzędzie deweloperskie: ziemia z mapy misji widziana z samolotu i mapa
## z pozycją zliczeniową do reports/screens/navigation/.
##   VK_ICD_FILENAMES=/opt/lavapipe/lvp_icd.json xvfb-run -s "-screen 0 1280x720x24" \
##     godot --path . --fixed-fps 60 -s res://tools/capture_dr.gd
## Ślad na arkuszu jest symulowany krokami DR (bez lotu w czasie rzeczywistym).
extends SceneTree

const OUT: String = "res://reports/screens/navigation"

var _scene: Node
var _frame: int = 0
var _shots: Array = []


func _ac() -> AircraftNode:
	return _scene.get("aircraft")


## Samolot nad punktem mapy [mi] na wysokości [m], kurs [°].
func _place(map_pos: Vector2, alt_m: float, heading: float) -> void:
	var ac: AircraftNode = _ac()
	var w: Vector2 = NavMath.map_to_world(map_pos)
	ac.fm.reset_level(alt_m, 100.0, heading)
	ac.fm.state.position = DVec3.new(w.x, alt_m, w.y)
	ac.autopilot.target_altitude = alt_m
	ac.autopilot.target_heading_deg = heading
	ac.world_origin.shift_to(ac.fm.state.position)
	ac._apply_transform()
	ac.reset_physics_interpolation()


func _ext(yaw: float, pitch: float) -> void:
	var p: PlayerCrewController = _scene.get("player")
	p.exterior_view = true
	_ac().set_interior_visible(false)
	p._orbit_yaw = yaw
	p._orbit_pitch = pitch


## Symulowany lot po planie: kurs z planu (prognoza), wiatr prawdziwy.
func _fly_plan(minutes: float) -> void:
	var ac: AircraftNode = _ac()
	var plan: FlightPlan = ac.flight_plan
	var dr: DeadReckoning = ac.dead_reckoning
	plan.active_leg = 0
	dr.start(plan.waypoints[0].position)
	var truth: Vector2 = dr.position
	var t: float = 0.0
	while t < minutes * 60.0:
		var g: Dictionary = plan.guidance(dr.position, 20000.0, 155.0)
		var alt: float = plan.waypoints[g["to"]].altitude_ft
		var tas: float = NavMath.tas_mph(155.0, alt)
		dr.step(10.0, g["heading"], tas, plan.wind_at(alt))
		var tw: Vector2 = plan.mission.true_wind_at(alt)
		truth += (NavMath.dir(g["heading"]) * tas + NavMath.dir(tw.x + 180.0) * tw.y) * 10.0 / 3600.0
		plan.update_progress(dr.position)
		t += 10.0
		# Namiar nad wybrzeżem wroga po 70 min (rozpoznane miejsce = prawda).
		if absf(t - 70.0 * 60.0) < 5.0:
			dr.fix(truth)
	print("po %.0f min: DR (%.0f, %.0f), prawda (%.0f, %.0f), błąd %.1f mi" % [minutes, dr.position.x, dr.position.y, truth.x, truth.y, dr.position.distance_to(truth)])
	ac.nav_chart.redraw()


func _initialize() -> void:
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(OUT))
	_scene = (load("res://scenes/flight_test/flight_test.tscn") as PackedScene).instantiate()
	root.add_child(_scene)
	_shots = [
		[60, "", func() -> void:
			(_scene.get("overlay") as Label).visible = false
			_place(Vector2(96.0, 20.0), 4500.0, 70.0)
			_ext(2.6, -0.85)],
		[100, "80_ground_home_coast", func() -> void:
			pass],
		[110, "", func() -> void:
			_place(Vector2(268.0, 40.0), 6100.0, 90.0)
			_ext(2.2, -0.9)],
		[150, "81_ground_town_halbach", func() -> void:
			pass],
		[160, "", func() -> void:
			_fly_plan(115.0)],
		[175, "", func() -> void:
			var img: Image = _ac().nav_chart.viewport.get_texture().get_image()
			img.save_png("%s/nav_chart_sheet_5_pozycja_zliczeniowa.png" % OUT)
			print("saved sheet")],
	]


func _process(_dt: float) -> bool:
	_frame += 1
	for s: Array in _shots:
		if _frame == int(s[0]) - 8:
			(s[2] as Callable).call()
		if _frame == int(s[0]) and String(s[1]) != "":
			var img: Image = root.get_viewport().get_texture().get_image()
			img.save_png("%s/%s.png" % [OUT, s[1]])
			print("saved ", s[1])
	return _frame > int(_shots[-1][0]) + 2
