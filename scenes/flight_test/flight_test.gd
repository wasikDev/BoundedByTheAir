## Scena testowa M1: lot samolotu testowego nad siatką terenu, chodzenie
## po kadłubie w locie, floating origin. Sterowanie w README (sekcja M1).
extends Node3D

const AIRCRAFT_PATH: String = "res://data/aircraft/testbox/aircraft.tres"
const MISSION_PATH: String = "res://data/missions/m01_kessen.tres"
## Pas startowy (beton, 2000 x 45 m) między wieżami, kierunek 360°.
const RUNWAY_X: float = 1000.0
const RUNWAY_LENGTH: float = 2000.0

@export var start_altitude_m: float = 1500.0
@export var start_speed_ms: float = 75.0

var world_origin: WorldOrigin
var aircraft: AircraftNode
var crew: CrewMember
var player: PlayerCrewController
var overlay: Label
## Lotniska myśliwców z misji (scenografia z paczki Bf 109) i ataki myśliwców.
var airfields: Array[FieldAirfield] = []
var fighter_groups: Array[FighterGroup] = []
## Ostrzał flak (klawisz 9): null = wyłączony.
var flak: FlakField
var _overlay_visible: bool = true


func _ready() -> void:
	InputSetup.ensure_actions()
	_build_environment()
	world_origin = WorldOrigin.new()
	world_origin.name = "WorldOrigin"
	add_child(world_origin)
	_build_ground()
	aircraft = AircraftNode.new()
	aircraft.name = "PlayerAircraft"
	aircraft.aircraft_data = load(AIRCRAFT_PATH) as AircraftData
	aircraft.mission = load(MISSION_PATH) as MissionData  # ten sam zasób co ziemia (cache)
	aircraft.start_altitude_m = start_altitude_m
	aircraft.start_speed_ms = start_speed_ms
	aircraft.turbulence_sigma = 0.5
	world_origin.add_child(aircraft)
	crew = CrewMember.new()
	crew.name = "Player"
	crew.aircraft = aircraft
	crew.position = aircraft.aircraft_data.interior.spawn_position
	aircraft.hull.add_child(crew)
	var cam: Camera3D = Camera3D.new()
	cam.fov = 75.0
	cam.near = 0.05
	cam.far = 60000.0
	add_child(cam)
	cam.make_current()
	player = PlayerCrewController.new()
	player.name = "PlayerController"
	add_child(player)
	player.setup(aircraft, crew, cam)
	# Wygląd filmowy, brud i efekty kamery (F10: ustawienia).
	CinematicLook.attach(self, aircraft, cam, player)
	# LOD, cienie drobnych detali, zasięg obiektów świata, skala 3D (F10).
	PerformanceTuning.attach(self, aircraft, world_origin)
	# Panel losowych awarii (F9).
	var fp: FailurePanel = FailurePanel.new()
	fp.name = "FailurePanel"
	fp.aircraft = aircraft
	add_child(fp)
	var ui: CanvasLayer = CanvasLayer.new()
	add_child(ui)
	overlay = Label.new()
	overlay.position = Vector2(12, 12)
	overlay.add_theme_color_override(&"font_color", Color(1, 1, 0.85))
	overlay.add_theme_color_override(&"font_shadow_color", Color(0, 0, 0, 0.8))
	ui.add_child(overlay)


func _build_environment() -> void:
	var env: Environment = Environment.new()
	var sky: Sky = Sky.new()
	var sky_mat: ProceduralSkyMaterial = ProceduralSkyMaterial.new()
	sky_mat.sky_top_color = Color(0.25, 0.42, 0.75)
	sky_mat.sky_horizon_color = Color(0.7, 0.78, 0.88)
	sky.sky_material = sky_mat
	env.background_mode = Environment.BG_SKY
	env.sky = sky
	env.ambient_light_source = Environment.AMBIENT_SOURCE_SKY
	env.tonemap_mode = Environment.TONE_MAPPER_FILMIC
	env.fog_enabled = true
	env.fog_light_color = Color(0.7, 0.78, 0.88)
	env.fog_density = 0.000015
	var we: WorldEnvironment = WorldEnvironment.new()
	we.environment = env
	add_child(we)
	var sun: DirectionalLight3D = DirectionalLight3D.new()
	sun.rotation_degrees = Vector3(-40.0, 30.0, 0.0)
	sun.shadow_enabled = true
	# 2 kaskady do 120 m: pierwsza (do ok. 14 m) ostra w kabinie, druga na
	# cały samolot z widoku z zewnątrz. Dalej cieni nie widać (z 7 km ziemia
	# ich nie dostaje), a każda kaskada to ponowne rysowanie całego samolotu.
	sun.directional_shadow_mode = DirectionalLight3D.SHADOW_PARALLEL_2_SPLITS
	sun.directional_shadow_max_distance = 120.0
	sun.directional_shadow_split_1 = 0.12
	add_child(sun)


