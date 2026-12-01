## Narzędzie deweloperskie: rzuty ortogonalne samolotu (bok, góra, przód) na
## jasnym tle do porównania z rysunkiem trzech widoków + wymiary (AABB) części
## w układzie samolotu. Zrzuty do reports/screens/ortho/<prefiks>_*.png,
## skala w nazwie pliku nie zmienia się: ORTHO_SIZE m na wysokość kadru.
##   VK_ICD_FILENAMES=/opt/lavapipe/lvp_icd.json xvfb-run -s "-screen 0 1600x900x24" \
##     godot --path . --resolution 1600x900 --fixed-fps 60 -s res://tools/capture_ortho.gd [-- prefiks]
extends SceneTree

const OUT_DIR: String = "res://reports/screens/ortho"
## Wysokość kadru w metrach (1600x900: 900 px = 36 m, 25 px/m).
const ORTHO_SIZE: float = 36.0
const NOSE_SIZE: float = 6.0
const NOSE_C: Vector3 = Vector3(0.0, 0.3, -4.0)

var _scene: Node
var _frame: int = 0
var _cam: Camera3D
var _prefix: String = "ortho"
## [klatka, nazwa, pozycja kamery (układ samolotu), cel, wektor "w górę"]
var _shots: Array = [
	[80, "side", Vector3(-60.0, 0.0, 0.0), Vector3.ZERO, Vector3.UP],
	[95, "top", Vector3(0.0, 60.0, 0.0), Vector3.ZERO, Vector3(1.0, 0.0, 0.0)],
	[110, "front", Vector3(0.0, 0.0, -60.0), Vector3.ZERO, Vector3.UP],
	# Zbliżenia nosa: NOSE_SIZE m na wysokość kadru, środek w NOSE_C.
	[125, "nose_side", Vector3(-60.0, 0.0, 0.0) + NOSE_C, NOSE_C, Vector3.UP],
	[140, "nose_top", Vector3(0.0, 60.0, 0.0) + NOSE_C, NOSE_C, Vector3(1.0, 0.0, 0.0)],
	[155, "nose_front", Vector3(0.0, 0.0, -60.0) + NOSE_C, NOSE_C, Vector3.UP],
]


func _initialize() -> void:
	var args: PackedStringArray = OS.get_cmdline_user_args()
	if args.size() > 0:
		_prefix = args[0]
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(OUT_DIR))
	_scene = (load("res://scenes/flight_test/flight_test.tscn") as PackedScene).instantiate()
	root.add_child(_scene)


func _process(_delta: float) -> bool:
	_frame += 1
	var ac: AircraftNode = _scene.get("aircraft")
	if _frame == 60:
		(_scene.get("overlay") as Label).visible = false
		var p: PlayerCrewController = _scene.get("player")
		p.exterior_view = true
		ac.set_interior_visible(false)
		# ORTHO_HIDE=nazwa1,nazwa2: schowane siatki (szukanie, co zasłania).
		for nm: String in OS.get_environment("ORTHO_HIDE").split(",", false):
			for n: Node in ac.find_children(nm, "Node3D", true, false):
				(n as Node3D).visible = false
				print("ukryte ", ac.get_path_to(n))
		_report(ac)
		_cam = Camera3D.new()
		_cam.projection = Camera3D.PROJECTION_ORTHOGONAL
		_cam.size = ORTHO_SIZE
		_cam.near = 1.0
		_cam.far = 200.0
		var env: Environment = Environment.new()
		env.background_mode = Environment.BG_COLOR
		env.background_color = Color(0.93, 0.93, 0.93)
		env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
		env.ambient_light_color = Color(0.75, 0.75, 0.75)
		env.ambient_light_energy = 1.0
		_cam.environment = env
		ac.add_child(_cam)
		_cam.make_current()
	for s: Array in _shots:
		if _cam != null and _frame >= int(s[0]) - 5 and _frame <= int(s[0]):
			_cam.make_current()
			_cam.transform = Transform3D.IDENTITY.translated(s[2]).looking_at(s[3], s[4])
			_cam.size = NOSE_SIZE if String(s[1]).begins_with("nose") else ORTHO_SIZE
		if _frame == int(s[0]):
			var img: Image = root.get_viewport().get_texture().get_image()
			var path: String = "%s/%s_%s.png" % [OUT_DIR, _prefix, s[1]]
			img.save_png(ProjectSettings.globalize_path(path))
			print("zapis ", path, " px/m=", img.get_height() / _cam.size)
	return _frame > int(_shots[-1][0]) + 2


## Wymiary w układzie samolotu: całość i główne gałęzie modelu.
func _report(ac: AircraftNode) -> void:
	var inv: Transform3D = ac.global_transform.affine_inverse()
	var groups: Dictionary = {}
	for n: Node in ac.find_children("*", "MeshInstance3D", true, false):
		var mi: MeshInstance3D = n as MeshInstance3D
		if not mi.is_visible_in_tree() or mi.mesh == null:
			continue
		var box: AABB = inv * mi.global_transform * mi.get_aabb()
		var key: String = _group(mi, ac)
		groups[key] = (groups[key] as AABB).merge(box) if groups.has(key) else box
		groups["ALL"] = (groups["ALL"] as AABB).merge(box) if groups.has("ALL") else box
	var keys: Array = groups.keys()
	keys.sort()
	for k: String in keys:
		var b: AABB = groups[k]
		print("AABB %-40s x %7.2f..%7.2f  y %7.2f..%7.2f  z %7.2f..%7.2f  size %s" % [k,
				b.position.x, b.end.x, b.position.y, b.end.y, b.position.z, b.end.z, b.size])


func _group(mi: Node, ac: Node) -> String:
	var path: String = String(ac.get_path_to(mi))
	var parts: PackedStringArray = path.split("/")
	var name: String = String(mi.name)
	for tag: String in ["Skin", "Wing", "Stab", "Fin", "Rudder", "Elevator", "Nacelle", "Gondol", "Statecznik", "Ster", "Skrzyd", "Usterz", "Prop", "Smig"]:
		if name.findn(tag) >= 0:
			return "%s:%s" % [tag, name.substr(0, 28)]
	return "/".join(parts.slice(0, mini(3, parts.size() - 1)))
