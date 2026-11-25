## Efekty w świecie (poza samolotem): pula smugaczy, jednorazowe wybuchy
## (flak, bomby, eksplozje w powietrzu, iskry trafień) i globalne
## parametry shaderów (wiatr, przesunięcia floating origin).
## Jeden na scenę, dziecko WorldOrigin: `FxWorld.of(node)` znajduje albo
## tworzy go dla dowolnego węzła w drzewie.
class_name FxWorld
extends Node3D

signal flak_detonated(global_pos: Vector3, scale: float)
## Wstrząs (kamera drży): siła u źródła, maleje z odległością (PlayerCrewController).
signal shake(global_pos: Vector3, strength: float)
## Wybuch dla dźwięku (nodes/audio/world_audio.gd): &"flak", &"bomb", &"air".
signal explosion(global_pos: Vector3, kind: StringName, scale: float)

## Pożary na ziemi po bombach: szansa i czas palenia [s].
var ground_fire_chance: float = 0.5
var ground_fire_time_s: float = 90.0
## Ruchome efekty (rakiety sygnałowe, bomby dymne): [węzeł, prędkość, czas, czas palenia, emiter, opór].
var _movers: Array = []
## Pył od pocisków w ziemi: ostatni czas (ograniczenie liczby efektów).
var _last_dust_t: float = -1.0
var _time: float = 0.0

var world_origin: WorldOrigin
var tracers: TracerPool
var _epoch: float = 0.0
## Aktywne efekty jednorazowe: [Node3D, czas do usunięcia].
var _oneshots: Array = []


static func of(n: Node) -> FxWorld:
	var o: WorldOrigin = null
	var p: Node = n
	while p != null:
		if p is WorldOrigin:
			o = p as WorldOrigin
			break
		p = p.get_parent()
	if o == null:
		return null
	var fw: FxWorld = o.get_node_or_null(^"FxWorld") as FxWorld
	if fw == null:
		fw = FxWorld.new()
		fw.name = "FxWorld"
		fw.world_origin = o
		o.add_child(fw)
	return fw


func _ready() -> void:
	if world_origin == null:
		world_origin = get_parent() as WorldOrigin
	if world_origin != null and not world_origin.origin_shifted.is_connected(_on_origin_shifted):
		world_origin.origin_shifted.connect(_on_origin_shifted)
	tracers = TracerPool.new()
	tracers.name = "Tracers"
	tracers.world_origin = world_origin
	add_child(tracers)
	tracers.round_impact.connect(_on_round_impact)
	_set_global(&"fx_origin_epoch", 0.0)
	_set_global(&"fx_origin_shift", Vector3.ZERO)


func set_wind(w: Vector3) -> void:
	tracers.wind = w
	_set_global(&"fx_wind", w)


func _on_origin_shifted(offset: DVec3) -> void:
	_epoch += 1.0
	_set_global(&"fx_origin_shift", Vector3(offset.x, offset.y, offset.z))
	_set_global(&"fx_origin_epoch", _epoch)


static func _set_global(n: StringName, v: Variant) -> void:
	# Bez renderera (testy headless) parametry globalne też istnieją w projekcie.
	RenderingServer.global_shader_parameter_set(n, v)


func _process(dt: float) -> void:
	_time += dt
	_step_movers(dt)
	for i: int in range(_oneshots.size() - 1, -1, -1):
		var e: Array = _oneshots[i]
		e[1] = float(e[1]) - dt
		if float(e[1]) <= 0.0:
			var node: Node3D = e[0]
			if is_instance_valid(node):
				node.queue_free()
			_oneshots.remove_at(i)


func active_oneshots() -> int:
	return _oneshots.size()


# ------------------------------------------------------------- wybuchy

