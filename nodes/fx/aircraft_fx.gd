## Efekty samolotu: ogień, dym, wycieki płynów i smugi kondensacyjne
## w punktach zaczepienia (FxAnchors) oraz efekty strzelania luf (GunFx).
##
## Źródła intensywności (bierze się największą):
##  - stan silników z FDM (Powerplant: wyciek oleju, pożar turbo, awaria,
##    zużycie, rozruch; smuga kondensacyjna z temperatury powietrza),
##  - zdarzenia systemów pokładowych (docs/SYSTEMS.md §11.3, PR #16):
##    `on_leak`, `on_leak_stopped`, `on_fire_zone`, `on_spark`,
##  - ręcznie: `set_effect(anchor, kind, intensity)` (testy, scena demo).
## Efekt narasta i gaśnie płynnie (pożar rozwija się w kilka sekund).
class_name AircraftFx
extends Node3D

enum Kind { FIRE, SMOKE_BLACK, SMOKE_GREY, LEAK_FUEL, LEAK_OIL, LEAK_HYDRAULIC, LEAK_OXYGEN, LEAK_ALCOHOL, CONTRAIL,
		HAZE, FIRE_DRIPS, ARC, VORTEX, DUST }

## Rodzaje płynów ze zdarzeń systemów -> rodzaj efektu.
const FLUID_KIND: Dictionary = {
	&"fuel": Kind.LEAK_FUEL,
	&"oil": Kind.LEAK_OIL,
	&"hydraulic": Kind.LEAK_HYDRAULIC,
	&"oxygen": Kind.LEAK_OXYGEN,
	&"alcohol": Kind.LEAK_ALCOHOL,
	&"glycol": Kind.LEAK_ALCOHOL,
}
## Wyciek [l/s], przy którym efekt ma pełną intensywność (dla każdego płynu).
const FULL_LEAK_L_S: Dictionary = {
	Kind.LEAK_FUEL: 1.5, Kind.LEAK_OIL: 0.4, Kind.LEAK_HYDRAULIC: 0.3,
	Kind.LEAK_OXYGEN: 2.0, Kind.LEAK_ALCOHOL: 0.2,
}
## Szybkość narastania / gaśnięcia intensywności [1/s].
const RISE_RATE: Dictionary = {Kind.FIRE: 0.35, Kind.SMOKE_BLACK: 0.5}
const DEFAULT_RISE: float = 3.0
const FALL_RATE: float = 1.5
## Temperatura, od której silniki zostawiają smugi (Appleman, uproszczone) [°C].
const CONTRAIL_ONSET_C: float = -30.0
const CONTRAIL_FULL_C: float = -38.0
## Kondensacja wirów końcówek skrzydeł od tego przeciążenia [g].
const VORTEX_ONSET_G: float = 1.5

var aircraft: AircraftNode
var anchors: Dictionary = {}
var guns: Dictionary = {}
## Efekty z danych silników (true = liczone co klatkę z FDM).
var engine_effects_enabled: bool = true
var contrails_enabled: bool = true

## Klucz "anchor|kind" -> _Effect.
var _effects: Dictionary = {}
## Źródło -> {anchor, kind, value}; źródła "manual/..." i "sys/<element>".
var _sources: Dictionary = {}
var _anchor_nodes: Dictionary = {}
var _was_running: Array[bool] = []
var _world: FxWorld
## Ślady na poszyciu (dziury, okopcenie, smugi oleju).
var hull: HullDamage
## Żarzące się koła turbosprężarek (kolejność silników).
var _turbo_glows: Array[MeshInstance3D] = []
var _glow_mats: Array[ShaderMaterial] = []
var _was_on_ground: bool = false
var _rng: RandomNumberGenerator = RandomNumberGenerator.new()


class _Effect:
	extends RefCounted
	var anchor: StringName
	var kind: int
	var root: Node3D
	var emitters: Array[FxEmitter] = []
	var light: OmniLight3D
	## Kalkomania rosnąca razem z efektem (okopcenie, smuga oleju).
	var scar: Decal
	var current: float = 0.0
	var target: float = 0.0
	var idle_t: float = 0.0
	var flicker_phase: float = 0.0


