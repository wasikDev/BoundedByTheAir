## Stanowisko nawigatora B-17G w nosie (lewa burta, za bombardierem):
## stół z mapą i przyrządami nawigacyjnymi, lampka na wysięgniku, obrotowy
## fotel, tablica nawigatora (tarcze żywe: Cockpit, przyrządy "nav_*"),
## podwieszony kompas magnetyczny, astrodome z uchwytem sekstantu,
## dryfomierz B-3, skrzynka radiokompasu BC-434, skrzynka interkomu BC-366,
## regulator tlenu A-12 oraz karabiny policzkowe .50 w oknach.
## Tylko grafika (kolizja stołu w InteriorData). Układ samolotu: -Z do
## przodu, +X w prawo, Y w górę.
## Źródła: AN 01-20EG-1 (instrukcja B-17G), zdjęcia nosa (reference/b17_interior/08).
## HIST-TODO: wymiary stołu i położenie skrzynek wg rysunków Boeinga.
class_name NavigatorStation
extends Node3D

const TABLE_CENTER: Vector3 = Vector3(-0.63, -0.485, -5.77)
const TABLE_SIZE: Vector3 = Vector3(0.42, 0.025, 0.62)
const FLOOR_Y: float = -1.2
const DIVIDER_Z: float = -5.45
## Astrodome w dachu nosa (środek podstawy kopuły) i promień.
const DOME_BASE: Vector3 = Vector3(0.0, 0.66, -6.2)
const DOME_R: float = 0.17
## Karabiny policzkowe: (z, strona) w środkach okien (gen_m1_data.py).
const CHEEK_GUNS: Array[Vector2] = [Vector2(-6.25, -1.0), Vector2(-5.94, 1.0)]
const CHEEK_GUN_Y: float = -0.3
const RADIO_COMPASS_BOX: Vector3 = Vector3(-0.8, -0.39, -5.58)
const INTERPHONE_BOX: Vector3 = Vector3(-0.42, -0.2, -5.675)
const A12_BOX: Vector3 = Vector3(-0.16, -0.22, -5.681)
## Przód podłogi kokpitu nad nosem: od nosa zamyka ją ścianka (pod tablicą
## pilotów), na której wisi skrzynka interkomu.
const DECK_FRONT_Z: float = -5.645
const DECK_Y: float = -0.3
const DECK_WALL_TOP: float = 0.16
const DRIFT_METER: Vector3 = Vector3(-0.52, FLOOR_Y, -6.3)

static var _map_texture: ImageTexture

var _mats: Dictionary = {}
## Światło lampki stołu (do testów i włączania).
var table_light: SpotLight3D


static func build(parent: Node3D, interior: InteriorData, cockpit_data: CockpitData, nose_model: bool = false) -> NavigatorStation:
	var s: NavigatorStation = NavigatorStation.new()
	s.name = "NavigatorStation"
	parent.add_child(s)
	if nose_model:
		# Model nosa użytkownika ma stół, fotele, tablice i karabiny; tu tylko
		# lampka nad stołem, podświetlenie tablicy i kompas podwieszony.
		var d: Vector3 = Vector3(0.0, 0.0, -NoseModel.SHIFT)
		s._build_lamp(Vector3(-1.0, -0.12, -5.74) + d, Vector3(-0.92, -0.02, -5.84) + d, Vector3(-0.8, -0.3, -5.92) + d)
		s._build_panel_light(Vector3(-0.62, -0.38, -6.58) + d)
		if cockpit_data != null:
			s._build_magnetic_compass(cockpit_data)
		return s
	var i: int = interior.station_index(&"navigator")
	var seat: Vector3 = interior.station_positions[i] if i >= 0 else Vector3(-0.12, -0.8, -5.78)
	s._build_table()
	s._build_map()
	s._build_lamp(Vector3(-0.82, -0.12, -6.08), Vector3(-0.7, -0.04, -6.02), Vector3(-0.56, -0.16, -5.95))
	s._build_seat(seat)
	if cockpit_data != null:
		s._build_panel(cockpit_data)
		s._build_magnetic_compass(cockpit_data)
	s._build_deck_wall(interior)
	s._build_divider_boxes()
	s._build_drift_meter()
	s._build_astrodome()
	for g: Vector2 in CHEEK_GUNS:
		s._build_cheek_gun(g.x, g.y)
	return s


# --- materiały ----------------------------------------------------------------

