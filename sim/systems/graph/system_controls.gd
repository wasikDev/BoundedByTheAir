## Położenia przełączników, zaworów i dźwigni instalacji (id -> wartość).
## Ustawiają je stanowiska (lokalnie albo przez `switch_intent` z sieci),
## instalacje tylko czytają.
class_name SystemControls
extends RefCounted

var _values: Dictionary = {}
## Replikacja (S8): klucze zmienione od ostatniego `take_changes()` i licznik
## zmian. Host wysyła zmiany (albo `snapshot()` dołączającemu), klient
## stosuje je `apply()`; przyciski chwilowe też przechodzą (0/1).
var revision: int = 0
var _changed: Dictionary = {}


func set_value(id: StringName, value: float) -> void:
	if _values.has(id) and float(_values[id]) == value:
		return
	_values[id] = value
	_changed[id] = true
	revision += 1


## Zmiany od ostatniego wywołania: id -> wartość (do wysłania w sieci).
func take_changes() -> Dictionary:
	var out: Dictionary = {}
	for id: Variant in _changed:
		out[id] = _values[id]
	_changed.clear()
	return out


## Cały stan (dołączający gracz, zapis gry).
func snapshot() -> Dictionary:
	return _values.duplicate()


## Stosuje zmiany albo zrzut z sieci (bez ponownego zgłaszania ich jako zmian).
func apply(values: Dictionary) -> void:
	for k: Variant in values:
		var id: StringName = StringName(str(k))
		var v: float = float(values[k])
		if not _values.has(id) or float(_values[id]) != v:
			_values[id] = v
			revision += 1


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
		set_value(id, 0.0)
		return true
	return false


func load_defaults(defaults: Dictionary) -> void:
	for k: Variant in defaults:
		_values[StringName(str(k))] = float(defaults[k])
	_changed.clear()
