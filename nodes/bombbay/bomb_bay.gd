## Komora bombowa B-17F z modelu użytkownika (Rev7, po
## tools/import_bombbay.py: siatki już w układzie samolotu, każda z 12 bomb
## to osobny węzeł Bomb_<strona><poziom><kolumna>).
##
## Do modelu dochodzą tu: stojaki z zaczepami przy bombach, drzwi komory
## (dwa skrzydła na zawiasach przy burtach, profil spodu kadłuba z modelu
## zewnętrznego), pulpit na grodzi przedniej (dźwignia drzwi, zrzut,
## salwa awaryjna, lampki położenia drzwi), opisy szablonowe i zawleczki
## zabezpieczające bomb. Stan: BombBayState (sim/bombbay). Zrzucona bomba
## odczepia się od zaczepu i spada w świecie (balistycznie z oporem).
class_name BombBay
extends Node3D

const MODEL_PATH: String = "res://assets/models/b17g/bombbay/b17f_bomb_bay.glb"
## Grodzie komory (jak w tools/import_bombbay.py).
const Z_FRONT: float = -1.5
const Z_REAR: float = 2.49
## Profil spodu kadłuba od stępki do zawiasu drzwi (x, y), zmierzony na
## modelu zewnętrznym (b17g_exterior.glb, z = -0.5..1.5); zawias trafia
## w dolną krawędź ścian wnęki modelu komory.
const DOOR_PROFILE: PackedVector2Array = [Vector2(0.0, -1.425), Vector2(0.2, -1.4), Vector2(0.4, -1.36),
		Vector2(0.6, -1.3), Vector2(0.8, -1.228)]
const DOOR_OPEN_DEG: float = 84.0
## Prostokąt spodu modelu zewnętrznego wycinany, gdy drzwi nie są zamknięte
## (exterior_cutaway.gdshader, bay_open).
const BOMB_RADIUS: float = 0.174
const BOMB_LENGTH: float = 1.49
## Zasięg ręki przy obsłudze z kładki [m], od oka stojącej postaci; w kadłubie
## R75 kładka jest wysoko nad dolnymi bombami (do zawleczek się przykuca).
const REACH: float = 2.1
const G: float = 9.81
## Opór bomby: prędkość graniczna ok. 270 m/s.
const DRAG_K: float = G / (270.0 * 270.0)

enum Act { DOORS, TRAIN, SALVO, PIN }

## Komora w kadłubie użytkownika (FuselageModel, od paczki R81 o 0.5 m
## dłuższa niż w R75): grodzie (lico tylne grodzi za kokpitem i przednie
## grodzi radia), profil spodu poszycia od stępki do zawiasu (z = 0.3).
const R75_Z_FRONT: float = -1.05
const R75_Z_REAR: float = 2.22
const R75_DOOR_PROFILE: PackedVector2Array = [Vector2(0.0, -1.28), Vector2(0.2, -1.27), Vector2(0.4, -1.241),
		Vector2(0.6, -1.161), Vector2(0.8, -1.086)]
## Kładka R75 jest 0.38 m wyżej niż w modelu Rev7 (-0.62 zamiast -1.0):
## pulpit na grodzi tyle wyżej.
const R75_CATWALK_Y: float = -0.575
## Komora R81 (3.27 m między grodziami): bomby to atrapy 500 lb z modelu
## kadłuba (FuselageModel.take_bombs), w pełnej długości (1.502 m), po dwie
## jedna za drugą na dwóch poziomach przy każdej burcie. Stojaki (panele
## burtowe) są przy poszyciu, na zewnątrz bomb: zaczepy mają ramię na zewnątrz.
const R81_RACK_X: float = 0.89

## Bieżąca geometria komory (domyślnie model Rev7, fit_to_fuselage: R75).
var z_front: float = Z_FRONT
var z_rear: float = Z_REAR
var door_profile: PackedVector2Array = DOOR_PROFILE
var bomb_length: float = BOMB_LENGTH
var bomb_radius: float = BOMB_RADIUS
## Bomby z modelu kadłuba (R81): stojaki ma model, napisy szablonowe też.
var bombs_from_fuselage: bool = false
## Wierzch kładki (pulpit i salwa stoją względem niego).
var catwalk_y: float = -1.0
var bomb_dy: float = 0.0

