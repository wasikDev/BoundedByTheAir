## Opis jednego strumienia cząstek (parametry shadera fx_air + wygląd).
## Gotowe zestawy: płomienie, dym, wycieki płynów, smugi kondensacyjne,
## elementy wybuchów. Liczby w jednostkach SI; wartości dobrane na oko
## do zdjęć z epoki (HIST-TODO: filmy z kamer 8. AF).
class_name FxPreset
extends RefCounted

enum Blend { ALPHA, ADD }

const SHADER_PATH: String = "res://nodes/fx/fx_air.gdshader"

var id: StringName = &""
## Cząstek na sekundę przy intensywności 1 (dla one_shot: liczba cząstek).
var rate: float = 30.0
var lifetime: float = 2.0
var one_shot: bool = false
var explosiveness: float = 0.0
## Wyrzut w układzie punktu zaczepienia (-Z = do przodu samolotu).
var emit_dir: Vector3 = Vector3.FORWARD
var emit_speed: float = 1.0
var emit_speed_random: float = 0.3
var emit_spread: float = 0.3
var emit_radius: float = 0.1
var inherit_velocity: float = 1.0
## false: cząstki w układzie emitera (np. dym wewnątrz kadłuba).
var world_space: bool = true
var drag: float = 1.0
var gravity: float = 0.0
var buoyancy: float = 0.0
var turbulence: float = 0.0
var spin: float = 0.5
var size_start: float = 0.3
var size_end: float = 2.0
var size_random: float = 0.3
var size_curve: float = 0.6
var life_random: float = 0.3
var gradient: Gradient
var blend: Blend = Blend.ALPHA
## Oświetlany słońcem (jasny dym, para) albo samoświecący (ogień, czarny dym).
var lit: bool = false
var texture: StringName = &"puff"

static var _shader: Shader
static var _draw_cache: Dictionary = {}


func duplicate_preset() -> FxPreset:
	var p: FxPreset = FxPreset.new()
	for prop: Dictionary in get_property_list():
		if int(prop.usage) & PROPERTY_USAGE_SCRIPT_VARIABLE:
			p.set(prop.name, get(prop.name))
	return p


func amount() -> int:
	return maxi(1, int(ceil(rate * (1.0 if one_shot else lifetime))))


## Materiał procesu cząstek (osobny dla każdego emitera: prędkość emitera).
func make_process_material() -> ShaderMaterial:
	if _shader == null:
		_shader = load(SHADER_PATH) as Shader
	var m: ShaderMaterial = ShaderMaterial.new()
	m.shader = _shader
	m.set_shader_parameter(&"emit_dir", emit_dir)
	m.set_shader_parameter(&"emit_speed", emit_speed)
	m.set_shader_parameter(&"emit_speed_random", emit_speed_random)
	m.set_shader_parameter(&"emit_spread", emit_spread)
	m.set_shader_parameter(&"emit_radius", emit_radius)
	m.set_shader_parameter(&"inherit_velocity", inherit_velocity)
	m.set_shader_parameter(&"world_space", 1.0 if world_space else 0.0)
	m.set_shader_parameter(&"drag", drag)
	m.set_shader_parameter(&"gravity", gravity)
	m.set_shader_parameter(&"buoyancy", buoyancy)
	m.set_shader_parameter(&"turbulence", turbulence)
	m.set_shader_parameter(&"spin", spin)
	m.set_shader_parameter(&"size_start", size_start)
	m.set_shader_parameter(&"size_end", size_end)
	m.set_shader_parameter(&"size_random", size_random)
	m.set_shader_parameter(&"size_curve", size_curve)
	m.set_shader_parameter(&"life_random", life_random)
	var ramp: GradientTexture1D = GradientTexture1D.new()
	ramp.gradient = gradient if gradient != null else Gradient.new()
	ramp.use_hdr = true
	ramp.width = 64
	m.set_shader_parameter(&"color_ramp", ramp)
	return m


