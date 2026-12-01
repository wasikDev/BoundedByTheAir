## Ogień przeciwlotniczy na samolot `target`: salwy baterii (4–8 pocisków
## naraz) w punkt przewidywanego położenia celu z błędem celowania baterii
## i rozrzutem pocisków ("predicted concentration" opisywany w raportach
## 8. AF). Efekt i zdarzenie `burst`; z `real_damage` odłamki idą przez
## model uszkodzeń płatowca (AirframeDamage.apply_hit, też trafienia w załogę).
## `demo_damage` = uproszczone trafienia odłamkami do sceny testowej.
class_name FlakField
extends Node

signal burst(global_pos: Vector3, distance_m: float)

var target: AircraftNode
var enabled: bool = true
## Odstęp salw jednej baterii [s] (Flak 36: 15–20 strz/min na działo).
var salvo_interval_s: float = 4.0
var shells_per_salvo: Vector2i = Vector2i(4, 8)
## Błąd baterii (wspólny dla salwy) i rozrzut pojedynczych pocisków [m].
var battery_error_m: float = 70.0
var shell_spread_m: float = 28.0
## Czas lotu pocisku do celu (wyprzedzenie) [s]; ~15 s na 25 000 ft.
var lead_time_s: float = 2.0
## Pociski nie wybuchają jednocześnie (różne zapalniki czasowe).
var fuse_jitter_s: float = 0.6
var calibre_scale: float = 1.0
var demo_damage: bool = false
## Odłamki jako HitEvent.FRAGMENT w AirframeDamage (gdy samolot go ma).
var real_damage: bool = false
## Odłamki, które dolatują do płatowca z wybuchu na 0 m (maleje ~1/d).
var fragments_point_blank: int = 14
## Energia odłamka [J] przy wybuchu tuż obok (kilka g przy ~700 m/s).
var fragment_energy_j: Vector2 = Vector2(400.0, 2200.0)
var fragment_hits: int = 0
## Odłamki groźne do tej odległości [m] (88 mm: ~30 m, HIST-TODO).
var fragment_radius_m: float = 35.0
var rng: RandomNumberGenerator = RandomNumberGenerator.new()

var _t: float = 0.0
var _pending: Array = []


func _process(dt: float) -> void:
	if target == null or not is_instance_valid(target):
		return
	for i: int in range(_pending.size() - 1, -1, -1):
		var p: Array = _pending[i]
		p[0] = float(p[0]) - dt
		if float(p[0]) <= 0.0:
			_detonate(target.get_parent() as Node3D, p[1] as Vector3)
			_pending.remove_at(i)
	if not enabled:
		return
	_t -= dt
	if _t <= 0.0:
		_t = salvo_interval_s * rng.randf_range(0.7, 1.3)
		salvo()


## Jedna salwa w przewidywane położenie celu (współrzędne rodzica celu).
func salvo() -> void:
	var aim: Vector3 = target.position + target.fm.state.velocity * lead_time_s
	aim += _gauss3(battery_error_m)
	var n: int = rng.randi_range(shells_per_salvo.x, shells_per_salvo.y)
	for i: int in n:
		_pending.append([rng.randf() * fuse_jitter_s, aim + _gauss3(shell_spread_m)])


## Wybuch w punkcie `local_pos` (układ rodzica celu = WorldOrigin).
func _detonate(space: Node3D, local_pos: Vector3) -> void:
	var fw: FxWorld = FxWorld.of(target)
	var gp: Vector3 = space.to_global(local_pos) if space != null else local_pos
	if fw != null:
		fw.flak_burst(gp, calibre_scale * rng.randf_range(0.85, 1.15))
	var d: float = gp.distance_to(target.global_position)
	burst.emit(gp, d)
	if d >= fragment_radius_m:
		return
	if real_damage and target.fm.airframe != null:
		_fragment_hits(gp, d)
	elif demo_damage:
		_demo_hits(gp, d)


