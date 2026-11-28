## Poważny, filmowy wygląd: oświetlenie i kolor (tonemapping AgX, stonowana
## paleta, mgła z perspektywą powietrzną zależną od wysokości, ciemniejsze
## wnętrze kadłuba z adaptacją oka), brud na materiałach i efekty kamery
## (drgania od silników i turbulencji, bezwładność głowy przy przeciążeniach,
## wstrząsy od wybuchów, winieta, ziarno, aberracja, rozmycie ruchu, szron
## przy mrozie, opcjonalnie kronika). Wszystko z VisualSettings (F10).
##
## Węzeł dokłada się do istniejącej sceny i nie zmienia innych modułów:
## środowisko podmienia na kopię (oryginał wraca po wyłączeniu), kamerę
## przesuwa już po PlayerCrewController (process_priority), obróbka obrazu
## jest warstwą 0 pod interfejsem (CanvasLayer domyślnie 1).
class_name CinematicLook
extends Node

const POST_SHADER: Shader = preload("res://nodes/visual/post_film.gdshader")
const GRIME_SHADER: Shader = preload("res://nodes/visual/grime.gdshader")

## Niebo i mgła na poziomie morza i na 8 km (wyżej ciemniejszy błękit,
## mniej zamglenia, chłodniejsze światło).
const SKY_TOP_LOW: Color = Color(0.28, 0.42, 0.62)
const SKY_TOP_HIGH: Color = Color(0.09, 0.2, 0.5)
const SKY_HORIZON_LOW: Color = Color(0.66, 0.68, 0.68)
const SKY_HORIZON_HIGH: Color = Color(0.58, 0.64, 0.71)
## Pod horyzontem niebo ma kolor zamglonej ziemi (bez ciemnego pasa).
const GROUND_HORIZON: Color = Color(0.56, 0.60, 0.62)
const GROUND_BOTTOM: Color = Color(0.36, 0.39, 0.38)
## Gęstość mgły [1/m] przy ziemi i na 8 km (ziemia z 7 km za warstwą zamglenia).
const FOG_LOW: float = 0.00008
const FOG_HIGH: float = 0.000022
## Wnętrze kadłuba: mniej światła rozproszonego (blacha zasłania niebo),
## światło dzienne wpada oknami (słońce z cieniami).
const AMBIENT_OUTSIDE: float = 1.0
const AMBIENT_INSIDE: float = 0.45
## Drgania od silników [rad] przy pełnym gazie (bardzo małe: tablica 0,5 m od
## oka nie może skakać o piksele) i od turbulencji na jednostkę Δn [rad/g].
const ENGINE_SHAKE_RAD: float = 0.00045
const BUFFET_RAD_PER_G: float = 0.006
## Bezwładność głowy: przesunięcie oka na 1 g ponad / poniżej 1 g [m].
const HEAD_DROP_M_PER_G: float = 0.018
const HEAD_MAX_M: float = 0.05
## Krok wysokości (część 8 km, ok. 40 m) między przeliczeniami nieba.
const SKY_STEP: float = 0.005
## Najmniejsza przekątna siatki z brudem [m].
const GRIME_MIN_M: float = 0.3

var settings: VisualSettings
var aircraft: AircraftNode
var camera: Camera3D
var player: PlayerCrewController

var _we: WorldEnvironment
var _env_base: Environment
var _env: Environment
var _sky_mat: ProceduralSkyMaterial
var _sun: DirectionalLight3D
var _sun_base: Dictionary = {}
var _attrs: CameraAttributesPractical
var _post_layer: CanvasLayer
var _post: ColorRect
var _post_mat: ShaderMaterial
var _grime_mat: ShaderMaterial
var _grime_mat_2s: ShaderMaterial
## Siatki, którym dodano brud (do zdjęcia po wyłączeniu).
var _grimed: Array[MeshInstance3D] = []
var _grime_on: bool = false
var _noise: FastNoiseLite
var _t: float = 0.0
## Sprężyna głowy: przesunięcie [m] i prędkość, wygładzone przeciążenie.
var _head: Vector3 = Vector3.ZERO
var _head_v: Vector3 = Vector3.ZERO
var _n_slow: Vector3 = Vector3(0.0, 1.0, 0.0)
var _buffet: Vector3 = Vector3.ZERO
## Wstrząs od wybuchów: obrót [rad] i jego prędkość.
var _kick: Vector3 = Vector3.ZERO
var _kick_v: Vector3 = Vector3.ZERO
var _shock: float = 0.0
var _prev_basis: Basis = Basis.IDENTITY
var _has_prev: bool = false
var _inside: float = 1.0
## Wysokość (0..1 z 8 km), dla której ostatnio liczono niebo.
var _sky_h: float = -1.0
var panel: VisualSettingsPanel


