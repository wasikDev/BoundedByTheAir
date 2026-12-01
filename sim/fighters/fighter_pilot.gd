## Pilot AI myśliwca atakującego bombowiec. Taktyka Luftwaffe 1943 wobec
## B-17 (raporty 8. AF): atak czołowy „z dwunastej wysoko” (najsłabsza
## obrona przodu B-17F), atak od ogona i z boku. Jedno podejście:
##
##   SETUP   — lot do punktu wyjściowego w układzie kursu bombowca
##             (przed nim / za nim / z boku, wyżej),
##   ATTACK  — pościg z wyprzedzeniem (lead pursuit) na punkt celowania;
##             ogień, gdy cel w zasięgu i nos na punkcie celowania,
##   BREAK   — odejście pod bombowiec (półbeczka w dół) przed zderzeniem,
##   EXTEND  — oddalenie się na dystans i ponowne ustawienie.
##
## Uszkodzony samolot wycofuje się (RTB), bez kontroli — nic nie steruje.
## Wyjście: `flight.cmd_accel`, `flight.throttle`, `trigger`.
class_name FighterPilot
extends RefCounted

enum State { SETUP, ATTACK, BREAK, EXTEND, RTB }
enum Attack { HEAD_ON, TAIL, BEAM }

const G: float = 9.80665

var flight: FighterFlight
var state: State = State.SETUP
var attack: Attack = Attack.HEAD_ON
## Strona podejścia: -1 lewa, +1 prawa (względem kursu bombowca).
var side: float = 1.0
var trigger: bool = false
## Prędkość wylotowa do wyprzedzenia (średnia uzbrojenia) [m/s].
var muzzle_velocity_ms: float = 780.0
## Odległość otwarcia ognia i przerwania ataku [m].
## Od ogona i z boku ogień z ~450 m (strzelcy B-17 sięgają dalej, ale
## pociski 20 mm tracą celność); czołowo z daleka, bo zbliżanie ~240 m/s.
var fire_range_m: float = FIRE_RANGE_M
var head_on_fire_range_m: float = HEAD_ON_FIRE_RANGE_M
var break_range_m: float = 180.0
var head_on_break_range_m: float = 500.0
## Dopuszczalny błąd celowania przy strzale [rad] (~1,5°).
var fire_cone_rad: float = 0.026
## Błąd celowania pilota (kątowy, ∝ odległości): stały w podejściu (ocena
## odległości i wyprzedzenia przez Revi) [rad, σ na oś] i chwiejny (ślizg,
## turbulencja, śmigło bombowca, odrzut) — proces Ornsteina-Uhlenbecka
## o odchyleniu `aim_wobble_rad` i czasie korelacji `aim_wobble_tau_s`.
## Raporty 8. AF i Luftwaffe: w ataku na szyk B-17 trafiało kilka procent
## wystrzelonych pocisków; średnio ~20 trafień 20 mm na zestrzelenie.
## Najdłuższa seria w jednym podejściu [s]; potem odejście (raporty:
## serie 1–3 s, dłuższe przegrzewają lufy i wystawiają na ogień strzelców).
const MAX_BURST_S: float = 2.5
const FIRE_RANGE_M: float = 450.0
const HEAD_ON_FIRE_RANGE_M: float = 850.0
const AIM_BIAS_RAD: float = 0.022
const AIM_WOBBLE_RAD: float = 0.018
const AIM_WOBBLE_TAU_S: float = 0.35
var aim_bias_rad: float = AIM_BIAS_RAD
var aim_wobble_rad: float = AIM_WOBBLE_RAD
var aim_wobble_tau_s: float = AIM_WOBBLE_TAU_S
## Dodatkowy błąd w metrach (stały w podejściu) — używany przez narzędzia
## zrzutów do pewnych trafień (0 = tylko błąd kątowy).
var aim_error_m: float = 0.0
## Kierunek domu (ucieczka po uszkodzeniu), w świecie.
var home_dir: Vector3 = Vector3(1.0, 0.0, 0.0)
var rng: RandomNumberGenerator = RandomNumberGenerator.new()
## Statystyka.
var passes: int = 0
var time_in_state: float = 0.0

var _aim_offset: Vector3 = Vector3.ZERO
var _aim_bias: Vector2 = Vector2.ZERO
var _aim_wobble: Vector2 = Vector2.ZERO
var _burst_s: float = 0.0
var _break_dir: Vector3 = Vector3.DOWN
var _prev_range: float = INF
var _prev_aim_dir: Vector3 = Vector3.ZERO


func _init(p_flight: FighterFlight, seed: int = 1) -> void:
	flight = p_flight
	rng.seed = seed
	side = -1.0 if rng.randf() < 0.5 else 1.0


func choose_attack(a: Attack) -> void:
	attack = a
	_set_state(State.SETUP)