var state: BombBayState
var model: Node3D
var aircraft: AircraftNode
## Wskazany celownikiem element (indeks w controls) albo -1.
var hovered: int = -1
## Elementy do obsługi: {act, index (bomba), title, pos, radius}.
var controls: Array[Dictionary] = []
var _bombs: Array[Node3D] = []
var _pins: Array[Node3D] = []
var _shackles: Array[Node3D] = []
var _doors: Array[Node3D] = []
var _door_outers: Array[MeshInstance3D] = []
## Wnętrze drzwi (blacha i usztywnienia): przy zamkniętych drzwiach
## w widoku z zewnątrz chowane, bo przebijałyby spód modelu zewnętrznego.
var _door_inners: Array[Node3D] = []
var _door_lever: Node3D
var _release_handle: Node3D
var _salvo_handle: Node3D
var _lamp_open: StandardMaterial3D
var _lamp_closed: StandardMaterial3D
var _lamp_ready: StandardMaterial3D
var _exterior_meshes: Array[GeometryInstance3D] = []
var _falling: Array[Dictionary] = []
var _mats: Dictionary = {}
var _handle_timer: float = 0.0


static func available() -> bool:
	return ResourceLoader.exists(MODEL_PATH)


## `in_fuselage`: komora w kadłubie użytkownika (FuselageModel): poszycie,
## kładka, liny, stojaki i grodzie ma kadłub, bomby to jego atrapy 500 lb
## (`fuselage_bombs`, FuselageModel.take_bombs); modelu Rev7 nie ładuje.
func build(path: String = MODEL_PATH, in_fuselage: bool = false,
		fuselage_bombs: Array[MeshInstance3D] = []) -> void:
	name = "BombBay"
	if in_fuselage:
		model = Node3D.new()
		model.name = "Model"
		add_child(model)
		_fit_to_fuselage(fuselage_bombs)
	else:
		model = (load(path) as PackedScene).instantiate() as Node3D
		model.name = "Model"
		add_child(model)
	var names: PackedStringArray = PackedStringArray()
	for c: Node in model.find_children("Bomb_*", "Node3D", true, false):
		if not String(c.name).contains("__"):
			names.append(String(c.name))
	names.sort()
	state = BombBayState.new(names)
	state.bomb_released.connect(_on_bomb_released)
	for n: String in names:
		_bombs.append(model.find_child(n, true, false) as Node3D)
	if not bombs_from_fuselage:
		# Atrapy z kadłuba mają już materiały FuselageModel.
		_tame_materials()
	_build_racks()
	_build_doors()
	_build_panel()
	_build_bomb_markings()
	_build_lights()
	update_view(0.0)


func _fit_to_fuselage(src: Array[MeshInstance3D]) -> void:
	z_front = R75_Z_FRONT
	z_rear = R75_Z_REAR
	door_profile = R75_DOOR_PROFILE
	catwalk_y = R75_CATWALK_Y
	bombs_from_fuselage = true
	# Poziom (od dołu) i kolumna (od przodu) z położenia atrapy: nazwy węzłów
	# z modelu ("Atrapa500_-1_0.62_0") Godot zmienia przy imporcie.
	var ys: Array[float] = []
	var zs: Array[float] = []
	for mi: MeshInstance3D in src:
		var p: Vector3 = mi.transform.origin
		if not ys.has(snappedf(p.y, 0.01)):
			ys.append(snappedf(p.y, 0.01))
		if not zs.has(snappedf(p.z, 0.01)):
			zs.append(snappedf(p.z, 0.01))
	ys.sort()
	zs.sort()
	for mi: MeshInstance3D in src:
		var p: Vector3 = mi.transform.origin
		var b: Node3D = Node3D.new()
		b.name = "Bomb_%s%d%d" % ["L" if p.x < 0.0 else "R", ys.find(snappedf(p.y, 0.01)), zs.find(snappedf(p.z, 0.01))]
		b.transform = mi.transform
		model.add_child(b)
		mi.transform = Transform3D.IDENTITY
		mi.name = "Body"
		b.add_child(mi)
		var box: AABB = mi.get_aabb()
		bomb_length = box.size.z
		bomb_radius = 0.5 * minf(box.size.x, box.size.y)


## Dodatkowe siatki z wycięciem spodu przy otwartych drzwiach (poszycie R75).
func add_exterior_meshes(list: Array[GeometryInstance3D]) -> void:
	_exterior_meshes.append_array(list)


## Spód modelu zewnętrznego (siatki z exterior_cutaway.gdshader), wycinany
## przy otwartych drzwiach.
func set_exterior(model_root: Node) -> void:
	_exterior_meshes.clear()
	if model_root == null:
		return
	for n: Node in model_root.find_children("*", "MeshInstance3D", true, false):
		_exterior_meshes.append(n as GeometryInstance3D)


static func _smooth(src: Mesh) -> ArrayMesh:
	var out: ArrayMesh = ArrayMesh.new()
	for s: int in src.get_surface_count():
		var st: SurfaceTool = SurfaceTool.new()
		st.create_from(src, s)
		st.index()
		st.generate_normals()
		st.set_material(src.surface_get_material(s))
		st.commit(out)
	return out


