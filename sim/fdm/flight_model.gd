## Model lotu (FDM): sumuje siły paneli i napędów, integruje stan 6DOF.
##
## Integrator: semi-implicit Euler (najpierw prędkości, potem położenie),
## orientacja przez mnożenie kwaternionu przez obrót o omega*dt. Przy kroku
## 1/120 s to stabilne i tanie; RK4 można dodać jako przełącznik, jeśli
## testy energii/precyzji to wykażą.
##
## Napęd: Powerplant (silnik + turbo + śmigło) na każdą zabudowę; ciąg
## w punkcie przesuniętym przez P-factor, reakcja momentu śmigła, efekt
## żyroskopowy (moment pędu śmigieł w równaniu Eulera) i strumień
## zaśmigłowy dodawany do prędkości paneli leżących za tarczą.
##
## Masa, CG i bezwładność z MassModel w każdym kroku (paliwo, ładunek, załoga).
##
## Uproszczenia (jawne): płaska Ziemia,
## przy zmianie CG pozycja stanu pozostaje punktem odniesienia (przesunięcia
## CG to centymetry), brak kontaktu z ziemią (M2c), skręcenie strumienia
## zaśmigłowego (wpływ na statecznik) pominięte (TODO).
class_name FlightModel
extends RefCounted

const G: float = 9.80665
const GRAVITY_WORLD: Vector3 = Vector3(0.0, -G, 0.0)

var data: AircraftData
var state: RigidState = RigidState.new()
var controls: ControlInputs = ControlInputs.new()
var atmosphere: Atmosphere
var panels: Array[AeroPanel] = []
## Ostatnie rzeczywiste wychylenie steru/klapy każdego panelu [deg] (+ = krawędź
## spływu w stronę -normalnej), z uszkodzeniami; czyta grafika (ExteriorControls).
var panel_deflection: PackedFloat32Array = PackedFloat32Array()
var engines: Array[Powerplant] = []
var gear: LandingGear
## Rzeczywiste położenie klap 0..1 (silnik elektryczny, dźwignia = controls.flaps).
var flap_position: float = 0.0
## Efekt przyziemny skrzydła (1 = brak).
var ground_effect: float = 1.0
## Udział strumienia każdego śmigła w prędkości panelu: _wash[panel][silnik].
var _wash: Array[PackedFloat32Array] = []
var mass_model: MassModel
## Instalacje pokładowe (null, gdy dane ich nie mają).
var systems: AircraftSystems
## Płatowiec z uszkodzeniami (poszycie, dźwigary, linki, klapy L/P) i
## awionika (docs/AIRFRAME.md); null, gdy dane ich nie mają.
var airframe: AirframeDamage
var avionics: Avionics
var _starter_loads: Array[DcLoad] = []
var _feather_loads: Array[DcLoad] = []
var _gear_motor: DcLoad
## Instalacja paliwowa: węzły zbiorników (indeksy jak MassModel.fuel_l) i gaźników.
var _tank_nodes: Array[FluidNode] = []
var _carb_nodes: Array[FluidNode] = []
var _fuel_net: FluidNetwork
## Instalacje olejowe silników (S4): sieć, zbiornik, magistrala, regulator turbo.
var _oil_nets: Array[FluidNetwork] = []
var _oil_tanks: Array[FluidNode] = []
var _oil_galleries: Array[FluidNode] = []
var _oil_regs: Array[FluidNode] = []
## Paliwo w oleju po rozcieńczaniu [L] i czy w tym kroku rozcieńczamy.
var dilution_l: PackedFloat64Array = PackedFloat64Array()
var _diluting: PackedByteArray = PackedByteArray()
var _flap_motor: DcLoad
## Hydraulika, podciśnienie i odladzanie (S5); null bez instalacji.
var utility: UtilityCoupling
## Tlen i oddech załogi (S6); null bez instalacji.
var oxygen: OxygenCoupling
## Mechanik AI (S8): domyślnie wyłączony, włącza gra, gdy stanowisko nie jest grane.
var engineer: FlightEngineer
## Przycisk sekwencji rozrusznika: sprzęgnięcie zatrzaśnięte do puszczenia.
var _auto_mesh: Array[bool] = []
var mass: float
var inertia: Vector3
var cg: Vector3
## Wartości z ostatniego kroku.
var last_force_body: Vector3 = Vector3.ZERO
var last_moment_body: Vector3 = Vector3.ZERO
var airspeed_true: float = 0.0
var alpha_deg: float = 0.0
var beta_deg: float = 0.0