func setup(p_aircraft: AircraftNode, model_root: Node) -> void:
	aircraft = p_aircraft
	anchors = FxAnchors.resolve(aircraft.aircraft_data, aircraft, model_root)
	for id: StringName in anchors:
		var m: Marker3D = Marker3D.new()
		m.name = String(id)
		m.transform = anchors[id]
		add_child(m)
		_anchor_nodes[id] = m
	_was_running.resize(aircraft.fm.engines.size())
	for i: int in _was_running.size():
		_was_running[i] = aircraft.fm.engines[i].running
	hull = HullDamage.new()
	hull.name = "HullDamage"
	add_child(hull)
	for i: int in aircraft.fm.engines.size():
		_build_turbo_glow(i)
		# Punkt na ziemi pod śmigłem (przesuwany co klatkę) dla kurzu.
		ensure_anchor(StringName("engine_%d_ground" % (i + 1)), aircraft.aircraft_data.engines[i].position)
	_was_on_ground = aircraft.fm.gear != null and aircraft.fm.gear.weight_on_wheels


func anchor_node(id: StringName) -> Node3D:
	return _anchor_nodes.get(id) as Node3D


func has_anchor(id: StringName) -> bool:
	return _anchor_nodes.has(id)


## Punkt zaczepienia w miejscu zdarzenia (pozycja w układzie samolotu),
## gdy system podaje pozycję elementu, a nie id punktu.
func ensure_anchor(id: StringName, local_pos: Vector3) -> StringName:
	if not _anchor_nodes.has(id):
		var m: Marker3D = Marker3D.new()
		m.name = String(id)
		m.position = local_pos
		add_child(m)
		_anchor_nodes[id] = m
		anchors[id] = m.transform
	return id


# ------------------------------------------------------------------ wejścia

func set_effect(anchor: StringName, kind: Kind, value: float) -> void:
	_set_source("manual/%s/%d" % [anchor, kind], anchor, kind, value)


func clear_sources() -> void:
	_sources.clear()


func clear_manual() -> void:
	for k: String in _sources.keys():
		if k.begins_with("manual/"):
			_sources.erase(k)


## Zdarzenie systemu: wyciek z elementu `element_id` w punkcie `local_pos`
## (układ samolotu) albo w punkcie zaczepienia `anchor` (gdy znany).
func on_leak(element_id: StringName, fluid: StringName, rate_l_s: float, local_pos: Vector3 = Vector3.ZERO, anchor: StringName = &"") -> void:
	var kind: int = FLUID_KIND.get(fluid, Kind.LEAK_FUEL)
	var a: StringName = anchor if anchor != &"" else ensure_anchor(StringName("sys_%s" % element_id), local_pos)
	_set_source("sys/leak/%s" % element_id, a, kind, leak_intensity(kind, rate_l_s))


func on_leak_stopped(element_id: StringName) -> void:
	_sources.erase("sys/leak/%s" % element_id)


## Pożar strefy (gondola, skrzydło, komora bombowa, kadłub): 0..1.
func on_fire_zone(zone_id: StringName, intensity: float, local_pos: Vector3 = Vector3.ZERO, anchor: StringName = &"") -> void:
	var a: StringName = anchor if anchor != &"" else ensure_anchor(StringName("sys_%s" % zone_id), local_pos)
	# Płomień + czarny dym (w kabinie: dym zostaje w kadłubie, cabin_*).
	_set_source("sys/fire/%s" % zone_id, a, Kind.FIRE, intensity)
	# Pożar paliwa w skrzydle: spod płata kapią płonące krople.
	var sa: String = String(a)
	if sa.begins_with("tank_") or sa.begins_with("wing"):
		_set_source("sys/fire_drips/%s" % zone_id, a, Kind.FIRE_DRIPS, intensity)


## Zwarcie / łuk w instalacji (przewód przebity odłamkiem): migające iskry
## i niebieskobiałe błyski, dopóki system nie zgłosi końca (on_arc_stopped).
func on_arc(element_id: StringName, intensity: float, local_pos: Vector3 = Vector3.ZERO, anchor: StringName = &"") -> void:
	var a: StringName = anchor if anchor != &"" else ensure_anchor(StringName("sys_%s" % element_id), local_pos)
	_set_source("sys/arc/%s" % element_id, a, Kind.ARC, intensity)


func on_arc_stopped(element_id: StringName) -> void:
	_sources.erase("sys/arc/%s" % element_id)


