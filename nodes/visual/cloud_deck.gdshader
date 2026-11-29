// Warstwa chmur kłębiastych pod samolotem (jak „morze chmur” na wysokości
// bojowej). Jedna duża płaszczyzna podążająca za kamerą, wzór w układzie
// świata (przesuwa się pod samolotem), oświetlona od niskiego słońca:
// wierzchołki ciepłe, doliny chłodne, szczeliny z widokiem na ziemię.
// Bez oświetlenia silnika i bez cieni: jeden szum na piksel.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, blend_mix, shadows_disabled;

uniform vec2 scroll = vec2(0.0);       // pozycja świata kamery w xz (mod okres)
uniform vec3 sun_dir = vec3(0.0, 0.3, -1.0);
uniform vec3 sun_color : source_color = vec3(0.95, 0.78, 0.62);
uniform vec3 shade_color : source_color = vec3(0.30, 0.34, 0.45);
uniform vec3 under_color : source_color = vec3(0.30, 0.32, 0.36);
uniform float coverage = 0.58;
uniform float scale_m = 5200.0;
uniform float fade_m = 52000.0;
uniform float brightness = 1.0;

varying vec3 wpos;

float cd_hash(vec2 p) {
	vec3 p3 = fract(vec3(p.xyx) * 0.1031);
	p3 += dot(p3, p3.yzx + 33.33);
	return fract((p3.x + p3.y) * p3.z);
}

float cd_noise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	return mix(mix(cd_hash(i), cd_hash(i + vec2(1.0, 0.0)), u.x),
			mix(cd_hash(i + vec2(0.0, 1.0)), cd_hash(i + vec2(1.0, 1.0)), u.x), u.y);
}

float cd_fbm(vec2 p, int oct) {
	float a = 0.5;
	float s = 0.0;
	for (int i = 0; i < 6; i++) {
		if (i >= oct) {
			break;
		}
		s += a * cd_noise(p);
		p = mat2(vec2(1.7, 1.1), vec2(-1.1, 1.7)) * p + vec2(5.3, 2.9);
		a *= 0.5;
	}
	return s;
}

void vertex() {
	wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec3 cam = CAMERA_POSITION_WORLD;
	vec2 rel = wpos.xz - cam.xz;
	float dist = length(rel);
	vec2 p = (rel + scroll) / scale_m;
	// Dalej mniej oktaw (i tak giną w zamgleniu).
	int oct = dist < 15000.0 ? 6 : 4;
	vec2 warp = vec2(cd_fbm(p * 0.6 + 7.0, 3), cd_fbm(p * 0.6 + 13.0, 3));
	float n = cd_fbm(p + warp * 0.8, oct);
	float c = smoothstep(1.0 - coverage - 0.08, 1.0 - coverage + 0.22, n);
	// Oświetlenie: ile chmura „rośnie” w stronę słońca (pochodna szumu).
	vec2 sd = normalize(sun_dir.xz + 1e-4) * 0.03;
	float n2 = cd_fbm(p + warp * 0.8 + sd, oct);
	float lit = clamp(0.45 + (n - n2) * 14.0 + (c - 0.5) * 0.5, 0.0, 1.0);
	bool above = cam.y > wpos.y;
	vec3 col = above ? mix(shade_color, sun_color, lit) : under_color * (0.7 + 0.3 * lit);
	// Pod światło (w stronę słońca) brzegi jaśnieją.
	vec3 vd = normalize(wpos - cam);
	float fwd = pow(max(dot(vd, normalize(sun_dir)), 0.0), 6.0);
	col += sun_color * fwd * (1.0 - c) * 0.6;
	ALBEDO = col * brightness;
	ALPHA = c * (1.0 - smoothstep(fade_m * 0.55, fade_m, dist));
}