func _build_ground() -> void:
	var ground: MeshInstance3D = MeshInstance3D.new()
	var plane: PlaneMesh = PlaneMesh.new()
	# Cały obszar mapy misji (ok. 870 x 500 km) z zapasem.
	plane.size = Vector2(2000000.0, 2000000.0)
	ground.mesh = plane
	var mat: ShaderMaterial = ShaderMaterial.new()
	mat.shader = load("res://scenes/flight_test/ground.gdshader") as Shader
	ground.material_override = mat
	ground.name = "Ground"
	world_origin.add_child(ground)
	var mission: MissionData = load(MISSION_PATH) as MissionData
	if mission != null:
		MissionGround.attach(self, mission, mat)
		airfields = FieldAirfield.attach_mission(world_origin, mission)
	var runway: MeshInstance3D = MeshInstance3D.new()
	var rw: BoxMesh = BoxMesh.new()
	rw.size = Vector3(45.0, 0.1, RUNWAY_LENGTH)
	var rw_mat: StandardMaterial3D = StandardMaterial3D.new()
	rw_mat.albedo_color = Color(0.22, 0.22, 0.21)
	rw_mat.metallic_specular = 0.05
	rw_mat.roughness = 0.95
	rw.material = rw_mat
	runway.mesh = rw
	runway.position = Vector3(RUNWAY_X, 0.0, -0.5 * RUNWAY_LENGTH + 100.0)
	runway.name = "Runway"
	world_origin.add_child(runway)
	# Punkty odniesienia (wieże co 2 km), żeby było widać prędkość i wysokość.
	var mm: MultiMesh = MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	var box: BoxMesh = BoxMesh.new()
	box.size = Vector3(30.0, 120.0, 30.0)
	var tower_mat: StandardMaterial3D = StandardMaterial3D.new()
	tower_mat.albedo_color = Color(0.55, 0.5, 0.45)
	box.material = tower_mat
	mm.mesh = box
	mm.instance_count = 41 * 41
	var idx: int = 0
	for ix: int in range(-20, 21):
		for iz: int in range(-20, 21):
			mm.set_instance_transform(idx, Transform3D(Basis.IDENTITY, Vector3(ix * 2000.0, 60.0, iz * 2000.0)))
			idx += 1
	var mmi: MultiMeshInstance3D = MultiMeshInstance3D.new()
	mmi.multimesh = mm
	mmi.name = "Towers"
	world_origin.add_child(mmi)


func _unhandled_input(event: InputEvent) -> void:
	var ap: TestAutopilot = aircraft.autopilot
	if event.is_action_pressed(&"debug_overlay"):
		_overlay_visible = not _overlay_visible
		overlay.visible = _overlay_visible
	elif event.is_action_pressed(&"debug_turn_left"):
		aircraft.engage_autopilot(true)
		ap.bank_override_deg = -60.0
	elif event.is_action_pressed(&"debug_turn_right"):
		aircraft.engage_autopilot(true)
		ap.bank_override_deg = 60.0
	elif event.is_action_pressed(&"debug_pushover"):
		aircraft.engage_autopilot(true)
		ap.bank_override_deg = NAN
		ap.pitch_override_deg = -25.0
	elif event.is_action_pressed(&"debug_level"):
		aircraft.engage_autopilot(false)
		aircraft.engage_autopilot(true)
	elif event.is_action_pressed(&"debug_runway"):
		start_on_runway()
	elif event.is_action_pressed(&"debug_fighters"):
		launch_fighters(1, FighterData.fw190a6())
	elif event.is_action_pressed(&"debug_airfield"):
		fly_over_airfield()
	elif event.is_action_pressed(&"debug_turbulence"):
		var a: Atmosphere = aircraft.fm.atmosphere
		a.turbulence_sigma = 3.0 if a.turbulence_sigma < 1.0 else 0.5
	elif event.is_action_pressed(&"debug_cabin_fire"):
		ignite_cabin_near(crew.position)
	elif event.is_action_pressed(&"debug_flak"):
		toggle_flak()