## Krok pilota. Cel: pozycja i prędkość bombowca (układ sceny).
func step(dt: float, target_pos: Vector3, target_vel: Vector3, target_alive: bool = true) -> void:
	time_in_state += dt
	trigger = false
	if not flight.controlled:
		flight.cmd_accel = Vector3.ZERO
		flight.throttle = 0.0
		return
	if not target_alive and state != State.RTB:
		_set_state(State.RTB)
	var to_t: Vector3 = target_pos - flight.position
	var rng_m: float = to_t.length()
	flight.allow_push = state == State.BREAK
	match state:
		State.SETUP:
			flight.throttle = 1.0
			var sp: Vector3 = setup_point(target_pos, target_vel)
			_steer_to(sp - flight.position, 1.4)
			_avoid_ground()
			# Ustawiony: blisko punktu albo już na kursie ataku.
			var d_sp: float = flight.position.distance_to(sp)
			if d_sp < 450.0 or (time_in_state > 45.0 and rng_m < 3500.0):
				_set_state(State.ATTACK)
				_burst_s = 0.0
				_aim_offset = Vector3(rng.randfn(0.0, aim_error_m), rng.randfn(0.0, aim_error_m), rng.randfn(0.0, aim_error_m))
				_aim_bias = Vector2(rng.randfn(0.0, aim_bias_rad), rng.randfn(0.0, aim_bias_rad))
				_aim_wobble = Vector2(rng.randfn(0.0, aim_wobble_rad), rng.randfn(0.0, aim_wobble_rad))
		State.ATTACK:
			flight.throttle = 1.0 if attack != Attack.TAIL else _tail_throttle(to_t, target_vel)
			var aim: Vector3 = aim_point(target_pos, target_vel) + _aim_offset + _bias_m(rng_m)
			var to_aim: Vector3 = aim - flight.position
			# Pościg z wyprzedzeniem: blisko celu duże wzmocnienie + prędkość
			# obrotu linii celowania (inaczej tor wlecze się za celem).
			var los_rate: Vector3 = Vector3.ZERO
			if _prev_aim_dir != Vector3.ZERO and dt > 0.0:
				los_rate = (to_aim.normalized() - _prev_aim_dir) / dt
			_prev_aim_dir = to_aim.normalized()
			_steer_to(to_aim, 6.0)
			flight.cmd_accel += los_rate * flight.speed()
			var err: float = flight.gun_line().angle_to(to_aim)
			var fr: float = head_on_fire_range_m if attack == Attack.HEAD_ON else fire_range_m
			trigger = rng_m < fr and err < fire_cone_rad * (1.0 + rng_m / 600.0)
			if trigger:
				_burst_s += dt
			var closing: bool = rng_m < _prev_range
			var passed: bool = not closing and rng_m < 400.0
			var br: float = head_on_break_range_m if attack == Attack.HEAD_ON else break_range_m
			if rng_m < br or passed or time_in_state > 25.0 or _burst_s >= MAX_BURST_S or _collision_risk(to_t, target_vel):
				_start_break()
		State.BREAK:
			flight.throttle = 1.0
			_steer_to(_break_dir * 1000.0, 4.0)
			if time_in_state > 3.5:
				_set_state(State.EXTEND)
		State.EXTEND:
			flight.throttle = 1.0
			var away: Vector3 = -to_t
			var hl: float = Vector2(away.x, away.z).length()
			away.y = clampf(away.y, -0.25 * hl, 0.0)
			_steer_to(away.normalized() + Vector3(0.0, 0.1, 0.0), 1.2)
			_avoid_ground()
			if rng_m > 1800.0 or time_in_state > 18.0:
				passes += 1
				_next_attack()
		State.RTB:
			flight.throttle = 0.8
			_steer_to(home_dir + Vector3(0.0, -0.08, 0.0), 0.8)
			_avoid_ground()
	_prev_range = rng_m


## Stały błąd podejścia w punkcie celu [m] (prostopadle do linii celowania).
func _bias_m(range_m: float) -> Vector3:
	var f: Vector3 = flight.forward()
	var right: Vector3 = f.cross(Vector3.UP)
	right = right.normalized() if right.length_squared() > 1e-6 else Vector3.RIGHT
	var up: Vector3 = right.cross(f).normalized()
	return (right * _aim_bias.x + up * _aim_bias.y) * range_m


## Chwianie luf względem toru lotu [rad] (odchylenie, pochylenie): krok
## procesu O-U. Nie wchodzi do sterowania (pilot go nie widzi), tylko
## obraca lufy (FighterNode).
func gun_jitter(dt: float) -> Vector2:
	var a: float = exp(-dt / maxf(aim_wobble_tau_s, 1e-3))
	var k: float = aim_wobble_rad * sqrt(maxf(1.0 - a * a, 0.0))
	_aim_wobble = _aim_wobble * a + Vector2(rng.randfn(0.0, k), rng.randfn(0.0, k))
	return _aim_wobble


func _set_state(s: State) -> void:
	state = s
	time_in_state = 0.0
	_prev_range = INF
	_prev_aim_dir = Vector3.ZERO


## Uszkodzony samolot wraca do bazy.
func retreat() -> void:
	if state != State.RTB:
		_set_state(State.RTB)


