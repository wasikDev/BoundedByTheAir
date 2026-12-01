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
## Detale wnętrza (tools/build_interior_details.py), układ samolotu.
const DETAILS_PATH: String = "res://assets/models/b17g/details/interior_details.glb"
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
		"Prop_", "R73_Rama", "R73_Uszczelka", "SperryTop_", "SperryBall_", "Stinger_ext_", "Norden_"]
## Wieżyczka górna Sperry A-1 (paczka użytkownika, wbudowana w b17f_fuselage.glb
## jako węzeł SPERRY_TOP_NODE) i kulowa Sperry (osobny model, środek kuli
## w BALL_CENTER). Części dostają nazwy "<prefiks><grupa>_<część>", np.
## "SperryTop_az_02_Oszklenie_Szyba_01_1__Plexi": "az" obraca się w poziomie
## z wieżyczką, "el" (kula) także w pionie, "fix" stoi (kołnierz górnej).
## Atrapy luf z paczek są usuwane: strzelają karabiny AN/M2 (mg50_detail).
const SPERRY_TOP_NODE: String = "Sperry_A1_Gorna_R75"
const SPERRY_TOP_GROUPS: Dictionary = {"01_Kolnierz": "fix", "02_Oszklenie": "az", "03_Ramy_kopuly": "az",
		"05_Kosz": "az", "06_Podesty": "az", "07_Pas_i_kabina": "az", "08_Instalacja_wizualna": "az"}
## Stanowisko tylnego strzelca (komora z blachy z paczki B17F_R80_Ogon, węzeł
## w b17f_fuselage.glb; 02 to burty, dach, okna i fartuch): widoczne z zewnątrz
## ("ext"), siodło, klęczniki, pomost i osprzęt tylko wewnątrz ("int").
## Statyczne atrapy luf usuwane: strzela TailGuns (AN/M2 z danych).
const STINGER_NODE: String = "B17F_Stinger_R75"
const STINGER_GROUPS: Dictionary = {"01_Oslenie": "ext", "02_Ramy_i_fartuch": "ext", "03_Koncowka_ogona": "ext",
		"04_Siodlo": "int", "05_Kleczniki": "int", "06_Pomost": "int", "07_Wyposazenie": "int"}
const STINGER_DROP: PackedStringArray = ["Atrapy_pelne"]
## Celownik Norden przed fotelem bombardiera (paczka B17F_R75_Norden, węzeł
## w b17f_fuselage.glb, stopa na podłodze nosa): statyczny przyrząd ze
## stojakiem; widać go też z zewnątrz przez oszklenie nosa.
const NORDEN_NODE: String = "Norden_R75"
const NORDEN_GROUPS: Dictionary = {"01_Podstawa": "fix", "02_Glowica": "fix", "03_Okular": "fix",
		"04_Boczne_detale": "fix", "05_Stojak_R75": "fix"}
## Komora bombowa R81: osiem atrap bomb 500 lb (AN-M64, 1.502 m) na stojakach
## przy burtach; BombBay zabiera je jako bomby do zrzutu (take_bombs).
const BOMB_PREFIX: String = "Atrapa500_"
## Norden z Rodin Gen-2.5-Max ze zdjęć (tools/prep_rodin_max.py norden) zamiast
## głowicy i stabilizatora R75 (stojak R75 zostaje); dopasowany do ich obrysu.
const NORDEN_RODIN_PATH: String = "res://assets/models/b17g/details/norden_rodin.glb"
const NORDEN_RODIN_REPLACES: PackedStringArray = ["Norden_fix_01_", "Norden_fix_02_", "Norden_fix_03_", "Norden_fix_04_"]
const SPERRY_BALL_PATH: String = "res://assets/models/b17g/turrets/sperry_ball_r75.glb"
const SPERRY_BALL_CENTER: Vector3 = Vector3(0.0, -1.19, 4.58)
const SPERRY_BALL_GROUPS: Dictionary = {"01_Poszycie": "el", "02_Wlaz": "el", "03_Kopula": "el", "04_Pierscien": "az",
		"05_Zawieszenie": "az", "06_Osprzet": "az", "08_Wnetrze": "el"}
