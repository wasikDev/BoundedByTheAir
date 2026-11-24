## Domknięcie kabiny wokół modelu kokpitu (CockpitModel): model ma ramy
## okien bez szyb i żebra dachu bez poszycia, więc tu dochodzą szyby
## wiatrochronu i okien bocznych, dach, pasy ścian nad i pod oknami, osłona
## tablicy, tył kabiny łączący się z poszyciem kadłuba i aluminiowy wierzch
## nosa przed szybą. Współrzędne w jednostkach modelu (CockpitModel.to_aircraft).
class_name CockpitClosure
extends RefCounted

## Wiatrochron (x >= 0): dół i góra przy słupku środkowym i przy słupku bocznym.
const WS_BOTTOM: Array[Vector3] = [Vector3(0.0, 1.69, -1.80), Vector3(1.29, 1.57, -1.46)]
const WS_TOP: Array[Vector3] = [Vector3(0.0, 2.64, -1.74), Vector3(1.43, 2.66, -1.23)]
## Ściana boczna (x), parapet i góra okien, dach, tył kabiny.
const WALL_X: float = 1.45
const SILL_Y: float = 1.52
const WINDOW_TOP_Y: float = 2.72
const ROOF_Y: float = 2.9
const REAR_Z: float = 1.47
const WALL_FRONT_Z: float = -1.54
## Osłona tablicy: górna krawędź tablicy (z, y) przy środku i przy burcie.
const COWL: Array[Vector3] = [Vector3(0.0, 1.66, -1.56), Vector3(1.34, 1.62, -1.52)]

const OLIVE: Color = Color(0.25, 0.26, 0.16)


static func build(parent: Node3D, interior: InteriorData) -> Node3D:
	var root: Node3D = Node3D.new()
	root.name = "Closure"
	parent.add_child(root)
	var glass: SurfaceTool = _begin()
	var walls: SurfaceTool = _begin()
	var glare: SurfaceTool = _begin()
	for sx: float in [-1.0, 1.0]:
		var b0: Vector3 = _m(WS_BOTTOM[0], sx)
		var b1: Vector3 = _m(WS_BOTTOM[1], sx)
		var t0: Vector3 = _m(WS_TOP[0], sx)
		var t1: Vector3 = _m(WS_TOP[1], sx)
		_quad(glass, b0, b1, t1, t0)
		# Okna boczne: od słupka wiatrochronu do tyłu kabiny.
		var x: float = sx * WALL_X
		var front_low: Vector3 = Vector3(x, SILL_Y, WS_BOTTOM[1].z)
		var front_high: Vector3 = Vector3(x, WINDOW_TOP_Y, WS_TOP[1].z)
		_quad(glass, _a(front_low), _a(Vector3(x, SILL_Y, REAR_Z * 0.42)), _a(Vector3(x, WINDOW_TOP_Y, REAR_Z * 0.42)), _a(front_high))
		_quad(walls, _a(Vector3(x, SILL_Y, REAR_Z * 0.42)), _a(Vector3(x, SILL_Y, REAR_Z)), _a(Vector3(x, WINDOW_TOP_Y, REAR_Z)), _a(Vector3(x, WINDOW_TOP_Y, REAR_Z * 0.42)))
		# Pas ściany pod parapetem (model ma ścianę tylko do y = 1.29) i nad oknami.
		_quad(walls, _a(Vector3(x, 0.0, WALL_FRONT_Z)), _a(Vector3(x, 0.0, REAR_Z)), _a(Vector3(x, SILL_Y, REAR_Z)), _a(Vector3(x, SILL_Y, WALL_FRONT_Z)))
		_quad(walls, _a(Vector3(x, WINDOW_TOP_Y, WS_TOP[1].z)), _a(Vector3(x, WINDOW_TOP_Y, REAR_Z)), _a(Vector3(x, ROOF_Y, REAR_Z)), _a(Vector3(x, ROOF_Y, WS_TOP[1].z)))
		# Klin między słupkiem wiatrochronu a ścianą.
		_tri(walls, _a(Vector3(x, SILL_Y, WALL_FRONT_Z)), _a(front_low), _a(front_high))
		# Pas nad wiatrochronem do dachu.
		_quad(walls, t0, t1, _a(Vector3(sx * WS_TOP[1].x, ROOF_Y, WS_TOP[1].z)), _a(Vector3(0.0, ROOF_Y, WS_TOP[0].z)))
		# Dach.
		_quad(walls, _a(Vector3(0.0, ROOF_Y, WS_TOP[0].z)), _a(Vector3(sx * WS_TOP[1].x, ROOF_Y, WS_TOP[1].z)),
				_a(Vector3(sx * WALL_X, ROOF_Y, REAR_Z)), _a(Vector3(0.0, ROOF_Y, REAR_Z)))
		_tri(walls, _a(Vector3(sx * WS_TOP[1].x, ROOF_Y, WS_TOP[1].z)), _a(Vector3(x, ROOF_Y, WS_TOP[1].z)), _a(Vector3(x, ROOF_Y, REAR_Z)))
		# Osłona tablicy: od górnej krawędzi tablicy do dołu wiatrochronu.
		_quad(glare, _m(COWL[0], sx), _m(COWL[1], sx), b1, b0)
		_tri(glare, _m(COWL[1], sx), _a(Vector3(x, COWL[1].y, COWL[1].z)), b1)
	# Dno pod podłogą modelu: zamyka szczeliny (np. przejście do nosa),
	# przez które przy wyciętym poszyciu było widać ziemię.
	_quad(walls, _a(Vector3(-WALL_X, 0.0, WALL_FRONT_Z)), _a(Vector3(WALL_X, 0.0, WALL_FRONT_Z)),
			_a(Vector3(WALL_X, 0.0, REAR_Z)), _a(Vector3(-WALL_X, 0.0, REAR_Z)))
	# Gródź za tablicą: pod tablicą widać było niebo przez wycięty nos.
	_quad(glare, _a(Vector3(-WALL_X, 0.0, -1.62)), _a(Vector3(WALL_X, 0.0, -1.62)),
			_a(Vector3(WALL_X, 1.6, -1.62)), _a(Vector3(-WALL_X, 1.6, -1.62)))
	_commit(root, glass, _glass(), "Glass")
	_commit(root, walls, _paint(OLIVE, 0.8), "Walls")
	_commit(root, glare, _paint(Color(0.05, 0.05, 0.045), 0.95), "GlareShield")
	if interior != null:
		_rear_ring(root, interior)
		_nose_top(root, interior)
	_center_panel(root)
	return root


