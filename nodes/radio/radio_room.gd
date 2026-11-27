## Pomieszczenie radiooperatora z modelu użytkownika
## (assets/models/b17g/radio/b17g_radio_room.glb): wstawia model w kadłub
## (skala MODEL_SCALE, obrót o 180°, bo przód modelu to +Z), podmienia
## teksturę paneli na czytelną (tools/gen_radio_panels.py), chowa tunel do
## komory bombowej i statyw (stały w drzwiach), przestawia fotel operatora
## do pulpitu i ożywia radiostację: gałki, przełączniki, klucz, wskazówki
## mierników i skal, lampki. Stan radiostacji: RadioSet (sim/radio).
##
## Model jest szerszy i dłuższy niż kadłub, więc skalowany niejednorodnie
## (0.78 w poziomie, 1.0 w pionie); gałki i wskazówki mają własne węzły
## w układzie samolotu i jednorodną skalę, żeby obracały się bez
## zniekształceń. Siatki modelu są w jednym układzie (bez transformacji
## węzłów), nazwy "NN_Część__materiał".
class_name RadioRoom
extends Node3D

const MODEL_PATH: String = "res://assets/models/b17g/radio/b17g_radio_room.glb"
const PANELS_TEXTURE: String = "res://assets/models/b17g/radio/radio_panels.png"
## Model -> samolot: x' = -SX*x, y' = SY*y + OFFSET.y, z' = -SX*z + OFFSET.z.
## Gródź przednia modelu (z = 1.19) staje na grodzi komory bombowej
## (z = 2.51), podłoga modelu (y = 0.17) tuż nad podłogą kadłuba (-1.0),
## a otwarty tył modelu (z = -2.05) na grodzi tylnej radia (z = 5.04).
const MODEL_SCALE: Vector3 = Vector3(0.78, 1.0, 0.78)
const OFFSET: Vector3 = Vector3(0.0, -1.165, 3.438)
## Części ukryte: tunel do komory bombowej (komora ma własną kładkę)
## i statyw, który stał w drzwiach grodzi.
const HIDDEN_PREFIXES: PackedStringArray = ["09_", "17_"]
## Fotel operatora: w modelu stoi bokiem pod ścianą; obracamy go przodem do
## pulpitu (o -90° wokół osi kolumny) i przesuwamy pod pulpit.
const OPERATOR_CHAIR: String = "13_Right_Chair_"
const CHAIR_PIVOT: Vector2 = Vector2(-0.91, -1.17)  # (x, z) kolumny w modelu
const CHAIR_TARGET: Vector2 = Vector2(-0.88, -0.1)
## Okienko odbiornika BC-348 (środek, model) i jego wymiary (samolot).
const RX_WINDOW: Vector3 = Vector3(-0.778, 0.863, 0.711)
const RX_WINDOW_SIZE: Vector2 = Vector2(0.152, 0.098)
## Mierniki: środek osi wskazówki (model), długość wskazówki [m], zakres.
const TX_METER: Vector3 = Vector3(-0.72, 1.048, 0.70)
const TU_METER: Vector3 = Vector3(0.85, 1.576, 0.53)

