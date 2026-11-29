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
const SKY_SHADER: Shader = preload("res://nodes/visual/sky_dusk.gdshader")
const CLOUD_SHADER: Shader = preload("res://nodes/visual/cloud_deck.gdshader")

## Klimat „złotej godziny” nad chmurami (zrzuty referencyjne użytkownika
## z 2026-11-28, wcześniej R88 „Pochmurny poranek”): nisko stojące (ok. 9°),
## ciepłe słońce rzuca ostre plamy światła do ciemnej kabiny, niebo głęboko
## szaroniebieskie z ciepłym horyzontem i pierzastymi chmurami, pod
## samolotem warstwa chmur kłębiastych.
const SUN_ELEVATION_DEG: float = 9.0
const SUN_AZIMUTH_DEG: float = 142.0
const SUN_COLOR: Color = Color(1.0, 0.84, 0.66)
const SUN_ENERGY: float = 2.1
## Kąt tarczy: ostrzejsze cienie ram okien niż w R88 (8°).
const SUN_ANGULAR_DEG: float = 2.0
## Górna granica warstwy chmur pod samolotem [m n.p.m.].
const CLOUD_TOP_M: float = 3200.0
const EXPOSURE: float = 1.15
## Mgła [1/m]: poranna przy ziemi (zanika do ok. 1,5 km) i rzadka na wysokości.
const FOG_GROUND: float = 0.0011
const FOG_GROUND_SCALE_M: float = 600.0
const FOG_HIGH: float = 0.00002
# Ciemniejsza, szarozielona mgła: ziemia z wysokości ginie w zamgleniu,
# ale nie bieleje jak śnieg.
const FOG_COLOR_LOW: Color = Color(0.44, 0.48, 0.47)
const FOG_COLOR_HIGH: Color = Color(0.40, 0.45, 0.50)
## Wnętrze kadłuba: mniej światła rozproszonego (blacha zasłania niebo),
## światło dzienne wpada oknami (słońce z cieniami).
const AMBIENT_OUTSIDE: float = 1.0
const AMBIENT_INSIDE: float = 0.4
## Wstrząsy od turbulencji na jednostkę Δn [rad/g]. Stałych drgań od
## silników nie ma: przy kilkunastu kl./s szum kilku Hz był próbkowany
## rzadziej niż się zmieniał i obraz skakał co klatkę (trzęsienie).
const BUFFET_RAD_PER_G: float = 0.006
## Turbulencja poniżej tego Δn [g] nie rusza kamerą (szum modelu lotu,
## lekkie bujanie autopilota).
const BUFFET_DEADBAND_G: float = 0.04
## Krok całkowania sprężyn głowy i wstrząsu [s]: przy niskim fps dzielony
## na kilka kroków, żeby sprężyna nie rozkołysała się od dużego dt.
const SPRING_STEP_S: float = 1.0 / 120.0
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
var _sky_mat: PhysicalSkyMaterial
var _sky_dusk: ShaderMaterial
var _sky_dusk_obj: Sky
var _sky_phys_obj: Sky
var _clouds: MeshInstance3D
var _cloud_mat: ShaderMaterial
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
## Matowe farby: oryginalne [albedo, szorstkość] zmienionych materiałów.
var _toned: Dictionary = {}
var _toned_sh: Dictionary = {}  # ShaderMaterial -> {uniform: oryginalny kolor}
var _tone_on: bool = false
var _detail_on: bool = false
var _detailed: Dictionary = {}  # material -> [triplanar, uv1_scale, normal_enabled, normal_texture, normal_scale]
## Wypłowiałe kopie tekstur (oryginał -> kopia), robione raz.
var _tex_cache: Dictionary = {}
const TEXTURE_SATURATION: float = 0.45
## Światło odbite (R88: chłodne od szyb, ciepłe od tylnej przegrody),
## przy oczach, bez cieni: miękko doświetla to, na co się patrzy.
var _fill_cool: OmniLight3D
var _fill_warm: OmniLight3D
var _grime_scan_s: float = 0.5
## Siatki dodane od ostatniej klatki (do przejrzenia).
var _added: Array = []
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
	_find_environment()
	_build_post()
	_grime_mat = _make_grime(false)
	_grime_mat_2s = _make_grime(true)
	var fw: FxWorld = FxWorld.of(aircraft) if aircraft != null else null
	if fw != null:
		fw.shake.connect(_on_blast)
	_build_fill_lights()
	_build_clouds()
	_build_interior_probes()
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
	# Niebo fizyczne (jak Single Scattering w R88): ciepły horyzont od
	# niskiego słońca, zamglone i przyciemnione.
	_sky_mat = PhysicalSkyMaterial.new()
	_sky_mat.sun_disk_scale = 0.0
	_sky_mat.ground_color = Color(0.32, 0.33, 0.30)
	# R88: tło nieba z siłą 0,27; jaśniejsze rozjaśniało ziemię i poszycie do bieli.
	_sky_mat.energy_multiplier = 0.28
	sky.sky_material = _sky_mat
	_sky_phys_obj = sky
	# Niebo złotej godziny (sky_dusk.gdshader): zastępuje fizyczne, gdy
	# włączone „Chmury i niebo zachodu” (F10).
	_sky_dusk = ShaderMaterial.new()
	_sky_dusk.shader = SKY_SHADER
	_sky_dusk_obj = Sky.new()
	_sky_dusk_obj.sky_material = _sky_dusk
	_sky_dusk_obj.radiance_size = Sky.RADIANCE_SIZE_128
	_env.background_mode = Environment.BG_SKY
	_env.sky = sky
	_env.ambient_light_source = Environment.AMBIENT_SOURCE_SKY
	_env.reflected_light_source = Environment.REFLECTION_SOURCE_SKY
	_env.tonemap_mode = Environment.TONE_MAPPER_AGX
	_env.tonemap_exposure = EXPOSURE
	_env.tonemap_white = 12.0
	_env.fog_enabled = true
	_env.fog_mode = Environment.FOG_MODE_EXPONENTIAL
	_env.fog_aerial_perspective = 0.1
	_env.fog_sky_affect = 0.12
	_env.fog_sun_scatter = 0.1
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
		_sun_base = {"color": _sun.light_color, "energy": _sun.light_energy,
				"angular": _sun.light_angular_distance, "rotation": _sun.rotation_degrees}
	_attrs = CameraAttributesPractical.new()
	_attrs.auto_exposure_enabled = true
	# Wąski zakres: w ciemnym kadłubie oko tylko trochę się dostosowuje
	# (wnętrze zostaje mroczne), po spojrzeniu w okno obraz lekko ciemnieje.
	_attrs.auto_exposure_scale = 0.3
	_attrs.auto_exposure_speed = 1.2
	# Oko tylko przyciemnia (spojrzenie w okno, słońce), nigdy nie rozjaśnia
	# ciemnej kabiny ponad ekspozycję bazową (ISO 100): wcześniej wnętrze
	# wychodziło mleczne, szare (zrzuty referencyjne 2026-11-28).
	_attrs.auto_exposure_min_sensitivity = 55.0
	_attrs.auto_exposure_max_sensitivity = 100.0


