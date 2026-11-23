## Tymczasowy napęd M1 (patrz ThrustData). Zastąpi go Engine+Propeller w M2.
class_name SimpleThrust
extends RefCounted

var data: ThrustData
var last_thrust_n: float = 0.0


func _init(p_data: ThrustData) -> void:
	data = p_data


func thrust(throttle: float, airspeed: float, altitude_m: float) -> float:
	var power_factor: float = 1.0
	if altitude_m > data.critical_altitude_m:
		power_factor = ISA.density(altitude_m) / ISA.density(data.critical_altitude_m)
	var power_limited: float = data.shaft_power_w * data.propeller_efficiency / maxf(airspeed, 1.0)
	last_thrust_n = clampf(throttle, 0.0, 1.0) * power_factor * minf(data.static_thrust_n, power_limited)
	return last_thrust_n
