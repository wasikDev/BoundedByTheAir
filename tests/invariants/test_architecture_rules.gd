## Reguły architektury z docs/ARCHITECTURE.md pilnowane testem.
extends GdUnitTestSuite

## Czysta symulacja i rdzeń nie mogą zależeć od warstw sceny i sieci,
## żeby dało się je testować headless i przenieść do C#/C++.
const PURE_DIRS: PackedStringArray = ["res://core", "res://sim"]
const FORBIDDEN: PackedStringArray = ["res://nodes", "res://scenes", "res://net"]
## Typy węzłów i singletony, których czysta warstwa nie może używać.
const FORBIDDEN_TOKENS: PackedStringArray = ["extends Node", "get_tree()", "get_node(", "$"]


func test_pure_layers_do_not_reference_scene_or_net() -> void:
	for dir_path: String in PURE_DIRS:
		for path: String in _find_gd(dir_path):
			var src: String = FileAccess.get_file_as_string(path)
			for bad: String in FORBIDDEN:
				assert_bool(src.contains(bad)).override_failure_message("%s odwołuje się do %s" % [path, bad]).is_false()
			for token: String in FORBIDDEN_TOKENS:
				assert_bool(_code_contains(src, token)).override_failure_message("%s używa '%s' (warstwa czysta)" % [path, token]).is_false()


func test_project_settings_match_architecture() -> void:
	# Krok fizyki 60 Hz, model lotu 120 Hz (pod-kroki w AircraftNode).
	assert_int(ProjectSettings.get_setting("physics/common/physics_ticks_per_second")).is_equal(60)
	assert_float(AircraftNode.FM_RATE_HZ).is_equal(120.0)
	assert_bool(ProjectSettings.get_setting("physics/common/physics_interpolation")).is_true()
	assert_str(ProjectSettings.get_setting("physics/3d/physics_engine")).is_equal("Jolt Physics")
	# 2 = błąd: każda deklaracja musi mieć typ.
	assert_int(ProjectSettings.get_setting("debug/gdscript/warnings/untyped_declaration")).is_equal(2)


## Pomija komentarze i treść stringów w prosty sposób: patrzy tylko na
## część linii przed '#'.
static func _code_contains(src: String, token: String) -> bool:
	for line: String in src.split("\n"):
		var code: String = line.split("#")[0]
		if token == "$":
			# '$' jako skrót get_node, nie wewnątrz stringa formatującego.
			var stripped: String = code.strip_edges()
			if stripped.begins_with("$") or code.contains(" $") or code.contains("($"):
				return true
		elif code.contains(token):
			return true
	return false


static func _find_gd(dir_path: String) -> PackedStringArray:
	var out: PackedStringArray = PackedStringArray()
	var dir: DirAccess = DirAccess.open(dir_path)
	if dir == null:
		return out
	for sub: String in dir.get_directories():
		out.append_array(_find_gd(dir_path.path_join(sub)))
	for f: String in dir.get_files():
		if f.ends_with(".gd"):
			out.append(dir_path.path_join(f))
	return out
