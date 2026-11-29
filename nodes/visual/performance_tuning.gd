## Ustawienia wydajności sceny lotu (bez widocznej zmiany obrazu):
## - LOD siatek (mesh_lod_threshold): uproszczenia z importu włączają się,
##   gdy różnica na ekranie jest poniżej ok. piksela; „pełna” = zawsze 1:1,
## - drobne detale (przekątna < SMALL_SHADOW_M: śruby, tarcze przyrządów,
##   przełączniki) nie rzucają cienia słońca: ich cień ma ułamek piksela
##   mapy cieni, a każdy taki obiekt to osobne wywołanie w kilku kaskadach,
## - drobne obiekty świata (lotniska, obsługa naziemna) znikają, gdy na
##   ekranie mają poniżej ok. 1,5 piksela (zasięg widoczności wg rozmiaru),
## - rozdzielczość 3D (skalowanie FSR) i licznik klatek (F10).
## Węzeł dokłada się do sceny lotu; geometria samolotu jest strojona po
## zbudowaniu (raz) i co kilka sekund dla nowych obiektów świata.
class_name PerformanceTuning
extends Node

## Przekątna AABB [m], poniżej której obiekt nie rzuca cienia słońca.
const SMALL_SHADOW_M: float = 0.15
## Odległość widoczności na metr przekątnej: ok. 1,5 px przy 1080p i 75°
## (704 px/rad na 1 m z 1 m odległości / 1,5).
const RANGE_PER_M: float = 470.0
## Obiektów świata większych niż to nie ograniczamy (pas, teren).
const WORLD_RANGE_MAX_M: float = 60.0
## Pełny przegląd świata raz, po tylu sekundach; potem tylko dodane węzły.
const WORLD_SCAN_S: float = 0.5

var settings: VisualSettings
var aircraft: AircraftNode
var world_root: Node
var _fps_layer: CanvasLayer
var _fps: Label
var _fps_acc: float = 0.0
var _fps_frames: int = 0
var _fps_worst: float = 0.0
var _world_scan: float = WORLD_SCAN_S
var _world_added: Array = []
var _tuned_world: Dictionary = {}
## Ostatnio zastosowane: drobne detale rzucają cień.
var _small_shadows: bool = false
var _small_casters: Array[GeometryInstance3D] = []


static func attach(scene: Node, p_aircraft: AircraftNode, p_world: Node) -> PerformanceTuning:
	var t: PerformanceTuning = PerformanceTuning.new()
	t.name = "PerformanceTuning"
	t.aircraft = p_aircraft
	t.world_root = p_world
	scene.add_child(t)
	return t


func _ready() -> void:
	settings = VisualSettings.current()
	settings.changed_setting.connect(_apply_settings)
	_fps_layer = CanvasLayer.new()
	_fps_layer.layer = 5
	add_child(_fps_layer)
	_fps = Label.new()
	_fps.set_anchors_preset(Control.PRESET_TOP_RIGHT)
	_fps.position = Vector2(-230, 8)
	_fps.custom_minimum_size = Vector2(220, 0)
	_fps.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	_fps.add_theme_color_override(&"font_color", Color(1, 1, 0.85))
	_fps.add_theme_color_override(&"font_shadow_color", Color(0, 0, 0, 0.9))
	_fps_layer.add_child(_fps)
	if aircraft != null:
		_tune_aircraft()
	_apply_settings()


func _apply_settings() -> void:
	var vp: Viewport = get_viewport()
	if vp != null:
		vp.mesh_lod_threshold = 1.0 if settings.mesh_lod else 0.0
		var s: float = clampf(settings.render_scale, 0.5, 1.0)
		vp.scaling_3d_mode = Viewport.SCALING_3D_MODE_FSR if s < 0.999 else Viewport.SCALING_3D_MODE_BILINEAR
		vp.scaling_3d_scale = s
	if settings.small_shadows != _small_shadows:
		_small_shadows = settings.small_shadows
		for g: GeometryInstance3D in _small_casters:
			if is_instance_valid(g):
				g.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON if _small_shadows \
						else GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_fps_layer.visible = settings.fps_counter


