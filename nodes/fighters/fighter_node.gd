## Myśliwiec wroga w scenie (dziecko WorldOrigin): model L1 (FighterFlight),
## pilot AI (FighterPilot), uszkodzenia (FighterDamage), model Bf 109,
## działko i karabiny (GunFx: smugacze w TracerPool, trafienia w CombatHits),
## dym/pożar/wyciek z uszkodzeń, upadek i wybuch.
class_name FighterNode
extends Node3D

signal destroyed(fighter: FighterNode, how: StringName)

var data: FighterData
var flight: FighterFlight
var pilot: FighterPilot
var damage: FighterDamage
var model: FighterModel
var target: AircraftNode
var world_origin: WorldOrigin
var guns: Array[GunFx] = []
var seed_value: int = 1
## Ziemia (wysokość w świecie) — zderzenie kończy lot.
var ground_altitude_m: float = 0.0
## Myśliwiec nie wraca już do walki (wycofuje się albo spada).
var out_of_fight: bool = false

var _rng: RandomNumberGenerator = RandomNumberGenerator.new()
var _smoke: FxEmitter
var _oil: FxEmitter
var _coolant: FxEmitter
var _fuel: FxEmitter
var _fire: FxEmitter
## Rozrzut serii luf [rad, σ na oś] (FighterPassSim używa tych samych).
const DISP_20MM_RAD: float = 0.004
const DISP_MG_RAD: float = 0.003
var _engine_sound: AudioStreamPlayer3D
var _dead: bool = false


## Nowy myśliwiec w punkcie `pos` (układ sceny) lecący z prędkością `vel`.
## `p_data` = typ (FighterData.bf109g6() / fw190a6()), domyślnie Bf 109.
static func spawn(parent: Node3D, p_target: AircraftNode, pos: Vector3, vel: Vector3, p_seed: int, p_data: FighterData = null) -> FighterNode:
	var f: FighterNode = FighterNode.new()
	f.data = p_data if p_data != null else FighterData.bf109g6()
	f.name = ("Fw190_%d" if f.data.type_id == &"fw190a6" else "Bf109_%d") % p_seed
	f.target = p_target
	f.seed_value = p_seed
	f.flight = FighterFlight.new(f.data)
	f.flight.position = pos
	f.flight.velocity = vel
	f.damage = FighterDamage.new(f.data)
	f.pilot = FighterPilot.new(f.flight, p_seed)
	parent.add_child(f)
	return f


func _ready() -> void:
	_rng.seed = seed_value
	world_origin = _find_origin()
	if world_origin != null:
		world_origin.origin_shifted.connect(_on_origin_shifted)
		flight.base_alt_m = world_origin.origin.y
	model = FighterModel.create(false, data.type_id)
	add_child(model)
	for g: Array in data.guns:
		var gf: GunFx = GunFx.new()
		gf.name = "Gun_" + String(g[0])
		gf.position = g[1]
		var rt: StringName = g[2]
		match rt:
			&"mg151_20":
				gf.round_type = RoundBallistics.mg151_20()
				gf.flash_scale = 1.8
			&"mg17":
				gf.round_type = RoundBallistics.mg17()
				gf.flash_scale = 0.9
			_:
				gf.round_type = RoundBallistics.mg131()
				gf.flash_scale = 1.3
		# Rozrzut serii (σ na oś): skrzydłowe MG 151 na giętkim skrzydle
		# i w gondolach podskrzydłowych szerzej, kadłubowe ciaśniej.
		gf.dispersion_rad = DISP_20MM_RAD if rt == &"mg151_20" else DISP_MG_RAD
		gf.rounds_left = int(g[3])
		gf.owner_id = get_instance_id()
		gf.carrier_velocity = func(_p: Vector3) -> Vector3: return flight.velocity
		add_child(gf)
		guns.append(gf)
	var fp: Dictionary = data.fx_points
	_smoke = _emitter(FxPreset.grey_smoke(0.7), fp[&"exhaust"])
	_oil = _emitter(FxPreset.black_smoke(0.6), fp[&"oil"])
	_coolant = _emitter(FxPreset.fuel_vapor(0.8), fp[&"coolant"])
	_fuel = _emitter(FxPreset.fuel_vapor(0.6), fp[&"tank"])
	_fire = _emitter(FxPreset.flame(0.9), fp[&"engine"])
	if AudioBank.has(&"engine_2500_load"):
		_engine_sound = AudioBank.player3d(self, &"engine_2500_load", AudioBuses.EXTERIOR, 40.0, Vector3(0, 0, -1.5), 4.0)
		_engine_sound.doppler_tracking = AudioStreamPlayer3D.DOPPLER_TRACKING_PHYSICS_STEP
		_engine_sound.pitch_scale = 1.25
		_engine_sound.autoplay = true
	CombatHits.of(self).register_fighter(self)
	_apply_transform()
	reset_physics_interpolation()


func _exit_tree() -> void:
	var ch: CombatHits = CombatHits.of(self)
	if ch != null:
		ch.unregister(self)


func _emitter(p: FxPreset, pos: Vector3) -> FxEmitter:
	var e: FxEmitter = FxEmitter.create(p, 0.0)
	e.position = pos
	add_child(e)
	return e


func _find_origin() -> WorldOrigin:
	var n: Node = get_parent()
	while n != null:
		if n is WorldOrigin:
			return n as WorldOrigin
		n = n.get_parent()
	return null


func _on_origin_shifted(offset: DVec3) -> void:
	flight.position -= Vector3(offset.x, offset.y, offset.z)
	flight.base_alt_m = world_origin.origin.y


