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

const OLIVE: Color = Color(0.16, 0.19, 0.175)


static var _lift_on: bool = false


## `r94`: środek tablicy ma tablica R94 (bez płyty _center_panel).
## `r95`: pulpit z opisami ma model R95 (bez _pedestal).
static func build(parent: Node3D, interior: InteriorData, equipment_only: bool = false, r94: bool = false,
		r95: bool = false) -> Node3D:
	_lift_on = equipment_only
	var root: Node3D = Node3D.new()
	root.name = "Closure"
	parent.add_child(root)
	if equipment_only:
		# Kabina z kadłuba (FuselageModel): tylko panele i opisy.
		if not r94:
			_center_panel(root)
		if not r95:
			_pedestal(root)
		_side_panels(root)
		return root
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
	_pedestal(root)
	_side_panels(root)
	return root


## Boczne panele przy burtach (jednostki modelu): tabliczki nad tarczami
## płyty przesuniętej do przodu (CockpitModel.SIDE_PANEL_SHIFT), przed nią
## płyta montażowa ze skrzynką interkomu i regulatorem tlenu (za oparciem
## fotela nie byłoby ich widać). Tarcze i przełączniki dokłada Cockpit.
## HIST-TODO: rozmieszczenie wg AN 01-20EF-1 (B-17F).
static func _side_panels(root: Node3D) -> void:
	var cream: Color = Color(0.86, 0.83, 0.7)
	var box_mat: StandardMaterial3D = _paint(Color(0.035, 0.035, 0.033), 0.85)
	var knob_mat: StandardMaterial3D = _paint(Color(0.06, 0.06, 0.06), 0.45, 0.2)
	var steel: StandardMaterial3D = _paint(Color(0.5, 0.5, 0.48), 0.4, 0.75)
	var dz: float = CockpitModel.SIDE_PANEL_SHIFT.z
	for sx: float in [-1.0, 1.0]:
		var face: Basis = Basis(Vector3.UP, -sx * PI * 0.5)
		var wall: float = sx * 1.252
		# Tabliczki na płycie przyrządów.
		_text(root, "OXYGEN", _a(Vector3(wall - sx * 0.002, 1.232, -0.024 + dz)), face, 0.022, cream)
		_text(root, "CARB AIR" if sx < 0 else "BRAKES", _a(Vector3(wall - sx * 0.002, 1.232, 0.249 + dz)), face, 0.018, cream)
		# Płyta montażowa przed panelem (w miejscu skrzynki dźwigni modelu),
		# od półki do wysokości płyty panelu.
		var plate: MeshInstance3D = _part(root, _box(Vector3(0.03, 0.27, 0.3)),
				_a(Vector3(sx * 1.325, 0.97, -0.845)), box_mat)
		plate.name = "SidePlate" + ("L" if sx < 0 else "R")
		# Skrzynka interkomu (jack box) na płycie: przełącznik i gniazdo.
		var jb: Node3D = Node3D.new()
		jb.name = "JackBox" + ("L" if sx < 0 else "R")
		jb.transform = Transform3D(face, _a(Vector3(sx * 1.275, 1.08, -0.77)))
		root.add_child(jb)
		_part(jb, _box(Vector3(0.075, 0.1, 0.035)), Vector3.ZERO, box_mat)
		var sel: MeshInstance3D = _part(jb, _cyl(0.014, 0.012), Vector3(0, 0.012, 0.022), knob_mat)
		sel.rotation.x = PI * 0.5
		_part(jb, _box(Vector3(0.004, 0.016, 0.004)), Vector3(0.004, 0.017, 0.03), _paint(cream, 0.6)).rotation.z = -0.6
		var jack: MeshInstance3D = _part(jb, _cyl(0.006, 0.01), Vector3(0, -0.03, 0.02), steel)
		jack.rotation.x = PI * 0.5
		for k: int in 5:
			var a: float = lerpf(-1.1, 1.1, k / 4.0)
			_part(jb, _box(Vector3(0.002, 0.006, 0.001)), Vector3(sin(a) * 0.022, 0.012 + cos(a) * 0.022, 0.018), _paint(cream, 0.6)).rotation.z = -a
		_text(jb, "INTERPHONE", Vector3(0, 0.04, 0.018), Basis(), 0.012 / CockpitModel.SCALE, cream)
		_text(jb, "COMP   LIAISON   CALL", Vector3(0, -0.012, 0.018), Basis(), 0.007 / CockpitModel.SCALE, cream)
		# Regulator tlenu (typ A-12): skrzynka z czerwoną dźwignią awaryjną i tarczą.
		var reg: Node3D = Node3D.new()
		reg.name = "OxygenRegulator" + ("L" if sx < 0 else "R")
		reg.transform = Transform3D(face, _a(Vector3(sx * 1.27, 1.06, -0.93)))
		root.add_child(reg)
		_part(reg, _box(Vector3(0.09, 0.075, 0.04)), Vector3.ZERO, _paint(Color(0.12, 0.13, 0.09), 0.8))
		var dial: MeshInstance3D = _part(reg, _cyl(0.016, 0.004), Vector3(-0.018, 0.008, 0.021), _paint(Color(0.9, 0.88, 0.8), 0.6))
		dial.rotation.x = PI * 0.5
		_part(reg, _box(Vector3(0.012, 0.03, 0.01)), Vector3(0.026, 0.0, 0.025), _paint(Color(0.6, 0.06, 0.05), 0.45))
		_text(reg, "AUTO-MIX", Vector3(-0.018, -0.022, 0.0205), Basis(), 0.006 / CockpitModel.SCALE, Color(0.9, 0.9, 0.85))


