## Kabina pilotów B-17F (grafika): zamknięta oliwkowa kabina z wiatrochronem
## w kształcie V (dwie przednie szyby, słupek środkowy, szyby narożne),
## oknami bocznymi w ramach, dachem, osłoną tablicy, tablicą z dolną osłoną,
## podestami i fotelami pilotów, panelami bocznymi z przełącznikami,
## uchwytami gaśnic silników i panelem gaśnic podwieszonym pod górną ramą.
## Poszycie kadłuba jest w tym miejscu ukryte (InteriorData.shell_hidden),
## a tył kabiny łączy się z nim pierścieniem na REAR_Z.
## Wymiary wg zdjęć kokpitu (reference/b17_interior/01_kokpit.png) i modelu
## zewnętrznego; HIST-TODO: rysunki Boeinga.
class_name CockpitCabin
extends RefCounted

## Płaszczyzna lica tablicy przyrządów, pokład (podesty) i ściany.
const PANEL_Z: float = -5.445
const PANEL_BOTTOM: float = 0.10
const DECK_Y: float = -0.30
const FLOOR_Y: float = -1.0
const AISLE_X: float = 0.22
const WALL_X: float = 0.90
const SILL_Y: float = 0.55
const SIDE_TOP: Vector2 = Vector2(0.78, 1.10)
const REAR_Z: float = -4.1
const ROOF_Z: float = -4.95
## Linia dolna (parapet) i górna wiatrochronu: środek, słupek, narożnik (x >= 0).
const SILL: Array[Vector3] = [Vector3(0.0, 0.77, -5.92), Vector3(0.56, 0.70, -5.70), Vector3(0.90, 0.55, -5.44)]
const TOP: Array[Vector3] = [Vector3(0.0, 1.21, -5.24), Vector3(0.50, 1.19, -5.17), Vector3(0.78, 1.10, -5.12)]
## Przekrój dachu za wiatrochronem (x, y).
const ROOF: Array[Vector2] = [Vector2(0.0, 1.30), Vector2(0.50, 1.25), Vector2(0.78, 1.10)]
## Górna krawędź tablicy (x, y) — obniża się ku burtom pod szyby narożne.
const PANEL_TOP: Array[Vector2] = [Vector2(0.0, 0.72), Vector2(0.56, 0.70), Vector2(0.90, 0.56)]
## Okna boczne: szyba stała i przesuwna (z od przodu), za nimi ściana.
const SIDE_PANES: Array[Vector2] = [Vector2(-99.0, -4.97), Vector2(-4.93, -4.36)]
const SEAT_X: float = 0.45
const SEAT_Z: float = -4.70

const OLIVE: Color = Color(0.16, 0.19, 0.175)
const OLIVE_DARK: Color = Color(0.105, 0.125, 0.115)
const FRAME: Color = Color(0.10, 0.105, 0.09)
const PANEL_BLACK: Color = Color(0.075, 0.075, 0.07)
const DECK: Color = Color(0.2, 0.21, 0.19)
const LEATHER: Color = Color(0.2, 0.14, 0.09)
const RED: Color = Color(0.78, 0.07, 0.05)

const CUTAWAY: Shader = preload("res://nodes/cockpit/exterior_cutaway.gdshader")

var _mats: Dictionary = {}
var _rivets: PackedVector3Array = PackedVector3Array()


static func build(parent: Node3D, interior: InteriorData) -> Node3D:
	var c: CockpitCabin = CockpitCabin.new()
	return c._build(parent, interior)


func _build(parent: Node3D, interior: InteriorData) -> Node3D:
	var root: Node3D = Node3D.new()
	root.name = "Cabin"
	parent.add_child(root)
	var walls: SurfaceTool = _begin()
	var glass: SurfaceTool = _begin()
	var glare: SurfaceTool = _begin()
	var deck: SurfaceTool = _begin()
	var panel: SurfaceTool = _begin()
	for sx: float in [-1.0, 1.0]:
		_windshield(glass, sx)
		_side_band(walls, glass, sx)
		_lower_wall(walls, sx)
		_roof(walls, sx)
		_glare_shield(glare, sx)
		_deck(deck, sx)
	_panel(panel)
	if interior != null:
		_rear_ring(walls, interior)
		_nose_top(root, interior)
	_commit(root, walls, _paint(OLIVE, 0.75), "Walls")
	_commit(root, glass, _glass(), "Glass")
	_commit(root, glare, _paint(Color(0.05, 0.05, 0.045), 0.95, 0.0), "GlareShield")
	_commit(root, deck, _paint(DECK, 0.8, 0.1), "Deck")
	_commit(root, panel, _paint(PANEL_BLACK, 0.85, 0.05), "PanelFace")
	_frames(root)
	_overhead(root)
	for sx: float in [-1.0, 1.0]:
		_seat(root, sx)
		_side_panel(root, sx)
	_rivet_mesh(root)
	return root


