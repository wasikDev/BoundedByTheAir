shader_type spatial;
// Ziemia testowa M1: siatka 100 m i 1 km w lokalnych współrzędnych mesha
// (przesuwa się razem z floating origin, więc się nie "ślizga").
uniform vec3 base_color : source_color = vec3(0.32, 0.42, 0.25);
uniform vec3 line_color : source_color = vec3(0.22, 0.30, 0.17);
// Teren misji (MissionGround): tekstura mapy w milach, północ = -Z.
uniform bool use_map = false;
uniform sampler2D map_tex : source_color, filter_linear_mipmap, repeat_disable;
uniform vec2 map_min_mi = vec2(0.0);
uniform vec2 map_max_mi = vec2(1.0);
varying vec3 local_pos;

void vertex() {
	local_pos = VERTEX;
}

float grid(vec2 p, float cell, float width) {
	vec2 g = abs(fract(p / cell - 0.5) - 0.5) * cell;
	vec2 fw = fwidth(p);
	vec2 l = smoothstep(vec2(width) + fw, vec2(width), g);
	return max(l.x, l.y);
}

void fragment() {
	float g1 = grid(local_pos.xz, 100.0, 1.0);
	float g2 = grid(local_pos.xz, 1000.0, 6.0);
	vec2 c = floor(local_pos.xz / 1000.0);
	float checker = mod(c.x + c.y, 2.0);
	vec3 col = base_color * (0.92 + 0.08 * checker);
	if (use_map) {
		vec2 mi = vec2(local_pos.x, -local_pos.z) / 1609.344;
		vec2 uv = vec2((mi.x - map_min_mi.x) / (map_max_mi.x - map_min_mi.x), (map_max_mi.y - mi.y) / (map_max_mi.y - map_min_mi.y));
		if (uv.x >= 0.0 && uv.x <= 1.0 && uv.y >= 0.0 && uv.y <= 1.0) {
			col = texture(map_tex, uv).rgb * (0.97 + 0.03 * checker);
		}
	}
	if (use_map) {
		// Na mapie misji siatka tylko jako delikatna kratka kilometrowa.
		col = mix(col, col * 0.85, g2 * 0.6);
	} else {
		col = mix(col, line_color, max(g1 * 0.5, g2));
	}
	ALBEDO = col;
	ROUGHNESS = 0.95;
}