func _next_attack() -> void:
	var r: float = rng.randf()
	attack = Attack.HEAD_ON if r < 0.5 else (Attack.TAIL if r < 0.8 else Attack.BEAM)
	side = -side
	_set_state(State.SETUP)


## Punkt wyjściowy ataku w układzie kursu bombowca (przesuwa się z nim).
func setup_point(target_pos: Vector3, target_vel: Vector3) -> Vector3:
	var fwd: Vector3 = Vector3(target_vel.x, 0.0, target_vel.z)
	fwd = fwd.normalized() if fwd.length() > 1.0 else Vector3.FORWARD
	var right: Vector3 = fwd.cross(Vector3.UP).normalized()
	var p: Vector3
	match attack:
		Attack.HEAD_ON:
			p = fwd * 3200.0 + right * side * 250.0 + Vector3.UP * 350.0
		Attack.TAIL:
			p = -fwd * 1400.0 + right * side * 200.0 + Vector3.UP * 250.0
		_:
			p = fwd * 600.0 + right * side * 1300.0 + Vector3.UP * 400.0
	# Wyprzedzenie: punkt ucieka z bombowcem.
	var tgo: float = (target_pos + p - flight.position).length() / maxf(flight.speed(), 50.0)
	return target_pos + p + target_vel * minf(tgo, 30.0)


## Punkt celowania z wyprzedzeniem: pocisk dziedziczy prędkość myśliwca,
## więc w jego układzie cel porusza się z prędkością względną (punkt
## w układzie strzelającego: tam ma patrzeć nos).
func aim_point(target_pos: Vector3, target_vel: Vector3) -> Vector3:
	var rel_v: Vector3 = target_vel - flight.velocity
	var p: Vector3 = target_pos
	var t: float = 0.0
	for i: int in 3:
		t = (p - flight.position).length() / muzzle_velocity_ms
		p = target_pos + rel_v * t
	# Spadek pocisku: celuj wyżej o ½gt².
	return p + Vector3.UP * 0.5 * G * t * t


func _tail_throttle(to_t: Vector3, target_vel: Vector3) -> float:
	# Od ogona: nadmiar prędkości ~40–60 m/s, żeby nie wisieć za strzelcem ogonowym.
	var closing: float = (flight.velocity - target_vel).dot(to_t.normalized())
	return clampf(1.0 - (closing - 55.0) / 60.0, 0.35, 1.0)


func _collision_risk(to_t: Vector3, target_vel: Vector3) -> bool:
	var rel_v: Vector3 = flight.velocity - target_vel
	var vv: float = rel_v.length_squared()
	if vv < 1.0:
		return false
	var t_ca: float = to_t.dot(rel_v) / vv
	if t_ca < 0.0 or t_ca > 1.6:
		return false
	var miss: float = (to_t - rel_v * t_ca).length()
	return miss < 45.0


func _start_break() -> void:
	# Pod bombowiec i w bok (strzelcy kuli i burt mają najkrótszy czas).
	var fwd: Vector3 = flight.forward()
	var right: Vector3 = fwd.cross(Vector3.UP).normalized()
	var s: float = side if attack != Attack.BEAM else -side
	_break_dir = (fwd * 0.6 + Vector3.DOWN * 0.9 + right * s * 0.5).normalized()
	if flight.altitude() < 1200.0:
		_break_dir = (fwd + right * s).normalized()
	_set_state(State.BREAK)


## Skręt ku kierunkowi `dir` (świat): przyspieszenie poprzeczne ∝ błąd kąta,
## ograniczone obwiednią w FighterFlight.
func _steer_to(dir: Vector3, gain: float) -> void:
	var f: Vector3 = flight.forward()
	if dir.length_squared() < 1e-6:
		flight.cmd_accel = Vector3.ZERO
		return
	var d: Vector3 = dir.normalized()
	# Energia: przy małej prędkości nie wspinaj się (najpierw rozpęd).
	var v: float = flight.speed()
	if v < 125.0 and state != State.ATTACK:
		var hl: float = Vector2(d.x, d.z).length()
		d.y = minf(d.y, hl * clampf((v - 100.0) / 100.0, -0.15, 0.25))
		d = d.normalized()
	var ang: float = f.angle_to(d)
	var perp: Vector3 = d - f * f.dot(d)
	if perp.length_squared() < 1e-8:
		# Cel dokładnie za ogonem: zakręt w poziomie.
		perp = f.cross(Vector3.UP)
	var omega: float = gain * ang
	var a_mag: float = minf(flight.speed() * omega, flight.max_lateral_accel() * 1.2)
	flight.cmd_accel = perp.normalized() * a_mag


## Nie wlatuj w ziemię: poniżej 600 m nad terenem wyciąganie w górę.
func _avoid_ground() -> void:
	var alt: float = flight.altitude()
	if alt < 600.0 and flight.velocity.y < 0.0:
		var pull: float = clampf((600.0 - alt) / 300.0, 0.0, 1.0) * 4.0 * G
		flight.cmd_accel += Vector3.UP * pull
