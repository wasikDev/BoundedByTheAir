## Baza elementu grafu instalacji: identyfikator, położenie, strefa,
## sprawność i aktywne usterki (najwyżej jedna usterka danego rodzaju).
class_name SystemElement
extends RefCounted

var id: StringName = &""
var position: Vector3 = Vector3.ZERO
var zone: StringName = &""
var health: float = 1.0
## SystemFault.Kind -> SystemFault
var faults: Dictionary = {}


func add_fault(f: SystemFault) -> void:
	faults[f.kind] = f


func clear_fault(kind: SystemFault.Kind) -> void:
	faults.erase(kind)


func has_fault(kind: SystemFault.Kind) -> bool:
	return faults.has(kind)


func fault_value(kind: SystemFault.Kind, default_value: float) -> float:
	var f: SystemFault = faults.get(kind) as SystemFault
	return f.value if f != null else default_value