func _physics_process(dt: float) -> void:
	if _dead:
		return
	var tp: Vector3 = Vector3.ZERO
	var tv: Vector3 = Vector3.ZERO
	var has_target: bool = target != null and is_instance_valid(target)
	if has_target:
		tp = target.position
		tv = target.fm.state.velocity
	damage.step(dt)
	_apply_damage_state()
	pilot.step(dt, tp, tv, has_target)
	flight.step(dt)
	# Lufy wzdłuż toru lotu (FighterFlight.gun_line), nie osi kadłuba,
	# z chwianiem celowania pilota (FighterPilot.gun_jitter).
	var j: Vector2 = pilot.gun_jitter(dt)
	var gb: Basis = Basis(Vector3.RIGHT, -flight.alpha_rad + j.y) * Basis(Vector3.UP, j.x)
	for g: GunFx in guns:
		g.trigger = pilot.trigger and not out_of_fight
		g.basis = gb
	_apply_transform()
	if damage.fate == FighterDamage.Fate.EXPLODED:
		_explode()
	elif flight.altitude() <= ground_altitude_m + 1.0:
		_crash()


func _apply_transform() -> void:
	transform = Transform3D(flight.basis(), flight.position)


func _process(_dt: float) -> void:
	if _dead:
		return
	var v: Vector3 = flight.velocity
	for e: FxEmitter in [_smoke, _oil, _coolant, _fuel, _fire]:
		e.velocity_override = v
	model.prop_rps = 0.0 if damage.engine_seized else 40.0 * clampf(0.3 + 0.7 * flight.throttle * damage.engine_power, 0.0, 1.0)
	if _engine_sound != null:
		var p: float = flight.throttle * damage.engine_power
		_engine_sound.pitch_scale = 0.9 + 0.45 * p
		_engine_sound.volume_db = -30.0 if damage.engine_seized else linear_to_db(0.3 + 0.7 * p)


## Skutki uszkodzeń dla lotu, pilota i efektów.
func _apply_damage_state() -> void:
	flight.power_factor = damage.engine_power
	_smoke.intensity = clampf((1.0 - damage.engine_power) * 1.5, 0.0, 1.0) if not damage.engine_seized else 0.3
	_oil.intensity = damage.oil_leak
	_coolant.intensity = damage.coolant_leak
	_fuel.intensity = damage.fuel_leak if not damage.fuel_fire else 0.0
	_fire.intensity = 1.0 if damage.engine_fire or damage.fuel_fire else 0.0
	if damage.fuel_fire:
		_fire.position = data.fx_points[&"tank"]
	for e: Dictionary in damage.take_events():
		_on_damage_event(e)
	if not out_of_fight and (damage.fate == FighterDamage.Fate.DOOMED or damage.engine_power < 0.5 or damage.coolant_leak > 0.3 or damage.pilot_wounded):
		out_of_fight = true
		pilot.retreat()
	if damage.fate == FighterDamage.Fate.DOOMED and flight.controlled:
		flight.controlled = false
		flight.spin_rate = (2.5 + _rng.randf() * 2.0) * (float(damage.wing_lost) if damage.wing_lost != 0 else (1.0 if _rng.randf() < 0.5 else -1.0))
		if damage.wing_lost == 0 and not damage.tail_lost:
			flight.spin_rate *= 0.3  # pilot zabity / pożar: spirala, nie korkociąg


func _on_damage_event(e: Dictionary) -> void:
	var fw: FxWorld = FxWorld.of(self)
	match String(e["type"]):
		"wing_lost":
			_hide_parts("Skrzydlo_1" if int(e["side"]) < 0 else "Skrzydlo_-1")
			if fw != null:
				fw.debris(to_global(e["pos"]), flight.velocity, global_basis.x * float(e["side"]), 30)
		"tail_lost":
			_hide_parts("Statecznik")
			if fw != null:
				fw.debris(to_global(e["pos"]), flight.velocity, Vector3.UP, 24)


func _hide_parts(prefix: String) -> void:
	for mi: MeshInstance3D in model.meshes():
		if String(mi.name).begins_with(prefix):
			mi.visible = false


## Trafienie pociskiem (z CombatHits): `o`/`dir` w układzie myśliwca.
func take_round(o: Vector3, dir: Vector3, energy_j: float, caliber_m: float, he_kg: float, incendiary: bool) -> PackedStringArray:
	var rng: RandomNumberGenerator = RandomNumberGenerator.new()
	rng.seed = _rng.randi()
	var touched: PackedStringArray = damage.apply_round(o, dir, energy_j, caliber_m, he_kg, incendiary, rng)
	if not touched.is_empty():
		var fw: FxWorld = FxWorld.of(self)
		if fw != null:
			var t0: float = damage.first_contact(o, dir, 20.0)
			var p: Vector3 = o + dir * maxf(t0, 0.0)
			fw.hit_sparks(to_global(p), -(global_basis * dir), flight.velocity)
	return touched


func _explode() -> void:
	var fw: FxWorld = FxWorld.of(self)
	if fw != null:
		fw.air_explosion(global_position, flight.velocity, 0.45)
	_finish(&"exploded")


func _crash() -> void:
	var fw: FxWorld = FxWorld.of(self)
	if fw != null:
		fw.bomb_explosion(global_position, 0.35)
	_finish(&"crashed")


func _finish(how: StringName) -> void:
	_dead = true
	destroyed.emit(self, how)
	CombatHits.of(self).unregister(self)
	queue_free()


func is_dead() -> bool:
	return _dead
