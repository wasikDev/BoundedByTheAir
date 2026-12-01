## Skrzynki przy stanowiskach załogi: regulator tlenu A-12 (dźwignia
## AUTO-MIX i zawór AWARYJNY) i włącznik kombinezonu grzewczego F-2. Każda
## dźwignia steruje instalacją (SystemControls): "oxy/<st>/automix",
## "oxy/<st>/emergency" (OxygenCoupling, CrewOxygen gracza) i "suit/<st>"
## (odbiornik 250 W w instalacji 24 V). Piloci mają kombinezony na panelach
## bocznych kokpitu, więc ich skrzynka ma tylko regulator.
## Obsługa jak w komorze bombowej: celownik + LPM (pick / activate).
## Układ: rodzic = wnętrze (układ samolotu), jak HelpBoard.
## HIST-TODO: położenie regulatorów przy stanowiskach wg AN 01-20EF-1.
class_name StationPanels
extends Node3D

const REACH_M: float = 1.6
const PICK_RADIUS_M: float = 0.03

## Stanowisko wnętrza -> nazwa w instalacji (gniazdo tlenu, kombinezon).
const STATIONS: Dictionary = {
	"pilot": "pilot", "copilot": "copilot", "engineer": "engineer", "navigator": "navigator",
	"bombardier": "bombardier", "radio": "radio", "ball_turret": "ball", "waist_left": "waist_L",
	"waist_right": "waist_R", "tail": "tail",
}
## Stanowiska bez włącznika kombinezonu na skrzynce (mają go w kokpicie).
const NO_SUIT: PackedStringArray = ["pilot", "copilot"]

## Położenie skrzynki względem stanowiska: (w prawo, w górę, do przodu)
## w układzie patrzenia siedzącego, w = obrót lica wokół pionu [°] w układzie
## samolotu (lico wzdłuż normalnej ściany, na której wisi). Dobrane sondą:
## promień od stanowiska do najbliższej ściany, skrzynka 5 mm przed nią bez
## kolizji z innymi siatkami, lico widoczne z oczu siedzącego (zrzuty:
## tools/capture_station_panels.gd).
const OFFSETS: Dictionary = {
	"pilot": Vector4(-0.471, 0.15, 0.45, 89.3),
	"copilot": Vector4(0.471, 0.15, 0.45, -89.3),
	"engineer": Vector4(0.756, 0.30, 0.15, -179.6),
	"navigator": Vector4(-0.773, 0.45, 0.13, -180.0),
	"bombardier": Vector4(0.608, 0.30, 0.0, -90.1),
	"radio": Vector4(0.637, 0.0, 0.15, 91.0),
	"ball_turret": Vector4(-0.752, 0.30, 0.15, 90.0),
	"waist_right": Vector4(0.411, 0.45, 0.686, -93.5),
	"waist_left": Vector4(-0.411, 0.45, 0.686, 93.5),
	"tail": Vector4(-0.595, 0.15, 0.299, -93.3),
}
const DEFAULT_OFFSET: Vector3 = Vector3(-0.32, 0.12, 0.35)
## Wieżyczka kulowa: strzelec siedzi w kuli, skrzynka w kadłubie przy włazie
## (wejściu), skąd ustawia się regulator przed zejściem do kuli.
const ACCESS_STATIONS: PackedStringArray = ["ball_turret"]

enum Act { AUTOMIX, EMERGENCY, SUIT, SWITCH }

## Tablica „ELECTRICAL EQUIPMENT” nawigatora: nadruk na płycie nosa R35
## w kadłubie (tekstura 1536 × 1080 px), przełączniki w miejscach
## narysowanych gniazd. [klucz SystemControls, opis, x px, y px].
## Działanie (AircraftNode._update_nav_lights, FlightInstruments): POWER
## zasila całą tablicę, CABIN lampa kabiny nosa, PANEL podświetlenie tablicy
## (DIM przyciemnia), LIGHT lampka stołu, RADIO powtarzacz radiokompasu.
## AUX, FAN i SPARE nie mają w modelu odbiorników (gniazdo pomocnicze,
## wentylator szyb, zapas). HIST-TODO: rzeczywisty układ tablicy nawigatora.
const NAV_PANEL_MESH: String = "R35_Nose_23_Side_Panel_-1__panel_left"
const NAV_PANEL_TEX: Vector2 = Vector2(1536.0, 1080.0)
const NAV_SWITCHES: Array = [
	["nav/cabin", "CABIN: lampa kabiny nosa", 875, 270], ["nav/panel", "PANEL: podświetlenie tablicy", 1121, 270],
	["nav/light", "LIGHT: lampka stołu", 1351, 270], ["nav/radio", "RADIO: radiokompas nawigatora", 875, 464],
	["nav/aux", "AUX: gniazdo pomocnicze (bez odbiornika)", 1121, 464], ["nav/fan", "FAN: wentylator szyb (bez modelu)", 1351, 464],
	["nav/dim", "DIM: przyciemnienie tablicy", 875, 658], ["nav/power", "POWER: zasilanie tablicy", 1121, 658],
	["nav/spare", "SPARE: zapasowy", 1351, 658],
]
## Domyślne położenia (jak control_defaults w systems.tres).
const NAV_DEFAULTS: Dictionary = {
	"nav/power": true, "nav/cabin": true, "nav/panel": true, "nav/light": true, "nav/radio": true,
}

