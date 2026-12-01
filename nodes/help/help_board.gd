## Podkładka z notatnikiem przy stanowisku: rekwizyt wskazywany celownikiem
## (LPM otwiera kartę pomocy tego stanowiska). Tylko grafika i wybór.
class_name HelpBoard
extends Node3D

## Zasięg ręki i promień wskazywania [m].
const PICK_REACH_M: float = 1.9
const PICK_RADIUS_M: float = 0.16

## Klucz karty (StationHelp) i miejsce w układzie samolotu.
var card_key: String = "general"
var pick_center: Vector3 = Vector3.ZERO


## Wzajemne położenie podkładki względem stanowiska: (w prawo, w górę, do przodu)
## w układzie patrzenia siedzącego. Dostrojone na zrzutach (tools/capture_help.gd).
const OFFSETS: Dictionary = {
	"waist_left": Vector3(0.45, 0.15, 0.62),
	"waist_right": Vector3(0.45, 0.15, 0.62),
	# Piloci: na burcie między fotelem a panelem bocznym, obrócone o 60° do
	# fotela (YAWS). Dobrane sondą: widoczne z oczu siedzącego, nie zasłaniają
	# elementów kokpitu ani skrzynki tlenu (StationPanels), bez kolizji.
	"pilot": Vector3(-0.40, 0.30, 0.15),
	"copilot": Vector3(0.40, 0.30, 0.15),
}
## Dodatkowy obrót podkładki wokół pionu [°] (lico ku środkowi kabiny).
const YAWS: Dictionary = {"pilot": 60.0, "copilot": -60.0}


static func build_all(parent: Node3D, interior: InteriorData) -> Array[HelpBoard]:
	var out: Array[HelpBoard] = []
	for i: int in interior.station_names.size():
		var nm: String = interior.station_names[i]
		if not StationHelp.has_card(nm):
			continue
		var yaw: float = deg_to_rad(interior.station_yaw_deg[i])
		var basis: Basis = Basis(Vector3.UP, yaw)
		var off: Vector3 = _offset_for(nm)
		var pos: Vector3 = interior.station_positions[i] + basis * Vector3(off.x, off.y, -off.z)
		var board: HelpBoard = HelpBoard.new()
		board.name = "HelpBoard_%s" % nm
		board.card_key = nm
		parent.add_child(board)
		board.position = pos
		board.rotation.y = yaw + deg_to_rad(float(YAWS.get(nm, 0.0)))
		board._build()
		out.append(board)
	return out


## Podkładka przy grodzi komory bombowej (dźwignie drzwi i zrzutu), zwrócona do kładki.
static func build_bay(parent: Node3D, center: Vector3) -> HelpBoard:
	var board: HelpBoard = HelpBoard.new()
	board.name = "HelpBoard_bomb_bay"
	board.card_key = "bomb_bay"
	parent.add_child(board)
	board.position = center
	board._build()
	return board


static func _offset_for(station: String) -> Vector3:
	return OFFSETS.get(station, Vector3(0.32, 0.12, 0.35)) as Vector3


func _build() -> void:
	pick_center = position
	var wood: StandardMaterial3D = StandardMaterial3D.new()
	wood.albedo_color = Color(0.45, 0.3, 0.15)
	wood.roughness = 0.8
	var paper: StandardMaterial3D = StandardMaterial3D.new()
	paper.albedo_color = Color(0.92, 0.9, 0.82)
	paper.roughness = 0.9
	var clip: StandardMaterial3D = StandardMaterial3D.new()
	clip.albedo_color = Color(0.55, 0.55, 0.55)
	clip.metallic = 0.8
	clip.roughness = 0.4
	var tilt: Node3D = Node3D.new()
	tilt.rotation.x = deg_to_rad(-35.0)
	add_child(tilt)
	_box(tilt, Vector3(0.0, 0.0, 0.0), Vector3(0.20, 0.27, 0.012), wood)
	_box(tilt, Vector3(0.0, -0.01, 0.0075), Vector3(0.17, 0.22, 0.004), paper)
	_box(tilt, Vector3(0.0, 0.115, 0.01), Vector3(0.07, 0.025, 0.012), clip)
	# Wiersze tekstu na kartce (paski), żeby było widać, że to notatnik.
	var ink: StandardMaterial3D = StandardMaterial3D.new()
	ink.albedo_color = Color(0.2, 0.2, 0.25)
	for k: int in 6:
		_box(tilt, Vector3(0.0, 0.07 - 0.028 * k, 0.0105), Vector3(0.13 - 0.02 * (k % 3), 0.004, 0.001), ink)


func _box(parent: Node3D, center: Vector3, size: Vector3, mat: Material) -> void:
	var mi: MeshInstance3D = MeshInstance3D.new()
	var bm: BoxMesh = BoxMesh.new()
	bm.size = size
	bm.material = mat
	mi.mesh = bm
	mi.position = center
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	parent.add_child(mi)


## Odległość promienia (początek, kierunek) od środka podkładki, albo -1.
func pick_distance(origin: Vector3, dir: Vector3) -> float:
	var to: Vector3 = pick_center - origin
	var t: float = to.dot(dir)
	if t < 0.05 or t > PICK_REACH_M:
		return -1.0
	var miss: float = (to - dir * t).length()
	# Stożek tolerancji (jak w kokpicie): z odległością trochę łatwiej trafić.
	if miss > PICK_RADIUS_M * 0.5 + t * 0.012:
		return -1.0
	return t
