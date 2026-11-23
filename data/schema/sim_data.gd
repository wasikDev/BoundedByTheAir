## Baza wszystkich Resource'ów z danymi symulacji.
##
## Każdy typ danych implementuje `validate()`; test
## `tests/unit/data/test_all_data_valid.gd` ładuje wszystkie pliki .tres
## z `data/` i wymaga pustej listy błędów.
class_name SimData
extends Resource

## Skąd pochodzą liczby (instrukcja, raport, szacunek). Wymagane.
@export_multiline var source: String = ""
## Wartości niepewne historycznie. Niepusta lista trafia do raportu
## walidacji jako HIST-TODO, ale nie jest błędem.
@export var hist_todo: PackedStringArray = PackedStringArray()


## Zwraca listę błędów; pusta lista = dane poprawne.
func validate() -> PackedStringArray:
	var errors: PackedStringArray = PackedStringArray()
	if source.strip_edges().is_empty():
		errors.append("%s: brak pola 'source'" % _label())
	return errors


func _label() -> String:
	return resource_path if not resource_path.is_empty() else get_class()


static func _require_positive(errors: PackedStringArray, label: String, field: String, value: float) -> void:
	if not (value > 0.0):
		errors.append("%s: '%s' musi być > 0 (jest %s)" % [label, field, value])