## Wybuch pocisku przeciwlotniczego (8,8 cm Flak 36/37; scale 1.3 ≈ 10,5 cm,
## 1.6 ≈ 12,8 cm): czerwonopomarańczowy błysk, odłamki, a potem gęsty czarny
## kłąb ok. 15–20 m, który wisi w powietrzu i powoli szarzeje.
func flak_burst(global_pos: Vector3, scale: float = 1.0) -> Node3D:
	var root: Node3D = _root("FlakBurst", global_pos)
	_add_flash(root, 9.0 * scale, Color(1.0, 0.45, 0.15), 14.0, 0.14)
	_add_light(root, Color(1.0, 0.5, 0.2), 90.0 * scale, 14.0, 0.18)
	var core: FxPreset = FxPreset.flame(2.2 * scale)
	core.id = &"core"
	_explosive(core, 28, 0.5, 30.0 * scale, 1.0, 7.0)
	core.size_end = 7.0 * scale
	_emit(root, core)
	var puff: FxPreset = _puff_preset(scale)
	_emit(root, puff)
	# Gęste jądro kłębu (zwarta, prawie czarna kula w środku).
	var inner: FxPreset = _puff_preset(scale)
	inner.id = &"puff_core"
	inner.rate = 14
	inner.emit_speed = 4.0 * scale
	inner.size_start = 6.0 * scale
	inner.size_end = 11.0 * scale
	_emit(root, inner)
	var frag: FxPreset = _sparks(70, 260.0, 0.3, 0.18)
	frag.gradient = FxPreset._grad([[0.0, Color(4, 2, 0.8, 1)], [1.0, Color(1.5, 0.4, 0.1, 0)]])
	_emit(root, frag)
	_track(root, puff.lifetime + 1.0)
	flak_detonated.emit(global_pos, scale)
	explosion.emit(global_pos, &"flak", scale)
	shake.emit(global_pos, 1.0 * scale)
	return root


## Bomba burząca 500 lb (AN-M43/M64) na ziemi: błysk, kula ognia, fala
## kurzu po ziemi, wyrzucona ziemia i słup pyłu i dymu (~60 m, długo wisi).
func bomb_explosion(global_pos: Vector3, scale: float = 1.0) -> Node3D:
	var root: Node3D = _root("BombExplosion", global_pos)
	_add_flash(root, 40.0 * scale, Color(1.0, 0.6, 0.25), 10.0, 0.25)
	_add_light(root, Color(1.0, 0.55, 0.2), 400.0 * scale, 20.0, 0.35)
	var fire: FxPreset = FxPreset.flame(6.0 * scale)
	fire.id = &"fireball"
	_explosive(fire, 45, 1.0, 40.0 * scale, 0.6, 3.0)
	fire.emit_dir = Vector3.UP
	fire.emit_spread = 0.8
	fire.buoyancy = 12.0
	fire.size_end = 22.0 * scale
	_emit(root, fire)
	var dust: FxPreset = FxPreset.grey_smoke(1.0)
	dust.id = &"dust_column"
	_explosive(dust, 120, 45.0, 70.0 * scale, 0.35, 0.8)
	dust.emit_dir = Vector3.UP
	dust.emit_spread = 0.35
	dust.emit_speed_random = 0.6
	dust.buoyancy = 3.0
	dust.turbulence = 2.0
	dust.size_start = 16.0 * scale
	dust.size_end = 90.0 * scale
	dust.size_curve = 0.35
	dust.gradient = FxPreset._grad([
		[0.0, Color(0.16, 0.13, 0.1, 0.0)], [0.01, Color(0.15, 0.12, 0.09, 0.97)],
		[0.3, Color(0.22, 0.19, 0.16, 0.8)], [0.7, Color(0.35, 0.33, 0.3, 0.4)],
		[1.0, Color(0.45, 0.43, 0.4, 0.0)]])
	_emit(root, dust)
	var skirt: FxPreset = dust.duplicate_preset()
	skirt.id = &"base_surge"
	skirt.rate = 40.0
	skirt.lifetime = 20.0
	skirt.emit_dir = Vector3.UP
	# Prawie poziomo: fala pyłu rozchodzi się po ziemi.
	skirt.emit_spread = 6.0
	skirt.emit_speed = 45.0 * scale
	skirt.drag = 1.6
	skirt.buoyancy = 0.2
	skirt.size_start = 8.0 * scale
	skirt.size_end = 40.0 * scale
	_emit(root, skirt)
	var clods: FxPreset = FxPreset.oil_spray(1.0)
	clods.id = &"debris"
	_explosive(clods, 90, 5.0, 60.0 * scale, 0.7, 0.25)
	clods.emit_dir = Vector3.UP
	clods.emit_spread = 0.7
	clods.gravity = 9.81
	clods.size_start = 0.9 * scale
	clods.size_end = 0.6 * scale
	clods.gradient = FxPreset._grad([[0.0, Color(0.12, 0.1, 0.08, 1)], [0.85, Color(0.15, 0.12, 0.09, 1)], [1.0, Color(0.15, 0.12, 0.09, 0)]])
	_emit(root, clods)
	_add_ring(root, 140.0 * scale, 0.9)
	# Część trafień wznieca pożar: ogień przy ziemi i słup czarnego dymu.
	var ttl: float = dust.lifetime + 1.0
	if randf() < ground_fire_chance:
		_ground_fire(root, scale)
		ttl = maxf(ttl, ground_fire_time_s + 40.0)
	_track(root, ttl)
	shake.emit(global_pos, 2.5 * scale)
	explosion.emit(global_pos, &"bomb", scale)
	return root


