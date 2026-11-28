## Narzędzie deweloperskie: pomiar wydajności sceny lotu z kilku widoków.
## Dla każdego widoku czeka, aż obraz się ustali, i uśrednia liczniki
## renderowania (draw calle, prymitywy, obiekty; osobno przebieg cieni),
## czas CPU/GPU klatki widoku, czasy skryptów (_process, _physics_process).
## Na koniec drukuje zestawienie sceny (siatki, wierzchołki, światła,
## cząsteczki, węzły z _process) i zapisuje wszystko w reports/perf/<etykieta>.json.
##   VK_ICD_FILENAMES=/opt/lavapipe/lvp_icd.json xvfb-run -s "-screen 0 1280x720x24" \
##     godot --path . -s res://tools/perf_probe.gd -- <etykieta> [fighters]
extends "res://tools/capture_crew.gd"

const WARM: int = 25
const SAMPLE: int = 20

var _label: String = "probe"
var _views: Array = []
var _view_i: int = -1
var _view_frame: int = 0
var _acc: Dictionary = {}
var _results: Dictionary = {}
var _vp_rid: RID
var _fighters: bool = false


func _initialize() -> void:
	var args: PackedStringArray = OS.get_cmdline_user_args()
	if args.size() > 0:
		_label = args[0]
	_fighters = args.has("fighters")
	_scene = (load("res://scenes/flight_test/flight_test.tscn") as PackedScene).instantiate()
	_scene.set("start_altitude_m", 7000.0)
	_scene.set("start_speed_ms", 100.0)
	root.add_child(_scene)
	_vp_rid = root.get_viewport_rid()
	RenderingServer.viewport_set_measure_render_time(_vp_rid, true)
	_views = [
		["pilot_seat", func() -> void:
			(_scene.get("overlay") as Label).visible = false
			_sit(&"pilot", -0.25, -0.12)],
		["pilot_window", func() -> void: _sit(&"pilot", 1.1, -0.05)],
		["nose_bombardier", func() -> void: _sit(&"bombardier", 0.0, -0.2)],
		["radio_room", func() -> void: _stand(Vector3(0.0, 0.0, 3.3), -0.62, 0.0, -0.15)],
		["waist_left", func() -> void: _sit(&"waist_left", 1.6, 0.0)],
		["tail_gunner", func() -> void: _sit(&"tail", PI, 0.0)],
		["exterior_side", func() -> void:
			_stand(Vector3(0.0, 0.0, 5.3), -0.5, PI, -0.1)
			_ext(-1.2, -0.12, 27.0)],
		["exterior_above", func() -> void: _ext(0.7, -0.45, 30.0)],
	]


func _process(_dt: float) -> bool:
	_frame += 1
	if _frame == 2:
		(_scene.get("overlay") as Label).visible = false
	if _frame == 40:
		(_scene.get("aircraft") as AircraftNode).sim_frozen = true
		if _fighters:
			_scene.call("launch_fighters", 4)
	if _frame < 60:
		return false
	if _view_i < 0 or _view_frame >= WARM + SAMPLE:
		if _view_i >= 0:
			_finish_view()
		_view_i += 1
		_view_frame = 0
		_acc = {}
		if _view_i >= _views.size():
			_report()
			return true
		(_views[_view_i][1] as Callable).call()
	_view_frame += 1
	if _view_frame > WARM:
		_sample()
	return false


func _add(k: String, v: float) -> void:
	_acc[k] = float(_acc.get(k, 0.0)) + v


func _sample() -> void:
	var vp: RID = _vp_rid
	_add("draw_calls", RenderingServer.viewport_get_render_info(vp, RenderingServer.VIEWPORT_RENDER_INFO_TYPE_VISIBLE, RenderingServer.VIEWPORT_RENDER_INFO_DRAW_CALLS_IN_FRAME))
	_add("primitives", RenderingServer.viewport_get_render_info(vp, RenderingServer.VIEWPORT_RENDER_INFO_TYPE_VISIBLE, RenderingServer.VIEWPORT_RENDER_INFO_PRIMITIVES_IN_FRAME))
	_add("objects", RenderingServer.viewport_get_render_info(vp, RenderingServer.VIEWPORT_RENDER_INFO_TYPE_VISIBLE, RenderingServer.VIEWPORT_RENDER_INFO_OBJECTS_IN_FRAME))
	_add("shadow_draw_calls", RenderingServer.viewport_get_render_info(vp, RenderingServer.VIEWPORT_RENDER_INFO_TYPE_SHADOW, RenderingServer.VIEWPORT_RENDER_INFO_DRAW_CALLS_IN_FRAME))
	_add("shadow_primitives", RenderingServer.viewport_get_render_info(vp, RenderingServer.VIEWPORT_RENDER_INFO_TYPE_SHADOW, RenderingServer.VIEWPORT_RENDER_INFO_PRIMITIVES_IN_FRAME))
	_add("cpu_render_ms", RenderingServer.viewport_get_measured_render_time_cpu(vp) + RenderingServer.get_frame_setup_time_cpu())
	_add("gpu_render_ms", RenderingServer.viewport_get_measured_render_time_gpu(vp))
	_add("process_ms", Performance.get_monitor(Performance.TIME_PROCESS) * 1000.0)
	_add("physics_ms", Performance.get_monitor(Performance.TIME_PHYSICS_PROCESS) * 1000.0)
	_add("n", 1.0)