## Podmienia materiały modelu zewnętrznego na wersję z wycięciem kabiny
## (exterior_cutaway.gdshader, który też wydłuża nos), zachowując kolor, metaliczność i chropowatość.
## `cabin` = false: bez wycięcia kabiny i wydłużenia nosa (model zewnętrzny
## bez kadłuba, gdy kadłub daje FuselageModel); zostają otwory uszkodzeń.
static func apply_exterior_cutaway(model: Node, cabin: bool = true) -> void:
	for n: Node in model.find_children("*", "MeshInstance3D", true, false):
		var mi: MeshInstance3D = n as MeshInstance3D
		if mi.mesh == null or mi.has_meta(&"own_material"):
			continue  # own_material: model z własnymi teksturami PBR (EngineDetail)
		# Shader wydłuża nos poza pierwotny obrys siatki.
		mi.extra_cull_margin = 2.8
		for s: int in mi.mesh.get_surface_count():
			var src: Material = mi.get_active_material(s)
			var sm: ShaderMaterial = ShaderMaterial.new()
			sm.shader = CUTAWAY
			if not cabin:
				sm.set_shader_parameter("nose_add", 0.0)
				sm.set_shader_parameter("half_x", -1.0)
			if src is BaseMaterial3D:
				var b: BaseMaterial3D = src as BaseMaterial3D
				sm.set_shader_parameter("albedo", b.albedo_color)
				sm.set_shader_parameter("metallic", b.metallic)
				sm.set_shader_parameter("roughness", b.roughness)
				_user_material(sm, b)
			# Śmigła (węzły prop_*): czarne łopaty z żółtymi końcówkami.
			if _under_propeller(mi, model):
				sm.set_shader_parameter("paint_scheme", 2)
			mi.set_surface_override_material(s, sm)


## Materiały modelu użytkownika (R76: skrzydła, gondole, usterzenie, po
## nazwach materiałów): poszycie malowane jak kadłub R75 (b17f_paint OD/NG,
## bez rysowanych styków blach, bo model ma własne listwy), listwy i pokrywy
## ciemniej; reszta (okucia, silniki, śmigła, opony, światła) w kolorach autora
## przestrojonych jak FuselageModel._tame_materials (sRGB -> liniowe, mniej
## metalu, matowiej). Model AI bez nazw materiałów zostaje bez zmian.
const USER_PAINT_TONE: Dictionary = {"Kamuflaz": 1.0, "Dol": 1.0, "Panel": 0.92, "Listwa": 0.72}


static func _user_material(sm: ShaderMaterial, b: BaseMaterial3D) -> void:
	var nm: String = String(b.resource_name)
	if nm == "":
		return
	sm.set_shader_parameter("paint_seams", 0.0)
	if USER_PAINT_TONE.has(nm):
		sm.set_shader_parameter("paint_tone", USER_PAINT_TONE[nm])
		return
	sm.set_shader_parameter("paint_scheme", 0)
	sm.set_shader_parameter("albedo", b.albedo_color.srgb_to_linear())
	sm.set_shader_parameter("metallic", minf(b.metallic, 0.5) * 0.7)
	sm.set_shader_parameter("roughness", maxf(b.roughness, 0.5))


static func _under_propeller(n: Node, model: Node) -> bool:
	while n != null and n != model:
		if String(n.name).begins_with("prop_"):
			return true
		n = n.get_parent()
	return false


# --- powierzchnie -------------------------------------------------------------

func _windshield(st: SurfaceTool, sx: float) -> void:
	var s: Array[Vector3] = _mirror(SILL, sx)
	var t: Array[Vector3] = _mirror(TOP, sx)
	_quad(st, s[0], s[1], t[1], t[0])
	_quad(st, s[1], s[2], t[2], t[1])


