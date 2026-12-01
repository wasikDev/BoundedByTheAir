## Cel trafienia w układzie samolotu: kula, prostopadłościan (zorientowany)
## albo łamana (przewody, linki). Właściciel (`handler`) dostaje
## `on_damage(target, point, energy_j, hit, rng) -> pochłonięta energia`.
## `hardness_j_per_m`: energia pochłaniana na metr materiału na torze
## (blacha cienka ~kilkaset J/m, dźwigar, pancerz — dużo).
class_name DamageTarget
extends RefCounted

enum Shape { SPHERE, BOX, POLYLINE }
enum Kind { SKIN, STRUCTURE, CABLE, INSTRUMENT, SYSTEM, ARMOR, CREW }

var id: StringName
var kind: Kind
var shape: Shape
var center: Vector3
var radius: float
## BOX: osie (kolumny) i półwymiary.
var basis: Basis = Basis.IDENTITY
var half: Vector3 = Vector3.ZERO
var points: PackedVector3Array = PackedVector3Array()
var hardness_j_per_m: float = 100.0
## Promień kuli otaczającej cały kształt (szybkie odrzucenie w `intersect`).
var bound_r: float = -1.0
var handler: Object
var payload: Variant


static func sphere(p_id: StringName, p_center: Vector3, p_radius: float, p_kind: Kind, p_hardness: float, p_owner: Object, p_payload: Variant) -> DamageTarget:
	var t: DamageTarget = DamageTarget.new()
	t.id = p_id
	t.shape = Shape.SPHERE
	t.center = p_center
	t.radius = p_radius
	t.kind = p_kind
	t.hardness_j_per_m = p_hardness
	t.handler = p_owner
	t.payload = p_payload
	return t


static func box(p_id: StringName, p_center: Vector3, p_basis: Basis, p_half: Vector3, p_kind: Kind, p_hardness: float, p_owner: Object, p_payload: Variant) -> DamageTarget:
	var t: DamageTarget = DamageTarget.new()
	t.id = p_id
	t.shape = Shape.BOX
	t.center = p_center
	t.basis = p_basis.orthonormalized()
	t.half = p_half
	t.radius = p_half.length()
	t.kind = p_kind
	t.hardness_j_per_m = p_hardness
	t.handler = p_owner
	t.payload = p_payload
	return t


static func polyline(p_id: StringName, p_points: PackedVector3Array, p_radius: float, p_kind: Kind, p_hardness: float, p_owner: Object, p_payload: Variant) -> DamageTarget:
	var t: DamageTarget = DamageTarget.new()
	t.id = p_id
	t.shape = Shape.POLYLINE
	t.points = p_points
	t.radius = p_radius
	t.kind = p_kind
	t.hardness_j_per_m = p_hardness
	t.handler = p_owner
	t.payload = p_payload
	var c: Vector3 = Vector3.ZERO
	for p: Vector3 in p_points:
		c += p
	t.center = c / maxf(p_points.size(), 1)
	return t


## Odległość punktu od powierzchni celu [m] (0 wewnątrz). Łamana: od
## najbliższego odcinka (środek długiej linki leży daleko od jej przebiegu),
## prostopadłościan: w jego osiach.
func distance_to(p: Vector3) -> float:
	match shape:
		Shape.POLYLINE:
			var best: float = INF
			for i: int in points.size() - 1:
				var q: Vector3 = Geometry3D.get_closest_point_to_segment(p, points[i], points[i + 1])
				best = minf(best, q.distance_to(p))
			return maxf(best - radius, 0.0)
		Shape.BOX:
			var l: Vector3 = basis.transposed() * (p - center)
			var o: Vector3 = (l.abs() - half).max(Vector3.ZERO)
			return o.length()
	return maxf(center.distance_to(p) - radius, 0.0)


## Przecięcie z promieniem o (kierunek jednostkowy dir) w zakresie [0, max_t]:
## Vector2(t_wejścia, t_wyjścia), albo Vector2(-1, -1), gdy brak.
## `extra_r`: poszerzenie (promień pocisku/odłamka, kula podmuchu).
## Promień kuli (środek `center`) obejmującej cały kształt.
func bounding_radius() -> float:
	if bound_r < 0.0:
		bound_r = radius
		for p: Vector3 in points:
			bound_r = maxf(bound_r, p.distance_to(center) + radius)
	return bound_r


