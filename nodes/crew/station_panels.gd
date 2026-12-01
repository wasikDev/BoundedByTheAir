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

enum Act { AUTOMIX, EMERGENCY, SUIT }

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
	_label(box, short, local + Vector3(0.0, -0.03, 0.002), 0.008, Color(0.95, 0.93, 0.85))
	controls.append({act = act, station = station, key = StringName(key), title = title, node = pivot})
	_levers.append(pivot)
	_mats.append(m)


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
	var default_on: bool = c.act == Act.AUTOMIX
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