func _ground_fire(root: Node3D, scale: float) -> void:
	var f: FxPreset = FxPreset.flame(3.0 * scale)
	f.id = &"ground_fire"
	f.emit_dir = Vector3.UP
	f.emit_speed = 3.0
	f.emit_radius = 6.0 * scale
	f.drag = 2.0
	f.buoyancy = 8.0
	f.rate = 60.0
	f.lifetime = 1.2
	f.size_end = 9.0 * scale
	var fire: FxEmitter = _emit(root, f)
	var sm: FxPreset = FxPreset.black_smoke(4.0 * scale)
	sm.id = &"ground_smoke"
	sm.emit_dir = Vector3.UP
	sm.emit_speed = 6.0
	sm.emit_radius = 5.0 * scale
	sm.rate = 25.0
	sm.lifetime = 40.0
	sm.drag = 0.6
	sm.buoyancy = 2.5
	sm.turbulence = 1.5
	sm.size_start = 6.0 * scale
	sm.size_end = 60.0 * scale
	var smoke: FxEmitter = _emit(root, sm)
	var l: OmniLight3D = OmniLight3D.new()
	l.light_color = Color(1.0, 0.5, 0.2)
	l.omni_range = 60.0 * scale
	l.light_energy = 4.0
	root.add_child(l)
	var tw: Tween = root.create_tween()
	tw.tween_interval(ground_fire_time_s * randf_range(0.5, 1.0))
	tw.tween_callback(func() -> void:
		fire.emitting = false
		smoke.emitting = false
		l.visible = false)


## Eksplozja samolotu w powietrzu (wybuch zbiorników, bomb): kula ognia,
## płonące szczątki spadające łukami i czarny dym. `velocity` = prędkość
## samolotu w chwili wybuchu (szczątki lecą dalej z jego pędem).
func air_explosion(global_pos: Vector3, velocity: Vector3 = Vector3.ZERO, scale: float = 1.0) -> Node3D:
	var root: Node3D = _root("AirExplosion", global_pos)
	_add_flash(root, 30.0 * scale, Color(1.0, 0.55, 0.2), 12.0, 0.3)
	_add_light(root, Color(1.0, 0.5, 0.2), 300.0 * scale, 18.0, 0.5)
	var ball: FxPreset = FxPreset.flame(8.0 * scale)
	ball.id = &"fireball"
	_explosive(ball, 60, 1.6, 30.0 * scale, 1.0, 1.8)
	ball.size_end = 26.0 * scale
	_emit(root, ball, velocity * 0.5)
	var smoke: FxPreset = FxPreset.black_smoke(3.0 * scale)
	smoke.id = &"smoke"
	_explosive(smoke, 50, 25.0, 22.0 * scale, 1.0, 1.5)
	smoke.size_end = 35.0 * scale
	_emit(root, smoke, velocity * 0.3)
	var burning: FxPreset = FxPreset.flame(1.0)
	burning.id = &"burning_debris"
	_explosive(burning, 40, 6.0, 45.0 * scale, 1.0, 0.15)
	burning.gravity = 9.81
	burning.buoyancy = 0.0
	burning.size_start = 1.4
	burning.size_end = 0.8
	burning.gradient = FxPreset._grad([[0.0, Color(4, 2, 0.6, 1)], [0.7, Color(2, 0.6, 0.1, 0.8)], [1.0, Color(0.3, 0.1, 0.05, 0)]])
	_emit(root, burning, velocity)
	_track(root, smoke.lifetime + 1.0)
	shake.emit(global_pos, 3.0 * scale)
	explosion.emit(global_pos, &"air", scale)
	debris(global_pos, velocity, Vector3.UP, 40)
	return root