func _mat(key: String) -> StandardMaterial3D:
	if _mats.has(key):
		return _mats[key]
	var m: StandardMaterial3D = StandardMaterial3D.new()
	match key:
		"wood":
			m.albedo_color = Color(0.5, 0.33, 0.17)
			m.roughness = 0.7
		"wood_dark":
			m.albedo_color = Color(0.36, 0.22, 0.11)
			m.roughness = 0.75
		"olive":
			m.albedo_color = Color(0.25, 0.26, 0.16)
			m.roughness = 0.8
		"crinkle":
			m.albedo_color = Color(0.07, 0.07, 0.065)
			m.roughness = 0.9
		"steel":
			m.albedo_color = Color(0.5, 0.5, 0.48)
			m.metallic = 0.8
			m.roughness = 0.35
		"gunmetal":
			m.albedo_color = Color(0.12, 0.12, 0.12)
			m.metallic = 0.7
			m.roughness = 0.45
		"canvas":
			m.albedo_color = Color(0.52, 0.45, 0.3)
			m.roughness = 0.95
		"leather":
			m.albedo_color = Color(0.3, 0.17, 0.08)
			m.roughness = 0.6
		"brass":
			m.albedo_color = Color(0.7, 0.55, 0.25)
			m.metallic = 0.9
			m.roughness = 0.3
		"red":
			m.albedo_color = Color(0.65, 0.08, 0.06)
		"cream":
			m.albedo_color = Color(0.88, 0.84, 0.7)
			m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		"paper":
			m.albedo_color = Color(0.9, 0.88, 0.8)
		"yellow":
			m.albedo_color = Color(0.85, 0.65, 0.1)
		"lamp":
			m.albedo_color = Color(1.0, 0.92, 0.7)
			m.emission_enabled = true
			m.emission = Color(1.0, 0.85, 0.55)
			m.emission_energy_multiplier = 2.0
		"glass":
			m.albedo_color = Color(0.75, 0.85, 0.9, 0.12)
			m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
			m.cull_mode = BaseMaterial3D.CULL_DISABLED
			m.metallic_specular = 0.9
			m.roughness = 0.05
		"plotter":
			m.albedo_color = Color(0.85, 0.9, 0.95, 0.35)
			m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
			m.roughness = 0.1
	_mats[key] = m
	return m


# --- prymitywy ------------------------------------------------------------------

func _box(center: Vector3, size: Vector3, mat: String, n: String, b: Basis = Basis.IDENTITY, parent: Node3D = null) -> MeshInstance3D:
	var mi: MeshInstance3D = MeshInstance3D.new()
	var bm: BoxMesh = BoxMesh.new()
	bm.size = size
	mi.mesh = bm
	mi.material_override = _mat(mat)
	mi.transform = Transform3D(b, center)
	mi.name = n
	(parent if parent != null else self).add_child(mi)
	return mi


## Walec o osi `axis` (środek w `center`).
func _cyl(center: Vector3, axis: Vector3, r: float, h: float, mat: String, n: String, parent: Node3D = null, r_top: float = -1.0) -> MeshInstance3D:
	var mi: MeshInstance3D = MeshInstance3D.new()
	var cm: CylinderMesh = CylinderMesh.new()
	cm.bottom_radius = r
	cm.top_radius = r if r_top < 0.0 else r_top
	cm.height = h
	cm.radial_segments = 20
	cm.rings = 1
	mi.mesh = cm
	mi.material_override = _mat(mat)
	mi.transform = Transform3D(_basis_y_to(axis), center)
	mi.name = n
	(parent if parent != null else self).add_child(mi)
	return mi


## Pręt od a do b.
func _rod(a: Vector3, b: Vector3, r: float, mat: String, n: String, parent: Node3D = null) -> MeshInstance3D:
	return _cyl(0.5 * (a + b), b - a, r, a.distance_to(b), mat, n, parent)


static func _basis_y_to(axis: Vector3) -> Basis:
	var y: Vector3 = axis.normalized()
	var ref: Vector3 = Vector3.FORWARD if absf(y.dot(Vector3.FORWARD)) < 0.9 else Vector3.RIGHT
	var x: Vector3 = ref.cross(y).normalized()
	return Basis(x, y, x.cross(y))


## Baza z osią Z wzdłuż `facing` (jak Cockpit.dial_basis).
static func _facing_basis(facing: Vector3) -> Basis:
	return Cockpit.dial_basis(facing)


func _label(text: String, pos: Vector3, size: float, b: Basis, col: Color = Color(0.92, 0.9, 0.8), parent: Node3D = null) -> Label3D:
	var l: Label3D = Label3D.new()
	l.text = text
	l.font_size = 32
	l.pixel_size = size / 32.0
	l.modulate = col
	l.outline_size = 0
	l.transform = Transform3D(b, pos)
	(parent if parent != null else self).add_child(l)
	return l


# --- stół i mapa ----------------------------------------------------------------