## Środkowa płyta tablicy między pilotami (w miejscu radiostacji modelu):
## osobna płyta z przetłoczeniem, śrubami i tabliczkami opisów. Tarcze
## przyrządów dokłada Cockpit (InstrumentData z bezel = true).
static func _center_panel(root: Node3D) -> void:
	var z: float = -1.522
	var x0: float = -0.27
	var x1: float = 0.27
	var y0: float = 1.17
	var y1: float = 1.52
	var plate: SurfaceTool = _begin()
	_quad(plate, _a(Vector3(x0, y0, z)), _a(Vector3(x1, y0, z)), _a(Vector3(x1, y1, z)), _a(Vector3(x0, y1, z)))
	_commit(root, plate, _paint(Color(0.045, 0.045, 0.042), 0.6), "CenterPlate")
	# Obramowanie płyty i poziomy podział między rzędami tarcz.
	var trim: SurfaceTool = _begin()
	var t: float = 0.008
	for e: Array in [[x0, y0, x1, y0 + t], [x0, y1 - t, x1, y1], [x0, y0, x0 + t, y1], [x1 - t, y0, x1, y1], [x0, 1.318, x1, 1.318 + t * 0.6]]:
		_quad(trim, _a(Vector3(e[0], e[1], z + 0.004)), _a(Vector3(e[2], e[1], z + 0.004)),
				_a(Vector3(e[2], e[3], z + 0.004)), _a(Vector3(e[0], e[3], z + 0.004)))
	_commit(root, trim, _paint(Color(0.18, 0.18, 0.17), 0.4, 0.6), "CenterTrim")
	var screw: StandardMaterial3D = _paint(Color(0.3, 0.3, 0.28), 0.4, 0.7)
	for p: Vector2 in [Vector2(x0 + 0.016, y0 + 0.016), Vector2(x1 - 0.016, y0 + 0.016), Vector2(x0 + 0.016, y1 - 0.016),
			Vector2(x1 - 0.016, y1 - 0.016), Vector2(0.0, y1 - 0.016), Vector2(0.0, y0 + 0.016),
			Vector2(x0 + 0.016, 1.32), Vector2(x1 - 0.016, 1.32)]:
		var s: MeshInstance3D = MeshInstance3D.new()
		var cm: CylinderMesh = CylinderMesh.new()
		cm.top_radius = 0.0045
		cm.bottom_radius = 0.0045
		cm.height = 0.003
		cm.radial_segments = 8
		s.mesh = cm
		s.material_override = screw
		s.position = _a(Vector3(p.x, p.y, z + 0.004))
		s.rotation.x = PI * 0.5
		root.add_child(s)
	# Tabliczki: kremowy napis na czarnej blaszce.
	for pl: Array in [["RADIO COMPASS", Vector2(0.0, 1.497), 0.16]]:
		_placard(root, pl[0], _a(Vector3(pl[1].x, pl[1].y, z + 0.005)), pl[2] * CockpitModel.SCALE)