## Dokłada wygląd do sceny z samolotem, kamerą i kontrolerem gracza.
static func attach(scene: Node, p_aircraft: AircraftNode, p_camera: Camera3D, p_player: PlayerCrewController) -> CinematicLook:
	var look: CinematicLook = CinematicLook.new()
	look.name = "CinematicLook"
	look.aircraft = p_aircraft
	look.camera = p_camera
	look.player = p_player
	scene.add_child(look)
	return look


func _init() -> void:
	# Po PlayerCrewController (domyślnie 0): kamera jest już ustawiona.
	process_priority = 100


func _ready() -> void:
	settings = VisualSettings.current()
	settings.changed_setting.connect(_apply_settings)
	_noise = FastNoiseLite.new()
	_noise.noise_type = FastNoiseLite.TYPE_SIMPLEX_SMOOTH
	_noise.frequency = 1.0
	_noise.seed = 1944
	_find_environment()
	_build_post()
	_grime_mat = _make_grime(false)
	_grime_mat_2s = _make_grime(true)
	var fw: FxWorld = FxWorld.of(aircraft) if aircraft != null else null
	if fw != null:
		fw.shake.connect(_on_blast)
	get_tree().node_added.connect(_on_node_added)
	panel = VisualSettingsPanel.new()
	panel.name = "VisualSettingsPanel"
	add_child(panel)
	_apply_settings()


func _find_environment() -> void:
	var scene: Node = get_parent()
	for c: Node in scene.get_children():
		if c is WorldEnvironment and _we == null:
			_we = c
		elif c is DirectionalLight3D and _sun == null:
			_sun = c
	if _we == null:
		_we = WorldEnvironment.new()
		_we.environment = Environment.new()
		scene.add_child.call_deferred(_we)
	_env_base = _we.environment
	_env = _env_base.duplicate(true) as Environment
	var sky: Sky = Sky.new()
	_sky_mat = ProceduralSkyMaterial.new()
	_sky_mat.ground_horizon_color = GROUND_HORIZON
	_sky_mat.ground_bottom_color = GROUND_BOTTOM
	_sky_mat.sun_angle_max = 20.0
	_sky_mat.sun_curve = 0.08
	sky.sky_material = _sky_mat
	_env.background_mode = Environment.BG_SKY
	_env.sky = sky
	_env.ambient_light_source = Environment.AMBIENT_SOURCE_SKY
	_env.reflected_light_source = Environment.REFLECTION_SOURCE_SKY
	_env.tonemap_mode = Environment.TONE_MAPPER_AGX
	_env.tonemap_exposure = 1.0
	_env.tonemap_white = 12.0
	_env.fog_enabled = true
	_env.fog_mode = Environment.FOG_MODE_EXPONENTIAL
	_env.fog_aerial_perspective = 0.25
	_env.fog_sky_affect = 0.35
	_env.fog_sun_scatter = 0.12
	_env.glow_enabled = true
	_env.glow_intensity = 0.35
	_env.glow_strength = 0.9
	_env.glow_bloom = 0.015
	_env.glow_hdr_threshold = 1.3
	_env.glow_blend_mode = Environment.GLOW_BLEND_MODE_SOFTLIGHT
	_env.adjustment_enabled = true
	_env.ssao_radius = 0.8
	_env.ssao_intensity = 2.2
	_env.ssao_power = 1.4
	_env.ssao_detail = 0.6
	_env.ssao_light_affect = 0.15
	if _sun != null:
		_sun_base = {"color": _sun.light_color, "energy": _sun.light_energy, "angular": _sun.light_angular_distance}
	_attrs = CameraAttributesPractical.new()
	_attrs.auto_exposure_enabled = true
	# Wąski zakres: w ciemnym kadłubie oko tylko trochę się dostosowuje
	# (wnętrze zostaje mroczne), po spojrzeniu w okno obraz lekko ciemnieje.
	_attrs.auto_exposure_scale = 0.3
	_attrs.auto_exposure_speed = 1.2
	_attrs.auto_exposure_min_sensitivity = 70.0
	_attrs.auto_exposure_max_sensitivity = 115.0