## Pas okien bocznych: między parapetem (WALL_X, SILL_Y) a górą (SIDE_TOP),
## od słupka narożnego do REAR_Z; szyby w SIDE_PANES, reszta ściana.
func _side_band(walls: SurfaceTool, glass: SurfaceTool, sx: float) -> void:
	var segs: Array = [[-99.0, SIDE_PANES[0].y, glass], [SIDE_PANES[0].y, SIDE_PANES[1].x, walls],
			[SIDE_PANES[1].x, SIDE_PANES[1].y, glass], [SIDE_PANES[1].y, REAR_Z, walls]]
	for sg: Array in segs:
		var za: float = sg[0]
		var zb: float = sg[1]
		_quad(sg[2], _band(0.0, za, sx), _band(0.0, zb, sx), _band(1.0, zb, sx), _band(1.0, za, sx))


## Punkt pasa okien: t = 0 parapet, 1 góra; z < krawędzi przedniej = krawędź.
func _band(t: float, z: float, sx: float) -> Vector3:
	var front: float = lerpf(SILL[2].z, TOP[2].z, t)
	var x: float = lerpf(WALL_X, SIDE_TOP.x, t)
	var y: float = lerpf(SILL_Y, SIDE_TOP.y, t)
	return Vector3(sx * x, y, maxf(z, front))


func _lower_wall(st: SurfaceTool, sx: float) -> void:
	var x: float = sx * WALL_X
	_quad(st, Vector3(x, DECK_Y, PANEL_Z), Vector3(x, DECK_Y, REAR_Z), Vector3(x, SILL_Y, REAR_Z), Vector3(x, SILL_Y, PANEL_Z))
	# Klin między tablicą a narożnikiem wiatrochronu.
	_tri(st, Vector3(x, SILL_Y, PANEL_Z), Vector3(x, SILL_Y, SILL[2].z), Vector3(x, PANEL_TOP[2].y, PANEL_Z))


func _roof(st: SurfaceTool, sx: float) -> void:
	var t: Array[Vector3] = _mirror(TOP, sx)
	var r0: Array[Vector3] = []
	var r1: Array[Vector3] = []
	for p: Vector2 in ROOF:
		r0.append(Vector3(sx * p.x, p.y, ROOF_Z))
		r1.append(Vector3(sx * p.x, p.y, REAR_Z))
	for i: int in ROOF.size() - 1:
		_quad(st, t[i], t[i + 1], r0[i + 1], r0[i])
		_quad(st, r0[i], r0[i + 1], r1[i + 1], r1[i])
	# Trójkąt między górą okna bocznego a dachem nad słupkiem narożnym.
	_tri(st, t[2], r0[2], _band(1.0, ROOF_Z, sx))


## Osłona tablicy: od górnej krawędzi tablicy do parapetu wiatrochronu.
func _glare_shield(st: SurfaceTool, sx: float) -> void:
	var s: Array[Vector3] = _mirror(SILL, sx)
	var p: Array[Vector3] = []
	for v: Vector2 in PANEL_TOP:
		p.append(Vector3(sx * v.x, v.y, PANEL_Z))
	_quad(st, p[0], p[1], s[1], s[0])
	_quad(st, p[1], p[2], s[2], s[1])


## Podest pilota: wierzch, ściana od przejścia i tył.
func _deck(st: SurfaceTool, sx: float) -> void:
	var xi: float = sx * AISLE_X
	var xo: float = sx * WALL_X
	_quad(st, Vector3(xi, DECK_Y, PANEL_Z), Vector3(xo, DECK_Y, PANEL_Z), Vector3(xo, DECK_Y, REAR_Z), Vector3(xi, DECK_Y, REAR_Z))
	_quad(st, Vector3(xi, FLOOR_Y, PANEL_Z), Vector3(xi, DECK_Y, PANEL_Z), Vector3(xi, DECK_Y, REAR_Z), Vector3(xi, FLOOR_Y, REAR_Z))
	_quad(st, Vector3(xi, FLOOR_Y, REAR_Z), Vector3(xi, DECK_Y, REAR_Z), Vector3(xo, DECK_Y, REAR_Z), Vector3(xo, FLOOR_Y, REAR_Z))


