## Awionika samolotu (docs/AIRFRAME.md §1–2): z prawdziwego stanu lotu
## i instalacji liczy to, co pokazują wskazówki — przez instalację Pitota
## i statyki, żyroskopy na podciśnieniu, zasilanie elektryczne i mechanizm
## każdej tarczy. Wynik nadpisuje wspólne klucze `values` (źródła: ias,
## wysokość, horyzont, kurs...) i dodaje klucze tarcz `<tarcza>@<klucz>`
## (to, co pokazuje konkretna tarcza z jej usterkami).
class_name Avionics
extends RefCounted

const G: float = 9.80665
## Stała czasowa kapilary wariometru [s] (HIST-TODO: AN 5825 ok. 3–6 s).
const VSI_TAU_S: float = 3.0
const NEEDLE_TAU_S: float = 0.2

var d: AvionicsData
var pitot: PitotStatic
var attitude_gyro: GyroUnit
var heading_gyro: GyroUnit
var turn_gyro: GyroUnit
var units: Array[InstrumentUnit] = []
## Przeciek przewodu podciśnienia 0..1 (trafienie): ssanie × (1 − leak).
var vacuum_leak: float = 0.0
## Ciśnienie kabiny względem statyki [Pa] (dziury, okna; ustawia AirframeDamage).
var cabin_dp_pa: float = -150.0
## Wilgotność dla oblodzenia Pitota 0..1 (chmury; parametr misji).
var moisture: float = 0.0
## Drgania płatowca 0..1 poza silnikami (ustawia AirframeDamage).
var extra_vibration: float = 0.0
var vibration: float = 0.0
## Aretowanie horyzontu i żyrobusoli (pokrętła na tablicy).
var cage_attitude: bool = false
var cage_heading: bool = false
var _by_name: Dictionary = {}
var _vsi_case: Dictionary = {}
var _rng: RandomNumberGenerator = RandomNumberGenerator.new()


func _init(p_data: AvionicsData, cockpit: CockpitData) -> void:
	d = p_data
	_rng.seed = p_data.seed
	pitot = PitotStatic.new(p_data)
	attitude_gyro = GyroUnit.new(GyroUnit.Kind.ATTITUDE, p_data, p_data.seed * 7 + 1)
	heading_gyro = GyroUnit.new(GyroUnit.Kind.HEADING, p_data, p_data.seed * 7 + 2)
	turn_gyro = GyroUnit.new(GyroUnit.Kind.TURN, p_data, p_data.seed * 7 + 3)
	if cockpit != null:
		for i: int in cockpit.instruments.size():
			var u: InstrumentUnit = InstrumentUnit.new(cockpit.instruments[i], p_data.seed * 1000 + i)
			units.append(u)
			_by_name[u.inst.name] = u


func unit(dial_name: StringName) -> InstrumentUnit:
	return _by_name.get(dial_name) as InstrumentUnit


## Klucz tarczy dla wartości `key` (to czyta grafika kokpitu).
static func dial_key(dial_name: StringName, key: StringName) -> StringName:
	return StringName("%s@%s" % [dial_name, key])


