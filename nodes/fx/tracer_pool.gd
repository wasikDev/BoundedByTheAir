## Pula pocisków karabinowych w powietrzu: balistyka każdego naboju
## (RoundBallistics), rysowane są tylko smugacze (co N-ty nabój w taśmie,
## dopóki świeci). Węzeł jest dzieckiem WorldOrigin, więc pozycje
## w jego układzie same przesuwają się z floating origin.
##
## Hak na trafienia: `hit_test(from, to, round, owner_id) -> bool` wołany dla
## każdego odcinka lotu; true = pocisk zatrzymany (trafił). `owner_id` =
## kto strzelał (instance id samolotu), żeby własne pociski nie trafiały
## strzelającego tuż przy lufie (CombatHits).
class_name TracerPool
extends Node3D

signal round_impact(position: Vector3, velocity: Vector3, round_type: StringName)

const MAX_ROUNDS: int = 4096
const MAX_TRACERS: int = 1024
## Po tym czasie pocisk jest usuwany (i tak spadł poniżej skuteczności).
const MAX_AGE_S: float = 6.0
## Długość smugi jako "rozmycie ruchu" / bezwładność oka [s lotu] (~50 m).
const STREAK_TIME_S: float = 0.06

var hit_test: Callable
## Wysokość terenu w świecie [m] (zderzenie z ziemią).
var ground_altitude_m: float = 0.0
var world_origin: WorldOrigin
## Gęstość powietrza do oporu (ustawiana przez FxWorld z atmosfery).
var air_density: Callable = func(alt_m: float) -> float: return ISA.density(maxf(alt_m, 0.0))
var wind: Vector3 = Vector3.ZERO

var _pos: PackedVector3Array = PackedVector3Array()
var _vel: PackedVector3Array = PackedVector3Array()
var _age: PackedFloat32Array = PackedFloat32Array()
var _burn: PackedFloat32Array = PackedFloat32Array()
var _type: Array[RoundBallistics.RoundType] = []
## Prędkość strzelającego w chwili strzału: smugę rysuje się względem niego
## (tak ją widzi strzelec w lecącym samolocie). Bez tego ogon smugi sięgał
## do punktu strzału w powietrzu, który samolot już minął: przy karabinach
## w przód smuga zaczynała się przy kamerze gracza, nie przy lufie.
var _carrier: PackedVector3Array = PackedVector3Array()
var _owner: PackedInt64Array = PackedInt64Array()
var _mm: MultiMesh
var _mmi: MultiMeshInstance3D
var fired_total: int = 0

static var _shader: Shader


func _ready() -> void:
	_mm = MultiMesh.new()
	_mm.transform_format = MultiMesh.TRANSFORM_3D
	_mm.use_colors = true
	_mm.use_custom_data = true
	var q: QuadMesh = QuadMesh.new()
	q.size = Vector2.ONE
	_mm.mesh = q
	_mm.instance_count = MAX_TRACERS
	_mm.visible_instance_count = 0
	_mmi = MultiMeshInstance3D.new()
	_mmi.name = "Tracers"
	_mmi.multimesh = _mm
	_mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_mmi.custom_aabb = AABB(Vector3.ONE * -20000.0, Vector3.ONE * 40000.0)
	if _shader == null:
		_shader = load("res://nodes/fx/fx_tracer.gdshader") as Shader
	var mat: ShaderMaterial = ShaderMaterial.new()
	mat.shader = _shader
	_mmi.material_override = mat
	add_child(_mmi)


func count() -> int:
	return _pos.size()


## Wystrzał: pozycja i prędkość w świecie sceny (global).
## `carrier`: prędkość strzelającego (samolotu) w świecie.
func fire(global_pos: Vector3, velocity: Vector3, t: RoundBallistics.RoundType, tracer: bool,
		carrier: Vector3 = Vector3.ZERO, owner_id: int = 0) -> void:
	if _pos.size() >= MAX_ROUNDS:
		_remove(0)
	_owner.append(owner_id)
	_pos.append(to_local(global_pos))
	_vel.append(velocity)
	_carrier.append(carrier)
	_age.append(0.0)
	_burn.append(t.tracer_burn_s if tracer else 0.0)
	_type.append(t)
	fired_total += 1