## Odłamki z punktu wybuchu w losowe punkty płatowca: tor w układzie samolotu
## przez AirframeDamage (dziury, systemy, silniki, załoga) + iskry FX.
func _fragment_hits(gp: Vector3, d: float) -> void:
	var o: Vector3 = target.to_local(gp)
	var falloff: float = clampf(1.0 - d / fragment_radius_m, 0.0, 1.0)
	var n: int = int(round(fragments_point_blank * falloff * rng.randf_range(0.6, 1.2)))
	for i: int in n:
		var p: Vector3 = _random_hull_point(o)
		var dir: Vector3 = (p - o).normalized()
		var h: HitEvent = HitEvent.make(HitEvent.Kind.FRAGMENT, o, dir, rng.randf_range(0.006, 0.015),
				rng.randf_range(fragment_energy_j.x, fragment_energy_j.y) * (0.4 + 0.6 * falloff), rng.randi())
		h.max_range_m = o.distance_to(p) + 6.0
		var zones: PackedStringArray = target.fm.airframe.apply_hit(h)
		if zones.is_empty():
			continue
		fragment_hits += 1
		if target.fx != null:
			target.fx.on_hit(p, -dir, rng.randf_range(0.2, 0.7))


## Uproszczone odłamki: iskry na poszyciu od strony wybuchu, czasem wyciek
## oleju z najbliższego silnika albo paliwa z najbliższego zbiornika.
func _demo_hits(gp: Vector3, d: float) -> void:
	var fx: AircraftFx = target.fx
	if fx == null:
		return
	var local_burst: Vector3 = target.to_local(gp)
	var hits: int = int(clampf((fragment_radius_m - d) / 4.0, 1.0, 8.0))
	for i: int in hits:
		var p: Vector3 = _random_hull_point(local_burst)
		fx.on_hit(p, (local_burst - p).normalized())
	var nearest: StringName = _nearest_anchor(fx, local_burst, ["engine_", "tank_"])
	if nearest == &"" or rng.randf() > 0.5:
		return
	var s: String = String(nearest)
	if s.begins_with("engine_"):
		var idx: int = int(s.split("_")[1]) - 1
		var e: Powerplant = target.fm.engines[idx]
		e.oil_leak_l_s = minf(e.oil_leak_l_s + rng.randf_range(0.05, 0.2), 0.6)
		if d < 12.0 and rng.randf() < 0.3:
			e.turbo_fire = true
	else:
		fx.on_leak(StringName("demo_" + s), &"fuel", rng.randf_range(0.2, 1.2), Vector3.ZERO, nearest)


func _random_hull_point(towards: Vector3) -> Vector3:
	# Kadłub ~ walec r = 1.2 m, z od -9 do 16 m; skrzydła y ~ 0, |x| < 15.
	var dir: Vector3 = towards.normalized()
	if rng.randf() < 0.4:
		return Vector3(signf(dir.x + 0.01) * rng.randf_range(2.0, 14.0), 0.2, rng.randf_range(-1.5, 2.5))
	var a: float = atan2(dir.y, dir.x) + rng.randfn(0.0, 0.6)
	return Vector3(cos(a) * 1.2, sin(a) * 1.2, clampf(towards.z + rng.randfn(0.0, 3.0), -9.0, 16.0))


func _nearest_anchor(fx: AircraftFx, p: Vector3, prefixes: Array) -> StringName:
	var best: StringName = &""
	var bd: float = INF
	for id: StringName in fx.anchors:
		var ok: bool = false
		for pre: String in prefixes:
			if String(id).begins_with(pre):
				ok = true
		if not ok:
			continue
		var d: float = (fx.anchors[id] as Transform3D).origin.distance_to(p)
		if d < bd:
			bd = d
			best = id
	return best


func _gauss3(sigma: float) -> Vector3:
	return Vector3(rng.randfn(0.0, sigma), rng.randfn(0.0, sigma * 0.7), rng.randfn(0.0, sigma))