## Ruchome elementy: części modelu, środek (model, x/y; głębokość z siatki),
## promień wyboru części, element RadioSet, oś (normalna panelu w modelu)
## i rodzaj ruchu.
enum Motion { ROTATE, TOGGLE, LEVER, PRESS }
const TU_DIAL: PackedStringArray = ["10_Tuning_Dial_Collar", "10_Tuning_Dial_Knob", "10_Tuning_Dial_Cap", "10_Tuning_Dial_Pointer"]
const TU_BAND: PackedStringArray = ["10_Band_Select_Collar", "10_Band_Select_Knob", "10_Band_Select_Cap", "10_Band_Select_Pointer"]
const TU_LOCK: PackedStringArray = ["10_Lock_Lever_Base", "10_Lock_Lever_Stem"]
const RX_KNOB: PackedStringArray = ["11_Receiver_Tuning_Collar", "11_Receiver_Tuning_Knob", "11_Receiver_Tuning_Cap", "11_Receiver_Tuning_Pointer"]
const RX_SWITCH: PackedStringArray = ["11_Receiver_Switch_Base", "11_Receiver_Switch_Stem"]
const TX_KNOB: PackedStringArray = ["11_Transmitter_Control_Collar", "11_Transmitter_Control_Knob", "11_Transmitter_Control_Cap", "11_Transmitter_Control_Pointer"]
const ANT_KNOB: PackedStringArray = ["11_Antenna_Control_Collar", "11_Antenna_Control_Knob", "11_Antenna_Control_Cap", "11_Antenna_Control_Pointer"]
const TOGGLES: PackedStringArray = ["11_Controls_Toggle_Bank"]
const PANEL_NORMAL: Vector3 = Vector3(0, 0, -1)
## Kadłub użytkownika R75 (FuselageModel): radiostacja R33 to zespoły tego
## modelu w skali 0.8, bez obrotu (zmierzone na siatkach: zespół 11 =
## 0.8 * model + R75_OFFSET; zespół 10 różni się o kilka cm). Z modelu
## zostają same zespoły radiostacji i klucz; pomieszczenie, fotele i stolik
## ma kadłub. Klucz stoi na stoliku R75 (R75_KEY_POS). Od paczki R81 (dłuższa
## komora bombowa) radiostacja, fotele i stolik są 0.5 m dalej do tyłu.
const R75_SCALE: float = 0.8
## R87: stojaki radia wyższe (zespoły R33 rozciągnięte w pionie), zespoły
## stoją na podłodze (0.034 m wyżej niż w R83); stolik z kluczem 0.18 m wyżej.
const R75_OFFSET: Vector3 = Vector3(0.0, -0.794, 2.8568)
const R75_KEEP: PackedStringArray = ["10_", "11_", "12_Telegraph_Key", "16_Right_Wooden_Equipment_Box_Control_Knob"]
const R75_KEY_POS: Vector3 = Vector3(-0.5, 0.21, 3.16)
## Gałka głośności interfonu: na boku stojaka nadajnika, od strony przejścia.
const R75_VOLUME_POS: Vector3 = Vector3(-0.35, 0.234, 3.45)
## Oś przekroju poszycia modelu (wysokość największej szerokości).
const SKIN_AXIS_Y: float = 1.0

var radio: RadioSet = RadioSet.new()
var model: Node3D
## Model -> samolot (domyślnie: obrót o 180° i skala MODEL_SCALE).
var xf: Transform3D = Transform3D(Basis(Vector3(-MODEL_SCALE.x, 0, 0), Vector3(0, MODEL_SCALE.y, 0),
		Vector3(0, 0, -MODEL_SCALE.z)), OFFSET)
## Jednorodna skala części ruchomych (gałki bez spłaszczenia).
var piece_scale: float = MODEL_SCALE.y
var in_fuselage: bool = false
## Wskazany celownikiem element (indeks w radio.controls) albo -1.
var hovered: int = -1
## Dla elementu: węzeł obracany/przesuwany, rodzaj ruchu, punkt i promień wyboru.
var _parts: Array = []
var _tu_needles: Array[Node3D] = []
var _tx_needle: Node3D
var _tu_meter_needle: Node3D
var _rx_label: Label3D
var _rx_glow: StandardMaterial3D
var _tx_lamp: StandardMaterial3D
var _power_lamp: StandardMaterial3D
var _lamp_glass: StandardMaterial3D
var _lights: Array[Light3D] = []
var _needle_values: Dictionary = {}


static func available() -> bool:
	return ResourceLoader.exists(MODEL_PATH)


static func to_aircraft(p: Vector3) -> Vector3:
	return Vector3(-MODEL_SCALE.x * p.x, MODEL_SCALE.y * p.y + OFFSET.y, -MODEL_SCALE.z * p.z + OFFSET.z)


## Kierunek z modelu do samolotu (obrót o 180° wokół pionu).
static func dir_to_aircraft(d: Vector3) -> Vector3:
	return Vector3(-d.x, d.y, -d.z)


## Punkt modelu w układzie samolotu (bieżące `xf`).
func to_air(p: Vector3) -> Vector3:
	return xf * p


## Kierunek z modelu do samolotu (bieżące `xf`).
func dir_to_air(d: Vector3) -> Vector3:
	return (xf.basis * d).normalized()


