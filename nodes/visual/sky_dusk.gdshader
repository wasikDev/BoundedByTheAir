// Niebo „złotej godziny” na wysokości bojowej: głęboki, szarogranatowy
// zenit, ciepły brzoskwiniowy horyzont od strony nisko stojącego słońca,
// smugi pierzastych chmur (cirrus) wysoko nad samolotem. Nie zależy od czasu,
// więc mapa odbić liczy się tylko przy zmianie słońca (tani w grze).
shader_type sky;

uniform vec3 zenith_color : source_color = vec3(0.12, 0.17, 0.36);
uniform vec3 horizon_color : source_color = vec3(0.66, 0.60, 0.62);
uniform vec3 sun_glow_color : source_color = vec3(1.0, 0.72, 0.50);
uniform vec3 ground_color : source_color = vec3(0.42, 0.44, 0.50);
uniform float energy = 0.55;
uniform float cirrus = 0.55;
uniform float sun_size_deg = 0.6;

float sk_hash(vec2 p) {
	vec3 p3 = fract(vec3(p.xyx) * 0.1031);
	p3 += dot(p3, p3.yzx + 33.33);
	return fract((p3.x + p3.y) * p3.z);
}

float sk_noise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	return mix(mix(sk_hash(i), sk_hash(i + vec2(1.0, 0.0)), u.x),
			mix(sk_hash(i + vec2(0.0, 1.0)), sk_hash(i + vec2(1.0, 1.0)), u.x), u.y);
}

float sk_fbm(vec2 p) {
	float a = 0.5;
	float s = 0.0;
	for (int i = 0; i < 5; i++) {
		s += a * sk_noise(p);
		p = mat2(vec2(1.6, 1.2), vec2(-1.2, 1.6)) * p + vec2(3.1, 1.7);
		a *= 0.5;
	}
	return s;
}

void sky() {
	vec3 d = normalize(EYEDIR);
	float y = d.y;
	vec3 sd = LIGHT0_ENABLED ? LIGHT0_DIRECTION : vec3(0.0, 0.3, -1.0);
	float mu = dot(d, sd);
	float up = max(y, 0.0);
	// Gradient: ciepły pas przy horyzoncie, wyżej szarobłękit, zenit granat.
	vec3 col = mix(horizon_color, zenith_color, pow(up, 0.32));
	// Poświata od słońca: szeroka przy horyzoncie, wąska wyżej.
	float az = max(dot(normalize(d.xz + 1e-4), normalize(sd.xz + 1e-4)), 0.0);
	float band = exp(-up * 11.0);
	col += sun_glow_color * (pow(az, 3.0) * 0.5 * band + pow(max(mu, 0.0), 24.0) * 0.35);
	// Pod horyzontem: zamglona warstwa (zakryta zwykle chmurami i ziemią).
	col = mix(col, ground_color, smoothstep(0.0, -0.12, y));
	// Cirrus: płaszczyzna wysoko nad samolotem, smugi wzdłuż wiatru.
	if (y > 0.01 && cirrus > 0.0) {
		vec2 uv = d.xz / (y + 0.06) * 0.9;
		vec2 st = mat2(vec2(0.94, -0.34), vec2(0.34, 0.94)) * uv;
		float n = sk_fbm(st * vec2(0.55, 3.2) + vec2(0.0, sk_fbm(st * 0.7) * 1.5));
		float cov = smoothstep(0.5, 0.78, n) * smoothstep(0.01, 0.12, y) * (1.0 - smoothstep(0.35, 0.8, y));
		vec3 lit = mix(horizon_color * 1.05, sun_glow_color * 1.6, pow(az, 2.0) * band + 0.15);
		col = mix(col, lit, cov * cirrus);
	}
	// Tarcza słońca i halo (przy niskim słońcu ciepła).
	if (LIGHT0_ENABLED) {
		float cs = cos(radians(sun_size_deg));
		float disk = smoothstep(cs, mix(cs, 1.0, 0.3), mu);
		col += LIGHT0_COLOR * LIGHT0_ENERGY * (disk * 40.0 + pow(max(mu, 0.0), 900.0) * 3.0);
	}
	COLOR = col * energy;
}
