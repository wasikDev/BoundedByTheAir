## Model lotu (FDM): sumuje siły paneli i napędów, integruje stan 6DOF.
##
## Integrator: semi-implicit Euler (najpierw prędkości, potem położenie),
## orientacja przez mnożenie kwaternionu przez obrót o omega*dt. Przy kroku
## 1/120 s to stabilne i tanie; RK4 można dodać jako przełącznik, jeśli
## testy energii/precyzji to wykażą.
##
## Uproszczenia M1 (jawne): płaska Ziemia, stała masa i bezwładność
## (MassModel w M2), brak kontaktu z ziemią (M2), napęd tymczasowy.
class_name FlightModel
extends RefCounted

const G: float = 9.80665
const GRAVITY_WORLD: Vector3 = Vector3(0.0, -G, 0.0)

var data: AircraftData
var state: RigidState = RigidState.new()
var controls: ControlInputs = ControlInputs.new()
var atmosphere: Atmosphere
var panels: Array[AeroPanel] = []
var thrusters: Array[SimpleThrust] = []
var mass: float
var inertia: Vector3
var cg: Vector3
## Wartości z ostatniego kroku.
var last_force_body: Vector3 = Vector3.ZERO
var last_moment_body: Vector3 = Vector3.ZERO
var airspeed_true: float = 0.0
var alpha_deg: float = 0.0
var beta_deg: float = 0.0

var _moment_out: Array[Vector3] = [Vector3.ZERO]


func _init(p_data: AircraftData, p_atmosphere: Atmosphere = null) -> void:
	data = p_data
	atmosphere = p_atmosphere if p_atmosphere != null else Atmosphere.new()
	mass = p_data.flight_mass_kg
	inertia = p_data.inertia_kgm2
	cg = p_data.cg_position
	for s: SurfaceData in p_data.surfaces:
		panels.append(AeroPanel.new(s))
	for t: ThrustData in p_data.thrusters:
		thrusters.append(SimpleThrust.new(t))
	controls.set_all_throttles(0.0, thrusters.size())


## Ustawia lot poziomy na kursie -Z z prędkością `speed` na wysokości `altitude`.
func reset_level(altitude: float, speed: float, heading_deg: float = 0.0) -> void:
	state = RigidState.new()
	state.position = DVec3.new(0.0, altitude, 0.0)
	state.orientation = Quaternion(Vector3.UP, deg_to_rad(-heading_deg))
	state.velocity = state.basis() * Vector3.FORWARD * speed
	for p: AeroPanel in panels:
		p.separation = 0.0
		p.stalled = false


## Prędkość punktu samolotu (r w układzie samolotu, względem odniesienia)
## względem powietrza, w układzie samolotu.
func point_air_velocity_body(r_body: Vector3, wind_world: Vector3) -> Vector3:
	var b: Basis = state.basis()
	var v_air: Vector3 = b.transposed() * (state.velocity - wind_world)
	return v_air + state.angular_velocity.cross(r_body - cg)


func step(dt: float) -> void:
	controls.clamp_all()
	var b: Basis = state.basis()
	var bt: Basis = b.transposed()
	var alt: float = state.altitude()
	var rho: float = atmosphere.density(alt)
	var wind: Vector3 = atmosphere.wind_at(alt)
	var v_air_body: Vector3 = bt * (state.velocity - wind)
	airspeed_true = v_air_body.length()
	atmosphere.step(dt, alt, airspeed_true)
	alpha_deg = rad_to_deg(atan2(-v_air_body.y, -v_air_body.z))
	beta_deg = rad_to_deg(asin(clampf(v_air_body.x / maxf(airspeed_true, 0.1), -1.0, 1.0)))
	var right_world: Vector3 = b.x
	var force: Vector3 = Vector3.ZERO
	var moment: Vector3 = Vector3.ZERO
	var w: Vector3 = state.angular_velocity
	for p: AeroPanel in panels:
		var s: SurfaceData = p.data
		var r: Vector3 = s.position - cg
		var gust_body: Vector3 = bt * atmosphere.gust(s.gust_side, right_world)
		var v_panel: Vector3 = v_air_body - gust_body + w.cross(r)
		var f: Vector3 = p.compute(v_panel, rho, _deflection_for(s), alpha_deg, dt, _moment_out)
		force += f
		moment += r.cross(f) + _moment_out[0]
	for i: int in thrusters.size():
		var t: SimpleThrust = thrusters[i]
		var throttle: float = controls.throttle[i] if i < controls.throttle.size() else 0.0
		var tf: Vector3 = t.data.direction.normalized() * t.thrust(throttle, airspeed_true, alt)
		force += tf
		moment += (t.data.position - cg).cross(tf)
	last_force_body = force
	last_moment_body = moment
	_integrate(dt, force, moment)


func _deflection_for(s: SurfaceData) -> float:
	match s.control:
		SurfaceData.ControlSurface.ELEVATOR:
			return -controls.elevator * s.control_max_deg
		SurfaceData.ControlSurface.AILERON_LEFT:
			return controls.aileron * s.control_max_deg
		SurfaceData.ControlSurface.AILERON_RIGHT:
			return -controls.aileron * s.control_max_deg
		SurfaceData.ControlSurface.RUDDER:
			# Normalna statecznika +X: siła w prawo na ogonie obraca nos w lewo.
			return -controls.rudder * s.control_max_deg * signf(s.normal.x)
		SurfaceData.ControlSurface.FLAP:
			return controls.flaps * s.control_max_deg
	return 0.0


## Całkowanie pod siłą i momentem w układzie samolotu (względem CG).
func _integrate(dt: float, force_body: Vector3, moment_body: Vector3) -> void:
	var b: Basis = state.basis()
	var accel_world: Vector3 = b * (force_body / mass) + GRAVITY_WORLD
	state.velocity += accel_world * dt
	state.position.add_scaled_vector3_in_place(state.velocity, dt)
	var w: Vector3 = state.angular_velocity
	var iw: Vector3 = inertia * w
	var w_dot: Vector3 = (moment_body - w.cross(iw)) / inertia
	state.angular_velocity = w + w_dot * dt
	var wn: Vector3 = state.angular_velocity
	var angle: float = wn.length() * dt
	if angle > 1e-12:
		state.orientation = (state.orientation * Quaternion(wn.normalized(), angle)).normalized()
	state.accel_body = b.transposed() * accel_world
	state.angular_accel = w_dot


## Przeciążenie odczuwane w CG (siła właściwa / g) w układzie samolotu.
## Lot poziomy: (0, 1, 0); zakręt 60°: (0, 2, 0).
func load_factor_body() -> Vector3:
	return (state.accel_body - state.basis().transposed() * GRAVITY_WORLD) / G


## Prędkość przyrządowa (EAS jako przybliżenie IAS do M2) [m/s].
func indicated_airspeed() -> float:
	return airspeed_true * sqrt(ISA.density_ratio(state.altitude()))