var _moment_out: Array[Vector3] = [Vector3.ZERO]


func _init(p_data: AircraftData, p_atmosphere: Atmosphere = null) -> void:
	data = p_data
	atmosphere = p_atmosphere if p_atmosphere != null else Atmosphere.new()
	mass_model = MassModel.new(p_data)
	gear = LandingGear.new(p_data.gear)
	gear.cycle_time_s = p_data.gear_cycle_time_s
	_sync_mass()
	for s: SurfaceData in p_data.surfaces:
		panels.append(AeroPanel.new(s))
	panel_deflection.resize(panels.size())
	for e: EngineInstallData in p_data.engines:
		engines.append(Powerplant.new(e))
	controls.ensure_engines(engines.size())
	controls.set_all_throttles(0.0)
	if p_data.systems != null:
		_init_systems(p_data.systems)
	for p: AeroPanel in panels:
		_wash.append(_slipstream_fractions(p))
	if p_data.avionics != null:
		avionics = Avionics.new(p_data.avionics, p_data.cockpit)
	if p_data.airframe != null:
		airframe = AirframeDamage.new(p_data.airframe, self)
		airframe.attach_avionics(avionics)


## Ustawia lot poziomy na kursie -Z z prędkością `speed` na wysokości `altitude`.
func reset_level(altitude: float, speed: float, heading_deg: float = 0.0) -> void:
	state = RigidState.new()
	state.position = DVec3.new(0.0, altitude, 0.0)
	state.orientation = Quaternion(Vector3.UP, deg_to_rad(-heading_deg))
	state.velocity = state.basis() * Vector3.FORWARD * speed
	for p: AeroPanel in panels:
		p.separation = 0.0
		p.stalled = false
	# Silniki pracują na obrotach przelotowych, łopaty ustawione pod prędkość.
	for i: int in engines.size():
		var e: Powerplant = engines[i]
		var c: EngineControls = controls.engines[i]
		c.prop_lever = inverse_lerp(e.prop.governor_rpm_min, e.prop.governor_rpm_max, 2300.0)
		e.set_running(2300.0)
		e.blade_angle_deg = clampf(rad_to_deg(atan(speed / (0.75 * PI * 2300.0 / 60.0 * e.prop.gear_ratio * e.prop.diameter_m))) + 8.0,
				e.prop.blade_angle_min_deg, e.prop.blade_angle_max_deg)


## Ustawia samolot na ziemi w pozycji trzypunktowej, nieruchomo.
## engines_running: silniki na biegu jałowym (inaczej zatrzymane i zimne).
func reset_on_ground(heading_deg: float = 0.0, engines_running: bool = true) -> void:
	state = RigidState.new()
	gear.extension = 1.0
	controls.gear_down = true
	var main: Vector3 = Vector3.ZERO
	var tail: Vector3 = Vector3.ZERO
	var n_main: int = 0
	for g: GearData in data.gear:
		if g.kind == GearData.Kind.MAIN:
			main += g.position
			n_main += 1
		elif g.kind == GearData.Kind.TAIL:
			tail = g.position
	main /= maxf(n_main, 1)
	# Kąt postoju: linia main-tail równoległa do ziemi.
	var pitch: float = atan2(tail.y - main.y, tail.z - main.z) if n_main > 0 else 0.0
	state.orientation = Quaternion(Vector3.UP, deg_to_rad(-heading_deg)) * Quaternion(Vector3.RIGHT, pitch)
	var main_rel_y: float = (state.basis() * (main - cg)).y
	state.position = DVec3.new(0.0, gear.ground_elevation_m - main_rel_y - 0.1, 0.0)
	for p: AeroPanel in panels:
		p.separation = 0.0
		p.stalled = false
	var t_amb: float = ISA.temperature(gear.ground_elevation_m) - Units.ZERO_C_IN_K
	for i: int in engines.size():
		var c: EngineControls = controls.engines[i]
		c.throttle = 0.0
		c.prop_lever = 1.0
		if engines_running:
			engines[i].set_running(engines[i].engine.idle_rpm, 120.0)
		else:
			engines[i].set_stopped(t_amb)
			c.ignition = false
	controls.parking_brake = true