func _physics_process(dt: float) -> void:
	step(dt)


func step(dt: float) -> void:
	var base_alt: float = world_origin.origin.y + position.y if world_origin != null else position.y
	if _pos.is_empty():
		return
	# Gęstość raz na krok (pociski lecą najwyżej ~1–2 km w pionie: <15% różnicy).
	var rho: float = float(air_density.call(base_alt))
	var i: int = 0
	while i < _pos.size():
		var p: Vector3 = _pos[i]
		var v: Vector3 = _vel[i]
		var t: RoundBallistics.RoundType = _type[i]
		v = RoundBallistics.step_velocity(v, wind, rho, t.drag_k, dt)
		var np: Vector3 = p + v * dt
		var age: float = _age[i] + dt
		var stop: bool = age > MAX_AGE_S
		if not stop and base_alt + np.y <= ground_altitude_m:
			round_impact.emit(to_global(np), v, t.name)
			stop = true
		if not stop and hit_test.is_valid() and bool(hit_test.call(to_global(p), to_global(np), t, _owner[i])):
			round_impact.emit(to_global(np), v, t.name)
			stop = true
		if stop:
			_remove(i)
			continue
		_pos[i] = np
		_vel[i] = v
		_age[i] = age
		i += 1


func _process(_dt: float) -> void:
	_draw()


func _draw() -> void:
	var n: int = 0
	for i: int in _pos.size():
		var burn: float = _burn[i]
		var age: float = _age[i]
		if burn <= 0.0 or age > burn or n >= MAX_TRACERS:
			continue
		var v: Vector3 = _relative_velocity(i)
		var speed: float = v.length()
		if speed < 1.0:
			continue
		# Zapłon smugacza po ~0.05 s (kilkadziesiąt metrów od lufy), wygasanie na końcu.
		var ignite: float = clampf(age / 0.05, 0.0, 1.0)
		var fade: float = clampf((burn - age) / 0.3, 0.0, 1.0)
		var streak: float = minf(speed * STREAK_TIME_S, speed * age)
		_mm.set_instance_transform(n, Transform3D(Basis.IDENTITY, _pos[i]))
		_mm.set_instance_custom_data(n, Color(v.x / speed, v.y / speed, v.z / speed, streak))
		_mm.set_instance_color(n, Color(1, 1, 1, ignite * fade))
		n += 1
	_mm.visible_instance_count = n


## Prędkość pocisku względem strzelającego (kierunek i długość smugi).
func _relative_velocity(i: int) -> Vector3:
	return _vel[i] - _carrier[i]


## Ogon smugi pocisku `i` (układ globalny): tam rysunek się zaczyna.
func streak_tail(i: int) -> Vector3:
	var v: Vector3 = _relative_velocity(i)
	var speed: float = v.length()
	if speed < 1.0:
		return to_global(_pos[i])
	var streak: float = minf(speed * STREAK_TIME_S, speed * _age[i])
	return to_global(_pos[i] - v / speed * streak)


func _remove(i: int) -> void:
	var last: int = _pos.size() - 1
	if i != last:
		_pos[i] = _pos[last]
		_vel[i] = _vel[last]
		_age[i] = _age[last]
		_burn[i] = _burn[last]
		_type[i] = _type[last]
		_carrier[i] = _carrier[last]
		_owner[i] = _owner[last]
	_pos.resize(last)
	_owner.resize(last)
	_carrier.resize(last)
	_vel.resize(last)
	_age.resize(last)
	_burn.resize(last)
	_type.resize(last)


func visible_tracers() -> int:
	return _mm.visible_instance_count if _mm != null else 0