func _build_fill_lights() -> void:
	if camera == null:
		return
	_fill_cool = OmniLight3D.new()
	_fill_cool.name = "FillCool"
	_fill_cool.light_color = Color(0.92, 0.95, 1.0)
	_fill_cool.omni_range = 2.6
	_fill_cool.omni_attenuation = 1.4
	_fill_cool.light_specular = 0.1
	_fill_cool.shadow_enabled = false
	_fill_cool.position = Vector3(0.15, 0.35, -0.7)
	camera.add_child(_fill_cool)
	_fill_warm = OmniLight3D.new()
	_fill_warm.name = "FillWarm"
	_fill_warm.light_color = Color(1.0, 0.94, 0.85)
	_fill_warm.omni_range = 2.2
	_fill_warm.omni_attenuation = 1.6
	_fill_warm.light_specular = 0.05
	_fill_warm.shadow_enabled = false
	_fill_warm.position = Vector3(-0.1, 0.1, 0.8)
	camera.add_child(_fill_warm)


## Sondy odbić we wnętrzu kadłuba (tryb „wnętrze”: bez nieba): blacha,
## tarcze i szkło przyrządów nie odbijają już jasnego nieba, a światło
## rozproszone w środku jest ciemne i chłodne. Bez tego cała kabina
## wychodziła mleczna, szaroblada. Pudła trochę węższe niż kadłub, żeby
## poszycie z zewnątrz zostało oświetlone niebem. Renderowane raz.
const PROBES: Array = [
	# [środek, rozmiar] w układzie samolotu [m]
	[Vector3(0.0, 0.25, -3.6), Vector3(2.0, 2.6, 6.0)],    # nos i kabina pilotów
	[Vector3(0.0, 0.2, 2.2), Vector3(1.9, 2.6, 5.6)],      # komora bombowa i radio
	[Vector3(0.0, 0.15, 7.6), Vector3(1.7, 2.2, 5.2)],     # burty
	[Vector3(0.0, 0.3, 12.4), Vector3(1.0, 1.4, 4.4)],     # ogon
]
const PROBE_AMBIENT: Color = Color(0.11, 0.125, 0.14)
var _probes: Array[ReflectionProbe] = []