func _mat(key: String, color: Color, metallic: float = 0.0, roughness: float = 0.8) -> StandardMaterial3D:
	if not _mats.has(key):
		var m: StandardMaterial3D = StandardMaterial3D.new()
		m.albedo_color = color
		m.metallic = metallic
		m.roughness = roughness
		_mats[key] = m
	return _mats[key]


## Jak w RadioRoom: w scenie z jasnym niebem metal i farba wychodziły blado;
## farba ciemniejsza i matowa, metal mniej lustrzany. Tekstury zostają.
func _tame_materials() -> void:
	var cache: Dictionary = {}
	for n: Node in model.find_children("*", "MeshInstance3D", true, false):
		var mi: MeshInstance3D = n as MeshInstance3D
		for s: int in mi.mesh.get_surface_count():
			var src: StandardMaterial3D = mi.mesh.surface_get_material(s) as StandardMaterial3D
			if src == null:
				continue
			if not cache.has(src):
				var m: StandardMaterial3D = src.duplicate() as StandardMaterial3D
				var rn: String = src.resource_name
				# Kolory bez tekstur autor dobierał jako sRGB (podgląd VTK),
				# a glTF/Godot traktuje je jako liniowe: wychodziły blade.
				if m.albedo_texture == null:
					m.albedo_color = m.albedo_color.srgb_to_linear()
				if rn.begins_with("olive") or rn.begins_with("dark_green") or rn.begins_with("Join_Olive"):
					m.albedo_color = m.albedo_color.darkened(0.12)
					m.metallic = 0.0
					m.roughness = 0.85
				elif rn.begins_with("prop_"):
					# Bomby: oliwkowe z żółtym pasem, matowe (w jasnej scenie
					# nawet kolor autora wychodził szarawo, więc nieco ciemniej).
					m.albedo_color = m.albedo_color.darkened(0.25)
					m.metallic = 0.0
					m.roughness = 0.7
				else:
					m.metallic = minf(m.metallic, 0.5)
					m.roughness = maxf(m.roughness, 0.45)
				# Siatki AI bywają odwrócone (radio, kokpit): dwustronnie.
				m.cull_mode = BaseMaterial3D.CULL_DISABLED
				m.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS_ANISOTROPIC
				cache[src] = m
			mi.set_surface_override_material(s, cache[src])
		# Bomby bez normalnych w glTF wychodziły kanciaste: gładkie normalne.
		if String(mi.name).begins_with("Bomb_"):
			mi.mesh = _smooth(mi.mesh)


## Stojaki: przy każdej kolumnie bomb dwa pionowe ceowniki po stronie
## kładki (od dna wnęki do wręgi nad bombami), a przy każdej bombie
## zaczep (szczęki na uszach bomby) na ramieniu ze stojaka.
func _build_racks() -> void:
	var steel: StandardMaterial3D = _mat("rack", Color(0.2, 0.22, 0.17), 0.3, 0.6)
	var dark: StandardMaterial3D = _mat("shackle", Color(0.12, 0.12, 0.11), 0.5, 0.45)
	var cols: Dictionary = {}
	for b: Node3D in _bombs:
		var key: String = String(b.name).substr(5, 1) + String(b.name).substr(7, 1)
		if not cols.has(key):
			cols[key] = []
		(cols[key] as Array).append(b)
	for key: String in cols:
		if bombs_from_fuselage:
			break  # stojaki ma model kadłuba (panele burtowe R81)
		var col: Array = cols[key]
		var sx: float = -1.0 if key.begins_with("L") else 1.0
		var xin: float = 0.0
		var zc: float = 0.0
		var ytop: float = -10.0
		for b: Node3D in col:
			xin = maxf(xin, absf(b.position.x))
			zc = b.position.z
			ytop = maxf(ytop, b.position.y)
		var xr: float = sx * (xin - bomb_radius - 0.04)
		for dz: float in [-0.26, 0.26]:
			_box(self, "RackPost_%s_%d" % [key, int(signf(dz))], Vector3(xr, -0.5 + bomb_dy, zc + dz),
					Vector3(0.035, 1.12, 0.05), steel)
		_box(self, "RackHead_" + key, Vector3(xr, ytop + bomb_radius + 0.06, zc), Vector3(0.04, 0.04, 0.56), steel)
	for i: int in _bombs.size():
		var b: Node3D = _bombs[i]
		var sx: float = signf(b.position.x)
		var top: float = b.position.y + bomb_radius
		var sh: Node3D = Node3D.new()
		sh.name = "Shackle_" + String(b.name)
		sh.position = Vector3(b.position.x - (0.0 if bombs_from_fuselage else sx * 0.04), top + 0.03, b.position.z)
		add_child(sh)
		_box(sh, "Body", Vector3.ZERO, Vector3(0.045, 0.04, 0.3), dark)
		for dz: float in [-0.18, 0.18]:
			_box(sh, "Hook%d" % int(signf(dz)), Vector3(0, -0.035, dz), Vector3(0.025, 0.04, 0.025), dark)
		# Ramię do stojaka: Rev7 po stronie kładki (o promień bomby bliżej),
		# R81 przy burcie (panel burtowy R81_RACK_X).
		if bombs_from_fuselage:
			var arm: float = R81_RACK_X - absf(sh.position.x)
			_box(sh, "Arm", Vector3(sx * arm * 0.5, 0.0, 0), Vector3(arm, 0.03, 0.05), dark)
		else:
			_box(sh, "Arm", Vector3(-sx * bomb_radius * 0.5, 0.0, 0), Vector3(bomb_radius, 0.03, 0.05), dark)
		_shackles.append(sh)


