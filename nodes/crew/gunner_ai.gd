## Strzelec AI B-17 na nieobsadzonym przez gracza stanowisku: wybiera
## najbliższy myśliwiec w zasięgu i w polu ostrzału swojej broni, celuje
## z wyprzedzeniem (pocisk dziedziczy prędkość bombowca, więc liczy się
## prędkość względna; spadek ½gt²) i strzela seriami.
##
## Celność: strzelcy B-17 z ruchomych karabinów trafiali rzadko (raporty
## 8. AF: kilka procent pocisków w zasięgu skutecznym, wyżej przy ataku
## od ogona). Błąd celowania jak u pilota myśliwca: stały dla celu (ocena
## odległości, wyprzedzenia) i chwiejny (drgania, ręce, przeciążenia).
class_name GunnerAI
extends RefCounted

## Zasięg wyboru celu i otwarcia ognia [m].
const ACQUIRE_M: float = 1100.0
const FIRE_M: float = 750.0
## Seria i przerwa [s].
const BURST_S: float = 1.6
const PAUSE_S: float = 0.9
## Ogień, gdy lufa jest tak blisko kierunku celowania [rad] (wieżyczki
## obracają się z ograniczoną prędkością).
const ON_TARGET_RAD: float = 0.04
## Błąd celowania [rad, σ na oś]: stały dla celu i chwiejny (O-U).
const AIM_BIAS_RAD: float = 0.021
const AIM_WOBBLE_RAD: float = 0.017
const AIM_WOBBLE_TAU_S: float = 0.3
## Co tyle sekund nowa ocena (zmiana celu, nowy błąd stały).
const RETHINK_S: float = 3.0
const G: float = 9.80665

var target: FighterNode
var firing: bool = false
var rng: RandomNumberGenerator = RandomNumberGenerator.new()
var _bias: Vector2 = Vector2.ZERO
var _wobble: Vector2 = Vector2.ZERO
var _burst: float = 0.0
var _pause: float = 0.0
var _rethink: float = 0.0


func _init(seed: int) -> void:
	rng.seed = seed


## Krok: zwraca true, gdy strzelec zajmuje się celem (broń prowadzi AI),
## false — brak celu (Life przeszukuje niebo). Ustawia `firing`.
func step(dt: float, weapon: CrewWeapon, bomber: AircraftNode, fighters: Array) -> bool:
	firing = false
	var parent: Node3D = weapon.get_parent() as Node3D
	if parent == null or not weapon.is_inside_tree():
		return false
	var muzzle: Vector3 = parent.global_transform * weapon.position
	_rethink -= dt
	if _rethink <= 0.0 or not _valid(target):
		_rethink = RETHINK_S
		target = _pick(muzzle, fighters, weapon, parent)
		_bias = Vector2(rng.randfn(0.0, AIM_BIAS_RAD), rng.randfn(0.0, AIM_BIAS_RAD))
	if not _valid(target):
		target = null
		return false
	var v_b: Vector3 = bomber.fm.state.velocity if bomber != null and bomber.fm != null else Vector3.ZERO
	var dir_w: Vector3 = lead_direction(muzzle, target.global_position, target.flight.velocity - v_b, RoundBallistics.cal50().muzzle_velocity_ms)
	var a: float = exp(-dt / AIM_WOBBLE_TAU_S)
	var k: float = AIM_WOBBLE_RAD * sqrt(maxf(1.0 - a * a, 0.0))
	_wobble = _wobble * a + Vector2(rng.randfn(0.0, k), rng.randfn(0.0, k))
	dir_w = _perturb(dir_w, _bias + _wobble)
	var inv: Basis = parent.global_transform.basis.orthonormalized().inverse()
	var want: Vector3 = (inv * dir_w).normalized()
	weapon.aim_direction(want)
	# Poza polem ostrzału (ograniczniki): szukaj innego celu przy następnej ocenie.
	if weapon.target_direction().normalized().angle_to(want) > ON_TARGET_RAD:
		_rethink = minf(_rethink, 0.5)
		_burst = 0.0
		return true
	var on: bool = weapon.barrel_direction().normalized().angle_to(want) < ON_TARGET_RAD
	var dist: float = muzzle.distance_to(target.global_position)
	if _pause > 0.0:
		_pause -= dt
	elif on and dist < FIRE_M:
		firing = true
		_burst += dt
		if _burst >= BURST_S:
			_burst = 0.0
			_pause = PAUSE_S * rng.randf_range(0.7, 1.5)
	return true


## Kierunek strzału (świat) w punkt spotkania: cel leci z prędkością
## względną `rel_v`, pocisk ze stałą prędkością `v0`, spadek ½gt².
static func lead_direction(from: Vector3, target_pos: Vector3, rel_v: Vector3, v0: float) -> Vector3:
	var p: Vector3 = target_pos
	var t: float = 0.0
	for i: int in 3:
		t = from.distance_to(p) / v0
		p = target_pos + rel_v * t
	p += Vector3.UP * 0.5 * G * t * t
	return (p - from).normalized()


func _valid(f: FighterNode) -> bool:
	return f != null and is_instance_valid(f) and f.is_inside_tree() and not f.is_dead() and not f.out_of_fight


## Najbliższy myśliwiec w zasięgu, w który broń da się skierować
## (sprawdzenie ograniczników przez aim_direction/target_direction).
func _pick(muzzle: Vector3, fighters: Array, weapon: CrewWeapon, parent: Node3D) -> FighterNode:
	var best: FighterNode = null
	var best_d: float = ACQUIRE_M
	var inv: Basis = parent.global_transform.basis.orthonormalized().inverse()
	for f: Variant in fighters:
		var fn: FighterNode = f as FighterNode
		if not _valid(fn):
			continue
		var d: float = muzzle.distance_to(fn.global_position)
		if d >= best_d:
			continue
		var want: Vector3 = (inv * (fn.global_position - muzzle)).normalized()
		weapon.aim_direction(want)
		if weapon.target_direction().normalized().angle_to(want) > 0.1:
			continue
		best_d = d
		best = fn
	return best


static func _perturb(d: Vector3, e: Vector2) -> Vector3:
	var right: Vector3 = d.cross(Vector3.UP)
	right = right.normalized() if right.length_squared() > 1e-6 else Vector3.RIGHT
	var up: Vector3 = right.cross(d).normalized()
	return (d + right * e.x + up * e.y).normalized()