func _build_interior_probes() -> void:
	if aircraft == null:
		return
	for pr: Array in PROBES:
		var p: ReflectionProbe = ReflectionProbe.new()
		p.name = "InteriorProbe"
		p.position = pr[0]
		p.size = pr[1]
		p.interior = true
		p.box_projection = true
		p.update_mode = ReflectionProbe.UPDATE_ONCE
		p.ambient_mode = ReflectionProbe.AMBIENT_COLOR
		p.ambient_color = PROBE_AMBIENT
		p.ambient_color_energy = 1.0
		p.blend_distance = 0.25
		p.intensity = 0.6
		p.max_distance = 30.0
		aircraft.add_child(p)
		_probes.append(p)


func _build_clouds() -> void:
	_clouds = MeshInstance3D.new()
	_clouds.name = "CloudDeck"
	var pm: PlaneMesh = PlaneMesh.new()
	pm.size = Vector2(120000.0, 120000.0)
	_clouds.mesh = pm
	_clouds.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_clouds.extra_cull_margin = 16384.0
	_cloud_mat = ShaderMaterial.new()
	_cloud_mat.shader = CLOUD_SHADER
	_clouds.material_override = _cloud_mat
	_clouds.visible = false
	get_parent().add_child.call_deferred(_clouds)


## Warstwa chmur pod kamerą: na stałej wysokości n.p.m., wzór w układzie
## świata (floating origin: pozycja świata = origin + scena).
func _update_clouds() -> void:
	if _clouds == null or not _clouds.is_inside_tree():
		return
	var on: bool = settings.cinematic and settings.clouds
	_clouds.visible = on
	if not on:
		return
	var cam: Vector3 = camera.global_position
	var alt: float = aircraft.fm.state.altitude()
	var y: float = aircraft.global_position.y - (alt - CLOUD_TOP_M)
	_clouds.global_position = Vector3(cam.x, y, cam.z)
	var wx: float = cam.x
	var wz: float = cam.z
	if aircraft.world_origin != null:
		wx += aircraft.world_origin.origin.x
		wz += aircraft.world_origin.origin.z
	_cloud_mat.set_shader_parameter(&"scroll", Vector2(fposmod(wx, 2.0e6), fposmod(wz, 2.0e6)))
	if _sun != null:
		_cloud_mat.set_shader_parameter(&"sun_dir", _sun.global_basis.z)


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
	_env.sky = _sky_dusk_obj if settings.clouds else _sky_phys_obj
	for p: ReflectionProbe in _probes:
		p.visible = on
	if _sun != null and not _sun_base.is_empty():
		_sun.light_color = SUN_COLOR if on else _sun_base["color"]
		_sun.light_energy = SUN_ENERGY if on else _sun_base["energy"]
		_sun.light_angular_distance = SUN_ANGULAR_DEG if on else _sun_base["angular"]
		_sun.rotation_degrees = Vector3(-SUN_ELEVATION_DEG, SUN_AZIMUTH_DEG, 0.0) if on else _sun_base["rotation"]
	_env.ssao_enabled = on and settings.ambient_occlusion
	_env.adjustment_saturation = lerpf(1.0, 0.8, settings.grading)
	_env.adjustment_contrast = lerpf(1.0, 1.05, settings.grading)
	if camera != null:
		camera.attributes = _attrs if on and settings.eye_adaptation else null
	_post_layer.visible = on
	if _fill_cool != null and not on:
		_fill_cool.visible = false
		_fill_warm.visible = false
	_set_grime(on and settings.grime > 0.0)
	_set_tone(on and settings.material_tone)
	_set_detail(on and settings.surface_detail)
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