## Prędkość punktu samolotu (r w układzie samolotu, względem odniesienia)
## względem powietrza, w układzie samolotu.
func point_air_velocity_body(r_body: Vector3, wind_world: Vector3) -> Vector3:
	var b: Basis = state.basis()
	var v_air: Vector3 = b.transposed() * (state.velocity - wind_world)
	return v_air + state.angular_velocity.cross(r_body - cg)


func step(dt: float) -> void:
	controls.clamp_all()
	# Podwozie i klapy z silnikami elektrycznymi: tempo = obroty silnika.
	var gear_rate: float = _gear_motor.speed if _gear_motor != null else 1.0
	var flap_rate: float = _flap_motor.speed if _flap_motor != null else 1.0
	gear.step_motor(dt * gear_rate, controls.gear_down)
	flap_position = move_toward(flap_position, controls.flaps, dt * flap_rate / maxf(data.flap_cycle_time_s, 0.1))
	if airframe != null:
		airframe.pre_step(dt, dt * flap_rate / maxf(data.flap_cycle_time_s, 0.1))
	if _fuel_net == null:
		mass_model.step_transfers(dt)
	mass_model.recompute()
	_sync_mass()
	var b: Basis = state.basis()
	var bt: Basis = b.transposed()
	var alt: float = state.altitude()
	var rho: float = atmosphere.density(alt)
	var wind: Vector3 = atmosphere.wind_at(alt)
	var v_air_body: Vector3 = bt * (state.velocity - wind)
	airspeed_true = v_air_body.length()
	atmosphere.step(dt, alt, airspeed_true)
	alpha_deg = rad_to_deg(atan2(-v_air_body.y, -v_air_body.z))
	beta_deg = rad_to_deg(asin(clampf(v_air_body.x / maxf(airspeed_true, 0.1), -1.0, 1.0)))
	var right_world: Vector3 = b.x
	var force: Vector3 = Vector3.ZERO
	var moment: Vector3 = Vector3.ZERO
	var w: Vector3 = state.angular_velocity
	var p_amb: float = ISA.pressure(alt)
	var t_amb_c: float = ISA.temperature(alt) - Units.ZERO_C_IN_K
	var h_props: Vector3 = Vector3.ZERO
	if systems != null:
		_step_systems(dt, p_amb, t_amb_c)
	for i: int in engines.size():
		var e: Powerplant = engines[i]
		var r_e: Vector3 = e.install.position - cg
		e.step(dt, controls.engines[i], rho, p_amb, t_amb_c, v_air_body + w.cross(r_e))
		if _fuel_net == null and not mass_model.data.tanks.is_empty():
			e.fuel_available = mass_model.draw_fuel(i, e.fuel_flow_kg_h / 3600.0 * dt)
		var axis: Vector3 = e.install.direction.normalized()
		var tf: Vector3 = axis * e.thrust_n
		force += tf
		moment += (e.thrust_point - cg).cross(tf)
		# Reakcja momentu śmigła na płatowiec, przeciwnie do obrotu śmigła
		# (rotation +1: wektor obrotu wzdłuż osi do przodu, reakcja do tyłu).
		moment -= axis * (e.prop_torque_nm * e.prop.rotation)
		h_props += axis * e.angular_momentum
	# Efekt przyziemny: wysokość skrzydła (CG) nad ziemią względem rozpiętości.
	var h_rel: float = 16.0 * maxf(alt - gear.ground_elevation_m, 0.1) / maxf(data.wingspan_m, 1.0)
	ground_effect = h_rel * h_rel / (1.0 + h_rel * h_rel)
	gear.compute(state, cg, controls)
	force += gear.force_body + gear.drag_body(v_air_body, rho)
	if utility != null:
		force += utility.drag_body(v_air_body, rho)
	moment += gear.moment_body
	for pi: int in panels.size():
		var p: AeroPanel = panels[pi]
		var s: SurfaceData = p.data
		var r: Vector3 = s.position - cg
		var gust_body: Vector3 = bt * atmosphere.gust(s.gust_side, right_world)
		var v_panel: Vector3 = v_air_body - gust_body + w.cross(r)
		var wash: PackedFloat32Array = _wash[pi]
		for i: int in wash.size():
			if wash[i] > 0.0:
				v_panel.z -= wash[i] * engines[i].slipstream_ms
		p.ground_effect = ground_effect if absf(p.normal.y) > 0.7 else 1.0
		var defl: float = _deflection_for(s)
		if airframe != null:
			defl = airframe.actual_deflection(pi, defl)
		panel_deflection[pi] = defl
		var f: Vector3 = p.compute(v_panel, rho, defl, alpha_deg * ground_effect, dt, _moment_out)
		force += f
		moment += r.cross(f) + _moment_out[0]
	if airframe != null:
		airframe.post_step(dt)
	# Efekt żyroskopowy: dL/dt = M dla L = I w + H  =>  dodatkowo -w x H.
	moment -= w.cross(h_props)
	last_force_body = force
	last_moment_body = moment
	_integrate(dt, force, moment)


