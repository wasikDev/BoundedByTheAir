## Emiter cząstek z zestawu FxPreset. Intensywność 0..1 zmienia liczbę
## emitowanych cząstek i ich krycie; przy 0 emiter przestaje emitować,
## a istniejące cząstki dożywają swojego czasu (smuga się nie urywa).
## Co klatkę podaje shaderowi prędkość punktu emisji w świecie, więc
## cząstki startują z prędkością samolotu i zostają w powietrzu za nim.
class_name FxEmitter
extends GPUParticles3D

var preset: FxPreset
var intensity: float = 0.0:
	set = set_intensity
var _proc: ShaderMaterial
var _prev_pos: Vector3 = Vector3.INF
var _vel: Vector3 = Vector3.ZERO
## Prędkość emitera z zewnątrz (np. samolot z FDM); NAN.x = licz z ruchu węzła.
var velocity_override: Vector3 = Vector3(NAN, 0.0, 0.0)


static func create(p: FxPreset, start_intensity: float = 1.0) -> FxEmitter:
	var e: FxEmitter = FxEmitter.new()
	e.preset = p
	e.name = String(p.id)
	e.amount = p.amount()
	e.lifetime = p.lifetime
	e.one_shot = p.one_shot
	e.explosiveness = p.explosiveness
	e.local_coords = not p.world_space
	e.fixed_fps = 0
	e.interpolate = false
	e.draw_order = GPUParticles3D.DRAW_ORDER_VIEW_DEPTH
	e.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	e._proc = p.make_process_material()
	e.process_material = e._proc
	e.draw_pass_1 = p.make_draw_mesh()
	var ext: float = p.visibility_extent()
	e.visibility_aabb = AABB(Vector3.ONE * -ext, Vector3.ONE * 2.0 * ext)
	e.intensity = start_intensity
	return e


func set_intensity(v: float) -> void:
	intensity = clampf(v, 0.0, 1.0)
	if preset == null:
		return
	if preset.one_shot:
		amount_ratio = maxf(intensity, 0.05)
	else:
		# Mniej cząstek przy słabym wycieku, ale smuga nadal ciągła.
		amount_ratio = clampf(0.25 + 0.75 * intensity, 0.0, 1.0)
		emitting = intensity > 0.001
	if _proc != null:
		var a: float = clampf(0.35 + 0.65 * intensity, 0.0, 1.0)
		_proc.set_shader_parameter(&"tint", Color(1, 1, 1, a))


## Ponowne odpalenie efektu jednorazowego (wybuch, kłąb przy rozruchu).
func burst() -> void:
	restart()
	emitting = true


func _process(dt: float) -> void:
	if not preset.world_space:
		return
	var p: Vector3 = global_position
	if not is_nan(velocity_override.x):
		_vel = velocity_override
	elif _prev_pos != Vector3.INF and dt > 0.0:
		var v: Vector3 = (p - _prev_pos) / dt
		# Przeskok floating origin (kilka km w jednej klatce) to nie prędkość.
		if v.length() < 600.0:
			_vel = _vel.lerp(v, 0.5)
	_prev_pos = p
	_proc.set_shader_parameter(&"emitter_velocity", _vel)


## Prędkość punktu emisji w świecie (dla testów i efektów pochodnych).
func emitter_velocity() -> Vector3:
	return _vel


## Czy emiter skończył (nie emituje, cząstki wygasły) i można go usunąć.
func finished(time_since_stop: float) -> bool:
	return not emitting and time_since_stop > lifetime