## Pulpit między pilotami (jednostki modelu): opisy i skale przepustnic,
## turbo, obrotów i mieszanki, numery silników, blokada przepustnic,
## panel autopilota na tylnej części wierzchu i lampka nad pulpitem.
## HIST-TODO: dokładne napisy i rozmieszczenie wg AN 01-20EF-1 (B-17F).
static func _pedestal(root: Node3D) -> void:
	# Pulpit przesunięty do przodu razem z modelem (CockpitModel.PEDESTAL_SHIFT_Z).
	var PS: Vector3 = Vector3(0.0, 0.0, CockpitModel.PEDESTAL_SHIFT_Z)
	var up: Basis = Basis(Vector3.RIGHT, -PI * 0.5)
	var cream: Color = Color(0.86, 0.83, 0.7)
	var top_y: float = 0.992
	var marks: SurfaceTool = _begin()
	# Wierzch: przepustnice (szczeliny wzdłuż z, do przodu = OPEN).
	var thr_x: Array[float] = [-0.135, -0.045, 0.045, 0.135]
	for i: int in 4:
		_text(root, str(i + 1), _a(PS + Vector3(thr_x[i], top_y, 0.04)), up, 0.026, cream)
	for k: int in 6:
		var z: float = lerpf(-0.42, -0.08, k / 5.0)
		var w: float = 0.03 if k % 5 == 0 else 0.016
		for sx: float in [-1.0, 1.0]:
			_flat_mark(marks, PS + Vector3(sx * 0.205, top_y, z), w, 0.004)
	_text(root, "OPEN", _a(PS + Vector3(0.205, top_y, -0.39)), up, 0.02, cream)
	_text(root, "CLOSED", _a(PS + Vector3(0.205, top_y, -0.05)), up, 0.02, cream)
	# Turbo: skala 0..8 obok prowadnic, z przodu pulpitu.
	var turbo_y: float = 1.162
	for k: int in 9:
		var z: float = lerpf(-0.725, -0.585, k / 8.0)
		_flat_mark(marks, PS + Vector3(0.232, turbo_y, z), 0.022 if k % 2 == 0 else 0.012, 0.003)
		if k % 4 == 0:
			_text(root, str(8 - k), _a(PS + Vector3(0.262, turbo_y, z)), up, 0.016, cream)
	_text(root, "TURBO BOOST", _a(PS + Vector3(0.0, turbo_y, -0.548)), up, 0.018, cream)
	# Tylna ściana: obroty (wyżej) i mieszanka (niżej), skale i opisy.
	var back: float = 0.236
	for k: int in 5:
		var y: float = lerpf(0.60, 0.80, k / 4.0)
		_mark(marks, PS + Vector3(-0.205, y, back), 0.02 if k % 2 == 0 else 0.011, 0.003)
	_text(root, "PROP", _a(PS + Vector3(-0.205, 0.875, back)), Basis(), 0.016, cream)
	_text(root, "INCREASE", _a(PS + Vector3(-0.205, 0.83, back)), Basis(), 0.016, cream)
	_text(root, "DECREASE", _a(PS + Vector3(-0.205, 0.575, back)), Basis(), 0.016, cream)
	for row: Array in [["AUTO RICH", 0.565], ["AUTO LEAN", 0.505], ["IDLE CUT-OFF", 0.445]]:
		_mark(marks, PS + Vector3(0.205, row[1], back), 0.02, 0.003)
		_text(root, row[0], _a(PS + Vector3(0.205, row[1] - 0.022, back)), Basis(), 0.013, cream)
	_text(root, "MIXTURE", _a(PS + Vector3(0.0, 0.385, back + 0.06)), Basis(), 0.02, cream)
	_commit(root, marks, _paint(cream, 0.6), "PedestalMarks")
	# Blokada przepustnic: mała dźwignia z czerwoną gałką z prawej strony wierzchu.
	var steel: StandardMaterial3D = _paint(Color(0.55, 0.56, 0.55), 0.35, 0.8)
	var lock: Node3D = Node3D.new()
	lock.name = "ThrottleLock"
	lock.position = _a(PS + Vector3(0.27, 0.92, -0.18))
	lock.rotation.x = -0.5
	root.add_child(lock)
	_part(lock, _cyl(0.005, 0.07), Vector3(0, 0.035, 0), steel)
	_part(lock, _sphere(0.011), Vector3(0, 0.072, 0), _paint(Color(0.55, 0.06, 0.05), 0.4))
	_text(root, "LOCK", _a(PS + Vector3(0.275, 0.86, -0.05)), Basis(Vector3.UP, PI * 0.5), 0.014, cream)
	# Panel autopilota C-1 na tylnej części wierzchu (opadająca płyta).
	var ap: Node3D = Node3D.new()
	ap.name = "AutopilotPanel"
	ap.position = _a(PS + Vector3(0.0, 0.94, 0.16))
	ap.rotation.x = -0.9
	root.add_child(ap)
	var ap_mat: StandardMaterial3D = _paint(Color(0.025, 0.025, 0.024), 0.95)
	ap_mat.metallic_specular = 0.1
	_part(ap, _box(Vector3(0.2, 0.075, 0.008)), Vector3.ZERO, ap_mat)
	var knob: StandardMaterial3D = _paint(Color(0.06, 0.06, 0.06), 0.45, 0.2)
	for k: int in 3:
		var kx: float = (k - 1) * 0.055
		var kn: MeshInstance3D = _part(ap, _cyl(0.011, 0.012), Vector3(kx, -0.008, 0.008), knob)
		kn.rotation.x = PI * 0.5
		_part(ap, _box(Vector3(0.002, 0.008, 0.002)), Vector3(kx, 0.0, 0.0145), _paint(cream, 0.6))
		_text(ap, ["AIL", "RUD", "ELEV"][k], Vector3(kx, 0.022, 0.0045), Basis(), 0.011, cream)
	_text(ap, "AUTOPILOT", Vector3(0.0, -0.03, 0.0045), Basis(), 0.012, cream)
	# Lampka nad pulpitem: dzienne doświetlenie ciemnego wnętrza kabiny.
	var light: OmniLight3D = OmniLight3D.new()
	light.position = _a(PS + Vector3(0.0, 1.9, -0.2))
	light.omni_range = 1.4
	light.light_energy = 0.35
	light.light_color = Color(1.0, 0.95, 0.85)
	root.add_child(light)