## Stara kula R75 (zastąpiona Sperry): części wg instrukcji paczki; karabiny
## R71_Dolna_L / R71_Dolna_P zostają (detail_turret_guns).
const OLD_BALL_PARTS: PackedStringArray = ["R72_Dolna_", "R71_Dolna_tarcze", "R71_Dolna_piasty", "R71_Dolna_podzialy",
		"R71_Dolna_obwody", "R71_Dolna_powloka", "R75_Dolna_oslona_", "R75_Kolumna_oslona_", "R75_Kolumna_pasy_",
		"R75_Boczne_puszki_", "R75_Pokrywy_", "R75_Pasy_pokryw_"]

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
	var top: Node = model.find_child(SPERRY_TOP_NODE, true, false)
	if top != null:
		_name_sperry_parts(top, "SperryTop_", SPERRY_TOP_GROUPS)
	var norden: Node = model.find_child(NORDEN_NODE, true, false)
	if norden != null:
		_name_sperry_parts(norden, "Norden_", NORDEN_GROUPS)
		_rodin_norden(norden as Node3D)
	var stinger: Node = model.find_child(STINGER_NODE, true, false)
	if stinger != null:
		_name_sperry_parts(stinger, "Stinger_", STINGER_GROUPS)
		for n: Node in stinger.find_children("*", "MeshInstance3D", true, false):
			for d: String in STINGER_DROP:
				if String(n.name).contains(d):
					n.get_parent().remove_child(n)
					n.free()
					break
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
		elif _is_stinger_skin(mi):
			_skin_material(mi, _offset_in_model(mi))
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
	for n: Node in model.find_children("*", "Node3D", true, false):
		if _matches(String(n.name), prefixes):
			(n as Node3D).visible = false


## Detale wnętrza spoza modelu R75 (tools/build_interior_details.py:
## wyposażenie, kable, panel mechanika, wnętrze wieżyczki górnej) pod
## modelem, żeby wieżyczki mogły przepiąć swoje części po prefiksach.
func add_details(path: String = DETAILS_PATH) -> void:
	if model == null or not ResourceLoader.exists(path):
		return
	var det: Node3D = (load(path) as PackedScene).instantiate() as Node3D
	det.name = "Details"
	model.add_child(det)
	for n: Node in det.find_children("*", "MeshInstance3D", true, false):
		var mi: MeshInstance3D = n as MeshInstance3D
		mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		_interior_meshes.append(mi)


## Karabiny-rekwizyty wieżyczek (węzły `prop_nodes` z częściami
## "<węzeł>_Prop_<materiał>") zastępuje szczegółowy AN/M2 (mg50_detail.glb,
## te same wymiary i układ co rekwizyt): nazwy części zostają, więc
## PoweredTurret przepina je i bierze wylot z "_jacket" jak wcześniej.
func detail_turret_guns(prop_nodes: PackedStringArray, gun_path: String = FlexibleGun.MODEL_PATH) -> void:
	if model == null or not ResourceLoader.exists(gun_path):
		return
	var src: PackedScene = load(gun_path) as PackedScene
	for pn: String in prop_nodes:
		var holder: Node3D = model.find_child(pn, true, false) as Node3D
		if holder == null:
			continue
		# Stare części rekwizytu (w R75 z wieżyczką Sperry węzły bez siatek).
		var old: Array[Node] = []
		for c: Node in holder.get_children():
			if String(c.name).begins_with(pn + "_Prop_"):
				old.append(c)
		for c: Node in old:
			c.name = String(c.name) + "_old"
			if c is MeshInstance3D:
				_interior_meshes.erase(c as MeshInstance3D)
			holder.remove_child(c)
			c.free()
		var gun: Node3D = src.instantiate() as Node3D
		holder.add_child(gun)
		for n: Node in gun.find_children("*", "MeshInstance3D", true, false):
			var mi: MeshInstance3D = n as MeshInstance3D
			var part: String = String(mi.name).trim_prefix("Prop_")
			mi.reparent(holder, true)
			mi.name = "%s_Prop_%s" % [pn, part]
		gun.queue_free()