## Wyładowanie gaśnicy (ręcznej w kadłubie albo instalacji silnika) w punkcie.
func extinguisher_burst(anchor: StringName) -> FxEmitter:
	var a: Node3D = anchor_node(anchor)
	if a == null:
		return null
	var p: FxPreset = FxPreset.co2_burst()
	if FxAnchors.is_cabin(anchor):
		p.world_space = false
		p.inherit_velocity = 0.0
	var em: FxEmitter = FxEmitter.create(p, 1.0)
	a.add_child(em)
	em.velocity_override = aircraft.point_velocity(a.global_position)
	em.burst()
	get_tree().create_timer(p.lifetime + 0.5).timeout.connect(em.queue_free)
	return em


## Iskra (spięcie, rykoszet) w punkcie samolotu.
func on_spark(local_pos: Vector3, normal_local: Vector3 = Vector3.UP) -> void:
	if aircraft == null:
		return
	var w: FxWorld = _fx_world()
	if w == null:
		return
	var gp: Vector3 = aircraft.to_global(local_pos)
	w.hit_sparks(gp, aircraft.global_basis * normal_local, aircraft.point_velocity(gp))


## Trafienie odłamkiem/pociskiem w poszycie: iskry, dziura w poszyciu,
## przy silnym trafieniu (severity > 0.6) odrywające się kawałki blachy.
## severity 0..1: .30 ~0.1, .50 ~0.2, odłamek flak 0.2–0.7, 20 mm ~0.8.
func on_hit(local_pos: Vector3, normal_local: Vector3, severity: float = 0.3) -> void:
	on_spark(local_pos, normal_local)
	if hull != null:
		hull.add_hole(local_pos, normal_local, 0.04 + 0.22 * clampf(severity, 0.0, 1.0))
	if severity > 0.6:
		var w: FxWorld = _fx_world()
		if w != null:
			var gp: Vector3 = aircraft.to_global(local_pos)
			w.debris(gp, aircraft.point_velocity(gp), aircraft.global_basis * normal_local, int(6 + 14 * severity))


## Folia Window z rynny w podłodze radia (radiooperator wyrzucał paczki).
func drop_chaff() -> void:
	var w: FxWorld = _fx_world()
	var a: Node3D = anchor_node(&"chaff_chute")
	if w != null and a != null:
		w.chaff(a.global_position, aircraft.point_velocity(a.global_position))


## Rakieta sygnałowa z pistoletu Very (otwór w dachu kokpitu).
func fire_flare(color: Color = Color(1.0, 0.15, 0.1)) -> Node3D:
	var w: FxWorld = _fx_world()
	var a: Node3D = anchor_node(&"flare_port")
	if w == null or a == null:
		return null
	var dir: Vector3 = (aircraft.global_basis * Vector3(0.25, 1.0, -0.2)).normalized()
	return w.signal_flare(a.global_position, aircraft.point_velocity(a.global_position) + dir * 45.0, color)


## Bomba dymna znacznikowa (prowadzący zrzuca, formacja zrzuca na dym).
func drop_sky_marker(color: Color = Color(0.9, 0.15, 0.1)) -> Node3D:
	var w: FxWorld = _fx_world()
	var a: Node3D = anchor_node(&"bomb_bay")
	if w == null or a == null:
		return null
	return w.sky_marker(a.global_position, aircraft.point_velocity(a.global_position), color)


static func leak_intensity(kind: int, rate_l_s: float) -> float:
	var full: float = FULL_LEAK_L_S.get(kind, 1.0)
	return clampf(sqrt(maxf(rate_l_s, 0.0) / full), 0.0, 1.0)


func _set_source(key: String, anchor: StringName, kind: int, value: float) -> void:
	if value <= 0.0:
		_sources.erase(key)
	else:
		_sources[key] = {anchor = anchor, kind = kind, value = clampf(value, 0.0, 1.0)}


# ------------------------------------------------------------------ krok

func _process(dt: float) -> void:
	if aircraft == null:
		return
	var targets: Dictionary = {}
	for s: Dictionary in _sources.values():
		_max_into(targets, s.anchor, s.kind, s.value)
	if engine_effects_enabled:
		_engine_targets(targets)
	# Nowe efekty i cele istniejących.
	for key: String in targets:
		var t: Array = targets[key]
		var e: _Effect = _effects.get(key)
		if e == null:
			e = _create(t[0], t[1])
			if e == null:
				continue
			_effects[key] = e
		e.target = t[2]
	for key: String in _effects.keys():
		var e: _Effect = _effects[key]
		if not targets.has(key):
			e.target = 0.0
		_step_effect(e, dt)
		if e.current <= 0.0 and e.target <= 0.0:
			e.idle_t += dt
			if e.idle_t > _max_lifetime(e) + 0.5:
				e.root.queue_free()
				_effects.erase(key)
		else:
			e.idle_t = 0.0