static func _flat_mark(st: SurfaceTool, c: Vector3, w: float, h: float) -> void:
	_quad(st, _a(c + Vector3(-w * 0.5, 0.0, -h * 0.5)), _a(c + Vector3(w * 0.5, 0.0, -h * 0.5)),
			_a(c + Vector3(w * 0.5, 0.0, h * 0.5)), _a(c + Vector3(-w * 0.5, 0.0, h * 0.5)))


static func _mark(st: SurfaceTool, c: Vector3, w: float, h: float) -> void:
	_quad(st, _a(c + Vector3(-w * 0.5, -h * 0.5, 0.0)), _a(c + Vector3(w * 0.5, -h * 0.5, 0.0)),
			_a(c + Vector3(w * 0.5, h * 0.5, 0.0)), _a(c + Vector3(-w * 0.5, h * 0.5, 0.0)))


## Napis (wysokość liter w metrach) zwrócony w kierunku +z bazy `basis`.
static func _text(parent: Node3D, s: String, pos: Vector3, basis: Basis, height: float, col: Color) -> Label3D:
	var l: Label3D = Label3D.new()
	l.text = s
	l.font_size = 48
	l.pixel_size = height * CockpitModel.SCALE / 34.0
	l.modulate = col
	l.outline_size = 0
	l.double_sided = false
	l.transform = Transform3D(basis, pos)
	l.position += basis.z * 0.0015
	l.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS_ANISOTROPIC
	parent.add_child(l)
	return l