## Kula Sperry z paczki użytkownika w miejsce kuli R75 (stare części
## usuwane, karabiny zostają). Wywołać przed budową wieżyczki kulowej.
func add_ball_turret(path: String = SPERRY_BALL_PATH, center: Vector3 = SPERRY_BALL_CENTER) -> void:
	if model == null or not ResourceLoader.exists(path):
		return
	for n: Node in model.find_children("*", "MeshInstance3D", true, false):
		if _matches(String(n.name), OLD_BALL_PARTS):
			_interior_meshes.erase(n as MeshInstance3D)
			n.get_parent().remove_child(n)
			n.free()
	var ball: Node3D = (load(path) as PackedScene).instantiate() as Node3D
	ball.name = "SperryBall"
	ball.position = center
	model.add_child(ball)
	# Plik ma węzeł-opakowanie (Sperry_R75) nad grupami 01..08.
	var groups_root: Node = ball.get_child(0) if ball.get_child_count() == 1 else ball
	_name_sperry_parts(groups_root, "SperryBall_", SPERRY_BALL_GROUPS)
	var cache: Dictionary = {}
	for n: Node in ball.find_children("*", "MeshInstance3D", true, false):
		_tame_materials(n as MeshInstance3D, cache)


## Celownik z Rodin w miejscu głowicy i stabilizatora R75: ta sama długość
## (oś Z samolotu), środek i spód; części R75 usuwane.
func _rodin_norden(norden: Node3D) -> void:
	if norden == null or not ResourceLoader.exists(NORDEN_RODIN_PATH):
		return
	var box: AABB = AABB()
	var first: bool = true
	var old: Array[MeshInstance3D] = []
	for n: Node in norden.find_children("*", "MeshInstance3D", true, false):
		var mi: MeshInstance3D = n as MeshInstance3D
		if not _matches(String(mi.name), NORDEN_RODIN_REPLACES):
			continue
		var b: AABB = _relative(mi, norden) * mi.get_aabb()
		box = b if first else box.merge(b)
		first = false
		old.append(mi)
	if first:
		return
	var src: Node3D = (load(NORDEN_RODIN_PATH) as PackedScene).instantiate() as Node3D
	var own: AABB = AABB()
	var f2: bool = true
	for n: Node in src.find_children("*", "MeshInstance3D", true, false):
		var b2: AABB = _relative(n as Node3D, src) * (n as MeshInstance3D).get_aabb()
		own = b2 if f2 else own.merge(b2)
		f2 = false
	var s: float = box.size.z / own.size.z
	src.name = "Norden_fix_rodin"
	src.scale = Vector3.ONE * s
	src.position = Vector3(box.get_center().x, box.position.y, box.get_center().z) - Vector3(own.get_center().x, own.position.y, own.get_center().z) * s
	norden.add_child(src)
	for mi: MeshInstance3D in old:
		mi.get_parent().remove_child(mi)
		mi.free()


## Przekształcenie węzła względem przodka (bez drzewa sceny).
static func _relative(n: Node3D, ancestor: Node) -> Transform3D:
	var t: Transform3D = Transform3D.IDENTITY
	var c: Node = n
	while c != null and c != ancestor:
		if c is Node3D:
			t = (c as Node3D).transform * t
		c = c.get_parent()
	return t


