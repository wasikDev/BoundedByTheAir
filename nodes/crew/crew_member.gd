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
## Najniższa postawa na nogach (pochylony, ugięte kolana) pod niskim sufitem
## kadłuba: w części burtowej B-17 jest ok. 1.5 m od podłogi do sufitu.
const STOOP_HEIGHT: float = 1.3
## Na czworakach: tunel pod pokładem pilotów do nosa (ok. 0.66 m) i ogon.
const MIN_HEIGHT: float = 0.6
## Prędkość na czworakach [m/s] i wspinania po drabince / stopniach.
const CRAWL_SPEED: float = 0.55
const CLIMB_SPEED: float = 0.7
const HEAD_CLEARANCE: float = 0.03
## Jak daleko przed sobą [s ruchu] postać sprawdza sufit (schyla się zawczasu).
const STOOP_LOOKAHEAD_S: float = 0.3
const WALK_SPEED: float = 1.4
const STUMBLE_TIME: float = 0.6
const FALL_TIME: float = 1.6
## Poślizg szybszy niż to [m/s] kończy się upadkiem.
const FALL_SLIP_SPEED: float = 1.2
const HARD_LANDING_SPEED: float = 3.0
const GRAB_REACH: float = 0.75
## Zasięg celowania w pole siadania od oka [m] (ball: właz pod nogami ok. 1.65).
const SEAT_PICK_REACH_M: float = 1.8
## Najdalej, jak (w poziomie) można stać od pola siadania [m].
const SEAT_PICK_NEAR_M: float = 1.0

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

## W strefie wspinania (InteriorData.climb_*).
var climbing: bool = false
var _slip_velocity: Vector3 = Vector3.ZERO
var _state_timer: float = 0.0
## Bieżąca wysokość postaci (pochylanie pod niskim sufitem); stopy w miejscu.
var height: float = HEIGHT
var _capsule: CapsuleShape3D


func _init() -> void:
	var shape: CollisionShape3D = CollisionShape3D.new()
	var cap: CapsuleShape3D = CapsuleShape3D.new()
	cap.radius = RADIUS
	cap.height = HEIGHT
	shape.shape = cap
	_capsule = cap
	add_child(shape)
	up_direction = Vector3.UP
	floor_max_angle = deg_to_rad(50.0)
	floor_snap_length = 0.05


func eye_transform() -> Transform3D:
	var b: Basis = Basis(Vector3.UP, look_yaw) * Basis(Vector3.RIGHT, look_pitch)
	return Transform3D(b, position + Vector3(0.0, eye_height(), 0.0))


## Oko nad środkiem kapsuły: przy pochyleniu niżej (głowa pod sufitem).
func eye_height() -> float:
	return EYE_HEIGHT - 0.5 * (HEIGHT - height)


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
	if state != State.AIRBORNE and state != State.FALLEN:
		_update_stoop()
	climbing = false
	if _climb_move(interior):
		return
	holding = grab_input and interior != null and InteriorBuilder.near_handhold(interior, position + Vector3(0, eye_height() - 0.2, 0), GRAB_REACH)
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


## Wolniej pochylonym, najwolniej na czworakach.
func crouch_speed_factor() -> float:
	if height >= STOOP_HEIGHT:
		return 1.0 if height > HEIGHT - 0.05 else 0.8
	return lerpf(CRAWL_SPEED / WALK_SPEED, 0.8, (height - MIN_HEIGHT) / (STOOP_HEIGHT - MIN_HEIGHT))


func is_crawling() -> bool:
	return height < STOOP_HEIGHT - 0.05


## Strefa wspinania (otwór w pokładzie, drabinka): bez grawitacji, W/S
## w górę lub w dół (patrząc w dół W schodzi), w poziomie wolniej.
func _climb_move(interior: InteriorData) -> bool:
	if interior == null or state == State.FALLEN:
		return false
	var feet: Vector3 = position - Vector3(0.0, 0.5 * height, 0.0)
	if not interior.in_climb_zone(feet + Vector3(0.0, 0.05, 0.0)):
		return false
	climbing = true
	var basis_yaw: Basis = Basis(Vector3.UP, look_yaw)
	var dir: Vector3 = basis_yaw * Vector3(move_input.x, 0.0, -move_input.y)
	if dir.length() > 1.0:
		dir = dir.normalized()
	var up: float = move_input.y * (-1.0 if look_pitch < -0.3 else 1.0)
	velocity = dir * WALK_SPEED * 0.45 * crouch_speed_factor() + Vector3.UP * up * CLIMB_SPEED
	_slip_velocity = Vector3.ZERO
	if state != State.STANDING:
		_set_state(State.STANDING)
	move_and_slide()
	return true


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
		factor *= crouch_speed_factor()
		if holding:
			factor = minf(factor, 0.5)
		var basis_yaw: Basis = Basis(Vector3.UP, look_yaw)
		var dir: Vector3 = basis_yaw * Vector3(move_input.x, 0.0, -move_input.y)
		if dir.length() > 1.0:
			dir = dir.normalized()
		walk = dir * WALK_SPEED * factor
	velocity = walk + _slip_velocity + up * minf(vertical, 0.0)


