## Rozstrzyganie trafień pocisków z TracerPool (hak `hit_test`): każdy
## odcinek lotu pocisku jest sprawdzany względem zarejestrowanych samolotów
## (bombowce: AircraftNode z AirframeDamage, myśliwce: FighterNode).
## Własne pociski strzelającego są pomijane (owner_id).
##
## Odcinek jest liczony w układzie celu z poprawką na ruch celu w kroku
## (cel przesunął się już o v·dt), energia pocisku z prędkości względnej.
## Jeden na scenę, dziecko WorldOrigin: `CombatHits.of(node)`.
class_name CombatHits
extends Node

## Trafienie: kto oberwał, kto strzelał (instance id), strefy/cele.
signal hit(target: Node3D, owner_id: int, zones: PackedStringArray)

var fighters: Array[FighterNode] = []
var bombers: Array[AircraftNode] = []
var hits_on_fighters: int = 0
var hits_on_bombers: int = 0
var _pool: TracerPool
var _seed: int = 1


static func of(n: Node) -> CombatHits:
	var fw: FxWorld = FxWorld.of(n)
	if fw == null:
		return null
	var ch: CombatHits = fw.get_node_or_null(^"CombatHits") as CombatHits
	if ch == null:
		ch = CombatHits.new()
		ch.name = "CombatHits"
		fw.add_child(ch)
		ch._attach(fw)
	return ch


func _attach(fw: FxWorld) -> void:
	_pool = fw.tracers
	if _pool != null:
		_pool.hit_test = _hit_test


func register_fighter(f: FighterNode) -> void:
	if not fighters.has(f):
		fighters.append(f)


func register_bomber(a: AircraftNode) -> void:
	if not bombers.has(a):
		bombers.append(a)


func unregister(n: Node) -> void:
	# Tablice typowane: erase obcego typu zgłasza błąd silnika.
	if n is FighterNode:
		fighters.erase(n)
	elif n is AircraftNode:
		bombers.erase(n)


func _hit_test(from: Vector3, to: Vector3, rt: RoundBallistics.RoundType, owner_id: int) -> bool:
	var dt: float = get_physics_process_delta_time()
	for f: FighterNode in fighters:
		if not is_instance_valid(f) or f.get_instance_id() == owner_id or f.is_dead():
			continue
		if _segment_near(from, to, f.global_position, f.damage.bounding_radius() + f.flight.speed() * dt):
			if _hit_fighter(f, from, to, rt, owner_id, dt):
				return true
	for a: AircraftNode in bombers:
		if not is_instance_valid(a) or a.get_instance_id() == owner_id:
			continue
		if _segment_near(from, to, a.global_position, 22.0 + a.fm.state.velocity.length() * dt):
			if _hit_bomber(a, from, to, rt, owner_id, dt):
				return true
	return false


static func _segment_near(a: Vector3, b: Vector3, c: Vector3, r: float) -> bool:
	var ab: Vector3 = b - a
	var l2: float = ab.length_squared()
	var t: float = 0.0 if l2 < 1e-9 else clampf((c - a).dot(ab) / l2, 0.0, 1.0)
	return (a + ab * t).distance_squared_to(c) < r * r


## Odcinek w układzie celu: początek przesunięty o ruch celu w kroku.
static func _local_segment(xf: Transform3D, from: Vector3, to: Vector3, target_v: Vector3, dt: float) -> Array:
	var inv: Transform3D = xf.affine_inverse()
	var a: Vector3 = inv * (from + target_v * dt)
	var b: Vector3 = inv * to
	return [a, b]