## `p_in_fuselage`: radiostacja w kadłubie użytkownika R75 (FuselageModel).
func build(path: String = MODEL_PATH, p_in_fuselage: bool = false) -> void:
	name = "RadioRoom"
	in_fuselage = p_in_fuselage
	if in_fuselage:
		xf = Transform3D(Basis.from_scale(Vector3.ONE * R75_SCALE), R75_OFFSET)
		piece_scale = R75_SCALE
	model = (load(path) as PackedScene).instantiate() as Node3D
	model.name = "Model"
	model.transform = xf
	add_child(model)
	var panels: StandardMaterial3D = StandardMaterial3D.new()
	panels.albedo_texture = load(PANELS_TEXTURE) as Texture2D
	panels.roughness = 0.75
	panels.metallic = 0.1
	panels.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS_ANISOTROPIC
	# Panele w modelu są zwrócone przodem do ściany (materiał dwustronny).
	panels.cull_mode = BaseMaterial3D.CULL_DISABLED
	var by_part: Dictionary = {}
	var mats: Dictionary = {}
	for n: Node in model.find_children("*", "MeshInstance3D", true, false):
		var mi: MeshInstance3D = n as MeshInstance3D
		var part: String = String(mi.name).split("__")[0]
		var hide: bool = false
		for prefix: String in HIDDEN_PREFIXES:
			hide = hide or part.begins_with(prefix)
		if in_fuselage:
			var keep: bool = false
			for prefix: String in R75_KEEP:
				keep = keep or part.begins_with(prefix)
			hide = not keep
		if hide:
			mi.queue_free()
			continue
		if part.contains("Atlas"):
			mi.material_override = panels
		else:
			if part.begins_with("01_Fuselage_Skin"):
				mi.mesh = _inward_skin(mi.mesh)
			_tame_materials(mi, mats)
		if part.begins_with(OPERATOR_CHAIR) and not in_fuselage:
			mi.transform = _chair_transform() * mi.transform
		by_part[part] = mi
	_setup_lamps(by_part)
	_build_controls(by_part)
	_build_needles()
	if not in_fuselage:
		_build_hatch_glass()
		_build_shadow_blockers()
	_build_lights()
	update_view(0.0)


## Materiały modelu w scenie z jasnym niebem wychodziły blado i niebiesko
## (odbicia nieba na metalu, jasna farba): kolory przeliczone z sRGB, mniej
## metalu, matowiej. Tekstury zostają z modelu.
static func _tame_materials(mi: MeshInstance3D, cache: Dictionary) -> void:
	for s: int in mi.mesh.get_surface_count():
		var src: StandardMaterial3D = mi.mesh.surface_get_material(s) as StandardMaterial3D
		if src == null:
			continue
		if not cache.has(src):
			var m: StandardMaterial3D = src.duplicate() as StandardMaterial3D
			# Kolory bez tekstur autor dobierał jako sRGB, a glTF traktuje je jako
			# liniowe: czarne obudowy radiostacji (radio_black) wychodziły
			# jasnoszare od tyłu i z boku (audyt tekstur). Jak w FuselageModel.
			if m.albedo_texture == null:
				m.albedo_color = m.albedo_color.srgb_to_linear()
			m.metallic = minf(m.metallic, 0.35) * 0.6
			m.roughness = maxf(m.roughness, 0.65)
			m.metallic_specular = 0.3
			cache[src] = m
		mi.set_surface_override_material(s, cache[src])


## Poszycie modelu ma trójkąty skierowane na przemian do środka i na
## zewnątrz (oświetlenie w trójkątne plamy). Nowa siatka: każdy trójkąt
## zwrócony do osi kadłuba, normalne gładkie, promieniowo do środka.
static func _inward_skin(mesh: Mesh) -> ArrayMesh:
	var out: ArrayMesh = ArrayMesh.new()
	for s: int in mesh.get_surface_count():
		var arr: Array = mesh.surface_get_arrays(s)
		var verts: PackedVector3Array = arr[Mesh.ARRAY_VERTEX]
		var idx: PackedInt32Array = arr[Mesh.ARRAY_INDEX]
		var normals: PackedVector3Array = PackedVector3Array()
		normals.resize(verts.size())
		for i: int in verts.size():
			normals[i] = Vector3(-verts[i].x, SKIN_AXIS_Y - verts[i].y, 0.0).normalized()
		for t: int in idx.size() / 3:
			var a: Vector3 = verts[idx[3 * t]]
			var b: Vector3 = verts[idx[3 * t + 1]]
			var c: Vector3 = verts[idx[3 * t + 2]]
			var centroid: Vector3 = (a + b + c) / 3.0
			var inward: Vector3 = Vector3(-centroid.x, SKIN_AXIS_Y - centroid.y, 0.0)
			# Godot: przód trójkąta przy kolejności zgodnej z zegarem.
			if (c - a).cross(b - a).dot(inward) < 0.0:
				var tmp: int = idx[3 * t + 1]
				idx[3 * t + 1] = idx[3 * t + 2]
				idx[3 * t + 2] = tmp
		arr[Mesh.ARRAY_NORMAL] = normals
		arr[Mesh.ARRAY_TANGENT] = null
		arr[Mesh.ARRAY_INDEX] = idx
		out.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arr)
		out.surface_set_material(s, mesh.surface_get_material(s))
	return out


func _chair_transform() -> Transform3D:
	var to_origin: Transform3D = Transform3D(Basis.IDENTITY, -Vector3(CHAIR_PIVOT.x, 0, CHAIR_PIVOT.y))
	var back: Transform3D = Transform3D(Basis(Vector3.UP, deg_to_rad(-90.0)), Vector3(CHAIR_TARGET.x, 0, CHAIR_TARGET.y))
	return back * to_origin