func step(dt: float, fm: FlightModel, values: Dictionary, kollsman_inhg: float) -> void:
	if dt <= 0.0:
		return
	var s: RigidState = fm.state
	var alt: float = s.altitude()
	var rho: float = fm.atmosphere.density(alt)
	var ps_true: float = ISA.pressure(alt)
	var v_body: Vector3 = s.basis().transposed() * (s.velocity - fm.atmosphere.wind_at(alt))
	var q: float = 0.5 * rho * maxf(-v_body.z, 0.0) ** 2
	var oat_c: float = float(values.get(&"fat_c", ISA.temperature(alt) - Units.ZERO_C_IN_K))
	var cabin_pa: float = ps_true + cabin_dp_pa
	var bus_ok: bool = true
	pitot.heater_powered = false
	if fm.systems != null:
		var bus: DcBus = fm.systems.element(d.instrument_bus) as DcBus
		bus_ok = bus == null or bus.voltage >= d.min_power_v
		var heat: DcLoad = fm.systems.element(d.pitot_heater) as DcLoad
		pitot.heater_powered = heat != null and heat.connected and heat.voltage >= d.min_power_v
	pitot.step(dt, ps_true, q, fm.beta_deg, cabin_pa, oat_c, moisture)
	# Podciśnienie: źródło (pompy na silnikach / S5) × szczelność przewodu.
	var suction: float = float(values.get(&"suction_inhg", 0.0)) * (1.0 - clampf(vacuum_leak, 0.0, 1.0))
	values[&"suction_inhg"] = suction
	var vac_drive: float = clampf(suction / maxf(d.suction_min_inhg, 0.1), 0.0, 1.0)
	attitude_gyro.drive = vac_drive
	heading_gyro.drive = vac_drive
	turn_gyro.drive = vac_drive
	attitude_gyro.caged = cage_attitude
	heading_gyro.caged = cage_heading
	var tp: float = float(values.get(&"pitch_deg", 0.0))
	var tb: float = float(values.get(&"bank_deg", 0.0))
	var th: float = float(values.get(&"heading_deg", 0.0))
	var tr: float = float(values.get(&"turn_rate", 0.0))
	attitude_gyro.step(dt, tp, tb, th, tr)
	heading_gyro.step(dt, tp, tb, th, tr)
	turn_gyro.step(dt, tp, tb, th, tr)
	vibration = clampf(_engine_vibration(fm) + extra_vibration, 0.0, 1.0)
	# Wspólne klucze: wskazania sprawnych przyrządów z tych źródeł.
	values[&"ias_mph"] = PitotStatic.ias_mph(pitot.pt_line_pa, pitot.ps_line_pa)
	values[&"alt_ft"] = PitotStatic.altitude_ft(pitot.ps_line_pa, kollsman_inhg)
	values[&"vsi_fpm"] = _vsi(&"", dt, pitot.ps_line_pa, rho)
	values[&"pitch_deg"] = attitude_gyro.pitch
	values[&"bank_deg"] = attitude_gyro.bank
	values[&"heading_deg"] = heading_gyro.heading
	values[&"turn_rate"] = turn_gyro.rate
	values[&"pitot_ice"] = pitot.ice
	values[&"gyro_spin"] = attitude_gyro.spin
	var g_local: Vector3 = -fm.load_factor_body() * G
	for u: InstrumentUnit in units:
		_step_unit(u, dt, values, cabin_pa, rho, kollsman_inhg, bus_ok, g_local)


func _step_unit(u: InstrumentUnit, dt: float, values: Dictionary, cabin_pa: float, rho: float, kollsman: float, bus_ok: bool, g_local: Vector3) -> void:
	var key: StringName = u.inst.reading
	var case_pa: float = cabin_pa if u.case_vented() else pitot.ps_line_pa
	var target: float = float(values.get(key, 0.0))
	match u.feed:
		InstrumentUnit.Feed.ASI:
			target = 0.0 if u.feed_cut else PitotStatic.ias_mph(pitot.pt_line_pa, case_pa)
		InstrumentUnit.Feed.ALTIMETER:
			target = PitotStatic.altitude_ft(cabin_pa if u.feed_cut else case_pa, kollsman)
		InstrumentUnit.Feed.VSI:
			# Obudowa wentylowana do kabiny: membrana widzi statykę, obudowa kabinę.
			if u.case_vented() or u.feed_cut:
				_vsi_case[u.inst.name] = cabin_pa
			target = _vsi(u.inst.name, dt, cabin_pa if u.feed_cut else pitot.ps_line_pa, rho, u.case_vented())
		InstrumentUnit.Feed.TACH:
			if u.feed_cut:
				target = 0.0
		InstrumentUnit.Feed.MAP_LINE:
			if u.feed_cut:
				target = cabin_pa / Units.INHG_TO_PA
		InstrumentUnit.Feed.THERMOCOUPLE:
			if u.feed_cut:
				target = float(values.get(&"fat_c", 0.0)) + 10.0
		InstrumentUnit.Feed.ELECTRIC:
			if u.feed_cut or not bus_ok:
				target = u.inst.min_value
		InstrumentUnit.Feed.TURN:
			if u.feed_cut:
				target = 0.0
	if u.inst.style == InstrumentData.Style.ATTITUDE:
		values[dial_key(u.inst.name, &"pitch_deg")] = u.filter(dt, &"pitch_deg", float(values.get(&"pitch_deg", 0.0)), 0.05, g_local, vibration)
		values[dial_key(u.inst.name, &"bank_deg")] = u.filter(dt, &"bank_deg", float(values.get(&"bank_deg", 0.0)), 0.05, g_local, vibration)
		return
	if u.inst.style == InstrumentData.Style.TURN:
		values[dial_key(u.inst.name, &"slip")] = u.filter(dt, &"slip", float(values.get(&"slip", 0.0)), 0.1, g_local, vibration)
		target = turn_gyro.rate if not u.feed_cut else 0.0
	values[dial_key(u.inst.name, key)] = u.filter(dt, key, target, NEEDLE_TAU_S, g_local, vibration)