func _init_systems(sd: SystemsData) -> void:
	systems = AircraftSystems.new(sd)
	controls.systems = systems.controls
	for i: int in engines.size():
		_starter_loads.append(systems.role("starter/%d" % i) as DcLoad)
		_feather_loads.append(systems.role("feather_pump/%d" % i) as DcLoad)
		_auto_mesh.append(false)
	_gear_motor = systems.role("gear_motor") as DcLoad
	_flap_motor = systems.role("flap_motor") as DcLoad
	for i: int in mass_model.fuel_l.size():
		var tn: FluidNode = systems.role("tank/%d" % i) as FluidNode
		_tank_nodes.append(tn)
		if tn != null:
			tn.fluid_l = mass_model.fuel_l[i]
			_fuel_net = systems.fluid(StringName(str(sd.roles["tank/%d" % i]).split("/")[0]))
	for i: int in engines.size():
		_carb_nodes.append(systems.role("carburetor/%d" % i) as FluidNode)
	dilution_l.resize(engines.size())
	_diluting.resize(engines.size())
	for i: int in engines.size():
		var tank: FluidNode = systems.role("oil_tank/%d" % i) as FluidNode
		var net: FluidNetwork = null
		if tank != null:
			net = systems.fluid(StringName(str(sd.roles["oil_tank/%d" % i]).split("/")[0]))
			# Olej silnika: to, czego nie ma w przewodach i karterze, jest w zbiorniku.
			tank.fluid_l = maxf(engines[i].oil_l - (net.total_fluid() - tank.fluid_l), 0.0)
		_oil_nets.append(net)
		_oil_tanks.append(tank)
		_oil_galleries.append(systems.role("oil_gallery/%d" % i) as FluidNode)
		_oil_regs.append(systems.role("oil_regulator/%d" % i) as FluidNode)
	utility = UtilityCoupling.new(self, systems)
	oxygen = OxygenCoupling.new(systems)
	engineer = FlightEngineer.new(self)


const NACELLE_ZONES: Array[StringName] = [&"nacelle_1", &"nacelle_2", &"nacelle_3", &"nacelle_4"]
const RPM_DRIVES: Array[StringName] = [&"rpm/0", &"rpm/1", &"rpm/2", &"rpm/3"]
const DILUTE_KEYS: Array[StringName] = [&"oil/dilute_1", &"oil/dilute_2", &"oil/dilute_3", &"oil/dilute_4"]
const INTERCOOLER_KEYS: Array[StringName] = [&"turbo/intercooler_1", &"turbo/intercooler_2",
	&"turbo/intercooler_3", &"turbo/intercooler_4"]
const APU_START_S: float = 8.0
var _apu_s: float = 0.0
## Zawór rozcieńczania oleju: wydatek paliwa do oleju [L/s] (HIST-TODO, ok. 1 gal/min).
const DILUTE_L_S: float = 0.06
## Ciśnienie oleju, poniżej którego regulator turbo nie trzyma zaworu upustowego [kPa].
const TURBO_REG_MIN_KPA: float = 150.0