func _setup_lamps(by_part: Dictionary) -> void:
	_tx_lamp = _emissive_override(by_part.get("11_Red_Power_Indicator"), Color(0.35, 0.05, 0.04), Color(0.9, 0.05, 0.02))
	_power_lamp = _emissive_override(by_part.get("15_Left_Wooden_Junction_Box_Indicator"), Color(0.35, 0.05, 0.04),
			Color(0.9, 0.05, 0.02))
	_lamp_glass = _emissive_override(by_part.get("06_Overhead_Lamps"), Color(0.85, 0.87, 0.83), Color(1.0, 0.9, 0.7))


static func _emissive_override(mi: MeshInstance3D, albedo: Color, glow: Color) -> StandardMaterial3D:
	var m: StandardMaterial3D = StandardMaterial3D.new()
	m.albedo_color = albedo
	m.roughness = 0.4
	m.emission = glow
	m.emission_enabled = true
	m.emission_energy_multiplier = 0.0
	m.cull_mode = BaseMaterial3D.CULL_DISABLED
	if mi != null:
		mi.material_override = m
	return m


func _build_controls(by_part: Dictionary) -> void:
	_parts.resize(radio.controls.size())
	for i: int in _parts.size():
		_parts[i] = []
	for k: int in RadioSet.TUNING_UNITS.size():
		var y: float = 0.3 * k
		_add_part(by_part, TU_DIAL, Vector2(0.521, 0.392 + y), 0.06, StringName("tu_tune_%d" % k), Motion.ROTATE)
		_add_part(by_part, TU_LOCK, Vector2(0.52, 0.307 + y), 0.02, StringName("tu_lock_%d" % k), Motion.LEVER)
		if k < 4:
			_add_part(by_part, TU_BAND, Vector2(0.872, 0.392 + y), 0.03, StringName("tu_coupling_%d" % k), Motion.ROTATE)
	_add_part(by_part, RX_KNOB, Vector2(-1.058, 0.775), 0.03, &"rx_band", Motion.ROTATE)
	_add_part(by_part, RX_KNOB, Vector2(-0.964, 0.775), 0.045, &"rx_tune", Motion.ROTATE)
	_add_part(by_part, RX_KNOB, Vector2(-0.579, 0.775), 0.03, &"rx_volume", Motion.ROTATE)
	_add_part(by_part, RX_SWITCH, Vector2(-0.82, 0.722), 0.02, &"rx_avc", Motion.TOGGLE)
	_add_part(by_part, RX_SWITCH, Vector2(-0.662, 0.722), 0.02, &"rx_bfo", Motion.TOGGLE)
	_add_part(by_part, TX_KNOB, Vector2(-1.014, 1.06), 0.035, &"tx_power", Motion.ROTATE)
	_add_part(by_part, TX_KNOB, Vector2(-0.85, 1.06), 0.035, &"tx_emission", Motion.ROTATE)
	_add_part(by_part, TX_KNOB, Vector2(-0.579, 1.06), 0.035, &"tx_channel", Motion.ROTATE)
	_add_part(by_part, ANT_KNOB, Vector2(-0.976, 1.697), 0.04, &"ant_select", Motion.ROTATE)
	_add_part(by_part, ANT_KNOB, Vector2(-0.622, 1.697), 0.06, &"ant_tune", Motion.ROTATE)
	var bank: Array = [["sw_interphone", -0.64, 0.39], ["sw_liaison", -0.75, 0.39], ["sw_receiver", -0.86, 0.39],
			["sw_dynamotor", -0.97, 0.39], ["sw_command", -0.64, 0.29], ["sw_iff", -0.75, 0.29],
			["sw_compass", -0.86, 0.29], ["sw_lights", -0.97, 0.29]]
	for b: Array in bank:
		_add_part(by_part, TOGGLES, Vector2(b[1], b[2]), 0.03, StringName(b[0]), Motion.TOGGLE)
	# Dolny rząd przełączników jest pod panelem zasilacza: napisy na obudowie.
	for b: Array in bank.slice(4):
		var title: String = {"sw_command": "COMMAND", "sw_iff": "IFF", "sw_compass": "COMPASS", "sw_lights": "LIGHTS"}[b[0]]
		_add_label(title, to_air(Vector3(b[1], 0.262, 0.70)), 0.010)
	_add_part(by_part, ["12_Telegraph_Key"], Vector2(-1.02, 0.39), 0.04, &"key", Motion.PRESS, Vector3(0, 1, 0))
	_add_part(by_part, ["16_Right_Wooden_Equipment_Box_Control_Knob"], Vector2(1.1, -0.525), 0.04,
			&"interphone_volume", Motion.ROTATE, Vector3(1, 0, 0))
	if in_fuselage:
		_move_part(&"key", R75_KEY_POS)
		_move_part(&"interphone_volume", R75_VOLUME_POS)