## Włącza / wyłącza ostrzał przeciwlotniczy samolotu gracza (FlakField z
## odłamkami w modelu uszkodzeń). Zwraca nowy stan.
func toggle_flak() -> bool:
	if flak == null:
		flak = FlakField.new()
		flak.name = "Flak"
		flak.target = aircraft
		flak.real_damage = true
		add_child(flak)
		return true
	flak.enabled = not flak.enabled
	return flak.enabled


## Ogień w strefie wnętrza najbliższej punktowi (układ samolotu): test gaśnic.
func ignite_cabin_near(p: Vector3) -> StringName:
	var fire: FireZones = aircraft.fm.systems.fire
	var best: StringName = &""
	var best_d: float = INF
	for z: FireZones.Zone in fire.zones:
		var d: float = z.position.distance_to(p)
		if z.interior and d < best_d:
			best_d = d
			best = z.id
	if best != &"":
		fire.ignite(best, 2.0)
	return best


## Atak `count` myśliwców na samolot gracza (z przodu, od ogona, z boku).
## `data` = typ wszystkich (null: mieszany rój Bf 109 / Fw 190).
## Uszkodzone wracają w stronę najbliższego lotniska myśliwców.
func launch_fighters(count: int, data: FighterData = null) -> FighterGroup:
	var g: FighterGroup = FighterGroup.create(aircraft, fighter_groups.size() + 1)
	var home: FieldAirfield = _nearest_airfield()
	if home != null:
		var d: Vector3 = home.position - aircraft.position
		g.home_dir = Vector3(d.x, 0.0, d.z).normalized()
	g.launch(count, data)
	fighter_groups.append(g)
	return g


func _nearest_airfield() -> FieldAirfield:
	var best: FieldAirfield = null
	for a: FieldAirfield in airfields:
		if best == null or a.position.distance_to(aircraft.position) < best.position.distance_to(aircraft.position):
			best = a
	return best


## Przelot nisko (300 m) nad najbliższym lotniskiem myśliwców, autopilot.
func fly_over_airfield() -> void:
	var a: FieldAirfield = _nearest_airfield()
	if a == null:
		return
	var fm: FlightModel = aircraft.fm
	var target: DVec3 = world_origin.to_world(a.position)
	# 2,5 km przed lotniskiem na obecnym kursie: nadlatuje prosto nad pas.
	var v: Vector3 = fm.state.velocity
	var fwd: Vector3 = Vector3(v.x, 0.0, v.z).normalized() if Vector2(v.x, v.z).length() > 1.0 else Vector3.FORWARD
	fm.state.position = DVec3.new(target.x - fwd.x * 2500.0, 300.0, target.z - fwd.z * 2500.0)
	world_origin.shift_to(fm.state.position)
	aircraft._apply_transform()
	aircraft.reset_physics_interpolation()
	aircraft.engage_autopilot(false)
	aircraft.engage_autopilot(true)
	aircraft.autopilot.target_altitude = 300.0


## Samolot na progu pasa, silniki na biegu jałowym, hamulec postojowy,
## gracz w fotelu pilota z wyłączonym autopilotem.
func start_on_runway() -> void:
	var fm: FlightModel = aircraft.fm
	fm.reset_on_ground(0.0, true)
	fm.state.position.x = RUNWAY_X
	aircraft.engage_autopilot(false)
	world_origin.shift_to(fm.state.position)
	aircraft._apply_transform()
	aircraft.reset_physics_interpolation()
	if crew.state == CrewMember.State.SEATED:
		crew.stand_up()
	crew.position = aircraft.aircraft_data.interior.station_positions[0] + Vector3(0.0, 0.3, 0.6)
	crew.velocity = Vector3.ZERO
	player.sit_at_controls()