func _max_into(targets: Dictionary, anchor: StringName, kind: int, value: float) -> void:
	if not _anchor_nodes.has(anchor):
		return
	var key: String = "%s|%d" % [anchor, kind]
	var cur: Array = targets.get(key, [anchor, kind, 0.0])
	cur[2] = maxf(float(cur[2]), value)
	targets[key] = cur


func _engine_targets(targets: Dictionary) -> void:
	var fm: FlightModel = aircraft.fm
	var t_c: float = ISA.temperature(fm.state.altitude()) - Units.ZERO_C_IN_K
	var contrail: float = clampf((CONTRAIL_ONSET_C - t_c) / (CONTRAIL_ONSET_C - CONTRAIL_FULL_C), 0.0, 1.0) if contrails_enabled else 0.0
	for i: int in fm.engines.size():
		var e: Powerplant = fm.engines[i]
		var n: int = i + 1
		var cowl: StringName = StringName("engine_%d_cowl" % n)
		var turbo: StringName = StringName("engine_%d_turbo" % n)
		var nacelle: StringName = StringName("engine_%d_nacelle" % n)
		if e.oil_leak_l_s > 0.0 and e.oil_l > 0.0:
			var leak: float = leak_intensity(Kind.LEAK_OIL, e.oil_leak_l_s)
			_max_into(targets, nacelle, Kind.LEAK_OIL, leak)
			if e.running or e.rpm > 300.0:
				# Olej na gorących cylindrach i kolektorze: niebieskoszary dym.
				_max_into(targets, cowl, Kind.SMOKE_GREY, 0.3 + 0.5 * leak)
		if e.has_failure(Powerplant.Failure.ENGINE) and e.rpm > 150.0:
			_max_into(targets, cowl, Kind.SMOKE_BLACK, 0.7)
		elif e.running and e.engine_health < 0.6:
			_max_into(targets, cowl, Kind.SMOKE_GREY, (0.6 - e.engine_health) / 0.6)
		if e.turbo_fire:
			_max_into(targets, turbo, Kind.FIRE, 1.0)
		if e.running and contrail > 0.0:
			_max_into(targets, turbo, Kind.CONTRAIL, contrail * clampf(e.rpm / 2300.0, 0.3, 1.0))
		if e.running:
			# Gorące spaliny za turbosprężarką: falowanie obrazu.
			_max_into(targets, turbo, Kind.HAZE, clampf(e.rpm / 2300.0, 0.2, 1.0))
		var was: bool = _was_running[i] if i < _was_running.size() else e.running
		if e.running and not was:
			_start_puff(turbo)
		if i < _was_running.size():
			_was_running[i] = e.running
		_engine_ground(i, e, targets)
		_update_turbo_glow(i, e)
	# Wiry końcówek skrzydeł przy ostrym manewrze (niżej, wilgotniej).
	var g: float = fm.load_factor_body().y
	var vortex: float = clampf((g - VORTEX_ONSET_G) / 1.0, 0.0, 1.0) * clampf(fm.state.velocity.length() / 60.0, 0.0, 1.0)
	if vortex > 0.0:
		_max_into(targets, &"wing_tip_left", Kind.VORTEX, vortex)
		_max_into(targets, &"wing_tip_right", Kind.VORTEX, vortex)
	_touchdown()


## Kurz spod śmigieł blisko ziemi przy dużych obrotach.
func _engine_ground(i: int, e: Powerplant, targets: Dictionary) -> void:
	var fm: FlightModel = aircraft.fm
	var ground_m: float = fm.gear.ground_elevation_m if fm.gear != null else 0.0
	var hub_local: Vector3 = aircraft.aircraft_data.engines[i].position
	var hub_g: Vector3 = aircraft.to_global(hub_local)
	var height: float = fm.state.altitude() + (hub_g - aircraft.global_position).y - ground_m
	if height > 12.0 or e.rpm < 900.0:
		return
	var id: StringName = StringName("engine_%d_ground" % (i + 1))
	var a: Node3D = anchor_node(id)
	# Punkt na ziemi pod piastą (w układzie samolotu).
	a.global_position = Vector3(hub_g.x, hub_g.y - height, hub_g.z)
	var k: float = clampf((e.rpm - 900.0) / 1400.0, 0.0, 1.0) * clampf(1.0 - height / 12.0, 0.0, 1.0)
	_max_into(targets, id, Kind.DUST, k)