## Iskry trafienia pocisku w poszycie (`normal` na zewnątrz, w świecie);
## `velocity` = prędkość poszycia (samolot), iskry lecą z nią i zostają w tyle.
func hit_sparks(global_pos: Vector3, normal: Vector3, velocity: Vector3 = Vector3.ZERO) -> Node3D:
	var root: Node3D = _root("HitSparks", global_pos)
	if normal.length_squared() > 0.01:
		var n: Vector3 = normal.normalized()
		root.basis = Basis.looking_at(n, Vector3.UP if absf(n.y) < 0.95 else Vector3.RIGHT)
	_add_flash(root, 0.6, Color(1.0, 0.8, 0.5), 10.0, 0.05)
	var sp: FxPreset = _sparks(24, 22.0, 0.35, 0.06)
	sp.emit_spread = 0.9
	sp.gravity = 9.81
	sp.drag = 2.0
	_emit(root, sp, velocity)
	var chips: FxPreset = FxPreset.grey_smoke(0.15)
	chips.id = &"chips"
	_explosive(chips, 8, 1.2, 4.0, 0.6, 3.0)
	_emit(root, chips, velocity)
	_track(root, 2.5)
	return root


## Kawałki poszycia odrywające się przy trafieniu (koziołkują, spadają).
func debris(global_pos: Vector3, velocity: Vector3, normal: Vector3, count: int = 14) -> Node3D:
	var root: Node3D = _root("Debris", global_pos)
	if normal.length_squared() > 0.01:
		var n: Vector3 = normal.normalized()
		root.basis = Basis.looking_at(n, Vector3.UP if absf(n.y) < 0.95 else Vector3.RIGHT)
	var p: FxPreset = FxPreset.skin_debris(count)
	_emit(root, p, velocity)
	_track(root, p.lifetime + 0.5)
	return root


## Paczka folii Window: chmura pasków (wiruje, błyska w słońcu, opada).
func chaff(global_pos: Vector3, velocity: Vector3 = Vector3.ZERO) -> Node3D:
	var root: Node3D = _root("Chaff", global_pos)
	var p: FxPreset = FxPreset.chaff()
	_emit(root, p, velocity)
	_track(root, p.lifetime + 0.5)
	return root


## Dym opon przy przyziemieniu.
func tire_smoke(global_pos: Vector3, velocity: Vector3 = Vector3.ZERO) -> Node3D:
	var root: Node3D = _root("TireSmoke", global_pos)
	var p: FxPreset = FxPreset.tire_smoke()
	_emit(root, p, velocity)
	_track(root, p.lifetime + 0.5)
	return root


## Rakieta sygnałowa (pistolet Very AN-M8): jasna gwiazda ~6 s, światło,
## cienka smuga dymu; leci łukiem i spada.
func signal_flare(global_pos: Vector3, velocity: Vector3, color: Color = Color(1.0, 0.15, 0.1)) -> Node3D:
	var root: Node3D = _root("SignalFlare", global_pos)
	var mi: MeshInstance3D = MeshInstance3D.new()
	var q: QuadMesh = QuadMesh.new()
	q.size = Vector2.ONE * 1.6
	mi.mesh = q
	mi.material_override = flash_material(FxTextures.spark(), color.lerp(Color.WHITE, 0.25), 14.0, true)
	root.add_child(mi)
	var l: OmniLight3D = OmniLight3D.new()
	l.light_color = color
	l.omni_range = 40.0
	l.light_energy = 3.0
	root.add_child(l)
	var tp: FxPreset = FxPreset.grey_smoke(0.25)
	tp.id = &"flare_trail"
	tp.rate = 60.0
	tp.lifetime = 5.0
	tp.emit_speed = 0.5
	tp.size_start = 0.2
	tp.size_end = 2.5
	var trail: FxEmitter = _emit(root, tp, velocity)
	_movers.append([root, velocity, 0.0, 6.5, trail, 0.08, [mi, l]])
	_track(root, 13.0)
	return root


