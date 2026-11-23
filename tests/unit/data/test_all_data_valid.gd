## Ładuje wszystkie Resource'y danych z res://data/aircraft i wymaga,
## żeby `validate()` nie zwróciło błędów. Wpisy HIST-TODO są wypisywane
## jako informacja, nie jako błąd.
extends GdUnitTestSuite

const DATA_ROOT: String = "res://data/aircraft"


func test_all_aircraft_data_is_valid() -> void:
	var files: PackedStringArray = _find_tres(DATA_ROOT)
	assert_array(Array(files)).is_not_empty()
	for path: String in files:
		var res: Resource = load(path)
		assert_object(res).override_failure_message("nie da się załadować %s" % path).is_not_null()
		var data: SimData = res as SimData
		assert_object(data).override_failure_message("%s nie jest SimData" % path).is_not_null()
		var errors: PackedStringArray = data.validate()
		assert_array(Array(errors)).override_failure_message("\n".join(errors)).is_empty()
		for todo: String in data.hist_todo:
			print("HIST-TODO [%s] %s" % [path, todo])


func test_b17g_basic_geometry() -> void:
	var b17: AircraftData = load(DATA_ROOT + "/b17g/aircraft.tres") as AircraftData
	assert_int(b17.crew_stations).is_equal(10)
	# Wydłużenie skrzydła B-17 ~7.6
	assert_float(b17.aspect_ratio()).is_between(7.4, 7.8)


func test_validation_catches_bad_data() -> void:
	var bad: AircraftData = AircraftData.new()
	bad.empty_mass_kg = 1000.0
	bad.max_takeoff_mass_kg = 500.0
	var errors: PackedStringArray = bad.validate()
	assert_array(Array(errors)).is_not_empty()
	assert_bool(" ".join(errors).contains("source")).is_true()
	assert_bool(" ".join(errors).contains("max_takeoff_mass_kg")).is_true()


static func _find_tres(dir_path: String) -> PackedStringArray:
	var out: PackedStringArray = PackedStringArray()
	var dir: DirAccess = DirAccess.open(dir_path)
	if dir == null:
		return out
	for sub: String in dir.get_directories():
		out.append_array(_find_tres(dir_path.path_join(sub)))
	for f: String in dir.get_files():
		if f.ends_with(".tres"):
			out.append(dir_path.path_join(f))
	return out