## Lico tablicy (wielokąt z obniżonymi narożnikami) i osłona pod nią do pokładu.
func _panel(st: SurfaceTool) -> void:
	var outline: PackedVector2Array = PackedVector2Array([Vector2(-WALL_X, PANEL_BOTTOM), Vector2(WALL_X, PANEL_BOTTOM)])
	for i: int in range(PANEL_TOP.size() - 1, -1, -1):
		outline.append(PANEL_TOP[i])
	for i: int in range(1, PANEL_TOP.size()):
		outline.append(Vector2(-PANEL_TOP[i].x, PANEL_TOP[i].y))
	var tri: PackedInt32Array = Geometry2D.triangulate_polygon(outline)
	for k: int in tri:
		st.add_vertex(Vector3(outline[k].x, outline[k].y, PANEL_Z))
	var skirt: PackedVector2Array = PackedVector2Array([Vector2(-WALL_X, DECK_Y), Vector2(-AISLE_X, DECK_Y),
			Vector2(-AISLE_X, FLOOR_Y), Vector2(AISLE_X, FLOOR_Y), Vector2(AISLE_X, DECK_Y), Vector2(WALL_X, DECK_Y),
			Vector2(WALL_X, PANEL_BOTTOM), Vector2(-WALL_X, PANEL_BOTTOM)])
	tri = Geometry2D.triangulate_polygon(skirt)
	for k: int in tri:
		st.add_vertex(Vector3(skirt[k].x, skirt[k].y, PANEL_Z + 0.06))
	# Uskok między licem tablicy a cofniętą osłoną dolną.
	_quad(st, Vector3(-WALL_X, PANEL_BOTTOM, PANEL_Z), Vector3(WALL_X, PANEL_BOTTOM, PANEL_Z),
			Vector3(WALL_X, PANEL_BOTTOM, PANEL_Z + 0.06), Vector3(-WALL_X, PANEL_BOTTOM, PANEL_Z + 0.06))


## Pierścień łączący przekrój kabiny z poszyciem kadłuba na REAR_Z.
func _rear_ring(st: SurfaceTool, interior: InteriorData) -> void:
	var cabin: PackedVector2Array = PackedVector2Array([Vector2(WALL_X, FLOOR_Y - 0.05), Vector2(WALL_X, SILL_Y),
			SIDE_TOP, ROOF[1], ROOF[0], Vector2(-ROOF[1].x, ROOF[1].y), Vector2(-SIDE_TOP.x, SIDE_TOP.y),
			Vector2(-WALL_X, SILL_Y), Vector2(-WALL_X, FLOOR_Y - 0.05)])
	var c: Vector2 = Vector2(0.0, 0.1)
	var n: int = 48
	for i: int in n:
		var a0: float = deg_to_rad(lerpf(-132.0, 132.0, float(i) / n))
		var a1: float = deg_to_rad(lerpf(-132.0, 132.0, float(i + 1) / n))
		var o0: Vector3 = interior.shell_point(REAR_Z, a0)
		var o1: Vector3 = interior.shell_point(REAR_Z, a1)
		var i0: Vector2 = _ray_hit(cabin, c, Vector2(o0.x, o0.y))
		var i1: Vector2 = _ray_hit(cabin, c, Vector2(o1.x, o1.y))
		_quad(st, o0, o1, Vector3(i1.x, i1.y, REAR_Z), Vector3(i0.x, i0.y, REAR_Z))


## Przecięcie półprostej c -> p z łamaną (najbliższe c); brak = p.
static func _ray_hit(poly: PackedVector2Array, c: Vector2, p: Vector2) -> Vector2:
	var best: Vector2 = p
	var best_d: float = INF
	for i: int in poly.size() - 1:
		var hit: Variant = Geometry2D.segment_intersects_segment(c, c + (p - c) * 4.0, poly[i], poly[i + 1])
		if hit != null and (hit as Vector2).distance_to(c) < best_d:
			best = hit
			best_d = (hit as Vector2).distance_to(c)
	return best


# --- ramy, panele, fotele -----------------------------------------------------