## Kwadrat-billboard z materiałem (wspólny dla tego samego wyglądu).
func make_draw_mesh() -> QuadMesh:
	var key: String = "%s/%d/%s" % [texture, blend, lit]
	if _draw_cache.has(key):
		return _draw_cache[key] as QuadMesh
	var mat: StandardMaterial3D = StandardMaterial3D.new()
	mat.billboard_mode = BaseMaterial3D.BILLBOARD_PARTICLES
	mat.billboard_keep_scale = true
	mat.vertex_color_use_as_albedo = true
	mat.albedo_texture = _texture()
	mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	mat.depth_draw_mode = BaseMaterial3D.DEPTH_DRAW_DISABLED
	mat.cull_mode = BaseMaterial3D.CULL_DISABLED
	if blend == Blend.ADD:
		mat.blend_mode = BaseMaterial3D.BLEND_MODE_ADD
	if lit:
		mat.shading_mode = BaseMaterial3D.SHADING_MODE_PER_VERTEX
		mat.roughness = 1.0
		mat.metallic_specular = 0.0
		mat.disable_receive_shadows = true
	else:
		mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mat.disable_fog = blend == Blend.ADD
	var q: QuadMesh = QuadMesh.new()
	q.size = Vector2.ONE
	q.material = mat
	_draw_cache[key] = q
	return q


func _texture() -> Texture2D:
	match texture:
		&"flame":
			return FxTextures.flame()
		&"spark":
			return FxTextures.spark()
		&"star":
			return FxTextures.star()
	return FxTextures.puff()


## Jak daleko od emitera mogą być cząstki (do odrzucania poza kadrem).
func visibility_extent() -> float:
	if not world_space:
		return maxf(4.0, size_end * 2.0)
	# Samolot odlatuje od cząstek z prędkością do ~140 m/s.
	return clampf(140.0 * lifetime + size_end * 2.0, 20.0, 6000.0)


static func _grad(points: Array) -> Gradient:
	var g: Gradient = Gradient.new()
	var offsets: PackedFloat32Array = PackedFloat32Array()
	var colors: PackedColorArray = PackedColorArray()
	for p: Array in points:
		offsets.append(float(p[0]))
		colors.append(p[1] as Color)
	g.offsets = offsets
	g.colors = colors
	return g


# ---------------------------------------------------------------- zestawy

## Płomień z rozerwanej osłony silnika / turbosprężarki: krótkie, jasne
## języki zdmuchiwane strumieniem do tyłu (ok. 3–8 m za gondolą).
static func flame(scale: float = 1.0) -> FxPreset:
	var p: FxPreset = FxPreset.new()
	p.id = &"flame"
	p.rate = 140.0 * scale
	p.lifetime = 0.45
	p.emit_dir = Vector3(0, 0.2, 1)
	p.emit_speed = 6.0
	p.emit_spread = 0.6
	p.emit_radius = 0.35 * scale
	p.drag = 9.0
	p.buoyancy = 4.0
	p.turbulence = 30.0
	p.spin = 3.0
	p.size_start = 0.5 * scale
	p.size_end = 2.2 * scale
	p.size_curve = 0.5
	p.life_random = 0.5
	# Mieszanie alfa (nie addytywne): ogień ma być widoczny także na tle
	# jasnego nieba; jasność daje kolor HDR (>1) i poświata (glow).
	p.blend = Blend.ALPHA
	p.texture = &"flame"
	p.gradient = _grad([
		[0.0, Color(4.0, 2.6, 1.0, 0.0)],
		[0.06, Color(3.6, 2.0, 0.5, 0.95)],
		[0.4, Color(2.6, 0.95, 0.15, 0.85)],
		[0.75, Color(0.9, 0.25, 0.05, 0.5)],
		[1.0, Color(0.12, 0.06, 0.04, 0.0)],
	])
	return p


