## Efekty strzelania jednej lufy: błysk wylotowy (gwiazda z przodu +
## stożki z boku, losowy obrót i wielkość co strzał), światło migające
## na wnętrzu, dym prochowy zdmuchiwany strumieniem, wyrzucane łuski
## i ogniwa taśmy, a pociski (co N-ty smugacz) idą do TracerPool.
##
## Węzeł stawia się w wylocie lufy: lokalnie -Z = kierunek strzału.
## Strzela, dopóki `trigger` = true, z szybkostrzelnością typu amunicji.
## Działa dla każdej broni (karabiny B-17, działka myśliwców w M6).
class_name GunFx
extends Node3D

signal shot(global_pos: Vector3, velocity: Vector3, tracer: bool)

var round_type: RoundBallistics.RoundType = RoundBallistics.cal50()
var trigger: bool = false
## Rozrzut (odchylenie standardowe kąta) [rad]: drgania mocowania ruchomego.
var dispersion_rad: float = 0.0025
## Strona wyrzutu łusek w układzie lufy (+X = w prawo).
var eject_dir: Vector3 = Vector3(1.0, -0.6, 0.2)
## Wielkość błysku (1 = .50; .30 ~0.6; 20 mm ~1.8).
var flash_scale: float = 1.0
## Prędkość punktu w świecie: Callable(global_pos) -> Vector3; domyślnie
## z najbliższego AircraftNode (FDM), inaczej z ruchu węzła.
var carrier_velocity: Callable
var pool: TracerPool
var rounds_fired: int = 0
var rounds_left: int = -1

var _acc: float = 0.0
var _flash: Node3D
var _flash_mats: Array[ShaderMaterial] = []
var _flash_t: float = 0.0
var _light: OmniLight3D
var _smoke: FxEmitter
var _brass: FxEmitter
var _prev: Vector3 = Vector3.INF
var _vel: Vector3 = Vector3.ZERO
var _rng: RandomNumberGenerator = RandomNumberGenerator.new()

const FLASH_TIME_S: float = 0.035


func _ready() -> void:
	_rng.seed = hash(name) ^ get_instance_id()
	_build_flash()
	_light = OmniLight3D.new()
	_light.name = "MuzzleLight"
	_light.light_color = Color(1.0, 0.72, 0.4)
	_light.omni_range = 6.0 * flash_scale
	_light.light_energy = 0.0
	_light.shadow_enabled = false
	_light.position = Vector3(0, 0, -0.15)
	add_child(_light)
	_smoke = FxEmitter.create(_gun_smoke(), 0.0)
	add_child(_smoke)
	_brass = FxEmitter.create(_casings(), 0.0)
	_brass.position = Vector3(0, 0, 0.9)
	add_child(_brass)
	if pool == null:
		var fw: FxWorld = FxWorld.of(self)
		if fw != null:
			pool = fw.tracers
	if not carrier_velocity.is_valid():
		var a: AircraftNode = _find_aircraft()
		if a != null:
			carrier_velocity = a.point_velocity


func _find_aircraft() -> AircraftNode:
	var p: Node = get_parent()
	while p != null:
		if p is AircraftNode:
			return p as AircraftNode
		p = p.get_parent()
	return null


func _process(dt: float) -> void:
	var gp: Vector3 = global_position
	if _prev != Vector3.INF and dt > 0.0:
		var v: Vector3 = (gp - _prev) / dt
		if v.length() < 600.0:
			_vel = _vel.lerp(v, 0.5)
	_prev = gp
	var cv: Vector3 = carrier_velocity.call(gp) if carrier_velocity.is_valid() else _vel
	_smoke.velocity_override = cv
	_brass.velocity_override = cv
	var firing: bool = trigger and rounds_left != 0
	if firing:
		_acc += dt * round_type.cyclic_rpm / 60.0
		var n: int = int(_acc)
		_acc -= n
		for i: int in n:
			_fire_one(cv)
			if rounds_left == 0:
				break
	else:
		_acc = minf(_acc, 0.99)
	_smoke.intensity = 1.0 if firing else 0.0
	_brass.intensity = 1.0 if firing else 0.0
	_flash_t -= dt
	var on: bool = _flash_t > 0.0
	_flash.visible = on
	_light.light_energy = _rng.randf_range(2.0, 4.0) * flash_scale if on else 0.0


## Jeden strzał (wołany też bezpośrednio przez sieć: zdarzenie serii).
func fire_round(carrier: Vector3 = Vector3.ZERO) -> void:
	_fire_one(carrier)