func _finish_view() -> void:
	var n: float = maxf(1.0, float(_acc.get("n", 1.0)))
	var out: Dictionary = {}
	for k: String in _acc:
		if k != "n":
			out[k] = snappedf(float(_acc[k]) / n, 0.01)
	_results[String(_views[_view_i][0])] = out
	print("[perf] %-16s %s" % [_views[_view_i][0], JSON.stringify(out)])


func _report() -> void:
	var stats: Dictionary = _scene_stats()
	print("[perf] scena: ", JSON.stringify(stats))
	var dir: String = "res://reports/perf"
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(dir))
	var f: FileAccess = FileAccess.open("%s/%s.json" % [dir, _label], FileAccess.WRITE)
	f.store_string(JSON.stringify({"label": _label, "views": _results, "scene": stats}, "  "))
	f.close()


## Zestawienie zawartości sceny (wszystko pod korzeniem).
func _scene_stats() -> Dictionary:
	var s: Dictionary = {
		"nodes": 0, "mesh_instances": 0, "visible_mesh_instances": 0, "surfaces": 0, "vertices": 0,
		"shadow_casters": 0, "omni": 0, "omni_shadow": 0, "spot": 0, "spot_shadow": 0,
		"directional": 0, "gpu_particles": 0, "cpu_particles": 0, "multimesh": 0,
		"process_nodes": 0, "physics_nodes": 0, "collision_shapes": 0, "areas": 0,
	}
	var top: Dictionary = {}
	var meshes_seen: Dictionary = {}
	var stack: Array[Node] = [root]
	while not stack.is_empty():
		var n: Node = stack.pop_back()
		s["nodes"] += 1
		for c: Node in n.get_children():
			stack.append(c)
		if n.is_processing():
			s["process_nodes"] += 1
			var key: String = n.get_script().resource_path.get_file() if n.get_script() != null else n.get_class()
			top[key] = int(top.get(key, 0)) + 1
		if n.is_physics_processing():
			s["physics_nodes"] += 1
		if n is CollisionShape3D:
			s["collision_shapes"] += 1
		elif n is Area3D:
			s["areas"] += 1
		elif n is GPUParticles3D:
			s["gpu_particles"] += 1
		elif n is CPUParticles3D:
			s["cpu_particles"] += 1
		elif n is MultiMeshInstance3D:
			s["multimesh"] += 1
		elif n is OmniLight3D:
			s["omni"] += 1
			if (n as Light3D).shadow_enabled and (n as Light3D).is_visible_in_tree():
				s["omni_shadow"] += 1
		elif n is SpotLight3D:
			s["spot"] += 1
			if (n as Light3D).shadow_enabled and (n as Light3D).is_visible_in_tree():
				s["spot_shadow"] += 1
		elif n is DirectionalLight3D:
			s["directional"] += 1
		elif n is MeshInstance3D:
			var mi: MeshInstance3D = n
			s["mesh_instances"] += 1
			if mi.mesh == null or not mi.is_visible_in_tree():
				continue
			s["visible_mesh_instances"] += 1
			if mi.cast_shadow != GeometryInstance3D.SHADOW_CASTING_SETTING_OFF:
				s["shadow_casters"] += 1
			s["surfaces"] += mi.mesh.get_surface_count()
			var id: int = mi.mesh.get_instance_id()
			if not meshes_seen.has(id) and mi.mesh is ArrayMesh:
				var am: ArrayMesh = mi.mesh
				var v: int = 0
				for i: int in am.get_surface_count():
					v += am.surface_get_array_len(i)
				meshes_seen[id] = v
			s["vertices"] += int(meshes_seen.get(id, 0))
	s["process_by_script"] = top
	return s