## Wariometr: obudowa łączy się ze statyką przez kapilarę (stała czasowa);
## wskazanie ∝ różnica ciśnień obudowa − membrana.
func _vsi(dial: StringName, dt: float, ps: float, rho: float, frozen_case: bool = false) -> float:
	var pc: float = float(_vsi_case.get(dial, ps))
	if not frozen_case:
		pc = ps + (pc - ps) * exp(-dt / VSI_TAU_S)
	_vsi_case[dial] = pc
	var climb_ms: float = (pc - ps) / (maxf(rho, 0.05) * G * VSI_TAU_S)
	return Units.m_to_ft(climb_ms) * 60.0


## Drgania od silników: uszkodzenie × obroty (rozbiegane śmigło, urwany cylinder).
static func _engine_vibration(fm: FlightModel) -> float:
	var v: float = 0.0
	for e: Powerplant in fm.engines:
		if e.rpm > 300.0:
			v += (1.0 - e.engine_health) * clampf(e.rpm / 2300.0, 0.0, 1.5) * 0.5
	return v


## Pokrętło żyrobusoli (ustawienie kursu na zaaretowanej tarczy).
func set_heading_card(value_deg: float) -> void:
	heading_gyro.set_heading(value_deg)


# --- trafienia ----------------------------------------------------------------

## Cele trafień awioniki: tarcze (kula o promieniu tarczy, ~0,15 m w głąb
## tablicy), głowica Pitota, porty statyczne, przewody (odcinki).
func damage_targets() -> Array[DamageTarget]:
	var out: Array[DamageTarget] = []
	for u: InstrumentUnit in units:
		var back: Vector3 = -u.inst.facing.normalized() * 0.07
		out.append(DamageTarget.sphere(StringName("avionics/dial/%s" % u.inst.name), u.inst.position + back, maxf(u.inst.radius_m, 0.02) + 0.04, DamageTarget.Kind.INSTRUMENT, 400.0, self, u))
	out.append(DamageTarget.sphere(&"avionics/pitot_head", d.pitot_position, 0.12, DamageTarget.Kind.SYSTEM, 300.0, self, &"pitot_head"))
	for i: int in d.static_positions.size():
		out.append(DamageTarget.sphere(StringName("avionics/static_%d" % i), d.static_positions[i], 0.06, DamageTarget.Kind.SYSTEM, 50.0, self, &"static_port"))
	out.append(DamageTarget.polyline(&"avionics/pitot_line", d.pitot_line_route, d.line_hit_radius_m, DamageTarget.Kind.SYSTEM, 20.0, self, &"pitot_line"))
	out.append(DamageTarget.polyline(&"avionics/static_line", d.static_line_route, d.line_hit_radius_m, DamageTarget.Kind.SYSTEM, 20.0, self, &"static_line"))
	out.append(DamageTarget.polyline(&"avionics/vacuum_line", d.vacuum_line_route, d.line_hit_radius_m, DamageTarget.Kind.SYSTEM, 20.0, self, &"vacuum_line"))
	return out


## Wywoływane przez AirframeDamage; zwraca energię pochłoniętą [J].
func on_damage(t: DamageTarget, point: Vector3, energy_j: float, hit: HitEvent, rng: RandomNumberGenerator) -> float:
	if t.payload is InstrumentUnit:
		var u: InstrumentUnit = t.payload as InstrumentUnit
		var b: Basis = InstrumentUnit.dial_basis(u.inst.facing)
		var rel: Vector3 = point - u.inst.position
		var uv: Vector2 = Vector2(rel.dot(b.x), rel.dot(b.y)) / maxf(u.inst.radius_m, 0.01)
		var absorbed: float = u.take_hit(energy_j, uv.limit_length(1.0), rng)
		# Żyroskop za tarczą: mocne trafienie zatrzymuje wirnik.
		if energy_j > 150.0:
			match u.feed:
				InstrumentUnit.Feed.ATTITUDE:
					attitude_gyro.seized = true
				InstrumentUnit.Feed.HEADING:
					heading_gyro.seized = true
				InstrumentUnit.Feed.TURN:
					turn_gyro.seized = true
		return absorbed
	match t.payload:
		&"pitot_head":
			pitot.pitot_block = 1.0 if energy_j > 40.0 else maxf(pitot.pitot_block, 0.6)
			pitot.drain_blocked = rng.randf() < 0.4
		&"static_port":
			pitot.static_block = minf(pitot.static_block + 0.5, 1.0)
		&"pitot_line":
			pitot.pitot_line_cut = true
		&"static_line":
			pitot.static_line_cut = true
		&"vacuum_line":
			vacuum_leak = minf(vacuum_leak + rng.randf_range(0.4, 0.9), 1.0)
	return minf(energy_j, t.hardness_j_per_m * 0.05)