## Instalacje: otoczenie, napędy z silników, przełączniki z dźwigni
## (rozruszniki, chorągiewkowanie, silniki podwozia i klap), krok sieci,
## potem skutki dla silników (koło zamachowe, pompa chorągiewkowania).
func _step_systems(dt: float, p_amb: float, t_amb_c: float) -> void:
	var env: SystemEnv = systems.env
	var sc: SystemControls = systems.controls
	env.g_eff = -load_factor_body() * G
	env.ambient_kpa = p_amb / 1000.0
	env.ambient_c = t_amb_c
	for i: int in engines.size():
		var e: Powerplant = engines[i]
		var c: EngineControls = controls.engines[i]
		env.drives[RPM_DRIVES[i] if i < RPM_DRIVES.size() else StringName("rpm/%d" % i)] = e.rpm
		var st: DcLoad = _starter_loads[i]
		if st != null:
			# Przycisk sekwencji: rozpędź koło, sprzęgnij po osiągnięciu obrotów.
			if not c.starter:
				_auto_mesh[i] = false
			elif st.speed >= 0.9:
				_auto_mesh[i] = true
			var meshed: bool = c.mesh or _auto_mesh[i]
			sc.set_value(st.d.control, 1.0 if c.energize or (c.starter and not _auto_mesh[i]) else 0.0)
			st.load_factor = 4.0 if meshed and e.rpm < e.engine.starter_max_rpm else 0.3
			e.starter_flywheel = st.speed
			e.starter_mesh = meshed
		var fp: DcLoad = _feather_loads[i]
		if fp != null:
			var unfeather: bool = e.blade_angle_deg > e.prop.blade_angle_max_deg + 0.01
			sc.set_value(fp.d.control, 1.0 if c.feather or unfeather else 0.0)
	# APU („putt-putt” w przedziale radiowym): przełącznik uruchamia silniczek,
	# po ok. 8 s prądnica daje napięcie (HIST-TODO: rozruch ręczny linką).
	_apu_s = clampf(_apu_s + (dt if sc.is_on(&"elec/apu", false) else -dt * 4.0), 0.0, APU_START_S)
	env.drives[&"apu/running"] = 1.0 if _apu_s >= APU_START_S else 0.0
	var gear_moving: bool = (controls.gear_down and gear.extension < 1.0) or (not controls.gear_down and gear.extension > 0.0)
	if _gear_motor != null:
		sc.set_value(_gear_motor.d.control, 1.0 if gear_moving else 0.0)
	if _flap_motor != null:
		sc.set_value(_flap_motor.d.control, 1.0 if absf(flap_position - controls.flaps) > 1e-4 else 0.0)
	# Pobór paliwa przez gaźniki (z ostatniego kroku silnika).
	if _fuel_net != null:
		for i: int in engines.size():
			var cn: FluidNode = _carb_nodes[i]
			if cn != null:
				var e: Powerplant = engines[i]
				var l_s: float = e.fuel_flow_kg_h / 3600.0 / MassModel.FUEL_DENSITY_KG_L if e.running else 0.0
				# Rozcieńczanie oleju: zawór z przewodu paliwa za pompą do oleju.
				_diluting[i] = 1 if i < DILUTE_KEYS.size() and e.running and sc.is_on(DILUTE_KEYS[i], false) else 0
				if _diluting[i] == 1:
					l_s += DILUTE_L_S
				_fuel_net.set_demand(cn.id, l_s)
	_pre_oil(dt)
	_pre_fire(dt)
	utility.pre_step(dt)
	oxygen.pre_step(dt)
	engineer.step(dt)
	systems.step(dt)
	for i: int in engines.size():
		var fp: DcLoad = _feather_loads[i]
		engines[i].feather_pump_ok = fp == null or fp.speed > 0.5
	if _fuel_net != null:
		_couple_fuel(dt)
	_couple_oil(dt)
	utility.post_step(dt)


