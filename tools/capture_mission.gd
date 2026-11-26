## Narzędzie deweloperskie (N5): cała misja symulowana krokami (kurs z planu,
## wiatr prawdziwy, namiar nad wybrzeżem, zrzut przy celu, powrót) i arkusz
## z wynikiem i prawdziwym śladem do reports/screens/navigation/.
##   VK_ICD_FILENAMES=/opt/lavapipe/lvp_icd.json xvfb-run -s "-screen 0 1280x720x24" \
##     godot --path . --fixed-fps 60 -s res://tools/capture_mission.gd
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


## Lot po planie do końca: kurs z planu (prognoza/zmierzony), wiatr prawdziwy.
func _fly_mission() -> void:
	var ac: AircraftNode = _ac()
	var plan: FlightPlan = ac.flight_plan
	var dr: DeadReckoning = ac.dead_reckoning
	ac.sim_frozen = true
	var res: MissionResult = MissionResult.new(plan)
	ac.mission_result = res
	plan.active_leg = 0
	dr.start(plan.waypoints[0].position)
	var truth: Vector2 = dr.position
	var t: float = 0.0
	var fuel: float = plan.fuel_on_board_gal - plan.mission.chart().start_taxi_gal
	var ti: int = plan.target_index()
	while t < 7.0 * 3600.0 and not res.returned:
		var g: Dictionary = plan.guidance(dr.position, 20000.0, 155.0)
		var alt: float = maxf(plan.waypoints[g["to"]].altitude_ft, 3000.0)
		var tas: float = NavMath.tas_mph(155.0, alt)
		dr.step(10.0, g["heading"], tas, plan.wind_at(alt))
		var tw: Vector2 = plan.mission.true_wind_at(alt)
		var gv: Vector2 = NavMath.dir(g["heading"]) * tas + NavMath.dir(tw.x + 180.0) * tw.y
		truth += gv * 10.0 / 3600.0
		fuel -= plan.mission.chart().cruise_gph_at(alt, 155.0) * 10.0 / 3600.0
		t += 10.0
		res.track(10.0, truth, t, fuel)
		# Bombardier zrzuca, gdy wg nawigatora punkt zrzutu jest pod samolotem.
		var to_t: float = dr.position.distance_to(plan.waypoints[ti].position)
		if not res.bombed and g["to"] == ti and to_t < MissionResult.bomb_throw_mi(alt, gv).length():
			res.record_release(truth, dr.position, gv, alt, t)
		var leg0: int = plan.active_leg
		plan.update_progress(dr.position)
		# Krążenie nad zbiórką (radiolatarnia: DR i prawda zostają na miejscu).
		if leg0 == 0 and plan.active_leg == 1:
			var hold: float = plan.waypoints[1].hold_min * 60.0
			t += hold
			dr.elapsed_s += hold
			fuel -= plan.mission.chart().cruise_gph_at(12000.0, 155.0) * hold / 3600.0
			dr.fix(plan.waypoints[1].position)
			truth = plan.waypoints[1].position
		# Lotnisko widać z 15 mil: ostatni namiar.
		if plan.active_leg == plan.legs.size() - 1 and dr.position.distance_to(plan.waypoints[-1].position) < 15.0 and dr.fix_position != truth and dr.fixes.size() < 6:
			dr.fix(truth)
		# Własne wybrzeże rozpoznane: namiar.
		if leg0 != plan.active_leg and plan.active_leg == plan.legs.size() - 1:
			dr.fix(truth)
		# Namiary: nad wybrzeżem wroga i nad Halbach (rozpoznane miasto).
		if [115.0, 140.0].any(func(m: float) -> bool: return absf(t - m * 60.0) < 5.0):
			dr.fix(truth)
	print("powrót %s, zrzut %.1f mi od celu, zostaje %.0f gal" % [res.returned, res.miss_mi, fuel])
	ac.nav_chart.redraw()


func _initialize() -> void:
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(OUT))
	_scene = (load("res://scenes/flight_test/flight_test.tscn") as PackedScene).instantiate()
	root.add_child(_scene)
	_shots = [
		[40, "", func() -> void:
			_ac().flight_plan.change_hold(1, 2)
			_fly_mission()],
		[55, "", func() -> void:
			var img: Image = _ac().nav_chart.viewport.get_texture().get_image()
			img.save_png("%s/nav_chart_sheet_7_wynik_misji.png" % OUT)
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
