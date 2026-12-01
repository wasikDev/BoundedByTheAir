## Samolot w scenie: wpina FlightModel w krok fizyki (120 Hz), ustawia
## transformację względem floating origin, buduje wnętrze (HullSpace)
## i grafikę z danych. Grafika tylko czyta stan symulacji.
class_name AircraftNode
extends Node3D

signal stepped
## Nawigator podał pilotowi nowy kurs (N4).
signal nav_order_changed(order: Dictionary)

@export var aircraft_data: AircraftData
@export var start_altitude_m: float = 3000.0
@export var start_speed_ms: float = 75.0
@export var start_heading_deg: float = 0.0
@export var turbulence_sigma: float = 0.0
@export var turbulence_seed: int = 1
## Samolot graczy: przesuwa floating origin i ma pełne wnętrze.
@export var is_player_aircraft: bool = true
@export var build_visuals: bool = true
## Misja z odprawy (trasa, wiatr, flak): z niej plan lotu nawigatora.
@export var mission: MissionData

## Karabiny-rekwizyty w modelu nosa użytkownika (NoseModel), zastępowane
## ruchomymi FlexibleGun.
const NOSE_GUN_PROPS: PackedStringArray = ["MG50_Port_Prop", "MG50_Starboard_Prop"]
## Kadłub R75: rekwizyty karabinów burt, ogona, nosa (R69) i policzka (R70)
## chowane, w ich miejscu karabiny z danych wnętrza (gun_*).
const R75_DATA_GUN_PROPS: PackedStringArray = ["R73_Rekwizyt_L_Prop_", "R73_Rekwizyt_P_Prop_", "R71_Ogon_L_Prop_",
		"R71_Ogon_P_Prop_", "Prop_", "R70_Boczny_Prop_"]
## Wieżyczki R75 z napędem (PoweredTurret na częściach modelu): górna
## (kopuła obraca się cała, karabiny w spoczynku do tyłu) i kulowa.
const R75_TOP_TURRET: Dictionary = {
	"center": Vector3(0.0, 1.92, -1.76), "rest": Vector3(0.0, 0.0, 1.0), "pitch": Vector2(-4.0, 85.0),
	"az": ["SperryTop_az_", "R71_Gorna_Det_"],
	"el": ["R71_Gorna_Celownik_", "R71_Gorna_L_Prop_", "R71_Gorna_P_Prop_"], "eye": Vector3(0.0, 0.1, 0.12),
	"hide": []}
## Węzły karabinów-rekwizytów w wieżyczkach (zastępowane mg50_detail).
const R75_TURRET_GUN_NODES: PackedStringArray = ["R71_Gorna_L", "R71_Gorna_P", "R71_Dolna_L", "R71_Dolna_P"]
## Kula Sperry (FuselageModel.add_ball_turret): z wnętrza widać przez okna
## kuli, więc powłoka zostaje; oko za celownikiem nad przednim oknem.
const R75_BALL_TURRET: Dictionary = {
	"center": Vector3(0.0, -1.19, 4.58), "rest": Vector3(0.0, 0.0, -1.0), "pitch": Vector2(-90.0, 3.0),
	"az": ["SperryBall_az_"],
	"el": ["SperryBall_el_", "R71_Dolna_L_Prop_", "R71_Dolna_P_Prop_"],
	"eye": Vector3(0.0, -0.08, 0.0),
	"hide": []}
## Otwór w pokładzie pilotów nad tunelem do nosa (jak InteriorData: strefa
## wspinania) i właz w dachu radia: (półszerokość, z przód, z tył).
const R75_TUNNEL_HOLE: Vector3 = Vector3(0.28, -2.58, -2.0)
const R75_RADIO_HATCH: Vector3 = Vector3(0.3, 2.47, 3.23)