## Dym opon przy przyziemieniu (koła rozkręcane tarciem).
func _touchdown() -> void:
	var fm: FlightModel = aircraft.fm
	if fm.gear == null:
		return
	var on: bool = fm.gear.weight_on_wheels
	if on and not _was_on_ground and fm.state.velocity.length() > 20.0:
		var w: FxWorld = _fx_world()
		if w != null:
			for gd: GearData in aircraft.aircraft_data.gear:
				if gd.kind != GearData.Kind.MAIN:
					continue
				var gp: Vector3 = aircraft.to_global(gd.position)
				w.tire_smoke(gp, aircraft.point_velocity(gp))
	_was_on_ground = on


## Koło turbiny turbosprężarki żarzy się przy dużych obrotach (w nocy widać
## je z daleka; w dzień ledwo). Jasność ~ (obroty/max)^4.
func _build_turbo_glow(i: int) -> void:
	var a: Node3D = anchor_node(StringName("engine_%d_turbo" % (i + 1)))
	if a == null:
		return
	var mi: MeshInstance3D = MeshInstance3D.new()
	mi.name = "TurboGlow"
	var q: QuadMesh = QuadMesh.new()
	q.size = Vector2.ONE * 0.7
	mi.mesh = q
	var m: ShaderMaterial = FxWorld.flash_material(FxTextures.spark(), Color(1.0, 0.32, 0.08), 0.0, true)
	mi.material_override = m
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	a.add_child(mi)
	_turbo_glows.append(mi)
	_glow_mats.append(m)


func _update_turbo_glow(i: int, e: Powerplant) -> void:
	if i >= _glow_mats.size():
		return
	var r: float = clampf(e.turbo_rpm / maxf(e.engine.turbo_max_rpm, 1.0), 0.0, 1.2)
	var k: float = pow(r, 4.0) * (1.0 if e.running else 0.3)
	_glow_mats[i].set_shader_parameter(&"energy", 3.0 * k)
	_turbo_glows[i].visible = k > 0.02


func turbo_glow_energy(i: int) -> float:
	return float(_glow_mats[i].get_shader_parameter(&"energy")) if i < _glow_mats.size() else 0.0


func _start_puff(anchor: StringName) -> void:
	var a: Node3D = anchor_node(anchor)
	if a == null:
		return
	for p: FxPreset in [FxPreset.start_puff(), FxPreset.backfire()]:
		var em: FxEmitter = FxEmitter.create(p, 1.0)
		a.add_child(em)
		em.velocity_override = aircraft.point_velocity(a.global_position)
		em.burst()
		get_tree().create_timer(em.lifetime + 0.5).timeout.connect(em.queue_free)


func _step_effect(e: _Effect, dt: float) -> void:
	var rise: float = RISE_RATE.get(e.kind, DEFAULT_RISE)
	if e.current < e.target:
		e.current = minf(e.target, e.current + rise * dt)
	else:
		e.current = maxf(e.target, e.current - FALL_RATE * dt)
	var v: Vector3 = aircraft.point_velocity(e.root.global_position)
	var level: float = e.current
	if e.kind == Kind.ARC:
		# Łuk "strzela" seriami: losowo włączany i gaszony.
		level = e.current if _rng.randf() < 0.35 else 0.0
	for em: FxEmitter in e.emitters:
		em.intensity = level
		em.velocity_override = v
	if e.light != null:
		e.flicker_phase += dt * 17.0
		var fl: float = 0.75 + 0.15 * sin(e.flicker_phase) + 0.1 * sin(e.flicker_phase * 2.7 + 1.3)
		if e.kind == Kind.ARC:
			fl = 1.6 if level > 0.0 else 0.0
		e.light.light_energy = 6.0 * level * fl
		e.light.visible = level > 0.01
	if e.scar != null and e.current > 0.2:
		# Okopcenie / smuga oleju narasta przez ~20 s i zostaje.
		var c: Color = e.scar.modulate
		c.a = minf(1.0, c.a + dt / 20.0 * e.current)
		e.scar.modulate = c


