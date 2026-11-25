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
## Kadłub R75: rekwizyty karabinów nosa (R69) i policzka (R70) -> FlexibleGun
## w ich miejscu; burt i ogona -> karabiny z danych wnętrza (gun_*).
const R75_NOSE_GUN_PROPS: PackedStringArray = ["Prop", "R70_Boczny_Prop"]
const R75_NOSE_GUN_NAMES: PackedStringArray = ["NoseGun", "CheekGun"]
const R75_DATA_GUN_PROPS: PackedStringArray = ["R73_Rekwizyt_L_Prop_", "R73_Rekwizyt_P_Prop_", "R71_Ogon_L_Prop_",
		"R71_Ogon_P_Prop_"]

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
## Karabiny ruchome .50 (burty, policzki, ogon) z danych wnętrza.
var guns: Array[FlexibleGun] = []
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
				guns = FlexibleGun.build_all(interior, fuselage)
				fuselage.hide_props(R75_DATA_GUN_PROPS)
				for g: FlexibleGun in FlexibleGun.replace_props(fuselage.model, fuselage, R75_NOSE_GUN_PROPS,
						Vector4(-30, 30, -25, 25), R75_NOSE_GUN_NAMES):
					guns.append(g)
			else:
				guns = FlexibleGun.build_all(interior, _interior_visual)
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
				elif in_fuselage:
					# Tarcze nawigatora są ułożone pod model nosa z #10 (przed
					# czubkiem nosa R75): do czasu przeniesienia na tablicę R75 ukryte.
					for n: Node in cockpit.find_children("nav_*", "Node3D", true, false):
						(n as Node3D).visible = false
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
		# Efekty luf jadą z ruchomymi karabinami (wyloty w kołysce).
		for g: FlexibleGun in guns:
			fx.attach_flexible_gun(g)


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


## Karabin obsadzony (załogant na jego stanowisku) idzie za wzrokiem strzelca.
func _update_guns(dt: float) -> void:
	if guns.is_empty() or hull == null:
		return
	for g: FlexibleGun in guns:
		if g.station == &"":
			g.update(dt)
			continue
		for c: Node in hull.get_children():
			var cm: CrewMember = c as CrewMember
			if cm != null and manned_gun(cm) == g:
				g.aim_direction(-cm.eye_transform().basis.z)
				break
		g.update(dt)


func _has_gun(gun_name: StringName) -> bool:
	for g: FlexibleGun in guns:
		if g.name == gun_name:
			return true
	return false


## Karabin stanowiska, na którym siedzi załogant (albo null).
func manned_gun(cm: CrewMember) -> FlexibleGun:
	if cm.state != CrewMember.State.SEATED:
		return null
	var st: String = cm.station_name()
	for g: FlexibleGun in guns:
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