func _set_detail(on: bool) -> void:
	if on == _detail_on:
		return
	_detail_on = on
	if on:
		_scan_grime()
	else:
		for m: BaseMaterial3D in _detailed:
			var o: Array = _detailed[m]
			if SurfaceDetail.is_detail_texture(m.albedo_texture):
				m.albedo_texture = null
			m.uv1_triplanar = o[0]
			m.uv1_scale = o[1]
			m.normal_enabled = o[2]
			m.normal_texture = o[3]
			m.normal_scale = o[4]
		_detailed.clear()


## Gładki kolor bez tekstury -> farba / metal / płótno z detalem (SurfaceDetail).
func _detail_material(m: Material, names: String) -> void:
	if not (m is BaseMaterial3D) or _detailed.has(m):
		return
	var b: BaseMaterial3D = m
	if b.albedo_texture != null or b.normal_enabled or b.transparency != BaseMaterial3D.TRANSPARENCY_DISABLED \
			or b.shading_mode == BaseMaterial3D.SHADING_MODE_UNSHADED or b.emission_enabled:
		return
	_detailed[b] = [b.uv1_triplanar, b.uv1_scale, b.normal_enabled, b.normal_texture, b.normal_scale]
	var kind: SurfaceDetail.Kind = SurfaceDetail.kind_for(names + " " + b.resource_name)
	b.albedo_texture = SurfaceDetail.albedo(kind)
	b.normal_enabled = true
	b.normal_texture = SurfaceDetail.normal(kind)
	# Słabiej: „skórka pomarańczy” dawała grube plamy na osłonie tablicy.
	b.normal_scale = 0.3
	b.uv1_triplanar = true
	b.uv1_scale = Vector3.ONE * SurfaceDetail.UV_SCALE


func _set_tone(on: bool) -> void:
	if on == _tone_on:
		return
	_tone_on = on
	if on:
		_scan_grime()
	else:
		for m: BaseMaterial3D in _toned:
			var o: Array = _toned[m]
			m.albedo_color = o[0]
			m.roughness = o[1]
			if not SurfaceDetail.is_detail_texture(m.albedo_texture):
				m.albedo_texture = o[2]
		_toned.clear()
		for sm: ShaderMaterial in _toned_sh:
			var orig: Dictionary = _toned_sh[sm]
			for u: StringName in orig:
				sm.set_shader_parameter(u, orig[u])
		_toned_sh.clear()