func _hit_fighter(f: FighterNode, from: Vector3, to: Vector3, rt: RoundBallistics.RoundType, owner_id: int, dt: float) -> bool:
	var seg: Array = _local_segment(f.global_transform, from, to, f.flight.velocity, dt)
	var a: Vector3 = seg[0]
	var b: Vector3 = seg[1]
	var l: float = a.distance_to(b)
	if l < 1e-4:
		return false
	var dir: Vector3 = (b - a) / l
	if f.damage.first_contact(a, dir, l, 0.5 * _caliber(rt)) < 0.0:
		return false
	var v_rel: float = l / maxf(dt, 1e-4)
	var e: float = 0.5 * rt.mass_kg * v_rel * v_rel
	# M8 API (.50 zapalający przeciwpancerny) w taśmach 8. AF: co drugi nabój.
	_seed += 1
	var incendiary: bool = rt.name == &"cal50" and _seed % 2 == 0
	var he: float = 0.0186 if rt.name == &"mg151_20" else 0.0
	var zones: PackedStringArray = f.take_round(a, dir, e, _caliber(rt), he, incendiary)
	hits_on_fighters += 1
	hit.emit(f, owner_id, zones)
	return true


func _hit_bomber(ac: AircraftNode, from: Vector3, to: Vector3, rt: RoundBallistics.RoundType, owner_id: int, dt: float) -> bool:
	var seg: Array = _local_segment(ac.global_transform, from, to, ac.fm.state.velocity, dt)
	var a: Vector3 = seg[0]
	var b: Vector3 = seg[1]
	var l: float = a.distance_to(b)
	if l < 1e-4:
		return false
	var dir: Vector3 = (b - a) / l
	var cal: float = _caliber(rt)
	var af: AirframeDamage = ac.fm.airframe
	var t_hit: float = -1.0
	if af != null:
		for t: DamageTarget in af.targets:
			var iv: Vector2 = t.intersect(a, dir, l, cal * 0.5)
			if iv.x >= 0.0 and (t_hit < 0.0 or iv.x < t_hit):
				t_hit = iv.x
	else:
		t_hit = _rough_hull(a, dir, l)
	if t_hit < 0.0:
		return false
	var p: Vector3 = a + dir * t_hit
	var v_rel: float = l / maxf(dt, 1e-4)
	_seed += 1
	var zones: PackedStringArray = PackedStringArray()
	if af != null:
		var h: HitEvent
		match rt.name:
			&"mg151_20":
				h = HitEvent.mg151_he(a, dir, _seed)
			&"mg131":
				h = HitEvent.mg131(a, dir, _seed)
			&"mg17":
				h = HitEvent.mg17(a, dir, _seed)
			_:
				h = HitEvent.make(HitEvent.Kind.BALL, a, dir, cal, 1.0, _seed)
		h.energy_j = 0.5 * rt.mass_kg * v_rel * v_rel
		zones = af.apply_hit(h)
	if ac.fx != null:
		var sev: float = 0.8 if rt.name == &"mg151_20" else (0.35 if rt.name == &"mg131" else 0.2)
		ac.fx.on_hit(p, -dir, sev)
	hits_on_bombers += 1
	hit.emit(ac, owner_id, zones)
	return true


## Bez modelu uszkodzeń: kadłub jako walec r = 1.3 m (z -10..14 m), skrzydło
## jako płyta |x| < 15.8 m, grubość 0,8 m.
static func _rough_hull(a: Vector3, dir: Vector3, l: float) -> float:
	var steps: int = maxi(2, int(l / 0.25))
	for i: int in steps + 1:
		var p: Vector3 = a + dir * (l * i / steps)
		if p.z > -10.0 and p.z < 14.0 and Vector2(p.x, p.y).length() < 1.3:
			return l * i / steps
		if absf(p.x) < 15.8 and absf(p.y) < 0.4 and p.z > -2.0 and p.z < 2.5:
			return l * i / steps
	return -1.0


static func _caliber(rt: RoundBallistics.RoundType) -> float:
	match rt.name:
		&"mg151_20":
			return 0.020
		&"mg131":
			return 0.013
		&"cal30", &"mg17":
			return 0.0079
	return 0.0127