var controls_ref: SystemControls
## Elementy: {act, station, key, title, pos, node}
var controls: Array[Dictionary] = []
var hovered: int = -1
var _levers: Array[Node3D] = []
var _mats: Array[StandardMaterial3D] = []


static func build_all(parent: Node3D, interior: InteriorData, sc: SystemControls) -> StationPanels:
	var sp: StationPanels = StationPanels.new()
	sp.name = "StationPanels"
	sp.controls_ref = sc
	parent.add_child(sp)
	for i: int in interior.station_names.size():
		var nm: String = interior.station_names[i]
		if not STATIONS.has(nm):
			continue
		var yaw: float = deg_to_rad(interior.station_yaw_deg[i])
		var base: Vector3 = interior.access_point(i) if ACCESS_STATIONS.has(nm) else interior.station_positions[i]
		var off: Vector4 = offset_for(nm)
		var pos: Vector3 = place(base, yaw, Vector3(off.x, off.y, off.z))
		sp._build_box(nm, String(STATIONS[nm]), pos, deg_to_rad(off.w) if OFFSETS.has(nm) else face_yaw(base, pos))
	return sp


static func offset_for(station: String) -> Vector4:
	if OFFSETS.has(station):
		return OFFSETS[station] as Vector4
	return Vector4(DEFAULT_OFFSET.x, DEFAULT_OFFSET.y, DEFAULT_OFFSET.z, 0.0)


static func place(base: Vector3, station_yaw: float, off: Vector3) -> Vector3:
	return base + Basis(Vector3.UP, station_yaw) * Vector3(off.x, off.y, -off.z)


## Obrót skrzynki wokół pionu: lico (+z) do stanowiska.
static func face_yaw(base: Vector3, pos: Vector3) -> float:
	var d: Vector3 = base - pos
	return atan2(d.x, d.z)


func _build_box(station: String, sys_name: String, pos: Vector3, yaw: float) -> void:
	var box: Node3D = Node3D.new()
	box.name = "Panel_" + station
	add_child(box)
	box.position = pos
	# Lico skrzynki zwrócone do stanowiska (oś +z skrzynki = do siedzącego).
	box.rotation.y = yaw
	var plate: StandardMaterial3D = _mat(Color(0.05, 0.05, 0.045), 0.3, 0.6)
	var ink: Color = Color(0.95, 0.93, 0.85)
	var suit: bool = not NO_SUIT.has(station)
	var w: float = 0.17 if suit else 0.12
	_box(box, Vector3(0.0, 0.0, 0.0), Vector3(w, 0.11, 0.04), plate)
	_label(box, "TLEN A-12" + ("   KOMB." if suit else ""), Vector3(0.0, 0.042, 0.021), 0.010, ink)
	var x0: float = -0.5 * w + 0.03
	_add_lever(box, Act.AUTOMIX, station, "oxy/%s/automix" % sys_name, "Regulator tlenu: AUTO-MIX (wył. = czysty tlen)",
			Vector3(x0, -0.005, 0.02), Color(0.75, 0.7, 0.2), "AUTO-MIX")
	_add_lever(box, Act.EMERGENCY, station, "oxy/%s/emergency" % sys_name, "Regulator tlenu: AWARYJNY (ciągły wypływ)",
			Vector3(x0 + 0.05, -0.005, 0.02), Color(0.7, 0.08, 0.06), "AWAR.")
	if suit:
		_add_lever(box, Act.SUIT, station, "suit/%s" % sys_name, "Kombinezon grzewczy F-2",
				Vector3(x0 + 0.11, -0.005, 0.02), Color(0.5, 0.2, 0.1), "KOMB.")