## Skrzydła drzwi: blacha wzdłuż profilu spodu kadłuba (z zewnątrz kolor
## modelu zewnętrznego, od środka farba wnętrza), obrót wokół zawiasu
## przy burcie.
func _build_doors() -> void:
	var outside: StandardMaterial3D = _mat("door_out", Color(0.6, 0.61, 0.59), 0.55, 0.45)
	var inside: StandardMaterial3D = _mat("door_in", Color(0.33, 0.39, 0.29), 0.0, 0.85)
	var rib: StandardMaterial3D = _mat("door_rib", Color(0.28, 0.33, 0.25), 0.0, 0.8)
	for sx: float in [-1.0, 1.0]:
		var hinge: Vector2 = door_profile[door_profile.size() - 1]
		var pivot: Node3D = Node3D.new()
		pivot.name = "Door" + ("L" if sx < 0 else "R")
		pivot.position = Vector3(sx * hinge.x, hinge.y, 0.0)
		add_child(pivot)
		var pts: PackedVector2Array = PackedVector2Array()
		for p: Vector2 in door_profile:
			# Szczelina 4 mm na stępce.
			pts.append(Vector2(sx * maxf(p.x, 0.004) - sx * hinge.x, p.y - hinge.y))
		# Od środka blacha widoczna zawsze (dno komory), z zewnątrz tylko przy
		# uchylonych drzwiach: zamknięte zastępuje spód modelu zewnętrznego
		# (profile różnią się o 1-3 cm, więc blacha by przebijała).
		var inner: MeshInstance3D = MeshInstance3D.new()
		inner.name = "Inner"
		inner.mesh = _door_mesh(pts, 0.012, true, inside)
		pivot.add_child(inner)
		_door_inners.append(inner)
		var outer: MeshInstance3D = MeshInstance3D.new()
		outer.name = "Outer"
		outer.mesh = _door_mesh(pts, 0.0, false, outside)
		pivot.add_child(outer)
		_door_outers.append(outer)
		# Usztywnienia od środka (co ok. 0.5 m) i zawiasy.
		var z: float = (z_front + 0.04) + 0.25
		while z < (z_rear - 0.04) - 0.1:
			for k: int in range(pts.size() - 1):
				var a: Vector2 = pts[k]
				var b: Vector2 = pts[k + 1]
				var mid: Vector2 = 0.5 * (a + b)
				var d: Vector2 = b - a
				var mi: MeshInstance3D = _box(pivot, "Rib", Vector3(mid.x, mid.y + 0.025, z),
						Vector3(d.length() + 0.01, 0.045, 0.025), rib)
				mi.rotation.z = atan2(d.y, d.x)
				_door_inners.append(mi)
			z += 0.5
		for zh: float in [(z_front + 0.04) + 0.3, 0.5 * ((z_front + 0.04) + (z_rear - 0.04)), (z_rear - 0.04) - 0.3]:
			var h: MeshInstance3D = _cyl(pivot, "Hinge", Vector3(0, 0.0, zh), 0.022, 0.16, _mat("shackle", Color()))
			h.rotation.x = PI * 0.5
		_doors.append(pivot)