func _build_table() -> void:
	var c: Vector3 = TABLE_CENTER
	var sz: Vector3 = TABLE_SIZE
	_box(c, sz, "wood", "TableTop")
	# Listwa na krawędzi od strony nawigatora (żeby ołówki nie spadały).
	_box(c + Vector3(0.5 * sz.x - 0.008, 0.016, 0.0), Vector3(0.016, 0.012, sz.z), "wood_dark", "TableLip")
	_box(c + Vector3(0.0, 0.016, -0.5 * sz.z + 0.008), Vector3(sz.x, 0.012, 0.016), "wood_dark", "TableLipFront")
	# Szuflada pod blatem przy burcie i wsporniki do burty.
	_box(c + Vector3(-0.08, -0.07, 0.05), Vector3(0.24, 0.11, 0.46), "wood_dark", "TableDrawer")
	_box(c + Vector3(0.05, -0.07, 0.05), Vector3(0.012, 0.03, 0.12), "steel", "DrawerHandle")
	for dz: float in [-0.3, 0.3]:
		var top: Vector3 = c + Vector3(0.12, -0.015, dz)
		var wall: Vector3 = Vector3(-0.8, -0.82, c.z + dz)
		_rod(top, wall, 0.008, "steel", "TableBrace")
	# Obramowanie blatu metalowym kątownikiem.
	_box(c + Vector3(0.5 * sz.x, -0.002, 0.0), Vector3(0.006, 0.03, sz.z), "steel", "TableEdge")


func _build_map() -> void:
	var c: Vector3 = TABLE_CENTER + Vector3(0.0, 0.5 * TABLE_SIZE.y + 0.0015, 0.0)
	var mi: MeshInstance3D = MeshInstance3D.new()
	var q: PlaneMesh = PlaneMesh.new()
	q.size = Vector2(0.34, 0.46)
	mi.mesh = q
	var m: StandardMaterial3D = StandardMaterial3D.new()
	m.albedo_texture = map_texture()
	m.roughness = 0.9
	mi.material_override = m
	# Mapa obrócona tak, by północ była od strony burty (czyta się z fotela).
	mi.transform = Transform3D(Basis(Vector3.UP, deg_to_rad(-87.0)), c)
	mi.name = "Map"
	add_child(mi)
	var flat: Basis = Basis(Vector3.UP, deg_to_rad(90.0)) * Basis(Vector3.RIGHT, deg_to_rad(-90.0))
	# Opisy na mapie (czytelne z fotela nawigatora).
	_label("BASE", c + Vector3(0.09, 0.001, 0.18), 0.016, flat, Color(0.15, 0.12, 0.1))
	_label("IP", c + Vector3(-0.04, 0.001, -0.12), 0.016, flat, Color(0.15, 0.12, 0.1))
	_label("TGT", c + Vector3(-0.1, 0.001, -0.19), 0.016, flat, Color(0.6, 0.05, 0.05))
	# Przybory: przenośnik (plotter), cyrkiel, ołówek, kalkulator E-6B, dziennik.
	_box(c + Vector3(0.05, 0.002, 0.03), Vector3(0.06, 0.002, 0.26), "plotter", "Plotter", Basis(Vector3.UP, 0.4))
	var div_tip: Vector3 = c + Vector3(-0.02, 0.004, -0.05)
	_rod(div_tip, div_tip + Vector3(0.1, 0.004, 0.03), 0.0025, "steel", "DividerLeg1")
	_rod(div_tip + Vector3(0.0, 0.0, 0.05), div_tip + Vector3(0.1, 0.004, 0.03), 0.0025, "steel", "DividerLeg2")
	_cyl(c + Vector3(0.15, 0.004, -0.05), Vector3(0.3, 0.0, 1.0), 0.0035, 0.15, "yellow", "Pencil")
	var e6b: MeshInstance3D = _cyl(c + Vector3(0.13, 0.004, -0.2), Vector3.UP, 0.055, 0.006, "paper", "E6B")
	_cyl(Vector3(0.0, 0.004, 0.0), Vector3.UP, 0.04, 0.002, "crinkle", "E6BDisc", e6b)
	_box(c + Vector3(0.12, 0.008, 0.2), Vector3(0.12, 0.014, 0.16), "olive", "LogBook", Basis(Vector3.UP, 0.15))