func _frames(root: Node3D) -> void:
	var m: StandardMaterial3D = _paint(FRAME, 0.75, 0.1)
	for sx: float in [-1.0, 1.0]:
		var s: Array[Vector3] = _mirror(SILL, sx)
		var t: Array[Vector3] = _mirror(TOP, sx)
		_bar(root, s[0], s[1], 0.05, 0.03, m, true)
		_bar(root, s[1], s[2], 0.05, 0.03, m, true)
		_bar(root, t[0], t[1], 0.06, 0.035, m, true)
		_bar(root, t[1], t[2], 0.06, 0.035, m, true)
		_bar(root, s[1], t[1], 0.045, 0.04, m, true)
		_bar(root, s[2], t[2], 0.06, 0.05, m, true)
		# Okna boczne: parapet, góra i słupki między szybami.
		_bar(root, _band(0.0, -99.0, sx), _band(0.0, REAR_Z, sx), 0.05, 0.04, m, true)
		_bar(root, _band(1.0, -99.0, sx), _band(1.0, REAR_Z, sx), 0.05, 0.04, m, true)
		for z: float in [-4.95, -4.35]:
			_bar(root, _band(0.0, z, sx), _band(1.0, z, sx), 0.04, 0.04, m, true)
		# Wręgi dachu i podłużnica nad oknami.
		for z: float in [-4.6]:
			_bar(root, Vector3(sx * ROOF[2].x, ROOF[2].y, z), Vector3(sx * ROOF[1].x, ROOF[1].y, z), 0.05, 0.05, m, false)
			_bar(root, Vector3(sx * ROOF[1].x, ROOF[1].y, z), Vector3(0, ROOF[0].y, z), 0.05, 0.05, m, false)
		# Listwa tapicerki na krawędzi osłony tablicy.
		for i: int in PANEL_TOP.size() - 1:
			_bar(root, Vector3(sx * PANEL_TOP[i].x, PANEL_TOP[i].y + 0.01, PANEL_Z + 0.02),
					Vector3(sx * PANEL_TOP[i + 1].x, PANEL_TOP[i + 1].y + 0.01, PANEL_Z + 0.02), 0.045, 0.05, _paint(Color(0.04, 0.04, 0.035), 0.95), false)
	# Słupek środkowy wiatrochronu (szerszy) i kompas magnetyczny na nim.
	_bar(root, SILL[0], TOP[0], 0.07, 0.05, m, true)
	var compass: MeshInstance3D = _box(root, TOP[0] + Vector3(0, -0.07, 0.07), Vector3(0.07, 0.06, 0.06), _paint(Color(0.06, 0.06, 0.06), 0.4, 0.3), "Compass")
	compass.rotation_degrees.x = -20.0
	var face: MeshInstance3D = _box(compass, Vector3(0, 0, 0.031), Vector3(0.045, 0.03, 0.002), _paint(Color(0.85, 0.8, 0.6), 0.6), "CompassCard")
	face.name = "CompassCard"


## Panel gaśnic: podwieszony pod górną ramą wiatrochronu, pochylony do pilotów.
## Tarcze (termometr, podciśnienie) są przyrządami CockpitData.
func _overhead(root: Node3D) -> void:
	var node: Node3D = Node3D.new()
	node.name = "OverheadPanel"
	node.position = Vector3(0.0, 1.10, -5.15)
	node.rotation.x = -atan(0.35)
	root.add_child(node)
	var black: StandardMaterial3D = _paint(PANEL_BLACK, 0.8, 0.05)
	_box(node, Vector3.ZERO, Vector3(0.34, 0.15, 0.05), black, "Box")
	_box(node, Vector3(0, 0.09, -0.02), Vector3(0.12, 0.04, 0.03), _paint(FRAME, 0.75, 0.1), "Bracket")
	_box(node, Vector3(0, -0.055, 0.026), Vector3(0.11, 0.02, 0.003), _paint(Color(0.82, 0.8, 0.72), 0.6), "Plate")
	var lbl: Label3D = _text(node, "FIRE EXTINGUISHER", Vector3(0, -0.055, 0.0285), 0.0062, Color(0.1, 0.1, 0.1))
	lbl.name = "PlateText"
	# Dwa czerwone uchwyty (T) pod tarczami i przełącznik wyboru silnika.
	for sx: float in [-1.0, 1.0]:
		_box(node, Vector3(sx * 0.145, -0.035, 0.035), Vector3(0.008, 0.03, 0.02), _paint(RED, 0.5), "Handle")
		_box(node, Vector3(sx * 0.145, -0.052, 0.045), Vector3(0.028, 0.009, 0.009), _paint(RED, 0.5), "HandleGrip")
	_box(node, Vector3(0, 0.025, 0.027), Vector3(0.03, 0.03, 0.006), _paint(Color(0.12, 0.12, 0.12), 0.5, 0.5), "Selector")


