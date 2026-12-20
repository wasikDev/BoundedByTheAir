// Kurtyny deszczu widziane z daleka (Gra/SwiatPogoda.cs): pierścień wokół kamery od wody do podstawy chmur.
// W każdym punkcie pierścienia deszcz z tego samego pola co chmury i fizyka (Sim/Pogoda.cs) — pod chmurą deszczową
// szara, pionowo prążkowana ściana opadu, gęstsza przy wodzie, rozmyta pod podstawą. Mgła sceny ją dalej przygasza.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, blend_mix, shadows_disabled;

uniform sampler2D pole : filter_linear, repeat_enable;
uniform float okres = 32000.0;
uniform vec2 dryf = vec2(0.0);
uniform vec2 przesuniecie = vec2(0.0);
uniform float czas = 0.0;
uniform float prog_deszczu = 2.0;
uniform vec3 kolor : source_color = vec3(0.4, 0.42, 0.45);
uniform float podstawa = 400.0;
uniform float wys0 = 0.0;          // wysokość poziomu morza w układzie sceny (pływający początek)

varying vec3 w_sw;

void vertex() {
	w_sw = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec2 p = w_sw.xz + przesuniecie - dryf * czas;
	float v = texture(pole, p / okres).r;
	float d = clamp((v - prog_deszczu) / 0.05, 0.0, 1.0);
	if (d <= 0.001) discard;
	float h = clamp((w_sw.y - wys0) / podstawa, 0.0, 1.0);
	// prążki: pionowe pasma w kierunku obwodu, powoli opadające
	float kat = atan(w_sw.x - CAMERA_POSITION_WORLD.x, w_sw.z - CAMERA_POSITION_WORLD.z);
	// miękkie, szerokie pasma (gęste prążki dawały zygzak przez aliasing)
	float smuga = 0.8 + 0.2 * sin(kat * 180.0 + sin(kat * 37.0) * 3.0 + czas * 0.05);
	float a = d * (0.6 - 0.3 * h) * smoothstep(1.0, 0.75, h) * smoothstep(0.0, 0.08, h + 0.02) * smuga;
	ALBEDO = kolor;
	ALPHA = clamp(a, 0.0, 0.6);
}