## Mapa nawigacyjna generowana proceduralnie: ląd i morze, linia brzegowa,
## siatka południków i równoleżników, trasa z punktami pozycji.
static func map_texture() -> ImageTexture:
	if _map_texture != null:
		return _map_texture
	var w: int = 256
	var h: int = 376
	var img: Image = Image.create(w, h, false, Image.FORMAT_RGB8)
	var noise: FastNoiseLite = FastNoiseLite.new()
	noise.seed = 1944
	noise.frequency = 0.012
	noise.fractal_octaves = 4
	var sea: Color = Color(0.7, 0.79, 0.8)
	var land: Color = Color(0.88, 0.84, 0.7)
	var coast: Color = Color(0.25, 0.3, 0.35)
	for y: int in h:
		for x: int in w:
			# Brzeg mniej więcej po przekątnej (kanał), zaburzony szumem.
			var v: float = noise.get_noise_2d(x, y) * 0.6 + (float(x) / w - float(y) / h) * 0.9
			var col: Color = land if v > 0.0 else sea
			if absf(v) < 0.018:
				col = coast
			if x % 42 == 0 or y % 42 == 0:
				col = col.darkened(0.25)
			img.set_pixel(x, y, col)
	# Trasa: baza (prawy dół) -> IP -> cel (lewa góra), punkty co odcinek.
	var pts: Array[Vector2] = [Vector2(200, 330), Vector2(150, 220), Vector2(95, 120), Vector2(60, 70)]
	for k: int in pts.size() - 1:
		var a: Vector2 = pts[k]
		var b: Vector2 = pts[k + 1]
		var n: int = int(a.distance_to(b))
		for t: int in n:
			var p: Vector2 = a.lerp(b, float(t) / n)
			for d: Vector2i in [Vector2i(0, 0), Vector2i(1, 0), Vector2i(0, 1)]:
				img.set_pixel(clampi(int(p.x) + d.x, 0, w - 1), clampi(int(p.y) + d.y, 0, h - 1), Color(0.7, 0.08, 0.06))
	for p2: Vector2 in pts:
		for a2: int in 40:
			var ang: float = TAU * a2 / 40.0
			var q: Vector2 = p2 + Vector2(cos(ang), sin(ang)) * 6.0
			img.set_pixel(clampi(int(q.x), 0, w - 1), clampi(int(q.y), 0, h - 1), Color(0.1, 0.1, 0.1))
	img.generate_mipmaps()
	_map_texture = ImageTexture.create_from_image(img)
	return _map_texture


## Lampka na giętkim wysięgniku od burty nad stołem.
func _build_lamp(base: Vector3, elbow: Vector3, head: Vector3) -> void:
	_box(base, Vector3(0.03, 0.06, 0.05), "crinkle", "LampBase")
	_rod(base, elbow, 0.006, "crinkle", "LampArm1")
	_rod(elbow, head, 0.006, "crinkle", "LampArm2")
	_cyl(head, Vector3(0.3, 1.0, 0.0), 0.012, 0.05, "crinkle", "LampShade", null, 0.028)
	_cyl(head + Vector3(0.0, -0.026, 0.0), Vector3.UP, 0.02, 0.004, "lamp", "LampBulb")
	table_light = SpotLight3D.new()
	table_light.name = "TableLight"
	table_light.position = head + Vector3(0.0, -0.03, 0.0)
	# Snop w dół i lekko w stronę środka stołu.
	table_light.basis = Basis.looking_at(Vector3(-0.1, -1.0, 0.15).normalized(), Vector3.FORWARD)
	table_light.light_color = Color(1.0, 0.88, 0.65)
	table_light.light_energy = 3.0
	table_light.spot_range = 1.0
	table_light.spot_angle = 50.0
	table_light.spot_attenuation = 0.8
	add_child(table_light)


func _build_seat(seat: Vector3) -> void:
	# Fotel obrotowy: kolumna z podstawą, siedzisko z płótna, oparcie za
	# plecami (nawigator patrzy na burtę, -X, więc oparcie po stronie +X).
	var top_y: float = seat.y - 0.17
	_cyl(Vector3(seat.x, FLOOR_Y + 0.01, seat.z), Vector3.UP, 0.13, 0.02, "steel", "SeatFoot")
	_cyl(Vector3(seat.x, 0.5 * (FLOOR_Y + top_y), seat.z), Vector3.UP, 0.025, top_y - FLOOR_Y, "steel", "SeatPost")
	_cyl(Vector3(seat.x, top_y - 0.02, seat.z), Vector3.UP, 0.2, 0.04, "gunmetal", "SeatPan")
	_cyl(Vector3(seat.x, top_y + 0.015, seat.z), Vector3.UP, 0.19, 0.04, "canvas", "SeatCushion")
	var back: Vector3 = Vector3(seat.x + 0.2, top_y + 0.24, seat.z)
	_box(back, Vector3(0.04, 0.3, 0.34), "canvas", "SeatBack", Basis(Vector3.BACK, deg_to_rad(-8.0)))
	for dz: float in [-0.15, 0.15]:
		_rod(Vector3(seat.x + 0.16, top_y, seat.z + dz), Vector3(seat.x + 0.24, top_y + 0.36, seat.z + dz), 0.008, "steel", "SeatBackTube")


# --- tablica i kompas -----------------------------------------------------------