func _door_mesh(pts: PackedVector2Array, lift: float, up: bool, mat: Material) -> ArrayMesh:
	var mesh: ArrayMesh = ArrayMesh.new()
	var st: SurfaceTool = SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	for k: int in range(pts.size() - 1):
		var a: Vector2 = pts[k] + Vector2(0, lift)
		var b: Vector2 = pts[k + 1] + Vector2(0, lift)
		var quad: Array[Vector3] = [Vector3(a.x, a.y, (z_front + 0.04)), Vector3(b.x, b.y, (z_front + 0.04)),
				Vector3(b.x, b.y, (z_rear - 0.04)), Vector3(a.x, a.y, (z_rear - 0.04))]
		# Normalna ściany: prostopadła do odcinka profilu, w górę albo w dół.
		var d: Vector2 = (b - a).normalized()
		var n2: Vector2 = Vector2(-d.y, d.x)
		if (n2.y > 0.0) != up:
			n2 = -n2
		var n: Vector3 = Vector3(n2.x, n2.y, 0.0)
		var tri: Array[int] = [0, 1, 2, 0, 2, 3]
		# Kolejność wierzchołków zgodna z normalną (Godot: przód = zgodnie z zegarem).
		var face: Vector3 = (quad[1] - quad[0]).cross(quad[2] - quad[0])
		if face.dot(n) > 0.0:
			tri = [0, 2, 1, 0, 3, 2]
		for o: int in tri:
			st.set_normal(n)
			st.set_uv(Vector2(quad[o].z, quad[o].x))
			st.add_vertex(quad[o])
	st.set_material(mat)
	st.commit(mesh)
	return mesh


## Pulpit na grodzi przedniej (od strony komory), po prawej od drzwi:
## dźwignia drzwi (góra = zamknięte), rączka zrzutu kolejnego, czerwona
## rączka salwy awaryjnej za osłoną, lampki DOORS OPEN / CLOSED / READY.
func _build_panel() -> void:
	var z: float = z_front + 0.035
	var plate: StandardMaterial3D = _mat("plate", Color(0.06, 0.06, 0.055), 0.3, 0.6)
	var steel: StandardMaterial3D = _mat("lever", Color(0.55, 0.56, 0.52), 0.7, 0.35)
	var red: StandardMaterial3D = _mat("red", Color(0.62, 0.06, 0.04), 0.1, 0.5)
	var knob: StandardMaterial3D = _mat("knob", Color(0.08, 0.08, 0.08), 0.0, 0.4)
	var ink: Color = Color(0.95, 0.93, 0.85)
	var lift: float = catwalk_y + 1.0
	var c: Vector3 = Vector3(0.62, -0.22 + lift, z)
	var front: float = z + 0.0115
	_box(self, "PanelPlate", Vector3(c.x, c.y - 0.02, z), Vector3(0.36, 0.56, 0.02), plate)
	_label("BOMB BAY CONTROL", Vector3(c.x, c.y + 0.222, front), 0.024, ink)
	# Lampki położenia drzwi i gotowości do zrzutu.
	_lamp_closed = _lamp_mat(Color(0.9, 0.12, 0.08))
	_lamp_open = _lamp_mat(Color(0.15, 0.9, 0.2))
	_lamp_ready = _lamp_mat(Color(1.0, 0.75, 0.2))
	for l: Array in [[_lamp_closed, "CLOSED", -0.1], [_lamp_open, "OPEN", 0.0], [_lamp_ready, "READY", 0.1]]:
		var lp: Vector3 = Vector3(c.x + float(l[2]), c.y + 0.168, z + 0.015)
		var lamp: MeshInstance3D = _cyl(self, "Lamp" + String(l[1]), lp, 0.014, 0.02, l[0])
		lamp.rotation.x = PI * 0.5
		_label(String(l[1]), Vector3(lp.x, lp.y - 0.033, front), 0.014, ink)
	# Dźwignia drzwi: rączka w górę = zamknięte, w dół = otwarte.
	_door_lever = Node3D.new()
	_door_lever.name = "DoorLever"
	_door_lever.position = Vector3(c.x - 0.09, c.y - 0.12, z + 0.03)
	add_child(_door_lever)
	_box(_door_lever, "Arm", Vector3(0, 0.06, 0), Vector3(0.018, 0.12, 0.018), steel)
	_cyl(_door_lever, "Knob", Vector3(0, 0.125, 0), 0.02, 0.045, knob)
	_cyl(self, "LeverHub", Vector3(c.x - 0.09, c.y - 0.12, z + 0.02), 0.025, 0.02, steel).rotation.x = PI * 0.5
	_label("BOMB DOORS", Vector3(c.x, c.y + 0.085, front), 0.017, ink)
	_label("CLOSED", Vector3(c.x - 0.09, c.y + 0.04, front), 0.015, ink)
	_label("OPEN", Vector3(c.x - 0.09, c.y - 0.27, front), 0.015, ink)
	# Rączka zrzutu (ciągnięta do siebie).
	_release_handle = Node3D.new()
	_release_handle.name = "ReleaseHandle"
	_release_handle.position = Vector3(c.x + 0.09, c.y - 0.12, z + 0.02)
	add_child(_release_handle)
	_box(_release_handle, "Stem", Vector3(0, 0, 0.03), Vector3(0.014, 0.014, 0.06), steel)
	_box(_release_handle, "Grip", Vector3(0, 0, 0.065), Vector3(0.085, 0.022, 0.022), knob)
	_label("BOMB\nRELEASE", Vector3(c.x + 0.09, c.y - 0.02, front), 0.015, ink)
	_label("PULL", Vector3(c.x + 0.09, c.y - 0.19, front), 0.015, ink)
	# Salwa awaryjna: czerwona rączka po lewej od drzwi grodzi.
	var s: Vector3 = Vector3(-0.6, -0.28 + lift, z)
	_box(self, "SalvoPlate", s, Vector3(0.2, 0.26, 0.02), plate)
	_salvo_handle = Node3D.new()
	_salvo_handle.name = "SalvoHandle"
	_salvo_handle.position = Vector3(s.x, s.y - 0.04, z + 0.02)
	add_child(_salvo_handle)
	_box(_salvo_handle, "Stem", Vector3(0, 0, 0.03), Vector3(0.014, 0.014, 0.06), steel)
	_box(_salvo_handle, "Grip", Vector3(0, 0, 0.065), Vector3(0.11, 0.028, 0.028), red)
	var yellow: Color = Color(1.0, 0.85, 0.2)
	_label("EMERGENCY\nBOMB RELEASE\nSALVO", Vector3(s.x, s.y + 0.075, front), 0.017, yellow)
	_label("PULL", Vector3(s.x, s.y - 0.1, front), 0.017, yellow)
	controls.append({act = Act.DOORS, index = -1, title = "Dźwignia drzwi komory bombowej", pos = _door_lever.position + Vector3(0, 0.06, 0), radius = 0.1})
	controls.append({act = Act.TRAIN, index = -1, title = "Zrzut bomb (kolejno)", pos = _release_handle.position + Vector3(0, 0, 0.06), radius = 0.07})
	controls.append({act = Act.SALVO, index = -1, title = "Salwa awaryjna (otwiera drzwi i zrzuca wszystko)", pos = _salvo_handle.position + Vector3(0, 0, 0.06), radius = 0.09})


