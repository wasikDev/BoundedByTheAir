## Kadłub użytkownika ze stanowiskami (paczka R75, po tools/import_fuselage.py:
## już w układzie samolotu). Zastępuje proceduralne poszycie, grodzie
## i bryły-detale wnętrza (InteriorBuilder) oraz kadłub modelu zewnętrznego
## (skrzydła, silniki i usterzenie zostają z modelu zewnętrznego).
##
## Tu: stonowane materiały (jak w RadioRoom/BombBay), dwustronna farba
## poszycia (fuselage_skin.gdshader: wnętrze zielone, z zewnątrz jak skrzydła),
## ukrycie części, które dają moduły stanowisk z logiką (kokpit: tablica,
## pulpit, wolanty i pedały z CockpitModel; radio: radiostacja z RadioRoom),
## i przełączanie detali wnętrza (w widoku z zewnątrz zostaje bryła).
class_name FuselageModel
extends Node3D

const MODEL_PATH: String = "res://assets/models/b17g/fuselage/b17f_fuselage.glb"
const SKIN_SHADER: Shader = preload("res://nodes/aircraft/fuselage_skin.gdshader")
## Przesunięcie modelu w imporcie (tools/import_fuselage.py, OFFSET).
const MODEL_OFFSET: Vector3 = Vector3(0.0, -1.0, -4.95)
## Kokpit: tablica R58, wolanty R59/Wolant, pedały R64, pulpit R62/R63/R65,
## resztki tablicy i panel sufitowy R32 oraz fotele pilotów zastępuje model
## kokpitu z ruchomymi częściami i przyrządami (Cockpit/CockpitModel).
const COCKPIT_PARTS: PackedStringArray = ["R58_", "R59_", "Wolant_", "R64_", "R62_", "R63_", "R65_", "R32_",
		"Fotel_pilota_"]
## Radiostacja R33 = zespoły modelu pomieszczenia radia (te same nazwy części,
## skala 0.8); żywe gałki i wskazówki ma RadioRoom.
const RADIO_PARTS: PackedStringArray = ["R33_Radio_"]
## Bryła widoczna z zewnątrz: poszycie, szyby z ramami, wieżyczki, karabiny.
const EXTERIOR_PARTS: PackedStringArray = ["Skin", "Windshield_", "Side_front_", "Side_rear_", "Roof_", "Nose_",
		"R69_", "R70_", "R71_Gorna", "R71_Dolna", "R71_Ogon", "R72_Gorna", "R72_Dolna", "R72_Ogon", "R73_Rekwizyt",
		"Prop_", "R73_Rama", "R73_Uszczelka"]

var model: Node3D
var skin: MeshInstance3D
## Siatki tylko do wnętrza (chowane w widoku z zewnątrz).
var _interior_meshes: Array[MeshInstance3D] = []


static func available(path: String = MODEL_PATH) -> bool:
	return path != "" and ResourceLoader.exists(path)


## `hide_cockpit` / `hide_radio`: części zastępowane przez moduły stanowisk.
func build(path: String = MODEL_PATH, hide_cockpit: bool = true, hide_radio: bool = true) -> void:
	name = "Fuselage"
	model = (load(path) as PackedScene).instantiate() as Node3D
	model.name = "Model"
	add_child(model)
	var hidden: PackedStringArray = PackedStringArray()
	if hide_cockpit:
		hidden.append_array(COCKPIT_PARTS)
	if hide_radio:
		hidden.append_array(RADIO_PARTS)
	var cache: Dictionary = {}
	for n: Node in model.find_children("*", "MeshInstance3D", true, false):
		var mi: MeshInstance3D = n as MeshInstance3D
		var nm: String = String(mi.name)
		if _matches(nm, hidden):
			mi.queue_free()
			continue
		if nm == "Skin":
			skin = mi
			_skin_material(mi)
		else:
			_tame_materials(mi, cache)
		if not _matches(nm, EXTERIOR_PARTS):
			_interior_meshes.append(mi)
	# Kamery i inne puste węzły podglądu z Blendera nie są potrzebne.
	for c: Node in model.find_children("*", "Camera3D", true, false):
		c.queue_free()


static func _matches(nm: String, prefixes: PackedStringArray) -> bool:
	for p: String in prefixes:
		if nm.begins_with(p):
			return true
	return false


## Detale wnętrza: w widoku z zewnątrz chowane (bryła kadłuba zostaje).
func set_detail_visible(on: bool) -> void:
	for mi: MeshInstance3D in _interior_meshes:
		if is_instance_valid(mi):
			mi.visible = on


## Chowa rekwizyty (siatki o nazwach zaczynających się od prefiksów), np.
## karabiny zastąpione ruchomymi FlexibleGun.
func hide_props(prefixes: PackedStringArray) -> void:
	for n: Node in model.find_children("*", "MeshInstance3D", true, false):
		if _matches(String(n.name), prefixes):
			(n as Node3D).visible = false


## Siatki poszycia, w których BombBay wycina spód przy otwartych drzwiach.
func bay_cut_meshes() -> Array[GeometryInstance3D]:
	var out: Array[GeometryInstance3D] = []
	if skin != null:
		out.append(skin)
	return out


func _skin_material(mi: MeshInstance3D) -> void:
	var sm: ShaderMaterial = ShaderMaterial.new()
	sm.shader = SKIN_SHADER
	var src: StandardMaterial3D = mi.get_active_material(0) as StandardMaterial3D
	if src != null:
		sm.set_shader_parameter("inside_albedo", _paint(src.albedo_color.srgb_to_linear()))
	sm.set_shader_parameter("offset", MODEL_OFFSET)
	for s: int in mi.mesh.get_surface_count():
		mi.set_surface_override_material(s, sm)


## Farba wnętrza ciemniejsza i matowa (jak w RadioRoom: w jasnej scenie
## kolory autora wychodziły blado).
static func _paint(c: Color) -> Color:
	return c.darkened(0.15)


## Kolory bez tekstur autor dobierał jako sRGB, a glTF/Godot traktuje je
## jako liniowe (wychodziły blade): przeliczenie, mniej metalu, matowiej.
static func _tame_materials(mi: MeshInstance3D, cache: Dictionary) -> void:
	for s: int in mi.mesh.get_surface_count():
		var src: StandardMaterial3D = mi.mesh.surface_get_material(s) as StandardMaterial3D
		if src == null:
			continue
		if not cache.has(src):
			var m: StandardMaterial3D = src.duplicate() as StandardMaterial3D
			if m.albedo_texture == null:
				m.albedo_color = m.albedo_color.srgb_to_linear()
			if m.transparency == BaseMaterial3D.TRANSPARENCY_DISABLED:
				m.metallic = minf(m.metallic, 0.5) * 0.7
				m.roughness = maxf(m.roughness, 0.5)
			else:
				# Szyby: prawie przezroczyste, bez cieni na wnętrzu.
				m.albedo_color.a = minf(m.albedo_color.a, 0.18)
				m.roughness = 0.05
			m.cull_mode = BaseMaterial3D.CULL_DISABLED
			m.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS_ANISOTROPIC
			cache[src] = m
		mi.set_surface_override_material(s, cache[src])
		if (cache[src] as StandardMaterial3D).transparency != BaseMaterial3D.TRANSPARENCY_DISABLED:
			mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