## Pochylanie: wysokość kapsuły dopasowana do sufitu nad postacią i przed
## nią (w kierunku ruchu, gęsto, żeby nie przegapić cienkiej górnej belki
## drzwi grodzi), stopy zostają na podłodze. Promienie w górę od kolan.
func _update_stoop() -> void:
	var hull: HullSpace = get_parent() as HullSpace
	if hull == null or not hull.space.is_valid():
		return
	var ds: PhysicsDirectSpaceState3D = PhysicsServer3D.space_get_direct_state(hull.space)
	if ds == null:
		return
	var feet: float = position.y - 0.5 * height
	var offsets: Array[Vector3] = [Vector3.ZERO, Vector3(RADIUS, 0, 0), Vector3(-RADIUS, 0, 0),
			Vector3(0, 0, RADIUS), Vector3(0, 0, -RADIUS), Vector3(0.7 * RADIUS, 0, 0.7 * RADIUS),
			Vector3(-0.7 * RADIUS, 0, 0.7 * RADIUS), Vector3(0.7 * RADIUS, 0, -0.7 * RADIUS),
			Vector3(-0.7 * RADIUS, 0, -0.7 * RADIUS)]
	var flat: Vector3 = Vector3(velocity.x, 0.0, velocity.z)
	# Zamierzony kierunek (W/S/A/D), gdy ruch stoi: przy krawędzi niskiego
	# stropu (wejście do tunelu) postać najpierw się schyla, potem rusza.
	if move_input.length() > 0.1:
		var want: Vector3 = Basis(Vector3.UP, look_yaw) * Vector3(move_input.x, 0.0, -move_input.y)
		flat = want.normalized() * maxf(flat.length(), WALK_SPEED * 0.5)
	if flat.length() > 0.05:
		var reach: float = RADIUS + flat.length() * STOOP_LOOKAHEAD_S
		var d: float = 0.05
		while d <= reach + 0.001:
			offsets.append(flat.normalized() * d)
			d += 0.05
	var room: float = HEIGHT
	for off: Vector3 in offsets:
		# Promień startuje nisko (tunel ma 0.66 m), ale dalej od stóp wyżej,
		# żeby rampa lub stopień przed postacią nie udawały sufitu.
		var start: float = minf(0.5 * MIN_HEIGHT + Vector2(off.x, off.z).length(), 0.5 * STOOP_HEIGHT)
		var from: Vector3 = Vector3(position.x + off.x, feet + start, position.z + off.z)
		var q: PhysicsRayQueryParameters3D = PhysicsRayQueryParameters3D.create(from,
				Vector3(from.x, feet + HEIGHT + HEAD_CLEARANCE, from.z), collision_mask, [get_rid()])
		var hit: Dictionary = ds.intersect_ray(q)
		if not hit.is_empty():
			room = minf(room, (hit.position as Vector3).y - feet - HEAD_CLEARANCE)
	var h: float = clampf(room, MIN_HEIGHT, HEIGHT)
	if absf(h - height) > 0.005:
		_set_height(h)


func _set_height(h: float) -> void:
	position.y += 0.5 * (h - height)
	height = h
	_capsule.height = h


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


## Stanowisko, w którego pole siadania (mała kula na siedzisku, patrz
## InteriorData.pick_point) celuje promień z oka, o ile postać stoi przy jego
## wejściu (max_distance) i pole jest w zasięgu ręki; -1 = żadne. Przy kilku
## trafieniach wygrywa najbliższe oka.
func aimed_station(origin: Vector3, dir: Vector3, reach: float = SEAT_PICK_REACH_M,
		max_distance: float = 1.2) -> int:
	var interior: InteriorData = aircraft.aircraft_data.interior
	if interior == null:
		return -1
	var best: int = -1
	var best_t: float = reach
	var r: float = InteriorData.SEAT_PICK_RADIUS_M
	for i: int in interior.station_positions.size():
		if interior.access_point(i).distance_to(position) > max_distance:
			continue
		var pp: Vector3 = interior.pick_point(i)
		# Trzeba stać tuż przy polu, a nie tylko na nie patrzeć: fotel górnej
		# wieżyczki jest na wysokości oczu na końcu przejścia przez komorę
		# bombową i łapał się z pomostu.
		if Vector2(pp.x - position.x, pp.z - position.z).length() > SEAT_PICK_NEAR_M:
			continue
		var to: Vector3 = pp - origin
		var t: float = to.dot(dir)
		if t <= 0.0 or t > best_t:
			continue
		if (to - dir * t).length() <= r:
			best = i
			best_t = t
	return best


