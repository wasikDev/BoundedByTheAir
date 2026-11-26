## Teren mapy misji w milach (wschód, północ): linie brzegowe, rzeki, lasy.
## Wspólny dla mapy na stole nawigatora (NavChart) i ziemi w świecie
## (MissionGround), żeby to, co widać z samolotu, zgadzało się z mapą.
## Deterministyczny (ziarno misji).
class_name MissionTerrain
extends RefCounted

var coast_home: PackedVector2Array = PackedVector2Array()
var coast_enemy: PackedVector2Array = PackedVector2Array()
var rivers: Array[PackedVector2Array] = []
var forests: Array[PackedVector2Array] = []
var _m: MissionData

static var _cache: Dictionary = {}


static func of(m: MissionData) -> MissionTerrain:
	var key: int = m.get_instance_id()
	if not _cache.has(key):
		var t: MissionTerrain = MissionTerrain.new()
		t._build(m)
		_cache[key] = t
	return _cache[key]


func _build(m: MissionData) -> void:
	_m = m
	var noise: FastNoiseLite = FastNoiseLite.new()
	noise.seed = m.terrain_seed
	noise.frequency = 0.012
	noise.fractal_octaves = 4
	var n0: float = m.map_min.y - 5.0
	var n1: float = m.map_max.y + 5.0
	var steps: int = 260
	for k: int in steps + 1:
		var n: float = lerpf(n1, n0, float(k) / steps)
		coast_home.append(Vector2(m.home_coast_mi + 22.0 * noise.get_noise_1d(n), n))
		coast_enemy.append(Vector2(m.enemy_coast_mi + 16.0 * sin(n / 47.0) + 20.0 * noise.get_noise_1d(n + 900.0), n))
	var rng: RandomNumberGenerator = RandomNumberGenerator.new()
	rng.seed = m.terrain_seed
	# Rzeki: od głębi lądu wroga ku morzu, meandry z szumu.
	for r: int in 4:
		var pts: PackedVector2Array = PackedVector2Array()
		var p: Vector2 = Vector2(rng.randf_range(300.0, m.map_max.x), rng.randf_range(m.map_min.y + 20.0, m.map_max.y - 20.0))
		var heading: float = rng.randf_range(250.0, 290.0)
		while p.x > m.enemy_coast_mi + 10.0 and pts.size() < 200:
			pts.append(p)
			heading += 18.0 * noise.get_noise_2d(p.x * 3.0, p.y * 3.0 + r * 100.0)
			heading = clampf(heading, 220.0, 320.0)
			p += NavMath.dir(heading) * 3.0
		pts.append(p)
		rivers.append(pts)
	# Lasy: nieregularne plamy.
	for f: int in 22:
		var c: Vector2 = Vector2(rng.randf_range(m.map_min.x, m.map_max.x), rng.randf_range(m.map_min.y, m.map_max.y))
		if c.x > m.home_coast_mi - 15.0 and c.x < m.enemy_coast_mi + 15.0:
			continue
		var poly: PackedVector2Array = PackedVector2Array()
		var rad: float = rng.randf_range(5.0, 13.0)
		for a: int in 14:
			var ang: float = TAU * a / 14.0
			var rr: float = rad * (0.7 + 0.5 * absf(noise.get_noise_2d(c.x + a * 13.0, c.y)))
			poly.append(c + Vector2(cos(ang), sin(ang)) * rr)
		forests.append(poly)


## Wschodnia odległość linii brzegu na wysokości `north` (interpolacja).
static func _coast_at(line: PackedVector2Array, north: float) -> float:
	for i: int in line.size() - 1:
		var a: Vector2 = line[i]
		var b: Vector2 = line[i + 1]
		if (north <= a.y and north >= b.y) or (north >= a.y and north <= b.y):
			var t: float = 0.0 if absf(b.y - a.y) < 1e-6 else (north - a.y) / (b.y - a.y)
			return lerpf(a.x, b.x, t)
	return line[0].x


## Morze między brzegami (wszystko inne to ląd).
func is_sea(p: Vector2) -> bool:
	return p.x > _coast_at(coast_home, p.y) and p.x < _coast_at(coast_enemy, p.y)