## Ogień: prędkość (rozwiewanie, zdmuchiwanie) i gorące gondole pracujących
## silników (kolektory, turbo), które stygną ok. minuty po wyłączeniu.
func _pre_fire(dt: float) -> void:
	var f: FireZones = systems.fire
	f.airspeed_ms = airspeed_true
	for i: int in engines.size():
		var key: StringName = NACELLE_ZONES[i] if i < NACELLE_ZONES.size() else StringName("nacelle_%d" % (i + 1))
		var heat: float = float(f.zone_heat.get(key, 0.0))
		f.zone_heat[key] = 1.0 if engines[i].running else maxf(heat - dt / 60.0, 0.0)


## Olej przed krokiem sieci: temperatura (lepkość) i rozcieńczenie z silnika.
func _pre_oil(dt: float) -> void:
	for i: int in _oil_nets.size():
		var net: FluidNetwork = _oil_nets[i]
		if net == null:
			continue
		var e: Powerplant = engines[i]
		if net.will_step(dt):
			for nd: FluidNode in net.nodes:
				nd.temperature_c = e.oil_temp_c
		var tank: FluidNode = _oil_tanks[i]
		# Wyciek z uszkodzeń modelu uproszczonego (M4) idzie ze zbiornika.
		if e.oil_leak_l_s > 0.0:
			tank.fluid_l = maxf(tank.fluid_l - e.oil_leak_l_s * dt, 0.0)
		# Paliwo odparowuje z gorącego oleju (ok. pół godziny lotu).
		if dilution_l[i] > 0.0 and e.oil_temp_c > 60.0:
			var evap: float = minf(dilution_l[i] * dt / 1800.0 * clampf((e.oil_temp_c - 60.0) / 20.0, 0.0, 1.0), tank.fluid_l)
			dilution_l[i] -= evap
			tank.fluid_l -= evap
		net.viscosity_shift_c = 300.0 * dilution_l[i] / maxf(e.oil_l, 1.0)


## Olej po kroku sieci: ciśnienie dla łożysk i regulatora śmigła, ilość
## (rezerwa chorągiewkowania), regulator turbo, klapki intercoolera.
func _couple_oil(dt: float) -> void:
	var sc: SystemControls = systems.controls
	for i: int in _oil_nets.size():
		var net: FluidNetwork = _oil_nets[i]
		if net == null:
			continue
		var e: Powerplant = engines[i]
		var tank: FluidNode = _oil_tanks[i]
		if _diluting[i] == 1:
			var add: float = DILUTE_L_S * dt * clampf(e.fuel_supply, 0.0, 1.0)
			tank.fluid_l += add
			dilution_l[i] += add
		e.oil_pressure_kpa = maxf(_oil_galleries[i].pressure_kpa, 0.0)
		e.oil_l = tank.fluid_l
		var reg: FluidNode = _oil_regs[i]
		if reg != null:
			e.turbo_reg_response = minf(net.viscosity_factor(reg.temperature_c), 1.0)
			e.turbo_reg_pressure_ok = reg.pressure_kpa > TURBO_REG_MIN_KPA
		if i < INTERCOOLER_KEYS.size():
			e.intercooler_shutter = sc.get_value(INTERCOOLER_KEYS[i], 1.0)


## Paliwo z instalacji: dopływ do gaźników (moc, zgaśnięcie, rozruch tylko
## z paliwem w gaźniku) i ilość w zbiornikach do masy.
func _couple_fuel(dt: float) -> void:
	for i: int in engines.size():
		var cn: FluidNode = _carb_nodes[i]
		if cn == null:
			continue
		var e: Powerplant = engines[i]
		var ci: int = _fuel_net.nodes.find(cn)
		var want: float = _fuel_net.demand[ci]
		var ratio: float = 1.0
		if want > 1e-6:
			ratio = clampf(_fuel_net.delivered[ci] / want, 0.0, 1.0)
		elif cn.fluid_l < cn.d.volume_l * 0.98:
			ratio = 0.0  # pusty gaźnik: nie ma czym zapalić
		e.fuel_supply += (ratio - e.fuel_supply) * clampf(dt / 0.3, 0.0, 1.0)
		e.fuel_available = e.fuel_supply > 0.2
	for i: int in _tank_nodes.size():
		if _tank_nodes[i] != null:
			mass_model.fuel_l[i] = _tank_nodes[i].fluid_l


func _sync_mass() -> void:
	mass = mass_model.mass
	cg = mass_model.cg
	inertia = mass_model.inertia