## Przenosi element (węzeł z siatką i punkt wyboru) w inne miejsce samolotu.
func _move_part(id: StringName, target: Vector3) -> void:
	var p: Array = _parts[radio.index_of(id)]
	if p.is_empty():
		return
	var pivot: Node3D = (p[0] as Node3D).get_parent() as Node3D
	var d: Vector3 = target - pivot.position
	pivot.position = target
	p[2] = (p[2] as Vector3) + d


## Wycina z części modelu trójkąty elementu (blisko `center` w płaszczyźnie
## panelu) i przenosi je pod węzeł obracany w układzie samolotu. `center` to
## współrzędne w płaszczyźnie prostopadłej do `normal` (dla normalnej z: x, y;
## dla x: y, z; dla y (klucz): x, z).
func _add_part(by_part: Dictionary, parts: Array, center: Vector2, radius: float, id: StringName, motion: Motion,
		normal: Vector3 = PANEL_NORMAL) -> void:
	var axis_a: int = 0 if absf(normal.x) < 0.5 else 1
	var axis_b: int = 1 if absf(normal.z) > 0.5 else 2
	var pieces: Array[MeshInstance3D] = []
	var bounds: AABB
	var first: bool = true
	for part: String in parts:
		var mi: MeshInstance3D = by_part.get(part)
		if mi == null:
			continue
		var m: ArrayMesh = CockpitModel.filter_mesh(mi, func(c: Vector3) -> bool:
			return Vector2(c[axis_a], c[axis_b]).distance_to(center) < radius)
		if m.get_surface_count() == 0:
			continue
		var piece: MeshInstance3D = MeshInstance3D.new()
		piece.mesh = m
		piece.material_override = mi.material_override
		piece.name = part
		pieces.append(piece)
		var ab: AABB = mi.transform * _used_aabb(m)
		bounds = ab if first else bounds.merge(ab)
		first = false
		# Reszta części zostaje w modelu (bez wyciętego elementu).
		mi.mesh = _remainder(mi, func(c: Vector3) -> bool:
			return Vector2(c[axis_a], c[axis_b]).distance_to(center) >= radius)
	if pieces.is_empty():
		push_warning("RadioRoom: brak części modelu dla %s" % id)
		return
	# Oś obrotu: środek elementu na tylnej ścianie (przy panelu).
	var pivot_model: Vector3 = bounds.get_center()
	var back: Vector3 = pivot_model - normal * (0.5 * absf(bounds.size.dot(normal)))
	var pivot: Node3D = Node3D.new()
	pivot.name = "Ctl_" + String(id)
	pivot.position = to_air(back)
	var n_air: Vector3 = dir_to_air(normal)
	# Lokalna oś z węzła = normalna panelu w samolocie (do patrzącego).
	pivot.basis = Basis.looking_at(-n_air, Vector3.UP if absf(n_air.y) < 0.9 else Vector3.FORWARD)
	add_child(pivot)
	var holder: Node3D = Node3D.new()
	holder.name = "Rest"
	pivot.add_child(holder)
	# Siatka modelu -> węzeł: jednorodna skala (bez spłaszczenia gałek).
	var flip: Basis = Basis(xf.basis.x.normalized(), xf.basis.y.normalized(), xf.basis.z.normalized()) * piece_scale
	var to_pivot: Transform3D = (Transform3D(pivot.basis, pivot.position)).affine_inverse() \
			* Transform3D(flip, to_air(back) - flip * back)
	for piece: MeshInstance3D in pieces:
		holder.add_child(piece)
		piece.transform = to_pivot
	var idx: int = radio.index_of(id)
	_parts[idx] = [holder, motion, to_air(back) + n_air * 0.015, maxf(radius * 0.8, 0.018)]


## Obrys tylko użytych wierzchołków (filter_mesh zostawia wszystkie
## wierzchołki, a odrzuca trójkąty, więc get_aabb() obejmuje całą rodzinę).
static func _used_aabb(m: ArrayMesh) -> AABB:
	var out: AABB
	var first: bool = true
	for s: int in m.get_surface_count():
		var arr: Array = m.surface_get_arrays(s)
		var verts: PackedVector3Array = arr[Mesh.ARRAY_VERTEX]
		for i: int in arr[Mesh.ARRAY_INDEX] as PackedInt32Array:
			if first:
				out = AABB(verts[i], Vector3.ZERO)
				first = false
			else:
				out = out.expand(verts[i])
	return out


static func _remainder(mi: MeshInstance3D, keep: Callable) -> ArrayMesh:
	return CockpitModel.filter_mesh(mi, keep)