## Bomba dymna znacznikowa: spada i ciągnie gęstą, kolorową smugę dymu
## (czerwoną, żółtą, zieloną), która długo wisi w powietrzu.
func sky_marker(global_pos: Vector3, velocity: Vector3, color: Color = Color(0.9, 0.15, 0.1)) -> Node3D:
	var root: Node3D = _root("SkyMarker", global_pos)
	var p: FxPreset = FxPreset.grey_smoke(1.0)
	p.id = &"marker_smoke"
	p.lit = true
	p.rate = 40.0
	p.lifetime = 60.0
	p.emit_speed = 2.0
	p.drag = 1.5
	p.buoyancy = 0.05
	p.turbulence = 0.5
	p.size_start = 1.0
	p.size_end = 14.0
	p.size_curve = 0.5
	p.gradient = FxPreset._grad([[0.0, Color(color, 0.0)], [0.01, Color(color, 0.9)],
		[0.5, Color(color.lerp(Color(0.8, 0.8, 0.8), 0.3), 0.55)], [1.0, Color(color.lerp(Color(0.85, 0.85, 0.85), 0.6), 0.0)]])
	var trail: FxEmitter = _emit(root, p, velocity)
	_movers.append([root, velocity, 0.0, 30.0, trail, 0.02, []])
	_track(root, 95.0)
	return root


func movers() -> int:
	return _movers.size()


func _step_movers(dt: float) -> void:
	for i: int in range(_movers.size() - 1, -1, -1):
		var m: Array = _movers[i]
		var node: Node3D = m[0]
		if not is_instance_valid(node):
			_movers.remove_at(i)
			continue
		var v: Vector3 = m[1]
		v += (Vector3(0, -9.81, 0) - v * v.length() * float(m[5]) * 0.01) * dt
		node.global_position += v * dt
		m[1] = v
		m[2] = float(m[2]) + dt
		var trail: FxEmitter = m[4]
		trail.velocity_override = v
		var alt: float = world_origin.to_world(node.position).y if world_origin != null else 1.0
		if float(m[2]) > float(m[3]) or alt <= 0.0:
			trail.emitting = false
			for n: Node in m[6]:
				(n as Node3D).visible = false
			_movers.remove_at(i)


## Pył i iskry, gdzie pocisk uderzył w ziemię (ostrzał z małej wysokości, pas).
func _on_round_impact(global_pos: Vector3, velocity: Vector3, _round: StringName) -> void:
	if world_origin != null and world_origin.to_world(global_pos).y > tracers.ground_altitude_m + 1.0:
		return
	if _time - _last_dust_t < 0.04:
		return
	_last_dust_t = _time
	var root: Node3D = _root("GroundHit", global_pos)
	var p: FxPreset = FxPreset.grey_smoke(0.3)
	p.id = &"ground_hit"
	_explosive(p, 10, 2.0, 8.0, 0.5, 2.5)
	p.emit_dir = Vector3.UP
	p.emit_spread = 0.6
	p.size_start = 0.3
	p.size_end = 2.0
	p.gradient = FxPreset._grad([[0.0, Color(0.45, 0.4, 0.33, 0.0)], [0.05, Color(0.45, 0.4, 0.33, 0.7)], [1.0, Color(0.5, 0.47, 0.42, 0.0)]])
	_emit(root, p)
	_track(root, 2.5)


# ------------------------------------------------------------- pomocnicze

static func _puff_preset(scale: float) -> FxPreset:
	var p: FxPreset = FxPreset.black_smoke(1.0)
	p.id = &"puff"
	_explosive(p, 40, 32.0, 11.0 * scale, 1.0, 1.6)
	p.lit = true
	p.buoyancy = 0.05
	p.turbulence = 0.4
	p.spin = 0.15
	p.size_start = 5.0 * scale
	p.size_end = 15.0 * scale
	p.size_curve = 0.3
	p.life_random = 0.25
	p.gradient = FxPreset._grad([
		[0.0, Color(0.05, 0.04, 0.035, 0.0)], [0.004, Color(0.05, 0.04, 0.035, 0.97)],
		[0.25, Color(0.09, 0.085, 0.08, 0.85)], [0.7, Color(0.2, 0.2, 0.2, 0.4)],
		[1.0, Color(0.32, 0.32, 0.33, 0.0)]])
	return p