## Wychylenie steru: drążek/pedały plus trymer (klapka wyważająca jako
## przesunięcie wychylenia), razem ograniczone do pełnego zakresu.
func _deflection_for(s: SurfaceData) -> float:
	var ta: float = data.trim_authority
	match s.control:
		SurfaceData.ControlSurface.ELEVATOR:
			return -clampf(controls.elevator + controls.elevator_trim * ta, -1.0, 1.0) * s.control_max_deg
		SurfaceData.ControlSurface.AILERON_LEFT:
			return clampf(controls.aileron + controls.aileron_trim * ta, -1.0, 1.0) * s.control_max_deg
		SurfaceData.ControlSurface.AILERON_RIGHT:
			return -clampf(controls.aileron + controls.aileron_trim * ta, -1.0, 1.0) * s.control_max_deg
		SurfaceData.ControlSurface.RUDDER:
			# Normalna statecznika +X: siła w prawo na ogonie obraca nos w lewo.
			return -clampf(controls.rudder + controls.rudder_trim * ta, -1.0, 1.0) * s.control_max_deg * signf(s.normal.x)
		SurfaceData.ControlSurface.FLAP:
			return flap_position * s.control_max_deg
	return 0.0


## Jaka część strumienia zaśmigłowego każdego silnika trafia w panel:
## pokrycie rozpiętości panelu przez średnicę tarczy (tylko panele za
## śmigłem i w pasie +-1.5 R w pionie), osłabione z odległością.
func _slipstream_fractions(p: AeroPanel) -> PackedFloat32Array:
	var out: PackedFloat32Array = PackedFloat32Array()
	out.resize(engines.size())
	var s: SurfaceData = p.data
	if s.kind != SurfaceData.Kind.LIFTING:
		return out
	var half: Vector3 = p.span_dir * 0.5 * s.span_m
	var x0: float = minf((s.position - half).x, (s.position + half).x)
	var x1: float = maxf((s.position - half).x, (s.position + half).x)
	for i: int in engines.size():
		var e: Powerplant = engines[i]
		var hub: Vector3 = e.install.position
		var rad: float = 0.5 * e.prop.diameter_m
		var dz: float = s.position.z - hub.z
		if dz <= 0.0 or absf(s.position.y - hub.y) > 1.5 * rad or x1 - x0 < 0.5:
			continue
		var overlap: float = maxf(minf(x1, hub.x + rad) - maxf(x0, hub.x - rad), 0.0)
		# Mieszanie strumienia z otoczeniem: HIST-TODO, zanik ok. 3% na metr.
		out[i] = overlap / (x1 - x0) * clampf(1.0 - 0.03 * dz, 0.3, 1.0)
	return out


## Całkowanie pod siłą i momentem w układzie samolotu (względem CG).
func _integrate(dt: float, force_body: Vector3, moment_body: Vector3) -> void:
	var b: Basis = state.basis()
	var accel_world: Vector3 = b * (force_body / mass) + GRAVITY_WORLD
	state.velocity += accel_world * dt
	state.position.add_scaled_vector3_in_place(state.velocity, dt)
	var w: Vector3 = state.angular_velocity
	var iw: Vector3 = inertia * w
	var w_dot: Vector3 = (moment_body - w.cross(iw)) / inertia
	state.angular_velocity = w + w_dot * dt
	var wn: Vector3 = state.angular_velocity
	var angle: float = wn.length() * dt
	if angle > 1e-12:
		state.orientation = (state.orientation * Quaternion(wn.normalized(), angle)).normalized()
	state.accel_body = b.transposed() * accel_world
	state.angular_accel = w_dot


## Przeciążenie odczuwane w CG (siła właściwa / g) w układzie samolotu.
## Lot poziomy: (0, 1, 0); zakręt 60°: (0, 2, 0).
func load_factor_body() -> Vector3:
	return (state.accel_body - state.basis().transposed() * GRAVITY_WORLD) / G


## Prędkość przyrządowa (EAS jako przybliżenie IAS do M2) [m/s].
func indicated_airspeed() -> float:
	return airspeed_true * sqrt(ISA.density_ratio(state.altitude()))