func _nav_instruments(cd: CockpitData) -> Array[InstrumentData]:
	var out: Array[InstrumentData] = []
	for inst: InstrumentData in cd.instruments:
		if String(inst.name).begins_with("nav_") and inst.name != &"nav_magnetic" and inst.facing.x > 0.5:
			out.append(inst)
	return out


## Ciepłe światło nad tablicą w modelu nosa (czytelność tarcz).
func _build_panel_light(pos: Vector3) -> void:
	var pl: OmniLight3D = OmniLight3D.new()
	pl.name = "PanelLight"
	pl.position = pos
	pl.omni_range = 0.7
	pl.light_energy = 1.0
	pl.light_color = Color(1.0, 0.93, 0.8)
	add_child(pl)


func _build_panel(cd: CockpitData) -> void:
	var insts: Array[InstrumentData] = _nav_instruments(cd)
	if insts.is_empty():
		return
	var facing: Vector3 = insts[0].facing
	var b: Basis = _facing_basis(facing)
	var lo: Vector3 = Vector3(INF, INF, 0.0)
	var hi: Vector3 = Vector3(-INF, -INF, 0.0)
	var center: Vector3 = Vector3.ZERO
	for inst: InstrumentData in insts:
		center += inst.position
	center /= insts.size()
	for inst: InstrumentData in insts:
		var l: Vector3 = b.transposed() * (inst.position - center)
		lo = Vector3(minf(lo.x, l.x - inst.radius_m), minf(lo.y, l.y - inst.radius_m), 0.0)
		hi = Vector3(maxf(hi.x, l.x + inst.radius_m), maxf(hi.y, l.y + inst.radius_m), 0.0)
	var pad: float = 0.03
	var size: Vector3 = Vector3(hi.x - lo.x + 2.0 * pad, hi.y - lo.y + 2.0 * pad + 0.03, 0.018)
	var mid: Vector3 = center + b * Vector3(0.5 * (lo.x + hi.x), 0.5 * (lo.y + hi.y) + 0.015, -0.018)
	var panel: MeshInstance3D = _box(mid, size, "crinkle", "NavPanel", b)
	# Amortyzatory w narożnikach i tabliczka.
	for sx: float in [-0.5, 0.5]:
		for sy: float in [-0.5, 0.5]:
			_cyl(Vector3(sx * (size.x - 0.02), sy * (size.y - 0.02), -0.012), Vector3.BACK, 0.009, 0.012, "steel", "ShockMount", panel)
	_label("NAVIGATOR", Vector3(0.0, 0.5 * size.y - 0.016, 0.01), 0.011, Basis.IDENTITY, Color(0.92, 0.9, 0.8), panel)
	for inst: InstrumentData in insts:
		_bezel(inst)
	# Podświetlenie tablicy (lampka UV/biała nad tarczami w B-17 była
	# zielonkawa; tu ciepłe białe dla czytelności).
	var pl: OmniLight3D = OmniLight3D.new()
	pl.name = "PanelLight"
	pl.position = mid + b * Vector3(0.0, 0.5 * size.y + 0.03, 0.12)
	pl.omni_range = 0.6
	pl.light_energy = 0.9
	pl.light_color = Color(1.0, 0.93, 0.8)
	add_child(pl)
	_cyl(pl.position - b.z * 0.04 + b.y * 0.01, b.z, 0.012, 0.03, "crinkle", "PanelLampHood", null, 0.018)


func _bezel(inst: InstrumentData) -> void:
	var mi: MeshInstance3D = MeshInstance3D.new()
	var t: TorusMesh = TorusMesh.new()
	t.inner_radius = inst.radius_m
	t.outer_radius = inst.radius_m + 0.007
	t.rings = 24
	t.ring_segments = 8
	mi.mesh = t
	mi.material_override = _mat("gunmetal")
	# TorusMesh leży w płaszczyźnie XZ: oś Y obracamy na kierunek tarczy.
	mi.transform = Transform3D(_basis_y_to(inst.facing), inst.position - inst.facing.normalized() * 0.001)
	mi.name = "Bezel_" + String(inst.name)
	add_child(mi)


func _build_magnetic_compass(cd: CockpitData) -> void:
	var inst: InstrumentData = null
	for i: InstrumentData in cd.instruments:
		if i.name == &"nav_magnetic":
			inst = i
	if inst == null:
		return
	var f: Vector3 = inst.facing.normalized()
	# Obudowa (miska z cieczą) za tarczą i podwieszenie na sprężynach
	# do wspornika pod sufitem.
	var body: Vector3 = inst.position - f * 0.03
	_cyl(body, f, inst.radius_m + 0.012, 0.055, "crinkle", "MagCompassBowl")
	_bezel(inst)
	var hook: Vector3 = body + Vector3(0.0, inst.radius_m + 0.012, 0.0)
	var top: Vector3 = Vector3(hook.x - 0.08, 0.42, hook.z)
	_rod(hook, hook + Vector3(0.0, 0.1, 0.0), 0.004, "steel", "MagSpring")
	_rod(hook + Vector3(0.0, 0.1, 0.0), top, 0.006, "crinkle", "MagHanger")
	_box(top, Vector3(0.05, 0.02, 0.05), "crinkle", "MagBracket")