## Kolor jak stara, wypłowiała farba: im bardziej nasycony, tym mocniej
## odbarwiony (żółć -> ochra, czerwień -> ceglasta, niebieski -> szarostalowy),
## a jaskrawe barwy trochę ciemniejsze. Szarości i oliwki prawie bez zmian.
static func tone_color(c: Color) -> Color:
	var s: float = c.s
	var k: float = lerpf(0.6, 0.35, smoothstep(0.25, 0.85, s))
	# Odbarwiona farba ciemnieje (brud, utlenienie), zamiast blednąć do pasteli:
	# czerwień gaśnicy -> ceglasta, nie różowa.
	var lost: float = s * (1.0 - k)
	var v: float = c.v * (1.0 - 0.9 * lost)
	var d: Color = Color.from_hsv(c.h, s * k, v, c.a)
	# Odrobina ciepłej szarości (kurz, zażółcony lakier).
	var warm: Color = Color(v, v * 0.96, v * 0.88, c.a)
	return d.lerp(warm, 0.06 * smoothstep(0.1, 0.6, s))


## Wypłowiała kopia tekstury (raz na teksturę, przy wczytaniu, na CPU:
## bez dodatkowego kosztu na GPU). Nasycenie ×0,55, trochę ciemniej.
func _toned_texture(t: Texture2D) -> Texture2D:
	if t == null:
		return null
	if _tex_cache.has(t):
		return _tex_cache[t]
	var img: Image = t.get_image()
	if img == null or img.is_empty():
		_tex_cache[t] = t
		return t
	img = img.duplicate() as Image
	if img.is_compressed():
		if img.decompress() != OK:
			_tex_cache[t] = t
			return t
	if img.get_format() != Image.FORMAT_RGBA8 and img.get_format() != Image.FORMAT_RGB8:
		img.convert(Image.FORMAT_RGBA8)
	img.clear_mipmaps()
	img.adjust_bcs(0.9, 1.0, TEXTURE_SATURATION)
	img.generate_mipmaps()
	var out: ImageTexture = ImageTexture.create_from_image(img)
	_tex_cache[t] = out
	return out


## Farby jak w R88: nienasycone (oliwka zbita w szarozieloną) i matowe
## (szorstkość co najmniej 0,55), łącznie z teksturami. Szkło, emisja
## (podświetlane tarcze) i przezroczyste bez zmian.
func _tone_material(m: Material) -> void:
	if m is ShaderMaterial:
		_tone_shader_material(m)
		return
	if not (m is BaseMaterial3D) or _toned.has(m):
		return
	var b: BaseMaterial3D = m
	if b.transparency != BaseMaterial3D.TRANSPARENCY_DISABLED or b.shading_mode == BaseMaterial3D.SHADING_MODE_UNSHADED \
			or b.emission_enabled:
		return
	_toned[b] = [b.albedo_color, b.roughness, b.albedo_texture]
	b.albedo_color = tone_color(b.albedo_color)
	b.roughness = maxf(b.roughness, 0.55)
	if b.albedo_texture != null and not SurfaceDetail.is_detail_texture(b.albedo_texture):
		b.albedo_texture = _toned_texture(b.albedo_texture)


## Materiały shaderowe (ziemia, wnętrze kadłuba, pikowane obicia): te same
## odbarwienie dla parametrów-kolorów (source_color), oprócz świecących.
func _tone_shader_material(sm: ShaderMaterial) -> void:
	if _toned_sh.has(sm) or sm.shader == null:
		return
	var orig: Dictionary = {}
	for u: Dictionary in sm.shader.get_shader_uniform_list():
		if int(u.get("type", 0)) != TYPE_COLOR:
			continue
		var name: StringName = StringName(u["name"])
		var low: String = String(name).to_lower()
		if low.contains("emission") or low.contains("glow") or low.contains("light"):
			continue
		var v: Variant = sm.get_shader_parameter(name)
		if v == null:
			v = RenderingServer.shader_get_parameter_default(sm.shader.get_rid(), name)
		if v is Vector3:
			var c3: Color = tone_color(Color(v.x, v.y, v.z))
			orig[name] = v
			sm.set_shader_parameter(name, Vector3(c3.r, c3.g, c3.b))
		elif v is Color:
			orig[name] = v
			sm.set_shader_parameter(name, tone_color(v))
	_toned_sh[sm] = orig