var fm: FlightModel
var autopilot: TestAutopilot = TestAutopilot.new()
var autopilot_engaged: bool = true
## Testy: zamraża symulację (stan ustawiany ręcznie).
var sim_frozen: bool = false
var hull: HullSpace
var world_origin: WorldOrigin
## Ręczne wejścia pilota (ustawia stanowisko pilota), gdy autopilot wyłączony.
var pilot_input: ControlInputs = null
## Węzły śmigieł modelu zewnętrznego (obracane wg przepustnicy).
var propellers: Array[Node3D] = []
## Rozmyte tarcze śmigeł (PropDisc), kolejność jak `propellers`.
var prop_discs: Array[PropDisc] = []
## Ruchome stery, lotki i klapy modelu zewnętrznego (węzły Zawias_*).
var exterior_controls: ExteriorControls
var _interior_visual: Node3D
## Podkładki z kartami pomocy przy stanowiskach (HelpBoard).
var help_boards: Array[HelpBoard] = []
## Skrzynki regulatorów tlenu i kombinezonów przy stanowiskach.
var station_panels: StationPanels
## Przyrządy (odczyty) i kokpit (grafika + elementy sterujące).
var instruments: FlightInstruments = FlightInstruments.new()
var cockpit: Cockpit
## Pomieszczenie radiooperatora z radiostacją (model użytkownika), jeśli jest.
var radio_room: RadioRoom
var bomb_bay: BombBay
## Broń stanowisk: karabiny ruchome (burty, nos, policzek, ogon, radio)
## z danych wnętrza i wieżyczki z napędem (górna, kulowa).
var guns: Array[CrewWeapon] = []
## Grafika uszkodzeń płatowca i tarcz (docs/AIRFRAME.md §6).
var damage_view: DamageView
## Efekty: ogień, dym, wycieki, smugi, lufy (nodes/fx).
var fx: AircraftFx
## Dźwięk samolotu gracza (nodes/audio): silniki, opływ, broń, mechanizmy.
var audio: AircraftAudio
## Kadłub ze stanowiskami (model użytkownika), jeśli jest w danych wnętrza.
var fuselage: FuselageModel
## Postacie załogi AI na stanowiskach (paczka R79; tylko z kadłubem R75).
var crew_figures: CrewFigures
## Gaśnice CO2 i przenośne butle tlenu A-4 do wzięcia (CabinEquipment).
var equipment: CabinEquipment
## Plan lotu nawigatora (z misji) i mapa na jego stole (docs/NAVIGATION.md).
var flight_plan: FlightPlan
var nav_chart: NavChart
var drift_meter: DriftMeter
## Pozycja zliczeniowa nawigatora (z przyrządów i wiatru z planu).
var dead_reckoning: DeadReckoning
## Wynik misji: zrzut, czas nad celem, prawdziwy ślad (N5).
var mission_result: MissionResult
var _dr_acc: float = 0.0
var _chart_acc: float = 0.0
## Ostatnie polecenie nawigatora dla pilota (N4): heading, alt_ft, to, to_title,
## dist_mi, ete_min, time_min. Puste = brak.
var nav_order: Dictionary = {}
## Prowadzenie ciągłe: nawigator podaje kurs co NAV_AUTO_S (z pozycji DR).
var nav_auto: bool = false
const NAV_AUTO_S: float = 30.0
## Najniższa wysokość z polecenia (odcinek do bazy ma 0 ft = lądowanie).
const NAV_MIN_ALT_FT: float = 3000.0
var _nav_auto_acc: float = 0.0
var _crew_keys: Array[int] = []
## Oko kamery gracza w układzie samolotu (ustawia PlayerCrewController);
## NAN = brak widoku z wnętrza (np. widok z zewnątrz).
var view_local: Vector3 = Vector3(NAN, NAN, NAN)