func _max_lifetime(e: _Effect) -> float:
	var m: float = 0.0
	for em: FxEmitter in e.emitters:
		m = maxf(m, em.lifetime)
	return m


func _create(anchor: StringName, kind: int) -> _Effect:
	var a: Node3D = anchor_node(anchor)
	if a == null:
		return null
	var e: _Effect = _Effect.new()
	e.anchor = anchor
	e.kind = kind
	e.root = Node3D.new()
	e.root.name = "%s_%s" % [anchor, Kind.keys()[kind]]
	a.add_child(e.root)
	var cabin: bool = FxAnchors.is_cabin(anchor)
	for p: FxPreset in presets_for(kind, cabin):
		var em: FxEmitter = FxEmitter.create(p, 0.0)
		e.root.add_child(em)
		e.emitters.append(em)
	if kind == Kind.FIRE or kind == Kind.ARC:
		e.light = OmniLight3D.new()
		e.light.light_color = Color(1.0, 0.55, 0.2) if kind == Kind.FIRE else Color(0.6, 0.75, 1.0)
		e.light.omni_range = (6.0 if cabin else 14.0) if kind == Kind.FIRE else 3.0
		e.light.light_energy = 0.0
		e.light.shadow_enabled = false
		e.root.add_child(e.light)
	if hull != null and not cabin:
		var lp: Vector3 = (anchors.get(anchor, Transform3D.IDENTITY) as Transform3D).origin
		if kind == Kind.FIRE:
			e.scar = hull.add_scorch(lp + Vector3(0, 0, 1.2), Vector3.UP, 2.4)
		elif kind == Kind.LEAK_OIL:
			e.scar = hull.add_oil_streak(lp, 3.5)
	return e


## Zestawy cząstek dla rodzaju efektu (wnętrze kadłuba: bez strumienia).
static func presets_for(kind: int, cabin: bool = false) -> Array[FxPreset]:
	var out: Array[FxPreset] = []
	if cabin:
		match kind:
			Kind.FIRE:
				out.append(FxPreset.cabin_fire())
				out.append(FxPreset.cabin_smoke())
			Kind.SMOKE_BLACK, Kind.SMOKE_GREY:
				out.append(FxPreset.cabin_smoke())
			Kind.ARC:
				var arc: FxPreset = FxPreset.arc_sparks()
				arc.world_space = false
				arc.inherit_velocity = 0.0
				out.append(arc)
			Kind.HAZE, Kind.VORTEX, Kind.DUST, Kind.CONTRAIL, Kind.FIRE_DRIPS:
				pass
			_:
				var p: FxPreset = _preset_for_leak(kind)
				if p != null:
					p.world_space = false
					p.inherit_velocity = 0.0
					p.drag = 3.0
					p.lifetime = minf(p.lifetime, 1.0)
					out.append(p)
		return out
	match kind:
		Kind.FIRE:
			out.append(FxPreset.flame(1.0))
			out.append(FxPreset.black_smoke(0.8))
			out.append(FxPreset.heat_haze(1.0))
		Kind.HAZE:
			out.append(FxPreset.heat_haze(0.5))
		Kind.FIRE_DRIPS:
			out.append(FxPreset.burning_drips())
		Kind.ARC:
			out.append(FxPreset.arc_sparks())
		Kind.VORTEX:
			out.append(FxPreset.wingtip_vortex())
		Kind.DUST:
			out.append(FxPreset.prop_dust())
		Kind.SMOKE_BLACK:
			out.append(FxPreset.black_smoke(1.0))
		Kind.SMOKE_GREY:
			out.append(FxPreset.grey_smoke(1.0))
		Kind.CONTRAIL:
			out.append(FxPreset.contrail())
		_:
			var p: FxPreset = _preset_for_leak(kind)
			if p != null:
				out.append(p)
	return out


static func _preset_for_leak(kind: int) -> FxPreset:
	match kind:
		Kind.LEAK_FUEL:
			return FxPreset.fuel_vapor(1.0)
		Kind.LEAK_OIL:
			return FxPreset.oil_spray(1.0)
		Kind.LEAK_HYDRAULIC:
			return FxPreset.hydraulic_mist(1.0)
		Kind.LEAK_OXYGEN:
			return FxPreset.oxygen_vent(1.0)
		Kind.LEAK_ALCOHOL:
			var p: FxPreset = FxPreset.oxygen_vent(0.8)
			p.id = &"alcohol_mist"
			p.lifetime = 1.2
			return p
	return null


