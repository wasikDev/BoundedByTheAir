// Pikowane obicie (kokpit, grodzie): romby z przeszyciami, UV w metrach.
shader_type spatial;
render_mode cull_disabled;

uniform vec3 base_color : source_color = vec3(0.16, 0.21, 0.17);
uniform float cell = 0.085;

void fragment() {
	vec2 uv = UV / cell;
	vec2 d = vec2(uv.x + uv.y, uv.x - uv.y);
	vec2 f = abs(fract(d) - 0.5);
	float edge = min(f.x, f.y);
	float seam = smoothstep(0.0, 0.05, edge);
	// Poduszki: jaśniejszy środek rombu, ciemne szwy.
	float puff = smoothstep(0.05, 0.5, edge);
	ALBEDO = base_color * (0.45 + 0.4 * seam + 0.35 * puff);
	ROUGHNESS = 0.55 - 0.15 * puff;
	SPECULAR = 0.35;
}