## Siada na wskazanym stanowisku, jeśli jego wejście jest w zasięgu.
func sit_at(i: int, max_distance: float = 1.2) -> bool:
	var interior: InteriorData = aircraft.aircraft_data.interior
	if interior == null or i < 0 or i >= interior.station_positions.size():
		return false
	if interior.access_point(i).distance_to(position) > max_distance:
		return false
	_sit(i)
	return true


## Siada na stanowisku (indeks w InteriorData), jeśli jego wejście jest w zasięgu.
## Stanowiska z osobnym wejściem (nos, ogon) zajmuje się przez właz.
func try_sit(max_distance: float = 1.2) -> bool:
	var best: int = nearest_station(max_distance)
	if best < 0:
		return false
	_sit(best)
	return true


func _sit(best: int) -> void:
	var interior: InteriorData = aircraft.aircraft_data.interior
	seat_index = best
	look_yaw = deg_to_rad(interior.station_yaw_deg[best])
	look_pitch = 0.0
	_slip_velocity = Vector3.ZERO
	velocity = Vector3.ZERO
	_set_state(State.SEATED)
	_hold_seat()


func stand_up() -> void:
	if state != State.SEATED:
		return
	var interior: InteriorData = aircraft.aircraft_data.interior
	var seat: Vector3 = interior.station_positions[seat_index]
	var access: Vector3 = interior.access_point(seat_index)
	var target: Vector3
	if access != seat:
		# Wyjście włazem: stoi się tam, skąd się weszło.
		target = access + Vector3(0.0, 0.25, 0.0)
	else:
		# Wstań w przejściu: obok fotela w stronę osi kadłuba (fotele pilotów:
		# do tyłu, między fotele; radio: w prawo, na środek).
		var yaw: float = deg_to_rad(interior.station_yaw_deg[seat_index])
		var back: Vector3 = Basis(Vector3.UP, yaw) * Vector3(0.0, 0.0, 0.6)
		target = Vector3(0.0 if absf(back.x) < 0.1 else seat.x + back.x, seat.y + 0.25, seat.z + back.z)
		# Nie nad otworem z drabinką (za fotelami pilotów): po stronie fotela,
		# między fotelami (stamtąd też się siada).
		for i: int in mini(interior.climb_centers.size(), interior.climb_sizes.size()):
			var c: Vector3 = interior.climb_centers[i]
			var h: Vector3 = 0.5 * interior.climb_sizes[i]
			if absf(target.x - c.x) <= h.x + 0.2 and absf(target.z - c.z) <= h.z + 0.2:
				target.z = c.z + signf(seat.z - c.z) * (h.z + 0.2)
	_place_standing(target)
	seat_index = -1
	_set_state(State.STANDING)


## Stawia postać na podłodze pod `p` z wysokością, która mieści się pod
## stropem (w ogonie i tunelu na czworakach): kapsuła nie może zacząć
## w podłodze ani w suficie, bo fizyka wypchnęłaby ją poza kadłub.
func _place_standing(p: Vector3) -> void:
	var hull: HullSpace = get_parent() as HullSpace
	var ds: PhysicsDirectSpaceState3D = null
	if hull != null and hull.space.is_valid():
		ds = PhysicsServer3D.space_get_direct_state(hull.space)
	if ds == null:
		position = p
		return
	var down: PhysicsRayQueryParameters3D = PhysicsRayQueryParameters3D.create(p + Vector3(0.0, 0.3, 0.0),
			p - Vector3(0.0, 2.5, 0.0), collision_mask, [get_rid()])
	var hit: Dictionary = ds.intersect_ray(down)
	if hit.is_empty():
		position = p
		return
	var floor_y: float = (hit.position as Vector3).y
	var up: PhysicsRayQueryParameters3D = PhysicsRayQueryParameters3D.create(
			Vector3(p.x, floor_y + 0.05, p.z), Vector3(p.x, floor_y + HEIGHT + HEAD_CLEARANCE, p.z),
			collision_mask, [get_rid()])
	var top: Dictionary = ds.intersect_ray(up)
	var room: float = HEIGHT
	if not top.is_empty():
		room = (top.position as Vector3).y - floor_y - HEAD_CLEARANCE
	var h: float = clampf(room, MIN_HEIGHT, HEIGHT)
	height = h
	_capsule.height = h
	position = Vector3(p.x, floor_y + 0.5 * h + 0.02, p.z)
	velocity = Vector3.ZERO


func station_name() -> String:
	if seat_index < 0:
		return ""
	return aircraft.aircraft_data.interior.station_names[seat_index]


func _hold_seat() -> void:
	var interior: InteriorData = aircraft.aircraft_data.interior
	if height != HEIGHT:
		height = HEIGHT
		_capsule.height = HEIGHT
	position = interior.station_positions[seat_index]
	velocity = Vector3.ZERO
