## Położenia przełączników, zaworów i dźwigni instalacji (id -> wartość).
## Ustawiają je stanowiska (lokalnie albo przez `switch_intent` z sieci),
## instalacje tylko czytają.
class_name SystemControls
extends RefCounted

var _values: Dictionary = {}


func set_value(id: StringName, value: float) -> void:
	_values[id] = value


func get_value(id: StringName, default_value: float = 0.0) -> float:
	return float(_values.get(id, default_value))


func has(id: StringName) -> bool:
	return _values.has(id)


## Przełącznik: pusty id albo brak wartości = `default_on`.
func is_on(id: StringName, default_on: bool = true) -> bool:
	if id == &"" or not _values.has(id):
		return default_on
	return float(_values[id]) >= 0.5


## Przycisk chwilowy: zwraca true raz i zeruje wartość.
func consume(id: StringName) -> bool:
	if get_value(id) >= 0.5:
		_values[id] = 0.0
		return true
	return false


func load_defaults(defaults: Dictionary) -> void:
	for k: Variant in defaults:
		_values[StringName(str(k))] = float(defaults[k])
