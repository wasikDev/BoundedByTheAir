// Brud, olej i zużycie: dodatkowe przejście (next_pass) na nieprzezroczystych
// materiałach samolotu. Mnoży kolor już oświetlonej powierzchni (blend_mul),
// więc działa na każdym materiale bez zmiany jego tekstur. Wzór w układzie
// obiektu (bez drgań od floating origin):
// - duże plamy brudu i zmatowienia,
// - zacieki w dół (deszcz, olej spływający po burtach),
// - kurz i ślady butów na powierzchniach zwróconych do góry.
shader_type spatial;
render_mode unshaded, blend_mul, depth_draw_never, cull_back, shadows_disabled, fog_disabled;

uniform float strength : hint_range(0.0, 1.0) = 1.0;
// Skala wzoru [1/m]: większe = drobniejsze plamy.
uniform float scale = 1.0;

varying vec3 obj_pos;
varying vec3 obj_nrm;

float hash13(vec3 p3) {
	p3 = fract(p3 * 0.1031);
	p3 += dot(p3, p3.zyx + 31.32);
	return fract((p3.x + p3.y) * p3.z);
}

float vnoise3(vec3 p) {
	vec3 i = floor(p);
	vec3 f = fract(p);
	vec3 u = f * f * (3.0 - 2.0 * f);
	float a = mix(mix(hash13(i), hash13(i + vec3(1, 0, 0)), u.x),
			mix(hash13(i + vec3(0, 1, 0)), hash13(i + vec3(1, 1, 0)), u.x), u.y);
	float b = mix(mix(hash13(i + vec3(0, 0, 1)), hash13(i + vec3(1, 0, 1)), u.x),
			mix(hash13(i + vec3(0, 1, 1)), hash13(i + vec3(1, 1, 1)), u.x), u.y);
	return mix(a, b, u.z);
}

float fbm3(vec3 p) {
	float s = 0.0;
	float a = 0.5;
	for (int i = 0; i < 4; i++) {
		s += a * vnoise3(p);
		p = p * 2.07 + vec3(5.3, 1.7, 9.1);
		a *= 0.5;
	}
	return s;
}

void vertex() {
	obj_pos = VERTEX;
	obj_nrm = NORMAL;
	// Minimalnie ku kamerze: to samo miejsce co bazowe przejście, bez migotania.
	POSITION = PROJECTION_MATRIX * MODELVIEW_MATRIX * vec4(VERTEX, 1.0);
	POSITION.z += 0.00002 * POSITION.w;
}

void fragment() {
	vec3 p = obj_pos * scale;
	vec3 n = normalize(obj_nrm);
	float blot = smoothstep(0.42, 0.78, fbm3(p * 0.9));
	// Zacieki: szum mocno rozciągnięty w pionie.
	float streak = smoothstep(0.55, 0.85, fbm3(vec3(p.x * 6.0, p.y * 0.35, p.z * 6.0)));
	streak *= (1.0 - abs(n.y));
	float dust = smoothstep(0.3, 0.9, n.y) * fbm3(p * 3.0);
	float fine = fbm3(p * 9.0);
	float dark = blot * 0.22 + streak * 0.16 + dust * 0.10 + (fine - 0.5) * 0.08;
	// Ciepły, brązowo-oliwkowy odcień brudu i oleju.
	vec3 tint = mix(vec3(1.0), vec3(0.86, 0.82, 0.74), clamp(blot + streak, 0.0, 1.0));
	vec3 m = tint * (1.0 - clamp(dark, -0.05, 0.4));
	ALBEDO = mix(vec3(1.0), m, strength);
}
