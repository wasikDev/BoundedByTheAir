## Pomocniczy autopilot do testów i do utrzymania samolotu w locie, gdy
## nikt nie siedzi za sterami w M1. To NIE jest autopilot C-1/AFCE (M5).
## Regulatory PID: wysokość -> pochylenie -> ster wysokości,
## kurs -> przechylenie -> lotki, ślizg -> ster kierunku, prędkość -> gaz.
class_name TestAutopilot
extends RefCounted

var target_altitude: float = 3000.0
var target_heading_deg: float = 0.0
var target_airspeed: float = 75.0
## Opcjonalne nadpisanie: stałe przechylenie (np. zakręt 2 g = 60°).
var bank_override_deg: float = NAN
var pitch_override_deg: float = NAN
var hold_speed: bool = true

var _pitch_i: float = 0.0
var _speed_i: float = 0.0


var _trim_i: float = 0.0


func update(fm: FlightModel, dt: float) -> void:
	var b: Basis = fm.state.basis()
	var fwd: Vector3 = -b.z
	var pitch: float = rad_to_deg(asin(clampf(fwd.y, -1.0, 1.0)))
	var bank: float = rad_to_deg(atan2(-b.x.y, b.y.y))
	var heading: float = rad_to_deg(atan2(fwd.x, -fwd.z))
	var vs: float = fm.state.velocity.y
	var alt_err: float = target_altitude - fm.state.altitude()
	var bank_cmd: float = clampf(wrapf(target_heading_deg - heading, -180.0, 180.0) * 1.0, -25.0, 25.0)
	if not is_nan(bank_override_deg):
		bank_cmd = bank_override_deg
	# Ster wysokości reguluje przeciążenie: n potrzebne do utrzymania
	# zadanej prędkości pionowej, podzielone przez cos(przechylenia).
	var vs_cmd: float = clampf(alt_err * 0.15, -8.0, 8.0)
	var cos_bank: float = maxf(cos(deg_to_rad(bank)), 0.3)
	var n_cmd: float = clampf((1.0 + (vs_cmd - vs) * 0.05) / cos_bank, -0.5, 3.0)
	if not is_nan(pitch_override_deg):
		n_cmd = clampf(1.0 + (pitch_override_deg - pitch) * 0.1, -0.5, 3.0)
	var n_err: float = n_cmd - fm.load_factor_body().y
	_pitch_i = clampf(_pitch_i + n_err * dt * 0.6, -1.0, 1.0)
	var q: float = fm.state.angular_velocity.x
	fm.controls.elevator = clampf(_pitch_i + n_err * 0.25 - q * 0.8, -1.0, 1.0)
	# Przecięta linka steru wysokości: ster pływa, ale klapka trymu (osobne
	# linki) ustawia jego położenie swobodne - jak załoga B-17, autopilot
	# leci wtedy trymerem (wcześniej samolot nurkował po jednej linii).
	var ch: ControlChannel = fm.airframe.channel(&"elevator") if fm.airframe != null else null
	if ch != null and (ch.run_pos.cut or ch.run_neg.cut):
		_trim_i = clampf(_trim_i + (n_err * 0.5 - q * 0.6) * dt, -1.0, 1.0)
		fm.controls.elevator_trim = _trim_i
	else:
		_trim_i = fm.controls.elevator_trim
	var p: float = rad_to_deg(fm.state.angular_velocity.z)
	fm.controls.aileron = clampf((bank_cmd - bank) * 0.04 + p * 0.03, -1.0, 1.0)
	fm.controls.rudder = clampf(fm.beta_deg * 0.15 - rad_to_deg(fm.state.angular_velocity.y) * 0.0, -1.0, 1.0)
	if hold_speed:
		var sp_err: float = target_airspeed - fm.airspeed_true
		_speed_i = clampf(_speed_i + sp_err * dt * 0.02, -0.5, 0.5)
		fm.controls.set_all_throttles(clampf(0.6 + sp_err * 0.05 + _speed_i, 0.0, 1.0))


static func bank_deg(fm: FlightModel) -> float:
	var b: Basis = fm.state.basis()
	return rad_to_deg(atan2(-b.x.y, b.y.y))


static func pitch_deg(fm: FlightModel) -> float:
	return rad_to_deg(asin(clampf(-fm.state.basis().z.y, -1.0, 1.0)))