func _add_label(text: String, pos: Vector3, size: float) -> Label3D:
	var l: Label3D = Label3D.new()
	l.text = text
	l.pixel_size = size / 32.0
	l.font_size = 32
	l.outline_size = 0
	l.modulate = Color(0.93, 0.89, 0.8)
	l.basis = _face_basis()
	l.position = pos + _face() * 0.004
	l.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
	add_child(l)
	return l


## Kierunek do patrzącego na panele radiostacji (normalna paneli w samolocie)
## i obrót elementów płaskich (lokalne +Z do patrzącego).
func _face() -> Vector3:
	return dir_to_air(PANEL_NORMAL)


func _face_basis() -> Basis:
	return Basis.looking_at(-_face(), Vector3.UP)


func _needle(pos: Vector3, length: float, width: float, col: Color, along_x: bool) -> Node3D:
	var pivot: Node3D = Node3D.new()
	pivot.basis = _face_basis()
	pivot.position = pos
	add_child(pivot)
	var mi: MeshInstance3D = MeshInstance3D.new()
	var box: BoxMesh = BoxMesh.new()
	box.size = Vector3(length, width, 0.0015) if along_x else Vector3(width, length, 0.0015)
	mi.mesh = box
	mi.position = Vector3(0, 0, 0) if along_x else Vector3(0, 0.5 * length, 0)
	var m: StandardMaterial3D = StandardMaterial3D.new()
	m.albedo_color = col
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mi.material_override = m
	pivot.add_child(mi)
	return pivot


func _build_needles() -> void:
	# Wskazówki okienek zespołów strojenia: pozioma czerwona kreska w okienku
	# (u .39–.59, skala .07–.93 wysokości okienka v .31–.79; panel 0.248 m).
	for k: int in RadioSet.TUNING_UNITS.size():
		var y0: float = 0.27 + 0.3 * k
		# Kreska na podziałce (prawa część okienka, u .48–.59), cyfry zostają odkryte.
		var x_mid: float = 0.978 - 0.535 * 0.586
		var n: Node3D = _needle(to_air(Vector3(x_mid, y0, 0.527)), 0.11 * 0.586 * absf(xf.basis.x.x), 0.0025,
				Color(0.75, 0.08, 0.05), true)
		n.set_meta(&"y_low", to_air(Vector3(0, y0 + (1.0 - 0.79) * 0.248 + 0.07 * 0.48 * 0.248, 0)).y)
		n.set_meta(&"y_high", to_air(Vector3(0, y0 + (1.0 - 0.79) * 0.248 + 0.93 * 0.48 * 0.248, 0)).y)
		_tu_needles.append(n)
	_tx_needle = _needle(to_air(TX_METER) + _face() * 0.004, 0.033 * piece_scale, 0.0022, Color(0.95, 0.95, 0.9), false)
	_tu_meter_needle = _needle(to_air(TU_METER) + _face() * 0.004, 0.026 * piece_scale, 0.002, Color(0.95, 0.95, 0.9), false)
	# Okienko odbiornika BC-348: podświetlany bęben z częstotliwością
	# (czarne cyfry na kremowym tle, świeci, gdy odbiornik włączony).
	var glow: MeshInstance3D = MeshInstance3D.new()
	var q: QuadMesh = QuadMesh.new()
	q.size = RX_WINDOW_SIZE * piece_scale
	glow.mesh = q
	glow.basis = _face_basis()
	glow.position = to_air(RX_WINDOW) + _face() * 0.002
	_rx_glow = StandardMaterial3D.new()
	_rx_glow.albedo_color = Color(0.93, 0.88, 0.72)
	_rx_glow.emission_enabled = true
	_rx_glow.emission = Color(1.0, 0.85, 0.55)
	glow.material_override = _rx_glow
	add_child(glow)
	_rx_label = Label3D.new()
	_rx_label.font_size = 64
	_rx_label.pixel_size = 0.026 * piece_scale / 64.0
	_rx_label.outline_size = 0
	_rx_label.modulate = Color(0.12, 0.09, 0.06)
	_rx_label.line_spacing = -6.0
	_rx_label.basis = _face_basis()
	_rx_label.position = to_air(RX_WINDOW) + _face() * 0.004
	_rx_label.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
	add_child(_rx_label)


func _build_hatch_glass() -> void:
	# Właz w dachu: model ma tylko ramę; szyba jak w B-17G (bez karabinu).
	var mi: MeshInstance3D = MeshInstance3D.new()
	var q: QuadMesh = QuadMesh.new()
	q.size = Vector2(1.04, 1.36)
	q.orientation = PlaneMesh.FACE_Y
	mi.mesh = q
	mi.position = Vector3(0.0, 2.27, -0.9)
	var m: StandardMaterial3D = StandardMaterial3D.new()
	m.albedo_color = Color(0.7, 0.85, 1.0, 0.14)
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	m.roughness = 0.05
	m.cull_mode = BaseMaterial3D.CULL_DISABLED
	mi.material_override = m
	mi.name = "HatchGlass"
	model.add_child(mi)