func _ready() -> void:
	process_physics_priority = -100  # przed załogą: g_eff z bieżącego kroku
	var atmo: Atmosphere = Atmosphere.new(turbulence_seed)
	atmo.turbulence_sigma = turbulence_sigma
	fm = FlightModel.new(aircraft_data, atmo)
	fm.reset_level(start_altitude_m, start_speed_ms, start_heading_deg)
	autopilot.target_altitude = start_altitude_m
	autopilot.target_airspeed = start_speed_ms
	autopilot.target_heading_deg = start_heading_deg
	if mission != null:
		flight_plan = FlightPlan.new(mission)
		# Wiatr prawdziwy misji wieje w symulacji (prognoza bywa inna).
		mission.apply_true_wind(fm.atmosphere)
		# Start w locie: samolot już płynie z wiatrem (bez szarpnięcia bokiem).
		fm.state.velocity += fm.atmosphere.wind_at(fm.state.altitude())
		# Pozycja odlotu jest znana: zliczanie startuje z prawdziwej.
		dead_reckoning = DeadReckoning.new()
		dead_reckoning.start(true_map_position())
		flight_plan.set_fuel_on_board(fuel_gal())
		mission_result = MissionResult.new(flight_plan)
	world_origin = _find_origin()
	if world_origin != null and is_player_aircraft:
		world_origin.shift_to(fm.state.position)
	hull = HullSpace.new()
	hull.name = "HullSpace"
	add_child(hull)
	if aircraft_data.interior != null:
		InteriorBuilder.build_collision(aircraft_data.interior, hull)
	if build_visuals:
		var visual: Node3D = Node3D.new()
		visual.name = "Visual"
		add_child(visual)
		propellers = ExteriorBuilder.build(aircraft_data, visual)
		for p: Node3D in propellers:
			prop_discs.append(PropDisc.attach(p))
		exterior_controls = ExteriorControls.build(visual.get_node_or_null("Exterior/Model"), fm)
		if aircraft_data.interior != null:
			var interior: InteriorData = aircraft_data.interior
			InteriorBuilder.build_visual(interior, visual)
			_interior_visual = visual.get_node("Interior") as Node3D
			var in_fuselage: bool = FuselageModel.available(interior.fuselage_model_path)
			if in_fuselage:
				# Pod "Visual": bryła kadłuba widoczna też z zewnątrz.
				fuselage = FuselageModel.new()
				visual.add_child(fuselage)
				fuselage.build(interior.fuselage_model_path, aircraft_data.cockpit != null,
						ResourceLoader.exists(interior.radio_model_path))
				# Karabiny-rekwizyty R75 zastępują ruchome FlexibleGun: burty i ogon
				# z danych wnętrza (stanowiska strzelców), nos i policzek w miejscu
				# rekwizytów. Pod kadłubem: widać je też z zewnątrz.
				for g: FlexibleGun in FlexibleGun.build_all(interior, fuselage):
					guns.append(g)
				fuselage.hide_props(R75_DATA_GUN_PROPS)
				# Detale wnętrza (wyposażenie, kable, wnętrze wieżyczki górnej)
				# i szczegółowe AN/M2 w wieżyczkach: przed przepięciem części.
				fuselage.add_details()
				# Gaśnice i butle A-4 do wzięcia (przed łączeniem siatek detali).
				equipment = CabinEquipment.build(visual, fuselage.take_equipment(CabinEquipment.MODEL_NAMES))
				# Stół nawigatora: żywa mapa z planem lotu zamiast papieru modelu.
				if flight_plan != null and interior.station_index(&"navigator") >= 0:
					nav_chart = NavChart.build(_interior_visual, flight_plan)
					nav_chart.dr = dead_reckoning
					nav_chart.ship = self
					NavChart.hide_props(fuselage)
					drift_meter = DriftMeter.build(_interior_visual, self)
				fuselage.add_ball_turret()
				fuselage.detail_turret_guns(R75_TURRET_GUN_NODES)
				for spec: Dictionary in [R75_TOP_TURRET, R75_BALL_TURRET]:
					var st: StringName = &"top_turret" if spec == R75_TOP_TURRET else &"ball_turret"
					if interior.station_index(st) < 0:
						continue
					var t: PoweredTurret = PoweredTurret.from_model("TopTurret" if st == &"top_turret" else "BallTurret",
							fuselage.model, fuselage, spec["center"], spec["rest"], spec["pitch"],
							PackedStringArray(spec["az"]), PackedStringArray(spec["el"]),
							PackedStringArray(spec["el"]).slice(-2), PackedStringArray(spec["hide"]))
					t.eye_local = spec["eye"]
					t.station = st
					guns.append(t)
				# Załoga AI (postacie R79): pod kadłubem, widać ją też przez okna.
				if CrewFigures.available():
					crew_figures = CrewFigures.new()
					fuselage.add_child(crew_figures)
					crew_figures.build(interior, guns, hull)
				# Przejścia: otwór w pokładzie pilotów (drabinka do tunelu nosa),
				# zamknięty właz wejściowy w tunelu, właz w dachu radia z .30.
				if interior.in_climb_zone(Vector3(0.0, -0.6, 0.5 * (R75_TUNNEL_HOLE.y + R75_TUNNEL_HOLE.z))):
					fuselage.cut_flight_deck(R75_TUNNEL_HOLE)
				fuselage.close_belly_hatch()
				if _has_gun(&"RadioGun"):
					fuselage.open_roof_hatch(R75_RADIO_HATCH, (_find_gun(&"RadioGun") as Node3D).position)
				# Pokład pilotów pod wiatrochronem skorupy (razem z węzłem Cockpit).
				fuselage.lift_cockpit(Cockpit.SHIFT.y)
				# Gródź nosa za nawigatorem (po podniesieniu pokładu, bez wyginania).
				fuselage.add_nose_bulkhead()
			else:
				for g: FlexibleGun in FlexibleGun.build_all(interior, _interior_visual):
					guns.append(g)
			if aircraft_data.cockpit != null:
				cockpit = Cockpit.new()
				cockpit.build(aircraft_data.cockpit, interior)
				_interior_visual.add_child(cockpit)
				# Kadłub R75 ma własny nos ze stanowiskami: bez modelu nosa z #10.
				if not in_fuselage and aircraft_data.interior.station_index(&"navigator") >= 0:
					if NoseModel.exists():
						var nose: NoseModel = NoseModel.build(_interior_visual)
						var top: Node3D = cockpit.find_child("NoseTop", true, false) as Node3D
						if top != null:
							nose.hide_in_nose.append(top)
						nose.show_in_nose.append(NavigatorStation.build(_interior_visual, aircraft_data.interior, aircraft_data.cockpit, true))
						# Karabiny boczne nosa z modelu: ruchome FlexibleGun w tym samym miejscu.
						for g: FlexibleGun in FlexibleGun.replace_props(nose.model, _interior_visual, NOSE_GUN_PROPS):
							guns.append(g)
							nose.show_in_nose.append(g)
					else:
						NavigatorStation.build(_interior_visual, aircraft_data.interior, aircraft_data.cockpit)
				var model: Node = visual.get_node_or_null("Exterior/Model")
				if model != null:
					# Z kadłubem R75 model zewnętrzny to skrzydła i usterzenie:
					# bez wycinania kabiny, tylko otwory uszkodzeń (DamageView).
					CockpitCabin.apply_exterior_cutaway(model, not in_fuselage)
			var radio_path: String = interior.radio_model_path
			if radio_path != "" and ResourceLoader.exists(radio_path):
				radio_room = RadioRoom.new()
				_interior_visual.add_child(radio_room)
				radio_room.build(radio_path, in_fuselage)
				# B-17F: właz w dachu radia otwarty, z karabinem .30 (bez szyby).
				var hatch: Node = radio_room.find_child("HatchGlass", true, false)
				if hatch != null and _has_gun(&"RadioGun"):
					(hatch as Node3D).visible = false
			var bay_path: String = interior.bombbay_model_path
			if bay_path != "" and ResourceLoader.exists(bay_path):
				# Pod "Visual", nie pod wnętrzem: drzwi widać też z zewnątrz.
				bomb_bay = BombBay.new()
				bomb_bay.aircraft = self
				visual.add_child(bomb_bay)
				# Kadłub R81: bomby to atrapy 500 lb z modelu komory.
				bomb_bay.build(bay_path, in_fuselage, fuselage.take_bombs() if in_fuselage else [] as Array[MeshInstance3D])
				if in_fuselage:
					bomb_bay.set_exterior(null)
					bomb_bay.add_exterior_meshes(fuselage.bay_cut_meshes())
				else:
					bomb_bay.set_exterior(visual.get_node_or_null("Exterior/Model"))
			help_boards = HelpBoard.build_all(_interior_visual, interior)
			if fm.systems != null:
				station_panels = StationPanels.build_all(_interior_visual, interior, fm.systems.controls)
				if fuselage != null and fuselage.model != null:
					var nav_plate: MeshInstance3D = fuselage.model.find_child(StationPanels.NAV_PANEL_MESH, true, false) as MeshInstance3D
					if station_panels.add_nav_electrical(nav_plate) > 0:
						_build_nav_lights(interior)
			if bomb_bay != null and not bomb_bay.controls.is_empty():
				# Przy grodzi z dźwigniami drzwi i zrzutu (sterowanie komorą).
				help_boards.append(HelpBoard.build_bay(_interior_visual, (bomb_bay.controls[0].pos as Vector3) + Vector3(-0.2, 0.2, 0.08)))
		if bomb_bay != null and mission_result != null:
			bomb_bay.state.bomb_released.connect(_on_bomb_released)
		# Nasady usterzenia i przejścia skrzydeł z modelu zewnętrznego sięgają
		# w głąb kadłuba (od środka wisiały w suficie burt i w tunelu ogona).
		if fuselage != null and fuselage.skin != null:
			var ext: Node = visual.get_node_or_null("Exterior/Model")
			if ext != null:
				HullClip.clip(ext, self, HullClip.profile(fuselage.skin, self))
		_build_electric_lights(visual)
		# Nieruchome siatki kadłuba w większe paczki (wydajność): na końcu,
		# gdy wszystkie moduły już przepięły i schowały swoje części.
		if fuselage != null:
			fuselage.batch_static()
		if cockpit != null:
			cockpit.batch_static()
		if fm.airframe != null:
			damage_view = DamageView.new()
			damage_view.name = "DamageView"
			visual.add_child(damage_view)
			damage_view.setup(self, visual, _interior_visual)
	_apply_transform()
	reset_physics_interpolation()
	if build_visuals:
		fx = AircraftFx.new()
		fx.name = "Fx"
		add_child(fx)
		fx.setup(self, get_node_or_null(^"Visual/Exterior/Model"))
		_attach_gun_fx()
		if is_player_aircraft:
			audio = AircraftAudio.new()
			add_child(audio)
			audio.setup(self)