# --- skrzynki na grodzi -----------------------------------------------------------

func _build_divider_boxes() -> void:
	var back: Basis = Basis(Vector3.UP, PI)  # przód skrzynek patrzy na nos (-Z)
	# Skrzynka sterowania radiokompasu BC-434 na stole przy burcie, pod
	# tablicą: okienko częstotliwości, korbka strojenia, przełącznik funkcji
	# (OFF / COMP / ANT / LOOP). Przód zwrócony do nawigatora (+X).
	var side: Basis = Basis(Vector3.UP, PI * 0.5)
	var rc: Vector3 = RADIO_COMPASS_BOX
	var rs: Vector3 = Vector3(0.08, 0.13, 0.2)
	_box(rc, rs, "crinkle", "RadioCompassBox")
	var fx: float = rc.x + 0.5 * rs.x + 0.002
	_box(Vector3(fx, rc.y + 0.03, rc.z - 0.02), Vector3(0.002, 0.03, 0.1), "cream", "RCWindow")
	_label("200  400  800 KC", Vector3(fx + 0.002, rc.y + 0.03, rc.z - 0.02), 0.008, side, Color(0.1, 0.1, 0.1))
	_cyl(Vector3(fx + 0.008, rc.y - 0.03, rc.z + 0.05), Vector3.RIGHT, 0.018, 0.016, "crinkle", "RCTuneKnob")
	_rod(Vector3(fx + 0.016, rc.y - 0.03, rc.z + 0.05), Vector3(fx + 0.03, rc.y - 0.015, rc.z + 0.035), 0.003, "steel", "RCCrank")
	_cyl(Vector3(fx + 0.007, rc.y - 0.035, rc.z - 0.05), Vector3.RIGHT, 0.013, 0.014, "crinkle", "RCFunction")
	_label("RADIO COMPASS", Vector3(fx + 0.002, rc.y + 0.055, rc.z), 0.009, side)
	_label("OFF COMP ANT      TUNE", Vector3(fx + 0.002, rc.y - 0.058, rc.z), 0.006, side)
	# Skrzynka interkomu BC-366: gniazda, głośność.
	var ib: Vector3 = INTERPHONE_BOX
	var isz: Vector3 = Vector3(0.08, 0.11, 0.05)
	_box(ib, isz, "olive", "InterphoneBox")
	var iz: float = ib.z - 0.5 * isz.z - 0.002
	_cyl(Vector3(ib.x, ib.y + 0.02, iz - 0.006), Vector3.FORWARD, 0.012, 0.012, "crinkle", "InterphoneVolume")
	for k: int in 2:
		_cyl(Vector3(ib.x - 0.018 + 0.036 * k, ib.y - 0.03, iz - 0.003), Vector3.FORWARD, 0.006, 0.006, "steel", "InterphoneJack")
	_label("INTERPHONE", Vector3(ib.x, ib.y + 0.045, iz - 0.001), 0.006, back)
	# Regulator tlenu A-12 (manometr i wskaźnik przepływu to przyrządy
	# "nav_o2_*" w CockpitData): korpus, dźwignie AUTO-MIX i EMERGENCY, wąż.
	var ab: Vector3 = A12_BOX
	var asz: Vector3 = Vector3(0.15, 0.19, 0.07)
	_box(ab, asz, "olive", "OxygenRegulator")
	var az: float = ab.z - 0.5 * asz.z - 0.002
	_box(Vector3(ab.x - 0.035, ab.y - 0.04, az - 0.006), Vector3(0.012, 0.035, 0.01), "red", "A12Emergency", Basis(Vector3.RIGHT, 0.4))
	_box(Vector3(ab.x + 0.035, ab.y - 0.04, az - 0.006), Vector3(0.012, 0.035, 0.01), "paper", "A12AutoMix", Basis(Vector3.RIGHT, -0.4))
	_label("EMERG   AUTO-MIX", Vector3(ab.x, ab.y - 0.075, az - 0.001), 0.006, back)
	_label("OXYGEN A-12", Vector3(ab.x, ab.y + 0.08, az - 0.001), 0.007, back)
	_rod(Vector3(ab.x, ab.y - 0.5 * asz.y, ab.z - 0.01), Vector3(ab.x + 0.1, FLOOR_Y + 0.25, ab.z - 0.12), 0.012, "crinkle", "A12Hose")