## Gęsty czarny dym z pożaru paliwa/oleju (smuga setek metrów).
static func black_smoke(scale: float = 1.0) -> FxPreset:
	var p: FxPreset = FxPreset.new()
	p.id = &"black_smoke"
	p.rate = 70.0 * scale
	p.lifetime = 9.0
	p.emit_dir = Vector3(0, 0.3, 1)
	p.emit_speed = 4.0
	p.emit_spread = 0.5
	p.emit_radius = 0.4 * scale
	p.drag = 2.5
	p.buoyancy = 1.2
	p.turbulence = 6.0
	p.spin = 0.6
	p.size_start = 0.9 * scale
	p.size_end = 11.0 * scale
	p.size_curve = 0.45
	p.texture = &"puff"
	p.gradient = _grad([
		[0.0, Color(0.03, 0.025, 0.02, 0.0)],
		[0.04, Color(0.04, 0.035, 0.03, 0.9)],
		[0.35, Color(0.07, 0.065, 0.06, 0.65)],
		[1.0, Color(0.16, 0.16, 0.16, 0.0)],
	])
	return p


## Szaroniebieski dym palącego się oleju w gorącym silniku / uszkodzony
## cylinder (smuga z klap osłony silnika).
static func grey_smoke(scale: float = 1.0) -> FxPreset:
	var p: FxPreset = black_smoke(scale)
	p.id = &"grey_smoke"
	p.rate = 45.0 * scale
	p.lifetime = 6.0
	p.size_start = 0.5 * scale
	p.size_end = 7.0 * scale
	p.lit = true
	p.gradient = _grad([
		[0.0, Color(0.35, 0.36, 0.4, 0.0)],
		[0.05, Color(0.33, 0.34, 0.38, 0.6)],
		[0.5, Color(0.45, 0.46, 0.5, 0.35)],
		[1.0, Color(0.6, 0.6, 0.62, 0.0)],
	])
	return p


## Wyciek benzyny ze zbiornika w skrzydle: biała mgiełka parującego
## paliwa, cienka i szybko znikająca smuga spod skrzydła.
static func fuel_vapor(scale: float = 1.0) -> FxPreset:
	var p: FxPreset = FxPreset.new()
	p.id = &"fuel_vapor"
	p.rate = 90.0 * scale
	p.lifetime = 2.2
	p.emit_dir = Vector3(0, -1, 0.3)
	p.emit_speed = 3.0
	p.emit_spread = 0.25
	p.emit_radius = 0.08
	p.drag = 3.5
	p.gravity = 0.5
	p.turbulence = 3.0
	p.size_start = 0.12 * scale
	p.size_end = 3.0 * scale
	p.size_curve = 0.7
	p.lit = true
	p.gradient = _grad([
		[0.0, Color(0.95, 0.96, 1.0, 0.0)],
		[0.05, Color(0.95, 0.96, 1.0, 0.55)],
		[0.4, Color(0.92, 0.93, 0.96, 0.25)],
		[1.0, Color(0.9, 0.9, 0.92, 0.0)],
	])
	return p


## Wyciek oleju: ciemnobrązowe krople i rozpylona mgiełka, ciężkie
## (opadają), smużą się po spodzie gondoli do tyłu.
static func oil_spray(scale: float = 1.0) -> FxPreset:
	var p: FxPreset = FxPreset.new()
	p.id = &"oil_spray"
	p.rate = 110.0 * scale
	p.lifetime = 1.4
	p.emit_dir = Vector3(0, -0.6, 1)
	p.emit_speed = 4.0
	p.emit_spread = 0.35
	p.emit_radius = 0.1
	p.drag = 4.0
	p.gravity = 9.81
	p.turbulence = 4.0
	p.size_start = 0.06 * scale
	p.size_end = 0.9 * scale
	p.size_curve = 0.9
	p.lit = true
	p.texture = &"spark"
	p.gradient = _grad([
		[0.0, Color(0.12, 0.07, 0.02, 0.0)],
		[0.05, Color(0.13, 0.08, 0.03, 0.95)],
		[0.6, Color(0.16, 0.11, 0.06, 0.45)],
		[1.0, Color(0.2, 0.16, 0.1, 0.0)],
	])
	return p