## Cienka skóra modelu przepuszcza słońce przez mapę cieni (słaba
## rozdzielczość cieni kierunkowych na dużym zasięgu): grube, niewidoczne
## bryły rzucające tylko cień wokół pomieszczenia, z otworem włazu.
func _build_shadow_blockers() -> void:
	var z0: float = OFFSET.z - MODEL_SCALE.z * 1.19
	var z1: float = OFFSET.z + MODEL_SCALE.z * 2.05
	var hz0: float = to_air(Vector3(0, 0, -0.25)).z
	var hz1: float = to_air(Vector3(0, 0, -1.55)).z
	var hx: float = 0.5 * MODEL_SCALE.x
	var top: float = 1.3
	var boxes: Array = [
		# Burty (od podłogi do dachu), dach przed i za włazem, dach obok włazu.
		[Vector3(-1.35, 0.0, 0.5 * (z0 + z1)), Vector3(0.4, 3.0, z1 - z0)],
		[Vector3(1.35, 0.0, 0.5 * (z0 + z1)), Vector3(0.4, 3.0, z1 - z0)],
		[Vector3(0, top, 0.5 * (z0 + hz0)), Vector3(3.1, 0.3, hz0 - z0)],
		[Vector3(0, top, 0.5 * (hz1 + z1)), Vector3(3.1, 0.3, z1 - hz1)],
		[Vector3(-0.5 * (1.55 + hx), top, 0.5 * (hz0 + hz1)), Vector3(1.55 - hx, 0.3, hz1 - hz0)],
		[Vector3(0.5 * (1.55 + hx), top, 0.5 * (hz0 + hz1)), Vector3(1.55 - hx, 0.3, hz1 - hz0)],
	]
	for b: Array in boxes:
		var mi: MeshInstance3D = MeshInstance3D.new()
		var box: BoxMesh = BoxMesh.new()
		box.size = b[1]
		mi.mesh = box
		mi.position = b[0]
		mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_SHADOWS_ONLY
		mi.name = "ShadowBlocker"
		add_child(mi)


func _build_lights() -> void:
	# Wnętrze zamknięte: zamiast światła otoczenia z nieba (niebieskie,
	# jasne, bez zasłaniania przez kadłub) stonowane światło otoczenia
	# w obrębie pomieszczenia (sonda odbić w trybie wnętrza).
	var probe: ReflectionProbe = ReflectionProbe.new()
	probe.name = "InteriorAmbient"
	var z0: float = OFFSET.z - MODEL_SCALE.z * 1.19
	var z1: float = OFFSET.z + MODEL_SCALE.z * 2.05
	# Zespoły radiostacji: przy grodzi przedniej (model) albo tylnej (R75),
	# panele zwrócone do operatora; reflektorki od strony operatora.
	var sets_z: float = 2.9
	var spot_z: float = 3.55
	if in_fuselage:
		z0 = 2.34
		z1 = 3.91
		sets_z = 3.35
		spot_z = 2.55
	probe.position = Vector3(0.0, 0.1, 0.5 * (z0 + z1))
	probe.size = Vector3(2.4, 2.6, z1 - z0)
	probe.interior = true
	probe.ambient_mode = ReflectionProbe.AMBIENT_COLOR
	probe.ambient_color = Color(0.55, 0.53, 0.47)
	probe.ambient_color_energy = 0.6
	probe.update_mode = ReflectionProbe.UPDATE_ONCE
	probe.intensity = 0.4
	probe.blend_distance = 0.3
	add_child(probe)
	# Lampa sufitowa (ciepła) i oświetlenie paneli radiostacji.
	var lamp: OmniLight3D = OmniLight3D.new()
	lamp.position = Vector3(0.0, 0.75, 0.5 * (z0 + z1)) if in_fuselage else to_air(Vector3(0.0, 1.9, -1.2))
	lamp.omni_range = 3.0
	lamp.light_energy = 0.45
	lamp.light_color = Color(1.0, 0.88, 0.7)
	add_child(lamp)
	_lights.append(lamp)
	for x: float in [-0.55, 0.6]:
		var spot: SpotLight3D = SpotLight3D.new()
		spot.position = Vector3(x, 0.75, spot_z)
		spot.spot_range = 2.2
		spot.spot_angle = 38.0
		spot.light_energy = 0.7
		spot.light_color = Color(1.0, 0.9, 0.75)
		spot.basis = Basis.looking_at(Vector3(x, -0.1, sets_z) - spot.position)
		add_child(spot)
		_lights.append(spot)