func _build_post() -> void:
	_post_layer = CanvasLayer.new()
	_post_layer.name = "PostFilm"
	_post_layer.layer = 0
	add_child(_post_layer)
	_post = ColorRect.new()
	_post.set_anchors_preset(Control.PRESET_FULL_RECT)
	_post.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_post_mat = ShaderMaterial.new()
	_post_mat.shader = POST_SHADER
	_post.material = _post_mat
	_post_layer.add_child(_post)


func _make_grime(two_sided: bool) -> ShaderMaterial:
	var m: ShaderMaterial = ShaderMaterial.new()
	if two_sided:
		var s: Shader = Shader.new()
		s.code = GRIME_SHADER.code.replace("cull_back", "cull_disabled")
		m.shader = s
	else:
		m.shader = GRIME_SHADER
	m.render_priority = Material.RENDER_PRIORITY_MIN
	return m


func _apply_settings() -> void:
	var on: bool = settings.cinematic
	if _we != null:
		_we.environment = _env if on else _env_base
	if _sun != null and not _sun_base.is_empty():
		_sun.light_color = Color(1.0, 0.96, 0.9) if on else _sun_base["color"]
		_sun.light_energy = 1.25 if on else _sun_base["energy"]
		# Słońce nie jest punktem: miększe brzegi cieni.
		_sun.light_angular_distance = 0.53 if on else _sun_base["angular"]
	_env.ssao_enabled = on and settings.ambient_occlusion
	_env.adjustment_saturation = lerpf(1.0, 0.86, settings.grading)
	_env.adjustment_contrast = lerpf(1.0, 1.16, settings.grading)
	if camera != null:
		camera.attributes = _attrs if on and settings.eye_adaptation else null
	_post_layer.visible = on
	_set_grime(on and settings.grime > 0.0)
	var g: float = clampf(settings.grime, 0.0, 1.0)
	_grime_mat.set_shader_parameter(&"strength", g)
	_grime_mat_2s.set_shader_parameter(&"strength", g)


func _set_grime(on: bool) -> void:
	if on == _grime_on:
		return
	_grime_on = on
	if on:
		_scan_grime()
	else:
		for mi: MeshInstance3D in _grimed:
			if is_instance_valid(mi) and (mi.material_overlay == _grime_mat or mi.material_overlay == _grime_mat_2s):
				mi.material_overlay = null
		_grimed.clear()


## Dokłada brud jako nakładkę (material_overlay) na nieprzezroczyste siatki
## samolotu o przekątnej od GRIME_MIN_M: drobiazgi (śruby, tarcze, kable)
## pod plamą o skali metra i tak tylko jednolicie ciemnieją, a każda
## nakładka to drugie rysowanie siatki. Pomija szkło, efekty, materiały
## z wycięciami (discard) i z własnym drugim przejściem.
func _scan_grime() -> void:
	if aircraft == null:
		return
	var fx_root: Node = aircraft.fx
	var stack: Array[Node] = [aircraft]
	while not stack.is_empty():
		var n: Node = stack.pop_back()
		if n == fx_root or n is GPUParticles3D or n is CPUParticles3D or n is Decal:
			continue
		for c: Node in n.get_children():
			stack.append(c)
		if n is MeshInstance3D:
			_grime_mesh(n as MeshInstance3D)


func _grime_mesh(mi: MeshInstance3D) -> void:
	if mi.mesh == null or mi.material_overlay != null or mi.transparency > 0.0 \
			or mi.cast_shadow == GeometryInstance3D.SHADOW_CASTING_SETTING_SHADOWS_ONLY:
		return
	if not mi.is_inside_tree() or (mi.global_transform * mi.get_aabb()).size.length() < GRIME_MIN_M:
		return
	var two_sided: bool = false
	for i: int in mi.mesh.get_surface_count():
		var m: Material = mi.get_active_material(i)
		var k: int = _grime_kind(m)
		if k < 0:
			return
		two_sided = two_sided or k == 1
	mi.material_overlay = _grime_mat_2s if two_sided else _grime_mat
	_grimed.append(mi)