## Prawdziwe położenie samolotu na mapie misji [mi] (do pozycji startowej,
## porównań i rozliczenia misji; nawigator go nie widzi).
func true_map_position() -> Vector2:
	return NavMath.world_to_map(fm.state.position.x, fm.state.position.z)


## Paliwo zamawia się na ziemi (samolot stoi): zbiorniki napełnione
## równo do tej samej części pojemności. false = w ruchu / w powietrzu.
func order_fuel(gal: float) -> bool:
	if fm.state.velocity.length() > 3.0 or fm.mass_model.data.tanks.is_empty():
		return false
	var cap_l: float = 0.0
	for t: TankData in fm.mass_model.data.tanks:
		cap_l += t.capacity_l
	var frac: float = clampf(gal * Units.USGAL_TO_L / cap_l, 0.05, 1.0)
	for i: int in fm.mass_model.data.tanks.size():
		fm.mass_model.fuel_l[i] = fm.mass_model.data.tanks[i].capacity_l * frac
	fm.mass_model.recompute()
	if flight_plan != null:
		flight_plan.set_fuel_on_board(fuel_gal())
	return true


func can_order_fuel() -> bool:
	return fm.state.velocity.length() <= 3.0


func fuel_gal() -> float:
	return fm.mass_model.fuel_kg() / MassModel.FUEL_DENSITY_KG_L / Units.USGAL_TO_L


## Prędkość względem ziemi na mapie [mph] (wschód, północ).
func true_ground_mph() -> Vector2:
	var v: Vector3 = fm.state.velocity
	return Vector2(v.x, -v.z) * MissionResult.MPS_TO_MPH


func _on_bomb_released(_index: int, _armed: bool) -> void:
	if mission_result == null or mission_result.bombed:
		return
	mission_result.record_release(true_map_position(), dead_reckoning.position, true_ground_mph(),
		fm.state.altitude() / 0.3048, dead_reckoning.elapsed_s)
	if nav_chart != null:
		nav_chart.redraw()


## Zliczanie drogi nawigatora (4 Hz) i odświeżanie mapy (co 5 s).
func _step_navigation(dt: float) -> void:
	if dead_reckoning == null or sim_frozen:
		return
	_dr_acc += dt
	if _dr_acc < 0.25:
		return
	var alt: float = instruments.get_value(&"alt_ft")
	var tas: float = NavMath.tas_mph(instruments.get_value(&"ias_mph"), alt)
	dead_reckoning.step(_dr_acc, instruments.get_value(&"heading_deg"), tas, flight_plan.wind_at(alt))
	flight_plan.update_progress(dead_reckoning.position)
	_chart_acc += _dr_acc
	if mission_result != null and mission_result.track(_dr_acc, true_map_position(), dead_reckoning.elapsed_s, fuel_gal()):
		_chart_acc = 5.0
	if nav_auto:
		_nav_auto_acc += _dr_acc
		if _nav_auto_acc >= NAV_AUTO_S:
			_nav_auto_acc = 0.0
			give_nav_order()
	_dr_acc = 0.0
	if nav_chart != null and _chart_acc >= 5.0:
		_chart_acc = 0.0
		nav_chart.redraw()