## Element pod celownikiem: promień (układ samolotu) i kule wokół elementów.
func pick(origin: Vector3, dir: Vector3, max_distance: float = Cockpit.PICK_REACH_M) -> int:
	var best: int = -1
	var best_t: float = max_distance
	for i: int in _parts.size():
		var p: Array = _parts[i]
		if p.is_empty():
			continue
		var to: Vector3 = (p[2] as Vector3) - origin
		var t: float = to.dot(dir)
		if t <= 0.0 or t >= best_t:
			continue
		if (to - dir * t).length() <= float(p[3]) + Cockpit.PICK_CONE * t:
			best = i
			best_t = t
	return best


func control_position(i: int) -> Vector3:
	return _parts[i][2] if not (_parts[i] as Array).is_empty() else Vector3.ZERO


## Klik: przełącznik zmienia stan, klucz wciska się (puszcza release()),
## przełącznik wielopozycyjny przeskakuje o jedno położenie (LPM w prawo).
func press(i: int, forward: bool) -> void:
	var c: RadioSet.Knob = radio.controls[i]
	match c.kind:
		RadioSet.Kind.TOGGLE:
			radio.set_value(c.id, 0.0 if c.value > 0.5 else 1.0)
		RadioSet.Kind.BUTTON:
			radio.set_value(c.id, 1.0)
		RadioSet.Kind.SELECTOR:
			radio.nudge(c.id, 1 if forward else -1)


func release(i: int) -> void:
	var c: RadioSet.Knob = radio.controls[i]
	if c.kind == RadioSet.Kind.BUTTON:
		radio.set_value(c.id, 0.0)


## Przeciąganie myszą (w górę = w prawo, zgodnie z zegarem); `amount` to
## ułamek pełnego zakresu.
func drag(i: int, amount: float) -> void:
	var c: RadioSet.Knob = radio.controls[i]
	if c.kind == RadioSet.Kind.KNOB:
		radio.set_value(c.id, c.value + amount)


func update_view(dt: float) -> void:
	for i: int in _parts.size():
		var p: Array = _parts[i]
		if p.is_empty():
			continue
		var c: RadioSet.Knob = radio.controls[i]
		var node: Node3D = p[0]
		match int(p[1]):
			Motion.ROTATE:
				node.rotation = Vector3(0, 0, -deg_to_rad(c.angle_deg()))
			Motion.TOGGLE:
				node.rotation = Vector3(-0.55 if c.value > 0.5 else 0.55, 0, 0)
			Motion.LEVER:
				node.rotation = Vector3(0, 0, 0.0 if c.value > 0.5 else -PI * 0.5)
			Motion.PRESS:
				node.position = Vector3(0, 0, -0.006 if c.value > 0.5 else 0.0)
	var k: float = 1.0 - exp(-dt / 0.25) if dt > 0.0 else 1.0
	for u: int in _tu_needles.size():
		var n: Node3D = _tu_needles[u]
		var f: float = radio.value(StringName("tu_tune_%d" % u))
		n.position.y = lerpf(float(n.get_meta(&"y_low")), float(n.get_meta(&"y_high")), f)
	# Mierniki: prąd anteny 0..4 A i prąd anodowy 0..200 mA na łuku ±60°.
	var amps: float = _smooth(&"amps", radio.antenna_current_a() / RadioSet.MAX_ANT_AMPS, k)
	_tx_needle.rotation.z = -deg_to_rad(lerpf(-60.0, 60.0, amps))
	var ma: float = _smooth(&"ma", radio.pa_plate_ma() / 200.0, k)
	_tu_meter_needle.rotation.z = -deg_to_rad(lerpf(-60.0, 60.0, ma))
	var rx: bool = radio.receiver_on()
	_rx_glow.emission_energy_multiplier = 0.35 if rx else 0.0
	_rx_label.text = "%.0f KC\nBAND %d" % [radio.rx_frequency_kc(), int(radio.value(&"rx_band")) + 1]
	_tx_lamp.emission_energy_multiplier = 1.6 if radio.transmitter_on() else 0.0
	_power_lamp.emission_energy_multiplier = 1.6 if radio.powered() else 0.0
	var lights: bool = radio.is_on(&"sw_lights")
	_lamp_glass.emission_energy_multiplier = 1.5 if lights else 0.0
	for l: Light3D in _lights:
		l.visible = lights


func _smooth(key: StringName, target: float, k: float) -> float:
	var v: float = lerpf(float(_needle_values.get(key, target)), target, k)
	_needle_values[key] = v
	return v