## Drobne detale samolotu bez cienia słońca (zapamiętane, żeby przełącznik
## w F10 mógł je przywrócić).
func _tune_aircraft() -> void:
	for n: Node in aircraft.find_children("*", "GeometryInstance3D", true, false):
		var g: GeometryInstance3D = n
		if g.has_meta(&"small_cast"):
			# Paczka drobiazgów ze StaticBatcher (już bez cienia).
			if int(g.get_meta(&"small_cast")) == GeometryInstance3D.SHADOW_CASTING_SETTING_ON:
				_small_casters.append(g)
			continue
		if g.cast_shadow != GeometryInstance3D.SHADOW_CASTING_SETTING_ON:
			continue
		if _diag(g) < SMALL_SHADOW_M:
			_small_casters.append(g)
			g.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF


static func _diag(g: GeometryInstance3D) -> float:
	if not g.is_inside_tree():
		return INF
	return (g.global_transform * g.get_aabb()).size.length()


## Obiekty świata (lotniska, obsługa) znikają poniżej ok. 1,5 px na ekranie.
## Samoloty w locie (myśliwce) zostają: kropka na niebie jest ważna.
func _tune_world() -> void:
	if world_root == null:
		return
	_tune_list(world_root.find_children("*", "GeometryInstance3D", true, false))


## Dodane do świata po starcie (lotnisko, obsługa): tylko te węzły zamiast
## przeglądu całego świata co 5 s (szarpnięcie).
func _on_node_added(n: Node) -> void:
	if n is GeometryInstance3D and world_root != null and world_root.is_ancestor_of(n):
		if _world_added.is_empty():
			_tune_added.call_deferred()
		_world_added.append(n)


func _tune_added() -> void:
	var list: Array = _world_added.filter(func(n: Variant) -> bool: return is_instance_valid(n) and (n as Node).is_inside_tree())
	_world_added = []
	_tune_list(list)


func _tune_list(list: Array) -> void:
	for n: Node in list:
		var id: int = n.get_instance_id()
		if _tuned_world.has(id):
			continue
		_tuned_world[id] = true
		if _skip_world(n):
			continue
		var g: GeometryInstance3D = n
		var d: float = _diag(g)
		if d > WORLD_RANGE_MAX_M:
			continue
		var end: float = maxf(d * RANGE_PER_M, 150.0)
		if g.visibility_range_end <= 0.0 or end < g.visibility_range_end:
			g.visibility_range_end = end
			g.visibility_range_end_margin = minf(g.visibility_range_end_margin, end * 0.1)
			g.visibility_range_fade_mode = GeometryInstance3D.VISIBILITY_RANGE_FADE_DISABLED


func _skip_world(n: Node) -> bool:
	var p: Node = n
	while p != null and p != world_root:
		if p is AircraftNode or p is FighterNode or p is MultiMeshInstance3D or p is GPUParticles3D:
			return true
		p = p.get_parent()
	return false


func _process(dt: float) -> void:
	if _world_scan >= 0.0:
		_world_scan -= dt
		if _world_scan < 0.0:
			_tune_world()
			get_tree().node_added.connect(_on_node_added)
	if not _fps_layer.visible:
		return
	_fps_acc += dt
	_fps_frames += 1
	_fps_worst = maxf(_fps_worst, dt)
	if _fps_acc >= 0.5:
		var vp: RID = get_viewport().get_viewport_rid()
		_fps.text = "%.0f kl/s   %.1f ms (najgorsza %.1f)\n%d wywołań rysowania, %.1f mln trójkątów" % [
			_fps_frames / _fps_acc, 1000.0 * _fps_acc / _fps_frames, 1000.0 * _fps_worst,
			RenderingServer.viewport_get_render_info(vp, RenderingServer.VIEWPORT_RENDER_INFO_TYPE_VISIBLE, RenderingServer.VIEWPORT_RENDER_INFO_DRAW_CALLS_IN_FRAME)
			+ RenderingServer.viewport_get_render_info(vp, RenderingServer.VIEWPORT_RENDER_INFO_TYPE_SHADOW, RenderingServer.VIEWPORT_RENDER_INFO_DRAW_CALLS_IN_FRAME),
			(RenderingServer.viewport_get_render_info(vp, RenderingServer.VIEWPORT_RENDER_INFO_TYPE_VISIBLE, RenderingServer.VIEWPORT_RENDER_INFO_PRIMITIVES_IN_FRAME)
			+ RenderingServer.viewport_get_render_info(vp, RenderingServer.VIEWPORT_RENDER_INFO_TYPE_SHADOW, RenderingServer.VIEWPORT_RENDER_INFO_PRIMITIVES_IN_FRAME)) / 1.0e6]
		_fps_acc = 0.0
		_fps_frames = 0
		_fps_worst = 0.0