## Ścianka pod przodem podłogi kokpitu (od nosa widać ją zamiast spodu
## podłogi i wnęki pod tablicą pilotów), dopasowana do przekroju poszycia.
func _build_deck_wall(interior: InteriorData) -> void:
	var sec: Vector3 = interior.shell_section(DECK_FRONT_Z)
	var n: float = interior.shell_exponent
	var st: SurfaceTool = SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var steps: int = 8
	for k: int in steps:
		var ya: float = lerpf(DECK_Y - 0.02, DECK_WALL_TOP, float(k) / steps)
		var yb: float = lerpf(DECK_Y - 0.02, DECK_WALL_TOP, float(k + 1) / steps)
		var wa: float = _half_width(sec, n, ya) - 0.01
		var wb: float = _half_width(sec, n, yb) - 0.01
		var z: float = DECK_FRONT_Z
		var q: Array[Vector3] = [Vector3(-wa, ya, z), Vector3(wa, ya, z), Vector3(wb, yb, z), Vector3(-wb, yb, z)]
		for idx: int in [0, 1, 2, 0, 2, 3]:
			st.set_normal(Vector3.FORWARD)
			st.add_vertex(q[idx])
	var mi: MeshInstance3D = MeshInstance3D.new()
	mi.mesh = st.commit()
	var m: StandardMaterial3D = _mat("olive").duplicate() as StandardMaterial3D
	m.cull_mode = BaseMaterial3D.CULL_DISABLED
	mi.material_override = m
	mi.name = "DeckFrontWall"
	add_child(mi)
	# Kątownik na krawędzi podłogi.
	_box(Vector3(0.0, DECK_Y - 0.02, DECK_FRONT_Z - 0.01), Vector3(2.0 * _half_width(sec, n, DECK_Y) - 0.04, 0.03, 0.02), "gunmetal", "DeckEdge")


static func _half_width(sec: Vector3, n: float, y: float) -> float:
	var r: float = clampf(absf(y - sec.x) / sec.z, 0.0, 1.0)
	return sec.y * pow(1.0 - pow(r, n), 1.0 / n)


# --- dryfomierz i astrodome -------------------------------------------------------

func _build_drift_meter() -> void:
	# Dryfomierz B-3: kolumna przez podłogę, głowica z okularem zwrócona do
	# nawigatora, pierścień skali znosu i uchwyt obrotu.
	var p: Vector3 = DRIFT_METER
	_cyl(p + Vector3(0.0, 0.015, 0.0), Vector3.UP, 0.09, 0.03, "gunmetal", "DriftBase")
	_cyl(p + Vector3(0.0, 0.22, 0.0), Vector3.UP, 0.045, 0.4, "crinkle", "DriftColumn")
	var ring: MeshInstance3D = MeshInstance3D.new()
	var t: TorusMesh = TorusMesh.new()
	t.inner_radius = 0.05
	t.outer_radius = 0.075
	ring.mesh = t
	ring.material_override = _mat("brass")
	ring.position = p + Vector3(0.0, 0.38, 0.0)
	ring.name = "DriftScale"
	add_child(ring)
	var head: Vector3 = p + Vector3(0.03, 0.45, 0.0)
	_box(head, Vector3(0.1, 0.07, 0.08), "crinkle", "DriftHead", Basis(Vector3.BACK, deg_to_rad(-20.0)))
	_cyl(head + Vector3(0.07, 0.02, 0.0), Vector3(1.0, 0.35, 0.0), 0.016, 0.05, "leather", "DriftEyepiece")
	_rod(p + Vector3(-0.05, 0.38, 0.0), p + Vector3(-0.1, 0.42, 0.06), 0.008, "steel", "DriftHandle")
	_label("B-3 DRIFT", head + Vector3(0.0, 0.05, 0.0), 0.008, Basis(Vector3.UP, deg_to_rad(90.0)))