## Płyn hydrauliczny (czerwony, AN-VV-O-366): drobna różowawa mgła
## z przebitego przewodu (ciśnienie ~800 psi, krótki silny strumień).
static func hydraulic_mist(scale: float = 1.0) -> FxPreset:
	var p: FxPreset = fuel_vapor(scale)
	p.id = &"hydraulic_mist"
	p.rate = 70.0 * scale
	p.lifetime = 1.2
	p.emit_speed = 14.0
	p.emit_spread = 0.15
	p.gravity = 4.0
	p.size_end = 1.6 * scale
	p.gradient = _grad([
		[0.0, Color(0.75, 0.2, 0.18, 0.0)],
		[0.05, Color(0.8, 0.25, 0.22, 0.7)],
		[0.5, Color(0.85, 0.55, 0.52, 0.3)],
		[1.0, Color(0.9, 0.85, 0.85, 0.0)],
	])
	return p


## Tlen z przestrzelonej butli/przewodu: biały kondensat, szybko znika.
static func oxygen_vent(scale: float = 1.0) -> FxPreset:
	var p: FxPreset = fuel_vapor(scale)
	p.id = &"oxygen_vent"
	p.rate = 60.0 * scale
	p.lifetime = 0.8
	p.emit_speed = 10.0
	p.gravity = 0.0
	p.size_end = 1.2 * scale
	return p


## Smuga kondensacyjna za silnikiem (wysoko, poniżej ok. -40 °C):
## długa, biała, rozszerzająca się i długo wisząca w powietrzu.
static func contrail() -> FxPreset:
	var p: FxPreset = FxPreset.new()
	p.id = &"contrail"
	p.rate = 70.0
	p.lifetime = 28.0
	p.emit_dir = Vector3(0, 0, 1)
	p.emit_speed = 2.0
	p.emit_spread = 0.2
	p.emit_radius = 0.3
	p.drag = 2.0
	p.turbulence = 0.6
	p.spin = 0.1
	p.size_start = 1.0
	p.size_end = 12.0
	p.size_curve = 0.7
	p.size_random = 0.2
	p.life_random = 0.2
	p.lit = true
	# Para kondensuje kilkadziesiąt metrów za silnikiem (~0.5 s), potem
	# smuga powoli się rozszerza i rozwiewa.
	p.gradient = _grad([
		[0.0, Color(1, 1, 1, 0.0)],
		[0.02, Color(1, 1, 1, 0.0)],
		[0.06, Color(1, 1, 1, 0.75)],
		[0.4, Color(0.97, 0.98, 1.0, 0.45)],
		[1.0, Color(0.95, 0.96, 1.0, 0.0)],
	])
	return p


## Kłąb przy rozruchu silnika (gwiazdowy R-1820 "kaszle" dymem).
static func start_puff() -> FxPreset:
	var p: FxPreset = grey_smoke(1.2)
	p.id = &"start_puff"
	p.one_shot = true
	p.explosiveness = 0.6
	p.rate = 40.0
	p.lifetime = 4.0
	p.emit_speed = 3.0
	p.emit_spread = 0.8
	return p


## Dym wewnątrz kadłuba (układ kadłuba, bez strumienia powietrza).
static func cabin_smoke() -> FxPreset:
	var p: FxPreset = grey_smoke(0.4)
	p.id = &"cabin_smoke"
	p.world_space = false
	p.inherit_velocity = 0.0
	p.rate = 18.0
	p.lifetime = 6.0
	p.emit_dir = Vector3.UP
	p.emit_speed = 0.4
	p.drag = 0.8
	p.buoyancy = 0.15
	p.turbulence = 0.5
	p.size_start = 0.2
	p.size_end = 1.4
	return p


## Ogień w kadłubie (np. zapalone skrzynki amunicji, flary, instalacja).
static func cabin_fire() -> FxPreset:
	var p: FxPreset = flame(0.3)
	p.id = &"cabin_fire"
	p.world_space = false
	p.inherit_velocity = 0.0
	p.rate = 50.0
	p.emit_dir = Vector3.UP
	p.emit_speed = 1.0
	p.drag = 2.0
	p.buoyancy = 3.0
	p.turbulence = 6.0
	return p