func _add_lever(box: Node3D, act: Act, station: String, key: String, title: String, local: Vector3, col: Color,
		short: String) -> void:
	var pivot: Node3D = Node3D.new()
	pivot.position = local
	box.add_child(pivot)
	var m: StandardMaterial3D = _mat(col, 0.2, 0.5)
	m.emission = Color(0.9, 0.8, 0.3)
	_box(pivot, Vector3(0.0, 0.012, 0.008), Vector3(0.012, 0.03, 0.012), m)
	if short != "":
		_label(box, short, local + Vector3(0.0, -0.03, 0.002), 0.008, Color(0.95, 0.93, 0.85))
	controls.append({act = act, station = station, key = StringName(key), title = title, node = pivot})
	_levers.append(pivot)
	_mats.append(m)


## Przełączniki tablicy ELECTRICAL EQUIPMENT nawigatora na płycie `mi`
## (siatka z nadrukiem, NAV_PANEL_MESH) w miejscach gniazd z tekstury.
## Zwraca liczbę dodanych przełączników (0, gdy płyty nie ma).
func add_nav_electrical(mi: MeshInstance3D) -> int:
	if mi == null or mi.mesh == null:
		return 0
	var xf: Transform3D = _xf_to(mi, get_parent())
	var pts: Array = []
	for sw: Array in NAV_SWITCHES:
		var hit: Array = uv_point(mi.mesh, Vector2(float(sw[2]), float(sw[3])) / NAV_PANEL_TEX)
		if hit.is_empty():
			return 0
		pts.append([xf * (hit[0] as Vector3), (xf.basis * (hit[1] as Vector3)).normalized()])
	# Lico (+z) wzdłuż normalnej płyty, oś y w górę po płycie.
	var n: Vector3 = pts[0][1]
	var p0: Vector3 = pts[0][0]
	# Lico do wnętrza (ku osi kadłuba), niezależnie od kolejności wierzchołków.
	if n.dot(Vector3(-p0.x, 0.0, 0.0)) < 0.0:
		n = -n
	var up: Vector3 = (Vector3.UP - n * Vector3.UP.dot(n)).normalized()
	var box: Node3D = Node3D.new()
	box.name = "Panel_nav_electrical"
	add_child(box)
	box.transform = Transform3D(Basis(up.cross(n), up, n), pts[0][0])
	var inv: Transform3D = box.transform.affine_inverse()
	for i: int in NAV_SWITCHES.size():
		var sw: Array = NAV_SWITCHES[i]
		_add_lever(box, Act.SWITCH, "navigator", String(sw[0]), String(sw[1]), inv * (pts[i][0] as Vector3) + Vector3(0.0, 0.0, 0.002),
				Color(0.12, 0.12, 0.11), "")
	return NAV_SWITCHES.size()


## Punkt siatki o współrzędnych tekstury `uv`: [położenie, normalna] w układzie
## siatki; z kilku trójkątów (lico i krawędzie) ten o największym polu.
static func uv_point(mesh: Mesh, uv: Vector2) -> Array:
	var best: Array = []
	var best_area: float = 0.0
	for si: int in mesh.get_surface_count():
		var arr: Array = mesh.surface_get_arrays(si)
		var vs: PackedVector3Array = arr[Mesh.ARRAY_VERTEX]
		var uvs: PackedVector2Array = arr[Mesh.ARRAY_TEX_UV] if arr[Mesh.ARRAY_TEX_UV] != null else PackedVector2Array()
		if uvs.is_empty():
			continue
		var idx: PackedInt32Array = arr[Mesh.ARRAY_INDEX] if arr[Mesh.ARRAY_INDEX] != null else PackedInt32Array()
		var n_tri: int = (idx.size() if not idx.is_empty() else vs.size()) / 3
		for t: int in n_tri:
			var i0: int = idx[3 * t] if not idx.is_empty() else 3 * t
			var i1: int = idx[3 * t + 1] if not idx.is_empty() else 3 * t + 1
			var i2: int = idx[3 * t + 2] if not idx.is_empty() else 3 * t + 2
			var bc: Vector3 = Geometry3D.get_triangle_barycentric_coords(
					Vector3(uv.x, uv.y, 0.0), Vector3(uvs[i0].x, uvs[i0].y, 0.0),
					Vector3(uvs[i1].x, uvs[i1].y, 0.0), Vector3(uvs[i2].x, uvs[i2].y, 0.0))
			if bc.x < -1e-4 or bc.y < -1e-4 or bc.z < -1e-4 or is_nan(bc.x):
				continue
			var nrm: Vector3 = (vs[i1] - vs[i0]).cross(vs[i2] - vs[i0])
			if nrm.length() <= best_area:
				continue
			best_area = nrm.length()
			best = [vs[i0] * bc.x + vs[i1] * bc.y + vs[i2] * bc.z, nrm.normalized()]
	return best