func _process(_dt: float) -> void:
	if overlay == null or not overlay.visible:
		return
	var fm: FlightModel = aircraft.fm
	var n: Vector3 = fm.load_factor_body()
	var g_feel: Vector3 = -crew.last_g_eff / FlightModel.G
	var stalled: int = 0
	for p: AeroPanel in fm.panels:
		if p.stalled:
			stalled += 1
	overlay.text = "\n".join(PackedStringArray(Array([
		"M2 — debug (F3 ukrywa)",
		"IAS %.0f mph   wys. %.0f ft   kurs %03.0f°" % [Units.ms_to_mph(fm.indicated_airspeed()), Units.m_to_ft(fm.state.altitude()), wrapf(rad_to_deg(atan2(-fm.state.basis().z.x, fm.state.basis().z.z)), 0.0, 360.0)],
		"przeciążenie %.2f g   alfa %.1f°   przeciągnięte panele: %d" % [n.y, fm.alpha_deg, stalled],
		"autopilot: %s   gaz %.0f%%   turbulencja σ=%.1f m/s" % ["WŁ" if aircraft.autopilot_engaged else "wył", fm.controls.throttle(0) * 100.0, fm.atmosphere.turbulence_sigma],
		"załogant: %s %s   odczuwane g (bok %.2f, pion %.2f, wzdł. %.2f)%s" % [CrewMember.State.keys()[crew.state], crew.station_name(), g_feel.x, g_feel.y, g_feel.z, "  [trzyma uchwyt]" if crew.holding else ""],
		"floating origin: przesunięć %d%s" % [world_origin.shift_count, _nav_debug()],
		_fighters_debug(),
		"masa %.0f kg   paliwo %.0f l   CG %+.2f m (wzdł.)   trymer SW %+.2f" % [fm.mass, fm.mass_model.fuel_kg() / MassModel.FUEL_DENSITY_KG_L, fm.cg.z, fm.controls.elevator_trim],
		"podwozie %.0f%%%s   klapy %.0f%%   hamulce %s%s   kółko %s   przyziemny %.2f" % [fm.gear.extension * 100.0, " (na kołach)" if fm.gear.weight_on_wheels else "", fm.flap_position * 100.0,
			"POSTOJOWY" if fm.controls.parking_brake else "%.0f%%" % (maxf(fm.controls.brake_left, fm.controls.brake_right) * 100.0),
			"  KADŁUB NA ZIEMI" if fm.gear.belly_contact else "", "zablokowane" if fm.controls.tailwheel_lock else "wolne", fm.ground_effect],
	] + _engine_lines(fm) + [
		"",
		"Mysz: rozglądanie (klik łapie kursor, Esc puszcza)   WASD: chodzenie   Shift: trzymaj uchwyt   F: zajmij/opuść stanowisko (przy nim)   LPM: ogień przy broni   Alt / środkowy przycisk (trzymaj): swobodne rozglądanie",
		"Pilot: W/S drążek, A/D lotki, Q/E pedały, PgUp/PgDn gaz, Home/End trymer, Z autopilot   C: przybliżenie   F2: widok z zewnątrz",
		"Ziemia: B hamulce, P postojowy, L blokada kółka, G podwozie, [ ] klapy   5: start z pasa",
		"Walka: 6 atak Fw 190   7: przelot nad lotniskiem myśliwców (300 m)   9: flak wł./wył.",
		"Manewry (autopilot): 1/2 zakręt 60° w lewo/prawo, 3 nurkowanie (mniej g), 4 poziom, T silna turbulencja",
	])))


func _fighters_debug() -> String:
	var alive: int = 0
	var down: int = 0
	var gone: int = 0
	for g: FighterGroup in fighter_groups:
		alive += g.alive()
		down += g.shot_down
		gone += g.retreated
	var ch: CombatHits = CombatHits.of(aircraft)
	var hits: String = "" if ch == null else "   trafienia: w myśliwce %d, w nas %d" % [ch.hits_on_fighters, ch.hits_on_bombers]
	return "myśliwce: w walce %d, zestrzelone %d, wycofane %d%s" % [alive, down, gone, hits]


## Debug nawigacji: błąd pozycji zliczeniowej i prawdziwy znos.
func _nav_debug() -> String:
	var dr: DeadReckoning = aircraft.dead_reckoning
	if dr == null:
		return ""
	var truth: Vector2 = aircraft.true_map_position()
	return "   DR: błąd %.1f mi   pozycja prawdziwa (%.0f, %.0f) mi" % [dr.position.distance_to(truth), truth.x, truth.y]


func _engine_lines(fm: FlightModel) -> Array:
	var out: Array = []
	for i: int in fm.engines.size():
		var e: Powerplant = fm.engines[i]
		out.append("silnik %d: %s %4.0f obr/min  %4.1f inHg  %4.0f KM  turbo %5.0f  CHT %3.0f°C  olej %3.0f°C  łopaty %4.1f°  ciąg %5.0f N%s" % [
			i + 1, "pracuje" if e.running else "stoi   ", e.rpm, e.map_inhg, e.bhp, e.turbo_rpm, e.cht_c, e.oil_temp_c,
			e.blade_angle_deg, e.thrust_n, "  AWARIA" if not e.failures.is_empty() else ""])
	return out