func intensity(anchor: StringName, kind: Kind) -> float:
	var e: _Effect = _effects.get("%s|%d" % [anchor, kind])
	return e.current if e != null else 0.0


func active_effects() -> int:
	return _effects.size()


func _fx_world() -> FxWorld:
	if _world == null:
		_world = FxWorld.of(self)
	return _world


# ------------------------------------------------------------------ lufy

## Lufa z efektami w punkcie `anchor` (zastępcza, dopóki stanowisko nie ma
## ruchomego karabinu). Ruchomy karabin podpina własny GunFx przez attach_gun.
func gun(id: StringName) -> GunFx:
	if guns.has(id):
		return guns[id] as GunFx
	var a: Node3D = anchor_node(id)
	if a == null:
		return null
	var g: GunFx = GunFx.new()
	g.name = "GunFx"
	if String(id) == "gun_radio":
		g.round_type = RoundBallistics.cal30()
		g.flash_scale = 0.6
	if String(id).ends_with("_left"):
		g.eject_dir = Vector3(-1.0, -0.6, 0.2)
	a.add_child(g)
	guns[id] = g
	return g


## Przenosi efekty lufy `id` na wylot ruchomego karabinu (węzeł `muzzle`,
## -Z = kierunek strzału). Po tym GunFx porusza się razem z karabinem.
func attach_gun(id: StringName, muzzle: Node3D) -> GunFx:
	var g: GunFx = gun(id)
	if g == null:
		g = GunFx.new()
		g.name = "GunFx"
		guns[id] = g
	if g.get_parent() != null:
		g.get_parent().remove_child(g)
	muzzle.add_child(g)
	g.transform = Transform3D.IDENTITY
	return g


## Nazwy ruchomych karabinów (FlexibleGun) -> punkty luf w FxAnchors.
## Podwójny karabin: [lewa, prawa] lufa. Nieznane nazwy: strona z położenia.
const FLEXIBLE_GUN_IDS: Dictionary = {
	&"WaistGunL": [&"gun_waist_left"],
	&"WaistGunR": [&"gun_waist_right"],
	&"TailGuns": [&"gun_tail_left", &"gun_tail_right"],
	&"NoseGun": [&"gun_nose"],
	&"RadioGun": [&"gun_radio"],
	&"PortGun": [&"gun_cheek_left"],
	&"StarboardGun": [&"gun_cheek_right"],
}


## Punkty luf dla ruchomego karabinu (po jednym na lufę).
static func flexible_gun_ids(g: FlexibleGun) -> Array[StringName]:
	var out: Array[StringName] = []
	var known: Array = FLEXIBLE_GUN_IDS.get(StringName(g.name), [])
	if known.is_empty() and String(g.name).begins_with("Cheek"):
		known = [&"gun_cheek_left" if g.position.x < 0.0 else &"gun_cheek_right"]
	for k: int in g.muzzles.size():
		if k < known.size():
			out.append(known[k] as StringName)
		else:
			out.append(StringName("gun_%s_%d" % [String(g.name).to_snake_case(), k]))
	return out


## Podpina efekty luf (błysk, dym, łuski, pociski) pod wyloty ruchomego
## karabinu; spust ustawia `FlexibleGun.trigger`.
func attach_flexible_gun(g: FlexibleGun) -> Array[GunFx]:
	var out: Array[GunFx] = []
	var ids: Array[StringName] = flexible_gun_ids(g)
	g.muzzle_fx.clear()
	for k: int in g.muzzles.size():
		var f: GunFx = attach_gun(ids[k], g.muzzles[k])
		if g.length_m < 1.2:
			# Karabin .30 (radio B-17F).
			f.round_type = RoundBallistics.cal30()
			f.flash_scale = 0.6
		# Łuski wypadają na zewnątrz (podwójny) albo w prawo.
		f.eject_dir = Vector3(-1.0 if (g.muzzles.size() > 1 and k == 0) else 1.0, -0.6, 0.2)
		out.append(f)
		g.muzzle_fx.append(f)
	return out


func gun_ids() -> Array[StringName]:
	var out: Array[StringName] = []
	for id: StringName in anchors:
		if String(id).begins_with("gun_"):
			out.append(id)
	return out


func set_all_triggers(on: bool) -> void:
	for id: StringName in gun_ids():
		var g: GunFx = gun(id)
		if g != null:
			g.trigger = on