static func _sparks(count: int, speed: float, life: float, size: float) -> FxPreset:
	var p: FxPreset = FxPreset.new()
	p.id = &"sparks"
	_explosive(p, count, life, speed, 1.0, 1.0)
	p.emit_speed_random = 0.5
	p.blend = FxPreset.Blend.ADD
	p.texture = &"spark"
	p.size_start = size
	p.size_end = size * 0.5
	p.size_random = 0.4
	p.gradient = FxPreset._grad([[0.0, Color(5, 3.5, 1.5, 1)], [1.0, Color(2, 0.6, 0.1, 0)]])
	return p


## Zamienia zestaw w jednorazowy wyrzut `count` cząstek naraz.
static func _explosive(p: FxPreset, count: int, life: float, speed: float, spread: float, p_drag: float) -> void:
	p.one_shot = true
	p.explosiveness = 0.97
	p.rate = count
	p.lifetime = life
	p.emit_speed = speed
	p.emit_spread = spread * 4.0
	p.emit_dir = Vector3.FORWARD
	p.drag = p_drag
	p.inherit_velocity = 1.0


func _root(n: String, global_pos: Vector3) -> Node3D:
	var root: Node3D = Node3D.new()
	root.name = n
	add_child(root)
	root.global_position = global_pos
	return root


func _emit(root: Node3D, p: FxPreset, velocity: Vector3 = Vector3.ZERO) -> FxEmitter:
	var e: FxEmitter = FxEmitter.create(p, 1.0)
	e.velocity_override = velocity
	root.add_child(e)
	e.emitting = true
	return e


func _track(root: Node3D, ttl: float) -> void:
	_oneshots.append([root, ttl])


static var _flash_shader: Shader


static func flash_material(shape: Texture2D, color: Color, energy: float, billboard: bool) -> ShaderMaterial:
	if _flash_shader == null:
		_flash_shader = load("res://nodes/fx/fx_flash.gdshader") as Shader
	var m: ShaderMaterial = ShaderMaterial.new()
	m.shader = _flash_shader
	m.set_shader_parameter(&"shape", shape)
	m.set_shader_parameter(&"color", color)
	m.set_shader_parameter(&"energy", energy)
	m.set_shader_parameter(&"billboard", 1.0 if billboard else 0.0)
	return m


func _add_flash(root: Node3D, size: float, color: Color, energy: float, duration: float) -> void:
	var mi: MeshInstance3D = MeshInstance3D.new()
	mi.name = "Flash"
	var q: QuadMesh = QuadMesh.new()
	q.size = Vector2.ONE * size
	mi.mesh = q
	var m: ShaderMaterial = flash_material(FxTextures.star(), color, energy, true)
	mi.material_override = m
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	root.add_child(mi)
	var tw: Tween = mi.create_tween()
	tw.tween_method(func(a: float) -> void: m.set_shader_parameter(&"alpha", a), 1.0, 0.0, duration)
	tw.tween_callback(mi.queue_free)


func _add_light(root: Node3D, color: Color, light_range: float, energy: float, duration: float) -> void:
	var l: OmniLight3D = OmniLight3D.new()
	l.name = "Light"
	l.light_color = color
	l.omni_range = light_range
	l.light_energy = energy
	l.shadow_enabled = false
	root.add_child(l)
	var tw: Tween = l.create_tween()
	tw.tween_property(l, "light_energy", 0.0, duration).set_ease(Tween.EASE_OUT)
	tw.tween_callback(l.queue_free)


func _add_ring(root: Node3D, radius: float, duration: float) -> void:
	var mi: MeshInstance3D = MeshInstance3D.new()
	mi.name = "ShockRing"
	var q: QuadMesh = QuadMesh.new()
	q.size = Vector2.ONE * 2.0
	q.orientation = PlaneMesh.FACE_Y
	mi.mesh = q
	mi.position.y = 0.5
	var m: ShaderMaterial = flash_material(FxTextures.ring(), Color(0.75, 0.68, 0.58), 0.35, false)
	mi.material_override = m
	root.add_child(mi)
	mi.scale = Vector3.ONE * 2.0
	var tw: Tween = mi.create_tween()
	tw.set_parallel(true)
	tw.tween_property(mi, "scale", Vector3.ONE * radius, duration).set_ease(Tween.EASE_OUT).set_trans(Tween.TRANS_CUBIC)
	tw.tween_method(func(a: float) -> void: m.set_shader_parameter(&"alpha", a), 1.0, 0.0, duration)
	tw.chain().tween_callback(mi.queue_free)