## Nawigator podaje pilotowi kurs i wysokość do aktywnego punktu (z pozycji
## zliczeniowej i wiatru z dziennika). Autopilot, jeśli włączony, od razu
## je przejmuje; pilot-gracz widzi polecenie w kabinie.
func give_nav_order() -> Dictionary:
	if flight_plan == null or dead_reckoning == null:
		return {}
	var to: int = mini(flight_plan.active_leg + 1, flight_plan.waypoints.size() - 1)
	var alt_ft: float = maxf(flight_plan.waypoints[to].altitude_ft, NAV_MIN_ALT_FT)
	var g: Dictionary = flight_plan.guidance(dead_reckoning.position, alt_ft, flight_plan.mission.cruise_ias_mph)
	nav_order = {
		"heading": g["heading"],
		"alt_ft": alt_ft,
		"to": g["to"],
		"to_title": flight_plan.label(g["to"]),
		"dist_mi": g["dist_mi"],
		"ete_min": g["ete_min"],
		"time_min": dead_reckoning.elapsed_s / 60.0,
	}
	if autopilot_engaged:
		autopilot.target_heading_deg = g["heading"]
		autopilot.target_altitude = alt_ft * 0.3048
	nav_order_changed.emit(nav_order)
	return nav_order


func set_nav_auto(on: bool) -> void:
	nav_auto = on
	_nav_auto_acc = 0.0
	if on:
		give_nav_order()


## Efekty luf (błysk, dym, łuski, pociski ze smugaczami) na wylotach każdej
## broni stanowisk: GunFx porusza się z karabinem, strzela przy spuście.
func _attach_gun_fx() -> void:
	for w: CrewWeapon in guns:
		var k: int = 0
		for m: Node3D in w.muzzle_nodes():
			var g: GunFx = GunFx.new()
			g.name = "GunFx"
			if w.caliber_30:
				g.round_type = RoundBallistics.cal30()
				g.flash_scale = 0.6
			# Łuski w stronę zewnętrzną (podwójne: każdy karabin w swoją).
			if m.position.x < -0.01:
				g.eject_dir = Vector3(-1.0, -0.6, 0.2)
			m.add_child(g)
			fx.guns[StringName("gun_%s_%d" % [String(w.name).to_snake_case(), k])] = g
			w.gun_fx.append(g)
			k += 1


func _physics_process(dt: float) -> void:
	if sim_frozen:
		return
	if autopilot_engaged:
		autopilot.update(fm, dt)
	elif pilot_input != null:
		fm.controls.copy_from(pilot_input)
	_update_crew_masses()
	_couple_stations()
	if bomb_bay != null:
		bomb_bay.step(dt)
	fm.step(dt)
	_dispatch_system_fx()
	# Przesunięcie originu przed ustawieniem nowej pozycji: reset interpolacji
	# zapisuje poprzednią (przesuniętą) pozycję, a nowa jest ustawiana zaraz
	# potem, więc samolot i kamera interpolują płynnie przez przesunięcie
	# (wcześniej klatka bez interpolacji = szarpnięcie co kilka kilometrów).
	if is_player_aircraft and world_origin != null:
		world_origin.update_focus(fm.state.position)
	_apply_transform()
	stepped.emit()


func _process(dt: float) -> void:
	instruments.step(dt, fm)
	_step_navigation(dt)
	if is_player_aircraft and fx != null:
		var fw: FxWorld = FxWorld.of(self)
		if fw != null:
			fw.set_wind(fm.atmosphere.wind_at(fm.state.altitude()))
	if cockpit != null and cockpit.is_visible_in_tree():
		cockpit.update_view(instruments, pilot_input if pilot_input != null else fm.controls)
	if radio_room != null and radio_room.is_visible_in_tree():
		radio_room.update_view(dt)
	if bomb_bay != null:
		bomb_bay.update_view(dt)
	if station_panels != null and station_panels.is_visible_in_tree():
		station_panels.update_view()
	_update_guns(dt)
	_update_electric_lights()
	if exterior_controls != null:
		exterior_controls.update(fm)
	for i: int in mini(propellers.size(), fm.engines.size()):
		var e: Powerplant = fm.engines[i]
		var prop_rpm: float = e.rpm * e.prop.gear_ratio
		# Obrót zgodnie z zegarem patrząc od tyłu = wokół osi do przodu (-Z).
		propellers[i].rotate_object_local(Vector3.FORWARD, prop_rpm / 60.0 * TAU * dt * e.prop.rotation)
		if i < prop_discs.size() and prop_discs[i] != null:
			prop_discs[i].update_rpm(prop_rpm)