## Dokłada brud jako nakładkę (material_overlay) na nieprzezroczyste siatki
## samolotu o przekątnej od GRIME_MIN_M: drobiazgi (śruby, tarcze, kable)
## pod plamą o skali metra i tak tylko jednolicie ciemnieją, a każda
## nakładka to drugie rysowanie siatki. Pomija szkło, efekty, materiały
## z wycięciami (discard) i z własnym drugim przejściem.
func _scan_grime() -> void:
	if aircraft == null or not (_grime_on or _tone_on or _detail_on):
		return
	var fx_root: Node = aircraft.fx
	# Farby: cała scena (samolot, myśliwce, lotnisko); brud: tylko samolot.
	var start: Node = get_parent() if (_tone_on or _detail_on) else aircraft
	var stack: Array[Node] = [start]
	while not stack.is_empty():
		var n: Node = stack.pop_back()
		if n == fx_root or n == self or n is GPUParticles3D or n is CPUParticles3D or n is Decal or n is CanvasItem:
			continue
		for c: Node in n.get_children():
			stack.append(c)
		if n is MeshInstance3D:
			_scan_mesh(n as MeshInstance3D)


func _scan_mesh(mi: MeshInstance3D) -> void:
	if mi.mesh == null or mi.transparency > 0.0 or mi.cast_shadow == GeometryInstance3D.SHADOW_CASTING_SETTING_SHADOWS_ONLY:
		return
	var own: bool = mi == aircraft or aircraft.is_ancestor_of(mi)
	if own and _grime_on:
		_grime_mesh(mi)
	if not (_tone_on or _detail_on):
		return
	if mi.material_override != null:
		_visit_material(mi.material_override, own, String(mi.name))
		return
	for i: int in mi.mesh.get_surface_count():
		var m: Material = mi.get_surface_override_material(i)
		if m == null:
			m = mi.mesh.surface_get_material(i)
		_visit_material(m, own, String(mi.name))


## Siatki dołączone po starcie (bomby, myśliwce, uszkodzenia): tylko one,
## w następnej klatce. Pełny przegląd sceny co kilka sekund kosztował
## dziesiątki ms (szarpnięcie co 4 s).
func _scan_added() -> void:
	var list: Array = _added
	_added = []
	if aircraft == null:
		return
	var fx_root: Node = aircraft.fx
	for n: Variant in list:
		if not is_instance_valid(n):
			continue
		var mi: MeshInstance3D = n
		if not mi.is_inside_tree() or mi.is_queued_for_deletion():
			continue
		if fx_root != null and fx_root.is_ancestor_of(mi):
			continue
		var p: Node = mi.get_parent()
		if p is GPUParticles3D or p is CPUParticles3D:
			continue
		_scan_mesh(mi)