## Nazwy części wieżyczki Sperry wg grup paczki; grupy spoza `groups`
## (atrapy luf) są usuwane.
static func _name_sperry_parts(root: Node, prefix: String, groups: Dictionary) -> void:
	for g: Node in root.get_children():
		var gn: String = String(g.name)
		if not groups.has(gn):
			g.get_parent().remove_child(g)
			g.free()
			continue
		for n: Node in g.find_children("*", "MeshInstance3D", true, false):
			n.name = "%s%s_%s_%s" % [prefix, groups[gn], gn, String(n.name)]


## Łączy nieruchome siatki modelu (po zbudowaniu wszystkiego: przepięte
## wieżyczki, schowane rekwizyty, zabrane bomby) w kilkadziesiąt siatek na
## materiał i odcinek kadłuba (StaticBatcher). Skóra z shaderem uszkodzeń,
## siatki komory bombowej i `extra_exclude` zostają osobno. Wnętrze i
## zewnętrze łączą się osobno (widok z zewnątrz chowa wnętrze).
func batch_static(extra_exclude: Array = []) -> int:
	if model == null:
		return 0
	var interior: Dictionary = {}
	for mi: MeshInstance3D in _interior_meshes:
		if is_instance_valid(mi):
			interior[mi] = true
	var exclude: Array = extra_exclude.duplicate()
	exclude.append_array(bay_cut_meshes())
	if skin != null:
		exclude.append(skin)
	var before: int = _interior_meshes.size()
	var merged: Array[MeshInstance3D] = StaticBatcher.merge(model, exclude,
			func(mi: MeshInstance3D) -> String: return "int" if interior.has(mi) else "ext")
	for mi: MeshInstance3D in merged:
		if String(mi.get_meta(&"batch_group", "")) == "int":
			_interior_meshes.append(mi)
	_interior_meshes = _interior_meshes.filter(func(m: MeshInstance3D) -> bool:
		return is_instance_valid(m) and not m.is_queued_for_deletion())
	return before - _interior_meshes.size()


## Atrapy bomb z komory (BOMB_PREFIX) odpięte od modelu, z transformacją
## w układzie rodzica kadłuba (samolotu): BombBay wiesza je na zaczepach
## i zrzuca. Znikają z listy siatek wnętrza (spadająca bomba ma być widoczna
## także z zewnątrz).
func take_bombs() -> Array[MeshInstance3D]:
	var out: Array[MeshInstance3D] = []
	for n: Node in model.find_children(BOMB_PREFIX + "*", "MeshInstance3D", true, false):
		var mi: MeshInstance3D = n as MeshInstance3D
		var xf: Transform3D = Transform3D.IDENTITY
		var cur: Node = mi
		while cur != null and cur != self:
			if cur is Node3D:
				xf = (cur as Node3D).transform * xf
			cur = cur.get_parent()
		_interior_meshes.erase(mi)
		mi.get_parent().remove_child(mi)
		mi.transform = transform * xf
		out.append(mi)
	return out


## Wyposażenie do wzięcia do ręki (gaśnice, butle A-4: węzły detali
## `Det_Rodin_<nazwa>_<i>`) odpięte od modelu przed łączeniem siatek, z
## transformacją w układzie rodzica kadłuba (samolotu). Klucz: nazwa modelu.
func take_equipment(names: PackedStringArray) -> Dictionary:
	var out: Dictionary = {}
	if model == null:
		return out
	for nm: String in names:
		var list: Array[MeshInstance3D] = []
		var found: Array[Node] = model.find_children("Det_Rodin_%s_*" % nm, "MeshInstance3D", true, false)
		found.sort_custom(func(a: Node, b: Node) -> bool: return String(a.name).naturalnocasecmp_to(String(b.name)) < 0)
		for n: Node in found:
			var mi: MeshInstance3D = n as MeshInstance3D
			var xf: Transform3D = Transform3D.IDENTITY
			var cur: Node = mi
			while cur != null and cur != self:
				if cur is Node3D:
					xf = (cur as Node3D).transform * xf
				cur = cur.get_parent()
			_interior_meshes.erase(mi)
			mi.get_parent().remove_child(mi)
			mi.transform = transform * xf
			list.append(mi)
		out[nm] = list
	return out