## Broń obsadzona (załogant na jej stanowisku) idzie za wzrokiem strzelca;
## wzrok nie wychodzi poza zakres mocowania (patrzy tam, gdzie da się celować).
func _update_guns(dt: float) -> void:
	if guns.is_empty() or hull == null:
		return
	for g: CrewWeapon in guns:
		if g.station == &"":
			continue
		for c: Node in hull.get_children():
			var cm: CrewMember = c as CrewMember
			if cm != null and manned_gun(cm) == g:
				g.aim_direction(-cm.eye_transform().basis.z)
				var d: Vector3 = g.target_direction().normalized()
				cm.look_yaw = atan2(-d.x, -d.z)
				cm.look_pitch = asin(clampf(d.y, -1.0, 1.0))
				break
		g.update(dt)


func _has_gun(gun_name: StringName) -> bool:
	return _find_gun(gun_name) != null


func _find_gun(gun_name: StringName) -> CrewWeapon:
	for g: CrewWeapon in guns:
		if g.name == gun_name:
			return g
	return null


## Broń stanowiska, na którym siedzi załogant (albo null).
func manned_gun(cm: CrewMember) -> CrewWeapon:
	if cm.state != CrewMember.State.SEATED:
		return null
	var st: String = cm.station_name()
	for g: CrewWeapon in guns:
		if g.station != &"" and String(g.station) == st:
			return g
	return null


## Prędkość punktu samolotu w świecie (pozycja globalna): v + ω × r.
## Z tą prędkością startują pociski, łuski, dym i wycieki.
func point_velocity(global_pos: Vector3) -> Vector3:
	var r_body: Vector3 = global_transform.affine_inverse() * global_pos - fm.cg
	return fm.state.velocity + global_basis.orthonormalized() * fm.state.angular_velocity.cross(r_body)


## Wnętrze widać tylko od środka (w widoku zewnętrznym wystawałoby z modelu).
func set_interior_visible(on: bool) -> void:
	if _interior_visual != null:
		_interior_visual.visible = on
	if fuselage != null:
		fuselage.set_detail_visible(on)
	if equipment != null:
		equipment.visible = on
	if bomb_bay != null and bomb_bay.model != null:
		bomb_bay.model.visible = on or not bomb_bay.state.doors_closed()


func interior_visible() -> bool:
	return _interior_visual == null or _interior_visual.visible


## Zrzucona bomba: mniej ładunku BOMBS w modelu masy (środek ciężkości).
func bomb_dropped(mass_kg: float) -> void:
	var mm: MassModel = fm.mass_model
	for i: int in mm.data.payload.size():
		var p: PointMassData = mm.data.payload[i]
		if p.kind == PointMassData.Kind.BOMBS and p.mass_kg > 0.0:
			mm.payload_fill[i] = maxf(0.0, mm.payload_fill[i] - mass_kg / p.mass_kg)
			return


## Postacie w kadłubie to ruchome masy; zastępują załogantów AI
## (pierwsze wpisy CREW w ładunku), żeby nie liczyć nikogo podwójnie.
func _update_crew_masses() -> void:
	var mm: MassModel = fm.mass_model
	var keys: Array[int] = []
	if hull != null:
		for c: Node in hull.get_children():
			if c is CrewMember:
				mm.set_point(c.get_instance_id(), (c as CrewMember).position, CrewMember.MASS_KG)
				keys.append(c.get_instance_id())
	for k: int in _crew_keys:
		if not keys.has(k):
			mm.remove_point(k)
	_crew_keys = keys
	var live: int = keys.size()
	var replaced: int = 0
	for i: int in mm.data.payload.size():
		if mm.data.payload[i].kind == PointMassData.Kind.CREW:
			mm.payload_fill[i] = 0.0 if replaced < live else mm.data.payload[i].default_fill
			replaced += 1


func engage_autopilot(on: bool) -> void:
	if on and not autopilot_engaged:
		# Przejmij bieżący lot jako cel.
		autopilot.target_altitude = fm.state.altitude()
		autopilot.target_airspeed = fm.airspeed_true
		var f: Vector3 = -fm.state.basis().z
		autopilot.target_heading_deg = rad_to_deg(atan2(f.x, -f.z))
		autopilot.bank_override_deg = NAN
		autopilot.pitch_override_deg = NAN
	autopilot_engaged = on


func _apply_transform() -> void:
	var pos: Vector3 = world_origin.to_scene(fm.state.position) if world_origin != null else fm.state.position.relative_to(DVec3.new())
	transform = Transform3D(fm.state.basis(), pos)


func _find_origin() -> WorldOrigin:
	var n: Node = get_parent()
	while n != null:
		if n is WorldOrigin:
			return n as WorldOrigin
		n = n.get_parent()
	return null


# --- stanowiska i instalacja elektryczna ------------------------------------

## Odbiorniki instalacji 24 V obsługiwane ze stanowisk poza kokpitem:
## silnik drzwi komory bombowej, napęd wieżyczek (włączany przez strzelca na
## stanowisku), radiostacja WE (dynamotor odbiornika i nadajnika). Bez prądu
## drzwi i wieżyczki stoją, a radiostacja milknie.
const TURRET_LOADS: Dictionary = {
	&"top_turret": [&"turret/top_power", &"elec/top_turret"],
	&"ball_turret": [&"turret/ball_power", &"elec/ball_turret"],
}