## -1 = bez brudu, 0 = jednostronny, 1 = dwustronny.
static func _grime_kind(m: Material) -> int:
	if m == null or m.next_pass != null:
		return -1
	if m is BaseMaterial3D:
		var b: BaseMaterial3D = m
		if b.transparency != BaseMaterial3D.TRANSPARENCY_DISABLED or b.shading_mode == BaseMaterial3D.SHADING_MODE_UNSHADED \
				or b.emission_enabled and b.emission_energy_multiplier > 1.5:
			return -1
		return 1 if b.cull_mode == BaseMaterial3D.CULL_DISABLED else 0
	if m is ShaderMaterial:
		var sh: Shader = (m as ShaderMaterial).shader
		if sh == null:
			return -1
		var code: String = sh.code
		if code.contains("discard") or code.contains("blend_") or code.contains("unshaded") or code.contains("ALPHA"):
			return -1
		return 1 if code.contains("cull_disabled") else 0
	return -1


## Części dołączane później (bomby, uszkodzenia, wymienione siatki): brud
## od razu po wejściu do drzewa, bez przeglądania całego samolotu.
func _on_node_added(n: Node) -> void:
	if _grime_on and n is MeshInstance3D and aircraft != null and aircraft.is_ancestor_of(n):
		_grime_mesh.call_deferred(n)


func _on_blast(global_pos: Vector3, strength: float) -> void:
	if camera == null:
		return
	var d: float = camera.global_position.distance_to(global_pos)
	var k: float = strength / (1.0 + d / 25.0)
	if k < 0.02:
		return
	_kick_v += Vector3(randf_range(-1.0, 1.0), randf_range(-1.0, 1.0), randf_range(-1.0, 1.0)) * 0.6 * k
	_shock = clampf(_shock + 0.5 * k, 0.0, 1.0)


func _process(dt: float) -> void:
	if aircraft == null or camera == null or aircraft.fm == null:
		return
	_t += dt
	if not settings.cinematic:
		return
	var alt: float = aircraft.fm.state.altitude()
	var exterior: bool = player != null and player.exterior_view
	_update_environment(alt, exterior, dt)
	var oat_c: float = ISA.temperature(alt) - 273.15
	if not exterior:
		_camera_motion(dt)
	_update_post(dt, exterior, oat_c)


func _update_environment(alt: float, exterior: bool, dt: float) -> void:
	var h: float = clampf(alt / 8000.0, 0.0, 1.0)
	# Każda zmiana parametru nieba to ponowne liczenie mapy odbić i światła
	# otoczenia (cubemapa z filtrowaniem): tylko co SKY_STEP wysokości.
	if absf(h - _sky_h) >= SKY_STEP:
		_sky_h = h
		_sky_mat.sky_top_color = SKY_TOP_LOW.lerp(SKY_TOP_HIGH, h)
		_sky_mat.sky_horizon_color = SKY_HORIZON_LOW.lerp(SKY_HORIZON_HIGH, h)
		_sky_mat.sky_energy_multiplier = 1.0
		# Pod horyzontem (za krawędzią terenu) ten sam kolor co zamglona ziemia.
		_sky_mat.ground_horizon_color = _sky_mat.sky_horizon_color
		_sky_mat.ground_bottom_color = _sky_mat.sky_horizon_color * 0.8
	var fog_k: float = settings.fog
	_env.fog_enabled = fog_k > 0.0
	_env.fog_density = lerpf(FOG_LOW, FOG_HIGH, h) * fog_k
	_env.fog_light_color = _sky_mat.sky_horizon_color
	# Wnętrze: oko w kadłubie widzi mniej nieba (płynnie, żeby nie skakało).
	_inside = lerpf(_inside, 0.0 if exterior else 1.0, 1.0 - exp(-6.0 * dt))
	_env.ambient_light_energy = lerpf(AMBIENT_OUTSIDE, AMBIENT_INSIDE, _inside)
	_env.ambient_light_sky_contribution = lerpf(1.0, 0.8, _inside)


