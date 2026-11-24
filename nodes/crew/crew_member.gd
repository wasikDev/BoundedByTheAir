## Załogant w przestrzeni kadłuba (HullSpace). Chodzi po wnętrzu, a ruch
## samolotu działa na niego przez grawitację efektywną z FDM:
## potknięcie, gdy tarcie nie wystarcza, upadek przy dużym poślizgu
## lub twardym lądowaniu, oderwanie od podłogi przy ujemnym g.
## Trzymanie uchwytu (Shift przy linie/poręczy) zwiększa tarcie.
class_name CrewMember
extends CharacterBody3D

signal state_changed(new_state: State)

enum State { STANDING, STUMBLING, FALLEN, AIRBORNE, SEATED }

## Masa z wyposażeniem (kombinezon, spadochron, kamizelka) [kg].
const MASS_KG: float = 100.0
const HEIGHT: float = 1.75
## Promień kapsuły: barki ok. 45 cm (w kombinezonie), żeby przejść przez
## drzwi grodzi i po kładce komory bombowej.
const RADIUS: float = 0.22
const EYE_HEIGHT: float = 0.72  # od środka kapsuły
const WALK_SPEED: float = 1.4
const STUMBLE_TIME: float = 0.6
const FALL_TIME: float = 1.6
## Poślizg szybszy niż to [m/s] kończy się upadkiem.
const FALL_SLIP_SPEED: float = 1.2
const HARD_LANDING_SPEED: float = 3.0
const GRAB_REACH: float = 0.75

var aircraft: AircraftNode
var state: State = State.STANDING
## Kierunek patrzenia w układzie kadłuba.
var look_yaw: float = 0.0
var look_pitch: float = 0.0
## Wejście ruchu (x = w prawo, y = do przodu), ustawiane przez gracza lub AI.
var move_input: Vector2 = Vector2.ZERO
var grab_input: bool = false
var holding: bool = false
var seat_index: int = -1
var last_g_eff: Vector3 = Vector3.DOWN * FlightModel.G
var last_balance: CrewMotion.Balance

var _slip_velocity: Vector3 = Vector3.ZERO
var _state_timer: float = 0.0


func _init() -> void:
	var shape: CollisionShape3D = CollisionShape3D.new()
	var cap: CapsuleShape3D = CapsuleShape3D.new()
	cap.radius = RADIUS
	cap.height = HEIGHT
	shape.shape = cap
	add_child(shape)
	up_direction = Vector3.UP
	floor_max_angle = deg_to_rad(50.0)
	floor_snap_length = 0.05


func eye_transform() -> Transform3D:
	var b: Basis = Basis(Vector3.UP, look_yaw) * Basis(Vector3.RIGHT, look_pitch)
	return Transform3D(b, position + Vector3(0.0, EYE_HEIGHT, 0.0))


func _physics_process(dt: float) -> void:
	if aircraft == null or aircraft.fm == null:
		return
	var fm: FlightModel = aircraft.fm
	var r: Vector3 = position - fm.cg
	var g_eff: Vector3 = CrewMotion.effective_gravity(fm.state, r, velocity)
	last_g_eff = g_eff
	if state == State.SEATED:
		_hold_seat()
		return
	var interior: InteriorData = aircraft.aircraft_data.interior
	holding = grab_input and interior != null and InteriorBuilder.near_handhold(interior, position + Vector3(0, EYE_HEIGHT - 0.2, 0), GRAB_REACH)
	var bal: CrewMotion.Balance = CrewMotion.evaluate_balance(g_eff, up_direction, holding)
	last_balance = bal
	_state_timer = maxf(_state_timer - dt, 0.0)
	var on_floor: bool = is_on_floor()
	var up_speed_before: float = velocity.dot(up_direction)
	if on_floor and not bal.airborne:
		_ground_move(dt, g_eff, bal)
	else:
		# W powietrzu (rzut, ujemne g): tylko g_eff.
		velocity += g_eff * dt
		if state != State.FALLEN:
			_set_state(State.AIRBORNE)
	move_and_slide()
	if is_on_floor() and state == State.AIRBORNE:
		if absf(up_speed_before) > HARD_LANDING_SPEED:
			_fall()
		else:
			_set_state(State.STANDING)
	if is_on_ceiling() and up_speed_before > HARD_LANDING_SPEED:
		_fall()