func _couple_stations() -> void:
	var sys: AircraftSystems = fm.systems
	if sys == null:
		return
	var sc: SystemControls = sys.controls
	if bomb_bay != null:
		sc.set_value(&"bombbay/door_motor", 1.0 if bomb_bay.state.door_motor != 0 else 0.0)
		bomb_bay.state.door_drive = _motor_drive(&"elec/bomb_door_motor")
	for g: CrewWeapon in guns:
		var t: PoweredTurret = g as PoweredTurret
		if t == null or not TURRET_LOADS.has(t.station):
			continue
		var ids: Array = TURRET_LOADS[t.station]
		sc.set_value(ids[0], 1.0 if _station_manned(t.station) else 0.0)
		t.drive = _motor_drive(ids[1])
	if radio_room != null:
		var r: RadioSet = radio_room.radio
		var dyn: bool = r.is_on(&"sw_dynamotor")
		sc.set_value(&"radio/liaison_rx", 1.0 if dyn and r.is_on(&"sw_receiver") else 0.0)
		sc.set_value(&"radio/liaison_tx", 1.0 if dyn and r.is_on(&"sw_liaison") else 0.0)
		# Pulpit przełączników radiooperatora: interkom, radiokompas, IFF
		# i nadajniki radiostacji dowódczej (te tylko przy włączonym RADIO
		# w kokpicie, które zasila całą radiostację dowódczą).
		sc.set_value(&"radio/interphone", 1.0 if r.is_on(&"sw_interphone") else 0.0)
		# Radiokompas: włącznik COMPASS radiooperatora i pokrętło CONTROL
		# pilotów (OFF wyłącza odbiornik, PilotRadio).
		sc.set_value(&"radio/compass", 1.0 if r.is_on(&"sw_compass") and PilotRadio.adf_mode(sc) != PilotRadio.AdfMode.OFF else 0.0)
		sc.set_value(&"radio/iff", 1.0 if r.is_on(&"sw_iff") else 0.0)
		sc.set_value(&"radio/command_tx", 1.0 if r.is_on(&"sw_command") and sc.is_on(&"radio/command", true) else 0.0)
		var bus: DcBus = sys.element(&"elec/radio") as DcBus
		r.bus_powered = bus == null or bus.voltage >= RADIO_MIN_V


## Głośność interkomu w słuchawkach 0..1: 0, gdy wzmacniacz interkomu nie
## ma prądu albo radiooperator wyłączył go na pulpicie (INTERKOM);
## pokrętło głośności interkomu w radiu. 1 bez radia i instalacji.
func intercom_level() -> float:
	var lvl: float = 1.0
	if radio_room != null:
		var r: RadioSet = radio_room.radio
		if not r.is_on(&"sw_interphone"):
			return 0.0
		lvl = r.value(&"interphone_volume") / 0.7
	if fm != null and fm.systems != null:
		var ld: DcLoad = fm.systems.element(&"elec/interphone") as DcLoad
		if ld != null and ld.current < 0.2:
			return 0.0
	return lvl


## Dynamotory radiostacji odpadają poniżej ok. 20 V (HIST-TODO: AN 01-20EF-1).
const RADIO_MIN_V: float = 20.0


## Obroty silnika odbiornika 0..1 (1, gdy go nie ma w danych instalacji).
func _motor_drive(path: StringName) -> float:
	var m: DcLoad = fm.systems.element(path) as DcLoad if fm.systems != null else null
	if m == null:
		return 1.0
	return clampf(m.speed, 0.0, 1.0)


func _station_manned(st: StringName) -> bool:
	if hull == null:
		return false
	for c: Node in hull.get_children():
		var cm: CrewMember = c as CrewMember
		if cm != null and cm.state == CrewMember.State.SEATED and cm.station_name() == String(st):
			return true
	return false


var _panel_light: OmniLight3D
var _landing_lights: Array[SpotLight3D] = []


## Oświetlenie tablicy (lampy UV nad tablicą) i reflektory lądowania
## w krawędzi natarcia między gondolami (HIST-TODO: położenie wg
## AN 01-20EF-1). Świecą, gdy ich obwód ma prąd (elec/panel_lights,
## elec/landing_lights z przełączników kokpitu).
func _build_electric_lights(visual: Node3D) -> void:
	if aircraft_data.cockpit != null and _interior_visual != null:
		_panel_light = OmniLight3D.new()
		_panel_light.name = "PanelLight"
		# Lampy UV: widać głównie zielonkawą poświatę farby fluorescencyjnej
		# odbitą od tablicy (Cockpit.set_panel_glow), stąd zielony odcień.
		_panel_light.light_color = Color(0.55, 0.85, 0.62)
		_panel_light.omni_range = 1.6
		_panel_light.light_energy = 0.0
		_panel_light.shadow_enabled = false
		var pc: Vector3 = cockpit.data.panel_center if cockpit != null else aircraft_data.cockpit.panel_center
		_panel_light.position = pc + Vector3(0.0, 0.35, 0.45)
		_interior_visual.add_child(_panel_light)
	if aircraft_data.engines.size() >= 4:
		for pair: Vector2i in [Vector2i(0, 1), Vector2i(2, 3)]:
			var a: Vector3 = aircraft_data.engines[pair.x].position
			var b: Vector3 = aircraft_data.engines[pair.y].position
			var l: SpotLight3D = SpotLight3D.new()
			l.name = "LandingLightL" if pair.x == 0 else "LandingLightR"
			l.position = 0.5 * (a + b) + Vector3(0.0, -0.3, -1.2)
			l.rotation = Vector3(deg_to_rad(-8.0), 0.0, 0.0)
			l.spot_range = 300.0
			l.spot_angle = 12.0
			l.light_energy = 0.0
			l.visible = false
			visual.add_child(l)
			_landing_lights.append(l)