static func _placard(root: Node3D, text: String, pos: Vector3, width: float) -> void:
	var plate: MeshInstance3D = MeshInstance3D.new()
	var q: QuadMesh = QuadMesh.new()
	q.size = Vector2(width, 0.011)
	plate.mesh = q
	plate.material_override = _paint(Color(0.02, 0.02, 0.02), 0.5)
	plate.position = pos
	root.add_child(plate)
	var l: Label3D = Label3D.new()
	l.text = text
	l.font_size = 48
	l.pixel_size = 0.0075 / 48.0
	l.modulate = Color(0.85, 0.82, 0.68)
	l.outline_size = 0
	l.position = pos + Vector3(0, 0, 0.001)
	l.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS_ANISOTROPIC
	root.add_child(l)


## Pierścień łączący prostokątny przekrój kabiny z poszyciem kadłuba.
static func _rear_ring(root: Node3D, interior: InteriorData) -> void:
	var st: SurfaceTool = _begin()
	var z: float = CockpitModel.to_aircraft(Vector3(0, 0, REAR_Z)).z
	var lo: Vector3 = _a(Vector3(WALL_X, 0.0, REAR_Z))
	var hi: Vector3 = _a(Vector3(WALL_X, ROOF_Y, REAR_Z))
	var cabin: PackedVector2Array = PackedVector2Array([Vector2(lo.x, lo.y - 0.8), Vector2(hi.x, hi.y), Vector2(-hi.x, hi.y), Vector2(-lo.x, lo.y - 0.8), Vector2(lo.x, lo.y - 0.8)])
	var c: Vector2 = Vector2(0.0, 0.3)
	var n: int = 48
	for i: int in n:
		var a0: float = deg_to_rad(lerpf(-132.0, 132.0, float(i) / n))
		var a1: float = deg_to_rad(lerpf(-132.0, 132.0, float(i + 1) / n))
		var o0: Vector3 = interior.shell_point(z, a0)
		var o1: Vector3 = interior.shell_point(z, a1)
		var i0: Vector2 = CockpitCabin._ray_hit(cabin, c, Vector2(o0.x, o0.y))
		var i1: Vector2 = CockpitCabin._ray_hit(cabin, c, Vector2(o1.x, o1.y))
		_quad(st, o0, o1, Vector3(i1.x, i1.y, z), Vector3(i0.x, i0.y, z))
	_commit(root, st, _paint(OLIVE, 0.8), "RearRing")


## Wierzch nosa przed wiatrochronem: aluminium tuż nad poszyciem,
## spłaszczone pod dolną krawędzią szyby.
static func _nose_top(root: Node3D, interior: InteriorData) -> void:
	var st: SurfaceTool = _begin()
	var cap: float = _a(WS_BOTTOM[1]).y - 0.02
	var z1: float = CockpitCabin.PANEL_Z
	for iz: int in 10:
		var za: float = lerpf(-6.4, z1, float(iz) / 10.0)
		var zb: float = lerpf(-6.4, z1, float(iz + 1) / 10.0)
		for ia: int in 16:
			var a0: float = deg_to_rad(lerpf(-62.0, 62.0, float(ia) / 16.0))
			var a1: float = deg_to_rad(lerpf(-62.0, 62.0, float(ia + 1) / 16.0))
			_quad(st, _lift(interior, za, a0, cap), _lift(interior, zb, a0, cap), _lift(interior, zb, a1, cap), _lift(interior, za, a1, cap))
	_commit(root, st, _paint(Color(0.6, 0.62, 0.6), 0.45, 0.6), "NoseTop")


static func _lift(interior: InteriorData, z: float, a: float, cap: float) -> Vector3:
	var p: Vector3 = interior.shell_point(z, a)
	var c: Vector3 = Vector3(0.0, interior.shell_section(z).x, z)
	p += (p - c).normalized() * 0.02
	p.y = minf(p.y, cap)
	return p


static func _a(p: Vector3) -> Vector3:
	return CockpitModel.to_aircraft(p)


static func _m(p: Vector3, sx: float) -> Vector3:
	return CockpitModel.to_aircraft(Vector3(sx * p.x, p.y, p.z))


static func _begin() -> SurfaceTool:
	var st: SurfaceTool = SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	return st


static func _quad(st: SurfaceTool, a: Vector3, b: Vector3, c: Vector3, d: Vector3) -> void:
	for v: Vector3 in [a, b, c, a, c, d]:
		st.add_vertex(v)


static func _tri(st: SurfaceTool, a: Vector3, b: Vector3, c: Vector3) -> void:
	for v: Vector3 in [a, b, c]:
		st.add_vertex(v)


static func _commit(root: Node3D, st: SurfaceTool, mat: Material, n: String) -> void:
	st.generate_normals()
	var mi: MeshInstance3D = MeshInstance3D.new()
	mi.mesh = st.commit()
	mi.material_override = mat
	mi.name = n
	root.add_child(mi)


static func _paint(col: Color, rough: float, metal: float = 0.05) -> StandardMaterial3D:
	var m: StandardMaterial3D = StandardMaterial3D.new()
	m.albedo_color = col
	m.roughness = rough
	m.metallic = metal
	m.cull_mode = BaseMaterial3D.CULL_DISABLED
	return m


static func _glass() -> StandardMaterial3D:
	return CockpitCabin._glass()