func _ground_move(dt: float, g_eff: Vector3, bal: CrewMotion.Balance) -> void:
	var up: Vector3 = up_direction
	# Docisk do podłogi: składowa pionowa g_eff (snap trzyma na podłodze).
	var vertical: float = velocity.dot(up) + g_eff.dot(up) * dt
	# Poślizg: część bocznego g_eff, której tarcie nie zrównoważy.
	if bal.slipping:
		_slip_velocity += bal.slip * dt
		if state == State.STANDING or state == State.AIRBORNE:
			_set_state(State.STUMBLING)
			_state_timer = STUMBLE_TIME
		if _slip_velocity.length() > FALL_SLIP_SPEED and state != State.FALLEN:
			_fall()
	else:
		# Tarcie wyhamowuje poślizg.
		var mu: float = CrewMotion.MU_HOLDING if holding else CrewMotion.MU_STANDING
		_slip_velocity = _slip_velocity.move_toward(Vector3.ZERO, mu * maxf(bal.floor_press, 0.0) * dt)
		if state == State.STUMBLING and _state_timer <= 0.0:
			_set_state(State.STANDING)
		if state == State.AIRBORNE:
			_set_state(State.STANDING)
	if state == State.FALLEN and _state_timer <= 0.0 and not bal.slipping:
		_set_state(State.STANDING)
	var walk: Vector3 = Vector3.ZERO
	if state == State.STANDING or state == State.STUMBLING:
		var factor: float = 1.0 if state == State.STANDING else 0.4
		if holding:
			factor = minf(factor, 0.5)
		var basis_yaw: Basis = Basis(Vector3.UP, look_yaw)
		var dir: Vector3 = basis_yaw * Vector3(move_input.x, 0.0, -move_input.y)
		if dir.length() > 1.0:
			dir = dir.normalized()
		walk = dir * WALK_SPEED * factor
	velocity = walk + _slip_velocity + up * minf(vertical, 0.0)


func _fall() -> void:
	_set_state(State.FALLEN)
	_state_timer = FALL_TIME


func _set_state(s: State) -> void:
	if s == state:
		return
	state = s
	state_changed.emit(s)


## Najbliższe stanowisko, którego punkt wejścia jest w zasięgu, albo -1.
func nearest_station(max_distance: float = 1.2) -> int:
	var interior: InteriorData = aircraft.aircraft_data.interior
	if interior == null:
		return -1
	var best: int = -1
	var best_d: float = max_distance
	for i: int in interior.station_positions.size():
		var d: float = interior.access_point(i).distance_to(position)
		if d < best_d:
			best_d = d
			best = i
	return best


## Siada na stanowisku (indeks w InteriorData), jeśli jego wejście jest w zasięgu.
## Stanowiska z osobnym wejściem (nos, ogon) zajmuje się przez właz.
func try_sit(max_distance: float = 1.2) -> bool:
	var best: int = nearest_station(max_distance)
	if best < 0:
		return false
	var interior: InteriorData = aircraft.aircraft_data.interior
	seat_index = best
	look_yaw = deg_to_rad(interior.station_yaw_deg[best])
	look_pitch = 0.0
	_slip_velocity = Vector3.ZERO
	velocity = Vector3.ZERO
	_set_state(State.SEATED)
	_hold_seat()
	return true


func stand_up() -> void:
	if state != State.SEATED:
		return
	var interior: InteriorData = aircraft.aircraft_data.interior
	var seat: Vector3 = interior.station_positions[seat_index]
	var access: Vector3 = interior.access_point(seat_index)
	if access != seat:
		# Wyjście włazem: stoi się tam, skąd się weszło.
		position = access + Vector3(0.0, 0.25, 0.0)
	else:
		# Wstań w przejściu: obok fotela w stronę osi kadłuba (fotele pilotów:
		# do tyłu, między fotele; radio: w prawo, na środek).
		var yaw: float = deg_to_rad(interior.station_yaw_deg[seat_index])
		var back: Vector3 = Basis(Vector3.UP, yaw) * Vector3(0.0, 0.0, 0.6)
		position = Vector3(0.0 if absf(back.x) < 0.1 else seat.x + back.x, seat.y + 0.25, seat.z + back.z)
	seat_index = -1
	_set_state(State.STANDING)


func station_name() -> String:
	if seat_index < 0:
		return ""
	return aircraft.aircraft_data.interior.station_names[seat_index]


func _hold_seat() -> void:
	var interior: InteriorData = aircraft.aircraft_data.interior
	position = interior.station_positions[seat_index]
	velocity = Vector3.ZERO
