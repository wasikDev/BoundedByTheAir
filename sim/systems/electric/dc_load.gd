## Odbiornik DC razem z obwodem (przełącznik, zabezpieczenie, przewód).
## W układzie: przewodność do masy + źródło prądu (SEM wsteczna silnika).
class_name DcLoad
extends SystemElement

var d: DcLoadData
var bus_i: int = -1
var protection: CircuitProtection
var connected: bool = false
var current: float = 0.0
## Silnik: obroty względne 0..~1,1.
var speed: float = 0.0
## Silnik: obciążenie mechaniczne (1 = znamionowe), ustawiane przez
## instalację, która z silnika korzysta (podwozie, wieżyczka, pompa).
var load_factor: float = 1.0
## Napięcie na odbiorniku w ostatnim kroku.
var voltage: float = 0.0

var _g: float = 0.0
var _i_src: float = 0.0


func _init(p_data: DcLoadData) -> void:
	d = p_data
	id = p_data.id
	position = p_data.position
	zone = p_data.zone
	if p_data.protection != null:
		protection = CircuitProtection.new(p_data.protection)


## Moc znamionowa jako rezystancja [Ω].
func nominal_r() -> float:
	return d.nominal_v * d.nominal_v / maxf(d.power_w, 1e-3)


func update_state(v_prev: float, controls: SystemControls) -> void:
	var faulty: bool = not faults.is_empty()
	connected = controls.is_on(d.control, d.default_on) and not (faulty and has_fault(SystemFault.Kind.OPEN)) \
		and (protection == null or not protection.blown)
	_g = 0.0
	_i_src = 0.0
	if not connected:
		return
	var r: float
	match d.kind:
		DcLoadData.Kind.RESISTIVE:
			r = nominal_r()
		DcLoadData.Kind.CONSTANT_POWER:
			if v_prev < d.dropout_v and v_prev > 0.0:
				# Przekaźnik/przetwornica odpada przy zbyt niskim napięciu.
				r = INF
			else:
				var v: float = maxf(v_prev, d.dropout_v)
				r = v * v / maxf(d.power_w, 1e-3)
		DcLoadData.Kind.MOTOR:
			r = d.nominal_v / d.stall_a
	if faulty and has_fault(SystemFault.Kind.SHORT):
		r = fault_value(SystemFault.Kind.SHORT, 0.05)
	if is_inf(r):
		return
	r += d.wire_r_ohm
	_g = 1.0 / r
	if d.kind == DcLoadData.Kind.MOTOR and not (faulty and has_fault(SystemFault.Kind.SHORT)):
		_i_src = back_emf() * _g


func back_emf() -> float:
	var r: float = d.nominal_v / d.stall_a
	return (d.nominal_v - d.run_a * r) * speed


func conductance() -> float:
	return _g


## Prąd wstrzykiwany do szyny (SEM wsteczna silnika).
func injection() -> float:
	return _i_src


## Odłączony, nieruchomy i chłodny odbiornik: krok po rozwiązaniu nic nie
## zmienia (szybka ścieżka dla wyłączonych obwodów).
func is_idle() -> bool:
	if connected or speed > 0.0 or (protection != null and protection.heat > 0.0):
		return false
	voltage = 0.0
	current = 0.0
	return true


func after_solve(v_bus: float, dt: float) -> void:
	voltage = v_bus if connected else 0.0
	current = v_bus * _g - _i_src
	if protection != null:
		protection.step(current, dt)
	if d.kind == DcLoadData.Kind.MOTOR:
		if not faults.is_empty() and has_fault(SystemFault.Kind.SEIZED):
			speed = 0.0
			return
		# Moment ∝ prąd; obciążenie ∝ load_factor × prąd pracy.
		var torque: float = current if connected else 0.0
		var resist: float = load_factor * d.run_a * signf(speed) if speed > 0.0 else 0.0
		var accel: float = (torque - resist) / (d.stall_a * maxf(d.spin_up_s, 0.01)) * 1.5
		if not connected:
			accel = -1.0 / maxf(d.spin_up_s, 0.01) * (1.0 + load_factor)
		speed = maxf(speed + accel * dt, 0.0)