static func _part(parent: Node3D, mesh: Mesh, pos: Vector3, mat: Material) -> MeshInstance3D:
	var mi: MeshInstance3D = MeshInstance3D.new()
	mi.mesh = mesh
	mi.material_override = mat
	mi.position = pos
	parent.add_child(mi)
	return mi


static func _cyl(r: float, h: float) -> CylinderMesh:
	var m: CylinderMesh = CylinderMesh.new()
	m.top_radius = r
	m.bottom_radius = r
	m.height = h
	m.radial_segments = 12
	return m


static func _sphere(r: float) -> SphereMesh:
	var m: SphereMesh = SphereMesh.new()
	m.radius = r
	m.height = 2.0 * r
	m.radial_segments = 12
	m.rings = 6
	return m


static func _box(size: Vector3) -> BoxMesh:
	var m: BoxMesh = BoxMesh.new()
	m.size = size
	return m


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
	_quad(plate, _al(Vector3(x0, y0, z)), _al(Vector3(x1, y0, z)), _al(Vector3(x1, y1, z)), _al(Vector3(x0, y1, z)))
	_commit(root, plate, _paint(Color(0.045, 0.045, 0.042), 0.6), "CenterPlate")
	# Obramowanie płyty i poziomy podział między rzędami tarcz.
	var trim: SurfaceTool = _begin()
	var t: float = 0.008
	for e: Array in [[x0, y0, x1, y0 + t], [x0, y1 - t, x1, y1], [x0, y0, x0 + t, y1], [x1 - t, y0, x1, y1], [x0, 1.318, x1, 1.318 + t * 0.6]]:
		_quad(trim, _al(Vector3(e[0], e[1], z + 0.004)), _al(Vector3(e[2], e[1], z + 0.004)),
				_al(Vector3(e[2], e[3], z + 0.004)), _al(Vector3(e[0], e[3], z + 0.004)))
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
		s.position = _al(Vector3(p.x, p.y, z + 0.004))
		s.rotation.x = PI * 0.5
		root.add_child(s)
	# Tabliczki: kremowy napis na czarnej blaszce.
	for pl: Array in [["RADIO COMPASS", Vector2(0.0, 1.497), 0.16]]:
		_placard(root, pl[0], _al(Vector3(pl[1].x, pl[1].y, z + 0.005)), pl[2] * CockpitModel.SCALE)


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


## Jak _a, z podniesieniem tablicy do kadłuba R87 (CockpitModel.panel_lift).
static func _al(p: Vector3) -> Vector3:
	var q: Vector3 = CockpitModel.to_aircraft(p)
	return q + Vector3(0.0, CockpitModel.panel_lift(q) if _lift_on else 0.0, 0.0)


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
