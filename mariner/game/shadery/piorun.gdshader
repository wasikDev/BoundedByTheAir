// Kanał pioruna (Gra/Pioruny.cs): wstęga obrócona do kamery, wąski biały rdzeń i sina poświata, dodawane do obrazu.
// Chmury rysują się wcześniej i nie wiedzą o piorunie, więc zasłanianie liczy się tutaj z długości drogi w warstwie chmur;
// mgła i deszcz osłabiają go jak resztę sceny, tylko łagodniej (sam świeci).
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, blend_add, fog_disabled, shadows_disabled;

uniform float podstawa = 300.0;   // podstawa chmur w układzie sceny
uniform float mgla = 0.0005;      // 1/m
uniform float jasnosc = 0.0;

varying vec3 w_sw;
varying float przysl;

void vertex() {
	vec3 os = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	vec3 dk = CAMERA_POSITION_WORLD - os;
	float odl = length(dk);
	vec3 bok = normalize(cross(NORMAL, dk / max(odl, 1.0)) + vec3(1e-5, 0.0, 0.0));
	// z daleka stała grubość na ekranie (rdzeń ok. 1,5 piksela), z bliska co najmniej 8 m z poświatą
	os += bok * UV.x * max(odl * 0.007, 8.0) * UV2.x;
	w_sw = os;
	przysl = odl;
	POSITION = PROJECTION_MATRIX * (VIEW_MATRIX * vec4(os, 1.0));
}

void fragment() {
	float x = abs(UV.x);
	float rdzen = exp(-x * x * 60.0);
	float poswiata = pow(1.0 - x, 3.0) * 0.10;
	// część drogi od kamery do punktu, która leży nad podstawą chmur
	float a = CAMERA_POSITION_WORLD.y - podstawa, b = w_sw.y - podstawa;
	float cz = (a <= 0.0 && b <= 0.0) ? 0.0 : (a > 0.0 && b > 0.0) ? 1.0 : max(a, b) / (abs(a) + abs(b) + 0.01);
	float widac = exp(-cz * przysl * 0.006) * (1.0 - 0.85 * smoothstep(-40.0, 120.0, b)) * exp(-przysl * mgla * 0.5);
	ALBEDO = (vec3(1.0, 0.97, 1.0) * rdzen + vec3(0.55, 0.62, 1.0) * poswiata) * 14.0 * UV.y * jasnosc * widac;
}
