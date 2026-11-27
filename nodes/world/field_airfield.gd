## Lotnisko polowe Luftwaffe z paczki użytkownika (assets/models/airfield):
## gotowa scena przykładowa (pas trawiasty, płyty postojowe, hangar, barak,
## rękaw wiatrowy, sprzęt obsługi, dwa Bf 109) plus dodatkowe Bf 109
## zaparkowane w szeregu przy pasie. Stawiane w miejscach lotnisk myśliwców
## z mapy misji (MapFeatureData.Kind.FIGHTERS) — z góry widać, skąd startują.
##
## Siatki znikają powyżej `visibility_m` (z wysokości bombowca to i tak
## kilka pikseli; ziemia ma znak lotniska z tekstury misji).
class_name FieldAirfield
extends Node3D

const SCENE_PATH: String = "res://assets/models/airfield/lotnisko_przykladowe.glb"
## Stanowisko obsługi naziemnej (zestaw 02): podest mechanika, przyczepa
## paliwowa, stół, kozły, kanistry, skrzynie. W glTF stoi przy samolocie
## (nos +Z) — samolot i płytę ze sceny usuwamy, zostaje sam sprzęt.
const GROUND_CREW_PATH: String = "res://assets/models/airfield/obsluga/postoj_i_obsluga.glb"
const GROUND_CREW_STRIP: PackedStringArray = ["Plyta_postojowa", "Stateczniki", "Statecznik_pionowy", "Smiglo",
		"Skrzydlo", "Podwozie", "Oznaczenia_kadluba", "Oslony_i_wydechy", "Kadlub", "Kabina", "Antena"]
## Podłoże sceny leży na Y = -0,055 (trawa pod płytami): podnosimy nad ziemię
## misji, żeby nie migotało.
const LIFT_M: float = 0.08

var title: String = ""
var extra_parked: int = 4
## Które z zaparkowanych 109 mają przy sobie obsługę naziemną.
var serviced: PackedInt32Array = PackedInt32Array([0, 2])
var visibility_m: float = 9000.0

static var _scene: PackedScene
static var _crew_scene: PackedScene


## Lotniska myśliwców z misji pod WorldOrigin (pozycje świata → sceny).
static func attach_mission(origin: WorldOrigin, mission: MissionData) -> Array[FieldAirfield]:
	var out: Array[FieldAirfield] = []
	if mission == null:
		return out
	for f: MapFeatureData in mission.features:
		if f.kind != MapFeatureData.Kind.FIGHTERS:
			continue
		var w: Vector2 = NavMath.map_to_world(f.position)
		var a: FieldAirfield = FieldAirfield.new()
		a.name = "FieldAirfield_" + f.title.get_slice(" ", 0)
		a.title = f.title
		a.position = origin.to_scene(DVec3.new(w.x, 0.0, w.y))
		# Pas mniej więcej pod wiatr zachodni (kurs 270°/090°), lekko obrócony.
		a.rotation.y = deg_to_rad(80.0 + 25.0 * float(out.size()))
		origin.add_child(a)
		out.append(a)
	return out


func _ready() -> void:
	if _scene == null:
		_scene = load(SCENE_PATH) as PackedScene
	var s: Node3D = _scene.instantiate() as Node3D
	s.name = "Scene"
	s.position.y = LIFT_M
	add_child(s)
	# Dodatkowe myśliwce w szeregu na trawie za płytą (pas: x -36..-12 m
	# wzdłuż Z, płyta x -2..34 m), nosem ku pasowi (-X).
	for i: int in extra_parked:
		# Ostatni w szeregu to Fw 190 A-6 (wspólne lotnisko jednostki mieszanej).
		var m: FighterModel = FighterModel.create(true, &"fw190a6" if i == extra_parked - 1 else &"bf109g6")
		m.name = "Parked_%d" % i
		m.position = Vector3(8.0, LIFT_M, 32.0 + 14.0 * i)
		m.rotation.y = deg_to_rad(90.0)
		add_child(m)
		if serviced.has(i):
			var gc: Node3D = ground_crew()
			# Ten sam układ co model postojowy (FighterModel obraca glTF o 180°).
			gc.rotation.y = PI
			m.add_child(gc)
	_set_visibility.call_deferred()


## Sprzęt obsługi naziemnej bez samolotu i płyty (układ glTF: samolot
## w (0,0,0), nos +Z, sprzęt przy prawym skrzydle).
static func ground_crew() -> Node3D:
	if _crew_scene == null:
		_crew_scene = load(GROUND_CREW_PATH) as PackedScene
	var gc: Node3D = _crew_scene.instantiate() as Node3D
	gc.name = "GroundCrew"
	for n: Node in gc.find_children("*", "MeshInstance3D", true, false):
		for pre: String in GROUND_CREW_STRIP:
			if String(n.name).begins_with(pre):
				n.get_parent().remove_child(n)
				n.free()
				break
	return gc


func _set_visibility() -> void:
	for n: Node in find_children("*", "GeometryInstance3D", true, false):
		var g: GeometryInstance3D = n as GeometryInstance3D
		g.visibility_range_end = visibility_m
		g.visibility_range_end_margin = 300.0
		g.visibility_range_fade_mode = GeometryInstance3D.VISIBILITY_RANGE_FADE_SELF