## Wierzch nosa przed wiatrochronem widziany z kabiny: aluminium tuż nad
## poszyciem, spłaszczone pod linią parapetu (poszycie jest tam ukryte).
func _nose_top(root: Node3D, interior: InteriorData) -> void:
	var st: SurfaceTool = _begin()
	var nz: int = 10
	var na: int = 16
	var z0: float = -6.4
	var z1: float = PANEL_Z
	for iz: int in nz:
		var za: float = lerpf(z0, z1, float(iz) / nz)
		var zb: float = lerpf(z0, z1, float(iz + 1) / nz)
		for ia: int in na:
			var a0: float = deg_to_rad(lerpf(-62.0, 62.0, float(ia) / na))
			var a1: float = deg_to_rad(lerpf(-62.0, 62.0, float(ia + 1) / na))
			_quad(st, _lift(interior, za, a0), _lift(interior, zb, a0), _lift(interior, zb, a1), _lift(interior, za, a1))
	_commit(root, st, _paint(Color(0.6, 0.62, 0.6), 0.45, 0.6), "NoseTop")


static func _lift(interior: InteriorData, z: float, a: float) -> Vector3:
	var p: Vector3 = interior.shell_point(z, a)
	var c: Vector3 = Vector3(0.0, interior.shell_section(z).x, z)
	p += (p - c).normalized() * 0.02
	p.y = minf(p.y, _sill_y(absf(p.x)) - 0.015)
	return p


static func _sill_y(x: float) -> float:
	for i: int in SILL.size() - 1:
		if x <= SILL[i + 1].x:
			return lerpf(SILL[i].y, SILL[i + 1].y, inverse_lerp(SILL[i].x, SILL[i + 1].x, x))
	return SILL[SILL.size() - 1].y


func _seat(root: Node3D, sx: float) -> void:
	var x: float = sx * SEAT_X
	var metal: StandardMaterial3D = _paint(OLIVE_DARK, 0.6, 0.3)
	var cushion: StandardMaterial3D = _paint(LEATHER, 0.8)
	_box(root, Vector3(x, 0.5 * (DECK_Y + 0.08), SEAT_Z + 0.02), Vector3(0.12, 0.08 - DECK_Y, 0.12), metal, "SeatPost")
	_box(root, Vector3(x, 0.10, SEAT_Z), Vector3(0.5, 0.05, 0.46), metal, "SeatPan")
	_box(root, Vector3(x, 0.15, SEAT_Z + 0.01), Vector3(0.46, 0.06, 0.42), cushion, "SeatCushion")
	var back: MeshInstance3D = _box(root, Vector3(x, 0.50, SEAT_Z + 0.27), Vector3(0.46, 0.62, 0.07), cushion, "SeatBack")
	back.rotation_degrees.x = 10.0
	var armor: MeshInstance3D = _box(root, Vector3(x, 0.52, SEAT_Z + 0.33), Vector3(0.5, 0.75, 0.025), metal, "SeatArmor")
	armor.rotation_degrees.x = 10.0
	for ax: float in [-1.0, 1.0]:
		_box(root, Vector3(x + ax * 0.26, 0.28, SEAT_Z + 0.03), Vector3(0.04, 0.03, 0.34), metal, "Armrest")
		_box(root, Vector3(x + ax * 0.26, 0.2, SEAT_Z + 0.17), Vector3(0.03, 0.16, 0.03), metal, "ArmPost")