func _fire_one(cv: Vector3) -> void:
	var b: Basis = global_basis.orthonormalized()
	var dir: Vector3 = -b.z
	dir = (dir + b.x * _rng.randfn(0.0, dispersion_rad) + b.y * _rng.randfn(0.0, dispersion_rad)).normalized()
	var v: Vector3 = RoundBallistics.launch_velocity(round_type, dir, cv)
	var tracer: bool = round_type.tracer_every <= 1 or rounds_fired % round_type.tracer_every == 0
	if pool != null:
		pool.fire(global_position, v, round_type, tracer)
	rounds_fired += 1
	if rounds_left > 0:
		rounds_left -= 1
	shot.emit(global_position, v, tracer)
	# Każdy błysk inny: obrót wokół lufy, długość, jasność.
	_flash_t = FLASH_TIME_S
	_flash.rotation.z = _rng.randf() * TAU
	var s: float = flash_scale * _rng.randf_range(0.7, 1.25)
	_flash.scale = Vector3(s, s, s * _rng.randf_range(0.8, 1.4))
	for m: ShaderMaterial in _flash_mats:
		m.set_shader_parameter(&"alpha", _rng.randf_range(0.7, 1.0))


func is_flash_visible() -> bool:
	return _flash != null and _flash.visible


func _build_flash() -> void:
	_flash = Node3D.new()
	_flash.name = "MuzzleFlash"
	_flash.visible = false
	add_child(_flash)
	var col: Color = Color(1.0, 0.68, 0.32)
	# Gwiazda z przodu (widać ją patrząc wzdłuż lufy).
	var front: MeshInstance3D = _quad(Vector2(0.5, 0.5), FxTextures.star(), col, 10.0)
	front.position = Vector3(0, 0, -0.06)
	_flash.add_child(front)
	# Dwa skrzyżowane stożki wzdłuż lufy (widok z boku).
	for k: int in 2:
		var side: MeshInstance3D = _quad(Vector2(0.8, 0.42), FxTextures.cone(), col, 8.0)
		side.basis = Basis(Vector3.FORWARD, PI * 0.5 * k) * Basis(Vector3.UP, PI * 0.5)
		side.position = Vector3(0, 0, -0.38)
		_flash.add_child(side)


func _quad(size: Vector2, tex: Texture2D, col: Color, energy: float) -> MeshInstance3D:
	var mi: MeshInstance3D = MeshInstance3D.new()
	var q: QuadMesh = QuadMesh.new()
	q.size = size
	mi.mesh = q
	var m: ShaderMaterial = FxWorld.flash_material(tex, col, energy, false)
	_flash_mats.append(m)
	mi.material_override = m
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	return mi


func _gun_smoke() -> FxPreset:
	var p: FxPreset = FxPreset.grey_smoke(0.12 * flash_scale)
	p.id = &"gun_smoke"
	p.rate = 45.0
	p.lifetime = 1.3
	p.emit_dir = Vector3.FORWARD
	p.emit_speed = 25.0
	p.emit_spread = 0.25
	p.emit_radius = 0.03
	p.drag = 5.0
	p.size_start = 0.08 * flash_scale
	p.size_end = 1.5 * flash_scale
	p.gradient = FxPreset._grad([
		[0.0, Color(0.7, 0.7, 0.68, 0.0)], [0.05, Color(0.72, 0.72, 0.7, 0.45)],
		[1.0, Color(0.8, 0.8, 0.8, 0.0)]])
	return p


## Łuski (mosiądz) i ogniwa taśmy: wypadają z boku/spodu zamka i lecą
## do tyłu w strumieniu (w B-17 częściowo zostają na podłodze: HIST-TODO).
func _casings() -> FxPreset:
	var p: FxPreset = FxPreset.new()
	p.id = &"casings"
	p.rate = round_type.cyclic_rpm / 60.0 * 2.0
	p.lifetime = 1.6
	p.emit_dir = eject_dir
	p.emit_speed = 3.0
	p.emit_spread = 0.3
	p.emit_radius = 0.02
	p.drag = 0.6
	p.gravity = 9.81
	p.spin = 20.0
	p.size_start = 0.035 * flash_scale
	p.size_end = 0.035 * flash_scale
	p.size_random = 0.2
	p.life_random = 0.2
	p.lit = true
	p.texture = &"spark"
	p.gradient = FxPreset._grad([[0.0, Color(1.2, 0.85, 0.35, 1)], [0.9, Color(1.0, 0.75, 0.3, 1)], [1.0, Color(1.0, 0.75, 0.3, 0)]])
	return p