## Siatki poszycia, w których BombBay wycina spód przy otwartych drzwiach.
func bay_cut_meshes() -> Array[GeometryInstance3D]:
	var out: Array[GeometryInstance3D] = []
	if skin != null:
		out.append(skin)
	return out


## Blacha komory ogonowej R80 (burty, dach, tylna ściana): farba jak poszycie
## kadłuba (z zewnątrz OD/NG, w środku podkład), nie jednolita oliwka.
const STINGER_SKIN_MATERIAL: String = "Poszycie_komory"


func _is_stinger_skin(mi: MeshInstance3D) -> bool:
	var m: Material = mi.mesh.surface_get_material(0) if mi.mesh.get_surface_count() > 0 else null
	return m != null and String(m.resource_name) == STINGER_SKIN_MATERIAL


## Przesunięcie siatki względem węzła "Fuselage" modelu (węzły paczek mają
## same przesunięcia, np. B17F_Stinger_R75 (0, 1, 19)) + MODEL_OFFSET.
func _offset_in_model(n: Node3D) -> Vector3:
	var o: Vector3 = Vector3.ZERO
	var cur: Node = n
	while cur != null and cur != model:
		if cur is Node3D and String(cur.name) != "Fuselage":
			o += (cur as Node3D).position
		cur = cur.get_parent()
	return o + MODEL_OFFSET


func _skin_material(mi: MeshInstance3D, offset: Vector3 = MODEL_OFFSET) -> void:
	var sm: ShaderMaterial = ShaderMaterial.new()
	sm.shader = SKIN_SHADER
	var src: StandardMaterial3D = mi.get_active_material(0) as StandardMaterial3D
	if src != null:
		sm.set_shader_parameter("inside_albedo", _paint(src.albedo_color.srgb_to_linear()))
	sm.set_shader_parameter("offset", offset)
	for s: int in mi.mesh.get_surface_count():
		mi.set_surface_override_material(s, sm)


## Farba wnętrza ciemniejsza i matowa (jak w RadioRoom: w jasnej scenie
## kolory autora wychodziły blado).
static func _paint(c: Color) -> Color:
	return c.darkened(0.15)


static func _weathered_wood(c: Color) -> Color:
	var grey: float = 0.3 * c.r + 0.59 * c.g + 0.11 * c.b
	return Color(lerpf(c.r, grey, 0.45), lerpf(c.g, grey, 0.45), lerpf(c.b, grey, 0.45)) * 0.6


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
				# Ramy kopuły wieżyczki górnej autor dał już ciemne: po przeliczeniu
				# wychodziły czarno-granatowe na tle nieba (zostaje oliwka jak farba).
				# Komorę R81 (bomby, stojaki) autor dał już w kolorach liniowych.
				if String(src.resource_name) != "R71_Oliwka" and not String(src.resource_name).begins_with("R81_"):
					m.albedo_color = m.albedo_color.srgb_to_linear()
				if String(src.resource_name).contains("Drewno"):
					# Drewno (skrzynie amunicji, pomosty) wychodziło jaskrawo
					# pomarańczowe: ciemniejszy, mniej nasycony orzech jak na zdjęciach.
					m.albedo_color = _weathered_wood(m.albedo_color)
			if m.transparency == BaseMaterial3D.TRANSPARENCY_DISABLED:
				m.metallic = minf(m.metallic, 0.5) * 0.7
				m.roughness = maxf(m.roughness, 0.5)
			else:
				# Szyby: prawie przezroczyste, bez cieni na wnętrzu.
				# Ciemniejsze i rzadsze niż w pliku: jasne, mleczne szkło
				# zasłaniało niebo białym welonem (zrzuty referencyjne 2026-11-28).
				m.albedo_color = Color(m.albedo_color.r * 0.5, m.albedo_color.g * 0.55, m.albedo_color.b * 0.55,
						minf(m.albedo_color.a, 0.07))
				m.roughness = 0.05
				m.metallic_specular = 0.3
			m.cull_mode = BaseMaterial3D.CULL_DISABLED
			m.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS_ANISOTROPIC
			cache[src] = m
		mi.set_surface_override_material(s, cache[src])
		if (cache[src] as StandardMaterial3D).transparency != BaseMaterial3D.TRANSPARENCY_DISABLED:
			mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF


# --- przejścia i włazy (R75 ich nie ma albo ma zamknięte inaczej) ----------

## Pokład pilotów z otworem między fotelami do tunelu nosa (B-17F: wejście do
## tunelu za fotelami pilotów). Płyta R75 jest jedną siatką bez otworu:
## zastępują ją płyty w tym samym materiale, obramowanie otworu i drabinka.
## `hole` = (półszerokość, z przód, z tył) w układzie samolotu.
const TUNNEL_FLOOR_Y: float = -1.05
## Spód szybu (ścianki od pokładu w dół do stropu tunelu).
const TUNNEL_TOP_Y: float = -1.01


func cut_flight_deck(hole: Vector3) -> void:
	var deck: MeshInstance3D = _find_mesh("R41_Raised_Flight_Deck")
	if deck == null:
		return
	var mat: Material = deck.get_active_material(0)
	# Wysokość płyty z modelu (R75: -0.39..-0.36, R87: -0.31..-0.25): płyty
	# zastępcze muszą leżeć tam, gdzie pokład i jego kolizja (DECK_Y).
	var bb: AABB = global_transform.affine_inverse() * deck.global_transform * deck.get_aabb()
	_drop_mesh(deck)
	var y1: float = bb.end.y
	var y0: float = maxf(bb.position.y, y1 - 0.03)
	var hx: float = hole.x
	var plates: Array = [
		[-1.08, -0.34, -3.83, -3.55], [0.34, 1.08, -3.83, -3.55], [-1.08, 1.08, -3.55, hole.y],
		[-1.08, -hx, hole.y, -1.99], [hx, 1.08, hole.y, -1.99]]
	for p: Array in plates:
		_add_box("FlightDeckPlate", Vector3(0.5 * (p[0] + p[1]), 0.5 * (y0 + y1), 0.5 * (p[2] + p[3])),
				Vector3(p[1] - p[0], y1 - y0, p[3] - p[2]), mat)
	var steel: StandardMaterial3D = _plain_material(Color(0.32, 0.33, 0.3), 0.6, 0.45)
	var olive: StandardMaterial3D = _plain_material(Color(0.2, 0.22, 0.15), 0.1, 0.8)
	# Obramowanie otworu (kątownik) i ścianki szybu do tunelu.
	var zc: float = 0.5 * (hole.y + hole.z)
	var lz: float = hole.z - hole.y
	for sx: float in [-1.0, 1.0]:
		_add_box("HoleCoaming", Vector3(sx * (hx + 0.015), y1 + 0.012, zc), Vector3(0.03, 0.024, lz + 0.06), steel)
		_add_box("HoleShaft", Vector3(sx * (hx + 0.005), 0.5 * (y0 + TUNNEL_TOP_Y), zc), Vector3(0.01, y0 - TUNNEL_TOP_Y, lz), olive)
	for z: float in [hole.y - 0.015, hole.z + 0.015]:
		_add_box("HoleCoaming", Vector3(0.0, y1 + 0.012, z), Vector3(2.0 * hx + 0.06, 0.024, 0.03), steel)
	# Drabinka na tylnej krawędzi (2 szczeble), po niej schodzi się do tunelu.
	var lz0: float = hole.z - 0.05
	var rail_h: float = y1 - TUNNEL_FLOOR_Y
	for sx: float in [-1.0, 1.0]:
		_add_box("LadderRail", Vector3(sx * 0.17, TUNNEL_FLOOR_Y + 0.5 * rail_h, lz0), Vector3(0.025, rail_h, 0.025), steel)
	# Szczeble co ok. 25 cm od podłogi tunelu do pokładu.
	var rungs: int = maxi(2, int(round(rail_h / 0.25)) - 1)
	for k: int in rungs:
		var y: float = TUNNEL_FLOOR_Y + rail_h * float(k + 1) / float(rungs + 1)
		_add_box("LadderRung", Vector3(0.0, y, lz0), Vector3(0.36, 0.022, 0.03), steel)