## Drgania i bezwładność głowy nałożone na kamerę ustawioną przez kontroler.
func _camera_motion(dt: float) -> void:
	var fm: FlightModel = aircraft.fm
	var shake_k: float = settings.camera_shake
	var head_k: float = settings.head_inertia
	var rot: Vector3 = Vector3.ZERO
	# Silniki: szum o kilku Hz, siła wg gazu i obrotów.
	var power: float = 0.0
	for e: Powerplant in fm.engines:
		if e.running:
			power += 0.25 * clampf(e.rpm / 2500.0, 0.0, 1.2)
	var thr: float = fm.controls.throttle(0)
	var eng: float = ENGINE_SHAKE_RAD * power * (0.4 + 0.6 * thr) * shake_k
	rot.x += _noise.get_noise_2d(_t * 9.0, 0.0) * eng
	rot.y += _noise.get_noise_2d(_t * 9.0, 50.0) * eng
	rot.z += _noise.get_noise_2d(_t * 6.0, 100.0) * eng * 0.5
	# Turbulencja i manewry: szybkie zmiany przeciążenia trzęsą głową.
	var n: Vector3 = fm.load_factor_body()
	if not n.is_finite():
		n = Vector3(0.0, 1.0, 0.0)
	_n_slow = _n_slow.lerp(n, 1.0 - exp(-2.5 * dt))
	var dn: Vector3 = (n - _n_slow).clamp(Vector3(-3, -3, -3), Vector3(3, 3, 3))
	_buffet = _buffet.lerp(dn, 1.0 - exp(-18.0 * dt))
	rot.x += _buffet.y * BUFFET_RAD_PER_G * shake_k
	rot.z += _buffet.x * BUFFET_RAD_PER_G * 0.7 * shake_k
	# Głowa na sprężynie: przy 2 g opada, przy 0,5 g unosi się (ciało w kadłubie).
	var target: Vector3 = Vector3(-n.x, -(n.y - 1.0), n.z * 0.5) * HEAD_DROP_M_PER_G * head_k
	target = target.limit_length(HEAD_MAX_M)
	var acc: Vector3 = (target - _head) * 90.0 - _head_v * 13.0
	_head_v += acc * dt
	_head += _head_v * dt
	_head = _head.limit_length(HEAD_MAX_M * 1.3)
	# Wstrząs od wybuchu: tłumiona sprężyna obrotu.
	var kacc: Vector3 = -_kick * 160.0 - _kick_v * 12.0
	_kick_v += kacc * dt
	_kick += _kick_v * dt
	rot += _kick * shake_k
	var t: Transform3D = camera.global_transform
	var b: Basis = t.basis * Basis.from_euler(rot)
	var plane_basis: Basis = aircraft.get_global_transform_interpolated().basis.orthonormalized()
	camera.global_transform = Transform3D(b, t.origin + plane_basis * _head)


func _update_post(dt: float, exterior: bool, oat_c: float) -> void:
	var s: VisualSettings = settings
	_post_mat.set_shader_parameter(&"grade", s.grading)
	_post_mat.set_shader_parameter(&"vignette", s.vignette * (0.6 if exterior else 1.0))
	_post_mat.set_shader_parameter(&"grain", s.film_grain)
	_post_mat.set_shader_parameter(&"aberration", s.chromatic_aberration)
	_post_mat.set_shader_parameter(&"newsreel", s.newsreel)
	_post_mat.set_shader_parameter(&"time_s", _t)
	# Szron od -15°C, pełny przy -40°C (wysokość bojowa), tylko w środku.
	var frost: float = 0.0 if exterior else smoothstep(-15.0, -40.0, oat_c) * s.frost * 0.75
	_post_mat.set_shader_parameter(&"frost", frost)
	_shock = maxf(0.0, _shock - dt * 2.5)
	_post_mat.set_shader_parameter(&"shock", _shock * s.camera_shake)
	# Rozmycie ruchu: obrót kamery w ciągu klatki rzutowany na ekran.
	var blur: Vector2 = Vector2.ZERO
	var b: Basis = camera.global_basis.orthonormalized()
	if _has_prev and s.motion_blur > 0.0 and dt > 0.0:
		var rel: Basis = b.inverse() * _prev_basis
		var fwd_prev: Vector3 = rel * Vector3.FORWARD
		var half: float = tan(deg_to_rad(camera.fov) * 0.5)
		if fwd_prev.z < -0.5:
			var p: Vector2 = Vector2(fwd_prev.x, -fwd_prev.y) / (-fwd_prev.z) / half
			var aspect: float = 16.0 / 9.0
			var vp: Viewport = get_viewport()
			if vp != null:
				var sz: Vector2 = vp.get_visible_rect().size
				aspect = sz.x / maxf(sz.y, 1.0)
			# Ekran w UV: x przez proporcję; odcinek ruchu w ciągu połowy klatki.
			blur = Vector2(p.x / aspect, p.y) * 0.5 * 0.5 * s.motion_blur
			if blur.length() < 0.0015:
				blur = Vector2.ZERO
			blur = blur.limit_length(0.04)
	_prev_basis = b
	_has_prev = true
	_post_mat.set_shader_parameter(&"blur_dir", blur)
