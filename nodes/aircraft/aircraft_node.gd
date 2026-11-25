## Samolot w scenie: wpina FlightModel w krok fizyki (120 Hz), ustawia
## transformację względem floating origin, buduje wnętrze (HullSpace)
## i grafikę z danych. Grafika tylko czyta stan symulacji.
class_name AircraftNode
extends Node3D

signal stepped

@export var aircraft_data: AircraftData
@export var start_altitude_m: float = 3000.0
@export var start_speed_ms: float = 75.0
@export var start_heading_deg: float = 0.0
@export var turbulence_sigma: float = 0.0
@export var turbulence_seed: int = 1
## Samolot graczy: przesuwa floating origin i ma pełne wnętrze.
@export var is_player_aircraft: bool = true
@export var build_visuals: bool = true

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
	"center": Vector3(0.0, 1.56, -1.76), "rest": Vector3(0.0, 0.0, 1.0), "pitch": Vector2(-4.0, 85.0),
	"az": ["R71_Gorna_obwod", "R71_Gorna_szyby", "R72_Gorna_plaskie_ramy", "R72_Gorna_nity", "R71_Gorna_boki",
			"R71_Gorna_szczyt", "R71_Gorna_Det_"],
	"el": ["R71_Gorna_Celownik_", "R71_Gorna_L_Prop_", "R71_Gorna_P_Prop_"], "eye": Vector3(0.0, 0.16, 0.4),
	"hide": []}
## Węzły karabinów-rekwizytów w wieżyczkach (zastępowane mg50_detail).
const R75_TURRET_GUN_NODES: PackedStringArray = ["R71_Gorna_L", "R71_Gorna_P", "R71_Dolna_L", "R71_Dolna_P"]
const R75_BALL_TURRET: Dictionary = {
	"center": Vector3(0.0, -1.19, 4.58), "rest": Vector3(0.0, 0.0, -1.0), "pitch": Vector2(-90.0, 3.0),
	"az": ["R71_Dolna_tarcze", "R71_Dolna_piasty"],
	"el": ["R71_Dolna_powloka", "R71_Dolna_obwody", "R71_Dolna_podzialy", "R72_Dolna_", "R71_Dolna_L_Prop_",
			"R71_Dolna_P_Prop_"],
	"eye": Vector3(0.0, -0.02, 0.12),
	"hide": ["R71_Dolna_powloka", "R71_Dolna_obwody", "R71_Dolna_podzialy", "R72_Dolna_", "R71_Dolna_tarcze",
			"R71_Dolna_piasty"]}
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
var _interior_visual: Node3D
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
## Kadłub ze stanowiskami (model użytkownika), jeśli jest w danych wnętrza.
var fuselage: FuselageModel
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
				# Przejścia: otwór w pokładzie pilotów (drabinka do tunelu nosa),
				# zamknięty właz wejściowy w tunelu, właz w dachu radia z .30.
				if interior.in_climb_zone(Vector3(0.0, -0.6, 0.5 * (R75_TUNNEL_HOLE.y + R75_TUNNEL_HOLE.z))):
					fuselage.cut_flight_deck(R75_TUNNEL_HOLE)
				fuselage.close_belly_hatch()
				if _has_gun(&"RadioGun"):
					fuselage.open_roof_hatch(R75_RADIO_HATCH, (_find_gun(&"RadioGun") as Node3D).position)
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
				bomb_bay.build(bay_path, in_fuselage)
				if in_fuselage:
					bomb_bay.set_exterior(null)
					bomb_bay.add_exterior_meshes(fuselage.bay_cut_meshes())
				else:
					bomb_bay.set_exterior(visual.get_node_or_null("Exterior/Model"))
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
	if bomb_bay != null:
		bomb_bay.step(dt)
	fm.step(dt)
	_apply_transform()
	if is_player_aircraft and world_origin != null:
		world_origin.update_focus(fm.state.position)
	stepped.emit()


func _process(dt: float) -> void:
	instruments.step(dt, fm)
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
	_update_guns(dt)
	for i: int in mini(propellers.size(), fm.engines.size()):
		var e: Powerplant = fm.engines[i]
		var prop_rpm: float = e.rpm * e.prop.gear_ratio
		# Obrót zgodnie z zegarem patrząc od tyłu = wokół osi do przodu (-Z).
		propellers[i].rotate_object_local(Vector3.FORWARD, prop_rpm / 60.0 * TAU * dt * e.prop.rotation)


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