func _build_astrodome() -> void:
	var b: Vector3 = DOME_BASE
	var dome: MeshInstance3D = MeshInstance3D.new()
	var s: SphereMesh = SphereMesh.new()
	s.radius = DOME_R
	s.height = DOME_R
	s.is_hemisphere = true
	s.radial_segments = 24
	s.rings = 8
	dome.mesh = s
	dome.material_override = _mat("glass")
	dome.position = b
	dome.name = "Astrodome"
	add_child(dome)
	var frame: MeshInstance3D = MeshInstance3D.new()
	var t: TorusMesh = TorusMesh.new()
	t.inner_radius = DOME_R
	t.outer_radius = DOME_R + 0.025
	frame.mesh = t
	frame.material_override = _mat("olive")
	frame.position = b
	frame.name = "AstrodomeFrame"
	add_child(frame)
	# Uchwyt sekstantu: pierścień pod kopułą na dwóch wspornikach, w nim
	# zawieszony sekstant bąbelkowy A-10 (korpus, okular, rączka).
	var mount_y: float = b.y - 0.1
	var ring: MeshInstance3D = MeshInstance3D.new()
	var t2: TorusMesh = TorusMesh.new()
	t2.inner_radius = 0.1
	t2.outer_radius = 0.115
	ring.mesh = t2
	ring.material_override = _mat("steel")
	ring.position = Vector3(b.x, mount_y, b.z)
	ring.name = "SextantMount"
	add_child(ring)
	for sx: float in [-1.0, 1.0]:
		_rod(Vector3(b.x + sx * 0.11, mount_y, b.z), Vector3(b.x + sx * 0.19, b.y, b.z), 0.006, "steel", "SextantMountArm")
	var hang: Vector3 = Vector3(b.x - 0.1, mount_y, b.z)
	_rod(hang, hang + Vector3(0.0, -0.12, 0.0), 0.004, "steel", "SextantHook")
	var body: Vector3 = hang + Vector3(0.0, -0.18, 0.0)
	_box(body, Vector3(0.07, 0.11, 0.09), "crinkle", "SextantA10")
	_cyl(body + Vector3(0.05, 0.0, 0.0), Vector3.RIGHT, 0.015, 0.04, "leather", "SextantEyepiece")
	_cyl(body + Vector3(0.0, -0.08, 0.0), Vector3.UP, 0.014, 0.07, "leather", "SextantGrip")
	_cyl(body + Vector3(-0.02, 0.06, 0.0), Vector3.UP, 0.02, 0.02, "brass", "SextantBubble")


# --- karabiny policzkowe ------------------------------------------------------------

func _build_cheek_gun(z: float, side: float) -> void:
	# Karabin M2 .50 na mocowaniu K-5 w oknie policzkowym: lufa w osłonie
	# przez szybę, komora zamka, rękojeści łopatkowe, skrzynka amunicji.
	var aim: Vector3 = Vector3(side, -0.05, -0.35).normalized()
	var pivot: Vector3 = Vector3(side * 0.72, CHEEK_GUN_Y, z)
	var root: Node3D = Node3D.new()
	root.name = "CheekGun" + ("L" if side < 0.0 else "R")
	root.transform = Transform3D(Basis.looking_at(aim, Vector3.UP), pivot)
	add_child(root)
	# Lokalnie: -Z = kierunek strzału, pivot w oknie.
	_box(Vector3(0.0, 0.0, -0.01), Vector3(0.12, 0.12, 0.05), "olive", "K5Mount", Basis.IDENTITY, root)
	_cyl(Vector3(0.0, 0.0, -0.15), Vector3.FORWARD, 0.028, 0.32, "gunmetal", "BarrelJacket", root)
	_cyl(Vector3(0.0, 0.0, -0.45), Vector3.FORWARD, 0.012, 0.3, "gunmetal", "Barrel", root)
	_box(Vector3(0.0, 0.0, 0.2), Vector3(0.07, 0.1, 0.36), "gunmetal", "Receiver", Basis.IDENTITY, root)
	_box(Vector3(0.0, 0.06, 0.18), Vector3(0.05, 0.02, 0.2), "gunmetal", "TopCover", Basis.IDENTITY, root)
	_box(Vector3(0.0, 0.0, 0.4), Vector3(0.1, 0.02, 0.04), "steel", "Backplate", Basis.IDENTITY, root)
	for sx: float in [-1.0, 1.0]:
		_cyl(Vector3(sx * 0.045, -0.01, 0.42), Vector3.UP, 0.012, 0.09, "leather", "SpadeGrip", root)
	_cyl(Vector3(0.0, 0.07, -0.05), Vector3.UP, 0.003, 0.05, "steel", "SightPost", root)
	var ring: MeshInstance3D = MeshInstance3D.new()
	var t: TorusMesh = TorusMesh.new()
	t.inner_radius = 0.025
	t.outer_radius = 0.03
	ring.mesh = t
	ring.material_override = _mat("steel")
	ring.transform = Transform3D(Basis(Vector3.RIGHT, PI * 0.5), Vector3(0.0, 0.1, 0.05))
	ring.name = "RingSight"
	root.add_child(ring)
	# Skrzynka amunicji na burcie pod oknem i taśma do komory zamka.
	var box_c: Vector3 = Vector3(side * 0.62, -0.78, z + 0.12)
	_box(box_c, Vector3(0.14, 0.24, 0.3), "olive", "AmmoBox" + ("L" if side < 0.0 else "R"))
	_rod(box_c + Vector3(0.0, 0.12, 0.0), root.transform * Vector3(0.0, -0.05, 0.2), 0.022, "brass", "AmmoBelt" + ("L" if side < 0.0 else "R"))