## Oświetlenie nosa z tablicy ELECTRICAL EQUIPMENT nawigatora
## (StationPanels.NAV_SWITCHES): podświetlenie tablicy, lampa kabiny, lampka stołu.
var _nav_lights: Dictionary = {}


func _build_nav_lights(interior: InteriorData) -> void:
	var box: Node3D = station_panels.get_node_or_null("Panel_nav_electrical") as Node3D
	var si: int = interior.station_index(&"navigator")
	if box == null or si < 0:
		return
	var seat: Vector3 = interior.station_positions[si]
	var fwd: Vector3 = Basis(Vector3.UP, deg_to_rad(interior.station_yaw_deg[si])) * Vector3.FORWARD
	var panel: OmniLight3D = OmniLight3D.new()
	panel.name = "NavPanelLight"
	panel.position = box.position + box.basis.z * 0.2 + box.basis.y * 0.1
	panel.omni_range = 0.6
	panel.light_color = Color(1.0, 0.93, 0.8)
	var cabin: OmniLight3D = OmniLight3D.new()
	cabin.name = "NavCabinLight"
	cabin.position = seat + Vector3(0.0, 0.9, 0.0)
	cabin.omni_range = 2.2
	cabin.light_color = Color(1.0, 0.9, 0.75)
	var table: SpotLight3D = SpotLight3D.new()
	table.name = "NavTableLight"
	table.position = seat + Vector3(0.0, 0.7, 0.0) + fwd * 0.3
	table.basis = Basis.looking_at((fwd * 0.3 + Vector3.DOWN).normalized(), fwd)
	table.spot_range = 1.2
	table.spot_angle = 45.0
	table.light_color = Color(1.0, 0.88, 0.65)
	for l: Light3D in [panel, cabin, table]:
		l.light_energy = 0.0
		l.shadow_enabled = false
		_interior_visual.add_child(l)
	_nav_lights = {&"nav/panel": [panel, 0.9], &"nav/cabin": [cabin, 0.5], &"nav/light": [table, 2.5]}


func _update_nav_lights() -> void:
	if _nav_lights.is_empty():
		return
	var sc: SystemControls = fm.systems.controls
	var bus: DcBus = fm.systems.element(&"elec/main") as DcBus
	var k: float = clampf(bus.voltage / 28.0, 0.0, 1.0) ** 2 if bus != null else 1.0
	if not sc.is_on(&"nav/power"):
		k = 0.0
	for key: StringName in _nav_lights:
		var e: Array = _nav_lights[key]
		var e_k: float = k if sc.is_on(key) else 0.0
		if key == &"nav/panel" and sc.is_on(&"nav/dim", false):
			e_k *= 0.3
		(e[0] as Light3D).light_energy = float(e[1]) * e_k
		(e[0] as Light3D).visible = e_k > 0.01


func _update_electric_lights() -> void:
	if fm.systems == null:
		return
	_update_nav_lights()
	if _panel_light != null:
		var uv: float = _load_power(&"elec/instrument_lights")
		_panel_light.light_energy = 0.5 * uv
		if cockpit != null:
			cockpit.set_panel_glow(uv)
	var ll: float = _load_power(&"elec/landing_lights")
	for l: SpotLight3D in _landing_lights:
		l.visible = ll > 0.05
		l.light_energy = 6.0 * ll


## Zasilenie odbiornika rezystancyjnego 0..1 (napięcie / 28 V, do kwadratu
## jak moc); 0, gdy obwód wyłączony albo bezpiecznik przepalony.
func _load_power(path: StringName) -> float:
	var ld: DcLoad = fm.systems.element(path) as DcLoad
	if ld == null or not ld.connected:
		return 0.0
	return clampf(ld.voltage / 28.0, 0.0, 1.0) ** 2


## Zdarzenia instalacji (docs/SYSTEMS.md §11.3) -> efekty: wycieki, ogień
## w strefach, łuki ze zwarć, gaśnice, wybuch zbiornika.
func _dispatch_system_fx() -> void:
	if fm.systems == null or fm.systems.events.is_empty():
		return
	var evs: Array[Dictionary] = fm.systems.take_events()
	if fx == null:
		return
	for ev: Dictionary in evs:
		var pos: Vector3 = ev.get("position", Vector3.ZERO)
		match ev.get("type", &""):
			&"leak_started", &"leak_changed":
				fx.on_leak(ev["element"], ev["fluid"], ev["rate_l_s"], pos)
			&"leak_stopped":
				fx.on_leak_stopped(ev["element"])
			&"fire_zone_changed":
				fx.on_fire_zone(ev["zone"], ev["intensity"], pos)
			&"arc_started":
				fx.on_arc(ev["element"], 1.0, pos)
			&"arc_stopped":
				fx.on_arc_stopped(ev["element"])
			&"extinguisher":
				fx.extinguisher_burst(fx.ensure_anchor(StringName("sys_%s" % ev["zone"]), pos))
			&"tank_explosion":
				fx.on_hit(pos, Vector3.UP, 1.0)


## Węzeł grafiki wnętrza (układ kadłuba = InteriorData); null bez grafiki.
func interior_visual_node() -> Node3D:
	return _interior_visual
