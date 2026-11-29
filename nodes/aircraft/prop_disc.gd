## Rozmyta tarcza śmigła. Przy obrotach przelotowych (ok. 1300 obr/min
## śmigła, 3 łopaty = ok. 65 przejść łopaty na sekundę) ostre łopaty
## rysowane co klatkę dają efekt stroboskopowy: przy 60 kl./s wyglądają,
## jakby ledwo się kręciły albo stały, więc pracujące silniki wyglądały na
## wyłączone. Powyżej BLUR_START_RPM łopaty przechodzą w półprzezroczystą
## tarczę z jaśniejszym pierścieniem żółtych końcówek, jak na filmach.
class_name PropDisc
extends MeshInstance3D

## Obroty śmigła [obr/min], od których zaczyna się rozmycie i przy których
## łopaty są już tylko tarczą.
const BLUR_START_RPM: float = 250.0
const BLUR_FULL_RPM: float = 700.0
## Przezroczystość ostrych łopat przy pełnym rozmyciu (1 = niewidoczne).
const BLADE_FADE: float = 0.88

const SHADER: String = """
shader_type spatial;
render_mode blend_mix, cull_disabled, depth_draw_never, specular_disabled, shadows_disabled;
uniform float strength : hint_range(0.0, 1.0) = 0.0;
uniform float hub_r = 0.12;
uniform vec3 blade_col : source_color = vec3(0.07, 0.07, 0.065);
uniform vec3 tip_col : source_color = vec3(0.85, 0.66, 0.18);
void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	float r = length(p);
	if (r > 1.0 || r < hub_r) discard;
	// Łopata szersza w połowie długości, końcówka (ostatnie 8%) żółta.
	float tip = smoothstep(0.90, 0.93, r);
	float a = mix(0.20, 0.28, sin(r * 3.14159)) * (1.0 - tip) + 0.30 * tip;
	a *= smoothstep(1.0, 0.985, r) * smoothstep(hub_r, hub_r + 0.05, r);
	// Lekkie, wolno dryfujące smugi: tarcza nie wygląda jak szyba.
	a *= 0.85 + 0.15 * sin(atan(p.y, p.x) * 3.0 + TIME * 2.0);
	ALBEDO = mix(blade_col, tip_col, tip);
	ROUGHNESS = 0.8;
	ALPHA = a * strength;
}
"""

static var _shader: Shader

var _mat: ShaderMaterial
var _blades: Array[GeometryInstance3D] = []
var _strength: float = -1.0


## Tarcza pod węzłem śmigła `prop` (obraca się z nim; jest symetryczna).
## Promień i położenie wzdłuż osi z siatek łopat.
static func attach(prop: Node3D) -> PropDisc:
	var box: AABB = AABB()
	var first: bool = true
	var d: PropDisc = PropDisc.new()
	for n: Node in prop.find_children("*", "MeshInstance3D", true, false):
		var mi: MeshInstance3D = n
		d._blades.append(mi)
		var b: AABB = (prop.global_transform.affine_inverse() * mi.global_transform) * mi.get_aabb()
		box = b if first else box.merge(b)
		first = false
	if first:
		d.free()
		return null
	# Środek obrotu jest w początku układu śmigła; promień = najdalszy róg
	# łopat w płaszczyźnie XY (łopaty w modelu mogą stać pod dowolnym kątem).
	var r: float = 0.0
	for i: int in 8:
		var c: Vector3 = box.get_endpoint(i)
		r = maxf(r, Vector2(c.x, c.y).length())
	r *= 0.97
	var q: QuadMesh = QuadMesh.new()
	q.size = Vector2(2.0 * r, 2.0 * r)
	d.mesh = q
	d.name = "PropDisc"
	d.position = Vector3(0.0, 0.0, box.get_center().z)
	d.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	if _shader == null:
		_shader = Shader.new()
		_shader.code = SHADER
	d._mat = ShaderMaterial.new()
	d._mat.shader = _shader
	d._mat.set_shader_parameter(&"hub_r", clampf(0.3 / r, 0.05, 0.3))
	d.material_override = d._mat
	d.visible = false
	prop.add_child(d)
	return d


## Rozmycie z obrotów śmigła [obr/min].
func update_rpm(prop_rpm: float) -> void:
	var k: float = smoothstep(BLUR_START_RPM, BLUR_FULL_RPM, absf(prop_rpm))
	if absf(k - _strength) < 0.01:
		return
	_strength = k
	visible = k > 0.0
	_mat.set_shader_parameter(&"strength", k)
	for b: GeometryInstance3D in _blades:
		if is_instance_valid(b):
			b.transparency = k * BLADE_FADE
