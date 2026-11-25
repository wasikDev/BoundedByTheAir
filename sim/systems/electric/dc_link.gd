## Połączenie dwóch szyn (przewód, stycznik, zabezpieczenie).
class_name DcLink
extends SystemElement

var d: DcLinkData
var from_i: int = -1
var to_i: int = -1
var protection: CircuitProtection
var closed: bool = true
var current: float = 0.0


func _init(p_data: DcLinkData) -> void:
	d = p_data
	id = p_data.id
	position = p_data.position
	zone = p_data.zone
	if p_data.protection != null:
		protection = CircuitProtection.new(p_data.protection)


func update_state(controls: SystemControls) -> void:
	closed = controls.is_on(d.control, true) and not has_fault(SystemFault.Kind.OPEN) \
		and (protection == null or not protection.blown)
	if has_fault(SystemFault.Kind.STUCK):
		closed = fault_value(SystemFault.Kind.STUCK, 1.0) >= 0.5 and not has_fault(SystemFault.Kind.OPEN)


func conductance() -> float:
	return 1.0 / d.r_ohm if closed else 0.0


func after_solve(va: float, vb: float, dt: float) -> void:
	current = (va - vb) * conductance()
	if protection != null:
		protection.step(current, dt)