## Panel boczny na ścianie przy pilocie: przełączniki, dwie tarcze, tabliczki;
## po stronie drugiego pilota czerwone uchwyty gaśnic silników 1-4.
func _side_panel(root: Node3D, sx: float) -> void:
	var node: Node3D = Node3D.new()
	node.name = "SidePanel%s" % ("L" if sx < 0 else "R")
	node.position = Vector3(sx * (WALL_X - 0.09), 0.22, -5.12)
	# Lico zwrócone do środka kabiny i lekko do pilota.
	node.rotation.y = -sx * deg_to_rad(70.0)
	root.add_child(node)
	var black: StandardMaterial3D = _paint(PANEL_BLACK, 0.6, 0.3)
	_box(node, Vector3.ZERO, Vector3(0.46, 0.30, 0.16), _paint(OLIVE_DARK, 0.7, 0.2), "Console")
	_box(node, Vector3(0, 0.0, 0.082), Vector3(0.43, 0.27, 0.006), black, "Face")
	var sw: StandardMaterial3D = _paint(Color(0.78, 0.78, 0.74), 0.3, 0.8)
	for r: int in 2:
		for c: int in 6:
			var t: MeshInstance3D = _box(node, Vector3(-0.17 + 0.05 * c, 0.09 - 0.06 * r, 0.095), Vector3(0.006, 0.022, 0.006), sw, "Switch")
			t.rotation_degrees.x = 25.0 if (r + c) % 3 else -25.0
		_text(node, "IGN  GEN  BATT  PITOT  LDG  PASS", Vector3(-0.045, 0.06 - 0.06 * r, 0.086), 0.0045, Color(0.85, 0.83, 0.75))
	for c: int in 2:
		var d: MeshInstance3D = _cyl(node, Vector3(-0.12 + 0.1 * c, -0.085, 0.088), 0.032, 0.008, Color(0.05, 0.05, 0.05), "Dial")
		d.rotation_degrees.x = 90.0
		var rim: MeshInstance3D = _cyl(node, Vector3(-0.12 + 0.1 * c, -0.085, 0.086), 0.036, 0.006, Color(0.55, 0.55, 0.52), "DialRim")
		rim.rotation_degrees.x = 90.0
		_box(node, Vector3(-0.12 + 0.1 * c, -0.078, 0.093), Vector3(0.003, 0.024, 0.002), _paint(Color(0.92, 0.9, 0.8), 0.6), "DialNeedle")
	if sx > 0.0:
		_box(node, Vector3(0.12, -0.035, 0.088), Vector3(0.16, 0.025, 0.004), _paint(Color(0.82, 0.8, 0.72), 0.6), "FirePlate")
		_text(node, "ENGINE FIRE EXT.", Vector3(0.12, -0.035, 0.091), 0.0055, Color(0.1, 0.1, 0.1))
		for k: int in 4:
			_box(node, Vector3(0.06 + 0.04 * k, -0.08, 0.1), Vector3(0.012, 0.012, 0.035), _paint(RED, 0.5), "FireHandleStem")
			_box(node, Vector3(0.06 + 0.04 * k, -0.08, 0.12), Vector3(0.03, 0.014, 0.014), _paint(RED, 0.5), "FireHandle")
	else:
		_box(node, Vector3(0.13, -0.08, 0.088), Vector3(0.13, 0.05, 0.004), _paint(Color(0.82, 0.8, 0.72), 0.6), "Plate")
		_text(node, "PILOT'S\nSWITCH PANEL", Vector3(0.13, -0.08, 0.091), 0.0055, Color(0.1, 0.1, 0.1))


# --- pomocnicze ---------------------------------------------------------------

static func _mirror(pts: Array[Vector3], sx: float) -> Array[Vector3]:
	var out: Array[Vector3] = []
	for p: Vector3 in pts:
		out.append(Vector3(sx * p.x, p.y, p.z))
	return out


func _begin() -> SurfaceTool:
	var st: SurfaceTool = SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	return st


static func _quad(st: SurfaceTool, a: Vector3, b: Vector3, c: Vector3, d: Vector3) -> void:
	for v: Vector3 in [a, b, c, a, c, d]:
		st.add_vertex(v)


static func _tri(st: SurfaceTool, a: Vector3, b: Vector3, c: Vector3) -> void:
	for v: Vector3 in [a, b, c]:
		st.add_vertex(v)


func _commit(root: Node3D, st: SurfaceTool, mat: Material, n: String) -> void:
	st.generate_normals()
	var mi: MeshInstance3D = MeshInstance3D.new()
	mi.mesh = st.commit()
	mi.material_override = mat
	mi.name = n
	root.add_child(mi)


