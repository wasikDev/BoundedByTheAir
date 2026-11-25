## Kontakt z ziemią: koła z amortyzatorami, hamulce, kółko ogonowe
## (samonastawne albo zablokowane), płozy przy lądowaniu na brzuchu,
## chowanie podwozia silnikiem elektrycznym.
##
## Płaska ziemia na wysokości `ground_elevation_m` (teren od M7: TODO).
class_name LandingGear
extends RefCounted

## Szerokość strefy poślizgu opony [m/s] (tanh): mniejsza = sztywniej.
const SLIP_LONG: float = 0.1
const SLIP_LAT: float = 0.15
## Dobicie amortyzatora: sztywność razy tyle po wyczerpaniu skoku.
const BOTTOM_FACTOR: float = 10.0

var gears: Array[GearData] = []
## 0 = schowane, 1 = wysunięte.
var extension: float = 1.0
## Czas pełnego wysunięcia/schowania [s] (HIST-TODO).
var cycle_time_s: float = 20.0
var ground_elevation_m: float = 0.0
## Hamowanie z instalacji hydraulicznej (ciśnienie w cylindrach L/P jako
## ułamek pełnego hamowania); ujemne = wprost z pedałów (bez instalacji).
var brake_from_systems: Vector2 = Vector2(-1.0, -1.0)

# --- wyjścia ostatniego kroku ---
var compression: PackedFloat32Array = PackedFloat32Array()
var normal_force: PackedFloat32Array = PackedFloat32Array()
var weight_on_wheels: bool = false
## Kontakt płóz (kadłub na ziemi).
var belly_contact: bool = false
var force_body: Vector3 = Vector3.ZERO
var moment_body: Vector3 = Vector3.ZERO


func _init(p_gears: Array[GearData]) -> void:
	gears = p_gears
	compression.resize(gears.size())
	normal_force.resize(gears.size())


func step_motor(dt: float, gear_down: bool) -> void:
	extension = move_toward(extension, 1.0 if gear_down else 0.0, dt / cycle_time_s)


## Siły od ziemi w układzie samolotu (względem CG).
func compute(state: RigidState, cg: Vector3, c: ControlInputs) -> void:
	force_body = Vector3.ZERO
	moment_body = Vector3.ZERO
	weight_on_wheels = false
	belly_contact = false
	var b: Basis = state.basis()
	var bt: Basis = b.transposed()
	var base_y: float = state.position.y
	var fwd_body: Vector3 = Vector3.FORWARD
	for i: int in gears.size():
		var g: GearData = gears[i]
		compression[i] = 0.0
		normal_force[i] = 0.0
		var active: bool = g.kind == GearData.Kind.SKID or not g.retractable or extension >= 0.999
		if not active:
			continue
		var r: Vector3 = g.position - cg
		var p_world_y: float = base_y + (b * r).y
		var d: float = ground_elevation_m - p_world_y
		if d <= 0.0:
			continue
		var v_world: Vector3 = state.velocity + b * state.angular_velocity.cross(r)
		var s: float = minf(d, g.travel_m)
		var n: float = g.spring_n_m * s - g.damper_n_s_m * v_world.y
		if d > g.travel_m:
			n += g.spring_n_m * BOTTOM_FACTOR * (d - g.travel_m)
		n = maxf(n, 0.0)
		compression[i] = s
		normal_force[i] = n
		if g.kind == GearData.Kind.SKID:
			belly_contact = true
		else:
			weight_on_wheels = true
		# Kierunek toczenia: oś samolotu rzutowana na ziemię.
		var fwd: Vector3 = b * fwd_body
		fwd.y = 0.0
		if fwd.length_squared() < 1e-6:
			fwd = Vector3.FORWARD
		fwd = fwd.normalized()
		var side: Vector3 = fwd.cross(Vector3.UP)
		var v_long: float = v_world.dot(fwd)
		var v_lat: float = v_world.dot(side)
		var mu_long: float = g.rolling_mu
		var mu_lat: float = g.side_mu
		if g.kind == GearData.Kind.SKID:
			mu_long = g.side_mu
		else:
			mu_long += g.brake_mu * _brake(c, g.brake_side, brake_from_systems)
		if g.castering and not c.tailwheel_lock:
			mu_lat = 0.03
		var f_world: Vector3 = Vector3.UP * n \
				- fwd * (n * mu_long * tanh(v_long / SLIP_LONG)) \
				- side * (n * mu_lat * tanh(v_lat / SLIP_LAT))
		var f_body: Vector3 = bt * f_world
		force_body += f_body
		moment_body += r.cross(f_body)


## Opór wysuniętych goleni (siła w układzie samolotu).
func drag_body(v_air_body: Vector3, rho: float) -> Vector3:
	var area: float = 0.0
	for g: GearData in gears:
		if g.retractable:
			area += g.drag_area_m2 * extension
		elif g.kind != GearData.Kind.SKID:
			area += g.drag_area_m2
	var speed: float = v_air_body.length()
	if speed < 0.5 or area <= 0.0:
		return Vector3.ZERO
	return -v_air_body / speed * (0.5 * rho * speed * speed * area)


static func _brake(c: ControlInputs, side: int, hyd: Vector2) -> float:
	if hyd.x >= 0.0 and side != 0:
		return hyd.x if side < 0 else hyd.y
	var pedal: float = 0.0
	if side < 0:
		pedal = c.brake_left
	elif side > 0:
		pedal = c.brake_right
	return maxf(pedal, 1.0 if c.parking_brake and side != 0 else 0.0)
