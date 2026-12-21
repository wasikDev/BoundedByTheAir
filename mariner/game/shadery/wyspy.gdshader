// Wysepki atoli (Gra/Wyspy.cs): piasek plaży, ziemia pod palmami i bryła koron drzew widziana z daleka.
// Bryła koron (COLOR.a = 1) znika z rozproszeniem pikseli bliżej niż ok. 2,3 km od kamery — tam stoją pojedyncze palmy.
shader_type spatial;
render_mode cull_disabled, diffuse_burley;

uniform sampler2D szum_s : filter_linear_mipmap, repeat_enable;
uniform vec2 przesuniecie = vec2(0.0);   // początek układu świata (pływający początek)
uniform float korony_od = 2100.0;        // m: tu korony-bryła zaczynają się pojawiać
uniform float korony_do = 2500.0;        // m: od tej odległości bryła pełna (palmy już niewidoczne)

varying vec3 pw;
varying float korona;

void vertex() {
	pw = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	korona = COLOR.a;
}

float bayer4(vec2 f) {
	ivec2 q = ivec2(mod(f, 4.0));
	int i = q.x + q.y * 4;
	float m[16] = float[](0.0, 8.0, 2.0, 10.0, 12.0, 4.0, 14.0, 6.0, 3.0, 11.0, 1.0, 9.0, 15.0, 7.0, 13.0, 5.0);
	return (m[i] + 0.5) / 16.0;
}

void fragment() {
	float d = length(pw.xz - CAMERA_POSITION_WORLD.xz);
	if (korona > 0.5 && smoothstep(korony_od, korony_do, d) < bayer4(FRAGCOORD.xy)) discard;
	vec2 p = pw.xz + przesuniecie;
	float n = texture(szum_s, p * 0.0035).r * 0.55 + texture(szum_s, p * 0.031).r * 0.45;
	vec3 c = COLOR.rgb * (0.72 + 0.56 * n);
	// korony: jaśniejsze grzbiety (słońce na liściach) i ciemne prześwity
	if (korona > 0.5) c *= 0.85 + 0.3 * smoothstep(0.35, 0.75, texture(szum_s, p * 0.012).r);
	ALBEDO = c;
	ROUGHNESS = 0.95;
	SPECULAR = 0.15;
}