## Właz wejściowy pod tunelem (R42/R45: otwarty, z klapą w dół) zamknięty
## płytą podłogi: w locie się po nim przechodzi do nosa.
func close_belly_hatch() -> void:
	var floor_mi: MeshInstance3D = _find_mesh("R42_Passage_Floor")
	var mat: Material = floor_mi.get_active_material(0) if floor_mi != null else null
	var any: bool = false
	for n: Node in model.find_children("*", "MeshInstance3D", true, false):
		var nm: String = String(n.name)
		if nm.begins_with("R42_Open_Hatch") or nm.begins_with("R45_Lid_") or nm.begins_with("R45_Hinge_Leaf") \
				or nm.begins_with("R45_Hatch_Reveal"):
			(n as Node3D).visible = false
			_interior_meshes.erase(n)
			any = true
	if any:
		_add_box("BellyHatchClosed", Vector3(0.0, -1.06, -2.87), Vector3(0.7, 0.025, 0.82), mat)
		var steel: StandardMaterial3D = _plain_material(Color(0.32, 0.33, 0.3), 0.6, 0.45)
		_add_box("BellyHatchHandle", Vector3(0.0, -1.04, -2.6), Vector3(0.14, 0.02, 0.025), steel)


## Właz w dachu radia (B-17F: otwarty, karabin .30 na wsporniku): wycięcie
## poszycia w shaderze, rama, odchylona klapa jako owiewka i poprzeczka,
## na której wisi karabin (czop `pivot`). Wręga R36 nad włazem schowana
## (zasłaniała celownik). `hatch` = (półszerokość, z przód, z tył).
func open_roof_hatch(hatch: Vector3, pivot: Vector3) -> void:
	if skin != null:
		var sm: ShaderMaterial = skin.get_surface_override_material(0) as ShaderMaterial
		if sm != null:
			sm.set_shader_parameter("hatch_cut", Vector4(hatch.x, hatch.y, hatch.z, 0.85))
	# Wręgi radia R36_Radio_Ring_* (nazwy z liczbą: kropka w imporcie
	# zmienia się w "_"): po położeniu, ta nad otworem włazu.
	# Wysokość dachu nad włazem z wierzchołków tych wręg (R75 ok. 1.1 m,
	# R87 ok. 1.35 m): rama i klapa muszą leżeć w poszyciu, nie pod nim.
	var zc: float = 0.5 * (hatch.y + hatch.z)
	var ring_z: Array[float] = []
	var ring_top: Array[float] = []
	for n: Node in model.find_children("R36_Radio_Ring*", "MeshInstance3D", true, false):
		var mi: MeshInstance3D = n as MeshInstance3D
		var bb: AABB = global_transform.affine_inverse() * mi.global_transform * mi.get_aabb()
		var zc_ring: float = bb.get_center().z
		ring_z.append(zc_ring)
		ring_top.append(bb.end.y)
		if zc_ring > hatch.y and zc_ring < hatch.z:
			_drop_mesh(mi)
	var roof: float = _interp_at(ring_z, ring_top, zc, ROOF_Y_R75)
	var olive: StandardMaterial3D = _plain_material(Color(0.24, 0.26, 0.18), 0.2, 0.75)
	var steel: StandardMaterial3D = _plain_material(Color(0.32, 0.33, 0.3), 0.6, 0.45)
	var lz: float = hatch.z - hatch.y
	var y: float = roof - 0.02
	for sx: float in [-1.0, 1.0]:
		_add_box("RoofHatchFrame", Vector3(sx * (hatch.x + 0.025), y, zc), Vector3(0.05, 0.2, lz + 0.1), olive, true)
	for z: float in [hatch.y - 0.025, hatch.z + 0.025]:
		_add_box("RoofHatchFrame", Vector3(0.0, y, z), Vector3(2.0 * hatch.x + 0.1, 0.2, 0.05), olive, true)
	# Klapa odchylona do góry na przedniej krawędzi (owiewka przed strzelcem).
	var flap: MeshInstance3D = _add_box("RoofHatchFlap", Vector3.ZERO, Vector3(2.0 * hatch.x, 0.02, 0.45), olive, true)
	flap.transform = Transform3D(Basis(Vector3.RIGHT, deg_to_rad(55.0)), Vector3(0.0, y + 0.11, hatch.y - 0.02)) \
			* Transform3D(Basis.IDENTITY, Vector3(0.0, 0.0, -0.225))
	# Poprzeczka z gniazdem czopa karabinu.
	_add_box("RoofGunBar", Vector3(0.0, pivot.y - 0.14, pivot.z), Vector3(2.0 * hatch.x + 0.05, 0.025, 0.03), steel)
	_add_box("RoofGunSocket", Vector3(0.0, pivot.y - 0.115, pivot.z), Vector3(0.06, 0.03, 0.06), steel)


