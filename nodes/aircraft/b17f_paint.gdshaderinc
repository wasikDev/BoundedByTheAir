// Malowanie B-17F (1942-43): oliwkowy Olive Drab 41 na górze i bokach,
// Neutral Gray 43 na spodzie, granica falista. Farba matowa, wyblakła
// nierówno od słońca, ciemniejsze linie styków blach. Bez UV: wszystko
// liczone z położenia i normalnej w układzie samolotu (metry).
// paint_scheme: 0 = goły metal (stary wygląd, B-17G od 1944), 1 = OD/NG,
// 2 = łopaty śmigła (czarne, żółte końcówki; p w układzie piasty).
uniform int paint_scheme = 1;
// Rysowane styki blach (0 = bez: model ma własne listwy, np. skrzydła R76).
uniform float paint_seams = 1.0;

float b17p_hash(vec3 p) {
	return fract(sin(dot(p, vec3(127.1, 311.7, 74.7))) * 43758.5453);
}

float b17p_noise(vec3 p) {
	vec3 i = floor(p);
	vec3 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	float a = mix(mix(b17p_hash(i), b17p_hash(i + vec3(1, 0, 0)), f.x),
			mix(b17p_hash(i + vec3(0, 1, 0)), b17p_hash(i + vec3(1, 1, 0)), f.x), f.y);
	float b = mix(mix(b17p_hash(i + vec3(0, 0, 1)), b17p_hash(i + vec3(1, 0, 1)), f.x),
			mix(b17p_hash(i + vec3(0, 1, 1)), b17p_hash(i + vec3(1, 1, 1)), f.x), f.y);
	return mix(a, b, f.z);
}

float b17p_fbm(vec3 p) {
	return 0.55 * b17p_noise(p) + 0.3 * b17p_noise(p * 2.7 + 13.1) + 0.15 * b17p_noise(p * 7.3 + 5.7);
}

// Linia styku blach co `step_m` wzdłuż osi `v` (0..1, wygaszona w oddali).
float b17p_seam(float v, float step_m) {
	float t = v / step_m;
	float w = max(fwidth(t), 1e-4);
	float d = abs(fract(t) - 0.5) * 2.0;  // 1 na linii
	float line = smoothstep(1.0 - 2.5 * w, 1.0 - 0.5 * w, d);
	return line * clamp(1.0 - w * 12.0, 0.0, 1.0);
}

// p, n: położenie i normalna (na zewnątrz) w układzie samolotu.
void b17f_paint(vec3 p, vec3 n, inout vec3 col, inout float met, inout float rough) {
	if (paint_scheme == 0) {
		return;
	}
	if (paint_scheme == 2) {
		// Hamilton Standard 23E50: średnica 3.53 m, końcówki ok. 15 cm żółte.
		bool tip = length(p.xy) > 1.62;
		col = tip ? vec3(0.62, 0.42, 0.02) : vec3(0.018, 0.018, 0.017);
		met = 0.0;
		rough = tip ? 0.6 : 0.5;
		return;
	}
	// Kolory liniowo (sRGB ok. 82/80/54 i 122/126/126).
	vec3 od = vec3(0.084, 0.080, 0.037);
	vec3 ng = vec3(0.195, 0.208, 0.208);
	float wobble = (b17p_fbm(vec3(p.z * 0.35, p.x * 0.35, 0.0)) - 0.5) * 0.35;
	float lower = smoothstep(-0.12, -0.32, n.y + wobble);
	vec3 c = mix(od, ng, lower);
	// Wyblaknięcie (OD bieleje i szarzeje od słońca), plamy po poprawkach.
	float fade = b17p_fbm(p * 0.6);
	c = mix(c, c * vec3(1.35, 1.3, 1.45), smoothstep(0.35, 0.85, fade) * (1.0 - lower) * 0.5);
	float patch = step(0.82, b17p_noise(floor(p * vec3(0.9, 1.2, 0.7)) + 3.0));
	c = mix(c, od * 0.85, patch * 0.35 * (1.0 - lower));
	// Styki blach: obwodowe co ok. 0.6 m wzdłuż kadłuba, na płatach co 0.9 m
	// wzdłuż rozpiętości; ciemniejsza farba w szczelinie.
	float seam = b17p_seam(p.z, 0.6) * (1.0 - abs(n.z));
	seam = max(seam, b17p_seam(p.x, 0.9) * smoothstep(0.5, 0.8, abs(n.y)) * step(1.5, abs(p.x)));
	c *= 1.0 - 0.28 * seam * paint_seams;
	// Brud: spód i tył ciemniejszy, drobne ziarno.
	float grime = b17p_fbm(p * 3.1 + 7.0);
	c *= 0.9 + 0.12 * grime;
	col = c;
	met = 0.0;
	rough = 0.78 + 0.12 * grime;
}
