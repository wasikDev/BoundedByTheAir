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
## Podłoże sceny leży na Y = -0,055 (trawa pod płytami): podnosimy nad ziemię
## misji, żeby nie migotało.
const LIFT_M: float = 0.08

var title: String = ""
var extra_parked: int = 4
var visibility_m: float = 9000.0

static var _scene: PackedScene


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
		var m: Bf109Model = Bf109Model.create(true)
		m.name = "Parked_%d" % i
		m.position = Vector3(8.0, LIFT_M, 32.0 + 14.0 * i)
		m.rotation.y = deg_to_rad(90.0)
		add_child(m)
	_set_visibility.call_deferred()


func _set_visibility() -> void:
	for n: Node in find_children("*", "GeometryInstance3D", true, false):
		var g: GeometryInstance3D = n as GeometryInstance3D
		g.visibility_range_end = visibility_m
		g.visibility_range_end_margin = 300.0
		g.visibility_range_fade_mode = GeometryInstance3D.VISIBILITY_RANGE_FADE_SELF