## Transformacja z węzła `n` do przodka `to` (działa też poza drzewem).
static func _xf_to(n: Node3D, to: Node) -> Transform3D:
	var xf: Transform3D = n.transform
	var cur: Node = n.get_parent()
	while cur != null and cur != to:
		if cur is Node3D:
			xf = (cur as Node3D).transform * xf
		cur = cur.get_parent()
	if cur == to:
		return xf
	# `to` nie jest przodkiem (np. kadłub obok wnętrza): przez wspólny korzeń.
	var up: Transform3D = (to as Node3D).transform if to is Node3D else Transform3D.IDENTITY
	cur = to.get_parent()
	while cur != null:
		if cur is Node3D:
			up = (cur as Node3D).transform * up
		cur = cur.get_parent()
	return up.affine_inverse() * xf


## Położenie uchwytu elementu w układzie rodzica (wnętrza).
func control_position(i: int) -> Vector3:
	var n: Node3D = controls[i].node
	return transform * (n.get_parent() as Node3D).transform * (n.position + Vector3(0.0, 0.012, 0.008))


func pick(origin: Vector3, dir: Vector3) -> int:
	var best: int = -1
	var best_score: float = INF
	for i: int in controls.size():
		var p: Vector3 = control_position(i)
		var t: float = (p - origin).dot(dir)
		if t <= 0.0 or t > REACH_M:
			continue
		var score: float = (origin + dir * t).distance_to(p) / (PICK_RADIUS_M + Cockpit.PICK_CONE * t)
		if score <= 1.0 and score < best_score:
			best = i
			best_score = score
	return best


func value(i: int) -> bool:
	var c: Dictionary = controls[i]
	var default_on: bool = c.act == Act.AUTOMIX or (c.act == Act.SWITCH and NAV_DEFAULTS.has(String(c.key)))
	return controls_ref.is_on(c.key, default_on) if controls_ref != null else default_on


func activate(i: int) -> void:
	if i < 0 or i >= controls.size() or controls_ref == null:
		return
	controls_ref.set_value(controls[i].key, 0.0 if value(i) else 1.0)


func control_text(i: int) -> String:
	var c: Dictionary = controls[i]
	var on: bool = value(i)
	var state: String = "WŁ" if on else "WYŁ"
	if c.act == Act.AUTOMIX:
		state = "ON (mieszanka z powietrzem)" if on else "OFF (czysty tlen)"
	return "%s: %s  [LPM]" % [c.title, state]


func update_view() -> void:
	for i: int in _levers.size():
		_levers[i].rotation.x = -0.5 if value(i) else 0.5
		_mats[i].emission_enabled = i == hovered


func _mat(c: Color, metallic: float, rough: float) -> StandardMaterial3D:
	var m: StandardMaterial3D = StandardMaterial3D.new()
	m.albedo_color = c
	m.metallic = metallic
	m.roughness = rough
	return m


func _box(parent: Node3D, center: Vector3, size: Vector3, mat: Material) -> MeshInstance3D:
	var mi: MeshInstance3D = MeshInstance3D.new()
	var bm: BoxMesh = BoxMesh.new()
	bm.size = size
	mi.mesh = bm
	mi.material_override = mat
	mi.position = center
	parent.add_child(mi)
	return mi


func _label(parent: Node3D, text: String, pos: Vector3, size: float, col: Color) -> Label3D:
	var l: Label3D = Label3D.new()
	l.text = text
	l.position = pos
	# size = wysokość wiersza [m] (czcionka 64 px), jak w BombBay.
	l.pixel_size = size / 64.0
	l.font_size = 64
	l.modulate = col
	l.outline_size = 0
	l.shaded = false
	l.double_sided = false
	l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	parent.add_child(l)
	return l