func _lamp_mat(c: Color) -> StandardMaterial3D:
	var m: StandardMaterial3D = StandardMaterial3D.new()
	m.albedo_color = c.darkened(0.6)
	m.emission_enabled = true
	m.emission = c
	m.emission_energy_multiplier = 0.0
	return m


## Opisy szablonowe na bombach (od strony kładki) i zawleczki z czerwoną
## zawieszką na zapalniku tylnym.
func _build_bomb_markings() -> void:
	var tag: StandardMaterial3D = _mat("tag", Color(0.75, 0.08, 0.05), 0.0, 0.7)
	var wire: StandardMaterial3D = _mat("wire", Color(0.7, 0.68, 0.6), 0.8, 0.3)
	for i: int in _bombs.size():
		var b: Node3D = _bombs[i]
		var sx: float = signf(b.position.x)
		# Napis na boku bomby zwróconym do kładki (atrapy R81 mają własny szablon).
		if not bombs_from_fuselage:
			var l: Label3D = _label("BOMB, G.P.\n500 LB. AN-M64\nTNT", Vector3(-sx * (bomb_radius + 0.002), 0.02, -0.15),
					0.03, Color(0.92, 0.82, 0.25), b)
			l.rotation.y = -sx * PI * 0.5
		var pin: Node3D = Node3D.new()
		pin.name = "Pin"
		# Zapalnik tylny: Rev7 na końcu bomby, R81 przed brzechwami (skrzynka
		# brzechw zasłaniałaby zawleczkę), na boku od strony kładki.
		if bombs_from_fuselage:
			pin.position = Vector3(-sx * bomb_radius * 0.75, bomb_radius * 0.5, 0.5 * bomb_length - 0.45)
		else:
			pin.position = Vector3(-sx * 0.05, bomb_radius * 0.4, 0.5 * bomb_length - 0.12)
		b.add_child(pin)
		_box(pin, "Wire", Vector3(0, 0, 0), Vector3(0.004, 0.004, 0.08), wire)
		var flag: MeshInstance3D = _box(pin, "Tag", Vector3(-sx * 0.03, -0.05, 0.02), Vector3(0.003, 0.08, 0.045), tag)
		flag.rotation.z = sx * 0.2
		var tl: Label3D = _label("SAFE", Vector3(-sx * 0.032, -0.05, 0.02), 0.014, Color(1, 1, 1), pin)
		tl.rotation.y = -sx * PI * 0.5
		_pins.append(pin)
		# Wskazuje się bok bomby od strony kładki (bomby wiszą w stosie, więc
		# celownik na środek dolnej trafiałby w wyższą).
		controls.append({act = Act.PIN, index = i, title = state.bombs[i].title(),
				pos = b.position - Vector3(sx * bomb_radius * 0.8, 0, 0), radius = 0.13})


