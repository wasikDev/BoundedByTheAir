// Kępki trawy przy bazie (Gra/TrawaBazy.cs). Na plamach piachu z wyspy.gdshader kępka jest niska i rzadka, daleko od kamery wsuwa się w grunt.
shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_disabled;
#include "res://shadery/grunt.gdshaderinc"

uniform float zasieg = 42.0;
varying vec3 kol;

void vertex() {
	vec3 o = MODEL_MATRIX[3].xyz;
	vec2 p = o.xz + przesuniecie;
	float nm = textureLod(szum_s, p * 0.043, 0.0).r, nf = textureLod(szum_s, p * 0.31, 0.0).r, ns = textureLod(szum_s, p * 0.0071, 0.0).r;
	float pia = piach_w_runie(nm, nf), odl = distance(o, CAMERA_POSITION_WORLD);
	float skala = (1.0 - 0.75 * pia) * (1.0 - smoothstep(zasieg * 0.55, zasieg, odl)) * (0.75 + 0.6 * ns);
	VERTEX *= skala;
	// wiatr: podmuchy idą po trawie z NE
	float g = sin(TIME * 2.3 + dot(p, vec2(0.55, -0.35))) * 0.6 + sin(TIME * 5.1 + p.x * 1.7 + p.y * 2.3) * 0.3;
	VERTEX.xz += vec2(-0.7, 0.5) * (0.10 + 0.05 * g) * COLOR.a * COLOR.a * skala;
	kol = COLOR.rgb * mix(vec3(0.85, 1.0, 0.8), vec3(1.25, 1.1, 0.95), clamp(INSTANCE_CUSTOM.r + (nf - 0.5), 0.0, 1.0));
	NORMAL = normalize(mix(NORMAL, vec3(0.0, 1.0, 0.0), 0.75));
}

void fragment() {
	if (!FRONT_FACING) NORMAL = -NORMAL;
	ALBEDO = kol;
	ROUGHNESS = 1.0;
	BACKLIGHT = kol * 0.35;
}