func _paint(col: Color, rough: float, metal: float = 0.15) -> StandardMaterial3D:
	var key: String = "%s/%.2f/%.2f" % [col.to_html(), rough, metal]
	if _mats.has(key):
		return _mats[key]
	var m: StandardMaterial3D = StandardMaterial3D.new()
	m.albedo_color = col
	m.roughness = rough
	m.metallic = metal
	m.cull_mode = BaseMaterial3D.CULL_DISABLED
	_mats[key] = m
	return m


static func _glass() -> StandardMaterial3D:
	var m: StandardMaterial3D = StandardMaterial3D.new()
	m.albedo_color = Color(0.75, 0.85, 0.9, 0.07)
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	m.roughness = 0.05
	m.metallic_specular = 0.8
	m.cull_mode = BaseMaterial3D.CULL_DISABLED
	return m


func _box(parent: Node3D, center: Vector3, size: Vector3, mat: Material, n: String) -> MeshInstance3D:
	var mi: MeshInstance3D = MeshInstance3D.new()
	var b: BoxMesh = BoxMesh.new()
	b.size = size
	mi.mesh = b
	mi.material_override = mat
	mi.position = center
	mi.name = n
	parent.add_child(mi)
	return mi


func _cyl(parent: Node3D, pos: Vector3, r: float, h: float, col: Color, n: String) -> MeshInstance3D:
	var mi: MeshInstance3D = MeshInstance3D.new()
	var cy: CylinderMesh = CylinderMesh.new()
	cy.top_radius = r
	cy.bottom_radius = r
	cy.height = h
	cy.radial_segments = 24
	mi.mesh = cy
	mi.material_override = _paint(col, 0.5, 0.3)
	mi.position = pos
	mi.name = n
	parent.add_child(mi)
	return mi


## Listwa ramy od a do b (szerokość w, grubość h w stronę wnętrza kabiny);
## `rivets` dodaje rząd nitów wzdłuż listwy.
func _bar(parent: Node3D, a: Vector3, b: Vector3, w: float, h: float, mat: Material, rivets: bool) -> void:
	var d: Vector3 = b - a
	var len: float = d.length()
	if len < 0.001:
		return
	var z: Vector3 = d / len
	var mid: Vector3 = 0.5 * (a + b)
	# "Do wnętrza": od listwy w stronę osi kabiny (punkt (0, 0.4, z)).
	var inward: Vector3 = Vector3(0.0, 0.4, mid.z) - mid
	inward = (inward - z * inward.dot(z)).normalized()
	var x: Vector3 = inward.cross(z).normalized()
	var mi: MeshInstance3D = MeshInstance3D.new()
	var bm: BoxMesh = BoxMesh.new()
	bm.size = Vector3(w, h, len + 0.01)
	mi.mesh = bm
	mi.material_override = mat
	mi.transform = Transform3D(Basis(x, inward, z), mid + inward * 0.5 * h)
	mi.name = "Frame"
	parent.add_child(mi)
	if rivets:
		var n: int = int(len / 0.045)
		for k: int in n:
			var p: Vector3 = a + d * ((k + 0.5) / n) + inward * (h + 0.001)
			_rivets.append(p + x * 0.3 * w)
			_rivets.append(p - x * 0.3 * w)


func _rivet_mesh(root: Node3D) -> void:
	var mm: MultiMesh = MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	var sm: SphereMesh = SphereMesh.new()
	sm.radius = 0.0035
	sm.height = 0.004
	sm.radial_segments = 6
	sm.rings = 3
	mm.mesh = sm
	mm.instance_count = _rivets.size()
	for i: int in _rivets.size():
		mm.set_instance_transform(i, Transform3D(Basis.IDENTITY, _rivets[i]))
	var mmi: MultiMeshInstance3D = MultiMeshInstance3D.new()
	mmi.multimesh = mm
	mmi.material_override = _paint(Color(0.2, 0.2, 0.17), 0.4, 0.5)
	mmi.name = "Rivets"
	root.add_child(mmi)


func _text(parent: Node3D, s: String, pos: Vector3, size: float, col: Color) -> Label3D:
	var l: Label3D = Label3D.new()
	l.text = s
	l.pixel_size = size / 32.0
	l.font_size = 32
	l.modulate = col
	l.outline_size = 0
	l.position = pos
	parent.add_child(l)
	return l