func _build_lights() -> void:
	for z: float in ([-0.55, 1.75] if bombs_from_fuselage else [-0.6, 1.6]):
		var light: OmniLight3D = OmniLight3D.new()
		light.name = "BayLight"
		light.position = Vector3(0.0, 1.0, z)
		light.omni_range = 2.8
		light.light_energy = 0.35
		light.light_color = Color(1.0, 0.9, 0.75)
		add_child(light)


func _box(parent: Node3D, n: String, pos: Vector3, size: Vector3, mat: Material) -> MeshInstance3D:
	var mi: MeshInstance3D = MeshInstance3D.new()
	var bm: BoxMesh = BoxMesh.new()
	bm.size = size
	mi.mesh = bm
	mi.material_override = mat
	mi.position = pos
	mi.name = n
	parent.add_child(mi)
	return mi


func _cyl(parent: Node3D, n: String, pos: Vector3, r: float, h: float, mat: Material) -> MeshInstance3D:
	var mi: MeshInstance3D = MeshInstance3D.new()
	var cm: CylinderMesh = CylinderMesh.new()
	cm.top_radius = r
	cm.bottom_radius = r
	cm.height = h
	cm.radial_segments = 16
	mi.mesh = cm
	mi.material_override = mat
	mi.position = pos
	mi.name = n
	parent.add_child(mi)
	return mi


## Napis szablonowy przodem do tyłu samolotu (+Z), czytelny z kładki.
func _label(text: String, pos: Vector3, size: float, color: Color, parent: Node3D = null) -> Label3D:
	var l: Label3D = Label3D.new()
	l.text = text
	# size = wysokość wiersza [m] (czcionka 64 px).
	l.pixel_size = size / 64.0
	l.font_size = 64
	l.outline_size = 0
	l.modulate = color
	l.position = pos
	l.shaded = false
	l.double_sided = false
	l.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS_ANISOTROPIC
	l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	l.line_spacing = -6.0
	(parent if parent != null else self).add_child(l)
	return l


## Element pod celownikiem (punkt i kierunek w układzie samolotu) albo -1.
func pick(origin: Vector3, dir: Vector3) -> int:
	# Z trafionych wygrywa element najbliżej osi celownika (względem jego
	# promienia): bomby wiszą w stosie, więc promień do dolnej przechodzi
	# blisko boku wyższej.
	var best: int = -1
	var best_score: float = INF
	for i: int in controls.size():
		var c: Dictionary = controls[i]
		if c.act == Act.PIN and state.bombs[c.index].released:
			continue
		var p: Vector3 = c.pos
		var t: float = (p - origin).dot(dir)
		if t <= 0.0 or t > REACH:
			continue
		var score: float = (origin + dir * t).distance_to(p) / float(c.radius)
		if score <= 1.0 and score < best_score:
			best = i
			best_score = score
	return best


func activate(i: int) -> void:
	if i < 0 or i >= controls.size():
		return
	var c: Dictionary = controls[i]
	match c.act:
		Act.DOORS:
			state.toggle_doors()
		Act.TRAIN:
			_handle_timer = 0.4
			state.start_train()
		Act.SALVO:
			state.salvo()
		Act.PIN:
			state.toggle_pin(c.index)


func control_text(i: int) -> String:
	var c: Dictionary = controls[i]
	match c.act:
		Act.DOORS:
			return "%s: %s  [LPM: %s]" % [c.title, state.door_text(), "zamknij" if state.door_motor > 0 or state.doors_open() else "otwórz"]
		Act.TRAIN:
			return "%s: %s  [LPM]" % [c.title, "zostało %d" % state.remaining() if state.doors_open() else "drzwi zamknięte, blokada"]
		Act.SALVO:
			return "%s  [LPM]" % c.title
		Act.PIN:
			var b: BombBayState.Bomb = state.bombs[c.index]
			return "%s: %s  [LPM: %s zawleczkę]" % [c.title, "zabezpieczona" if b.safety_pin else "UZBROJONA",
					"wyjmij" if b.safety_pin else "włóż"]
	return ""


func step(dt: float) -> void:
	state.step(dt)
	_step_falling(dt)