func _visit_material(m: Material, own: bool, names: String = "") -> void:
	if m == null:
		return
	if _detail_on:
		_detail_material(m, names)
	if _tone_on:
		_tone_material(m)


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
	if n is MeshInstance3D and (_grime_on or _tone_on or _detail_on):
		if _added.is_empty():
			_scan_added.call_deferred()
		_added.append(n)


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
	if _grime_on or _tone_on or _detail_on:
		# Pełny przegląd raz po starcie (części przebudowane w pierwszych
		# klatkach); później tylko siatki dodane (_on_node_added).
		if _grime_scan_s > 0.0:
			_grime_scan_s -= dt
			if _grime_scan_s <= 0.0:
				_scan_grime()
	if not settings.cinematic:
		return
	var alt: float = aircraft.fm.state.altitude()
	var exterior: bool = player != null and player.exterior_view
	_update_environment(alt, exterior, dt)
	_update_clouds()
	if _fill_cool != null:
		var f: float = _inside if settings.fill_light else 0.0
		_fill_cool.visible = f > 0.01
		_fill_warm.visible = f > 0.01
		# Słabo: kabina ma zostać mroczna, światło daje słońce przez szyby.
		_fill_cool.light_energy = 0.55 * f
		_fill_warm.light_energy = 0.3 * f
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
		# Wyżej czystsze powietrze: mniej zamglenia, ciemniejszy błękit.
		_sky_mat.turbidity = lerpf(9.0, 5.0, h)
		_sky_mat.mie_coefficient = lerpf(0.007, 0.004, h)
		_sky_mat.rayleigh_coefficient = lerpf(2.6, 2.8, h)
	var fog_k: float = settings.fog
	_env.fog_enabled = fog_k > 0.0
	_env.fog_density = (FOG_HIGH + FOG_GROUND * exp(-maxf(alt, 0.0) / FOG_GROUND_SCALE_M)) * fog_k
	_env.fog_light_color = FOG_COLOR_LOW.lerp(FOG_COLOR_HIGH, h)
	# Wnętrze: oko w kadłubie widzi mniej nieba (płynnie, żeby nie skakało).
	_inside = lerpf(_inside, 0.0 if exterior else 1.0, 1.0 - exp(-6.0 * dt))
	_env.ambient_light_energy = lerpf(AMBIENT_OUTSIDE, AMBIENT_INSIDE, _inside)
	_env.ambient_light_sky_contribution = lerpf(1.0, 0.8, _inside)


## Wstrząsy i bezwładność głowy nałożone na kamerę ustawioną przez kontroler.
## Wszystko jest gładkie w czasie (sprężyny z tłumieniem, bez szumu na
## klatkę), więc przy niskim i nierównym fps nie ma skoków obrazu.
func _camera_motion(dt: float) -> void:
	var fm: FlightModel = aircraft.fm
	var shake_k: float = settings.camera_shake
	var head_k: float = settings.head_inertia
	var rot: Vector3 = Vector3.ZERO
	# Turbulencja i manewry: szybkie zmiany przeciążenia trzęsą głową.
	var n: Vector3 = fm.load_factor_body()
	if not n.is_finite():
		n = Vector3(0.0, 1.0, 0.0)
	_n_slow = _n_slow.lerp(n, 1.0 - exp(-2.5 * dt))
	var dn: Vector3 = (n - _n_slow).clamp(Vector3(-3, -3, -3), Vector3(3, 3, 3))
	dn = Vector3(_deadband(dn.x), _deadband(dn.y), _deadband(dn.z))
	_buffet = _buffet.lerp(dn, 1.0 - exp(-8.0 * dt))
	rot.x += _buffet.y * BUFFET_RAD_PER_G * shake_k
	rot.z += _buffet.x * BUFFET_RAD_PER_G * 0.7 * shake_k
	# Głowa na sprężynie: przy 2 g opada, przy 0,5 g unosi się (ciało w kadłubie).
	var target: Vector3 = Vector3(-n.x, -(n.y - 1.0), n.z * 0.5) * HEAD_DROP_M_PER_G * head_k
	target = target.limit_length(HEAD_MAX_M)
	var steps: int = clampi(ceili(dt / SPRING_STEP_S), 1, 60)
	var h: float = dt / steps
	for _i: int in steps:
		var acc: Vector3 = (target - _head) * 90.0 - _head_v * 13.0
		_head_v += acc * h
		_head += _head_v * h
		# Wstrząs od wybuchu: tłumiona sprężyna obrotu.
		var kacc: Vector3 = -_kick * 160.0 - _kick_v * 12.0
		_kick_v += kacc * h
		_kick += _kick_v * h
	_head = _head.limit_length(HEAD_MAX_M * 1.3)
	rot += _kick * shake_k
	var t: Transform3D = camera.global_transform
	var b: Basis = t.basis * Basis.from_euler(rot)
	var plane_basis: Basis = aircraft.get_global_transform_interpolated().basis.orthonormalized()
	camera.global_transform = Transform3D(b, t.origin + plane_basis * _head)


static func _deadband(v: float) -> float:
	return signf(v) * maxf(absf(v) - BUFFET_DEADBAND_G, 0.0)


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