## Dach radia w R75 (gdy w modelu brak wręg R36_Radio_Ring*).
const ROOF_Y_R75: float = 1.12


## Liniowo między najbliższymi punktami (xs nieposortowane); poza zakresem
## najbliższy punkt, bez punktów `fallback`.
static func _interp_at(xs: Array[float], ys: Array[float], x: float, fallback: float) -> float:
	var lo: int = -1
	var hi: int = -1
	for i: int in xs.size():
		if xs[i] <= x and (lo < 0 or xs[i] > xs[lo]):
			lo = i
		if xs[i] >= x and (hi < 0 or xs[i] < xs[hi]):
			hi = i
	if lo < 0 and hi < 0:
		return fallback
	if lo < 0:
		return ys[hi]
	if hi < 0 or xs[hi] == xs[lo]:
		return ys[lo]
	return lerpf(ys[lo], ys[hi], (x - xs[lo]) / (xs[hi] - xs[lo]))


func _find_mesh(nm: String) -> MeshInstance3D:
	return model.find_child(nm, true, false) as MeshInstance3D


func _drop_mesh(mi: MeshInstance3D) -> void:
	_interior_meshes.erase(mi)
	mi.queue_free()


static func _plain_material(c: Color, metal: float, rough: float) -> StandardMaterial3D:
	var m: StandardMaterial3D = StandardMaterial3D.new()
	m.albedo_color = c
	m.metallic = metal
	m.roughness = rough
	return m


## Bryła dodana do kadłuba (układ samolotu). `exterior`: widoczna też
## z zewnątrz (rama włazu), inaczej chowana z detalami wnętrza.
func _add_box(nm: String, center: Vector3, size: Vector3, mat: Material, exterior: bool = false) -> MeshInstance3D:
	var mi: MeshInstance3D = MeshInstance3D.new()
	var bm: BoxMesh = BoxMesh.new()
	bm.size = size
	mi.mesh = bm
	mi.name = nm
	mi.position = center
	if mat != null:
		mi.material_override = mat
	add_child(mi)
	if not exterior:
		_interior_meshes.append(mi)
	return mi