func update_view(dt: float) -> void:
	var open: float = smoothstep(0.0, 1.0, state.doors)
	if _doors.size() == 2:
		_doors[0].rotation.z = deg_to_rad(DOOR_OPEN_DEG) * open
		_doors[1].rotation.z = -deg_to_rad(DOOR_OPEN_DEG) * open
	if _door_lever != null:
		var cmd: float = 1.0 if state.door_motor > 0 or (state.door_motor == 0 and state.doors_open()) else 0.0
		_door_lever.rotation.x = lerp_angle(_door_lever.rotation.x, deg_to_rad(150.0) * cmd, minf(1.0, 10.0 * dt) if dt > 0.0 else 1.0)
	_handle_timer = maxf(0.0, _handle_timer - dt)
	if _release_handle != null:
		_release_handle.position.z = z_front + 0.055 + (0.05 if _handle_timer > 0.0 or state.train_active else 0.0)
	if _salvo_handle != null:
		_salvo_handle.position.z = z_front + 0.055 + (0.07 if state.salvo_armed else 0.0)
	_lamp_closed.emission_energy_multiplier = 2.0 if state.doors_closed() else 0.0
	_lamp_open.emission_energy_multiplier = 2.0 if state.doors_open() else 0.0
	_lamp_ready.emission_energy_multiplier = 2.0 if state.doors_open() and state.remaining() > 0 else 0.0
	for i: int in _pins.size():
		_pins[i].visible = state.bombs[i].safety_pin
	var cut: float = 1.0 if not state.doors_closed() else 0.0
	for o: MeshInstance3D in _door_outers:
		o.visible = cut > 0.0
	var inside_shown: bool = cut > 0.0 or aircraft == null or aircraft.interior_visible()
	for n: Node3D in _door_inners:
		n.visible = inside_shown
	for g: GeometryInstance3D in _exterior_meshes:
		g.set_instance_shader_parameter(&"bay_open", cut)
	# Wnętrze komory widać z zewnątrz tylko przy otwartych drzwiach.
	if model != null and aircraft != null and not aircraft.interior_visible():
		model.visible = cut > 0.0


## Bomba odczepia się od zaczepu i spada w świecie: prędkość samolotu
## w punkcie zaczepu, grawitacja, opór; po uderzeniu w ziemię znika
## (uzbrojona: błysk i dym).
func _on_bomb_released(index: int, armed: bool) -> void:
	var b: Node3D = _bombs[index]
	var shackle: Node3D = _shackles[index] if index < _shackles.size() else null
	if shackle != null:
		for h: Node in shackle.get_children():
			if String(h.name).begins_with("Hook"):
				(h as Node3D).rotation.z = 0.6 * signf(b.position.x)
	if aircraft != null:
		aircraft.bomb_dropped(BombBayState.BOMB_MASS_KG)
	var world: Node = aircraft.get_parent() if aircraft != null else null
	if world == null or not b.is_inside_tree():
		b.visible = false
		return
	var xf: Transform3D = b.global_transform
	b.get_parent().remove_child(b)
	world.add_child(b)
	b.global_transform = xf
	var vel: Vector3 = aircraft.fm.state.velocity + xf.basis.y * -0.5
	var alt: float = aircraft.fm.state.altitude() + (xf.origin - aircraft.global_position).y
	_falling.append({node = b, vel = vel, alt = alt, armed = armed, t = 0.0})


func _step_falling(dt: float) -> void:
	for k: int in range(_falling.size() - 1, -1, -1):
		var f: Dictionary = _falling[k]
		var n: Node3D = f.node
		if not is_instance_valid(n):
			_falling.remove_at(k)
			continue
		var v: Vector3 = f.vel
		v += (Vector3(0, -G, 0) - v * v.length() * DRAG_K) * dt
		f.vel = v
		f.t = float(f.t) + dt
		n.global_position += v * dt
		f.alt = float(f.alt) + v.y * dt
		# Nos za wektorem prędkości (stateczniki), łagodnie.
		if v.length() > 1.0:
			var target: Basis = Basis.looking_at(v.normalized(), Vector3.UP if absf(v.normalized().y) < 0.99 else Vector3.FORWARD)
			n.global_basis = n.global_basis.orthonormalized().slerp(target, minf(1.0, 0.8 * dt))
		if float(f.alt) <= 0.0 or float(f.t) > 120.0:
			if f.armed and float(f.alt) <= 0.0:
				_explosion(n.global_position)
			n.queue_free()
			_falling.remove_at(k)


func _explosion(pos: Vector3) -> void:
	var fw: FxWorld = FxWorld.of(aircraft) if aircraft != null else null
	if fw != null:
		fw.bomb_explosion(pos)