func intersect(o: Vector3, dir: Vector3, max_t: float, extra_r: float = 0.0) -> Vector2:
	if shape != Shape.SPHERE:
		# Najpierw kula otaczająca: odłamki HE (24 tory na trafienie 20 mm)
		# sprawdzają wszystkie cele, a większość leży daleko od toru.
		if _ray_sphere(o, dir, center, bounding_radius() + extra_r, max_t).x < 0.0:
			return Vector2(-1.0, -1.0)
	match shape:
		Shape.SPHERE:
			return _ray_sphere(o, dir, center, radius + extra_r, max_t)
		Shape.BOX:
			return _ray_box(o, dir, max_t, extra_r)
		Shape.POLYLINE:
			var best: Vector2 = Vector2(-1.0, -1.0)
			for i: int in points.size() - 1:
				var hit: Vector2 = _ray_capsule(o, dir, points[i], points[i + 1], radius + extra_r, max_t)
				if hit.x >= 0.0 and (best.x < 0.0 or hit.x < best.x):
					best = hit
			return best
	return Vector2(-1.0, -1.0)


static func _ray_sphere(o: Vector3, dir: Vector3, c: Vector3, r: float, max_t: float) -> Vector2:
	var oc: Vector3 = o - c
	var b: float = oc.dot(dir)
	var cc: float = oc.length_squared() - r * r
	var disc: float = b * b - cc
	if disc < 0.0:
		return Vector2(-1.0, -1.0)
	var sq: float = sqrt(disc)
	var t0: float = maxf(-b - sq, 0.0)
	var t1: float = -b + sq
	if t1 < 0.0 or t0 > max_t:
		return Vector2(-1.0, -1.0)
	return Vector2(t0, minf(t1, max_t))


func _ray_box(o: Vector3, dir: Vector3, max_t: float, extra_r: float) -> Vector2:
	var bt: Basis = basis.transposed()
	var lo: Vector3 = bt * (o - center)
	var ld: Vector3 = bt * dir
	var h: Vector3 = half + Vector3.ONE * extra_r
	var t0: float = 0.0
	var t1: float = max_t
	for a: int in 3:
		if absf(ld[a]) < 1e-9:
			if absf(lo[a]) > h[a]:
				return Vector2(-1.0, -1.0)
			continue
		var inv: float = 1.0 / ld[a]
		var ta: float = (-h[a] - lo[a]) * inv
		var tb: float = (h[a] - lo[a]) * inv
		if ta > tb:
			var tmp: float = ta
			ta = tb
			tb = tmp
		t0 = maxf(t0, ta)
		t1 = minf(t1, tb)
		if t0 > t1:
			return Vector2(-1.0, -1.0)
	return Vector2(t0, t1)


## Promień vs kapsuła (odcinek a-b z promieniem r): próbkowanie najbliższego
## podejścia (wystarcza dla przewodów i linek).
static func _ray_capsule(o: Vector3, dir: Vector3, a: Vector3, b: Vector3, r: float, max_t: float) -> Vector2:
	var u: Vector3 = b - a
	var w0: Vector3 = o - a
	var aa: float = dir.dot(dir)
	var bb: float = dir.dot(u)
	var cc: float = u.dot(u)
	var dd: float = dir.dot(w0)
	var ee: float = u.dot(w0)
	var den: float = aa * cc - bb * bb
	var sc: float
	var tc: float
	if den < 1e-9:
		sc = 0.0
		tc = clampf(ee / maxf(cc, 1e-9), 0.0, 1.0)
	else:
		sc = (bb * ee - cc * dd) / den
		tc = clampf((aa * ee - bb * dd) / den, 0.0, 1.0)
		sc = (bb * tc - dd) / aa
	sc = clampf(sc, 0.0, max_t)
	var p_ray: Vector3 = o + dir * sc
	var p_seg: Vector3 = a + u * tc
	var dist: float = p_ray.distance_to(p_seg)
	if dist > r:
		return Vector2(-1.0, -1.0)
	var half_chord: float = sqrt(maxf(r * r - dist * dist, 0.0))
	return Vector2(maxf(sc - half_chord, 0.0), minf(sc + half_chord, max_t))
